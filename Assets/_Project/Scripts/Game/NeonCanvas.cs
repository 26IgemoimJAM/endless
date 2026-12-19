using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Endless.Game
{
    /// <summary>
    /// Immediate-mode drawing into one dynamic mesh, with a Canvas 2D-like API so the web
    /// prototype's drawing code ports almost line for line. Coordinates are canvas units
    /// (x right, y down); z is depth (positive = away from the camera). Shapes can be flat or
    /// extruded (slabs, domes) so the scene reads as real 3D.
    /// </summary>
    public partial class NeonCanvas
    {
        public readonly Mesh Mesh;
        public float Alpha = 1f;

        readonly List<Vector3> verts = new List<Vector3>(8192);
        readonly List<Color> colors = new List<Color>(8192);
        readonly List<int> tris = new List<int>(16384);
        readonly List<Vector3> uvs = new List<Vector3>(8192); // xy = font atlas, z = font (0: none, 1 + index)
        readonly Stack<(Matrix4x4, float, List<Vector3>)> stack = new Stack<(Matrix4x4, float, List<Vector3>)>();
        readonly List<Vector2> path = new List<Vector2>(64);
        readonly List<Vector2> path2 = new List<Vector2>(64);
        Matrix4x4 m = Matrix4x4.identity;

        // Each primitive is pulled a hair toward the camera, in drawing order. With ZTest Less this
        // gives canvas painter ordering on coplanar shapes without z-fighting, and overlapping
        // triangles of one primitive (a polyline's joints) never blend twice.
        const float LayerStep = .01f;
        float bias;
        int hold;

        void Layer()
        {
            if (hold == 0) bias += LayerStep;
        }

        static readonly Vector3 Light = new Vector3(-.45f, -.75f, -.5f).normalized; // canvas space: toward a light at top-left, in front

        public NeonCanvas()
        {
            Mesh = new Mesh { name = "NeonCanvas", indexFormat = IndexFormat.UInt32 };
            Mesh.MarkDynamic();
        }

        // ------------------------------------------------------------------ frame + state

        public void Begin()
        {
            verts.Clear();
            colors.Clear();
            uvs.Clear();
            tris.Clear();
            stack.Clear();
            m = Matrix4x4.identity;
            Alpha = 1f;
            bias = 0f;
            hold = 0;
            clip = null;
        }

        public void End()
        {
            Mesh.Clear();
            Mesh.SetVertices(verts);
            Mesh.SetColors(colors);
            Mesh.SetUVs(0, uvs);
            Mesh.SetTriangles(tris, 0, false);
            Mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
        }

        public void Save() => stack.Push((m, Alpha, clip));

        public void Restore()
        {
            if (stack.Count == 0) return;
            (m, Alpha, clip) = stack.Pop();
        }

        public void Translate(float x, float y, float z = 0f) => m *= Matrix4x4.Translate(new Vector3(x, -y, z));
        /// <summary>Canvas rotate(): positive turns clockwise on screen.</summary>
        public void Rotate(float radians) => m *= Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, -radians * Mathf.Rad2Deg));
        public void Scale(float sx, float sy, float sz = 1f) => m *= Matrix4x4.Scale(new Vector3(sx, sy, sz));
        /// <summary>A rotation in 3D, Euler degrees about the screen's x (tilt), y (turn) and z axes.</summary>
        public void Rotate3D(float x, float y, float z = 0f) => m *= Matrix4x4.Rotate(Quaternion.Euler(x, y, z));

        Vector3 P(float x, float y, float z = 0f) => m.MultiplyPoint3x4(new Vector3(x, -y, z)) - new Vector3(0f, 0f, bias);

        Color A(Color c)
        {
            c.a *= Alpha;
            return c;
        }

        int V(Vector3 p, Color c, Vector3 uv = default)
        {
            verts.Add(p);
            colors.Add(c);
            uvs.Add(uv);
            return verts.Count - 1;
        }

        void Tri(int a, int b, int c)
        {
            if (clip != null) { ClipTri(a, b, c); return; }
            AddTri(a, b, c);
        }

        void AddTri(int a, int b, int c)
        {
            tris.Add(a);
            tris.Add(b);
            tris.Add(c);
        }

        // ------------------------------------------------------------------ paths

        static int Segments(float r) => r < .5f ? 1 : Mathf.Clamp(Mathf.CeilToInt(r / 3f), 4, 12);

        /// <summary>Clockwise (on screen) outline of a rounded rect. Radii: top-left, top-right, bottom-right, bottom-left.</summary>
        static void RoundRectPath(List<Vector2> o, float x, float y, float w, float h, float tl, float tr, float br, float bl, int segments = 0)
        {
            o.Clear();
            float lim = Mathf.Min(w, h) / 2f;
            tl = Mathf.Clamp(tl, 0f, lim); tr = Mathf.Clamp(tr, 0f, lim);
            br = Mathf.Clamp(br, 0f, lim); bl = Mathf.Clamp(bl, 0f, lim);
            int s = segments > 0 ? segments : Segments(Mathf.Max(Mathf.Max(tl, tr), Mathf.Max(br, bl)));
            Corner(o, x + tl, y + tl, tl, Mathf.PI, s);
            Corner(o, x + w - tr, y + tr, tr, 1.5f * Mathf.PI, s);
            Corner(o, x + w - br, y + h - br, br, 0f, s);
            Corner(o, x + bl, y + h - bl, bl, .5f * Mathf.PI, s);
        }

        static void Corner(List<Vector2> o, float cx, float cy, float r, float a0, int s)
        {
            for (int i = 0; i <= s; i++)
            {
                float a = a0 + .5f * Mathf.PI * i / s;
                o.Add(new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r));
            }
        }

        void Fan(List<Vector2> p, Vector2 center, float z, Color c)
        {
            int ci = V(P(center.x, center.y, z), c);
            int first = verts.Count;
            foreach (var q in p) V(P(q.x, q.y, z), c);
            for (int i = 0; i < p.Count; i++)
                Tri(ci, first + i, first + (i + 1) % p.Count);
        }

        void Strip(List<Vector2> outer, List<Vector2> inner, float z, Color c)
        {
            int n = outer.Count;
            int o0 = verts.Count;
            for (int i = 0; i < n; i++)
            {
                V(P(outer[i].x, outer[i].y, z), c);
                V(P(inner[i].x, inner[i].y, z), c);
            }
            for (int i = 0; i < n; i++)
            {
                int a = o0 + 2 * i, b = o0 + 2 * ((i + 1) % n);
                Tri(a, b, a + 1);
                Tri(b, b + 1, a + 1);
            }
        }

        // ------------------------------------------------------------------ primitives

        public void Rect(float x, float y, float w, float h, float r, Color color) => Rect(x, y, w, h, r, r, r, r, color);

        public void Rect(float x, float y, float w, float h, float tl, float tr, float br, float bl, Color color)
        {
            Layer();
            if (w <= 0f || h <= 0f) return;
            var c = A(color);
            if (c.a <= .002f) return;
            RoundRectPath(path, x, y, w, h, tl, tr, br, bl);
            Fan(path, new Vector2(x + w / 2f, y + h / 2f), 0f, c);
        }

        public void StrokeRect(float x, float y, float w, float h, float r, Color color, float width)
        {
            Layer();
            var c = A(color);
            if (c.a <= .002f || w <= 0f || h <= 0f) return;
            float hw = width / 2f;
            if (w <= width || h <= width)
            {
                Rect(x - hw, y - hw, w + width, h + width, r + hw, color);
                return;
            }
            // Both outlines need the same point count for the strip: use the outer corner's.
            float ro = Mathf.Min(r + hw, Mathf.Min(w + width, h + width) / 2f);
            int segments = Segments(ro);
            RoundRectPath(path, x - hw, y - hw, w + width, h + width, r + hw, r + hw, r + hw, r + hw, segments);
            float ri = Mathf.Max(0f, r - hw);
            RoundRectPath(path2, x + hw, y + hw, w - width, h - width, ri, ri, ri, ri, segments);
            if (path.Count != path2.Count) { Rect(x - hw, y - hw, w + width, h + width, r + hw, color); return; }
            Strip(path, path2, 0f, c);
        }

        /// <summary>A rounded slab: front face on the canvas plane, extruded <paramref name="depth"/> away from the camera.</summary>
        public void Slab(float x, float y, float w, float h, float r, float depth, Color front, Color side) =>
            Slab(x, y, w, h, r, r, r, r, depth, front, side);

        public void Slab(float x, float y, float w, float h, float tl, float tr, float br, float bl, float depth, Color front, Color side)
        {
            Layer();
            if (w <= 0f || h <= 0f) return;
            var f = A(front);
            var s = A(side);
            s.a *= s.a * s.a; // sides vanish faster than the face while fading
            if (f.a <= .002f) return;
            RoundRectPath(path, x, y, w, h, tl, tr, br, bl);
            if (depth > .01f)
            {
                int n = path.Count;
                for (int i = 0; i < n; i++)
                {
                    var p0 = path[i];
                    var p1 = path[(i + 1) % n];
                    var d = p1 - p0;
                    if (d.sqrMagnitude < 1e-6f) continue;
                    var nrm = new Vector3(d.y, -d.x, 0f).normalized;
                    float shade = .5f + .55f * Mathf.Max(0f, Vector3.Dot(nrm, Light));
                    var c = new Color(s.r * shade, s.g * shade, s.b * shade, s.a);
                    int a = V(P(p0.x, p0.y, 0f), c);
                    int b = V(P(p1.x, p1.y, 0f), c);
                    int e = V(P(p1.x, p1.y, depth), c);
                    int g = V(P(p0.x, p0.y, depth), c);
                    Tri(a, b, e);
                    Tri(a, e, g);
                }
                Fan(path, new Vector2(x + w / 2f, y + h / 2f), depth, new Color(s.r * .4f, s.g * .4f, s.b * .4f, s.a));
            }
            Fan(path, new Vector2(x + w / 2f, y + h / 2f), 0f, f);
        }

        public void Circle(float x, float y, float r, Color color, int segments = 40)
        {
            Layer();
            var c = A(color);
            if (c.a <= .002f || r <= 0f) return;
            path.Clear();
            for (int i = 0; i < segments; i++)
            {
                float a = 2f * Mathf.PI * i / segments;
                path.Add(new Vector2(x + Mathf.Cos(a) * r, y + Mathf.Sin(a) * r));
            }
            Fan(path, new Vector2(x, y), 0f, c);
        }

        /// <summary>Stroked arc (canvas angles: 0 = right, positive = clockwise on screen).</summary>
        public void Arc(float x, float y, float r, float width, Color color, float a0 = 0f, float a1 = 2f * Mathf.PI, int segments = 48)
        {
            Layer();
            var c = A(color);
            if (c.a <= .002f || r <= 0f) return;
            float hw = width / 2f;
            int o0 = verts.Count;
            int n = Mathf.Max(2, Mathf.CeilToInt(segments * Mathf.Abs(a1 - a0) / (2f * Mathf.PI)));
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.Lerp(a0, a1, (float)i / n);
                float cs = Mathf.Cos(a), sn = Mathf.Sin(a);
                V(P(x + cs * (r + hw), y + sn * (r + hw)), c);
                V(P(x + cs * Mathf.Max(0f, r - hw), y + sn * Mathf.Max(0f, r - hw)), c);
            }
            for (int i = 0; i < n; i++)
            {
                int a = o0 + 2 * i, b = a + 2;
                Tri(a, b, a + 1);
                Tri(b, b + 1, a + 1);
            }
        }

        public void Line(float x, float y, float X, float Y, Color color, float width = 1f)
        {
            Layer();
            var c = A(color);
            if (c.a <= .002f) return;
            var d = new Vector2(X - x, Y - y);
            if (d.sqrMagnitude < 1e-8f) return;
            var nrm = new Vector2(-d.y, d.x).normalized * (width / 2f);
            int a = V(P(x + nrm.x, y + nrm.y), c);
            int b = V(P(X + nrm.x, Y + nrm.y), c);
            int e = V(P(X - nrm.x, Y - nrm.y), c);
            int g = V(P(x - nrm.x, y - nrm.y), c);
            Tri(a, b, e);
            Tri(a, e, g);
        }

        /// <summary>Thick polyline with round joins and caps.</summary>
        public void Polyline(List<Vector2> points, Color color, float width)
        {
            Layer();
            hold++;
            for (int i = 0; i + 1 < points.Count; i++)
                Line(points[i].x, points[i].y, points[i + 1].x, points[i + 1].y, color, width);
            foreach (var p in points) Circle(p.x, p.y, width / 2f, color, 14);
            hold--;
        }

        public void Triangle(Vector2 a, Vector2 b, Vector2 d, Color color)
        {
            Layer();
            var c = A(color);
            if (c.a <= .002f) return;
            Tri(V(P(a.x, a.y), c), V(P(b.x, b.y), c), V(P(d.x, d.y), c));
        }

        /// <summary>A shaded hemisphere bulging toward the camera, for bulbs.</summary>
        public void Dome(float x, float y, float r, float bulge, Color color, float glow = 0f)
        {
            Layer();
            var c = A(color);
            if (c.a <= .002f || r <= 0f) return;
            const int rings = 8, segs = 32;
            int o0 = verts.Count;
            for (int i = 0; i <= rings; i++)
            {
                float phi = .5f * Mathf.PI * i / rings;
                float rr = r * Mathf.Cos(phi);
                float z = -bulge * Mathf.Sin(phi);
                for (int j = 0; j <= segs; j++)
                {
                    float th = 2f * Mathf.PI * j / segs;
                    var nrm = new Vector3(Mathf.Cos(phi) * Mathf.Cos(th), Mathf.Cos(phi) * Mathf.Sin(th), -Mathf.Sin(phi));
                    float lambert = Mathf.Max(0f, Vector3.Dot(nrm, Light));
                    float spec = Mathf.Pow(Mathf.Max(0f, Vector3.Dot(Vector3.Reflect(-Light, nrm), new Vector3(0f, 0f, -1f))), 24f);
                    float shade = glow + (1f - glow) * (.35f + .75f * lambert);
                    var col = new Color(c.r * shade + spec * .6f, c.g * shade + spec * .6f, c.b * shade + spec * .6f, c.a);
                    V(P(x + Mathf.Cos(th) * rr, y + Mathf.Sin(th) * rr, z), col);
                }
            }
            int row = segs + 1;
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < segs; j++)
                {
                    int a = o0 + i * row + j, b = a + 1, d = a + row, e = d + 1;
                    Tri(a, b, e);
                    Tri(a, e, d);
                }
        }
    }
}
