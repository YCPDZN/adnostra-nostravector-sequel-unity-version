using System.Collections.Generic;
using UnityEngine;

namespace AdNostra
{
    // What you can gather: rocks, trees and wrecks out in the districts, the better resources further from the plaza.
    // (The browser's Scorched Veld is Tuldran's scorched outskirts here; its Echo Plains, the western plains; its
    // parks, the ground round your Homestead.)
    public class GatherNode
    {
        public Crafting.Node N; public Vector3 pos; public GameObject full, gone; public int uses; public float down;
    }

    public class TramStop { public string id, name; public Vector3 pos; }

    public class Places
    {
        public readonly List<GatherNode> nodes = new List<GatherNode>();
        public readonly List<TramStop> trams = new List<TramStop>();
        public Texture2D mapTex;
        public const float MAP_HALF = 580; public static readonly Vector3 MAP_C = new Vector3(0, 0, 140);
        readonly World W; readonly Transform root;

        public Places(World w)
        {
            W = w;
            root = new GameObject("Places").transform; root.SetParent(w.root, false);
            HomesteadPlot();
            TramStops();
            SpawnNodes();
        }

        // ---------------------------------------------------------------- gathering
        Vector3? NodeSpot(string where)
        {
            for (int k = 0; k < 40; k++)
            {
                Vector3 p;
                switch (where)
                {
                    case "ashen": { var L = Dragon.LAIRS[0]; float a = Random.Range(0, Mathf.PI * 2), r = Random.Range(Dragon.LAIR_R + 8, Dragon.LAIR_R + 30); p = L.c + new Vector3(Mathf.Sin(a) * r, 0, Mathf.Cos(a) * r); break; }
                    case "echo": p = new Vector3(Random.Range(-165f, -80f), 0, Random.Range(95f, 300f)); break;
                    case "parks": p = Homestead.Centre + new Vector3(Random.Range(-30f, 30f), 0, Random.Range(-30f, 30f)); if (Homestead.InArea(p, 3)) continue; break;
                    case "rail": p = W.FreeSpot(World.RAIL, 8, 58, 2.2f); break;
                    default: p = W.ZonePoint(where); break;
                }
                if (Blockers.Blocked(p.x, p.z, 2.2f) || nodes.Exists(n => (n.pos - p).sqrMagnitude < 16)) continue;
                return p;
            }
            return null;
        }

        void SpawnNodes()
        {
            foreach (var N in Crafting.NODES)
                foreach (var (where, n) in N.where)
                    for (int i = 0; i < n; i++)
                    {
                        var p = NodeSpot(where); if (!p.HasValue) continue;
                        var g = new GameObject(N.name); g.transform.SetParent(root, false);
                        g.transform.position = p.Value; g.transform.rotation = Quaternion.Euler(0, Random.Range(0, 360f), 0);
                        var full = new GameObject("full"); full.transform.SetParent(g.transform, false);
                        var gone = new GameObject("gone"); gone.transform.SetParent(g.transform, false); gone.SetActive(false);
                        NodeMesh(N.id, full.transform, gone.transform);
                        MeshKit.Merge(full.transform); MeshKit.Merge(gone.transform);
                        float r = N.id == "baobab" ? 2.6f : N.skill == "woodcutting" ? 0.8f : 1.6f;
                        Blockers.Circle(p.Value, r * 0.7f, 3);
                        nodes.Add(new GatherNode { N = N, pos = p.Value, full = full, gone = gone, uses = Random.Range(N.u0, N.u1 + 1) });
                    }
        }

        static void Rock(Transform t, Material m, float s, Vector3 off = default)
        {
            MeshKit.Part(t, MeshKit.Icosahedron(), m, off + new Vector3(0, s * 0.45f, 0), new Vector3(s * 1.2f, s * 0.8f, s), Quaternion.Euler(Random.Range(-17f, 17f), Random.Range(0, 360f), Random.Range(-17f, 17f)));
        }

        static void NodeMesh(string type, Transform full, Transform gone)
        {
            Material M(Color c, float metal = 0, float sm = 0.2f) => Mats.Solid(c, metal, sm);
            switch (type)
            {
                case "sandstone": Rock(full, M(new Color(0.78f, 0.64f, 0.45f)), 1.3f); Rock(full, M(new Color(0.78f, 0.64f, 0.45f)), 0.7f, new Vector3(1, 0.3f, 0.4f)); Rock(gone, M(new Color(0.6f, 0.48f, 0.32f)), 0.6f); break;
                case "iron":
                case "carax":
                    {
                        bool c = type == "carax";
                        Rock(full, M(c ? new Color(0.23f, 0.25f, 0.28f) : new Color(0.35f, 0.29f, 0.27f)), c ? 1.4f : 1.3f);
                        var sp = c ? Mats.Glow(0x5fd8e8, 2.2f) : M(new Color(0.69f, 0.38f, 0.23f), 0.2f, 0.4f);
                        for (int k = 0; k < 7; k++) { float a = Random.Range(0, 6.28f); MeshKit.Part(full, MeshKit.Octahedron(), sp, new Vector3(Mathf.Cos(a) * 1.1f, Random.Range(0.5f, 1.3f), Mathf.Sin(a) * 1.1f), Vector3.one * Random.Range(0.15f, 0.28f)); }
                        Rock(gone, M(new Color(0.3f, 0.27f, 0.26f)), 0.6f);
                        break;
                    }
                case "crystal":
                    Rock(full, M(new Color(0.16f, 0.12f, 0.13f)), 1.2f);
                    for (int k = 0; k < 5; k++) MeshKit.Part(full, MeshKit.Octahedron(), Mats.Glow(0xff2b4a, 2.4f), new Vector3(Random.Range(-0.6f, 0.6f), 1.2f, Random.Range(-0.6f, 0.6f)), new Vector3(0.25f, Random.Range(0.8f, 1.4f), 0.25f), Quaternion.Euler(Random.Range(-20f, 20f), 0, Random.Range(-20f, 20f)));
                    Rock(gone, M(new Color(0.16f, 0.12f, 0.13f)), 0.6f);
                    break;
                case "acacia":
                case "ironwood":
                    {
                        bool a = type == "acacia";
                        var bark = M(a ? new Color(0.35f, 0.25f, 0.19f) : new Color(0.11f, 0.08f, 0.07f)); var leaf = M(a ? new Color(0.36f, 0.42f, 0.17f) : new Color(0.42f, 0.11f, 0.12f));
                        MeshKit.Part(full, MeshKit.Cylinder(0.2f, 0.24f, 3.4f, 7), bark, new Vector3(0, 1.7f, 0), Vector3.one);
                        for (int k = 0; k < 3; k++) { float r = Random.Range(1.6f, 2.2f); MeshKit.Part(full, MeshKit.Icosahedron(), leaf, new Vector3(Random.Range(-1f, 1f), 3.5f + Random.Range(-0.2f, 0.3f), Random.Range(-1f, 1f)), new Vector3(r, r * 0.25f, r)); }
                        MeshKit.Part(gone, MeshKit.Cylinder(0.3f, 0.35f, 0.5f, 7), bark, new Vector3(0, 0.25f, 0), Vector3.one);
                        break;
                    }
                case "baobab":
                    {
                        var bark = M(new Color(0.49f, 0.4f, 0.31f));
                        MeshKit.Part(full, MeshKit.Cylinder(1.0f, 1.3f, 6, 12), bark, new Vector3(0, 3, 0), Vector3.one);
                        for (int k = 0; k < 5; k++) { var q = Quaternion.Euler(Random.Range(35f, 60f), k * 72, 0); MeshKit.Part(full, MeshKit.Cylinder(0.1f, 0.25f, 2.2f, 6), bark, new Vector3(0, 6, 0) + q * new Vector3(0, 1.1f, 0), Vector3.one, q); }
                        MeshKit.Part(gone, MeshKit.Cylinder(1.2f, 1.3f, 0.8f, 12), bark, new Vector3(0, 0.4f, 0), Vector3.one);
                        break;
                    }
                case "scrap":
                    {
                        var m = M(new Color(0.42f, 0.35f, 0.31f), 0.5f, 0.4f);
                        for (int k = 0; k < 6; k++) MeshKit.Part(full, MeshKit.Box(), m, new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(0.2f, 0.8f), Random.Range(-0.8f, 0.8f)), new Vector3(Random.Range(0.5f, 1.2f), Random.Range(0.2f, 0.6f), Random.Range(0.4f, 1f)), Quaternion.Euler(Random.Range(-30f, 30f), Random.Range(0, 180f), Random.Range(-30f, 30f)));
                        MeshKit.Part(gone, MeshKit.Box(), m, new Vector3(0, 0.15f, 0), new Vector3(0.8f, 0.3f, 0.6f));
                        break;
                    }
                case "circuit":
                    {
                        var m = M(new Color(0.16f, 0.18f, 0.2f), 0.4f, 0.4f);
                        MeshKit.Part(full, MeshKit.Box(), m, new Vector3(0, 0.5f, 0), new Vector3(1.4f, 1, 0.9f));
                        MeshKit.Part(full, MeshKit.Box(), Mats.Glow(0x6dff9a, 1.8f), new Vector3(0, 0.7f, 0.46f), new Vector3(1, 0.5f, 0.05f));
                        MeshKit.Part(full, MeshKit.Box(), m, new Vector3(0.8f, 0.8f, 0), new Vector3(0.3f, 1.6f, 0.3f));
                        MeshKit.Part(gone, MeshKit.Box(), m, new Vector3(0, 0.2f, 0), new Vector3(1.2f, 0.4f, 0.8f));
                        break;
                    }
                default:   // a hull fragment from the beacon-ship
                    {
                        var m = M(new Color(0.1f, 0.08f, 0.09f), 0.7f, 0.6f);
                        MeshKit.Part(full, MeshKit.Octahedron(), m, new Vector3(0, 1, 0), new Vector3(0.9f, 2.2f, 0.6f), Quaternion.Euler(0, 0, 28));
                        MeshKit.Part(full, MeshKit.Box(), Mats.Glow(0xff2b4a, 2), new Vector3(0.2f, 1.1f, 0), new Vector3(0.08f, 1.8f, 0.62f), Quaternion.Euler(0, 0, 28));
                        MeshKit.Part(gone, MeshKit.Octahedron(), m, new Vector3(0, 0.3f, 0), new Vector3(0.6f, 0.6f, 0.4f));
                        break;
                    }
            }
        }

        public void Update(float dt)
        {
            foreach (var n in nodes)
                if (n.down > 0 && (n.down -= dt) <= 0) { n.uses = Random.Range(n.N.u0, n.N.u1 + 1); n.full.SetActive(true); n.gone.SetActive(false); }
        }

        // ---------------------------------------------------------------- the Homestead plot
        void HomesteadPlot()
        {
            var c = Homestead.Centre;
            MeshKit.Part(root, MeshKit.Box(), Mats.Solid(new Color(0.6f, 0.53f, 0.4f), 0, 0.1f), c + new Vector3(0, 0.02f, 0), new Vector3(Homestead.N, 0.04f, Homestead.N), null, false);
            var post = Mats.Solid(new Color(0.17f, 0.2f, 0.23f), 0.7f, 0.6f); var cyan = Mats.Glow(0x3ee6ff, 2.4f);
            foreach (var (x, z) in new[] { (0f, 0f), (Homestead.N, 0f), (0f, Homestead.N), (Homestead.N, Homestead.N) })
            {
                var p = Homestead.ORIGIN + new Vector3(x, 0, z);
                MeshKit.Part(root, MeshKit.Box(), post, p + new Vector3(0, 0.8f, 0), new Vector3(0.4f, 1.6f, 0.4f));
                MeshKit.Part(root, MeshKit.Box(), cyan, p + new Vector3(0, 1.65f, 0), new Vector3(0.5f, 0.15f, 0.5f), null, false);
                Blockers.Circle(p, 0.35f, 1.7f);
            }
            var sign = Homestead.ORIGIN + new Vector3(Homestead.N + 1.5f, 0, Homestead.N / 2f);
            MeshKit.Part(root, MeshKit.Box(), post, sign + new Vector3(0, 1.1f, 0), new Vector3(0.2f, 2.2f, 0.2f));
            MeshKit.Part(root, MeshKit.Box(), Mats.Solid(new Color(0.04f, 0.07f, 0.09f), 0, 0.3f), sign + new Vector3(0, 2.3f, 0), new Vector3(0.1f, 1, 3.2f), null, false);
            W.Label("HOMESTEAD\nPRESS H TO BUILD", sign + new Vector3(0.07f, 2.3f, 0), Quaternion.Euler(0, -90, 0), 0.045f, new Color(0.3f, 0.9f, 1f));
            Blockers.Circle(sign, 0.3f, 2.5f);
        }

        // ---------------------------------------------------------------- the Concord tram
        void TramStops()
        {
            var list = new (string id, string name, Vector3 p)[]
            {
                ("concordia", "Concordia Plaza", new Vector3(-14, 0, -30)),
                ("market", "Lantern Market", new Vector3(14, 0, 84)),
                ("reservoir", "The Dry Reservoir", World.RESV + new Vector3(-14, 0, -70)),
                ("tenements", "Ashfall Tenements", World.TENE + new Vector3(70, 0, 14)),
                ("rail", "Sunken Rail Yards", World.RAIL + new Vector3(-70, 0, 14)),
                ("crater", "The Crater", World.CRATER + new Vector3(-14, 0, -92)),
                ("harbour", "The Harbour", World.HARBOUR + new Vector3(-14, 0, 26)),
                ("homestead", "Homestead", Homestead.ORIGIN + new Vector3(Homestead.N + 6, 0, Homestead.N + 4)),
                ("tuldran", "Tuldran's Roost", Dragon.LAIRS[0].c + new Vector3(Dragon.LAIR_R + 16, 0, 12)),
                ("taiman", "Taiman's Dune", Dragon.LAIRS[1].c + new Vector3(-Dragon.LAIR_R - 16, 0, 12)),
            };
            var all = new List<(string id, string name, Vector3 p)>(list);
            foreach (var s in City.STOPS) all.Add(s);   // and out in the new wards
            var frame = Mats.Solid(new Color(0.17f, 0.2f, 0.23f), 0.7f, 0.6f); var glass = Mats.AddNew(new Color(0.4f, 0.8f, 1f, 0.18f)); var cyan = Mats.Glow(0x3ee6ff, 2.2f);
            foreach (var (id, name, p0) in all)
            {
                var p = p0;
                for (int i = 0; i < 10 && Blockers.Blocked(p.x, p.z, 2.5f); i++) p += new Vector3(Random.Range(-4f, 4f), 0, Random.Range(-4f, 4f));
                var g = new GameObject("Tram stop · " + name).transform; g.SetParent(root, false); g.position = p;
                foreach (float x in new[] { -1.6f, 1.6f }) MeshKit.Part(g, MeshKit.Box(), frame, new Vector3(x, 1.4f, -0.6f), new Vector3(0.15f, 2.8f, 0.15f));
                MeshKit.Part(g, MeshKit.Box(), frame, new Vector3(0, 2.85f, 0), new Vector3(3.8f, 0.12f, 1.8f));
                MeshKit.Part(g, MeshKit.Box(), cyan, new Vector3(0, 2.76f, 0.88f), new Vector3(3.8f, 0.06f, 0.06f), null, false);
                MeshKit.Part(g, MeshKit.Box(), glass, new Vector3(0, 1.4f, -0.7f), new Vector3(3.2f, 2.4f, 0.05f), null, false);
                MeshKit.Part(g, MeshKit.Box(), frame, new Vector3(0, 0.45f, -0.35f), new Vector3(2.6f, 0.1f, 0.5f));
                MeshKit.Part(g, MeshKit.Box(), Mats.Solid(new Color(0.04f, 0.07f, 0.09f), 0, 0.3f), new Vector3(0, 3.35f, 0), new Vector3(3.4f, 0.7f, 0.1f), null, false);
                W.Label("TRAM · " + name.ToUpperInvariant(), p + new Vector3(0, 3.35f, -0.07f), Quaternion.identity, 0.035f, new Color(0.3f, 0.9f, 1f));
                W.Label("TRAM · " + name.ToUpperInvariant(), p + new Vector3(0, 3.35f, 0.07f), Quaternion.Euler(0, 180, 0), 0.035f, new Color(0.3f, 0.9f, 1f));
                Blockers.Box(p + new Vector3(0, 0, -0.6f), 3.6f, 0.4f, 0, 2.8f);
                MeshKit.Merge(g);
                trams.Add(new TramStop { id = id, name = name, pos = p });
            }
        }

        // ---------------------------------------------------------------- the map: the world seen from above, once
        // Two pictures: Ad-Nostra and its savannah, and Antarctica across the sea (MapTexAt and MapUV pick the one for
        // where you are).
        public Texture2D antMapTex;
        public const float ANT_MAP_HALF = 960;

        public void RenderMap(Camera like)
        {
            mapTex = RenderTop(MAP_C, MAP_HALF, "Ad-Nostra map", new Color(0.12f, 0.3f, 0.36f));
            antMapTex = RenderTop(World.ANT, ANT_MAP_HALF, "Antarctica map", new Color(0.1f, 0.2f, 0.28f));
        }

        public Texture2D MapTexAt(Vector3 p) => World.South(p) ? antMapTex : mapTex;
        public static float MapHalfAt(Vector3 p) => World.South(p) ? ANT_MAP_HALF : MAP_HALF;

        Texture2D RenderTop(Vector3 centre, float half, string name, Color water)
        {
            var go = new GameObject("map camera"); var cam = go.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = half; cam.aspect = 1;
            cam.cullingMask = ~(1 << TitleStage.LAYER);
            go.transform.position = centre + Vector3.up * 700; go.transform.rotation = Quaternion.Euler(90, 0, 0);
            cam.nearClipPlane = 1; cam.farClipPlane = 1400; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = water;
            cam.allowHDR = false; cam.allowMSAA = false;
            bool fog = RenderSettings.fog; RenderSettings.fog = false;
            W.city?.ShowAll();   // the whole city, not just the cells near the camera
            float sd = QualitySettings.shadowDistance; QualitySettings.shadowDistance = 0;
            // glows, light beams, effects and creatures smear into blobs seen from straight above: leave them out
            var hidden = new List<Renderer>();
            foreach (var rd in Object.FindObjectsByType<Renderer>())
                if (rd.enabled && rd.gameObject.activeInHierarchy && Glowing(rd)) { rd.enabled = false; hidden.Add(rd); }
            var rt = RenderTexture.GetTemporary(1024, 1024, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt; cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(1024, 1024, TextureFormat.RGB24, true) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            tex.ReadPixels(new Rect(0, 0, 1024, 1024), 0, 0);
            RenderTexture.active = prev; cam.targetTexture = null; RenderTexture.ReleaseTemporary(rt);
            foreach (var rd in hidden) if (rd) rd.enabled = true;
            RenderSettings.fog = fog; QualitySettings.shadowDistance = sd;
            Object.Destroy(go);
            Stylise(tex, half);
            tex.Apply(true, true);
            return tex;
        }

        static bool Glowing(Renderer rd)
        {
            if (rd is ParticleSystemRenderer || rd is TrailRenderer || rd is LineRenderer || rd is SkinnedMeshRenderer) return true;
            foreach (var m in rd.sharedMaterials)
            {
                if (!m) continue;
                if (m.name.StartsWith("City")) continue;   // the city's facades: their windows glow, the walls don't
                if (m.shader == Mats.Additive || m.name == "Glow" || m.name == "Fx") return true;
                if (m.shader.name.Contains("Particle") || m.shader.name.Contains("Additive")) return true;
                if (m.HasProperty("_EmissionColor")) { var e = m.GetColor("_EmissionColor"); if (Mathf.Max(e.r, Mathf.Max(e.g, e.b)) > 0.4f) return true; }
            }
            return false;
        }

        // a painted-map finish over the aerial view: softened and gently graded toward warm parchment, contrast
        // lifted a little, a faint 100 m grid, and the edges darkening into the frame
        static void Stylise(Texture2D t, float half)
        {
            int n = t.width; var px = t.GetPixels32();
            var paper = new Color(0.93f, 0.86f, 0.70f);
            float metre = (half * 2) / n;
            var o = new Color32[px.Length];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    // a light 3x3 blur takes the speckle out of grass and small props
                    float r = 0, g = 0, b = 0;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int sx = Mathf.Clamp(x + dx, 0, n - 1), sy = Mathf.Clamp(y + dy, 0, n - 1);
                            var p = px[sy * n + sx]; float w = dx == 0 && dy == 0 ? 4 : dx == 0 || dy == 0 ? 2 : 1;
                            r += p.r * w; g += p.g * w; b += p.b * w;
                        }
                    var c = new Color(r / 4080f, g / 4080f, b / 4080f);
                    float l = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                    c = Color.Lerp(new Color(l, l, l), c, 0.78f);                 // a touch less saturated
                    c = Color.Lerp(c, new Color(c.r * paper.r, c.g * paper.g, c.b * paper.b) * 1.08f, 0.35f);
                    c.r = (c.r - 0.5f) * 1.12f + 0.52f; c.g = (c.g - 0.5f) * 1.12f + 0.51f; c.b = (c.b - 0.5f) * 1.12f + 0.49f;
                    // the grid: thin lines every 100 m
                    float wx = (x + 0.5f) * metre, wy = (y + 0.5f) * metre;
                    float gx = Mathf.Abs(Mathf.Repeat(wx, 100) - 50), gy = Mathf.Abs(Mathf.Repeat(wy, 100) - 50);
                    if (gx > 50 - metre * 0.6f || gy > 50 - metre * 0.6f) c = Color.Lerp(c, new Color(0.15f, 0.12f, 0.08f), 0.12f);
                    // vignette
                    float u = (x + 0.5f) / n - 0.5f, v = (y + 0.5f) / n - 0.5f, d = Mathf.Sqrt(u * u + v * v);
                    c *= Mathf.Lerp(1, 0.62f, Mathf.SmoothStep(0, 1, Mathf.Clamp01((d - 0.32f) / 0.4f)));
                    o[y * n + x] = new Color32((byte)(Mathf.Clamp01(c.r) * 255), (byte)(Mathf.Clamp01(c.g) * 255), (byte)(Mathf.Clamp01(c.b) * 255), 255);
                }
            t.SetPixels32(o);
        }

        // world position to map UV (0..1, v up)
        public static Vector2 MapUV(Vector3 p)
        {
            if (World.South(p)) return new Vector2((p.x - World.ANT.x) / (ANT_MAP_HALF * 2) + 0.5f, (p.z - World.ANT.z) / (ANT_MAP_HALF * 2) + 0.5f);
            return new Vector2((p.x - MAP_C.x) / (MAP_HALF * 2) + 0.5f, (p.z - MAP_C.z) / (MAP_HALF * 2) + 0.5f);
        }
    }
}
