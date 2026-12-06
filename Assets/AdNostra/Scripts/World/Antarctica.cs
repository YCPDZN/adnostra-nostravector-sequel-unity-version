using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AdNostra
{
    // Antarctica: a continent of ice far to the south, across the sea from Ad-Nostra's Harbour. The Talina (the ferry)
    // sails there from the end of the Harbour pier, to the Ice Shelf Landing (Game.Systems.cs: OpenFerry).
    //
    // It is laid out 6 km south of the city, out of sight and out of the camera's reach, and is built once with the
    // rest of the world. The walkable ice is a circle 1.8 km across (three times the city's span), flat at height 0 like
    // the city, with ice domes and the Transantarctic peaks beyond its edge, and ice cliffs falling 12 m into the sea
    // along its northern shore. Its places:
    //   The Ice Shelf Landing   the ferry's berth (and the Iron Resolve's), a research station, penguins (safe)
    //   Fort Hawthorne          the last stronghold of Terra Imperia, where Hawthorne's loyalists start (safe)
    //   The White Waste         open ice and wind, Frostbound Hollowed and Rime Drones (power level 3)
    //   The Black Glacier       blue-black ice over the Imperia's old bunkers (power level 5)
    //   Erebus Caldera          fire under the ice, below Mount Erebus (power level 6)
    // Out there the fog turns cold and white, the ambient light comes up off the snow (DayCycle.Polar), and snow falls
    // around you.
    public partial class World
    {
        public static readonly Vector3 ANT = new Vector3(0, 0, -6000);               // the middle of the walkable ice
        public const float ANT_BOUND = 900;                                          // its radius
        public const float ANT_SHORE = -5140;                                        // the ice shelf's edge (the sea is north)
        public const float ANT_SEA_Y = -12;                                          // the sea, under 12 m ice cliffs
        public static readonly Vector3 LANDING = new Vector3(0, 0, -5190);
        public static readonly Vector3 FORT = new Vector3(-380, 0, -5560);
        public static readonly Vector3 WASTE = new Vector3(-120, 0, -6250);
        public static readonly Vector3 GLACIER = new Vector3(420, 0, -5600);
        public static readonly Vector3 EREBUS = new Vector3(470, 0, -6420);
        static readonly Vector3 COLONY = new Vector3(-95, 0, -5168);                  // the penguins, on the shelf by the landing
        public static readonly Vector3 FERRY_N = new Vector3(0, 0, SHORE - 86);      // the end of the Harbour pier
        public static readonly Vector3 FERRY_S = new Vector3(0, 0, ANT_SHORE + 56);  // the end of the Landing's pier
        public static readonly Vector3 FORT_SPAWN = FORT + new Vector3(0, 0, 10);    // where a loyalist wakes
        const float ANT_PIER = 62;

        // the south: anywhere well past the Harbour's sea
        public static bool South(Vector3 p) => p.z < -3000;

        Zone antZone;   // the open ice between the named places (ZoneAt's answer down here when nothing else is)

        void AntarcticZones()
        {
            zones.Add(new Zone { id = "landing", name = "THE ICE SHELF LANDING", sub = "Antarctica · the Talina's southern berth", c = LANDING, r = 52, safe = true });
            zones.Add(new Zone { id = "fort", name = "FORT HAWTHORNE", sub = "The last stronghold of Terra Imperia", c = FORT, r = 50, safe = true });
            zones.Add(new Zone { id = "glacier", name = "THE BLACK GLACIER", sub = "Ice over the Imperia's last bunkers", c = GLACIER, r = 115, pl = 5 });
            zones.Add(new Zone { id = "erebus", name = "EREBUS CALDERA", sub = "Fire beneath the ice", c = EREBUS, r = 95, pl = 6 });
            zones.Add(new Zone { id = "waste", name = "THE WHITE WASTE", sub = "Where the wind never stops", c = WASTE, r = 230, pl = 3 });
            antZone = new Zone { id = "antarctica", name = "ANTARCTICA", sub = "The frozen continent", c = ANT, r = 0 };
        }

        // ---------------------------------------------------------------- building it
        Material snowMat, iceMat, glowLava, glowRed;

        void Antarctica()
        {
            snowMat = Mats.Solid(Color.white, 0, 0.5f, true);
            iceMat = Mats.Solid(Color.white, 0.05f, 0.82f, true);
            glowLava = Mats.Glow(0xff5a1e, 2.4f);
            glowRed = Mats.Glow(0xff2b2b, 3);
            var keep = Random.state; Random.InitState(9000);
            AntGround();
            AntSea();
            AntPeaks();
            IceShelfLanding();
            FortHawthorne();
            BlackGlacier();
            ErebusCaldera();
            AntScatter();
            Penguins();
            Snowfall();
            Random.state = keep;
        }

        float AntHeight(float x, float z)
        {
            float r = Flat(new Vector3(x, 0, z) - ANT);
            float k = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(ANT_BOUND + 10, ANT_BOUND + 420, r));   // flat to the edge, ice domes beyond
            float land = k * (20 + 150 * Mathf.PerlinNoise(x * 0.0028f + 11, z * 0.0028f + 3)) + k * k * 110;
            float sea = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(ANT_SHORE + 1, ANT_SHORE + 9, z));   // the shelf ends in cliffs
            return (1 - sea) * land + sea * (ANT_SEA_Y - 14);
        }

        Color AntColour(float x, float z, float h)
        {
            var p = new Vector3(x, 0, z);
            float n = Mathf.PerlinNoise(x * 0.015f + 3, z * 0.015f + 9), n2 = Mathf.PerlinNoise(x * 0.09f, z * 0.09f);
            var c = Color.Lerp(new Color(0.9f, 0.93f, 0.97f), new Color(0.97f, 0.98f, 1f), n);                // snow
            c = Color.Lerp(c, new Color(0.72f, 0.84f, 0.95f), Mathf.Clamp01((n2 - 0.62f) * 4) * 0.6f);         // patches of blue ice
            void Over(Color o, float a) { c = Color.Lerp(c, o, Mathf.Clamp01(a)); }
            Over(new Color(0.78f, 0.8f, 0.83f), Mathf.InverseLerp(54, 38, Flat(p - FORT)));                       // trampled round the fort
            Over(new Color(0.66f, 0.66f, 0.68f), Mathf.InverseLerp(40, 22, Flat(p - LANDING)) * 0.8f);            // the station's gravel
            Over(Color.Lerp(new Color(0.2f, 0.26f, 0.34f), new Color(0.32f, 0.42f, 0.52f), n2), Mathf.InverseLerp(120, 95, Flat(p - GLACIER)));
            float er = Flat(p - EREBUS);
            Over(Color.Lerp(new Color(0.16f, 0.14f, 0.14f), new Color(0.3f, 0.12f, 0.08f), Mathf.InverseLerp(50, 0, er)), Mathf.InverseLerp(100, 78, er));
            if (h < -1) c = Color.Lerp(new Color(0.62f, 0.8f, 0.92f), new Color(0.4f, 0.6f, 0.78f), Mathf.InverseLerp(-1, -20, h));   // the cliff faces
            if (h > 60) c = Color.Lerp(c, new Color(0.38f, 0.36f, 0.38f), Mathf.Clamp01((h - 60) / 120f) * (n2 > 0.5f ? 0.8f : 0.2f));   // rock through the high ice
            c.a = 0.6f;   // not the savannah: the seasons don't touch it (Season.MARK)
            return c;
        }

        void AntGround()
        {
            const int N = 170; const float SIZE = 3000, STEP = SIZE / N;
            var v = new Vector3[(N + 1) * (N + 1)]; var c = new Color[v.Length]; var t = new int[N * N * 6];
            for (int z = 0; z <= N; z++)
                for (int x = 0; x <= N; x++)
                {
                    float wx = ANT.x - SIZE / 2 + x * STEP, wz = ANT.z - SIZE / 2 + z * STEP, h = AntHeight(wx, wz);
                    v[z * (N + 1) + x] = new Vector3(wx, h, wz);
                    c[z * (N + 1) + x] = AntColour(wx, wz, h);
                }
            int k = 0;
            for (int z = 0; z < N; z++)
                for (int x = 0; x < N; x++)
                {
                    int a = z * (N + 1) + x, b = a + N + 1;
                    t[k++] = a; t[k++] = b; t[k++] = a + 1; t[k++] = a + 1; t[k++] = b; t[k++] = b + 1;
                }
            var m = new Mesh { name = "antarctic ice", indexFormat = IndexFormat.UInt32, vertices = v, colors = c, triangles = t };
            m.RecalculateNormals(); m.RecalculateBounds();
            var go = new GameObject("Antarctica");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = snowMat; r.shadowCastingMode = ShadowCastingMode.Off;
        }

        void AntSea()
        {
            var sea = new GameObject("Southern Sea");
            sea.transform.SetParent(root, false);
            sea.AddComponent<MeshFilter>().sharedMesh = MeshKit.Quad();
            var sr = sea.AddComponent<MeshRenderer>();
            sr.sharedMaterial = new Material(Mats.Water) { name = "Southern Sea" }; sr.shadowCastingMode = ShadowCastingMode.Off; sr.receiveShadows = false;
            sea.transform.position = new Vector3(ANT.x, ANT_SEA_Y, ANT_SHORE + 1150); sea.transform.localScale = new Vector3(4600, 1, 2300);
            // the shelf's edge: a wall of ice along the shore (crisper than the ground's slope), parted for the pier
            var cliff = new Color(0.74f, 0.88f, 0.97f);
            for (float x = -1500; x <= 1500; x += 26)
            {
                if (Mathf.Abs(x) < 16) continue;
                float h = Random.Range(14f, 19f), d = Random.Range(5f, 9f);
                batch.Add(MeshKit.Box(), new Vector3(x + Random.Range(-3f, 3f), ANT_SEA_Y + h / 2 - 3.2f, ANT_SHORE + d / 2 - 0.5f), Quaternion.Euler(0, Random.Range(-6f, 6f), 0), new Vector3(Random.Range(26f, 32f), h, d), iceMat, cliff * Random.Range(0.93f, 1.03f), false);
            }
            // floes, and icebergs out to sea
            for (int i = 0; i < 90; i++)
            {
                var p = new Vector3(Random.Range(-1100f, 1100f), ANT_SEA_Y + 0.1f, ANT_SHORE + Random.Range(25f, 420f));
                if (Mathf.Abs(p.x) < 40 && p.z < ANT_SHORE + 120) continue;   // keep the ferry's lane clear
                float s = Random.Range(3f, 14f);
                batch.Add(MeshKit.Cylinder(s, s * 1.05f, 0.9f, 7), p, Quaternion.Euler(0, Random.Range(0, 360f), 0), new Vector3(1, 1, Random.Range(0.5f, 1f)), iceMat, new Color(0.92f, 0.96f, 1f), false);
            }
            for (int i = 0; i < 14; i++)
            {
                var p = new Vector3(Random.Range(-1400f, 1400f), ANT_SEA_Y, ANT_SHORE + Random.Range(260f, 1200f));
                if (Mathf.Abs(p.x) < 120) continue;
                float s = Random.Range(25f, 70f);
                batch.Add(MeshKit.Icosahedron(), p + new Vector3(0, s * 0.25f, 0), Quaternion.Euler(Random.Range(-10f, 10f), Random.Range(0, 360f), 0), new Vector3(s * 1.4f, s * 0.9f, s), iceMat, new Color(0.86f, 0.94f, 1f), false);
            }
        }

        void AntPeaks()
        {
            var rock = new Color(0.3f, 0.29f, 0.31f); var snow = new Color(0.96f, 0.97f, 1f);
            // the Transantarctic Mountains, a wall of peaks on the southern horizon
            for (int i = 0; i < 14; i++)
            {
                float x = -1500 + i * 230 + Random.Range(-60f, 60f), z = ANT.z - 1250 - Random.Range(0f, 300f);
                float h = Random.Range(300f, 620f), rb = Random.Range(260f, 420f);
                var c = new Vector3(x, 0, z);
                batch.Add(MeshKit.Cylinder(rb * 0.12f, rb, h, 9), c + new Vector3(0, h / 2 - 40, 0), Quaternion.Euler(0, Random.Range(0, 90f), 0), Vector3.one, painted, rock, false);
                batch.Add(MeshKit.Cylinder(rb * 0.05f, rb * 0.42f, h * 0.38f, 9), c + new Vector3(0, h * 0.81f - 40, 0), Quaternion.Euler(0, Random.Range(0, 90f), 0), Vector3.one, painted, snow, false);
            }
            // ice domes east and west
            foreach (var (x, z, s) in new[] { (-1350f, -5650f, 520f), (1380f, -5900f, 600f), (-1200f, -6650f, 480f) })
                batch.Add(MeshKit.Sphere(16, 10), new Vector3(x, -s * 0.55f, z), Quaternion.identity, new Vector3(s, s * 0.75f, s), snowMat, new Color(0.93f, 0.95f, 0.99f), false);
            // Mount Erebus, smoking over its caldera
            var er = EREBUS + new Vector3(420, 0, -520);
            batch.Add(MeshKit.Cylinder(95, 560, 560, 20), er + new Vector3(0, 240, 0), Quaternion.identity, Vector3.one, painted, new Color(0.22f, 0.2f, 0.21f), false);
            batch.Add(MeshKit.Cylinder(70, 260, 230, 20), er + new Vector3(0, 405, 0), Quaternion.identity, Vector3.one, painted, snow, false);
            batch.Add(MeshKit.Torus(78, 7, 6, 32), er + new Vector3(0, 521, 0), Quaternion.Euler(90, 0, 0), Vector3.one, glowLava, null, false);
            var smoke = new GameObject("Erebus smoke").transform; smoke.SetParent(root, false); smoke.position = er + new Vector3(0, 530, 0);
            var ps = smoke.gameObject.AddComponent<ParticleSystem>();
            var main = ps.main; main.startLifetime = 26; main.startSpeed = 6; main.startSize = new ParticleSystem.MinMaxCurve(60, 130); main.maxParticles = 60;
            main.startColor = new Color(0.35f, 0.34f, 0.36f, 0.35f); main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 2;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 40; sh.rotation = new Vector3(-90, 0, 0);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.x = new ParticleSystem.MinMaxCurve(4); vel.y = new ParticleSystem.MinMaxCurve(3); vel.z = new ParticleSystem.MinMaxCurve(0);
            var col = ps.colorOverLifetime; col.enabled = true;
            var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(0.5f, 0.15f), new GradientAlphaKey(0, 1) });
            col.color = gr;
            var smr = smoke.GetComponent<ParticleSystemRenderer>(); smr.sharedMaterial = Mats.AddNew(new Color(0.22f, 0.21f, 0.23f), Mats.Dot); smr.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---------------------------------------------------------------- the Ice Shelf Landing
        void IceShelfLanding()
        {
            Color steel = new Color(0.36f, 0.38f, 0.42f), wood = new Color(0.33f, 0.24f, 0.17f), red = new Color(0.78f, 0.2f, 0.14f), orange = new Color(0.92f, 0.45f, 0.12f), white = new Color(0.9f, 0.9f, 0.88f);
            // the pier, out over the cliff on tall steel legs to the sea
            batch.Add(MeshKit.Box(), new Vector3(0, -0.12f, ANT_SHORE + ANT_PIER / 2), Quaternion.identity, new Vector3(6, 0.25f, ANT_PIER), painted, wood);
            for (float z = ANT_SHORE + 6; z < ANT_SHORE + ANT_PIER; z += 8)
                foreach (float x in new[] { -2.8f, 2.8f }) batch.Add(MeshKit.Cylinder(0.25f, 0.25f, -ANT_SEA_Y + 2, 6), new Vector3(x, ANT_SEA_Y / 2 - 1, z), Quaternion.identity, Vector3.one, metal, steel, false);
            foreach (float x in new[] { -3.1f, 3.1f }) batch.Add(MeshKit.Box(), new Vector3(x, 0.55f, ANT_SHORE + ANT_PIER / 2), Quaternion.identity, new Vector3(0.08f, 0.08f, ANT_PIER), metal, steel);   // rails
            for (float z = ANT_SHORE + 4; z < ANT_SHORE + ANT_PIER; z += 6) foreach (float x in new[] { -3.1f, 3.1f }) batch.Add(MeshKit.Box(), new Vector3(x, 0.28f, z), Quaternion.identity, new Vector3(0.08f, 0.56f, 0.08f), metal, steel);
            // the Talina at her southern berth, beside the pier's end
            var ship = new GameObject("Talina (berthed at the Landing)").transform; ship.SetParent(root, false);
            ship.position = new Vector3(12, ANT_SEA_Y + 2.5f, ANT_SHORE + ANT_PIER - 10);
            MeshKit.Part(ship, MeshKit.Box(), Mats.Solid(new Color(0.9f, 0.88f, 0.82f), 0.2f, 0.5f), new Vector3(0, 0, 0), new Vector3(9, 6, 30));
            MeshKit.Part(ship, MeshKit.Box(), Mats.Solid(new Color(0.18f, 0.42f, 0.5f), 0.2f, 0.5f), new Vector3(0, 4.6f, -3), new Vector3(7, 3.2f, 12));
            MeshKit.Part(ship, MeshKit.Box(), Mats.Glow(0xffc27a, 1.6f), new Vector3(0, 5, -3), new Vector3(7.1f, 0.5f, 11), null, false);
            MeshKit.Part(ship, MeshKit.Cylinder(0.6f, 0.7f, 3.5f, 10), Mats.Solid(new Color(0.75f, 0.2f, 0.15f), 0.3f, 0.4f), new Vector3(0, 7.6f, -6), Vector3.one);
            MeshKit.Part(ship, MeshKit.Box(), Mats.Solid(new Color(0.4f, 0.4f, 0.42f), 0.6f, 0.5f), new Vector3(-5.2f, 2.6f, 10), new Vector3(1.4f, 0.2f, 3.2f));   // the gangway
            Text3D("FERRY · AD-NOSTRA", FERRY_S + new Vector3(0, 3.2f, 3), Quaternion.identity, 0.05f, new Color(0.3f, 0.9f, 1f));   // read walking out along the pier
            batch.Add(MeshKit.Cylinder(0.08f, 0.1f, 3, 6), FERRY_S + new Vector3(-2.4f, 1.5f, 3), Quaternion.identity, Vector3.one, metal, steel);
            // the station: red and orange huts on stilts, a white dome, fuel tanks and the radio mast
            foreach (var (x, z, w, d, colr) in new[] { (-22f, -5162f, 12f, 7f, red), (-24f, -5180f, 10f, 6f, orange), (20f, -5165f, 14f, 7f, orange), (24f, -5184f, 9f, 6f, red), (-6f, -5214f, 16f, 8f, red) })
            {
                var c = new Vector3(x, 0, z);
                Box(c + new Vector3(0, 2.4f, 0), new Vector3(w, 3, d), colr);
                Box(c + new Vector3(0, 4.05f, 0), new Vector3(w + 0.4f, 0.3f, d + 0.4f), white, 0, false);
                foreach (float sx in new[] { -w / 2 + 0.5f, w / 2 - 0.5f }) foreach (float sz in new[] { -d / 2 + 0.5f, d / 2 - 0.5f })
                    batch.Add(MeshKit.Box(), c + new Vector3(sx, 0.45f, sz), Quaternion.identity, new Vector3(0.3f, 0.9f, 0.3f), metal, steel);
                for (float wx = -w / 2 + 1.6f; wx < w / 2 - 1; wx += 2.6f) batch.Add(MeshKit.Box(), c + new Vector3(wx, 2.7f, -d / 2 - 0.02f), Quaternion.identity, new Vector3(1.1f, 0.8f, 0.05f), glowWarm, null, false);
            }
            batch.Add(MeshKit.Sphere(18, 10), new Vector3(30, 0, -5206), Quaternion.identity, new Vector3(13, 9, 13), painted, white);
            Blockers.Circle(new Vector3(30, 0, -5206), 6.3f, 4.5f);
            foreach (float x in new[] { -38f, -33f }) { Cyl(new Vector3(x, 2.2f, -5200), 2.1f, 2.1f, 4.4f, new Color(0.55f, 0.58f, 0.5f), 14, true, metal); }
            var mast = new Vector3(40, 0, -5176);
            Cyl(mast + new Vector3(0, 14, 0), 0.12f, 0.35f, 28, steel, 6, true, metal);
            foreach (float y in new[] { 9f, 18f, 26f }) batch.Add(MeshKit.Box(), mast + new Vector3(0, y, 0), Quaternion.Euler(0, 45, 0), new Vector3(2.4f, 0.08f, 0.08f), metal, steel);
            batch.Add(MeshKit.Sphere(8, 5), mast + new Vector3(0, 28.3f, 0), Quaternion.identity, Vector3.one * 0.5f, glowRed, null, false);
            // lamps along the way up from the pier
            for (int i = 0; i < 5; i++)
            {
                var p = new Vector3(i % 2 == 0 ? -4.5f : 4.5f, 0, ANT_SHORE - 8 - i * 10);
                Cyl(p + new Vector3(0, 2, 0), 0.08f, 0.12f, 4, new Color(0.2f, 0.21f, 0.23f), 8, true, metal);
                batch.Add(MeshKit.Sphere(8, 5), p + new Vector3(0, 4.15f, 0), Quaternion.identity, Vector3.one * 0.3f, glowWarm, null, false);
            }
            Text3D("ICE SHELF LANDING\nANTARCTICA", new Vector3(0, 4.6f, ANT_SHORE - 6), Quaternion.Euler(0, 180, 0), 0.06f, new Color(0.9f, 0.95f, 1f));
            batch.Add(MeshKit.Box(), new Vector3(0, 4.6f, ANT_SHORE - 5.9f), Quaternion.identity, new Vector3(6.6f, 1.9f, 0.1f), painted, new Color(0.1f, 0.13f, 0.17f));
            foreach (float x in new[] { -3.2f, 3.2f }) Cyl(new Vector3(x, 2.3f, ANT_SHORE - 5.9f), 0.08f, 0.08f, 4.6f, steel, 6, true, metal);
            // an expedition's flags marking the way inland
            for (int i = 0; i < 9; i++)
            {
                var p = new Vector3(Mathf.Sin(i * 0.5f) * 14, 0, LANDING.z - 40 - i * 34);
                batch.Add(MeshKit.Cylinder(0.04f, 0.05f, 2.2f, 5), p + new Vector3(0, 1.1f, 0), Quaternion.identity, Vector3.one, painted, new Color(0.15f, 0.15f, 0.15f));
                batch.Add(MeshKit.Box(), p + new Vector3(0.35f, 1.95f, 0), Quaternion.identity, new Vector3(0.7f, 0.42f, 0.02f), painted, orange);
            }
        }

        // ---------------------------------------------------------------- Fort Hawthorne
        void FortHawthorne()
        {
            Color stone = new Color(0.36f, 0.36f, 0.38f), dark = new Color(0.16f, 0.16f, 0.18f), crimson = new Color(0.48f, 0.06f, 0.08f), gold = new Color(0.86f, 0.68f, 0.28f), iron = new Color(0.24f, 0.24f, 0.26f);
            const float R = 40; const int SEGS = 24;
            float gateYaw = Mathf.Atan2(LANDING.x - FORT.x, LANDING.z - FORT.z);   // the gate looks toward the Landing
            for (int i = 0; i < SEGS; i++)
            {
                float a = i * Mathf.PI * 2 / SEGS + Mathf.PI / SEGS;
                if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, gateYaw * Mathf.Rad2Deg)) < 10) continue;   // the gate
                var p = FORT + new Vector3(Mathf.Sin(a) * R, 0, Mathf.Cos(a) * R);
                Box(p + new Vector3(0, 3.5f, 0), new Vector3(2 * R * Mathf.Sin(Mathf.PI / SEGS) + 0.6f, 7, 2.4f), stone * Random.Range(0.92f, 1.05f), a * Mathf.Rad2Deg);
                batch.Add(MeshKit.Box(), p + new Vector3(0, 7.4f, 0), Quaternion.Euler(0, a * Mathf.Rad2Deg, 0), new Vector3(2.4f, 0.8f, 2.6f), painted, stone * 0.85f);   // crenels
            }
            for (int i = 0; i < 4; i++)
            {
                float a = gateYaw + Mathf.PI / 4 + i * Mathf.PI / 2;
                var p = FORT + new Vector3(Mathf.Sin(a) * R, 0, Mathf.Cos(a) * R);
                Cyl(p + new Vector3(0, 5.5f, 0), 3.6f, 4, 11, stone * 0.9f, 12);
                batch.Add(MeshKit.Cone(4.4f, 4.5f, 12), p + new Vector3(0, 13.2f, 0), Quaternion.identity, Vector3.one, painted, dark);
                batch.Add(MeshKit.Box(), p + new Vector3(0, 9, 0), Quaternion.Euler(0, a * Mathf.Rad2Deg, 0), new Vector3(1, 1.4f, 7.3f), glowWarm, null, false);
            }
            // the gatehouse, its name over the arch
            var gate = FORT + new Vector3(Mathf.Sin(gateYaw) * R, 0, Mathf.Cos(gateYaw) * R);
            float gy = gateYaw * Mathf.Rad2Deg;
            foreach (float s in new[] { -1f, 1f })
            {
                var side = gate + Quaternion.Euler(0, gy, 0) * new Vector3(s * 5.2f, 0, 0);
                Box(side + new Vector3(0, 5, 0), new Vector3(3, 10, 3.4f), stone * 0.85f, gy);
            }
            batch.Add(MeshKit.Box(), gate + new Vector3(0, 9.2f, 0), Quaternion.Euler(0, gy, 0), new Vector3(13.4f, 1.6f, 3.4f), painted, stone * 0.8f);
            var outward = Quaternion.Euler(0, gy, 0) * Vector3.forward;
            Text3D("FORT HAWTHORNE", gate + new Vector3(0, 9.2f, 0) + outward * 1.75f, Quaternion.LookRotation(-outward), 0.07f, gold);
            // the keep, its banners and the crest
            var keepC = FORT - outward * 12;
            Box(keepC + new Vector3(0, 6, 0), new Vector3(18, 12, 14), stone * 0.95f, gy);
            batch.Add(MeshKit.Box(), keepC + new Vector3(0, 12.4f, 0), Quaternion.Euler(0, gy, 0), new Vector3(19, 0.8f, 15), painted, dark);
            var face = keepC + outward * 7.06f;
            foreach (float s in new[] { -5.5f, 5.5f })
            {
                var b = face + Quaternion.Euler(0, gy, 0) * new Vector3(s, 6.5f, 0);
                batch.Add(MeshKit.Box(), b, Quaternion.Euler(0, gy, 0), new Vector3(2.6f, 9, 0.08f), painted, crimson);
                batch.Add(MeshKit.Box(), b + outward * 0.03f, Quaternion.Euler(0, gy, 0), new Vector3(0.6f, 9, 0.08f), painted, dark);
            }
            batch.Add(MeshKit.Torus(1.6f, 0.18f, 6, 28), face + new Vector3(0, 8.6f, 0) + outward * 0.1f, Quaternion.LookRotation(outward), Vector3.one, metal, gold);
            batch.Add(MeshKit.Octahedron(), face + new Vector3(0, 8.6f, 0) + outward * 0.15f, Quaternion.LookRotation(outward), new Vector3(0.7f, 1.1f, 0.2f), metal, gold);
            batch.Add(MeshKit.Box(), face + new Vector3(0, 1.9f, 0) + outward * 0.05f, Quaternion.Euler(0, gy, 0), new Vector3(3.2f, 3.8f, 0.1f), painted, new Color(0.08f, 0.08f, 0.09f));   // the door
            // flagpoles flying the old colours, braziers, barracks
            foreach (float s in new[] { -12f, 12f })
            {
                var p = FORT + Quaternion.Euler(0, gy, 0) * new Vector3(s, 0, 8);
                Cyl(p + new Vector3(0, 6, 0), 0.08f, 0.12f, 12, iron, 6, true, metal);
                batch.Add(MeshKit.Box(), p + new Vector3(0, 10.6f, 0) + Quaternion.Euler(0, gy + 90, 0) * new Vector3(1.4f, 0, 0), Quaternion.Euler(0, gy + 90, 0), new Vector3(2.8f, 1.6f, 0.04f), painted, crimson);
                Cyl(p + Quaternion.Euler(0, gy, 0) * new Vector3(0, 0.6f, -4), 0.6f, 0.4f, 1.2f, iron, 10, true, metal);
                batch.Add(MeshKit.Sphere(8, 5), p + Quaternion.Euler(0, gy, 0) * new Vector3(0, 1.45f, -4), Quaternion.identity, new Vector3(0.9f, 0.55f, 0.9f), glowWarm, null, false);
            }
            foreach (float s in new[] { -1f, 1f })
            {
                var p = FORT + Quaternion.Euler(0, gy, 0) * new Vector3(s * 24, 0, -6);
                Box(p + new Vector3(0, 2, 0), new Vector3(6, 4, 14), stone * 0.8f, gy);
                batch.Add(MeshKit.Box(), p + new Vector3(0, 4.15f, 0), Quaternion.Euler(0, gy, 0), new Vector3(6.6f, 0.4f, 14.6f), painted, new Color(0.92f, 0.94f, 0.97f));   // snow on the roofs
            }
            // Thomas Hawthorne, in iron, before his keep
            var st = FORT + outward * 4;
            Cyl(st + new Vector3(0, 0.7f, 0), 1.3f, 1.5f, 1.4f, stone * 0.7f, 8);
            batch.Add(MeshKit.Cylinder(0.32f, 0.45f, 2.1f, 8), st + new Vector3(0, 2.45f, 0), Quaternion.identity, Vector3.one, metal, iron);
            batch.Add(MeshKit.Sphere(10, 7), st + new Vector3(0, 3.75f, 0), Quaternion.identity, Vector3.one * 0.5f, metal, iron);
            batch.Add(MeshKit.Box(), st + new Vector3(0, 3.1f, 0), Quaternion.Euler(0, gy, 0), new Vector3(1.5f, 0.3f, 0.5f), metal, iron);
            Text3D("THOMAS HAWTHORNE\nFOUNDER OF TERRA IMPERIA", st + new Vector3(0, 0.75f, 0) + outward * 1.52f, Quaternion.LookRotation(-outward), 0.02f, gold);
        }

        // ---------------------------------------------------------------- the Black Glacier
        void BlackGlacier()
        {
            for (int i = 0; i < 70; i++)
            {
                var p = FreeSpot(GLACIER, 10, 112, 3);
                float h = Random.Range(3f, 11f), w = Random.Range(1.5f, 4f);
                batch.Add(MeshKit.Octahedron(), p + new Vector3(0, h * 0.4f, 0), Quaternion.Euler(Random.Range(-12f, 12f), Random.Range(0, 360f), Random.Range(-12f, 12f)), new Vector3(w, h, w * 0.8f), iceMat, Color.Lerp(new Color(0.18f, 0.27f, 0.38f), new Color(0.42f, 0.6f, 0.75f), Random.value));
                Blockers.Circle(p, w * 0.6f, h * 0.8f);
            }
            for (int i = 0; i < 18; i++)   // crevasses
            {
                var p = GLACIER + new Vector3(Random.Range(-90f, 90f), 0.02f, Random.Range(-90f, 90f));
                batch.Add(MeshKit.Box(), p, Quaternion.Euler(0, Random.Range(0, 180f), 0), new Vector3(Random.Range(0.6f, 1.4f), 0.04f, Random.Range(10f, 30f)), painted, new Color(0.05f, 0.1f, 0.16f), false);
            }
            // the bunker's mouth, half under the ice, the crest still over its door
            var b = GLACIER + new Vector3(35, 0, -40);
            Box(b + new Vector3(0, 2.5f, 0), new Vector3(16, 5, 10), new Color(0.45f, 0.45f, 0.47f));
            batch.Add(MeshKit.Box(), b + new Vector3(0, 2, -5.02f), Quaternion.identity, new Vector3(4, 4, 0.1f), painted, new Color(0.03f, 0.03f, 0.04f));
            batch.Add(MeshKit.Torus(1, 0.12f, 6, 24), b + new Vector3(0, 4.6f, -5.1f), Quaternion.identity, Vector3.one, metal, new Color(0.6f, 0.48f, 0.22f));
            batch.Add(MeshKit.Sphere(14, 8), b + new Vector3(0, 4.4f, 1), Quaternion.identity, new Vector3(20, 5, 14), snowMat, new Color(0.94f, 0.96f, 1f));
        }

        // ---------------------------------------------------------------- Erebus Caldera
        void ErebusCaldera()
        {
            var basalt = new Color(0.14f, 0.13f, 0.13f);
            for (int i = 0; i < 42; i++)   // a broken ring of black rock, open toward the north-west
            {
                float a = i * Mathf.PI * 2 / 42;
                if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, -40)) < 18) continue;
                var p = EREBUS + new Vector3(Mathf.Sin(a) * 92, 0, Mathf.Cos(a) * 92);
                float s = Random.Range(4f, 9f);
                batch.Add(MeshKit.Icosahedron(), p + new Vector3(0, s * 0.35f, 0), Random.rotation, new Vector3(s * 1.3f, s, s * 1.1f), painted, basalt * Random.Range(0.85f, 1.2f));
                Blockers.Circle(p, s * 0.9f, s);
            }
            for (int i = 0; i < 26; i++)   // cracks of lava
            {
                var p = EREBUS + new Vector3(Random.Range(-60f, 60f), 0.03f, Random.Range(-60f, 60f));
                batch.Add(MeshKit.Box(), p, Quaternion.Euler(0, Random.Range(0, 180f), 0), new Vector3(Random.Range(0.3f, 0.8f), 0.05f, Random.Range(6f, 20f)), glowLava, null, false);
            }
            for (int i = 0; i < 8; i++)   // steaming vents
            {
                var p = FreeSpot(EREBUS, 10, 70, 2);
                Cyl(p + new Vector3(0, 0.6f, 0), 0.8f, 1.6f, 1.2f, basalt * 1.2f, 8);
                batch.Add(MeshKit.Cylinder(0.5f, 0.5f, 0.1f, 8), p + new Vector3(0, 1.22f, 0), Quaternion.identity, Vector3.one, glowLava, null, false);
            }
        }

        // ---------------------------------------------------------------- the open ice: drifts, nunataks, spires, wrecks
        void AntScatter()
        {
            for (int i = 0; i < 260; i++)
            {
                var p = ANT + new Vector3(Random.Range(-1f, 1f) * ANT_BOUND, 0, Random.Range(-1f, 1f) * ANT_BOUND);
                if (!AntClear(p, 6)) continue;
                float r = Random.value;
                if (r < 0.5f)
                {   // a drift
                    float s = Random.Range(3f, 10f);
                    batch.Add(MeshKit.Sphere(12, 6), p, Quaternion.Euler(0, Random.Range(0, 360f), 0), new Vector3(s * 1.8f, s * 0.35f, s), snowMat, new Color(0.95f, 0.97f, 1f), false);
                }
                else if (r < 0.75f)
                {   // a nunatak: rock through the ice
                    float s = Random.Range(2f, 7f);
                    batch.Add(MeshKit.Icosahedron(), p + new Vector3(0, s * 0.2f, 0), Random.rotation, new Vector3(s * 1.4f, s * 0.8f, s), painted, new Color(0.24f, 0.23f, 0.25f) * Random.Range(0.9f, 1.2f));
                    if (s > 2.5f) Blockers.Circle(p, s * 0.85f, s * 0.6f);
                }
                else
                {   // an ice spire
                    float h = Random.Range(3f, 9f), w = Random.Range(0.8f, 2f);
                    batch.Add(MeshKit.Octahedron(), p + new Vector3(0, h * 0.4f, 0), Quaternion.Euler(Random.Range(-8f, 8f), Random.Range(0, 360f), 0), new Vector3(w, h, w), iceMat, new Color(0.7f, 0.86f, 0.97f));
                    Blockers.Circle(p, w * 0.55f, h * 0.8f);
                }
            }
            // the Imperia's wrecks, half buried in the Waste: a tracked carrier, a dropship
            var iron = new Color(0.27f, 0.28f, 0.27f);
            foreach (var p in new[] { WASTE + new Vector3(60, 0, 40), WASTE + new Vector3(-90, 0, -70), WASTE + new Vector3(120, 0, -130) })
            {
                float yaw = Random.Range(0, 360f);
                Box(p + new Vector3(0, 1.2f, 0), new Vector3(4.2f, 2.4f, 8.5f), iron, yaw);
                batch.Add(MeshKit.Box(), p + new Vector3(0, 2.8f, -0.8f), Quaternion.Euler(0, yaw, 0), new Vector3(2.6f, 1.2f, 3.4f), painted, iron * 0.85f);
                batch.Add(MeshKit.Cylinder(0.15f, 0.15f, 4, 6), p + new Vector3(0, 3.2f, 1) + Quaternion.Euler(0, yaw, 0) * new Vector3(0, 0, 2), Quaternion.Euler(90, yaw, 0), Vector3.one, metal, iron * 0.7f);
                batch.Add(MeshKit.Sphere(12, 6), p + new Vector3(0, 0.3f, 0), Quaternion.Euler(0, yaw, 0), new Vector3(7, 1.6f, 11), snowMat, new Color(0.95f, 0.97f, 1f), false);
            }
            var drop = WASTE + new Vector3(-30, 0, 150);
            batch.Add(MeshKit.Cylinder(3.2f, 4.5f, 22, 10), drop + new Vector3(0, 2.2f, 0), Quaternion.Euler(84, 30, 0), Vector3.one, metal, iron);
            batch.Add(MeshKit.Box(), drop + new Vector3(6, 2.4f, 4), Quaternion.Euler(10, 30, 70), new Vector3(12, 0.5f, 4), metal, iron * 0.9f);
            Blockers.Circle(drop, 6, 5);
        }

        bool AntClear(Vector3 p, float pad)
        {
            if (Flat(p - ANT) > ANT_BOUND - 10 || p.z > ANT_SHORE - 12) return false;
            if (Flat(p - LANDING) < 70 + pad || Flat(p - FORT) < 56 + pad || Flat(p - EREBUS) < 100 + pad || Flat(p - GLACIER) < 118 + pad) return false;
            if (Mathf.Abs(p.x - Mathf.Sin((LANDING.z - p.z) / 34 * 0.5f) * 14) < 8 && p.z > LANDING.z - 340 && p.z < LANDING.z) return false;   // the flagged way inland
            return !Blockers.Blocked(p.x, p.z, pad);
        }

        // (the penguins: Penguins.cs)

        // ---------------------------------------------------------------- snow, and the cold light
        ParticleSystem snow;
        public bool viewerSouth;   // the camera is in Antarctica (the light and fog follow it)

        void Snowfall()
        {
            var go = new GameObject("Snowfall"); go.transform.SetParent(root, false);
            snow = go.AddComponent<ParticleSystem>();
            var main = snow.main; main.startLifetime = 7; main.startSpeed = 0; main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            main.maxParticles = 3000; main.simulationSpace = ParticleSystemSimulationSpace.World; main.startColor = new Color(1, 1, 1, 0.85f);
            var em = snow.emission; em.rateOverTime = Quality.tier >= Quality.Tier.High ? 420 : 200;
            var sh = snow.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(70, 1, 70);
            var vel = snow.velocityOverLifetime; vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0.6f, 2.2f); vel.y = new ParticleSystem.MinMaxCurve(-2.2f, -1.2f); vel.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            var noise = snow.noise; noise.enabled = true; noise.strength = 0.5f; noise.frequency = 0.3f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Mats.AddNew(new Color(0.9f, 0.93f, 1f) * 0.8f, Mats.Dot); r.shadowCastingMode = ShadowCastingMode.Off;
            snow.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            go.SetActive(false);
        }

        void UpdateAntarctica(Vector3 cam, float t)
        {
            bool south = South(cam);
            if (south != viewerSouth)
            {   // crossing: the cold light and fog, or the savannah's again
                viewerSouth = south;
                DayCycle.Polar = south ? 1 : 0;
                RenderSettings.fogStartDistance = south ? 45 : 110;
                day?.Update(true);
                if (snow) { snow.gameObject.SetActive(south); if (south) snow.Play(); else snow.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); }
            }
            if (south && snow) snow.transform.position = cam + new Vector3(4, 14, 4);
            UpdatePenguins(cam, t, Time.deltaTime);
        }
    }
}
