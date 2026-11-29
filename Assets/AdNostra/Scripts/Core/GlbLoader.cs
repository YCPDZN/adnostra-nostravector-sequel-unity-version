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
            public bool skipLod = true;          // leave out the "_lod" distant copies
            public bool castShadows = true;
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
                for (int i = 0; i < jn.Count; i++)
                {
                    var n = (Dictionary<string, object>)jn[i];
                    int mi = n.I("mesh");
                    if (mi < 0) continue;
                    if (opt.skipLod && nodes[i].name.EndsWith("_lod")) { nodes[i].gameObject.SetActive(false); continue; }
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
            void BuildMesh(Transform node, int meshIndex, int skinIndex)
            {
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
                    for (int i = 0; i < vc; i++) v[i] = new Vector3(-pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2]);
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
                        for (int i = 0; i < vc; i++) n[i] = new Vector3(-nr[i * 3], nr[i * 3 + 1], nr[i * 3 + 2]);
                        mesh.normals = n;
                        FixNormals(mesh);
                    }
                    else mesh.RecalculateNormals();
                    bool skinned = skinIndex >= 0 && attrs.I("JOINTS_0") >= 0 && attrs.I("WEIGHTS_0") >= 0;
                    if (skinned)
                    {
                        var jo = ReadF(attrs.I("JOINTS_0"), out _);
                        var we = ReadF(attrs.I("WEIGHTS_0"), out _);
                        var bw = new BoneWeight[vc];
                        for (int i = 0; i < vc; i++)
                        {
                            float w0 = we[i * 4], w1 = we[i * 4 + 1], w2 = we[i * 4 + 2], w3 = we[i * 4 + 3], s = w0 + w1 + w2 + w3;
                            if (s <= 0) { w0 = 1; s = 1; }
                            bw[i] = new BoneWeight
                            {
                                boneIndex0 = (int)jo[i * 4], weight0 = w0 / s,
                                boneIndex1 = (int)jo[i * 4 + 1], weight1 = w1 / s,
                                boneIndex2 = (int)jo[i * 4 + 2], weight2 = w2 / s,
                                boneIndex3 = (int)jo[i * 4 + 3], weight3 = w3 / s,
                            };
                        }
                        mesh.boneWeights = bw;
                    }
                    var mat = MaterialFor(p.I("material"), hasColour);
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
                    }
                    else
                    {
                        host.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var mr = host.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = mat;
                        mr.shadowCastingMode = opt.castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    }
                }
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
                if (et != null) m.SetTexture("_EmissionMap", Tex(et.I("index"), false));
                m.SetColor("_EmissionColor", Color.black); // the emissive mask stays dark until a rig gives it an energy colour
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
                tex.Apply(true, true);
                texCache[key] = tex;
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
                tex.Apply(true, true);
                UnityEngine.Object.Destroy(src);
                mrCache[key] = tex;
                return tex;
            }
        }
    }
}
