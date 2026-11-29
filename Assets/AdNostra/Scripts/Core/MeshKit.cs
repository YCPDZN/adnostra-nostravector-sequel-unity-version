using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AdNostra
{
    // Procedural meshes with the same shapes and parameters as the three.js geometries the browser version uses.
    // All are centred on the origin; three.js cylinders and cones run along Y.
    public static class MeshKit
    {
        static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

        static Mesh Cached(string key, System.Func<Mesh> make)
        {
            if (cache.TryGetValue(key, out var m) && m) return m;
            m = make();
            m.name = key;
            cache[key] = m;
            return m;
        }

        public static Mesh Box() => Cached("box", () =>
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>(); var uv = new List<Vector2>();
            Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var d in dirs)
            {
                Vector3 a = d.y != 0 ? Vector3.forward : Vector3.up;
                Vector3 b = Vector3.Cross(d, a);
                int s = v.Count;
                v.Add((d - a - b) * 0.5f); v.Add((d + a - b) * 0.5f); v.Add((d + a + b) * 0.5f); v.Add((d - a + b) * 0.5f);
                for (int i = 0; i < 4; i++) n.Add(d);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(1, 0));
                t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3);
            }
            var m = new Mesh(); m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); FixWinding(m); m.RecalculateBounds();
            return m;
        });

        // make every triangle face along its normals (Unity: clockwise seen from the front, so the cross product of the
        // edges points out of the front face)
        static void FixWinding(Mesh m)
        {
            var v = m.vertices; var n = m.normals; var t = m.triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                var f = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                if (Vector3.Dot(f, n[t[i]] + n[t[i + 1]] + n[t[i + 2]]) < 0) { int x = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = x; }
            }
            m.triangles = t;
        }

        public static Mesh Cylinder(float rTop, float rBottom, float h, int seg = 12, bool caps = true) => Cached($"cyl{rTop}_{rBottom}_{h}_{seg}_{caps}", () =>
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            float slope = (rBottom - rTop) / h;
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2, c = Mathf.Cos(a), s = Mathf.Sin(a);
                var nn = new Vector3(c, slope, s).normalized;
                v.Add(new Vector3(c * rTop, h / 2, s * rTop)); n.Add(nn);
                v.Add(new Vector3(c * rBottom, -h / 2, s * rBottom)); n.Add(nn);
            }
            for (int i = 0; i < seg; i++) { int a = i * 2; t.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 }); }
            if (caps)
            {
                foreach (var top in new[] { true, false })
                {
                    float r = top ? rTop : rBottom; if (r <= 0.0001f) continue;
                    float y = top ? h / 2 : -h / 2; var nn = top ? Vector3.up : Vector3.down;
                    int c0 = v.Count; v.Add(new Vector3(0, y, 0)); n.Add(nn);
                    for (int i = 0; i <= seg; i++) { float a = i / (float)seg * Mathf.PI * 2; v.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r)); n.Add(nn); }
                    for (int i = 0; i < seg; i++) t.AddRange(new[] { c0, c0 + 1 + i, c0 + 2 + i });
                }
            }
            var m = new Mesh(); m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); FixWinding(m); m.RecalculateBounds();
            return m;
        });

        public static Mesh Cone(float r, float h, int seg = 12) => Cylinder(0.0001f, r, h, seg);

        // flat-shaded octahedron of radius 1 (three's OctahedronGeometry(1, 0))
        public static Mesh Octahedron() => Cached("oct", () =>
        {
            Vector3[] p = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            int[][] faces = { new[] { 0, 2, 4 }, new[] { 0, 4, 3 }, new[] { 0, 3, 5 }, new[] { 0, 5, 2 }, new[] { 1, 2, 5 }, new[] { 1, 5, 3 }, new[] { 1, 3, 4 }, new[] { 1, 4, 2 } };
            return Faceted(p, faces);
        });

        public static Mesh Icosahedron() => Cached("ico", () =>
        {
            float g = (1 + Mathf.Sqrt(5)) / 2;
            var p = new[] { new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0), new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g), new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1) };
            for (int i = 0; i < p.Length; i++) p[i] = p[i].normalized;
            int[][] f = { new[] { 0, 11, 5 }, new[] { 0, 5, 1 }, new[] { 0, 1, 7 }, new[] { 0, 7, 10 }, new[] { 0, 10, 11 }, new[] { 1, 5, 9 }, new[] { 5, 11, 4 }, new[] { 11, 10, 2 }, new[] { 10, 7, 6 }, new[] { 7, 1, 8 }, new[] { 3, 9, 4 }, new[] { 3, 4, 2 }, new[] { 3, 2, 6 }, new[] { 3, 6, 8 }, new[] { 3, 8, 9 }, new[] { 4, 9, 5 }, new[] { 2, 4, 11 }, new[] { 6, 2, 10 }, new[] { 8, 6, 7 }, new[] { 9, 8, 1 } };
            return Faceted(p, f);
        });

        static Mesh Faceted(Vector3[] p, int[][] faces)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            foreach (var f in faces)
            {
                var nn = (p[f[0]] + p[f[1]] + p[f[2]]).normalized;
                int s = v.Count;
                foreach (int i in f) { v.Add(p[i]); n.Add(nn); }
                t.Add(s); t.Add(s + 1); t.Add(s + 2);
            }
            var m = new Mesh(); m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); FixWinding(m); m.RecalculateBounds();
            return m;
        }

        public static Mesh Sphere(int lon = 16, int lat = 10) => Cached($"sph{lon}_{lat}", () =>
        {
            var v = new List<Vector3>(); var t = new List<int>();
            for (int y = 0; y <= lat; y++)
                for (int x = 0; x <= lon; x++)
                {
                    float th = y / (float)lat * Mathf.PI, ph = x / (float)lon * Mathf.PI * 2;
                    v.Add(new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph)));
                }
            for (int y = 0; y < lat; y++)
                for (int x = 0; x < lon; x++)
                {
                    int a = y * (lon + 1) + x, b = a + lon + 1;
                    t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            var m = new Mesh(); m.SetVertices(v); m.SetNormals(v); m.SetTriangles(t, 0); FixWinding(m); m.RecalculateBounds();
            return m;
        });

        // torus in the XY plane (three's TorusGeometry)
        public static Mesh Torus(float R, float r, int radial = 6, int tubular = 32) => Cached($"tor{R}_{r}_{radial}_{tubular}", () =>
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            for (int j = 0; j <= radial; j++)
                for (int i = 0; i <= tubular; i++)
                {
                    float u = i / (float)tubular * Mathf.PI * 2, w = j / (float)radial * Mathf.PI * 2;
                    var c = new Vector3(R * Mathf.Cos(u), R * Mathf.Sin(u), 0);
                    var p = new Vector3((R + r * Mathf.Cos(w)) * Mathf.Cos(u), (R + r * Mathf.Cos(w)) * Mathf.Sin(u), r * Mathf.Sin(w));
                    v.Add(p); n.Add((p - c).normalized);
                }
            for (int j = 0; j < radial; j++)
                for (int i = 0; i < tubular; i++)
                {
                    int a = j * (tubular + 1) + i, b = a + tubular + 1;
                    t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            var m = new Mesh(); m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); FixWinding(m); m.RecalculateBounds();
            return m;
        });

        // a flat square in the XZ plane facing up, size 1 (for rings and decals)
        public static Mesh Quad() => Cached("quad", () =>
        {
            var m = new Mesh();
            m.vertices = new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(0.5f, 0, -0.5f) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateBounds();
            return m;
        });

        // a camera-facing quad (XY plane)
        public static Mesh Billboard() => Cached("bill", () =>
        {
            var m = new Mesh();
            m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(-0.5f, 0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(0.5f, -0.5f, 0) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateBounds();
            return m;
        });

        // a mesh from a flat list of triangle positions (three's non-indexed BufferGeometry), flat normals
        public static Mesh FromTriangles(List<Vector3> p, string name)
        {
            var m = new Mesh { name = name };
            if (p.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            var t = new int[p.Count];
            for (int i = 0; i < t.Length; i++) t[i] = i;
            m.SetVertices(p); m.triangles = t; m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        // Merge an object's plain mesh children (no children or components of their own) into one mesh per material,
        // so a car, a person or a weapon is one or two draw calls instead of eight.
        public static void Merge(Transform t, bool shadows = true)
        {
            var groups = new Dictionary<Material, List<CombineInstance>>();
            var parts = new List<GameObject>();
            for (int i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                if (c.childCount > 0 || !c.gameObject.activeSelf) continue;
                var mf = c.GetComponent<MeshFilter>(); var mr = c.GetComponent<MeshRenderer>();
                if (!mf || !mr || !mf.sharedMesh || c.GetComponents<Component>().Length != 3) continue;
                if (!groups.TryGetValue(mr.sharedMaterial, out var l)) groups[mr.sharedMaterial] = l = new List<CombineInstance>();
                l.Add(new CombineInstance { mesh = mf.sharedMesh, transform = Matrix4x4.TRS(c.localPosition, c.localRotation, c.localScale) });
                parts.Add(c.gameObject);
            }
            if (parts.Count < 2) return;
            foreach (var kv in groups)
            {
                var m = new Mesh { name = t.name + " merged", indexFormat = IndexFormat.UInt32 };
                m.CombineMeshes(kv.Value.ToArray(), true, true);
                var go = new GameObject("merged");
                go.transform.SetParent(t, false);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = kv.Key;
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            foreach (var p in parts) { p.SetActive(false); Object.Destroy(p); }
        }

        // a child with a mesh and a material
        public static GameObject Part(Transform parent, Mesh mesh, Material mat, Vector3 pos, Vector3 scale, Quaternion? rot = null, bool shadows = true)
        {
            var go = new GameObject(mesh.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (rot.HasValue) go.transform.localRotation = rot.Value;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }
    }
}
