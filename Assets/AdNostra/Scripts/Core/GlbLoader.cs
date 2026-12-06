using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace AdNostra
{
    // Loads the game's .glb models at runtime: node hierarchy, static and skinned meshes, skins and PBR materials with
    // embedded JPEG/PNG textures. It covers what the Ad-Nostra assets use (uncompressed glTF 2.0, triangles).
    //
    // glTF is right-handed and Unity left-handed, so the X axis is mirrored: positions (x,y,z) -> (-x,y,z), rotations
    // (x,y,z,w) -> (x,-y,-z,w), and every triangle is wound the other way. A character facing +Z in the file faces +Z
    // here, with its left side at -X.
    public static class GlbLoader
    {
        public class Options
        {
            public bool skipLod = true;          // leave out the "_lod" distant copies (when they can't be used)
            public bool castShadows = true;
            // A skinned mesh "x" with a static "x_lod" beside it (the Legends and the soldier): the _lod copy is skinned
            // to the same bones (weights taken from the nearest full-detail vertex), and the two are put on a LODGroup.
            public bool useLods = true;
            public int simplify;                 // > 0: the full mesh of a model with a _lod copy is replaced by a vertex-clustered
                                                 // one (MeshKit.Simplify, this many grid divisions): ~110k triangles to 10-22k
            public int maxTexture = 2048;        // larger textures are halved until they fit
            public bool compress = true;         // DXT/BC (or the platform's) compression on load: about 1/4 to 1/8 the memory
        }

        public static GameObject LoadFile(string path, Options opt = null)
        {
            return Load(File.ReadAllBytes(path), Path.GetFileNameWithoutExtension(path), opt);
        }

        public static GameObject Load(byte[] glb, string name, Options opt = null)
        {
            opt = opt ?? new Options();
            if (glb.Length < 20 || BitConverter.ToUInt32(glb, 0) != 0x46546C67) throw new Exception(name + " is not a .glb file");
            int jsonLen = BitConverter.ToInt32(glb, 12);
            string jsonText = Encoding.UTF8.GetString(glb, 20, jsonLen);
            int binStart = 20 + jsonLen + 8;
            var g = new Ctx { j = (Dictionary<string, object>)MiniJson.Parse(jsonText), bin = glb, binOffset = binStart, opt = opt, name = name };
            return g.Build();
        }

        class Ctx
        {
            public Dictionary<string, object> j;
            public byte[] bin;
            public int binOffset;
            public Options opt;
            public string name;
            Transform[] nodes;
            readonly Dictionary<int, Texture2D> texCache = new Dictionary<int, Texture2D>();
            readonly Dictionary<string, Texture2D> mrCache = new Dictionary<string, Texture2D>();
            readonly Dictionary<int, Material> matCache = new Dictionary<int, Material>();

            public GameObject Build()
            {
                var root = new GameObject(name);
                var jn = j.A("nodes");
                nodes = new Transform[jn.Count];
                for (int i = 0; i < jn.Count; i++)
                {
                    var n = (Dictionary<string, object>)jn[i];
                    var go = new GameObject(n.S("name", "node" + i));
                    nodes[i] = go.transform;
                }
                for (int i = 0; i < jn.Count; i++)
                {
                    var n = (Dictionary<string, object>)jn[i];
                    var ch = n.A("children");
                    if (ch != null) foreach (var c in ch) nodes[(int)(double)c].SetParent(nodes[i], false);
                    var t = n.Floats("translation");
                    if (t != null) nodes[i].localPosition = new Vector3(-t[0], t[1], t[2]);
                    var r = n.Floats("rotation");
                    if (r != null) nodes[i].localRotation = new Quaternion(r[0], -r[1], -r[2], r[3]);
                    var s = n.Floats("scale");
                    if (s != null) nodes[i].localScale = new Vector3(s[0], s[1], s[2]);
                    if (n.A("matrix") != null) Debug.LogWarning(name + ": node matrices are not supported (" + nodes[i].name + ")");
                }
                var scenes = j.A("scenes");
                int si = j.I("scene", 0);
                var sceneNodes = ((Dictionary<string, object>)scenes[si]).A("nodes");
                foreach (var sn in sceneNodes) nodes[(int)(double)sn].SetParent(root.transform, false);
                // pair each skinned mesh with its "_lod" copy, if it has one
                var lodFor = new Dictionary<int, int>();   // main node -> lod node
                var isLod = new HashSet<int>();
                for (int i = 0; i < jn.Count; i++)
                {
                    var n = (Dictionary<string, object>)jn[i];
                    if (n.I("mesh") < 0 || !nodes[i].name.EndsWith("_lod")) continue;
                    isLod.Add(i);
                    string mainName = nodes[i].name.Substring(0, nodes[i].name.Length - 4);
                    for (int k = 0; k < jn.Count; k++)
                    {
                        var nk = (Dictionary<string, object>)jn[k];
                        if (k != i && nodes[k].name == mainName && nk.I("mesh") >= 0 && nk.I("skin") >= 0) { lodFor[k] = i; break; }
                    }
                }
                for (int i = 0; i < jn.Count; i++)
                {
                    var n = (Dictionary<string, object>)jn[i];
                    int mi = n.I("mesh");
                    if (mi < 0) continue;
                    if (isLod.Contains(i)) { if (!lodFor.ContainsValue(i) || !opt.useLods) nodes[i].gameObject.SetActive(false); continue; }
                    if (opt.useLods && lodFor.TryGetValue(i, out int li))
                    {
                        var lodNode = (Dictionary<string, object>)jn[li];
                        var src = SkinSource(n.I("mesh"), n.I("skin"));
                        if (src == null) { nodes[li].gameObject.SetActive(false); BuildMesh(nodes[i], mi, n.I("skin")); continue; }
                        var low = BuildMesh(nodes[li], lodNode.I("mesh"), -1, src, nodes[i]);
                        var high = BuildMesh(nodes[i], mi, n.I("skin"));
                        if (opt.simplify > 0)
                            foreach (var r in high)
                                if (r is SkinnedMeshRenderer smr && smr.sharedMesh)
                                {
                                    var full = smr.sharedMesh;
                                    smr.sharedMesh = MeshKit.Simplify(full, opt.simplify, 8);
                                    UnityEngine.Object.Destroy(full);   // the 110k-triangle original is never drawn, so it isn't kept
                                }
                        var lg = root.AddComponent<LODGroup>();
                        lg.fadeMode = LODFadeMode.None;
                        // full detail while the character fills more than 8% of the screen's height (about 20 m away at
                        // the default field of view, scaled by the tier's LOD bias), the low-poly copy beyond
                        lg.SetLODs(new[] { new LOD(0.08f, high.ToArray()), new LOD(0.002f, low.ToArray()) });
                        // sized from the bind pose (the prototypes sit under an inactive holder, so renderer bounds aren't ready)
                        var mb = new Bounds(src.pos[0], Vector3.zero);
                        foreach (var q in src.pos) mb.Encapsulate(q);
                        lg.localReferencePoint = root.transform.InverseTransformPoint(nodes[i].TransformPoint(mb.center));
                        lg.size = Mathf.Max(mb.size.x, Mathf.Max(mb.size.y, mb.size.z));
                        continue;
                    }
                    BuildMesh(nodes[i], mi, n.I("skin"));
                }
                // drop unparented nodes (not part of the scene)
                for (int i = 0; i < nodes.Length; i++) if (nodes[i] && nodes[i].root != root.transform) UnityEngine.Object.Destroy(nodes[i].gameObject);
                return root;
            }

            // ---------------------------------------------------------------- accessors
            int Comps(string type)
            {
                switch (type)
                {
                    case "SCALAR": return 1;
                    case "VEC2": return 2;
                    case "VEC3": return 3;
                    case "VEC4": return 4;
                    case "MAT4": return 16;
                    default: return 1;
                }
            }

            static int CSize(int ct)
            {
                switch (ct)
                {
                    case 5120: case 5121: return 1;
                    case 5122: case 5123: return 2;
                    default: return 4;
                }
            }

            // every accessor read as floats (normalized integers scaled to 0..1, plain integers as their value)
            float[] ReadF(int ai, out int comps)
            {
                var a = (Dictionary<string, object>)j.A("accessors")[ai];
                comps = Comps(a.S("type"));
                int count = a.I("count", 0), ct = a.I("componentType", 5126);
                bool norm = a.B("normalized");
                var res = new float[count * comps];
                int bvi = a.I("bufferView");
                if (bvi < 0) return res; // all zeros (sparse accessors aren't used by these assets)
                var bv = (Dictionary<string, object>)j.A("bufferViews")[bvi];
                int csz = CSize(ct);
                int stride = bv.I("byteStride", 0);
                if (stride <= 0) stride = csz * comps;
                int start = binOffset + bv.I("byteOffset", 0) + a.I("byteOffset", 0);
                for (int e = 0; e < count; e++)
                {
                    int p = start + e * stride;
                    for (int c = 0; c < comps; c++)
                    {
                        int q = p + c * csz;
                        float v;
                        switch (ct)
                        {
                            case 5126: v = BitConverter.ToSingle(bin, q); break;
                            case 5121: v = bin[q]; if (norm) v /= 255f; break;
                            case 5120: v = (sbyte)bin[q]; if (norm) v = Mathf.Max(v / 127f, -1); break;
                            case 5123: v = BitConverter.ToUInt16(bin, q); if (norm) v /= 65535f; break;
                            case 5122: v = BitConverter.ToInt16(bin, q); if (norm) v = Mathf.Max(v / 32767f, -1); break;
                            default: v = BitConverter.ToUInt32(bin, q); break;
                        }
                        res[e * comps + c] = v;
                    }
                }
                return res;
            }

            int[] ReadIndices(int ai)
            {
                var a = (Dictionary<string, object>)j.A("accessors")[ai];
                int count = a.I("count", 0), ct = a.I("componentType", 5125);
                var bv = (Dictionary<string, object>)j.A("bufferViews")[a.I("bufferView")];
                int start = binOffset + bv.I("byteOffset", 0) + a.I("byteOffset", 0);
                var res = new int[count];
                for (int e = 0; e < count; e++)
                {
                    switch (ct)
                    {
                        case 5121: res[e] = bin[start + e]; break;
                        case 5123: res[e] = BitConverter.ToUInt16(bin, start + e * 2); break;
                        default: res[e] = (int)BitConverter.ToUInt32(bin, start + e * 4); break;
                    }
                }
                return res;
            }

            // ---------------------------------------------------------------- meshes
            // Bone weights to copy onto a low-poly copy: the full mesh's bind-pose positions (in its node's space) and
            // weights, bucketed in a grid for nearest-vertex lookups.
            class Skin
            {
                public int skinIndex;
                public Vector3[] pos; public BoneWeight[] w;
                public float cell; public Dictionary<long, List<int>> grid;
                static long Key(int x, int y, int z) => ((long)(x + 4096) << 26) | ((long)(y + 4096) << 13) | (long)(z + 4096);
                public void Index()
                {
                    var b = new Bounds(pos[0], Vector3.zero);
                    foreach (var p in pos) b.Encapsulate(p);
                    cell = Mathf.Max(1e-4f, Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) / 64);
                    grid = new Dictionary<long, List<int>>();
                    for (int i = 0; i < pos.Length; i++)
                    {
                        long k = Key(Mathf.FloorToInt(pos[i].x / cell), Mathf.FloorToInt(pos[i].y / cell), Mathf.FloorToInt(pos[i].z / cell));
                        if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<int>();
                        l.Add(i);
                    }
                }
                public BoneWeight Nearest(Vector3 p)
                {
                    int cx = Mathf.FloorToInt(p.x / cell), cy = Mathf.FloorToInt(p.y / cell), cz = Mathf.FloorToInt(p.z / cell);
                    int best = -1; float bd = float.MaxValue;
                    for (int r = 0; r <= 6 && best < 0; r++)
                        for (int x = cx - r; x <= cx + r; x++)
                            for (int y = cy - r; y <= cy + r; y++)
                                for (int z = cz - r; z <= cz + r; z++)
                                {
                                    if (Mathf.Max(Mathf.Abs(x - cx), Mathf.Max(Mathf.Abs(y - cy), Mathf.Abs(z - cz))) != r) continue;   // this ring's shell only
                                    if (!grid.TryGetValue(Key(x, y, z), out var l)) continue;
                                    foreach (int i in l) { float d = (pos[i] - p).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
                                }
                    if (best < 0) for (int i = 0; i < pos.Length; i++) { float d = (pos[i] - p).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
                    return w[best];
                }
            }

            Skin SkinSource(int meshIndex, int skinIndex)
            {
                var prims = ((Dictionary<string, object>)j.A("meshes")[meshIndex]).A("primitives");
                var pos = new List<Vector3>(); var w = new List<BoneWeight>();
                foreach (var po in prims)
                {
                    var attrs = ((Dictionary<string, object>)po).O("attributes");
                    if (attrs.I("JOINTS_0") < 0 || attrs.I("WEIGHTS_0") < 0) continue;
                    var ps = ReadF(attrs.I("POSITION"), out _);
                    var jo = ReadF(attrs.I("JOINTS_0"), out _);
                    var we = ReadF(attrs.I("WEIGHTS_0"), out _);
                    for (int i = 0; i < ps.Length / 3; i++)
                    {
                        pos.Add(new Vector3(-ps[i * 3], ps[i * 3 + 1], ps[i * 3 + 2]));
                        w.Add(Weights(jo, we, i));
                    }
                }
                if (pos.Count == 0) return null;
                var s = new Skin { skinIndex = skinIndex, pos = pos.ToArray(), w = w.ToArray() };
                s.Index();
                return s;
            }

            static BoneWeight Weights(float[] jo, float[] we, int i)
            {
                float w0 = we[i * 4], w1 = we[i * 4 + 1], w2 = we[i * 4 + 2], w3 = we[i * 4 + 3], s = w0 + w1 + w2 + w3;
                if (s <= 0) { w0 = 1; s = 1; }
                return new BoneWeight
                {
                    boneIndex0 = (int)jo[i * 4], weight0 = w0 / s,
                    boneIndex1 = (int)jo[i * 4 + 1], weight1 = w1 / s,
                    boneIndex2 = (int)jo[i * 4 + 2], weight2 = w2 / s,
                    boneIndex3 = (int)jo[i * 4 + 3], weight3 = w3 / s,
                };
            }

            // builds a node's mesh; with transfer, a static mesh is skinned with the weights of the nearest vertices of
            // the full mesh on skinOwner (its positions are first brought into skinOwner's space)
            List<Renderer> BuildMesh(Transform node, int meshIndex, int skinIndex, Skin transfer = null, Transform skinOwner = null)
            {
                var made = new List<Renderer>();
                if (transfer != null) skinIndex = transfer.skinIndex;
                var toOwner = transfer != null && skinOwner ? skinOwner.worldToLocalMatrix * node.localToWorldMatrix : Matrix4x4.identity;
                var jm = (Dictionary<string, object>)j.A("meshes")[meshIndex];
                var prims = jm.A("primitives");
                for (int pi = 0; pi < prims.Count; pi++)
                {
                    var p = (Dictionary<string, object>)prims[pi];
                    if (p.I("mode", 4) != 4) { Debug.LogWarning(name + ": skipping a non-triangle primitive"); continue; }
                    var attrs = p.O("attributes");
                    var mesh = new Mesh { name = jm.S("name", node.name) };
                    var pos = ReadF(attrs.I("POSITION"), out _);
                    int vc = pos.Length / 3;
                    if (vc > 65535) mesh.indexFormat = IndexFormat.UInt32;
                    var v = new Vector3[vc];
                    for (int i = 0; i < vc; i++) v[i] = toOwner.MultiplyPoint3x4(new Vector3(-pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2]));
                    mesh.vertices = v;
                    int[] idx;
                    if (p.I("indices") >= 0) idx = ReadIndices(p.I("indices"));
                    else { idx = new int[vc]; for (int i = 0; i < vc; i++) idx[i] = i; }
                    for (int i = 0; i + 2 < idx.Length; i += 3) { int t = idx[i + 1]; idx[i + 1] = idx[i + 2]; idx[i + 2] = t; }
                    mesh.triangles = idx;
                    if (attrs.I("TEXCOORD_0") >= 0)
                    {
                        var uv = ReadF(attrs.I("TEXCOORD_0"), out _);
                        var u = new Vector2[vc];
                        for (int i = 0; i < vc; i++) u[i] = new Vector2(uv[i * 2], 1 - uv[i * 2 + 1]);
                        mesh.uv = u;
                    }
                    bool hasColour = attrs.I("COLOR_0") >= 0;
                    if (hasColour)
                    {
                        var col = ReadF(attrs.I("COLOR_0"), out int cc);
                        var c = new Color[vc];
                        for (int i = 0; i < vc; i++) c[i] = new Color(col[i * cc], col[i * cc + 1], col[i * cc + 2], cc > 3 ? col[i * cc + 3] : 1);
                        mesh.colors = c;
                    }
                    if (attrs.I("NORMAL") >= 0)
                    {
                        var nr = ReadF(attrs.I("NORMAL"), out _);
                        var n = new Vector3[vc];
                        for (int i = 0; i < vc; i++) n[i] = toOwner.MultiplyVector(new Vector3(-nr[i * 3], nr[i * 3 + 1], nr[i * 3 + 2])).normalized;
                        mesh.normals = n;
                        FixNormals(mesh);
                    }
                    else mesh.RecalculateNormals();
                    // morph targets become blend shapes, named from the mesh's extras.targetNames (the races' "female")
                    var targets = p.A("targets");
                    if (targets != null && transfer == null)
                    {
                        var tnames = jm.O("extras").A("targetNames");
                        for (int ti = 0; ti < targets.Count; ti++)
                        {
                            var tg = (Dictionary<string, object>)targets[ti];
                            if (tg.I("POSITION") < 0) continue;
                            var dp = ReadF(tg.I("POSITION"), out _);
                            var dv = new Vector3[vc];
                            for (int i = 0; i < vc; i++) dv[i] = toOwner.MultiplyVector(new Vector3(-dp[i * 3], dp[i * 3 + 1], dp[i * 3 + 2]));
                            Vector3[] dnv = null;
                            if (tg.I("NORMAL") >= 0)
                            {
                                var dq = ReadF(tg.I("NORMAL"), out _); dnv = new Vector3[vc];
                                for (int i = 0; i < vc; i++) dnv[i] = toOwner.MultiplyVector(new Vector3(-dq[i * 3], dq[i * 3 + 1], dq[i * 3 + 2]));
                            }
                            string tname = tnames != null && ti < tnames.Count && tnames[ti] is string sname ? sname : "target" + ti;
                            mesh.AddBlendShapeFrame(tname, 100, dv, dnv, null);
                        }
                    }
                    bool skinned = transfer != null || (skinIndex >= 0 && attrs.I("JOINTS_0") >= 0 && attrs.I("WEIGHTS_0") >= 0);
                    if (transfer != null)
                    {
                        var bw = new BoneWeight[vc];
                        for (int i = 0; i < vc; i++) bw[i] = transfer.Nearest(v[i]);
                        mesh.boneWeights = bw;
                    }
                    else if (skinned)
                    {
                        var jo = ReadF(attrs.I("JOINTS_0"), out _);
                        var we = ReadF(attrs.I("WEIGHTS_0"), out _);
                        var bw = new BoneWeight[vc];
                        for (int i = 0; i < vc; i++) bw[i] = Weights(jo, we, i);
                        mesh.boneWeights = bw;
                    }
                    var mat = MaterialFor(p.I("material"), hasColour);
                    if (transfer != null && !mat.GetTexture("_EmissionMap")) { mat = new Material(mat) { name = mat.name }; mat.SetTexture("_EmissionMap", Texture2D.blackTexture); }   // a rig's energy colour lights only real emissive masks
                    if (mat.GetFloat("_BumpScale") > 0 && mesh.uv != null && mesh.uv.Length == vc) mesh.RecalculateTangents();
                    mesh.RecalculateBounds();

                    var host = prims.Count == 1 ? node.gameObject : new GameObject(node.name + "_" + pi);
                    if (host != node.gameObject) host.transform.SetParent(node, false);
                    if (skinned)
                    {
                        var skin = (Dictionary<string, object>)j.A("skins")[skinIndex];
                        var joints = skin.A("joints");
                        var bones = new Transform[joints.Count];
                        for (int b = 0; b < bones.Length; b++) bones[b] = nodes[(int)(double)joints[b]];
                        var bind = new Matrix4x4[bones.Length];
                        if (skin.I("inverseBindMatrices") >= 0)
                        {
                            var m = ReadF(skin.I("inverseBindMatrices"), out _);
                            for (int b = 0; b < bones.Length; b++)
                            {
                                var M = new Matrix4x4();
                                for (int r = 0; r < 4; r++)
                                    for (int c = 0; c < 4; c++)
                                    {
                                        float sr = r == 0 ? -1 : 1, sc = c == 0 ? -1 : 1; // S * M * S, S = diag(-1,1,1,1)
                                        M[r, c] = m[b * 16 + c * 4 + r] * sr * sc;
                                    }
                                bind[b] = M;
                            }
                        }
                        else for (int b = 0; b < bones.Length; b++) bind[b] = bones[b].worldToLocalMatrix;
                        mesh.bindposes = bind;
                        var smr = host.AddComponent<SkinnedMeshRenderer>();
                        smr.sharedMesh = mesh;
                        smr.bones = bones;
                        int rootIdx = skin.I("skeleton");
                        smr.rootBone = rootIdx >= 0 ? nodes[rootIdx] : bones[0];
                        smr.localBounds = new Bounds(Vector3.zero, Vector3.one * 4.5f); // posed silhouettes reach past the bind pose
                        smr.sharedMaterial = mat;
                        smr.shadowCastingMode = opt.castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                        made.Add(smr);
                    }
                    else
                    {
                        host.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var mr = host.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = mat;
                        mr.shadowCastingMode = opt.castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                        made.Add(mr);
                    }
                }
                return made;
            }

            // A few vertices of the soldier export have zero-length normals; give each the normal of the surface around it.
            static void FixNormals(Mesh mesh)
            {
                var n = mesh.normals;
                var bad = new List<int>();
                for (int i = 0; i < n.Length; i++) if (!(n[i].sqrMagnitude > 1e-8f)) bad.Add(i);
                if (bad.Count == 0) return;
                var tmp = new Mesh { indexFormat = mesh.indexFormat, vertices = mesh.vertices, triangles = mesh.triangles };
                tmp.RecalculateNormals();
                var c = tmp.normals;
                foreach (int i in bad) n[i] = c[i].sqrMagnitude > 1e-8f ? c[i] : Vector3.up;
                mesh.normals = n;
                UnityEngine.Object.Destroy(tmp);
            }

            // ---------------------------------------------------------------- materials and textures
            Material MaterialFor(int mi, bool vertexColour)
            {
                if (matCache.TryGetValue(mi * 2 + (vertexColour ? 1 : 0), out var cached)) return cached;
                var m = new Material(Mats.Lit);
                m.enableInstancing = true;
                var jm = mi >= 0 ? (Dictionary<string, object>)j.A("materials")[mi] : null;
                m.name = jm != null ? jm.S("name", "material") : "default";
                var pbr = jm.O("pbrMetallicRoughness");
                var bc = pbr.Floats("baseColorFactor");
                m.SetColor("_Color", bc != null ? new Color(bc[0], bc[1], bc[2], bc[3]).gamma : Color.white);
                m.SetFloat("_VColor", vertexColour ? 1 : 0);
                var bct = pbr.O("baseColorTexture");
                if (bct != null) m.SetTexture("_MainTex", Tex(bct.I("index"), false));
                float metal = pbr != null ? pbr.F("metallicFactor", 1) : 1, rough = pbr != null ? pbr.F("roughnessFactor", 1) : 1;
                var mrt = pbr.O("metallicRoughnessTexture");
                if (mrt != null)
                {
                    m.SetTexture("_MetallicGlossMap", MetalRough(mrt.I("index")));
                    m.SetFloat("_Metallic", metal);
                    m.SetFloat("_Glossiness", 1); // the map already holds 1 - roughness
                }
                else
                {
                    m.SetFloat("_Metallic", metal);
                    m.SetFloat("_Glossiness", 1 - rough);
                }
                var nt = jm.O("normalTexture");
                if (nt != null)
                {
                    m.SetTexture("_BumpMap", Tex(nt.I("index"), true));
                    m.SetFloat("_BumpScale", nt.F("scale", 1));
                }
                var et = jm.O("emissiveTexture");
                // A rig's energy colour (the visor) lights only a model's own emissive mask. Without one, the map must be
                // black: the shader's default is white, which would light the whole body (the races' models have no mask).
                m.SetTexture("_EmissionMap", et != null ? Tex(et.I("index"), false) : Texture2D.blackTexture);
                m.SetColor("_EmissionColor", Color.black); // the emissive mask stays dark until a rig gives it an energy colour
                // the game's own colour masks for the Ascendant maker (R armour, G skin, B hair), in the material's extras
                var tint = jm.O("extras")?.O("adnostraTint");
                if (tint != null && tint.I("mask") >= 0)
                {
                    m.SetTexture("_TintMask", Tex(tint.I("mask"), true));
                    var rf = tint.Floats("ref");
                    if (rf != null && rf.Length >= 3) m.SetVector("_TintRef", new Vector4(rf[0], rf[1], rf[2], 0));
                }
                matCache[mi * 2 + (vertexColour ? 1 : 0)] = m;
                return m;
            }

            byte[] ImageBytes(int texIndex, out Dictionary<string, object> sampler)
            {
                var t = (Dictionary<string, object>)j.A("textures")[texIndex];
                sampler = t.I("sampler") >= 0 ? (Dictionary<string, object>)j.A("samplers")[t.I("sampler")] : null;
                var img = (Dictionary<string, object>)j.A("images")[t.I("source")];
                var bv = (Dictionary<string, object>)j.A("bufferViews")[img.I("bufferView")];
                int len = bv.I("byteLength", 0), off = binOffset + bv.I("byteOffset", 0);
                var bytes = new byte[len];
                Buffer.BlockCopy(bin, off, bytes, 0, len);
                return bytes;
            }

            static void ApplySampler(Texture2D tex, Dictionary<string, object> s)
            {
                int wrap = s != null ? s.I("wrapS", 10497) : 10497;
                tex.wrapMode = wrap == 33071 ? TextureWrapMode.Clamp : wrap == 33648 ? TextureWrapMode.Mirror : TextureWrapMode.Repeat;
                tex.filterMode = FilterMode.Trilinear;
                tex.anisoLevel = 4;
            }

            Texture2D Tex(int texIndex, bool linear)
            {
                int key = texIndex * 2 + (linear ? 1 : 0);
                if (texCache.TryGetValue(key, out var c)) return c;
                var bytes = ImageBytes(texIndex, out var s);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear) { name = name + "_tex" + texIndex };
                tex.LoadImage(bytes, false);
                ApplySampler(tex, s);
                tex = Finish(tex, linear);
                texCache[key] = tex;
                return tex;
            }

            // halve until it fits the tier's limit, build the mips, compress, upload, and free the CPU copy
            Texture2D Finish(Texture2D tex, bool linear)
            {
                // shrink by the whole factor in one pass (a box filter over f x f texels), rather than halving again
                // and again: one read of the big texture and no in-between copies
                int f = 1;
                while (tex.width / f > opt.maxTexture && tex.width / f >= 8 && tex.height / f >= 8) f *= 2;
                if (f > 1)
                {
                    int W = tex.width, w = tex.width / f, h = tex.height / f, n = f * f, round = n / 2;
                    var a = tex.GetPixels32(); var b = new Color32[w * h];
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                        {
                            int r = 0, g = 0, bl = 0, al = 0;
                            for (int dy = 0; dy < f; dy++)
                            {
                                int row = (y * f + dy) * W + x * f;
                                for (int dx = 0; dx < f; dx++) { var p = a[row + dx]; r += p.r; g += p.g; bl += p.b; al += p.a; }
                            }
                            b[y * w + x] = new Color32((byte)((r + round) / n), (byte)((g + round) / n), (byte)((bl + round) / n), (byte)((al + round) / n));
                        }
                    var small = new Texture2D(w, h, TextureFormat.RGBA32, true, linear) { name = tex.name, wrapMode = tex.wrapMode, filterMode = tex.filterMode, anisoLevel = tex.anisoLevel };
                    small.SetPixels32(b);
                    UnityEngine.Object.Destroy(tex);
                    tex = small;
                }
                bool canCompress = opt.compress && tex.width % 4 == 0 && tex.height % 4 == 0
                    && (!WebClock.IsWeb || SystemInfo.SupportsTextureFormat(TextureFormat.DXT5));   // phone GPUs in a browser have no DXT: keep those textures as they are
                if (!canCompress) { tex.Apply(true, true); return tex; }
                tex.Apply(true, false);      // mips first, so every level is compressed
                tex.Compress(false);
                tex.Apply(false, true);
                return tex;
            }

            // glTF packs roughness in G and metal in B; Unity's metal/gloss map wants metal in R and smoothness in A
            Texture2D MetalRough(int texIndex)
            {
                string key = "mr" + texIndex;
                if (mrCache.TryGetValue(key, out var c)) return c;
                var bytes = ImageBytes(texIndex, out var s);
                var src = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
                src.LoadImage(bytes, false);
                var px = src.GetPixels32();
                for (int i = 0; i < px.Length; i++)
                {
                    var p = px[i];
                    px[i] = new Color32(p.b, 0, 0, (byte)(255 - p.g));
                }
                var tex = new Texture2D(src.width, src.height, TextureFormat.RGBA32, true, true) { name = name + "_metalgloss" + texIndex };
                tex.SetPixels32(px);
                ApplySampler(tex, s);
                tex = Finish(tex, true);
                UnityEngine.Object.Destroy(src);
                mrCache[key] = tex;
                return tex;
            }
        }
    }
}
