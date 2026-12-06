using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace AdNostra
{
    // The social side of Ad-Nostra, the way an MMO has it.
    //
    // Guilds (J): five of them, from lines.json GUILDS and GUILD_INFO. Apply from the guild window, with /guild join,
    // or by talking to a member out in the city. A guild has its own channel, a message of the day, a roster (the
    // other Ascendants in the city who wear its tag, and the members who are online elsewhere or away), and ranks
    // you climb by fighting for it (Initiate, Member, Veteran, Officer).
    //
    // Chat channels: General (what was always there), Guild (only while you're in one), Exciting Roleplay (a SFW
    // roleplay hangout with its own select members) and Beef Chat (where a select few Ascendants trash-talk each other;
    // it swears, so it stays hidden behind a warning until you accept it). Whispers (/w, /r) show in every channel.
    //
    // Asking for help: say you need a hand ("can someone help me at the crater?", "lfg tuldran") in General or Guild,
    // or whisper someone, and the other Ascendants answer: some come and join your group for a few minutes (up to two
    // at once), some give you a tip, some are busy. They ask too: answer "me" or "sure" and they join you, and thank
    // you with a few credits afterwards. Questions ("how do I craft?") get answers.
    //
    // Notifications: small cards at the side of the screen (a Resident levelling up, your guild, your group).
    public partial class Game
    {
        // ---------------------------------------------------------------- channels
        // Terra Imperia Remnants and Catharsis Remnants open only to an Ascendant whose bio makes them a former soldier of
        // the Imperia, or a former affiliate of the Catharsis (Bios.Affiliated)
        // (Bios.Affiliated); Hawthorne Loyalists only to one whose bio is still loyal to Thomas Hawthorne
        public const int CH_GENERAL = 0, CH_GUILD = 1, CH_RP = 2, CH_BEEF = 3, CH_TI = 4, CH_CR = 5, CH_HL = 6, CHANNELS = 7;
        public static readonly string[] CHAN_TABS = { "GENERAL", "GUILD", "EXCITING RP", "BEEF", "IMPERIA", "CATHARSIS", "LOYALISTS" };
        public static readonly string[] CHAN_TABS_LONG = { "GENERAL", "GUILD", "EXCITING RP", "BEEF", "TERRA IMPERIA REMNANTS", "CATHARSIS REMNANTS", "HAWTHORNE LOYALISTS" };
        public static readonly string[] CHAN_TITLES = { "General", "Guild", "Exciting Roleplay", "Beef Chat", "Terra Imperia Remnants", "Catharsis Remnants", "Hawthorne Loyalists" };
        public static readonly string[] CHAN_PREFIX = { "World", "Guild", "RP", "Beef", "TI", "CR", "HL" };
        public static readonly Color GUILD_C = new Color(0.45f, 1f, 0.58f), GUILD_SYS = new Color(0.62f, 0.86f, 0.68f),
            RP_C = new Color(1f, 0.64f, 0.95f), RP_DIM = new Color(0.82f, 0.62f, 0.8f),
            BEEF_C = new Color(1f, 0.52f, 0.4f), BEEF_DIM = new Color(0.82f, 0.56f, 0.5f),
            TI_C = new Color(0.72f, 0.8f, 0.95f), TI_DIM = new Color(0.58f, 0.64f, 0.74f),
            CR_C = new Color(1f, 0.38f, 0.48f), CR_DIM = new Color(0.78f, 0.45f, 0.5f),
            HL_C = new Color(0.86f, 0.74f, 0.4f), HL_DIM = new Color(0.66f, 0.58f, 0.38f),
            WHISPER_C = new Color(1f, 0.56f, 0.86f), GROUP_C = new Color(0.56f, 0.76f, 1f), GOLD_C = new Color(0.91f, 0.77f, 0.42f);

        public int chatTab;                    // the channel the chat shows and you type into
        public float chatTabT = -100;          // when it was picked (the closed chat shows it for a while)
        public readonly int[] unread = new int[CHANNELS];
        public readonly List<ChatLine> guildChat = new List<ChatLine>(), rpChat = new List<ChatLine>(), beefChat = new List<ChatLine>(), tiChat = new List<ChatLine>(), crChat = new List<ChatLine>(), hlChat = new List<ChatLine>();
        string chatGuildOf;                    // whose guild chat guildChat holds
        float beefSpokeT = -1000;              // when you last said something in Beef Chat (they remember)

        // Beef Chat swears; it stays hidden until you accept that (kept between visits)
        public static bool BeefOk
        {
            get => PlayerPrefs.GetInt("adnostra.beefOk", 0) == 1;
            set { PlayerPrefs.SetInt("adnostra.beefOk", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public List<ChatLine> ChanLines(int ch) => ch == CH_GUILD ? guildChat : ch == CH_RP ? rpChat : ch == CH_BEEF ? beefChat : ch == CH_TI ? tiChat : ch == CH_CR ? crChat : ch == CH_HL ? hlChat : chat;
        public bool ChanOpen(int ch) => ch == CH_GUILD ? InGuild : ch == CH_TI ? ExImperia : ch == CH_CR ? ExCatharsis : ch == CH_HL ? Loyalist : true;
        public int UnreadTotal { get { int n = 0; for (int c = 0; c < CHANNELS; c++) if (ChanOpen(c) && !(c == CH_BEEF && !BeefOk)) n += unread[c]; return n; } }

        // your past, as your bio tells it (worked out again only when the bio changes)
        string pastOf; bool exTI, exCR, loyal, crLoyal, outlaw, crFriend, anarchist;
        void CheckPast()
        {
            string b = save != null ? save.bio ?? "" : ""; if (b == pastOf) return; pastOf = b;
            exTI = Bios.Affiliated(b, Bios.TERRA_IMPERIA); exCR = Bios.Affiliated(b, Bios.CATHARSIS); loyal = Bios.Affiliated(b, Bios.LOYALIST);
            crLoyal = Bios.Affiliated(b, Bios.CATHARSIS_LOYALIST);
            outlaw = Bios.IsOutlaw(b); crFriend = Bios.IsCatharsisFriend(b); anarchist = Bios.IsAnarchist(b);
        }
        public bool ExImperia { get { CheckPast(); return exTI; } }
        public bool Loyalist { get { CheckPast(); return loyal; } }
        public bool CatharsisLoyalist { get { CheckPast(); return crLoyal; } }

        // An Ascendant whose bio is loyal to Hawthorne or to the Catharsis is an enemy of Ad-Nostra: the Legends and the
        // deputies attack on sight in town (Npc.HostileCheck), the Governor has no quests for them (Quest is null), and
        // the Catharsis' creatures (the Hollowed, the Echo Drones, the Remnant) leave them be (Remnant.cs). Anyone else,
        // with no bio, an unrelated one, or one who walked away, goes about the city in peace.
        public bool Outlaw { get { CheckPast(); return outlaw; } }
        // the Catharsis' creatures spare you (Bios.IsCatharsisFriend): one of theirs, or Hawthorne's and not against them.
        // An enemy of Ad-Nostra who is also against the Catharsis is hunted by both sides
        public bool CatharsisFriend { get { CheckPast(); return crFriend; } }
        // hates everything (Bios.IsAnarchist): an enemy of every side, with no guild and nobody to call on
        public bool Anarchist { get { CheckPast(); return anarchist; } }

        // the town: the city's streets and squares, the Lantern, the market, the harbour (the sanctuaries), not your
        // Homestead, the districts, the lairs or the open savannah
        public bool InTown(Vector3 p) { var z = world != null ? world.ZoneAt(p) : null; return z != null && z.safe && z.id != "homestead"; }
        bool outlawWarned;
        public bool ExCatharsis { get { CheckPast(); return exCR; } }

        public void SetChatTab(int ch)
        {
            if (ch < 0 || ch >= CHANNELS || !ChanOpen(ch)) ch = CH_GENERAL;
            chatTab = ch; chatTabT = time; unread[ch] = 0;
        }

        public void NextChatTab()
        {
            int ch = chatTab;
            for (int i = 0; i < CHANNELS; i++) { ch = (ch + 1) % CHANNELS; if (ChanOpen(ch)) break; }
            SetChatTab(ch);
        }

        public void ChatTo(int ch, string s, Color c)
        {
            if (s == null) return;
            if (ch == CH_GENERAL) { Chat(s, c, false); return; }
            if (!ChanOpen(ch)) return;
            var l = ChanLines(ch);
            l.Add(new ChatLine { text = s, col = c, t = time });
            if (l.Count > 60) l.RemoveAt(0);
            if (chatTab != ch && !(ch == CH_BEEF && !BeefOk)) unread[ch] = Mathf.Min(99, unread[ch] + 1);
        }

        // a whisper: shown in every channel
        void Whisper(string s)
        {
            chat.Add(new ChatLine { text = s, col = WHISPER_C, t = time, sys = true, all = true });
            if (chat.Count > 60) chat.RemoveAt(0);
        }

        // What the chat shows, oldest first: the channel picked and the whispers; while the chat is closed, the game's
        // own messages (loot, quests, levels) as well, so nothing important is missed on another channel.
        readonly List<ChatLine> shownChat = new List<ChatLine>();
        public List<ChatLine> VisibleChat(bool open)
        {
            shownChat.Clear();
            if (chatTab == CH_GENERAL) { shownChat.AddRange(chat); return shownChat; }
            var a = chatTab == CH_BEEF && !BeefOk ? null : ChanLines(chatTab);
            int i = 0, j = 0, na = a != null ? a.Count : 0;
            while (i < na || j < chat.Count)
            {   // both lists are in time order: merge them
                if (j < chat.Count && !(chat[j].all || (!open && chat[j].sys))) { j++; continue; }
                if (j >= chat.Count || (i < na && a[i].t <= chat[j].t)) shownChat.Add(a[i++]);
                else shownChat.Add(chat[j++]);
            }
            return shownChat;
        }

        // ---------------------------------------------------------------- notifications
        // a card at the side of the screen (at the top on touch); with an action, it has a button to tap
        public class Toast { public string title, body, action, tag; public System.Action act; public Color col; public float t, life; }
        public readonly List<Toast> toasts = new List<Toast>();
        public const float TOAST_LIFE = 6.5f;

        public void Notify(string title, string body, Color col, string action = null, System.Action act = null, float life = TOAST_LIFE, string tag = null)
        {
            if (tag != null) toasts.RemoveAll(x => x.tag == tag);
            toasts.Add(new Toast { title = title, body = body, col = col, t = Time.unscaledTime, action = action, act = act, life = life, tag = tag });
            if (toasts.Count > 4) toasts.RemoveAt(0);
        }

        // ---------------------------------------------------------------- typing (keyboard, or a phone's)
        public string chatPrefill;   // the text the chat opens with ("/r ")
        public bool chatTyping;      // on touch (not in a browser): the chat window's own text field is open
        public string LastWhisper => lastWhisper;

        // start writing a message, in the channel you're on: the browser's text box on a phone (its own keyboard),
        // the chat window's field on other touch screens, the chat line with a keyboard
        public void StartTyping(string prefill = "")
        {
            prefill = prefill ?? "";
            if (TouchControls.Active && WebClock.IsWeb)
            {
                string title = prefill.StartsWith("/r") && lastWhisper != null ? "Whisper to " + lastWhisper : "Say something in " + CHAN_TITLES[chatTab] + " (or a /command)";
                var s = WebClock.Prompt(title, "");
                if (!string.IsNullOrWhiteSpace(s)) SendChat(prefill + s.Trim());
                return;
            }
            chatPrefill = prefill;
            if (TouchControls.Active) { ui = "chat"; chatTyping = true; unread[chatTab] = 0; }
            else if (!dialogueOpen && !paused) chatOpen = true;
        }

        // ---------------------------------------------------------------- guilds
        public class GuildInfo { public string name, motto, focus, leader, motd; public int min; }
        static List<GuildInfo> guildList;
        public static List<GuildInfo> Guilds
        {
            get
            {
                if (guildList != null) return guildList;
                guildList = new List<GuildInfo>();
                var info = Lines.Group("GUILD_INFO");
                foreach (var n in Lines.List("GUILDS"))
                {
                    if (string.IsNullOrEmpty(n) || guildList.Exists(g => g.name == n)) continue;
                    var d = info != null ? info.O(n) : null;
                    guildList.Add(new GuildInfo
                    {
                        name = n, motto = d?.S("motto", "") ?? "", focus = d?.S("focus", "") ?? "", leader = d?.S("leader", "") ?? "",
                        motd = d?.S("motd", "") ?? "", min = d != null ? Mathf.Max(1, d.I("min", 1)) : 1,
                    });
                }
                return guildList;
            }
        }
        public static GuildInfo GuildNamed(string n) => string.IsNullOrEmpty(n) ? null : Guilds.Find(g => g.name == n);
        public bool InGuild => save != null && !string.IsNullOrEmpty(save.guild);
        public GuildInfo MyGuild => InGuild ? GuildNamed(save.guild) : null;
        public string Applying { get; private set; }

        public static readonly string[] RANKS = { "Initiate", "Member", "Veteran", "Officer" };
        public static readonly int[] RANK_AT = { 0, 25, 120, 400 };
        public static int RankOf(int rep) { int r = 0; for (int i = 0; i < RANK_AT.Length; i++) if (rep >= RANK_AT[i]) r = i; return r; }

        static int Hash(string s)
        {
            unchecked
            {
                int h = (int)2166136261u;
                foreach (char c in s) h = (h ^ c) * 16777619;
                return h & 0x7fffffff;
            }
        }

        // a guild's members: the same names every time (its leader first)
        readonly Dictionary<string, List<string>> rosters = new Dictionary<string, List<string>>();
        public List<string> GuildRoster(string guild)
        {
            if (rosters.TryGetValue(guild, out var r)) return r;
            r = new List<string>();
            var g = GuildNamed(guild);
            var pool = Lines.List("BOT_NAMES"); pool.AddRange(Lines.List("MORE_NAMES"));
            var rng = new System.Random(Hash(guild));
            if (g != null && !string.IsNullOrEmpty(g.leader)) { r.Add(g.leader); pool.Remove(g.leader); }
            int n = 14 + rng.Next(9);
            while (r.Count < n && pool.Count > 0) { int i = rng.Next(pool.Count); r.Add(pool[i]); pool.RemoveAt(i); }
            rosters[guild] = r;
            return r;
        }
        public string GuildLeader(GuildInfo g) => !string.IsNullOrEmpty(g.leader) ? g.leader : GuildRoster(g.name)[0];
        public int GuildSize(GuildInfo g) => GuildRoster(g.name).Count + (save != null && save.guild == g.name ? 1 : 0);
        public int GuildOnlineCount(GuildInfo g)
        {
            int n = 0;
            foreach (var b in npcs) if (!b.ally && b.guild == g.name) n++;
            return n + (save != null && save.guild == g.name ? guildOnline.Count + 1 : 2 + Hash(g.name + System.DateTime.Now.Hour) % 5);
        }

        // members online somewhere else in the city (rolled each time you come in)
        readonly HashSet<string> guildOnline = new HashSet<string>();
        void RollGuildOnline()
        {
            guildOnline.Clear();
            if (!InGuild) return;
            foreach (var n in GuildRoster(save.guild)) if (Random.value < 0.35f) guildOnline.Add(n);
            foreach (var b in npcs) guildOnline.Remove(b.name);   // those are here, in the world
        }

        // the guild's people walking the city wear its tag; there are always a few about
        void EnsureGuildOnline()
        {
            if (!InGuild) return;
            var roster = GuildRoster(save.guild);
            var bots = ChatBots();
            foreach (var b in bots) if (roster.Contains(b.name)) b.guild = save.guild;
            int have = bots.FindAll(b => b.guild == save.guild).Count;
            var others = bots.FindAll(b => b.guild != save.guild && !b.party);
            while (have < 3 && others.Count > 0) { int i = Random.Range(0, others.Count); others[i].guild = save.guild; others.RemoveAt(i); have++; }
        }

        public struct Member { public string name, rank, where; public int level; public bool online, here, you; public Npc npc; }

        // a guild member's bio (the guild window: tap a name)
        public string MemberBio(Member m) => m.you ? (string.IsNullOrWhiteSpace(save.bio) ? "You haven't written a bio. (The Ascendant maker's BIO tab, or the Ascendants roster.)" : save.bio)
                                          : m.npc != null ? m.npc.Bio : Bios.ForName(m.name);
        public List<Member> GuildMembers()
        {
            var l = new List<Member>();
            if (!InGuild) return l;
            var g = MyGuild;
            var seen = new HashSet<string>();
            foreach (var n in npcs)
                if (!n.ally && n.guild == save.guild && seen.Add(n.name))
                    l.Add(new Member { name = n.name, rank = MemberRank(n.name, g), level = n.level, online = true, here = true, where = n.alive ? Cap(n.Where()) : "Fallen", npc = n });
            foreach (var name in GuildRoster(save.guild))
            {
                if (!seen.Add(name)) continue;
                int h = Hash(name + save.guild);
                bool on = guildOnline.Contains(name);
                l.Add(new Member { name = name, rank = MemberRank(name, g), level = 3 + h % 27, online = on, where = on ? "Online, elsewhere" : (h % 10 < 3 ? "Last seen " + (1 + h % 11) + "h ago" : "Last seen " + (1 + h % 29) + "d ago") });
            }
            l.Sort((a, b) => a.online != b.online ? (a.online ? -1 : 1) : a.here != b.here ? (a.here ? -1 : 1) : b.level.CompareTo(a.level));
            l.Insert(0, new Member { name = save.name, rank = RANKS[RankOf(save.guildRep)], level = save.level, online = true, here = true, you = true, where = "You" });
            return l;
        }
        string MemberRank(string name, GuildInfo g) => g != null && name == GuildLeader(g) ? "Guild Master" : RANKS[1 + Hash(name + "rank") % 3];
        static string Cap(string s) => s.Length > 0 ? System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(s.ToLowerInvariant()) : s;

        List<string> GuildVoices()
        {
            var l = new List<string>();
            if (!InGuild) return l;
            foreach (var n in npcs) if (!n.ally && n.guild == save.guild && !l.Contains(n.name)) l.Add(n.name);
            foreach (var s in guildOnline) if (!l.Contains(s)) l.Add(s);
            return l;
        }

        public bool CanJoin(GuildInfo g) => save != null && g != null && save.level >= g.min && !Anarchist;

        public void ApplyToGuild(GuildInfo g, Npc sponsor = null)
        {
            if (g == null || save == null || Applying != null || save.guild == g.name) return;
            if (Anarchist) { Chat(Lines.Any("GUILD_ANARCHIST", g.name), ERR); return; }
            if (!CanJoin(g)) { Chat("‹" + g.name + "› takes Ascendants of level " + g.min + " and up.", ERR); return; }
            Applying = g.name;
            Chat("You ask to join ‹" + g.name + "›…", SYS);
            fx.After(sponsor != null ? 1.2f : Random.Range(2f, 4f), () =>
            {
                bool ok = Applying == g.name && save != null && mode == Mode.World;
                Applying = null;
                if (ok) JoinGuild(g);
            });
        }

        void JoinGuild(GuildInfo g)
        {
            if (InGuild) LeaveGuild(true);
            save.guild = g.name; save.guildRep = 0; save.guildSince = WebClock.Now.ToString("d MMM yyyy");
            save.Save();
            guildChat.Clear(); chatGuildOf = g.name; unread[CH_GUILD] = 0;
            RollGuildOnline();
            EnsureGuildOnline();
            Banner("GUILD", g.name.ToUpperInvariant(), "YOU ARE NOW A MEMBER");
            Notify("GUILD JOINED", "Welcome to ‹" + g.name + "›", GUILD_C);
            Chat("You have joined ‹" + g.name + "›. Press J for your guild; talk to them on the GUILD channel (or /g).", GUILD_C);
            ChatTo(CH_GUILD, "[Guild] " + GuildLeader(g) + " has accepted " + save.name + " into the guild.", GUILD_SYS);
            if (!string.IsNullOrEmpty(g.motd)) ChatTo(CH_GUILD, "[Guild] Message of the day: " + g.motd, GUILD_SYS);
            var voices = GuildVoices(); int n = Mathf.Min(voices.Count, Random.Range(2, 4));
            for (int i = 0; i < n; i++)
            {
                var v = voices[Random.Range(0, voices.Count)]; voices.Remove(v);
                fx.After(Random.Range(1.5f, 6f), () => GuildSay(v, Lines.Any("GUILD_WELCOME", save != null ? save.name : null)));
            }
        }

        public void LeaveGuild(bool quiet = false)
        {
            if (!InGuild) return;
            string g = save.guild;
            if (!quiet) { var v = GuildVoices(); if (v.Count > 0) GuildSay(v[Random.Range(0, v.Count)], Lines.Any("GUILD_BYE", save.name)); }
            save.guild = ""; save.guildRep = 0; save.guildSince = "";
            save.Save();
            if (chatTab == CH_GUILD) SetChatTab(CH_GENERAL);
            unread[CH_GUILD] = 0; guildChat.Clear(); guildOnline.Clear(); chatGuildOf = "";
            if (!quiet) { Chat("You have left ‹" + g + "›.", SYS); Notify("GUILD", "You have left ‹" + g + "›", SYS); }
        }

        void GuildSay(string who, string text) { if (text != null && who != null) ChatTo(CH_GUILD, "[Guild] " + who + ": " + text, GUILD_C); }

        void AddGuildRep(int n)
        {
            if (!InGuild || n <= 0) return;
            int was = RankOf(save.guildRep); save.guildRep += n; int now = RankOf(save.guildRep);
            if (now <= was) return;
            Notify("GUILD RANK", "You are now " + RANKS[now] + " of ‹" + save.guild + "›", GUILD_C);
            ChatTo(CH_GUILD, "[Guild] " + save.name + " has been promoted to " + RANKS[now] + ".", GUILD_SYS);
            var v = GuildVoices();
            if (v.Count > 0) { var w = v[Random.Range(0, v.Count)]; fx.After(Random.Range(1.5f, 4f), () => GuildSay(w, Lines.Any("GUILD_RANKUP", save != null ? save.name : null))); }
        }

        // your guild cheers when you level up
        void GuildCheer(int level)
        {
            var v = GuildVoices(); int n = Mathf.Min(v.Count, Random.Range(1, 4));
            for (int i = 0; i < n; i++)
            {
                var w = v[Random.Range(0, v.Count)]; v.Remove(w);
                fx.After(Random.Range(1f, 5f), () => GuildSay(w, Lines.Any("GUILD_GZ", save != null ? save.name : null)));
            }
        }

        // ---------------------------------------------------------------- coming into the world
        float rpT, beefT, guildT, askT, tiT, crT, hlT;
        Npc pendingAsk; float pendingAskUntil; int pendingAskCh;
        string lastWhisper;
        readonly HashSet<Npc> arrived = new HashSet<Npc>();

        void InitSocial()
        {
            if (save.guild == null) save.guild = "";
            if (InGuild && MyGuild == null) save.guild = "";   // a guild that's no longer in the game
            pendingAsk = null; Applying = null; arrived.Clear();
            if (ui == "chat" || ui == "guild") ui = null;
            chatTyping = false; chatPrefill = null; toasts.Clear();
            rpT = Random.Range(2f, 6f); beefT = Random.Range(3f, 8f); guildT = Random.Range(8f, 16f); askT = Random.Range(80f, 150f);
            if (chatGuildOf != save.guild) { guildChat.Clear(); chatGuildOf = save.guild; unread[CH_GUILD] = 0; }
            if (!ChanOpen(chatTab)) chatTab = CH_GENERAL;
            RollGuildOnline();
            EnsureGuildOnline();
            if (InGuild && !string.IsNullOrEmpty(MyGuild.motd)) ChatTo(CH_GUILD, "[Guild] Message of the day: " + MyGuild.motd, GUILD_SYS);
            // the hangouts were already going before you came in
            if (rpChat.Count == 0) for (int i = 0; i < 4; i++) RpLine();
            if (beefChat.Count == 0) for (int i = 0; i < 4; i++) BeefLine();
            unread[CH_RP] = 0; unread[CH_BEEF] = 0; unread[CH_GUILD] = 0;
            // the Remnants' channels: old comrades find you, if your bio says you were one of them
            tiT = Random.Range(5f, 12f); crT = Random.Range(6f, 14f);
            hlT = Random.Range(8f, 16f);
            tiChat.Clear(); crChat.Clear(); hlChat.Clear(); unread[CH_TI] = 0; unread[CH_CR] = 0; unread[CH_HL] = 0;
            if (ExImperia) RemnantsWelcome(CH_TI);
            if (ExCatharsis) RemnantsWelcome(CH_CR);
            outlawWarned = false;
            if (Anarchist)
            {   // no gods, no masters, no guild
                Notify("ANARCHIST", "An enemy of everyone. Nobody is coming to help.", BEEF_C, null, null, 10);
                if (InGuild) { string g = save.guild; LeaveGuild(true); Chat("You have left ‹" + g + "›. You hate everything, and that includes them.", ERR); }
            }
            else if (Outlaw)
                Notify("ENEMY OF AD-NOSTRA", CatharsisFriend ? "The Legends will attack you in town" : "Hunted by the Legends and the Catharsis alike", BEEF_C, null, null, 10);
            if (Loyalist)
            {   // the loyalists find you, and so does the Governor's office
                RemnantsWelcome(CH_HL);
                fx.After(Random.Range(6f, 12f), () => { if (Loyalist) Chat(Lines.Any("HL_WARNING"), GOV, false); });
            }
        }

        // ---------------------------------------------------------------- every frame
        void UpdateSocial(float dt)
        {
            var P = player; if (P == null) return;
            toasts.RemoveAll(t => Time.unscaledTime - t.t > t.life);
            if (Outlaw && !outlawWarned && !P.dead && InTown(P.pos))
            {   // walking into town, as what you are
                outlawWarned = true;
                Banner("ENEMY OF AD-NOSTRA", "THE CITY KNOWS YOUR NAME", "THE LEGENDS WILL ATTACK ON SIGHT");
                Chat("You are an enemy of Ad-Nostra. The Legends and the deputies will attack you on sight in town. Your Homestead is outside the walls.", ERR);
            }
            if (Outlaw && !InTown(P.pos)) outlawWarned = false;
            if ((rpT -= dt) <= 0) { rpT = Random.Range(7f, 16f); RpLine(); }
            if ((beefT -= dt) <= 0) { beefT = Random.Range(6f, 14f); BeefLine(); }
            if (ExImperia && (tiT -= dt) <= 0) { tiT = Random.Range(12f, 26f); RemnantsLine(CH_TI); }
            if (ExCatharsis && (crT -= dt) <= 0) { crT = Random.Range(12f, 26f); RemnantsLine(CH_CR); }
            if (Loyalist && (hlT -= dt) <= 0) { hlT = Random.Range(12f, 26f); RemnantsLine(CH_HL); }
            if (InGuild && (guildT -= dt) <= 0) { guildT = Random.Range(14f, 30f); var v = GuildVoices(); if (v.Count > 0) GuildSay(v[Random.Range(0, v.Count)], Lines.Any("GUILD_CHAT", save.name)); }

            // someone asks the city for help
            if ((askT -= dt) <= 0)
            {
                askT = Random.Range(110f, 220f);
                if (pendingAsk == null && Helpers().Count < HELPERS_MAX && !P.dead)
                {
                    bool guildAsk = InGuild && Random.value < 0.45f;
                    var free = FreeBots(guildAsk);
                    if (free.Count == 0 && guildAsk) { guildAsk = false; free = FreeBots(false); }
                    if (free.Count > 0)
                    {
                        var b = free[Random.Range(0, free.Count)];
                        pendingAsk = b; pendingAskUntil = time + 50; pendingAskCh = guildAsk ? CH_GUILD : CH_GENERAL;
                        SpeakIn(pendingAskCh, b.name, Lines.Any("HELP_ASKS"));
                        Notify(guildAsk ? "YOUR GUILD NEEDS YOU" : "HELP WANTED", b.name + " is asking for a hand", GROUP_C, "I'LL HELP", AnswerHelpAsk, 25, "ask");   // one tap to answer
                    }
                }
            }
            if (pendingAsk != null && (time > pendingAskUntil || !pendingAsk.alive || pendingAsk.party))
            {
                if (time > pendingAskUntil && Random.value < 0.5f) SpeakIn(pendingAskCh, pendingAsk.name, Lines.Any("HELP_TAKEN"));
                pendingAsk = null; toasts.RemoveAll(x => x.tag == "ask");
            }

            // the Ascendants helping you: arriving, and going home when their time is up and the fighting's done
            List<Npc> leaving = null;
            foreach (var n in npcs)
            {
                if (!n.helper) continue;
                if (!arrived.Contains(n) && n.alive && Flat(n.pos - P.pos) < 9) { arrived.Add(n); GroupSay(n.name, Lines.Any("HELP_ARRIVE", save.name)); }
                n.helperT -= dt;
                if (n.helperT <= 0 && (n.target == null || !n.target.alive) && P.combatT <= 0) (leaving ??= new List<Npc>()).Add(n);
            }
            if (leaving != null) foreach (var n in leaving) DismissHelper(n, true);
        }

        // what you killed: your guild standing, and the fight you shared with your helpers
        void SocialKill(Remnant e)
        {
            if (player == null) return;
            foreach (var n in npcs) if (n.helper && n.alive && Flat(n.pos - player.pos) < 45) n.helpKills++;
            AddGuildRep(e.isBoss ? 25 : e.dragon ? 40 : 1);
        }

        // ---------------------------------------------------------------- the hangouts
        static string Other(List<string> l, string not)
        {
            if (l.Count < 2) return l.Count > 0 ? l[0] : not;
            string s; do s = l[Random.Range(0, l.Count)]; while (s == not);
            return s;
        }

        void RpLine()
        {
            var m = Lines.List("RP_MEMBERS"); if (m.Count == 0) return;
            string a = m[Random.Range(0, m.Count)];
            if (Random.value < 0.08f) { ChatTo(CH_RP, Lines.Any("RP_EVENTS", a), RP_DIM); return; }
            ChatTo(CH_RP, "[RP] " + a + ": " + Lines.Any("RP_CHAT"), RP_C);
            if (Random.value < 0.35f) { string b = Other(m, a); fx.After(Random.Range(2f, 5f), () => ChatTo(CH_RP, "[RP] " + b + ": " + Lines.Any("RP_FOLLOW"), RP_C)); }
        }

        void BeefLine()
        {
            var m = Lines.List("BEEF_MEMBERS"); if (m.Count == 0) return;
            string a = m[Random.Range(0, m.Count)], b = Other(m, a);
            if (Random.value < 0.07f) { ChatTo(CH_BEEF, Lines.Any("BEEF_EVENTS", a), BEEF_DIM); return; }
            string target = b; float r = Random.value;
            if (save != null && time - beefSpokeT < 300 && r < 0.2f) target = save.name;   // you spoke up in here; they remember
            else if (r < 0.32f) { var bots = ChatBots(); if (bots.Count > 0) target = bots[Random.Range(0, bots.Count)].name; }   // it spills over onto someone in the city
            ChatTo(CH_BEEF, "[Beef] " + a + ": " + Lines.Any("BEEF_CHAT", target), BEEF_C);
            if (target == b && Random.value < 0.55f) fx.After(Random.Range(1.5f, 4f), () => ChatTo(CH_BEEF, "[Beef] " + b + ": " + Lines.Any("BEEF_CHAT", a), BEEF_C));
        }

        // the Remnants' channels (TI_ and CR_ lines): who is in them, what they say, how they greet you
        static string RemKey(int ch) => ch == CH_TI ? "TI_" : ch == CH_HL ? "HL_" : "CR_";
        static Color RemC(int ch) => ch == CH_TI ? TI_C : ch == CH_HL ? HL_C : CR_C;
        static Color RemDim(int ch) => ch == CH_TI ? TI_DIM : ch == CH_HL ? HL_DIM : CR_DIM;
        string RemTag(int ch) => "[" + CHAN_PREFIX[ch] + "] ";

        void RemnantsLine(int ch)
        {
            var m = Lines.List(RemKey(ch) + "MEMBERS"); if (m.Count == 0) return;
            string a = m[Random.Range(0, m.Count)];
            if (Random.value < 0.08f) { ChatTo(ch, Lines.Any(RemKey(ch) + "EVENTS", a), RemDim(ch)); return; }
            ChatTo(ch, RemTag(ch) + a + ": " + Lines.Any(RemKey(ch) + "CHAT"), RemC(ch));
            if (Random.value < 0.3f) { string b = Other(m, a); fx.After(Random.Range(3f, 7f), () => ChatTo(ch, RemTag(ch) + b + ": " + ACKS[Random.Range(0, ACKS.Length)], RemC(ch))); }
        }

        void RemnantsWelcome(int ch)
        {
            var m = Lines.List(RemKey(ch) + "MEMBERS"); if (m.Count == 0) return;
            for (int i = 0; i < 3; i++) RemnantsLine(ch);
            string a = m[Random.Range(0, m.Count)];
            ChatTo(ch, RemTag(ch) + a + ": " + Lines.Any(RemKey(ch) + "WELCOME", save.name), RemC(ch));
            unread[ch] = 1;
            int c = ch;
            Notify(ch == CH_TI ? "OLD COMRADES" : ch == CH_HL ? "A QUIET MESSAGE" : "THOSE WHO WALKED OUT", CHAN_TITLES[ch] + " found you", RemC(ch), "OPEN",
                   () => { if (TouchControls.Active) { ui = "chat"; SetChatTab(c); } else { SetChatTab(c); chatOpen = true; } }, 12, "remnants" + ch);
        }

        // you, saying something in the channel you're on
        static readonly string[] ACKS = { "lol", "true", "fair", "^", "real", "haha yeah", "same", "agreed" };
        void ChannelSay(int ch, string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            string me = save.name;
            switch (ch)
            {
                case CH_TI: case CH_CR: case CH_HL:
                    {
                        if (!ChanOpen(ch)) { Chat("Only those whose bio puts them there can talk in " + CHAN_TITLES[ch] + ".", ERR); return; }
                        ChatTo(ch, RemTag(ch) + me + ": " + text, RemC(ch));
                        var m = Lines.List(RemKey(ch) + "MEMBERS"); if (m.Count == 0) return;
                        string a = m[Random.Range(0, m.Count)];
                        fx.After(Random.Range(1.5f, 4f), () => ChatTo(ch, RemTag(ch) + a + ": " + Lines.Any(RemKey(ch) + "REPLIES", me), RemC(ch)));
                        if (Random.value < 0.4f) { string b = Other(m, a); fx.After(Random.Range(4.5f, 7.5f), () => ChatTo(ch, RemTag(ch) + b + ": " + ACKS[Random.Range(0, ACKS.Length)], RemC(ch))); }
                        return;
                    }
                case CH_GUILD:
                    {
                        if (!InGuild) { Chat("You're not in a guild. Press J to find one.", ERR); return; }
                        GuildSay(me, text);
                        if (SocialReply(CH_GUILD, text)) return;
                        var v = GuildVoices(); if (v.Count == 0) return;
                        if (GREETING.IsMatch(text))
                        {
                            int n = Mathf.Min(v.Count, Random.Range(1, 3));
                            for (int i = 0; i < n; i++) { var w = v[Random.Range(0, v.Count)]; v.Remove(w); fx.After(Random.Range(1f, 3.5f), () => GuildSay(w, Lines.Any("GREET_REPLIES", me))); }
                        }
                        else if (Random.value < 0.55f) { var w = v[Random.Range(0, v.Count)]; fx.After(Random.Range(1.5f, 4f), () => GuildSay(w, ACKS[Random.Range(0, ACKS.Length)])); }
                        return;
                    }
                case CH_RP:
                    {
                        ChatTo(CH_RP, "[RP] " + me + ": " + text, RP_C);
                        var m = Lines.List("RP_MEMBERS"); if (m.Count == 0) return;
                        string a = m[Random.Range(0, m.Count)];
                        fx.After(Random.Range(1.5f, 4f), () => ChatTo(CH_RP, "[RP] " + a + ": " + Lines.Any("RP_REPLIES", me), RP_C));
                        if (Random.value < 0.45f) { string b = Other(m, a); fx.After(Random.Range(4.5f, 7f), () => ChatTo(CH_RP, "[RP] " + b + ": " + Lines.Any("RP_FOLLOW"), RP_C)); }
                        return;
                    }
                case CH_BEEF:
                    {
                        if (!BeefOk) { Chat("Open the BEEF tab and accept the language warning first.", ERR); return; }
                        ChatTo(CH_BEEF, "[Beef] " + me + ": " + text, BEEF_C);
                        beefSpokeT = time;
                        var m = Lines.List("BEEF_MEMBERS"); if (m.Count == 0) return;
                        string a = m[Random.Range(0, m.Count)];
                        string reply = HELP_RX.IsMatch(text) ? "asking for help in BEEF chat is wild. try general, " + me : Lines.Any("BEEF_REPLIES", me);
                        fx.After(Random.Range(1.2f, 3.5f), () => ChatTo(CH_BEEF, "[Beef] " + a + ": " + reply, BEEF_C));
                        if (Random.value < 0.5f) { string b = Other(m, a); fx.After(Random.Range(4f, 6.5f), () => ChatTo(CH_BEEF, "[Beef] " + b + ": " + (Random.value < 0.5f ? Lines.Any("BEEF_REPLIES", me) : Lines.Any("BEEF_CHAT", a)), BEEF_C)); }
                        return;
                    }
            }
        }

        // ---------------------------------------------------------------- asking for help, and questions
        const int HELPERS_MAX = 2;
        public List<Npc> Helpers() => npcs.FindAll(n => n.helper);

        static readonly Regex HELP_RX = new Regex(@"\b(help|halp|lfg|lfm|lf\s?\d\s?m|carry|assist|backup|reinforcements)\b|\bneed (a |some )?(hand|someone|healer|tank|group|party|people)\b|\banyone (free|around|up for|wanna|want to|able)\b", RegexOptions.IgnoreCase);
        static readonly Regex YES_RX = new Regex(@"^\s*(me+|i can|i'?ll (help|come|go)|sure|ok(ay)?|yes|yeah|yep|ya|inv|omw|coming|on my way|i'?m (free|down|in|coming)|count me in|let'?s go|bet|i got (you|u)|i gotchu)\b", RegexOptions.IgnoreCase);
        static readonly Regex THANKS_RX = new Regex(@"\b(thanks|thank (you|u)|thx|ty|tysm|cheers)\b", RegexOptions.IgnoreCase);
        static readonly string[] NP = { "np!", "anytime", "np, that was fun", "o7", "any time {name}" };
        static readonly Regex QUESTION_RX = new Regex(@"\?|\b(how|where|what|why|which)\b", RegexOptions.IgnoreCase);
        static readonly (Regex rx, string key)[] TOPICS =
        {
            (new Regex(@"tuldran|taiman|dragon|lair|roost|dune", RegexOptions.IgnoreCase), "dragon"),
            (new Regex(@"remnant|crater|boss|catharsis", RegexOptions.IgnoreCase), "boss"),
            (new Regex(@"\bguild|\bclan", RegexOptions.IgnoreCase), "guild"),
            (new Regex(@"\bquest|mission|governor|objective", RegexOptions.IgnoreCase), "quest"),
            (new Regex(@"\bcraft|recipe", RegexOptions.IgnoreCase), "craft"),
            (new Regex(@"\bbuild|homestead|\bhouse\b|\bblocks?\b", RegexOptions.IgnoreCase), "build"),
            (new Regex(@"\btrams?\b|travel|teleport", RegexOptions.IgnoreCase), "tram"),
            (new Regex(@"gather|\bwood\b|\bore\b|\bmine\b|\bchop|scrap|wreck", RegexOptions.IgnoreCase), "gather"),
            (new Regex(@"armou?r|power level|\bilse\b|\bgear\b|\bpl\b", RegexOptions.IgnoreCase), "armour"),
            (new Regex(@"credits|money|\bgold\b|\bcash\b|\bbroke\b", RegexOptions.IgnoreCase), "money"),
            (new Regex(@"\blevel|\bxp\b|\bexp\b|\bgrind", RegexOptions.IgnoreCase), "level"),
            (new Regex(@"\bmap\b|\blost\b|where am i", RegexOptions.IgnoreCase), "map"),
            (new Regex(@"parry|block|riposte|backstab|dodge|\broll\b", RegexOptions.IgnoreCase), "parry"),
            (new Regex(@"flask|\bheal|potion|beacon", RegexOptions.IgnoreCase), "flask"),
        };
        static string TopicOf(string text) { foreach (var (rx, key) in TOPICS) if (rx.IsMatch(text)) return key; return null; }

        // the other Ascendants who could drop what they're doing for you (your guild's, or anyone's)
        List<Npc> FreeBots(bool guildOnly) => npcs.FindAll(n => !n.ally && n.alive && !n.party && n.deputy == null && (!guildOnly || (InGuild && n.guild == save.guild)));

        // a line from someone, in the channel it belongs in (-1: a whisper to you)
        void SpeakIn(int ch, string who, string text)
        {
            if (text == null || who == null) return;
            if (ch < 0)
            {
                Whisper("[From " + who + "] " + text); lastWhisper = who;
                if (ui != "chat") Notify("WHISPER FROM " + who.ToUpperInvariant(), text.Length > 34 ? text.Substring(0, 33) + "…" : text, WHISPER_C, "REPLY", () => StartTyping("/r "), 9, "whisper");
                return;
            }
            if (ch == CH_GUILD) GuildSay(who, text);
            else Chat("[World] " + who + ": " + text, WORLD, false);
        }
        void GroupSay(string who, string text) { if (text != null) Chat("[Group] " + who + ": " + text, GROUP_C, false); }

        // you said something: is it a call for help, an answer to someone else's, or a question? (true: answered)
        bool SocialReply(int ch, string text, Npc to = null)
        {
            if (pendingAsk != null && time < pendingAskUntil && YES_RX.IsMatch(text) && (to == null || to == pendingAsk)) { AcceptAsk(); return true; }
            if (THANKS_RX.IsMatch(text))
            {   // "thanks for the help" is not another call for it
                var hs = Helpers(); var h = to ?? (hs.Count > 0 ? hs[Random.Range(0, hs.Count)] : null);
                if (h == null) return false;
                string line = NP[Random.Range(0, NP.Length)].Replace("{name}", save.name);
                fx.After(Random.Range(1f, 2.5f), () => { if (ch < 0) SpeakIn(-1, h.name, line); else GroupSay(h.name, line); });
                return true;
            }
            if (HELP_RX.IsMatch(text)) { HelpRequest(ch, text, to); return true; }
            var topic = TopicOf(text);
            if (topic != null && QUESTION_RX.IsMatch(text))
            {
                string who = to != null ? to.name : Voice(ch);
                if (who == null) return false;
                fx.After(Random.Range(1.5f, 4f), () => SpeakIn(ch, who, Lines.Get("TIPS", topic)));
                if (to == null && ch == CH_GENERAL && Random.value < 0.3f) { var w2 = Voice(ch); if (w2 != null && w2 != who) fx.After(Random.Range(4f, 7f), () => SpeakIn(ch, w2, Lines.Get("TIPS", topic))); }
                return true;
            }
            return false;
        }

        string Voice(int ch)
        {
            if (ch == CH_GUILD) { var v = GuildVoices(); return v.Count > 0 ? v[Random.Range(0, v.Count)] : null; }
            var b = ChatBots(); return b.Count > 0 ? b[Random.Range(0, b.Count)].name : null;
        }

        void HelpRequest(int ch, string text, Npc to)
        {
            string me = save.name, topic = TopicOf(text);
            if (Anarchist)
            {   // they read your bio
                int n = Random.Range(1, 3);
                for (int i = 0; i < n; i++) { var w = to != null ? to.name : Voice(ch); if (w != null) fx.After(Random.Range(1.5f, 4f) + i * 1.5f, () => SpeakIn(ch, w, Lines.Any("HELP_ANARCHIST"))); if (to != null) break; }
                return;
            }
            if (Helpers().Count >= HELPERS_MAX)
            {
                var w = to != null ? to.name : Voice(ch);
                if (w != null) fx.After(Random.Range(1.5f, 3f), () => SpeakIn(ch, w, Lines.Any("HELP_FULL", me)));
                return;
            }
            if (to != null)
            {   // a whisper: just them
                bool yes = !to.party && to.alive && Random.value < (InGuild && to.guild == save.guild ? 0.95f : 0.7f);
                float d = Random.Range(1.5f, 3.5f);
                fx.After(d, () => SpeakIn(ch, to.name, yes ? Lines.Any("HELP_OFFERS", me) : Lines.Any("HELP_DECLINES", me)));
                if (yes) fx.After(d + Random.Range(0.8f, 2f), () => BringHelper(to, false));
                return;
            }
            var free = FreeBots(ch == CH_GUILD);
            for (int i = 0; i < free.Count; i++) { int j = Random.Range(i, free.Count); (free[i], free[j]) = (free[j], free[i]); }
            float p = ch == CH_GUILD ? 0.92f : 0.7f;
            bool someone = false; int said = 0;
            for (int i = 0; i < free.Count && i < 5 && said < 3; i++)
            {
                var b = free[i];
                if (!someone && Random.value < p)
                {
                    someone = true; said++;
                    float d = Random.Range(1.5f, 4f);
                    fx.After(d, () => SpeakIn(ch, b.name, Lines.Any("HELP_OFFERS", me)));
                    fx.After(d + Random.Range(1f, 2.5f), () => BringHelper(b, false));
                    // and sometimes a second one
                    p = Helpers().Count + 1 < HELPERS_MAX ? 0.3f : 0;
                    someone = p <= 0 || Random.value > 0.5f;
                }
                else if (topic != null && Random.value < 0.5f) { said++; fx.After(Random.Range(2f, 5f), () => SpeakIn(ch, b.name, Lines.Get("TIPS", topic))); }
                else if (Random.value < 0.35f) { said++; fx.After(Random.Range(2f, 5f), () => SpeakIn(ch, b.name, Lines.Any("HELP_DECLINES", me))); }
            }
            if (said == 0)
            {
                if (ch == CH_GUILD) { var v = Voice(CH_GUILD); if (v != null) fx.After(2.5f, () => GuildSay(v, "can't, i'm on the other side of the city. try general?")); return; }
                fx.After(5f, () => Chat("Nobody answers. Try again in a moment, or ask your guild.", SYS));
            }
        }

        // the guild window's button: ask the guild for a hand where you are
        public void AskGuildForHelp()
        {
            if (!InGuild) return;
            string where = zone != null && zone.pl > 0 ? " in " + Cap(zone.name) : "";
            ChannelSay(CH_GUILD, "anyone free to give me a hand" + where + "?");
        }

        // someone in the city asked for a hand and you said yes (the card's button, the chat window's, or "me" in chat)
        public bool HelpAsked => pendingAsk != null && time < pendingAskUntil;
        public string HelpAskedBy => pendingAsk != null ? pendingAsk.name : null;
        public void AnswerHelpAsk()
        {
            if (!HelpAsked || save == null) return;
            if (pendingAskCh == CH_GUILD) GuildSay(save.name, "me!"); else Say(save.name, "me!");
            AcceptAsk();
        }

        // the chat window's quick "ask for help" button: where you are, in the channel you're on
        public void QuickAskForHelp()
        {
            string where = zone != null && zone.pl > 0 ? " in " + Cap(zone.name) : "";
            SendChat("can someone help me" + where + "?");
        }

        void AcceptAsk()
        {
            var b = pendingAsk; int ch = pendingAskCh; pendingAsk = null;
            toasts.RemoveAll(x => x.tag == "ask");
            if (b == null || !b.alive || b.party) return;
            string me = save.name;
            fx.After(Random.Range(1f, 2.5f), () => { SpeakIn(ch, b.name, Lines.Any("HELP_ACCEPTED", me)); BringHelper(b, true); });
        }

        void BringHelper(Npc b, bool theyAsked)
        {
            if (b == null || player == null || mode != Mode.World || !npcs.Contains(b) || b.party || !b.alive || b.deputy != null || Helpers().Count >= HELPERS_MAX) return;
            if (pendingAsk == b) pendingAsk = null;
            b.JoinAsHelper(Random.Range(200f, 320f), theyAsked);
            Notify("GROUP", b.name + " is coming to help you", GROUP_C);
            if (Flat(b.pos - player.pos) <= 70) return;
            // across the city: they take the tram and come running round the corner
            fx.After(Random.Range(4f, 8f), () =>
            {
                var P = player;
                if (!b.helper || P == null || !b.alive || Flat(b.pos - P.pos) < 70) return;
                float s = Mathf.Sin(P.yaw), c = Mathf.Cos(P.yaw), side = Random.Range(-6f, 6f);
                b.pos = new Vector3(P.pos.x - s * 16 + c * side, 0, P.pos.z - c * 16 - s * side);
                Blockers.Resolve(ref b.pos, 0.4f);
                b.path.Clear();
            });
        }

        public void DismissHelper(Npc n, bool timeUp)
        {
            if (n == null || !n.helper) return;
            bool gift = n.asked && n.helpKills >= 2;
            int kills = n.helpKills; bool guildmate = InGuild && n.guild == save.guild;
            n.LeaveParty(true);
            arrived.Remove(n);
            Chat(n.name + " has left your group.", SYS);
            GroupSay(n.name, timeUp ? Lines.Any("HELP_LEAVE", save.name) : "ok! gl " + save.name);
            if (gift)
            {
                int cr = Mathf.Min(120, 20 + 8 * kills);
                save.credits += cr;
                Whisper("[From " + n.name + "] " + Lines.Any("HELP_THANKS", save.name)); lastWhisper = n.name;
                Chat(n.name + " sent you " + cr + " credits.", GOLD_C);
                Notify("A THANK-YOU", n.name + " sent you " + cr + " credits", GOLD_C);
            }
            if (guildmate && kills > 0) AddGuildRep(n.asked ? 8 : 3);
        }

        // ---------------------------------------------------------------- talking to another Ascendant (E)
        public void TalkBot(Npc b, string text = null)
        {
            b.talkT = 12;
            var c = Data.Class(b.cls);
            string sub = "LV " + b.level + " " + Races.Get(b.race).name.ToUpperInvariant() + " " + c.name.ToUpperInvariant() + (b.Home != null ? " OF " + b.Home : "") + " · ◆" + b.pl
                + (b.guild.Length > 0 ? " · ‹" + b.guild.ToUpperInvariant() + "›" : "") + " · " + b.Where();
            Dialog(b.name.ToUpperInvariant() + " · ASCENDANT", sub, text ?? Lines.Any("BOT_TALK", save.name));
            dialogueButtons.Add(("WAVE", () =>
            {
                dialogueOpen = false; Say(save.name, "o/"); b.talkT = 3; b.Wave();
                fx.After(0.8f, () => Say(b.name, Lines.Any("GREET_REPLIES", save != null ? save.name : null)));
            }));
            if (b.helper) dialogueButtons.Add(("THANKS, I'M GOOD", () => { dialogueOpen = false; DismissHelper(b, false); }));
            else dialogueButtons.Add(("NEED A HAND?", () => AskToHelp(b)));
            dialogueButtons.Add(("WHO ARE YOU?", () => TalkBot(b, b.Bio)));   // their (wildly exaggerated) bio
            if (b.guild.Length > 0 && b.guild != save.guild && GuildNamed(b.guild) != null) dialogueButtons.Add(("ABOUT ‹" + b.guild.ToUpperInvariant() + "›", () => TalkBotGuild(b)));
            else if (b.guild.Length == 0 && InGuild && !Anarchist) dialogueButtons.Add(("INVITE TO YOUR GUILD", () => InviteBot(b)));
            dialogueButtons.Add(("FAREWELL", () => { b.talkT = 1.5f; dialogueOpen = false; }));
        }

        void AskToHelp(Npc b)
        {
            if (Anarchist) { TalkBot(b, Lines.Any("HELP_ANARCHIST")); return; }
            if (Helpers().Count >= HELPERS_MAX) { TalkBot(b, Lines.Any("HELP_FULL", save.name)); return; }
            float p = InGuild && b.guild == save.guild ? 0.95f : b.level >= save.level - 3 ? 0.7f : 0.5f;
            if (Random.value < p) { TalkBot(b, Lines.Any("HELP_OFFERS", save.name)); BringHelper(b, false); }
            else TalkBot(b, Lines.Any("HELP_DECLINES", save.name));
        }

        void TalkBotGuild(Npc b)
        {
            var g = GuildNamed(b.guild); if (g == null) { TalkBot(b); return; }
            string about = Lines.Any("GUILD_RECRUIT") + "\n\n‹" + g.name + "›  ·  \"" + g.motto + "\"\n" + g.focus + "  ·  led by " + GuildLeader(g) + "  ·  " + GuildSize(g) + " members"
                + (CanJoin(g) ? "" : "\n\n(They take Ascendants of level " + g.min + " and up.)") + (InGuild ? "\n\n(Joining means leaving ‹" + save.guild + "›.)" : "");
            TalkBot(b, about);
            dialogueButtons.Clear();
            if (CanJoin(g)) dialogueButtons.Add(("JOIN ‹" + g.name.ToUpperInvariant() + "›", () => { dialogueOpen = false; ApplyToGuild(g, b); }));
            dialogueButtons.Add(("BACK", () => TalkBot(b)));
            dialogueButtons.Add(("FAREWELL", () => { b.talkT = 1.5f; dialogueOpen = false; }));
        }

        void InviteBot(Npc b)
        {
            if (!InGuild) { TalkBot(b); return; }
            if (Random.value < (b.level < 10 ? 0.6f : 0.4f))
            {
                b.guild = save.guild; guildOnline.Remove(b.name);
                TalkBot(b, Lines.Any("GUILD_INVITE_YES", save.name));
                ChatTo(CH_GUILD, "[Guild] " + b.name + " has joined the guild (invited by " + save.name + ").", GUILD_SYS);
                AddGuildRep(10);
                var v = GuildVoices(); v.Remove(b.name);
                if (v.Count > 0) { var w = v[Random.Range(0, v.Count)]; fx.After(Random.Range(1.5f, 4f), () => GuildSay(w, Lines.Any("GUILD_WELCOME", b.name))); }
            }
            else TalkBot(b, Lines.Any("GUILD_INVITE_NO", save.name));
        }

        // ---------------------------------------------------------------- the commands
        bool SocialCommand(string cmd, string raw)
        {
            switch (cmd)
            {
                case "g": case "gu": case "gc":
                    if (!InGuild) { Chat("You're not in a guild. Press J to find one.", ERR); return true; }
                    if (raw.Length > 0) ChannelSay(CH_GUILD, raw); else SetChatTab(CH_GUILD);
                    return true;
                case "rp": case "erp":
                    if (raw.Length > 0) ChannelSay(CH_RP, raw); else SetChatTab(CH_RP);
                    return true;
                case "beef":
                    if (raw.ToLowerInvariant() == "off") { BeefOk = false; unread[CH_BEEF] = 0; if (chatTab == CH_BEEF) SetChatTab(CH_GENERAL); Chat("Beef Chat is hidden again. /beef to bring it back.", SYS); return true; }
                    if (raw.Length > 0 && BeefOk) ChannelSay(CH_BEEF, raw); else SetChatTab(CH_BEEF);
                    return true;
                case "ti": case "imperia":
                case "cr": case "catharsis":
                case "hl": case "loyalists":
                    {
                        int c = cmd == "ti" || cmd == "imperia" ? CH_TI : cmd == "hl" || cmd == "loyalists" ? CH_HL : CH_CR;
                        if (!ChanOpen(c)) { Chat(CHAN_TITLES[c] + " is only for those whose bio puts them there.", ERR); return true; }
                        if (raw.Length > 0) ChannelSay(c, raw); else SetChatTab(c);
                        return true;
                    }
                case "1": case "s": case "say": case "general":
                    {
                        if (raw.Length == 0) { SetChatTab(CH_GENERAL); return true; }
                        int keep = chatTab; chatTab = CH_GENERAL; SendChat(raw); chatTab = keep;
                        return true;
                    }
                case "w": case "whisper": case "tell": case "t": case "msg":
                    {
                        var p = raw.Split(new[] { ' ' }, 2);
                        if (p[0].Length == 0 || p.Length < 2 || p[1].Trim().Length == 0) { Chat("Whisper: /w name message", ERR); return true; }
                        SendWhisper(p[0], p[1].Trim());
                        return true;
                    }
                case "r": case "reply":
                    if (lastWhisper == null) { Chat("Nobody has whispered you yet.", ERR); return true; }
                    if (raw.Length > 0) SendWhisper(lastWhisper, raw);
                    return true;
                case "guild":
                    GuildCommand(raw);
                    return true;
            }
            return false;
        }

        void GuildCommand(string raw)
        {
            var p = raw.Split(new[] { ' ' }, 2);
            string sub = p[0].ToLowerInvariant(), rest = p.Length > 1 ? p[1].Trim() : "";
            switch (sub)
            {
                case "": ui = "guild"; break;
                case "list":
                    foreach (var g in Guilds) Chat("‹" + g.name + "›  " + g.focus + " · level " + g.min + "+ · led by " + GuildLeader(g) + " · " + GuildOnlineCount(g) + " online", SYS);
                    break;
                case "join":
                    {
                        var g = Guilds.Find(x => rest.Length > 0 && x.name.ToLowerInvariant().Contains(rest.ToLowerInvariant()));
                        if (g == null) { Chat("No guild by that name. /guild list", ERR); break; }
                        ApplyToGuild(g);
                        break;
                    }
                case "leave": if (InGuild) LeaveGuild(); else Chat("You're not in a guild.", ERR); break;
                case "info": case "who": case "online":
                    {
                        if (!InGuild) { Chat("You're not in a guild. /guild list, or press J.", SYS); break; }
                        var g = MyGuild;
                        Chat("‹" + g.name + "› · " + RANKS[RankOf(save.guildRep)] + " · " + GuildOnlineCount(g) + " of " + GuildSize(g) + " online · " + g.motd, GUILD_C);
                        break;
                    }
                default: Chat("Try /guild, /guild list, /guild join name, /guild leave, /guild info.", ERR); break;
            }
        }

        // the names you can whisper: the Ascendants in the city, the hangouts' regulars, your guild
        string FindName(string q, out Npc npc)
        {
            npc = null; q = q.ToLowerInvariant();
            foreach (var n in npcs) if (!n.ally && n.name.ToLowerInvariant() == q) { npc = n; return n.name; }
            var names = new List<string>(Lines.List("RP_MEMBERS")); names.AddRange(Lines.List("BEEF_MEMBERS")); names.AddRange(GuildVoices());
            if (ExImperia) names.AddRange(Lines.List("TI_MEMBERS"));
            if (ExCatharsis) names.AddRange(Lines.List("CR_MEMBERS"));
            if (Loyalist) names.AddRange(Lines.List("HL_MEMBERS"));
            foreach (var s in names) if (s.ToLowerInvariant() == q) return s;
            foreach (var n in npcs) if (!n.ally && n.name.ToLowerInvariant().StartsWith(q)) { npc = n; return n.name; }
            foreach (var s in names) if (s.ToLowerInvariant().StartsWith(q)) return s;
            return null;
        }

        void SendWhisper(string to, string text)
        {
            var who = FindName(to, out var npc);
            if (who == null) { Chat("No Ascendant called " + to + " is online.", ERR); return; }
            Whisper("[To " + who + "] " + text);
            lastWhisper = who;
            string me = save.name;
            if (npc != null && SocialReply(-1, text, npc)) return;
            string reply = Lines.List("BEEF_MEMBERS").Contains(who) ? Lines.Any("BEEF_REPLIES", me)
                         : Lines.List("RP_MEMBERS").Contains(who) ? Lines.Any("RP_REPLIES", me)
                         : Lines.List("TI_MEMBERS").Contains(who) ? Lines.Any("TI_REPLIES", me)
                         : Lines.List("CR_MEMBERS").Contains(who) ? Lines.Any("CR_REPLIES", me)
                         : Lines.List("HL_MEMBERS").Contains(who) ? Lines.Any("HL_REPLIES", me)
                         : Lines.Any("WHISPER_REPLIES", me);
            if (npc == null && HELP_RX.IsMatch(text)) reply = "can't, not near you, sorry. ask in general?";
            fx.After(Random.Range(2f, 5f), () => SpeakIn(-1, who, reply));
        }
    }
}
