using System.Collections.Generic;
using UnityEngine;

namespace Endless.Game
{
    public partial class EndlessGame
    {
        /// <summary>A three-lane automatic run; the green gauge is towed along behind the runner.
        /// It projects its own world onto the play plane, so the camera looks straight at it.</summary>
        class RunnerGame : Mini
        {
            // A clean run takes about 13 seconds at any tempo, and each hit costs about two more.
            public const float Limit = 26f;
            const float CourseLength = 10400f, FirstObstacle = 1000f, WaveSpacing = 760f, CruiseSpeed = 760f, ProgressSpeed = 70f;
            const float Acceleration = 6.5f, LaneResponse = 16f, JumpSpeed = 455f, Gravity = 1360f, JumpClearance = 44f, CrouchMaxJump = 5f;
            const float HitFront = 40f, HitBack = 36f, FadeSeconds = .26f, LaneTolerance = .46f, Invulnerable = 1.15f, ShakeSeconds = .32f;
            const float KnockSeconds = .42f, KnockSpeed = -820f, KnockTarget = -120f, KnockAcceleration = 4.5f, HitPenalty = .065f;

            enum Kind { Low, High, Pillar }
            // Every wave leaves at least one lane free.
            static readonly (int lane, Kind kind)[][] waves =
            {
                new[] { (0, Kind.Low) },
                new[] { (-1, Kind.Pillar), (1, Kind.Pillar) },
                new[] { (0, Kind.High) },
                new[] { (-1, Kind.Low), (0, Kind.Low) },
                new[] { (1, Kind.Pillar) },
                new[] { (0, Kind.High), (1, Kind.High) },
                new[] { (-1, Kind.Pillar), (0, Kind.Pillar) },
                new[] { (1, Kind.Low) },
                new[] { (-1, Kind.Low), (1, Kind.High) },
                new[] { (0, Kind.Pillar) },
                new[] { (-1, Kind.Pillar), (0, Kind.High) },
                new[] { (1, Kind.Pillar) },
            };

            class Obstacle
            {
                public int lane;
                public Kind kind;
                public float z, fade, exitZ, exitSpeed;
                public bool passed;
            }
            class Swipe { public float x, y; public bool used, duck; }

            readonly List<Obstacle> obstacles = new List<Obstacle>();
            float dist, fillDist, x, towLane, height, vy, speed = CruiseSpeed, fold, immune, knock, shake;
            int lane;
            bool duck, done;
            /// <summary>A bar that turned upright leaves its green floor under the runner.</summary>
            bool entryFloor;
            Swipe swipe;

            public RunnerGame(EndlessGame game) : base(game)
            {
                for (int i = 0; i < waves.Length; i++)
                    foreach (var (l, kind) in waves[i])
                        obstacles.Add(new Obstacle { lane = l, kind = kind, z = FirstObstacle + i * WaveSpacing });
            }

            public override void Enter(string style) => entryFloor = style == "stand";

            bool WantsDuck => g.IsDown(KeyCode.DownArrow, KeyCode.S) || swipe != null && swipe.duck;
            void Jump()
            {
                if (height > 0f || WantsDuck) return;
                vy = JumpSpeed;
                OnBeat();
            }
            void Shift(int by)
            {
                int to = Mathf.Clamp(lane + by, -1, 1);
                if (to == lane) return;
                lane = to;
                OnBeat();
            }
            void Duck() { if (height <= CrouchMaxJump) OnBeat(); }
            /// <summary>A move that did something, timed against the music.</summary>
            void OnBeat()
            {
                var at = g.heroSpot ?? new Vector3(0f, 87f, 114f);
                g.Press(at.x, at.y, true);
            }

            public override void Key(KeyCode k)
            {
                if (k == KeyCode.LeftArrow || k == KeyCode.A) Shift(-1);
                if (k == KeyCode.RightArrow || k == KeyCode.D) Shift(1);
                if (k == KeyCode.DownArrow || k == KeyCode.S) Duck();
                if (Accept(k) || k == KeyCode.UpArrow || k == KeyCode.W) Jump();
            }

            public override void Down(float px, float py) => swipe = new Swipe { x = px, y = py };
            public override void Move(float px, float py)
            {
                if (swipe == null || swipe.used) return;
                float dx = px - swipe.x, dy = py - swipe.y;
                if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) < 32f) return;
                swipe.used = true;
                if (Mathf.Abs(dx) > Mathf.Abs(dy)) Key(dx < 0f ? KeyCode.LeftArrow : KeyCode.RightArrow);
                else if (dy > 0f) { swipe.duck = true; Duck(); }
                else Jump();
            }
            public override void Up()
            {
                if (swipe != null && !swipe.used) Jump();
                swipe = null;
            }

            // End collision checks immediately, but keep the pre-recoil view for the fade.
            void Retire(Obstacle o)
            {
                if (o.passed) return;
                o.passed = true;
                o.fade = 0f;
                o.exitZ = o.z - dist;
                o.exitSpeed = speed;
            }

            void Step(float dt)
            {
                foreach (var o in obstacles) if (o.passed && o.fade < 1f) o.fade = Mathf.Min(1f, o.fade + dt / FadeSeconds);
                immune = Mathf.Max(0f, immune - dt);
                shake = Mathf.Max(0f, shake - dt);
                knock = Mathf.Max(0f, knock - dt);
                x = Mix(x, lane, Mathf.Min(1f, LaneResponse * dt));
                // The gauge carries its weight through a lane change before catching up.
                towLane = Mix(towLane, x, 1f - Mathf.Exp(-5f * dt));
                if (vy != 0f || height > 0f)
                {
                    height += vy * dt - .5f * Gravity * dt * dt;
                    vy -= Gravity * dt;
                    if (height <= 0f) height = vy = 0f;
                }
                duck = WantsDuck && height <= CrouchMaxJump;
                fold = Mix(fold, duck ? 1f : 0f, Mathf.Min(1f, dt * 30f));
                float target = knock > 0f ? KnockTarget : CruiseSpeed + ProgressSpeed * dist / CourseLength;
                speed = Mix(speed, target, Mathf.Min(1f, dt * (knock > 0f ? KnockAcceleration : Acceleration)));
                dist = Clamp(dist + speed * dt, 0f, CourseLength);
                foreach (var o in obstacles)
                {
                    if (o.passed || speed < 0f || dist < o.z - HitFront) continue;
                    if (dist > o.z + HitBack) { Retire(o); continue; }
                    if (Mathf.Abs(o.lane - x) >= LaneTolerance) continue;
                    Retire(o);
                    if (immune > 0f || o.kind == Kind.Low && height > JumpClearance || o.kind == Kind.High && duck) continue;
                    foreach (var other in obstacles) if (other.z == o.z) Retire(other);
                    shake = ShakeSeconds;
                    immune = Invulnerable;
                    knock = KnockSeconds;
                    speed = KnockSpeed;
                    dist = Mathf.Max(0f, dist - CourseLength * HitPenalty);
                    break;
                }
                // Ease the displayed fill through acceleration and the distance penalty on impact.
                fillDist = Mix(fillDist, dist, 1f - Mathf.Exp(-10f * dt));
                if (fillDist >= 340f) entryFloor = false;
                g.fx.fill = .9f * dist / CourseLength;
                if (dist < CourseLength) return;
                done = true;
                g.Finish();
            }

            public override void Update(float dt)
            {
                if (g.contact == null) swipe = null;
                while (dt > 0f && !done)
                {
                    float h = Mathf.Min(dt, 1f / 120f);
                    Step(h);
                    dt -= h;
                }
            }

            // ---------------------------------------------------------------- projection

            const float Focal = 490f, Cam = 340f, Horizon = -114f, RoadHalf = 174f, Spacing = 116f, SurfaceY = 3f, Far = 3900f;
            float open, camX, near, nearK, farK, frontK;

            // World coordinates seen from a camera above and behind the runner. While the course
            // opens, every point starts on the bar that it grows out of.
            Vector3 Project(float wx, float wy, float wz)
            {
                float k = Focal / (Cam + wz);
                var p = new Vector3((wx - camX) * k, Horizon + (179f - wy) * k, k);
                if (open >= 1f) return p;
                Vector2 flat;
                if (entryFloor)
                    flat = new Vector2(wx * StandHalf / RoadHalf, k <= frontK
                        ? Mix(StandTop, StandFront, (k - farK) / (frontK - farK))
                        : Mix(StandFront, g.h / g.scale / 2f + 130f, (k - frontK) / (nearK - frontK)));
                else
                    // Interpolate in projected depth so lane markings stay on the road.
                    flat = new Vector2(wx * FlatCap / RoadHalf, 2f * FlatHalf * (k - farK) / (nearK - farK) - FlatHalf);
                return new Vector3(Mix(flat.x, p.x, open), Mix(flat.y, p.y, open), k);
            }
            Vector3 Ground(float wx, float wz) => Project(wx, 0f, wz);

            readonly Vector3[] quad = new Vector3[4];
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color fill, Color? edge = null, float width = 1f)
            {
                quad[0] = a; quad[1] = b; quad[2] = c; quad[3] = d;
                g.Face(quad, fill, edge, width);
            }
            void RoadStrip(float x0, float x1, float z0, float z1, Color color) => Quad(Ground(x0, z0), Ground(x1, z0), Ground(x1, z1), Ground(x0, z1), color);
            void Stroke(Vector3 a, Vector3 b, Color color, float size) => cv.Line(a.x, a.y, b.x, b.y, color, size);

            readonly List<Vector2> front = new List<Vector2>(32), behind = new List<Vector2>(32), curve = new List<Vector2>(16);

            public override void Render(in CourseView view)
            {
                float time = g.time;
                open = view.open;
                // Move the camera up to the start line at gameplay speed, without consuming distance.
                float travel = dist - view.lead * speed;
                float W = g.w / g.scale, H = g.h / g.scale;
                camX = x * 36f;
                // The raised gauge sits three units above the road, including on tall displays.
                near = -Cam + Mathf.Min(158f, (179f - SurfaceY) * Focal / (H / 2f - Horizon + 16f));
                nearK = Focal / (Cam + near);
                farK = Focal / (Cam + Far);
                frontK = Focal / (Cam - 58f);
                cv.Save();
                if (shake > 0f) cv.Translate(Sin(time * 92f) * shake * 23f, Cos(time * 65f) * shake * 14f);
                cv.Save();
                cv.Alpha *= open;
                cv.Rect(-W / 2f - 30f, -H / 2f - 30f, W + 60f, H + 60f, 0f, Black);
                cv.Radial(0f, Horizon, (0f, Hex(0x0c5633)), (120f, Hex(0x073820)), (239f, Hex(0x032014)), (340f, Hex(0x010b07)), (460f, Black));
                Scenery(travel);
                cv.Restore();
                Road(travel);
                FinishGate();
                Obstacles(travel);
                if (entryFloor || view.hero > 0f) Gauge(travel, view.hero);
                if (view.hero > 0f) Runner(travel, view.hero);
                cv.Restore();
            }

            static readonly Vector2[] gate = { new Vector2(-250, 0), new Vector2(-250, 242), new Vector2(-164, 326), new Vector2(164, 326), new Vector2(250, 242), new Vector2(250, 0) };

            // Concentric vanishing-point gates and passing light strips.
            void Scenery(float travel)
            {
                float flare = g.BeatKick();
                for (int i = 0; i < 42; i++)
                {
                    float z = 3400f - (i * 809f + travel + 3400f) % 3400f;
                    float sx = (i % 2 == 1 ? 1f : -1f) * (300f + i * 67 % 540), sy = 230f - i * 43 % 430;
                    Stroke(Project(sx, sy, z), Project(sx, sy, z + 180f), Hex(i % 4 != 0 ? 0x145c3a : 0x36a760), 1.5f);
                }
                for (int i = 6; i >= 0; i--)
                {
                    float z = i * 400f + 400f - (travel + 1600f) % 400f, k = Focal / (Cam + z);
                    for (int j = 1; j < gate.Length; j++)
                        Stroke(Project(gate[j - 1].x, gate[j - 1].y, z), Project(gate[j].x, gate[j].y, z), Hex(0x115234), Mathf.Max(1f, k * 3f));
                    for (int d = -1; d <= 1; d += 2)
                    {
                        Stroke(Project(d * 250f, 230f, z), Project(d * 250f, 145f, z), Glow(Green, 1.2f), 4f * k);
                        Stroke(Project(d * 248f, 244f, z), Project(d * 166f, 324f, z), Glow(Mint, 1f + flare), k * (2f + flare * 2f));
                    }
                }
            }

            void Road(float travel)
            {
                cv.Save();
                if (!entryFloor) cv.Alpha *= Smooth(open / .22f);
                var floor = Hex(0x03170e);
                if (entryFloor) floor.a = open;
                RoadStrip(-RoadHalf, RoadHalf, near, Far, floor);
                if (open < 1f)
                {
                    cv.Save();
                    cv.Alpha *= 1f - open;
                    Stroke(Ground(-RoadHalf, near), Ground(RoadHalf, near), Green, 3f);
                    Stroke(Ground(-RoadHalf, Far), Ground(RoadHalf, Far), Green, 3f);
                    cv.Restore();
                }
                cv.Save();
                cv.Alpha *= open;
                RoadStrip(x * Spacing - 57f, x * Spacing + 57f, near, Far, Hex(0x07311c));
                for (int i = 0; i < 41; i++)
                {
                    float z = near + i * 100f + 100f - (travel + 1600f) % 100f;
                    Stroke(Ground(-174f, z), Ground(174f, z), Hex(0x125533), 1f);
                    for (int d = -1; d <= 1; d += 2)
                    {
                        RoadStrip(d * 57f, d * 59f, z, z + 51f, Hex(0x80f8ab));
                        RoadStrip(d * 182f, d * 198f, z, z + 55f, Hex(i % 2 == 1 ? 0x146d40 : 0x3eff80));
                    }
                }
                cv.Restore();
                for (int d = -1; d <= 1; d += 2) Stroke(Ground(d * 174f, near), Ground(d * 174f, Far), Glow(Green, 1.2f), 3f);
                cv.Restore();
            }

            void FinishGate()
            {
                float goal = CourseLength - dist;
                if (goal >= 2200f || goal <= near) return;
                cv.Save();
                cv.Alpha *= Clamp((2200f - goal) / 500f) * open;
                for (int col = 0; col < 18; col++)
                    for (int row = 0; row < 3; row++)
                    {
                        float gx = -171f + col * 19f, z = goal + row * 19f;
                        RoadStrip(gx, gx + 19f, z, z + 19f, (row + col) % 2 == 1 ? Paper : Hex(0x0c5a31));
                    }
                for (int d = -1; d <= 1; d += 2)
                {
                    Stroke(Project(174f * d, 0f, goal), Project(174f * d, 265f, goal), Mint, 8f);
                    Stroke(Project(187f * d, 0f, goal), Project(187f * d, 265f, goal), Green, 3f);
                }
                Stroke(Project(-174f, 265f, goal), Project(174f, 265f, goal), Green, 9f);
                cv.Restore();
            }

            void Obstacles(float travel)
            {
                cv.Save();
                cv.Alpha *= Smooth((open - .44f) / .56f);
                // They hop on the beat. Only the picture does: what counts as a hit stays the same.
                float bounce = g.BeatBounce(), hop = 9f * Mathf.Max(0f, bounce), tall = 1f + .16f * bounce, half = 50f * (1f - .07f * bounce);
                for (int i = obstacles.Count - 1; i >= 0; i--)
                {
                    var o = obstacles[i];
                    if (o.fade >= 1f) continue;
                    // Ease forward at the approach speed, slowing before the camera plane.
                    float z = o.passed ? o.exitZ - o.exitSpeed * FadeSeconds * o.fade * (1f - .5f * o.fade) : o.z - travel;
                    if (z > 2850f || z <= -Cam + 1f) continue;
                    float ox = o.lane * Spacing;
                    bool low = o.kind == Kind.Low, high = o.kind == Kind.High;
                    float bottom = (high ? 47f : 0f) + hop, top = bottom + (low ? 39f : high ? 53f : 152f) * tall, l = ox - half, r = ox + half, k = Focal / (Cam + z);
                    cv.Save();
                    cv.Alpha *= Clamp((2850f - z) / 600f) * (1f - Smooth(o.fade));
                    RoadStrip(l, r, z, z + 65f, Hex(0x64271f));
                    if (high)
                    {
                        Stroke(Project(l, 0f, z), Project(l, bottom, z), Coral, k * 2f);
                        Stroke(Project(r, 0f, z), Project(r, bottom, z), Coral, k * 2f);
                    }
                    float side = ox > camX ? l : r;
                    Vector3 tl = Project(l, top, z), tr = Project(r, top, z);
                    Quad(Project(side, bottom, z), Project(side, top, z), Project(side, top, z + 62f), Project(side, bottom, z + 62f), Hex(0x742f2a), Coral);
                    Quad(tr, tl, Project(l, top, z + 62f), Project(r, top, z + 62f), Hex(0xffb298), Coral);
                    Quad(Project(l, bottom, z), Project(r, bottom, z), tr, tl, Hex(0x401714), Coral, Mathf.Max(1f, k * 2.6f));
                    var mid = Project(ox, (top + bottom) / 2f, z);
                    cv.Translate(mid.x, mid.y);
                    cv.Scale(k * half / 50f, k * tall);
                    if (low || high)
                        for (int a = -30; a <= 30; a += 30) g.ArrowIcon(low ? 1 : 2, a, 0f, 10f, Coral);
                    else
                    {
                        for (int j = -3; j <= 3; j++) cv.Line(-42f, j * 17f + 10f, 42f, j * 17f - 10f, Hex(0x81372b), 7f);
                        cv.Line(-16f, -16f, 16f, 16f, Paper, 6f);
                        cv.Line(-16f, 16f, 16f, -16f, Paper, 6f);
                    }
                    cv.Restore();
                }
                cv.Restore();
            }

            // ---------------------------------------------------------------- the towed gauge

            float bank, fillHalf, frontZ, phase;
            float FrontAt(float wx)
            {
                float side = wx / fillHalf;
                // The leading lane surges ahead and the far lane trails, without uncovering either rail.
                float swell = 29f * bank * (.74f * side + .26f * side * side * side);
                float ripple = (4f + 3f * Mathf.Abs(bank)) * Cos(side * 3.7f - phase * .42f);
                return frontZ + (swell + ripple) * (entryFloor ? open : 1f);
            }
            void SampleFront(List<Vector2> into, float back)
            {
                into.Clear();
                for (int i = 0; i <= 24; i++)
                {
                    float wx = Mix(-fillHalf, fillHalf, i / 24f);
                    into.Add(Project(wx, SurfaceY, FrontAt(wx) - back));
                }
            }

            void Gauge(float travel, float heroAlpha)
            {
                float tug = knock / KnockSeconds;
                phase = travel * .016f;
                cv.Save();
                if (!entryFloor) cv.Alpha *= heroAlpha;
                // Keep the green loading surface inside both road rails as the runner changes lanes.
                bank = Clamp(.78f * towLane + 1.48f * (x - towLane), -1f, 1f);
                float lag = Clamp((dist - fillDist) * .32f, 0f, 24f);
                fillHalf = entryFloor ? Mix(RoadHalf * 37f / 42f, RoadHalf - 3f, open) : RoadHalf - 3f;
                frontZ = -58f - lag + 14f * tug;
                float tailZ = entryFloor ? near : Mathf.Max(near, frontZ - Mathf.Max(16f + 38f * Mathf.Abs(bank), fillDist));
                SampleFront(front, 0f);
                behind.Clear();
                for (int i = 0; i <= 24; i++) behind.Add(Project(Mix(-fillHalf, fillHalf, i / 24f), SurfaceY, tailZ));
                cv.Ribbon(front, behind, _ => Glow(Green, 1.1f));
                if (entryFloor) cv.Alpha *= open;
                for (int d = -1; d <= 1; d += 2)
                    Stroke(Project(d * Spacing / 2f, SurfaceY, tailZ), Project(d * Spacing / 2f, SurfaceY, FrontAt(d * Spacing / 2f) - 6f), Hex(0x15944c), 1.5f);
                SampleFront(behind, 8f);
                var crest = HexA(0xa1ffc0, .38f);
                cv.Ribbon(front, behind, _ => crest);
                float flow = Mathf.Repeat(travel / 390f, 1f);
                float rippleDepth = 12f + flow * Mathf.Min(37f, Mathf.Max(0f, fillDist - 62f));
                cv.Save();
                cv.Alpha *= .3f * Sin(flow * Mathf.PI) * Clamp((fillDist - 65f) / 60f);
                for (int side = -1; side <= 1; side += 2)
                {
                    curve.Clear();
                    for (int i = 0; i < 7; i++)
                    {
                        float wx = side * (.14f + .11f * i) * fillHalf;
                        curve.Add(Project(wx, SurfaceY, Mathf.Max(tailZ, FrontAt(wx) - rippleDepth)));
                    }
                    cv.Stroke(curve, Mint, 1.5f);
                }
                cv.Restore();
                cv.Stroke(front, Mint, 2.5f);
                cv.Restore();
            }

            // ---------------------------------------------------------------- the runner, seen from behind

            void Curve(Vector3 a, Vector3 b, Vector3 c, Color color, float width)
            {
                cv.MoveTo(a.x, a.y);
                cv.QuadTo(b.x, b.y, c.x, c.y, 10);
                cv.StrokePath(color, width, true);
            }

            void Runner(float travel, float heroAlpha)
            {
                float tug = knock / KnockSeconds, wx = x * Spacing, towX = Spacing * .56f * towLane;
                cv.Save();
                cv.Alpha *= heroAlpha;
                // Start the shared leap in the actual finishing lane, even mid-jump.
                var spot = Project(wx, height, 0f);
                float tall = 114f - 50f * fold;
                g.heroSpot = new Vector3(spot.x, spot.y - tall / 2f, tall);
                if (done && g.bridge != null) g.bridge.from = g.heroSpot.Value;
                var shadow = Ground(wx, 0f);
                cv.Ellipse(shadow.x, shadow.y, 42f, 10f, Hex(0x001109));
                Vector3 Point(float dx, float y, float z) => Project(wx + dx, y + height, z);
                var ink = shake > 0f ? Coral : Paper;
                float lean = (lane - x) * 12f;
                bool airborne = height > 1f;
                float bob = airborne ? 0f : 1.8f * Cos(phase * 2f) * (1f - .65f * fold);
                float tension = airborne ? 0f : Cos(phase * 2f);
                float shoulderZ = 19f + 15f * fold - 12f * tug;
                Vector3 hip = Point(0f, 35f - 17f * fold + bob, 0f), neck = Point(lean, 54f - 26f * fold + bob, shoulderZ);

                for (int side = -1; side <= 1; side += 2)
                {
                    var hand = Point(lean + side * 24f, 32f - 14f * fold + bob * .7f, -14f - 5f * fold);
                    float anchorX = towX + side * 47f;
                    var anchor = Project(anchorX, SurfaceY, FrontAt(anchorX));
                    float slack = 6f + 22f * tug - 4.5f * side * bank - 1.15f * tension;
                    var mid = (anchor + hand) / 2f + new Vector3(0f, slack, 0f);
                    Curve(anchor, mid, hand, Hex(0x021a10), 8f);
                    Curve(anchor, mid, hand, Green, 4.5f);
                    Curve(anchor, mid, hand, Mint, 1.4f);
                    cv.Circle(anchor.x, anchor.y, 4f, Mint, 16);
                }
                for (int d = -1; d <= 1; d += 2)
                {
                    float cycle = Mathf.Repeat(phase / Tau + (d == 1 ? .5f : 0f), 1f);
                    bool planted = cycle < .58f;
                    float swing = Clamp((cycle - .58f) / .42f), stride = 1f - .36f * fold;
                    // The planted foot pushes straight back; the returning foot lifts through its swing.
                    float footZ = airborne ? d * 15f - 5f : stride * (planted ? Mix(30f, -32f, cycle / .58f) : Mix(-32f, 30f, Smooth(swing)));
                    float lift = airborne ? d == 1 ? 15f : 7f : stride * 17f * Sq(Sin(swing * Mathf.PI));
                    var foot = Point(d * 12f, 4f + lift, footZ);
                    var knee = Point(d * (13f + fold * 5f), 19f - 8f * fold + lift * .6f, footZ * .55f + 12f + lift * .25f);
                    var hand = Point(lean + d * 24f, 32f - 14f * fold + bob * .7f, -14f - 5f * fold);
                    var color = d < 0 ? Mint : ink;
                    Curve(hip, knee, foot, color, 13f);
                    var toe = Point(d * 12f, 4f + lift, footZ + 7f);
                    Curve(foot, (foot + toe) / 2f, toe, color, 9f);
                    Curve(neck, Point(lean + d * 30f, 44f - 21f * fold, 2f), hand, color, 11f);
                }
                Curve(hip, (hip + neck) / 2f, neck, ink, 26f + fold * 6f);
                var head = Point(lean, 72f - 35f * fold + bob, shoulderZ + 9f);
                cv.Circle(head.x, head.y, 12f, ink, 28);
                if (immune > 0f) g.Brackets(neck.x, neck.y, 84f, 135f, Mint);
                cv.Restore();
            }
        }
    }
}
