using System;
using System.Collections.Generic;
using UnityEngine;

namespace Endless.Game
{
    // Free-form paths, gradients, clipping and text for NeonCanvas.
    public partial class NeonCanvas
    {
        // ------------------------------------------------------------------ state helpers

        /// <summary>Everything drawn until the matching <see cref="EndLayer"/> counts as one primitive,
        /// so translucent parts that overlap do not blend twice.</summary>
        public void BeginLayer() { Layer(); hold++; }
        public void EndLayer() => hold--;

        /// <summary>Use a matrix of its own (mesh-local space) instead of the play plane.</summary>
        public void SetMatrix(Matrix4x4 matrix) { m = matrix; clip = null; }

        /// <summary>Where a point ends up, in canvas units, and how much lengths grow.</summary>
        public Vector3 Locate(float x, float y)
        {
            var p = m.MultiplyPoint3x4(new Vector3(x, -y, 0f));
            var s = m.MultiplyVector(new Vector3(0f, 1f, 0f));
            return new Vector3(p.x, -p.y, s.magnitude);
        }

        // ------------------------------------------------------------------ clipping

        List<Vector3> clip; // half planes (nx, ny, d): inside where nx * x + ny * y >= d

        /// <summary>Clip to a (rounded) rect until the next Restore. Nested clips intersect.</summary>
        public void ClipRect(float x, float y, float w, float h, float r = 0f)
        {
            var planes = clip == null ? new List<Vector3>(8) : new List<Vector3>(clip);
            if (w <= 0f || h <= 0f) planes.Add(new Vector3(0f, 0f, 1f)); // nothing is inside
            else
            {
                RoundRectPath(path, x, y, w, h, r, r, r, r, r < .5f ? 0 : 5);
                Vector2 mid = Flat(x + w / 2f, y + h / 2f);
                for (int i = 0; i < path.Count; i++)
                {
                    Vector2 a = Flat(path[i].x, path[i].y), b = Flat(path[(i + 1) % path.Count].x, path[(i + 1) % path.Count].y);
                    var d = b - a;
                    if (d.sqrMagnitude < 1e-8f) continue;
                    var n = new Vector2(-d.y, d.x).normalized;
                    if (Vector2.Dot(n, mid - a) < 0f) n = -n;
                    planes.Add(new Vector3(n.x, n.y, Vector2.Dot(n, a)));
                }
            }
            clip = planes;
        }

        Vector2 Flat(float x, float y) => m.MultiplyPoint3x4(new Vector3(x, -y, 0f));

        struct ClipVertex { public Vector3 p, uv; public Color c; }
        readonly List<ClipVertex> clipA = new List<ClipVertex>(16), clipB = new List<ClipVertex>(16);

        void ClipTri(int a, int b, int c)
        {
            bool inside = true;
            foreach (var q in clip)
            {
                bool ia = q.x * verts[a].x + q.y * verts[a].y >= q.z;
                bool ib = q.x * verts[b].x + q.y * verts[b].y >= q.z;
                bool ic = q.x * verts[c].x + q.y * verts[c].y >= q.z;
                if (!ia && !ib && !ic) return;
                inside &= ia && ib && ic;
            }
            if (inside) { AddTri(a, b, c); return; }

            var from = clipA;
            var to = clipB;
            from.Clear();
            from.Add(new ClipVertex { p = verts[a], uv = uvs[a], c = colors[a] });
            from.Add(new ClipVertex { p = verts[b], uv = uvs[b], c = colors[b] });
            from.Add(new ClipVertex { p = verts[c], uv = uvs[c], c = colors[c] });
            foreach (var q in clip)
            {
                to.Clear();
                for (int i = 0; i < from.Count; i++)
                {
                    var s = from[i];
                    var e = from[(i + 1) % from.Count];
                    float ds = q.x * s.p.x + q.y * s.p.y - q.z, de = q.x * e.p.x + q.y * e.p.y - q.z;
                    if (ds >= 0f) to.Add(s);
                    if (ds >= 0f != de >= 0f)
                    {
                        float t = ds / (ds - de);
                        to.Add(new ClipVertex { p = Vector3.Lerp(s.p, e.p, t), uv = new Vector3(Mathf.Lerp(s.uv.x, e.uv.x, t), Mathf.Lerp(s.uv.y, e.uv.y, t), s.uv.z), c = Color.Lerp(s.c, e.c, t) });
                    }
                }
                (from, to) = (to, from);
                if (from.Count < 3) return;
            }
            int first = verts.Count;
            foreach (var v in from) V(v.p, v.c, v.uv);
            for (int i = 1; i + 1 < from.Count; i++) AddTri(first, first + i, first + i + 1);
        }

        // ------------------------------------------------------------------ path building

        readonly List<Vector2> pen = new List<Vector2>(96);
        Vector2 At => pen[pen.Count - 1];

        public void MoveTo(float x, float y) { pen.Clear(); pen.Add(new Vector2(x, y)); }
        public void LineTo(float x, float y) => pen.Add(new Vector2(x, y));

        public void QuadTo(float bx, float by, float x, float y, int steps = 8)
        {
            Vector2 a = At, b = new Vector2(bx, by), e = new Vector2(x, y);
            for (int i = 1; i <= steps; i++)
            {
                float t = (float)i / steps, u = 1f - t;
                pen.Add(u * u * a + 2f * u * t * b + t * t * e);
            }
        }

        public void BezierTo(float bx, float by, float dx, float dy, float x, float y, int steps = 8)
        {
            Vector2 a = At, b = new Vector2(bx, by), d = new Vector2(dx, dy), e = new Vector2(x, y);
            for (int i = 1; i <= steps; i++)
            {
                float t = (float)i / steps, u = 1f - t;
                pen.Add(u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * d + t * t * t * e);
            }
        }

        /// <summary>SVG elliptical arc with equal radii.</summary>
        public void SvgArcTo(float r, bool large, bool sweep, float x, float y, int steps = 14)
        {
            Vector2 a = At, e = new Vector2(x, y), half = (a - e) / 2f;
            float d = half.sqrMagnitude;
            if (d < 1e-8f) return;
            r = Mathf.Max(r, Mathf.Sqrt(d));
            float k = Mathf.Sqrt(Mathf.Max(0f, (r * r - d) / d)) * (large == sweep ? -1f : 1f);
            var centre = (a + e) / 2f + k * new Vector2(half.y, -half.x);
            float a0 = Mathf.Atan2(a.y - centre.y, a.x - centre.x), a1 = Mathf.Atan2(e.y - centre.y, e.x - centre.x);
            if (sweep && a1 < a0) a1 += 2f * Mathf.PI;
            if (!sweep && a1 > a0) a1 -= 2f * Mathf.PI;
            for (int i = 1; i <= steps; i++)
            {
                float t = Mathf.Lerp(a0, a1, (float)i / steps);
                pen.Add(centre + r * new Vector2(Mathf.Cos(t), Mathf.Sin(t)));
            }
        }

        public void StrokePath(Color color, float width, bool round = false, bool closed = false) => Stroke(pen, color, width, round, closed);
        public void FillPath(Color color) => Fill(pen, color);

        // ------------------------------------------------------------------ strokes

        readonly List<Vector2> sp = new List<Vector2>(96);

        /// <summary>A mitred stroke built as one strip.</summary>
        public void Stroke(List<Vector2> points, Color color, float width, bool round = false, bool closed = false)
        {
            Layer();
            var c = A(color);
            if (c.a <= .002f || width <= 0f) return;
            sp.Clear();
            foreach (var p in points)
                if (sp.Count == 0 || (p - sp[sp.Count - 1]).sqrMagnitude > 1e-5f) sp.Add(p);
            if (closed && sp.Count > 2 && (sp[0] - sp[sp.Count - 1]).sqrMagnitude < 1e-5f) sp.RemoveAt(sp.Count - 1);
            int n = sp.Count;
            if (n < 2) return;
            if (n < 3) closed = false;
            float hw = width / 2f;
            int first = verts.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 before = i > 0 ? sp[i - 1] : closed ? sp[n - 1] : sp[0];
                Vector2 after = i + 1 < n ? sp[i + 1] : closed ? sp[0] : sp[n - 1];
                var d0 = (i > 0 || closed ? sp[i] - before : after - sp[i]).normalized;
                var d1 = (i + 1 < n || closed ? after - sp[i] : sp[i] - before).normalized;
                var n1 = new Vector2(-d1.y, d1.x);
                var sum = new Vector2(-d0.y, d0.x) + n1;
                var off = sum.sqrMagnitude < .05f ? n1 * hw : sum.normalized * (hw / Mathf.Max(.36f, Vector2.Dot(sum.normalized, n1)));
                V(P(sp[i].x + off.x, sp[i].y + off.y), c);
                V(P(sp[i].x - off.x, sp[i].y - off.y), c);
            }
            for (int i = 0; i < (closed ? n : n - 1); i++)
            {
                int a = first + 2 * i, b = first + 2 * ((i + 1) % n);
                Tri(a, b, a + 1);
                Tri(b, b + 1, a + 1);
            }
            if (!round || closed) return;
            Cap(sp[0], (sp[0] - sp[1]).normalized, hw, c);
            Cap(sp[n - 1], (sp[n - 1] - sp[n - 2]).normalized, hw, c);
        }

        void Cap(Vector2 p, Vector2 d, float r, Color c)
        {
            var side = new Vector2(-d.y, d.x);
            int centre = V(P(p.x, p.y), c), first = verts.Count;
            const int steps = 8;
            for (int i = 0; i <= steps; i++)
            {
                float a = Mathf.PI * i / steps;
                var q = p + r * (Mathf.Cos(a) * side + Mathf.Sin(a) * d);
                V(P(q.x, q.y), c);
            }
            for (int i = 0; i < steps; i++) Tri(centre, first + i, first + i + 1);
        }

        public void Dashed(float x, float y, float X, float Y, Color color, float width, float dash, float gap, float offset = 0f)
        {
            float len = Mathf.Sqrt((X - x) * (X - x) + (Y - y) * (Y - y)), period = dash + gap;
            if (len <= .01f) return;
            float dx = (X - x) / len, dy = (Y - y) / len;
            for (float s = -Mathf.Repeat(offset, period); s < len; s += period)
            {
                float a = Mathf.Max(0f, s), b = Mathf.Min(len, s + dash);
                if (b > a) Line(x + dx * a, y + dy * a, x + dx * b, y + dy * b, color, width);
            }
        }

        // ------------------------------------------------------------------ fills

        readonly List<int> ears = new List<int>(96);

        /// <summary>Fill any simple polygon (ear clipping; convex ones take the short path).</summary>
        public void Fill(List<Vector2> p, Color color)
        {
            Layer();
            var c = A(color);
            int n = p.Count;
            if (c.a <= .002f || n < 3) return;
            float area = 0f;
            for (int i = 0; i < n; i++) area += Cross(p[i], p[(i + 1) % n]);
            float sign = area >= 0f ? 1f : -1f;
            int first = verts.Count;
            bool convex = true;
            for (int i = 0; i < n; i++)
            {
                V(P(p[i].x, p[i].y), c);
                if (sign * Cross(p[(i + 1) % n] - p[i], p[(i + 2) % n] - p[(i + 1) % n]) < -1e-4f) convex = false;
            }
            if (convex)
            {
                for (int i = 1; i + 1 < n; i++) Tri(first, first + i, first + i + 1);
                return;
            }
            ears.Clear();
            for (int i = 0; i < n; i++) ears.Add(i);
            int guard = n * n;
            for (int i = 0; ears.Count > 3 && guard-- > 0;)
            {
                int k = ears.Count;
                int ia = ears[i % k], ib = ears[(i + 1) % k], ic = ears[(i + 2) % k];
                if (IsEar(p, ia, ib, ic, sign))
                {
                    Tri(first + ia, first + ib, first + ic);
                    ears.RemoveAt((i + 1) % k);
                }
                else i = (i + 1) % k;
            }
            if (ears.Count == 3) Tri(first + ears[0], first + ears[1], first + ears[2]);
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        bool IsEar(List<Vector2> p, int ia, int ib, int ic, float sign)
        {
            Vector2 a = p[ia], b = p[ib], c = p[ic];
            float turn = sign * Cross(b - a, c - b);
            if (turn < 0f) return false;
            if (turn < 1e-6f) return true;
            foreach (int i in ears)
            {
                if (i == ia || i == ib || i == ic) continue;
                var q = p[i];
                if (q == a || q == b || q == c) continue;
                if (sign * Cross(b - a, q - a) >= 0f && sign * Cross(c - b, q - b) >= 0f && sign * Cross(a - c, q - c) >= 0f) return false;
            }
            return true;
        }

        /// <summary>Fill the area between two lines with the same number of points, coloured per pair.</summary>
        public void Ribbon(IReadOnlyList<Vector2> a, IReadOnlyList<Vector2> b, Func<int, Color> colorA, Func<int, Color> colorB = null)
        {
            Layer();
            int first = verts.Count, n = Mathf.Min(a.Count, b.Count);
            for (int i = 0; i < n; i++)
            {
                V(P(a[i].x, a[i].y), A(colorA(i)));
                V(P(b[i].x, b[i].y), A((colorB ?? colorA)(i)));
            }
            for (int i = 0; i + 1 < n; i++)
            {
                int k = first + 2 * i;
                Tri(k, k + 2, k + 1);
                Tri(k + 2, k + 3, k + 1);
            }
        }

        /// <summary>A rect whose colour runs from left to right.</summary>
        public void GradientRect(float x, float y, float w, float h, Color left, Color right)
        {
            Layer();
            Color l = A(left), r = A(right);
            int a = V(P(x, y), l), b = V(P(x + w, y), r), c = V(P(x + w, y + h), r), d = V(P(x, y + h), l);
            Tri(a, b, c);
            Tri(a, c, d);
        }

        public void Ellipse(float x, float y, float rx, float ry, Color color, int segments = 24)
        {
            Layer();
            var c = A(color);
            if (c.a <= .002f) return;
            path.Clear();
            for (int i = 0; i < segments; i++)
            {
                float a = 2f * Mathf.PI * i / segments;
                path.Add(new Vector2(x + rx * Mathf.Cos(a), y + ry * Mathf.Sin(a)));
            }
            Fan(path, new Vector2(x, y), 0f, c);
        }

        /// <summary>A round glow through colour stops given as (radius, colour), starting at the centre.</summary>
        public void Radial(float x, float y, params (float r, Color c)[] stops)
        {
            Layer();
            const int segments = 48;
            int first = verts.Count;
            foreach (var (r, color) in stops)
                for (int i = 0; i <= segments; i++)
                {
                    float a = 2f * Mathf.PI * i / segments;
                    V(P(x + r * Mathf.Cos(a), y + r * Mathf.Sin(a)), A(color));
                }
            for (int k = 0; k + 1 < stops.Length; k++)
                for (int i = 0; i < segments; i++)
                {
                    int a = first + k * (segments + 1) + i, b = a + segments + 1;
                    Tri(a, a + 1, b);
                    Tri(a + 1, b + 1, b);
                }
        }

        // ------------------------------------------------------------------ text

        class Face { public Font font; public int size; public FontStyle style; }
        readonly List<Face> faces = new List<Face>();

        public Texture FontTexture(int i) => i < faces.Count ? faces[i].font.material.mainTexture : null;

        public void AddFont(Font font, int size, FontStyle style, string warm)
        {
            faces.Add(new Face { font = font, size = size, style = style });
            font.RequestCharactersInTexture(warm, size, style);
        }

        public float Measure(string text, float size, int font = 0)
        {
            var f = faces[font];
            f.font.RequestCharactersInTexture(text, f.size, f.style);
            float w = 0f;
            foreach (char ch in text)
                if (f.font.GetCharacterInfo(ch, out var g, f.size, f.style)) w += g.advance;
            return w * size / f.size;
        }

        /// <summary>Text with its baseline at y. <paramref name="bottom"/> gives a vertical gradient.</summary>
        public void Text(string text, float x, float y, float size, Color color, int font = 0, Color? bottom = null)
        {
            Layer();
            var f = faces[font];
            Color top = A(color), low = A(bottom ?? color);
            if (top.a <= .002f && low.a <= .002f) return;
            f.font.RequestCharactersInTexture(text, f.size, f.style);
            float k = size / f.size, id = font + 1f;
            foreach (char ch in text)
            {
                if (!f.font.GetCharacterInfo(ch, out var g, f.size, f.style)) continue;
                float l = x + g.minX * k, r = x + g.maxX * k, t = y - g.maxY * k, b = y - g.minY * k;
                Color ct = Color.Lerp(low, top, g.maxY * k / (size * .72f)), cb = Color.Lerp(low, top, g.minY * k / (size * .72f));
                int i0 = V(P(l, t), ct, new Vector3(g.uvTopLeft.x, g.uvTopLeft.y, id));
                int i1 = V(P(r, t), ct, new Vector3(g.uvTopRight.x, g.uvTopRight.y, id));
                int i2 = V(P(r, b), cb, new Vector3(g.uvBottomRight.x, g.uvBottomRight.y, id));
                int i3 = V(P(l, b), cb, new Vector3(g.uvBottomLeft.x, g.uvBottomLeft.y, id));
                Tri(i0, i1, i2);
                Tri(i0, i2, i3);
                x += g.advance * k;
            }
        }
    }
}
