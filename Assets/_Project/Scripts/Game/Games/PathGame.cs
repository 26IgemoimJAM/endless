using System.Collections.Generic;
using UnityEngine;

namespace Endless.Game
{
    public partial class EndlessGame
    {
        /// <summary>Draw a road over the gap with limited ink, then run it and jump the drones.
        /// Platforms are line segments in the same coordinates used for drawing; the foot is swept
        /// across them in short steps, so narrow strokes cannot be skipped.</summary>
        class PathGame : Mini
        {
            const float Floor = -42f, Ink = 960f;
            readonly List<(Vector2 a, Vector2 b)> strokes = new List<(Vector2, Vector2)>();
            float remaining = Ink, x, y, vy, warning, landed = -1f;
            bool running, ground;
            Vector2? pen;
            static readonly (float x, float speed, float offset)[] drones = { (-130f, 2.1f, 0f), (0f, 2.5f, 2f), (130f, 2.2f, 4.1f) };
            float DroneY((float x, float speed, float offset) d) => -91f + 57f * Sin(g.elapsed * d.speed + d.offset);

            public PathGame(EndlessGame game) : base(game) => Reset(false);

            void Reset(bool clearFill = true)
            {
                running = false;
                pen = null;
                x = -328f;
                y = Floor;
                vy = 0f;
                ground = true;
                landed = -1f;
                if (clearFill) g.fx.fill = 0f;
            }

            void Erase()
            {
                strokes.Clear();
                remaining = Ink;
                warning = 0f;
                Reset();
            }

            void Go()
            {
                if (!running)
                {
                    running = true;
                    pen = null;
                    warning = 0f;
                }
                else if (ground)
                {
                    vy = -370f;
                    ground = false;
                }
            }

            public override void Down(float px, float py)
            {
                if (running) { Go(); return; }
                pen = null;
                if (py >= 171f && py <= 251f)
                {
                    if (px >= -221f && px <= -9f) Erase();
                    if (px >= 9f && px <= 221f) Go();
                }
                else if (Mathf.Abs(px) < 370f && py >= -185f && py <= 94f) pen = new Vector2(px, py);
            }

            public override void Move(float px, float py)
            {
                if (pen == null || remaining <= 0f || running) return;
                var from = pen.Value;
                var to = new Vector2(Clamp(px, -370f, 350f), Clamp(py, -185f, 94f));
                float len = (to - from).magnitude;
                if (len < 2f) return;
                float use = Mathf.Min(remaining, len);
                var end = from + (to - from) * (use / len);
                strokes.Add((from, end));
                pen = end;
                remaining -= use;
            }

            public override void Key(KeyCode k)
            {
                if (k == KeyCode.R && !running) Erase();
                if (Accept(k) || running && (k == KeyCode.UpArrow || k == KeyCode.W)) Go();
            }

            void Step(float dt)
            {
                x = Mathf.Min(316f, x + 174f * dt);
                vy += 1050f * dt;
                float foot = y + vy * dt, top = float.PositiveInfinity;
                void Surface(float h)
                {
                    if (vy >= 0f && h >= y - 12f && h <= foot + 5f) top = Mathf.Min(top, h);
                }
                if (x <= -244f || x >= 239f) Surface(Floor);
                foreach (var (a, b) in strokes)
                {
                    if (x < Mathf.Min(a.x, b.x) - 5f || x > Mathf.Max(a.x, b.x) + 5f) continue;
                    float t = a.x == b.x ? 0f : Clamp((x - a.x) / (b.x - a.x));
                    Surface(a.y + (b.y - a.y) * t - 6f);
                }
                bool found = !float.IsInfinity(top);
                if (!ground && found && vy > 100f) landed = g.elapsed;
                ground = found;
                if (ground)
                {
                    y = top;
                    vy = 0f;
                }
                else y = foot;
                g.fx.fill = .9f * Clamp((x + 328f) / 644f);
                bool caught = y > 153f;
                foreach (var d in drones)
                {
                    float dy = DroneY(d);
                    if (new Vector2(x - d.x, Clamp(dy, y - 34f, y - 10f) - dy).magnitude < 22f) caught = true;
                }
                if (caught)
                {
                    g.Burst(x, y - 14f, 12);
                    Reset();
                    warning = .75f;
                }
                else if (x >= 316f && ground)
                {
                    running = false;
                    g.Finish();
                }
            }

            public override void Update(float dt)
            {
                warning = Mathf.Max(0f, warning - dt);
                while (running && dt > 0f)
                {
                    float h = Mathf.Min(dt, 1f / 120f);
                    Step(h);
                    dt -= h;
                }
            }

            public override void Draw()
            {
                float time = g.time;
                cv.Rect(-244f, -46f, 483f, 110f, 0f, Black);
                cv.Line(-244f, Floor, -244f, 42f, Green, 3f);
                cv.Line(239f, Floor, 239f, 42f, Green, 3f);
                for (int k = 0; k < 4; k++) cv.Line(-228f + k * 131f, 47f, -135f + k * 131f, 47f, Hex(0x0a3e21), 2f);
                cv.Line(316f, Floor, 316f, -110f, Green, 3f);
                for (int i = 0; i < 12; i++) cv.Rect(316f + i * 3.5f, -110f + Sin(time * 6f - i * .46f) * i * .42f, 3.9f, 23f, 0f, Green);
                g.Chevrons(265f, 0f, 0f, 9f, Mint, 3);
                cv.BeginLayer();
                foreach (var (a, b) in strokes) Road(a, b, Hex(0x167043), 15f);
                cv.EndLayer();
                cv.BeginLayer();
                foreach (var (a, b) in strokes) Road(a, b, Mint, 9f);
                cv.EndLayer();
                foreach (var d in drones)
                {
                    float dx = d.x, dy = DroneY(d);
                    cv.Dashed(dx, -158f, dx, -24f, Hex(0x7f3a34), 1.4f, 2f, 9f);
                    cv.Save();
                    cv.Translate(0f, 0f, -4f);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        cv.Line(dx + side * 12f, dy, dx + side * 21f, dy - 9f, Coral, 3f);
                        float wing = 10f * Cos(time * 42f);
                        cv.Line(dx + side * 21f - wing, dy - 11f, dx + side * 21f + wing, dy - 11f, Coral, 3f);
                    }
                    g.Block(dx - 15f, dy - 9f, 30f, 19f, 8f, 8f, Coral, Hex(0x742f2a));
                    cv.Translate(0f, 0f, -8f);
                    cv.Circle(dx, dy, 5f, Black, 16);
                    cv.Restore();
                }
                if (running) g.Streaks(x - 12f, y - 21f, 47f, 29f, Green, time * 4f);
                g.Hero(x, y - 1f, 46f, new Pose
                {
                    color = warning > 0f ? Coral : Paper, run = running ? 1f : 0f, lean = running ? 1f : 5f, outline = 4f,
                    stretch = ground ? .37f * Rebound((g.elapsed - landed) * 2.6f) : .42f * Clamp(Mathf.Abs(vy) / 370f) - .13f,
                    phase = ground ? x / 8f : vy * .002f, jump = ground ? 0f : 1f,
                });
                if (g.mode == "change") return;
                if (running) return;
                cv.Rect(-193f, 127f, 386f, 8f, 4f, Dark);
                cv.Rect(-193f, 127f, 386f * remaining / Ink, 8f, 4f, Mint);
                for (int j = 1; j < 16; j++) cv.Line(-193f + j * 386f / 16f, 126f, -193f + j * 386f / 16f, 136f, Black, 2f);
                for (int i = -1; i <= 1; i += 2)
                {
                    g.Block(i * 115f - 106f, 171f, 212f, 80f, 13f, 8f, i == 1 ? Green : Dark, Side);
                    cv.Save();
                    cv.Translate(0f, 0f, -8f);
                    if (i == 1) cv.Triangle(new Vector2(104f, 193f), new Vector2(104f, 229f), new Vector2(134f, 211f), Black);
                    else g.Icon("undo", -135f, 191f, 40f, Mint);
                    cv.Restore();
                }
            }

            void Road(Vector2 a, Vector2 b, Color color, float width)
            {
                cv.MoveTo(a.x, a.y);
                cv.LineTo(b.x, b.y);
                cv.StrokePath(color, width, true);
            }
        }
    }
}
