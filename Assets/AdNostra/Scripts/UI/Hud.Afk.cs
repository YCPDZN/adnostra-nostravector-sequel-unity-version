using UnityEngine;

namespace AdNostra
{
    // AFK mode on screen (Game.Afk.cs): a button under the minimap that opens the settings, a status panel while it's
    // playing, and the settings window (the job, the district, the skill, and what it may do on its own).
    public partial class Hud
    {
        static readonly Color AFK_C = new Color(1f, 0.78f, 0.3f);
        float afkPanelH;   // how far the quest tracker moves down to make room

        // under the minimap: the AFK button, or the status panel while it's on (drawn in the HUD's space)
        void AfkHud(Player P)
        {
            bool touch = TouchControls.Active;
            float size = touch ? 180 : 240, x = W - 384, y = 24 + size + 10, w = 360;
            if (!G.afkOn)
            {
                afkPanelH = 0;
                if (touch) return;   // (on touch, AFK is in the top row)
                var br = new Rect(W - 24 - size, y, size, 40);
                if (Button(br, "AFK MODE  ·  B")) G.ToggleWindow("afk");
                return;
            }
            float bh = touch ? 46 : 34, h = touch ? 170 : 132;
            var r = new Rect(x, y, w, h);
            Panel(r);
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 4);
            Tex(new Rect(r.x + 14, r.y + 16, 12, 12), dotT, new Color(AFK_C.r, AFK_C.g, AFK_C.b, pulse));
            Text(new Rect(r.x + 34, r.y + 8, 200, 26), "AFK · " + Game.AFK_JOB_NAMES[(int)G.afkJob], 17, AFK_C, TextAnchor.UpperLeft, true);
            int t = Mathf.FloorToInt(G.afkTime);
            Text(new Rect(r.xMax - 120, r.y + 10, 106, 24), (t / 3600 > 0 ? (t / 3600) + ":" : "") + ((t / 60) % 60).ToString(t / 3600 > 0 ? "00" : "0") + ":" + (t % 60).ToString("00"), 15, DIM, TextAnchor.UpperRight);
            Text(new Rect(r.x + 14, r.y + 36, w - 28, 22), G.afkStatus, 14, TEXT);
            string stats = "<color=#ff8a9a>⚔ " + G.AfkKills + "</color>   <color=#c9a3ff>✦ " + G.afkXp.ToString("N0") + " XP</color>   <color=#6fe3ff>⬡ " + G.AfkCredits.ToString("N0") + "</color>   <color=#9fe0a8>✚ " + G.AfkItems + "</color>" + (G.afkDeaths > 0 ? "   <color=#a8a8a8>☠ " + G.afkDeaths + "</color>" : "");
            Text(new Rect(r.x + 14, r.y + 60, w - 28, 22), stats, 14, TEXT);
            if (Button(new Rect(r.x + 14, r.y + 88, (w - 38) / 2, bh), "SETTINGS")) G.ToggleWindow("afk");
            if (Button(new Rect(r.x + 24 + (w - 38) / 2, r.y + 88, (w - 38) / 2, bh), "STOP" + (touch ? "" : "  ·  B"), true)) G.StopAfk(null);
            if (touch) Text(new Rect(r.x + 14, r.y + 88 + bh + 6, w - 28, 22), "Touch the left side of the screen to take over", 14, DIM);
            afkPanelH = h + 12;
        }

        // the settings window
        void AfkWindow()
        {
            G.AfkEnsureLoaded();
            bool touch = TouchControls.Active; int small = touch ? 16 : 13;   // (on touch this is drawn larger: Hud.cs calls it in touch space)
            var r = new Rect(W / 2 - 400, Mathf.Max(10, H / 2 - 330), 800, 660);
            Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.35f));
            Panel(r);
            Text(new Rect(r.x + 30, r.y + 22, 600, 36), "AFK MODE", 30, AFK_C, TextAnchor.UpperLeft, true);
            if (Button(new Rect(r.xMax - 70, r.y + 20, 46, 46), "✕")) G.ui = null;
            Text(new Rect(r.x + 30, r.y + 64, r.width - 60, 50), touch ? "Your Ascendant plays on its own while you're away. The screen stays on and the game runs at 30 fps to save battery. Touch the left side of the screen to take the controls back." : "Your Ascendant plays on its own while you're away. Press <b>B</b> any time to start or stop. Moving yourself (WASD, Space or Q) takes the controls straight back.", touch ? 16 : 15, DIM, TextAnchor.UpperLeft, false, false, true);

            // the job
            float y = r.y + 122;
            Text(new Rect(r.x + 30, y, 200, 24), "WHAT TO DO", 14, ACCENT, TextAnchor.UpperLeft, true);
            string[] desc = { "Fight a district's Remnants", "Mine, chop and salvage", "Hunt, and gather between fights" };
            float bw = (r.width - 60 - 24) / 3;
            for (int i = 0; i < 3; i++)
            {
                var b = new Rect(r.x + 30 + i * (bw + 12), y + 28, bw, touch ? 58 : 50);
                if (Button(b, Game.AFK_JOB_NAMES[i], (int)G.afkJob == i)) { G.afkJob = (Game.AfkJob)i; G.AfkSave(); }
                Text(new Rect(b.x + 4, b.yMax + 6, b.width - 8, 40), desc[i], small, (int)G.afkJob == i ? TEXT : DIM, TextAnchor.UpperCenter, false, false, true);
            }

            // where, and what to gather
            y += 140;
            bool hunts = G.afkJob != Game.AfkJob.Gather, gathers = G.afkJob != Game.AfkJob.Hunt;
            AfkPicker(new Rect(r.x + 30, y, r.width - 60, 44), "DISTRICT", G.AfkZoneLabel(), hunts, d => G.AfkCycleZone(d));
            AfkPicker(new Rect(r.x + 30, y + 56, r.width - 60, 44), "GATHER", G.AfkSkillLabel(), gathers, d => G.AfkCycleSkill(d));
            if (G.afkJob == Game.AfkJob.Grind) Text(new Rect(r.x + 30, y + 104, r.width - 60, 22), "Grinding gathers only at the nodes in and around the district.", small, DIM);

            // what it may do on its own
            y += 134;
            Text(new Rect(r.x + 30, y, 300, 24), "ON ITS OWN, IT MAY", 14, ACCENT, TextAnchor.UpperLeft, true);
            AfkToggle(new Rect(r.x + 30, y + 28, r.width - 60, 36), "Drink a flask when its health drops under half", ref G.afkFlasks);
            AfkToggle(new Rect(r.x + 30, y + 68, r.width - 60, 36), "Walk back to a beacon to rest when it's hurt and out of flasks", ref G.afkRest);
            AfkToggle(new Rect(r.x + 30, y + 108, r.width - 60, 36), "Rise at the beacon by itself after falling", ref G.afkRise);

            // go
            var go = new Rect(r.x + r.width / 2 - 200, r.yMax - 76, 400, 56);
            if (G.afkOn) { if (Button(go, "STOP AFK MODE")) { G.StopAfk(null); } }
            else if (Button(go, "START AFK MODE", true)) { G.ui = null; G.StartAfk(); }
        }

        void AfkPicker(Rect r, string label, string value, bool on, System.Action<int> cycle)
        {
            Text(new Rect(r.x, r.y + 10, 120, 24), label, 15, on ? TEXT : DIM, TextAnchor.UpperLeft, true);
            var left = new Rect(r.x + 130, r.y, 50, r.height); var right = new Rect(r.xMax - 50, r.y, 50, r.height);
            if (Button(left, "◀", false, on)) cycle(-1);
            if (Button(right, "▶", false, on)) cycle(1);
            Tex(new Rect(left.xMax + 8, r.y, right.x - left.xMax - 16, r.height), slotT, new Color(1, 1, 1, on ? 1 : 0.4f));
            Text(new Rect(left.xMax + 8, r.y, right.x - left.xMax - 16, r.height), value, TouchControls.Active ? 18 : 16, on ? AFK_C : DIM, TextAnchor.MiddleCenter, true);
        }

        void AfkToggle(Rect r, string label, ref bool v)
        {
            var box = new Rect(r.x, r.y + 3, 30, 30);
            Tex(box, slotT, Color.white);
            if (v) Text(box, "✓", 20, AFK_C, TextAnchor.MiddleCenter, true);
            Text(new Rect(r.x + 44, r.y, r.width - 44, r.height), label, TouchControls.Active ? 18 : 16, v ? TEXT : DIM, TextAnchor.MiddleLeft);
            uiRects.Add(r);
            if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { v = !v; G.AfkSave(); }
        }
    }
}
