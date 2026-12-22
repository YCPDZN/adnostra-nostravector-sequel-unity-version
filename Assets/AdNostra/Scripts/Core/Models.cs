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
    //   ines:    Ines Alvarez, the Governor's aunt (her sculpt rigged onto the 19-bone skeleton like the others)
    //   traveller: the Traveller, from NOSTRA TACTICS 2's assets/traveller.js (11.7k triangles, so no _lod copy is
    //            needed): rigged onto the 19-bone skeleton, his war hammer part of the model and bound to his right hand
    //   augustus: Augustus Mentar, President of the Human Federation of Sol (his sculpt rigged onto the 19-bone skeleton
    //            like the others, with four more bones down his cape: see CapeChain)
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
            { "ines", "ines.glb" },
            { "traveller", "traveller.glb" },
            { "augustus", "augustus.glb" },
            { "tuldran", "tuldran.glb" },
            { "taiman", "taiman.glb" },
        };

        static readonly Dictionary<string, GameObject> protos = new Dictionary<string, GameObject>();
        static readonly Dictionary<string, float> heights = new Dictionary<string, float>();
        static Transform holder;
        public static string error;

        public static bool Has(string id) => protos.ContainsKey(id);

        // Loading is split so the title screen comes up quickly: Load(first) fetches only what the title and the
        // world's build need (the soldier, Croxian, today's deputy); LoadRest() fetches everything else in the
        // background while you're on the title screen. Entering the world waits for AllLoaded (Game.EnterWorld).
        // The files are requested a few at a time ahead of the one being built, so reading (or, in a browser,
        // downloading) the next ones overlaps building this one.
        static readonly HashSet<string> attempted = new HashSet<string>();   // built, or failed: either way, done
        public static bool AllLoaded { get; private set; }
        public static float Progress => attempted.Count / (float)Files.Count;
        public static string Current { get; private set; } = "";
        const int AHEAD = 4;   // files held in memory at once (they are 2-8 MB each)

        // the order the rest are loaded in: the playable bodies first (the Ascendant maker shows them), then the
        // Hollowed, the Legends and the dragons
        static readonly string[] ORDER = { "soldier", "croxian", "chompy", "grek", "erisian", "chompyf", "grekf", "erisianf", "alien", "orion", "malia", "darius", "nico", "james", "josiah", "tama", "ines", "traveller", "augustus", "tuldran", "taiman" };

        public static IEnumerator Load(IList<string> ids, System.Action<float, string> progress = null)
        {
            if (!holder)
            {
                holder = new GameObject("[model prototypes]").transform;
                holder.gameObject.SetActive(false);
                Object.DontDestroyOnLoad(holder.gameObject);
            }
            var queue = new List<string>();
            foreach (var id in ids) if (Files.ContainsKey(id) && !attempted.Contains(id) && !queue.Contains(id)) queue.Add(id);
            var reqs = new Dictionary<string, UnityWebRequest>();
            int next = 0;
            for (int i = 0; i < queue.Count; i++)
            {
                while (reqs.Count < AHEAD && next < queue.Count)
                {   // keep the next few files on their way
                    string nid = queue[next++];
                    string path = System.IO.Path.Combine(Application.streamingAssetsPath, "Models", Files[nid]);
                    string url = path.Contains("://") ? path : new System.Uri(path).AbsoluteUri;   // file:///C:/... on Windows, file:///home/... elsewhere
                    var r = UnityWebRequest.Get(url); r.SendWebRequest(); reqs[nid] = r;
                }
                string id = queue[i];
                Current = id;
                progress?.Invoke(i / (float)queue.Count, id);
                var req = reqs[id];
                while (!req.isDone) yield return null;
                if (!attempted.Contains(id))   // (LoadRest and an urgent Load may overlap)
                {
                    if (req.result != UnityWebRequest.Result.Success)
                    {
                        error = "Could not load " + Files[id] + ": " + req.error;
                        Debug.LogError(error);
                    }
                    else Build(id, req.downloadHandler.data);
                    attempted.Add(id);
                }
                req.Dispose(); reqs.Remove(id);
                yield return null;
            }
            progress?.Invoke(1, "done");
        }

        // everything not loaded yet, in ORDER; then the memory the files used is given back
        public static IEnumerator LoadRest(System.Action<float, string> progress = null)
        {
            var all = new List<string>(ORDER);
            foreach (var k in Files.Keys) if (!all.Contains(k)) all.Add(k);
            yield return Load(all, progress);
            // the downloaded .glb files and the uncompressed texture copies are garbage now (it matters on 4 GB machines)
            yield return Resources.UnloadUnusedAssets();
            System.GC.Collect();
            AllLoaded = true; Current = "";
        }

        // the old single step: everything, before going on
        public static IEnumerator LoadAll(System.Action<float, string> progress) { yield return LoadRest(progress); }

        static void Build(string key, byte[] data)
        {
            var kv = new KeyValuePair<string, string>(key, Files[key]);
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
            try { go = GlbLoader.Load(data, kv.Key, opt); }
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
            var rig = new SoldierRig(inst, weapon, accent, energy, tint, hold);
            TitleGestures.CrossFor(id, rig);
            CapeChain(rig);
            return rig;
        }

        // A cape with bones of its own in the model (cape0, cape1 ... down from the chest: Augustus Mentar's) hangs, lifts
        // behind him as he runs and flutters, by the same CapeSway as the Ascendants' cloth capes.
        static void CapeChain(SoldierRig rig)
        {
            var byName = new Dictionary<string, Transform>();
            foreach (var t in rig.model.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("cape")) byName[t.name] = t;
            var chain = new List<Transform>();
            while (byName.TryGetValue("cape" + chain.Count, out var b)) chain.Add(b);
            if (chain.Count == 0) return;
            var sway = chain[0].gameObject.AddComponent<CapeSway>();
            sway.bones = chain.ToArray(); sway.body = rig.group.transform;
        }

        // ---------------------------------------------------------------- Croxian, rigged
        // His sculpt has no skeleton, so here he is given one: the soldier's 19 bones placed on his own joints, and
        // every vertex weighted to them by where it lies (the trunk by height, the arms and legs by distance to their
        // bones, the cape kept with the trunk). Then the same SoldierRig drives him as everyone else, and his scythe
        // rides in his right fist. Built once (about 140k vertices) and copied after that. Joints in his model's
        // units, three.js space (right side at -x), as measured from the sculpt.
        static readonly Dictionary<string, Vector3> CROX_J = new Dictionary<string, Vector3>
        {
            { "hips", new Vector3(0, 0.47f, 0) }, { "spine", new Vector3(0, 0.56f, 0) }, { "chest", new Vector3(0, 0.65f, 0) },
            { "neck", new Vector3(0, 0.775f, 0) }, { "head", new Vector3(0, 0.815f, 0.01f) },
            { "clavR", new Vector3(-0.04f, 0.735f, 0) }, { "uarmR", new Vector3(-0.165f, 0.705f, 0) }, { "farmR", new Vector3(-0.195f, 0.578f, -0.005f) },
            { "handR", new Vector3(-0.2f, 0.49f, 0.02f) }, { "thighR", new Vector3(-0.075f, 0.445f, 0) }, { "shinR", new Vector3(-0.09f, 0.255f, 0.005f) },
            { "footR", new Vector3(-0.105f, 0.07f, -0.01f) },
        };
        static readonly Dictionary<string, string> BONE_PARENT = new Dictionary<string, string>
        {
            { "hips", null }, { "spine", "hips" }, { "chest", "spine" }, { "neck", "chest" }, { "head", "neck" },
            { "clavL", "chest" }, { "uarmL", "clavL" }, { "farmL", "uarmL" }, { "handL", "farmL" }, { "thighL", "hips" }, { "shinL", "thighL" }, { "footL", "shinL" },
            { "clavR", "chest" }, { "uarmR", "clavR" }, { "farmR", "uarmR" }, { "handR", "farmR" }, { "thighR", "hips" }, { "shinR", "thighR" }, { "footR", "shinR" },
        };
        public const float RIG_HEIGHT = 1.9f;   // the rig's numbers (crouch depth...) are for a body this tall
        static Mesh croxMesh;

        static Vector3 CJ(string b)
        {
            if (CROX_J.TryGetValue(b, out var v)) return v;
            var r = CROX_J[b.Substring(0, b.Length - 1) + "R"]; return new Vector3(-r.x, r.y, r.z);
        }

        static float Sm(float a, float b, float v) { float t = Mathf.Clamp01((v - a) / (b - a)); return t * t * (3 - 2 * t); }

        static float SegDist(Vector3 p, Vector3 a, Vector3 b)
        {
            var d = b - a; float t = Mathf.Clamp01(Vector3.Dot(p - a, d) / d.sqrMagnitude);
            return (p - (a + d * t)).magnitude;
        }

        // the weights of one vertex (three.js space, model units) over SoldierRig.Bones
        class Limb { public int[] bone = new int[3]; public Vector3[] a = new Vector3[3], b = new Vector3[3]; }
        static Limb[] limbs;   // per side (R, L): the leg, then the arm
        static int iHips, iSpine, iChest, iNeck, iHead; static readonly int[] iClav = new int[2];

        static Limb MakeLimb(string a, string b, string c)
        {
            var l = new Limb(); var n = new[] { a, b, c };
            for (int i = 0; i < 3; i++)
            {
                l.bone[i] = System.Array.IndexOf(SoldierRig.Bones, n[i]);
                l.a[i] = CJ(n[i]);
                l.b[i] = i < 2 ? CJ(n[i + 1]) : n[i].StartsWith("hand") ? l.a[i] + new Vector3(0, -0.07f, 0.045f) : l.a[i] + new Vector3(0, -0.06f, 0.1f);
            }
            return l;
        }

        static void CroxWeights(Vector3 p, float[] W, float[] aw)
        {
            if (limbs == null)
            {
                limbs = new[] { MakeLimb("thighR", "shinR", "footR"), MakeLimb("uarmR", "farmR", "handR"), MakeLimb("thighL", "shinL", "footL"), MakeLimb("uarmL", "farmL", "handL") };
                int B(string n) => System.Array.IndexOf(SoldierRig.Bones, n);
                iHips = B("hips"); iSpine = B("spine"); iChest = B("chest"); iNeck = B("neck"); iHead = B("head"); iClav[0] = B("clavR"); iClav[1] = B("clavL");
            }
            System.Array.Clear(W, 0, W.Length);
            float x = p.x, y = p.y, z = p.z, ax = Mathf.Abs(x);
            W[iHips] = 1 - Sm(0.47f, 0.56f, y);
            W[iSpine] = y < 0.56f ? Sm(0.47f, 0.56f, y) : 1 - Sm(0.56f, 0.66f, y);
            W[iChest] = y < 0.66f ? Sm(0.56f, 0.66f, y) : 1 - Sm(0.66f, 0.775f, y);
            W[iNeck] = y < 0.775f ? Sm(0.66f, 0.775f, y) : 1 - Sm(0.775f, 0.84f, y);
            W[iHead] = Sm(0.775f, 0.84f, y);
            bool cape = (z < -0.062f || (z < -0.046f && ax > 0.125f)) && y < 0.70f;   // the sheet behind him stays with the trunk
            if (cape || x == 0) return;
            int s = x < 0 ? 0 : 1;
            // the leg
            var leg = limbs[s * 2];
            Chain(p, leg, aw);
            float k = 1 - Sm(0.40f, 0.47f, y);
            if (k > 0)
            {
                for (int i = 0; i < W.Length; i++) W[i] *= 1 - k;
                for (int j = 0; j < 3; j++) W[leg.bone[j]] += aw[j] * k;
            }
            // the arm: the hanging limb, and the shoulder cap shared with the collarbone
            var arm = limbs[s * 2 + 1];
            float dmin = Chain(p, arm, aw);
            float limb = Sm(0.125f, 0.15f, ax) * (1 - Sm(0.655f, 0.70f, y));
            float cap = Sm(0.105f, 0.165f, ax) * Sm(0.64f, 0.69f, y) * (1 - Sm(0.77f, 0.80f, y)) * 0.9f;
            float near = 1 - Sm(0.065f, 0.085f, dmin);
            k = y > 0.36f ? Mathf.Max(limb * near, cap) : 0;
            float clav = cap * (1 - limb) * 0.35f;
            if (k > 0 || clav > 0)
            {
                float keep = Mathf.Clamp01(1 - k - clav);
                for (int i = 0; i < W.Length; i++) W[i] *= keep;
                for (int j = 0; j < 3; j++) W[arm.bone[j]] += aw[j] * k;
                W[iClav[s]] += clav;
            }
        }

        // inverse-distance weights over a three-bone chain; returns the nearest distance
        static float Chain(Vector3 p, Limb l, float[] aw)
        {
            float sum = 0, dmin = 9;
            for (int i = 0; i < 3; i++)
            {
                float d = SegDist(p, l.a[i], l.b[i]); dmin = Mathf.Min(dmin, d);
                float q = Mathf.Max(d, 0.004f); aw[i] = 1 / (q * q * q * q); sum += aw[i];
            }
            for (int i = 0; i < 3; i++) aw[i] /= sum;
            return dmin;
        }

        // Croxian on the 19-bone skeleton, RIG_HEIGHT tall, scythe in hand; null if his model didn't load
        public static SoldierRig CroxianRig()
        {
            var inst = Instance("croxian");
            if (!inst) return null;
            MeshFilter mf = null; Transform scythe = null;
            foreach (var t in inst.GetComponentsInChildren<Transform>(true)) if (t.name == "scythe") scythe = t;
            foreach (var f in inst.GetComponentsInChildren<MeshFilter>(true))
                if (!scythe || !f.transform.IsChildOf(scythe)) { mf = f; break; }
            if (!mf) { Object.Destroy(inst); return null; }
            float h = heights.TryGetValue("croxian", out var hh) && hh > 0.01f ? hh : 0.978f;
            float K = RIG_HEIGHT / h;
            var root = new GameObject("croxian");
            // the skeleton, rest rotations identity (as the other models')
            var bones = new Transform[SoldierRig.Bones.Length];
            for (int i = 0; i < bones.Length; i++) bones[i] = new GameObject(SoldierRig.Bones[i]).transform;
            for (int i = 0; i < bones.Length; i++)
            {
                string b = SoldierRig.Bones[i], par = BONE_PARENT[b];
                var rel = CJ(b) - (par != null ? CJ(par) : Vector3.zero);
                bones[i].SetParent(par != null ? bones[System.Array.IndexOf(SoldierRig.Bones, par)] : root.transform, false);
                bones[i].localPosition = new Vector3(-rel.x, rel.y, rel.z) * K;
            }
            var nodeOff = mf.transform.localPosition;   // (the sculpt's node sits a hair off the origin)
            if (!croxMesh)
            {
                var src = mf.sharedMesh;
                var v = src.vertices; var bw = new BoneWeight[v.Length]; var W = new float[bones.Length]; var aw = new float[3];
                var idx = new int[4]; var wt = new float[4];
                for (int i = 0; i < v.Length; i++)
                {
                    var q = v[i] + nodeOff;
                    CroxWeights(new Vector3(-q.x, q.y, q.z), W, aw);
                    for (int j = 0; j < 4; j++) { idx[j] = 0; wt[j] = -1; }
                    for (int b = 0; b < W.Length; b++)
                    {
                        float w = W[b]; if (w <= wt[3]) continue;
                        int j = 3; while (j > 0 && w > wt[j - 1]) { wt[j] = wt[j - 1]; idx[j] = idx[j - 1]; j--; }
                        wt[j] = w; idx[j] = b;
                    }
                    float s = 0; for (int j = 0; j < 4; j++) { wt[j] = Mathf.Max(0, wt[j]); s += wt[j]; }
                    if (s <= 0) { wt[0] = 1; idx[0] = 0; s = 1; }
                    bw[i] = new BoneWeight { boneIndex0 = idx[0], weight0 = wt[0] / s, boneIndex1 = idx[1], weight1 = wt[1] / s, boneIndex2 = idx[2], weight2 = wt[2] / s, boneIndex3 = idx[3], weight3 = wt[3] / s };
                    v[i] = q * K;
                }
                croxMesh = new Mesh { name = "croxian (rigged)", indexFormat = src.indexFormat };
                croxMesh.vertices = v;
                croxMesh.normals = src.normals;
                if (src.tangents != null && src.tangents.Length == v.Length) croxMesh.tangents = src.tangents;
                croxMesh.uv = src.uv;
                croxMesh.subMeshCount = src.subMeshCount;
                for (int sm = 0; sm < src.subMeshCount; sm++) croxMesh.SetTriangles(src.GetTriangles(sm), sm);
                croxMesh.boneWeights = bw;
                var bind = new Matrix4x4[bones.Length];
                for (int i = 0; i < bones.Length; i++) bind[i] = bones[i].worldToLocalMatrix * root.transform.localToWorldMatrix;
                croxMesh.bindposes = bind;
                croxMesh.RecalculateBounds();
            }
            var body = new GameObject("croxian body");
            body.transform.SetParent(root.transform, false);
            var smr = body.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = croxMesh; smr.bones = bones; smr.rootBone = bones[0];
            smr.sharedMaterials = mf.GetComponent<MeshRenderer>().sharedMaterials;
            smr.localBounds = new Bounds(Vector3.zero, Vector3.one * 4.5f);
            smr.quality = SkinQuality.Bone4;
            smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; smr.receiveShadows = true;
            // his scythe, kept where the sculpt holds it, now in his right fist
            if (scythe)
            {
                scythe.SetParent(root.transform, false);
                scythe.localPosition = Vector3.zero; scythe.localRotation = Quaternion.identity; scythe.localScale = Vector3.one * K;
                scythe.SetParent(bones[System.Array.IndexOf(SoldierRig.Bones, "handR")], true);
            }
            Object.Destroy(inst);
            var rig = new SoldierRig(root, "none", Color.white, null, null);
            rig.weaponR = scythe;
            TitleGestures.CrossFor("croxian", rig);
            return rig;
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
