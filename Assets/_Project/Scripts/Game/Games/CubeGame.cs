using System;
using System.Collections.Generic;
using UnityEngine;

namespace Endless.Game
{
    public partial class EndlessGame
    {
        /// <summary>The bar becomes a square column seen from an isometric direction, with its filled part
        /// as the floor. One cell of a hidden 2 x 2 x 2 grid blinks at a time, bottom layer first: click it
        /// to set a block there. Too slow, and the last block drops out and another cell blinks.
        /// Like the other 3D games it projects its own world onto the play plane.</summary>
        class CubeGame : Mini
        {
            public const float Limit = 20f;
            const int Side = 2, Layers = 2, PerLayer = Side * Side, Total = PerLayer * Layers;
            const float Cell = 125f, Half = Cell * Side / 2f, Goal = Cell * Layers, Top = Goal + Cell, Bottom = -4000f;
            const float Gap = 2.5f, Lens = 900f, View = .9f, Pitch = .62f, Yaw = Mathf.PI / 4f, Quarter = Mathf.PI / 2f;
            // Seconds to hit a cell at the starting tempo, for the first and the last one.
            const float SlowCell = 2.3f, FastCell = 1.6f, WarnAt = .6f;
            const float NextDelay = .1f, GrowSeconds = .2f, HopSeconds = .3f, HoldSeconds = .5f, PopSeconds = .6f, HeroHeight = 70f;

            /// <summary>A grid position: x to the right, z away from us and the layer from the floor.</summary>
            struct Slot
            {
                public int x, z, layer;
                public Vector3 Foot => new Vector3((x + .5f) * Cell - Half, layer * Cell, (z + .5f) * Cell - Half);
                public bool Same(Slot o) => x == o.x && z == o.z && layer == o.layer;
            }
            class Block { public Slot slot; public float age; }

            readonly List<Block> blocks = new List<Block>();
            readonly List<Block> popped = new List<Block>();
            Slot target;
            bool hasTarget, done;
            float left, allowed = 1f, wait = NextDelay, clock, hold, shake, hop = 1f;
            static readonly Vector3 start = new Vector3(0f, 0f, 0f);
            Vector3 hopFrom = start, hopTo = start;

            public CubeGame(EndlessGame game) : base(game) { }

            // ---------------------------------------------------------------- camera

            /// <summary>World y is up from the green floor and z points away. Seen flat the column is exactly
            /// the rectangle of the bar; the play view looks down on one of its edges, in perspective.</summary>
            struct BoxCamera
            {
                public float solid, sx, sy, eye, eyeY, cy, sn, cp, sp, cr, sr;
                public Vector3 Project(Vector3 p)
                {
                    float x = p.x * cy + p.z * sn, z = p.z * cy - p.x * sn, y = p.y - eye;
                    float k = Lens / (Lens + solid * (z * cp - y * sp));
                    float px = x * sx * k, py = eyeY - (y * sy * cp + z * sx * sp) * k;
                    return new Vector3(px * cr - py * sr, px * sr + py * cr, k);
                }
                /// <summary>Distance from us, for drawing back to front.</summary>
                public float Depth(Vector3 p) => p.z * cy - p.x * sn;
            }

            static BoxCamera Camera(in CourseView view)
            {
                bool leaving = view.phase == "exit";
                float enter = view.progress, exit = 1f - enter;
                float zoom = leaving ? 1f - Smooth((exit - .2f) / .6f) : Smooth((enter - .2f) / .8f);
                // The column is square, so a quarter turn later it is the same flat bar again.
                float yaw = leaving ? Mix(Yaw, Quarter, Smooth((exit - .1f) / .65f)) : Yaw * Smooth((enter - .1f) / .8f);
                float pitch = Pitch * (leaving ? 1f - Smooth((exit - .1f) / .65f) : Smooth((enter - .15f) / .8f));
                float roll = leaving ? Quarter * Smooth((exit - .45f) / .55f) : 0f;
                float along = leaving ? (FlatCap - FlatEdge) / (Top - Goal) : (StandFront - StandTop) / Top;
                return new BoxCamera
                {
                    solid = leaving ? 1f - Smooth((exit - .4f) / .35f) : Smooth(enter / .35f),
                    sx = Mix((leaving ? FlatHalf : StandHalf) / Half, View, zoom),
                    sy = Mix(along, View, zoom),
                    eye = Mix(leaving ? Goal - FlatEdge / along : 0f, Top / 2f, zoom),
                    eyeY = Mix(leaving ? 0f : StandFront, 24f, zoom),
                    cy = Cos(yaw), sn = Sin(yaw), cp = Cos(pitch), sp = Sin(pitch), cr = Cos(roll), sr = Sin(roll),
                };
            }
            static readonly CourseView playView = new CourseView { phase = "play", progress = 1f };

            /// <summary>Where the character lands: the middle of the floor.</summary>
            public static Vector3 Anchor()
            {
                var p = Camera(playView).Project(start);
                float tall = HeroHeight * p.z;
                return new Vector3(p.x, p.y - tall / 2f, tall);
            }

            // ---------------------------------------------------------------- boxes

            enum Wall { Front, Right, Back, Left, Top }
            // Corners clockwise from outside: each bit triple picks the high x, y or z.
            static readonly int[][] wallCorners =
            {
                new[] { 2, 3, 1, 0 }, new[] { 3, 7, 5, 1 }, new[] { 7, 6, 4, 5 }, new[] { 6, 2, 0, 4 }, new[] { 6, 7, 3, 2 },
            };
            readonly Vector3[] face = new Vector3[4];

            /// <summary>Projects one side of a box (bits: 1 high x, 2 high y, 4 high z).</summary>
            Vector3[] Project(in BoxCamera camera, Vector3 low, Vector3 high, Wall wall)
            {
                var corners = wallCorners[(int)wall];
                for (int i = 0; i < 4; i++)
                {
                    int c = corners[i];
                    face[i] = camera.Project(new Vector3((c & 1) != 0 ? high.x : low.x, (c & 2) != 0 ? high.y : low.y, (c & 4) != 0 ? high.z : low.z));
                }
                return face;
            }

            static void Bounds(Slot s, float size, out Vector3 low, out Vector3 high)
            {
                var foot = s.Foot;
                float r = (Cell / 2f - Gap) * size;
                low = new Vector3(foot.x - r, foot.y, foot.z - r);
                high = new Vector3(foot.x + r, foot.y + Cell * size, foot.z + r);
            }

            void Box(in BoxCamera camera, Vector3 low, Vector3 high, Color top, Color front, Color side, Color edge, float width)
            {
                for (int w = 0; w < 5; w++)
                {
                    var f = Project(camera, low, high, (Wall)w);
                    if (Facing(f) <= 0f) continue;
                    g.Face(f, w == (int)Wall.Top ? top : w == (int)Wall.Front || w == (int)Wall.Back ? front : side, edge, width);
                }
            }

            static bool Inside(Vector3[] quad, float x, float y)
            {
                for (int i = 0; i < 4; i++)
                {
                    Vector3 a = quad[i], b = quad[(i + 1) % 4];
                    float dx = b.x - a.x, dy = b.y - a.y;
                    // A few units of tolerance around every side.
                    if (dx * (y - a.y) - dy * (x - a.x) < -5f * Mathf.Sqrt(dx * dx + dy * dy)) return false;
                }
                return true;
            }

            bool OnTarget(float x, float y)
            {
                if (!hasTarget) return false;
                var camera = Camera(playView);
                Bounds(target, 1f, out var low, out var high);
                for (int w = 0; w < 5; w++)
                {
                    var f = Project(camera, low, high, (Wall)w);
                    if (Facing(f) > 0f && Inside(f, x, y)) return true;
                }
                return false;
            }

            // ---------------------------------------------------------------- play

            /// <summary>Blinks a random empty cell of the lowest layer that is not full.</summary>
            void Next(Slot? not = null)
            {
                int layer = blocks.Count / PerLayer;
                var free = new List<Slot>();
                for (int i = 0; i < PerLayer; i++)
                {
                    var s = new Slot { x = i % Side, z = i / Side, layer = layer };
                    if (!blocks.Exists(b => b.slot.Same(s))) free.Add(s);
                }
                if (not.HasValue && free.Count > 1) free.RemoveAll(s => s.Same(not.Value));
                target = free[UnityEngine.Random.Range(0, free.Count)];
                hasTarget = true;
                left = allowed = Mix(SlowCell, FastCell, blocks.Count / (Total - 1f)) / Mathf.Sqrt(g.rate);
            }

            void HopTo(Vector3 to)
            {
                hopFrom = HeroFoot(out _);
                hopTo = to;
                hop = 0f;
            }

            Vector3 HeroFoot(out float lift)
            {
                float t = Smooth(hop);
                lift = Sin(Mathf.PI * hop);
                return Vector3.Lerp(hopFrom, hopTo, t);
            }

            static Vector3 OnTop(Slot s) => s.Foot + new Vector3(0f, Cell, 0f);

            public override void Down(float x, float y)
            {
                if (!hasTarget || done) return;
                if (!OnTarget(x, y))
                {
                    shake = .16f;
                    g.synth.Note(150f, .1f, .06f, 90f, 0f, Wave.Triangle);
                    return;
                }
                blocks.Add(new Block { slot = target });
                hasTarget = false;
                wait = NextDelay;
                HopTo(OnTop(target));
                var c = Camera(playView).Project(target.Foot + new Vector3(0f, Cell / 2f, 0f));
                g.Burst(c.x, c.y, blocks.Count % PerLayer == 0 ? 34 : 12);
                g.Press(c.x, c.y);
                float pitch = Mathf.Pow(2f, 2f * blocks.Count / Total);
                g.synth.Note(220f * pitch, .16f, .08f, 330f * pitch);
                if (blocks.Count % PerLayer == 0) g.synth.Note(440f * pitch, .3f, .07f, 660f * pitch, .08f);
                if (blocks.Count == Total) hold = HoldSeconds;
            }

            void Miss()
            {
                var missed = target;
                hasTarget = false;
                wait = NextDelay;
                shake = .3f;
                g.synth.Note(200f, .24f, .1f, 60f, 0f, Wave.Triangle);
                if (blocks.Count > 0)
                {
                    var last = blocks[blocks.Count - 1];
                    blocks.RemoveAt(blocks.Count - 1);
                    last.age = 0f;
                    popped.Add(last);
                    HopTo(blocks.Count > 0 ? OnTop(blocks[blocks.Count - 1].slot) : start);
                }
                Next(missed);
            }

            public override void Update(float dt)
            {
                if (done) return;
                clock += dt;
                shake = Mathf.Max(0f, shake - dt);
                hop = Mathf.Min(1f, hop + dt / HopSeconds);
                foreach (var b in blocks) b.age += dt;
                foreach (var b in popped) b.age += dt;
                popped.RemoveAll(b => b.age >= PopSeconds);
                g.fx.fill = .9f * blocks.Count / Total;
                if (blocks.Count == Total)
                {
                    hold -= dt;
                    if (hold > 0f) return;
                    done = true;
                    g.Finish();
                }
                else if (hasTarget)
                {
                    left -= dt;
                    if (left <= 0f) Miss();
                }
                else if ((wait -= dt) <= 0f) Next();
            }

            // ---------------------------------------------------------------- drawing

            static readonly Vector3 floorLow = new Vector3(-Half, Bottom, -Half), wallHigh = new Vector3(Half, Top, Half);

            public override void Render(in CourseView view)
            {
                bool leaving = view.phase == "exit", playing = view.phase == "play";
                var camera = Camera(view);
                float exit = 1f - view.progress;
                cv.Save();
                if (shake > 0f) cv.Translate(Sin(g.time * 92f) * shake * 24f, Cos(g.time * 65f) * shake * 15f);
                Backdrop(camera);
                BackWalls(camera);
                Filled(camera, 0f);
                // Once every cell is set, the blocks melt into one solid fill.
                float melt = leaving ? Smooth(exit / .32f) : 0f;
                if (melt < 1f) Blocks(camera, playing);
                if (melt > 0f) Filled(camera, Mathf.Max(1f, Goal * melt));
                Frame(camera);
                if (playing) Popped(camera);
                Character(camera, view);
                cv.Restore();
            }

            void Backdrop(in BoxCamera camera)
            {
                // Light strips sink past the column.
                cv.Save();
                cv.Alpha *= camera.solid * .8f;
                for (int i = 0; i < 30; i++)
                {
                    float depth = .5f + i % 3 * .3f, sx = i * 197f % 1200f - 600f;
                    float sy = Mathf.Repeat(i * 211f + g.time * 46f * depth, 760f) - 380f;
                    cv.Line(sx, sy, sx, sy + 26f + i % 4 * 15f, Hex(i % 5 != 0 ? 0x115234 : 0x36a760), i % 3 != 0 ? 1.5f : 3f);
                }
                cv.Restore();
            }

            void BackWalls(in BoxCamera camera)
            {
                for (int w = 0; w < 4; w++)
                {
                    var f = Project(camera, floorLow, wallHigh, (Wall)w);
                    if (Facing(f) >= 0f) continue;
                    g.Face(f, Color.Lerp(Black, Hex(w % 2 == 0 ? 0x07301a : 0x052413), camera.solid), Green, 2.5f);
                }
                // While the column is seen flat, only its front closes the rectangle.
                if (camera.solid >= 1f) return;
                cv.Save();
                cv.Alpha *= 1f - camera.solid;
                for (int w = 0; w < 4; w++)
                {
                    var f = Project(camera, floorLow, wallHigh, (Wall)w);
                    if (Facing(f) > 0f) g.Face(f, Black);
                }
                cv.Restore();
            }

            /// <summary>The green part of the column up to a height, with an even, lit surface.</summary>
            void Filled(in BoxCamera camera, float level)
            {
                var high = new Vector3(Half, level, Half);
                var bright = Glow(Green, 1.1f);
                for (int w = 0; w < 5; w++)
                {
                    var f = Project(camera, floorLow, high, (Wall)w);
                    if (Facing(f) <= 0f) continue;
                    var shade = w == (int)Wall.Top ? Hex(0x2fd864) : w % 2 == 0 ? Hex(0x22b551) : Hex(0x137a37);
                    g.Face(f, Color.Lerp(bright, shade, camera.solid));
                }
                cv.Save();
                cv.Alpha *= camera.solid;
                var rim = Project(camera, floorLow, high, Wall.Top);
                if (Facing(rim) > 0f) g.Face(rim, null, Mint, 2f);
                cv.Restore();
            }

            readonly List<(Slot slot, Block block)> order = new List<(Slot, Block)>();

            void Blocks(BoxCamera camera, bool playing)
            {
                order.Clear();
                foreach (var b in blocks) order.Add((b.slot, b));
                bool ghost = playing && hasTarget;
                if (ghost) order.Add((target, null));
                // We look down from above: lower layers first, then far to near.
                order.Sort((a, b) => a.slot.layer != b.slot.layer ? a.slot.layer.CompareTo(b.slot.layer) : camera.Depth(b.slot.Foot).CompareTo(camera.Depth(a.slot.Foot)));
                foreach (var (slot, block) in order)
                {
                    if (block == null) { Ghost(camera, true); continue; }
                    // Snap in with a little overshoot, still glowing.
                    float t = Clamp(block.age / GrowSeconds), fresh = 1f - Clamp(block.age / .45f);
                    Bounds(slot, .55f + .45f * t + .12f * Sin(Mathf.PI * t), out var low, out var high);
                    Box(camera, low, high, Color.Lerp(Mint, Paper, fresh), Color.Lerp(Green, Mint, fresh), Color.Lerp(Hex(0x1d9d4a), Green, fresh), Hex(0x0a4324), 2.5f);
                }
                if (ghost) Ghost(camera, false);
            }

            /// <summary>The cell to click: see-through, blinking faster and turning red as time runs out.</summary>
            void Ghost(in BoxCamera camera, bool solid)
            {
                float used = 1f - left / allowed, late = Smooth((used - WarnAt) / .2f);
                float t = allowed - left, blink = .5f + .5f * Cos(Tau * (1.9f * t + 2.2f * used * t));
                var color = Color.Lerp(Mint, Coral, late);
                Bounds(target, 1f, out var low, out var high);
                cv.Save();
                cv.Alpha *= Clamp(t / .08f);
                for (int w = 0; w < 5; w++)
                {
                    var f = Project(camera, low, high, (Wall)w);
                    if (Facing(f) <= 0f) continue;
                    var c = color;
                    if (solid)
                    {
                        c.a = (.22f + .42f * blink + .3f * late) * (w == (int)Wall.Top ? 1f : w % 2 == 0 ? .8f : .62f);
                        g.Face(f, c);
                    }
                    else
                    {
                        // The outline stays visible through the blocks in front of it.
                        c.a = .5f + .5f * blink;
                        g.Face(f, null, c, 3f);
                    }
                }
                cv.Restore();
            }

            void Popped(in BoxCamera camera)
            {
                foreach (var b in popped)
                {
                    float t = b.age / PopSeconds;
                    Bounds(b.slot, 1f - .35f * t, out var low, out var high);
                    var fling = new Vector3(0f, 260f * t - 120f * t * t, 0f);
                    cv.Save();
                    cv.Alpha *= 1f - t * t;
                    Box(camera, low + fling, high + fling, Hex(0xffb298), Coral, Hex(0x742f2a), Hex(0x401714), 2.5f);
                    cv.Restore();
                }
            }

            /// <summary>The near edges of the column, which start and end as the frame of the bar.</summary>
            void Frame(in BoxCamera camera)
            {
                float lowest = float.NegativeInfinity;
                int near = 0;
                for (int i = 0; i < 4; i++)
                {
                    float d = -camera.Depth(Corner(i));
                    if (d > lowest) { lowest = d; near = i; }
                }
                for (int i = 0; i < 4; i++)
                {
                    Vector3 a = Corner(i), b = Corner((i + 1) % 4);
                    var f = Project(camera, floorLow, wallHigh, (Wall)i);
                    if (Facing(f) <= 0f) continue;
                    Vector3 p = camera.Project(a), q = camera.Project(b);
                    cv.Line(p.x, p.y, q.x, q.y, Green, 3f);
                }
                for (int i = 0; i < 4; i++)
                {
                    // The far edge is drawn with the back walls; the near one is thin, like glass.
                    if (i == (near + 2) % 4 && camera.solid > 0f) continue;
                    var top = Corner(i);
                    Vector3 p = camera.Project(top), q = camera.Project(new Vector3(top.x, Bottom, top.z));
                    var c = Green;
                    if (i == near) c.a = 1f - .55f * camera.solid;
                    cv.Line(p.x, p.y, q.x, q.y, c, 3f);
                }
            }
            /// <summary>Top corners in wall order: wall i runs from corner i to corner i + 1.</summary>
            static Vector3 Corner(int i) => new Vector3(i == 1 || i == 2 ? Half : -Half, Top, i >= 2 ? Half : -Half);

            void Character(in BoxCamera camera, in CourseView view)
            {
                if (view.phase == "exit" && view.hero <= 0f) return;
                var foot = camera.Project(HeroFoot(out float lift));
                float tall = HeroHeight * foot.z, feet = foot.y - 62f * lift;
                cv.Save();
                // During a bridge Hero() itself fades in at the landing.
                if (!view.bridged) cv.Alpha *= view.hero;
                cv.Ellipse(foot.x, foot.y, 20f * (1f - .4f * lift), 8f * (1f - .4f * lift), HexA(0x00160b, .5f));
                float dir = camera.Project(hopTo).x - camera.Project(hopFrom).x;
                g.Hero(foot.x, feet, tall, new Pose
                {
                    dir = dir < -1f ? -1 : 1, outline = 5f, color = shake > .16f ? Coral : Paper,
                    run = hop < 1f ? 1f : 0f, phase = .64f * Sin(hop * 5.5f), jump = hop < 1f ? lift : 0f, bounce = hop < 1f ? .2f : .8f,
                });
                cv.Restore();
            }
        }
    }
}
