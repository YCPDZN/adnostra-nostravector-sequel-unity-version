using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AdNostra
{
    // Static scenery is written into one mesh per material per 120 m cell as it is generated, so thousands of walls,
    // trees and rocks cost a few dozen draw calls (the browser version's batcher, in Unity terms).
    public class Batcher
    {
        const float CELL = 120;
        class Bucket
        {
            public Material mat;
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Color> c = new List<Color>();
            public readonly List<int> t = new List<int>();
            public bool shadows = true;
        }
        readonly Dictionary<string, Bucket> buckets = new Dictionary<string, Bucket>();
        readonly Transform parent;

        public Batcher(Transform parent) { this.parent = parent; }

        public void Add(Mesh mesh, Vector3 pos, Quaternion rot, Vector3 scale, Material mat, Color? tint = null, bool shadows = true)
        {
            Add(mesh, Matrix4x4.TRS(pos, rot, scale), mat, tint, shadows);
        }

        public void Add(Mesh mesh, Matrix4x4 m, Material mat, Color? tint = null, bool shadows = true)
        {
            var p = m.GetColumn(3);
            string key = mat.GetHashCode() + ":" + Mathf.FloorToInt(p.x / CELL) + ":" + Mathf.FloorToInt(p.z / CELL) + (shadows ? "" : ":ns");
            if (!buckets.TryGetValue(key, out var b)) buckets[key] = b = new Bucket { mat = mat, shadows = shadows };
            if (b.v.Count + mesh.vertexCount > 1000000) { Flush(key, b); buckets[key] = b = new Bucket { mat = mat, shadows = shadows }; }
            var mv = mesh.vertices; var mn = mesh.normals; var mt = mesh.triangles; var mc = mesh.colors;
            var nm = m.inverse.transpose;
            bool flip = m.determinant < 0;
            int s = b.v.Count;
            Color col = tint ?? Color.white;
            for (int i = 0; i < mv.Length; i++)
            {
                b.v.Add(m.MultiplyPoint3x4(mv[i]));
                b.n.Add(mn.Length == mv.Length ? nm.MultiplyVector(mn[i]).normalized : Vector3.up);
                b.c.Add(mc.Length == mv.Length ? mc[i] * col : col);
            }
            for (int i = 0; i < mt.Length; i += 3)
            {
                b.t.Add(s + mt[i]);
                if (flip) { b.t.Add(s + mt[i + 2]); b.t.Add(s + mt[i + 1]); }
                else { b.t.Add(s + mt[i + 1]); b.t.Add(s + mt[i + 2]); }
            }
        }

        void Flush(string key, Bucket b)
        {
            if (b.v.Count == 0) return;
            var mesh = new Mesh { name = "batch " + key, indexFormat = b.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(b.v); mesh.SetNormals(b.n); mesh.SetColors(b.c); mesh.SetTriangles(b.t, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true); // once the GPU has it, the copy in memory is freed
            var go = new GameObject(mesh.name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = b.mat;
            r.shadowCastingMode = b.shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            go.isStatic = true;
        }

        public void Build()
        {
            foreach (var kv in buckets) Flush(kv.Key, kv.Value);
            buckets.Clear();
        }
    }
}
