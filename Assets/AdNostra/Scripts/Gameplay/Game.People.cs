using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace AdNostra
{
    // The people of Ad-Nostra: the legends and the simulated Ascendants (Npc.cs), your companions, Zuri Adeyemi and
    // the Salt Lantern, and the chat. Port of main.js ALLIES, CHAT and the cantina.
    public partial class Game
    {
        public readonly List<Npc> npcs = new List<Npc>();
        public bool chatOpen;
        public int onlineCount;
        SoldierRig zuri; readonly RigInput zuriIn = new RigInput(); float zuriYaw;
        float chatT = 8;
        const int PARTY_MAX = 3;

        public List<Npc> Party() => npcs.FindAll(n => n.party);
        public List<Npc> Companions() => npcs.FindAll(n => n.party && !n.helper);   // the three you asked; helpers come on top

        void SpawnPeople()
        {
            ClearPeople();
            foreach (var d in Lines.Characters())
            {
                var n = Npc.Legend(this, d);
                if (n != null) npcs.Add(n);
            }
            var names = Lines.List("BOT_NAMES");
            for (int i = 0; i < names.Count; i++) { int j = Random.Range(i, names.Count); (names[i], names[j]) = (names[j], names[i]); }
            int bots = Quality.bots;   // other Ascendants walking about
            for (int i = 0; i < Mathf.Min(bots, names.Count); i++) npcs.Add(Npc.Bot(this, names[i]));
            onlineCount = Random.Range(900, 1600);
            SpawnResidents();
            deputyNpc = null;
            SeatGovernor(false);   // today's deputy (if any) takes the dais before your party is restored
        }

        void ClearPeople()
        {
            if (deputyNpc != null) { deputyNpc = null; if (world != null && world.governor) world.governor.SetActive(true); }
            foreach (var n in npcs) n.Destroy();
            npcs.Clear();
        }

        // on entering the world, your saved companions are beside you again
        void RestoreParty()
        {
            if (save.party == null) save.party = new List<string>();
            foreach (var n in npcs)
                if (save.party.Contains(n.id) && !n.noParty && !(Outlaw && n.legend) && Companions().Count < PARTY_MAX && !(n.mascar && Party().Exists(m => m.mascar)))
                {
                    n.party = true; n.state = "escort"; n.PlaceBeside(player);
                }
            SaveParty();
        }

        void SaveParty()
        {
            // a companion who is Deputy Governor today keeps their place: they rejoin you when they step down
            bool keepDeputy = deputyNpc != null && save.party != null && save.party.Contains(deputyNpc.id);
            save.party = new List<string>();
            foreach (var n in Companions()) save.party.Add(n.id);   // helpers are only with you for the session
            if (keepDeputy) save.party.Add(deputyNpc.id);
        }

        void SpawnZuri()
        {
            zuri = Models.Rig("soldier", "none", Color.white, null, new Color(0.62f, 0.45f, 0.32f));
            zuri.group.name = "Zuri Adeyemi";
            zuri.group.transform.position = world.ZuriPos;
            zuriYaw = world.ZuriYaw;
            zuri.group.transform.rotation = Quaternion.Euler(0, zuriYaw * Mathf.Rad2Deg, 0);
        }

        void UpdatePeople(float dt)
        {
            foreach (var n in npcs) n.Update(dt);
            var P = player;
            world.viewerInside = World.InLantern(P.pos);
            sound.Cantina(world.viewerInside || World.InLantern(cam.transform.position));
            if (save.aleT > 0) save.aleT = Mathf.Max(0, save.aleT - dt);
            // Zuri behind the bar, turning to whoever comes up to it
            if (zuri != null)
            {
                float want = Flat(P.pos - world.ZuriPos) < 6 ? Mathf.Atan2(P.pos.x - world.ZuriPos.x, P.pos.z - world.ZuriPos.z) : world.ZuriYaw;
                zuriYaw = Mathf.LerpAngle(zuriYaw * Mathf.Rad2Deg, want * Mathf.Rad2Deg, 1 - Mathf.Exp(-dt * 3)) * Mathf.Deg2Rad;
                zuri.group.transform.rotation = Quaternion.Euler(0, zuriYaw * Mathf.Rad2Deg, 0);
                zuriIn.pos = world.ZuriPos; zuriIn.gy = zuriIn.pos.y; zuriIn.yaw = zuriYaw;   // standing behind the bar, not in mid-air
                if (Vector3.Distance(cam.transform.position, world.ZuriPos) < 60) zuri.Animate(zuriIn, dt, time);
            }
            if ((chatT -= dt) <= 0) { chatT = Random.Range(6f, 14f); BotChatter(); }
            UpdateSocial(dt);   // guilds, the chat channels, helpers (Game.Social.cs)
        }

        // ---------------------------------------------------------------- E: who's in front of you
        bool InteractPeople()
        {
            var P = player;
            if (Flat(P.pos - world.ZuriPos) < 3.4f) { prompt = "Talk to Zuri Adeyemi, keeper of the Salt Lantern"; promptAction = () => TalkZuri(); return true; }
            if (Flat(P.pos - world.PlaquePos) < 1.6f) { prompt = "Read the memorial plaque"; promptAction = ReadPlaque; return true; }
            Npc best = null; float bd = 3.5f;
            foreach (var n in npcs) { if (!n.alive) continue; float d = Flat(n.pos - P.pos); if (d < bd) { bd = d; best = n; } }
            if (best == null) return false;
            var b = best;
            if (b.legend && Outlaw) { prompt = b.name + " won't speak to an enemy of Ad-Nostra"; promptAction = null; return true; }
            if (b.ally) { prompt = "Talk to " + b.name; promptAction = () => TalkNpc(b); }
            else { prompt = "Talk to " + b.name + (b.guild.Length > 0 ? " ‹" + b.guild + "›" : ""); promptAction = () => TalkBot(b); }   // Game.Social.cs
            return true;
        }

        void Dialog(string title, string sub, string text)
        {
            dialogueOpen = true; dialogueButtons.Clear();
            dialogueTitle = title; dialogueSub = sub; dialogueText = text;
        }

        public void TalkNpc(Npc n, string text = null)
        {
            n.talkT = 12;
            var align = Lines.Get("ALIGNMENTS", n.id);
            Dialog(n.name.ToUpperInvariant() + " · " + n.who + (align != null ? " · " + align : ""), "LV " + n.level + " · ◆" + n.pl + " · " + n.Where(), text ?? n.Line("greet"));
            foreach (var (label, key) in n.topics) { var k = key; dialogueButtons.Add((label, () => TalkNpc(n, n.Line(k)))); }
            if (n.id == "tama" && Loyalist)   // his daughter knows what you've been telling people (Game.Social.cs)
                dialogueButtons.Add(("ABOUT YOUR FATHER", () => TalkNpc(n, Lines.Any("TAMA_LOYALIST"))));
            if (n.resSave != null)   // one of your own, retired: the bio you wrote for them
                dialogueButtons.Add(("THEIR STORY", () => TalkNpc(n, string.IsNullOrWhiteSpace(n.Bio) ? n.name + " hasn't written a bio yet. You can write one from the Ascendants roster on the title screen." : n.Bio)));
            if (!n.noParty)
            {
                if (n.party) dialogueButtons.Add(("PART WAYS", () => { n.LeaveParty(); SaveParty(); save.Save(); TalkNpc(n, n.Line("part")); }));
                else dialogueButtons.Add(("FIGHT AT MY SIDE", () =>
                {
                    if (Companions().Count >= PARTY_MAX) { TalkNpc(n, n.Line("full")); return; }
                    if (n.mascar && Party().Exists(m => m.mascar)) { TalkNpc(n, n.Line("family")); return; }   // the city needs the other one
                    if (!n.alive) { TalkNpc(n, n.Line("fallen")); return; }
                    n.JoinParty(); SaveParty(); save.Save(); TalkNpc(n, n.Line("join"));
                }));
            }
            dialogueButtons.Add(("FAREWELL", () => { n.talkT = 1.5f; dialogueOpen = false; }));
        }

        static string FmtTime(float s) => Mathf.FloorToInt(s / 60) + ":" + Mathf.FloorToInt(s % 60).ToString("00");

        void TalkZuri(string text = null)
        {
            Dialog("ZURI ADEYEMI · KEEPER OF THE SALT LANTERN", save.aleT > 0 ? "LANTERN ALE · " + FmtTime(save.aleT) + " LEFT" : "", text ?? Lines.Get("ZURI_LINES", "greet"));
            dialogueButtons.Add(("LANTERN ALE · 25 CR", BuyAle));
            dialogueButtons.Add(("THE PLAQUE", () => TalkZuri(Lines.Get("ZURI_LINES", "fight"))));
            dialogueButtons.Add(("THE GOVERNOR", () => TalkZuri(Lines.Get("ZURI_LINES", "gov"))));
            dialogueButtons.Add(("LEAVE", () => dialogueOpen = false));
        }

        void BuyAle()
        {
            if (save.credits < 25) { TalkZuri(Lines.Get("ZURI_LINES", "aleNo")); return; }
            bool again = save.aleT > 0;
            save.credits -= 25; save.aleT = 600;
            Chat("You drink a Lantern Ale. (+20% experience for 10 minutes)", new Color(1, 0.8f, 0.45f));
            fx.Ring(player.pos, Mats.Hex(0xffb347), 2.5f, 0.8f); fx.Burst(player.pos + Vector3.up * 1.4f, Mats.Hex(0xffb347), 16, 1.5f);
            save.Save();
            TalkZuri(Lines.Get("ZURI_LINES", again ? "aleAgain" : "aleOk"));
        }

        void ReadPlaque()
        {
            var pl = Lines.Group("PLAQUE");
            Dialog(pl.S("title") + " · " + pl.S("name"), "", pl.S("text"));
            dialogueButtons.Add(("ASK ZURI ABOUT IT", () => TalkZuri(Lines.Get("ZURI_LINES", "fight"))));
            dialogueButtons.Add(("CLOSE", () => dialogueOpen = false));
        }

        // ---------------------------------------------------------------- chat
        static readonly Color SAY = new Color(0.95f, 0.95f, 0.92f), WORLD = new Color(1f, 0.78f, 0.55f), ZONE = new Color(0.7f, 0.85f, 1f), GOV = new Color(0.44f, 0.89f, 1f), SYS = new Color(0.8f, 0.8f, 0.8f), ERR = new Color(1f, 0.55f, 0.5f);

        public void Say(string who, string text) { if (text != null) Chat("[Say] " + who + ": " + text, SAY, false); }

        List<Npc> ChatBots() => npcs.FindAll(n => !n.ally);

        void BotChatter()
        {
            var bots = ChatBots(); if (bots.Count == 0) return;
            float r = Random.value;
            if (zone != null && zone.id == "lantern" && r < 0.45f)
            {
                var regs = bots.FindAll(b => World.InLantern(b.pos));
                var b = regs.Count > 0 ? regs[Random.Range(0, regs.Count)] : bots[Random.Range(0, bots.Count)];
                Say(b.name, Lines.Any("CANTINA_CHAT"));
                return;
            }
            if (r < 0.55f) { var b = bots[Random.Range(0, bots.Count)]; Chat("[World] " + b.name + ": " + Lines.Any("WORLD_CHAT"), WORLD, false); }
            else if (r < 0.75f)
            {
                var near = bots.FindAll(b => b.alive && world.ZoneAt(b.pos) == zone && zone != null);
                if (near.Count > 0) { var b = near[Random.Range(0, near.Count)]; Chat("[Zone] " + b.name + ": " + Lines.Any("ZONE_CHAT"), ZONE, false); }
            }
            else if (r < 0.82f) Chat("[Governor's Office] " + Lines.Any("GOV_ANNOUNCE"), GOV, false);
        }

        static readonly Regex GREETING = new Regex(@"\b(hi|hello|hey|yo|hiya|sup|jambo|sawubona|o/|o7|greetings|evening|morning)\b", RegexOptions.IgnoreCase);
        static readonly Regex LORE = new Regex(@"(mascar|zark|carax|catharsis|wanderer|hawthorne|governor)", RegexOptions.IgnoreCase);

        public void SendChat(string text)
        {
            text = (text ?? "").Trim(); if (text.Length == 0) return;
            var P = player;
            if (text[0] == '/')
            {
                var parts = text.Substring(1).Split(' ');
                string cmd = parts[0].ToLowerInvariant(), raw = string.Join(" ", parts, 1, parts.Length - 1).Trim(), arg = raw.ToLowerInvariant();
                if (SocialCommand(cmd, raw)) return;   // /g /rp /beef /w /r /guild (Game.Social.cs)
                switch (cmd)
                {
                    case "help": Chat("Commands: /who /party /dismiss [name|all] /played /loc /season [wet|dry|auto|0-100] /dance /wave /salute /help", SYS); Chat("Social: /w name message (whisper) /r (reply) /g (guild) /rp (Exciting Roleplay) /beef /ti /cr /hl (the Remnants' and Loyalists' channels, if your bio puts you there) /guild [list|join name|leave|info]. Tab switches channel.", SYS); break;
                    case "season":
                        {   // the savannah follows the real calendar; this fixes it (kept between visits) or hands it back
                            if (arg == "wet" || arg == "green" || arg == "rains" || arg == "rainy") Season.Set(1);
                            else if (arg == "dry" || arg == "gold" || arg == "golden") Season.Set(0);
                            else if (arg == "auto" || arg == "calendar" || arg == "real") Season.Set(-1);
                            else if (arg.Length > 0 && float.TryParse(arg.TrimEnd('%'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float pc)) Season.Set(Mathf.Clamp01(pc / 100));
                            else if (arg.Length > 0) { Chat("Try /season wet, /season dry, /season auto, or /season 0-100.", ERR); break; }
                            world?.day?.Update(true);
                            Chat("Season: " + Season.Describe(Season.Green, Season.Override < 0) + ".", SYS); break;
                        }
                    case "party":
                        {
                            var l = Party();
                            l.Sort((a, b) => a.helper.CompareTo(b.helper));
                            if (l.Count == 0) { Chat("Nobody is fighting at your side. Talk to one of the Mascars, Nico, James, Josiah or Tama and ask them to.", SYS); break; }
                            var bits = new List<string>();
                            foreach (var b in l) bits.Add(b.name + (b.helper ? " [helping]" : "") + " (lv " + b.level + ", " + (b.alive ? Mathf.RoundToInt(b.hp / b.maxHp * 100) + "% health, " + Mathf.RoundToInt(Flat(b.pos - P.pos)) + "m away" : "fallen, returning to Concordia Plaza") + ")");
                            Chat("At your side: " + string.Join(", ", bits) + ".", SYS); break;
                        }
                    case "dismiss":
                        {
                            var l = Party();
                            var who = arg.Length == 0 || arg == "all" ? l : l.FindAll(b => b.name.ToLowerInvariant().Contains(arg));
                            if (who.Count == 0) { Chat(l.Count > 0 ? "Nobody by that name is at your side." : "Nobody is fighting at your side.", ERR); break; }
                            foreach (var b in who) { if (b.helper) DismissHelper(b, false); else b.LeaveParty(); }
                            SaveParty(); save.Save(); break;
                        }
                    case "who":
                        {
                            var bits = new List<string>(); var bots = ChatBots();
                            for (int i = 0; i < Mathf.Min(6, bots.Count); i++) { var b = bots[i]; var z = world.ZoneAt(b.pos); bits.Add(b.name + " (" + b.level + " " + Data.Class(b.cls).name.ToLowerInvariant() + ", " + (z != null ? z.name.ToLowerInvariant() : "the savannah") + ")"); }
                            Chat("Online: " + string.Join(", ", bits) + " …and " + (onlineCount - 6).ToString("N0") + " others.", SYS); break;
                        }
                    case "played": { int s = (int)save.played; Chat("Time played: " + s / 3600 + "h " + s / 60 % 60 + "m " + s % 60 + "s", SYS); break; }
                    case "loc": Chat((zone != null ? zone.name : "THE SAVANNAH") + ": " + P.pos.x.ToString("0") + ", " + P.pos.z.ToString("0"), SYS); break;
                    case "dance": P.danceT = 5; Chat(save.name + " bursts into dance.", SYS); break;
                    case "wave":
                        P.Emote("wave"); Chat(save.name + " waves.", SYS);
                        fx.After(0.9f, () => { var b = ChatBots().Find(x => x.alive && Flat(x.pos - P.pos) < 20); if (b != null) { b.Wave(); Say(b.name, "o/"); } });
                        break;
                    case "salute":
                        P.Emote("salute");
                        Chat(Flat(P.pos - world.daisPos) < 15 ? save.name + " salutes Governor Mascar." : save.name + " salutes.", SYS);
                        foreach (var b in npcs) if (b.alive && Flat(b.pos - P.pos) < 12 && Random.value < 0.6f) { var bb = b; fx.After(Random.Range(0.4f, 1.2f), () => bb.Salute()); }
                        break;
                    default: Chat("Unknown command. Type /help.", ERR); break;
                }
                return;
            }
            if (chatTab != CH_GENERAL) { ChannelSay(chatTab, text); return; }   // the Guild, Exciting Roleplay and Beef Chat channels
            Say(save.name, text);
            if (SocialReply(CH_GENERAL, text)) return;   // asking for help, answering someone who asked, questions
            // the other Ascendants answer
            var bots2 = ChatBots();
            if (bots2.Count == 0) return;
            if (GREETING.IsMatch(text))
            {
                int n = Random.Range(1, 3);
                for (int i = 0; i < n; i++) { var b = bots2[Random.Range(0, bots2.Count)]; fx.After(Random.Range(1f, 3.5f), () => Chat("[World] " + b.name + ": " + Lines.Any("GREET_REPLIES", save.name), WORLD, false)); }
            }
            else if (LORE.IsMatch(text) || text.Contains("?"))
            {
                var b = bots2[Random.Range(0, bots2.Count)];
                fx.After(Random.Range(1.5f, 4f), () => Chat("[World] " + b.name + ": " + Lines.Any("LORE_REPLIES"), WORLD, false));
            }
        }
    }
}
