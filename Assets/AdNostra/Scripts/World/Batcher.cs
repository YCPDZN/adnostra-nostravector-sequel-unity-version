using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AdNostra
{
    // Static scenery is written into one mesh per material per map cell (120 m unless told otherwise) as it is
    // generated, so thousands of walls, trees and rocks cost a few dozen draw calls (the browser version's batcher, in
    // Unity terms). Materials with a texture keep their UVs; Quad() writes faces with UVs of their own (the city's
    // facades, mapped to world metres).
    public class Batcher
    {
        readonly float CELL;
        class Bucket
        {
            public Material mat;
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Color> c = new List<Color>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> t = new List<int>();
            public bool shadows = true;
            public Vector3 sum;   // for the centre of what's in it
        }
        readonly Dictionary<string, Bucket> buckets = new Dictionary<string, Bucket>();
        readonly Transform parent;
        // what Build made, with the centre of each (the city switches far cells off)
        public readonly List<(Renderer r, Vector3 c)> made = new List<(Renderer, Vector3)>();

        public Batcher(Transform parent, float cell = 120) { this.parent = parent; CELL = cell; }

        Bucket Get(Material mat, Vector3 p, bool shadows, int adding)
        {
            string key = mat.GetHashCode() + ":" + Mathf.FloorToInt(p.x / CELL) + ":" + Mathf.FloorToInt(p.z / CELL) + (shadows ? "" : ":ns");
            if (!buckets.TryGetValue(key, out var b)) buckets[key] = b = new Bucket { mat = mat, shadows = shadows };
            if (b.v.Count + adding > 1000000) { Flush(key, b); buckets[key] = b = new Bucket { mat = mat, shadows = shadows }; }
            return b;
        }

        public void Add(Mesh mesh, Vector3 pos, Quaternion rot, Vector3 scale, Material mat, Color? tint = null, bool shadows = true)
        {
            Add(mesh, Matrix4x4.TRS(pos, rot, scale), mat, tint, shadows);
        }

        public void Add(Mesh mesh, Matrix4x4 m, Material mat, Color? tint = null, bool shadows = true)
        {
            var p = m.GetColumn(3);
            var b = Get(mat, p, shadows, mesh.vertexCount);
            var mv = mesh.vertices; var mn = mesh.normals; var mt = mesh.triangles; var mc = mesh.colors; var mu = mesh.uv;
            var nm = m.inverse.transpose;
            bool flip = m.determinant < 0;
            int s = b.v.Count;
            Color col = tint ?? Color.white;
            for (int i = 0; i < mv.Length; i++)
            {
                var w = m.MultiplyPoint3x4(mv[i]);
                b.v.Add(w); b.sum += w;
                b.n.Add(mn.Length == mv.Length ? nm.MultiplyVector(mn[i]).normalized : Vector3.up);
                b.c.Add(mc.Length == mv.Length ? mc[i] * col : col);
                b.uv.Add(mu.Length == mv.Length ? mu[i] : Vector2.zero);
            }
            for (int i = 0; i < mt.Length; i += 3)
            {
                b.t.Add(s + mt[i]);
                if (flip) { b.t.Add(s + mt[i + 2]); b.t.Add(s + mt[i + 1]); }
                else { b.t.Add(s + mt[i + 1]); b.t.Add(s + mt[i + 2]); }
            }
        }

        // a flat four-cornered face (corners in order round it) facing along n, with a UV for each corner
        public void Quad(Material mat, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Color col, bool shadows = true)
        {
            var k = Get(mat, (a + c) * 0.5f, shadows, 4);
            int s = k.v.Count;
            k.v.Add(a); k.v.Add(b); k.v.Add(c); k.v.Add(d); k.sum += a + b + c + d;
            for (int i = 0; i < 4; i++) { k.n.Add(n); k.c.Add(col); }
            k.uv.Add(ua); k.uv.Add(ub); k.uv.Add(uc); k.uv.Add(ud);
            // Unity draws a triangle's front where the cross product of its edges points
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) >= 0) { k.t.Add(s); k.t.Add(s + 1); k.t.Add(s + 2); k.t.Add(s); k.t.Add(s + 2); k.t.Add(s + 3); }
            else { k.t.Add(s); k.t.Add(s + 2); k.t.Add(s + 1); k.t.Add(s); k.t.Add(s + 3); k.t.Add(s + 2); }
        }

        void Flush(string key, Bucket b)
        {
            if (b.v.Count == 0) return;
            var mesh = new Mesh { name = "batch " + key, indexFormat = b.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(b.v); mesh.SetNormals(b.n); mesh.SetColors(b.c);
            if (b.mat.mainTexture) mesh.SetUVs(0, b.uv);
            mesh.SetTriangles(b.t, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true); // once the GPU has it, the copy in memory is freed
            var go = new GameObject(mesh.name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = b.mat;
            r.shadowCastingMode = b.shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            go.isStatic = true;
            made.Add((r, b.sum / b.v.Count));
        }

        public void Build()
        {
            foreach (var kv in buckets) Flush(kv.Key, kv.Value);
            buckets.Clear();
        }
    }
}
