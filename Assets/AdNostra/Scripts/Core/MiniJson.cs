using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace AdNostra
{
    // A small JSON reader for the glTF header: objects become Dictionary<string, object>, arrays List<object>,
    // numbers double, plus string, bool and null. (JsonUtility can't tell a missing index from index 0.)
    public static class MiniJson
    {
        public static object Parse(string s)
        {
            int i = 0;
            object v = Value(s, ref i);
            return v;
        }

        static void Ws(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }

        static object Value(string s, ref int i)
        {
            Ws(s, ref i);
            if (i >= s.Length) throw new FormatException("Unexpected end of JSON");
            char c = s[i];
            if (c == '{') return Obj(s, ref i);
            if (c == '[') return Arr(s, ref i);
            if (c == '"') return Str(s, ref i);
            if (c == 't') { i += 4; return true; }
            if (c == 'f') { i += 5; return false; }
            if (c == 'n') { i += 4; return null; }
            return Num(s, ref i);
        }

        static Dictionary<string, object> Obj(string s, ref int i)
        {
            var d = new Dictionary<string, object>();
            i++;
            Ws(s, ref i);
            if (s[i] == '}') { i++; return d; }
            while (true)
            {
                Ws(s, ref i);
                string k = Str(s, ref i);
                Ws(s, ref i);
                i++; // ':'
                d[k] = Value(s, ref i);
                Ws(s, ref i);
                if (s[i] == ',') { i++; continue; }
                i++; // '}'
                return d;
            }
        }

        static List<object> Arr(string s, ref int i)
        {
            var l = new List<object>();
            i++;
            Ws(s, ref i);
            if (s[i] == ']') { i++; return l; }
            while (true)
            {
                l.Add(Value(s, ref i));
                Ws(s, ref i);
                if (s[i] == ',') { i++; continue; }
                i++; // ']'
                return l;
            }
        }

        static string Str(string s, ref int i)
        {
            var sb = new StringBuilder();
            i++;
            while (s[i] != '"')
            {
                char c = s[i++];
                if (c == '\\')
                {
                    char e = s[i++];
                    switch (e)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 't': sb.Append('\t'); break;
                        case 'r': sb.Append('\r'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u': sb.Append((char)Convert.ToInt32(s.Substring(i, 4), 16)); i += 4; break;
                        default: sb.Append(e); break;
                    }
                }
                else sb.Append(c);
            }
            i++;
            return sb.ToString();
        }

        static double Num(string s, ref int i)
        {
            int st = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            return double.Parse(s.Substring(st, i - st), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        // helpers for reading the parsed tree
        public static Dictionary<string, object> O(this Dictionary<string, object> d, string k)
        {
            return d != null && d.TryGetValue(k, out var v) ? v as Dictionary<string, object> : null;
        }

        public static List<object> A(this Dictionary<string, object> d, string k)
        {
            return d != null && d.TryGetValue(k, out var v) ? v as List<object> : null;
        }

        public static int I(this Dictionary<string, object> d, string k, int def = -1)
        {
            return d != null && d.TryGetValue(k, out var v) && v is double n ? (int)n : def;
        }

        public static float F(this Dictionary<string, object> d, string k, float def = 0)
        {
            return d != null && d.TryGetValue(k, out var v) && v is double n ? (float)n : def;
        }

        public static string S(this Dictionary<string, object> d, string k, string def = null)
        {
            return d != null && d.TryGetValue(k, out var v) && v is string str ? str : def;
        }

        public static bool B(this Dictionary<string, object> d, string k)
        {
            return d != null && d.TryGetValue(k, out var v) && v is bool b && b;
        }

        public static float[] Floats(this Dictionary<string, object> d, string k)
        {
            var l = d.A(k);
            if (l == null) return null;
            var r = new float[l.Count];
            for (int j = 0; j < l.Count; j++) r[j] = (float)(double)l[j];
            return r;
        }
    }
}
