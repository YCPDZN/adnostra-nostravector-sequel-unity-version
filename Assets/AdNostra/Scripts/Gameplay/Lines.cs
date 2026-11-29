using System.Collections.Generic;
using UnityEngine;

namespace AdNostra
{
    // Everyone's lines (Resources/AdNostra/lines.json, converted from src/data.js): the Mascars, Nico, James, Darius,
    // Josiah, Tama, Zuri, the plaque, the Residents, and the simulated Ascendants' chatter. A line is either a string
    // or a list to pick from.
    public static class Lines
    {
        static Dictionary<string, object> _root;
        static Dictionary<string, object> Root
        {
            get
            {
                if (_root != null) return _root;
                var ta = Resources.Load<TextAsset>("AdNostra/lines");
                _root = ta ? (Dictionary<string, object>)MiniJson.Parse(ta.text) : new Dictionary<string, object>();
                return _root;
            }
        }

        public static Dictionary<string, object> Group(string key) => Root.O(key);

        // one line: the string itself, or a random pick from a list
        public static string Get(string group, string key, string name = null)
        {
            var g = Group(group);
            if (g == null || !g.TryGetValue(key, out var v)) return null;
            return Fill(Pick(v), name);
        }

        public static string Pick(object v)
        {
            if (v is string s) return s;
            if (v is List<object> l && l.Count > 0) return l[Random.Range(0, l.Count)] as string;
            return null;
        }

        public static string Any(string listKey, string name = null)
        {
            var l = Root.A(listKey);
            return l != null && l.Count > 0 ? Fill(l[Random.Range(0, l.Count)] as string, name) : null;
        }

        public static List<string> List(string key)
        {
            var r = new List<string>();
            var l = Root.A(key);
            if (l != null) foreach (var o in l) if (o is string s) r.Add(s);
            return r;
        }

        public static string Fill(string s, string name)
        {
            if (s == null) return null;
            return name != null ? s.Replace("{name}", name) : s;
        }

        public static List<Dictionary<string, object>> Characters()
        {
            var r = new List<Dictionary<string, object>>();
            var l = Root.A("CHARACTERS");
            if (l != null) foreach (var o in l) if (o is Dictionary<string, object> d) r.Add(d);
            return r;
        }
    }
}
