using System.Collections.Generic;
using UnityEngine;

namespace Endless.Game
{
    // The pictogram character and the small graphic accents shared by all games (motion.js).
    // The figure uses a 100-unit standing height with the origin between its feet.
    public partial class EndlessGame
    {
        static Dictionary<int, Color> hexCache;
        /// <summary>sRGB hex colour in linear space.</summary>
        static Color Hex(int rgb)
        {
            hexCache ??= new Dictionary<int, Color>();
            if (hexCache.TryGetValue(rgb, out var c)) return c;
            return hexCache[rgb] = new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f).linear;
        }
        /// <summary>With an opacity meant for sRGB blending; linear blending reads brighter, so it is eased down.</summary>
        static Color HexA(int rgb, float alpha)
        {
            var c = Hex(rgb);
            c.a = Mathf.Pow(alpha, 1.33f);
            return c;
        }

        static float Mix(float a, float b, float t) => a + (b - a) * t;
        static float EaseOut(float t) => 1f - Mathf.Pow(1f - Clamp(t), 3f);
        static float Smooth(float v) { v = Clamp(v); return v * v * (3f - 2f * v); }
        static float Sq(float v) => v * v;
        static float Sin(float v) => Mathf.Sin(v);
        static float Cos(float v) => Mathf.Cos(v);

        /// <summary>1 on a beat, 0 half way to the next.</summary>
        /// <summary>A springy hop on each beat: up to 1 right on it, a little below 0 as it settles.</summary>
        float BeatBounce()
        {
            float p = BeatPhase;
            return p > .9f ? Sq((p - .9f) / .1f) : Mathf.Exp(-5f * p) * Cos(1.15f * Tau * p);
        }

        float BeatKick() => Mathf.Pow(.5f + .5f * Cos(BeatPhase * Tau), 4f);

        // A negative stretch compresses the body. The first rebound is strong, then each
        // oscillation decays to rest. Sampling by time also freezes it on pause.
        static float Rebound(float t) => t < 0f || t >= 1f ? 0f : -Cos(t * 3.5f * Mathf.PI) * Mathf.Pow(1f - t, 2.6f);
        static float LeapShape(float t)
        {
            float p = Clamp(t);
            return .36f * Sin(3f * Mathf.PI * p) - .18f * Cos(Tau * p);
        }
        static float BridgeStretch(float t)
        {
            if (t < .32f) return -.4f * EaseOut(t / .32f);
            if (t < 2f) return LeapShape((t - .32f) / 1.68f) + .23f * Rebound((t - .32f) / .58f);
            if (t < 3f) return LeapShape(t - 2f) + .27f * Rebound((t - 2f) / .64f);
            return .41f * Rebound(t - 3f);
        }

        class Pose
        {
            public int dir = 1;
            public Color color = Paper;
            public float run, phase, jump, lean, crouch, stance, outline, stretch, bounce = 1f;
            /// <summary>Elbow x/y and hand x/y of the back arm, then of the front arm.</summary>
            public float[] arms;
        }

        readonly Vector2[,] legs = new Vector2[2, 3], hands = new Vector2[2, 3];

        void Pictogram(float x, float y, float height, Pose pose, float bodyStretch)
        {
            float run = pose.run;
            float stride = Cos(pose.phase), lift = Sin(pose.phase);
            float stretch = Clamp(bodyStretch, -.42f, .4f);
            // Widen the silhouette as the spine shortens. Only the body deforms; grip points
            // and the foot that carries the weight stay put.
            float wide = Mathf.Pow(1f + stretch, -.74f), limbScale = Mathf.Sqrt(wide);
            float dip = pose.crouch + run * (3f * lift * lift - 2f);
            var hip = new Vector2(-pose.lean * .06f, -45f * (1f + stretch * .82f) + dip * .7f);
            var shoulder = new Vector2(pose.lean + run * 10f, -67f * (1f + stretch) + dip);
            float headX = shoulder.x + pose.lean * .34f + run * 5f;
            for (int i = 0; i < 2; i++)
            {
                int side = 2 * i - 1;
                float step = stride * side, forward = (step + 1f) / 2f;
                float swing = Mathf.Max(0f, -side * lift);
                legs[i, 0] = hip;
                legs[i, 1] = new Vector2(
                    Mix((10f + pose.stance * .52f) * side + pose.crouch * .65f, -4f + forward * 18f + 19f * swing, run) + side * (wide - 1f) * 13f,
                    Mix(-23f + pose.crouch * .48f, -22f - 6f * forward - 12f * swing, run) - 14f * stretch);
                legs[i, 2] = new Vector2(
                    Mix(side * (16f + pose.stance), step * 25f - 10f * swing, run),
                    -6f * limbScale - run * (Mathf.Max(0f, -step) * 15f + 14f * swing + pose.jump * 5f));
                hands[i, 0] = shoulder;
                if (pose.arms != null)
                {
                    float ex = pose.arms[4 * i], ey = pose.arms[4 * i + 1], hx = pose.arms[4 * i + 2], hy = pose.arms[4 * i + 3];
                    float overhead = Clamp((shoulder.y - hy - 16f) / 22f);
                    hands[i, 1] = new Vector2(ex * wide + side * overhead * 7f, ey - 28f * stretch);
                    hands[i, 2] = new Vector2(hx, hy);
                }
                else
                {
                    float swingArm = side * Cos(pose.phase - .33f), passing = 1f - Mathf.Abs(swingArm);
                    hands[i, 1] = new Vector2(shoulder.x + wide * Mix(side * 18f, -swingArm * 24f - 11f * passing, run),
                        shoulder.y + Mix(8f, 9f - 9f * swingArm + 7f * passing, run));
                    hands[i, 2] = new Vector2(shoulder.x + wide * Mix(side * 24f, 2f - swingArm * 36f + 15f * passing, run),
                        shoulder.y + Mix(27f, 18f - 9f * passing, run) + stretch * 18f);
                }
            }

            cv.Save();
            cv.Translate(x, y);
            cv.Scale(pose.dir * height / 100f, height / 100f);
            void Limb(Vector2[,] limb, int i, float width, bool leg, Color ink, float extra)
            {
                Vector2 s = limb[i, 0], b = limb[i, 1], e = limb[i, 2];
                // One smooth curve passes close to the bend; the ankle rolls into the rounded toe.
                cv.MoveTo(s.x, s.y);
                cv.BezierTo(Mix(s.x, b.x, .8f), Mix(s.y, b.y, .8f), b.x, b.y,
                    leg ? Mix(b.x, e.x, .82f) : e.x, leg ? Mix(b.y, e.y, .82f) : e.y, 10);
                if (leg) cv.QuadTo(e.x, e.y, e.x + 7f, e.y, 5);
                cv.StrokePath(ink, width * limbScale + extra, true);
            }
            void Paint(Color ink, float extra)
            {
                cv.BeginLayer(); // one layer, so a translucent figure is evenly see-through
                for (int i = 0; i < 2; i++) Limb(legs, i, 12f, true, ink, extra);
                for (int i = 0; i < 2; i++) Limb(hands, i, 9.8f, false, ink, extra);
                float radius = 11f * wide + extra / 2f, bottom = radius * .93f;
                cv.MoveTo(shoulder.x - radius, shoulder.y);
                cv.BezierTo(shoulder.x - radius, shoulder.y - 14f, shoulder.x + radius, shoulder.y - 14f, shoulder.x + radius, shoulder.y);
                cv.BezierTo(shoulder.x + radius, shoulder.y + 8f, hip.x + bottom, hip.y - 8f, hip.x + bottom, hip.y, 5);
                cv.BezierTo(hip.x + bottom, hip.y + 13f, hip.x - bottom, hip.y + 13f, hip.x - bottom, hip.y);
                cv.BezierTo(hip.x - bottom, hip.y - 8f, shoulder.x - radius, shoulder.y + 8f, shoulder.x - radius, shoulder.y, 5);
                cv.FillPath(ink);
                float ry = 9.6f * (1f + stretch * .42f);
                cv.Ellipse(headX, shoulder.y - 13f - ry, 9.6f * Mathf.Pow(wide, .46f) + extra / 2f, ry + extra / 2f, ink);
                cv.EndLayer();
            }
            if (pose.outline > 0f) Paint(Hex(0x001208), pose.outline);
            Paint(pose.color, 0f);
            cv.Restore();
        }

        /// <summary>Centre (x, y) and height (z) of the figure as last drawn, in stage coordinates.</summary>
        Vector3? heroSpot;

        // The next bridge takes off from the exact place and size of the last pose, including
        // board scaling.
        void Hero(float x, float y, float height, Pose pose = null)
        {
            pose ??= new Pose();
            float leap = bridge != null ? bridge.LeapTime(bridge.at) : 0f;
            if (bridge != null && (mode == "change" && leap >= .32f || mode == "opening" && bridge.at < LandAt)) return;
            if (bridge == null || leap <= .32f)
            {
                var spot = cv.Locate(x, y - height / 2f);
                spot.z *= height;
                heroSpot = spot;
                if (bridge != null) bridge.from = spot;
            }
            float breathe = .065f - .16f * BeatKick() + .035f * Sin(BeatPhase * Tau);
            float entry = mode == "opening" ? .31f * Rebound(fx.detail * .55f) : .31f * Rebound(elapsed * 3f + .55f);
            float stretch = bridge != null ? BridgeStretch(leap) : pose.stretch + (breathe + entry) * pose.bounce;
            cv.Save();
            cv.Translate(0f, 0f, -10f);
            if (bridge != null && mode == "opening") cv.Alpha *= Clamp((bridge.at - LandAt) / .16f);
            Pictogram(x, y, height, pose, stretch);
            cv.Restore();
        }

        // ------------------------------------------------------------------ accents

        void Chevrons(float x, float y, float angle, float size, Color color, int count = 3)
        {
            cv.Save();
            cv.Translate(x, y);
            cv.Rotate(angle);
            float alpha = cv.Alpha;
            for (int i = 0; i < count; i++)
            {
                cv.Alpha = alpha * (.24f + .76f * (.5f + .5f * Cos(BeatPhase * Tau - i * 1.25f)));
                cv.MoveTo(0f, -size);
                cv.LineTo(size, 0f);
                cv.LineTo(0f, size);
                cv.StrokePath(color, size * .42f);
                cv.Translate(size * 1.65f, 0f);
            }
            cv.Restore();
        }

        void Brackets(float x, float y, float width, float height, Color color, float arm = 10f)
        {
            for (int dx = -1; dx <= 1; dx += 2)
                for (int dy = -1; dy <= 1; dy += 2)
                {
                    float a = x + dx * width / 2f, b = y + dy * height / 2f;
                    cv.MoveTo(a - dx * arm, b);
                    cv.LineTo(a, b);
                    cv.LineTo(a, b - dy * arm);
                    cv.StrokePath(color, 3f);
                }
        }

        void FlashLines(float x, float y, float t, float r, Color color)
        {
            if (t <= 0f || t >= 1f) return;
            cv.Save();
            cv.Translate(x, y);
            cv.Alpha *= 1f - t * t;
            for (int i = 0; i < 12; i++)
            {
                cv.Rotate(Tau / 12f);
                float tip = r * (i % 2 == 1 ? .8f : 1.15f);
                cv.Line(0f, tip * EaseOut(t * .75f), 0f, tip * EaseOut(t + .2f), color, i % 2 == 1 ? 2f : 4f);
            }
            cv.Restore();
        }

        void Streaks(float x, float y, float width, float height, Color color, float t)
        {
            float alpha = cv.Alpha;
            for (int j = 0; j < 7; j++)
            {
                float p = Mathf.Repeat(j * .39f + t * (1f + j % 3 * .21f), 1f);
                float a = x - width * p, b = y + height * (j * 3 % 7 / 6f - .5f);
                cv.Alpha = alpha * .72f * Sin(p * Mathf.PI);
                cv.Line(a, b, a - width * .24f, b, color, j % 2 == 1 ? 1f : 2.5f);
            }
            cv.Alpha = alpha;
        }

        /// <summary>Direction: 0 left, 1 up, 2 down, 3 right.</summary>
        void ArrowIcon(int i, float x, float y, float size, Color color)
        {
            cv.Save();
            cv.Translate(x, y);
            cv.Rotate(ArrowAngle(i));
            cv.BeginLayer();
            cv.MoveTo(-size, 0f);
            cv.LineTo(size, 0f);
            cv.StrokePath(color, size * .31f, true);
            cv.MoveTo(.15f * size, -.85f * size);
            cv.LineTo(size, 0f);
            cv.LineTo(.15f * size, .85f * size);
            cv.StrokePath(color, size * .31f, true);
            cv.EndLayer();
            cv.Restore();
        }
        static float ArrowAngle(int i) => i == 0 ? Mathf.PI : i == 1 ? -Mathf.PI / 2f : i == 2 ? Mathf.PI / 2f : 0f;

        // ------------------------------------------------------------------ 3D faces

        readonly List<Vector2> facePoints = new List<Vector2>(64);

        void Face(IReadOnlyList<Vector3> points, Color? color, Color? edge = null, float width = 1f)
        {
            facePoints.Clear();
            for (int i = 0; i < points.Count; i++) facePoints.Add(points[i]);
            if (color.HasValue) cv.Fill(facePoints, color.Value);
            if (edge.HasValue) cv.Stroke(facePoints, edge.Value, width, false, true);
        }

        void StrokePoints(IReadOnlyList<Vector3> points, Color color, float width)
        {
            facePoints.Clear();
            for (int i = 0; i < points.Count; i++) facePoints.Add(points[i]);
            cv.Stroke(facePoints, color, width);
        }

        /// <summary>Positive when the corners run clockwise on screen, so the face looks at us.</summary>
        static float Facing(IReadOnlyList<Vector3> p)
        {
            float area = 0f;
            for (int i = 0; i < p.Count; i++)
            {
                var q = p[(i + 1) % p.Count];
                area += p[i].x * q.y - q.x * p[i].y;
            }
            return area;
        }
    }
}
