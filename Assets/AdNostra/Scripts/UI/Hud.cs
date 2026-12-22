using System.Collections.Generic;
using UnityEngine;

namespace AdNostra
{
    // Everything on screen, drawn at a 1080p reference size and scaled: the loading screen; the title, the roster of
    // Ascendants, character creation, settings and the Codex; the HUD (frames, bars, hotbar, stamina, quest tracker,
    // minimap, chat, nameplates, floating numbers); and the windows (dialogue, satchel / skills / crafting, map,
    // character, controls, pause, death, build bar).
    //
    // The look: Bahnschrift (Segoe UI or Arial where it's missing), dark glass panels with rounded corners and a fine
    // cyan edge: the interface's accent is Concord cyan throughout. Every label goes through one reusable style.
    public partial class Hud : MonoBehaviour   // (the chat channels, notifications and the guild window: Hud.Social.cs)
    {
        public static bool MouseOverUI;
        static float hurtT;
        public static void Hurt() { hurtT = 0.3f; }

        Game G => Game.I;
        float S, W, H;
        readonly List<Rect> uiRects = new List<Rect>();

        static readonly Color ACCENT = new Color(0.36f, 0.86f, 1f), CYAN = new Color(0.24f, 0.9f, 1f), TEXT = new Color(0.9f, 0.94f, 0.96f), DIM = new Color(0.6f, 0.65f, 0.69f);   // the interface's accent is Concord cyan
        static readonly Color RED = new Color(0.86f, 0.2f, 0.27f), GREEN = new Color(0.32f, 0.86f, 0.5f), INK = new Color(0.03f, 0.04f, 0.055f, 0.84f);

        Font font;
        Texture2D panelT, softT, btnT, btnHoverT, btnDownT, goldT, goldHoverT, trackT, fillT, pillT, vignetteT, keyT, slotT, slotSelT, uplinkT, shadeT, fadeLineT, dotT, glowT, sigilT, shadowT, sweepT;
        GUIStyle txt, btn, btnGold, field, area;
        bool ready;

        string page = "main";
        int codexIndex; Vector2 codexScroll, craftScroll, rosterScroll;
        string chatText = "";
        float hpTrail = 1;
        SaveData pendingDelete;
        bool pauseSettings, codexInPause;

        // ---------------------------------------------------------------- the look
        void Setup()
        {
            if (ready) return;
            ready = true;
            font = MakeFont();
            // panels and buttons: glass that is a shade lighter at the top, a fine cyan edge, a highlight along the top
            panelT = Round(32, 10, new Color(0.06f, 0.07f, 0.09f, 0.86f), new Color(ACCENT.r, ACCENT.g, ACCENT.b, 0.30f), 1.2f, new Color(0.02f, 0.025f, 0.035f, 0.9f));
            softT = Round(32, 10, new Color(0.02f, 0.025f, 0.035f, 0.55f), new Color(1, 1, 1, 0.06f), 1);
            btnT = Round(32, 8, new Color(0.11f, 0.12f, 0.15f, 0.94f), new Color(ACCENT.r, ACCENT.g, ACCENT.b, 0.42f), 1.2f, new Color(0.05f, 0.055f, 0.07f, 0.94f));
            btnHoverT = Round(32, 8, new Color(0.07f, 0.20f, 0.25f, 0.97f), new Color(ACCENT.r, ACCENT.g, ACCENT.b, 0.95f), 1.4f, new Color(0.035f, 0.10f, 0.13f, 0.97f));
            btnDownT = Round(32, 8, new Color(0.06f, 0.18f, 0.23f, 1), ACCENT, 1.6f, new Color(0.09f, 0.28f, 0.35f, 1));
            goldT = Round(32, 8, new Color(0.18f, 0.68f, 0.84f, 0.97f), new Color(0.7f, 0.96f, 1, 0.95f), 1.2f, new Color(0.07f, 0.36f, 0.47f, 0.97f));   // the primary button (named gold from before)
            goldHoverT = Round(32, 8, new Color(0.32f, 0.82f, 0.96f, 1), new Color(0.85f, 1, 1, 1), 1.4f, new Color(0.12f, 0.48f, 0.6f, 1));
            trackT = Round(16, 4, new Color(0, 0, 0, 0.62f), new Color(1, 1, 1, 0.08f), 1);
            fillT = Round(16, 4, Color.white, Color.white, 0);
            pillT = Round(32, 15, new Color(0.03f, 0.04f, 0.055f, 0.78f), new Color(ACCENT.r, ACCENT.g, ACCENT.b, 0.5f), 1.2f);
            keyT = Round(16, 4, new Color(0.68f, 0.9f, 0.98f, 1), new Color(1, 1, 1, 0.5f), 1);
            slotT = Round(32, 6, new Color(0.10f, 0.11f, 0.13f, 0.92f), new Color(1, 1, 1, 0.10f), 1, new Color(0.05f, 0.055f, 0.065f, 0.92f));
            slotSelT = Round(32, 6, new Color(0.05f, 0.15f, 0.19f, 0.95f), ACCENT, 1.5f);
            vignetteT = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) { float dx = (x + 0.5f) / 32 - 1, dy = (y + 0.5f) / 32 - 1; vignetteT.SetPixel(x, y, new Color(1, 0.08f, 0.2f, Mathf.Clamp01((Mathf.Sqrt(dx * dx + dy * dy) - 0.55f) / 0.6f))); }
            vignetteT.Apply();
            // the loading screen's backdrop: deep navy, a little lighter in the middle
            uplinkT = new Texture2D(128, 128, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < 128; y++)
                for (int x = 0; x < 128; x++)
                {
                    float dx = (x + 0.5f) / 64 - 1, dy = (y + 0.5f) / 64 - 1, k = Mathf.Clamp01(Mathf.Sqrt(dx * dx * 0.8f + dy * dy * 1.1f));
                    uplinkT.SetPixel(x, y, Color.Lerp(new Color(0.045f, 0.07f, 0.085f), new Color(0.012f, 0.018f, 0.026f), Mathf.SmoothStep(0, 1, k)));
                }
            uplinkT.Apply();
            // the title screen: shade behind the menu on the left, a hairline that fades in from the left, a status dot
            shadeT = new Texture2D(256, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 256; x++) { float k = x / 255f; shadeT.SetPixel(x, 0, new Color(0.01f, 0.012f, 0.018f, 0.78f * (1 - Mathf.SmoothStep(0, 1, k)))); }
            shadeT.Apply();
            fadeLineT = new Texture2D(128, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 128; x++) fadeLineT.SetPixel(x, 0, new Color(1, 1, 1, Mathf.SmoothStep(0, 1, x / 127f)));
            fadeLineT.Apply();
            dotT = Round(32, 16, Color.white, Color.white, 0);
            // a soft elliptical glow, drawn once behind glowing text (instead of the text repeated in rings)
            glowT = new Texture2D(128, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < 64; y++) for (int x = 0; x < 128; x++)
            {
                float dx = (x + 0.5f) / 64 - 1, dy = (y + 0.5f) / 32 - 1, d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1 - d); glowT.SetPixel(x, y, new Color(1, 1, 1, a * a * (3 - 2 * a)));
            }
            glowT.Apply();
            sigilT = SigilTexture(512);
            // a soft drop shadow (a rounded rectangle with a wide feathered edge) to lift panels off the scene
            shadowT = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            {
                float cx2 = Mathf.Clamp(x + 0.5f, 24, 40), cy2 = Mathf.Clamp(y + 0.5f, 24, 40);
                float d = Mathf.Sqrt((x + 0.5f - cx2) * (x + 0.5f - cx2) + (y + 0.5f - cy2) * (y + 0.5f - cy2));
                float a = Mathf.Clamp01(1 - d / 24); shadowT.SetPixel(x, y, new Color(0, 0, 0, a * a * 0.55f));
            }
            shadowT.Apply();
            // a bar of light, bright on the left and fading to the right (menu highlights)
            sweepT = new Texture2D(128, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 128; x++) { float k2 = x / 127f; sweepT.SetPixel(x, 0, new Color(1, 1, 1, (1 - k2) * (1 - k2))); }
            sweepT.Apply();
            txt = new GUIStyle { font = font, richText = true, wordWrap = false, clipping = TextClipping.Overflow };
            btn = new GUIStyle { font = font, fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, richText = true, border = new RectOffset(10, 10, 10, 10), padding = new RectOffset(10, 10, 4, 4) };
            btn.normal.background = btnT; btn.hover.background = btnHoverT; btn.active.background = btnDownT;
            btn.normal.textColor = ACCENT; btn.hover.textColor = Color.white; btn.active.textColor = Color.white;
            btnGold = new GUIStyle(btn);
            btnGold.normal.background = goldT; btnGold.hover.background = goldHoverT; btnGold.active.background = btnDownT;
            btnGold.normal.textColor = new Color(0.02f, 0.07f, 0.1f); btnGold.hover.textColor = new Color(0.02f, 0.07f, 0.1f);
            field = new GUIStyle { font = font, fontSize = 20, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(12, 12, 4, 4), border = new RectOffset(8, 8, 8, 8) };
            field.normal.background = btnT; field.focused.background = btnHoverT; field.normal.textColor = Color.white; field.focused.textColor = Color.white;
            area = new GUIStyle { border = new RectOffset(10, 10, 10, 10) };
        }

        // The interface font. On the desktop, Bahnschrift from the system (Segoe UI or Arial where it's missing). A browser
        // build can't reach the system's fonts, so it uses DejaVu Sans Condensed, bundled in Resources/AdNostra/Fonts,
        // which has every symbol the interface draws (◆ ⚗ ⬡ ☠ ✕ …).
        public static Font MakeFont()
        {
            if (WebClock.IsWeb)
            {
                var f = Resources.Load<Font>("AdNostra/Fonts/DejaVuSansCondensed");
                return f ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            return Font.CreateDynamicFontFromOSFont(new[] { "Bahnschrift", "Segoe UI", "Segoe UI Symbol", "Arial" }, 16);
        }

        // The Ad-Nostra sigil, as on the title stage: an outer ring, a fainter inner ring, and two crossed triangles,
        // drawn as anti-aliased white lines (tinted when drawn)
        static Texture2D SigilTexture(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            var px = new Color32[n * n];
            var tri = new Vector2[6];
            for (int k = 0; k < 6; k++) { float a = Mathf.PI / 2 + k * Mathf.PI / 3; tri[k] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.40f; }
            float line = 1.6f / n;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var p = new Vector2((x + 0.5f) / n - 0.5f, (y + 0.5f) / n - 0.5f) * 1;
                    float r = p.magnitude, a = 0;
                    a = Mathf.Max(a, Mathf.Clamp01(1 - Mathf.Abs(r - 0.47f) / line));               // outer ring
                    a = Mathf.Max(a, 0.45f * Mathf.Clamp01(1 - Mathf.Abs(r - 0.43f) / (line * 0.7f)));   // fine second ring
                    a = Mathf.Max(a, 0.35f * Mathf.Clamp01(1 - Mathf.Abs(r - 0.18f) / (line * 0.7f)));   // inner ring
                    for (int k = 0; k < 6; k++)
                    {   // triangle edges: vertices 0-2-4 and 1-3-5
                        Vector2 v0 = tri[k], v1 = tri[(k + 2) % 6];
                        Vector2 e = v1 - v0; float h = Mathf.Clamp01(Vector2.Dot(p - v0, e) / e.sqrMagnitude);
                        float d = (p - (v0 + e * h)).magnitude;
                        a = Mathf.Max(a, 0.8f * Mathf.Clamp01(1 - d / line));
                    }
                    // tick marks around the outer ring
                    float ang = Mathf.Atan2(p.y, p.x) / (Mathf.PI * 2) * 72;
                    if (r > 0.485f && r < 0.5f && Mathf.Abs(ang - Mathf.Round(ang)) < 0.08f) a = Mathf.Max(a, 0.6f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            t.SetPixels32(px); t.Apply(true, true);
            return t;
        }

        // a rounded rectangle, for 9-slicing
        static Texture2D Round(int size, float r, Color fill, Color edge, float edgeW) => Round(size, r, fill, edge, edgeW, fill);

        // with fillBottom different from fill, the fill shades from fill at the top to fillBottom at the bottom, and a
        // faint highlight runs just inside the top edge
        static Texture2D Round(int size, float r, Color fill, Color edge, float edgeW, Color fillBottom)
        {
            bool grad = fill != fillBottom; var top = fill;
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, r, size - r), cy = Mathf.Clamp(y + 0.5f, r, size - r);
                    float d = r - Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                    float a = Mathf.Clamp01(d + 0.5f);
                    if (grad)
                    {
                        float v = (y + 0.5f) / size;   // 0 at the bottom row, 1 at the top
                        fill = Color.Lerp(fillBottom, top, Mathf.SmoothStep(0, 1, v));
                        if (y >= size - edgeW - 3 && y < size - edgeW - 1) fill = Color.Lerp(fill, new Color(1, 1, 1, fill.a), 0.07f);
                    }
                    var c = edgeW > 0 && d < edgeW ? Color.Lerp(edge, fill, Mathf.Clamp01(d - edgeW + 1)) : fill;
                    c.a *= a; px[y * size + x] = c;
                }
            t.SetPixels(px); t.Apply();
            return t;
        }

        // ---------------------------------------------------------------- drawing helpers
        static readonly System.Text.RegularExpressions.Regex TAGS = new System.Text.RegularExpressions.Regex("<color=[^>]*>|</color>");

        void Text(Rect r, string s, int size, Color c, TextAnchor a = TextAnchor.UpperLeft, bool bold = false, bool shadow = true, bool wrap = false)
        {
            txt.fontSize = size; txt.alignment = a; txt.wordWrap = wrap; txt.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            if (shadow)
            {
                txt.normal.textColor = new Color(0, 0, 0, c.a * 0.7f);
                GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), s.IndexOf('<') < 0 ? s : TAGS.Replace(s, ""), txt);
            }
            txt.normal.textColor = c;
            GUI.Label(r, s, txt);
        }

        float TextH(string s, int size, float w)
        {
            txt.fontSize = size; txt.wordWrap = true; txt.fontStyle = FontStyle.Normal;
            return txt.CalcHeight(new GUIContent(s), w);
        }

        void Panel(Rect r, bool soft = false, bool block = true)
        {
            if (!soft && Event.current.type == EventType.Repaint) GUI.DrawTexture(new Rect(r.x - 14, r.y - 8, r.width + 28, r.height + 30), shadowT, ScaleMode.StretchToFill);
            area.normal.background = soft ? softT : panelT;
            GUI.Box(r, GUIContent.none, area);
            if (block) uiRects.Add(r);
        }

        void Fill(Rect r, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = o; }
        void Tex(Rect r, Texture2D t, Color c) { var o = GUI.color; GUI.color = c; area.normal.background = t; GUI.Box(r, GUIContent.none, area); GUI.color = o; }

        void Bar(Rect r, float k, Color c, string label = null, float trail = -1, int size = 14)
        {
            Tex(r, trackT, Color.white);
            k = Mathf.Clamp01(k);
            if (trail > k) Tex(new Rect(r.x, r.y, Mathf.Max(r.height, r.width * trail), r.height), fillT, new Color(1, 0.9f, 0.85f, 0.55f));
            if (k > 0.001f)
            {
                Tex(new Rect(r.x, r.y, Mathf.Max(r.height, r.width * k), r.height), fillT, c);
                Tex(new Rect(r.x, r.y, Mathf.Max(r.height, r.width * k), r.height * 0.45f), fillT, new Color(1, 1, 1, 0.16f));
            }
            if (label != null) Text(r, label, size, Color.white, TextAnchor.MiddleCenter, true);
        }

        bool Button(Rect r, string label, bool gold = false, bool enabled = true)
        {
            uiRects.Add(r);
            var old = GUI.enabled; GUI.enabled = enabled;
            if (Event.current.type == EventType.Repaint) GUI.DrawTexture(new Rect(r.x - 6, r.y - 2, r.width + 12, r.height + 12), shadowT, ScaleMode.StretchToFill);
            bool b = GUI.Button(r, label, gold ? btnGold : btn);
            GUI.enabled = old;
            return b;
        }

        void Key(Rect r, string k)
        {
            Tex(r, keyT, Color.white);
            Text(r, k, 13, new Color(0.08f, 0.06f, 0.03f), TextAnchor.MiddleCenter, true, false);
        }

        // a map marker: a round dot with a dark outline (and a soft glow when lit), centred on p
        void Pin(Vector2 p, float s, Color c, bool lit = true)
        {
            // drawn whole (not 9-sliced like the panels, which squares off small circles)
            if (Event.current.type != EventType.Repaint) return;
            var o = GUI.color;
            if (lit) { GUI.color = new Color(c.r, c.g, c.b, 0.22f * c.a); GUI.DrawTexture(new Rect(p.x - s, p.y - s, s * 2, s * 2), glowT, ScaleMode.StretchToFill); }
            GUI.color = new Color(0.03f, 0.03f, 0.04f, 0.85f * c.a); GUI.DrawTexture(new Rect(p.x - s / 2 - 2, p.y - s / 2 - 2, s + 4, s + 4), dotT, ScaleMode.StretchToFill);
            GUI.color = c; GUI.DrawTexture(new Rect(p.x - s / 2, p.y - s / 2, s, s), dotT, ScaleMode.StretchToFill);
            GUI.color = new Color(1, 1, 1, 0.45f * c.a); GUI.DrawTexture(new Rect(p.x - s * 0.22f, p.y - s * 0.32f, s * 0.3f, s * 0.3f), dotT, ScaleMode.StretchToFill);   // a small highlight
            GUI.color = o;
        }

        Vector2? ToGui(Vector3 world)
        {
            var sp = G.cam.WorldToScreenPoint(world);
            if (sp.z <= 0.1f) return null;
            return new Vector2(sp.x, Screen.height - sp.y) / S;
        }

        static string Armour(int pl) => Crafting.ARMOUR.Count > 0 ? Crafting.ARMOUR[Mathf.Clamp(pl, 0, Crafting.ARMOUR.Count - 1)].name : "";

        // ---------------------------------------------------------------- frame
        void Update()
        {
            Vector2 m = Input.mousePosition; m.y = Screen.height - m.y;
            if (S > 0) m /= S;
            MouseOverUI = false;
            foreach (var r in uiRects) if (r.Contains(m)) { MouseOverUI = true; break; }
            if (G != null && (G.paused || G.dialogueOpen || G.mode != Game.Mode.World || G.ui != null)) MouseOverUI = true;
            hurtT -= Time.unscaledDeltaTime;
        }

        void OnGUI()
        {
            if (G == null) return;
            Setup();
            S = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(S, S, 1));
            if (Event.current.type == EventType.Layout) uiRects.Clear();
            W = Screen.width / S; H = 1080;
            switch (G.mode)
            {
                case Game.Mode.Loading: Loading(); break;
                case Game.Mode.Menu: case Game.Mode.Create: Title(); break;
                case Game.Mode.World: World(); break;
            }
            if (Quality.showFps) Text(new Rect(W - 330, H - 30, 320, 24), Mathf.RoundToInt(Quality.fps) + " FPS · " + Quality.NAMES[(int)Quality.tier], 15, Quality.fps >= 50 ? GREEN : Quality.fps >= 30 ? ACCENT : RED, TextAnchor.MiddleRight);
        }

        // ---------------------------------------------------------------- loading
        // The pre-title loading screen, as the browser version had it: the name in wide-set capitals, ice white with a
        // cyan glow and a cyan bar for the hyphen; ANNO DOMINI 2137; a hairline that fills as the game loads; and
        // ESTABLISHING UPLINK TO AD-NOSTRA, breathing slowly.
        static readonly Color ICE = new Color(0.9f, 0.96f, 1f), STEEL = new Color(0.5f, 0.64f, 0.76f), UPLINK = new Color(0.2f, 0.84f, 1f);
        static readonly Color EMBER = new Color(1f, 0.58f, 0.34f);   // the subtitle, THE RUINED WAR
        float menuFade = 1;

        // stars drifting slowly up the loading screen (positions 0..1, speed, size, twinkle phase), made once
        static Vector4[] stars; float loadStart = -1;

        void Loading()
        {
            menuFade = 1;
            if (loadStart < 0) loadStart = Time.unscaledTime;
            float t = Time.unscaledTime - loadStart, now = Time.unscaledTime;
            float intro = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / 1.6f));   // everything eases in over the first moments
            GUI.DrawTexture(new Rect(0, 0, W, H), uplinkT, ScaleMode.StretchToFill);
            float cx = W / 2, y = H * 0.38f;
            var o = GUI.color;

            // drifting stars
            if (stars == null)
            {
                var rnd = new System.Random(2137); stars = new Vector4[140];
                for (int i = 0; i < stars.Length; i++) stars[i] = new Vector4((float)rnd.NextDouble(), (float)rnd.NextDouble(), 0.004f + 0.012f * (float)rnd.NextDouble(), (float)rnd.NextDouble() * 6.28f);
            }
            foreach (var st in stars)
            {
                float sy = Mathf.Repeat(st.y - now * st.z, 1), sz = 1.5f + st.z * 160;
                float a = (0.25f + 0.35f * Mathf.Sin(now * 1.3f + st.w)) * intro * Mathf.SmoothStep(0, 1, Mathf.Clamp01(sy / 0.15f)) * Mathf.SmoothStep(0, 1, Mathf.Clamp01((1 - sy) / 0.15f));
                if (a <= 0.01f) continue;
                GUI.color = new Color(0.7f, 0.9f, 1f, a);
                GUI.DrawTexture(new Rect(st.x * W - sz / 2, sy * H - sz / 2, sz, sz), dotT);
            }

            // the sigil, large and faint, turning slowly behind the name; a second copy turning the other way
            float sig = 760, px = GUI.matrix.m00;
            var keep = GUI.matrix;
            GUIUtility.RotateAroundPivot(now * 4f, new Vector2(cx, y + 20) * px);
            GUI.color = new Color(UPLINK.r, UPLINK.g, UPLINK.b, 0.10f * intro);
            GUI.DrawTexture(new Rect(cx - sig / 2, y + 20 - sig / 2, sig, sig), sigilT);
            GUI.matrix = keep;
            GUIUtility.RotateAroundPivot(-now * 2.5f, new Vector2(cx, y + 20) * px);
            GUI.color = new Color(UPLINK.r, UPLINK.g, UPLINK.b, 0.05f * intro);
            GUI.DrawTexture(new Rect(cx - sig * 0.68f, y + 20 - sig * 0.68f, sig * 1.36f, sig * 1.36f), sigilT);
            GUI.matrix = keep;

            // a soft glow behind the name, breathing
            float breatheG = 0.85f + 0.15f * Mathf.Sin(now * 1.1f);
            GUI.color = new Color(UPLINK.r, UPLINK.g, UPLINK.b, 0.22f * intro * breatheG);
            GUI.DrawTexture(new Rect(cx - 620, y - 190, 1240, 380), glowT);
            GUI.color = o;

            // the name rises a little into place as it fades in, then a light sweeps across it every few seconds
            float rise = (1 - intro) * 18;
            Spaced(cx, y + rise, "AD-NOSTRA", 120, new Color(ICE.r, ICE.g, ICE.b, intro), true, 0.2f, TextAnchor.MiddleCenter, UPLINK);
            float sweep = Mathf.Repeat(t - 1.2f, 5f) / 1.4f;
            if (t > 1.2f && sweep < 1)
            {
                float sx = Mathf.Lerp(cx - 760, cx + 760, sweep), fade = Mathf.Sin(sweep * Mathf.PI);
                GUI.color = new Color(1, 1, 1, 0.16f * fade);
                GUI.DrawTexture(new Rect(sx - 70, y - 85, 140, 170), glowT);
                GUI.color = o;
            }
            // the subtitle in ember, then the date
            Spaced(cx, y + 98 + rise * 0.6f, "THE RUINED WAR", 30, new Color(EMBER.r, EMBER.g, EMBER.b, intro), true, 0.55f, TextAnchor.MiddleCenter);
            Spaced(cx, y + 140 + rise * 0.5f, "ANNO DOMINI 2137", 15, new Color(STEEL.r, STEEL.g, STEEL.b, intro * 0.85f), false, 0.55f, TextAnchor.MiddleCenter);

            // the progress bar: a track, the fill with a bright leading spark, the percentage and what is loading
            float lw = 640, ly = y + 192;
            float k = Mathf.Clamp01(G.loadProgress);
            if (k < shownProgress - 0.25f) shownProgress = k;   // a second wait (entering before everything loaded) starts its bar afresh
            if (Event.current.type == EventType.Repaint) shownProgress = Mathf.MoveTowards(shownProgress, k, Time.unscaledDeltaTime * 2.5f);
            Fill(new Rect(cx - lw / 2, ly, lw, 1.5f), new Color(0.14f, 0.3f, 0.36f, 0.9f * intro));
            Fill(new Rect(cx - lw / 2 - 1, ly - 4, 1.5f, 9.5f), new Color(0.3f, 0.6f, 0.7f, 0.8f * intro));
            Fill(new Rect(cx + lw / 2 - 0.5f, ly - 4, 1.5f, 9.5f), new Color(0.3f, 0.6f, 0.7f, 0.8f * intro));
            if (shownProgress > 0.001f)
            {
                float fx = cx - lw / 2 + lw * shownProgress;
                Fill(new Rect(cx - lw / 2, ly - 0.5f, lw * shownProgress, 2.5f), new Color(UPLINK.r, UPLINK.g, UPLINK.b, 0.95f));
                GUI.color = new Color(UPLINK.r, UPLINK.g, UPLINK.b, 0.5f);
                GUI.DrawTexture(new Rect(fx - 40, ly - 14, 80, 30), glowT);
                GUI.color = o;
                Tex(new Rect(fx - 3, ly - 2, 6, 6), dotT, Color.white);
            }
            string what = string.IsNullOrEmpty(G.loadWhat) ? "" : ("LOADING " + G.loadWhat.Replace('_', ' ')).ToUpperInvariant();
            if (what.Length > 0) Spaced(cx - lw / 2, ly + 22, what, 13, new Color(STEEL.r, STEEL.g, STEEL.b, 0.8f * intro), false, 0.35f, TextAnchor.MiddleLeft);
            Spaced(cx + lw / 2, ly + 22, Mathf.RoundToInt(shownProgress * 100) + "%", 13, new Color(UPLINK.r, UPLINK.g, UPLINK.b, 0.9f * intro), false, 0.25f, TextAnchor.MiddleRight);
            float breathe = 0.72f + 0.28f * Mathf.Sin(now * 2.2f);
            Spaced(cx, ly + 66, "ESTABLISHING UPLINK TO AD-NOSTRA", 17, new Color(STEEL.r, STEEL.g, STEEL.b, breathe * intro), false, 0.42f, TextAnchor.MiddleCenter);

            // fine corner brackets framing the screen, and quiet status lines in the corners
            var fc = new Color(UPLINK.r, UPLINK.g, UPLINK.b, 0.45f * intro);
            const float M = 48, L = 46;
            Fill(new Rect(M, M, L, 1.5f), fc); Fill(new Rect(M, M, 1.5f, L), fc);
            Fill(new Rect(W - M - L, M, L, 1.5f), fc); Fill(new Rect(W - M - 1.5f, M, 1.5f, L), fc);
            Fill(new Rect(M, H - M - 1.5f, L, 1.5f), fc); Fill(new Rect(M, H - M - L, 1.5f, L), fc);
            Fill(new Rect(W - M - L, H - M - 1.5f, L, 1.5f), fc); Fill(new Rect(W - M - 1.5f, H - M - L, 1.5f, L), fc);
            var dim = new Color(STEEL.r, STEEL.g, STEEL.b, 0.55f * intro);
            Spaced(M + 14, M + 24, "CONCORD NETWORK  ·  NODE 07", 12, dim, false, 0.35f, TextAnchor.MiddleLeft);
            Spaced(W - M - 14, M + 24, "SIGNAL " + (92 + Mathf.RoundToInt(4 * Mathf.Sin(now * 0.7f))) + "%", 12, dim, false, 0.35f, TextAnchor.MiddleRight);
            Spaced(M + 14, H - M - 24, "AFTER THE CATHARSIS", 12, dim, false, 0.35f, TextAnchor.MiddleLeft);
            Spaced(W - M - 14, H - M - 24, "CONCORD BUILD 2137.05", 12, dim, false, 0.35f, TextAnchor.MiddleRight);
            GUI.color = o;

            if (Models.error != null) Text(new Rect(W / 2 - 400, H * 0.8f, 800, 60), "<color=#ff8a8a>" + Models.error + "</color>\nThe game will use stand-ins for missing models.", 15, TEXT, TextAnchor.UpperCenter, false, true, true);
        }
        float shownProgress;

        // Text with wide letter spacing (spacing in ems), centred or left-aligned on x, vertically centred on y. With a
        // glow colour it is drawn first as a soft halo (the text repeated in rings around itself, faint). A '-' becomes
        // a short glowing bar in the glow colour, as in the AD-NOSTRA logotype.
        readonly List<float> glyphW = new List<float>();
        float Spaced(float x, float y, string s, int size, Color c, bool bold, float spacing, TextAnchor anchor, Color? glow = null)
        {
            txt.fontSize = size; txt.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal; txt.alignment = TextAnchor.MiddleLeft; txt.wordWrap = false;
            float gap = size * spacing, dash = size * 0.42f, total = 0;
            glyphW.Clear();
            for (int i = 0; i < s.Length; i++)
            {
                float w = s[i] == '-' && glow.HasValue ? dash : txt.CalcSize(new GUIContent(s[i].ToString())).x;
                glyphW.Add(w); total += w + (i < s.Length - 1 ? gap : 0);
            }
            float x0 = anchor == TextAnchor.MiddleCenter ? x - total / 2 : anchor == TextAnchor.MiddleRight ? x - total : x, h = size * 1.5f;
            if (glow.HasValue)
            {   // one soft glow behind the whole word, and a faint single-pixel shadow under it for crisp edges
                var g = glow.Value; var o = GUI.color;
                GUI.color = new Color(g.r, g.g, g.b, 0.16f * c.a);
                GUI.DrawTexture(new Rect(x0 - size * 0.6f, y - size * 0.95f, total + size * 1.2f, size * 1.9f), glowT, ScaleMode.StretchToFill);
                GUI.color = o;
                DrawGlyphs(x0 + 1, y + 2, s, h, gap, dash, new Color(0, 0, 0, 0.35f * c.a), new Color(0, 0, 0, 0.35f * c.a), true);
            }
            DrawGlyphs(x0, y, s, h, gap, dash, c, glow ?? c, glow.HasValue);
            return total;
        }

        void DrawGlyphs(float x, float y, string s, float h, float gap, float dash, Color c, Color barC, bool bars)
        {
            txt.normal.textColor = c;
            float px = Mathf.Max(0.0001f, GUI.matrix.m00);   // GUI units -> screen pixels: snap each letter to a whole pixel
            float Snap(float v) => Mathf.Round(v * px) / px;
            y = Snap(y);
            for (int i = 0; i < s.Length; i++)
            {
                float w = glyphW[i]; float sx = Snap(x);
                if (bars && s[i] == '-')
                {
                    float bh = txt.fontSize * 0.13f;
                    Tex(new Rect(sx, Snap(y - bh / 2 + txt.fontSize * 0.04f), w, bh), fillT, new Color(barC.r, barC.g, barC.b, c.a < 0.5f ? c.a : 1));
                }
                else GUI.Label(new Rect(sx, Snap(y - h / 2), w + 8, h), s[i].ToString(), txt);
                x += w + gap;
            }
        }

        // ---------------------------------------------------------------- the title screen
        // The title screen, laid out as the browser version's: the logotype top left over a short cyan rule and ANNO
        // DOMINI 2137 · AFTER THE CATHARSIS, the menu as plain spaced capitals below it, the Governor's name top right,
        // the build line bottom left and how many Ascendants are online bottom right. The stage (TitleStage) is behind.
        static readonly Color MENU = new Color(0.93f, 0.95f, 0.97f), MENU_HOT = new Color(0.45f, 0.9f, 1f), FAINT = new Color(0.62f, 0.67f, 0.72f, 0.75f);
        int menuOnline; float onlineT;
        readonly Dictionary<string, float> hoverK = new Dictionary<string, float>();

        void Title()
        {
            if (G.mode == Game.Mode.Create) page = "create";
            // laid out for a wide screen (2338 x 1080, as the browser version's); narrower screens scale it down so
            // the logotype and the Governor's name never meet, and the footer stays on the bottom edge
            float k = Mathf.Min(1, W / 2338f);
            var keepM = GUI.matrix; float keepW = W, keepH = H;
            if (k < 1) { GUI.matrix = Matrix4x4.Scale(new Vector3(S * k, S * k, 1)); W /= k; H /= k; }
            GUI.DrawTexture(new Rect(0, 0, 1300, H), shadeT, ScaleMode.StretchToFill);
            float now = Time.unscaledTime;
            if (page != lastPage || menuFade > 0) { lastPage = page; pageT = now; }
            TitleAtmosphere(now);
            Spaced(240, 140, "AD-NOSTRA", 136, ICE, false, 0.14f, TextAnchor.MiddleLeft, new Color(0.5f, 0.82f, 1f));
            Fill(new Rect(247, 259, 112, 2), new Color(UPLINK.r, UPLINK.g, UPLINK.b, 0.95f));
            {   // a glint running along the short rule under the name every few seconds
                float g = Mathf.Repeat(now, 4.5f) / 0.9f;
                if (g < 1) { var o2 = GUI.color; GUI.color = new Color(1, 1, 1, Mathf.Sin(g * Mathf.PI) * 0.9f); GUI.DrawTexture(new Rect(247 + 112 * g - 14, 252, 28, 16), glowT); GUI.color = o2; }
            }
            Spaced(385, 259, "THE RUINED WAR", 30, EMBER, true, 0.5f, TextAnchor.MiddleLeft);
            Spaced(247, 296, "ANNO DOMINI 2137  ·  AFTER THE CATHARSIS", 16, new Color(0.78f, 0.82f, 0.86f, 0.7f), false, 0.42f, TextAnchor.MiddleLeft);
            if (page != "create") G.stage?.EndPreview();
            switch (page)
            {
                case "create": Create(); break;
                case "ascendants": Ascendants(); break;
                case "settings": Settings(new Rect(240, 320, 560, 640)); if (Button(new Rect(240, 980, 200, 52), "BACK")) page = "main"; break;
                case "savedata": SaveDataPanel(new Rect(240, 300, 660, 660), false); if (Button(new Rect(240, 980, 200, 52), "BACK")) { page = "main"; saveImport = null; saveMsg = null; } break;   // Hud.SaveData.cs
                case "codex": Codex(); break;
                default: MainMenu(); break;
            }
            // the loading screen dissolves into the title
            if (menuFade > 0)
            {
                if (Event.current.type == EventType.Repaint) menuFade = Mathf.Max(0, menuFade - Time.unscaledDeltaTime * 1.2f);
                var o = GUI.color; GUI.color = new Color(1, 1, 1, Mathf.SmoothStep(0, 1, menuFade));
                GUI.DrawTexture(new Rect(0, 0, W, H), uplinkT, ScaleMode.StretchToFill);
                GUI.color = o;
            }
            if (!Models.AllLoaded)   // the rest of the models load behind the title
                Spaced(247, H - 58, "PREPARING THE CITY  ·  " + Mathf.RoundToInt(Models.Progress * 100) + "%", 15, new Color(FAINT.r, FAINT.g, FAINT.b, 0.55f + 0.2f * Mathf.Sin(now * 2.2f)), false, 0.3f, TextAnchor.MiddleLeft);
            GUI.matrix = keepM; W = keepW; H = keepH;
            TitleCrack();
        }

        // Darius's shot: the screen cracks from where his muzzle points, then knits back together under his palm, the
        // cracks drawing in to the point of impact with a cyan glow. Drawn in screen pixels, over everything.
        void TitleCrack()
        {
            var st = G.stage;
            if (st == null || st.crackShow <= 0.001f || Event.current.type != EventType.Repaint) return;
            var keep = GUI.matrix; GUI.matrix = Matrix4x4.identity;
            float sw = Screen.width, sh = Screen.height, heal = st.crackHeal;
            float size = Mathf.Max(sw, sh) * 1.25f * Mathf.Lerp(1, 0.06f, Mathf.SmoothStep(0, 1, heal));
            var c = st.crackAt;
            var r = new Rect(c.x - size / 2, c.y - size / 2, size, size);
            var o = GUI.color;
            // a faint darkening where the glass took the round, then the cracks, white going to cyan as they mend
            GUI.color = new Color(0, 0, 0, 0.35f * st.crackShow * (1 - heal));
            GUI.DrawTexture(new Rect(c.x - 90, c.y - 90, 180, 180), glowT, ScaleMode.StretchToFill);
            var col = Color.Lerp(new Color(0.92f, 0.97f, 1f), new Color(0.3f, 0.88f, 1f), Mathf.Clamp01(heal * 3));
            GUI.color = new Color(col.r, col.g, col.b, st.crackShow * (1 - heal * heal));
            GUI.DrawTexture(r, TitleStage.CrackTex, ScaleMode.StretchToFill);
            if (heal > 0)
            {   // the mending glow, flaring as the last of it closes
                float g = Mathf.Sin(Mathf.Clamp01(heal) * Mathf.PI) * st.crackShow;
                GUI.color = new Color(0.3f, 0.88f, 1f, 0.55f * g);
                float gs = 260 + 420 * heal;
                GUI.DrawTexture(new Rect(c.x - gs / 2, c.y - gs / 2, gs, gs), glowT, ScaleMode.StretchToFill);
            }
            GUI.color = o; GUI.matrix = keep;
        }

        string lastPage; float pageT; int menuIndex;

        // the title screen's atmosphere over the 3D stage: warm dust drifting in the low sun, a fine vertical rule
        // beside the menu, and corner brackets framing the screen
        static Vector4[] motes;
        void TitleAtmosphere(float now)
        {
            if (motes == null)
            {
                var rnd = new System.Random(7); motes = new Vector4[70];
                for (int i = 0; i < motes.Length; i++) motes[i] = new Vector4((float)rnd.NextDouble(), (float)rnd.NextDouble(), 0.004f + 0.01f * (float)rnd.NextDouble(), (float)rnd.NextDouble() * 6.28f);
            }
            var o = GUI.color;
            // warm dust by day, golden at sunset, pale fireflies at night
            float e = G.world != null && G.world.day != null ? G.world.day.SunElevation : 20;
            float day = Mathf.SmoothStep(0, 1, Mathf.Clamp01((e + 8) / 12f)), gold = 1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01((e - 18) / 20f));
            var moteC = Color.Lerp(new Color(0.75f, 1f, 0.6f, 1.6f), Color.Lerp(new Color(1f, 0.95f, 0.85f, 0.8f), new Color(1f, 0.85f, 0.6f, 1), gold), day);
            foreach (var m in motes)
            {
                float mx = Mathf.Repeat(m.x + now * m.z * 0.6f + 0.02f * Mathf.Sin(now * 0.3f + m.w), 1), my = Mathf.Repeat(m.y - now * m.z * 0.25f, 1);
                float sz = 2 + m.z * 300, a = (0.10f + 0.12f * Mathf.Sin(now * 0.8f + m.w)) * Mathf.SmoothStep(0, 1, Mathf.Clamp01(my / 0.2f));
                if (a <= 0.01f) continue;
                GUI.color = new Color(moteC.r, moteC.g, moteC.b, a * moteC.a);
                GUI.DrawTexture(new Rect(mx * W - sz / 2, my * H - sz / 2, sz, sz), dotT);
            }
            // the rule beside the menu, fading out at both ends
            GUI.color = new Color(UPLINK.r, UPLINK.g, UPLINK.b, 0.35f);
            GUI.DrawTexture(new Rect(214, 330, 1.5f, 160), Texture2D.whiteTexture);
            GUI.color = new Color(UPLINK.r, UPLINK.g, UPLINK.b, 0.12f);
            GUI.DrawTexture(new Rect(214, 490, 1.5f, 340), Texture2D.whiteTexture);
            GUI.color = o;
            var fc = new Color(UPLINK.r, UPLINK.g, UPLINK.b, 0.4f);
            const float M = 44, L = 40;
            Fill(new Rect(M, M, L, 1.5f), fc); Fill(new Rect(M, M, 1.5f, L), fc);
            Fill(new Rect(W - M - L, M, L, 1.5f), fc); Fill(new Rect(W - M - 1.5f, M, 1.5f, L), fc);
            Fill(new Rect(M, H - M - 1.5f, L, 1.5f), fc); Fill(new Rect(M, H - M - L, 1.5f, L), fc);
            Fill(new Rect(W - M - L, H - M - 1.5f, L, 1.5f), fc); Fill(new Rect(W - M - 1.5f, H - M - L, 1.5f, L), fc);
        }

        // one line of the menu: spaced capitals that turn cyan, with a bar of light, under the mouse. The items slide
        // in one after another when the menu appears.
        bool MenuItem(float y, string label, string note = null)
        {
            const float x0 = 290;
            float appear = Mathf.Clamp01((Time.unscaledTime - pageT - 0.08f * menuIndex++) / 0.45f);
            appear = 1 - (1 - appear) * (1 - appear) * (1 - appear);   // ease out
            float x = x0 - 28 * (1 - appear);
            var r = new Rect(x0 - 40, y - 34, 640, 68);
            uiRects.Add(r);
            bool hot = r.Contains(Event.current.mousePosition) && appear > 0.6f;
            // ease in and out of the hover instead of jumping
            hoverK.TryGetValue(label, out float hk);
            if (Event.current.type == EventType.Repaint) { hk = Mathf.MoveTowards(hk, hot ? 1 : 0, Time.unscaledDeltaTime * 7); hoverK[label] = hk; }
            float e = hk * hk * (3 - 2 * hk);
            if (e > 0.01f)
            {
                var o = GUI.color; GUI.color = new Color(MENU_HOT.r, MENU_HOT.g, MENU_HOT.b, 0.16f * e);
                GUI.DrawTexture(new Rect(x - 34, y - 28, 560 * e, 56), sweepT, ScaleMode.StretchToFill);
                GUI.color = o;
                Fill(new Rect(x - 34, y - 18 * e, 3, 36 * e), new Color(MENU_HOT.r, MENU_HOT.g, MENU_HOT.b, e));
                GUI.color = new Color(MENU_HOT.r, MENU_HOT.g, MENU_HOT.b, 0.6f * e); GUI.DrawTexture(new Rect(x - 46, y - 10, 28, 20), glowT); GUI.color = o;
            }
            var lc = Color.Lerp(MENU, MENU_HOT, e); lc.a *= appear;
            float w = Spaced(x + 10 * e, y, label, 36, lc, true, 0.3f, TextAnchor.MiddleLeft);
            if (note != null) { var nc = FAINT; nc.a *= appear; Spaced(x + w + 34 + 10 * e, y + 2, note, 16, nc, false, 0.25f, TextAnchor.MiddleLeft); }
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        void MainMenu()
        {
            menuIndex = 0;
            float y = 348;
            const float STEP = 97;
            var cur = Roster.Current;
            if (cur != null && !cur.resident)
            {
                var c = Data.Class(cur.cls);
                if (MenuItem(y, "CONTINUE", (cur.name + "  ·  LV " + cur.level + " " + c.name).ToUpperInvariant())) G.PlayAscendant(cur);
                y += STEP;
            }
            if (MenuItem(y, "NEW ASCENDANT")) { page = "create"; draft = null; }
            y += STEP;
            if (Roster.All.Count > 0) { if (MenuItem(y, "ASCENDANTS", Roster.All.Count.ToString())) page = "ascendants"; y += STEP; }
            if (MenuItem(y, "CODEX")) page = "codex";
            y += STEP;
            if (MenuItem(y, "SETTINGS")) page = "settings";
            y += STEP;
            if (MenuItem(y, "SAVE DATA", "EXPORT · IMPORT")) { page = "savedata"; saveMsg = null; saveImport = null; }
            y += STEP;
            if (!WebClock.IsWeb && MenuItem(y, "QUIT")) Application.Quit();   // a browser tab can't be quit from inside

            // the Governor, top right
            float rx = W - 250;
            var dep = G.GovernorToday();   // on a deputy's day, they hold the title (and the pedestal)
            Spaced(rx, 104, dep != null ? "DEPUTY GOVERNOR OF AD-NOSTRA" : "GOVERNOR OF AD-NOSTRA", 24, new Color(0.25f, 0.85f, 1f), false, 0.42f, TextAnchor.MiddleRight);
            Spaced(rx, 184, (dep != null ? dep.name : "Croxian Mascar").ToUpperInvariant(), 68, ICE, false, 0.06f, TextAnchor.MiddleRight);
            var o = GUI.color; GUI.color = new Color(UPLINK.r, UPLINK.g, UPLINK.b, 0.9f);
            GUI.DrawTexture(new Rect(rx - 470, 253, 470, 2), fadeLineT, ScaleMode.StretchToFill);
            GUI.color = o;
            // the hour over Ad-Nostra (the scene behind follows it)
            float se = G.world != null && G.world.day != null ? G.world.day.SunElevation : 20;
            Spaced(rx, 288, DayCycle.Clock + "  ·  " + DayCycle.Phase(se) + " OVER THE SAVANNAH", 18, FAINT, false, 0.35f, TextAnchor.MiddleRight);
            // a line from whoever holds the pedestal, changed each time they act (TitleStage)
            var st = G.stage;
            if (st != null && !string.IsNullOrEmpty(st.Quote))
            {
                float qa = Mathf.Clamp01(st.QuoteAge / 0.9f);
                Text(new Rect(rx - 820, 318, 820, 120), "<i>\u201C" + st.Quote + "\u201D</i>", 24, new Color(ICE.r, ICE.g, ICE.b, 0.88f * qa), TextAnchor.UpperRight, false, true, true);
            }

            // the footer
            float fy = H - 95;
            Spaced(245, fy, ("CONCORD BUILD 2137.05  ·  UNITY EDITION  ·  " + Quality.NAMES[(int)Quality.tier] + " GRAPHICS").ToUpperInvariant(), 20, FAINT, false, 0.3f, TextAnchor.MiddleLeft);
            if (menuOnline == 0) menuOnline = Random.Range(3900, 5200);
            if (Event.current.type == EventType.Repaint && (onlineT -= Time.unscaledDeltaTime) <= 0) { onlineT = Random.Range(3f, 7f); menuOnline += Random.Range(-14, 19); }
            float ow = Spaced(rx, fy, menuOnline.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture) + " ASCENDANTS ONLINE", 20, FAINT, false, 0.3f, TextAnchor.MiddleRight);
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 2.4f);
            Tex(new Rect(rx - ow - 36, fy - 9, 18, 18), dotT, new Color(GREEN.r, GREEN.g, GREEN.b, pulse));
        }

        // ---------------------------------------------------------------- the Ascendant maker
        // A panel on the left with three tabs (identity, appearance, class) and your Ascendant on the pedestal to the
        // right, live (TitleStage.Preview), turned by dragging. The draft is a SaveData that becomes the new save.
        SaveData draft; string makerTab = "identity"; bool capeTouched;

        SaveData Draft()
        {
            if (draft == null) { draft = new SaveData { name = "", visor = Data.D.visors[0], cls = Data.D.classes[0].id }; capeTouched = false; }
            return draft;
        }

        void PickRace(Races.Race r)
        {
            var d = Draft();
            d.race = r.id;
            var h = Races.HomeOf(r, d.homeworld); d.homeworld = h != null ? h.name : "";   // (the first, unless it's one of this race's)
            if (System.Array.IndexOf(Appearance.Faces(r), d.face) < 0) d.face = "bare";
            if (!capeTouched) d.cape = r.ownCape;   // Erisian comes with her cape on
        }

        bool Swatch(Rect r, string hex, bool sel)
        {
            if (sel) Tex(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), slotSelT, Color.white);
            Tex(r, slotT, Color.white);
            if (string.IsNullOrEmpty(hex)) Text(r, "ORIG", 11, DIM, TextAnchor.MiddleCenter, true, false);
            else Tex(new Rect(r.x + 7, r.y + 7, r.width - 14, r.height - 14), fillT, Mats.Hex(hex));
            uiRects.Add(r);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        float SwatchRow(float x, float y, string label, string[] colours, ref string value)
        {
            Text(new Rect(x, y, 400, 22), label, 14, ACCENT, TextAnchor.UpperLeft, true);
            for (int i = 0; i < colours.Length; i++)
                if (Swatch(new Rect(x + i * 56, y + 26, 46, 46), colours[i], value == colours[i])) value = colours[i];
            return y + 82;
        }

        void Create()
        {
            var d = Draft();
            var race = Races.Get(d.race);
            var cls = Data.Class(d.cls);
            if (Event.current.type == EventType.Layout) G.stage?.Preview(d);

            var p = new Rect(240, 330, 760, 700);
            Panel(p);
            Text(new Rect(p.x + 30, p.y + 20, 700, 44), "ASCENDANT MAKER", 34, ACCENT, TextAnchor.UpperLeft, true);
            Text(new Rect(p.x + 30, p.y + 62, 700, 24), "Shape the one who answers Croxian Mascar's call.", 16, DIM);
            string[] tabs = { "identity", "appearance", "class", "bio" }, tabNames = { "1  IDENTITY", "2  APPEARANCE", "3  CLASS", "4  BIO" };
            float tw = (p.width - 60 - 3 * 10) / 4;
            for (int i = 0; i < 4; i++)
                if (Button(new Rect(p.x + 30 + i * (tw + 10), p.y + 100, tw, 48), tabNames[i], makerTab == tabs[i])) makerTab = tabs[i];
            Fill(new Rect(p.x + 30, p.y + 160, p.width - 60, 1), new Color(1, 1, 1, 0.08f));
            float x = p.x + 30, y = p.y + 176, w = p.width - 60;

            if (makerTab == "identity")
            {
                Text(new Rect(x, y, 300, 22), "NAME", 14, ACCENT, TextAnchor.UpperLeft, true);
                GUI.SetNextControlName("name");
                if (WebClock.IsWeb && (TouchControls.Active || WebClock.IsMobileBrowser))
                {
                    // on a phone, the browser's text box brings up the keyboard
                    if (GUI.Button(new Rect(x, y + 26, 460, 46), string.IsNullOrEmpty(d.name) ? "Tap to name your Ascendant" : d.name, field))
                    {
                        var s = WebClock.Prompt("Name your Ascendant", d.name ?? "");
                        if (s != null) { s = s.Trim(); d.name = s.Length > 18 ? s.Substring(0, 18) : s; }
                    }
                }
                else d.name = GUI.TextField(new Rect(x, y + 26, 460, 46), d.name ?? "", 18, field);
                uiRects.Add(new Rect(x, y + 26, 460, 46));
                y += 84;
                Text(new Rect(x, y, 300, 22), "GENDER", 14, ACCENT, TextAnchor.UpperLeft, true);
                Text(new Rect(x + w - 260, y, 260, 22), "Pronouns: " + Appearance.Pronouns(d.gender), 14, DIM, TextAnchor.UpperRight);
                float gw = (w - 2 * 10) / 3;
                for (int i = 0; i < 3; i++)
                    if (Button(new Rect(x + i * (gw + 10), y + 26, gw, 46), Appearance.GenderNames[i], d.gender == Appearance.Genders[i])) d.gender = Appearance.Genders[i];
                y += 84;
                Text(new Rect(x, y, 300, 22), "RACE", 14, ACCENT, TextAnchor.UpperLeft, true);
                float cw = (w - 16) / 2, ch = 118;
                for (int i = 0; i < Races.All.Length; i++)
                {
                    var r = Races.All[i];
                    var rc = new Rect(x + (i % 2) * (cw + 16), y + 28 + (i / 2) * (ch + 14), cw, ch);
                    bool sel = r.id == d.race;
                    Tex(rc, sel ? slotSelT : slotT, Color.white);
                    Fill(new Rect(rc.x + 12, rc.y + 12, rc.width - 24, 3), sel ? ACCENT : new Color(1, 1, 1, 0.08f));
                    Text(new Rect(rc.x + 20, rc.y + 18, rc.width - 40, 32), r.name, 24, sel ? ACCENT : TEXT, TextAnchor.UpperLeft, true);
                    Text(new Rect(rc.x + 20, rc.y + 50, rc.width - 40, 40), r.blurb, 15, DIM, TextAnchor.UpperLeft, false, false, true);
                    if (r.homes != null)   // where they come from
                    {
                        var hn = new System.Collections.Generic.List<string>(); foreach (var hm in r.homes) hn.Add(hm.name);
                        Text(new Rect(rc.x + 20, rc.y + 92, rc.width - 40, 20), "◉ " + string.Join("  ·  ", hn), 12, new Color(ACCENT.r, ACCENT.g, ACCENT.b, sel ? 0.95f : 0.6f), TextAnchor.UpperLeft, true);
                    }
                    uiRects.Add(rc);
                    if (GUI.Button(rc, GUIContent.none, GUIStyle.none)) PickRace(r);
                }
                // the homeworld: a choice where the race has more than one (Chompy, Grek)
                y += 28 + 2 * (ch + 14);
                var homes = race.homes ?? new Races.Home[0];
                var home = Races.HomeOf(race, d.homeworld);
                if (home != null) d.homeworld = home.name;
                Text(new Rect(x, y + 6, 160, 22), "HOMEWORLD", 14, ACCENT, TextAnchor.UpperLeft, true);
                float hw = (w - 160 - 10 * Mathf.Max(0, homes.Length - 1)) / Mathf.Max(1, homes.Length);
                for (int i = 0; i < homes.Length; i++)
                {
                    var hm = homes[i];
                    string lbl = (hm.name.Length > 16 ? "<size=15>" + hm.name + "</size>" : hm.name) + "\n<size=12><color=#a8b4bc>" + hm.system + "</color></size>";
                    if (Button(new Rect(x + 160 + i * (hw + 10), y - 4, hw, 52), lbl, hm == home)) d.homeworld = hm.name;
                }
            }
            else if (makerTab == "bio") BioEditor(d, new Rect(x, y, w, p.yMax - 24 - y));   // Hud.Bios.cs
            else if (makerTab == "appearance")
            {
                Text(new Rect(x, y, 300, 22), "FACE", 14, ACCENT, TextAnchor.UpperLeft, true);
                var faces = Appearance.Faces(race);
                float fw = (w - 3 * 10) / 4;
                for (int i = 0; i < faces.Length; i++)
                    if (Button(new Rect(x + i * (fw + 10), y + 26, fw, 46), Appearance.FaceName(race, faces[i]), d.face == faces[i])) d.face = faces[i];
                y += 82;
                Text(new Rect(x, y, 300, 22), "CAPE", 14, ACCENT, TextAnchor.UpperLeft, true);
                if (Button(new Rect(x, y + 26, fw, 46), "NO CAPE", !d.cape)) { d.cape = false; capeTouched = true; }
                if (Button(new Rect(x + fw + 10, y + 26, fw, 46), "CAPE", d.cape)) { d.cape = true; capeTouched = true; }
                if (race.ownCape) Text(new Rect(x + 2 * (fw + 10), y + 26, w - 2 * (fw + 10), 46), "Her own cape, sculpted with her armour.", 14, DIM, TextAnchor.MiddleLeft);
                y += 82;
                y = SwatchRow(x, y, "ARMOUR COLOUR", Appearance.ArmourColours, ref d.armourColour);
                if (race.skin) y = SwatchRow(x, y, "SKIN TONE", Appearance.SkinColours, ref d.skin);
                // a male (or non-binary) Grek is bald with a beard; a female Grek has braids instead
                if (race.hair)
                    y = SwatchRow(x, y, race.id == "grek" ? (d.gender == "female" ? "HAIR COLOUR" : "BEARD COLOUR") : Appearance.Bearded(race) && d.gender != "female" ? "HAIR AND BEARD" : "HAIR COLOUR", Appearance.HairColours, ref d.hair);
                if (!race.skin && !race.hair) { Text(new Rect(x, y, w, 40), "The Ascendant armour covers face and hair: pick a hood to change the look.", 15, DIM, TextAnchor.UpperLeft, false, false, true); y += 50; }
                y = SwatchRow(x, y, race.id == "human" ? "VISOR GLOW" : "VISOR GLOW (THE VISOR HELM)", Data.D.visors, ref d.visor);
            }
            else
            {
                var classes = Data.D.classes;
                for (int i = 0; i < classes.Length; i++)
                {
                    var c = classes[i]; var cc = Mats.Hex(c.color);
                    var r = new Rect(x, y + i * 164, w, 152);
                    bool sel = c.id == d.cls;
                    Tex(r, sel ? slotSelT : slotT, Color.white);
                    Fill(new Rect(r.x + 12, r.y + 12, 3, r.height - 24), sel ? cc : new Color(1, 1, 1, 0.08f));
                    Text(new Rect(r.x + 30, r.y + 14, r.width - 60, 34), c.icon + "  " + c.name, 26, cc, TextAnchor.UpperLeft, true);
                    Text(new Rect(r.x + r.width - 330, r.y + 20, 300, 24), c.role, 14, DIM, TextAnchor.UpperRight);
                    Text(new Rect(r.x + 30, r.y + 52, r.width - 60, 48), c.desc, 15, TEXT, TextAnchor.UpperLeft, false, false, true);
                    string ab = "Health " + c.hp + "  ·  Energy " + c.en;
                    foreach (var a in c.abil) ab += "  ·  <color=#6fe3ff>" + a.icon + " " + a.name + "</color>";
                    Text(new Rect(r.x + 30, r.y + 110, r.width - 60, 30), ab, 14, TEXT);
                    uiRects.Add(r);
                    if (GUI.Button(r, GUIContent.none, GUIStyle.none)) d.cls = c.id;
                }
            }

            // bottom right: who you're making, and the way in
            var b = new Rect(W - 760, H - 186, 700, 150);
            uiRects.Add(b);
            Text(new Rect(b.x, b.y, b.width, 24), "Drag your Ascendant to turn them.", 14, FAINT, TextAnchor.UpperRight);
            string who = (string.IsNullOrWhiteSpace(d.name) ? "Unnamed Ascendant" : d.name.Trim()).ToUpperInvariant();
            Text(new Rect(b.x, b.y + 28, b.width, 34), who, 28, ACCENT, TextAnchor.UpperRight, true);
            var dh = Races.HomeOf(race, d.homeworld);
            Text(new Rect(b.x, b.y + 62, b.width, 24), Appearance.GenderNames[System.Math.Max(0, System.Array.IndexOf(Appearance.Genders, d.gender))] + " " + race.name + " " + cls.name + "  ·  " + Appearance.Pronouns(d.gender) + (dh != null ? "  ·  of " + Races.Proper(dh.name) : ""), 16, TEXT, TextAnchor.UpperRight);
            if (Button(new Rect(b.xMax - 300, b.y + 96, 300, 54), "ENTER AD-NOSTRA", true))
            {
                G.NewAscendant(d); draft = null; page = "main"; return;
            }
            if (Button(new Rect(b.xMax - 470, b.y + 96, 160, 54), "BACK")) { page = "main"; G.mode = Game.Mode.Menu; draft = null; return; }
            if (Button(new Rect(b.xMax - 680, b.y + 96, 200, 54), "SURPRISE ME"))
            {
                var r = Races.All[Random.Range(0, Races.All.Length)];
                var roll = Appearance.Roll(r.id);
                d.race = r.id; d.gender = roll.gender; d.face = roll.face; d.cape = roll.cape; d.armourColour = roll.armourColour; d.skin = roll.skin; d.hair = roll.hair;
                d.homeworld = r.homes != null && r.homes.Length > 0 ? r.homes[Random.Range(0, r.homes.Length)].name : "";
                d.visor = Data.D.visors[Random.Range(0, Data.D.visors.Length)];
                d.cls = Data.D.classes[Random.Range(0, Data.D.classes.Length)].id;
                capeTouched = true;
            }

            // dragging anywhere else turns the Ascendant on the pedestal
            var e = Event.current;
            if (e.type == EventType.MouseDrag && e.button == 0 && !p.Contains(e.mousePosition) && !b.Contains(e.mousePosition) && G.stage != null)
            {
                G.stage.previewYaw -= e.delta.x * 0.45f;
                e.Use();
            }
        }

        void Ascendants()
        {
            var p = new Rect(240, 320, 960, 680);
            Panel(p);
            Text(new Rect(p.x + 30, p.y + 22, 700, 40), "YOUR ASCENDANTS", 30, ACCENT, TextAnchor.UpperLeft, true);
            Text(new Rect(p.x + 30, p.y + 62, 760, 40), "Play any of them, or make one a Resident: they live in the city as an ally and will fight at your side if you ask. A Resident can't be played until you recall them.", 15, DIM, TextAnchor.UpperLeft, false, false, true);
            var list = Roster.All;
            var view = new Rect(p.x + 20, p.y + 110, p.width - 40, p.height - 200);
            uiRects.Add(view);
            bool keepOn = GUI.enabled; GUI.enabled = bioFor == null && pendingDelete == null;   // the list waits while a bio or a delete is open
            rosterScroll = GUI.BeginScrollView(view, rosterScroll, new Rect(0, 0, view.width - 20, list.Count * 92));
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i]; var c = Data.Class(s.cls);
                var r = new Rect(0, i * 92, view.width - 24, 82);
                Tex(r, slotT, Color.white);
                Tex(new Rect(r.x + 14, r.y + 20, 42, 42), fillT, Mats.Hex(s.visor));
                float tw = r.width - 70 - 450;   // the text, left of the buttons
                Text(new Rect(r.x + 70, r.y + 10, tw, 28), "<b>" + s.name + "</b>  <color=#a8a8a8>Lv " + s.level + "  ·  ◆" + s.armour + "</color>", 20, TEXT);
                var sh = Races.HomeOf(s);
                Text(new Rect(r.x + 70, r.y + 38, tw, 40), Races.Get(s.race).name + " " + c.name + (sh != null ? " of " + Races.Proper(sh.name) : "") + "  ·  " + Appearance.Pronouns(s.gender) + "  ·  " + (s.resident ? "<color=#4dff9a>Resident since " + s.residentSince + "</color>" : "Kills " + s.kills + "  ·  Played " + Mathf.FloorToInt(s.played / 3600) + "h " + Mathf.FloorToInt(s.played % 3600 / 60) + "m"), 14, DIM, TextAnchor.UpperLeft, false, false, true);
                if (GUI.Button(new Rect(r.xMax - 436, r.y + 18, 96, 46), string.IsNullOrWhiteSpace(s.bio) ? "+ BIO" : "BIO", btn)) { bioFor = s; bioEdit = s.bio ?? ""; pendingDelete = null; }
                if (s.resident) Text(new Rect(r.xMax - 330, r.y + 18, 100, 46), "IN THE\nCITY", 13, new Color(0.3f, 1f, 0.6f, 0.8f), TextAnchor.MiddleCenter, true);   // recall them to play them
                else if (GUI.Button(new Rect(r.xMax - 330, r.y + 18, 100, 46), "PLAY", btnGold)) { G.PlayAscendant(s); page = "main"; }
                if (GUI.Button(new Rect(r.xMax - 222, r.y + 18, 110, 46), s.resident ? "RECALL" : "RESIDENT", btn))
                {
                    if (s.resident) G.Recall(s);
                    else { G.MakeResident(s); if (string.IsNullOrWhiteSpace(s.bio)) { bioFor = s; bioEdit = ""; } }   // a new Resident with no story yet: write one
                }
                if (GUI.Button(new Rect(r.xMax - 104, r.y + 18, 92, 46), "DELETE", btn)) pendingDelete = s;
            }
            GUI.EndScrollView();
            GUI.enabled = keepOn;
            if (bioFor != null) RosterBio(p);   // Hud.Bios.cs
            if (pendingDelete != null)
            {
                var d = new Rect(p.x + 120, p.y + 220, p.width - 240, 200);
                Panel(d);
                Text(new Rect(d.x + 24, d.y + 24, d.width - 48, 80), "Delete " + pendingDelete.name + " for good? Their satchel, skills and Homestead go with them.", 19, TEXT, TextAnchor.UpperLeft, false, false, true);
                if (Button(new Rect(d.x + 24, d.yMax - 74, 200, 52), "DELETE", true)) { G.DeleteAscendant(pendingDelete); pendingDelete = null; }
                if (Button(new Rect(d.xMax - 224, d.yMax - 74, 200, 52), "KEEP")) pendingDelete = null;
            }
            if (Button(new Rect(p.x + 30, p.yMax - 76, 180, 52), "BACK")) { page = "main"; bioFor = null; }
            if (Button(new Rect(p.xMax - 330, p.yMax - 76, 300, 52), "NEW ASCENDANT")) { page = "create"; draft = null; }
        }

        // ---------------------------------------------------------------- settings (title screen and pause)
        void Settings(Rect p)
        {
            Panel(p);
            Text(new Rect(p.x + 30, p.y + 22, 500, 40), "SETTINGS", 30, ACCENT, TextAnchor.UpperLeft, true);
            float y = p.y + 84;
            Text(new Rect(p.x + 30, y, 300, 24), "GRAPHICS", 15, ACCENT, TextAnchor.UpperLeft, true);
            y += 30;
            string[] opts = { "Auto", "Low", "Medium", "High", "Ultra" };
            float bw = (p.width - 60 - (opts.Length - 1) * 8) / opts.Length;
            for (int i = 0; i < opts.Length; i++)
            {
                bool on = Quality.choice == i - 1;
                if (Button(new Rect(p.x + 30 + i * (bw + 8), y, bw, 46), opts[i], on))
                {
                    Quality.choice = i - 1; Quality.tier = i == 0 ? Quality.Detect() : (Quality.Tier)(i - 1);
                    Quality.Apply(G.cam); Quality.Save();
                }
            }
            y += 56;
            Text(new Rect(p.x + 30, y, p.width - 60, 40), "In force: <color=#6fe3ff>" + Quality.NAMES[(int)Quality.tier] + "</color>" + (Quality.choice < 0 ? " (picked for your " + SystemInfo.graphicsDeviceName + ")" : "") + ". Grass, crowds and character models change on the next start.", 14, DIM, TextAnchor.UpperLeft, false, false, true);
            y += 50;
            y = Toggle(p, y, "Bloom", ref Quality.bloom);
            y = Toggle(p, y, "Show frame rate", ref Quality.showFps);
            y = Toggle(p, y, "Invert mouse Y", ref Quality.invertY);
            y = Slider(p, y, "Music", ref Quality.music, 0, 1, v => Mathf.RoundToInt(v * 100) + "%");
            y = Slider(p, y, "Mouse sensitivity", ref Quality.sensitivity, 0.3f, 2.5f, v => v.ToString("0.0") + "×");
            Slider(p, y, "Field of view", ref Quality.fov, 50, 85, v => Mathf.RoundToInt(v) + "°");
            if (G.sound != null) G.sound.volume = Quality.music;
        }

        float Toggle(Rect p, float y, string label, ref bool v)
        {
            Text(new Rect(p.x + 30, y + 8, 300, 26), label, 18, TEXT);
            if (Button(new Rect(p.xMax - 150, y, 120, 40), v ? "ON" : "OFF", v)) { v = !v; Quality.Apply(G.cam); Quality.Save(); }
            return y + 50;
        }

        float Slider(Rect p, float y, string label, ref float v, float a, float b, System.Func<float, string> fmt)
        {
            Text(new Rect(p.x + 30, y + 6, 220, 26), label, 18, TEXT);
            Text(new Rect(p.xMax - 110, y + 6, 80, 26), fmt(v), 16, ACCENT, TextAnchor.UpperRight);
            var r = new Rect(p.x + 250, y + 10, p.width - 380, 20);
            uiRects.Add(r);
            Bar(new Rect(r.x, r.y + 5, r.width, 10), (v - a) / (b - a), ACCENT);
            float nv = GUI.HorizontalSlider(r, v, a, b, GUIStyle.none, GUIStyle.none);
            if (Mathf.Abs(nv - v) > 1e-4f) { v = nv; Quality.Save(); }
            float k = (v - a) / (b - a);
            Tex(new Rect(r.x + r.width * k - 8, r.y + 2, 16, 16), fillT, Color.white);
            return y + 46;
        }

        // ---------------------------------------------------------------- the world
        void World()
        {
            var P = G.player; if (P == null) return;
            if (!G.paused) pauseSave = false;
            // On a touch screen the HUD is drawn larger (TouchControls.Ref lines instead of 1080); the windows below keep
            // the 1080 layout they were made for.
            bool touch = TouchControls.Active; var keepM = GUI.matrix; float keepS = S, keepW = W;
            if (touch) { S = Screen.height / TouchControls.Ref; GUI.matrix = Matrix4x4.Scale(new Vector3(S, S, 1)); W = Screen.width / S; H = TouchControls.Ref; }
            if (hurtT > 0) { var o = GUI.color; GUI.color = new Color(1, 1, 1, hurtT / 0.3f); GUI.DrawTexture(new Rect(0, 0, W, H), vignetteT); GUI.color = o; }
            Nameplates();
            Floaters();
            PlayerFrame(P);
            PartyFrames();
            TargetFrame(P);
            BossBars();
            Minimap(P);
            AfkHud(P);   // Hud.Afk.cs
            QuestTracker();
            if (G.home != null && G.home.building) BuildBar(); else Hotbar(P);
            CastBar();
            if (G.ui != "chat") { ChatLog(); ChatInput(); }   // (on touch, the chat window shows it all)
            if (!touch) Hints();
            if (G.prompt != null && !G.dialogueOpen && G.ui == null && !touch) Prompt(G.prompt);   // on touch, the prompt is a button (TouchControls)
            if (G.centerMsgT > 0) Text(new Rect(0, H * 0.3f, W, 40), G.centerMsg, 24, new Color(1, 0.55f, 0.5f, Mathf.Clamp01(G.centerMsgT * 2)), TextAnchor.MiddleCenter, true);
            Banner();
            Toasts();
            if (P.lockOn != null && P.lockOn.alive)
            {
                var sp = ToGui(P.lockOn.pos + Vector3.up * (P.lockOn.type == "drone" ? 2.6f : P.lockOn.height * 0.6f));
                if (sp.HasValue) { Tex(new Rect(sp.Value.x - 9, sp.Value.y - 9, 18, 18), fillT, Color.white); Tex(new Rect(sp.Value.x - 5, sp.Value.y - 5, 10, 10), fillT, RED); }
            }
            if (touch) { S = keepS; W = keepW; H = 1080; GUI.matrix = keepM; }
            if (G.ui == "satchel") Satchel();
            if (G.ui == "map") Map(P);
            if (G.ui == "afk") InTouchSpace(AfkWindow);   // Hud.Afk.cs (larger on a touch screen)
            // the guild and chat windows and conversations: laid out for touch (larger) on a touch screen
            InTouchSpace(() =>
            {
                if (G.ui == "guild") GuildWindow();
                if (G.ui == "chat") ChatWindow(); else G.chatTyping = false;
                if (G.dialogueOpen) Dialogue();
            });
            if (G.sheetOpen) Sheet(P);
            if (G.helpOpen) Help();
            if (P.dead) Death();
            if (G.paused) Pause();
        }

        void PlayerFrame(Player P)
        {
            var r = new Rect(24, 24, 440, 128);
            Panel(r);
            var c = P.cls; var cc = P.ClassColour;
            Tex(new Rect(r.x + 14, r.y + 14, 52, 52), slotT, Color.white);
            Text(new Rect(r.x + 14, r.y + 14, 52, 52), c.icon, 30, cc, TextAnchor.MiddleCenter, true);
            Text(new Rect(r.x + 78, r.y + 12, 280, 26), "<b>" + G.save.name + "</b>", 20, TEXT);
            Text(new Rect(r.x + 78, r.y + 38, 280, 22), "Level " + G.save.level + " " + c.name, 14, DIM);
            Text(new Rect(r.xMax - 92, r.y + 14, 78, 30), "◆" + G.PlayerPL, 24, ACCENT, TextAnchor.UpperRight, true);
            Text(new Rect(r.xMax - 180, r.y + 44, 166, 20), Armour(G.PlayerPL), 13, DIM, TextAnchor.UpperRight);
            float k = P.hp / P.MaxHp; hpTrail = Mathf.Max(k, Mathf.MoveTowards(hpTrail, k, Time.deltaTime * 0.35f));
            Bar(new Rect(r.x + 14, r.y + 74, r.width - 28, 20), k, RED, Mathf.CeilToInt(Mathf.Max(0, P.hp)) + " / " + P.MaxHp, hpTrail);
            if (P.shield > 0) Tex(new Rect(r.x + 14, r.y + 72, (r.width - 28) * Mathf.Clamp01(P.shield / P.MaxHp), 4), fillT, new Color(0.6f, 0.85f, 1f));
            Bar(new Rect(r.x + 14, r.y + 98, r.width - 28, 8), P.en / P.MaxEn, cc);
            Bar(new Rect(r.x + 14, r.y + 112, r.width - 28, 4), G.save.xp / (float)Data.XpNext(G.save.level), new Color(0.7f, 0.55f, 1f));
            string extra = "<color=#9fdcff>⚗ " + G.save.flasks + "/" + G.save.flaskMax + "</color>    <color=#6fe3ff>⬡ " + G.save.credits.ToString("N0") + "</color>" + (G.save.aleT > 0 ? "    <color=#ffb347>Ale " + Mathf.FloorToInt(G.save.aleT / 60) + ":" + Mathf.FloorToInt(G.save.aleT % 60).ToString("00") + "</color>" : "");
            Text(new Rect(r.x + 8, r.yMax + 4, 440, 22), extra, 15, TEXT);
        }

        void PartyFrames()
        {
            float y = 182;
            foreach (var b in G.Party())
            {
                var r = new Rect(24, y, 300, 50);
                Panel(r, true);
                Text(new Rect(r.x + 12, r.y + 5, 280, 22), "<b>" + b.name + "</b> <color=#a8a8a8>" + b.level + "</color>" + (b.alive ? "" : "  <color=#ff8a8a>FALLEN</color>") + (b.helper && b.alive ? "  <color=#8fc2ff>HELPING</color>" : ""), 15, TEXT);
                Bar(new Rect(r.x + 12, r.y + 30, 276, 10), b.alive ? b.hp / b.maxHp : 0, GREEN);
                y += 58;
            }
        }

        void TargetFrame(Player P)
        {
            var t = P.target != null && P.target.alive ? P.target : P.lockOn;
            if (t == null || !t.alive || t.isBoss || t.dragon) return;
            var r = new Rect(W / 2 - 230, 24, 460, 64);
            Panel(r);
            int gap = t.pl - G.PlayerPL; var pc = gap >= 2 ? RED : gap == 1 ? new Color(1, 0.6f, 0.24f) : gap == 0 ? new Color(1, 0.85f, 0.29f) : GREEN;
            Text(new Rect(r.x + 14, r.y + 8, 300, 22), "<b>" + t.name + "</b>  <color=#a8a8a8>" + t.level + "</color>", 17, new Color(1, 0.62f, 0.62f));
            Text(new Rect(r.xMax - 140, r.y + 8, 126, 22), (P.lockOn == t ? "<color=#6fe3ff>◎ </color>" : "") + "◆" + t.pl + (gap >= 2 ? " ☠" : ""), 17, pc, TextAnchor.UpperRight, true);
            Bar(new Rect(r.x + 14, r.y + 36, r.width - 28, 16), t.hp / t.maxHp, RED, Mathf.CeilToInt(t.hp) + " / " + t.maxHp, -1, 12);
        }

        void BossBars()
        {
            float y = 112;
            if (G.bossActive && G.boss != null && G.boss.alive)
            {
                var r = new Rect(W / 2 - 420, y, 840, 16);
                Text(new Rect(r.x, r.y - 28, r.width, 26), "REMNANT OF THE CATHARSIS  ·  ◆" + G.boss.pl, 20, new Color(1, 0.45f, 0.5f), TextAnchor.MiddleCenter, true);
                Bar(r, G.boss.hp / G.boss.maxHp, RED);
                y += 64;
            }
            if (G.activeDragon != null && G.activeDragon.alive)
            {
                var d = G.activeDragon; var r = new Rect(W / 2 - 420, y, 840, 18);
                Text(new Rect(r.x, r.y - 28, r.width, 26), d.lair.name.ToUpperInvariant() + "  ·  " + d.lair.title.ToUpperInvariant() + "  ·  ◆" + d.pl, 20, d.lair.glow, TextAnchor.MiddleCenter, true);
                Bar(r, d.hp / d.maxHp, d.lair.glow * 0.9f);
            }
        }

        void Nameplates()
        {
            var P = G.player;
            foreach (var n in G.npcs)
            {
                if (!n.alive || (n.pos - P.pos).sqrMagnitude > 28 * 28) continue;
                var sp = ToGui(n.pos + Vector3.up * 2.3f); if (!sp.HasValue) continue;
                var col = n.hostile ? new Color(1f, 0.42f, 0.42f) : n.legend ? ACCENT : n.party ? GREEN : n.resSave != null ? CYAN : new Color(0.85f, 0.9f, 1f);
                Text(new Rect(sp.Value.x - 140, sp.Value.y - 36, 280, 20), (n.legend || n.resSave != null ? "◆" + n.pl + " " : "") + n.name + (n.legend ? "" : " " + n.level), 15, col, TextAnchor.MiddleCenter, true);
                string sub = n.hostile ? "HOSTILE · " + n.title : n.legend || n.resSave != null ? n.title : n.guild.Length > 0 ? "‹" + n.guild + "›" + (n.helper ? " · in your group" : "") : n.helper ? "in your group" : "";
                bool mate = !n.ally && G.InGuild && n.guild == G.save.guild;   // your guild's own: their tag in the guild's green
                if (!string.IsNullOrEmpty(sub)) Text(new Rect(sp.Value.x - 140, sp.Value.y - 18, 280, 16), sub, 12, mate ? new Color(Game.GUILD_C.r, Game.GUILD_C.g, Game.GUILD_C.b, 0.85f) : new Color(col.r, col.g, col.b, 0.7f), TextAnchor.MiddleCenter);
                if (n.hostile) Bar(new Rect(sp.Value.x - 60, sp.Value.y, 120, 8), n.hp / n.maxHp, RED);   // a Legend fighting you: their health, to wear down
                else if (n.party || n.hp < n.maxHp) Bar(new Rect(sp.Value.x - 40, sp.Value.y, 80, 6), n.hp / n.maxHp, GREEN);
            }
            foreach (var e in G.enemies)
            {
                if (!e.alive || e.isBoss || e.dragon) continue;
                if (!(e.chasing || e.tagged || e == P.target)) continue;
                if ((e.pos - P.pos).sqrMagnitude > 45 * 45) continue;
                float top = e.type == "drone" ? 3.6f : e.height * e.group.transform.localScale.y + 0.4f;
                var sp = ToGui(e.pos + Vector3.up * top); if (!sp.HasValue) continue;
                int gap = e.pl - G.PlayerPL; var pc = gap >= 2 ? RED : gap == 1 ? new Color(1, 0.6f, 0.24f) : new Color(1, 0.8f, 0.8f);
                Text(new Rect(sp.Value.x - 130, sp.Value.y - 22, 260, 18), "◆" + e.pl + "  " + e.name + " " + e.level, 13, pc, TextAnchor.MiddleCenter, true);
                Bar(new Rect(sp.Value.x - 55, sp.Value.y - 2, 110, 7), e.hp / e.maxHp, RED);
            }
        }

        void Floaters()
        {
            foreach (var f in G.fx.floaters)
            {
                var sp = ToGui(f.p); if (!sp.HasValue) continue;
                float a = 1 - Mathf.Clamp01((f.t - f.life * 0.6f) / (f.life * 0.4f)), grow = f.big ? 1 + Mathf.Clamp01(0.15f - f.t) * 3 : 1;
                Text(new Rect(sp.Value.x - 160, sp.Value.y - 24, 320, 48), f.text, Mathf.RoundToInt((f.big ? 32 : 22) * grow), new Color(f.col.r, f.col.g, f.col.b, a), TextAnchor.MiddleCenter, true);
            }
        }

        void Hotbar(Player P)
        {
            int n = P.cls.abil.Length + 1;
            float w = 78, gap = 10, total = n * (w + gap) - gap, x0 = W / 2 - total / 2, y = H - 112;
            // stamina, the souls way: a gold bar over the hotbar
            Bar(new Rect(W / 2 - 220, y - 26, 440, 10), P.st / P.MaxSt, P.st < 15 ? RED : ACCENT);
            if (TouchControls.Active) return;   // the touch buttons carry the abilities and the flask
            for (int i = 0; i < n; i++)
            {
                var r = new Rect(x0 + i * (w + gap), y, w, w);
                Tex(r, slotT, Color.white); uiRects.Add(r);
                if (i < P.cls.abil.Length)
                {
                    var a = P.cls.abil[i]; P.cds.TryGetValue(a.id, out float cd);
                    bool ok = P.en >= a.cost && cd <= 0;
                    Text(new Rect(r.x, r.y + 6, w, 44), a.icon, 34, ok ? P.ClassColour : DIM, TextAnchor.MiddleCenter, true);
                    Text(new Rect(r.x + 2, r.y + 50, w - 4, 22), a.name, 11, TEXT, TextAnchor.MiddleCenter, false, true, true);
                    if (cd > 0 && a.cd > 0)
                    {
                        float k = Mathf.Clamp01(cd / a.cd);
                        Tex(new Rect(r.x, r.y + r.height * (1 - k), w, r.height * k), fillT, new Color(0, 0, 0, 0.62f));
                        Text(r, Mathf.CeilToInt(cd).ToString(), 26, Color.white, TextAnchor.MiddleCenter, true);
                    }
                }
                else
                {
                    Text(new Rect(r.x, r.y + 6, w, 44), "⚗", 32, G.save.flasks > 0 ? new Color(0.45f, 1, 0.62f) : DIM, TextAnchor.MiddleCenter, true);
                    Text(new Rect(r.x, r.y + 50, w, 22), "Flask ×" + G.save.flasks, 12, TEXT, TextAnchor.MiddleCenter);
                }
                Key(new Rect(r.x + 4, r.y + 4, 18, 18), (i + 1).ToString());
            }
        }

        void BuildBar()
        {
            var ids = Crafting.BLOCK_IDS; float w = 70, gap = 8, total = ids.Count * (w + gap) - gap, x0 = W / 2 - total / 2, y = H - 106;
            string how = TouchControls.Active
                ? (G.home.remove ? "<color=#ff6a7a>REMOVING</color>  ·  ✚ takes the block under the crosshair  ·  ◈ to place instead" : "BUILDING  ·  ✚ places at the crosshair  ·  ◈ to remove  ·  BACK to stop")
                : (G.home.remove ? "<color=#ff6a7a>REMOVING</color>  ·  R to place instead  ·  H to stop" : "BUILDING  ·  click to place, right click to take back  ·  R to remove  ·  H to stop");
            Text(new Rect(0, y - 34, W, 26), how, 16, CYAN, TextAnchor.MiddleCenter, true);
            for (int i = 0; i < ids.Count; i++)
            {
                var it = Crafting.ITEMS[ids[i]]; int cnt = Crafting.Count(G.save, ids[i]);
                var r = new Rect(x0 + i * (w + gap), y, w, w);
                Tex(r, G.home.sel == i + 1 && !G.home.remove ? slotSelT : slotT, Color.white); uiRects.Add(r);
                Tex(new Rect(r.x + 17, r.y + 12, 36, 36), fillT, cnt > 0 ? it.col : it.col * 0.4f);
                Text(new Rect(r.x, r.y + 50, w - 6, 18), cnt.ToString(), 13, cnt > 0 ? TEXT : DIM, TextAnchor.MiddleRight, true);
                Key(new Rect(r.x + 4, r.y + 4, 18, 18), (i + 1).ToString());
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { G.home.sel = i + 1; G.home.remove = false; }
            }
        }

        void CastBar()
        {
            var g = G.gather; if (g == null) return;
            var r = new Rect(W / 2 - 180, H - 210, 360, 18);
            Text(new Rect(r.x, r.y - 24, r.width, 22), g.n.N.verb + " " + g.n.N.name, 15, TEXT, TextAnchor.MiddleCenter, true);
            var sk = Crafting.SkillDef(g.n.N.skill);
            Bar(r, g.t / g.period, sk != null ? sk.col : ACCENT);
        }

        void Minimap(Player P)
        {
            float SIZE = TouchControls.Active ? 180 : 240; const float SPAN = 420;   // metres across; smaller on touch, to leave room
            var r = new Rect(W - 24 - SIZE, 24, SIZE, SIZE);
            Panel(r);
            var inner = new Rect(r.x + 6, r.y + 6, SIZE - 12, SIZE - 12);
            var mtex = G.places != null ? G.places.MapTexAt(P.pos) : null;   // Ad-Nostra's, or Antarctica's
            if (mtex)
            {
                var uv = Places.MapUV(P.pos); float w = SPAN / (Places.MapHalfAt(P.pos) * 2);
                GUI.DrawTextureWithTexCoords(inner, mtex, new Rect(uv.x - w / 2, uv.y - w / 2, w, w));
            }
            else Fill(inner, new Color(0.2f, 0.18f, 0.12f));
            Vector2 c = inner.center;
            bool south = AdNostra.World.South(P.pos);
            void Dot(Vector3 wp, Color col, float s, bool clamp)
            {
                if (AdNostra.World.South(wp) != south) return;   // the other side of the sea
                var p = c + new Vector2(wp.x - P.pos.x, -(wp.z - P.pos.z)) / SPAN * inner.width;
                if (!inner.Contains(p)) { if (!clamp) return; p.x = Mathf.Clamp(p.x, inner.x + 4, inner.xMax - 4); p.y = Mathf.Clamp(p.y, inner.y + 4, inner.yMax - 4); }
                Pin(p, s, col);
            }
            // only bosses and dragons among the enemies (the ordinary Remnants cluttered it); companions on top
            foreach (var e in G.enemies) if (e.alive && (e.dragon || e.isBoss) && (e.pos - P.pos).sqrMagnitude < SPAN * SPAN) Dot(e.pos, new Color(1, 0.35f, 0.25f), 10, false);
            foreach (var b in G.world.beacons) Dot(b.pos, CYAN, 8, false);
            if (G.places != null) foreach (var t in G.places.trams) if (G.save.trams.Contains(t.id)) Dot(t.pos, new Color(0.55f, 0.8f, 1f), 7, false);
            Dot(G.world.daisPos, ACCENT, 10, true);
            var tgt = QuestTarget(); if (tgt.HasValue) Dot(tgt.Value, new Color(1, 0.85f, 0.3f), 11, true);
            foreach (var n in G.npcs) if (n.alive && n.legend && !n.party) Dot(n.pos, ACCENT, 7, false);   // the named characters
            foreach (var n in G.npcs) if (n.alive && n.party) Dot(n.pos, GREEN, 9, true);   // companions stay on the edge when far
            // you: an arrow along your facing
            var o = GUI.matrix;
            GUIUtility.RotateAroundPivot(P.yaw * Mathf.Rad2Deg, c * S);
            Tex(new Rect(c.x - 4, c.y - 10, 8, 16), fillT, Color.white);
            Tex(new Rect(c.x - 8, c.y + 2, 16, 5), fillT, Color.white);
            GUI.matrix = o;
            Text(new Rect(r.x, r.y + 8, r.width, 20), "N", 15, ACCENT, TextAnchor.UpperCenter, true);
            var z = G.zone;
            Color zc = z != null && z.pl > 0 ? (z.pl - G.PlayerPL >= 2 ? RED : z.pl > G.PlayerPL ? new Color(1, 0.6f, 0.24f) : ACCENT) : TEXT;
            Text(new Rect(r.x - 160, r.yMax + 6, r.width + 160, 22), z != null ? z.name : "THE SAVANNAH", 16, zc, TextAnchor.UpperRight, true);
            Text(new Rect(r.x - 160, r.yMax + 28, r.width + 160, 20), z != null && z.pl > 0 ? "◆ POWER LEVEL " + z.pl : z != null && z.safe ? "SANCTUARY" : "", 13, DIM, TextAnchor.UpperRight);
            // the local time (the world's sun follows it) and who governs today
            Text(new Rect(r.x - 260, r.yMax + 48, r.width + 260, 20), DayCycle.Clock + "  ·  " + (G.deputy != null ? "<color=#7fe3ff>DEPUTY GOVERNOR " + G.deputy.name.ToUpperInvariant() + "</color>" : "GOVERNOR CROXIAN MASCAR"), 13, DIM, TextAnchor.UpperRight);
        }

        // where the current quest is: the Governor if it's to be handed in, else its district
        Vector3? QuestTarget()
        {
            var q = G.Quest; if (q == null) return null;
            if (G.save.questState != "active") return G.world.daisPos;
            switch (q.type) { case "hollowed": return AdNostra.World.RESV; case "drone": return AdNostra.World.TENE; case "shard": case "boss": return AdNostra.World.CRATER; }
            return null;
        }

        void QuestTracker()
        {
            var q = G.Quest; if (q == null) return;
            string body = G.save.questState == "offer" ? "Speak to the Governor on his dais to begin." :
                          G.save.questState == "ready" ? "<color=#4dff9a>Return to " + G.GovernorName + ".</color>" :
                          q.obj + "  <b>" + G.save.questProgress + " / " + q.count + "</b>\n<color=#a8a8a8>" + q.zone + "</color>";
            float h = 48 + TextH(body, 15, 332);
            var r = new Rect(W - 384, (TouchControls.Active ? 284 : 344) + afkPanelH, 360, h);
            Panel(r);
            Text(new Rect(r.x + 14, r.y + 10, 332, 24), q.title.ToUpperInvariant(), 16, ACCENT, TextAnchor.UpperLeft, true);
            Text(new Rect(r.x + 14, r.y + 36, 332, h - 40), body, 15, TEXT, TextAnchor.UpperLeft, false, false, true);
        }

        // ChatLog and ChatInput: Hud.Social.cs

        static readonly string[] HINT_KEYS = { "F1", "M", "I", "J", "C", "B" }, HINT_WHAT = { "Controls", "Map", "Satchel", "Guilds", "Character", "AFK mode" };
        void Hints()
        {
            if (G.chatOpen) return;
            float x = W - 24, y = H - 64;
            for (int i = 0; i < HINT_KEYS.Length; i++)
            {
                float w = 14 + 9 * HINT_KEYS[i].Length;
                Key(new Rect(x - w, y + 2, w, 20), HINT_KEYS[i]);
                Text(new Rect(x - w - 108, y, 100, 24), HINT_WHAT[i], 14, DIM, TextAnchor.MiddleRight);
                x -= w + 124;
            }
        }

        void Prompt(string p)
        {
            txt.fontSize = 19; txt.wordWrap = false; float w = txt.CalcSize(new GUIContent(p)).x + 90;
            var r = new Rect(W / 2 - w / 2, H * 0.7f, w, 46);
            Tex(r, pillT, Color.white);
            Key(new Rect(r.x + 16, r.y + 12, 24, 22), "E");
            Text(new Rect(r.x + 52, r.y, w - 60, 46), p, 19, TEXT, TextAnchor.MiddleLeft);
        }

        void Banner()
        {
            if (G.bannerT <= 0 || G.banner == null) return;
            float a = Mathf.Clamp01(G.bannerT * 2) * Mathf.Clamp01((2.8f - G.bannerT) * 4), y = H * 0.17f;
            Text(new Rect(0, y, W, 26), G.banner[0], 17, new Color(1, 1, 1, 0.8f * a), TextAnchor.MiddleCenter, true);
            Fill(new Rect(W / 2 - 260, y + 30, 520, 1), new Color(ACCENT.r, ACCENT.g, ACCENT.b, 0.5f * a));
            Text(new Rect(0, y + 34, W, 60), G.banner[1], 50, new Color(ACCENT.r, ACCENT.g, ACCENT.b, a), TextAnchor.MiddleCenter, true);
            Fill(new Rect(W / 2 - 260, y + 98, 520, 1), new Color(ACCENT.r, ACCENT.g, ACCENT.b, 0.5f * a));
            Text(new Rect(0, y + 104, W, 26), G.banner[2], 16, new Color(1, 0.92f, 0.8f, 0.8f * a), TextAnchor.MiddleCenter);
        }

        // ---------------------------------------------------------------- windows
        void Dialogue()
        {
            // sized to the screen: on touch it is drawn larger (InTouchSpace), with taller buttons, and the text gets
            // smaller rather than running off a short screen
            bool touch = TouchControls.Active;
            float pw = Mathf.Min(960, W - 32), tw = pw - 60;
            int n = G.dialogueButtons.Count, cols = pw < 760 ? 2 : 3, rows = (n + cols - 1) / cols;
            float gap = 12, bw = (tw - gap * (cols - 1)) / cols, bh = touch ? 60 : 50;
            float top0 = touch ? 66 : 60, room = H - top0 - 16 - (110 + 30 + rows * (bh + gap));
            int fs = 19;
            float textH = Mathf.Max(60, TextH(G.dialogueText ?? "", fs, tw));
            if (textH > room) { fs = 16; textH = Mathf.Max(60, TextH(G.dialogueText ?? "", fs, tw)); }
            textH = Mathf.Min(textH, Mathf.Max(60, Mathf.Min(460, room)));
            float h = 110 + textH + 30 + rows * (bh + gap);
            var r = new Rect(W / 2 - pw / 2, Mathf.Max(top0, H / 2 - h / 2), pw, h);
            Panel(r);
            Text(new Rect(r.x + 30, r.y + 22, tw, 30), G.dialogueTitle, 20, ACCENT, TextAnchor.UpperLeft, true);
            if (!string.IsNullOrEmpty(G.dialogueSub)) Text(new Rect(r.x + 30, r.y + 52, tw, 22), G.dialogueSub, 14, DIM);
            Fill(new Rect(r.x + 30, r.y + 82, tw, 1), new Color(ACCENT.r, ACCENT.g, ACCENT.b, 0.25f));
            Text(new Rect(r.x + 30, r.y + 96, tw, textH), G.dialogueText ?? "", fs, TEXT, TextAnchor.UpperLeft, false, false, true);
            float top = r.yMax - 24 - rows * (bh + gap) + gap;
            for (int i = 0; i < n; i++)
            {
                var (lbl, act) = G.dialogueButtons[i];
                int row = i / cols, col = i % cols;
                bool primary = lbl.StartsWith("ACCEPT") || lbl.StartsWith("COMPLETE") || lbl.StartsWith("FIGHT") || lbl.StartsWith("LANTERN") || lbl.StartsWith("JOIN") || lbl.StartsWith("NEED A HAND");
                if (Button(new Rect(r.x + 30 + col * (bw + gap), top + row * (bh + gap), bw, bh), lbl, primary)) { act(); break; }
            }
        }

        static readonly string[] SAT_TABS = { "SATCHEL", "SKILLS", "CRAFTING" }, CRAFT_SKILLS = { "crafting", "construction" };
        void Satchel()
        {
            var D = G.save; var r = new Rect(W / 2 - 430, H / 2 - 380, 860, 760);
            Panel(r);
            for (int i = 0; i < 3; i++) if (Button(new Rect(r.x + 24 + i * 180, r.y + 20, 170, 46), SAT_TABS[i], G.satTab == i)) { G.satTab = i; G.satSel = -1; }
            if (Button(new Rect(r.xMax - 70, r.y + 20, 46, 46), "✕")) G.ui = null;
            var body = new Rect(r.x + 24, r.y + 86, r.width - 48, r.height - 110);
            if (G.satTab == 0)
            {
                for (int i = 0; i < Crafting.INV_SLOTS; i++)
                {
                    int cx = i % 7, cy = i / 7;
                    var s = new Rect(body.x + cx * 116, body.y + cy * 108, 104, 98);
                    Tex(s, G.satSel == i ? slotSelT : slotT, Color.white);
                    if (i < D.inv.Count && Crafting.ITEMS.TryGetValue(D.inv[i].id, out var it))
                    {
                        Text(new Rect(s.x, s.y + 6, s.width, 56), it.icon, 38, it.col, TextAnchor.MiddleCenter, true);
                        Text(new Rect(s.x + 6, s.y + 62, s.width - 12, 30), it.name, 12, TEXT, TextAnchor.UpperCenter, false, true, true);
                        if (D.inv[i].n > 1) Text(new Rect(s.x, s.y + 4, s.width - 8, 20), D.inv[i].n.ToString(), 15, ACCENT, TextAnchor.UpperRight, true);
                        if (GUI.Button(s, GUIContent.none, GUIStyle.none)) G.satSel = G.satSel == i ? -1 : i;
                    }
                }
                var sel = G.satSel >= 0 && G.satSel < D.inv.Count ? D.inv[G.satSel] : null;
                var info = new Rect(body.x, body.y + 446, body.width, 120);
                Panel(info, true, false);
                if (sel != null && Crafting.ITEMS.TryGetValue(sel.id, out var si))
                    Text(new Rect(info.x + 18, info.y + 14, info.width - 36, 100), "<b><color=#" + ColorUtility.ToHtmlStringRGB(si.col) + ">" + si.name + (sel.n > 1 ? " ×" + sel.n : "") + "</color></b>\n" + si.desc, 17, TEXT, TextAnchor.UpperLeft, false, false, true);
                else Text(new Rect(info.x + 18, info.y + 14, info.width - 36, 100), "Click an item to read about it.", 16, DIM);
                Text(new Rect(body.x, body.y + 580, body.width, 60), D.inv.Count + " / " + Crafting.INV_SLOTS + " slots. Gather at rocks, trees and wrecks out in the districts (E). Build at your Homestead, south-west of the city, with H.", 14, DIM, TextAnchor.UpperLeft, false, false, true);
            }
            else if (G.satTab == 1)
            {
                Text(new Rect(body.x, body.y, body.width, 30), "TOTAL LEVEL  <b>" + Crafting.TotalLv(D) + "</b> / " + Crafting.SKILL_IDS.Length * 99, 20, ACCENT);
                float y = body.y + 50;
                foreach (var sk in Crafting.SKILLS)
                {
                    int x = Crafting.SkillXp(D, sk.id), L = Crafting.LvForXp(x), lo = Crafting.XP_TABLE[L], hi = L < 99 ? Crafting.XP_TABLE[L + 1] : lo;
                    var row = new Rect(body.x, y, body.width, 92);
                    Tex(row, slotT, Color.white);
                    Text(new Rect(row.x + 20, row.y + 14, 60, 60), sk.icon, 40, sk.col, TextAnchor.MiddleCenter, true);
                    Text(new Rect(row.x + 96, row.y + 14, 400, 26), sk.name.ToUpperInvariant(), 19, TEXT, TextAnchor.UpperLeft, true);
                    Text(new Rect(row.xMax - 220, row.y + 14, 200, 26), L + " / 99", 19, ACCENT, TextAnchor.UpperRight, true);
                    Bar(new Rect(row.x + 96, row.y + 48, row.width - 116, 14), L < 99 ? (x - lo) / (float)Mathf.Max(1, hi - lo) : 1, sk.col);
                    Text(new Rect(row.x + 96, row.y + 66, row.width - 116, 20), x.ToString("N0") + " xp" + (L < 99 ? "  ·  " + (hi - x).ToString("N0") + " to level " + (L + 1) : ""), 13, DIM);
                    y += 104;
                }
            }
            else
            {
                var view = body;
                uiRects.Add(view);
                float rowH = 74, total = 0;
                foreach (var sk in CRAFT_SKILLS) { total += 44; foreach (var rc in Crafting.RECIPES) if (rc.skill == sk) total += rowH + 8; }
                craftScroll = GUI.BeginScrollView(view, craftScroll, new Rect(0, 0, view.width - 22, total));
                float y = 0;
                foreach (var sk in CRAFT_SKILLS)
                {
                    var sd = Crafting.SkillDef(sk); if (sd == null) continue;
                    Text(new Rect(0, y + 8, 600, 30), sd.icon + "  " + sd.name.ToUpperInvariant() + "   <size=15><color=#a8a8a8>LEVEL " + Crafting.SkillLv(D, sk) + "</color></size>", 20, ACCENT, TextAnchor.UpperLeft, true);
                    y += 44;
                    foreach (var rc in Crafting.RECIPES)
                    {
                        if (rc.skill != sk || !Crafting.ITEMS.TryGetValue(rc.outId, out var it)) continue;
                        bool lvOk = Crafting.SkillLv(D, sk) >= rc.level, ok = Crafting.CanCraft(D, rc);
                        var row = new Rect(0, y, view.width - 26, rowH);
                        Tex(row, slotT, ok ? Color.white : new Color(1, 1, 1, 0.6f));
                        Text(new Rect(row.x + 12, row.y + 10, 50, 50), it.icon, 32, it.col, TextAnchor.MiddleCenter, true);
                        Text(new Rect(row.x + 72, row.y + 10, 450, 26), "<b>" + it.name + (rc.outN > 1 ? " ×" + rc.outN : "") + "</b>", 17, TEXT);
                        string ins = (lvOk ? "" : "<color=#ff6a6a>") + "Lv " + rc.level + (lvOk ? "" : "</color>");
                        foreach (var (id, nn) in rc.inp)
                        {
                            bool have = Crafting.Count(D, id) >= nn;
                            string nm = Crafting.ITEMS.TryGetValue(id, out var ii) ? ii.name : id;
                            ins += "  ·  " + (have ? "" : "<color=#ff6a6a>") + nn + " " + nm + (have ? "" : "</color>");
                        }
                        Text(new Rect(row.x + 72, row.y + 38, 520, 24), ins + "  ·  " + rc.xp + " xp", 13, DIM);
                        if (GUI.Button(new Rect(row.xMax - 210, row.y + 14, 100, 46), "MAKE", ok ? btnGold : btn)) G.Craft(rc, 1);
                        if (GUI.Button(new Rect(row.xMax - 102, row.y + 14, 90, 46), "ALL", btn)) G.Craft(rc, 999);
                        y += rowH + 8;
                    }
                }
                GUI.EndScrollView();
            }
        }

        void Map(Player P)
        {
            float size = Mathf.Min(H - 120, W - 120);
            var r = new Rect(W / 2 - size / 2, H / 2 - size / 2, size, size);
            Panel(r);
            var inner = new Rect(r.x + 10, r.y + 10, size - 20, size - 20);
            bool south = AdNostra.World.South(P.pos);   // Antarctica's map down there, Ad-Nostra's up here
            var mtex = G.places != null ? G.places.MapTexAt(P.pos) : null;
            if (mtex) GUI.DrawTexture(inner, mtex);
            Vector2 ToMap(Vector3 wp) { var uv = Places.MapUV(wp); return new Vector2(inner.x + uv.x * inner.width, inner.yMax - uv.y * inner.height); }
            bool Here(Vector3 wp) => AdNostra.World.South(wp) == south;
            Text(new Rect(r.x + 24, r.y + 20, 400, 30), south ? "ANTARCTICA" : "AD-NOSTRA", 20, ACCENT, TextAnchor.UpperLeft, true);
            foreach (var z in G.world.zones)
            {
                if (z.id == "city" || z.id == "lantern" || !Here(z.c)) continue;
                var p = ToMap(z.c);
                Text(new Rect(p.x - 120, p.y - 12, 240, 22), z.name, 14, z.pl >= 4 ? new Color(1, 0.5f, 0.45f) : z.pl > 0 ? new Color(1, 0.85f, 0.6f) : Color.white, TextAnchor.MiddleCenter, true);
                if (z.pl > 0) Text(new Rect(p.x - 120, p.y + 8, 240, 18), "◆" + z.pl, 13, z.pl - G.PlayerPL >= 2 ? RED : ACCENT, TextAnchor.MiddleCenter, true);
            }
            foreach (var b in G.world.beacons) if (Here(b.pos)) Pin(ToMap(b.pos), 11, CYAN);
            { var f = south ? AdNostra.World.FERRY_S : AdNostra.World.FERRY_N; var fp = ToMap(f); Pin(fp, 11, new Color(0.6f, 0.9f, 1f)); Text(new Rect(fp.x - 90, fp.y + 8, 180, 18), south ? "FERRY · AD-NOSTRA" : "FERRY · ANTARCTICA", 12, new Color(0.6f, 0.9f, 1f), TextAnchor.UpperCenter, true); }
            if (G.places != null && !south)
                foreach (var t in G.places.trams)
                {
                    bool known = G.save.trams.Contains(t.id);
                    Pin(ToMap(t.pos), 11, known ? new Color(0.55f, 0.8f, 1f) : new Color(1, 1, 1, 0.35f), known);
                }
            if (!south)
            {   // the Governor's dais, with today's Governor (Croxian, or the deputy standing in)
                var p = ToMap(G.world.daisPos); Pin(p, 13, Color.white);
                Text(new Rect(p.x - 110, p.y + 9, 220, 18), G.GovernorName, 13, ACCENT, TextAnchor.UpperCenter, true);
            }
            var q = QuestTarget(); if (q.HasValue && Here(q.Value)) { var p = ToMap(q.Value); float pulse = 1 + 0.25f * Mathf.Sin(Time.unscaledTime * 4); Pin(p, 16 * pulse, new Color(1, 0.85f, 0.3f)); }
            // the named characters where they are now, with their names (your companions in green; the deputy on the
            // dais is already named there)
            foreach (var n in G.npcs)
                if (n.alive && n.legend && n.deputy == null && Here(n.pos))
                {
                    var p = ToMap(n.pos); var col = n.party ? GREEN : new Color(1f, 0.86f, 0.55f);
                    Pin(p, n.party ? 13 : 10, col);
                    Text(new Rect(p.x - 90, p.y + 8, 180, 18), n.name, n.party ? 13 : 12, col, TextAnchor.UpperCenter, true);
                }
            if (!south) { var p = ToMap(Homestead.Centre); Text(new Rect(p.x - 70, p.y - 10, 140, 20), "⌂ HOMESTEAD", 12, CYAN, TextAnchor.MiddleCenter, true); }
            var me = ToMap(P.pos);
            var o = GUI.matrix;
            GUIUtility.RotateAroundPivot(P.yaw * Mathf.Rad2Deg, me * S);
            Tex(new Rect(me.x - 5, me.y - 12, 10, 18), fillT, Color.white);
            Tex(new Rect(me.x - 9, me.y + 2, 18, 6), fillT, Color.white);
            GUI.matrix = o;
            var lg = new Rect(r.x + 20, r.yMax - 52, size - 40, 32);
            Tex(lg, pillT, Color.white);
            Text(lg, "<color=#3ee6ff>●</color> Beacons     <color=#8cccff>●</color> Tram stops (yours bright)     <color=#ffffff>●</color> Governor     <color=#ffd84a>●</color> Quest     <color=#ffdb8c>●</color> Named characters     <color=#52db80>●</color> Companions     ·     M or Esc to close", 14, TEXT, TextAnchor.MiddleCenter);
        }

        void Sheet(Player P)
        {
            var r = new Rect(24, 230, 440, 420);
            Panel(r);
            var c = P.cls; var D = G.save;
            Text(new Rect(r.x + 24, r.y + 20, 400, 30), D.name.ToUpperInvariant(), 24, ACCENT, TextAnchor.UpperLeft, true);
            Text(new Rect(r.x + 24, r.y + 56, 400, 340),
                c.icon + " " + c.name + "  ·  " + c.role + "\n\n" +
                "Level " + D.level + "   <color=#a8a8a8>" + D.xp + " / " + Data.XpNext(D.level) + " xp</color>\n" +
                "Power level ◆" + G.PlayerPL + "  ·  " + Armour(G.PlayerPL) + "\n" +
                "Health " + P.MaxHp + "   Energy " + P.MaxEn + "   Stamina " + P.MaxSt + "\n" +
                "Damage ×" + P.DmgScale.ToString("0.00") + "   Critical " + Mathf.RoundToInt(c.crit * 100) + "%\n" +
                "Total skill level " + Crafting.TotalLv(D) + "\n\n" +
                "Remnants destroyed " + D.kills + "   Deaths " + D.deaths + "\n" +
                "Credits " + D.credits.ToString("N0") + "\n" +
                "Time played " + Mathf.FloorToInt(D.played / 3600) + "h " + Mathf.FloorToInt(D.played % 3600 / 60) + "m\n\n" +
                "<color=#888888>C to close</color>", 16, TEXT, TextAnchor.UpperLeft, false, false, true);
        }

        static readonly string[,] HELP = {
            { "W A S D", "Move (Shift to sprint; costs stamina)" }, { "Space", "Jump; again in the air for a flip; hold on the way down to glide" },
            { "Q", "Slide when moving fast (hold), dodge roll when slow" }, { "Q + Space", "Bullet jump" },
            { "Mouse drag / wheel", "Turn the camera / zoom" }, { "Left click", "Light attack (click again to chain); hold for a heavy attack" },
            { "Right mouse", "Block. Raise it as a blow lands to parry, then light attack to riposte" },
            { "Tab  /  Z", "Lock on (Tab again to switch)  /  let go" }, { "1 – 2  ·  3", "Class abilities  ·  Concord Flask" },
            { "E", "Talk, rest at a beacon, ride the tram, gather, read the plaque" },
            { "I  ·  K", "Satchel, skills and crafting  ·  straight to crafting" }, { "M", "Map (of Ad-Nostra, or of Antarctica when you're there)" }, { "H", "Build at your Homestead" },
            { "C  ·  G  ·  B", "Character  ·  dance  ·  AFK mode (it plays on its own)" }, { "J", "Guilds: join one, see who's online, ask them for help" },
            { "Enter  ·  Tab", "Chat  ·  switch channel (General, Guild, Exciting RP, Beef)" }, { "/w  /r  /g", "Whisper  ·  reply  ·  guild chat (/help for the rest)" }, { "Esc", "Close a window, or the menu" } };

        void Help()
        {
            var r = new Rect(W / 2 - 420, H / 2 - 400, 840, 800);
            Panel(r);
            Text(new Rect(r.x + 30, r.y + 22, 780, 30), "CONTROLS", 26, ACCENT, TextAnchor.UpperLeft, true);
            for (int i = 0; i < HELP.GetLength(0); i++)
            {
                Text(new Rect(r.x + 30, r.y + 72 + i * 32, 230, 28), HELP[i, 0], 16, ACCENT, TextAnchor.UpperLeft, true);
                Text(new Rect(r.x + 270, r.y + 72 + i * 32, 540, 28), HELP[i, 1], 16, TEXT);
            }
            Text(new Rect(r.x + 30, r.y + 662, 780, 130), "<color=#6fe3ff><b>COMBAT</b></color>   Stamina pays for attacks, rolls, sprinting and blocked blows, and comes back once you stop. Remnants telegraph every blow with a red glint: roll through it, block it or parry it. Strike one that's turned away for a backstab. Something two power levels above you hits far harder and shrugs off your blows: Ilse Varn in the plaza sells stronger armour. Rest at a Concord Beacon to refill your flasks.", 15, TEXT, TextAnchor.UpperLeft, false, false, true);
        }

        void Death()
        {
            Fill(new Rect(0, 0, W, H), new Color(0.15f, 0, 0.02f, 0.55f));
            Text(new Rect(0, H * 0.36f, W, 80), "YOU HAVE FALLEN", 58, new Color(1, 0.35f, 0.4f), TextAnchor.MiddleCenter, true);
            Text(new Rect(0, H * 0.36f + 80, W, 30), "The Concord medics will carry you back to the beacon.", 19, TEXT, TextAnchor.MiddleCenter);
            var b = G.world.BeaconById(G.save.rest);
            if (Button(new Rect(W / 2 - 260, H * 0.36f + 140, 520, 62), (G.Outlaw && b != null && G.InTown(b.pos) ? (G.Loyalist ? "RISE AT FORT HAWTHORNE" : "RISE AT YOUR HOMESTEAD") : "RISE AT THE BEACON · " + (b != null ? b.name.ToUpperInvariant() : "PLAZA")), true)) G.Respawn();
        }

        void Pause()
        {
            Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.6f));
            if (pauseSettings)
            {
                Settings(new Rect(W / 2 - 300, 160, 600, 680));
                if (Button(new Rect(W / 2 - 100, 860, 200, 52), "BACK")) pauseSettings = false;
                return;
            }
            if (codexInPause) { Codex(); return; }
            if (pauseSave)
            {   // Hud.SaveData.cs
                SaveDataPanel(new Rect(W / 2 - 330, 150, 660, 660), true);
                if (G.mode == Game.Mode.World && Button(new Rect(W / 2 - 100, 840, 200, 52), "BACK")) { pauseSave = false; saveImport = null; saveMsg = null; }
                return;
            }
            Text(new Rect(0, H * 0.22f, W, 70), "PAUSED", 56, ACCENT, TextAnchor.MiddleCenter, true);
            float y = H * 0.22f + 110;
            if (Button(new Rect(W / 2 - 220, y, 440, 56), "RESUME", true)) { G.paused = false; Time.timeScale = 1; }
            if (Button(new Rect(W / 2 - 220, y + 68, 440, 56), "SETTINGS")) pauseSettings = true;
            if (Button(new Rect(W / 2 - 220, y + 136, 440, 56), "CONTROLS")) G.helpOpen = !G.helpOpen;
            if (Button(new Rect(W / 2 - 220, y + 204, 440, 56), "CODEX")) codexInPause = true;
            if (Button(new Rect(W / 2 - 220, y + 272, 440, 56), "SAVE DATA")) { pauseSave = true; saveMsg = null; saveImport = null; }
            if (Button(new Rect(W / 2 - 220, y + 340, 440, 56), "SAVE AND QUIT TO TITLE")) { G.QuitToTitle(); page = "main"; }
        }

        void Codex()
        {
            var cx = Data.D.codex; if (cx == null || cx.Length == 0) { page = "main"; codexInPause = false; return; }
            var r = new Rect(W / 2 - 620, 70, 1240, 920);
            Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.5f));
            Panel(r);
            Text(new Rect(r.x + 30, r.y + 22, 600, 40), "THE CODEX", 30, ACCENT, TextAnchor.UpperLeft, true);
            float row = Mathf.Min(34, 764f / cx.Length);   // every entry fits, however many there are
            for (int i = 0; i < cx.Length; i++)
            {
                var br = new Rect(r.x + 24, r.y + 76 + i * row, 340, row - 3);
                if (i == codexIndex) Tex(br, slotSelT, Color.white);
                Text(new Rect(br.x + 12, br.y, br.width - 12, br.height), cx[i].title, 15, i == codexIndex ? ACCENT : TEXT, TextAnchor.MiddleLeft);
                uiRects.Add(br);
                if (GUI.Button(br, GUIContent.none, GUIStyle.none)) { codexIndex = i; codexScroll = Vector2.zero; }
            }
            var e = cx[Mathf.Clamp(codexIndex, 0, cx.Length - 1)];
            var view = new Rect(r.x + 390, r.y + 76, 820, 740);
            float h = TextH(e.body, 18, 790) + 90;
            codexScroll = GUI.BeginScrollView(view, codexScroll, new Rect(0, 0, 800, h));
            Text(new Rect(0, 0, 790, 22), e.tag, 14, DIM, TextAnchor.UpperLeft, true, false);
            Text(new Rect(0, 24, 790, 40), e.title, 28, TEXT, TextAnchor.UpperLeft, true, false);
            Text(new Rect(0, 76, 790, h), e.body, 18, TEXT, TextAnchor.UpperLeft, false, false, true);
            GUI.EndScrollView();
            if (Button(new Rect(r.xMax - 200, r.yMax - 70, 170, 50), "CLOSE")) { page = "main"; codexInPause = false; }
        }
    }
}
