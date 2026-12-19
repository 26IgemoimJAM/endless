using System.Collections.Generic;
using UnityEngine;

namespace Endless.Game
{
    // Drawing of the bar and of the four games played directly on it. Coordinates are the prototype's canvas units.
    public partial class EndlessGame
    {
        // ------------------------------------------------------------------ sparks

        struct Spark { public float x, y, vx, vy, life; }
        readonly List<Spark> sparks = new List<Spark>();

        void Burst(float x, float y, int n = 32)
        {
            for (int i = 0; i < n; i++)
            {
                float a = Random.value * Tau, v = 40f + Random.value * 360f;
                sparks.Add(new Spark { x = x, y = y, vx = Mathf.Cos(a) * v, vy = Mathf.Sin(a) * v, life = .3f + Random.value * .52f });
            }
        }

        void DrawSparks(float dt)
        {
            cv.Save();
            cv.Translate(0f, 0f, -40f);
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                var p = sparks[i];
                p.life -= dt;
                if (p.life <= 0f) { sparks.RemoveAt(i); continue; }
                p.vy += dt * 260f;
                p.x += dt * p.vx;
                p.y += dt * p.vy;
                sparks[i] = p;
                cv.Alpha = Clamp(p.life * 2f);
                cv.Line(p.x, p.y, p.x - p.vx * .03f, p.y - p.vy * .03f, Glow(Mint, 1.6f), 2f);
            }
            cv.Restore();
        }

        void Ripple(float x, float y, float t, float r)
        {
            if (t <= 0f || t >= 1f) return;
            cv.Save();
            cv.Alpha *= 1f - t;
            cv.Arc(x, y, r * (.28f + t), 1f + 4f * (1f - t), Green);
            cv.Restore();
        }

        /// <summary>A tile standing out of the canvas toward the camera.</summary>
        void Block(float x, float y, float bw, float bh, float r, float height, Color front, Color side)
        {
            cv.Save();
            cv.Translate(0f, 0f, -height);
            cv.Slab(x, y, bw, bh, r, height, front, side);
            cv.Restore();
        }

        void DashedLine(float x, float y, float X, float Y, Color c, float width, float dash = 5f, float gap = 5f)
        {
            float len = Mathf.Sqrt((X - x) * (X - x) + (Y - y) * (Y - y));
            if (len <= 0f) return;
            float dx = (X - x) / len, dy = (Y - y) / len;
            for (float s = 0f; s < len; s += dash + gap)
            {
                float e = Mathf.Min(len, s + dash);
                cv.Line(x + dx * s, y + dy * s, x + dx * e, y + dy * e, c, width);
            }
        }

        // ------------------------------------------------------------------ frame

        void Draw(float dt)
        {
            if (mode == EndingId)
            {
                DrawEnding();
                DrawShards();
                DrawSparks(dt);
                cv.Alpha = 1f;
                return;
            }
            cv.Save();
            ApplyBeat();
            cv.Alpha = 1f - fx.loss * .88f;
            if (stage != null && stage.is3D && bridge == null)
            {
                // A lost course dissolves into the flat bar that restarts the game.
                float gone = mode == "retry" ? 1f - fx.detail : 0f, alpha = cv.Alpha;
                cv.Alpha = alpha * (1f - gone);
                var view = CourseView.Stage(gone > 0f ? 1f : fx.detail);
                if (gone < 1f) mini.Render(view);
                DrawTimer(stage.timerY);
                cv.Alpha = alpha * gone;
                if (gone > 0f) DrawTrack();
            }
            else DrawFlat();
            cv.Restore();
            if (bridge != null) DrawBridge();
            if (fx.loss > 0f && !RebootOnFail) RetryIcon();
            DrawShards();
            DrawSparks(dt);
            DrawGroove();
            cv.Alpha = 1f;
        }

        void DrawFlat()
        {
            CourseView view = default;
            bool solid = false;
            Stage owner = null;
            var course = bridge != null ? BridgeCourse(out view, out solid, out owner) : null;
            if (course != null && owner.backdrop) course.Render(view);
            if (stage != null && stage.upright) cv.Translate(0f, 9f * fx.impact * unit / scale);
            if (bridge != null)
            {
                // The type makes way for the gap we dive into, and waits for a course that still needs the view.
                cv.Save();
                if (bridge.dives) cv.Alpha *= 1f - Smooth((bridge.at - 2.14f) / .38f);
                if (bridge.leapAt > .32f) cv.Alpha *= Smooth((bridge.at - .95f) / .25f);
                cv.Save();
                Rattle(3f, 15f, .035f);
                ProgressType(bridge.at, bridge.completed);
                cv.Restore();
                Orbit(bridge.at);
                cv.Restore();
            }
            if (course != null && !owner.backdrop) course.Render(view);
            float covered = course == null ? 0f : solid ? 1f : view.open;
            if (covered < .5f)
            {
                cv.Save();
                cv.Alpha *= 1f - 2f * covered;
                Rattle(7f, 13f, .03f);
                DrawTrack();
                cv.Restore();
            }
            cv.Alpha *= fx.detail;
            if (stage == null || stage.is3D || fx.detail <= 0f) return;
            cv.Save();
            cv.Translate(0f, 0f, -8f); // in front of the raised fill
            stage.draw?.Invoke();
            if (mini != null)
            {
                cv.Save();
                if (mode == "opening" || bridge != null && stage.id != "hammer")
                {
                    // Grow out of the landing point, and shrink back into the bar's edge.
                    Vector2 at = mode == "opening" ? (Vector2)stage.anchor() : new Vector2(FlatEdge, 0f);
                    float s = Mathf.Max(fx.detail, .001f);
                    cv.Translate(at.x * (1f - s), at.y * (1f - s));
                    cv.Scale(s, s);
                }
                mini.Draw();
                cv.Restore();
            }
            DrawTimer(stage.timerY);
            cv.Restore();
        }

        void DrawTimer(float y)
        {
            if (limit <= 0f || bridge != null || mode == "opening") return;
            float left = Clamp(1f - elapsed / limit);
            cv.Line(-150f, y, 150f, y, TimerBack, 4f);
            cv.Line(-150f, y, -150f + 300f * left, y, Glow(Green, 1.2f), 4f);
        }

        // ------------------------------------------------------------------ the bar

        // The hammer's shaft uses the same fill coordinates as the horizontal bar.
        readonly List<Vector2> liquidA = new List<Vector2>(32), liquidB = new List<Vector2>(32);

        void HammerLiquid(float start, float end, float y, float height, float radius, float shaft)
        {
            cv.Save();
            cv.ClipRect(start, y, end - start, height, radius);
            float wave = (1.1f + 5f * fx.impact) * shaft;
            float Surface(float t) => end - 2f * wave + wave * (Sin(t * Tau - time * 10f) + .55f * Sin(2f * t * Tau + time * 14f));
            Color Ink(float t)
            {
                var c = t < .24f ? Color.Lerp(Green, Hex(0x89ffa5), t / .24f)
                    : t < .53f ? Color.Lerp(Hex(0x89ffa5), Green, (t - .24f) / .29f)
                    : Color.Lerp(Green, Hex(0x17b450), (t - .53f) / .47f);
                return Glow(Color.Lerp(Green, c, shaft), 1.2f);
            }
            liquidA.Clear();
            liquidB.Clear();
            for (int j = 0; j <= 24; j++)
            {
                liquidA.Add(new Vector2(start, y + height * j / 24f));
                liquidB.Add(new Vector2(Surface(j / 24f), y + height * j / 24f));
            }
            cv.Ribbon(liquidA, liquidB, j => Ink(j / 24f));
            cv.Alpha *= shaft;
            float reach = end - start;
            for (int i = 0; i < 11; i++)
            {
                float px = end - (time * (.24f + i % 3 * .05f) + i * .371f) % 1f * reach;
                float py = y + height * (.15f + .7f * (i * .439f % 1f));
                cv.Circle(px, py + (2f + fx.impact * 4f) * Sin(time * 3f + i), 1.4f + i % 4 * .56f, HexA(0xeaffef, .46f), 12);
            }
            cv.Stroke(liquidB, Mint, 2.6f + 2f * fx.impact);
            cv.Restore();
        }

        void DrawTrack()
        {
            float turn = bridge != null && bridge.stands ? Clamp((bridge.at - 2f) / (bridge.enterAt - 2f)) : 0f;
            float roll = turn * turn * (3f - 2f * turn);
            float p = fx.dive, u = unit / scale;
            float v = Mix(fx.vertical, destination.upright ? 1f : 0f, p);
            float shaft = stage != null && stage.id == "hammer" ? 1f - fx.hammerTurn : destination.id == "hammer" ? p : 0f;
            float opened = Mix(fx.open, 1f, p);
            float d = fx.depth * (1f - p);
            float length = Mix((642f + 158f * opened) * (1f - v) + 410f * u * v, HammerGame.Length, shaft);
            float height = Mix((48f + 36f * opened) * (1f - v) + 170f * u * v, HammerGame.Width, shaft);
            float radius = Mix((4f + 38f * opened) * (1f - v) + 12f * u * v, 11f, shaft) * (1f - roll);
            float inset = Mix(7f - 2f * opened, HammerGame.Inset, shaft);
            float inside = length - 2f * inset;
            float end = length / 2f, top = -height / 2f;
            float remaining = Mix(1f - fx.fill, 1f - destination.fill, p) * gapLeft;
            float boundary = end - inset - inside * remaining;

            // Extend the already loaded portion out of view instead of drawing another bar.
            float reach = Mathf.Sqrt(w * w + h * h) / scale + length;
            float shown = length + Mathf.Min(reach, fx.open * reach + inside * 9f * p) * Mathf.Pow(Clamp(1f - 1.4f * shaft), 3f);
            float left = end - shown;
            float phase = bridge != null ? Clamp((bridge.at - 1f) / 2f) : 0f;
            float emphasis = phase > 0f && phase < 1f ? Sin(Mathf.PI * phase) * (1f - roll) : 0f;
            if (bridge != null && bridge.dives) emphasis *= 1f - Smooth((bridge.at - 2.05f) / .5f);
            float push = emphasis * emphasis;
            float thickness = 1f - .4f * emphasis + .88f * push;

            cv.Save();
            ApplyIntroPop();
            cv.Translate(HammerGame.X * shaft, 43f * u * v + HammerGame.Y * shaft);
            cv.Rotate(Mathf.PI / 2f * (shaft - v - roll) - d * .18f);
            // The dive leans the bar into depth (the prototype faked this with a skew).
            if (d > 0f) cv.Rotate3D(-14f * d, 30f * d, 0f);
            if (push > 0f || roll > 0f)
            {
                // Follow the last division into the gap, keeping the rounded cap in shot. At the
                // hand-off both the cap and the green edge match the course's projection.
                float zoom = Mix(1f + .52f * push * Mathf.Pow(1f - p * p * p * p, 3f), (StandFront - StandTop) / (end - boundary), roll);
                float pan = Mix(end - length * .14f * push * (1f - p), -StandTop, roll) - end * zoom;
                ZoomTrails((boundary * zoom + pan) * .7f, reach - length, phase + endPhase, push);
                cv.Translate(pan, 0f);
                cv.Scale(zoom, 1f);
                // Successive outlines move past the camera on the two middle beats.
                float outline = cv.Alpha;
                for (int i = 0; i < 3; i++)
                {
                    float t = Clamp((Mathf.Repeat(phase + endPhase, 1.2f) - .13f * i) / .72f);
                    if (t <= 0f || t >= 1f) continue;
                    float spread = 12f * t + 164f * t * t, half = height * thickness / 2f + spread;
                    cv.Alpha = outline * emphasis * (1f - t) * .42f;
                    cv.StrokeRect(left, -half, shown + spread, 2f * half, radius + spread, i == 1 ? Mint : Green, 1f + 2f * t);
                }
                cv.Alpha = outline;
            }

            cv.Save();
            cv.Scale(1f, thickness);
            float solid3D = extrude * (1f - roll); // head-on there is no side to see
            float slab = (18f + 46f * d) * solid3D + 80f * Mathf.Max(0f, popZ); // thickens as it leaps out
            cv.Slab(left, top, shown, height, radius, slab, Black, Side);
            cv.StrokeRect(left, top, shown, height, radius, Glow(Green, 1.1f + .7f * emphasis), 3f + emphasis);
            float fillWidth = boundary - left - inset;
            if (fillWidth > 0f)
            {
                float r = Mathf.Max(0f, radius - inset);
                // Round off the end of the fill once it reaches into the cap.
                float gap = inside * remaining, full = Clamp(r - gap, 0f, r);
                float raise = 7f * solid3D;
                cv.Translate(0f, 0f, -raise);
                if (shaft > 0f) HammerLiquid(left + inset, boundary, top + inset, height - 2f * inset, r, shaft);
                else cv.Slab(left + inset, top + inset, fillWidth, height - 2f * inset, r, full, full, r, raise, Glow(Green, 1.3f), Side);
                if (emphasis > 0f)
                {
                    cv.Alpha *= emphasis * Clamp(1f - 3.5f * full / Mathf.Max(r, 1f)); // it is square
                    var clear = Mint;
                    clear.a = 0f;
                    float shine = Mathf.Min(112f, fillWidth); // never past the start of a short fill
                    cv.GradientRect(boundary - shine, top + inset, shine, height - 2f * inset, clear, Paper);
                    cv.Line(boundary, top + inset, boundary, -top - inset, Mint, 5f);
                }
            }
            cv.Restore();

            // As the camera follows the filled edge, minor divisions become major ones.
            if (opened > 0f && shaft < 1f)
            {
                cv.Save();
                cv.Alpha *= opened * (1f - roll) * (1f - shaft);
                float bse = -top * thickness + 5f;
                float spacing = inside * (1f + 9f * p) / 10f;
                Divisions(spacing, 1f - p, 12f, end - inset, left, bse, emphasis);
                Divisions(spacing / 10f, p, 12f, end - inset, left, bse, emphasis);
                if (p > 0f && bridge == null)
                {
                    float wave = Mathf.Sin(Mathf.PI * p);
                    cv.Alpha *= wave;
                    for (int i = 0; i < 14; i++)
                    {
                        float x = end - ((p * 1.3f + i * .317f) % 1f) * length;
                        float y = (i % 2 == 1 ? 1f : -1f) * (height / 2f + 32f + (i * 17) % 52);
                        cv.Line(x, y, x - (22f + i * 5f) * wave, y, Green, 2f);
                    }
                }
                cv.Restore();
            }
            cv.Restore();
        }

        void Divisions(float step, float alpha, float size, float from, float to, float bse, float emphasis)
        {
            if (alpha <= 0f || step < 1f) return;
            cv.Save();
            cv.Alpha *= alpha;
            for (float x = from; x >= to; x -= step)
                cv.Line(x, bse, x, bse + size * (1f + emphasis * Sin(x * .05f + 7f * fx.dive)), Green, 1.8f);
            cv.Restore();
        }

        // ------------------------------------------------------------------ 1: rope

        float pull;
        class Cord { public float stretch, y, gripTime = -1f; }
        readonly Cord cord = new Cord();
        const float Slack = 122f, TakeUp = 20f;
        readonly List<Vector2> ropePoints = new List<Vector2>(40);

        // The rope starts at the leading edge of the inset, 790-unit fill.
        float Edge() => 790f * pull - 395f;

        Vector2 CordPoint(float t)
        {
            float bend = 1f - cord.stretch;
            float wave = -Mathf.Sin(t * Tau) * (16f + 2f * Mathf.Sin(time * 5f)) + t * 4f * Mathf.Sin(time * 4f - 3f * t);
            return new Vector2(Edge() + t * (Slack + TakeUp * cord.stretch), cord.y * t + wave * bend);
        }

        bool NearCord(float x, float y)
        {
            if (Mathf.Abs(x - (Edge() + Slack + TakeUp * cord.stretch + 14f)) < 30f && Mathf.Abs(y) < 42f) return true; // the character
            float pad = Mathf.Max(18f, 14f / scale);
            for (int i = 0; i <= 18; i++)
            {
                var q = CordPoint(i / 18f);
                if (Mathf.Sqrt((q.x - x) * (q.x - x) + (q.y - y) * (q.y - y)) < pad) return true;
            }
            return false;
        }

        void Rope()
        {
            cv.Save();
            float snap = fx.separation;
            if (snap <= 0f)
            {
                DashedLine(316f, -64f, 316f, -28f, Green, 2f);
                DashedLine(316f, 28f, 316f, 64f, Green, 2f);
            }
            else
            {
                Ripple(Edge(), 0f, Clamp(snap * 3f), 92f);
                float kick = 1f - Mathf.Pow(1f - snap, 8f);
                cv.Translate(Edge() + 71f + 44f * kick + 20f * snap, cord.y / 2f - 620f * snap + 900f * snap * snap, -60f * kick);
                cv.Rotate(1.15f * kick + 4.8f * snap);
                cv.Rotate3D(0f, 70f * snap, 0f);
                cv.Translate(-Edge() - 71f, -cord.y / 2f);
            }
            cv.Translate(0f, 0f, -12f); // the cord floats just above the fill
            ropePoints.Clear();
            float curl = 1f - Mathf.Exp(-15f * snap);
            for (int i = 0; i <= 36; i++)
            {
                float t = i / 36f * (bridge != null && mode == "opening" ? fx.detail : 1f);
                var q = CordPoint(t);
                ropePoints.Add(new Vector2(q.x + curl * (.5f - t) * 24f, q.y + curl * 18f * Mathf.Sin(t * Tau - snap * 11f)));
            }
            cv.Stroke(ropePoints, Glow(Green, 1.25f), 14f - 4f * cord.stretch, true);
            cv.Restore();
            var hand = CordPoint(.96f);
            var far = CordPoint(.83f);
            float hx = hand.x + 21f, feet = 36f;
            float pullBack = cord.stretch;
            float stride = drag != null ? Sin(pull * 79f) : 0f;
            float bend = Clamp((hand.y - 1f) / 2f, -6f, 12f);
            cv.Save();
            cv.Translate(0f, 0f, -12f);
            if (snap <= 0f && hx < 227f) Chevrons(hx + 43f, 0f, 0f, 10f, Green);
            Hero(hx, feet, 72f, new Pose
            {
                dir = -1, lean = -4f - pullBack * 9f, crouch = 5f + bend, bounce = .69f, outline = 4f,
                stretch = -.14f * pullBack + .24f * Rebound((time - cord.gripTime) * 2.7f),
                run = Mathf.Abs(stride) * .65f, phase = pull * 79f,
                arms = new[] { 10f, -38f + bend, (hx - hand.x) / .72f, (hand.y - feet) / .72f, 27f, -58f + bend, (hx - far.x) / .72f, (far.y - feet) / .72f },
            });
            cv.Restore();
        }

        // ------------------------------------------------------------------ 2: blocks

        struct Piece { public int x, y; public Vector2Int[] cells; }
        static readonly List<Piece> pieces = BuildPieces();
        int placed;
        float block, fall;
        BeatSwing sway;
        bool aligned;

        static List<Piece> BuildPieces()
        {
            var list = new List<Piece>();
            for (int k = 0; k < 4; k++)
            {
                int y = 8 - 2 * k;
                if (k % 2 == 1)
                {
                    foreach (int x in new[] { 2, 0 })
                        list.Add(new Piece { x = x, y = y, cells = new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(0, -1), new Vector2Int(1, -1) } });
                }
                else
                {
                    list.Add(new Piece { x = 0, y = y, cells = new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), new Vector2Int(0, -1) } });
                    list.Add(new Piece { x = 1, y = y, cells = new[] { new Vector2Int(0, -1), new Vector2Int(1, -1), new Vector2Int(2, -1), new Vector2Int(2, 0) } });
                }
            }
            list.Add(new Piece { x = 0, y = 0, cells = new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), new Vector2Int(3, 0) } });
            return list;
        }

        void Tile(float x, float y, string style)
        {
            if (style == "ghost")
            {
                cv.Save();
                cv.Translate(0f, 0f, -1f);
                DashedLine(x + 2f, y + 2f, x + 38f, y + 2f, Mint, 2f, 5f, 4f);
                DashedLine(x + 38f, y + 2f, x + 38f, y + 38f, Mint, 2f, 5f, 4f);
                DashedLine(x + 38f, y + 38f, x + 2f, y + 38f, Mint, 2f, 5f, 4f);
                DashedLine(x + 2f, y + 38f, x + 2f, y + 2f, Mint, 2f, 5f, 4f);
                cv.Restore();
                return;
            }
            var c = style == "active" && !aligned ? Mint : Green;
            Block(x + 1f, y + 1f, 38f, 38f, 5f, 14f, style == "active" ? Glow(c, 1.15f) : c, Side);
        }

        // The character holds the next piece overhead and throws it in as the current one lands.
        void BlockHelper()
        {
            Piece? next = placed + 1 < pieces.Count ? pieces[placed + 1] : (Piece?)null;
            float t = Mathf.Pow(Mathf.Max(0f, fall), 1f / 3f), arc = 4f * t * (1f - t);
            float dip = BeatKick() * 3f + fx.impact * 9f, throwing = EaseOut(t * 3f);
            // On the reverse L, the left hand supports the raised row.
            float high = next.HasValue && System.Array.IndexOf(next.Value.cells, Vector2Int.zero) < 0 ? 22f * (1f - throwing) : 0f;
            const float cx = -136f;
            cv.Rect(cx - 43f, 95f, 86f, 5f, 2f, Green);
            Hero(cx, 94f, 94f, new Pose
            {
                lean = throwing * 9f, crouch = dip * .4f, bounce = .68f,
                stretch = .23f * Sin(t * Mathf.PI) - .19f * fx.impact,
                arms = !next.HasValue ? null : new[]
                {
                    -26f, -86f + dip - high * .63f, -19f + throwing * 43f, -116f + dip - high,
                    27f, -86f + dip, 19f + throwing * 27f, -116f + dip + throwing * 24f,
                },
            });
            if (!next.HasValue) return;
            int cols = 1;
            foreach (var cell in next.Value.cells) cols = Mathf.Max(cols, cell.x + 1);
            float size = 22f + 18f * t;
            float x = Mix(cx - cols * 11f, -80f, t), y = Mix(-15f + dip, -18f, t) - 78f * arc;
            cv.Save();
            cv.Translate(x + cols * size / 2f, y, -10f);
            cv.Rotate(-.23f * arc);
            foreach (var cell in next.Value.cells)
                Block((cell.x - cols / 2f) * size, cell.y * size - size, size - 1.7f, size - 1.7f, 4f, 8f, t > .45f ? Mint : Green, Side);
            cv.Restore();
        }

        void Board()
        {
            float u = unit / scale;
            cv.Save();
            cv.Scale(u, u, u);
            cv.Translate(-80f, -157f);
            for (int i = 0; i < 40; i++)
            {
                float s = 38f * Clamp(fx.detail * 2f - 1f + i / 39f);
                cv.Rect(i % 4 * 40f + 20f - s / 2f, Mathf.Floor(i / 4f) * 40f + 20f - s / 2f, s, s, 5f, Dark);
            }
            for (int i = 0; i <= Mathf.Min(placed, 8); i++)
            {
                var p = pieces[i];
                foreach (var cell in p.cells)
                    Tile((p.x + cell.x) * 40f, (p.y + cell.y + 1) * 40f, i == placed ? "ghost" : "set");
            }
            BlockHelper();
            if (placed < 9)
            {
                var p = pieces[placed];
                float x = block * 40f, y = -58f - 36f * (1f - fx.detail) + (58f + (p.y + 1) * 40f) * fall;
                if (aligned && fall <= 0f)
                    foreach (var cell in p.cells)
                        cv.Rect(x + cell.x * 40f, 0f, 40f, (p.y + cell.y + 1) * 40f, 0f, AlignGlow);
                if (fall > 0f)
                {
                    float baseAlpha = cv.Alpha;
                    for (int j = 1; j <= 4; j++)
                    {
                        cv.Alpha = baseAlpha * .38f / j;
                        foreach (var cell in p.cells) Tile(x + cell.x * 40f, y + cell.y * 40f - j * 38f * fall, "active");
                    }
                    cv.Alpha = baseAlpha;
                }
                foreach (var cell in p.cells) Tile(x + cell.x * 40f, y + cell.y * 40f, "active");
            }
            cv.Restore();
        }

        void Drop()
        {
            var piece = pieces[placed];
            bool ok = aligned;
            State("fall");
            if (ok) block = piece.x;
            Press((block * 40f - 28f) * unit / scale, -190f * unit / scale);
            synth.Note(490f, .16f, .06f, 120f);
            tw.Run(fallTag, .3f / rate, Ease.Power2In, v => fall = v, () =>
            {
                if (!ok) { Fail(); return; }
                synth.Note(150f + placed * 40f, .24f, .13f, 70f);
                tw.FromTo(fx, v => fx.impact = v, 1f, 0f, .34f / rate, Ease.ElasticOut(1f, .45f));
                float u = unit / scale;
                Burst((piece.x * 40f - 28f) * u, ((piece.y + 1) * 40f - 157f) * u);
                placed++;
                sway = default;
                fall = 0f;
                aligned = false;
                block = -2f;
                if (placed == 9) Finish();
                else State("drop");
            });
        }

        // ------------------------------------------------------------------ 3: lights

        readonly List<bool> bulbs = new List<bool> { true, true, true, true, true, true, true };

        void Toggle(int i)
        {
            for (int k = Mathf.Max(0, i - 1); k <= Mathf.Min(6, i + 1); k++) bulbs[k] = !bulbs[k];
        }

        static int LampIndex(float x)
        {
            int i = Mathf.RoundToInt((x + 342f) / 102f);
            return i >= 0 && i < 7 ? i : -1;
        }

        int lampTarget = 3;
        float lampStart = -36f, lampTime = -1f;

        void PrepareLamps()
        {
            lampTarget = 3;
            lampStart = -36f;
            lampTime = -1f;
            for (int i = 0; i < 7; i++) bulbs[i] = true;
            // Construct every puzzle by applying reversible moves to the solved row.
            var switches = new List<int>();
            if (round < 3) switches.AddRange(new[] { 0, 2, 3, 6 });
            else for (int i = 0; i < 7; i++) if (Random.value < .55f) switches.Add(i);
            if (switches.Count < 3) { switches.Clear(); switches.AddRange(new[] { 1, 3, 5 }); }
            foreach (var s in switches) Toggle(s);
        }

        void Lamps()
        {
            bool landing = bridge != null && mode == "opening", folding = bridge != null && mode == "change";
            for (int i = 0; i < 7; i++)
            {
                bool on = bulbs[i];
                bool selected = mode == "lights" && i == hover;
                float x = -342f + i * 102f, s = Mathf.Max(fx.detail, .001f);
                cv.Save();
                if (landing)
                {
                    cv.Translate(-36f + (x + 36f) * s, -103f * (1f - s));
                    cv.Scale(s, s, s);
                }
                else if (folding)
                {
                    cv.Translate(316f + (x - 316f) * s, -(70f + i * 9f) * Sin(s * Mathf.PI));
                    cv.Scale(s, s, s);
                }
                else cv.Translate(x, 0f);
                Block(-49f, -37f, 98f, 74f, 4f, 10f, on ? Glow(Green, 1.1f) : Dark, Side);
                if (selected)
                {
                    cv.Save();
                    cv.Translate(0f, 0f, -10.5f);
                    cv.StrokeRect(-44f, -32f, 88f, 64f, 4f, on ? Black : Green, 4f);
                    cv.Restore();
                }
                float lift = bridge != null ? 1f : Clamp(fx.detail * 1.6f - i * .1f);
                float kick = kicks[i];
                Ripple(0f, -103f, 1f - kick, 65f);
                cv.Translate(0f, -37f);
                cv.Scale(lift * (1f - .14f * kick), lift * (1f + .22f * kick), Mathf.Max(lift, .001f));
                cv.Translate(0f, 37f);
                cv.Line(0f, -37f, 0f, -66f, Green, 4f);
                float r = selected ? 36f : 31f;
                float bulge = r * .85f;
                if (on) cv.Dome(0f, -103f, r, bulge, Glow(Green, 1.5f), .55f);
                else cv.Dome(0f, -103f, r, bulge, new Color(.012f, .02f, .015f, 1f));
                cv.Arc(0f, -103f, r, 3f, Green);
                for (int j = 0; j < 3; j++) cv.Rect(-13f, -73f + j * 6f, 26f, 4f, 2f, Green);
                // Filament sits on the glass, in front of the dome.
                cv.Save();
                cv.Translate(0f, 0f, -bulge * .55f);
                for (int a = -1; a <= 1; a += 2) cv.Line(a * 5f, -71f, a * 11f, -105f, on ? Black : Green, 3f);
                cv.Line(-11f, -105f, 11f, -105f, on ? Black : Green, 2f);
                cv.Restore();
                if (on)
                    for (int j = -2; j <= 2; j++)
                    {
                        float a = j * .68f;
                        cv.Line(41f * Mathf.Sin(a), -103f - 41f * Mathf.Cos(a), 50f * Mathf.Sin(a), -103f - 50f * Mathf.Cos(a), Glow(Green, 1.3f), 3f);
                    }
                cv.Restore();
            }
            // The character runs under the pressed lamp and knocks its switch from below.
            float lx = -342f + lampTarget * 102f;
            float pos = lx + (lampStart - lx) * (1f - EaseOut((time - lampTime) * 6f));
            float up = 11f * kicks[lampTarget];
            cv.Line(lx, 60f, lx, 85f - up, Green, 3f);
            cv.Rect(lx - 12f, 83f - up, 24f, 6f, 3f, Mint);
            Hero(pos, 179f - up, 76f, new Pose
            {
                stretch = .27f * Rebound((time - lampTime) * 2.3f), dir = lx >= lampStart ? 1 : -1,
                run = Clamp(Mathf.Abs(pos - lx) / 45f), phase = time * 18f,
                arms = Mathf.Abs(pos - lx) < 20f ? new[] { -24f, -81f, -20f, -106f, 24f, -87f, 11f, -121f } : null,
            });
        }

        // ------------------------------------------------------------------ 4: arrows

        // Seven equal slots fill the first 90% of the visible interval.
        const int Cells = 7;
        const float KeyY = 204f;
        static float CellX(int i) => -395f + (i + .5f) * (790f * .9f / Cells);
        static float KeyX(int i) => (i - 1.5f) * 128f;
        readonly int[] rowKeys = new int[Cells];
        int rowLastKey;
        float rowPressed, rowMiss, rowHop, rowFrom;

        void PrepareRow()
        {
            rowLastKey = -1;
            rowPressed = rowMiss = rowHop = -1f;
            rowFrom = CellX(0);
            // Include each direction at least once, with a fresh order every time.
            for (int i = 0; i < Cells; i++) rowKeys[i] = i < 4 ? i : Random.Range(0, 4);
            for (int i = Cells - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (rowKeys[i], rowKeys[j]) = (rowKeys[j], rowKeys[i]);
            }
        }

        static int KeyAt(float x, float y)
        {
            if (Mathf.Abs(y - KeyY) > 56f) return -1;
            for (int i = 0; i < 4; i++) if (Mathf.Abs(x - KeyX(i)) <= 58f) return i;
            return -1;
        }

        float ArrowRunnerX() => Mix(rowFrom, CellX(Mathf.Min(placed, Cells - 1)), EaseOut((time - rowHop) * rate / .25f));

        void PressArrow(int dir)
        {
            rowLastKey = dir;
            rowPressed = time;
            if (dir != rowKeys[placed])
            {
                rowMiss = time;
                synth.Note(150f, .15f, .065f, 67f, 0f, Wave.Triangle);
                return;
            }
            rowFrom = ArrowRunnerX();
            int i = placed++;
            rowHop = time;
            rowMiss = -1f;
            Burst(CellX(i), 0f, 12);
            synth.Note(330f * Mathf.Pow(2f, i / 7f), .24f, .085f);
            Press(CellX(i), 0f);
            tw.Kill(kickTags[i]);
            tw.FromTo(kickTags[i], v => kicks[i] = v, 1f, 0f, .35f / rate, Ease.Power2Out);
            if (placed == Cells) Finish();
        }

        void DrawKeys()
        {
            for (int i = 0; i < 4; i++)
            {
                bool down = i == rowLastKey && time - rowPressed < .14f;
                float x = KeyX(i), press = down ? 4f : 12f;
                var color = down && rowMiss == rowPressed ? Coral : Green;
                bool match = i == rowKeys[placed];
                float size = match ? 27f + 3f * BeatKick() : 22f;
                cv.Save();
                cv.Translate(0f, 0f, -press);
                cv.Slab(x - 56f, KeyY - 50f, 112f, 100f, 14f, press, down ? color : Hex(match ? 0x083e1e : 0x031009), Hex(match ? 0x1d9d4a : 0x154026));
                cv.StrokeRect(x - 56f, KeyY - 50f, 112f, 100f, 14f, match || down ? color : Hex(0x21643a), 2f);
                ArrowIcon(i, x, KeyY, size, down ? Black : match ? Paper : Hex(0x7ac795));
                cv.Restore();
            }
        }

        void DrawRow()
        {
            float s = Mathf.Max(fx.detail, .001f);
            bool miss = time - rowMiss < .2f;
            float beatPulse = BeatKick();
            cv.Save();
            if (mode == "opening")
            {
                cv.Translate(CellX(0) * (1f - s), -88f * (1f - s));
                cv.Scale(s, s, s);
            }
            for (int i = 0; i < Cells; i++)
            {
                bool done = i < placed, active = i == placed;
                float hit = kicks[i];
                cv.Save();
                cv.Translate(CellX(i), 0f);
                if (active && miss) cv.Translate(6f * Sin((time - rowMiss) * 90f), 0f);
                if (done)
                {
                    Ripple(0f, 0f, 1f - hit, 74f);
                    FlashLines(0f, 0f, 1f - hit, 78f, Mint);
                    cv.Scale(1f + .09f * hit, 1f + .18f * hit);
                }
                var color = active && miss ? Coral : Mint;
                cv.Translate(0f, 0f, -8f);
                cv.Slab(-49f, -37f, 98f, 74f, 5f, 8f, done ? Glow(Green, 1.1f) : Hex(active ? 0x124728 : 0x062815), Side);
                if (active)
                {
                    cv.StrokeRect(-47f, -35f, 94f, 70f, 5f, color, 3f);
                    Brackets(0f, 0f, 105f + beatPulse * 5f, 89f + beatPulse * 5f, color, 12f);
                }
                ArrowIcon(rowKeys[i], 0f, 0f, active ? 22f + 3f * beatPulse : 17f, done ? Black : active ? Paper : Hex(0x59bb78));
                cv.Restore();
            }
            if (placed < Cells)
            {
                DrawKeys();
                float age = (time - rowHop) * rate, t = Clamp(age / .25f);
                float x = ArrowRunnerX(), hop = 4f * t * (1f - t);
                int dir = rowKeys[placed];
                float feet = -46f - 37f * hop;
                if (hop > 0f) Streaks(x - 18f, feet - 37f, 83f, 52f, Mint, time * 3f);
                float stretch = t < 1f ? LeapShape(t) : .33f * Rebound((age - .25f) / .36f);
                Hero(x, feet, 84f, new Pose
                {
                    run = miss ? 0f : 1f, phase = Mathf.PI * (1f - t), lean = miss ? -13f : 1f,
                    stretch = miss ? -.3f : stretch, bounce = .7f, color = miss ? Coral : Paper,
                });
                cv.Save();
                cv.Translate(x, (dir == 2 ? -231f : -211f) - 6f * beatPulse);
                cv.Rotate(ArrowAngle(dir));
                var tone = miss ? Coral : Green;
                if (dir != 2 || hop < .25f) Chevrons(42f, 0f, 0f, 13f, tone, 2);
                ArrowIcon(3, -4f, 0f, 30f + beatPulse * 2f, tone);
                cv.Restore();
            }
            if (placed == Cells) Hero(ArrowRunnerX(), -46f, 84f, new Pose { run = 1f });
            cv.Restore();
        }

        // ------------------------------------------------------------------ game over

        void RetryIcon()
        {
            cv.Save();
            cv.Translate(0f, 0f, -80f);
            cv.Alpha = fx.loss;
            cv.Rotate((1f - fx.loss) * Mathf.PI);
            cv.Arc(0f, 0f, 38f, 7f, Glow(Green, 1.3f), -Mathf.PI * .25f, Mathf.PI * 1.48f);
            cv.Triangle(new Vector2(-10f, -54f), new Vector2(15f, -38f), new Vector2(-10f, -22f), Glow(Green, 1.3f));
            cv.Restore();
        }
    }
}
