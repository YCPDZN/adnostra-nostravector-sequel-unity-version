using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AdNostra
{
    // Your Homestead: a 32 x 32 m plot, up to 16 blocks high, south-west of the city on the Harbour Road. Build a home
    // block by block (H), with blocks made under Construction. Each block type is one mesh with its hidden faces left
    // out, rebuilt when you place or take a block, so a whole house costs a handful of draw calls. You can stand on
    // what you build and walls stop you. Port of main.js THE HOMESTEAD.
    public class Homestead
    {
        public const int N = 32, H = 16;
        public static readonly Vector3 ORIGIN = new Vector3(-64, 0, -140);   // the plot's south-west corner
        public static Vector3 Centre => ORIGIN + new Vector3(N / 2f, 0, N / 2f);
        public readonly byte[] grid = new byte[N * N * H];
        readonly MeshFilter[] filters = new MeshFilter[9];
        readonly GameObject ghost, lines;
        readonly Material ghostMat;
        public bool building, remove;
        public int sel = 1;
        public (int x, int y, int z)? hit, place;

        static int Idx(int x, int y, int z) => (y * N + z) * N + x;
        public int At(int x, int y, int z) => x < 0 || z < 0 || y < 0 || x >= N || z >= N || y >= H ? 0 : grid[Idx(x, y, z)];
        public static bool InArea(Vector3 p, float m = 1) => p.x > ORIGIN.x - m && p.x < ORIGIN.x + N + m && p.z > ORIGIN.z - m && p.z < ORIGIN.z + N + m;

        public static Material BlockMat(int t)
        {
            switch (t)
            {
                case 1: return Mats.Solid(new Color(0.82f, 0.67f, 0.46f), 0, 0.15f);
                case 2: return Mats.Solid(new Color(0.6f, 0.4f, 0.22f), 0, 0.3f);
                case 3: return Mats.Solid(new Color(0.94f, 0.92f, 0.88f), 0, 0.1f);
                case 4: return Mats.AddNew(new Color(0.35f, 0.6f, 0.8f, 0.35f));
                case 5: return Mats.Solid(new Color(0.5f, 0.55f, 0.6f), 0.7f, 0.6f);
                case 6: return Mats.Glow(new Color(1f, 0.82f, 0.45f), 2.2f);
                case 7: return Mats.Glow(0x3ee6ff, 1.4f);
                default: return Mats.Glow(0xff2b4a, 1.6f);
            }
        }

        public Homestead(Transform root)
        {
            for (int t = 1; t <= 8; t++)
            {
                var go = new GameObject("homestead blocks " + t);
                go.transform.SetParent(root, false);
                filters[t] = go.AddComponent<MeshFilter>();
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = BlockMat(t);
                r.shadowCastingMode = t == 4 ? ShadowCastingMode.Off : ShadowCastingMode.On;
            }
            ghostMat = Mats.AddNew(new Color(0.3f, 1, 0.6f, 0.4f));
            ghost = MeshKit.Part(root, MeshKit.Box(), ghostMat, Vector3.zero, Vector3.one * 1.02f, null, false);
            ghost.name = "homestead ghost"; ghost.SetActive(false);
            // the plot's grid lines, shown while building
            lines = new GameObject("homestead grid"); lines.transform.SetParent(root, false);
            var lm = Mats.AddNew(new Color(0.24f, 0.9f, 1f, 0.35f));
            for (int k = 0; k <= N; k += 2)
            {
                MeshKit.Part(lines.transform, MeshKit.Box(), lm, ORIGIN + new Vector3(k, 0.07f, N / 2f), new Vector3(0.04f, 0.02f, N), null, false);
                MeshKit.Part(lines.transform, MeshKit.Box(), lm, ORIGIN + new Vector3(N / 2f, 0.07f, k), new Vector3(N, 0.02f, 0.04f), null, false);
            }
            lines.SetActive(false);
        }

        public void Load(List<int> home)
        {
            System.Array.Clear(grid, 0, grid.Length);
            for (int i = 0; i + 1 < home.Count; i += 2) if (home[i] >= 0 && home[i] < grid.Length && home[i + 1] > 0 && home[i + 1] < 9) grid[home[i]] = (byte)home[i + 1];
            Rebuild();
        }

        public void SaveTo(List<int> home)
        {
            home.Clear();
            for (int i = 0; i < grid.Length; i++) if (grid[i] != 0) { home.Add(i); home.Add(grid[i]); }
        }

        static readonly Vector3Int[] DIRS = { new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0), new Vector3Int(0, -1, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) };

        public void Rebuild()
        {
            var verts = new List<Vector3>[9]; var norms = new List<Vector3>[9]; var tris = new List<int>[9];
            for (int t = 1; t <= 8; t++) { verts[t] = new List<Vector3>(); norms[t] = new List<Vector3>(); tris[t] = new List<int>(); }
            for (int y = 0; y < H; y++)
                for (int z = 0; z < N; z++)
                    for (int x = 0; x < N; x++)
                    {
                        int t = grid[Idx(x, y, z)]; if (t == 0) continue;
                        foreach (var d in DIRS)
                        {
                            int nb = At(x + d.x, y + d.y, z + d.z);
                            if (nb != 0 && (nb != 4 || t == 4)) continue;   // hidden behind a neighbour (glass hides nothing but glass)
                            if (d.y < 0 && y == 0) continue;                 // the floor
                            AddFace(verts[t], norms[t], tris[t], new Vector3(x + 0.5f, y + 0.5f, z + 0.5f) + ORIGIN, d);
                        }
                    }
            for (int t = 1; t <= 8; t++)
            {
                var m = filters[t].sharedMesh;
                if (!m) { m = new Mesh { name = "blocks " + t, indexFormat = IndexFormat.UInt32 }; filters[t].sharedMesh = m; }
                m.Clear(); m.SetVertices(verts[t]); m.SetNormals(norms[t]); m.SetTriangles(tris[t], 0); m.RecalculateBounds();
            }
        }

        static void AddFace(List<Vector3> v, List<Vector3> n, List<int> t, Vector3 c, Vector3Int d)
        {
            Vector3 N3 = d, a = d.y != 0 ? Vector3.forward : Vector3.up, b = Vector3.Cross(N3, a);
            int s = v.Count;
            v.Add(c + (N3 - a - b) * 0.5f); v.Add(c + (N3 + a - b) * 0.5f); v.Add(c + (N3 + a + b) * 0.5f); v.Add(c + (N3 - a + b) * 0.5f);
            for (int i = 0; i < 4; i++) n.Add(N3);
            // wind each face so it faces out (clockwise seen from outside)
            var f = Vector3.Cross(v[s + 1] - v[s], v[s + 2] - v[s]);
            if (Vector3.Dot(f, N3) > 0) { t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3); }
            else { t.Add(s); t.Add(s + 2); t.Add(s + 1); t.Add(s); t.Add(s + 3); t.Add(s + 2); }
        }

        // ---------------------------------------------------------------- standing on it, and its walls
        public float Ground(Vector3 p, float r = 0.3f)
        {
            if (!InArea(p)) return 0;
            float g = 0; int top = Mathf.Min(H, Mathf.FloorToInt(p.y + 0.05f));
            for (int cx = Mathf.FloorToInt(p.x - r - ORIGIN.x); cx <= Mathf.FloorToInt(p.x + r - ORIGIN.x); cx++)
                for (int cz = Mathf.FloorToInt(p.z - r - ORIGIN.z); cz <= Mathf.FloorToInt(p.z + r - ORIGIN.z); cz++)
                    for (int cy = top - 1; cy >= 0; cy--) if (At(cx, cy, cz) != 0) { if (cy + 1 > g) g = cy + 1; break; }
            return g;
        }

        public void Push(ref Vector3 p, ref float vy, float r)
        {
            if (!InArea(p, 2)) return;
            for (int cy = Mathf.Max(0, Mathf.FloorToInt(p.y + 0.15f)); cy <= Mathf.FloorToInt(p.y + 1.8f) && cy < H; cy++)
                for (int cx = Mathf.FloorToInt(p.x - r - ORIGIN.x); cx <= Mathf.FloorToInt(p.x + r - ORIGIN.x); cx++)
                    for (int cz = Mathf.FloorToInt(p.z - r - ORIGIN.z); cz <= Mathf.FloorToInt(p.z + r - ORIGIN.z); cz++)
                    {
                        if (At(cx, cy, cz) == 0) continue;
                        float minX = ORIGIN.x + cx, maxX = minX + 1, minZ = ORIGIN.z + cz, maxZ = minZ + 1;
                        if (p.x + r < minX || p.x - r > maxX || p.z + r < minZ || p.z - r > maxZ) continue;
                        float dl = p.x + r - minX, dr = maxX - (p.x - r), dt = p.z + r - minZ, db = maxZ - (p.z - r), m = Mathf.Min(Mathf.Min(dl, dr), Mathf.Min(dt, db));
                        if (m == dl) p.x -= dl; else if (m == dr) p.x += dr; else if (m == dt) p.z -= dt; else p.z += db;
                    }
            if (vy > 0)
            {   // you bump your head on a ceiling
                int hy = Mathf.FloorToInt(p.y + 2.0f);
                for (int cx = Mathf.FloorToInt(p.x - 0.25f - ORIGIN.x); cx <= Mathf.FloorToInt(p.x + 0.25f - ORIGIN.x); cx++)
                    for (int cz = Mathf.FloorToInt(p.z - 0.25f - ORIGIN.z); cz <= Mathf.FloorToInt(p.z + 0.25f - ORIGIN.z); cz++)
                        if (At(cx, hy, cz) != 0) { vy = 0; p.y = Mathf.Min(p.y, hy - 2.0f); }
            }
        }

        // ---------------------------------------------------------------- build mode
        public void SetBuilding(bool on) { building = on; lines.SetActive(on); if (!on) ghost.SetActive(false); }

        // what the pointer is on: the block it hits (and the cell in front of the face), or the plot floor
        public void Target(Ray ray)
        {
            hit = null; place = null;
            Vector3 o = ray.origin - ORIGIN, d = ray.direction;
            int cx = Mathf.FloorToInt(o.x), cy = Mathf.FloorToInt(o.y), cz = Mathf.FloorToInt(o.z);
            int sx = d.x > 0 ? 1 : -1, sy = d.y > 0 ? 1 : -1, sz = d.z > 0 ? 1 : -1;
            float tdx = Mathf.Abs(1 / (d.x == 0 ? 1e-6f : d.x)), tdy = Mathf.Abs(1 / (d.y == 0 ? 1e-6f : d.y)), tdz = Mathf.Abs(1 / (d.z == 0 ? 1e-6f : d.z));
            float tx = (sx > 0 ? cx + 1 - o.x : o.x - cx) * tdx, ty = (sy > 0 ? cy + 1 - o.y : o.y - cy) * tdy, tz = (sz > 0 ? cz + 1 - o.z : o.z - cz) * tdz;
            Vector3Int face = Vector3Int.zero; float t = 0;
            for (int k = 0; k < 400 && t < 40; k++)
            {
                if (cy < 0)
                {   // reached the floor
                    if (cx >= 0 && cz >= 0 && cx < N && cz < N) place = (cx, 0, cz);
                    break;
                }
                if (At(cx, cy, cz) != 0) { hit = (cx, cy, cz); place = (cx - face.x, cy - face.y, cz - face.z); break; }
                if (tx < ty && tx < tz) { cx += sx; t = tx; tx += tdx; face = new Vector3Int(sx, 0, 0); }
                else if (ty < tz) { cy += sy; t = ty; ty += tdy; face = new Vector3Int(0, sy, 0); }
                else { cz += sz; t = tz; tz += tdz; face = new Vector3Int(0, 0, sz); }
            }
            var cell = remove ? hit : place;
            bool ok = cell.HasValue && cell.Value.x >= 0 && cell.Value.z >= 0 && cell.Value.x < N && cell.Value.z < N && cell.Value.y >= 0 && cell.Value.y < H;
            ghost.SetActive(building && ok);
            if (ok) ghost.transform.position = ORIGIN + new Vector3(cell.Value.x + 0.5f, cell.Value.y + 0.5f, cell.Value.z + 0.5f);
        }

        public void GhostColour(Color c) { ghostMat.SetColor("_Color", c); }

        public void Set(int x, int y, int z, int t) { grid[Idx(x, y, z)] = (byte)t; Rebuild(); }
    }
}
