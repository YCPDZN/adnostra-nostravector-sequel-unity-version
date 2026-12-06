using System.Collections.Generic;
using UnityEngine;

namespace AdNostra
{
    // The big city, as in the browser version: Ad-Nostra runs out from the old wall round Concordia Plaza to a rampart
    // 560 m from the middle of the play area, open to the sea in the south. Inside it, a street every 72 m and an
    // avenue every third line, cut round the wild ground: the old city, the Lantern Market, the Remnant districts, the
    // Crater, the plains where the herds graze, the dragons' lairs, the Homestead and the Harbour. Every block is cut
    // into lots with a building on each (now and then a park or a fountain square instead), and the buildings follow
    // the ward they stand in:
    //   THE SPIRE WARDS   round the old wall: sandstone and whitewash, towers close to the plaza
    //   NORTHGATE         beyond the Crater: the glass ward, the tallest towers in the city
    //   KOPJE HEIGHTS     west, and SUNRISE WARD east: the new city, mid-rise, terracotta and coral
    //   THE DHOW QUARTER  south, by the sea: the old town, low and whitewashed, domes and roof terraces
    // Lamps, palms on the avenues, awnings and neon over the shops, a palm boulevard round the old wall, the seafront
    // promenade either side of the Harbour, and the rampart itself. Everything is static and written straight into
    // batches; the generator is seeded, so it is the same city every time. The streets also make a walk graph, so
    // the Ascendants, the Legends and your companions go round the blocks instead of into them.
    public class City
    {
        // ---------------------------------------------------------------- the shape of the city
        public const float GRID = 72, SW = 3;                      // street spacing, pavement width
        static float HW(int i) => i % 3 == 0 ? 7 : 5;              // half-widths: avenues every third line, streets between
        const int XL0 = -8, XL1 = 8, ZL0 = -5, ZL1 = 10;           // the grid lines (x = 72 i, z = 72 j)
        public static readonly Vector3 C = new Vector3(0, 0, 150); // the middle of the play area; the rampart rings it
        public const float R = 560, WALL_R = 565;
        public const float COAST = World.SHORE + 26;               // the seafront promenade runs from here to the water
        public const float OLD_R = 77;                             // the old city, the old wall and the boulevard round it
        const float BLVD0 = 66.5f, BLVD1 = 73;                     // the boulevard's carriageway

        // the plains either side of the Reservoir and the Crater, out to the dragons' lairs: savannah, inside the walls
        public static readonly Rect WEST_PLAINS = Rect.MinMaxRect(-292, 86, -80, 306), EAST_PLAINS = Rect.MinMaxRect(80, 86, 292, 306);

        // tram stops out in the new wards (Places adds them to the line)
        public static readonly (string id, string name, Vector3 p)[] STOPS =
        {
            ("spire", "Spire Wards", new Vector3(108, 0, -108)),
            ("sunrise", "Sunrise Ward", new Vector3(324, 0, -36)),
            ("kopje", "Kopje Heights", new Vector3(-324, 0, -36)),
            ("dhow", "Dhow Quarter", new Vector3(-180, 0, -180)),
            ("northgate", "Northgate", new Vector3(36, 0, 540)),
        };

        // town: ground the grid leaves alone that is still the city (the old city and its boulevard, the market, the
        // Harbour and the seafront, the Homestead, the squares round the stops); otherwise it's open country (the
        // districts, the plains, the lairs), where the wards end
        struct Wild { public bool rect, town; public float x, z, r, x0, x1, z0, z1; }
        static readonly List<Wild> wild = new List<Wild>();
        static readonly List<Rect> parks = new List<Rect>();
        static void Circle(Vector3 c, float r, bool town = false) => wild.Add(new Wild { x = c.x, z = c.z, r = r, town = town });
        static void Box(float x0, float x1, float z0, float z1, bool town = false) => wild.Add(new Wild { rect = true, x0 = x0, x1 = x1, z0 = z0, z1 = z1, town = town });
        static void Box(Rect r) => Box(r.xMin, r.xMax, r.yMin, r.yMax);

        // Ground the street grid leaves alone
        static void Shape()
        {
            wild.Clear();
            Circle(Vector3.zero, OLD_R, true);
            Circle(World.MARKET, 26, true);
            Circle(World.RESV, 64);
            Circle(World.TENE, 70);
            Circle(World.RAIL, 68);
            Circle(World.CRATER, 96);
            Circle(World.HARBOUR, 68, true);
            foreach (var L in Dragon.LAIRS) Circle(L.c, Dragon.LAIR_R + 36);   // the lairs and their scorched (or sanded) outskirts
            Box(WEST_PLAINS); Box(EAST_PLAINS);
            Box(Homestead.ORIGIN.x - 14, Homestead.ORIGIN.x + Homestead.N + 14, Homestead.ORIGIN.z - 14, Homestead.ORIGIN.z + Homestead.N + 14, true);
            Box(-4000, 4000, -4000, COAST, true);                               // the shore
            // the beacons and tram stops at the districts' edges
            foreach (var p in new[] { new Vector3(-113, 0, -8), new Vector3(113, 0, -10), new Vector3(12, 0, 310), new Vector3(-115, 0, 14), new Vector3(115, 0, 14), new Vector3(-14, 0, 308) }) Circle(p, 10, true);
            foreach (var s in STOPS) Circle(s.p, 11, true);
        }

        static float Flat(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.z * v.z);

        static bool InWild(float x, float z, float m = 0, bool openOnly = false)
        {
            foreach (var W in wild)
            {
                if (openOnly && W.town) continue;
                if (W.rect) { if (x > W.x0 - m && x < W.x1 + m && z > W.z0 - m && z < W.z1 + m) return true; }
                else { float dx = x - W.x, dz = z - W.z; if (dx * dx + dz * dz < (W.r + m) * (W.r + m)) return true; }
            }
            return false;
        }

        // inside the rampart, on built ground (streets, blocks, parks and squares)
        public bool InCity(Vector3 p, float m = 0)
        {
            float dx = p.x - C.x, dz = p.z - C.z;
            if (dx * dx + dz * dz > (R - m) * (R - m)) return false;
            return !InWild(p.x, p.z, m);
        }

        public static bool InPark(Vector3 p) { foreach (var r in parks) if (r.Contains(new Vector2(p.x, p.z))) return true; return false; }

        // paved over: no grass (the boulevard round the old wall, and the city but for its parks)
        public bool Paved(Vector3 p)
        {
            float r = Flat(p);
            if (r > BLVD0 - 0.5f && r < OLD_R) return true;
            if (p.z < COAST && p.z > World.SHORE && Mathf.Abs(p.x) > 70) return true;   // the promenade
            return InCity(p) && !InPark(p);
        }

        // 0: clear to build on, 1: wild ground, 2: the rampart
        static int WildReason(float x0, float x1, float z0, float z1, float m)
        {
            foreach (var W in wild)
            {
                if (W.rect) { if (x1 > W.x0 - m && x0 < W.x1 + m && z1 > W.z0 - m && z0 < W.z1 + m) return 1; }
                else { float nx = Mathf.Clamp(W.x, x0, x1), nz = Mathf.Clamp(W.z, z0, z1); if ((nx - W.x) * (nx - W.x) + (nz - W.z) * (nz - W.z) < (W.r + m) * (W.r + m)) return 1; }
            }
            float fx = Mathf.Max(Mathf.Abs(x0 - C.x), Mathf.Abs(x1 - C.x)), fz = Mathf.Max(Mathf.Abs(z0 - C.z), Mathf.Abs(z1 - C.z));
            if (fx * fx + fz * fz > (R - 12 - m) * (R - 12 - m)) return 2;
            return 0;
        }

        // a street on the line x = c (fx) or z = c, from lo to hi along it: the stretches clear of wild ground
        static List<Vector2> FreeSpans(bool fx, float c, float hw, float lo, float hi)
        {
            var block = new List<Vector2>();
            foreach (var W in wild)
            {
                if (W.rect)
                {
                    float a0 = fx ? W.x0 : W.z0, a1 = fx ? W.x1 : W.z1;
                    if (c + hw > a0 && c - hw < a1) block.Add(fx ? new Vector2(W.z0, W.z1) : new Vector2(W.x0, W.x1));
                }
                else
                {
                    float off = Mathf.Abs(c - (fx ? W.x : W.z)) - hw;
                    if (off < W.r) { float hc = Mathf.Sqrt(W.r * W.r - Mathf.Max(0, off) * Mathf.Max(0, off)), m = fx ? W.z : W.x; block.Add(new Vector2(m - hc, m + hc)); }
                }
            }
            float er = R - 10, po = Mathf.Abs(c - (fx ? C.x : C.z)) + hw, mid = fx ? C.z : C.x, ext = po < er ? Mathf.Sqrt(er * er - po * po) : 0;
            block.Add(new Vector2(-1e5f, mid - ext)); block.Add(new Vector2(mid + ext, 1e5f));
            block.Sort((a, b) => a.x.CompareTo(b.x));
            var o = new List<Vector2>(); float s = lo;
            foreach (var b in block)
            {
                if (b.y <= s) continue; if (b.x >= hi) break;
                if (b.x > s) o.Add(new Vector2(s, Mathf.Min(b.x, hi)));
                s = Mathf.Max(s, b.y); if (s >= hi) break;
            }
            if (s < hi) o.Add(new Vector2(s, hi));
            o.RemoveAll(v => v.y - v.x <= 3);
            return o;
        }

        // ---------------------------------------------------------------- wards
        public readonly World.Zone spire = new World.Zone { id = "spire", name = "THE SPIRE WARDS", sub = "Ad-Nostra", c = new Vector3(150, 0, -110), safe = true };
        public readonly World.Zone northgate = new World.Zone { id = "northgate", name = "NORTHGATE", sub = "The glass ward · Ad-Nostra", c = new Vector3(-190, 0, 470), safe = true };
        public readonly World.Zone kopje = new World.Zone { id = "kopje", name = "KOPJE HEIGHTS", sub = "The new city · Ad-Nostra", c = new Vector3(-330, 0, -60), safe = true };
        public readonly World.Zone sunrise = new World.Zone { id = "sunrise", name = "SUNRISE WARD", sub = "The new city · Ad-Nostra", c = new Vector3(330, 0, -60), safe = true };
        public readonly World.Zone dhow = new World.Zone { id = "dhow", name = "THE DHOW QUARTER", sub = "Old town by the sea · Ad-Nostra", c = new Vector3(-190, 0, -215), safe = true };
        public IEnumerable<World.Zone> Wards { get { yield return spire; yield return northgate; yield return kopje; yield return sunrise; yield return dhow; } }
        public bool IsWard(World.Zone z) => z == spire || z == northgate || z == kopje || z == sunrise || z == dhow;

        World.Zone WardOf(float x, float z)
        {
            if (z < -74) return dhow;
            if (z > 306) return northgate;
            if (x * x + z * z < 170 * 170) return spire;
            return x < 0 ? kopje : sunrise;
        }

        // the ward p is in, or null out in open country (and beyond the rampart)
        public World.Zone WardAt(Vector3 p)
        {
            float dx = p.x - C.x, dz = p.z - C.z;
            if (dx * dx + dz * dz > R * R || InWild(p.x, p.z, 0, true)) return null;
            return WardOf(p.x, p.z);
        }

        // ---------------------------------------------------------------- the seeded generator
        System.Random rng;
        float Rn(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        int Ri(int a, int b) => rng.Next(a, b + 1);
        bool Ch(float p) => rng.NextDouble() < p;
        T Pick<T>(T[] a) => a[rng.Next(a.Length)];

        // ---------------------------------------------------------------- materials
        Batcher B;
        Material painted, lawn, metal, facade, glass, shop, road, pave, water, lampGlow, blink;
        Material[] neon;
        readonly List<Material> lit = new List<Material>();   // facades whose windows light up after dark
        static readonly Color ROOF = new Color(0.66f, 0.54f, 0.4f), TRIM = new Color(0.89f, 0.84f, 0.72f);
        static readonly Color SAND = new Color(0.83f, 0.68f, 0.47f), WHITE = new Color(0.94f, 0.92f, 0.87f), TERRA = new Color(0.74f, 0.45f, 0.32f), CORAL = new Color(0.9f, 0.63f, 0.53f);
        static readonly Color PAVE = new Color(0.8f, 0.71f, 0.56f), TILES = new Color(0.78f, 0.46f, 0.33f), KERB = new Color(0.8f, 0.71f, 0.56f), POLE = new Color(0.17f, 0.2f, 0.23f);
        static readonly Color[] AWN = { new Color(0.7f, 0.25f, 0.2f), new Color(0.15f, 0.45f, 0.5f), new Color(0.88f, 0.65f, 0.2f), new Color(0.45f, 0.28f, 0.55f), new Color(0.3f, 0.52f, 0.3f), new Color(0.9f, 0.88f, 0.82f), new Color(0.17f, 0.25f, 0.55f) };
        const float FAC_W = 12, FAC_H = 14, SHOP_W = 8;   // metres per facade tile (three bays, four floors), per shopfront tile

        static Material TexMat(string name, Texture2D tex, Texture2D emit, float metal, float smooth, float detail)
        {
            var m = new Material(Mats.Lit) { name = name };
            m.SetTexture("_MainTex", tex);
            m.SetFloat("_VColor", 1); m.SetFloat("_Metallic", metal); m.SetFloat("_Glossiness", smooth); m.SetFloat("_Detail", detail);
            if (emit) { m.SetTexture("_EmissionMap", emit); m.SetColor("_EmissionColor", Color.black); }
            m.enableInstancing = true;
            return m;
        }

        void Materials()
        {
            painted = Mats.Solid(Color.white, 0, 0.22f, true);
            // the parks' lawns: a photo of green grass, watered and green all year
            lawn = painted;
            var green = Resources.Load<Texture2D>("AdNostra/Textures/GreenGrass");
            if (green)
            {
                green.wrapMode = TextureWrapMode.Repeat; green.anisoLevel = 6;
                lawn = new Material(Mats.Solid(Color.white, 0, 0.18f, true)) { name = "CityLawn" };
                lawn.SetTexture("_GrassTex", green);
                lawn.SetFloat("_LawnScale", 1.7f);
            }
            metal = Mats.Solid(Color.white, 0.7f, 0.55f, true);
            facade = TexMat("CityFacade", Tex.Wall(out var we), we, 0, 0.25f, 0.45f);
            glass = TexMat("CityGlass", Tex.Glass(out var ge), ge, 0.6f, 0.78f, 0.1f);
            shop = TexMat("CityShopfront", Tex.Shop(out var se), se, 0.1f, 0.45f, 0.25f);
            road = TexMat("CityRoad", Tex.Road(), null, 0, 0.12f, 0.35f);
            pave = TexMat("CityPaving", Tex.Paving(), null, 0, 0.15f, 0.35f);
            lit.Add(facade); lit.Add(glass); lit.Add(shop);
            water = Mats.Solid(new Color(0.16f, 0.42f, 0.47f), 0.2f, 0.92f);
            lampGlow = Mats.Glow(0xc8f1ff, 2.4f);
            blink = new Material(Mats.Glow(0xff3355, 3)) { name = "Glow" };   // its own copy: it blinks
            neon = new[] { Mats.Glow(0x3ee6ff, 2), Mats.Glow(0xff4fa0, 2), Mats.Glow(0xffb347, 2), Mats.Glow(0x6dff9a, 2), Mats.Glow(0xb07bff, 2), Mats.Glow(0xff5a3a, 2) };
        }

        // ---------------------------------------------------------------- writing geometry
        // an axis-aligned box: sides textured from world metres (tile tw wide, th tall; th 0 stretches the texture over
        // the box's height once), the top in the painted material, no bottom
        void TBox(Material m, float x0, float x1, float y0, float y1, float z0, float z1, Color col, float tw, float th, float u0, Color? top)
        {
            float V(float y) => th > 0 ? y / th : (y - y0) / (y1 - y0);
            // +z and -z faces
            foreach (int s in new[] { 1, -1 })
            {
                float z = s > 0 ? z1 : z0;
                B.Quad(m, new Vector3(x0, y0, z), new Vector3(x1, y0, z), new Vector3(x1, y1, z), new Vector3(x0, y1, z), new Vector3(0, 0, s),
                    new Vector2(u0, V(y0)), new Vector2(u0 + (x1 - x0) / tw, V(y0)), new Vector2(u0 + (x1 - x0) / tw, V(y1)), new Vector2(u0, V(y1)), col);
            }
            foreach (int s in new[] { 1, -1 })
            {
                float x = s > 0 ? x1 : x0, u1 = u0 + 0.37f;
                B.Quad(m, new Vector3(x, y0, z0), new Vector3(x, y0, z1), new Vector3(x, y1, z1), new Vector3(x, y1, z0), new Vector3(s, 0, 0),
                    new Vector2(u1, V(y0)), new Vector2(u1 + (z1 - z0) / tw, V(y0)), new Vector2(u1 + (z1 - z0) / tw, V(y1)), new Vector2(u1, V(y1)), col);
            }
            if (top.HasValue) Flat(painted, x0, z0, x1, z1, y1, top.Value, true);
        }

        // a flat rectangle facing up (the material's texture world-mapped, tile metres per repeat)
        void Flat(Material m, float x0, float z0, float x1, float z1, float y, Color col, bool shadows = false, float tile = 4)
        {
            B.Quad(m, new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), Vector3.up,
                new Vector2(x0 / tile, z0 / tile), new Vector2(x0 / tile, z1 / tile), new Vector2(x1 / tile, z1 / tile), new Vector2(x1 / tile, z0 / tile), col, shadows);
        }

        void Part(Mesh mesh, Vector3 at, Quaternion rot, Vector3 size, Material m, Color? col = null, bool shadows = true) => B.Add(mesh, at, rot, size, m, col, shadows);
        void Cube(Material m, Vector3 at, Vector3 size, Color? col = null, bool shadows = true) => B.Add(MeshKit.Box(), at, Quaternion.identity, size, m, col, shadows);

        // ---------------------------------------------------------------- the rows of the road atlas (v ranges)
        static readonly Vector2 PLAIN = new Vector2(0.01f, 0.24f), CROSS = new Vector2(0.26f, 0.49f), AVENUE = new Vector2(0.51f, 0.74f), STREET = new Vector2(0.76f, 0.99f);

        void RoadQuad(bool fx, float c, float hw, float s0, float s1, Vector2 row)
        {
            const float Y = 0.04f, U = 12;
            float u0 = s0 / U, u1 = s1 / U;
            if (fx) B.Quad(road, new Vector3(c - hw, Y, s0), new Vector3(c - hw, Y, s1), new Vector3(c + hw, Y, s1), new Vector3(c + hw, Y, s0), Vector3.up,
                new Vector2(u0, row.x), new Vector2(u1, row.x), new Vector2(u1, row.y), new Vector2(u0, row.y), Color.white, false);
            else B.Quad(road, new Vector3(s0, Y, c - hw), new Vector3(s1, Y, c - hw), new Vector3(s1, Y, c + hw), new Vector3(s0, Y, c + hw), Vector3.up,
                new Vector2(u0, row.x), new Vector2(u1, row.x), new Vector2(u1, row.y), new Vector2(u0, row.y), Color.white, false);
        }

        // ---------------------------------------------------------------- street furniture
        void Lamp(float x, float z, float ax, float az, float h = 6.2f)
        {
            float yaw = Mathf.Atan2(ax, az) * Mathf.Rad2Deg; var rot = Quaternion.Euler(0, yaw, 0); var dir = new Vector3(ax, 0, az).normalized;
            Cube(metal, new Vector3(x, h / 2, z), new Vector3(0.16f, h, 0.16f), POLE);
            Part(MeshKit.Box(), new Vector3(x, h - 0.1f, z) + dir * 0.7f, rot, new Vector3(0.1f, 0.1f, 1.5f), metal, POLE);
            Part(MeshKit.Box(), new Vector3(x, h - 0.22f, z) + dir * 1.3f, rot, new Vector3(0.3f, 0.12f, 0.7f), lampGlow, null, false);
            Blockers.Circle(new Vector3(x, 0, z), 0.2f, h);
        }

        void Palm(float x, float z, float s = 1, bool collide = true)
        {
            Color bark = new Color(0.45f, 0.36f, 0.26f), frond = Ch(0.5f) ? new Color(0.33f, 0.42f, 0.2f) : new Color(0.38f, 0.46f, 0.22f);
            float h = Rn(6.5f, 9.5f) * s, lean = Rn(-8, 8), yaw = Rn(0, 360);
            var rot = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(lean, 0, 0); var at = new Vector3(x, 0, z);
            Part(MeshKit.Cylinder(0.16f, 0.24f, 1, 7), at + rot * new Vector3(0, h / 2, 0), rot, new Vector3(s, h, s), painted, bark);
            var top = at + rot * new Vector3(0, h, 0);
            for (int i = 0; i < 8; i++)
            {
                var fr = Quaternion.Euler(0, i * 45 + yaw, 0) * Quaternion.Euler(28 + (i % 2) * 10, 0, 0);
                Part(MeshKit.Box(), top + fr * new Vector3(0, 0, 1.4f * s), fr, new Vector3(0.6f, 0.05f, 2.8f) * s, painted, frond);
            }
            if (collide) Blockers.Circle(at, 0.3f, h);
        }

        void Acacia(float x, float z, float s = 1)
        {
            Color bark = new Color(0.33f, 0.27f, 0.22f), leaf = new Color(0.3f, 0.38f, 0.16f) * Rn(0.9f, 1.1f);
            float h = Rn(3.5f, 5f) * s; var at = new Vector3(x, 0, z);
            Part(MeshKit.Cylinder(0.12f, 0.2f, 1, 7), at + new Vector3(0, h / 2, 0), Quaternion.Euler(Rn(-6, 6), 0, Rn(-6, 6)), new Vector3(1, h, 1), painted, bark);
            for (int k = 0; k < 3; k++)
                Part(MeshKit.Sphere(10, 5), at + new Vector3(Rn(-1, 1), h + Rn(0.2f, 0.7f), Rn(-1, 1)), Quaternion.Euler(0, Rn(0, 360), 0), new Vector3(Rn(3, 4.5f), Rn(0.5f, 0.8f), Rn(2.5f, 3.8f)) * s, painted, Season.Mark(leaf, 0.6f));   // street trees follow the season, but are watered
            Blockers.Circle(at, 0.3f, h);
        }

        void Bench(float x, float z, float yaw)
        {
            var rot = Quaternion.Euler(0, yaw, 0); var at = new Vector3(x, 0, z); var wood = new Color(0.54f, 0.35f, 0.2f);
            Part(MeshKit.Box(), at + rot * new Vector3(0, 0.46f, 0), rot, new Vector3(1.9f, 0.08f, 0.5f), painted, wood);
            Part(MeshKit.Box(), at + rot * new Vector3(0, 0.75f, -0.24f), rot, new Vector3(1.9f, 0.45f, 0.06f), painted, wood);
            foreach (float lx in new[] { -0.8f, 0.8f }) Part(MeshKit.Box(), at + rot * new Vector3(lx, 0.23f, 0), rot, new Vector3(0.08f, 0.46f, 0.46f), metal, new Color(0.17f, 0.17f, 0.17f));
            Blockers.Box(at, 1.9f, 0.5f, yaw * Mathf.Deg2Rad, 0.9f);
        }

        void Fountain(float x, float z, float r = 5)
        {
            var at = new Vector3(x, 0, z); var stone = new Color(0.79f, 0.71f, 0.56f);
            Part(MeshKit.Cylinder(r, r, 0.7f, 24), at + new Vector3(0, 0.35f, 0), Quaternion.identity, Vector3.one, painted, stone);
            Part(MeshKit.Cylinder(r - 0.45f, r - 0.45f, 0.06f, 24), at + new Vector3(0, 0.66f, 0), Quaternion.identity, Vector3.one, water, null, false);
            Part(MeshKit.Cylinder(0.45f, 0.45f, 2.4f, 8), at + new Vector3(0, 1.3f, 0), Quaternion.identity, Vector3.one, painted, stone);
            Part(MeshKit.Cylinder(1.7f, 1.7f, 0.25f, 16), at + new Vector3(0, 2.55f, 0), Quaternion.identity, Vector3.one, painted, new Color(0.85f, 0.78f, 0.64f));
            Part(MeshKit.Octahedron(), at + new Vector3(0, 3.1f, 0), Quaternion.identity, new Vector3(0.35f, 0.6f, 0.35f), Mats.Glow(0x9fe9ff, 2.2f), null, false);
            Blockers.Circle(at, r, 1.2f);
        }

        // ---------------------------------------------------------------- buildings
        class Style { public Color[] fac; public System.Func<float, float> h; public System.Func<float, bool> glass; public float dome; }
        Style ward, north, newCity, dhowS;

        void Styles()
        {
            ward = new Style { fac = new[] { SAND, SAND, WHITE, TERRA }, h = r => Rn(14, 40) + (r < 130 ? Rn(0, 45) : Rn(0, 20)), glass = h => h > 58 && Ch(0.55f), dome = 0.7f };
            north = new Style { fac = new[] { SAND, WHITE, TERRA, SAND }, h = r => Ch(0.5f) ? Rn(46, 124) : Rn(16, 44), glass = h => h > 44 && Ch(0.8f), dome = 0.3f };
            newCity = new Style { fac = new[] { SAND, TERRA, TERRA, WHITE, CORAL }, h = r => Rn(10, 30) + (Ch(0.14f) ? Rn(8, 26) : 0), glass = h => h > 46 && Ch(0.5f), dome = 0.6f };
            dhowS = new Style { fac = new[] { WHITE, WHITE, CORAL, CORAL, SAND }, h = r => Rn(6, 15) + (Ch(0.1f) ? Rn(4, 10) : 0), glass = h => false, dome = 0.5f };
        }

        Style StyleAt(float x, float z)
        {
            var w = WardOf(x, z);
            return w == northgate ? north : w == dhow ? dhowS : w == spire ? ward : newCity;
        }

        void Parapet(float w, float d, float x, float y, float z, Color col)
        {
            Cube(painted, new Vector3(x, y + 0.45f, z + d / 2), new Vector3(w, 0.9f, 0.35f), col);
            Cube(painted, new Vector3(x, y + 0.45f, z - d / 2), new Vector3(w, 0.9f, 0.35f), col);
            Cube(painted, new Vector3(x + w / 2, y + 0.45f, z), new Vector3(0.35f, 0.9f, d), col);
            Cube(painted, new Vector3(x - w / 2, y + 0.45f, z), new Vector3(0.35f, 0.9f, d), col);
        }

        void Rooftop(float w, float d, float x, float y, float z)
        {
            for (int k = Ri(0, 3); k > 0; k--)
            {
                float px = x + Rn(-w / 2 + 1.6f, w / 2 - 1.6f), pz = z + Rn(-d / 2 + 1.6f, d / 2 - 1.6f), t = Rn(0, 1);
                if (t < 0.3f) { Part(MeshKit.Cylinder(1, 1, 2.2f, 8), new Vector3(px, y + 1.4f, pz), Quaternion.identity, Vector3.one, painted, Ch(0.5f) ? new Color(0.6f, 0.6f, 0.57f) : new Color(0.31f, 0.45f, 0.53f)); Cube(metal, new Vector3(px, y + 0.15f, pz), new Vector3(2.2f, 0.3f, 2.2f), new Color(0.23f, 0.23f, 0.23f)); }
                else if (t < 0.55f) Cube(painted, new Vector3(px, y + 0.5f, pz), new Vector3(1.7f, 1, 1.3f), new Color(0.72f, 0.7f, 0.67f));
                else if (t < 0.85f) { Part(MeshKit.Box(), new Vector3(px, y + 0.8f, pz), Quaternion.Euler(-23, Rn(0, 17), 0), new Vector3(3.4f, 0.1f, 2.1f), metal, new Color(0.11f, 0.18f, 0.29f)); Cube(metal, new Vector3(px, y + 0.4f, pz), new Vector3(0.1f, 0.8f, 0.1f), new Color(0.33f, 0.33f, 0.33f)); }
                else { Cube(metal, new Vector3(px, y + 2, pz), new Vector3(0.1f, 4, 0.1f), new Color(0.47f, 0.47f, 0.47f)); Cube(blink, new Vector3(px, y + 4.1f, pz), Vector3.one * 0.2f, null, false); }
            }
        }

        void Mast(float x, float y, float z)
        {
            float sh = Rn(7, 14);
            Cube(painted, new Vector3(x, y + sh / 2, z), new Vector3(0.35f, sh, 0.35f), TRIM);
            Part(MeshKit.Sphere(8, 5), new Vector3(x, y + sh, z), Quaternion.identity, Vector3.one * 0.7f, blink, null, false);
        }

        void Awnings(float x0, float x1, float z0, float z1, List<int> faces)
        {
            // faces: 0 -x, 1 +x, 2 -z, 3 +z
            foreach (int f in faces)
            {
                if (Ch(0.3f)) continue;
                bool alongX = f >= 2; float L = alongX ? x1 - x0 : z1 - z0;
                int n = L > 15 ? 2 : 1; var col = Pick(AWN);
                float yaw = f == 3 ? 0 : f == 2 ? 180 : f == 1 ? 90 : -90, tilt = 19, dep = 1.9f;
                var rot = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(tilt, 0, 0);
                for (int k = 0; k < n; k++)
                {
                    float aw = Mathf.Min(L - 1.2f, Rn(3.5f, 6)), off = (k - (n - 1) / 2f) * (L / n), o = 0.15f + dep / 2 * Mathf.Cos(tilt * Mathf.Deg2Rad), y = 3.75f - dep / 2 * Mathf.Sin(tilt * Mathf.Deg2Rad);
                    Vector3 at = alongX ? new Vector3((x0 + x1) / 2 + off, y, f == 3 ? z1 + o : z0 - o) : new Vector3(f == 1 ? x1 + o : x0 - o, y, (z0 + z1) / 2 + off);
                    Part(MeshKit.Box(), at, rot, new Vector3(aw, 0.07f, dep), painted, col);
                }
            }
        }

        void Building(float lx0, float lx1, float lz0, float lz1, List<int> faces)
        {
            float ins = Rn(0, 0.3f), x0 = lx0 + ins, x1 = lx1 - ins, z0 = lz0 + ins, z1 = lz1 - ins, w = x1 - x0, d = z1 - z0;
            if (w < 5 || d < 5) return;
            float x = (x0 + x1) / 2, z = (z0 + z1) / 2, r = Mathf.Sqrt(x * x + z * z);
            var st = StyleAt(x, z);
            float h = st.h(r); if (Mathf.Min(w, d) < 9) h = Mathf.Min(h, 22);   // a narrow lot can't carry a tower
            Blockers.Box(new Vector3(x, 0, z), w + 0.4f, d + 0.4f, 0, h + 3);
            bool shopFront = h >= 7;
            if (shopFront) TBox(shop, x0 - 0.15f, x1 + 0.15f, 0, 4.4f, z0 - 0.15f, z1 + 0.15f, Color.white, SHOP_W, 0, Rn(0, 1), new Color(0.8f, 0.72f, 0.58f));
            if (st.glass(h))
            {   // a glass tower on a sandstone podium
                float ph = Rn(7, 11);
                TBox(facade, x0, x1, 0, ph, z0, z1, SAND, FAC_W, FAC_H, Rn(0, 1), ROOF); Parapet(w, d, x, ph, z, TRIM);
                float tw = w * Rn(0.55f, 0.72f), td = d * Rn(0.55f, 0.72f);
                var tint = Pick(new[] { new Color(0.85f, 0.95f, 1f), new Color(0.75f, 0.88f, 0.92f), new Color(1f, 0.92f, 0.8f), new Color(0.8f, 0.85f, 0.95f) });
                TBox(glass, x - tw / 2, x + tw / 2, ph, h, z - td / 2, z + td / 2, tint, FAC_W, FAC_H, Rn(0, 1), new Color(0.16f, 0.2f, 0.25f));
                Mast(x, h, z);
                if (shopFront) Awnings(x0, x1, z0, z1, faces);
                return;
            }
            var baseC = Pick(st.fac); var fc = baseC * Rn(0.93f, 1.04f); fc.a = 1;
            bool white = baseC == WHITE, coral = baseC == CORAL;
            int tiers = h > 34 ? Ri(2, 3) : 1; float y = 0, tw2 = w, td2 = d, rest = h, u0 = Rn(0, 1);
            for (int k = 0; k < tiers; k++)
            {   // stepped setbacks
                float th = k == tiers - 1 ? rest : rest * Rn(0.45f, 0.62f);
                TBox(facade, x - tw2 / 2, x + tw2 / 2, y, y + th, z - td2 / 2, z + td2 / 2, fc, FAC_W, FAC_H, u0, ROOF);
                y += th; rest -= th;
                if (k < tiers - 1 || !(white || coral)) Parapet(tw2, td2, x, y, z, coral ? new Color(0.85f, 0.8f, 0.69f) : TRIM);
                if (k < tiers - 1) { tw2 *= Rn(0.62f, 0.8f); td2 *= Rn(0.62f, 0.8f); }
            }
            if ((white || coral) && Ch(st.dome))
            {   // a whitewashed drum and dome
                float dr = Mathf.Min(tw2, td2) * Rn(0.3f, 0.42f);
                Part(MeshKit.Cylinder(dr, dr, 1.6f, 16), new Vector3(x, y + 0.8f, z), Quaternion.identity, Vector3.one, painted, TRIM);
                Part(MeshKit.Sphere(16, 8), new Vector3(x, y + 1.6f, z), Quaternion.identity, new Vector3(dr, dr * 0.9f, dr) * 2, painted, coral ? new Color(0.37f, 0.64f, 0.66f) : new Color(0.93f, 0.89f, 0.82f));
            }
            else
            {
                if (white || coral) Parapet(tw2, td2, x, y, z, new Color(0.93f, 0.89f, 0.82f));
                Rooftop(tw2, td2, x, y, z);
                if (h > 50) Mast(x, y, z);
            }
            if (!shopFront) return;
            Awnings(x0, x1, z0, z1, faces);
            if (faces.Count > 0 && h > 9 && Ch(0.35f))
            {   // a neon blade sign over the pavement
                int f = faces[rng.Next(faces.Count)]; float sh = Rn(2, 4), sy = Rn(5.6f, Mathf.Min(h - 2, 9));
                float sx = f == 0 ? x0 - 0.6f : f == 1 ? x1 + 0.6f : x + Rn(-w / 3, w / 3), sz = f == 2 ? z0 - 0.6f : f == 3 ? z1 + 0.6f : z + Rn(-d / 3, d / 3);
                bool along = f >= 2;
                Cube(painted, new Vector3(sx, sy, sz), new Vector3(along ? 0.16f : 1.2f, sh + 0.3f, along ? 1.2f : 0.16f), new Color(0.1f, 0.11f, 0.13f));
                Cube(Pick(neon), new Vector3(sx, sy, sz), new Vector3(along ? 0.22f : 1.0f, sh, along ? 1.0f : 0.22f), null, false);
            }
        }

        // split a block into lots, now and then leaving an alley between two
        void SplitLots(float x0, float x1, float z0, float z1, List<Vector4> o, int depth = 0)
        {
            float w = x1 - x0, d = z1 - z0, lim = depth == 0 ? 30 : Rn(18, 30);
            if ((w < lim && d < lim) || depth > 4) { o.Add(new Vector4(x0, x1, z0, z1)); return; }
            bool alongX = w >= d; float L = alongX ? w : d, gap = Ch(0.35f) ? Rn(2.5f, 4) : 0, t = Rn(0.36f, 0.64f) * L;
            if (alongX) { SplitLots(x0, x0 + t - gap / 2, z0, z1, o, depth + 1); SplitLots(x0 + t + gap / 2, x1, z0, z1, o, depth + 1); }
            else { SplitLots(x0, x1, z0, z0 + t - gap / 2, o, depth + 1); SplitLots(x0, x1, z0 + t + gap / 2, z1, o, depth + 1); }
        }

        // ---------------------------------------------------------------- parks and squares
        void Park(float x0, float x1, float z0, float z1)
        {
            parks.Add(Rect.MinMaxRect(x0, z0, x1, z1));
            float cx = (x0 + x1) / 2, cz = (z0 + z1) / 2;
            Flat(lawn, x0, z0, x1, z1, 0.03f, new Color(0.42f, 0.47f, 0.24f));   // the lawn
            Flat(pave, x0, cz - 2, x1, cz + 2, 0.07f, PAVE); Flat(pave, cx - 2, z0, cx + 2, cz - 2, 0.07f, PAVE); Flat(pave, cx - 2, cz + 2, cx + 2, z1, 0.07f, PAVE);
            if (Ch(0.5f)) Fountain(cx, cz, 4.5f);
            else
            {   // a great baobab in the middle
                Flat(pave, cx - 6, cz - 6, cx + 6, cz + 6, 0.075f, PAVE);
                float h = Rn(8, 10), r = Rn(1.3f, 1.7f); var col = new Color(0.5f, 0.44f, 0.4f); var at = new Vector3(cx, 0, cz);
                Part(MeshKit.Cylinder(r * 0.75f, r, h, 12), at + new Vector3(0, h / 2, 0), Quaternion.identity, Vector3.one, painted, col);
                for (int b = 0; b < 6; b++)
                {
                    var br = Quaternion.Euler(0, b * 60 + Rn(-15, 15), 0) * Quaternion.Euler(Rn(40, 70), 0, 0); float bl = Rn(1.8f, 3);
                    Part(MeshKit.Cylinder(0.12f, 0.3f, bl, 6), at + new Vector3(0, h - 0.2f, 0) + br * new Vector3(0, bl / 2, 0), br, Vector3.one, painted, col);
                    Part(MeshKit.Sphere(8, 5), at + new Vector3(0, h - 0.2f, 0) + br * new Vector3(0, bl, 0), Quaternion.identity, new Vector3(1.4f, 0.7f, 1.4f), painted, new Color(0.34f, 0.4f, 0.18f));
                }
                Blockers.Circle(at, r, h);
            }
            for (int k = 0, tries = 0; k < 8 && tries < 40; tries++)
            {
                float x = Rn(x0 + 3, x1 - 3), z = Rn(z0 + 3, z1 - 3);
                if (Mathf.Abs(x - cx) < 5 || Mathf.Abs(z - cz) < 5) continue;
                Acacia(x, z, Rn(0.8f, 1.2f)); k++;
            }
            foreach (var (sx, sz) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) }) { Palm(cx + sx * 4.2f, cz + sz * 4.2f); Bench(cx + sx * 9, cz + sz * 3.2f, sz > 0 ? 180 : 0); }
            Lamp(cx - 2.6f, z0 + 8, 1, 0); Lamp(cx + 2.6f, z1 - 8, -1, 0);
        }

        void Square(float x0, float x1, float z0, float z1)
        {
            float cx = (x0 + x1) / 2, cz = (z0 + z1) / 2, rr = Mathf.Min(x1 - x0, z1 - z0) / 2 - 4;
            Flat(pave, x0, z0, x1, z1, 0.07f, TILES, false, 3);
            Fountain(cx, cz, 6);
            for (int k = 0; k < 8; k++) { float a = (k / 8f + 1 / 16f) * Mathf.PI * 2; Palm(cx + Mathf.Cos(a) * rr, cz + Mathf.Sin(a) * rr); }
            for (int k = 0; k < 4; k++) { float a = k / 4f * Mathf.PI * 2; Bench(cx + Mathf.Sin(a) * 10, cz + Mathf.Cos(a) * 10, a * Mathf.Rad2Deg + 180); }   // facing the fountain
        }

        // ---------------------------------------------------------------- the walk graph
        class Node { public Vector3 p; public readonly List<(int to, float cost)> e = new List<(int, float)>(); }
        readonly List<Node> nodes = new List<Node>();
        readonly Dictionary<string, int> nodeKey = new Dictionary<string, int>();

        int NodeAt(string key, Vector3 p)
        {
            if (nodeKey.TryGetValue(key, out int id)) return id;
            nodes.Add(new Node { p = p }); nodeKey[key] = nodes.Count - 1;
            return nodes.Count - 1;
        }

        void Link(int a, int b)
        {
            if (a == b) return;
            float c = Flat(nodes[a].p - nodes[b].p);
            nodes[a].e.Add((b, c)); nodes[b].e.Add((a, c));
        }

        // nobody in the way, a little to either side, from a to b
        public static bool LineClear(Vector3 a, Vector3 b, float r = 0.5f)
        {
            float d = Flat(b - a); int n = Mathf.CeilToInt(d / 1.5f);
            for (int i = 1; i < n; i++) { var p = Vector3.Lerp(a, b, i / (float)n); if (Blockers.Blocked(p.x, p.z, r)) return false; }
            return true;
        }

        int Nearest(Vector3 p)
        {
            if (nodes.Count == 0) return -1;
            var order = new List<int>(); for (int i = 0; i < nodes.Count; i++) order.Add(i);
            order.Sort((a, b) => (nodes[a].p - p).sqrMagnitude.CompareTo((nodes[b].p - p).sqrMagnitude));
            for (int k = 0; k < Mathf.Min(8, order.Count); k++) if (LineClear(p, nodes[order[k]].p)) return order[k];
            return order[0];
        }

        List<int> AStar(int s, int g)
        {
            int n = nodes.Count; var gs = new float[n]; var from = new int[n]; var open = new List<int> { s }; var closed = new bool[n];
            for (int i = 0; i < n; i++) { gs[i] = float.MaxValue; from[i] = -1; }
            gs[s] = 0; var goal = nodes[g].p;
            while (open.Count > 0)
            {
                int bi = 0; float bf = float.MaxValue;
                for (int i = 0; i < open.Count; i++) { float f = gs[open[i]] + Flat(nodes[open[i]].p - goal); if (f < bf) { bf = f; bi = i; } }
                int cur = open[bi]; open.RemoveAt(bi);
                if (cur == g) { var path = new List<int>(); for (int c = g; c != -1; c = from[c]) path.Add(c); path.Reverse(); return path; }
                if (closed[cur]) continue; closed[cur] = true;
                foreach (var (to, cost) in nodes[cur].e)
                {
                    float t = gs[cur] + cost;
                    if (t < gs[to]) { gs[to] = t; from[to] = cur; if (!closed[to]) open.Add(to); }
                }
            }
            return null;
        }

        // Waypoints along the streets from a to b (empty when the straight walk is clear, or there's nothing better)
        public List<Vector3> Path(Vector3 a, Vector3 b)
        {
            var o = new List<Vector3>();
            if (nodes.Count == 0 || LineClear(a, b)) return o;
            int na = Nearest(a), nb = Nearest(b);
            if (na < 0 || nb < 0) return o;
            var ids = na == nb ? new List<int> { na } : AStar(na, nb);
            if (ids == null) return o;
            // pull the string a little: skip ahead along a straight street while the way is clear
            Vector3 cur = a; int k = 0;
            while (k < ids.Count)
            {
                int far = k;
                for (int t = k + 1; t < Mathf.Min(ids.Count, k + 4); t++) if (LineClear(cur, nodes[ids[t]].p)) far = t;
                cur = nodes[ids[far]].p; o.Add(cur); k = far + 1;
            }
            return o;
        }

        List<int> BridgeEnds;
        void Bridge()
        {
            foreach (int a in BridgeEnds)
            {
                var near = new List<int>();
                for (int b = 0; b < nodes.Count; b++)
                {
                    if (b == a || (nodes[b].p - nodes[a].p).sqrMagnitude > 95 * 95) continue;
                    bool linked = false; foreach (var e in nodes[a].e) if (e.to == b) linked = true;
                    if (!linked) near.Add(b);
                }
                near.Sort((x, y) => (nodes[x].p - nodes[a].p).sqrMagnitude.CompareTo((nodes[y].p - nodes[a].p).sqrMagnitude));
                int made = 0;
                foreach (int b in near) { if (made >= 3) break; if (LineClear(nodes[a].p, nodes[b].p, 0.6f)) { Link(a, b); made++; } }
            }
        }

        // ---------------------------------------------------------------- pavements (the townsfolk walk them)
        public struct Pave { public bool fx; public float c, s0, s1; public Vector3 At(float s) => fx ? new Vector3(c, 0, s) : new Vector3(s, 0, c); }
        public readonly List<Pave> paves = new List<Pave>();

        // a pavement within r of p, or false if there's none (out on the savannah)
        public bool PaveNear(Vector3 p, float rMin, float rMax, out Pave pv, out float s)
        {
            pv = default; s = 0;
            for (int i = 0; i < 30; i++)
            {
                var q = paves[Random.Range(0, paves.Count)];
                float s0 = q.s0, s1 = q.s1;
                // the stretch of this pavement within rMax of p
                float along = q.fx ? p.z : p.x, off = q.fx ? p.x - q.c : p.z - q.c;
                if (Mathf.Abs(off) > rMax) continue;
                float half = Mathf.Sqrt(rMax * rMax - off * off);
                s0 = Mathf.Max(s0, along - half); s1 = Mathf.Min(s1, along + half);
                if (s1 - s0 < 4) continue;
                float t = Random.Range(s0, s1); var at = q.At(t);
                if ((at - p).sqrMagnitude < rMin * rMin) continue;
                pv = q; s = t; return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- building it
        readonly Transform root;
        float nightK = -1, blinkT;

        public City(Transform parent)
        {
            root = new GameObject("City").transform; root.SetParent(parent, false);
            Shape(); parks.Clear();
            rng = new System.Random(2137);
            B = new Batcher(root, 200);
            Materials(); Styles();
            Streets();
            Bridge();
            Boulevard();
            Promenade();
            Rampart();
            foreach (var s in STOPS) Flat(pave, s.p.x - 10, s.p.z - 10, s.p.x + 10, s.p.z + 10, 0.075f, PAVE);   // a paved square round each new stop
            B.Build();
        }

        class Piece { public bool fx; public float c, hw, s0, s1; public bool t0, t1; public int a, b; }

        void Streets()
        {
            var pieces = new List<Piece>(); var inters = new Dictionary<long, Vector4>();   // x, z, hx, hz
            long K(int ix, int iz) => ((long)ix << 32) ^ (uint)iz;
            // every grid line, cut into pieces between junctions and round the wild ground
            foreach (bool fx in new[] { true, false })
            {
                int L0 = fx ? XL0 : ZL0, L1 = fx ? XL1 : ZL1, A0 = fx ? ZL0 : XL0, A1 = fx ? ZL1 : XL1;
                for (int i = L0; i <= L1; i++)
                {
                    float c = i * GRID, hw = HW(i);
                    for (int j = A0 - 1; j <= A1; j++)
                    {
                        bool e0 = j >= A0 && j <= A1, e1 = j + 1 >= A0 && j + 1 <= A1;
                        float lo = j * GRID + (e0 ? HW(j) : 0), hi = (j + 1) * GRID - (e1 ? HW(j + 1) : 0);
                        foreach (var sp in FreeSpans(fx, c, hw, lo, hi))
                        {
                            var p = new Piece { fx = fx, c = c, hw = hw, s0 = sp.x, s1 = sp.y, t0 = e0 && Mathf.Approximately(sp.x, lo), t1 = e1 && Mathf.Approximately(sp.y, hi) };
                            // the walk graph: junctions, and the dead ends where a street meets wild ground
                            Vector3 At(float s) => fx ? new Vector3(c, 0, s) : new Vector3(s, 0, c);
                            int ix0 = fx ? i : j, iz0 = fx ? j : i, ix1 = fx ? i : j + 1, iz1 = fx ? j + 1 : i;
                            if (p.t0) { inters[K(ix0, iz0)] = new Vector4(ix0 * GRID, iz0 * GRID, HW(ix0), HW(iz0)); p.a = NodeAt("j" + ix0 + "," + iz0, new Vector3(ix0 * GRID, 0, iz0 * GRID)); }
                            else p.a = NodeAt("e" + Mathf.RoundToInt(At(p.s0).x) + "," + Mathf.RoundToInt(At(p.s0).z), At(p.s0));
                            if (p.t1) { inters[K(ix1, iz1)] = new Vector4(ix1 * GRID, iz1 * GRID, HW(ix1), HW(iz1)); p.b = NodeAt("j" + ix1 + "," + iz1, new Vector3(ix1 * GRID, 0, iz1 * GRID)); }
                            else p.b = NodeAt("e" + Mathf.RoundToInt(At(p.s1).x) + "," + Mathf.RoundToInt(At(p.s1).z), At(p.s1));
                            Link(p.a, p.b);
                            pieces.Add(p);
                        }
                    }
                }
            }
            foreach (var p in pieces)
            {
                float a = p.s0, b = p.s1;
                if (p.t0 && b - a > 12) { RoadQuad(p.fx, p.c, p.hw, a, a + 3, CROSS); a += 3; }   // zebra crossings at the junctions
                if (p.t1 && b - a > 9) { RoadQuad(p.fx, p.c, p.hw, b - 3, b, CROSS); b -= 3; }
                RoadQuad(p.fx, p.c, p.hw, a, b, p.hw > 6 ? AVENUE : STREET);
                foreach (int sd in new[] { -1, 1 })
                {
                    // pavement (round the corner at a junction), kerb, lamps, palms in planters on the avenues
                    float e0 = p.s0 - (p.t0 ? SW : 0), e1 = p.s1 + (p.t1 ? SW : 0), o0 = p.c + sd * p.hw, o1 = p.c + sd * (p.hw + SW);
                    if (p.fx) Flat(pave, Mathf.Min(o0, o1), e0, Mathf.Max(o0, o1), e1, 0.07f, PAVE); else Flat(pave, e0, Mathf.Min(o0, o1), e1, Mathf.Max(o0, o1), 0.07f, PAVE);
                    float ko = p.c + sd * (p.hw + 0.12f), km = (p.s0 + p.s1) / 2, kl = p.s1 - p.s0;
                    Cube(painted, p.fx ? new Vector3(ko, 0.08f, km) : new Vector3(km, 0.08f, ko), p.fx ? new Vector3(0.24f, 0.16f, kl) : new Vector3(kl, 0.16f, 0.24f), KERB, false);
                    float lo = p.c + sd * (p.hw + 0.55f), po = p.c + sd * (p.hw + 1.6f);
                    for (float s = p.s0 + 8 + (sd > 0 ? 17 : 0); s < p.s1 - 6; s += 34)
                    {
                        if (p.fx) Lamp(lo, s, -sd, 0); else Lamp(s, lo, 0, -sd);
                        float ps = s + 17;
                        if (p.hw > 6 && ps < p.s1 - 5)
                        {
                            float x = p.fx ? po : ps, z = p.fx ? ps : po;
                            Palm(x, z); Cube(painted, new Vector3(x, 0.2f, z), new Vector3(1.3f, 0.4f, 1.3f), new Color(0.72f, 0.63f, 0.49f));
                        }
                    }
                    if (e1 - e0 > 8) paves.Add(new Pave { fx = p.fx, c = p.c + sd * (p.hw + 2.3f), s0 = e0 + 1, s1 = e1 - 1 });
                }
            }
            foreach (var I in inters.Values)
            {   // the junctions
                float x0 = I.x - I.z, x1 = I.x + I.z, z0 = I.y - I.w, z1 = I.y + I.w;
                B.Quad(road, new Vector3(x0, 0.04f, z0), new Vector3(x0, 0.04f, z1), new Vector3(x1, 0.04f, z1), new Vector3(x1, 0.04f, z0), Vector3.up,
                    new Vector2(x0 / 12, PLAIN.x), new Vector2(x0 / 12, PLAIN.y), new Vector2(x1 / 12, PLAIN.y), new Vector2(x1 / 12, PLAIN.x), Color.white, false);
            }
            // where a street stops at open ground (a plain, the Crater's rim), walk across to the streets nearby
            var ends = new List<int>(); foreach (var p in pieces) { if (!p.t0) ends.Add(p.a); if (!p.t1) ends.Add(p.b); }
            BridgeEnds = ends;
            // the blocks: paved, cut into lots, a building on each (now and then a park or a square instead)
            for (int i = XL0 - 1; i <= XL1; i++)
                for (int j = ZL0 - 1; j <= ZL1; j++)
                {
                    float x0 = i * GRID + HW(i) + SW, x1 = (i + 1) * GRID - HW(i + 1) - SW, z0 = Mathf.Max(j * GRID + HW(j) + SW, COAST + 4), z1 = (j + 1) * GRID - HW(j + 1) - SW;
                    if (x1 - x0 < 8 || z1 - z0 < 8) continue;
                    int why = WildReason(x0, x1, z0, z1, 0.5f); bool clean = why == 0;
                    if (clean)
                    {
                        float roll = Rn(0, 1);
                        if (roll < 0.045f) { Park(x0, x1, z0, z1); continue; }
                        if (roll < 0.075f) { Square(x0, x1, z0, z1); continue; }
                        Flat(pave, x0, z0, x1, z1, 0.07f, PAVE);
                    }
                    var lots = new List<Vector4>(); SplitLots(x0, x1, z0, z1, lots);
                    foreach (var L in lots)
                    {
                        if (!clean && WildReason(L.x, L.y, L.z, L.w, 2) != 0) continue;
                        if (!clean) Flat(pave, L.x, L.z, L.y, L.w, 0.07f, PAVE);
                        var faces = new List<int>();
                        if (L.x - x0 < 0.01f) faces.Add(0); if (x1 - L.y < 0.01f) faces.Add(1);
                        if (L.z - z0 < 0.01f) faces.Add(2); if (z1 - L.w < 0.01f) faces.Add(3);
                        Building(L.x, L.y, L.z, L.w, faces);
                    }
                }
        }

        // the palm boulevard round the old wall, joining its four gates to the streets outside
        void Boulevard()
        {
            const int N = 120; float r0 = BLVD0, r1 = BLVD1, r2 = BLVD1 + SW;
            Vector3 P(float r, float a) => new Vector3(Mathf.Sin(a) * r, 0, Mathf.Cos(a) * r);
            for (int k = 0; k < N; k++)
            {
                float a0 = k / (float)N * Mathf.PI * 2, a1 = (k + 1) / (float)N * Mathf.PI * 2, am = (a0 + a1) / 2;
                float u0 = a0 * (r0 + r1) / 2 / 12, u1 = a1 * (r0 + r1) / 2 / 12; var y = Vector3.up * 0.04f;
                B.Quad(road, P(r0, a0) + y, P(r1, a0) + y, P(r1, a1) + y, P(r0, a1) + y, Vector3.up, new Vector2(u0, AVENUE.x), new Vector2(u0, AVENUE.y), new Vector2(u1, AVENUE.y), new Vector2(u1, AVENUE.x), Color.white, false);
                var q = new[] { P(r1, a0), P(r2, a0), P(r2, a1), P(r1, a1) }; var yy = Vector3.up * 0.07f;
                B.Quad(pave, q[0] + yy, q[1] + yy, q[2] + yy, q[3] + yy, Vector3.up, new Vector2(q[0].x / 4, q[0].z / 4), new Vector2(q[1].x / 4, q[1].z / 4), new Vector2(q[2].x / 4, q[2].z / 4), new Vector2(q[3].x / 4, q[3].z / 4), PAVE, false);
                bool gate = false; foreach (float g in new[] { 0f, 90, 180, 270 }) if (Mathf.Abs(Mathf.DeltaAngle(am * Mathf.Rad2Deg, g)) < 9) gate = true;
                if (gate) continue;
                var p = P(r1 + 0.55f, am);
                if (Flat(p - World.MARKET) < 26) continue;   // the market's stalls come down to here
                if (k % 3 == 0) Lamp(p.x, p.z, -Mathf.Sin(am), -Mathf.Cos(am));
                if (k % 4 == 2) { var pp = P(r2 - 1.4f, am); Palm(pp.x, pp.z); }
            }
        }

        // the seafront promenade either side of the Harbour: palms, lamps, benches and a rail along the water
        void Promenade()
        {
            float z0 = World.SHORE + 2, z1 = COAST + 4, xa = 82, xe = Mathf.Sqrt(WALL_R * WALL_R - (C.z - z0) * (C.z - z0)) - 14;
            foreach (int sx in new[] { -1, 1 })
            {
                Flat(pave, sx < 0 ? -xe : xa, z0, sx < 0 ? -xa : xe, z1, 0.07f, PAVE);
                int k = 0;
                for (float x = xa + 8; x < xe - 6; x += 16, k++)
                {
                    Palm(sx * x, z1 - 6);
                    if (k % 2 == 1) Lamp(sx * (x + 8), z0 + 2.5f, 0, -1); else Bench(sx * (x + 8), z0 + 4.5f, 180);
                }
                // the rail along the water, open on the west side where Hawthorne's Cove's jetty runs out (World/Cove.cs)
                float g0 = -World.COVE_X - 2.2f, g1 = -World.COVE_X + 2.2f;
                bool gap = sx < 0;
                for (float x = xa; x < xe; x += 2.5f) if (!gap || x < g0 || x > g1) Cube(metal, new Vector3(sx * x, 0.52f, z0 + 0.3f), new Vector3(0.08f, 1.05f, 0.08f), POLE);
                foreach (var (a, b) in gap ? new[] { (xa, g0), (g1, xe) } : new[] { (xa, xe) })
                {
                    float len = b - a;
                    foreach (float y in new[] { 1.05f, 0.6f }) Cube(metal, new Vector3(sx * (a + len / 2), y, z0 + 0.3f), new Vector3(len, 0.07f, 0.07f), POLE);
                    Blockers.Box(new Vector3(sx * (a + len / 2), 0, z0 + 0.3f), len, 0.4f, 0, 1.1f);
                }
            }
        }

        // the rampart round the city, open to the sea, with towers along it and bastions where it meets the shore
        void Rampart()
        {
            const int SEG = 200; const float H = 22, T = 4;
            var wall = new Color(0.71f, 0.55f, 0.38f); var cap = new Color(0.86f, 0.76f, 0.58f); var gold = Mats.Glow(0xe8c46a, 1.6f);
            float len = 2 * Mathf.PI * WALL_R / SEG + 0.4f;
            for (int i = 0; i < SEG; i++)
            {
                float a = (i + 0.5f) / SEG * 360, ar = a * Mathf.Deg2Rad;
                var p = C + new Vector3(Mathf.Sin(ar), 0, Mathf.Cos(ar)) * WALL_R;
                if (p.z < World.SHORE + 6) continue;   // the sea
                var rot = Quaternion.Euler(0, a, 0);
                Part(MeshKit.Box(), p + new Vector3(0, H / 2 - 2, 0), rot, new Vector3(len, H + 2, T), painted, wall);
                Part(MeshKit.Box(), p + new Vector3(0, H, 0), rot, new Vector3(len, 0.6f, T + 0.8f), painted, cap);
                Part(MeshKit.Box(), p + new Vector3(0, H - 1.2f, 0) - rot * Vector3.forward * (T / 2 + 0.05f), rot, new Vector3(len, 0.25f, 0.1f), gold, null, false);
                if (i % 2 == 0) Part(MeshKit.Box(), p + new Vector3(0, H + 0.8f, 0) + rot * Vector3.forward * 1.4f, rot, new Vector3(2.2f, 1.2f, 1), painted, wall);
                Blockers.Box(p, len, T, ar, H);
                if (i % 10 == 5)
                {   // a tower
                    Part(MeshKit.Cylinder(5.5f, 6.5f, H + 8, 12), p + new Vector3(0, (H + 8) / 2 - 2, 0), Quaternion.identity, Vector3.one, painted, wall * 0.95f);
                    Part(MeshKit.Cylinder(6.6f, 6.6f, 0.8f, 12), p + new Vector3(0, H + 6.4f, 0), Quaternion.identity, Vector3.one, painted, cap);
                    Part(MeshKit.Torus(6.65f, 0.25f, 4, 24), p + new Vector3(0, H + 4.5f, 0), Quaternion.Euler(90, 0, 0), Vector3.one, gold, null, false);
                    Part(MeshKit.Sphere(8, 5), p + new Vector3(0, H + 8, 0), Quaternion.identity, Vector3.one * 0.8f, blink, null, false);
                    Blockers.Circle(p, 6.5f, H + 6);
                }
            }
            foreach (int sx in new[] { -1, 1 })
            {   // the bastions on the shore
                float z = World.SHORE + 4, x = sx * Mathf.Sqrt(WALL_R * WALL_R - (C.z - z) * (C.z - z));
                var p = new Vector3(x, 0, z);
                Part(MeshKit.Cylinder(13, 15, H + 26, 8), p + new Vector3(0, (H + 26) / 2 - 4, 0), Quaternion.identity, Vector3.one, painted, wall * 0.92f);
                Part(MeshKit.Torus(13.2f, 0.35f, 4, 32), p + new Vector3(0, H + 21.5f, 0), Quaternion.Euler(90, 0, 0), Vector3.one, gold, null, false);
                Blockers.Circle(p, 15, H + 22);
            }
        }

        // ---------------------------------------------------------------- per frame
        float cullT;
        public void Update(Vector3 cam, float sunElevation)
        {
            // windows light up as the sun goes down
            float k = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(8, -6, sunElevation));
            if (Mathf.Abs(k - nightK) > 0.02f)
            {
                nightK = k;
                var warm = new Color(1f, 0.72f, 0.42f) * Mathf.Lerp(0.12f, 1.6f, k);
                foreach (var m in lit) m.SetColor("_EmissionColor", warm);
            }
            // the red lights on the towers and the rampart
            blinkT += Time.deltaTime;
            bool on = Mathf.Repeat(blinkT, 1.6f) < 0.8f;
            blink.SetColor("_EmissionColor", Mats.Hex(0xff3355) * (on ? 2.7f : 0.25f));
            // cells deep in the fog are left out
            if ((cullT -= Time.deltaTime) > 0) return;
            cullT = 0.3f;
            float far = Quality.fogEnd + 220;
            foreach (var (r, c) in B.made) { if (!r) continue; bool show = (new Vector3(c.x - cam.x, 0, c.z - cam.z)).sqrMagnitude < far * far; if (r.enabled != show) r.enabled = show; }
        }

        public void ShowAll() { foreach (var (r, _) in B.made) if (r) r.enabled = true; cullT = 0; }

        // ---------------------------------------------------------------- the textures, drawn once in code
        static class Tex
        {
            static Texture2D Make(int w, int h, Color32[] px, string name)
            {
                var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
                t.SetPixels32(px); t.Apply(true, true);
                return t;
            }
            static Color32 C32(Color c) => new Color32((byte)(Mathf.Clamp01(c.r) * 255), (byte)(Mathf.Clamp01(c.g) * 255), (byte)(Mathf.Clamp01(c.b) * 255), 255);
            static void Fill(Color32[] px, int w, int x0, int y0, int x1, int y1, Color c) { for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) px[y * w + x] = C32(c); }

            // plaster with windows: three bays (12 m) and four floors (14 m); some shuttered, some lit after dark
            public static Texture2D Wall(out Texture2D emit)
            {
                const int N = 256; var px = new Color32[N * N]; var em = new Color32[N * N]; var r = new System.Random(11);
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float n = Mathf.PerlinNoise(x * 0.06f, y * 0.06f) * 0.07f + (float)r.NextDouble() * 0.035f;
                        float v = 0.9f + n - (y % 64 < 4 ? 0.1f : 0);   // a string course at each floor
                        px[y * N + x] = C32(new Color(v, v * 0.99f, v * 0.97f)); em[y * N + x] = new Color32(0, 0, 0, 255);
                    }
                for (int f = 0; f < 4; f++)
                    for (int b = 0; b < 3; b++)
                    {
                        int cx = (int)((b + 0.5f) * N / 3f), x0 = cx - 15, x1 = cx + 15, y0 = f * 64 + 14, y1 = f * 64 + 50;
                        Fill(px, N, x0 - 3, y0 - 4, x1 + 3, y0 - 1, new Color(0.98f, 0.97f, 0.94f));   // the sill
                        Fill(px, N, x0 - 2, y0 - 1, x1 + 2, y1 + 2, new Color(0.97f, 0.96f, 0.93f));   // the frame
                        bool shut = r.NextDouble() < 0.16, on = !shut && r.NextDouble() < 0.38;
                        float warm = 0.75f + (float)r.NextDouble() * 0.25f;
                        for (int y = y0; y < y1; y++)
                            for (int x = x0; x < x1; x++)
                            {
                                float u = (y - y0) / (float)(y1 - y0);
                                Color c;
                                if (shut) c = ((y - y0) % 4 < 2 ? new Color(0.36f, 0.5f, 0.46f) : new Color(0.28f, 0.4f, 0.37f));
                                else
                                {
                                    c = Color.Lerp(new Color(0.09f, 0.11f, 0.14f), new Color(0.24f, 0.3f, 0.36f), u * 0.8f + ((x - x0 + y - y0) % 23 < 4 ? 0.2f : 0));
                                    if (x == cx || x == cx - 1 || y == y0 + 22 || y == y0 + 23) c = new Color(0.92f, 0.9f, 0.86f);   // the glazing bars
                                    else if (on) em[y * N + x] = C32(new Color(warm, warm * (0.78f + u * 0.1f), warm * 0.55f));
                                }
                                px[y * N + x] = C32(c);
                            }
                    }
                emit = Make(N, N, em, "facade glow");
                return Make(N, N, px, "facade");
            }

            // a curtain wall: mullions every 1.5 m, a dark spandrel at each floor, panes lit here and there
            public static Texture2D Glass(out Texture2D emit)
            {
                const int N = 256; var px = new Color32[N * N]; var em = new Color32[N * N]; var r = new System.Random(5);
                var lit = new bool[8, 4]; for (int i = 0; i < 8; i++) for (int f = 0; f < 4; f++) lit[i, f] = r.NextDouble() < 0.28;
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        int f = y / 64, fy = y % 64, i = x / 32, ix = x % 32;
                        Color c; bool pane = false;
                        if (fy < 11) c = new Color(0.17f, 0.21f, 0.25f);
                        else if (ix < 2 || fy < 13) c = new Color(0.62f, 0.66f, 0.68f);
                        else { float u = (fy - 13) / 51f; c = Color.Lerp(new Color(0.25f, 0.36f, 0.44f), new Color(0.55f, 0.68f, 0.76f), u * 0.7f + (i % 3) * 0.06f); pane = true; }
                        px[y * N + x] = C32(c);
                        em[y * N + x] = pane && lit[i, f] ? C32(new Color(0.8f, 0.86f, 0.95f) * 0.7f) : new Color32(0, 0, 0, 255);
                    }
                emit = Make(N, N, em, "glass glow");
                return Make(N, N, px, "curtain wall");
            }

            // shopfronts: two shops to 8 m, a painted fascia above the windows, a door each, stone piers between
            public static Texture2D Shop(out Texture2D emit)
            {
                const int W = 256, H = 128; var px = new Color32[W * H]; var em = new Color32[W * H]; var r = new System.Random(3);
                var fascia = new[] { new Color(0.7f, 0.22f, 0.18f), new Color(0.12f, 0.4f, 0.46f), new Color(0.86f, 0.62f, 0.18f), new Color(0.22f, 0.3f, 0.55f), new Color(0.3f, 0.5f, 0.28f), new Color(0.48f, 0.26f, 0.5f) };
                for (int i = 0; i < px.Length; i++) { px[i] = C32(new Color(0.84f, 0.77f, 0.64f)); em[i] = new Color32(0, 0, 0, 255); }
                Fill(px, W, 0, 0, W, 8, new Color(0.62f, 0.55f, 0.45f));   // the plinth
                for (int s = 0; s < 2; s++)
                {
                    int x0 = s * 128 + 8, x1 = s * 128 + 120; var fc = fascia[r.Next(fascia.Length)];
                    Fill(px, W, x0, 98, x1, 120, fc);
                    var neons = new[] { new Color(0.3f, 0.95f, 1f), new Color(1f, 0.4f, 0.7f), new Color(1f, 0.75f, 0.35f) }; var neon = neons[r.Next(3)];
                    for (int k = 0; k < 7; k++) { int lx = x0 + 14 + k * 12; Fill(px, W, lx, 104, lx + 8, 114, new Color(0.95f, 0.93f, 0.88f)); for (int y = 104; y < 114; y++) for (int x = lx; x < lx + 8; x++) em[y * W + x] = C32(neon * 0.9f); }
                    int door = s == 0 ? x1 - 30 : x0 + 6;
                    for (int y = 8; y < 94; y++)
                        for (int x = x0; x < x1; x++)
                        {
                            bool isDoor = x >= door && x < door + 24, bar = (x - x0) % 28 < 2 || y < 12 || y > 90;
                            Color c = isDoor ? (y < 80 ? new Color(0.2f, 0.14f, 0.1f) : new Color(0.35f, 0.25f, 0.17f)) : bar ? new Color(0.2f, 0.2f, 0.21f) : Color.Lerp(new Color(0.16f, 0.15f, 0.14f), new Color(0.42f, 0.36f, 0.28f), (y - 8) / 86f * 0.6f);
                            px[y * W + x] = C32(c);
                            if (!isDoor && !bar) em[y * W + x] = C32(new Color(0.55f, 0.4f, 0.24f));
                        }
                }
                emit = Make(W, H, em, "shopfront glow");
                return Make(W, H, px, "shopfront");
            }

            // the road atlas, 12 m along: rows (bottom up) plain, zebra crossing, avenue, street
            public static Texture2D Road()
            {
                const int N = 256; var px = new Color32[N * N]; var r = new System.Random(9);
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float n = Mathf.PerlinNoise(x * 0.09f, y * 0.09f) * 0.05f + (float)r.NextDouble() * 0.05f;
                        int row = y / 64; float v = (y % 64) / 63f;   // across the road
                        Color c = new Color(0.4f + n, 0.37f + n, 0.33f + n);
                        var line = new Color(0.86f, 0.83f, 0.76f); var yellow = new Color(0.9f, 0.7f, 0.25f);
                        bool edge = Mathf.Abs(v - 0.07f) < 0.015f || Mathf.Abs(v - 0.93f) < 0.015f;
                        if (row == 1) { if ((y % 64) > 4 && (y % 64) < 60 && ((y % 64) / 6) % 2 == 0) c = line; }
                        else if (row == 2) { if (edge || Mathf.Abs(v - 0.485f) < 0.012f || Mathf.Abs(v - 0.515f) < 0.012f) c = edge ? line : yellow; else if ((Mathf.Abs(v - 0.27f) < 0.012f || Mathf.Abs(v - 0.73f) < 0.012f) && x % 128 < 48) c = line; }
                        else if (row == 3) { if (edge) c = line; else if (Mathf.Abs(v - 0.5f) < 0.015f && x % 128 < 48) c = line; }
                        px[y * N + x] = C32(c);
                    }
                return Make(N, N, px, "roads");
            }

            // flagstones, 1 m, four to the tile (the vertex colour tints them: sandstone, or terracotta in the squares)
            public static Texture2D Paving()
            {
                const int N = 128; var px = new Color32[N * N]; var r = new System.Random(2);
                var shade = new float[4, 4]; for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++) shade[i, j] = 0.86f + (float)r.NextDouble() * 0.14f;
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float v = (x % 32 == 0 || y % 32 == 0) ? 0.62f : shade[x / 32, y / 32] + (float)r.NextDouble() * 0.04f;
                        px[y * N + x] = C32(new Color(v, v, v));
                    }
                return Make(N, N, px, "paving");
            }
        }
    }
}
