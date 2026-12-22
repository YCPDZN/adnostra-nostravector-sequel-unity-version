using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AdNostra
{
    // Ad-Nostra and the savannah around it, at golden hour: Concordia Plaza with the Governor's dais and his statue,
    // the old wall round it, the districts where the Remnants are (the Dry Reservoir, the Ashfall Tenements, the Rail
    // Yards and the Crater), and round all of it the big city out to the rampart (City.cs). Everything is generated in code.
    public partial class World   // (Antarctica: Antarctica.cs)
    {
        public class Zone { public string id, name, sub; public Vector3 c; public float r; public bool safe; public int pl; }
        public class Beacon { public string id, name; public Vector3 pos; public Transform flame; }
        public class Shard { public Vector3 pos; public GameObject go; public bool active = true; public float respawnT; }

        public readonly List<Zone> zones = new List<Zone>();
        public readonly List<Beacon> beacons = new List<Beacon>();
        public readonly List<Shard> shards = new List<Shard>();
        public Transform root;
        public Light sun;
        public DayCycle day;   // the real time of day; starts when you enter the world (the title keeps its sunset)
        public Vector3 spawn = new Vector3(0, 0, -16);
        public Vector3 daisPos = new Vector3(0, 0, 9);
        public const float DAIS_H = 1.2f;
        public GameObject governor;
        public City city;   // the street grid and the wards, out to the rampart

        public static readonly Vector3 PLAZA = Vector3.zero;
        public static readonly Vector3 RESV = new Vector3(0, 0, 175);
        public static readonly Vector3 TENE = new Vector3(-185, 0, 10);
        public static readonly Vector3 CRATER = new Vector3(0, 0, 400);
        public static readonly Vector3 RAIL = new Vector3(185, 0, 10);
        public static readonly Vector3 MARKET = new Vector3(0, 0, 95);
        public static readonly Vector3 HARBOUR = new Vector3(0, 0, -275);
        public const float SHORE = -292;   // the sea, south of here
        const float RING_R = 62, BOUND = 560;
        static readonly Vector3 PLAY_C = new Vector3(0, 0, 150);

        Batcher batch;
        Material painted, metal, glowWarm, glowCyan;
        readonly List<(GameObject go, Vector3 c)> grassChunks = new List<(GameObject, Vector3)>();
        static readonly Color SAND = new Color(0.83f, 0.68f, 0.47f), SAND_D = new Color(0.7f, 0.55f, 0.37f), PALE = new Color(0.9f, 0.8f, 0.62f);

        public void Build()
        {
            root = new GameObject("World").transform;
            Blockers.Clear();
            batch = new Batcher(root);
            painted = Mats.Solid(Color.white, 0, 0.22f, true);
            metal = Mats.Solid(Color.white, 0.7f, 0.55f, true);
            glowWarm = Mats.Glow(0xffc27a, 2.2f);
            glowCyan = Mats.Glow(0x3ee6ff, 3);
            Random.InitState(2137);

            zones.Add(new Zone { id = "lantern", name = "THE SALT LANTERN", sub = "Cantina of Ad-Nostra", c = LANTERN_C, r = 0, safe = true });
            zones.Add(new Zone { id = "plaza", name = "CONCORDIA PLAZA", sub = "Heart of Ad-Nostra", c = PLAZA, r = 44, safe = true });
            zones.Add(new Zone { id = "city", name = "AD-NOSTRA", sub = "Within the Rampart Ring", c = PLAZA, r = RING_R + 2, safe = true });
            zones.Add(new Zone { id = "reservoir", name = "THE DRY RESERVOIR", sub = "Drained in the war", c = RESV, r = 60, pl = 1 });
            zones.Add(new Zone { id = "tenements", name = "THE ASHFALL TENEMENTS", sub = "Burnt-out housing blocks", c = TENE, r = 66, pl = 2 });
            zones.Add(new Zone { id = "rail", name = "THE SUNKEN RAIL YARDS", sub = "The old freight terminus", c = RAIL, r = 64, pl = 4 });
            zones.Add(new Zone { id = "market", name = "THE LANTERN MARKET", sub = "Bazaar", c = MARKET, r = 20, safe = true });
            zones.Add(new Zone { id = "homestead", name = "THE HOMESTEAD", sub = "Your plot", c = Homestead.Centre, r = 26, safe = true });
            zones.Add(new Zone { id = "harbour", name = "THE HARBOUR", sub = "Port of Ad-Nostra", c = HARBOUR, r = 60, safe = true });
            foreach (var L in Dragon.LAIRS) zones.Add(new Zone { id = L.id, name = L.id == "tuldran" ? "TULDRAN'S ROOST" : "TAIMAN'S DUNE", sub = "Dragon lair", c = L.c, r = Dragon.LAIR_R, pl = Dragon.PL });
            zones.Add(new Zone { id = "crater", name = "THE CRATER", sub = "Where the beacon-ship fell", c = CRATER, r = 82, pl = 3 });
            AntarcticZones();   // the ice continent across the sea (Antarctica.cs)

            Lighting();
            Ground();
            Plaza();
            RampartRing();
            CityBlocks();
            SaltLantern();
            Roads();
            Reservoir();
            Tenements();
            Crater();
            RailYards();
            Lairs();
            Market();
            Harbour();
            city = new City(root);
            foreach (var w in city.Wards) zones.Add(w);
            Savannah();
            Mountain();
            Antarctica();
            BuildBeacons();
            batch.Build();
            Grass();
        }

        // ---------------------------------------------------------------- queries
        public Zone ZoneAt(Vector3 p)
        {
            if (InLantern(p)) return zones[0];
            foreach (var z in zones) if (z.id != "city" && z.id != "lantern" && Flat(p - z.c) < z.r) return z;
            if (South(p)) return antZone;   // the open ice of Antarctica
            if (Flat(p) < RING_R + 2) return zones[1];
            if (city != null) { var w = city.WardAt(p); if (w != null) return w; }   // one of the city's wards
            return null; // the open savannah
        }

        public bool SafeAt(Vector3 p) { if (Flat(p) < RING_R + 2) return true; var z = ZoneAt(p); return z != null && z.safe; }

        public void KeepInside(ref Vector3 p)
        {
            if (South(p))
            {   // Antarctica: the ice, its shelf's edge, and the Landing's pier
                var a = p - ANT; a.y = 0;
                if (a.magnitude > ANT_BOUND) { a = a.normalized * ANT_BOUND; p.x = ANT.x + a.x; p.z = ANT.z + a.z; }
                if (p.z > ANT_SHORE)
                {   // out over the sea: on the pier, its rails and its end hold you (you aren't thrown back onto the ice)
                    bool on = Mathf.Abs(p.x) < 2.7f || (p.z > ANT_SHORE + 1 && Mathf.Abs(p.x) < 6);
                    if (on) { p.x = Mathf.Clamp(p.x, -2.7f, 2.7f); p.z = Mathf.Min(p.z, ANT_SHORE + ANT_PIER - 1); }
                    else p.z = ANT_SHORE;
                }
                return;
            }
            var d = p - PLAY_C; d.y = 0;
            if (d.magnitude > BOUND) { d = d.normalized * BOUND; p.x = PLAY_C.x + d.x; p.z = PLAY_C.z + d.z; }
            // the sea: only the Harbour pier runs out over it. Out on it, its sides and its end hold you where you are
            // (you aren't thrown back ashore); anywhere else, the water's edge does.
            if (p.z < SHORE)
            {
                bool pier = Mathf.Abs(p.x) < 2.7f || (p.z < SHORE - 1 && Mathf.Abs(p.x) < 6);
                if (pier) { p.x = Mathf.Clamp(p.x, -2.7f, 2.7f); p.z = Mathf.Max(p.z, SHORE - 91.5f); }
                else p.z = SHORE;
            }
        }

        static float Flat(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.z * v.z);

        // somewhere clear to stand within r of c
        public Vector3 FreeSpot(Vector3 c, float rMin, float rMax, float clearance = 1.2f)
        {
            for (int i = 0; i < 40; i++)
            {
                float a = Random.Range(0, Mathf.PI * 2), r = Random.Range(rMin, rMax);
                var p = c + new Vector3(Mathf.Sin(a) * r, 0, Mathf.Cos(a) * r);
                if (!Blockers.Blocked(p.x, p.z, clearance)) return p;
            }
            return c;
        }

        public void Update(Vector3 camPos, float t)
        {
            foreach (var (go, c) in grassChunks)
            {
                float d = Flat(camPos - c);
                bool on = d < Quality.grassDist + 30;   // a chunk's corner is 28 m from its centre; the shader fades the blades at grassDist
                if (go.activeSelf != on) go.SetActive(on);
            }
            // the Lantern's roof steps aside while you (or the camera) are inside
            if (lanternRoof) { bool show = !InLantern(camPos) && !(viewerInside); if (lanternRoof.activeSelf != show) lanternRoof.SetActive(show); }
            UpdateHarbour(t);
            UpdateAntarctica(camPos, t);
            day?.Update();
            city?.Update(camPos, day != null ? day.SunElevation : 10);
            foreach (var b in beacons) if (b.flame) b.flame.localScale = new Vector3(0.2f, 0.32f + Mathf.Sin(t * 7 + b.pos.x) * 0.05f, 0.2f);
        }

        // ---------------------------------------------------------------- light and sky
        void Lighting()
        {
            var sg = new GameObject("Sun");
            sg.transform.SetParent(root, false);
            sun = sg.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.8f, 0.58f);
            sun.intensity = 1.35f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.78f;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.3f;
            sg.transform.rotation = Quaternion.Euler(24, 105, 0); // low in the west
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.5f, 0.55f, 0.66f);
            RenderSettings.ambientEquatorColor = new Color(0.72f, 0.58f, 0.43f);
            RenderSettings.ambientGroundColor = new Color(0.34f, 0.27f, 0.2f);
            var sky = new Material(Mats.Sky);
            sky.SetVector("_SunDir", -sg.transform.forward);
            // the photographed sky: one sky in four lights, crossfaded by DayCycle (the drawn sky if they're missing)
            int photos = 0;
            foreach (var k in new[] { "Day", "Night", "Sunrise", "Sunset" })
            {
                var t = Resources.Load<Texture2D>("AdNostra/Textures/Sky" + k);
                if (!t) continue;
                t.wrapModeU = TextureWrapMode.Repeat; t.wrapModeV = TextureWrapMode.Clamp;
                sky.SetTexture("_Sky" + k, t); photos++;
            }
            sky.SetFloat("_Photo", photos == 4 ? 1 : 0);
            RenderSettings.skybox = sky;
            DynamicGI.UpdateEnvironment();
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.95f, 0.74f, 0.5f);
            RenderSettings.fogStartDistance = 110;
            RenderSettings.fogEndDistance = Quality.fogEnd;
            // (Shadow distance and cascades come from the quality tier, Quality.Apply. They used to be overwritten here
            // with High's values, so Low and Ultra never got their own shadow settings.)
            // the sun's direction and colour for the grass and water shaders
            Shader.SetGlobalVector("_AdSunDir", -sg.transform.forward);
            Shader.SetGlobalColor("_AdSunColor", sun.color * sun.intensity);
            BakeSkyReflection();
            day = new DayCycle(this) { paused = true };
        }

        // Metals and glossy surfaces reflect the golden-hour sky. A scene built at runtime has no baked reflection data,
        // so without this the default reflection is black in a player build and every metal looks like soot.
        RenderTexture skyRT;

        void BakeSkyReflection()
        {
            skyRT = new RenderTexture(64, 64, 16, RenderTextureFormat.ARGBHalf)
            {
                dimension = TextureDimension.Cube, useMipMap = true, autoGenerateMips = true,
                filterMode = FilterMode.Trilinear, name = "Ad-Nostra sky reflection"
            };
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = skyRT;
            RenderSettings.reflectionIntensity = 1;
            RefreshSkyReflection();
        }

        // re-render the sky into the reflection (DayCycle calls this as the light changes through the day)
        public void RefreshSkyReflection()
        {
            if (!skyRT) return;
            var go = new GameObject("sky reflection camera");
            var c = go.AddComponent<Camera>();
            c.enabled = false;
            c.cullingMask = 0;                     // the sky alone
            c.clearFlags = CameraClearFlags.Skybox;
            c.allowHDR = true; c.allowMSAA = false;
            c.nearClipPlane = 0.1f; c.farClipPlane = 10;
            go.transform.position = new Vector3(0, 2, 0);
            c.RenderToCubemap(skyRT);
            Object.Destroy(go);
        }

        // ---------------------------------------------------------------- the ground
        float HeightAt(float x, float z)
        {
            float r = Flat(new Vector3(x, 0, z) - PLAY_C);
            float k = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(BOUND + 8, BOUND + 300, r));   // flat to the rampart, hills beyond it
            float sea = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(SHORE + 4, SHORE - 30, z));   // the shore falls away under the sea
            return (1 - sea) * (k * (10 + 55 * Mathf.PerlinNoise(x * 0.004f + 30, z * 0.004f + 7)) + k * k * 40) - sea * 6;
        }

        Color GroundColour(float x, float z)
        {
            float n = Mathf.PerlinNoise(x * 0.02f + 5, z * 0.02f + 11), n2 = Mathf.PerlinNoise(x * 0.11f, z * 0.11f);
            var c = Color.Lerp(new Color(0.62f, 0.5f, 0.27f), new Color(0.8f, 0.66f, 0.38f), n) * (0.9f + 0.2f * n2);
            var p = new Vector3(x, 0, z);
            float wild = 1;   // how much of this spot is open savannah, which follows the seasons (Season)
            void Over(Color to, float t) { c = Color.Lerp(c, to, t); wild *= 1 - Mathf.Clamp01(t); }
            Over(new Color(0.66f, 0.56f, 0.42f), Mathf.InverseLerp(RING_R + 14, RING_R - 4, Flat(p)));
            Over(new Color(0.45f, 0.39f, 0.32f), Mathf.InverseLerp(64, 50, Flat(p - RESV)));
            Over(new Color(0.33f, 0.3f, 0.28f), Mathf.InverseLerp(72, 52, Flat(p - TENE)));
            Over(new Color(0.42f, 0.33f, 0.27f), Mathf.InverseLerp(70, 54, Flat(p - RAIL)));
            foreach (var L in Dragon.LAIRS)
            {
                var lc = L.id == "tuldran" ? Color.Lerp(new Color(0.18f, 0.13f, 0.12f), new Color(0.3f, 0.11f, 0.1f), n2) : Color.Lerp(new Color(0.79f, 0.65f, 0.42f), new Color(0.84f, 0.72f, 0.49f), n2);
                Over(lc, Mathf.InverseLerp(Dragon.LAIR_R + 8, Dragon.LAIR_R - 8, Flat(p - L.c)));
            }
            Over(new Color(0.86f, 0.78f, 0.6f), Mathf.InverseLerp(SHORE + 24, SHORE + 4, z));   // the beach
            float cr = Flat(p - CRATER);
            Over(Color.Lerp(new Color(0.3f, 0.21f, 0.18f), new Color(0.45f, 0.14f, 0.12f), Mathf.InverseLerp(40, 0, cr)), Mathf.InverseLerp(90, 66, cr));
            return Season.Mark(c, wild);
        }

        void Ground()
        {
            const int N = 180; const float SIZE = 2200, STEP = SIZE / N;
            var v = new Vector3[(N + 1) * (N + 1)]; var c = new Color[v.Length]; var t = new int[N * N * 6];
            for (int z = 0; z <= N; z++)
                for (int x = 0; x <= N; x++)
                {
                    float wx = PLAY_C.x - SIZE / 2 + x * STEP, wz = PLAY_C.z - SIZE / 2 + z * STEP;
                    v[z * (N + 1) + x] = new Vector3(wx, HeightAt(wx, wz), wz);
                    c[z * (N + 1) + x] = GroundColour(wx, wz);
                }
            int k = 0;
            for (int z = 0; z < N; z++)
                for (int x = 0; x < N; x++)
                {
                    int a = z * (N + 1) + x, b = a + N + 1;
                    t[k++] = a; t[k++] = b; t[k++] = a + 1; t[k++] = a + 1; t[k++] = b; t[k++] = b + 1;
                }
            var m = new Mesh { name = "ground", indexFormat = IndexFormat.UInt32, vertices = v, colors = c, triangles = t };
            m.RecalculateNormals(); m.RecalculateBounds();
            var go = new GameObject("Ground");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            // the open savannah wears a photo of the real thing (dry grass over red earth), tiled every 3.2 m...
            var mat = new Material(Mats.Solid(Color.white, 0, 0.08f, true)) { name = "Ground" };
            var tex = Resources.Load<Texture2D>("AdNostra/Textures/SavannahGround");
            if (tex)
            {
                tex.wrapMode = TextureWrapMode.Repeat;
                tex.anisoLevel = 6;   // crisp toward the horizon (Quality turns anisotropic filtering off on Low)
                mat.SetTexture("_GroundTex", tex);
                mat.SetFloat("_GroundTexScale", 3.2f);
            }
            // ...and in the rains, where the season has greened it, a photo of green grass (City's lawns use it too)
            var green = Resources.Load<Texture2D>("AdNostra/Textures/GreenGrass");
            if (tex && green)
            {
                green.wrapMode = TextureWrapMode.Repeat; green.anisoLevel = 6;
                mat.SetTexture("_GrassTex", green);
                mat.SetFloat("_GrassTexScale", 1.7f);
            }
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        // grass: vertex-coloured blades in 40 m chunks, shown within the tier's grass distance (the shader fades the edge).
        // Their colours are the dry season's; the shader greens them in the rains (AdNostraSeason.cginc).
        void Grass()
        {
            var mat = new Material(Mats.Grass);
            const float CH = 40;
            for (float cx = -280; cx < 280; cx += CH)
                for (float cz = -220; cz < 520; cz += CH)
                {
                    var v = new List<Vector3>(); var col = new List<Color>(); var n = new List<Vector3>();
                    int tufts = Mathf.RoundToInt(CH * CH * 0.35f * Quality.grassDensity);
                    for (int i = 0; i < tufts; i++)
                    {
                        float x = cx + Random.value * CH, z = cz + Random.value * CH;
                        var p = new Vector3(x, 0, z);
                        if (Flat(p) < RING_R + 6 || Flat(p - RESV) < 58 || Flat(p - CRATER) < 74 || Flat(p - TENE) < 64 || Flat(p - RAIL) < 62 || Flat(p - MARKET) < 22) continue;
                        if (Mathf.Abs(x) < 6 && z > 0 && z < 330) continue;            // the north road
                        if (Flat(p - TitleStage.AT) < 2.4f) continue;                   // under the title screen's pedestal
                        if (Homestead.InArea(p, 4) || Mathf.Abs(x) < 6 && z < 0) continue;   // the Homestead and the Harbour Road
                        if (Mathf.Abs(z - 5) < 6 && x < 0 && x > -125) continue;      // the west road
                        if (city != null && city.Paved(p)) continue;                    // the city's streets and blocks
                        float dens = Mathf.PerlinNoise(x * 0.03f, z * 0.03f);
                        if (Random.value > 0.35f + dens) continue;
                        var tint = Color.Lerp(new Color(0.86f, 0.7f, 0.38f), new Color(0.58f, 0.56f, 0.28f), Mathf.PerlinNoise(x * 0.05f + 9, z * 0.05f)) * Random.Range(0.85f, 1.1f);
                        for (int b = 0; b < 3; b++)
                        {
                            float a = Random.Range(0, Mathf.PI * 2), h = Random.Range(0.35f, 1.05f) * (0.6f + dens), w = 0.05f;
                            var off = new Vector3(Random.Range(-0.25f, 0.25f), 0, Random.Range(-0.25f, 0.25f));
                            var side = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * w;
                            var lean = new Vector3(Mathf.Sin(a), 0, -Mathf.Cos(a)) * h * Random.Range(0.1f, 0.35f);
                            v.Add(p + off - side); v.Add(p + off + side); v.Add(p + off + lean + Vector3.up * h);
                            var bc = tint * 0.55f; bc.a = 0; var tip = tint; tip.a = 1;
                            col.Add(bc); col.Add(bc); col.Add(tip);
                            n.Add(Vector3.up); n.Add(Vector3.up); n.Add(Vector3.up);
                        }
                    }
                    if (v.Count == 0) continue;
                    var tr = new int[v.Count]; for (int i = 0; i < tr.Length; i++) tr[i] = i;
                    var m = new Mesh { name = "grass", indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                    m.SetVertices(v); m.SetColors(col); m.SetNormals(n); m.triangles = tr; m.RecalculateBounds();
                    var bb = m.bounds; bb.Expand(new Vector3(1, 1.2f, 1)); m.bounds = bb;   // room for the wind's sway and the rains' height
                    var go = new GameObject("grass");
                    go.transform.SetParent(root, false);
                    go.AddComponent<MeshFilter>().sharedMesh = m;
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterial = mat;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    grassChunks.Add((go, new Vector3(cx + CH / 2, 0, cz + CH / 2)));
                }
        }

        // ---------------------------------------------------------------- building blocks
        void Box(Vector3 c, Vector3 size, Color col, float yawDeg = 0, bool block = true, Material m = null)
        {
            batch.Add(MeshKit.Box(), c, Quaternion.Euler(0, yawDeg, 0), size, m ?? painted, col);
            if (block) Blockers.Box(c, size.x, size.z, yawDeg * Mathf.Deg2Rad, c.y + size.y / 2);
        }

        void Cyl(Vector3 c, float rTop, float rBot, float h, Color col, int seg = 16, bool block = true, Material m = null)
        {
            batch.Add(MeshKit.Cylinder(rTop, rBot, h, seg), c, Quaternion.identity, Vector3.one, m ?? painted, col);
            if (block) Blockers.Circle(c, Mathf.Max(rTop, rBot), c.y + h / 2);
        }

        // ---------------------------------------------------------------- Concordia Plaza
        void Plaza()
        {
            // paving: pale sandstone rings
            Cyl(new Vector3(0, 0.03f, 0), 42, 42, 0.06f, PALE, 64, false);
            Cyl(new Vector3(0, 0.05f, 0), 30, 30, 0.06f, new Color(0.78f, 0.66f, 0.5f), 64, false);
            Cyl(new Vector3(0, 0.07f, 0), 22, 22, 0.06f, PALE, 64, false);
            // the Governor's dais: three steps, with Croxian Mascar on top
            Cyl(daisPos + new Vector3(0, 0.2f, 0), 5.2f, 5.4f, 0.4f, SAND_D, 32, false);
            Cyl(daisPos + new Vector3(0, 0.6f, 0), 4.1f, 4.3f, 0.4f, SAND, 32, false);
            Cyl(daisPos + new Vector3(0, 1.0f, 0), 3.0f, 3.2f, 0.4f, PALE, 32, false);
            Blockers.Circle(daisPos, 3.6f, DAIS_H);
            for (int i = 0; i < 4; i++) // braziers at the corners of the dais
            {
                float a = (i + 0.5f) * Mathf.PI / 2;
                var p = daisPos + new Vector3(Mathf.Sin(a) * 6.5f, 0, Mathf.Cos(a) * 6.5f);
                Cyl(p + new Vector3(0, 0.6f, 0), 0.18f, 0.28f, 1.2f, new Color(0.25f, 0.26f, 0.28f), 10, true, metal);
                batch.Add(MeshKit.Cylinder(0.55f, 0.35f, 0.35f, 12), p + new Vector3(0, 1.35f, 0), Quaternion.identity, Vector3.one, metal, new Color(0.25f, 0.26f, 0.28f));
                batch.Add(MeshKit.Octahedron(), p + new Vector3(0, 1.75f, 0), Quaternion.identity, new Vector3(0.35f, 0.5f, 0.35f), glowWarm, null, false);
            }
            // the statue of the Governor, 15 m tall, behind the dais
            var statuePos = new Vector3(0, 0, 22);
            Box(statuePos + new Vector3(0, 1.6f, 0), new Vector3(7, 3.2f, 7), SAND_D);
            Box(statuePos + new Vector3(0, 3.5f, 0), new Vector3(5.6f, 0.6f, 5.6f), PALE);
            var stone = Mats.Solid(new Color(0.55f, 0.57f, 0.6f), 0.15f, 0.25f);
            var statue = Models.Mascar(15, stone);
            statue.name = "Statue of Croxian Mascar";
            statue.transform.SetParent(root, false);
            statue.transform.position = statuePos + new Vector3(0, 3.8f, 0);
            statue.transform.rotation = Quaternion.Euler(0, 180, 0);
            // the Governor himself
            governor = Models.Mascar(2.25f);
            governor.transform.SetParent(root, false);
            governor.transform.position = daisPos + new Vector3(0, DAIS_H, 0);
            governor.transform.rotation = Quaternion.Euler(0, 180, 0);
            // lamps around the plaza
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2;
                if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 180)) < 12) continue; // keep the south approach clear
                var p = new Vector3(Mathf.Sin(a) * 36, 0, Mathf.Cos(a) * 36);
                Cyl(p + new Vector3(0, 2, 0), 0.08f, 0.12f, 4, new Color(0.2f, 0.21f, 0.23f), 8, true, metal);
                batch.Add(MeshKit.Sphere(10, 6), p + new Vector3(0, 4.15f, 0), Quaternion.identity, Vector3.one * 0.32f, glowWarm, null, false);
            }
            // benches and planters
            for (int i = 0; i < 8; i++)
            {
                float a = (i + 0.5f) / 8 * Mathf.PI * 2;
                if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 180)) < 20) continue;
                var p = new Vector3(Mathf.Sin(a) * 27, 0, Mathf.Cos(a) * 27);
                Cyl(p + new Vector3(0, 0.45f, 0), 1.3f, 1.4f, 0.9f, SAND_D, 16);
                Palm(p + new Vector3(0, 0.9f, 0), Random.Range(5f, 7f));
            }
        }

        void Palm(Vector3 at, float h)
        {
            Color bark = new Color(0.45f, 0.36f, 0.26f), frond = new Color(0.33f, 0.42f, 0.2f);
            float lean = Random.Range(-8f, 8f), yaw = Random.Range(0, 360f);
            var rot = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(lean, 0, 0);
            batch.Add(MeshKit.Cylinder(0.16f, 0.24f, h, 8), at + rot * new Vector3(0, h / 2, 0), rot, Vector3.one, painted, bark);
            var top = at + rot * new Vector3(0, h, 0);
            for (int i = 0; i < 8; i++)
            {
                var fr = Quaternion.Euler(0, i * 45 + yaw, 0) * Quaternion.Euler(28, 0, 0);
                batch.Add(MeshKit.Box(), top + fr * new Vector3(0, 0, 1.4f), fr, new Vector3(0.6f, 0.05f, 2.8f), painted, frond);
            }
        }

        // ---------------------------------------------------------------- the Rampart Ring
        bool GateAt(float aDeg, float half = 7) { foreach (float g in new[] { 0f, 90, 180, 270 }) if (Mathf.Abs(Mathf.DeltaAngle(aDeg, g)) < half) return true; return false; }

        void RampartRing()
        {
            const int SEG = 56;
            float len = 2 * Mathf.PI * RING_R / SEG + 0.3f;
            for (int i = 0; i < SEG; i++)
            {
                float a = (i + 0.5f) / SEG * 360;
                if (GateAt(a)) continue;
                float ar = a * Mathf.Deg2Rad;
                var p = new Vector3(Mathf.Sin(ar) * RING_R, 0, Mathf.Cos(ar) * RING_R);
                Box(p + new Vector3(0, 2.6f, 0), new Vector3(len, 5.2f, 2.6f), SAND, a);
                Box(p + new Vector3(0, 5.5f, 0), new Vector3(len, 0.6f, 3.0f), PALE, a, false);
                if (i % 2 == 0) Box(p + new Vector3(0, 6.2f, 0) + Quaternion.Euler(0, a, 0) * new Vector3(0, 0, 1.1f), new Vector3(1.4f, 0.8f, 0.7f), SAND, a, false);
            }
            // towers at the gates and between
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * 360, ar = a * Mathf.Deg2Rad;
                bool gate = GateAt(a, 1);
                float ga = gate ? 8.2f : 0;
                foreach (float s in gate ? new[] { -1f, 1f } : new[] { 0f })
                {
                    float aa = (a + s * ga) * Mathf.Deg2Rad;
                    var p = new Vector3(Mathf.Sin(aa) * RING_R, 0, Mathf.Cos(aa) * RING_R);
                    float h = gate ? 11 : 8.5f;
                    Cyl(p + new Vector3(0, h / 2, 0), 2.6f, 3.0f, h, SAND_D, 16);
                    Cyl(p + new Vector3(0, h + 0.3f, 0), 3.1f, 3.1f, 0.6f, PALE, 16, false);
                    batch.Add(MeshKit.Cone(2.4f, 3.2f, 16), p + new Vector3(0, h + 2.2f, 0), Quaternion.identity, Vector3.one, painted, new Color(0.55f, 0.32f, 0.2f));
                    // slit windows, lit
                    for (int w = 0; w < 4; w++)
                    {
                        var wr = Quaternion.Euler(0, w * 90 + a, 0);
                        batch.Add(MeshKit.Box(), p + new Vector3(0, h * 0.62f, 0) + wr * new Vector3(0, 0, 2.75f), wr, new Vector3(0.35f, 1.1f, 0.2f), glowWarm, null, false);
                    }
                }
                if (gate) // the lintel over the gate
                {
                    var p = new Vector3(Mathf.Sin(ar) * RING_R, 0, Mathf.Cos(ar) * RING_R);
                    batch.Add(MeshKit.Box(), p + new Vector3(0, 9.5f, 0), Quaternion.Euler(0, a, 0), new Vector3(16, 2, 3.2f), painted, SAND);
                    batch.Add(MeshKit.Box(), p + new Vector3(0, 8.3f, 0) + Quaternion.Euler(0, a, 0) * new Vector3(0, 0, -1.65f), Quaternion.Euler(0, a, 0), new Vector3(9, 0.25f, 0.15f), glowCyan, null, false);
                }
            }
        }

        // sandstone buildings between the plaza and the wall
        void CityBlocks()
        {
            for (int ring = 0; ring < 2; ring++)
            {
                float R = ring == 0 ? 49 : 56.5f;
                int n = ring == 0 ? 22 : 28;
                for (int i = 0; i < n; i++)
                {
                    float a = (i + (ring * 0.5f)) / n * 360;
                    if (GateAt(a, 11) || (a > 20 && a < 60)) continue; // the gates, and the Salt Lantern's lot
                    float ar = a * Mathf.Deg2Rad;
                    var p = new Vector3(Mathf.Sin(ar) * R, 0, Mathf.Cos(ar) * R);
                    float w = Random.Range(7f, 10f), d = Random.Range(5f, 7f), h = ring == 0 ? Random.Range(5f, 9f) : Random.Range(8f, 16f);
                    var col = Color.Lerp(SAND, PALE, Random.value) * Random.Range(0.92f, 1.05f);
                    Box(p + new Vector3(0, h / 2, 0), new Vector3(w, h, d), col, a);
                    Box(p + new Vector3(0, h + 0.35f, 0), new Vector3(w + 0.4f, 0.7f, d + 0.4f), PALE, a, false);
                    var rot = Quaternion.Euler(0, a, 0);
                    if (Random.value < 0.35f) batch.Add(MeshKit.Sphere(16, 8), p + new Vector3(0, h + 0.6f, 0), rot, new Vector3(w * 0.45f, w * 0.3f, w * 0.45f), painted, Random.value < 0.5f ? new Color(0.25f, 0.5f, 0.55f) : PALE);
                    // windows on the plaza side, a few lit
                    int floors = Mathf.Max(1, Mathf.FloorToInt(h / 3.2f));
                    for (int f = 0; f < floors; f++)
                        for (int k = -1; k <= 1; k++)
                        {
                            var wp = p + new Vector3(0, 1.8f + f * 3.2f, 0) + rot * new Vector3(k * w * 0.28f, 0, -d / 2 - 0.05f);
                            bool lit = Random.value < 0.45f;
                            batch.Add(MeshKit.Box(), wp, rot, new Vector3(0.9f, 1.3f, 0.12f), lit ? glowWarm : painted, lit ? (Color?)null : new Color(0.18f, 0.15f, 0.13f), false);
                        }
                    // awnings at street level
                    if (ring == 0 && Random.value < 0.6f)
                    {
                        var awn = new[] { new Color(0.7f, 0.25f, 0.2f), new Color(0.2f, 0.45f, 0.5f), new Color(0.85f, 0.65f, 0.25f) }[Random.Range(0, 3)];
                        batch.Add(MeshKit.Box(), p + new Vector3(0, 3, 0) + rot * new Vector3(0, 0, -d / 2 - 1), rot * Quaternion.Euler(-15, 0, 0), new Vector3(w * 0.8f, 0.08f, 2.2f), painted, awn);
                    }
                }
            }
        }

        // The roads the street grid doesn't make: through the old wall's gates to the boulevard round it, the north road
        // through the Lantern Market, and the tracks across the plains to the dragons' lairs.
        void Roads()
        {
            var road = new Color(0.74f, 0.64f, 0.48f);
            batch.Add(MeshKit.Box(), new Vector3(0, 0.025f, 54), Quaternion.identity, new Vector3(9, 0.05f, 24), painted, road, false);   // through the north gate
            batch.Add(MeshKit.Box(), new Vector3(0, 0.025f, 96.5f), Quaternion.identity, new Vector3(9, 0.05f, 41), painted, road, false); // the market's road, on to the Reservoir
            batch.Add(MeshKit.Box(), new Vector3(0, 0.025f, -54), Quaternion.identity, new Vector3(9, 0.05f, 24), painted, road, false);  // the south gate
            batch.Add(MeshKit.Box(), new Vector3(-54, 0.025f, 0), Quaternion.identity, new Vector3(24, 0.05f, 9), painted, road, false);  // the west gate
            batch.Add(MeshKit.Box(), new Vector3(54, 0.025f, 0), Quaternion.identity, new Vector3(24, 0.05f, 9), painted, road, false);   // the east gate
            foreach (var L in Dragon.LAIRS)   // the long tracks out to the lairs, across the plains
            {
                float x0 = Mathf.Sign(L.c.x) * 80, x1 = L.c.x - Mathf.Sign(L.c.x) * (Dragon.LAIR_R - 4);
                batch.Add(MeshKit.Box(), new Vector3((x0 + x1) / 2, 0.02f, 150), Quaternion.identity, new Vector3(Mathf.Abs(x1 - x0), 0.04f, 6), painted, road * 0.85f, false);
            }
        }

        // ---------------------------------------------------------------- districts
        void Reservoir()
        {
            // the drained basin: a broken ring wall, open to the south
            const int SEG = 36; const float R = 56;
            for (int i = 0; i < SEG; i++)
            {
                float a = (i + 0.5f) / SEG * 360;
                if (Mathf.Abs(Mathf.DeltaAngle(a, 180)) < 14 || Mathf.Abs(Mathf.DeltaAngle(a, 0)) < 9) continue; // broken through, south and north
                if (Random.value < 0.18f) continue;
                float ar = a * Mathf.Deg2Rad, h = Random.Range(1.5f, 4.2f);
                var p = RESV + new Vector3(Mathf.Sin(ar) * R, 0, Mathf.Cos(ar) * R);
                Box(p + new Vector3(0, h / 2, 0), new Vector3(2 * Mathf.PI * R / SEG + 0.2f, h, 2.2f), new Color(0.6f, 0.55f, 0.48f), a);
            }
            // silt-caked machinery and pipes
            for (int i = 0; i < 10; i++)
            {
                var p = FreeSpot(RESV, 8, 44, 4);
                if (Random.value < 0.5f) Box(p + new Vector3(0, 0.9f, 0), new Vector3(Random.Range(2f, 4f), 1.8f, Random.Range(2f, 3f)), new Color(0.38f, 0.33f, 0.29f), Random.Range(0, 360f), true, metal);
                else
                {
                    float yaw = Random.Range(0, 180f);
                    batch.Add(MeshKit.Cylinder(0.9f, 0.9f, 9, 12), p + new Vector3(0, 0.8f, 0), Quaternion.Euler(0, yaw, 90), Vector3.one, metal, new Color(0.42f, 0.36f, 0.3f));
                    Blockers.Box(p, 9, 1.8f, yaw * Mathf.Deg2Rad, 1.7f);
                }
            }
            Rocks(RESV, 10, 50, 12, new Color(0.5f, 0.45f, 0.4f));
        }

        void Tenements()
        {
            var burnt = new Color(0.3f, 0.27f, 0.25f);
            for (int gx = -2; gx <= 2; gx++)
                for (int gz = -2; gz <= 2; gz++)
                {
                    if (gx == 0 && gz == 0) continue; // a square in the middle
                    if (Random.value < 0.15f) continue;
                    var c = TENE + new Vector3(gx * 24, 0, gz * 24) + new Vector3(Random.Range(-2f, 2f), 0, Random.Range(-2f, 2f));
                    float w = Random.Range(11f, 15f), d = Random.Range(9f, 13f), h = Random.Range(6f, 15f);
                    // four walls with gaps, roofless: you can walk through them
                    Box(c + new Vector3(0, h / 2, d / 2), new Vector3(w, h, 0.6f), burnt);
                    Box(c + new Vector3(-w / 4 - 1.2f, h * 0.35f, -d / 2), new Vector3(w / 2 - 2.4f, h * 0.7f, 0.6f), burnt * 1.1f);
                    Box(c + new Vector3(w / 2, h * 0.45f, 0), new Vector3(0.6f, h * 0.9f, d), burnt * 0.9f);
                    if (Random.value < 0.6f) Box(c + new Vector3(-w / 2, h * 0.3f, d / 4), new Vector3(0.6f, h * 0.6f, d / 2), burnt);
                    for (int f = 1; f < h / 3; f++) batch.Add(MeshKit.Box(), c + new Vector3(0, f * 3, d / 2 + 0.31f), Quaternion.identity, new Vector3(w * 0.8f, 0.9f, 0.05f), painted, new Color(0.08f, 0.07f, 0.07f), false);
                    if (Random.value < 0.4f) batch.Add(MeshKit.Octahedron(), c + new Vector3(Random.Range(-3f, 3f), 0.5f, Random.Range(-3f, 3f)), Quaternion.identity, new Vector3(0.5f, 0.8f, 0.5f), Mats.Glow(0xff7a3a, 2.2f), null, false); // embers
                }
            Rocks(TENE, 20, 64, 14, new Color(0.35f, 0.32f, 0.3f));
        }

        void Crater()
        {
            // a ring of thrown-up rock round the impact, and the wreck of the beacon-ship at its heart
            for (int i = 0; i < 46; i++)
            {
                float a = i / 46f * Mathf.PI * 2 + Random.Range(-0.05f, 0.05f);
                if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 180)) < 10) continue; // the way in, from the road
                float r = Random.Range(72f, 80f), s = Random.Range(3f, 7f);
                var p = CRATER + new Vector3(Mathf.Sin(a) * r, 0, Mathf.Cos(a) * r);
                batch.Add(MeshKit.Icosahedron(), p + new Vector3(0, s * 0.3f, 0), Random.rotation, new Vector3(s, s * 0.8f, s * 1.2f), painted, new Color(0.32f, 0.24f, 0.2f));
                Blockers.Circle(p, s * 0.85f, s);
            }
            var hull = new Color(0.14f, 0.1f, 0.11f);
            for (int i = 0; i < 7; i++)
            {
                float a = i / 7f * Mathf.PI * 2;
                var p = CRATER + new Vector3(Mathf.Sin(a) * 24, 0, Mathf.Cos(a) * 24);
                float h = Random.Range(5f, 11f);
                var rot = Quaternion.Euler(Random.Range(-25f, 25f), a * Mathf.Rad2Deg, Random.Range(-25f, 25f));
                batch.Add(MeshKit.Octahedron(), p + new Vector3(0, h * 0.4f, 0), rot, new Vector3(1.6f, h, 0.9f), metal, hull);
                Blockers.Circle(p, 1.6f, h);
            }
            Rocks(CRATER, 10, 66, 16, new Color(0.3f, 0.22f, 0.19f));
            // the beacon shards: crimson crystals with a beam of light, recovered for the third quest
            var sm = Mats.Glow(0xff2b4a, 3);
            for (int i = 0; i < 10; i++)
            {
                float a = i / 10f * Mathf.PI * 2 + Random.Range(-0.2f, 0.2f), r = Random.Range(30f, 58f);
                var p = CRATER + new Vector3(Mathf.Sin(a) * r, 0, Mathf.Cos(a) * r);
                var g = new GameObject("Beacon shard");
                g.transform.SetParent(root, false);
                g.transform.position = p;
                MeshKit.Part(g.transform, MeshKit.Octahedron(), sm, new Vector3(0, 0.9f, 0), new Vector3(0.3f, 0.6f, 0.3f)).AddComponent<Spin>().speed = new Vector3(0, 60, 0);
                MeshKit.Part(g.transform, MeshKit.Cylinder(0.08f, 0.08f, 14, 6, false), Mats.AddNew(Mats.Hex(0xff2b4a) * 0.35f), new Vector3(0, 7, 0), Vector3.one, null, false);
                shards.Add(new Shard { pos = p, go = g });
            }
        }

        void Rocks(Vector3 c, float rMin, float rMax, int n, Color col)
        {
            for (int i = 0; i < n; i++)
            {
                var p = FreeSpot(c, rMin, rMax, 2.5f);
                float s = Random.Range(0.8f, 2.4f);
                batch.Add(MeshKit.Icosahedron(), p + new Vector3(0, s * 0.25f, 0), Random.rotation, new Vector3(s * 1.3f, s * 0.7f, s), painted, col * Random.Range(0.85f, 1.1f));
                Blockers.Circle(p, s * 0.9f, s * 0.9f);
            }
        }

        // ---------------------------------------------------------------- the Sunken Rail Yards
        // The old freight terminus, east of the city, rusting into the grass: tracks, wagons, a signal gantry.
        void RailYards()
        {
            Color rust = new Color(0.45f, 0.24f, 0.14f), steel = new Color(0.32f, 0.3f, 0.29f), sleeper = new Color(0.27f, 0.2f, 0.15f);
            for (int k = -3; k <= 3; k++)
            {
                float z = RAIL.z + k * 12;
                for (float x = RAIL.x - 58; x < RAIL.x + 58; x += 1.6f) batch.Add(MeshKit.Box(), new Vector3(x, 0.06f, z), Quaternion.identity, new Vector3(0.3f, 0.12f, 3.0f), painted, sleeper, false);
                foreach (float o in new[] { -0.75f, 0.75f }) batch.Add(MeshKit.Box(), new Vector3(RAIL.x, 0.16f, z + o), Quaternion.identity, new Vector3(116, 0.12f, 0.12f), metal, steel, false);
                // wagons, some derailed and tipped
                int wagons = Random.Range(1, 4);
                for (int w = 0; w < wagons; w++)
                {
                    float x = RAIL.x + Random.Range(-46f, 46f);
                    if (Blockers.Blocked(x, z, 4)) continue;
                    bool tipped = Random.value < 0.3f;
                    var c = Random.value < 0.5f ? rust : Color.Lerp(rust, new Color(0.2f, 0.3f, 0.35f), 0.6f);
                    var rot = Quaternion.Euler(0, Random.Range(-4f, 4f) + (tipped ? Random.Range(10f, 30f) : 0), tipped ? 80 : 0);
                    var at = new Vector3(x, tipped ? 1.4f : 1.9f, z);
                    batch.Add(MeshKit.Box(), at, rot, new Vector3(11, 2.8f, 2.9f), metal, c);
                    batch.Add(MeshKit.Box(), at + rot * new Vector3(0, 1.45f, 0), rot, new Vector3(11.2f, 0.12f, 3.0f), metal, c * 0.8f, false);
                    Blockers.Box(at, 11, tipped ? 3.6f : 2.9f, rot.eulerAngles.y * Mathf.Deg2Rad, 3.4f);
                }
            }
            // the signal gantry and the old goods shed
            foreach (float x in new[] { RAIL.x - 30, RAIL.x + 30 })
            {
                foreach (float z in new[] { RAIL.z - 42, RAIL.z + 42 }) Cyl(new Vector3(x, 4.5f, z), 0.3f, 0.35f, 9, steel, 8, true, metal);
                batch.Add(MeshKit.Box(), new Vector3(x, 9, RAIL.z), Quaternion.identity, new Vector3(0.6f, 0.6f, 85), metal, steel);
                for (int i = -3; i <= 3; i++) batch.Add(MeshKit.Sphere(8, 5), new Vector3(x - 0.4f, 8.4f, RAIL.z + i * 12), Quaternion.identity, Vector3.one * 0.3f, i % 2 == 0 ? Mats.Glow(0xff3a2a, 2) : Mats.Glow(0xffb030, 1.5f), null, false);
            }
            Box(new Vector3(RAIL.x + 4, 3.5f, RAIL.z + 52), new Vector3(36, 7, 10), new Color(0.38f, 0.3f, 0.26f));
            batch.Add(MeshKit.Box(), new Vector3(RAIL.x + 4, 7.2f, RAIL.z + 52), Quaternion.Euler(0, 0, 4), new Vector3(37, 0.3f, 11), metal, rust);
            Rocks(RAIL, 10, 60, 10, new Color(0.46f, 0.4f, 0.35f));
        }

        // ---------------------------------------------------------------- the dragons' lairs
        void Lairs()
        {
            foreach (var L in Dragon.LAIRS)
            {
                var fwd = new Vector3(Mathf.Sin(L.yaw), 0, Mathf.Cos(L.yaw));
                bool ClearOf(Vector3 p, float m)
                {   // keep scenery off the dragon and out of the ground in front of it, where it breathes
                    var r = p - L.c; r.y = 0; float along = Vector3.Dot(r, fwd), side = Mathf.Abs(r.x * fwd.z - r.z * fwd.x);
                    return r.magnitude > L.length * 0.75f + m && !(along > 0 && along < 70 && side < 16 + m);
                }
                Vector3? Spot(float r0, float r1, float m)
                {
                    for (int i = 0; i < 40; i++) { float a = Random.Range(0, Mathf.PI * 2), r = Random.Range(r0, r1); var p = L.c + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r); if (ClearOf(p, m)) return p; }
                    return null;
                }
                bool T = L.id == "taiman";
                var rockC = T ? new Color(0.69f, 0.54f, 0.35f) : new Color(0.16f, 0.13f, 0.12f);
                for (int i = 0; i < 34; i++)
                {   // boulders, bigger toward the lair's edge
                    var p = Spot(24, Dragon.LAIR_R - 4, 4); if (!p.HasValue) continue;
                    float s = Random.Range(1.2f, 4.5f) * (Flat(p.Value - L.c) > 70 ? 1.4f : 1);
                    batch.Add(MeshKit.Icosahedron(), p.Value + new Vector3(0, s * 0.35f, 0), Random.rotation, new Vector3(s, s * Random.Range(0.5f, 1.1f), s * Random.Range(0.8f, 1.3f)), painted, rockC);
                    if (s > 2) Blockers.Circle(p.Value, s * 0.8f, s);
                }
                // the Catharsis growths that mark the dragon as sworn to the Remnants: a broken ring of crimson spires
                var crim = Mats.Glow(0xff2b4a, 1.3f); var crimDark = Mats.Solid(new Color(0.23f, 0.02f, 0.06f), 0.3f, 0.5f);
                float ringR = L.length * 0.75f + 12;
                for (int i = 0; i < 14; i++)
                {
                    float a = i / 14f * Mathf.PI * 2 + Random.Range(-0.1f, 0.1f); var p = L.c + new Vector3(Mathf.Cos(a) * ringR, 0, Mathf.Sin(a) * ringR);
                    if (!ClearOf(p, 0) || i % 5 == 3) continue;
                    float h = Random.Range(3.5f, 7f);
                    batch.Add(MeshKit.Octahedron(), p + new Vector3(0, h * 0.7f, 0), Quaternion.Euler(Random.Range(-14f, 14f), Random.Range(0, 180f), Random.Range(-14f, 14f)), new Vector3(0.9f, h, 0.9f), i % 4 == 0 ? crim : crimDark, null, true);
                    Blockers.Circle(p, 1, h);
                }
                for (int i = 0; i < 26; i++)
                {
                    var p = Spot(20, Dragon.LAIR_R - 6, 1); if (!p.HasValue) continue;
                    float s = Random.Range(0.3f, 0.9f);
                    batch.Add(MeshKit.Octahedron(), p.Value + new Vector3(0, s * 1.2f, 0), Quaternion.Euler(0, 0, Random.Range(-28f, 28f)), new Vector3(s, s * Random.Range(2f, 3.5f), s), Random.value < 0.25f ? crim : crimDark, null, false);
                }
                if (!T)
                {   // burnt acacia stumps and the bones of what came too close
                    for (int i = 0; i < 12; i++)
                    {
                        var p = Spot(30, Dragon.LAIR_R - 8, 2); if (!p.HasValue) continue;
                        float h = Random.Range(2f, 6f);
                        batch.Add(MeshKit.Cylinder(0.25f, 0.3f, h, 7), p.Value + new Vector3(0, h / 2, 0), Quaternion.Euler(0, 0, Random.Range(-17f, 17f)), Vector3.one, painted, new Color(0.08f, 0.06f, 0.05f));
                        Blockers.Circle(p.Value, 0.5f, h);
                    }
                    var bone = new Color(0.85f, 0.8f, 0.7f);
                    for (int i = 0; i < 6; i++)
                    {
                        var p = Spot(26, 80, 4); if (!p.HasValue) continue; float yaw = Random.Range(0, 180f);
                        for (int k = 0; k < 7; k++)
                        {   // a rib cage, half in the ash
                            float rr = 2.2f - Mathf.Abs(k - 3) * 0.22f;
                            var c = p.Value + Quaternion.Euler(0, yaw, 0) * new Vector3((k - 3) * 0.7f, 0, 0);
                            batch.Add(MeshKit.Torus(rr, 0.12f, 5, 14), c, Quaternion.Euler(0, yaw + 90, 0), Vector3.one, painted, bone, false);
                        }
                    }
                }
                else
                {   // dunes heaped against the lair's edge, and the broken columns of whatever stood here before the sand
                    for (int i = 0; i < 16; i++)
                    {
                        float a = Random.Range(0, Mathf.PI * 2), r = Random.Range(Dragon.LAIR_R - 30, Dragon.LAIR_R - 8); var p = L.c + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                        if (!ClearOf(p, 10)) continue;
                        float s = Random.Range(8f, 16f);
                        batch.Add(MeshKit.Sphere(14, 7), p, Quaternion.Euler(0, a * Mathf.Rad2Deg, 0), new Vector3(s, s * Random.Range(0.22f, 0.35f), s * Random.Range(0.5f, 0.8f)), painted, new Color(0.81f, 0.68f, 0.45f), false);
                        Blockers.Circle(p, s * 0.6f, s * 0.25f);
                    }
                    var col = new Color(0.85f, 0.76f, 0.6f);
                    for (int i = 0; i < 14; i++)
                    {
                        var p = Spot(28, Dragon.LAIR_R - 14, 3); if (!p.HasValue) continue;
                        bool toppled = Random.value < 0.4f; float h = toppled ? Random.Range(6f, 10f) : Random.Range(3f, 12f);
                        if (toppled) { batch.Add(MeshKit.Cylinder(0.65f, 0.65f, h, 10), p.Value + new Vector3(0, 0.65f, 0), Quaternion.Euler(0, Random.Range(0, 180f), 90), Vector3.one, painted, col); Blockers.Circle(p.Value, 1.5f, 1.3f); }
                        else { Cyl(p.Value + new Vector3(0, h / 2, 0), 0.65f, 0.7f, h, col, 10); batch.Add(MeshKit.Box(), p.Value + new Vector3(0, h + 0.4f, 0), Quaternion.identity, new Vector3(1.7f, 0.8f, 1.7f), painted, col); }
                    }
                }
                // a Concord warning pylon at the door, on the city side
                var sp = L.c + new Vector3(-Mathf.Sign(L.c.x) * (Dragon.LAIR_R - 10), 0, -14);
                Box(sp + new Vector3(0, 3, 0), new Vector3(0.5f, 6, 0.5f), new Color(0.16f, 0.19f, 0.23f), 0, true, metal);
                batch.Add(MeshKit.Box(), sp + new Vector3(0, 6.4f, 0), Quaternion.Euler(0, 90, 0), new Vector3(5, 2.5f, 0.1f), painted, new Color(0.04f, 0.07f, 0.09f), false);
                var face = Quaternion.Euler(0, L.c.x < 0 ? -90 : 90, 0);   // read from the city side
                Text3D("DRAGON LAIR\n" + L.name.ToUpperInvariant() + "\nPOWER LEVEL 8", sp + new Vector3(Mathf.Sign(-L.c.x) * 0.07f, 6.4f, 0), face, 0.05f, new Color(1, 0.35f, 0.4f));
                // the dragon's body: a wall, so nobody walks through it (the wings and tail stay open)
                Blockers.Box(L.c, L.length * 0.3f * 2, L.length * 0.62f * 2, L.yaw, 14);
            }
        }

        // ---------------------------------------------------------------- the Lantern Market
        // Stalls along the Harbour Road's northern end, beyond the north gate: spices, cloth, salvage and lanterns.
        void Market()
        {
            var awnings = new[] { new Color(0.7f, 0.25f, 0.2f), new Color(0.2f, 0.45f, 0.5f), new Color(0.85f, 0.65f, 0.25f), new Color(0.45f, 0.3f, 0.55f), new Color(0.35f, 0.55f, 0.3f) };
            var wood = new Color(0.38f, 0.26f, 0.16f);
            for (int i = 0; i < 12; i++)
            {
                float side = i % 2 == 0 ? -1 : 1, z = MARKET.z - 15 + (i / 2) * 6;
                var c = new Vector3(side * 10, 0, z);
                var face = Quaternion.Euler(0, side < 0 ? 90 : -90, 0);   // toward the road
                Box(c + new Vector3(0, 0.5f, 0), new Vector3(1.6f, 1, 3.6f), wood, 0);
                foreach (float dz in new[] { -1.7f, 1.7f }) foreach (float dx in new[] { -0.8f, 0.8f }) batch.Add(MeshKit.Cylinder(0.05f, 0.05f, 2.6f, 5), c + new Vector3(dx, 1.3f, dz), Quaternion.identity, Vector3.one, painted, wood);
                batch.Add(MeshKit.Box(), c + new Vector3(-side * 0.4f, 2.7f, 0), face * Quaternion.Euler(-12, 0, 0), new Vector3(4.2f, 0.06f, 2.6f), painted, awnings[i % awnings.Length], false);
                for (int k = 0; k < 4; k++)   // wares
                {
                    var wc = Color.HSVToRGB(Random.value, Random.Range(0.4f, 0.8f), Random.Range(0.5f, 0.9f));
                    batch.Add(k % 2 == 0 ? MeshKit.Box() : MeshKit.Sphere(8, 5), c + new Vector3(Random.Range(-0.4f, 0.4f), 1.1f, -1.2f + k * 0.8f), Quaternion.Euler(0, Random.Range(0, 90f), 0), Vector3.one * Random.Range(0.25f, 0.4f), painted, wc, false);
                }
                batch.Add(MeshKit.Octahedron(), c + new Vector3(-side * 1.2f, 2.3f, 0), Quaternion.identity, new Vector3(0.15f, 0.25f, 0.15f), glowWarm, null, false);   // a lantern
            }
            for (int i = 0; i < 10; i++) { float z = MARKET.z - 16 + i * 3.6f; foreach (float x in new[] { -4.6f, 4.6f }) batch.Add(MeshKit.Box(), new Vector3(x, 4.2f, z), Quaternion.Euler(0, 0, x > 0 ? 8 : -8), new Vector3(0.04f, 0.04f, 3.6f), painted, new Color(0.3f, 0.3f, 0.3f), false); }
        }

        // ---------------------------------------------------------------- the Harbour
        // At the foot of the Harbour Road: quays along the shore, a long pier, ships at anchor, cranes, and the Talina,
        // the ferry, crossing the bay.
        Transform ferry;
        void Harbour()
        {
            // the sea
            var sea = new GameObject("Sea");
            sea.transform.SetParent(root, false);
            sea.AddComponent<MeshFilter>().sharedMesh = MeshKit.Quad();
            var sr = sea.AddComponent<MeshRenderer>();
            var water = new Material(Mats.Water) { name = "Sea" };
            sr.sharedMaterial = water; sr.shadowCastingMode = ShadowCastingMode.Off; sr.receiveShadows = false;
            sea.transform.position = new Vector3(0, -0.6f, SHORE - 1100); sea.transform.localScale = new Vector3(4000, 1, 2200);
            Color stone = new Color(0.72f, 0.62f, 0.48f), wood = new Color(0.35f, 0.24f, 0.15f), hull = new Color(0.2f, 0.17f, 0.15f);
            // the quay along the shore, bollards and lamps
            batch.Add(MeshKit.Box(), new Vector3(0, -0.6f, SHORE + 3), Quaternion.identity, new Vector3(150, 1.5f, 10), painted, stone);
            for (int i = -7; i <= 7; i++)
            {
                if (i == 0) continue;
                Cyl(new Vector3(i * 10, 0.4f, SHORE - 1.4f), 0.25f, 0.3f, 0.8f, new Color(0.15f, 0.15f, 0.15f), 8, true, metal);
                if (i % 2 == 0) { Cyl(new Vector3(i * 10, 2, SHORE + 6), 0.08f, 0.12f, 4, new Color(0.2f, 0.21f, 0.23f), 8, true, metal); batch.Add(MeshKit.Sphere(8, 5), new Vector3(i * 10, 4.15f, SHORE + 6), Quaternion.identity, Vector3.one * 0.3f, glowWarm, null, false); }
            }
            // the pier
            batch.Add(MeshKit.Box(), new Vector3(0, -0.12f, SHORE - 46), Quaternion.identity, new Vector3(6, 0.25f, 92), painted, wood);
            for (float z = SHORE - 4; z > SHORE - 92; z -= 6) foreach (float x in new[] { -2.8f, 2.8f }) batch.Add(MeshKit.Cylinder(0.2f, 0.2f, 3, 6), new Vector3(x, -1.5f, z), Quaternion.identity, Vector3.one, painted, wood * 0.8f, false);
            // the ferry's berth at the pier's end: the Talina sails south from here to Antarctica (Antarctica.cs)
            Text3D("FERRY · ANTARCTICA", FERRY_N + new Vector3(0, 3.2f, -3), Quaternion.Euler(0, 180, 0), 0.05f, new Color(0.3f, 0.9f, 1f));
            batch.Add(MeshKit.Cylinder(0.08f, 0.1f, 3, 6), FERRY_N + new Vector3(-2.4f, 1.5f, -3), Quaternion.identity, Vector3.one, metal, new Color(0.36f, 0.38f, 0.42f));
            // ships at anchor: hulls, masts and furled sails
            var sail = new Color(0.9f, 0.86f, 0.76f);
            foreach (var (x, z, len) in new[] { (-28f, SHORE - 22, 22f), (24f, SHORE - 30, 26f), (-40f, SHORE - 70, 18f), (34f, SHORE - 80, 30f) })
            {
                var c = new Vector3(x, -0.2f, z);
                batch.Add(MeshKit.Box(), c, Quaternion.identity, new Vector3(len * 0.28f, 2.4f, len), painted, hull);
                batch.Add(MeshKit.Box(), c + new Vector3(0, 1.3f, 0), Quaternion.identity, new Vector3(len * 0.3f, 0.2f, len * 1.02f), painted, wood);
                batch.Add(MeshKit.Cone(len * 0.14f, len * 0.2f, 4), c + new Vector3(0, 0, len * 0.58f), Quaternion.Euler(90, 45, 0), new Vector3(1, 1, 0.8f), painted, hull);
                int masts = len > 24 ? 2 : 1;
                for (int m = 0; m < masts; m++)
                {
                    float mz = masts == 1 ? 0 : (m == 0 ? -len * 0.2f : len * 0.2f), mh = len * 0.6f;
                    batch.Add(MeshKit.Cylinder(0.15f, 0.2f, mh, 6), c + new Vector3(0, 1.4f + mh / 2, mz), Quaternion.identity, Vector3.one, painted, wood);
                    batch.Add(MeshKit.Cylinder(0.25f, 0.25f, len * 0.34f, 6), c + new Vector3(0, 1.4f + mh * 0.75f, mz), Quaternion.Euler(0, 0, 90), Vector3.one, painted, sail);
                }
            }
            // cranes on the quay
            foreach (float x in new[] { -55f, 52f })
            {
                Box(new Vector3(x, 6, SHORE + 2), new Vector3(1.2f, 12, 1.2f), new Color(0.85f, 0.6f, 0.2f), 0, true, metal);
                batch.Add(MeshKit.Box(), new Vector3(x, 12, SHORE - 5), Quaternion.identity, new Vector3(0.8f, 0.8f, 16), metal, new Color(0.85f, 0.6f, 0.2f));
                batch.Add(MeshKit.Box(), new Vector3(x, 8.5f, SHORE - 11), Quaternion.identity, new Vector3(0.05f, 7, 0.05f), metal, new Color(0.1f, 0.1f, 0.1f), false);
            }
            // crates and a harbour-master's house
            for (int i = 0; i < 16; i++) { var p = new Vector3(Random.Range(-60f, 60f), 0, Random.Range(SHORE + 8, SHORE + 22)); if (Mathf.Abs(p.x) < 7 || Blockers.Blocked(p.x, p.z, 1.4f)) continue; float s = Random.Range(0.9f, 1.5f); Box(p + new Vector3(0, s / 2, 0), Vector3.one * s, Color.Lerp(wood, new Color(0.55f, 0.42f, 0.28f), Random.value), Random.Range(0, 90f)); }
            Box(new Vector3(-20, 3, SHORE + 24), new Vector3(10, 6, 8), stone);
            batch.Add(MeshKit.Cone(7.5f, 3, 4), new Vector3(-20, 7.5f, SHORE + 24), Quaternion.Euler(0, 45, 0), new Vector3(1, 1, 0.8f), painted, new Color(0.55f, 0.32f, 0.2f));
            // the Talina, the ferry across the bay
            ferry = new GameObject("Talina (ferry)").transform; ferry.SetParent(root, false);
            MeshKit.Part(ferry, MeshKit.Box(), Mats.Solid(new Color(0.9f, 0.88f, 0.82f), 0.2f, 0.5f), new Vector3(0, 0.6f, 0), new Vector3(9, 2.4f, 28));
            MeshKit.Part(ferry, MeshKit.Box(), Mats.Solid(new Color(0.18f, 0.42f, 0.5f), 0.2f, 0.5f), new Vector3(0, 2.6f, -3), new Vector3(7, 2, 12));
            MeshKit.Part(ferry, MeshKit.Box(), Mats.Glow(0xffc27a, 1.6f), new Vector3(0, 2.8f, -3), new Vector3(7.1f, 0.5f, 11), null, false);
            MeshKit.Part(ferry, MeshKit.Cylinder(0.6f, 0.7f, 3, 10), Mats.Solid(new Color(0.75f, 0.2f, 0.15f), 0.3f, 0.4f), new Vector3(0, 5, -6), Vector3.one);
            Text3D("TALINA", new Vector3(0, 0, 0), Quaternion.identity, 0.08f, new Color(0.15f, 0.2f, 0.3f));
            var tx = root.Find("text TALINA"); if (tx) { tx.SetParent(ferry, false); tx.localPosition = new Vector3(4.6f, 0.8f, 6); tx.localRotation = Quaternion.Euler(0, -90, 0); }
        }

        void UpdateHarbour(float t)
        {
            if (!ferry) return;
            float u = Mathf.PingPong(t / 70f, 1), x = Mathf.Lerp(-220, 220, Mathf.SmoothStep(0, 1, u));
            ferry.position = new Vector3(x, -0.5f + Mathf.Sin(t * 0.7f) * 0.12f, SHORE - 150);
            bool east = Mathf.Repeat(t / 70f, 2) < 1;   // PingPong climbs, then falls
            ferry.rotation = Quaternion.Euler(Mathf.Sin(t * 0.5f) * 1.2f, east ? 90 : -90, Mathf.Sin(t * 0.6f) * 1.5f);
        }

        // ---------------------------------------------------------------- the savannah
        bool Clear(Vector3 p, float pad)
        {
            if (Flat(p) < City.OLD_R + pad) return false;
            if (Flat(p - TitleStage.AT) < 5 + pad) return false;                       // the title screen's clearing
            if (city != null)
            {   // the city's streets and blocks, and the rampart
                if (Mathf.Abs(Flat(p - City.C) - City.WALL_R) < 8 + pad) return false;
                foreach (var o in new[] { Vector3.zero, new Vector3(pad, 0, 0), new Vector3(-pad, 0, 0), new Vector3(0, 0, pad), new Vector3(0, 0, -pad) })
                    if (city.InCity(p + o)) return false;
            }
            foreach (var z in zones) if (z.id != "city" && Flat(p - z.c) < z.r + pad) return false;
            if (Mathf.Abs(p.x) < 10 && p.z > 0 && p.z < CRATER.z) return false;
            if (Mathf.Abs(p.x) < 10 && p.z < 0) return false;                       // the Harbour Road
            if (Mathf.Abs(p.z - 5) < 10 && p.x > 0 && p.x < RAIL.x) return false;  // the Rail Road
            if (Mathf.Abs(p.z - 150) < 8 && Mathf.Abs(p.x) > 60) return false;      // the lair roads
            if (p.z < SHORE + 18) return false;
            if (Homestead.InArea(p, 10 + pad)) return false;
            if (Mathf.Abs(p.z - 5) < 10 && p.x < 0 && p.x > TENE.x) return false;
            return Flat(p - PLAY_C) < BOUND + 60 && !Blockers.Blocked(p.x, p.z, pad);
        }

        void Savannah()
        {
            Color bark = new Color(0.33f, 0.27f, 0.22f), leaf = new Color(0.3f, 0.36f, 0.16f);
            int placed = 0;
            for (int i = 0; i < 1400 && placed < 260; i++)
            {
                var p = PLAY_C + new Vector3(Random.Range(-1f, 1f) * (BOUND + 60), 0, Random.Range(-1f, 1f) * (BOUND + 60));
                if (!Clear(p, 5)) continue;
                placed++;
                if (Random.value < 0.1f) Baobab(p, bark);
                else Acacia(p, bark, leaf * Random.Range(0.85f, 1.15f));
            }
            for (int i = 0; i < 120; i++)
            {
                var p = PLAY_C + new Vector3(Random.Range(-1f, 1f) * BOUND, 0, Random.Range(-1f, 1f) * BOUND);
                if (!Clear(p, 2)) continue;
                float s = Random.Range(0.6f, 2.8f);
                batch.Add(MeshKit.Icosahedron(), p + new Vector3(0, s * 0.2f, 0), Random.rotation, new Vector3(s * 1.4f, s * 0.6f, s), painted, new Color(0.55f, 0.47f, 0.38f) * Random.Range(0.8f, 1.1f));
                if (s > 1.2f) Blockers.Circle(p, s * 0.9f, s * 0.6f);
            }
            // termite mounds
            for (int i = 0; i < 40; i++)
            {
                var p = PLAY_C + new Vector3(Random.Range(-1f, 1f) * BOUND, 0, Random.Range(-1f, 1f) * BOUND);
                if (!Clear(p, 2)) continue;
                float h = Random.Range(1.2f, 3f);
                batch.Add(MeshKit.Cone(0.7f, h, 8), p + new Vector3(0, h / 2, 0), Quaternion.Euler(0, Random.Range(0, 360f), 0), Vector3.one, painted, new Color(0.62f, 0.4f, 0.27f));
                Blockers.Circle(p, 0.6f, h);
            }
        }

        void Acacia(Vector3 p, Color bark, Color leaf)
        {
            float h = Random.Range(4f, 7.5f), yaw = Random.Range(0, 360f), lean = Random.Range(4f, 14f);
            var rot = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(lean, 0, 0);
            batch.Add(MeshKit.Cylinder(0.14f, 0.26f, h, 7), p + rot * new Vector3(0, h / 2, 0), rot, Vector3.one, painted, bark);
            var top = p + rot * new Vector3(0, h, 0);
            for (int b = 0; b < 3; b++) // forked branches
            {
                var br = Quaternion.Euler(0, yaw + b * 120 + Random.Range(-20f, 20f), 0) * Quaternion.Euler(Random.Range(35f, 55f), 0, 0);
                float bl = Random.Range(1.5f, 2.6f);
                batch.Add(MeshKit.Cylinder(0.06f, 0.11f, bl, 5), top + br * new Vector3(0, bl / 2 - 0.3f, 0), br, Vector3.one, painted, bark);
            }
            float cw = Random.Range(3.5f, 6f);
            for (int k = 0; k < 4; k++) // the flat, layered crown
            {
                var off = new Vector3(Random.Range(-1f, 1f) * cw * 0.35f, 0.9f + Random.Range(-0.3f, 0.4f), Random.Range(-1f, 1f) * cw * 0.35f);
                batch.Add(MeshKit.Sphere(10, 5), top + off, Quaternion.Euler(0, Random.Range(0, 360f), 0), new Vector3(cw * Random.Range(0.6f, 0.9f), Random.Range(0.45f, 0.75f), cw * Random.Range(0.5f, 0.8f)), painted, Season.Mark(leaf * Random.Range(0.9f, 1.1f)));
            }
            Blockers.Circle(p, 0.35f, h);
        }

        void Baobab(Vector3 p, Color bark)
        {
            float h = Random.Range(7f, 10f), r = Random.Range(1.2f, 1.7f);
            var col = new Color(0.5f, 0.44f, 0.4f);
            batch.Add(MeshKit.Cylinder(r * 0.75f, r, h, 12), p + new Vector3(0, h / 2, 0), Quaternion.identity, Vector3.one, painted, col);
            for (int b = 0; b < 6; b++)
            {
                var br = Quaternion.Euler(0, b * 60 + Random.Range(-15f, 15f), 0) * Quaternion.Euler(Random.Range(40f, 70f), 0, 0);
                float bl = Random.Range(1.8f, 3f);
                var bp = p + new Vector3(0, h - 0.2f, 0) + br * new Vector3(0, bl / 2, 0);
                batch.Add(MeshKit.Cylinder(0.12f, 0.3f, bl, 6), bp, br, Vector3.one, painted, col);
                batch.Add(MeshKit.Sphere(8, 5), p + new Vector3(0, h - 0.2f, 0) + br * new Vector3(0, bl, 0), Quaternion.identity, new Vector3(1.4f, 0.7f, 1.4f), painted, Season.Mark(new Color(0.34f, 0.4f, 0.18f)));
            }
            Blockers.Circle(p, r, h);
        }

        void Mountain()
        {
            // a great mountain on the horizon, north-west, with a cap of snow
            var c = new Vector3(-420, 0, 1250);
            batch.Add(MeshKit.Cylinder(60, 520, 420, 24), c + new Vector3(0, 150, 0), Quaternion.identity, Vector3.one, painted, new Color(0.42f, 0.38f, 0.4f), false);
            batch.Add(MeshKit.Cylinder(20, 95, 70, 24), c + new Vector3(0, 335, 0), Quaternion.identity, Vector3.one, painted, new Color(0.95f, 0.93f, 0.9f), false);
            batch.Add(MeshKit.Cylinder(110, 380, 220, 20), c + new Vector3(330, 80, -140), Quaternion.identity, Vector3.one, painted, new Color(0.45f, 0.4f, 0.4f), false);
        }

        // ---------------------------------------------------------------- the Salt Lantern
        // The cantina where Orion Mascar fought Daniel Brown, in the city's north-east corner, its door facing the plaza.
        // Keeper Zuri Adeyemi behind the bar, Lantern Ale on the chalkboard, and the memorial plaque set in the boards.
        public static readonly float LANTERN_YAW = 40;
        public static readonly Vector3 LANTERN_C = new Vector3(Mathf.Sin(40 * Mathf.Deg2Rad) * 51, 0, Mathf.Cos(40 * Mathf.Deg2Rad) * 51);
        const float LW = 16, LD = 13, LH = 4.4f;
        GameObject lanternRoof;
        public bool viewerInside;

        public static Vector3 L(float x, float z, float y = 0) => LANTERN_C + Quaternion.Euler(0, LANTERN_YAW, 0) * new Vector3(x, y, z);
        static Quaternion LR(float extraYaw = 0) => Quaternion.Euler(0, LANTERN_YAW + extraYaw, 0);
        public static bool InLantern(Vector3 p)
        {
            var q = Quaternion.Euler(0, -LANTERN_YAW, 0) * (p - LANTERN_C);
            return Mathf.Abs(q.x) < LW / 2 - 0.2f && Mathf.Abs(q.z) < LD / 2 - 0.2f;
        }
        public Vector3 PlaquePos => L(0, -1.2f);
        public Vector3 ZuriPos => L(0, 4.9f);
        public float ZuriYaw => (LANTERN_YAW + 180) * Mathf.Deg2Rad;
        public Vector3 DoorOut => L(0, -LD / 2 - 2.5f);
        public Vector3 DoorIn => L(0, -LD / 2 + 1.5f);

        void LBox(float x, float y, float z, float w, float h, float d, Color c, bool block = true, Material m = null)
        {
            var p = L(x, z, y);
            batch.Add(MeshKit.Box(), p, LR(), new Vector3(w, h, d), m ?? painted, c);
            if (block) Blockers.Box(p, w, d, LANTERN_YAW * Mathf.Deg2Rad, y + h / 2);
        }

        void LCyl(float x, float y, float z, float rt, float rb, float h, Color c, bool block = true, Material m = null, int seg = 14)
        {
            var p = L(x, z, y);
            batch.Add(MeshKit.Cylinder(rt, rb, h, seg), p, LR(), Vector3.one, m ?? painted, c);
            if (block) Blockers.Circle(p, Mathf.Max(rt, rb), y + h / 2);
        }

        void SaltLantern()
        {
            Color plaster = new Color(0.93f, 0.89f, 0.82f), planks = new Color(0.42f, 0.27f, 0.15f), wood = new Color(0.24f, 0.15f, 0.09f), light = new Color(0.54f, 0.35f, 0.2f);
            Color iron = new Color(0.13f, 0.13f, 0.12f), brass = new Color(0.79f, 0.63f, 0.31f), flags = new Color(0.7f, 0.58f, 0.42f);
            var amber = Mats.Glow(0xffb347, 2.2f);
            // the lot: flagstones from the plaza to the door, two potted palms
            LBox(0, 0.02f, -LD / 2 - 4, 8, 0.04f, 8, flags, false);
            foreach (int sx in new[] { -1, 1 })
            {
                LCyl(sx * 3.4f, 0.45f, -LD / 2 - 1.4f, 0.55f, 0.42f, 0.9f, new Color(0.64f, 0.31f, 0.18f));
                Palm(L(sx * 3.4f, -LD / 2 - 1.4f, 0.9f), 3.6f);
            }
            // floor, walls (whitewashed, the doorway facing the plaza) and the lintel
            LBox(0, 0.02f, 0, LW - 0.6f, 0.04f, LD - 0.6f, planks, false);
            LBox(0, LH / 2, LD / 2 - 0.25f, LW, LH, 0.5f, plaster);
            LBox(-LW / 2 + 0.25f, LH / 2, 0, 0.5f, LH, LD, plaster);
            LBox(LW / 2 - 0.25f, LH / 2, 0, 0.5f, LH, LD, plaster);
            const float DOOR = 3.2f; float seg = (LW - DOOR) / 2;
            LBox(-(DOOR / 2 + seg / 2), LH / 2, -LD / 2 + 0.25f, seg, LH, 0.5f, plaster);
            LBox(DOOR / 2 + seg / 2, LH / 2, -LD / 2 + 0.25f, seg, LH, 0.5f, plaster);
            LBox(0, LH - 0.6f, -LD / 2 + 0.25f, DOOR, 1.2f, 0.5f, plaster, false);
            LBox(0, 0.3f, -LD / 2 + 0.25f, LW + 0.1f, 0.6f, 0.56f, new Color(0.55f, 0.42f, 0.3f), false); // a dusty skirting
            // windows, lit amber from inside
            foreach (float x in new[] { -5.2f, 5.2f }) LBox(x, 2.4f, -LD / 2 - 0.02f, 1.6f, 1.4f, 0.08f, Color.white, false, amber);
            // the sign and the great crystal lantern over the door
            LBox(0, LH + 0.9f, -LD / 2 - 0.1f, 7.5f, 1.3f, 0.25f, wood, false);
            Text3D("THE SALT LANTERN", L(0, -LD / 2 - 0.25f, LH + 0.9f), LR(), 0.13f, new Color(0.95f, 0.82f, 0.55f));
            batch.Add(MeshKit.Octahedron(), L(0, -LD / 2 - 1.2f, LH - 0.2f), LR(), new Vector3(0.45f, 0.75f, 0.45f), amber, null, false);
            LBox(0, LH + 0.15f, -LD / 2 - 0.7f, 0.06f, 0.6f, 1.2f, iron, false, metal);
            // the bar, shelves of bottles, barrels and the chalkboard
            LBox(0, 0.55f, 3.6f, 8.5f, 1.1f, 0.9f, wood);
            LBox(0, 1.13f, 3.6f, 8.8f, 0.07f, 1.1f, light, false);
            LBox(0, 2.0f, LD / 2 - 0.65f, 9, 0.08f, 0.5f, wood, false);
            LBox(0, 2.8f, LD / 2 - 0.65f, 9, 0.08f, 0.5f, wood, false);
            var bottleCols = new[] { 0x7fd16a, 0xd1a04f, 0x8a4fd1, 0xd14f5e, 0x4fb3d1 };
            for (int i = 0; i < 26; i++)
            {
                float x = -4.2f + i * 0.33f, y = i % 2 == 0 ? 2.25f : 3.05f;
                batch.Add(MeshKit.Cylinder(0.06f, 0.07f, 0.34f, 6), L(x, LD / 2 - 0.65f, y), LR(), Vector3.one, Mats.Glow((uint)bottleCols[i % 5], 0.8f), null, false);
            }
            LBox(0, 3.0f, LD / 2 - 0.55f, 0.1f, 0.1f, 0.1f, wood, false);
            LBox(5.6f, 3.6f, LD / 2 - 0.55f, 2.6f, 1.4f, 0.08f, new Color(0.11f, 0.13f, 0.12f), false);
            Text3D("LANTERN ALE\n25 CREDITS", L(5.6f, LD / 2 - 0.6f, 3.65f), LR(), 0.07f, new Color(0.95f, 0.92f, 0.84f));
            foreach (var (x, z) in new[] { (-6.6f, 5.2f), (6.6f, 5.2f), (-6.6f, -5.0f), (6.7f, 3.9f) })
                LCyl(x, 0.55f, z, 0.42f, 0.42f, 1.1f, new Color(0.38f, 0.24f, 0.13f));
            // tables, stools and mugs
            foreach (var (x, z) in new[] { (-4.4f, -2.8f), (4.4f, -2.8f), (-4.4f, 0.9f), (4.4f, 0.9f) })
            {
                LCyl(x, 0.85f, z, 0.85f, 0.85f, 0.07f, light, false);
                LCyl(x, 0.42f, z, 0.08f, 0.14f, 0.84f, wood);
                Blockers.Circle(L(x, z), 0.85f, 0.9f);
                for (int k = 0; k < 3; k++)
                {
                    float a = k * 2.1f + x;
                    LCyl(x + Mathf.Cos(a) * 1.25f, 0.3f, z + Mathf.Sin(a) * 1.25f, 0.22f, 0.22f, 0.6f, wood, false);
                }
                LCyl(x + 0.25f, 0.98f, z - 0.15f, 0.07f, 0.07f, 0.18f, brass, false, metal, 8);
            }
            // the plaque, set in the boards where it happened, and a stool nobody has bothered to stand up
            LBox(0, 0.05f, -1.2f, 1.3f, 0.04f, 0.85f, brass, false, metal);
            LBox(0, 0.06f, -1.2f, 1.36f, 0.02f, 0.91f, new Color(0.3f, 0.22f, 0.1f), false);
            batch.Add(MeshKit.Cylinder(0.22f, 0.22f, 0.6f, 12), L(1.3f, -0.4f, 0.22f), LR() * Quaternion.Euler(0, 0, 90), Vector3.one, painted, wood);
            Text3D("HERE, IN THIS ROOM,\nORION MASCAR FOUGHT DANIEL BROWN.", L(0, -1.2f, 0.08f), LR() * Quaternion.Euler(90, 0, 0), 0.025f, new Color(0.25f, 0.17f, 0.06f));
            // hanging lamps
            foreach (var (x, z) in new[] { (-4.4f, -1f), (4.4f, -1f), (0f, 1.8f) })
            {
                LBox(x, LH - 0.6f, z, 0.03f, 1.2f, 0.03f, iron, false);
                batch.Add(MeshKit.Sphere(10, 6), L(x, z, LH - 1.3f), Quaternion.identity, Vector3.one * 0.32f, amber, null, false);
            }
            // the roof, its own object so it can step aside while you're inside
            lanternRoof = new GameObject("Salt Lantern roof");
            lanternRoof.transform.SetParent(root, false);
            MeshKit.Part(lanternRoof.transform, MeshKit.Box(), Mats.Solid(new Color(0.55f, 0.36f, 0.24f), 0, 0.2f), L(0, 0, LH + 0.2f), new Vector3(LW + 0.6f, 0.4f, LD + 0.6f), LR());
            MeshKit.Part(lanternRoof.transform, MeshKit.Box(), Mats.Solid(plaster, 0, 0.2f), L(0, 0, LH + 0.6f), new Vector3(LW + 0.2f, 0.5f, LD + 0.2f), LR());
        }

        static Font _font;
        public static Font LegacyFont => _font ? _font : (_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        public void Label(string text, Vector3 at, Quaternion rot, float size, Color c) => Text3D(text, at, rot, size, c);

        void Text3D(string text, Vector3 at, Quaternion rot, float size, Color c)
        {
            var go = new GameObject("text " + text.Split('\n')[0]);
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(at, rot);
            var tm = go.AddComponent<TextMesh>();
            tm.font = LegacyFont; tm.text = text; tm.fontSize = 64; tm.characterSize = size; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.color = c;
            go.GetComponent<MeshRenderer>().sharedMaterial = TextMat;
        }

        // the signs' material: depth-tested and front-facing only (see AdNostraText3D.shader); the default if it's missing
        static Material _textMat;
        static Material TextMat
        {
            get
            {
                if (_textMat) return _textMat;
                var sh = Shader.Find("AdNostra/Text3D");
                _textMat = sh ? new Material(sh) { name = "Text3D", mainTexture = LegacyFont.material.mainTexture } : LegacyFont.material;
                return _textMat;
            }
        }

        // where regulars like to stand, and where each legend lounges
        public Vector3 LanternSpot(string kind)
        {
            switch (kind)
            {
                case "plaque": return L(1.4f, -0.5f);
                case "plaque2": return L(-1.5f, -1.7f);
                case "door": return L(-2.6f, -4.6f);
                case "bar": return L(2.6f, 2.6f);
            }
            var spots = new[] { (-6f, -2.8f), (-4.4f, -4.4f), (6f, -2.8f), (4.4f, -4.4f), (-6f, 0.9f), (-2.9f, 0.9f), (6f, 0.9f), (2.9f, 0.9f), (-1.5f, 2.6f), (1.5f, 2.6f) };
            var (x, z) = spots[Random.Range(0, spots.Length)];
            return L(x + Random.Range(-0.2f, 0.2f), z + Random.Range(-0.2f, 0.2f));
        }

        public Vector3 LanternLook(string kind)
        {
            switch (kind)
            {
                case "plaque": case "plaque2": return PlaquePos;
                case "door": return L(0, -LD / 2);
                case "bar": return L(0, 3.6f);
            }
            return L(0, 0);
        }

        // ---------------------------------------------------------------- getting about
        public Vector3 PlazaPoint()
        {
            for (int i = 0; i < 30; i++)
            {
                float a = Random.Range(0, Mathf.PI * 2), r = Random.Range(9f, 32f);
                var p = new Vector3(Mathf.Sin(a) * r, 0, Mathf.Cos(a) * r);
                if (Flat(p - daisPos) < 8 || Flat(p - new Vector3(0, 0, 22)) < 7) continue;
                if (!Blockers.Blocked(p.x, p.z, 1)) return p;
            }
            return new Vector3(-12, 0, -8);
        }

        public Vector3 ZonePoint(string id)
        {
            switch (id)
            {
                case "reservoir": return FreeSpot(RESV, 6, 46);
                case "tenements": return FreeSpot(TENE, 4, 56);
                case "crater": return FreeSpot(CRATER, 24, 62);
                case "rail": return FreeSpot(RAIL, 8, 58, 2.2f);   // between the wagons (it used to fall through to the plaza)
                case "lantern": return LanternSpot("table");
            }
            return PlazaPoint();
        }

        string Walled(Vector3 p)
        {
            if (InLantern(p)) return "lantern";
            if (Flat(p - RESV) < 57) return "reservoir";
            if (Flat(p - CRATER) < 72) return "crater";
            return null;
        }

        List<Vector3> Gap(string w, bool leaving)
        {
            var l = new List<Vector3>();
            if (w == "lantern") { l.Add(DoorIn); l.Add(DoorOut); }
            else if (w == "reservoir") { l.Add(RESV + new Vector3(0, 0, -48)); l.Add(RESV + new Vector3(0, 0, -66)); }
            else if (w == "crater") { l.Add(CRATER + new Vector3(0, 0, -66)); l.Add(CRATER + new Vector3(0, 0, -90)); }
            if (!leaving) l.Reverse();
            return l;
        }

        // waypoints through the gates of the Rampart Ring and the gaps of the walled places, so nobody walks into a wall
        public List<Vector3> Route(Vector3 from, Vector3 to)
        {
            var path = new List<Vector3>();
            string wf = Walled(from), wt = Walled(to);
            if (wf != null && wf != wt) path.AddRange(Gap(wf, true));
            bool fin = Flat(from) < RING_R - 1 || wf == "lantern", tin = Flat(to) < RING_R - 1 || wt == "lantern";
            if (fin != tin)
            {
                var outside = fin ? (wt != null ? Gap(wt, false)[0] : to) : (wf != null ? Gap(wf, true)[1] : from);
                float a = Mathf.Round(Mathf.Atan2(outside.x, outside.z) * Mathf.Rad2Deg / 90) * 90 * Mathf.Deg2Rad;
                Vector3 inner = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 50, outer = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 76;
                if (fin) { path.Add(inner); path.Add(outer); } else { path.Add(outer); path.Add(inner); }
            }
            if (wt != null && wt != wf) path.AddRange(Gap(wt, false));
            path.Add(new Vector3(to.x, 0, to.z));
            if (city == null) return path;
            // outside the old wall, round the city's blocks along the streets
            var full = new List<Vector3>(); var prev = new Vector3(from.x, 0, from.z);
            foreach (var q in path)
            {
                if (Flat(prev) > RING_R + 6 && Flat(q) > RING_R + 6) full.AddRange(city.Path(prev, q));
                full.Add(q); prev = q;
            }
            return full;
        }

        // ---------------------------------------------------------------- Concord Beacons
        void BuildBeacons()
        {
            var spots = new (string id, string name, Vector3 p)[]
            {
                ("plaza", "Concordia Plaza", new Vector3(12, 0, -10)),
                ("reservoir", "The Dry Reservoir", RESV + new Vector3(12, 0, -66)),
                ("tenements", "The Ashfall Tenements", TENE + new Vector3(72, 0, -8)),
                ("crater", "The Crater", CRATER + new Vector3(12, 0, -90)),
                ("rail", "The Sunken Rail Yards", RAIL + new Vector3(-72, 0, -10)),
                ("harbour", "The Harbour", HARBOUR + new Vector3(12, 0, 22)),
                ("landing", "The Ice Shelf Landing", LANDING + new Vector3(14, 0, -14)),
                ("fort", "Fort Hawthorne", FORT + new Vector3(10, 0, 2)),
            };
            var stone = new Color(0.29f, 0.27f, 0.25f); var dark = new Color(0.17f, 0.19f, 0.22f);
            foreach (var (id, name, p0) in spots)
            {
                var p = p0;
                Cyl(p + new Vector3(0, 0.17f, 0), 0.9f, 1.1f, 0.35f, stone, 8, false);
                Cyl(p + new Vector3(0, 1.05f, 0), 0.16f, 0.22f, 1.5f, dark, 6, false, metal);
                foreach (int s in new[] { -1, 1 }) batch.Add(MeshKit.Box(), p + new Vector3(0.24f * s, 1.2f, 0), Quaternion.Euler(0, 0, -0.25f * s * Mathf.Rad2Deg), new Vector3(0.08f, 0.9f, 0.3f), metal, dark);
                Blockers.Circle(p, 1.1f, 2.4f);
                var g = new GameObject("Concord Beacon · " + name);
                g.transform.SetParent(root, false);
                g.transform.position = p;
                var flame = MeshKit.Part(g.transform, MeshKit.Octahedron(), glowCyan, new Vector3(0, 2.05f, 0), new Vector3(0.2f, 0.32f, 0.2f), null, false);
                flame.AddComponent<Spin>().speed = new Vector3(0, 115, 0);
                var cage = new GameObject("cage").transform; cage.SetParent(g.transform, false); cage.localPosition = new Vector3(0, 2.05f, 0);
                cage.gameObject.AddComponent<Spin>().speed = new Vector3(0, -30, 0);
                for (int i = 0; i < 3; i++) MeshKit.Part(cage, MeshKit.Torus(0.42f, 0.015f, 4, 24), Mats.Solid(dark, 0.7f, 0.65f), Vector3.zero, Vector3.one, Quaternion.Euler(i == 0 ? 90 : 0, i * 60, 0));
                MeshKit.Part(g.transform, MeshKit.Quad(), Mats.AddNew(Mats.Hex(0x3ee6ff) * 0.5f, Mats.Ring), new Vector3(0, 0.38f, 0), new Vector3(3, 1, 3), null, false);
                beacons.Add(new Beacon { id = id, name = name, pos = p, flame = flame.transform });
            }
        }

        public Beacon BeaconById(string id)
        {
            foreach (var b in beacons) if (b.id == id) return b;
            return beacons[0];
        }
    }
}
