using System.Collections.Generic;

namespace AdNostra
{
    // Attacks, casts and emotes: each act is a duration plus keyframed channels. Only the channels an act lists are
    // overridden while it plays. The keyframes themselves are in SoldierActs.Generated.cs, made from soldier.js.
    public static partial class SoldierActs
    {
        public class Act
        {
            public string name;
            public float dur;
            public int[] ch;          // channel indices
            public float[][] keys;    // per channel: u0, v0, u1, v1, ...
            public Dictionary<string, float[]> src;
        }

        public static readonly Dictionary<string, Act> All = new Dictionary<string, Act>();

        static SoldierActs()
        {
            Define();
            All["stabL"] = Mirror(All["stabR"], "stabL");
        }

        public static Act Get(string name)
        {
            return name != null && All.TryGetValue(name, out var a) ? a : null;
        }

        static void Add(string name, float dur, Dictionary<string, float[]> ch)
        {
            var a = new Act { name = name, dur = dur, src = ch, ch = new int[ch.Count], keys = new float[ch.Count][] };
            int i = 0;
            foreach (var kv in ch)
            {
                a.ch[i] = SoldierRig.Ch(kv.Key);
                a.keys[i] = kv.Value;
                i++;
            }
            All[name] = a;
        }

        // mirror an act onto the other hand
        static Act Mirror(Act src, string name)
        {
            var ch = new Dictionary<string, float[]>();
            foreach (var kv in src.src)
            {
                int dot = kv.Key.IndexOf('.');
                if (dot < 0) { ch[kv.Key] = kv.Value; continue; }
                string b = kv.Key.Substring(0, dot), ax = kv.Key.Substring(dot + 1);
                string nb = b.EndsWith("R") ? b.Substring(0, b.Length - 1) + "L" : b.EndsWith("L") ? b.Substring(0, b.Length - 1) + "R" : b;
                var v = (float[])kv.Value.Clone();
                if (ax == "y" || ax == "z") for (int i = 1; i < v.Length; i += 2) v[i] = -v[i];
                ch[nb + "." + ax] = v;
            }
            Add(name, src.dur, ch);
            return All[name];
        }

        static float EaseIO(float t) => t < 0.5f ? 2 * t * t : 1 - (-2 * t + 2) * (-2 * t + 2) / 2;

        // the value of a keyframed channel at u (0..1 through the act)
        public static float Kf(float u, float[] k)
        {
            if (u <= k[0]) return k[1];
            for (int i = 2; i < k.Length; i += 2)
            {
                if (u <= k[i])
                {
                    float a = k[i - 2], va = k[i - 1], b = k[i], vb = k[i + 1];
                    return va + (vb - va) * EaseIO((u - a) / (b - a));
                }
            }
            return k[k.Length - 1];
        }
    }
}
