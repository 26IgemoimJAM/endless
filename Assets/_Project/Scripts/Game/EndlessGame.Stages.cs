using System;
using System.Collections.Generic;
using UnityEngine;

namespace Endless.Game
{
    // The list of games and the order they are played in (stage-order.js and the stage tables).
    public partial class EndlessGame
    {
        /// <summary>Keep at least one flat game at the front. After the last one comes the ending.</summary>
        static readonly string[] order =
        {
            "pull", "drop", "lights", "arrows", "hammer", "path", "pipes",
            "maze", "runner", "tower", "cubes", "flight",
        };

        static string FirstStage => order[0];

        static string NextStage(string id)
        {
            int i = Array.IndexOf(order, id);
            return i + 1 < order.Length ? order[i + 1] : EndingId;
        }

        /// <summary>How a 3D game takes over from the bar and gives it back (see EndlessGame.Bridge.cs).</summary>
        class Transition
        {
            /// <summary>Coming from another game / repeating the same one (defaults to enter) / leaving.</summary>
            public string enter, again, exit;
            /// <summary>Extra beats, spread over bridge time 2..enterUntil and 0..1.</summary>
            public float enterBeats, enterUntil = 3f, exitBeats;
            /// <summary>Bridge time at which the character leaps off; the course may need it for longer.</summary>
            public float leapAt = .32f;
        }

        class Stage
        {
            public string id, name;
            /// <summary>Seconds at the starting tempo; 0 means no limit.</summary>
            public float limit;
            /// <summary>Fill the game starts with, and when its drawing starts to fold away (beats).</summary>
            public float fill, foldAt = .26f;
            public bool upright, is3D, backdrop;
            public float timerY = 276f, selectSeconds = .32f;
            /// <summary>Where the character lands: centre x, y and height.</summary>
            public Func<Vector3> anchor;
            public Func<Mini> create;
            public Action setup, draw;
            public Transition transition;
        }

        /// <summary>One round of a self-contained game. The host owns the clock, the bar and the transitions.</summary>
        abstract class Mini
        {
            protected readonly EndlessGame g;
            protected readonly NeonCanvas cv;
            protected Mini(EndlessGame game) { g = game; cv = game.cv; }
            public virtual void Enter(string style) { }
            public virtual void Down(float x, float y) { }
            public virtual void Move(float x, float y) { }
            public virtual void Up() { }
            public virtual void Key(KeyCode k) { }
            public abstract void Update(float dt);
            public virtual void Draw() { }
            /// <summary>Nothing left to do but watch it finish: the time limit waits.</summary>
            public virtual bool ClockStopped => false;
            public virtual void Render(in CourseView view) { }
        }

        readonly Dictionary<string, Stage> stages = new Dictionary<string, Stage>();
        readonly List<Stage> stageList = new List<Stage>();
        Mini mini;

        void BuildStages()
        {
            Func<Vector3> At(float x, float y, float height) => () => new Vector3(x, y, height);
            void Add(Stage s) => stages[s.id] = s;
            Add(new Stage { id = "pull", name = "줄 당기기", limit = 6f, fill = .16f, foldAt = .72f, timerY = -102f, anchor = At(-132f, 0f, 72f), draw = Rope });
            Add(new Stage { id = "drop", name = "블록 쌓기", upright = true, draw = Board, anchor = () => new Vector3(-216f, -110f, 94f) * (unit / scale) });
            Add(new Stage { id = "lights", name = "전구 켜기", limit = 17f, timerY = 237f, anchor = At(-36f, 141f, 76f), setup = PrepareLamps, draw = Lamps });
            Add(new Stage { id = "arrows", name = "화살표 따라 누르기", limit = 10f, anchor = At(CellX(0), -88f, 84f), setup = PrepareRow, draw = DrawRow });
            Add(new Stage { id = "hammer", name = "망치로 블록 치기", limit = 18f, fill = HammerGame.Start, timerY = 260f, anchor = At(HammerGame.HeroX, HammerGame.PatrolTop + 3f, HammerGame.HeroHeight), create = () => new HammerGame(this) });
            Add(new Stage { id = "path", name = "길 그리기", limit = PathGame.Limit, anchor = At(-328f, -66f, 46f), create = () => new PathGame(this) });
            Add(new Stage { id = "pipes", name = "배관 연결", limit = PipeGame.Limit, timerY = 200f, anchor = At(-231f, 8f, 52f), create = () => new PipeGame(this) });
            Add(new Stage
            {
                id = "maze", name = "3D 미로 탈출", is3D = true, limit = MazeGame.Limit, fill = .9f, timerY = -284f, selectSeconds = MazeGame.SelectSeconds,
                anchor = MazeGame.Anchor, create = () => new MazeGame(this),
                transition = new Transition { enter = "dive", exit = "lie", enterBeats = 5f, enterUntil = 3.4f, exitBeats = 7f, leapAt = .86f },
            });
            Add(new Stage
            {
                id = "runner", name = "자동 러너", is3D = true, backdrop = true, limit = RunnerGame.Limit, timerY = -284f, anchor = At(0f, 87f, 114f), create = () => new RunnerGame(this),
                transition = new Transition { enter = "stand", again = "unfold", exit = "fold", enterBeats = 2f },
            });
            Add(new Stage
            {
                id = "tower", name = "계단 탑 쌓기", is3D = true, limit = TowerGame.Limit, timerY = 280f, selectSeconds = 1.5f,
                anchor = At(0f, TowerGame.LiftY - 35f, 70f), create = () => new TowerGame(this),
                transition = new Transition { enter = "stand", exit = "lie", enterBeats = 4f, enterUntil = 3.4f, exitBeats = 2f },
            });
            Add(new Stage
            {
                id = "cubes", name = "큐브 채우기", is3D = true, limit = CubeGame.Limit, timerY = -284f, selectSeconds = 1.2f,
                anchor = CubeGame.Anchor, create = () => new CubeGame(this),
                transition = new Transition { enter = "stand", exit = "lie", enterBeats = 3f, enterUntil = 3.4f, exitBeats = 2f },
            });
            Add(new Stage
            {
                id = "flight", name = "협곡 비행", is3D = true, limit = FlightGame.Limit, timerY = -284f, selectSeconds = FlightGame.SelectSeconds,
                anchor = FlightGame.Anchor, create = () => new FlightGame(this),
                transition = new Transition { enter = "stand", exit = "lie", enterBeats = 4f, enterUntil = 3.4f, exitBeats = 2f },
            });
            // Only the target of the last transition (see EndlessGame.Ending.cs).
            Add(new Stage { id = EndingId, name = "", fill = .9f, anchor = At(0f, PanicY - PanicTall / 2f, PanicTall) });
            // The menu shows each game once, in the order it is first played.
            foreach (var id in order)
                if (!stageList.Contains(stages[id])) stageList.Add(stages[id]);
            destination = stages[FirstStage];
        }
    }
}
