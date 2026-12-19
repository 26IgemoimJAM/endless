using UnityEngine;

namespace Endless.Game
{
    public partial class EndlessGame
    {
        /// <summary>A lift carries the character down past the blocks in an upright shaft. It is level with each of
        /// them on its beat, and the sizes of the blocks spell the rhythm: long, long, short-short-short.
        /// Knock them out to let the liquid run down; the lift comes back for those that were missed.</summary>
        class HammerGame : Mini
        {
            public const float X = 38f, Y = -17f, Length = 432f, Width = 124f, Inset = 5f;
            public const float Start = .065f, HeroX = -105f, HeroHeight = 84f;
            /// <summary>The rhythm: how tall each block is, and the beat of the phrase it is hit on.</summary>
            static readonly float[] sizes = { 2f, 2f, 1f, 1f, 1f }, times = { 0f, 1f, 2f, 2.5f, 3f };
            const int Blocks = 5;
            const float SizeSum = 7f;
            // Impact is the delay of a blow on a big block; the small ones take quicker swings (SmallPace).
            const float End = .9f, Impact = .13f, Flow = .24f, SmallPace = 1.55f, Fly = .27f, LastLook = .47f, MissLock = .3f;
            // How far off its beat a block can still be hit (s). The short notes are only .26 s apart.
            const float BigWindow = .12f, SmallWindow = .1f;
            const float Inside = Length - 2f * Inset, ShaftTop = Y - Inside / 2f + Inside * Start, Unit = Inside * (End - Start) / SizeSum;
            const float BlockWidth = Width - 2f * Inset - 4f, Approach = 1.5f * Unit;
            public const float PatrolTop = ShaftTop + Unit - Approach;
            const float PatrolBottom = ShaftTop + (SizeSum - .5f) * Unit + .4f * Unit;

            static bool Small(int i) => sizes[i] < 2f;
            static float Pace(int i) => i >= 0 && Small(i) ? SmallPace : 1f;
            /// <summary>Size units above the top edge of a block.</summary>
            static float Above(int i)
            {
                float sum = 0f;
                for (int k = 0; k < i; k++) sum += sizes[k];
                return sum;
            }
            static float Row(int i) => ShaftTop + Unit * (Above(i) + sizes[i] / 2f);
            static float Tall(int i) => Unit * sizes[i] - 9f;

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

            /// <summary>Seconds since each block was struck; below 0 while it is still in the way.</summary>
            readonly float[] struck = { -1f, -1f, -1f, -1f, -1f };
            /// <summary>The block of the current swing, or -1 for a swing at nothing.</summary>
            int target = -1;
            float age = 9f, sinceLaunch = 9f, lift = PatrolTop, struckAt, from = PatrolTop;
            // One pass down the shaft: the beat its phrase starts on, the first block it is for, and when it set off.
            double phrase, setOff;
            int head;
            bool moving;

            public HammerGame(EndlessGame game) : base(game) { }

            static float Launch(int i) => Impact / Pace(i);
            bool Gone(int i) => struck[i] >= Launch(i);
            int FirstLeft()
            {
                int i = 0;
                while (i < Blocks && struck[i] >= 0f) i++;
                return i;
            }
            static float Fill(int n) => n == Blocks ? End : Start + (End - Start) * Above(n) / SizeSum;

            /// <summary>Seconds from now until the beat of a block in this pass.</summary>
            float Until(int i) => (float)(phrase + times[i] - g.HeardBeats) * 60f / g.BeatBpm;
            static float Window(int i) => Small(i) ? SmallWindow : BigWindow;
            /// <summary>The next block that this pass can still hit, or -1.</summary>
            int Next()
            {
                if (moving)
                    for (int i = head; i < Blocks; i++) if (struck[i] < 0f && Until(i) > -Window(i)) return i;
                return -1;
            }
            bool InReach(int i) => i >= 0 && Until(i) < Window(i);

            /// <summary>Sets off for the first block that is left, to be there on its beat after at least so many beats.</summary>
            void SetOff(double wait)
            {
                int left = FirstLeft();
                if (left == Blocks) return;
                head = left;
                setOff = g.HeardBeats;
                from = lift;
                phrase = System.Math.Ceiling(setOff + wait - times[head]);
                moving = true;
            }

            /// <summary>Height of the lift at a beat of the phrase: level with every block right on its beat.</summary>
            float Path(float beat)
            {
                float ahead = times[head] - beat;
                if (ahead > 0f) return Row(head) - Approach * (1f - Mathf.Exp(-2f * Unit * ahead / Approach));
                for (int i = head + 1; i < Blocks; i++)
                    if (beat < times[i]) return Mix(Row(i - 1), Row(i), (beat - times[i - 1]) / (times[i] - times[i - 1]));
                float rest = .4f * Unit;
                return Row(Blocks - 1) + rest * (1f - Mathf.Exp(-2f * Unit * (beat - times[Blocks - 1]) / rest));
            }

            public override void Down(float x, float y) => Strike();
            public override void Key(KeyCode k) { if (Accept(k)) Strike(); }

            void Strike()
            {
                if (FirstLeft() == Blocks || target < 0 && age < MissLock) return;
                int next = Next();
                target = InReach(next) ? next : -1;
                age = 0f;
                struckAt = lift;
                if (target < 0) { g.grooveStreak = 0; return; }
                struck[target] = 0f;
                g.Press(HeroX, Row(target), grid: 2);
            }

            void Knock(int i)
            {
                sinceLaunch = 0f;
                bool final = FirstLeft() == Blocks;
                g.Burst(X - Width / 2f, Row(i), final ? 62 : Small(i) ? 11 : 18);
                g.synth.Note(final ? 92f : Small(i) ? 220f + i * 30f : 160f + i * 24f, final ? .32f : .18f, final ? .18f : .12f, 43f, 0f, Wave.Triangle);
                if (final) g.synth.Note(698f, .23f, .075f, 1046f, .02f);
            }

            public override void Update(float dt)
            {
                if (!moving) SetOff(.9);
                float last = age;
                age += dt;
                sinceLaunch += dt;
                if (target < 0 && last < Impact && age >= Impact) g.synth.Note(124f, .12f, .07f, 76f, 0f, Wave.Triangle);
                for (int i = 0; i < Blocks; i++)
                {
                    if (struck[i] < 0f) continue;
                    bool before = Gone(i);
                    struck[i] += dt;
                    if (!before && Gone(i)) Knock(i);
                }
                // Turn back as soon as nothing is left below.
                if (Next() < 0) SetOff(1.6);

                float span = (float)(phrase + times[head] - setOff);
                lift = Mix(from, Path((float)(g.HeardBeats - phrase)), Smooth(1.4f * (float)(g.HeardBeats - setOff) / span));
                if (target >= 0)
                {
                    // A hit holds the lift level with the block for the blow, then it catches up.
                    float t = age * Pace(target);
                    if (t < Impact) lift = Mix(struckAt, Row(target), Smooth(t / Impact));
                    else lift = Mix(Row(target), lift, Smooth((t - Impact) / .17f));
                }

                // The liquid runs down to the first block that is still there.
                int open = 0;
                while (open < Blocks && Gone(open)) open++;
                float fall = Clamp(sinceLaunch / Flow);
                g.fx.fill = Mix(g.fx.fill, Fill(open), 1f - Mathf.Exp(-16f * dt));
                g.fx.impact = 4f * fall * (1f - fall);
                if (open < Blocks || sinceLaunch < LastLook) return;
                g.fx.fill = End;
                g.Finish();
            }

            void Obstacle(float px, float py, float tall, bool active, bool isReady = false, float bounce = 0f)
            {
                cv.Save();
                cv.Translate(px, py, -10f);
                // Taller and slimmer on the beat, within the gaps around it.
                cv.Scale(1f - .05f * bounce, 1f + .08f * bounce);
                cv.Slab(-BlockWidth / 2f, -tall / 2f, BlockWidth, tall, 7f, 10f, Hex(active ? 0x492328 : 0x28191c), Hex(0x6f3f42));
                cv.StrokeRect(-BlockWidth / 2f, -tall / 2f, BlockWidth, tall, 7f, isReady ? Mint : active ? Coral : Hex(0x6f3f42), (isReady ? 3.5f : active ? 2.5f : 1.5f) + 1.5f * Mathf.Max(0f, bounce));
                for (int side = -1; side <= 1; side += 2)
                    for (int e = -1; e <= 1; e += 2)
                        cv.Circle(side * (BlockWidth / 2f - 12f), e * (tall / 2f - 12f), 2.8f, Hex(active ? 0xff9c85 : 0x7f4b4a), 12);
                float crack = Mathf.Min(1.2f, tall / 62f);
                cv.Scale(crack, crack);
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

            void Trail(float age)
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
                bool playing = g.mode == "hammer", over = FirstLeft() == Blocks;
                int next = playing ? Next() : FirstLeft();
                bool isReady = playing && InReach(next);
                float level = lift, feet = level + 45f, rail = HeroX - 32f, wall = X - Width / 2f, bounce = g.BeatBounce();
                int last = -1;
                for (int i = 0; i < Blocks; i++)
                {
                    if (struck[i] >= 0f && (last < 0 || struck[i] < struck[last])) last = i;
                    if (!Gone(i)) Obstacle(X, Row(i), Tall(i), i == next || struck[i] >= 0f, isReady && i == next, bounce);
                }
                for (int i = 0; i < Blocks; i++)
                {
                    float flying = Gone(i) ? (struck[i] - Launch(i)) / Fly : 1f;
                    if (flying >= 1f) continue;
                    bool final = over && i == last;
                    cv.Save();
                    cv.Alpha *= 1f - flying * flying;
                    float offset = (final ? 262f : 218f) * EaseOut(flying), drop = 22f * flying * flying, y = Row(i);
                    for (int e = -1; e <= 1; e++)
                    {
                        float back = X + offset - BlockWidth / 2f, dy = e * Mathf.Min(19f, Tall(i) * .32f);
                        cv.Line(back - (final ? 93f : 64f) * (1f - flying), y + dy, back - 8f, y + dy + drop, final ? Mint : Hex(0xa7574b), final ? 3f : 2f);
                    }
                    cv.Translate(X + offset, y + drop, -30f * flying);
                    cv.Rotate(flying * (final ? .7f : .45f));
                    cv.Rotate3D(0f, 50f * flying);
                    Obstacle(0f, 0f, Tall(i), true);
                    cv.Restore();
                    if (!final) g.FlashLines(wall, y, flying, 48f, Coral);
                }

                cv.Line(rail, PatrolTop + 45f, rail, PatrolBottom + 45f, Hex(0x185134), 2f);
                cv.Line(rail - 6f, PatrolTop + 45f, rail - 6f, PatrolBottom + 45f, Hex(0x10321f), 2f);
                cv.Rect(HeroX - 42f, feet - 1f, 85f, 5f, 2f, isReady ? Glow(Green, 1.3f) : Hex(0x258851));
                if (next >= 0 && next < Blocks)
                {
                    float mark = Tall(next) * .3f;
                    cv.Line(wall - 3f, Row(next) - mark, wall - 3f, Row(next) + mark, isReady ? Mint : Hex(0x9d6657), isReady ? 4f : 2f);
                    if (isReady) cv.Line(wall - 25f, level, wall - 8f, level, Mint, 2.5f);
                }
                float swing = age * Pace(target);
                var p = SwingPose(swing);
                float gx = p[0], gy = p[1], dx = Cos(p[2]), dy2 = Sin(p[2]);
                var b = g.bridge;
                if (b == null || g.mode == "change" && b.at < .32f || g.mode == "opening" && b.at >= LandAt)
                {
                    cv.Save();
                    cv.Translate(HeroX, feet);
                    cv.Scale(HeroHeight / 100f, HeroHeight / 100f);
                    Trail(swing);
                    Tool(gx, gy, p[2]);
                    cv.Restore();
                }
                // Both hand targets follow the handle as it sweeps across the waist.
                g.Hero(HeroX, feet, HeroHeight, new Pose
                {
                    lean = p[3], crouch = p[4], stance = 13f, outline = 3f, stretch = -.012f * p[4], bounce = .25f,
                    arms = new[] { p[5], p[6], gx - 8f * dx, gy - 8f * dy2, p[7], p[8], gx + 6f * dx, gy + 6f * dy2 },
                });
                if (over && last >= 0 && Gone(last)) FinalImpact(wall, Row(last), sinceLaunch / LastLook);
            }
        }
    }
}
