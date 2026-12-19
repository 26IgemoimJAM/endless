using UnityEngine;

namespace Endless.Game
{
    public partial class EndlessGame
    {
        /// <summary>A lift carries the character up and down; swing while it is level with the next
        /// blocked cell to knock the block out of the upright shaft and let the liquid rise.</summary>
        class HammerGame : Mini
        {
            public const float X = 38f, Y = -17f, Length = 432f, Width = 124f, Inset = 5f;
            public const float Start = .065f, HeroX = -105f, HeroHeight = 84f;
            const int Blocks = 4;
            // The hammer lands a quarter of a beat after the press. The last blow is watched a little longer.
            const float End = .9f, Impact = .13f, Flow = .26f, Swing = .42f, LastSwing = .6f, HitWindow = 31f;
            const float Inside = Length - 2f * Inset, Cell = Inside * (End - Start) / Blocks;
            const float BlockWidth = Width - 2f * Inset - 4f, BlockHeight = Cell - 9f;
            static float Row(int i) => Y - Inside / 2f + Inside * Start + Cell * (i + .5f);
            public const float PatrolTop = Y - Inside / 2f + Inside * Start + Cell * .5f - Cell;
            const float PatrolBottom = Y - Inside / 2f + Inside * Start + Cell * (Blocks - .5f) + Cell;

            // Grip x/y, handle angle, torso lean, dip, then both elbow x/y pairs.
            static readonly float[] ready = { -39, -72, -1.05f, -3, 2, -34, -52, -9, -52 };
            static readonly float[] follow = { 51, -68, -.62f, 15, 1, 27, -56, 37, -69 };
            static readonly (float at, float[] pose)[] poses =
            {
                (0f, ready),
                (.057f, new[] { -48, -76, -1.13f, -13, 5, -38, -56, -17, -50 }),
                (.093f, new[] { -13, -52, .13f, -5, 6, -28, -52, 3, -50 }),
                (Impact, new[] { 42, -53, .02f, 16, 6, 21, -47, 30, -59 }),
                (.21f, follow),
                (.255f, follow),
                (.385f, ready),
            };

            static float[] SwingPose(float age)
            {
                for (int i = 1; i < poses.Length; i++)
                {
                    var (end, to) = poses[i];
                    if (age > end) continue;
                    var (start, from) = poses[i - 1];
                    float t = (age - start) / (end - start);
                    float eased = end == Impact ? Mathf.Pow(t, 1.35f) : t * t * (3f - 2f * t);
                    var pose = new float[from.Length];
                    for (int k = 0; k < pose.Length; k++) pose[k] = Mix(from[k], to[k], eased);
                    return pose;
                }
                return ready;
            }

            int cleared;
            float age = LastSwing, lift = PatrolTop, struckAt;
            bool aligned;
            // Swings one block up and down around the next one, level with it on the beat.
            BeatSwing sway;
            bool Swinging => age < (aligned && cleared >= Blocks - 1 ? LastSwing : Swing);

            public HammerGame(EndlessGame game) : base(game) { }

            static float Fill(int n) => n == Blocks ? End : Start + (End - Start) * n / Blocks;
            bool InReach => g.InTime(sway);

            public override void Down(float x, float y) => Strike();
            public override void Key(KeyCode k) { if (Accept(k)) Strike(); }

            void Strike()
            {
                if (Swinging || cleared == Blocks) return;
                aligned = InReach;
                age = 0f;
                struckAt = lift;
                g.Press(HeroX, lift);
            }

            public override void Update(float dt)
            {
                if (!sway.On) sway.Begin(g.HeardBeats);
                // A hit stops the lift level with the block; after a miss it just goes on.
                if (!Swinging || !aligned) lift = Row(cleared) + Cell * sway.At(g.HeardBeats);
                if (!Swinging) return;
                float last = age;
                age += dt;
                if (aligned) lift = Mix(struckAt, Row(cleared), Smooth(age / Impact));
                if (last < Impact && age >= Impact)
                {
                    if (aligned)
                    {
                        bool final = cleared == Blocks - 1;
                        g.Burst(X - Width / 2f, lift, final ? 62 : 16);
                        g.synth.Note(final ? 92f : 174f + cleared * 30f, final ? .32f : .18f, final ? .18f : .12f, 43f, 0f, Wave.Triangle);
                        if (final) g.synth.Note(698f, .23f, .075f, 1046f, .02f);
                    }
                    else g.synth.Note(124f, .12f, .07f, 76f, 0f, Wave.Triangle);
                }
                if (aligned)
                {
                    float fall = Clamp((age - Impact) / Flow), next = Fill(cleared + 1);
                    g.fx.fill = fall >= 1f ? next : Mix(Fill(cleared), next, fall * fall * (3f - 2f * fall));
                    g.fx.impact = 4f * fall * (1f - fall);
                }
                if (Swinging || !aligned) return;
                cleared++;
                aligned = false;
                age = LastSwing;
                // The far end of the next swing is right here, level with the gap just made.
                if (cleared == Blocks) g.Finish();
                else sway.Begin(g.HeardBeats);
            }

            void Obstacle(float px, float py, bool active, bool isReady = false, float bounce = 0f)
            {
                cv.Save();
                cv.Translate(px, py, -10f);
                // Taller and slimmer on the beat, within the gaps around it.
                cv.Scale(1f - .05f * bounce, 1f + .1f * bounce);
                cv.Slab(-BlockWidth / 2f, -BlockHeight / 2f, BlockWidth, BlockHeight, 7f, 10f, Hex(active ? 0x492328 : 0x28191c), Hex(0x6f3f42));
                cv.StrokeRect(-BlockWidth / 2f, -BlockHeight / 2f, BlockWidth, BlockHeight, 7f, isReady ? Mint : active ? Coral : Hex(0x6f3f42), (isReady ? 3.5f : active ? 2.5f : 1.5f) + 1.5f * Mathf.Max(0f, bounce));
                for (int side = -1; side <= 1; side += 2)
                    for (int e = -1; e <= 1; e += 2)
                        cv.Circle(side * (BlockWidth / 2f - 12f), e * (BlockHeight / 2f - 12f), 2.8f, Hex(active ? 0xff9c85 : 0x7f4b4a), 12);
                cv.MoveTo(-14f, -17f);
                cv.LineTo(-5f, -3f);
                cv.LineTo(6f, -9f);
                cv.LineTo(16f, 12f);
                cv.StrokePath(Hex(active ? 0xcf7465 : 0x6f3f42), 2f);
                cv.Restore();
            }

            void Tool(float x, float y, float angle)
            {
                cv.Save();
                cv.Translate(x, y, -9f); // in front of the body, under the hands
                cv.Rotate(angle);
                cv.Rect(-25f, -4f, 80f, 8f, 3f, Hex(0x738c83));
                cv.Rect(-22f, -3f, 75f, 2f, 1f, Hex(0xdaebe1));
                cv.Rect(-24f, -5f, 37f, 10f, 3f, Hex(0x405b51));
                for (int i = -18; i < 13; i += 6) cv.Line(i, -3f, i - 2f, 3f, Hex(0x769083), 1.5f);
                cv.Translate(54f, 0f);
                // Chamfered steel head with a separate facing edge and a lit rear bevel.
                Poly(Hex(0x8da69a), Hex(0x263b33), -11, -25, 9, -25, 15, -19, 15, 19, 9, 25, -11, 25, -16, 17, -12, 10, -12, -10, -16, -17);
                Poly(Hex(0xdce9df), null, -11, -23, 7, -23, 9, -16, -13, -16);
                Poly(Hex(0x526f62), null, 8, -23, 13, -18, 13, 18, 8, 23, 5, 16, 5, -16);
                cv.Rect(-9f, -12f, 10f, 24f, 3f, Hex(0xa7bfb2));
                cv.Restore();
            }

            void Poly(Color fill, Color? edge, params float[] xy)
            {
                cv.MoveTo(xy[0], xy[1]);
                for (int i = 2; i < xy.Length; i += 2) cv.LineTo(xy[i], xy[i + 1]);
                cv.FillPath(fill);
                if (edge.HasValue) cv.StrokePath(edge.Value, 2.5f, false, true);
            }

            void Trail()
            {
                float strength = Clamp((age - .076f) / .04f) * (1f - Clamp((age - .146f) / .087f));
                if (strength <= 0f) return;
                cv.Save();
                cv.Alpha *= strength;
                cv.ClipRect(-57f, -87f, 174f * Clamp((age - .07f) / .065f), 77f);
                cv.MoveTo(-52f, -65f);
                cv.BezierTo(-64f, -22f, 49f, -19f, 108f, -62f, 14);
                cv.BezierTo(50f, -34f, -53f, -35f, -52f, -65f, 14);
                cv.FillPath(HexA(0x77efa2, .35f));
                cv.MoveTo(-49f, -57f);
                cv.BezierTo(-49f, -32f, 53f, -28f, 108f, -62f, 14);
                cv.StrokePath(HexA(0xc1ffd4, .69f), 1.7f);
                cv.Restore();
            }

            void FinalImpact(float x, float y, float t)
            {
                if (t < 0f || t >= 1f) return;
                float spread = EaseOut(t), flash = 1f - Clamp(t / .43f);
                cv.Save();
                cv.Translate(x, y, -14f);
                if (flash > 0f)
                {
                    cv.Alpha *= .8f * flash;
                    var none = Green;
                    none.a = 0f;
                    cv.Radial(0f, 0f, (0f, Color.white), (30f, HexA(0x9dffb9, .6f)), (90f, HexA(0x70ff95, .2f)), (156f, none));
                    for (int i = 0; i < 20; i++)
                    {
                        float a = i * Tau / 20f, r = (i % 2 == 1 ? 13f : i % 4 == 0 ? 83f : 56f) * (1f + .38f * spread);
                        if (i == 0) cv.MoveTo(r, 0f);
                        else cv.LineTo(r * Cos(a), r * Sin(a));
                    }
                    cv.FillPath(Paper);
                }
                cv.Restore();
                g.Ripple(x, y, .1f + .9f * t, 116f);
                g.Ripple(x, y, Clamp((t - .1f) / .9f), 171f);
            }

            public override void Draw()
            {
                bool swinging = Swinging;
                bool hit = swinging && aligned && age >= Impact;
                bool isReady = g.mode == "hammer" && !swinging && cleared < Blocks && InReach;
                int row = Mathf.Min(cleared, Blocks - 1);
                float y = Row(row), flying = hit ? Clamp((age - Impact) / .27f) : 0f;
                bool final = hit && row == Blocks - 1;
                float level = lift, feet = level + 45f, rail = HeroX - 32f, wall = X - Width / 2f;

                for (int i = cleared + (hit ? 1 : 0); i < Blocks; i++) Obstacle(X, Row(i), i == cleared, isReady && i == cleared, g.BeatBounce());
                if (hit && flying < 1f)
                {
                    cv.Save();
                    cv.Alpha *= 1f - flying * flying;
                    float offset = (final ? 262f : 218f) * EaseOut(flying), drop = 22f * flying * flying;
                    for (int dy = -19; dy <= 19; dy += 19)
                    {
                        float back = X + offset - BlockWidth / 2f;
                        cv.Line(back - (final ? 93f : 64f) * (1f - flying), y + dy, back - 8f, y + dy + drop, final ? Mint : Hex(0xa7574b), final ? 3f : 2f);
                    }
                    cv.Translate(X + offset, y + drop, -30f * flying);
                    cv.Rotate(flying * (final ? .7f : .45f));
                    cv.Rotate3D(0f, 50f * flying);
                    Obstacle(0f, 0f, true);
                    cv.Restore();
                    if (!final) g.FlashLines(wall, level, flying, 48f, Coral);
                }

                cv.Line(rail, PatrolTop + 45f, rail, PatrolBottom + 45f, Hex(0x185134), 2f);
                cv.Line(rail - 6f, PatrolTop + 45f, rail - 6f, PatrolBottom + 45f, Hex(0x10321f), 2f);
                cv.Rect(HeroX - 42f, feet - 1f, 85f, 5f, 2f, isReady ? Glow(Green, 1.3f) : Hex(0x258851));
                if (cleared < Blocks && !hit)
                {
                    cv.Line(wall - 3f, y - HitWindow, wall - 3f, y + HitWindow, isReady ? Mint : Hex(0x9d6657), isReady ? 4f : 2f);
                    if (isReady) cv.Line(wall - 25f, level, wall - 8f, level, Mint, 2.5f);
                }
                var p = SwingPose(age);
                float gx = p[0], gy = p[1], dx = Cos(p[2]), dy2 = Sin(p[2]);
                var b = g.bridge;
                if (b == null || g.mode == "change" && b.at < .32f || g.mode == "opening" && b.at >= LandAt)
                {
                    cv.Save();
                    cv.Translate(HeroX, feet);
                    cv.Scale(HeroHeight / 100f, HeroHeight / 100f);
                    Trail();
                    Tool(gx, gy, p[2]);
                    cv.Restore();
                }
                // Both hand targets follow the handle as it sweeps across the waist.
                g.Hero(HeroX, feet, HeroHeight, new Pose
                {
                    lean = p[3], crouch = p[4], stance = 13f, outline = 3f, stretch = -.012f * p[4], bounce = .25f,
                    arms = new[] { p[5], p[6], gx - 8f * dx, gy - 8f * dy2, p[7], p[8], gx + 6f * dx, gy + 6f * dy2 },
                });
                if (final) FinalImpact(wall, level, (age - Impact) / (LastSwing - Impact));
            }
        }
    }
}
