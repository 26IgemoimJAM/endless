using System.Collections.Generic;
using UnityEngine;

namespace Endless.EditorTools
{
    /// <summary>
    /// Rounded-rectangle slab for a generic smartphone (landscape, centered on the origin).
    /// Submesh 0: frame + back. Submesh 1: front glass (faces -Z, toward the viewer).
    /// </summary>
    public static class PhoneMesh
    {
        public static void Fill(Mesh mesh, float width, float height, float depth, float radius, int cornerSegments = 8)
        {
            var outline = new List<Vector2>();
            float hx = width / 2f - radius, hy = height / 2f - radius;
            var centers = new[] { new Vector2(hx, hy), new Vector2(-hx, hy), new Vector2(-hx, -hy), new Vector2(hx, -hy) };
            for (int c = 0; c < 4; c++)
                for (int i = 0; i <= cornerSegments; i++)
                {
                    float a = (c * 90f + 90f * i / cornerSegments) * Mathf.Deg2Rad;
                    outline.Add(centers[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
                }

            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var body = new List<int>();
            var glass = new List<int>();
            float zf = -depth / 2f, zb = depth / 2f;
            int n = outline.Count;

            // Front (glass) and back faces as fans.
            int frontCenter = AddVert(verts, normals, uvs, new Vector3(0, 0, zf), Vector3.back, width, height);
            for (int i = 0; i < n; i++) AddVert(verts, normals, uvs, new Vector3(outline[i].x, outline[i].y, zf), Vector3.back, width, height);
            for (int i = 0; i < n; i++)
            {
                int a = frontCenter + 1 + i, b = frontCenter + 1 + (i + 1) % n;
                glass.Add(frontCenter); glass.Add(b); glass.Add(a);
            }
            int backCenter = AddVert(verts, normals, uvs, new Vector3(0, 0, zb), Vector3.forward, width, height);
            for (int i = 0; i < n; i++) AddVert(verts, normals, uvs, new Vector3(outline[i].x, outline[i].y, zb), Vector3.forward, width, height);
            for (int i = 0; i < n; i++)
            {
                int a = backCenter + 1 + i, b = backCenter + 1 + (i + 1) % n;
                body.Add(backCenter); body.Add(a); body.Add(b);
            }

            // Sides with smooth normals around the rounded outline.
            int sideStart = verts.Count;
            for (int i = 0; i < n; i++)
            {
                var prev = outline[(i - 1 + n) % n];
                var next = outline[(i + 1) % n];
                var tangent = (next - prev).normalized;
                var nrm = new Vector3(tangent.y, -tangent.x, 0f);
                verts.Add(new Vector3(outline[i].x, outline[i].y, zf)); normals.Add(nrm); uvs.Add(new Vector2((float)i / n, 0));
                verts.Add(new Vector3(outline[i].x, outline[i].y, zb)); normals.Add(nrm); uvs.Add(new Vector2((float)i / n, 1));
            }
            for (int i = 0; i < n; i++)
            {
                int f0 = sideStart + i * 2, b0 = f0 + 1;
                int f1 = sideStart + ((i + 1) % n) * 2, b1 = f1 + 1;
                body.Add(f0); body.Add(f1); body.Add(b0);
                body.Add(b0); body.Add(f1); body.Add(b1);
            }

            mesh.Clear();
            mesh.name = "PhoneBody";
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(body, 0);
            mesh.SetTriangles(glass, 1);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
        }

        static int AddVert(List<Vector3> v, List<Vector3> nrm, List<Vector2> uv, Vector3 p, Vector3 normal, float w, float h)
        {
            v.Add(p); nrm.Add(normal); uv.Add(new Vector2(p.x / w + 0.5f, p.y / h + 0.5f));
            return v.Count - 1;
        }
    }
}
