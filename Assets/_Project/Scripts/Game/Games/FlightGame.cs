using System.Collections.Generic;
using UnityEngine;

namespace Endless.Game
{
    public partial class EndlessGame
    {
        /// <summary>We dive into the filled part of the bar: it is a hollow tunnel, and the character flies
        /// through it, the way the bar fills, on top of a small airship into a canyon of red obstacles. A hit only slows the flight down, but the
        /// exit tunnel, which turns back into the bar, has to be reached in time. Lengths are world units:
        /// x to the right, y up and z along the course, which begins at 0.</summary>
        class FlightGame : Mini
        {
            public const float Limit = 20f, SelectSeconds = 1.6f;
            const int Formations = 9;
            const float Cruise = 72f, SlowSpeed = 20f, SlowSeconds = .85f, SafeSeconds = 1.2f, ShakeSeconds = .32f;
            const float BoundX = 20.5f, BoundY = 16f, SideX = 26.6f, SideY = 22f, BodyX = 2.2f, BodyY = 1.6f, BodyZ = 1.5f, Follow = .74f;
            const float Spacing = 84f, FirstAt = 110f, Length = FirstAt + Formations * Spacing + 70f;
            const float Tube = 13f, TubeLength = 200f, Piece = TubeLength / 14f;
            // Camera: distance behind the character, canvas units per world unit there, and the horizon.
            const float Lens = 14f, Near = Lens * .14f, Zoom = 30f, EyeY = -95f, Far = 430f, HeroTall = 82f, Deck = -.5f, Quarter = Mathf.PI / 2f;
            // The camera hangs above the character and looks past it, so the way ahead stays clear.
            const float Above = 6.6f, FollowY = .85f, RestY = -5f;
            const float StandZoom = StandHalf / Tube, FlatZoom = FlatHalf / Tube;
            // How far from the far end of each tunnel the fill of the bar stops.
            const float StandFill = (StandFront - StandTop) / StandZoom, FlatFill = (FlatCap - FlatEdge) / FlatZoom;

            class Obstacle
            {
                public const float Depth = 9f;
                public float x, y, z, w, h, swing, pace, phase;
                public bool sideways;
            }

            readonly List<Obstacle> obstacles = new List<Obstacle>();
            readonly Queue<(Vector3 left, Vector3 right)> trail = new Queue<(Vector3, Vector3)>();
            Vector2 pointer;
            float dist, speed, x, y = RestY, vx, vy, bank, climb, aimX, aimY = RestY, clock, slow, safe, shake;
            bool pointed, done;

            public FlightGame(EndlessGame game) : base(game)
            {
                pointer = g.lastPointer;
                speed = Cruise * Mathf.Sqrt(g.rate);
                int last = -1;
                for (int i = 0; i < Formations; i++)
                {
                    int kind = Random.Range(0, 4);
                    if (kind == last) kind = (kind + 1) % 4;
                    Formation(last = kind, FirstAt + i * Spacing);
                }
            }

            // ---------------------------------------------------------------- the course

            static int Coin() => Random.value < .5f ? -1 : 1;

            /// <summary>Adds a block, cut off where the canyon ends.</summary>
            Obstacle Add(float left, float right, float low, float high, float z)
            {
                left = Mathf.Max(left, -SideX); right = Mathf.Min(right, SideX);
                low = Mathf.Max(low, -SideY); high = Mathf.Min(high, SideY);
                var o = new Obstacle { x = (left + right) / 2f, y = (low + high) / 2f, w = right - left, h = high - low, z = z };
                if (o.w > .5f && o.h > .5f) obstacles.Add(o);
                return o;
            }
            Obstacle Pillar(float at, float z) => Add(at - 4.8f, at + 4.8f, -SideY, SideY, z);
            Obstacle Beam(float at, float z) => Add(-SideX, SideX, at - 3.9f, at + 3.9f, z);

            void Formation(int kind, float z)
            {
                const float second = 34f;
                void Swing(Obstacle o, float reach)
                {
                    o.swing = reach;
                    o.pace = Random.Range(2.2f, 3f);
                    o.phase = Random.Range(0f, Tau);
                }
                if (kind == 0) // two pillars to weave through
                {
                    float at = Coin() * Random.Range(4.5f, 11f);
                    Pillar(at, z);
                    Pillar(-at, z + second);
                }
                else if (kind == 1) // a beam that sweeps up and down, then a pillar
                {
                    Swing(Beam(0f, z), 10f);
                    Pillar(Coin() * 11f, z + second);
                }
                else if (kind == 2) // a wall with a hole
                {
                    float hx = Random.Range(-11f, 11f), hy = Random.Range(-8f, 8f), rx = 7.6f, ry = 6.8f;
                    Add(-SideX, hx - rx, -SideY, SideY, z);
                    Add(hx + rx, SideX, -SideY, SideY, z);
                    Add(hx - rx, hx + rx, hy + ry, SideY, z);
                    Add(hx - rx, hx + rx, -SideY, hy - ry, z);
                }
                else // a pillar that slides from side to side, then a beam
                {
                    var o = Pillar(0f, z);
                    Swing(o, 13.5f);
                    o.sideways = true;
                    Beam(Coin() * Random.Range(3f, 10f), z + second);
                }
            }

            Vector3 Centre(Obstacle o)
            {
                float off = o.swing * Sin(clock * o.pace + o.phase);
                return new Vector3(o.x + (o.sideways ? off : 0f), o.y + (o.sideways ? 0f : off), o.z);
            }

            bool Hits(Obstacle o)
            {
                if (Mathf.Abs(dist - o.z) > Obstacle.Depth / 2f + BodyZ) return false;
                var c = Centre(o);
                return Mathf.Abs(x - c.x) < o.w / 2f + BodyX && Mathf.Abs(y - c.y) < o.h / 2f + BodyY;
            }

            // ---------------------------------------------------------------- play

            void Steer(float dt)
            {
                float kx = g.Horizontal(), ky = -g.Vertical();
                if (kx != 0f || ky != 0f)
                {
                    // Keys push the aim; the pointer takes over again when it moves.
                    pointed = false;
                    aimX = Clamp(aimX + kx * 62f * dt, -BoundX, BoundX);
                    aimY = Clamp(aimY + ky * 52f * dt, -BoundY, BoundY);
                }
                else if (g.lastPointer != pointer) pointed = true;
                pointer = g.lastPointer;
                if (pointed)
                {
                    aimX = Clamp(pointer.x / 400f, -1f, 1f) * BoundX;
                    aimY = Clamp(-pointer.y / 240f, -1f, 1f) * BoundY;
                }
                // The exit tunnel draws the flight to its middle.
                float free = Smooth((Length - dist - 12f) / 80f), t = 1f - Mathf.Exp(-7.6f * dt);
                float nx = Mix(x, aimX * free, t), ny = Mix(y, Mix(RestY, aimY, free), t);
                if (dt > 0f)
                {
                    float follow = 1f - Mathf.Exp(-10f * dt);
                    vx = Mix(vx, (nx - x) / dt, follow);
                    vy = Mix(vy, (ny - y) / dt, follow);
                }
                x = nx;
                y = ny;
                float turn = 1f - Mathf.Exp(-8f * dt);
                bank = Mix(bank, Clamp(vx * .011f, -.5f, .5f), turn);
                climb = Mix(climb, Clamp(vy * .02f, -1f, 1f), turn);
            }

            public override void Update(float dt)
            {
                if (done) return;
                clock += dt;
                shake = Mathf.Max(0f, shake - dt);
                safe = Mathf.Max(0f, safe - dt);
                slow = Mathf.Max(0f, slow - dt);
                Steer(dt);
                float cruise = Cruise * Mathf.Sqrt(g.rate);
                speed = Mix(speed, slow > 0f ? SlowSpeed : cruise, 1f - Mathf.Exp((slow > 0f ? -12f : -3.2f) * dt));
                dist += speed * dt;
                if (safe <= 0f && obstacles.Exists(Hits)) Hit();
                g.fx.fill = .9f * Clamp(dist / Length);
                if (dist < Length) return;
                done = true;
                g.synth.Note(330f, .3f, .07f, 880f);
                g.Finish();
            }

            void Hit()
            {
                safe = SafeSeconds;
                slow = SlowSeconds;
                shake = ShakeSeconds;
                speed = SlowSpeed;
                g.Burst(x * (1f - Follow) * Zoom, HeroY(y), 16);
                g.synth.Note(170f, .24f, .1f, 52f, 0f, Wave.Triangle);
            }

            // ---------------------------------------------------------------- camera

            /// <summary>Turns about a point at the character. Pitch 0 looks along the tunnel and a quarter turn down
            /// sees it standing, far end up; a quarter turn of yaw sees it lying with the far end on the right.</summary>
            struct TubeCamera
            {
                public Vector3 at;
                public float solid, scale, eyeX, eyeY, cp, sp, cy, sy;
                public bool Straight => solid > .999f && cp > .9999f && cy > .9999f;

                public Vector3 View(Vector3 p)
                {
                    p -= at;
                    float z = p.z * cy - p.x * sy;
                    return new Vector3(p.x * cy + p.z * sy, p.y * cp - z * sp, z * cp + p.y * sp);
                }
                public float Lead(Vector3 v) => Lens + solid * v.z;
                public Vector3 Flatten(Vector3 v)
                {
                    float k = Lens / Lead(v);
                    return new Vector3(eyeX + v.x * scale * k, eyeY - v.y * scale * k, k);
                }
            }
            TubeCamera camera;
            /// <summary>Where we dive into the first tunnel, which ends at 0.</summary>
            const float DiveAt = -StandFill - 36f;

            void Aim(in CourseView view)
            {
                bool leaving = view.phase == "exit";
                float p = leaving ? 1f - view.progress : view.progress;
                // Opened from the menu there is no bridge to tell how long it takes.
                float lead = view.phase != "enter" ? 0f : view.bridged ? view.lead : (1f - g.fx.detail) * SelectSeconds;
                float ahead = dist, pitch = 0f, yaw = 0f, flat = 0f, solid = 1f;
                if (leaving)
                {
                    // Surge on through the tunnel, then swing out to its side as it shrinks into the bar.
                    ahead = Length + (TubeLength - 60f) * (1f - Mathf.Pow(1f - p, 1.7f));
                    flat = Smooth((p - .4f) / .6f);
                    yaw = Quarter * Smooth((p - .38f) / .5f);
                    solid = 1f - Smooth((p - .55f) / .4f);
                }
                else if (view.phase == "enter")
                {
                    // Swing from the front of the standing bar down into its fill, and on towards its end.
                    flat = 1f - Smooth(p / .62f);
                    pitch = -Quarter * (1f - Smooth((p - .1f) / .5f));
                    solid = Smooth((p - .04f) / .4f);
                    ahead = Mix(DiveAt, -lead * speed, Smooth((p - .1f) / .9f));
                }
                float small = leaving ? FlatZoom : StandZoom, near = leaving ? 1f - Smooth(p / .4f) : 1f - flat;
                camera = new TubeCamera
                {
                    at = new Vector3(x * Follow * near, Height(y) * near, ahead), solid = solid,
                    scale = Mathf.Exp(Mix(Mathf.Log(Zoom), Mathf.Log(small), flat)),
                    eyeX = leaving ? (FlatCap - (Length + TubeLength - ahead) * small) * flat : 0f,
                    eyeY = Mix(EyeY, leaving ? 0f : StandTop - ahead * small, flat),
                    cp = Cos(pitch), sp = Sin(pitch), cy = Cos(yaw), sy = Sin(yaw),
                };
            }

            /// <summary>Where the character lands: centre x, y and height.</summary>
            public static Vector3 Anchor() => new Vector3(0f, HeroY(RestY) - Deck * Zoom - HeroTall / 2f, HeroTall);

            /// <summary>The camera's height for a character at y, and where it then sees the character.</summary>
            static float Height(float y) => y * FollowY + Above;
            static float HeroY(float y) => EyeY + (Height(y) - y) * Zoom;

            // ---------------------------------------------------------------- polygons

            readonly Vector3[] quad = new Vector3[4];
            readonly List<Vector3> shape = new List<Vector3>(8);

            /// <summary>Projects a quad into 'shape', cutting off what is behind the camera.</summary>
            bool Project(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                quad[0] = camera.View(a); quad[1] = camera.View(b); quad[2] = camera.View(c); quad[3] = camera.View(d);
                shape.Clear();
                for (int i = 0; i < 4; i++)
                {
                    Vector3 p = quad[i], q = quad[(i + 1) % 4];
                    float lp = camera.Lead(p) - Near, lq = camera.Lead(q) - Near;
                    if (lp >= 0f) shape.Add(camera.Flatten(p));
                    if (lp >= 0f != lq >= 0f) shape.Add(camera.Flatten(Vector3.Lerp(p, q, lp / (lp - lq))));
                }
                return shape.Count >= 3;
            }

            void Line(Vector3 a, Vector3 b, Color color, float width)
            {
                Vector3 p = camera.View(a), q = camera.View(b);
                float lp = camera.Lead(p) - Near, lq = camera.Lead(q) - Near;
                if (lp < 0f && lq < 0f) return;
                if (lp < 0f) p = Vector3.Lerp(p, q, lp / (lp - lq));
                else if (lq < 0f) q = Vector3.Lerp(q, p, lq / (lq - lp));
                p = camera.Flatten(p);
                q = camera.Flatten(q);
                cv.Line(p.x, p.y, q.x, q.y, color, width);
            }

            /// <summary>1 close to us, 0 at the end of the view.</summary>
            float Light(float z) => 1f - Clamp((z - camera.at.z) / Far);
            static Color Fade(Color c, float k) { c.a *= k; return c; }
            float Thin(float z, float width) => Mathf.Clamp(width * Lens / Mathf.Max(Near, Lens + z - camera.at.z), .7f, width);

            /// <summary>A block: the sides that look at us, then its front.</summary>
            void Box(float l, float r, float low, float high, float z, float Z, Color front, Color side, Color top, Color edge, float width)
            {
                void Wall(Color c, Vector3 a, Vector3 b, Vector3 d, Vector3 e)
                {
                    if (Project(a, b, d, e) && Facing(shape) > 0f) g.Face(shape, c, edge, width);
                }
                Vector3 lh = new Vector3(l, high, z), rh = new Vector3(r, high, z), rl = new Vector3(r, low, z), ll = new Vector3(l, low, z);
                var deep = new Vector3(0f, 0f, Z - z);
                Wall(side, rh, rh + deep, rl + deep, rl);
                Wall(side, lh + deep, lh, ll, ll + deep);
                Wall(top, lh + deep, rh + deep, rh, lh);
                Wall(side, ll, rl, rl + deep, ll + deep);
                Wall(front, lh, rh, rl, ll);
            }

            // ---------------------------------------------------------------- drawing

            public override void Render(in CourseView view)
            {
                bool leaving = view.phase == "exit";
                Aim(view);
                float p = leaving ? 1f - view.progress : view.progress, back = camera.at.z - Lens, alpha = cv.Alpha;
                cv.Save();
                if (shake > 0f) cv.Translate(Sin(g.time * 92f) * shake * 26f, Cos(g.time * 65f) * shake * 16f);
                // The canyon shows from when we are in the first tunnel until we are in the last one.
                float canyon = leaving ? 1f - Smooth(p / .3f) : Smooth((p - .5f) / .25f);
                cv.Alpha = alpha * canyon;
                if (canyon > 0f) Canyon();
                cv.Alpha = alpha;
                // As the bar a tunnel runs out of view, and its near side is closed instead of glass.
                float bar = leaving ? Smooth((p - .6f) / .3f) : view.phase == "enter" ? 1f - Smooth((p - .1f) / .3f) : 0f;
                if (leaving) LastTunnel(Smooth(p / .4f), bar, bar);
                else if (view.phase == "play" && Length - dist < Far) LastTunnel(0f, 1f, 0f);
                cv.Alpha = alpha * canyon;
                if (canyon > 0f) Obstacles(false);
                cv.Alpha = alpha;
                // Its fill runs ahead of us to the end, where the gauges of the canyon go on.
                if (!leaving && back < 0f) Tunnel(-TubeLength - 1000f * bar, 0f, Mathf.Clamp(camera.at.z + 30f, -StandFill, 0f), false, bar, bar);
                Character(view);
                cv.Save();
                cv.Translate(0f, 0f, -14f);
                cv.Alpha = alpha * canyon;
                if (canyon > 0f) Obstacles(true);
                cv.Restore();
                SpeedLines(view);
                cv.Restore();
            }

            /// <param name="rushed">How far the fill has run ahead of us to the end of the bar.</param>
            void LastTunnel(float rushed, float glass, float bar)
            {
                float far = Length + TubeLength;
                Tunnel(Length - 1000f * bar, far, Mix(Length, far - FlatFill, rushed), true, glass, bar);
            }

            void Canyon()
            {
                float start = camera.at.z - Lens, kick = g.BeatKick();
                // Rock columns beyond the gauges, far ones first. Their shapes come from their index.
                const float step = 34f;
                Color face = Hex(0x07301a), side = Hex(0x052413), top = Hex(0x0e5a30), rim = Hex(0x1a7a45);
                for (int i = Mathf.CeilToInt((start + Far) / step); i * step > start - step; i--)
                {
                    float z = i * step, light = Light(z);
                    if (z < 4f || light <= 0f) continue;
                    float deep = Smooth(light * 1.6f), width = Thin(z, 2f);
                    Color Shade(Color c) => Fade(Color.Lerp(Black, c, deep), deep);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float seed = Mathf.Repeat(i * 7.31f + s * 3.7f, 5f) / 5f, other = Mathf.Repeat(i * 4.77f + s * 1.9f, 3f) / 3f;
                        float a = 34f + 9f * seed, b = a + 26f, high = -6f + 40f * other;
                        Box(s < 0 ? -b : a, s < 0 ? -a : b, -70f, high, z, z + step * .74f, Shade(face), Shade(side), Shade(top), Fade(rim, light * light), width);
                        // Some hang from above.
                        if (seed > .5f)
                            Box(s < 0 ? -b - 4f : a + 4f, s < 0 ? -a - 4f : b + 4f, high + 14f + 12f * seed, 90f, z, z + step * .6f, Shade(face), Shade(side), Shade(side), Fade(rim, light * light), width);
                    }
                }
                // Frames around the corridor pass by and pulse with the beat.
                for (int i = Mathf.CeilToInt((start + Far) / 42f); i * 42f > start; i--)
                {
                    float z = i * 42f, light = Light(z);
                    if (z < 0f || z > Length - 10f || light <= 0f) continue;
                    var c = Fade(Color.Lerp(Hex(0x115234), Green, .35f * kick), light * light * .8f);
                    float width = Thin(z, 2.4f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Line(new Vector3(-SideX, s * SideY, z), new Vector3(SideX, s * SideY, z), c, width);
                        Line(new Vector3(s * SideX, -SideY, z), new Vector3(s * SideX, SideY, z), c, width);
                    }
                }
                for (int i = 0; i < 40; i++)
                {
                    float z = start + Mathf.Repeat(i * 61.7f - start, 260f), mx = i * 37.3f % 110f - 55f, my = i * 23.9f % 70f - 35f;
                    if (z < 4f) continue;
                    Line(new Vector3(mx, my, z), new Vector3(mx, my, z + 3f + 5f * speed / Cruise), Fade(i % 4 == 0 ? Mint : Hex(0x36a760), .7f * Light(z)), i % 3 == 0 ? 2f : 1.3f);
                }
                for (int s = -1; s <= 1; s += 2) Gauge(s * SideX, start);
            }

            /// <summary>One of the two long bars beside the corridor, filled along with the flight.</summary>
            void Gauge(float at, float start)
            {
                const float half = 3.4f, piece = 30f, mark = 21f;
                float near = Mathf.Max(0f, start), far = Mathf.Min(Length, start + Far);
                // The end of the fill runs a little ahead of us, where it can be seen.
                float me = Mathf.Max(0f, camera.at.z + 30f);
                if (far <= near) return;
                void Strip(float z, float Z, float h, Color c)
                {
                    if (Z > z && Project(new Vector3(at, h, z), new Vector3(at, h, Z), new Vector3(at, -h, Z), new Vector3(at, -h, z))) g.Face(shape, c);
                }
                for (float z = near; z < far; z += piece)
                {
                    float Z = Mathf.Min(far, z + piece), light = Light(z);
                    Strip(z, Z, half, Fade(Black, Smooth(light * 2f)));
                    for (int s = -1; s <= 1; s += 2)
                        Line(new Vector3(at, s * half, z), new Vector3(at, s * half, Z), Fade(Green, light), Thin(z, 3f));
                }
                Strip(near, Mathf.Min(me, far), half - .7f, Glow(Green, 1.15f));
                if (me > near && me < far) Line(new Vector3(at, half, me), new Vector3(at, -half, me), Mint, 5f);
                for (float z = Mathf.Ceil(Mathf.Max(me, near) / mark) * mark; z < far; z += mark)
                    Line(new Vector3(at, -half, z), new Vector3(at, -half + 1.6f, z), Fade(Green, Light(z) * .8f), Thin(z, 2.4f));
            }

            static Vector3 Corner(int i, float z, float size = Tube) => new Vector3(i == 1 || i == 2 ? size : -size, i < 2 ? size : -size, z);
            readonly List<float> cuts = new List<float>(64);

            /// <summary>The hollow bar from z to Z, filled up to 'fill'.</summary>
            /// <param name="closed">Whether a wall closes the far end, where the cap of the bar will be.</param>
            /// <param name="glass">How solid the sides are from outside.</param>
            /// <param name="bar">1 while it is the flat bar.</param>
            void Tunnel(float z, float Z, float fill, bool closed, float glass, float bar)
            {
                float near = camera.Straight ? Mathf.Max(z, camera.at.z - Lens) : z;
                if (near >= Z) return;
                bool Filled(float at) => at < fill;
                // Short pieces, so the light can fall off with the distance.
                cuts.Clear();
                cuts.Add(near);
                for (float at = z + Mathf.Max(0f, Mathf.Floor((near - z) / Piece)) * Piece; at < Z - .01f; at += Piece)
                {
                    if (at > near) cuts.Add(at);
                    if (fill > Mathf.Max(near, at) && fill < Mathf.Min(Z, at + Piece)) cuts.Add(fill);
                }
                cuts.Add(Z);

                if (closed && Project(Corner(0, Z), Corner(1, Z), Corner(2, Z), Corner(3, Z))) g.Face(shape, Black, Green, Thin(Z, 3f));
                for (int pass = 0; pass < 2; pass++)
                {
                    for (int i = 0; i < 4; i++)
                    {
                        // Seen from inside, the corners run the other way round.
                        int j = (i + 1) % 4;
                        if (!Project(Corner(i, near), Corner(i, Z), Corner(j, Z), Corner(j, near))) continue;
                        bool outside = Facing(shape) > 0f;
                        if (outside != (pass == 1) || outside && glass <= 0f) continue;
                        for (int n = cuts.Count - 2; n >= 0; n--)
                        {
                            float a = cuts[n], b = cuts[n + 1], light = Light(a);
                            if (!Project(Corner(i, a), Corner(i, b), Corner(j, b), Corner(j, a))) continue;
                            bool green = Filled((a + b) / 2f);
                            var dark = green ? Hex(0x0b3a20) : Black;
                            var lit = green ? Hex(i % 2 == 0 ? 0x22b551 : 0x178a40) : Hex(i % 2 == 0 ? 0x07301a : 0x052413);
                            var bright = green ? Glow(Green, 1.1f) : Black;
                            g.Face(shape, outside ? Fade(bright, glass) : Color.Lerp(Color.Lerp(dark, lit, light * light), bright, bar));
                        }
                    }
                    if (pass == 1) break;
                    // Rings inside, like the divisions of the bar.
                    for (float at = Z; at > near && bar < 1f; at -= Piece)
                    {
                        float light = Light(at);
                        for (int i = 0; i < 4; i++)
                            Line(Corner(i, at), Corner((i + 1) % 4, at), Fade(Filled(at) ? Mint : Green, light * light * .75f * (1f - bar)), Thin(at, 3f));
                    }
                }
                for (int i = 0; i < 4; i++)
                    Line(Corner(i, near), Corner(i, Z), Fade(Green, Mathf.Max(bar, .6f)), 3f);
                // The glowing lip of the mouth, and a few larger frames that lead into the last one.
                float lip = closed ? z : Z;
                if (lip >= near)
                    for (int i = 0; i < 4; i++) Line(Corner(i, lip), Corner((i + 1) % 4, lip), Color.Lerp(Mint, Green, bar), Mix(Thin(lip, 9f), 3f, bar));
                // Seen from the side, the end wall is the cap of the bar.
                if (closed && bar > 0f)
                    for (int i = 0; i < 4; i++) Line(Corner(i, Z), Corner((i + 1) % 4, Z), Fade(Green, bar), 3f);
                if (!closed || !camera.Straight) return;
                for (int n = 1; n <= 3; n++)
                {
                    float at = z - n * 20f, size = Tube * (1f + .13f * n + .03f * Sin(g.time * 7f + n * 1.1f));
                    if (at < camera.at.z - Lens) continue;
                    for (int i = 0; i < 4; i++)
                        Line(Corner(i, at, size), Corner((i + 1) % 4, at, size), Fade(Mint, Light(at) * (.8f - .18f * n)), Thin(at, 5f));
                }
            }

            /// <summary>Far ones first: those ahead of or around us, or those that have just gone by.</summary>
            void Obstacles(bool passed)
            {
                float alpha = cv.Alpha;
                // They swell on the beat, to the sides that do not touch the corridor's edges. What counts as a hit stays the same.
                float bounce = g.BeatBounce(), glow = .5f * Mathf.Max(0f, bounce);
                for (int i = obstacles.Count - 1; i >= 0; i--)
                {
                    var o = obstacles[i];
                    float z = o.z - Obstacle.Depth / 2f, Z = o.z + Obstacle.Depth / 2f, light = Light(z);
                    if (light <= 0f || Z < camera.at.z - Lens || Z < camera.at.z != passed) continue;
                    // What has gone by clears the view quickly.
                    float seen = Smooth(light * 4f) * (passed ? Clamp(1f - (camera.at.z - Z) / 2f) : 1f), deep = Smooth(light * 1.5f);
                    if (seen <= 0f) continue;
                    var c = Centre(o);
                    cv.Alpha = alpha * seen;
                    bool across = o.w > 2f * SideX - 1f, upright = o.h > 2f * SideY - 1f;
                    float w = o.w / 2f + (across ? 0f : 1.1f * bounce), h = o.h / 2f + (upright ? 0f : 1.1f * bounce);
                    if (!across && !upright) c.y += .9f * Mathf.Max(0f, bounce);
                    Box(c.x - w, c.x + w, c.y - h, c.y + h, z, Z,
                        Color.Lerp(Black, Hex(0x401714), deep), Color.Lerp(Black, Hex(0x742f2a), deep), Color.Lerp(Black, Hex(0xffb298), deep),
                        Color.Lerp(Hex(0x742f2a), Glow(Coral, 1f + glow), deep), Thin(z, 4f + 3f * glow));
                }
                cv.Alpha = alpha;
            }

            // ---------------------------------------------------------------- the airship and its rider

            readonly float[] arms = new float[8];
            // The airship in its own space: the rider stands at 0, the bow points along z.
            float shipAhead, shipDip;

            void Character(in CourseView view)
            {
                bool leaving = view.phase == "exit";
                float p = leaving ? 1f - view.progress : view.progress, alpha = cv.Alpha;
                shipAhead = shipDip = 0f;
                float shown = 1f;
                if (leaving)
                {
                    // Once the rider has leapt off, it shoots ahead through the tunnel.
                    shipAhead = 190f * Sq(Clamp((p - .31f) / .27f));
                    shown = 1f - Smooth((p - .5f) / .08f);
                }
                else if (view.phase == "enter")
                {
                    // It sweeps in from below us, in time to catch the rider.
                    float come = Clamp((p - .55f) / .4f);
                    shipAhead = -11f * Mathf.Pow(1f - come, 2.2f);
                    shown = come > 0f ? 1f : 0f;
                }
                if (!leaving && view.bridged)
                {
                    float t = g.bridge.at - LandAt;
                    if (t > 0f) shipDip = -1.1f * Sin(t * 9f) * Mathf.Exp(-5f * t);
                }
                else if (view.phase == "play") shipDip = .12f * Sin(g.time * 3.1f);
                if (shown > 0f)
                {
                    if (view.phase == "play") Trail();
                    cv.Alpha = alpha * shown;
                    Ship();
                    cv.Alpha = alpha;
                }
                if (leaving && view.hero <= 0f) return;

                bool flashing = safe > 0f && Mathf.Repeat(safe, .16f) > .08f;
                cv.Save();
                if (!view.bridged) cv.Alpha *= view.hero;
                cv.Translate(camera.eyeX + (x - camera.at.x) * Zoom, camera.eyeY - (y + shipDip - camera.at.y) * Zoom);
                cv.Rotate(bank);
                // Arms out for balance, against the bank.
                float sway = 2f * Sin(g.time * 5f), knees = 7f + 5f * Mathf.Abs(bank) - 3f * climb;
                for (int i = 0; i < 2; i++)
                {
                    float side = 2 * i - 1, lift = 16f * side * bank + side * sway;
                    arms[4 * i] = side * 21f;
                    arms[4 * i + 1] = -62f + knees * .7f - .5f * lift;
                    arms[4 * i + 2] = side * 39f;
                    arms[4 * i + 3] = -58f + knees * .5f - lift;
                }
                g.Hero(0f, -Deck * Zoom, HeroTall, new Pose
                {
                    arms = arms, stance = 7f, crouch = knees, outline = 4f, bounce = .45f, color = flashing ? Coral : Paper,
                });
                cv.Restore();
            }

            /// <summary>From the airship's space into the world: it pitches and turns a little, and banks.</summary>
            Vector3 OnShip(Vector3 v)
            {
                float lift = v.y + v.z * climb * .16f, across = v.x + v.z * Clamp(vx * .003f, -.12f, .12f);
                float c = Cos(bank), n = Sin(bank);
                return new Vector3(x + across * c + lift * n, y + shipDip - across * n + lift * c, camera.at.z + shipAhead + v.z);
            }

            void Plate(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, Color? edge, bool twoSided = false)
            {
                if (Project(OnShip(a), OnShip(b), OnShip(c), OnShip(d)) && (twoSided || Facing(shape) > 0f)) g.Face(shape, color, edge, 2f);
            }

            /// <summary>A six-sided ring across the airship, clockwise from behind, starting on the left.</summary>
            static Vector3 Rib(int i, float at, float wide, float top, float bottom, float z)
            {
                i %= 6;
                float px = i == 0 ? -1f : i == 1 ? -.62f : i == 2 ? .62f : i == 3 ? 1f : i == 4 ? .5f : -.5f;
                float py = i == 1 || i == 2 ? top : i == 4 || i == 5 ? bottom : Mix(bottom, top, .6f);
                return new Vector3(at + px * wide, py, z);
            }

            struct Section { public float wide, top, bottom, z; }
            static readonly Section[] hull =
            {
                new Section { wide = .12f, top = -.95f, bottom = -1.05f, z = 6.2f },
                new Section { wide = .95f, top = -.62f, bottom = -1.4f, z = 3.4f },
                new Section { wide = 1.45f, top = Deck, bottom = -1.7f, z = .6f },
                new Section { wide = 1.15f, top = Deck, bottom = -1.45f, z = -2.7f },
            };
            static readonly Section[] pod =
            {
                new Section { wide = .2f, top = -.75f, bottom = -1f, z = .9f },
                new Section { wide = .52f, top = -.45f, bottom = -1.3f, z = -.6f },
                new Section { wide = .46f, top = -.5f, bottom = -1.25f, z = -3f },
            };
            const float PodX = 2.15f, WingTip = 3.5f;

            /// <summary>The sides of a body between its sections, far ones first, then its stern.</summary>
            void Body(Section[] ribs, float at, Color top, Color side, Color stern, Color edge)
            {
                for (int n = 0; n + 1 < ribs.Length; n++)
                {
                    Section f = ribs[n], b = ribs[n + 1];
                    for (int i = 0; i < 6; i++)
                        Plate(Rib(i, at, f.wide, f.top, f.bottom, f.z), Rib(i + 1, at, f.wide, f.top, f.bottom, f.z),
                            Rib(i + 1, at, b.wide, b.top, b.bottom, b.z), Rib(i, at, b.wide, b.top, b.bottom, b.z), i == 1 ? top : side, edge);
                }
                var last = ribs[ribs.Length - 1];
                Vector3 R(int i) => Rib(i, at, last.wide, last.top, last.bottom, last.z);
                Plate(R(0), R(1), R(2), R(3), stern, null);
                Plate(R(3), R(4), R(5), R(0), stern, null);
            }

            void Ship()
            {
                bool hurt = shake > 0f;
                Color top = hurt ? Hex(0x742f2a) : Hex(0x15803f), side = hurt ? Hex(0x401714) : Hex(0x0a4324), dark = hurt ? Hex(0x2a0e0c) : Hex(0x062815);
                Color edge = hurt ? Coral : Mint, glow = hurt ? Coral : Green;
                cv.Save();
                cv.Translate(0f, 0f, -5f);
                // Swept wings, then the engines on them, then the hull on top.
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 W(float wx, float wy, float wz) => new Vector3(s * wx, wy, wz);
                    Plate(W(.9f, -1f, 2.1f), W(WingTip, -.75f, -1.7f), W(WingTip, -.75f, -2.8f), W(.9f, -1f, -2.2f), side, edge, true);
                    Plate(W(1.2f, -.98f, .9f), W(WingTip - .5f, -.77f, -1.75f), W(WingTip - .5f, -.77f, -2.1f), W(1.2f, -.98f, .1f), glow, null, true);
                }
                float burn = 1.1f + 2.1f * Clamp(speed / (Cruise * Mathf.Sqrt(g.rate))) + .35f * Sin(g.time * 47f) + .8f * g.BeatKick();
                for (int s = -1; s <= 1; s += 2)
                {
                    Body(pod, s * PodX, top, side, Glow(hurt ? Coral : Mint, 1.5f), edge);
                    Flame(s * PodX, -.87f, -3f, .36f, burn, Glow(glow, 1.3f));
                    Flame(s * PodX, -.87f, -3f, .19f, burn * .6f, Glow(Paper, 1.2f));
                }
                Body(hull, 0f, top, side, dark, edge);
                // A light strip along the bow, and the pad the rider stands on.
                Plate(new Vector3(-.1f, -.6f, 5.2f), new Vector3(.1f, -.6f, 5.2f), new Vector3(.24f, -.48f, 1.7f), new Vector3(-.24f, -.48f, 1.7f), Glow(glow, 1.2f), null);
                Plate(new Vector3(-.62f, Deck + .01f, .9f), new Vector3(.62f, Deck + .01f, .9f), new Vector3(.56f, Deck + .01f, -1.7f), new Vector3(-.56f, Deck + .01f, -1.7f), dark, glow);
                cv.Restore();
            }

            void Flame(float at, float height, float z, float wide, float reach, Color color)
            {
                var tip = new Vector3(at, height, z - reach);
                Plate(new Vector3(at - wide, height, z), new Vector3(at + wide, height, z), tip, tip, color, null, true);
                Plate(new Vector3(at, height + wide, z), new Vector3(at, height - wide, z), tip, tip, color, null, true);
            }

            /// <summary>Ribbons from the tips of the wings.</summary>
            void Trail()
            {
                const float length = 10f;
                if (!g.menuOpen)
                {
                    trail.Enqueue((OnShip(new Vector3(-WingTip, -.75f, -2.6f)), OnShip(new Vector3(WingTip, -.75f, -2.6f))));
                    while (dist - trail.Peek().left.z > length) trail.Dequeue();
                }
                (Vector3 left, Vector3 right)? last = null;
                cv.Save();
                cv.Translate(0f, 0f, -4f);
                foreach (var t in trail)
                {
                    if (last.HasValue)
                    {
                        float k = Clamp(1f - (dist - t.left.z) / length);
                        var c = Fade(shake > 0f ? Coral : Green, k);
                        Line(last.Value.left, t.left, c, 1f + 3f * k);
                        Line(last.Value.right, t.right, c, 1f + 3f * k);
                    }
                    last = t;
                }
                cv.Restore();
            }

            void SpeedLines(in CourseView view)
            {
                float p = view.phase == "exit" ? 1f - view.progress : view.progress;
                float rush = view.phase == "exit" ? Sin(Mathf.PI * Clamp(p / .5f))
                    : view.phase == "enter" ? Smooth((p - .6f) / .4f)
                    : Mix(1f, .5f, Clamp(dist / 120f)) * Clamp((speed / (Cruise * Mathf.Sqrt(g.rate)) - .6f) / .4f);
                if (rush <= 0f) return;
                cv.Save();
                cv.Translate(0f, EyeY, -16f);
                cv.Alpha *= rush;
                for (int i = 0; i < 26; i++)
                {
                    float angle = i * 2.39996f, t = Mathf.Repeat(g.time * (1.5f + i % 3 * .4f) + i * .377f, 1f);
                    float r = 270f + 330f * t * t, tail = r + 30f + 120f * t;
                    cv.Line(Cos(angle) * r, Sin(angle) * r, Cos(angle) * tail, Sin(angle) * tail, Fade(i % 3 == 0 ? Paper : Green, .5f * Sin(Mathf.PI * t)), i % 3 == 0 ? 2.5f : 1.6f);
                }
                cv.Restore();
            }
        }
    }
}
