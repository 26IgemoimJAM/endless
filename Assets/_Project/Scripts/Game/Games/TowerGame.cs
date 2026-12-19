using System;
using System.Collections.Generic;
using UnityEngine;

namespace Endless.Game
{
    public partial class EndlessGame
    {
        /// <summary>Drag the orbiting cubes onto the bar to build a spiral stair around it, then climb
        /// it to fill the bar. Like the runner it projects its own world onto the play plane.</summary>
        class TowerGame : Mini
        {
            public const float Limit = 45f;
            /// <summary>The character waits on a small lift that follows the camera while building.</summary>
            public const float LiftY = 222f;
            // Each section covers a quarter turn around the round bar.
            const int Sections = 6, Steps = 5, Total = Sections * Steps;
            const float Radius = 112f, Top = 660f / .9f, Goal = 660f, StepDepth = 60f, StepRise = 22f, StepThick = 13f;
            const float BuildZoom = 1.3f, TurnResponse = 4.2f, HoldSeconds = .72f, PopDelay = .075f, PopSpeed = 4.5f;
            const float CubeHalf = 21f, GrabRadius = 50f, FollowResponse = 16f, FlySpeed = 3.8f;
            const float DropDistance = 130f, WallMargin = 24f;
            // Cubes and red blocks circle the bar in opposite directions. Heights are above eye level,
            // clear of the open steps, so a cube always has to be pulled down into place.
            const float OrbitSpeed = .7f, OrbitHurry = 2.4f, OrbitRadius = 285f;
            static readonly float[] cubeHeights = { 70f, 118f, 90f, 138f, 78f, 128f };
            // Red blocks keep to a wider ring, so they always pass in front of the cubes.
            const float ShieldRadius = 345f, ShieldAngle = .21f, ShieldDepth = 30f, ShieldHeight = 62f, CursorSpeed = 560f;
            // Steps per second. Every press adds ClimbPush and ClimbDrag wears it off again, so quick
            // tapping builds up speed. Holding only keeps the slow ClimbSpeed.
            const float ClimbPush = 3.4f, ClimbDrag = 1.6f, ClimbTop = 22f, ClimbSpeed = 3.6f, SettleSpeed = 2f;
            const float JoinSeconds = .5f, ZoomOutSpeed = .95f, PlayerHeight = 62f;
            const float Quarter = Mathf.PI / 2f;

            class Orbiter
            {
                public bool shield, front;
                public int id;
                public float angle, height, speed, bob, x, y, k, ox, oy, spin, tilt;
                // Flying into place.
                public float sx, sy, t;
            }

            enum Phase { Build, Ready, Climb }
            Phase phase;
            float clock, hold, yaw = TowerYaw(0), eye = StepRise * Steps / 2f + 40f, zoomOut, throwT, shake, climbed, speed, join, hurry = 1f;
            int built;
            bool done;
            readonly float[] since = new float[Total];
            readonly List<Orbiter> cubes = new List<Orbiter>(), shields = new List<Orbiter>();
            Orbiter grabbed, flying;
            bool byKey, cursorShown;
            Vector2 cursor = new Vector2(0f, -60f);

            public TowerGame(EndlessGame game) : base(game)
            {
                for (int i = 0; i < Total; i++) since[i] = float.PositiveInfinity;
                for (int i = 0; i < Sections; i++)
                    cubes.Add(new Orbiter { id = i, angle = i * Tau / Sections + .35f, height = cubeHeights[i], spin = i * .9f, tilt = i * .7f });
                shields.Add(new Orbiter { shield = true, height = 82f, angle = .5f, speed = -.95f });
                shields.Add(new Orbiter { shield = true, height = 122f, angle = 3.4f, speed = -.72f });
                Orbit(0f);
            }

            // ---------------------------------------------------------------- world

            // Section n faces the camera after n+1 quarter turns. Steps rise to the right.
            static float TowerYaw(int section) => Quarter * (section + 1);
            // Step -1 is the platform at the foot of the stair. Fractions lie between two steps.
            static float StepAngle(float i) => TowerYaw(0) + ((i + .5f) / Steps - .5f) * Quarter;
            // A point at this angle faces the camera when yaw is the same.
            static Vector3 BarPoint(float angle, float r, float y) => new Vector3(r * Sin(angle), y, -r * Cos(angle));
            static Vector3 StepCentre(float i) => BarPoint(StepAngle(i), Radius + StepDepth / 2f, (i + 1f) * StepRise);
            static Vector3 SectionCentre(int section) => BarPoint(TowerYaw(section), Radius + StepDepth / 2f, (section + .5f) * Steps * StepRise);

            enum Side3D { Top, Bottom, Inner, Outer, Right, Left }

            /// <summary>A slice of a ring around the bar; each projected face is handed over clockwise from outside.</summary>
            void RingFaces(in BarCamera camera, float mid, float half, float r, float R, float low, float y, Action<Side3D, Vector3[]> visit)
            {
                var cam = camera;
                float Turn(int i) => mid + half * (-1f + 2f * i / 3f);
                Vector3 At(int i, float radius, float height) => cam.Project(BarPoint(Turn(i), radius, height));
                void Band(Side3D side, float r0, float y0, float r1, float y1, bool reverse)
                {
                    var points = new Vector3[8];
                    for (int i = 0; i < 4; i++)
                    {
                        points[i] = At(reverse ? 3 - i : i, r0, y0);
                        points[4 + i] = At(reverse ? i : 3 - i, r1, y1);
                    }
                    visit(side, points);
                }
                Band(Side3D.Top, r, y, R, y, false);
                Band(Side3D.Bottom, r, low, R, low, true);
                Band(Side3D.Inner, r, y, r, low, true);
                Band(Side3D.Outer, R, y, R, low, false);
                visit(Side3D.Right, new[] { At(3, R, y), At(3, r, y), At(3, r, low), At(3, R, low) });
                visit(Side3D.Left, new[] { At(0, r, y), At(0, R, y), At(0, R, low), At(0, r, low) });
            }
            void StepFaces(in BarCamera camera, int i, float depth, Action<Side3D, Vector3[]> visit)
            {
                float y = (i + 1) * StepRise;
                RingFaces(camera, StepAngle(i), Quarter / Steps / 2f, Radius, Radius + depth, y - StepThick, y, visit);
            }
            void ShieldFaces(in BarCamera camera, Orbiter o, Action<Side3D, Vector3[]> visit) =>
                RingFaces(camera, o.angle, ShieldAngle, ShieldRadius - ShieldDepth / 2f, ShieldRadius + ShieldDepth / 2f,
                    eye + o.height - ShieldHeight / 2f, eye + o.height + ShieldHeight / 2f, visit);

            // ---------------------------------------------------------------- camera

            const float Lens = 760f, BarBottom = -4000f;

            /// <summary>A cylinder standing on the y axis, y up from the green part. Seen flat it is exactly
            /// the rectangle of the bar. The camera starts there, turns to the play yaw, and on the way out
            /// turns a quarter more and lies down with the goal on the 90% mark.</summary>
            struct BarCamera
            {
                public float yaw, solid, zoom, sx, sy, eye, eyeY, playZoom, cy, sn, cr, sr;
                /// <summary>Half the angle of the wall in sight: a right angle when flat, less up close.</summary>
                public float Limb(float r) => Mathf.Acos(r * solid / (Lens + Radius * solid));
                public Vector3 Project(Vector3 p)
                {
                    float k = Lens / (Lens + solid * (Radius - p.x * sn + p.z * cy));
                    float px = (p.x * cy + p.z * sn) * sx * k, py = eyeY + (eye - p.y) * sy * k;
                    return new Vector3(px * cr - py * sr, px * sr + py * cr, k * playZoom);
                }
            }

            BarCamera Camera(in CourseView view)
            {
                float zoomedOut = Smooth(zoomOut), fit = Clamp((g.h / g.scale - 120f) / (Top + 70f), .6f, 1.1f);
                float lookEye = Mix(eye, Top / 2f, zoomedOut), lookY = Mix(0f, -28f, zoomedOut), lookZoom = Mix(BuildZoom, fit, zoomedOut);
                bool leaving = view.phase == "exit";
                float enter = view.progress, exit = 1f - enter;
                var c = new BarCamera
                {
                    playZoom = lookZoom,
                    zoom = leaving ? 1f - Smooth((exit - .12f) / .6f) : Smooth((enter - .25f) / .75f),
                    solid = leaving ? 1f - Smooth((exit - .4f) / .35f) : Smooth(enter / .35f),
                    yaw = leaving ? yaw + Quarter * Smooth(exit / .72f) : yaw * Smooth((enter - .1f) / .75f),
                };
                float roll = leaving ? Quarter * Smooth((exit - .45f) / .55f) : 0f;
                float along = leaving ? (FlatCap - FlatEdge) / (Top - Goal) : (StandFront - StandTop) / Top;
                c.sx = Mix((leaving ? FlatHalf : StandHalf) / Radius, lookZoom, c.zoom);
                c.sy = Mix(along, lookZoom, c.zoom);
                c.eye = Mix(leaving ? Goal - FlatEdge / along : 0f, lookEye, c.zoom);
                c.eyeY = Mix(leaving ? 0f : StandFront, lookY, c.zoom);
                c.cy = Cos(c.yaw);
                c.sn = Sin(c.yaw);
                c.cr = Cos(roll);
                c.sr = Sin(roll);
                return c;
            }
            static readonly CourseView playView = new CourseView { phase = "play", progress = 1f };
            BarCamera PlayCamera() => Camera(playView);

            /// <summary>Where something in orbit appears (x, y, scale).</summary>
            Vector3 OrbitSpot(in BarCamera camera, Orbiter o) => camera.Project(BarPoint(o.angle, o.shield ? ShieldRadius : OrbitRadius, eye + o.height + o.bob));
            static bool IsFront(in BarCamera camera, Orbiter o) => Cos(o.angle - camera.yaw) > 0f;

            // ---------------------------------------------------------------- play

            void Orbit(float dt)
            {
                var camera = PlayCamera();
                // Come round faster while every cube that is left hides behind the bar.
                bool waiting = cubes.Count > 0 && grabbed == null;
                foreach (var q in cubes) if (IsFront(camera, q)) waiting = false;
                hurry = Mix(hurry, waiting ? OrbitHurry : 1f, Mathf.Min(1f, 5f * dt));
                void Place(Orbiter o)
                {
                    var spot = OrbitSpot(camera, o);
                    o.x = spot.x + o.ox;
                    o.y = spot.y + o.oy;
                    o.k = spot.z;
                    o.front = IsFront(camera, o);
                }
                foreach (var o in shields)
                {
                    o.angle += o.speed * dt;
                    Place(o);
                }
                foreach (var q in cubes)
                {
                    q.spin += 1.9f * dt;
                    q.tilt += 1.15f * dt;
                    if (q == grabbed) continue;
                    q.angle += OrbitSpeed * hurry * dt;
                    q.bob = 9f * Sin(clock * 1.7f + q.id * 1.15f);
                    float ease = Mathf.Exp(-7f * dt);
                    q.ox *= ease;
                    q.oy *= ease;
                    Place(q);
                }
            }

            // A red block covers every cube it passes. Nothing behind the bar counts.
            Orbiter Pick(float x, float y)
            {
                var camera = PlayCamera();
                foreach (var o in shields)
                {
                    if (!o.front) continue;
                    Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
                    ShieldFaces(camera, o, (_, points) =>
                    {
                        foreach (var p in points)
                        {
                            min = Vector2.Min(min, p);
                            max = Vector2.Max(max, p);
                        }
                    });
                    if (x > min.x - 4f && x < max.x + 4f && y > min.y - 4f && y < max.y + 4f) return o;
                }
                Orbiter best = null;
                float distance = Mathf.Max(GrabRadius, 26f / g.scale);
                foreach (var q in cubes)
                {
                    float d = new Vector2(q.x - x, q.y - y).magnitude;
                    if (!q.front || d >= distance) continue;
                    best = q;
                    distance = d;
                }
                return best;
            }

            void Grab(float x, float y)
            {
                if (phase != Phase.Build || grabbed != null || flying != null || hold > 0f) return;
                throwT = 1f;
                var hit = Pick(x, y);
                if (hit != null && hit.shield)
                {
                    shake = .28f;
                    g.Burst(x, y, 12);
                    g.synth.Note(150f, .2f, .09f, 60f, 0f, Wave.Triangle);
                    return;
                }
                grabbed = hit;
                g.synth.Note(hit != null ? 270f : 190f, .12f, .06f, hit != null ? 540f : 150f);
            }

            /// <summary>Whether a cube let go here goes into place.</summary>
            bool Lands(Vector2 at, Vector2 slot) =>
                (at - slot).magnitude < DropDistance || Mathf.Abs(at.x) < (Radius * BuildZoom + WallMargin) * 1.2f && Mathf.Abs(at.y - slot.y) < DropDistance;
            // The cube trails behind the pointer, so either of them may be there.
            bool Landing(Vector2 slot) => Lands(new Vector2(grabbed.x, grabbed.y), slot) || Lands(cursor, slot);

            void Drop(bool near)
            {
                var cube = grabbed;
                grabbed = null;
                byKey = false;
                if (!near)
                {
                    // Glide back to the orbit from wherever it was let go.
                    var spot = OrbitSpot(PlayCamera(), cube);
                    cube.ox = cube.x - spot.x;
                    cube.oy = cube.y - spot.y;
                    return;
                }
                // Letting go is what is timed against the music.
                g.Press(cube.x, cube.y);
                cubes.Remove(cube);
                flying = cube;
                cube.sx = cube.x;
                cube.sy = cube.y;
                cube.t = 0f;
            }

            void ClimbPress()
            {
                if (phase == Phase.Ready) phase = Phase.Climb;
                if (phase != Phase.Climb) return;
                speed = Mathf.Min(ClimbTop, speed + ClimbPush);
                var spot = g.heroSpot ?? Vector3.zero;
                g.Press(spot.x, spot.y);
                // Rounded to a few pitches: the synth renders and keeps one clip per note.
                float pitch = Mathf.Pow(2f, Mathf.Round(speed / ClimbTop * 12f) / 12f);
                g.synth.Note(220f * pitch, .1f, .05f, 330f * pitch);
            }

            void Build(float dt)
            {
                float hx = g.Horizontal(), vy = g.Vertical();
                if (g.contact != null)
                {
                    cursor = new Vector2(g.contact.x, g.contact.y);
                    cursorShown = false;
                }
                else if (hx != 0f || vy != 0f)
                {
                    cursorShown = true;
                    cursor = new Vector2(Clamp(cursor.x + hx * CursorSpeed * dt, -470f, 470f), Clamp(cursor.y + vy * CursorSpeed * dt, -270f, 210f));
                }
                var slot = PlayCamera().Project(SectionCentre(Mathf.Min(built, Sections - 1)));
                if (grabbed != null)
                {
                    float follow = Mathf.Min(1f, FollowResponse * dt);
                    grabbed.x = Mix(grabbed.x, cursor.x, follow);
                    grabbed.y = Mix(grabbed.y, cursor.y, follow);
                    grabbed.k = Mix(grabbed.k, BuildZoom * 1.1f, follow);
                    // It stays in hand until the button is let go (or the key pressed again).
                    if (g.contact == null && !byKey) Drop(Landing(slot));
                }
                if (flying != null)
                {
                    var f = flying;
                    f.t = Mathf.Min(1f, f.t + FlySpeed * dt);
                    float e = Smooth(f.t);
                    f.x = Mix(f.sx, slot.x, e);
                    f.y = Mix(f.sy, slot.y, e) - 34f * Sin(Mathf.PI * e);
                    if (f.t < 1f) return;
                    for (int k = 0; k < Steps; k++) since[built * Steps + k] = clock + k * PopDelay;
                    flying = null;
                    built++;
                    hold = HoldSeconds;
                    g.Burst(slot.x, slot.y, 22);
                    g.synth.Note(330f * Mathf.Pow(2f, built / 6f), .26f, .09f);
                }
                else if (hold > 0f)
                {
                    // Stay on the new steps for a moment, then turn to the next side.
                    hold = Mathf.Max(0f, hold - dt);
                    if (hold > 0f) return;
                    if (built == Sections) phase = Phase.Ready;
                    g.synth.Note(196f, .3f, .05f, 392f);
                }
            }

            void Ascend(float dt)
            {
                zoomOut = Mathf.Min(1f, zoomOut + ZoomOutSpeed * dt);
                join = Mathf.Min(1f, join + dt / JoinSeconds);
                if (join < 1f) return;
                speed *= Mathf.Exp(-ClimbDrag * dt);
                if (g.contact != null || g.IsDown(KeyCode.Space, KeyCode.Return) || g.IsDown(KeyCode.UpArrow, KeyCode.W)) speed = Mathf.Max(speed, ClimbSpeed);
                // Too slow for another step: finish the one in progress and stand on it.
                float end = speed < SettleSpeed ? Mathf.Ceil(climbed) : Total;
                int before = Mathf.FloorToInt(climbed + .08f);
                climbed = Mathf.Min(end, climbed + Mathf.Max(speed, SettleSpeed) * Mathf.Sqrt(g.rate) * dt);
                int now = Mathf.FloorToInt(climbed + .08f);
                if (now > before) g.synth.Note(262f * Mathf.Pow(2f, now / (float)Steps / 3f), .12f, .05f);
                if (climbed < Total) return;
                done = true;
                g.Finish();
            }

            void Step(float dt)
            {
                clock += dt;
                shake = Mathf.Max(0f, shake - dt);
                throwT = Mathf.Max(0f, throwT - 6f * dt);
                Orbit(dt);
                if (phase == Phase.Build) Build(dt);
                if (phase == Phase.Climb) Ascend(dt);
                // Building faces the open section. The climb follows the character, a full lap later.
                bool building = phase == Phase.Build;
                int level = building ? built - (hold > 0f ? 1 : 0) : 0;
                float facing = building ? TowerYaw(level) : StepAngle(climbed - 1f) + Tau;
                // Turn faster with the character, so a sprint stays on our side of the bar.
                float turn = 1f - Mathf.Exp(-(TurnResponse + .7f * speed) * dt);
                yaw = Mix(yaw, facing, turn);
                eye = Mix(eye, (level + .5f) * Steps * StepRise + 40f, turn);
                g.fx.fill = .9f * (.4f * built / Sections + .6f * climbed / Total);
            }

            public override void Update(float dt)
            {
                while (dt > 0f && !done)
                {
                    float h = Mathf.Min(dt, 1f / 120f);
                    Step(h);
                    dt -= h;
                }
            }

            public override void Down(float x, float y)
            {
                cursor = new Vector2(x, y);
                cursorShown = false;
                if (grabbed != null && byKey) { byKey = false; return; }
                if (phase == Phase.Build) Grab(x, y);
                else ClimbPress();
            }

            public override void Key(KeyCode k)
            {
                if (phase != Phase.Build)
                {
                    if (Accept(k) || k == KeyCode.UpArrow || k == KeyCode.W) ClimbPress();
                }
                else if (Accept(k))
                {
                    cursorShown = true;
                    // A second press lets go, wherever the cube is.
                    if (byKey) { byKey = false; return; }
                    Grab(cursor.x, cursor.y);
                    byKey = grabbed != null;
                }
            }

            // ---------------------------------------------------------------- the bar

            /// <summary>Part of a level circle, measured from the direction of the camera.</summary>
            static Vector3[] BarArc(in BarCamera camera, float r, float y, float from, float to, int count = 32)
            {
                var points = new Vector3[count + 1];
                for (int i = 0; i <= count; i++) points[i] = camera.Project(BarPoint(camera.yaw + Mix(from, to, i / (float)count), r, y));
                return points;
            }

            readonly List<Vector2> rimLine = new List<Vector2>(40), footLine = new List<Vector2>(40);

            /// <summary>The visible half of the wall below a height, with light falling from the left.</summary>
            Vector3[] BarBody(in BarCamera camera, float r, float y, Color color, float shade)
            {
                float edge = camera.Limb(r), solid = camera.solid;
                var rim = BarArc(camera, r, y, -edge, edge);
                Vector2 a = camera.Project(BarPoint(camera.yaw - edge, r, BarBottom)), b = camera.Project(BarPoint(camera.yaw + edge, r, BarBottom));
                rimLine.Clear();
                footLine.Clear();
                int n = rim.Length - 1;
                float Across(int i) => .5f + .5f * Sin(Mix(-edge, edge, i / (float)n)) / Sin(edge);
                for (int i = 0; i <= n; i++)
                {
                    rimLine.Add(rim[i]);
                    footLine.Add(Vector2.Lerp(a, b, Across(i)));
                }
                var dark = Hex(0x00160b);
                cv.Ribbon(rimLine, footLine, i =>
                {
                    float angle = Mathf.Asin(Mathf.Clamp(2f * Across(i) - 1f, -1f, 1f));
                    var c = Color.Lerp(color, dark, Mathf.Clamp01(shade * solid * (1f - Cos(angle + .45f))));
                    c.a = color.a;
                    return c;
                });
                return rim;
            }

            void BarWalls(in BarCamera camera)
            {
                g.Face(BarArc(camera, Radius, Top, 0f, Tau, 48), Black);
                BarBody(camera, Radius, Top, Black, 0f);
                if (camera.solid <= 0f) return;
                cv.Save();
                cv.Alpha *= camera.solid;
                BarBody(camera, Radius, Top, Hex(0x07301a), .62f);
                // Level rings and ribs on the far wall show through the open front.
                float edge = camera.Limb(Radius);
                for (int i = 1; i < 10; i++) g.StrokePoints(BarArc(camera, Radius, Top * i / 10f, edge, Tau - edge), Hex(0x0f4628), 1.5f);
                for (int i = 0; i < 12; i++)
                {
                    float angle = i * Tau / 12f;
                    if (Cos(angle - camera.yaw) > Cos(edge)) continue;
                    Vector3 a = camera.Project(BarPoint(angle, Radius, BarBottom)), b = camera.Project(BarPoint(angle, Radius, Top));
                    cv.Line(a.x, a.y, b.x, b.y, Hex(0x0f4628), 1.5f);
                }
                cv.Restore();
            }

            /// <summary>The filled part starts as the floor and reaches the goal by the time the bar leaves.</summary>
            void BarFill(in BarCamera camera, in CourseView view, float filled)
            {
                float level = view.phase == "exit" ? Mix(filled, Goal, Smooth((1f - view.progress) / .45f)) : filled;
                float r = Radius - Mix(5f / camera.sx, 5f, camera.solid);
                var rim = BarBody(camera, r, level, Glow(Green, 1.1f), .5f);
                if (camera.solid <= 0f) return;
                cv.Save();
                cv.Alpha *= camera.solid;
                var surface = BarArc(camera, r, level, 0f, Tau, 48);
                // Seen from above the circle runs the other way round than from below.
                if (Facing(surface) < 0f) g.Face(surface, Mint);
                g.StrokePoints(rim, Paper, 2f);
                cv.Restore();
            }

            /// <summary>The near edges become the frame of the loading bar.</summary>
            void BarFrame(in BarCamera camera)
            {
                float edge = camera.Limb(Radius);
                for (int d = -1; d <= 1; d += 2)
                {
                    Vector3 a = camera.Project(BarPoint(camera.yaw + d * edge, Radius, BarBottom)), b = camera.Project(BarPoint(camera.yaw + d * edge, Radius, Top));
                    cv.Line(a.x, a.y, b.x, b.y, Green, 3f);
                }
                g.StrokePoints(BarArc(camera, Radius, Top, 0f, Tau, 48), Green, 3f);
            }

            // ---------------------------------------------------------------- drawing

            static readonly int[,] boxCorners =
            {
                // x, y, z signs per corner: front, back, right, left, top, bottom; clockwise from outside.
                { -1, 1, -1, 1, 1, -1, 1, -1, -1, -1, -1, -1 }, { 1, 1, 1, -1, 1, 1, -1, -1, 1, 1, -1, 1 },
                { 1, 1, -1, 1, 1, 1, 1, -1, 1, 1, -1, -1 }, { -1, 1, 1, -1, 1, -1, -1, -1, -1, -1, -1, 1 },
                { -1, 1, 1, 1, 1, 1, 1, 1, -1, -1, 1, -1 }, { -1, -1, -1, 1, -1, -1, 1, -1, 1, -1, -1, 1 },
            };
            readonly Vector3[] boxFace = new Vector3[4];

            /// <summary>A spinning block in screen space, shaded like the steps. Tone: 0 plain, 1 far, 2 held.</summary>
            void Cube(float x, float y, float half, float spin, float tilt, int tone = 0)
            {
                float cy = Cos(spin), sy = Sin(spin), cx = Cos(tilt), sx = Sin(tilt);
                for (int f = 0; f < 6; f++)
                {
                    for (int i = 0; i < 4; i++)
                    {
                        float a = boxCorners[f, 3 * i] * half, b = boxCorners[f, 3 * i + 1] * half, d = boxCorners[f, 3 * i + 2] * half;
                        float u = a * cy + d * sy, v = -a * sy + d * cy, p = b * cx - v * sx, q = b * sx + v * cx, k = 320f / (320f + q);
                        boxFace[i] = new Vector3(x + u * k, y - p * k, 0f);
                    }
                    if (Facing(boxFace) <= 0f) continue;
                    bool end = f >= 4, side = f == 2 || f == 3;
                    if (tone == 1) g.Face(boxFace, Hex(end ? 0x146936 : side ? 0x083e1e : 0x0f5a2f), Hex(0x237f44), 1.5f);
                    else if (tone == 2) g.Face(boxFace, end ? Paper : Mint, Green, 2f);
                    else g.Face(boxFace, end ? Mint : side ? Hex(0x1d9d4a) : Green, Hex(0x0a4324), 2f);
                }
            }

            struct Platform { public int i; public float k, level, grow; public bool ahead; }
            readonly List<Platform> platforms = new List<Platform>();

            void DrawPlatform(BarCamera camera, Platform p, float open)
            {
                bool used = p.i < 0 || climbed >= p.i + 1 - .08f;
                // A little overshoot as each step slides out of the wall.
                float pop = open * (1f - Mathf.Pow(1f - p.grow, 3f) + .18f * Sin(Mathf.PI * p.grow));
                Color top, outer, side, edge;
                if (p.grow < 1f) (top, outer, side, edge) = (Paper, Mint, Green, Mint);
                else if (used) (top, outer, side, edge) = (Mint, Green, Hex(0x1d9d4a), Paper);
                else (top, outer, side, edge) = (Green, Hex(0x0f5a2f), Hex(0x083e1e), Mint);
                StepFaces(camera, p.i, StepDepth * pop, (which, flat) =>
                {
                    if (Facing(flat) <= 0f) return;
                    g.Face(flat, which == Side3D.Top ? top : which == Side3D.Outer ? outer : side, edge, which == Side3D.Top ? 1f : 2f);
                });
            }

            void Floating(BarCamera camera, bool front, float shown)
            {
                if (phase != Phase.Build || shown <= 0f) return;
                cv.Save();
                cv.Alpha *= shown;
                var all = new List<(Orbiter o, Vector3 spot)>();
                foreach (var q in cubes) if (q != grabbed && IsFront(camera, q) == front) all.Add((q, OrbitSpot(camera, q)));
                foreach (var o in shields) if (IsFront(camera, o) == front) all.Add((o, OrbitSpot(camera, o)));
                // The outer ring is drawn last in front of the bar and first behind it.
                all.Sort((a, b) => a.o.shield != b.o.shield ? (a.o.shield == front ? 1 : -1) : a.spot.z.CompareTo(b.spot.z));
                foreach (var (o, spot) in all)
                {
                    if (!o.shield)
                    {
                        Cube(spot.x + o.ox, spot.y + o.oy, CubeHalf * spot.z, o.spin, o.tilt, front ? 0 : 1);
                        continue;
                    }
                    ShieldFaces(camera, o, (which, flat) =>
                    {
                        if (Facing(flat) <= 0f) return;
                        bool broad = which == Side3D.Outer || which == Side3D.Inner;
                        g.Face(flat, Hex(front ? broad ? 0x401714 : which == Side3D.Top ? 0xffb298 : 0x742f2a : broad ? 0x26100e : 0x42201c),
                            front ? Coral : Hex(0x81372b), front ? 2.6f : 1.5f);
                        if (!broad) return;
                        // Paint the cross on the curved face, so it turns with the block.
                        float r = ShieldRadius + (which == Side3D.Outer ? 1f : -1f) * ShieldDepth / 2f;
                        Vector3 Mark(float a, float b) => camera.Project(BarPoint(o.angle + a * ShieldAngle, r, eye + o.height + b * ShieldHeight));
                        var ink = front ? Paper : Hex(0x81372b);
                        Vector3 a0 = Mark(-.25f, -.24f), a1 = Mark(.25f, .24f), b0 = Mark(-.25f, .24f), b1 = Mark(.25f, -.24f);
                        cv.Line(a0.x, a0.y, a1.x, a1.y, ink, 6f * spot.z);
                        cv.Line(b0.x, b0.y, b1.x, b1.y, ink, 6f * spot.z);
                    });
                }
                cv.Restore();
            }

            public override void Render(in CourseView view)
            {
                float time = g.time, beat = g.BeatKick();
                bool leaving = view.phase == "exit", playing = view.phase == "play";
                var camera = Camera(view);
                // Steps fold back into the walls before the bar lies down.
                float open = leaving ? 1f - Smooth((1f - view.progress) / .3f) : Smooth((view.progress - .6f) / .35f);
                cv.Save();
                if (shake > 0f) cv.Translate(Sin(time * 92f) * shake * 26f, Cos(time * 65f) * shake * 16f);

                // Light strips slide past as the bar turns.
                cv.Save();
                cv.Alpha *= camera.zoom * .8f;
                for (int i = 0; i < 30; i++)
                {
                    float depth = .5f + i % 3 * .3f;
                    float sx = Mathf.Repeat(i * 197f - yaw * 210f * depth, 1200f) - 600f, sy = Mathf.Repeat(i * 211f + eye * depth, 760f) - 380f;
                    cv.Line(sx, sy, sx, sy + 26f + i % 4 * 15f, Hex(i % 5 != 0 ? 0x115234 : 0x36a760), i % 3 != 0 ? 1.5f : 3f);
                }
                cv.Restore();

                platforms.Clear();
                float limb = Cos(camera.Limb(Radius));
                for (int i = -1; i < Total; i++)
                {
                    float grow = i < 0 ? 1f : Clamp((clock - since[i]) * PopSpeed);
                    if (grow <= 0f || open <= 0f) continue;
                    platforms.Add(new Platform
                    {
                        i = i, grow = grow, k = camera.Project(StepCentre(i)).z, level = Mathf.Abs((i + 1) * StepRise - eye),
                        ahead = Cos(StepAngle(i) - camera.yaw) > limb,
                    });
                }
                platforms.Sort((a, b) => a.k != b.k ? a.k.CompareTo(b.k) : b.level.CompareTo(a.level));
                float shown = playing ? 1f : leaving ? 0f : view.hero;
                // Orbit and stair both pass behind the bar and come round in front of it again.
                Floating(camera, false, shown);
                foreach (var p in platforms) if (!p.ahead) DrawPlatform(camera, p, open);
                BarWalls(camera);
                // The bar fills up with every step that is climbed.
                float level = climbed * StepRise;
                BarFill(camera, view, level);
                BarFrame(camera);
                cv.Save();
                cv.Alpha *= camera.solid;
                float edge = camera.Limb(Radius);
                var goal = BarArc(camera, Radius, Goal, -edge, edge, 36);
                for (int i = 0; i + 1 < goal.Length; i += 2) cv.Line(goal[i].x, goal[i].y, goal[i + 1].x, goal[i + 1].y, level >= Goal ? Hex(0x0a4324) : Mint, 2.5f);
                cv.Restore();

                if (phase == Phase.Build && built < Sections && hold <= 0f && flying == null && open > 0f && !leaving) Ghosts(camera, open);
                foreach (var p in platforms) if (p.ahead) DrawPlatform(camera, p, open);
                Floating(camera, true, shown);

                if (grabbed != null)
                {
                    cv.Save();
                    cv.Alpha *= shown;
                    var slot = camera.Project(SectionCentre(built));
                    bool near = Landing(slot);
                    cv.Dashed(grabbed.x, grabbed.y, slot.x, slot.y, near ? Paper : Mint, 2f, 8f, 6f, -time * 48f);
                    g.Brackets(slot.x, slot.y, 96f + 8f * beat, 80f + 8f * beat, near ? Paper : Green, 16f);
                    cv.Restore();
                }
                var target = grabbed ?? flying;
                if (playing && phase == Phase.Build) Rope(target, time);
                Climber(camera, view, target, time);

                if (phase == Phase.Ready && playing) g.Chevrons(0f, LiftY - 104f - 8f * beat, -Quarter, 11f, Mint, 3);
                cv.Restore();
            }

            // Outline the steps that the next cube turns into.
            void Ghosts(BarCamera camera, float open)
            {
                cv.Save();
                float alpha = cv.Alpha;
                for (int k = 0; k < Steps; k++)
                {
                    cv.Alpha = alpha * open * (.45f + .55f * (.5f + .5f * Cos(g.BeatPhase * Tau - k * .8f)));
                    StepFaces(camera, built * Steps + k, StepDepth, (which, flat) =>
                    {
                        if (which != Side3D.Top && which != Side3D.Outer || Facing(flat) <= 0f) return;
                        g.Face(flat, HexA(0x40ff70, which == Side3D.Top ? .19f : .09f));
                        for (int i = 0; i < flat.Length; i++)
                        {
                            var b = flat[(i + 1) % flat.Length];
                            cv.Dashed(flat[i].x, flat[i].y, b.x, b.y, Mint, 2f, 6f, 5f);
                        }
                    });
                }
                cv.Restore();
            }

            // The same green rope as in the first game pulls the cubes in.
            void Rope(Orbiter target, float time)
            {
                const float handY = LiftY - 78f;
                if (target != null || throwT > 0f)
                {
                    var end = target != null ? new Vector2(target.x, target.y) : cursor;
                    float sag = Sin(time * 30f) * (target != null ? 5f : 12f);
                    cv.Save();
                    cv.Alpha *= target != null ? 1f : throwT;
                    cv.MoveTo(0f, handY);
                    cv.QuadTo(end.x * .35f + sag, (handY + end.y) / 2f + 26f, end.x, end.y, 18);
                    cv.StrokePath(Hex(0x021a10), 11f, true);
                    cv.StrokePath(shake > 0f ? Coral : Glow(Green, 1.2f), 7f, true);
                    cv.Restore();
                    if (target != null) Cube(target.x, target.y, CubeHalf * target.k * (target == flying ? 1f - .45f * target.t : 1f), target.spin, target.tilt, 2);
                }
                if (cursorShown && grabbed == null) g.Brackets(cursor.x, cursor.y, 62f, 62f, Paper, 14f);
            }

            // Wait on the lift, hop over to the foot of the stair, then walk around the bar.
            void Climber(BarCamera camera, CourseView view, Orbiter target, float time)
            {
                bool climbing = phase == Phase.Climb, leaving = view.phase == "exit", playing = view.phase == "play";
                float part = climbed % 1f;
                var foot = camera.Project(StepCentre(climbed - 1f));
                float size = PlayerHeight * foot.z;
                float x = foot.x, feet = foot.y - size * .3f * Sin(Mathf.PI * part), tall = Mathf.Max(size, 40f);
                float lift = climbing ? 1f - Smooth(join * 1.4f) : 1f;
                if (lift > 0f && !leaving)
                {
                    cv.Save();
                    cv.Alpha *= lift * Smooth((view.progress - .75f) / .25f);
                    cv.Rect(-46f, LiftY, 92f, 6f, 2f, Mint);
                    for (int d = -1; d <= 1; d += 2) g.Chevrons(d * 62f, LiftY + 3f, d < 0 ? Mathf.PI : 0f, 5f, Green, 2);
                    cv.Restore();
                }
                float j = climbing ? Smooth(join) : 0f;
                x *= j;
                feet = Mix(LiftY, feet, j) - 90f * Sin(Mathf.PI * j);
                tall = Mix(70f, tall, j);
                bool reach = grabbed != null || flying != null || throwT > 0f;
                if (leaving && view.hero <= 0f) return;
                cv.Save();
                // During a bridge Hero() itself fades in at the landing.
                if (!view.bridged) cv.Alpha *= view.hero;
                float sprint = climbing && playing ? Clamp((speed - 5f) / 6f) : 0f;
                if (sprint > 0f) g.Streaks(x - tall * .25f, feet - tall * .5f, tall * 1.5f * sprint, tall * .7f, Mint, time * 5f);
                g.Hero(x, feet, tall, new Pose
                {
                    dir = target != null && target.x < 0f ? -1 : 1, outline = 5f, color = shake > 0f ? Coral : Paper,
                    run = climbing && (part > 0f || j < 1f) ? 1f : 0f, phase = climbed * Mathf.PI, jump = climbing && j < 1f ? 1f : 0f,
                    lean = reach && target != null ? Clamp(Mathf.Abs(target.x) / 40f, 0f, 9f) : 9f * sprint, bounce = climbing && part > 0f ? .2f : .6f,
                    arms = reach ? new[] { -13f, -86f, -5f, -112f, 15f, -86f, 5f, -114f } : null,
                });
                cv.Restore();
            }
        }
    }
}
