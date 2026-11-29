using System.Collections.Generic;
using UnityEngine;

namespace AdNostra
{
    // Five skills on RuneScape's experience curve, 1 to 99; the satchel (28 slots, stacks of up to 999); the recipes;
    // what you can gather and where; and the Quartermaster's armour (power levels 0-9). Port of main.js SKILLS, ITEMS
    // AND CRAFTING; the data is Resources/AdNostra/items.json, converted from src/data.js.
    public static class Crafting
    {
        public class Skill { public string id, name, icon; public Color col; }
        public class Item { public string id, name, icon, kind, desc, tool; public Color col; public int tier, block; }
        public class Recipe { public string skill, outId; public int level, xp, outN; public List<(string id, int n)> inp = new List<(string, int)>(); }
        public class Node { public string id, skill, item, verb, name; public int level, xp, u0, u1; public float respawn; public List<(string zone, int n)> where = new List<(string, int)>(); }
        public class Armour { public string name; public int cost, lvl; }

        public static readonly List<Skill> SKILLS = new List<Skill>();
        public static readonly Dictionary<string, Item> ITEMS = new Dictionary<string, Item>();
        public static readonly List<Recipe> RECIPES = new List<Recipe>();
        public static readonly List<Node> NODES = new List<Node>();
        public static readonly List<Armour> ARMOUR = new List<Armour>();
        public static readonly List<string> BLOCK_IDS = new List<string>();
        public static string[] SKILL_IDS;
        public const int INV_SLOTS = 28, STACK = 999;
        public static readonly int[] XP_TABLE = BuildTable();

        static Crafting()
        {
            var ta = Resources.Load<TextAsset>("AdNostra/items");
            if (!ta) { Debug.LogError("Ad-Nostra: items.json is missing"); SKILL_IDS = new string[0]; return; }
            var d = (Dictionary<string, object>)MiniJson.Parse(ta.text);
            foreach (Dictionary<string, object> s in d.A("SKILLS")) SKILLS.Add(new Skill { id = s.S("id"), name = s.S("name"), icon = s.S("icon"), col = Mats.Hex(s.S("col")) });
            SKILL_IDS = SKILLS.ConvertAll(s => s.id).ToArray();
            foreach (Dictionary<string, object> s in d.A("ITEMS"))
                ITEMS[s.S("id")] = new Item { id = s.S("id"), name = s.S("name"), icon = s.S("icon"), kind = s.S("kind"), desc = s.S("desc"), tool = s.S("tool"), col = Mats.Hex(s.S("col")), tier = s.I("tier", 0), block = s.I("block", 0) };
            foreach (Dictionary<string, object> s in d.A("RECIPES"))
            {
                var r = new Recipe { skill = s.S("skill"), level = s.I("level", 1), xp = s.I("xp", 0), outId = s.S("outId"), outN = s.I("outN", 1) };
                foreach (Dictionary<string, object> i in s.A("inp")) r.inp.Add((i.S("id"), i.I("n", 1)));
                RECIPES.Add(r);
            }
            foreach (Dictionary<string, object> s in d.A("NODES"))
            {
                var u = s.Floats("uses");
                var n = new Node { id = s.S("id"), skill = s.S("skill"), item = s.S("item"), verb = s.S("verb"), name = s.S("name"), level = s.I("level", 1), xp = s.I("xp", 0), u0 = (int)u[0], u1 = (int)u[1], respawn = s.F("respawn", 20) };
                foreach (Dictionary<string, object> w in s.A("where")) n.where.Add((w.S("zone"), w.I("n", 1)));
                NODES.Add(n);
            }
            foreach (Dictionary<string, object> s in d.A("ARMOUR")) ARMOUR.Add(new Armour { name = s.S("name"), cost = s.I("cost", 0), lvl = s.I("lvl", 1) });
            var blocks = new List<Item>(); foreach (var it in ITEMS.Values) if (it.kind == "block") blocks.Add(it);
            blocks.Sort((a, b) => a.block.CompareTo(b.block));
            foreach (var b in blocks) BLOCK_IDS.Add(b.id);
        }

        // t[L] = the experience for level L (t[99] = 13,034,431)
        static int[] BuildTable()
        {
            var t = new int[100]; long pts = 0;
            for (int l = 1; l < 99; l++) { pts += (long)Mathf.Floor(l + 300 * Mathf.Pow(2, l / 7f)); t[l + 1] = (int)(pts / 4); }
            return t;
        }

        public static int LvForXp(int x) { int L = 1; while (L < 99 && x >= XP_TABLE[L + 1]) L++; return L; }

        // ---------------------------------------------------------------- one Ascendant's skills and satchel
        public static void Ensure(SaveData D)
        {
            if (D.skillXp == null) D.skillXp = new List<int>();
            while (D.skillXp.Count < SKILL_IDS.Length) D.skillXp.Add(0);
            if (D.inv == null) D.inv = new List<InvSlot> { new InvSlot { id = "pick1", n = 1 }, new InvSlot { id = "hatchet1", n = 1 }, new InvSlot { id = "cutter1", n = 1 } };
            if (D.home == null) D.home = new List<int>();
            if (D.trams == null) D.trams = new List<string>();
            if (!D.trams.Contains("concordia")) D.trams.Insert(0, "concordia");
        }

        public static int SkillIndex(string id) => System.Array.IndexOf(SKILL_IDS, id);
        public static int SkillXp(SaveData D, string id) { int i = SkillIndex(id); return i >= 0 && i < D.skillXp.Count ? D.skillXp[i] : 0; }
        public static int SkillLv(SaveData D, string id) => LvForXp(SkillXp(D, id));
        public static int TotalLv(SaveData D) { int t = 0; foreach (var id in SKILL_IDS) t += SkillLv(D, id); return t; }
        public static Skill SkillDef(string id) => SKILLS.Find(s => s.id == id);

        // returns the new level if it went up, else 0
        public static int AddSkillXp(SaveData D, string id, int n)
        {
            int i = SkillIndex(id); if (i < 0) return 0;
            int before = SkillLv(D, id);
            D.skillXp[i] = Mathf.Min(200000000, D.skillXp[i] + n);
            int after = SkillLv(D, id);
            return after > before ? after : 0;
        }

        public static int Count(SaveData D, string id) { int c = 0; foreach (var s in D.inv) if (s.id == id) c += s.n; return c; }

        public static int Room(SaveData D, string id)
        {
            int r = 0; foreach (var s in D.inv) if (s.id == id) r += STACK - s.n;
            return r + (INV_SLOTS - D.inv.Count) * STACK;
        }

        public static int Add(SaveData D, string id, int n)
        {
            int left = n;
            foreach (var s in D.inv) if (s.id == id && left > 0) { int k = Mathf.Min(left, STACK - s.n); s.n += k; left -= k; }
            while (left > 0 && D.inv.Count < INV_SLOTS) { int k = Mathf.Min(left, STACK); D.inv.Add(new InvSlot { id = id, n = k }); left -= k; }
            return n - left;
        }

        public static bool Take(SaveData D, string id, int n)
        {
            if (Count(D, id) < n) return false;
            for (int i = D.inv.Count - 1; i >= 0 && n > 0; i--)
            {
                var s = D.inv[i]; if (s.id != id) continue;
                int k = Mathf.Min(n, s.n); s.n -= k; n -= k; if (s.n == 0) D.inv.RemoveAt(i);
            }
            return true;
        }

        public static int ToolTier(SaveData D, string skill)
        {
            int t = 0;
            foreach (var s in D.inv) if (ITEMS.TryGetValue(s.id, out var I) && I.tool == skill) t = Mathf.Max(t, I.tier);
            return t;
        }

        public static bool CanCraft(SaveData D, Recipe r)
        {
            if (SkillLv(D, r.skill) < r.level) return false;
            foreach (var (id, n) in r.inp) if (Count(D, id) < n) return false;
            return true;
        }

        public static string ToolName(string skill) => skill == "mining" ? "pickaxe" : skill == "woodcutting" ? "hatchet" : "salvage cutter";
    }
}
