using System;
using System.Collections.Generic;
using UnityEngine;

namespace Endless.Game
{
    /// <summary>Movement, pipe connections and fixed-step water of the plumbing board, without any drawing.</summary>
    class PipePuzzle
    {
        public const int Cols = 5, Rows = 3;
        public const float Size = 104f, TurnSeconds = .3f;
        const int EntryRow = 1, ExitRow = 1;
        const float WalkSpeed = 705f, WalkMargin = 18f, WalkMinY = 36f, FootOffset = 34f, InteractionRadius = 46f;
        const float TileFill = .2f, Drain = .22f, Output = .65f, CompleteHold = .65f, SimulationStep = 1f / 120f;
        static readonly string[] layout = { "LLLIL", "ILLLL", "LIILL" };
        static readonly int[,] decoy = { { 1, 0, 0, 1, 2 }, { 0, 0, 0, 0, 0 }, { 0, 0, 1, 0, 0 } };
        static readonly (int r, int c)[] route = { (1, 0), (1, 1), (0, 1), (0, 2), (1, 2), (1, 3), (2, 3), (2, 4), (1, 4) };
        static readonly (int r, int c)[] scramble = { (1, 1), (0, 2), (1, 3), (2, 4) };
        // Row and column step, our port, the neighbour's port.
        static readonly (int dr, int dc, int bit, int opposite)[] dirs = { (-1, 0, 1, 4), (0, 1, 2, 8), (1, 0, 4, 1), (0, -1, 8, 2) };

        public class Tile
        {
            public bool straight, reachable;
            public int rot;
            public float visRot, fromAngle, turnT, fill, previous;
            public (int r, int c)? parent;
            /// <summary>Open ports: 1 up, 2 right, 4 down, 8 left.</summary>
            public int Mask => Rotate(straight ? 10 : 3, rot);
        }

        public readonly Tile[,] tiles = new Tile[Rows, Cols];
        public Vector2 player;
        public (int r, int c)? target, nearby;
        public float workLeft;
        public bool moving, done;
        public int facing = 1;
        public float destinationFill, progress;
        bool solved, connected, dirty;
        /// <summary>The water has a way out, unless another pipe is turned.</summary>
        public bool Connected => solved || connected;
        float completeT, accumulator;

        static int Rotate(int mask, int rot)
        {
            for (int i = 0; i < (rot & 3); i++) mask = ((mask << 1) & 15) | ((mask & 8) != 0 ? 1 : 0);
            return mask;
        }
        static int BitTo((int r, int c) a, (int r, int c) b) => b.r < a.r ? 1 : b.c > a.c ? 2 : b.r > a.r ? 4 : 8;

        /// <summary>Where the character stands to operate a valve.</summary>
        public static Vector2 ValvePoint(int r, int c) => new Vector2((c + .5f) * Size, (r + .5f) * Size + FootOffset);

        /// <summary>A deterministic, solvable board that needs four one-turn repairs.</summary>
        public PipePuzzle()
        {
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                    tiles[r, c] = new Tile { straight = layout[r][c] == 'I', rot = decoy[r, c] };
            for (int i = 0; i < route.Length; i++)
            {
                var a = route[i];
                var before = i > 0 ? route[i - 1] : (a.r, -1);
                var after = i + 1 < route.Length ? route[i + 1] : (a.r, Cols);
                int mask = BitTo(a, before) | BitTo(a, after);
                var tile = tiles[a.r, a.c];
                tile.rot = 0;
                while (tile.rot < 3 && tile.Mask != mask) tile.rot++;
                if (Array.IndexOf(scramble, a) >= 0) tile.rot += 3;
            }
            foreach (var t in tiles) t.visRot = t.rot * Mathf.PI / 2f;
            player = ValvePoint(EntryRow, 0);
            Rebuild();
            nearby = Nearest();
        }

        // Water only runs where both neighbours open toward each other.
        void Rebuild()
        {
            foreach (var t in tiles) { t.reachable = false; t.parent = null; }
            var order = new List<(int r, int c)>();
            var first = tiles[EntryRow, 0];
            if (first.turnT <= 0f && (first.Mask & 8) != 0)
            {
                first.reachable = true;
                order.Add((EntryRow, 0));
            }
            for (int i = 0; i < order.Count; i++)
            {
                var (r, c) = order[i];
                foreach (var d in dirs)
                {
                    int nr = r + d.dr, nc = c + d.dc;
                    if (nr < 0 || nr >= Rows || nc < 0 || nc >= Cols) continue;
                    var next = tiles[nr, nc];
                    if (next.reachable || next.turnT > 0f || (tiles[r, c].Mask & d.bit) == 0 || (next.Mask & d.opposite) == 0) continue;
                    next.reachable = true;
                    next.parent = (r, c);
                    order.Add((nr, nc));
                }
            }
            var end = tiles[ExitRow, Cols - 1];
            connected = end.reachable && (end.Mask & 2) != 0;
            dirty = false;
        }

        (int, int)? Nearest()
        {
            (int, int)? best = null;
            float distance = InteractionRadius;
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                {
                    float d = (player - ValvePoint(r, c)).magnitude;
                    if (d > distance) continue;
                    distance = d;
                    best = (r, c);
                }
            return best;
        }

        /// <summary>Queue a walk-and-turn; clicking a distant pipe cannot turn it immediately.</summary>
        /// <summary>False if there is nothing to turn there.</summary>
        public bool RequestTurn(int r, int c)
        {
            if (solved || r < 0 || r >= Rows || c < 0 || c >= Cols || tiles[r, c].turnT > 0f) return false;
            target = (r, c);
            return true;
        }

        void Turn(int r, int c)
        {
            var tile = tiles[r, c];
            if (solved || tile.turnT > 0f) return;
            tile.fromAngle = tile.visRot;
            tile.rot++;
            tile.turnT = workLeft = TurnSeconds;
            tile.fill = 0f;
            dirty = true;
        }

        void Fluid(float h)
        {
            foreach (var t in tiles) t.previous = t.fill;
            foreach (var t in tiles)
            {
                bool supplied = t.reachable && (t.parent == null || tiles[t.parent.Value.r, t.parent.Value.c].previous >= 1f);
                t.fill = supplied ? Mathf.Min(1f, t.fill + h / TileFill) : Mathf.Max(0f, t.fill - h / Drain);
            }
            if (connected && tiles[ExitRow, Cols - 1].fill >= 1f) destinationFill = Mathf.Min(1f, destinationFill + h / Output);
            else destinationFill = Mathf.Max(0f, destinationFill - h / Drain);
            if (destinationFill < 1f) return;
            if (solved) completeT += h;
            solved = true;
            if (completeT + 1e-4f >= CompleteHold) done = true;
        }

        public void Update(float dt, float dx, float dy)
        {
            if (done) return;
            foreach (var t in tiles)
            {
                if (t.turnT <= 0f) continue;
                t.turnT = Mathf.Max(0f, t.turnT - dt);
                float k = 1f - t.turnT / TurnSeconds;
                t.visRot = t.fromAngle + (t.rot * Mathf.PI / 2f - t.fromAngle) * (k * k * (3f - 2f * k));
                if (t.turnT <= 0f) dirty = true;
            }
            workLeft = Mathf.Max(0f, workLeft - dt);
            moving = false;
            if (!solved)
            {
                if (dx != 0f || dy != 0f)
                {
                    target = null;
                    workLeft = 0f;
                    var d = new Vector2(dx, dy).normalized * (WalkSpeed * dt);
                    var old = player;
                    player = new Vector2(Mathf.Clamp(player.x + d.x, WalkMargin, Cols * Size - WalkMargin), Mathf.Clamp(player.y + d.y, WalkMinY, Rows * Size - 8f));
                    moving = (player - old).magnitude > .01f;
                    if (dx != 0f) facing = dx < 0f ? -1 : 1;
                }
                if (target != null)
                {
                    var (r, c) = target.Value;
                    var a = ValvePoint(r, c) - player;
                    float step = WalkSpeed * dt;
                    if (a.magnitude <= step + 1e-4f)
                    {
                        player = ValvePoint(r, c);
                        target = null;
                        Turn(r, c);
                    }
                    else
                    {
                        player += a.normalized * step;
                        moving = step > 0f;
                        if (a.x != 0f) facing = a.x < 0f ? -1 : 1;
                    }
                }
            }
            if (dirty) Rebuild();
            accumulator += dt;
            while (accumulator + 1e-6f >= SimulationStep && !done)
            {
                Fluid(SimulationStep);
                accumulator -= SimulationStep;
            }
            float water = 0f;
            foreach (var t in tiles) water += t.fill;
            progress = solved ? 1f : Mathf.Min(.9f, water / route.Length * .9f) + destinationFill * .1f;
            nearby = Nearest();
        }
    }

    public partial class EndlessGame
    {
        /// <summary>Walk to the valves and turn pipes until the water runs from the bar to the outlet.</summary>
        class PipeGame : Mini
        {
            public const float Limit = 30f;
            const float Size = PipePuzzle.Size, Left = -Size * PipePuzzle.Cols / 2f, Top = -Size * PipePuzzle.Rows / 2f;
            readonly PipePuzzle model = new PipePuzzle();
            public PipeGame(EndlessGame game) : base(game) { }
            public override bool ClockStopped => model.Connected;

            public override void Down(float x, float y) => Turn(Mathf.FloorToInt((y - Top) / Size), Mathf.FloorToInt((x - Left) / Size));

            void Turn(int r, int c)
            {
                if (model.RequestTurn(r, c)) g.Press(Left + (c + .5f) * Size, Top + (r + .5f) * Size);
            }

            public override void Key(KeyCode k)
            {
                if ((k == KeyCode.E || Accept(k)) && model.nearby != null) Turn(model.nearby.Value.r, model.nearby.Value.c);
            }

            public override void Update(float dt)
            {
                model.Update(dt, g.Horizontal(), g.Vertical());
                g.fx.fill = .9f * model.progress;
                if (model.done) g.Finish();
            }

            void Tube(bool straight, float width, Color color)
            {
                cv.MoveTo(straight ? -Size / 2f : 0f, straight ? 0f : -Size / 2f);
                cv.LineTo(0f, 0f);
                cv.LineTo(Size / 2f, 0f);
                cv.StrokePath(color, width);
            }

            public override void Draw()
            {
                float time = g.time;
                // A full outlet ends at the shared 90% mark, leaving the last 10% empty.
                float outlet = -Left, outletWidth = FlatEdge - outlet;
                cv.Rect(Left - 2f, Top - 2f, -2f * Left + 4f, -2f * Top + 4f, 8f, Black);
                cv.Rect(-395f, -37f, 395f + Left, 74f, 0f, Green);
                cv.Rect(outlet, -37f, outletWidth, 74f, 0f, Black);
                g.Chevrons(-356f, 0f, 0f, 13f, Black);
                g.Chevrons(outlet + 8f, 0f, 0f, 9f, Green);
                cv.Rect(outlet, -37f, outletWidth * model.destinationFill, 74f, 0f, Green);
                for (int r = 0; r < PipePuzzle.Rows; r++)
                    for (int c = 0; c < PipePuzzle.Cols; c++)
                    {
                        var t = model.tiles[r, c];
                        float x = Left + (c + .5f) * Size, y = Top + (r + .5f) * Size;
                        bool near = model.nearby == (r, c), focus = model.target == (r, c);
                        cv.Rect(x - 50f, y - 50f, 100f, 100f, 9f, Hex(near ? 0x0c3921 : 0x04190e));
                        if (near || focus) g.Brackets(x, y, 95f, 95f, focus ? Mint : Green, 16f);
                        cv.Save();
                        cv.Translate(x, y);
                        cv.Rotate(t.visRot);
                        Tube(t.straight, 32f, Hex(0x399260));
                        Tube(t.straight, 26f, Black);
                        if (t.fill > 0f)
                        {
                            Tube(t.straight, 22f * t.fill, Glow(Green, 1.1f));
                            float flow = -time * 46f, half = Size / 2f;
                            if (t.straight) cv.Dashed(-half, 0f, half, 0f, Mint, 4f * t.fill, 4f, 12f, flow);
                            else
                            {
                                cv.Dashed(0f, -half, 0f, 0f, Mint, 4f * t.fill, 4f, 12f, flow);
                                cv.Dashed(0f, 0f, half, 0f, Mint, 4f * t.fill, 4f, 12f, flow + half);
                            }
                        }
                        cv.Circle(0f, 0f, 16f, Black, 24);
                        cv.Arc(0f, 0f, 15f, 3f, t.fill > 0f ? Mint : Hex(0x56aa76), segments: 28);
                        cv.Line(-7f, 0f, 7f, 0f, t.fill > 0f ? Green : Mint, 4f);
                        cv.Restore();
                    }
                float px = Left + model.player.x, py = Top + model.player.y;
                bool working = model.workLeft > 0f;
                float turn = working ? 1f - model.workLeft / PipePuzzle.TurnSeconds : 0f, angle = turn * Mathf.PI / 2f;
                if (model.target != null)
                {
                    var to = PipePuzzle.ValvePoint(model.target.Value.r, model.target.Value.c);
                    cv.Dashed(px, py, Left + to.x, Top + to.y, Paper, 2f, 4f, 8f, -time * 44f);
                }
                g.FlashLines(px, py - 34f, turn, 46f, Mint);
                g.Hero(px - 23f, py, 52f, new Pose
                {
                    run = model.moving ? 1f : 0f, phase = time * 19f, dir = working ? 1 : model.facing, lean = working ? 12f : 3f,
                    outline = 7f, stretch = working ? .29f * Rebound(turn) : model.moving ? .11f : 0f,
                    arms = !working ? null : new[]
                    {
                        23f, -78f, 44f + Sin(angle) * 25f, -65f - Cos(angle) * 25f,
                        20f, -41f, 44f - Sin(angle) * 25f, -65f + Cos(angle) * 25f,
                    },
                });
            }
        }
    }
}
