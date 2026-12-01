using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace AdNostra
{
    // The game's models, loaded once from StreamingAssets/Models and copied for every character that wears them.
    //   soldier: the Ascendant armour (the player and other Ascendants)
    //   alien:   the Catharsis alien: every Hollowed and its district variants (same 19 bones, plus a tail)
    //   orion:   Orion Mascar, the Governor's father (same 19-bone skeleton, so the same animation drives him)
    //   croxian: Croxian Mascar, Governor of Ad-Nostra (a static model; his scythe is built in code)
    public static class Models
    {
        public static readonly Dictionary<string, string> Files = new Dictionary<string, string>
        {
            { "soldier", "ascendant_soldier.glb" },
            { "alien", "catharsis_alien.glb" },
            { "chompy", "chompy.glb" },
            { "grek", "grek.glb" },
            { "erisian", "erisian.glb" },
            { "chompyf", "chompyf.glb" },
            { "grekf", "grekf.glb" },
            { "erisianf", "erisianf.glb" },
            { "orion", "orion_mascar.glb" },
            { "croxian", "croxian_mascar.glb" },
            { "malia", "malia_mascar.glb" },
            { "nico", "nico.glb" },
            { "james", "james.glb" },
            { "darius", "darius.glb" },
            { "josiah", "josiah.glb" },
            { "tama", "tama.glb" },
            { "tuldran", "tuldran.glb" },
            { "taiman", "taiman.glb" },
        };

        static readonly Dictionary<string, GameObject> protos = new Dictionary<string, GameObject>();
        static readonly Dictionary<string, float> heights = new Dictionary<string, float>();
        static Transform holder;
        public static string error;

        public static bool Has(string id) => protos.ContainsKey(id);

        // loads every model; progress(0..1) after each
        public static IEnumerator LoadAll(System.Action<float, string> progress)
        {
            if (!holder)
            {
                holder = new GameObject("[model prototypes]").transform;
                holder.gameObject.SetActive(false);
                Object.DontDestroyOnLoad(holder.gameObject);
            }
            int i = 0;
            foreach (var kv in Files)
            {
                progress(i / (float)Files.Count, kv.Key);
                if (!protos.ContainsKey(kv.Key))
                {
                    string path = System.IO.Path.Combine(Application.streamingAssetsPath, "Models", kv.Value);
                    string url = path.Contains("://") ? path : new System.Uri(path).AbsoluteUri;   // file:///C:/... on Windows, file:///home/... elsewhere
                    using (var req = UnityWebRequest.Get(url))
                    {
                        yield return req.SendWebRequest();
                        if (req.result != UnityWebRequest.Result.Success)
                        {
                            error = "Could not load " + kv.Value + ": " + req.error;
                            Debug.LogError(error);
                        }
                        else
                        {
                            GameObject go = null;
                            // The named characters' 110k-triangle sculpts are simplified by tier: coarse on Low (about 10k
                            // triangles), finer on Medium and High, and kept whole on Ultra; the shipped low-poly copy takes
                            // over beyond ~20 m whatever the tier. Their textures get one step more resolution than the
                            // world's. The soldier is already light (16k) and kept as is. The Catharsis alien fills whole districts, so it is
                            // always cut down to the soldier's weight (about 8k triangles on Low to 20k on Ultra).
                            bool named = Named(kv.Key);
                            var tier = Quality.tier;
                            var opt = new GlbLoader.Options
                            {
                                maxTexture = named ? (tier == Quality.Tier.Low ? 512 : tier == Quality.Tier.Medium ? 1024 : 2048) : Quality.maxTexture,
                                simplify = kv.Key == "soldier" ? 0
                                    : kv.Key == "alien" ? (tier == Quality.Tier.Low ? 50 : tier == Quality.Tier.Medium ? 60 : tier == Quality.Tier.High ? 75 : 90)
                                    : Race(kv.Key) ? (tier == Quality.Tier.Low ? 60 : tier == Quality.Tier.Medium ? 85 : tier == Quality.Tier.High ? 110 : 140)   // other Ascendants wear them too
                                    : tier == Quality.Tier.Low ? 60 : tier == Quality.Tier.Medium ? 85 : tier == Quality.Tier.High ? 130 : 0,
                            };
                            try { go = GlbLoader.Load(req.downloadHandler.data, kv.Key, opt); }
                            catch (System.Exception ex) { error = kv.Value + ": " + ex.Message; Debug.LogException(ex); }
                            if (go && (kv.Key == "tuldran" || kv.Key == "taiman"))
                            {   // the dragons have no low-poly copy: make one (about 80k triangles down to 15k)
                                foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                                    smr.sharedMesh = MeshKit.Simplify(smr.sharedMesh, 60, 8);
                            }
                            if (go)
                            {
                                go.transform.SetParent(holder, false);
                                var b = Measure(go);
                                heights[kv.Key] = b.size.y;
                                if (kv.Key == "croxian") Weapons.Scythe().SetParent(go.transform, false);
                                if (named) Enhance(go);
                                if (Race(kv.Key))   // Erisian's filled-in back and the shaved chins show only when chosen (Appearance)
                                    foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t.name.EndsWith("_back") || t.name.EndsWith("_shaved")) t.gameObject.SetActive(false);
                                protos[kv.Key] = go;
                            }
                        }
                    }
                }
                i++;
                yield return null;
            }
            // the downloaded .glb files and the uncompressed texture copies are garbage now; give the memory back
            // before the world is built (it matters on 4 GB machines)
            yield return Resources.UnloadUnusedAssets();
            System.GC.Collect();
            progress(1, "done");
        }

        // the playable races' bodies (besides the soldier armour, which is the human's)
        public static bool Race(string id) => id == "chompy" || id == "grek" || id == "erisian" || id == "chompyf" || id == "grekf" || id == "erisianf";

        // the named characters (everyone but the Ascendant armour, the Catharsis alien and the dragons)
        public static bool Named(string id) => id != "soldier" && id != "alien" && id != "tuldran" && id != "taiman";

        // A named character's finish: a soft rim of light around the silhouette so they stand out from the scene (it
        // follows the time of day: warm and bright by day, a faint cool edge at night), the normal maps at full
        // strength, and shadows cast and received.
        static void Enhance(GameObject go)
        {
            var done = new HashSet<Material>();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = true;
                if (r is SkinnedMeshRenderer smr) { smr.quality = SkinQuality.Bone4; smr.updateWhenOffscreen = false; }
                foreach (var m in r.sharedMaterials)
                {
                    if (!m || !done.Add(m) || m.name == "Glow" || m.name == "Solid" || m.name == "Fx" || !m.HasProperty("_Rim")) continue;   // the model's own materials only, not shared ones (his scythe)
                    m.SetFloat("_Rim", 0.55f);
                    m.SetColor("_RimColor", new Color(0.85f, 0.9f, 1f));
                    if (m.GetFloat("_BumpScale") > 0) m.SetFloat("_BumpScale", Mathf.Max(1, m.GetFloat("_BumpScale")));
                }
            }
        }

        static Bounds Measure(GameObject go)
        {
            var b = new Bounds();
            bool first = true;
            foreach (var f in go.GetComponentsInChildren<MeshFilter>(true))
            {
                var mb = f.sharedMesh.bounds;
                var wb = new Bounds(f.transform.TransformPoint(mb.center), Vector3.Scale(mb.size, f.transform.lossyScale));
                if (first) { b = wb; first = false; } else b.Encapsulate(wb);
            }
            foreach (var s in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mb = s.sharedMesh.bounds;
                if (first) { b = mb; first = false; } else b.Encapsulate(mb);
            }
            return b;
        }

        // a fresh copy of a model, or null if it failed to load
        public static GameObject Instance(string id)
        {
            if (!protos.TryGetValue(id, out var p)) return null;
            var go = Object.Instantiate(p);
            go.name = id;
            go.SetActive(true);
            return go;
        }

        // a rigged character with the soldier's skeleton; falls back to a simple stand-in if the model is missing
        public static SoldierRig Rig(string id, string weapon, Color accent, Color? energy = null, Color? tint = null, string[] hold = null)
        {
            var inst = Instance(id) ?? StandIn(id);
            return new SoldierRig(inst, weapon, accent, energy, tint, hold);
        }

        // Croxian Mascar (or his statue) scaled to a height in metres. With stone, his textures give way to the
        // statue's stone but keep the model's normal map.
        public static GameObject Mascar(float height, Material stone = null)
        {
            var inst = Instance("croxian");
            var g = new GameObject("Croxian Mascar");
            if (!inst)
            {
                MeshKit.Part(g.transform, MeshKit.Cylinder(0.3f, 0.35f, height, 10), Mats.Solid(0x3a424e), new Vector3(0, height / 2, 0), Vector3.one);
                return g;
            }
            inst.transform.SetParent(g.transform, false);
            float h = heights.TryGetValue("croxian", out var hh) && hh > 0.01f ? hh : 1.8f;
            inst.transform.localScale = Vector3.one * (height / h);
            if (stone)
            {
                foreach (var r in inst.GetComponentsInChildren<MeshRenderer>())
                {
                    var src = r.sharedMaterial;
                    if (src.name == "Glow") continue;
                    var m = new Material(stone);
                    if (src.HasProperty("_BumpMap") && src.GetFloat("_BumpScale") > 0) { m.SetTexture("_BumpMap", src.GetTexture("_BumpMap")); m.SetFloat("_BumpScale", 1); }
                    r.sharedMaterial = m;
                }
            }
            return g;
        }

        // A model failed to load (a missing StreamingAssets file): build the 19 bones from the soldier's bind pose and
        // hang boxes on them, so the game still runs and the animation is still visible.
        static GameObject StandIn(string id)
        {
            var root = new GameObject(id + " (stand-in)");
            var pos = new Dictionary<string, Vector3>
            {
                { "hips", new Vector3(0, 0.9312f, 0.0291f) }, { "spine", new Vector3(0, 0.194f, 0) }, { "chest", new Vector3(0, 0.2134f, -0.0194f) },
                { "neck", new Vector3(0, 0.2134f, -0.0097f) }, { "head", new Vector3(0, 0.0776f, 0.0388f) },
                { "clavL", new Vector3(-0.0776f, 0.1552f, -0.0097f) }, { "uarmL", new Vector3(-0.2231f, -0.0291f, -0.0194f) }, { "farmL", new Vector3(-0.0543f, -0.3104f, 0.0194f) }, { "handL", new Vector3(-0.0097f, -0.2425f, 0.0873f) },
                { "thighL", new Vector3(-0.1397f, -0.0485f, 0.0097f) }, { "shinL", new Vector3(-0.0446f, -0.3686f, -0.0291f) }, { "footL", new Vector3(-0.0485f, -0.3686f, -0.0291f) },
                { "clavR", new Vector3(0.0776f, 0.1552f, -0.0097f) }, { "uarmR", new Vector3(0.2231f, -0.0291f, -0.0194f) }, { "farmR", new Vector3(0.0543f, -0.3104f, 0.0194f) }, { "handR", new Vector3(0.0097f, -0.2425f, 0.0873f) },
                { "thighR", new Vector3(0.1397f, -0.0485f, 0.0097f) }, { "shinR", new Vector3(0.0446f, -0.3686f, -0.0291f) }, { "footR", new Vector3(0.0485f, -0.3686f, -0.0291f) },
            };
            var parent = new Dictionary<string, string>
            {
                { "hips", null }, { "spine", "hips" }, { "chest", "spine" }, { "neck", "chest" }, { "head", "neck" },
                { "clavL", "chest" }, { "uarmL", "clavL" }, { "farmL", "uarmL" }, { "handL", "farmL" }, { "thighL", "hips" }, { "shinL", "thighL" }, { "footL", "shinL" },
                { "clavR", "chest" }, { "uarmR", "clavR" }, { "farmR", "uarmR" }, { "handR", "farmR" }, { "thighR", "hips" }, { "shinR", "thighR" }, { "footR", "shinR" },
            };
            var t = new Dictionary<string, Transform>();
            foreach (var b in SoldierRig.Bones)
            {
                var go = new GameObject(b);
                t[b] = go.transform;
                go.transform.SetParent(parent[b] == null ? root.transform : t[parent[b]], false);
                go.transform.localPosition = pos[b];
            }
            var mat = Mats.Solid(0x59626e, 0.6f, 0.5f);
            foreach (var b in SoldierRig.Bones)
            {
                Vector3 size = b == "head" ? new Vector3(0.22f, 0.26f, 0.24f) : b == "chest" ? new Vector3(0.42f, 0.3f, 0.24f) : b == "hips" ? new Vector3(0.34f, 0.16f, 0.2f) : new Vector3(0.1f, 0.3f, 0.1f);
                Vector3 off = b.StartsWith("uarm") || b.StartsWith("farm") || b.StartsWith("thigh") || b.StartsWith("shin") ? new Vector3(0, -0.17f, 0) : Vector3.zero;
                if (b.StartsWith("hand") || b.StartsWith("foot") || b.StartsWith("clav") || b == "neck" || b == "spine") continue;
                MeshKit.Part(t[b], MeshKit.Box(), mat, off, size);
            }
            return root;
        }
    }
}
