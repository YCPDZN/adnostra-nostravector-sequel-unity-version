using System;
using System.Collections.Generic;
using UnityEngine;

namespace AdNostra
{
    // Lore, classes and quests, from Resources/AdNostra/data.json (converted from src/data.js).
    [Serializable] public class AbilityDef { public string id, name, icon, desc; public float cost, cd, dmg, radius, heal, jump, dot, dur, range; public bool target; }
    [Serializable] public class ClassDef { public string id, name, role, icon, color, weapon, desc; public float hp, en, range, gcd, crit; public AbilityDef[] abil; }
    [Serializable] public class QuestDef { public string title, type, zone, obj, offer, active, done; public int count, xp, cr; public bool repeat; }
    [Serializable] public class CodexEntry { public string title, tag, body; }
    [Serializable]
    public class GameDataFile
    {
        public ClassDef[] classes;
        public QuestDef[] quests;
        public string[] mascarIdle, visors, tips, botNames, worldChat;
        public CodexEntry[] codex;
    }

    public static class Data
    {
        static GameDataFile _d;
        public static GameDataFile D
        {
            get
            {
                if (_d != null) return _d;
                var ta = Resources.Load<TextAsset>("AdNostra/data");
                _d = ta ? JsonUtility.FromJson<GameDataFile>(ta.text) : new GameDataFile();
                return _d;
            }
        }

        public static ClassDef Class(string id)
        {
            foreach (var c in D.classes) if (c.id == id) return c;
            return D.classes[0];
        }

        // Orion Mascar's greetings (data.js ORION_LINES.greet)
        public static readonly string[] OrionGreet =
        {
            "Walk with me or step aside, Ascendant. I have a lot of ground to cover, and I like to see all of it.",
            "I spent fifteen years in a war so that people could cross open country without looking over their shoulder. So I cross it.",
            "My son built this city. I just like to make sure it is all still here.",
            "Born in 2069. Still walking. Do not ask me how; I stopped counting the reasons a long time ago.",
        };

        // the combat numbers (main.js SOUL and ATTACKS)
        public static class Soul
        {
            public const float regen = 48, delay = 0.6f, sprint = 16, roll = 20, bjump = 14, parryWin = 0.2f, riposte = 3.2f, backstab = 2.6f, rollIframes = 0.78f, flaskHeal = 0.45f, flaskDur = 0.95f;
        }

        public class AttackDef { public float t, at, dmg, reach, arc, poise, st, size; public bool ranged; public string[] hints; }
        public class ClassAttacks { public AttackDef light, heavy; public float block, backstab; }

        public static readonly Dictionary<string, ClassAttacks> Attacks = new Dictionary<string, ClassAttacks>
        {
            { "vanguard", new ClassAttacks {
                light = new AttackDef { t = 0.55f, at = 0.22f, dmg = 11, reach = 3.4f, arc = 1.9f, poise = 12, st = 18, hints = new[] { "lightA", "lightB" } },
                heavy = new AttackDef { t = 0.82f, at = 0.42f, dmg = 26, reach = 3.8f, arc = 2.2f, poise = 30, st = 34, hints = new[] { "heavyH" } }, block = 0.85f, backstab = Soul.backstab } },
            { "shade", new ClassAttacks {
                light = new AttackDef { t = 0.38f, at = 0.14f, dmg = 8, reach = 3.0f, arc = 1.6f, poise = 7, st = 12, hints = new[] { "stabA", "stabB" } },
                heavy = new AttackDef { t = 0.62f, at = 0.3f, dmg = 17, reach = 3.2f, arc = 6.3f, poise = 18, st = 26, hints = new[] { "spinH" } }, block = 0.65f, backstab = 3.2f } },
            { "arcwright", new ClassAttacks {
                light = new AttackDef { t = 0.5f, at = 0.2f, dmg = 9, reach = 24, ranged = true, poise = 6, st = 14, hints = new[] { "cast" }, size = 0.12f },
                heavy = new AttackDef { t = 0.88f, at = 0.55f, dmg = 24, reach = 26, ranged = true, poise = 24, st = 30, hints = new[] { "lance" }, size = 0.3f }, block = 0.6f, backstab = Soul.backstab } },
        };

        // Warframe-style movement (main.js MV)
        public static class Mv
        {
            public const float run = 9, sprint = 14.5f, accel = 55, brake = 70, airAccel = 16, g = 26, jump = 9.2f, airJump = 9.2f, bjH = 21, bjV = 10.5f,
                slideBoost = 3.5f, slideFric = 5.5f, slideMin = 4.5f, rollSpeed = 13, glideFall = 2.0f, glideMax = 1.6f, hardLand = -12.5f;
        }

        public static int XpNext(int level) => Mathf.RoundToInt(140 * Mathf.Pow(level, 1.55f));
    }

    // The playable races. They all wear the same 19-bone skeleton, so every class, weapon and animation fits each of
    // them; a race decides the body (its model in StreamingAssets/Models). The rest is for the Ascendant maker
    // (Appearance.cs), in the model's own space and metres: where its head is, for the headgear (helm: the centre of an
    // ellipsoid around the head, helmR: its radii), and its shoulders and back, for the cloth cape. Skin and hair say
    // whether the race shows them (the human armour covers both); Erisian wears her own sculpted cape.
    public static class Races
    {
        public class Race
        {
            public string id, name, model, blurb;
            public bool skin, hair, ownCape;
            public Vector3 helm, helmR;
            public float capeTop, capeBack, capeWidth, capeBottom;
            public Race female;   // the race's own female sculpt (its model and fit), or null: the male body is shaped instead
            public Home[] homes;  // where they come from: an Ascendant of the race picks one (the first if there's one)
        }

        // a homeworld: the planet (or station) and its star system
        public class Home { public string name, system; public Home(string n, string s) { name = n; system = s; } }

        public static Home HomeOf(Race r, string name)
        {
            if (r.homes == null || r.homes.Length == 0) return null;
            foreach (var h in r.homes) if (h.name == name) return h;
            return r.homes[0];
        }
        public static Home HomeOf(SaveData s) => HomeOf(Get(s.race), s.homeworld);
        // someone else's (the other Ascendants): one of the race's homeworlds, settled by a number (from their name)
        public static Home HomeFor(string raceId, int pick) { var r = Get(raceId); return r.homes == null || r.homes.Length == 0 ? null : r.homes[(pick & 0x7fffffff) % r.homes.Length]; }
        // "Janira Prime" from "JANIRA PRIME" (stations and planets are stored in capitals, as the maker shows them)
        public static string Proper(string s) => string.IsNullOrEmpty(s) ? s : System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(s.ToLowerInvariant());

        // a race's female body: its model and the fit of the headgear and cape on it, the rest as the race's
        static Race Female(Race r, string model, Vector3 helm, Vector3 helmR, float capeTop, float capeBack, float capeWidth, float capeBottom)
        {
            r.female = new Race { id = r.id, name = r.name, blurb = r.blurb, skin = r.skin, hair = r.hair, ownCape = r.ownCape, model = model, homes = r.homes,
                                  helm = helm, helmR = helmR, capeTop = capeTop, capeBack = capeBack, capeWidth = capeWidth, capeBottom = capeBottom };
            return r;
        }
        public static readonly Race[] All =
        {
            new Race { id = "human", name = "HUMAN", model = "soldier", blurb = "The people of Ad-Nostra, in the Ascendant armour.", skin = false, hair = false, ownCape = false,
                        homes = new[] { new Home("EARTH", "Sol system") },
                        helm = new Vector3(0, 1.766f, 0.09f), helmR = new Vector3(0.13f, 0.14f, 0.155f), capeTop = 1.524f, capeBack = -0.199f, capeWidth = 0.571f, capeBottom = 0.464f },
            Female(new Race { id = "chompy", name = "CHOMPY", model = "chompy", blurb = "Blue-skinned aliens in violet plate.", skin = true, hair = true, ownCape = false,
                        homes = new[] { new Home("JANIRA PRIME", "Janira Proxima system"), new Home("ARIDAXX", "Steca Prime system") },
                        helm = new Vector3(0, 1.721f, 0.022f), helmR = new Vector3(0.129f, 0.137f, 0.143f), capeTop = 1.491f, capeBack = -0.208f, capeWidth = 0.527f, capeBottom = 0.45f },
                   "chompyf", new Vector3(0, 1.628f, 0.046f), new Vector3(0.139f, 0.129f, 0.142f), 1.413f, -0.227f, 0.499f, 0.423f),
            Female(new Race { id = "grek", name = "GREK", model = "grek", blurb = "Broad, long-bearded warriors.", skin = true, hair = true, ownCape = false,
                        homes = new[] { new Home("MALANA", "Malana Prime system"), new Home("ARCHIOSTAL SPACE STATION", "Malana Prime system") },
                        helm = new Vector3(0, 1.83f, 0.038f), helmR = new Vector3(0.155f, 0.173f, 0.171f), capeTop = 1.59f, capeBack = -0.269f, capeWidth = 0.627f, capeBottom = 0.49f },
                   "grekf", new Vector3(0, 1.73f, 0.023f), new Vector3(0.131f, 0.17f, 0.163f), 1.512f, -0.255f, 0.596f, 0.463f),
            Female(new Race { id = "erisian", name = "ERISIAN", model = "erisian", blurb = "An armoured race in rose and black, cloaked for war.", skin = true, hair = true, ownCape = true,
                        homes = new[] { new Home("ERIS", "Sol system") },
                        helm = new Vector3(0, 1.767f, 0.056f), helmR = new Vector3(0.145f, 0.14f, 0.135f), capeTop = 1.522f, capeBack = -0.18f, capeWidth = 0.541f, capeBottom = 0.472f },
                   "erisianf", new Vector3(0, 1.674f, 0.079f), new Vector3(0.131f, 0.133f, 0.134f), 1.443f, -0.172f, 0.513f, 0.445f),
        };
        public static Race Get(string id) { foreach (var r in All) if (r.id == id) return r; return All[0]; }
    }

    [Serializable] public class InvSlot { public string id; public int n; }

    // A saved Ascendant. Every Ascendant you make is kept in the roster (PlayerPrefs, as JSON): play any of them,
    // make one a Resident of Ad-Nostra (they live in the city as an ally), recall them, or delete them.
    [Serializable]
    public class SaveData
    {
        public string id = Guid.NewGuid().ToString("N").Substring(0, 10);
        public string name = "Ascendant";
        public string cls = "vanguard";
        public string race = "human";      // Races.All (saves from before races load as human)
        // the Ascendant maker (Appearance.cs); "" for a colour keeps the model's own
        public string gender = "male";       // male | female | nonbinary
        public string face = "bare";         // bare | helm | mask | hood (the human's "bare" is the Ascendant helmet)
        public bool cape;
        public string armourColour = "", skin = "", hair = "";   // (armour, below, is the Quartermaster's power level)
        public string visor = "#3ee6ff";
        public int level = 1, xp, credits, kills, deaths;
        public int questIndex;
        public string questState = "offer";   // offer | active | ready
        public int questProgress;
        public int flasks = 3, flaskMax = 3;
        public string rest = "plaza";
        public float played;
        public float aleT;                    // Lantern Ale: seconds of +20% experience left
        public List<string> party = new List<string>();
        public int armour = 1;                // power level, from the Quartermaster's armour (0-9)
        public int wpn;                       // weapon tuning ranks: +10% damage each
        public List<int> skillXp = new List<int>();   // in Crafting.SKILL_IDS order
        public List<InvSlot> inv;             // the satchel (null on a new Ascendant: they get the starting tools)
        public List<int> home = new List<int>();      // the Homestead: pairs of (cell index, block type)
        public List<string> trams = new List<string> { "concordia" };
        public bool resident; public string residentSince;
        public string bio = "";
        public string homeworld = "";         // one of the race's homeworlds (Races.Home), chosen in the Ascendant maker               // written in the Ascendant maker (Bios.MAX characters); a Resident keeps it
        // the guild you belong to (Game.Social.cs): "" for none; your standing in it grows with what you do for it
        public string guild = "", guildSince = "";
        public int guildRep;

        public void Save() { Roster.Put(this); }
        public static bool Exists => Roster.All.Count > 0;
        public static SaveData Load() => Roster.Current;
        public static void Delete() { PlayerPrefs.DeleteKey(Roster.KEY); PlayerPrefs.DeleteKey("adnostra.save.v1"); Roster.Reload(); }
    }

    [Serializable] class RosterFile { public List<SaveData> list = new List<SaveData>(); public string current; }

    public static class Roster
    {
        public const string KEY = "adnostra.roster.v1";
        static RosterFile file;

        static RosterFile F
        {
            get
            {
                if (file != null) return file;
                try { file = JsonUtility.FromJson<RosterFile>(PlayerPrefs.GetString(KEY, "")); } catch { }
                if (file == null) file = new RosterFile();
                if (file.list == null) file.list = new List<SaveData>();
                // a save from before the roster moves in the first time
                if (PlayerPrefs.HasKey("adnostra.save.v1"))
                {
                    try { var old = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString("adnostra.save.v1")); if (old != null) { if (string.IsNullOrEmpty(old.id)) old.id = Guid.NewGuid().ToString("N").Substring(0, 10); file.list.Add(old); file.current = old.id; } } catch { }
                    PlayerPrefs.DeleteKey("adnostra.save.v1"); Write();
                }
                return file;
            }
        }

        public static void Reload() { file = null; }
        public static List<SaveData> All => F.list;
        public static SaveData Current => F.list.Find(s => s.id == F.current && !s.resident) ?? F.list.Find(s => !s.resident);   // a Resident is never played until recalled
        public static void SetCurrent(SaveData s) { F.current = s.id; Write(); }

        public static void Put(SaveData s)
        {
            int i = F.list.FindIndex(x => x.id == s.id);
            if (i >= 0) F.list[i] = s; else F.list.Add(s);
            Write();
        }

        public static void Remove(SaveData s) { F.list.RemoveAll(x => x.id == s.id); if (F.current == s.id) F.current = null; Write(); }

        static void Write() { PlayerPrefs.SetString(KEY, JsonUtility.ToJson(F)); PlayerPrefs.Save(); }
    }
}
