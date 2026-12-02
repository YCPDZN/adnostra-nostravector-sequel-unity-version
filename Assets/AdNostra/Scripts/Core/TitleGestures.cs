using System.Collections.Generic;

namespace AdNostra
{
    // The title screen's gestures: what the Governor of the day does on the pedestal between spells of standing with
    // arms folded. Each is a run of keyframes over the rig's channels (three.js space, as SoldierRig's poses); a
    // channel a key leaves out keeps the folded-arms pose beneath, so every gesture starts and ends folded.
    //
    //   croxian  takes up his scythe, presents it upright, holds it in a two-handed guard, plants it, folds his arms
    //   darius   aims at the camera and fires (the screen cracks), mends the glass with his palm, thumbs up
    //   malia    blows a kiss to the camera, then gives it the finger
    //   orion    holds his sword upright before him in both hands
    //
    // The poses were solved offline against each model's skeleton (hand on the grip, blade up, fingers to the lips...),
    // so the numbers belong to these models; tune them here.
    public class Gesture
    {
        public readonly string name;
        public readonly float dur, showFrom, showTo;   // the weapon is out between showFrom and showTo (-1: never)
        public readonly float[] times;
        public readonly int[] chans;                     // every channel any key touches
        public readonly float[][] vals;                  // per key, per channel (NaN: the pose beneath)

        public Gesture(string name, float dur, float showFrom, float showTo, params (float t, Dictionary<string, float> pose)[] keys)
        {
            this.name = name; this.dur = dur; this.showFrom = showFrom; this.showTo = showTo;
            var all = new List<string>();
            foreach (var k in keys) foreach (var ch in k.pose.Keys) if (!all.Contains(ch)) all.Add(ch);
            chans = new int[all.Count];
            for (int i = 0; i < all.Count; i++) chans[i] = SoldierRig.Ch(all[i]);
            times = new float[keys.Length]; vals = new float[keys.Length][];
            for (int k = 0; k < keys.Length; k++)
            {
                times[k] = keys[k].t;
                vals[k] = new float[all.Count];
                for (int i = 0; i < all.Count; i++) vals[k][i] = keys[k].pose.TryGetValue(all[i], out var v) ? v : float.NaN;
            }
        }

        public bool Shows(float t) => showFrom >= 0 && t >= showFrom && t <= showTo;

        static float EaseIO(float t) => t < 0.5f ? 2 * t * t : 1 - (-2 * t + 2) * (-2 * t + 2) / 2;

        // writes the gesture at time t over the target pose T
        public void Apply(float[] T, float t)
        {
            if (t <= times[0] || t >= times[times.Length - 1]) return;
            int k = 0;
            while (k < times.Length - 2 && times[k + 1] <= t) k++;
            float f = EaseIO((t - times[k]) / (times[k + 1] - times[k]));
            float[] a = vals[k], b = vals[k + 1];
            for (int i = 0; i < chans.Length; i++)
            {
                int ci = chans[i];
                float va = float.IsNaN(a[i]) ? T[ci] : a[i], vb = float.IsNaN(b[i]) ? T[ci] : b[i];
                T[ci] = va + (vb - va) * f;
            }
        }
    }

    public static class TitleGestures
    {
        static readonly Dictionary<string, float> Empty = new Dictionary<string, float>();
        static (float, Dictionary<string, float>) K(float t, Dictionary<string, float> d) => (t, d);

        public static Gesture For(string who) => All.TryGetValue(who ?? "croxian", out var g) ? g : null;

        // folded arms that differ from the common pose (SoldierRig.PoseCrossArms): Croxian's broad chest needs his
        // forearms further out; Malia's left arm is sculpted with her hand on her hip and too short to fold, so it
        // stays there and her right forearm lies across her waist
        public static void CrossFor(string model, SoldierRig rig)
        {
            if (model == "croxian") { rig.crossUpX = -0.6f; rig.crossUpZ = 0.15f; rig.crossTwist = -1.55f; rig.crossElbow = -1.25f; }
            if (model == "malia") rig.crossExtra = MaliaCross;
        }

        static readonly Dictionary<string, float> MaliaCross =
new Dictionary<string, float> { { "uarmR.x", -1.072f }, { "uarmR.y", 1.211f }, { "uarmR.z", 0.876f }, { "handR.x", 0.914f }, { "handR.y", -0.107f }, { "handR.z", -0.097f }, { "farmR.x", -1.278f }, { "clavL.x", 0.0f }, { "clavL.y", 0.0f }, { "clavL.z", 0.0f }, { "uarmL.x", 0.0f }, { "uarmL.y", 0.0f }, { "uarmL.z", 0.0f }, { "farmL.x", 0.0f }, { "farmL.y", 0.0f }, { "farmL.z", 0.0f }, { "handL.x", 0.0f }, { "handL.y", 0.0f }, { "handL.z", 0.0f } };

        static readonly Dictionary<string, Gesture> All = new Dictionary<string, Gesture>
        {
            { "croxian", new Gesture("croxian", 6.6f, 0.3f, 6.1f,
                K(0f, Empty),
                K(0.75f, new Dictionary<string, float> { { "uarmR.x", 0.0f }, { "uarmR.y", 0.0f }, { "uarmR.z", 0.0f }, { "farmR.x", 0.0f }, { "farmR.y", 0.0f }, { "farmR.z", 0.0f }, { "handR.x", 0.0f }, { "handR.y", 0.0f }, { "handR.z", 0.0f }, { "uarmL.x", 0.04f }, { "uarmL.y", 0.0f }, { "uarmL.z", 0.13f }, { "farmL.x", -0.32f }, { "farmL.y", 0.0f }, { "farmL.z", 0.0f }, { "handL.x", 0.0f }, { "handL.y", 0.0f }, { "handL.z", 0.0f }, { "chest.x", -0.03f } }),
                K(1.6f, new Dictionary<string, float> { { "uarmR.x", -0.74f }, { "uarmR.y", 0.914f }, { "uarmR.z", -0.486f }, { "handR.x", 0.948f }, { "handR.y", 0.453f }, { "handR.z", 1.059f }, { "farmR.x", -0.825f }, { "uarmL.x", 0.04f }, { "uarmL.y", 0.0f }, { "uarmL.z", 0.13f }, { "farmL.x", -0.32f }, { "farmL.y", 0.0f }, { "farmL.z", 0.0f }, { "handL.x", 0.0f }, { "handL.y", 0.0f }, { "handL.z", 0.0f }, { "chest.y", -0.1f }, { "neck.y", 0.1f } }),
                K(2.4f, new Dictionary<string, float> { { "uarmR.x", -0.74f }, { "uarmR.y", 0.914f }, { "uarmR.z", -0.486f }, { "handR.x", 0.948f }, { "handR.y", 0.453f }, { "handR.z", 1.059f }, { "farmR.x", -0.825f }, { "uarmL.x", 0.04f }, { "uarmL.y", 0.0f }, { "uarmL.z", 0.13f }, { "farmL.x", -0.32f }, { "farmL.y", 0.0f }, { "farmL.z", 0.0f }, { "handL.x", 0.0f }, { "handL.y", 0.0f }, { "handL.z", 0.0f }, { "chest.y", -0.12f }, { "chest.x", -0.05f }, { "neck.y", 0.05f } }),
                K(3.3f, new Dictionary<string, float> { { "uarmR.x", -0.739f }, { "uarmR.y", 0.032f }, { "uarmR.z", 0.897f }, { "handR.x", 1.31f }, { "handR.y", -0.594f }, { "handR.z", -1.094f }, { "farmR.x", -0.553f }, { "uarmL.x", -1.449f }, { "uarmL.y", -0.098f }, { "uarmL.z", -0.749f }, { "handL.x", 0.399f }, { "handL.y", 0.108f }, { "handL.z", -0.021f }, { "farmL.x", -0.409f }, { "chest.y", 0.12f }, { "neck.y", -0.08f }, { "hipsY", -0.03f } }),
                K(4.3f, new Dictionary<string, float> { { "uarmR.x", -0.739f }, { "uarmR.y", 0.032f }, { "uarmR.z", 0.897f }, { "handR.x", 1.31f }, { "handR.y", -0.594f }, { "handR.z", -1.094f }, { "farmR.x", -0.553f }, { "uarmL.x", -1.449f }, { "uarmL.y", -0.098f }, { "uarmL.z", -0.749f }, { "handL.x", 0.399f }, { "handL.y", 0.108f }, { "handL.z", -0.021f }, { "farmL.x", -0.409f }, { "chest.y", 0.18f }, { "neck.y", -0.12f }, { "hipsY", -0.03f } }),
                K(5.0f, new Dictionary<string, float> { { "uarmR.x", 0.0f }, { "uarmR.y", 0.0f }, { "uarmR.z", 0.0f }, { "farmR.x", 0.0f }, { "farmR.y", 0.0f }, { "farmR.z", 0.0f }, { "handR.x", 0.0f }, { "handR.y", 0.0f }, { "handR.z", 0.0f }, { "uarmL.x", 0.04f }, { "uarmL.y", 0.0f }, { "uarmL.z", 0.13f }, { "farmL.x", -0.32f }, { "farmL.y", 0.0f }, { "farmL.z", 0.0f }, { "handL.x", 0.0f }, { "handL.y", 0.0f }, { "handL.z", 0.0f }, { "chest.x", -0.07f }, { "head.x", -0.08f } }),
                K(5.8f, new Dictionary<string, float> { { "uarmR.x", 0.0f }, { "uarmR.y", 0.0f }, { "uarmR.z", 0.0f }, { "farmR.x", 0.0f }, { "farmR.y", 0.0f }, { "farmR.z", 0.0f }, { "handR.x", 0.0f }, { "handR.y", 0.0f }, { "handR.z", 0.0f }, { "uarmL.x", 0.04f }, { "uarmL.y", 0.0f }, { "uarmL.z", 0.13f }, { "farmL.x", -0.32f }, { "farmL.y", 0.0f }, { "farmL.z", 0.0f }, { "handL.x", 0.0f }, { "handL.y", 0.0f }, { "handL.z", 0.0f }, { "chest.x", -0.06f }, { "head.x", -0.06f } }),
                K(6.6f, Empty)
            ) },
            { "darius", new Gesture("darius", 7.4f, 0.3f, 6.9f,
                K(0f, Empty),
                K(0.8f, new Dictionary<string, float> { { "uarmR.x", -1.128f }, { "uarmR.y", 0.455f }, { "uarmR.z", 0.636f }, { "handR.x", 0.063f }, { "handR.y", -0.143f }, { "handR.z", -1.125f }, { "farmR.x", -0.883f }, { "uarmL.x", -1.637f }, { "uarmL.y", -0.063f }, { "uarmL.z", -0.725f }, { "handL.x", 0.061f }, { "handL.y", -0.112f }, { "handL.z", 0.191f }, { "farmL.x", 0.237f }, { "chest.y", 0.25f }, { "neck.y", -0.2f } }),
                K(1.5f, new Dictionary<string, float> { { "uarmR.x", -1.128f }, { "uarmR.y", 0.455f }, { "uarmR.z", 0.636f }, { "handR.x", 0.063f }, { "handR.y", -0.143f }, { "handR.z", -1.125f }, { "farmR.x", -0.883f }, { "uarmL.x", -1.637f }, { "uarmL.y", -0.063f }, { "uarmL.z", -0.725f }, { "handL.x", 0.061f }, { "handL.y", -0.112f }, { "handL.z", 0.191f }, { "farmL.x", 0.237f }, { "chest.y", 0.25f }, { "neck.y", -0.2f } }),
                K(1.58f, new Dictionary<string, float> { { "uarmR.x", -1.378f }, { "uarmR.y", 0.455f }, { "uarmR.z", 0.636f }, { "handR.x", 0.063f }, { "handR.y", -0.143f }, { "handR.z", -1.125f }, { "farmR.x", -1.183f }, { "uarmL.x", -1.837f }, { "uarmL.y", -0.063f }, { "uarmL.z", -0.725f }, { "handL.x", 0.061f }, { "handL.y", -0.112f }, { "handL.z", 0.191f }, { "farmL.x", 0.237f }, { "chest.y", 0.25f }, { "neck.y", -0.2f }, { "chest.x", -0.06f }, { "head.x", -0.1f } }),
                K(1.95f, new Dictionary<string, float> { { "uarmR.x", -1.128f }, { "uarmR.y", 0.455f }, { "uarmR.z", 0.636f }, { "handR.x", 0.063f }, { "handR.y", -0.143f }, { "handR.z", -1.125f }, { "farmR.x", -0.883f }, { "uarmL.x", -1.637f }, { "uarmL.y", -0.063f }, { "uarmL.z", -0.725f }, { "handL.x", 0.061f }, { "handL.y", -0.112f }, { "handL.z", 0.191f }, { "farmL.x", 0.237f }, { "chest.y", 0.25f }, { "neck.y", -0.2f } }),
                K(2.5f, new Dictionary<string, float> { { "uarmR.x", -1.128f }, { "uarmR.y", 0.455f }, { "uarmR.z", 0.636f }, { "handR.x", 0.063f }, { "handR.y", -0.143f }, { "handR.z", -1.125f }, { "farmR.x", -0.883f }, { "uarmL.x", -1.637f }, { "uarmL.y", -0.063f }, { "uarmL.z", -0.725f }, { "handL.x", 0.061f }, { "handL.y", -0.112f }, { "handL.z", 0.191f }, { "farmL.x", 0.237f }, { "chest.y", 0.25f }, { "neck.y", -0.12f } }),
                K(3.2f, new Dictionary<string, float> { { "uarmR.x", 0.04f }, { "uarmR.y", 0.0f }, { "uarmR.z", -0.13f }, { "farmR.x", -0.32f }, { "farmR.y", 0.0f }, { "farmR.z", 0.0f }, { "handR.x", 0.0f }, { "handR.y", 0.0f }, { "handR.z", 0.0f }, { "uarmL.x", -1.323f }, { "uarmL.y", -2.308f }, { "uarmL.z", 0.121f }, { "handL.x", -0.082f }, { "handL.y", 0.7f }, { "handL.z", 1.513f }, { "farmL.x", 0.238f }, { "chest.y", -0.1f }, { "neck.y", 0.05f } }),
                K(3.45f, new Dictionary<string, float> { { "uarmR.x", 0.04f }, { "uarmR.y", 0.0f }, { "uarmR.z", -0.13f }, { "farmR.x", -0.32f }, { "farmR.y", 0.0f }, { "farmR.z", 0.0f }, { "handR.x", 0.0f }, { "handR.y", 0.0f }, { "handR.z", 0.0f }, { "uarmL.x", -1.323f }, { "uarmL.y", -2.308f }, { "uarmL.z", 0.121f }, { "handL.x", -0.082f }, { "handL.y", 0.7f }, { "handL.z", 1.513f }, { "farmL.x", 0.238f }, { "chest.y", -0.1f }, { "spine.x", 0.06f }, { "neck.y", 0.05f } }),
                K(4.4f, new Dictionary<string, float> { { "uarmR.x", 0.04f }, { "uarmR.y", 0.0f }, { "uarmR.z", -0.13f }, { "farmR.x", -0.32f }, { "farmR.y", 0.0f }, { "farmR.z", 0.0f }, { "handR.x", 0.0f }, { "handR.y", 0.0f }, { "handR.z", 0.0f }, { "uarmL.x", -1.323f }, { "uarmL.y", -2.308f }, { "uarmL.z", 0.121f }, { "handL.x", -0.082f }, { "handL.y", 0.7f }, { "handL.z", 1.513f }, { "farmL.x", 0.238f }, { "chest.y", -0.1f }, { "spine.x", 0.04f } }),
                K(5.1f, new Dictionary<string, float> { { "uarmR.x", 0.04f }, { "uarmR.y", 0.0f }, { "uarmR.z", -0.13f }, { "farmR.x", -0.32f }, { "farmR.y", 0.0f }, { "farmR.z", 0.0f }, { "handR.x", 0.0f }, { "handR.y", 0.0f }, { "handR.z", 0.0f }, { "uarmL.x", -0.651f }, { "uarmL.y", -0.708f }, { "uarmL.z", -0.104f }, { "handL.x", -0.051f }, { "handL.y", 0.33f }, { "handL.z", 0.587f }, { "farmL.x", -0.988f }, { "chest.y", -0.12f }, { "neck.y", 0.12f }, { "head.x", 0.08f } }),
                K(5.6f, new Dictionary<string, float> { { "uarmR.x", 0.04f }, { "uarmR.y", 0.0f }, { "uarmR.z", -0.13f }, { "farmR.x", -0.32f }, { "farmR.y", 0.0f }, { "farmR.z", 0.0f }, { "handR.x", 0.0f }, { "handR.y", 0.0f }, { "handR.z", 0.0f }, { "uarmL.x", -0.651f }, { "uarmL.y", -0.708f }, { "uarmL.z", -0.104f }, { "handL.x", -0.051f }, { "handL.y", 0.33f }, { "handL.z", 0.587f }, { "farmL.x", -0.988f }, { "chest.y", -0.12f }, { "neck.y", 0.12f }, { "head.x", -0.04f } }),
                K(6.3f, new Dictionary<string, float> { { "uarmR.x", 0.04f }, { "uarmR.y", 0.0f }, { "uarmR.z", -0.13f }, { "farmR.x", -0.32f }, { "farmR.y", 0.0f }, { "farmR.z", 0.0f }, { "handR.x", 0.0f }, { "handR.y", 0.0f }, { "handR.z", 0.0f }, { "uarmL.x", -0.651f }, { "uarmL.y", -0.708f }, { "uarmL.z", -0.104f }, { "handL.x", -0.051f }, { "handL.y", 0.33f }, { "handL.z", 0.587f }, { "farmL.x", -0.988f }, { "chest.y", -0.1f }, { "neck.y", 0.1f } }),
                K(7.1f, Empty)
            ) },
            { "malia", new Gesture("malia", 7.0f, -1f, -1f,
                K(0f, Empty),
                K(0.8f, new Dictionary<string, float> { { "uarmR.x", -1.466f }, { "uarmR.y", 1.347f }, { "uarmR.z", 0.121f }, { "handR.x", 0.732f }, { "handR.y", -0.121f }, { "handR.z", -0.824f }, { "farmR.x", -1.928f }, { "neck.y", 0.12f }, { "head.x", 0.06f } }),
                K(1.3f, new Dictionary<string, float> { { "uarmR.x", -1.466f }, { "uarmR.y", 1.347f }, { "uarmR.z", 0.121f }, { "handR.x", 0.732f }, { "handR.y", -0.121f }, { "handR.z", -0.824f }, { "farmR.x", -1.928f }, { "neck.y", 0.12f }, { "head.x", 0.06f } }),
                K(1.75f, new Dictionary<string, float> { { "uarmR.x", -1.533f }, { "uarmR.y", -0.37f }, { "uarmR.z", 0.488f }, { "handR.x", -0.711f }, { "handR.y", -1.125f }, { "handR.z", -0.663f }, { "farmR.x", 0.131f }, { "neck.y", 0.05f }, { "head.x", -0.06f }, { "neck.z", -0.08f } }),
                K(2.5f, new Dictionary<string, float> { { "uarmR.x", -1.533f }, { "uarmR.y", -0.37f }, { "uarmR.z", 0.488f }, { "handR.x", -0.711f }, { "handR.y", -1.125f }, { "handR.z", -0.663f }, { "farmR.x", 0.131f }, { "neck.y", 0.05f }, { "head.x", -0.06f }, { "neck.z", -0.08f } }),
                K(3.2f, Empty),
                K(3.6f, Empty),
                K(4.3f, new Dictionary<string, float> { { "uarmR.x", -1.043f }, { "uarmR.y", 0.338f }, { "uarmR.z", 0.455f }, { "handR.x", -1.249f }, { "handR.y", -1.078f }, { "handR.z", -0.091f }, { "farmR.x", -0.968f }, { "neck.z", 0.12f }, { "head.x", -0.08f }, { "hips.z", 0.06f } }),
                K(5.9f, new Dictionary<string, float> { { "uarmR.x", -1.043f }, { "uarmR.y", 0.338f }, { "uarmR.z", 0.455f }, { "handR.x", -1.249f }, { "handR.y", -1.078f }, { "handR.z", -0.091f }, { "farmR.x", -0.968f }, { "neck.z", 0.15f }, { "head.x", -0.08f }, { "hips.z", 0.06f } }),
                K(6.7f, Empty)
            ) },
            { "orion", new Gesture("orion", 6.6f, 0.65f, 5.5f,
                K(0f, Empty),
                K(0.9f, new Dictionary<string, float> { { "uarmR.x", -1.103f }, { "uarmR.y", 0.704f }, { "uarmR.z", 0.833f }, { "handR.x", -1.519f }, { "handR.y", 0.914f }, { "handR.z", -0.579f }, { "farmR.x", -0.117f }, { "uarmL.x", -0.601f }, { "uarmL.y", -2.26f }, { "uarmL.z", 0.718f }, { "handL.x", -0.123f }, { "handL.y", -0.032f }, { "handL.z", -1.001f }, { "farmL.x", -0.519f } }),
                K(1.6f, new Dictionary<string, float> { { "uarmR.x", -1.103f }, { "uarmR.y", 0.704f }, { "uarmR.z", 0.833f }, { "handR.x", -1.519f }, { "handR.y", 0.914f }, { "handR.z", -0.579f }, { "farmR.x", -0.117f }, { "uarmL.x", -0.601f }, { "uarmL.y", -2.26f }, { "uarmL.z", 0.718f }, { "handL.x", -0.123f }, { "handL.y", -0.032f }, { "handL.z", -1.001f }, { "farmL.x", -0.519f }, { "chest.x", -0.03f } }),
                K(3.6f, new Dictionary<string, float> { { "uarmR.x", -1.103f }, { "uarmR.y", 0.704f }, { "uarmR.z", 0.833f }, { "handR.x", -1.519f }, { "handR.y", 0.914f }, { "handR.z", -0.579f }, { "farmR.x", -0.117f }, { "uarmL.x", -0.601f }, { "uarmL.y", -2.26f }, { "uarmL.z", 0.718f }, { "handL.x", -0.123f }, { "handL.y", -0.032f }, { "handL.z", -1.001f }, { "farmL.x", -0.519f }, { "chest.x", -0.05f }, { "head.x", 0.04f } }),
                K(5.0f, new Dictionary<string, float> { { "uarmR.x", -1.103f }, { "uarmR.y", 0.704f }, { "uarmR.z", 0.833f }, { "handR.x", -1.519f }, { "handR.y", 0.914f }, { "handR.z", -0.579f }, { "farmR.x", -0.117f }, { "uarmL.x", -0.601f }, { "uarmL.y", -2.26f }, { "uarmL.z", 0.718f }, { "handL.x", -0.123f }, { "handL.y", -0.032f }, { "handL.z", -1.001f }, { "farmL.x", -0.519f }, { "chest.x", -0.03f } }),
                K(6.0f, Empty)
            ) },
        };
    }
}
