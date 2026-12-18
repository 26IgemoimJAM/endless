using System.Collections.Generic;
using UnityEngine;

namespace Endless.Game
{
    // Drawing and the three mini-games. Coordinates are the prototype's canvas units.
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
            cv.Save();
            ApplyBeat();
            cv.Alpha = 1f - fx.loss * .88f;
            if (stage == 2) cv.Translate(0f, 9f * fx.impact * unit / scale);
            DrawTrack();
            cv.Alpha *= fx.detail;
            if (fx.detail > 0f)
            {
                if (stage == 1) Rope();
                if (stage == 2) Board();
                if (stage == 3) Lamps();
                if (limit > 0f)
                {
                    float left = Clamp(1f - elapsed / limit);
                    float y = stage == 1 ? -102f : 108f;
                    cv.Line(-150f, y, 150f, y, TimerBack, 4f);
                    cv.Line(-150f, y, -150f + 300f * left, y, Glow(Green, 1.2f), 4f);
                }
            }
            cv.Restore();
            if (fx.loss > 0f && !RebootOnFail) RetryIcon();
            DrawShards();
            DrawSparks(dt);
            cv.Alpha = 1f;
        }

        // ------------------------------------------------------------------ the bar

        void DrawTrack()
        {
            float p = fx.dive, u = unit / scale;
            float Mix(float a, float b) => a + (b - a) * p;
            float v = Mix(fx.vertical, destination == 2 ? 1f : 0f);
            float opened = Mix(fx.open, 1f);
            float d = fx.depth * (1f - p);
            float length = (642f + 158f * opened) * (1f - v) + 410f * u * v;
            float height = (48f + 36f * opened) * (1f - v) + 170f * u * v;
            float radius = (4f + 38f * opened) * (1f - v) + 12f * u * v;
            float inset = 7f - 2f * opened;
            float inside = length - 2f * inset;
            float end = length / 2f, top = -height / 2f;
            float remaining = Mix(1f - fx.fill, destination == 1 ? .84f : 1f);
            float boundary = end - inset - inside * remaining;

            // Extend the already loaded portion out of view instead of drawing another bar.
            float reach = Mathf.Sqrt(w * w + h * h) / scale + length;
            float shown = length + Mathf.Min(reach, fx.open * reach + inside * 9f * p);
            float left = end - shown;

            cv.Save();
            ApplyIntroPop();
            cv.Translate(0f, 43f * u * v);
            cv.Rotate(-Mathf.PI / 2f * v - d * .18f);
            // The dive leans the bar into depth (the prototype faked this with a skew).
            if (d > 0f) cv.Rotate3D(-14f * d, 30f * d, 0f);

            float slab = (18f + 46f * d) * extrude + 80f * Mathf.Max(0f, popZ); // thickens as it leaps out
            cv.Slab(left, top, shown, height, radius, slab, Black, Side);
            cv.StrokeRect(left, top, shown, height, radius, Glow(Green, 1.1f), 3f);
            float fillWidth = boundary - left - inset;
            if (fillWidth > 0f)
            {
                float r = Mathf.Max(0f, radius - inset);
                float raise = 7f * extrude;
                cv.Save();
                cv.Translate(0f, 0f, -raise);
                cv.Slab(left + inset, top + inset, fillWidth, height - 2f * inset, r, 0f, 0f, r, raise, Glow(Green, 1.3f), Side);
                cv.Restore();
            }

            // As the camera follows the filled edge, minor divisions become major ones.
            if (opened > 0f)
            {
                cv.Save();
                cv.Alpha *= opened;
                float bse = -top + 5f;
                float spacing = inside * (1f + 9f * p) / 10f;
                Divisions(spacing, 1f - p, 12f, end - inset, left, bse);
                Divisions(spacing / 10f, p, 12f, end - inset, left, bse);
                if (p > 0f)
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

        void Divisions(float step, float alpha, float size, float from, float to, float bse)
        {
            if (alpha <= 0f || step < 1f) return;
            cv.Save();
            cv.Alpha *= alpha;
            for (float x = from; x >= to; x -= step)
                cv.Line(x, bse, x, bse + size, Green, 1.8f);
            cv.Restore();
        }

        // ------------------------------------------------------------------ 1: rope

        float pull;
        class Cord { public float stretch, y; }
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
                float t = i / 36f;
                var q = CordPoint(t);
                ropePoints.Add(new Vector2(q.x + curl * (.5f - t) * 24f, q.y + curl * 18f * Mathf.Sin(t * Tau - snap * 11f)));
            }
            cv.Polyline(ropePoints, Glow(Green, 1.25f), 14f - 4f * cord.stretch);
            cv.Restore();
        }

        // ------------------------------------------------------------------ 2: blocks

        struct Piece { public int x, y; public Vector2Int[] cells; }
        static readonly List<Piece> pieces = BuildPieces();
        int placed;
        float block, fall, phase;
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
            synth.Note(490f, .16f, .06f, 120f);
            tw.Run(fallTag, .3f / rate, Ease.Power2In, v => fall = v, () =>
            {
                if (!ok) { Fail(); return; }
                synth.Note(150f + placed * 40f, .24f, .13f, 70f);
                tw.FromTo(fx, v => fx.impact = v, 1f, 0f, .34f / rate, Ease.ElasticOut(1f, .45f));
                float u = unit / scale;
                Burst((piece.x * 40f - 28f) * u, ((piece.y + 1) * 40f - 157f) * u);
                placed++;
                phase = 0f;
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

        void Lamps()
        {
            for (int i = 0; i < 7; i++)
            {
                bool on = bulbs[i];
                bool selected = i == hover;
                float x = -342f + i * 102f;
                cv.Save();
                cv.Translate(x, 0f);
                Block(-49f, -37f, 98f, 74f, 4f, 10f, on ? Glow(Green, 1.1f) : Dark, Side);
                if (selected)
                {
                    cv.Save();
                    cv.Translate(0f, 0f, -10.5f);
                    cv.StrokeRect(-44f, -32f, 88f, 64f, 4f, on ? Black : Green, 4f);
                    cv.Restore();
                }
                float lift = Clamp(fx.detail * 1.6f - i * .1f);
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
                foreach (float a in new[] { -1f, 1f }) cv.Line(a * 5f, -71f, a * 11f, -105f, on ? Black : Green, 3f);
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
