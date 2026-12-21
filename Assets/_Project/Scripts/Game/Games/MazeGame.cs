using System.Collections.Generic;
using UnityEngine;

namespace Endless.Game
{
    public partial class EndlessGame
    {
        /// <summary>A small maze inside the empty end of the bar, seen through the eyes of the character. We go in
        /// through the gap itself; on the way out the maze is shown from above, the bar fills along the way
        /// through it, and that way unrolls into the straight bar. Lengths are cells: x to the right, y up
        /// and z away from the front of the bar, where both the entrance and the exit are.</summary>
        class MazeGame : Mini
        {
            public const float Limit = 20f, SelectSeconds = 1.8f;
            // The front row comes first.
            static readonly string[] layout =
            {
                "#.#####.#",
                "#...#.#.#",
                "#.###.#.#",
                "#.#...#.#",
                "#.#.#.#.#",
                "#...#.#.#",
                "#.###.#.#",
                "#...#...#",
                "#########",
            };
            const int Cols = 9, Rows = 9, Entrance = 1, Exit = 7;
            const float Speed = 3.1f, Radius = .21f, TurnSpeed = 2.6f, MouseTurn = .055f;
            const float Near = .055f, Eye = .44f, Focal = 428f, Horizon = -42f, StartZ = .5f;
            // The gap of the bar is the mouth of the entrance, one cell wide.
            const float GapX = (FlatEdge + FlatCap - 5f) / 2f, GapHalf = FlatHalf - 5f, GapCell = FlatCap - 5f - FlatEdge, Tall = 2f * GapHalf / GapCell;
            // On the way out: canvas units per cell of the map and of the flat bar, which is as wide as a corridor.
            const float MapScale = 53f, BarScale = 2f * FlatHalf, MapFocal = 1500f, MapPitch = 1.02f;

            float px = Entrance + .5f, pz = StartZ, yaw, look, walk, moving, clock;
            bool done;
            /// <summary>When each cell was first entered.</summary>
            readonly Dictionary<int, float> visited = new Dictionary<int, float>();

            public MazeGame(EndlessGame game) : base(game)
            {
                visited[Key(Entrance, 0)] = -1f;
                BuildTrack();
            }

            static int Key(int x, int z) => (z + 2) * 32 + x;
            static bool Inside(int x, int z) => x >= 0 && z >= 0 && x < Cols && z < Rows;
            static bool Wall(int x, int z) => Inside(x, z) && layout[z][x] == '#';
            static bool Walkable(int x, int z) => Inside(x, z) ? !Wall(x, z) : x == Exit && z == -1;

            // ---------------------------------------------------------------- play

            static bool Clear(float x, float z)
            {
                for (int row = Mathf.FloorToInt(z - Radius); row <= Mathf.FloorToInt(z + Radius); row++)
                    for (int col = Mathf.FloorToInt(x - Radius); col <= Mathf.FloorToInt(x + Radius); col++)
                    {
                        if (Walkable(col, row)) continue;
                        float dx = x - Mathf.Clamp(x, col, col + 1), dz = z - Mathf.Clamp(z, row, row + 1);
                        if (dx * dx + dz * dz < Radius * Radius) return false;
                    }
                return true;
            }

            void Look(float dx, float dy)
            {
                yaw = Mathf.Repeat(yaw + dx * MouseTurn + Mathf.PI, Tau) - Mathf.PI;
                look = Clamp(look + dy * MouseTurn * .32f, -.23f, .23f);
            }

            /// <summary>With a finger on the screen, dragging sideways turns the view (half a turn across the screen) while it walks on.</summary>
            public override void Move(float x, float y)
            {
                if (Input.touchCount > 0 && dragFrom != null) Look((x - dragFrom.Value.x) * Mathf.PI / 520f / MouseTurn, 0f);
                dragFrom = new Vector2(x, y);
            }
            public override void Down(float x, float y) => dragFrom = new Vector2(x, y);
            public override void Up() => dragFrom = null;
            Vector2? dragFrom;

            public override void Update(float dt)
            {
                if (done) return;
#if UNITY_EDITOR
                if (!g.DebugIgnoreMouse)
#endif
                    if (Cursor.lockState == CursorLockMode.Locked && Input.touchCount == 0) Look(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
                while (dt > 0f && !done)
                {
                    float step = Mathf.Min(dt, 1f / 90f);
                    Walk(step);
                    dt -= step;
                }
            }

            void Walk(float dt)
            {
                clock += dt;
                float Held(KeyCode k) => g.held.Contains(k) ? 1f : 0f;
                yaw = Mathf.Repeat(yaw + (Held(KeyCode.RightArrow) - Held(KeyCode.LeftArrow)) * TurnSpeed * dt + Mathf.PI, Tau) - Mathf.PI;
                float side = Held(KeyCode.D) - Held(KeyCode.A);
                // A held mouse button walks on, too.
                float forward = (g.IsDown(KeyCode.W, KeyCode.UpArrow) || g.contact != null ? 1f : 0f) - (g.IsDown(KeyCode.S, KeyCode.DownArrow) ? 1f : 0f);
                float size = Mathf.Sqrt(side * side + forward * forward), pace = Speed * Mathf.Sqrt(g.rate) * dt, gone = 0f;
                if (size > 0f)
                {
                    float sin = Sin(yaw), cos = Cos(yaw), step = pace / size;
                    float x = px + (cos * side + sin * forward) * step, z = pz + (cos * forward - sin * side) * step;
                    if (!Clear(x, z))
                    {
                        // Slide along the wall.
                        if (!Clear(x, pz)) x = px;
                        if (!Clear(x, z)) z = pz;
                    }
                    gone = Mathf.Sqrt(Sq(x - px) + Sq(z - pz));
                    px = x;
                    pz = z;
                }
                moving = Mix(moving, Clamp(gone / pace), 1f - Mathf.Exp(-12f * dt));
                walk += gone * 6.4f;
                int cell = Key(Mathf.FloorToInt(px), Mathf.FloorToInt(pz));
                if (!visited.ContainsKey(cell))
                {
                    visited[cell] = clock;
                    g.synth.Note(300f + 14f * visited.Count, .09f, .03f);
                }
                if (pz > -.2f) return;
                done = true;
                g.synth.Note(392f, .22f, .09f, 587f);
                g.synth.Note(587f, .28f, .08f, 784f, .1f);
                g.Finish();
            }

            // ---------------------------------------------------------------- camera

            struct MazeCamera
            {
                public Vector3 eye;
                public float focal, x, y, sy, cy, sp, cp;
                public void Turn(float yaw, float pitch) { sy = Sin(yaw); cy = Cos(yaw); sp = Sin(pitch); cp = Cos(pitch); }
                /// <summary>To the right, up, and ahead of the camera.</summary>
                public Vector3 View(Vector3 p)
                {
                    p -= eye;
                    float ahead = p.x * sy + p.z * cy;
                    return new Vector3(p.x * cy - p.z * sy, ahead * sp + p.y * cp, ahead * cp - p.y * sp);
                }
                public Vector3 Flatten(Vector3 v) => new Vector3(x + v.x * focal / v.z, y - v.y * focal / v.z, 0f);
                /// <summary>Puts the eye where 'at' shows up at (x, y) with this many units per cell.</summary>
                public void Frame(Vector3 at, float scale) => eye = at - new Vector3(sy * cp, -sp, cy * cp) * (focal / scale);
            }
            MazeCamera camera;
            /// <summary>0 in the corridors, 1 above the map.</summary>
            float above;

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
                    float lp = p.z - Near, lq = q.z - Near;
                    if (lp >= 0f) shape.Add(camera.Flatten(p));
                    if (lp >= 0f != lq >= 0f) shape.Add(camera.Flatten(Vector3.Lerp(p, q, lp / (lp - lq))));
                }
                return shape.Count >= 3;
            }

            void Line(Vector3 a, Vector3 b, Color color, float width)
            {
                Vector3 p = camera.View(a), q = camera.View(b);
                float lp = p.z - Near, lq = q.z - Near;
                if (lp < 0f && lq < 0f) return;
                if (lp < 0f) p = Vector3.Lerp(p, q, lp / (lp - lq));
                else if (lq < 0f) q = Vector3.Lerp(q, p, lq / (lq - lp));
                p = camera.Flatten(p);
                q = camera.Flatten(q);
                cv.Line(p.x, p.y, q.x, q.y, color, width);
            }

            float Far(float x, float z) => Mathf.Sqrt(Sq(x - camera.eye.x) + Sq(z - camera.eye.z));
            /// <summary>Darker with the distance in the corridors, even on the map.</summary>
            float Light(float x, float z) => Mix(.16f + .84f / (1f + Sq(Far(x, z) * .24f)), .85f, above);
            float Thin(float x, float z, float width) => Mix(Mathf.Clamp(width * 1.6f / (Far(x, z) + .3f), .8f, width), 1.6f, above);
            static Color Shade(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

            // ---------------------------------------------------------------- the maze

            readonly List<(int far, int x, int z)> order = new List<(int, int, int)>(Cols * Rows);

            /// <param name="tall">Height of the walls.</param>
            void Maze(float tall)
            {
                Floor();
                if (above < .5f) Gates(tall);
                Walls(tall);
            }

            void Walls(float tall)
            {
                // Far cells first: along any line of sight the cells only get farther, counted in steps.
                int ex = Mathf.FloorToInt(camera.eye.x), ez = Mathf.FloorToInt(camera.eye.z);
                order.Clear();
                for (int z = 0; z < Rows; z++)
                    for (int x = 0; x < Cols; x++)
                        if (Wall(x, z)) order.Add((Mathf.Abs(x - ex) + Mathf.Abs(z - ez), x, z));
                order.Sort((a, b) => b.far != a.far ? b.far - a.far : a.z != b.z ? b.z - a.z : a.x - b.x);
                foreach (var (_, x, z) in order) Block(x, z, tall);
            }

            void Floor()
            {
                for (int z = -1; z < Rows; z++)
                    for (int x = 0; x < Cols; x++)
                    {
                        if (!Walkable(x, z) || z < 0 && above > .5f) continue;
                        const float m = .006f;
                        if (!Project(new Vector3(x + m, 0f, z + 1 - m), new Vector3(x + 1 - m, 0f, z + 1 - m), new Vector3(x + 1 - m, 0f, z + m), new Vector3(x + m, 0f, z + m))) continue;
                        float light = Light(x + .5f, z + .5f);
                        g.Face(shape, Shade(Hex((x + z) % 2 == 0 ? 0x0f3a25 : 0x0a2c1b), light));
                        if (!visited.TryGetValue(Key(x, z), out float since)) continue;
                        var ink = Shade(Green, light * Mix(.62f, .2f, above));
                        ink.a = Smooth((clock - since) / .18f);
                        g.Face(shape, ink);
                    }
            }

            /// <summary>The closed entrance behind us, where the fill of the bar ends, and the frame of the exit.</summary>
            void Gates(float tall)
            {
                if (Project(new Vector3(Entrance + 1, tall, 0f), new Vector3(Entrance, tall, 0f), new Vector3(Entrance, 0f, 0f), new Vector3(Entrance + 1, 0f, 0f)) && Facing(shape) > 0f)
                    g.Face(shape, Shade(Green, .7f * Light(Entrance + .5f, 0f)), Mint, 2f);
                if (camera.eye.z < 0f) return;
                float a = Exit + .03f, b = Exit + .97f, t = tall * .97f, width = Thin(Exit + .5f, 0f, 12f);
                if (Project(new Vector3(b, t, 0f), new Vector3(a, t, 0f), new Vector3(a, 0f, 0f), new Vector3(b, 0f, 0f)))
                {
                    var veil = Green;
                    veil.a = .1f + .08f * g.BeatKick();
                    g.Face(shape, veil);
                }
                var glow = Glow(Mint, 1.1f + .5f * g.BeatKick());
                Line(new Vector3(a, 0f, 0f), new Vector3(a, t, 0f), glow, width);
                Line(new Vector3(b, 0f, 0f), new Vector3(b, t, 0f), glow, width);
                Line(new Vector3(a, t, 0f), new Vector3(b, t, 0f), glow, width);
                Line(new Vector3(a, 0f, 0f), new Vector3(b, 0f, 0f), glow, width);
            }

            static readonly Vector2Int[] ways = { new Vector2Int(0, 1), new Vector2Int(1, 0), new Vector2Int(0, -1), new Vector2Int(-1, 0) };

            void Block(int x, int z, float tall)
            {
                bool over = camera.eye.y > tall;
                foreach (var d in ways)
                {
                    int ox = x - d.x, oz = z - d.y; // the open cell this side looks into
                    if (Wall(ox, oz)) continue;
                    // Looking along d, a is on the left and b on the right.
                    Vector3 mid = new Vector3(x + .5f - d.x * .5f, 0f, z + .5f - d.y * .5f), right = new Vector3(d.y, 0f, -d.x) * .5f;
                    Vector3 a = mid - right, b = mid + right;
                    Vector3 Up(Vector3 p, float h) => new Vector3(p.x, h * tall, p.z);
                    float light = Light(mid.x, mid.z), width = Thin(mid.x, mid.z, 5f);
                    var line = Shade(Green, light);
                    if (Project(Up(a, 1f), Up(b, 1f), b, a) && Facing(shape) > 0f)
                    {
                        g.Face(shape, Shade(Hex(d.x == 0 ? 0x10573a : 0x0b4029), light));
                        // A gauge runs along the walls and is filled where we have been.
                        bool been = visited.ContainsKey(Key(ox, oz));
                        if (above < .5f && Project(Up(a, .52f), Up(b, .52f), Up(b, .38f), Up(a, .38f)))
                            g.Face(shape, been ? Shade(Green, light * .9f) : Shade(Hex(0x03140b), light));
                        Line(a, b, line, width * .7f);
                        // Upright edges only where the wall ends or turns.
                        for (int s = -1; s <= 1; s += 2)
                        {
                            int tx = s * d.y, tz = -s * d.x;
                            if (Wall(x + tx, z + tz) && !Wall(ox + tx, oz + tz)) continue;
                            var p = s < 0 ? a : b;
                            Line(p, Up(p, 1f), Shade(line, .6f), width * .7f);
                        }
                        if (!over) Line(Up(a, 1f), Up(b, 1f), line, width);
                    }
                }
                if (!over) return;
                if (Project(new Vector3(x, tall, z + 1), new Vector3(x + 1, tall, z + 1), new Vector3(x + 1, tall, z), new Vector3(x, tall, z)))
                    g.Face(shape, Shade(Hex(0x176139), Light(x + .5f, z + .5f) * .8f));
                foreach (var d in ways)
                {
                    if (Wall(x - d.x, z - d.y)) continue;
                    Vector3 mid = new Vector3(x + .5f - d.x * .5f, tall, z + .5f - d.y * .5f), right = new Vector3(d.y, 0f, -d.x) * .5f;
                    Line(mid - right, mid + right, Shade(Green, .7f), 1.8f);
                }
            }

            // ---------------------------------------------------------------- the way through, as the bar

            static List<Vector2Int> Route()
            {
                var from = new Dictionary<Vector2Int, Vector2Int>();
                var queue = new Queue<Vector2Int>();
                Vector2Int start = new Vector2Int(Entrance, 0), end = new Vector2Int(Exit, 0);
                queue.Enqueue(start);
                from[start] = start;
                while (queue.Count > 0)
                {
                    var c = queue.Dequeue();
                    foreach (var d in ways)
                    {
                        var n = c + d;
                        if (!Inside(n.x, n.y) || Wall(n.x, n.y) || from.ContainsKey(n)) continue;
                        from[n] = c;
                        queue.Enqueue(n);
                    }
                }
                var way = new List<Vector2Int> { end };
                while (way[way.Count - 1] != start) way.Add(from[way[way.Count - 1]]);
                way.Reverse();
                return way;
            }

            // The middle line of the bar in short steps: their directions (0 along x, a quarter turn along z) and
            // lengths. It comes from the left in front of the maze, goes through it, and ends with the bar's cap.
            readonly List<(float angle, float length)> steps = new List<(float, float)>(400);
            const int Before = 16;
            static readonly Vector2 TrackEnd = new Vector2(Exit + 2f, -.5f);
            float trackLength, fillLength;

            void BuildTrack()
            {
                var cells = new List<Vector2Int>();
                for (int i = Before; i >= 0; i--) cells.Add(new Vector2Int(Entrance - i, -1));
                cells.AddRange(Route());
                cells.Add(new Vector2Int(Exit, -1));
                cells.Add(new Vector2Int(Exit + 1, -1));
                cells.Add(new Vector2Int(Exit + 2, -1));
                Vector2 Way(int i) => cells[i] - cells[i - 1];
                // The last cell is only there to give the cap its direction.
                for (int i = 1; i + 1 < cells.Count; i++)
                {
                    Vector2 into = Way(i), outOf = Way(i + 1);
                    float a = Mathf.Atan2(into.y, into.x), b = Mathf.Atan2(outOf.y, outOf.x), turn = Mathf.Repeat(b - a + Mathf.PI, Tau) - Mathf.PI;
                    // Angles add up, so that unrolling never jumps by a full turn.
                    float from = steps.Count > 0 ? Mathf.Round((heading - a) / Tau) * Tau + a : a;
                    bool last = i + 2 == cells.Count;
                    int n = last ? 30 : 10;
                    float length = Mathf.Abs(turn) > .01f ? Mathf.PI / 4f : 1f;
                    for (int k = 0; k < n; k++) steps.Add((from + turn * (k + .5f) / n, length / n));
                    heading = from + turn;
                    trackLength += length;
                    if (!last) fillLength = trackLength;
                }
            }
            float heading;

            readonly List<Vector2> middle = new List<Vector2>(400), left = new List<Vector2>(400), right = new List<Vector2>(400), outline = new List<Vector2>(800);

            /// <summary>Where the fill ends once it is full, on the floor and (z) the direction there.</summary>
            Vector3 fillEnd;

            /// <summary>Lays the middle line out on the floor from its end backwards; 1 straightens it.</summary>
            void Unroll(float straight)
            {
                middle.Clear();
                var p = TrackEnd;
                middle.Add(p);
                float gone = trackLength;
                for (int i = steps.Count - 1; i >= 0; i--)
                {
                    float a = steps[i].angle * (1f - straight);
                    if (gone > fillLength - .001f) fillEnd = new Vector3(p.x, p.y, a);
                    p -= new Vector2(Cos(a), Sin(a)) * steps[i].length;
                    gone -= steps[i].length;
                    middle.Add(p);
                }
                middle.Reverse();
            }

            /// <summary>The borders of a strip along the middle line, up to a length, on the canvas.</summary>
            void Strip(float half, float until, float straight, bool cap)
            {
                left.Clear();
                right.Clear();
                float at = 0f;
                for (int i = 0; i < middle.Count; i++)
                {
                    float a = steps[Mathf.Min(i, steps.Count - 1)].angle;
                    if (i > 0 && i < steps.Count) a = (a + steps[i - 1].angle) / 2f;
                    a *= 1f - straight;
                    var p = middle[i];
                    float length = i < steps.Count ? steps[i].length : 0f, wide = half;
                    bool last = i == middle.Count - 1 || at + length >= until;
                    if (last && i + 1 < middle.Count) { p = Vector2.Lerp(p, middle[i + 1], Clamp((until - at) / length)); at = until; }
                    if (cap) wide *= Mathf.Sqrt(Clamp(1f - Sq(Clamp(1f - (trackLength - at) / .5f))));
                    var n = new Vector2(-Sin(a), Cos(a)) * wide;
                    left.Add(camera.Flatten(camera.View(new Vector3(p.x + n.x, .01f, p.y + n.y))));
                    right.Add(camera.Flatten(camera.View(new Vector3(p.x - n.x, .01f, p.y - n.y))));
                    if (last) break;
                    at += length;
                }
            }

            /// <param name="fill">0 to 1, from the entrance to the exit.</param>
            void Track(float fill, float straight)
            {
                Unroll(straight);
                Strip(.5f, trackLength, straight, true);
                cv.Ribbon(left, right, _ => Black);
                outline.Clear();
                outline.AddRange(left);
                for (int i = right.Count - 1; i >= 0; i--) outline.Add(right[i]);
                cv.Stroke(outline, Glow(Green, 1.1f), 3f);
                Strip(GapHalf / BarScale, Mix(Before - .8f, fillLength, fill), straight, false);
                cv.Ribbon(left, right, _ => Glow(Green, 1.3f));
                int end = left.Count - 1;
                if (fill > 0f && fill < 1f) cv.Line(left[end].x, left[end].y, right[end].x, right[end].y, Glow(Paper, 1.3f), 5f);
            }

            // ---------------------------------------------------------------- drawing

            public override void Render(in CourseView view)
            {
                if (view.phase == "exit") { Leave(view, 1f - view.progress); return; }
                above = 0f;
                float stride = Sin(walk) * moving;
                camera = new MazeCamera { eye = new Vector3(px, Eye + .016f * stride, pz), focal = Focal, y = Horizon + 620f * look };
                camera.Turn(yaw, 0f);
                if (view.phase == "enter") Enter(view.progress, view.bridged);
                else Maze(Tall);
            }

            /// <summary>Straight on through the gap of the bar, which is the mouth of the entrance.</summary>
            void Enter(float p, bool bridged)
            {
                const float away = Focal / GapCell;
                float go = Smooth((p - .12f) / .88f), centre = Smooth((p - .12f) / .6f), z = Mix(-away, StartZ, go), alpha = cv.Alpha;
                float x = Mix(GapX, 0f, centre), y = Mix(0f, Horizon, centre), lit = Smooth(p / .3f), zoom = Focal / Mathf.Max(-z, .001f) / GapCell;
                camera.eye = new Vector3(Entrance + .5f, Mix(Tall / 2f, Eye, centre), z);
                camera.x = x;
                camera.y = y;
                // The mouth as the camera sees it; the bar around it keeps its place.
                bool outside = z < -.12f;
                float middleY = y + (camera.eye.y - Tall / 2f) * zoom * GapCell, half = GapHalf * zoom, wide = GapCell * zoom;
                if (outside)
                {
                    cv.Save();
                    cv.Translate(x, middleY);
                    cv.Scale(zoom, zoom);
                    cv.Translate(-GapX, 0f);
                    cv.Rect(-1300f, -FlatHalf, 1300f + FlatCap, 2f * FlatHalf, 0f, FlatHalf, FlatHalf, 0f, Black);
                    cv.Restore();
                }
                cv.Save();
                if (outside) cv.ClipRect(x - wide / 2f, middleY - half, wide, 2f * half);
                cv.Alpha = alpha * lit;
                Maze(Tall);
                Runner(p);
                cv.Restore();
                if (outside)
                {
                    cv.Save();
                    cv.Translate(x, middleY);
                    cv.Scale(zoom, zoom);
                    cv.Translate(-GapX, 0f);
                    const float inner = FlatCap - 5f;
                    // The gap ends in the round cap: cover the corners outside it.
                    for (int s = -1; s <= 1; s += 2)
                    {
                        cv.MoveTo(inner + 1f, s * (GapHalf + 1f));
                        for (int i = 0; i <= 10; i++)
                        {
                            float a = Mathf.PI / 2f * i / 10f;
                            cv.LineTo(inner - GapHalf + GapHalf * Cos(a), s * GapHalf * Sin(a));
                        }
                        cv.FillPath(Black);
                    }
                    cv.Rect(-1300f, -GapHalf, 1300f + FlatEdge, 2f * GapHalf, 0f, Glow(Green, 1.3f));
                    cv.StrokeRect(-1300f, -FlatHalf, 1300f + FlatCap, 2f * FlatHalf, FlatHalf, Glow(Green, 1.1f), 3f);
                    cv.Alpha = alpha * (1f - Smooth((p - .1f) / .3f));
                    float dive = bridged && g.mode == "change" ? g.fx.dive : 1f;
                    g.Divisions(79f * (1f + 9f * dive) / 10f, dive, 12f, FlatCap - 5f, -1300f, FlatHalf + 5f, 0f);
                    cv.Restore();
                }
                if (p < HopEnd) Hop(p, bridged);
            }

            // The character lands on the bar, runs to the gap, hops down into it and runs ahead of us.
            const float RunEnd = .16f, HopEnd = .3f, LandX = 236f, OnBar = 62f, InMaze = .62f;
            public static Vector3 Anchor() => new Vector3(LandX, -FlatHalf - OnBar / 2f, OnBar);

            /// <summary>The floor in the mouth of the entrance, on the canvas, and the size of the character there.</summary>
            Vector3 Sill(float z)
            {
                var v = camera.View(new Vector3(Entrance + .5f, 0f, z));
                var f = camera.Flatten(v);
                return new Vector3(f.x, f.y, InMaze * camera.focal / v.z);
            }

            void Hop(float p, bool bridged)
            {
                float run = Clamp(p / RunEnd), hop = Clamp((p - RunEnd) / (HopEnd - RunEnd));
                var sill = Sill(.05f);
                const float edge = FlatEdge - 8f;
                float x = hop > 0f ? Mix(edge, sill.x, hop) : Mix(LandX, edge, run), y = hop > 0f ? Mix(-FlatHalf, sill.y, hop * hop) - 46f * Sin(Mathf.PI * hop) : -FlatHalf;
                cv.Save();
                cv.Translate(0f, 0f, -22f);
                if (!bridged) cv.Alpha *= Clamp(p / .08f);
                g.Pictogram(x, y, Mix(OnBar, sill.z, hop), new Pose { run = 1f, phase = 2f + run * 9f + hop * 2f, jump = Sin(Mathf.PI * hop), lean = 5f, outline = 4f }, .22f * Rebound(p / .1f) + .15f * Sin(Mathf.PI * hop));
                cv.Restore();
            }

            /// <summary>Inside, until the camera has caught up and looks through the character's eyes.</summary>
            void Runner(float p)
            {
                if (p < HopEnd) return;
                float z = .05f + 1.25f * Clamp((p - HopEnd) / .5f), gap = z - camera.eye.z, alpha = Smooth((gap - .85f) / .6f);
                if (alpha <= 0f) return;
                var sill = Sill(z);
                cv.Save();
                cv.Alpha *= alpha;
                cv.Ellipse(sill.x, sill.y, sill.z * .3f, sill.z * .07f, HexA(0x000a05, .7f));
                g.Pictogram(sill.x, sill.y, sill.z, new Pose { run = 1f, phase = 13f + (p - HopEnd) * 46f, lean = 2f, outline = 4f }, .16f * Rebound((p - HopEnd) / .18f));
                cv.Restore();
            }

            /// <summary>Up above the maze, the fill runs along the way through it, and that unrolls into the bar.</summary>
            void Leave(in CourseView view, float p)
            {
                float rise = Smooth(p / .27f), fill = Ease.Power1InOut(Clamp((p - .24f) / .36f)), straight = Smooth((p - .66f) / .28f), alpha = cv.Alpha;
                above = rise;
                // From the character's eyes to the map.
                var map = new MazeCamera { focal = MapFocal, x = 0f, y = 6f };
                map.Turn(0f, MapPitch);
                map.Frame(new Vector3(Cols / 2f, 0f, 3.7f), MapScale);
                float focal = Mathf.Exp(Mix(Mathf.Log(Focal), Mathf.Log(MapFocal), rise));
                // Straight up at first, looking down on the maze, and only then back to where the map is read from.
                var eye = Vector3.Lerp(new Vector3(px, Eye, pz), map.eye, rise * rise);
                eye.y = Mix(Eye, map.eye.y, Mix(rise, Clamp(p / .27f), .5f * (1f - rise)));
                // A quick step back through the gate, so the dark outside is not all there is to see.
                eye.z += 1.8f * Smooth(p / .045f) * (1f - rise) + 1.6f * Sin(Mathf.PI * rise);
                camera = new MazeCamera
                {
                    eye = eye, focal = focal, y = Mix(Horizon + 620f * look, map.y, rise),
                };
                camera.Turn(yaw * (1f - Smooth(p / .2f)), Mix(1.45f * Smooth(p / .06f), MapPitch, Smooth((p - .08f) / .19f)));
                if (straight > 0f)
                {
                    // Then straight down on the bar: its cap settles where the flat bar has it.
                    camera.x = Mix(0f, FlatCap, straight);
                    camera.y = Mix(map.y, 0f, straight);
                    camera.Turn(0f, Mix(MapPitch, Mathf.PI / 2f, straight));
                    camera.Frame(Vector3.Lerp(new Vector3(Cols / 2f, 0f, 3.7f), new Vector3(TrackEnd.x, .01f, TrackEnd.y), straight), Mathf.Exp(Mix(Mathf.Log(MapScale), Mathf.Log(BarScale), straight)));
                }
                // The walls sink as we rise, and then vanish under the bar.
                float tall = Tall * Mix(1f, .42f, rise) * (1f - Smooth((p - .58f) / .07f)), gone = Smooth((p - .62f) / .1f), track = Smooth((p - .14f) / .12f);
                bool onTop = p > .64f;
                cv.Alpha = alpha * (1f - gone);
                if (gone < 1f)
                {
                    Floor();
                    if (above < .5f) Gates(tall);
                }
                if (!onTop && track > 0f) { cv.Alpha = alpha * track; Track(fill, 0f); }
                cv.Alpha = alpha * (1f - gone);
                if (gone < 1f) Walls(Mathf.Max(tall, .001f));
                cv.Alpha = alpha;
                if (onTop) Track(fill, straight);
                if (p > .93f)
                {
                    cv.Save();
                    cv.Alpha *= Smooth((p - .93f) / .07f);
                    g.Divisions(79f, 1f, 12f, FlatCap - 5f, -700f, FlatHalf + 5f, 0f);
                    cv.Restore();
                }
                if (track <= 0f || view.hero <= 0f) return;

                // The character walks out of the gate and waits for the fill, then rides it as it unrolls.
                float walkOut = Smooth((p - .2f) / .14f);
                var spot = Vector2.Lerp(new Vector2(px, pz), fillEnd, walkOut);
                var v = camera.View(new Vector3(spot.x, 0f, spot.y));
                if (v.z < .5f) return;
                var f = camera.Flatten(v);
                float scale = camera.focal / v.z, size = Mix(.95f * MapScale, 70f, straight), hop = Sin(Mathf.PI * Clamp((p - .6f) / .07f));
                cv.Save();
                cv.Alpha = alpha * track;
                g.Hero(f.x, f.y + Mix(6f, -FlatHalf + 2f, straight) - 16f * hop, Mathf.Min(size, scale * 1.3f), new Pose
                {
                    run = walkOut > 0f && walkOut < 1f ? 1f : 0f, phase = p * 70f, outline = 4f, lean = 3f, stretch = .3f * Rebound((p - .67f) / .12f),
                });
                cv.Restore();
            }
        }
    }
}
