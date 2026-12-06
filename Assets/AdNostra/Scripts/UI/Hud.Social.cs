using System.Collections.Generic;
using UnityEngine;

namespace AdNostra
{
    // The social side of the HUD (Game.Social.cs): the chat with its channel tabs (General, Guild, Exciting RP, Beef),
    // the Beef Chat language warning, the notification cards, the guild window (J) and, on touch screens, the chat
    // window (the CHAT button).
    //
    // Touch: the guild window, the chat window and conversations are drawn in the touch HUD's larger layout
    // (InTouchSpace) and fill the screen below the top row; their lists scroll by dragging (Scroll); a drag never
    // counts as a tap on a button underneath it (Tap). Notification cards sit at the top of the screen, and the
    // ones that ask something (someone wants a hand, a whisper) have a button to answer with one tap.
    public partial class Hud
    {
        static readonly Color[] TAB_COL = { new Color(1f, 0.78f, 0.55f), Game.GUILD_C, Game.RP_C, Game.BEEF_C, Game.TI_C, Game.CR_C, Game.HL_C };
        static readonly string[] TAB_HEAD =
        {
            "General  ·  everyone in Ad-Nostra",
            "Guild  ·  your guild only",
            "Exciting Roleplay  ·  SFW, in character, completely unhinged",
            "Beef Chat  ·  strong language  ·  /beef off to hide it",
            "Terra Imperia Remnants  ·  those who served, and walked away",
            "Catharsis Remnants  ·  those who walked out of the dark",
            "Hawthorne Loyalists  ·  still loyal, still plotting, still watched by the Concord",
        };

        // ---------------------------------------------------------------- touch layout and drag scrolling
        // draw in the touch HUD's layout units (TouchControls.Ref lines tall, so everything is larger on a phone)
        void InTouchSpace(System.Action draw)
        {
            if (!TouchControls.Active) { draw(); return; }
            var keepM = GUI.matrix; float keepS = S, keepW = W, keepH = H;
            S = Screen.height / TouchControls.Ref; GUI.matrix = Matrix4x4.Scale(new Vector3(S, S, 1)); W = Screen.width / S; H = TouchControls.Ref;
            try { draw(); }
            finally { S = keepS; W = keepW; H = keepH; GUI.matrix = keepM; }
        }

        // a list that scrolls by dragging a finger (or the mouse) and by the wheel; returns the new offset
        string dragId; bool dragging; float dragY0, dragMoved;
        float Scroll(string id, Rect view, float scroll, float contentH)
        {
            var e = Event.current; float max = Mathf.Max(0, contentH - view.height);
            switch (e.type)
            {
                case EventType.MouseDown:
                    if (view.Contains(e.mousePosition)) { dragId = id; dragging = true; dragMoved = 0; dragY0 = e.mousePosition.y; }
                    break;
                case EventType.MouseDrag:
                    if (dragging && dragId == id)
                    {
                        float d = e.mousePosition.y - dragY0; dragY0 = e.mousePosition.y;
                        dragMoved += Mathf.Abs(d); scroll -= d;
                        if (dragMoved > 10) e.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (dragId == id) dragging = false;
                    break;
                case EventType.ScrollWheel:
                    if (view.Contains(e.mousePosition)) { scroll += e.delta.y * 24; e.Use(); }
                    break;
            }
            return Mathf.Clamp(scroll, 0, max);
        }
        bool Tap(bool clicked) => clicked && dragMoved <= 10;   // a button inside a scrolled list: not when it was a drag

        // ---------------------------------------------------------------- the chat (keyboard and mouse; on touch, the last few lines)
        void ChatLog()
        {
            bool open = G.chatOpen, touch = TouchControls.Active;
            const float X = 24, WIDTH = 576;
            var box = new Rect(16, H - 330, 600, 320);
            if (open) Panel(box, true, false);
            if (!touch || open) ChatTabs(new Rect(16, H - 368, 600, 32), open, 13);   // on touch, the CHAT button's window has the tabs
            if (open) Text(new Rect(X, box.y + 6, WIDTH, 20), ChanHead(), 13, DIM);
            if (G.chatTab == Game.CH_BEEF && !Game.BeefOk) { if (!touch || open) BeefWarning(box); return; }

            var lines = G.VisibleChat(open);
            float y = H - 70, top = open ? box.y + 30 : H - 330;
            int shown = 0, most = touch && !open ? 4 : 14;
            float viewA = Mathf.Clamp01((30 - (G.time - G.chatTabT)) / 4);   // a channel just picked shows for a while
            for (int i = lines.Count - 1; i >= 0 && shown < most; i--)
            {
                var l = lines[i]; float age = G.time - l.t;
                float a = open ? 1 : Mathf.Max(Mathf.Clamp01((30 - age) / 4), l.sys ? 0 : viewA);
                if (a <= 0.01f) continue;
                float h = Mathf.Max(22, TextH(l.text, 15, WIDTH));
                if (y - h < top) break;
                y -= h;
                Text(new Rect(X, y, WIDTH, h), l.text, 15, new Color(l.col.r, l.col.g, l.col.b, a), TextAnchor.UpperLeft, false, true, true);
                shown++;
            }
        }

        string ChanHead()
        {
            if (G.chatTab == Game.CH_GUILD && G.InGuild) return "‹" + G.save.guild + "›  ·  " + G.GuildOnlineCount(G.MyGuild) + " online";
            if (G.chatTab == Game.CH_RP) return TAB_HEAD[Game.CH_RP] + "  ·  " + Lines.List("RP_MEMBERS").Count + " members";
            return TAB_HEAD[G.chatTab];
        }

        void ChatTabs(Rect r, bool open, int size)
        {
            var chans = new List<int>();
            for (int c = 0; c < Game.CHANNELS; c++) if (G.ChanOpen(c)) chans.Add(c);
            float gap = 6, w = (r.width - gap * (chans.Count - 1)) / chans.Count, alpha = open ? 1 : 0.72f;
            if (w < 110) size = Mathf.Max(11, size - 2);   // six channels on the keyboard layout's narrow strip
            for (int i = 0; i < chans.Count; i++)
            {
                int c = chans[i];
                var b = new Rect(r.x + i * (w + gap), r.y, w, r.height);
                bool on = G.chatTab == c;
                Tex(b, on ? btnHoverT : btnT, new Color(1, 1, 1, on ? alpha : alpha * 0.75f));
                if (on) Fill(new Rect(b.x + 10, b.yMax - 4, b.width - 20, 2), new Color(TAB_COL[c].r, TAB_COL[c].g, TAB_COL[c].b, alpha));
                int n = c == Game.CH_BEEF && !Game.BeefOk ? 0 : G.unread[c];
                string name = w >= 250 ? Game.CHAN_TABS_LONG[c] : Game.CHAN_TABS[c];   // the full name where there's room
                string label = name + (c == Game.CH_BEEF ? " ⚠" : "") + (n > 0 && !on ? "  <color=#ffd166>" + n + "</color>" : "");
                var tc = on ? TAB_COL[c] : DIM; tc.a = alpha;
                Text(b, label, size, tc, TextAnchor.MiddleCenter, true);
                uiRects.Add(b);
                if (GUI.Button(b, GUIContent.none, GUIStyle.none)) { G.SetChatTab(c); chatFromBottom = 0; }
            }
        }

        // shown in place of Beef Chat until it's accepted
        void BeefWarning(Rect area)
        {
            bool touch = TouchControls.Active;
            float bh = touch ? 56 : 46;
            var r = new Rect(area.x + 10, area.y + 34, Mathf.Min(area.width - 20, 720), touch ? 220 : 196);
            Panel(r);
            Text(new Rect(r.x + 20, r.y + 14, r.width - 40, 26), "⚠  BEEF CHAT", 19, Game.BEEF_C, TextAnchor.UpperLeft, true);
            Text(new Rect(r.x + 20, r.y + 46, r.width - 40, 80), "Where a select few Ascendants trash-talk each other for no reason at all. It has swearing and insults. Show it?", touch ? 17 : 15, TEXT, TextAnchor.UpperLeft, false, false, true);
            float bw = (r.width - 60) / 2;
            if (Button(new Rect(r.x + 20, r.yMax - bh - 18, bw, bh), "SHOW BEEF CHAT", true)) { Game.BeefOk = true; G.unread[Game.CH_BEEF] = 0; }
            if (Button(new Rect(r.xMax - 20 - bw, r.yMax - bh - 18, bw, bh), "NO THANKS")) G.SetChatTab(Game.CH_GENERAL);
        }

        // Enter to talk (into the channel you're on); Enter again to send, Esc to cancel, Tab for the next channel
        int moveEnd;   // frames left to put the cursor after text the chat opened with
        void ChatInput()
        {
            var e = Event.current;
            bool ret = e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter);
            if (!G.chatOpen)
            {
                if (ret && !G.dialogueOpen && !G.paused && G.ui == null) { G.chatOpen = true; chatText = ""; e.Use(); }
                return;
            }
            if (G.chatPrefill != null) { chatText = G.chatPrefill; G.chatPrefill = null; moveEnd = 4; }
            if (ret) { G.chatOpen = false; G.SendChat(chatText); chatText = ""; e.Use(); return; }
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { G.chatOpen = false; chatText = ""; e.Use(); return; }
            if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Tab || e.character == '\t')) { if (e.keyCode == KeyCode.Tab) G.NextChatTab(); e.Use(); }
            var tag = new Rect(24, H - 54, 118, 38);
            Text(tag, "[" + (G.chatTab == Game.CH_GENERAL || G.chatTab == Game.CH_GUILD || G.chatTab == Game.CH_BEEF ? Game.CHAN_TABS[G.chatTab] : Game.CHAN_PREFIX[G.chatTab]) + "]", 15, TAB_COL[G.chatTab], TextAnchor.MiddleLeft, true);
            var r = new Rect(146, H - 54, 458, 38);
            uiRects.Add(r);
            GUI.SetNextControlName("chat");
            chatText = GUI.TextField(r, chatText, 200, field);
            GUI.FocusControl("chat");
            CursorToEnd();
        }

        void CursorToEnd()
        {
            if (moveEnd <= 0 || Event.current.type != EventType.Repaint) return;
            moveEnd--;
            if (GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl) is TextEditor te) { te.text = chatText; te.MoveTextEnd(); }
        }

        // ---------------------------------------------------------------- the chat window (touch: the CHAT button)
        float chatFromBottom;   // how far up the log has been scrolled (0: at the newest line)
        readonly List<float> lineH = new List<float>();

        void ChatWindow()
        {
            var e = Event.current;
            var r = new Rect(16, 66, W - 32, H - 80);
            Panel(r);
            ChatTabs(new Rect(r.x + 16, r.y + 14, r.width - 32 - 74, 56), true, 17);
            if (Button(new Rect(r.xMax - 72, r.y + 14, 56, 56), "✕")) { G.ui = null; G.chatTyping = false; return; }
            Text(new Rect(r.x + 22, r.y + 78, r.width - 44, 22), ChanHead(), 15, DIM);
            var bar = new Rect(r.x + 16, r.yMax - 76, r.width - 32, 60);
            var view = new Rect(r.x + 22, r.y + 106, r.width - 44, bar.y - 12 - (r.y + 106));
            G.unread[G.chatTab] = 0;   // you're reading it

            if (G.chatTab == Game.CH_BEEF && !Game.BeefOk) { BeefWarning(new Rect(view.x - 10, view.y - 34, view.width + 20, view.height)); return; }

            // the log: every line of the channel (with your whispers), newest at the bottom; drag to scroll back
            const int FS = 18;
            var lines = G.VisibleChat(true);
            lineH.Clear(); float total = 0;
            foreach (var l in lines) { float h = Mathf.Max(26, TextH(l.text, FS, view.width - 12)) + 4; lineH.Add(h); total += h; }
            float max = Mathf.Max(0, total - view.height);
            chatFromBottom = Mathf.Clamp(chatFromBottom, 0, max);
            float scroll = Scroll("chatlog", view, max - chatFromBottom, total);
            chatFromBottom = max - scroll;
            GUI.BeginGroup(view);
            float y = total < view.height ? view.height - total : -scroll;
            for (int i = 0; i < lines.Count; i++)
            {
                float h = lineH[i];
                if (y + h > 0 && y < view.height) Text(new Rect(0, y, view.width - 12, h), lines[i].text, FS, lines[i].col, TextAnchor.UpperLeft, false, true, true);
                y += h;
            }
            if (lines.Count == 0) Text(new Rect(0, view.height / 2 - 14, view.width, 28), "Nothing here yet.", 17, DIM, TextAnchor.MiddleCenter);
            GUI.EndGroup();
            if (chatFromBottom > 40 && Button(new Rect(view.xMax - 170, view.yMax - 54, 160, 48), "↓  NEWEST")) chatFromBottom = 0;

            // the bottom: typing (a touch screen outside a browser: the field brings up the keyboard), or the buttons
            if (G.chatTyping && !WebClock.IsWeb)
            {
                if (G.chatPrefill != null) { chatText = G.chatPrefill; G.chatPrefill = null; moveEnd = 4; }
                bool send = e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter);
                var fr = new Rect(bar.x, bar.y + 2, bar.width - 340, 56);
                GUI.SetNextControlName("chatw");
                chatText = GUI.TextField(fr, chatText, 200, field);
                GUI.FocusControl("chatw");
                CursorToEnd();
                if (Button(new Rect(bar.xMax - 328, bar.y + 2, 160, 56), "SEND", true)) send = true;
                if (Button(new Rect(bar.xMax - 160, bar.y + 2, 160, 56), "CANCEL")) { G.chatTyping = false; chatText = ""; }
                if (send) { G.SendChat(chatText); chatText = ""; G.chatTyping = false; chatFromBottom = 0; if (e.type == EventType.KeyDown) e.Use(); }
                return;
            }
            var qs = new List<(string label, System.Action act, bool gold)>();
            qs.Add(("✎  SAY SOMETHING", () => { G.StartTyping(""); chatFromBottom = 0; }, true));
            if (G.HelpAsked) qs.Add(("I'LL HELP " + G.HelpAskedBy, () => G.AnswerHelpAsk(), true));
            if (G.LastWhisper != null) qs.Add(("REPLY TO " + G.LastWhisper, () => G.StartTyping("/r "), false));
            if (G.chatTab == Game.CH_GENERAL || G.chatTab == Game.CH_GUILD) qs.Add(("ASK FOR HELP", () => { G.QuickAskForHelp(); chatFromBottom = 0; }, false));
            qs.Add(("o/", () => { G.SendChat("o/"); chatFromBottom = 0; }, false));
            qs.Add(("THANKS!", () => { G.SendChat("thanks!"); chatFromBottom = 0; }, false));
            float gap = 10, bw = Mathf.Min(300, (bar.width - gap * (qs.Count - 1)) / qs.Count);
            for (int i = 0; i < qs.Count; i++)
                if (Button(new Rect(bar.x + i * (bw + gap), bar.y + 2, bw, 56), qs[i].label, qs[i].gold)) { qs[i].act(); break; }
        }

        // ---------------------------------------------------------------- notification cards
        void Toasts()
        {
            var list = G.toasts; if (list.Count == 0) return;
            bool touch = TouchControls.Active;
            const float h = 64;
            float y = touch ? 68 : H - 96;   // on touch, at the top under the buttons; otherwise above the key hints
            int n = 0;
            for (int i = list.Count - 1; i >= 0 && n < 3; i--, n++)
            {
                var t = list[i]; float age = Time.unscaledTime - t.t;
                float slide = Mathf.Clamp01(age * 5), a = slide * Mathf.Clamp01((t.life - age) * 1.5f);
                if (a <= 0.01f) continue;
                bool act = t.act != null && t.action != null;
                float w = act ? 470 : 380, bw = 140;
                float x = touch ? W / 2 - w / 2 : W - 24 - w + (1 - slide) * 40;
                var r = new Rect(x, touch ? y - (1 - slide) * 20 : y - h, w, h);
                var o = GUI.color; GUI.color = new Color(1, 1, 1, a); Panel(r, false, act); GUI.color = o;
                Fill(new Rect(r.x + 8, r.y + 12, 3, h - 24), new Color(t.col.r, t.col.g, t.col.b, a));
                float tw = w - 34 - (act ? bw + 10 : 0);
                Text(new Rect(r.x + 22, r.y + 9, tw, 20), t.title, 13, new Color(t.col.r, t.col.g, t.col.b, a), TextAnchor.UpperLeft, true);
                Text(new Rect(r.x + 22, r.y + 31, tw, 26), t.body, 17, new Color(TEXT.r, TEXT.g, TEXT.b, a));
                if (act && Button(new Rect(r.xMax - bw - 10, r.y + 10, bw, h - 20), t.action, true)) { var f = t.act; list.Remove(t); f(); break; }
                y += touch ? h + 8 : -(h + 8);
            }
        }

        // ---------------------------------------------------------------- the guild window (J, or GUILD on touch)
        float guildScrollY; bool confirmLeave;
        string memberBioName, memberBioText;   // a member's bio, open over the list

        void GuildWindow()
        {
            bool touch = TouchControls.Active;
            var r = touch ? new Rect(16, 66, W - 32, H - 80) : new Rect(W / 2 - 440, H / 2 - 390, 880, 780);
            Panel(r);
            if (Button(new Rect(r.xMax - (touch ? 72 : 70), r.y + (touch ? 14 : 20), touch ? 56 : 46, touch ? 56 : 46), "✕")) { G.ui = null; confirmLeave = false; memberBioName = null; return; }
            if (G.InGuild) MyGuild(r); else GuildList(r);
        }

        void GuildList(Rect r)
        {
            Text(new Rect(r.x + 30, r.y + 22, r.width - 120, 40), "GUILDS OF AD-NOSTRA", 30, ACCENT, TextAnchor.UpperLeft, true);
            Text(new Rect(r.x + 30, r.y + 62, r.width - 120, 44), "Join one for its own chat channel, people to call on when you need a hand, and ranks to climb. You can also ask a member you meet in the city.", 15, DIM, TextAnchor.UpperLeft, false, false, true);
            var gs = Game.Guilds;
            const float ROW = 112, STEP = 124;
            var view = new Rect(r.x + 24, r.y + 116, r.width - 48, r.height - 136);
            guildScrollY = Scroll("guilds", view, guildScrollY, gs.Count * STEP - (STEP - ROW));
            GUI.BeginGroup(view);
            for (int i = 0; i < gs.Count; i++)
            {
                var g = gs[i];
                var row = new Rect(0, i * STEP - guildScrollY, view.width, ROW);
                if (row.yMax < 0 || row.y > view.height) continue;
                Tex(row, slotT, Color.white);
                float bw = 170, tw = row.width - bw - 60;
                Text(new Rect(row.x + 20, row.y + 12, tw, 28), "<b>‹" + g.name + "›</b>", 22, Game.GUILD_C);
                Text(new Rect(row.x + 20, row.y + 42, tw, 22), "\"" + g.motto + "\"", 15, TEXT);
                Text(new Rect(row.x + 20, row.y + 68, tw, 40), g.focus + "  ·  led by " + G.GuildLeader(g) + "  ·  " + G.GuildSize(g) + " members, " + G.GuildOnlineCount(g) + " online  ·  level " + g.min + "+", 14, DIM, TextAnchor.UpperLeft, false, false, true);
                bool can = G.CanJoin(g), pending = G.Applying == g.name;
                if (Tap(Button(new Rect(row.xMax - bw - 20, row.y + 28, bw, 56), pending ? "APPLYING…" : can ? "JOIN" : G.Anarchist ? "NO MASTERS" : "LEVEL " + g.min + "+", can && !pending, can && G.Applying == null))) G.ApplyToGuild(g);
            }
            GUI.EndGroup();
        }

        void MyGuild(Rect r)
        {
            bool touch = TouchControls.Active;
            var g = G.MyGuild; var s = G.save;
            int rank = Game.RankOf(s.guildRep);
            float tw = r.width - 120;
            Text(new Rect(r.x + 30, r.y + 22, tw, 40), "‹" + g.name.ToUpperInvariant() + "›", 30, Game.GUILD_C, TextAnchor.UpperLeft, true);
            Text(new Rect(r.x + 30, r.y + 62, tw, 24), "\"" + g.motto + "\"  ·  " + g.focus + "  ·  led by " + G.GuildLeader(g), 15, TEXT);
            Text(new Rect(r.x + 30, r.y + 90, tw, 22), "You: <b>" + Game.RANKS[rank] + "</b>  ·  member since " + (string.IsNullOrEmpty(s.guildSince) ? "today" : s.guildSince) + "  ·  " + G.GuildOnlineCount(g) + " of " + G.GuildSize(g) + " online", 15, DIM);
            if (rank < Game.RANKS.Length - 1)
            {
                int lo = Game.RANK_AT[rank], hi = Game.RANK_AT[rank + 1];
                float bwid = Mathf.Min(500, r.width - 380);
                Bar(new Rect(r.x + 30, r.y + 118, bwid, 14), (s.guildRep - lo) / (float)(hi - lo), Game.GUILD_C);
                Text(new Rect(r.x + 44 + bwid, r.y + 114, 320, 22), (hi - s.guildRep) + " to " + Game.RANKS[rank + 1] + "  (kills, helping guildmates)", 13, DIM);
            }
            var motd = new Rect(r.x + 24, r.y + 146, r.width - 48, 74);
            Panel(motd, true, false);
            Text(new Rect(motd.x + 16, motd.y + 10, motd.width - 32, 18), "MESSAGE OF THE DAY", 12, ACCENT, TextAnchor.UpperLeft, true);
            Text(new Rect(motd.x + 16, motd.y + 32, motd.width - 32, 40), g.motd, 16, TEXT, TextAnchor.UpperLeft, false, false, true);

            Text(new Rect(r.x + 30, r.y + 234, 400, 22), "MEMBERS", 14, ACCENT, TextAnchor.UpperLeft, true);
            Text(new Rect(r.x + 130, r.y + 235, 400, 22), (touch ? "Tap" : "Click") + " a name to read their bio", 13, DIM);
            var list = G.GuildMembers();
            float bh = touch ? 60 : 52, rowH = touch ? 52 : 46;
            var view = new Rect(r.x + 20, r.y + 260, r.width - 40, r.height - 260 - bh - 40);
            uiRects.Add(view);
            guildScrollY = Scroll("members", view, guildScrollY, list.Count * rowH);
            GUI.BeginGroup(view);
            for (int i = 0; i < list.Count; i++)
            {
                var m = list[i];
                var row = new Rect(0, i * rowH - guildScrollY, view.width, rowH - 4);
                if (row.yMax < 0 || row.y > view.height) continue;
                if (m.you) Fill(row, new Color(Game.GUILD_C.r, Game.GUILD_C.g, Game.GUILD_C.b, 0.08f));
                float cy = row.y + (row.height - 22) / 2;
                Fill(new Rect(row.x + 10, cy + 6, 10, 10), m.here ? GREEN : m.online ? ACCENT : new Color(0.4f, 0.42f, 0.45f));
                var tc = m.online ? TEXT : DIM;
                float wide = view.width;   // the columns spread on a wide screen
                Text(new Rect(row.x + 32, cy - 2, wide * 0.3f, 24), m.you ? "<b>" + m.name + "</b>" : m.name, 16, tc);
                Text(new Rect(row.x + 32 + wide * 0.3f, cy, wide * 0.17f, 22), m.rank, 14, m.rank == "Guild Master" ? new Color(0.91f, 0.77f, 0.42f) : DIM);
                Text(new Rect(row.x + 32 + wide * 0.47f, cy, wide * 0.08f, 22), "Lv " + m.level, 14, DIM);
                Text(new Rect(row.x + 32 + wide * 0.56f, cy, wide * 0.42f, 22), m.where, 14, m.here ? tc : DIM);
                if (memberBioName == null && !confirmLeave && Tap(GUI.Button(row, GUIContent.none, GUIStyle.none))) { memberBioName = m.name; memberBioText = G.MemberBio(m); }
            }
            GUI.EndGroup();

            float by = r.yMax - bh - 24, gap = 14, bw = Mathf.Min(260, (r.width - 60 - gap * 2) / 3);
            if (Button(new Rect(r.x + 30, by, bw, bh), "ASK FOR HELP", true)) { G.AskGuildForHelp(); G.SetChatTab(Game.CH_GUILD); G.ui = TouchControls.Active ? "chat" : null; }
            if (Button(new Rect(r.x + 30 + bw + gap, by, bw, bh), "GUILD CHAT"))
            {
                G.SetChatTab(Game.CH_GUILD);
                if (TouchControls.Active) G.ui = "chat"; else { G.ui = null; G.chatOpen = true; chatText = ""; }
            }
            if (Button(new Rect(r.xMax - 30 - bw, by, bw, bh), "LEAVE GUILD")) { confirmLeave = true; memberBioName = null; }
            if (memberBioName != null)
            {   // their bio, over the list
                float pw = Mathf.Min(680, r.width - 40), th = TextH(memberBioText ?? "", 18, pw - 56);
                var d = new Rect(r.center.x - pw / 2, Mathf.Max(r.y + 20, r.center.y - (th + 160) / 2), pw, Mathf.Min(r.height - 40, th + 160));
                Panel(d);
                Text(new Rect(d.x + 28, d.y + 22, pw - 56, 30), memberBioName.ToUpperInvariant(), 22, Game.GUILD_C, TextAnchor.UpperLeft, true);
                Text(new Rect(d.x + 28, d.y + 62, pw - 56, d.height - 140), memberBioText ?? "", 18, TEXT, TextAnchor.UpperLeft, false, false, true);
                if (Button(new Rect(d.xMax - 28 - 160, d.yMax - bh - 18, 160, bh), "CLOSE")) memberBioName = null;
            }
            if (confirmLeave)
            {
                var d = new Rect(r.center.x - Mathf.Min(300, r.width / 2 - 20), r.y + 200, Mathf.Min(600, r.width - 40), 200);
                Panel(d);
                Text(new Rect(d.x + 24, d.y + 24, d.width - 48, 80), "Leave ‹" + g.name + "›? You lose your rank, and the guild channel goes with it.", 19, TEXT, TextAnchor.UpperLeft, false, false, true);
                float cw = (d.width - 72) / 2;
                if (Button(new Rect(d.x + 24, d.yMax - bh - 20, cw, bh), "LEAVE", true)) { G.LeaveGuild(); confirmLeave = false; guildScrollY = 0; }
                if (Button(new Rect(d.xMax - 24 - cw, d.yMax - bh - 20, cw, bh), "STAY")) confirmLeave = false;
            }
        }
    }
}
