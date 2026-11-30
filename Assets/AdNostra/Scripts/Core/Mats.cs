using System.Collections.Generic;
using UnityEngine;

namespace AdNostra
{
    // Shared materials. Everything uses the project's own shaders (Resources/AdNostra/Shaders), so builds need no setup.
    public static class Mats
    {
        static Shader _lit, _add, _grass, _sky, _water;
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        public static Shader Lit => _lit ? _lit : (_lit = Find("AdNostra/Lit"));
        public static Shader Additive => _add ? _add : (_add = Find("AdNostra/Additive"));
        public static Shader Grass => _grass ? _grass : (_grass = Find("AdNostra/Grass"));
        public static Shader Sky => _sky ? _sky : (_sky = Find("AdNostra/Sky"));
        public static Shader Water => _water ? _water : (_water = Find("AdNostra/Water"));

        static Shader Find(string n)
        {
            var s = Shader.Find(n);
            if (!s) { Debug.LogError("Ad-Nostra: shader not found: " + n); s = Shader.Find("Standard"); }
            return s;
        }

        public static Color Hex(uint hex)
        {
            return new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, 1);
        }

        public static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.white;
        }

        // a plain lit surface; metal 0..1, smooth = 1 - roughness
        public static Material Solid(Color c, float metal = 0, float smooth = 0.35f, bool vertexColour = false)
        {
            string key = "s" + c + metal + smooth + vertexColour;
            if (cache.TryGetValue(key, out var m)) return m;
            m = new Material(Lit) { name = "Solid" };
            m.SetColor("_Color", c);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Glossiness", smooth);
            m.SetFloat("_VColor", vertexColour ? 1 : 0);
            // world-space grain and weathering, so flat-coloured scenery reads as stone, plaster and painted metal
            m.SetFloat("_Detail", vertexColour ? 0.6f : 0.25f);
            m.enableInstancing = true;
            cache[key] = m;
            return m;
        }

        public static Material Solid(uint hex, float metal = 0, float smooth = 0.35f) => Solid(Hex(hex), metal, smooth);

        // three.js's armorMat / dark(): the metals the weapons and drones are built from
        public static Material Armor(uint hex) => Solid(Hex(hex), 0.7f, 0.6f);
        public static Material Dark() => Solid(Hex(0x171b21), 0.5f, 0.4f);

        // glowing (emissive) surface, as glowMat(color, intensity)
        public static Material Glow(Color c, float intensity)
        {
            string key = "g" + c + intensity;
            if (cache.TryGetValue(key, out var m)) return m;
            m = new Material(Lit) { name = "Glow" };
            m.SetColor("_Color", c * 0.25f);
            m.SetColor("_EmissionColor", c * intensity * 0.9f);   // above 1, the bloom picks it up
            m.SetFloat("_Glossiness", 0.5f);
            cache[key] = m;
            return m;
        }

        public static Material Glow(uint hex, float intensity) => Glow(Hex(hex), intensity);

        // additive, unlit; a fresh instance so its colour can be animated
        public static Material AddNew(Color c, Texture tex = null, bool onTop = false)
        {
            var m = new Material(Additive) { name = "Fx" };
            m.SetColor("_Color", c);
            if (tex) m.SetTexture("_MainTex", tex);
            m.SetFloat("_ZTest", onTop ? 8 : 4);
            return m;
        }

        // a soft round dot for glows and sparks
        static Texture2D _dot;
        public static Texture2D Dot
        {
            get
            {
                if (_dot) return _dot;
                const int N = 64;
                _dot = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Dot" };
                var px = new Color32[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = (x + 0.5f) / N * 2 - 1, dy = (y + 0.5f) / N * 2 - 1;
                        float a = Mathf.Clamp01(1 - Mathf.Sqrt(dx * dx + dy * dy));
                        a = a * a;
                        px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255));
                    }
                _dot.SetPixels32(px);
                _dot.Apply();
                return _dot;
            }
        }

        // a ring for shockwaves and the target marker
        static Texture2D _ring;
        public static Texture2D Ring
        {
            get
            {
                if (_ring) return _ring;
                const int N = 128;
                _ring = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "Ring" };
                var px = new Color32[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = (x + 0.5f) / N * 2 - 1, dy = (y + 0.5f) / N * 2 - 1;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(1 - Mathf.Abs(r - 0.86f) / 0.1f);
                        px[y * N + x] = new Color32(255, 255, 255, (byte)(a * a * 255));
                    }
                _ring.SetPixels32(px);
                _ring.Apply(true);
                return _ring;
            }
        }
    }
}
