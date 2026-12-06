using System.Collections.Generic;
using UnityEngine;

namespace AdNostra
{
    // Touch controls for phones and tablets: a floating stick on the left, drag anywhere else to look (pinch to zoom),
    // the action buttons under the right thumb, and a row of window buttons along the top.
    //
    //   ⚔ attack: tap for a light attack, hold for a heavy one      ◈ block: hold (parry by timing, as with the mouse)
    //   ⟳ slide / roll (Q)    ⬆ jump: hold to glide    ◎ lock on: tap to lock or switch target, hold to release
    //   abilities 1-2 and the flask along the bottom    ☝ the prompt pill (E) when there's something to use
    //   the stick: push to the ring to run, drag past it to sprint
    //   building: ✚ places, ◈ switches to removing; the crosshair picks the spot
    //
    // Turns on by itself on a phone or tablet, or as soon as the screen is touched; a key press hands back to the
    // keyboard and mouse. Reads Input.touches directly (every finger), so moving, looking and pressing work together.
    [DefaultExecutionOrder(-100)]   // before Game.Update, which reads the presses
    public class TouchControls : MonoBehaviour
    {
        public static bool Active;
        public static Vector2 Move;       // x right, y forward, 0..1
        public static bool Sprint;
        public static Vector2 LookDelta;  // layout units dragged this frame
        public static float Zoom;         // metres to pull the camera in this frame

        // The in-game HUD's height in layout units on a touch screen: a phone gets a larger interface (720 lines
        // instead of the desktop's 1080); a tablet, being bigger and squarer, a little less so.
        public static float Ref => Screen.width < Screen.height * 1.6f ? 900 : 720;

        public static bool Pressed(string id) => btns.TryGetValue(id, out var b) && b.pressed;
        public static bool Released(string id) => btns.TryGetValue(id, out var b) && b.released;
        public static bool Held(string id) => btns.TryGetValue(id, out var b) && b.finger >= 0;
        public static float HeldFor(string id) => btns.TryGetValue(id, out var b) && b.finger >= 0 ? Time.unscaledTime - b.downT : 0;

        // where the build crosshair sits, in screen pixels (origin bottom-left, as Unity's input has it)
        public static Vector3 Crosshair => new Vector3(Screen.width * 0.5f, Screen.height * 0.55f, 0);

        class Btn
        {
            public string id, icon, label;
            public Vector2 c; public float r;       // round buttons
            public Rect rect; public bool pill;     // the top row and the prompt
            public bool visible, enabled = true, lit;
            public int finger = -1; public float downT;
            public bool pressed, released;
            public bool Hit(Vector2 u) => pill ? rect.Contains(u) : (u - c).sqrMagnitude <= r * r * 1.3f;
        }
        static readonly Dictionary<string, Btn> btns = new Dictionary<string, Btn>();
        static Btn B(string id) { if (!btns.TryGetValue(id, out var b)) btns[id] = b = new Btn { id = id }; return b; }

        Game G => Game.I;
        float U => Screen.height / Ref;          // pixels per layout unit
        float W => Screen.width / U;
        float H => Ref;

        const float STICK_R = 64;
        int stickId = -1; Vector2 stickOrigin, stickPos;
        int lookId = -1, pinchId = -1; Vector2 lookPos, pinchPos;
        bool decided, gameplay;

        Texture2D discT, ringT; GUIStyle txt; Font font;

        void Update()
        {
            DetectMode();
            foreach (var b in btns.Values) { b.pressed = b.released = false; b.visible = false; }
            LookDelta = Vector2.zero; Zoom = 0; Move = Vector2.zero; Sprint = false;

            if (!Active || G == null || G.mode != Game.Mode.World || G.player == null || G.chatOpen) { ReleaseAll(); return; }
            Layout();

            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                var u = new Vector2(t.position.x / U, (Screen.height - t.position.y) / U);
                int id = t.fingerId;
                switch (t.phase)
                {
                    case TouchPhase.Began:
                        Btn hit = null;
                        foreach (var b in btns.Values) if (b.visible && b.enabled && b.finger < 0 && b.Hit(u)) { hit = b; break; }
                        if (hit != null) { hit.finger = id; hit.downT = Time.unscaledTime; hit.pressed = true; break; }
                        if (!gameplay) break;
                        if (stickId < 0 && u.x < W * 0.42f && u.y > H * 0.36f) { stickId = id; stickOrigin = stickPos = u; break; }
                        if (lookId < 0) { lookId = id; lookPos = u; }
                        else if (pinchId < 0) { pinchId = id; pinchPos = u; }
                        break;
                    case TouchPhase.Moved:
                    case TouchPhase.Stationary:
                        if (id == stickId) stickPos = u;
                        else if (id == lookId || id == pinchId)
                        {
                            if (pinchId >= 0)
                            {
                                float before = (lookPos - pinchPos).magnitude;
                                if (id == lookId) lookPos = u; else pinchPos = u;
                                Zoom += ((lookPos - pinchPos).magnitude - before) * 0.025f;
                            }
                            else { LookDelta += u - lookPos; lookPos = u; }
                        }
                        break;
                    case TouchPhase.Ended:
                    case TouchPhase.Canceled:
                        Lift(id);
                        break;
                }
            }
            // fingers that vanished without an Ended (the page lost focus, a system gesture)
            foreach (var b in btns.Values) if (b.finger >= 0 && !Down(b.finger)) { b.finger = -1; b.released = true; }
            if (stickId >= 0 && !Down(stickId)) stickId = -1;
            if (lookId >= 0 && !Down(lookId)) Lift(lookId);
            if (pinchId >= 0 && !Down(pinchId)) Lift(pinchId);

            if (stickId >= 0 && gameplay)
            {
                var d = stickPos - stickOrigin;
                // the base follows a finger dragged far past the ring, so the stick never runs out
                if (d.magnitude > STICK_R * 1.7f) { stickOrigin = stickPos - d.normalized * STICK_R * 1.7f; d = stickPos - stickOrigin; }
                var v = d / STICK_R;
                Sprint = v.magnitude > 1.3f;
                if (v.magnitude > 1) v.Normalize();
                if (v.magnitude > 0.18f) Move = new Vector2(v.x, -v.y);
            }
            else stickId = -1;

            TopRowActions();
        }

        static bool Down(int finger)
        {
            for (int i = 0; i < Input.touchCount; i++) { var t = Input.GetTouch(i); if (t.fingerId == finger && t.phase != TouchPhase.Ended && t.phase != TouchPhase.Canceled) return true; }
            return false;
        }

        void Lift(int id)
        {
            if (id == stickId) stickId = -1;
            if (id == lookId) { lookId = pinchId; lookPos = pinchPos; pinchId = -1; }
            else if (id == pinchId) pinchId = -1;
            foreach (var b in btns.Values) if (b.finger == id) { b.finger = -1; b.released = true; }
        }

        void ReleaseAll()
        {
            stickId = lookId = pinchId = -1;
            foreach (var b in btns.Values) { if (b.finger >= 0) b.released = true; b.finger = -1; }
        }

        void DetectMode()
        {
            if (!decided) { decided = true; Active = Application.isMobilePlatform || WebClock.IsMobileBrowser; }
            if (Input.touchCount > 0) { Active = true; return; }
            if (!Active || Application.isMobilePlatform || WebClock.IsMobileBrowser) return;
            bool mouseBtn = Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2);
            if ((Input.anyKeyDown && !mouseBtn) || Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f) Active = false;   // back to keyboard and mouse
        }

        // ---------------------------------------------------------------- layout (layout units, y down)
        void Layout()
        {
            var P = G.player;
            bool building = G.home != null && G.home.building;
            bool window = G.paused || G.dialogueOpen || G.ui != null || G.sheetOpen || G.helpOpen;
            gameplay = G.Playing && !window && !P.dead;

            // the top row: back / menu, then the windows
            var top = new List<Btn>();
            var menu = B("menu"); menu.icon = window || building ? "✕" : "☰"; menu.label = window || building ? "BACK" : "MENU"; top.Add(menu);
            bool can = !G.paused && !G.dialogueOpen && !P.dead;
            void Win(string id, string label, bool lit) { var b = B(id); b.icon = null; b.label = label; b.enabled = can; b.lit = lit; top.Add(b); }
            Win("map", "MAP", G.ui == "map");
            Win("bag", "SATCHEL", G.ui == "satchel");
            Win("hero", "HERO", G.sheetOpen);
            if (building || Homestead.InArea(P.pos, 8)) Win("build", "BUILD", building);
            Win("guild", "GUILD", G.ui == "guild");
            Win("afk", G.afkOn ? "AFK ●" : "AFK", G.ui == "afk");   // AFK mode (Game.Afk.cs)
            Win("chat", G.UnreadTotal > 0 && G.ui != "chat" ? "CHAT •" : "CHAT", G.ui == "chat");   // the chat window: channels, the log, quick replies
            float bw = 104, gap = 8, total = top.Count * (bw + gap) - gap;
            float left = 480, right = W - 230;                      // between the player frame and the minimap
            if (total > right - left) { bw = Mathf.Max(64, (right - left - gap * (top.Count - 1)) / top.Count); total = top.Count * (bw + gap) - gap; }
            float x0 = Mathf.Clamp(W / 2 - total / 2, left, Mathf.Max(left, right - total));
            for (int i = 0; i < top.Count; i++) { var b = top[i]; b.pill = true; b.rect = new Rect(x0 + i * (bw + gap), 12, bw, 46); b.visible = true; }

            if (!gameplay) return;
            if (G.afkOn) return;   // AFK mode plays: no buttons to knock by accident (the stick on the left still takes over)

            // the action cluster under the right thumb
            var C = new Vector2(W - 120, H - 120);
            Round("attack", building ? "✚" : "⚔", building ? "PLACE" : null, C, 62);
            Round("block", "◈", building ? (G.home.remove ? "REMOVING" : "REMOVE") : null, C + new Vector2(-122, 0), 40).lit = building && G.home.remove;
            if (!building)
            {
                Round("roll", "⟳", null, C + new Vector2(-88, -88), 40);
                Round("lock", "◎", null, new Vector2(W - 48, H - 266), 32).lit = P.lockOn != null;
            }
            Round("jump", "⬆", null, C + new Vector2(0, -122), 40);

            // abilities and the flask along the bottom, left of the cluster
            if (!building)
            {
                int n = P.cls.abil.Length;
                for (int i = 0; i <= n; i++)
                {
                    var c = new Vector2(W - 300 - i * 82, H - 46);
                    if (i < n)
                    {
                        var a = P.cls.abil[i]; P.cds.TryGetValue(a.id, out float cd);
                        var b = Round("ab" + i, a.icon, null, c, 34); b.lit = P.en >= a.cost && cd <= 0;
                    }
                    else { var b = Round("flask", "⚗", null, c, 34); b.lit = G.save.flasks > 0; }
                }
            }

            // the prompt (E): a pill to tap
            if (G.prompt != null)
            {
                var b = B("use"); b.pill = true; b.visible = true; b.icon = "☝"; b.label = G.prompt;
                float w = Mathf.Min(W * 0.6f, 110 + G.prompt.Length * 11);
                b.rect = new Rect(W / 2 - w / 2, H * 0.62f, w, 58);
            }
        }

        Btn Round(string id, string icon, string label, Vector2 c, float r)
        {
            var b = B(id); b.pill = false; b.icon = icon; b.label = label; b.c = c; b.r = r; b.visible = true; b.enabled = true; b.lit = false;
            return b;
        }

        void TopRowActions()
        {
            if (Pressed("menu")) G.Back();
            if (Pressed("map")) G.ToggleWindow("map");
            if (Pressed("bag")) G.ToggleWindow("satchel");
            if (Pressed("hero")) G.sheetOpen = !G.sheetOpen;
            if (Pressed("build")) G.ToggleBuild(!G.home.building);
            if (Pressed("chat")) G.TouchChat();
            if (Pressed("guild")) G.ToggleWindow("guild");
            if (Pressed("afk")) G.ToggleWindow("afk");
        }

        // ---------------------------------------------------------------- drawing
        static readonly Color ACCENT = new Color(0.36f, 0.86f, 1f), INK = new Color(0.03f, 0.04f, 0.055f, 0.55f), DIM = new Color(0.6f, 0.65f, 0.69f);

        void OnGUI()
        {
            if (!Active || G == null || G.mode != Game.Mode.World || G.player == null || G.chatOpen) return;
            if (Event.current.type != EventType.Repaint) return;   // drawing only: input comes from Input.touches
            Setup();
            GUI.depth = -10;   // over the HUD
            var keep = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(U, U, 1));

            if (stickId >= 0)
            {
                Disc(stickOrigin, STICK_R * 1.3f, new Color(1, 1, 1, Sprint ? 0.10f : 0.04f));
                Ring(stickOrigin, STICK_R, new Color(ACCENT.r, ACCENT.g, ACCENT.b, 0.5f));
                var k = stickPos - stickOrigin; if (k.magnitude > STICK_R * 1.3f) k = k.normalized * STICK_R * 1.3f;
                Disc(stickOrigin + k, 30, new Color(ACCENT.r, ACCENT.g, ACCENT.b, Sprint ? 0.9f : 0.6f));
            }
            else if (gameplay) Ring(new Vector2(150, H - 150), STICK_R, new Color(1, 1, 1, 0.12f));   // where the stick lives

            if (gameplay && G.home != null && G.home.building)
            {
                var ch = new Vector2(W / 2, H * 0.45f);
                Fill(new Rect(ch.x - 14, ch.y - 1.5f, 28, 3), Color.white); Fill(new Rect(ch.x - 1.5f, ch.y - 14, 3, 28), Color.white);
            }

            foreach (var b in btns.Values)
            {
                if (!b.visible) continue;
                bool down = b.finger >= 0;
                if (b.pill)
                {
                    var bg = down || b.lit ? new Color(0.07f, 0.24f, 0.30f, 0.85f) : new Color(0.03f, 0.04f, 0.055f, 0.72f);
                    Pill(b.rect, bg, new Color(ACCENT.r, ACCENT.g, ACCENT.b, b.enabled ? 0.7f : 0.25f));
                    var col = b.enabled ? (down || b.lit ? Color.white : ACCENT) : DIM;
                    string s = b.icon != null ? b.icon + "  " + b.label : b.label;
                    Label(b.rect, s, b.id == "use" ? 22 : 17, col);
                }
                else
                {
                    bool idle = b.id.StartsWith("ab") || b.id == "flask" ? !b.lit : false;
                    Disc(b.c, b.r, down ? new Color(0.10f, 0.32f, 0.40f, 0.85f) : b.lit && !(b.id.StartsWith("ab") || b.id == "flask") ? new Color(0.07f, 0.24f, 0.30f, 0.75f) : INK);
                    Ring(b.c, b.r, new Color(ACCENT.r, ACCENT.g, ACCENT.b, idle ? 0.25f : down ? 1 : 0.6f));
                    var r = new Rect(b.c.x - b.r, b.c.y - b.r, b.r * 2, b.r * 2);
                    Label(b.label != null ? new Rect(r.x, r.y - 8, r.width, r.height) : r, b.icon, Mathf.RoundToInt(b.r * 0.85f), idle ? DIM : down ? Color.white : ACCENT);
                    if (b.label != null) Label(new Rect(r.x - 20, r.y + r.height * 0.58f, r.width + 40, 20), b.label, 12, Color.white);
                    if (b.id == "flask") Label(new Rect(r.x, r.yMax - 4, r.width, 18), "×" + G.save.flasks, 13, Color.white);
                }
            }
            GUI.matrix = keep;
        }

        void Setup()
        {
            if (discT) return;
            font = Hud.MakeFont();
            txt = new GUIStyle { font = font, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, richText = false, clipping = TextClipping.Overflow };
            discT = Circle(128, false); ringT = Circle(128, true);
        }

        static Texture2D Circle(int n, bool ring)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            var px = new Color32[n * n]; float R = n / 2f - 1, w = ring ? n * 0.025f : 0;
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float d = new Vector2(x + 0.5f - n / 2f, y + 0.5f - n / 2f).magnitude;
                float a = ring ? Mathf.Clamp01(1 - Mathf.Abs(d - (R - w)) / w) : Mathf.Clamp01(R - d);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            t.SetPixels32(px); t.Apply(true, true);
            return t;
        }

        void Disc(Vector2 c, float r, Color col) { var o = GUI.color; GUI.color = col; GUI.DrawTexture(new Rect(c.x - r, c.y - r, r * 2, r * 2), discT); GUI.color = o; }
        void Ring(Vector2 c, float r, Color col) { var o = GUI.color; GUI.color = col; GUI.DrawTexture(new Rect(c.x - r, c.y - r, r * 2, r * 2), ringT); GUI.color = o; }
        void Fill(Rect r, Color col) { var o = GUI.color; GUI.color = col; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = o; }

        void Pill(Rect r, Color bg, Color edge)
        {
            float h = r.height;
            Disc(new Vector2(r.x + h / 2, r.center.y), h / 2, bg); Disc(new Vector2(r.xMax - h / 2, r.center.y), h / 2, bg);
            Fill(new Rect(r.x + h / 2, r.y, r.width - h, h), bg);
            Fill(new Rect(r.x + h / 2, r.y, r.width - h, 1.2f), edge); Fill(new Rect(r.x + h / 2, r.yMax - 1.2f, r.width - h, 1.2f), edge);
        }

        void Label(Rect r, string s, int size, Color c)
        {
            if (string.IsNullOrEmpty(s)) return;
            txt.fontSize = size;
            txt.normal.textColor = new Color(0, 0, 0, c.a * 0.6f); GUI.Label(new Rect(r.x + 1, r.y + 1.5f, r.width, r.height), s, txt);
            txt.normal.textColor = c; GUI.Label(r, s, txt);
        }
    }
}
