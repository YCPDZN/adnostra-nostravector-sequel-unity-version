using System.Collections.Generic;
using UnityEngine;

namespace AdNostra
{
    // What an entity tells its rig each frame (main.js's e.slideT, e.rollT ... fields).
    public class RigInput
    {
        public Vector3 pos;
        public float yaw;              // Unity yaw in radians (forward = (sin, 0, cos))
        public float? vy;              // vertical speed, if the entity knows it
        public float gy;               // ground height under it
        public float slideT = -1;      // >= 0 while sliding
        public float rollT, bjT, flipT, landT; // elapsed seconds, 0 = off
        public bool landHard, glide, block, combat, dead;
        public float danceT;
        public float atk;              // rising edge starts an act
        public string actHint;         // which act (consumed)
        public float windK;            // 0..1: a Remnant winding up a blow (arms raised)
        public float slow = 1;         // a Hollowed's sluggish, dragging gait
        public bool crossArms;         // standing with arms folded across the chest (a deputy on the dais)
        public Gesture gesture;        // a title-screen gesture over the folded arms (TitleGestures), and how far into it
        public float gestureT;
    }

    // How someone walks: dials over the shared gait (SoldierRig.PoseGait), so each of the named characters moves like
    // themselves. 1 (or 0 for the added amounts) is the plain walk the Ascendants share. The extras are for walking
    // and fade as they break into a run, where everyone has to move like a runner.
    public class GaitStyle
    {
        public float strideLen = 1;   // metres per step against the plain walk: longer means fewer, slower steps
        public float stride = 1;      // how far the legs swing
        public float knee = 1;        // how high the knees lift
        public float bounce = 1;      // the rise and fall of each step
        public float sway = 1;        // the pelvis dipping toward the swinging leg
        public float twist = 1;       // hips and shoulders turning against each other
        public float arms = 1;        // free arm swing
        public float elbow;           // added elbow bend (radians; negative straightens)
        public float lean;            // added forward lean (radians)
        public float chest;           // chest pitch (radians; negative lifts the chest, positive hunches)
        public float head;            // head pitch (radians; negative lifts the chin, positive bows it)
        public float narrow;          // feet placed toward the midline (radians at the hip)
        public float crouch;          // a low, bent-kneed prowl (metres the hips drop)
        public float scan;            // the head turning to look about (radians)
        public float shoulders;       // shoulders drawn back and square (radians; negative lets them roll forward)

        // the named characters (lines.json CHARACTERS ids); anyone else walks the plain walk
        public static GaitStyle For(string id)
        {
            switch (id)
            {
                // a long, deliberate march: square shoulders, chest out, no wasted motion, a man who has walked
                // the whole savannah since the war
                case "orion": return new GaitStyle { strideLen = 1.15f, stride = 1.1f, knee = 0.9f, bounce = 0.55f, sway = 0.4f, twist = 0.65f, arms = 0.8f, chest = -0.06f, shoulders = 0.06f };
                // poised and composed: upright, chin up, feet placed in line, a soft natural sway of the hips
                case "malia": return new GaitStyle { strideLen = 0.95f, stride = 0.95f, knee = 0.85f, bounce = 0.5f, sway = 1.1f, twist = 0.55f, arms = 0.7f, chest = -0.05f, head = -0.04f, narrow = 0.06f, shoulders = 0.04f };
                // she does not sit still: quick, light, springy steps, loose arms, always looking around
                case "nico": return new GaitStyle { strideLen = 0.82f, stride = 0.9f, knee = 1.15f, bounce = 1.5f, sway = 0.6f, twist = 1.1f, arms = 1.25f, elbow = 0.1f, lean = 0.05f, scan = 0.18f };
                // the Pontifex: slow, measured and smooth, head a little bowed, hands kept close
                case "james": return new GaitStyle { strideLen = 0.9f, stride = 0.75f, knee = 0.7f, bounce = 0.3f, sway = 0.3f, twist = 0.4f, arms = 0.35f, elbow = 0.25f, lean = 0.02f, head = 0.08f, narrow = 0.02f };
                // a relaxed, confident patrol: chin up, easy stride, eyes on the street
                case "darius": return new GaitStyle { strideLen = 1.05f, bounce = 0.8f, sway = 0.5f, twist = 0.8f, arms = 0.9f, chest = -0.04f, head = -0.04f, scan = 0.25f, shoulders = 0.03f };
                // British service in his bones: straight-backed, even and precise, with the odd glance over his shoulder
                case "josiah": return new GaitStyle { knee = 0.95f, bounce = 0.6f, sway = 0.3f, twist = 0.5f, elbow = -0.1f, chest = -0.05f, scan = 0.1f, shoulders = 0.05f };
                // starting from nothing and in a hurry about it: brisk, driven, leaning into it, head down
                case "tama": return new GaitStyle { strideLen = 0.92f, stride = 1.05f, knee = 1.1f, bounce = 1.1f, sway = 0.6f, twist = 0.9f, arms = 1.1f, lean = 0.08f, chest = 0.03f, head = 0.04f, shoulders = -0.03f };
                // a veteran on a hunt: low and smooth, knees soft, head level and always turning
                case "ines": return new GaitStyle { strideLen = 1.1f, knee = 1.15f, bounce = 0.35f, sway = 0.3f, twist = 0.6f, arms = 0.8f, lean = 0.06f, chest = 0.02f, head = -0.05f, crouch = 0.06f, scan = 0.22f };
                // someone who has walked a very long way and is in no hurry: long, heavy, unhurried steps in his plate,
                // the hammer swinging like a walking staff, hood a little bowed, looking about at everything as he goes
                case "traveller": return new GaitStyle { strideLen = 1.12f, stride = 0.9f, knee = 0.8f, bounce = 0.45f, sway = 0.35f, twist = 0.45f, arms = 0.55f, lean = 0.03f, head = 0.06f, scan = 0.16f };
                // at ease and in no doubt: a long, level, upright stride with nothing to prove, shoulders square under the
                // cape, looking at whoever he passes
                case "augustus": return new GaitStyle { strideLen = 1.1f, stride = 0.95f, knee = 0.9f, bounce = 0.55f, sway = 0.35f, twist = 0.6f, arms = 0.75f, chest = -0.05f, head = -0.02f, scan = 0.12f, shoulders = 0.05f };
            }
            return null;
        }
        public static readonly GaitStyle Plain = new GaitStyle();
    }

    // The rigged Ascendant model and its procedural animation: a C# port of src/soldier.js. Any model with the
    // soldier's 19-bone skeleton (the soldier armour, Orion Mascar, Malia, Nico...) is driven by the same code.
    //
    // The poses are written in the browser version's (three.js, right-handed) space and converted when applied, so the
    // numbers below match soldier.js exactly and can be tuned side by side.
    public class SoldierRig
    {
        public static readonly string[] Bones = { "hips", "spine", "chest", "neck", "head", "clavL", "uarmL", "farmL", "handL", "thighL", "shinL", "footL", "clavR", "uarmR", "farmR", "handR", "thighR", "shinR", "footR" };
        public static readonly Dictionary<string, float> MoveDur = new Dictionary<string, float> { { "flip", 0.5f }, { "bj", 0.62f }, { "roll", 0.5f }, { "landHard", 0.55f }, { "landSoft", 0.2f } };
        public const float FLIP = 0.5f, BJ = 0.62f, ROLL = 0.5f, LAND_HARD = 0.55f, LAND_SOFT = 0.2f;

        static readonly Dictionary<string, int> CH = BuildChannels();
        static readonly int E0 = Bones.Length * 3;
        static readonly int HIPSY = E0, PIVDY = E0 + 1, PIVX = E0 + 2, PIVY = E0 + 3, PIVZ = E0 + 4;
        public static readonly int NCH = Bones.Length * 3 + 5;
        const float LEG = 0.368f;
        const float TAU = Mathf.PI * 2;

        static Dictionary<string, int> BuildChannels()
        {
            var d = new Dictionary<string, int>();
            for (int i = 0; i < Bones.Length; i++) { d[Bones[i] + ".x"] = i * 3; d[Bones[i] + ".y"] = i * 3 + 1; d[Bones[i] + ".z"] = i * 3 + 2; }
            int e0 = Bones.Length * 3;
            d["hipsY"] = e0; d["pivDY"] = e0 + 1; d["pivX"] = e0 + 2; d["pivY"] = e0 + 3; d["pivZ"] = e0 + 4;
            return d;
        }

        public static int Ch(string name)
        {
            if (!CH.TryGetValue(name, out int i)) { Debug.LogError("Unknown rig channel " + name); return 0; }
            return i;
        }

        // ---------------------------------------------------------------- the rig
        public GameObject group;     // the entity root: position and yaw
        public Transform pivot;      // whole-body rotations (flips, rolls, the spin)
        public Transform model;
        public Transform[] bones;
        public string weapon;
        public SkinnedMeshRenderer mesh;
        SkinnedMeshRenderer[] meshes;   // the full mesh and its low-poly copy, if the model has one
        public Transform weaponR, weaponL;
        public GaitStyle style;      // how this character walks (null: the plain walk)
        Vector3 hipsRest;
        int[] hold;

        // animation state (soldier.js's rig.st)
        float lx, lz, ly, lyaw, yawRate, spd, vy, phase, seed, air, slide, glideW, combatW, blk, actT, lastAtk, cross;
        bool started;
        int combo;
        SoldierActs.Act act;
        readonly float[] C = new float[NCH], T = new float[NCH], Q = new float[NCH];

        public SoldierRig(GameObject modelInstance, string weapon, Color accent, Color? energy, Color? tint, string[] hold = null)
        {
            group = new GameObject(modelInstance.name);
            pivot = new GameObject("pivot").transform;
            pivot.SetParent(group.transform, false);
            pivot.localPosition = new Vector3(0, 1, 0);
            model = modelInstance.transform;
            model.SetParent(pivot, false);
            model.localPosition = new Vector3(0, -1, 0);
            var map = new Dictionary<string, Transform>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (!map.ContainsKey(t.name)) map[t.name] = t;
            bones = new Transform[Bones.Length];
            for (int i = 0; i < Bones.Length; i++)
            {
                if (!map.TryGetValue(Bones[i], out bones[i])) { Debug.LogError(modelInstance.name + " has no bone " + Bones[i]); bones[i] = new GameObject(Bones[i]).transform; }
                bones[i].localRotation = Quaternion.identity;
            }
            hipsRest = bones[0].localPosition;
            mesh = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
            meshes = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            this.weapon = weapon;
            seed = Random.value * 100;
            phase = Random.value * TAU;
            if (hold != null) { this.hold = new int[hold.Length]; for (int i = 0; i < hold.Length; i++) this.hold[i] = System.Array.IndexOf(Bones, hold[i]); }
            foreach (var m in meshes)
            {
                var mpb = new MaterialPropertyBlock();
                m.GetPropertyBlock(mpb);
                if (energy.HasValue) mpb.SetColor("_EmissionColor", energy.Value * 2.4f);
                if (tint.HasValue) mpb.SetColor("_Color", tint.Value);
                m.SetPropertyBlock(mpb);
            }
            if (weapon != "none")
            {
                weaponR = Weapons.Make(weapon, accent);
                if (weaponR) weaponR.SetParent(Bone("handR"), false);
                if (weapon == "daggers" || weapon == "twinblades")
                {
                    weaponL = Weapons.Make(weapon, accent);
                    weaponL.SetParent(Bone("handL"), false);
                }
            }
        }

        public Transform Bone(string n) => bones[System.Array.IndexOf(Bones, n)];

        public void SetEnergy(Color c)
        {
            foreach (var m in meshes)
            {
                var mpb = new MaterialPropertyBlock();
                m.GetPropertyBlock(mpb);
                mpb.SetColor("_EmissionColor", c * 2.4f);
                m.SetPropertyBlock(mpb);
            }
        }

        // ---------------------------------------------------------------- helpers (as soldier.js)
        static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
        static float Ss(float a, float b, float v) { float t = Clamp((v - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
        static float EaseIO(float t) => t < 0.5f ? 2 * t * t : 1 - (-2 * t + 2) * (-2 * t + 2) / 2;
        static float WrapA(float a) { a = (a + Mathf.PI) % TAU; if (a < 0) a += TAU; return a - Mathf.PI; }
        static float Sin(float x) => Mathf.Sin(x);
        static float Cos(float x) => Mathf.Cos(x);

        static void S(float[] p, string ch, float v, float w = 1) { p[CH[ch]] += v * w; }
        // bone name to its first channel, without building strings each frame
        static readonly Dictionary<string, int> BONE = BuildBones();
        static readonly Dictionary<string, int> PAIR = BuildPairs();
        static Dictionary<string, int> BuildBones() { var d = new Dictionary<string, int>(); for (int i = 0; i < Bones.Length; i++) d[Bones[i]] = i * 3; return d; }
        static Dictionary<string, int> BuildPairs() { var d = new Dictionary<string, int>(); foreach (var b in Bones) if (b.EndsWith("L")) d[b.Substring(0, b.Length - 1)] = System.Array.IndexOf(Bones, b) * 3; return d; }
        static void R(float[] p, string b, float x, float y, float z, float w = 1) { int i = BONE[b]; p[i] += x * w; p[i + 1] += y * w; p[i + 2] += z * w; }
        static void Ri(float[] p, int i, float x, float y, float z, float w) { p[i] += x * w; p[i + 1] += y * w; p[i + 2] += z * w; }
        // mirrored pair given for the LEFT side (right negates y and z); a bone's R twin sits 7 bones after its L in Bones
        static void M(float[] p, string b, float x, float y, float z, float w = 1) { int l = PAIR[b]; Ri(p, l, x, y, z, w); Ri(p, l + 21, x, -y, -z, w); }
        // keep both feet on the ground while the hips drop by h (two-bone leg, equal lengths)
        static void Crouch(float[] p, float h, float w = 1)
        {
            if (h <= 0 || w <= 0) return;
            float th = Mathf.Acos(Clamp((2 * LEG - h) / (2 * LEG), -1, 1));
            S(p, "hipsY", -h, w);
            S(p, "thighL.x", -th, w); S(p, "shinL.x", 2 * th, w); S(p, "footL.x", -th, w);
            S(p, "thighR.x", -th, w); S(p, "shinR.x", 2 * th, w); S(p, "footR.x", -th, w);
        }
        static void LerpInto(float[] T, float[] Q, float w)
        {
            if (w <= 0) return;
            if (w >= 1) { System.Array.Copy(Q, T, NCH); return; }
            for (int i = 0; i < NCH; i++) T[i] += (Q[i] - T[i]) * w;
        }

        // ---------------------------------------------------------------- poses
        static void PoseIdle(float[] p, float w, float t, float seed, string weapon)
        {
            Crouch(p, 0.035f, w);
            M(p, "thigh", 0, 0, 0.07f, w); M(p, "foot", 0, 0, -0.07f, w);
            S(p, "hips.z", 0.035f + 0.02f * Sin(t * 0.45f + seed), w);
            S(p, "chest.x", 0.03f * Sin(t * 1.7f), w); S(p, "chest.y", 0.06f, w); S(p, "chest.z", -0.03f, w);
            S(p, "neck.y", 0.32f * Sin(t * 0.29f + seed) * Sin(t * 0.11f + seed * 2), w); S(p, "head.x", 0.06f * Sin(t * 0.41f + seed), w);
            M(p, "uarm", 0.04f, 0, 0.13f, w); M(p, "farm", -0.32f, 0, 0, w);
            if (weapon == "blade") { R(p, "uarmR", -0.12f, 0, 0.02f, w); R(p, "farmR", -0.35f, 0, 0, w); }
            if (weapon == "greatsword") { R(p, "uarmR", -0.05f, 0, -0.1f, w); R(p, "farmR", -0.2f, 0, 0, w); R(p, "handR", 0.25f, 0, 0, w); }
            if (weapon == "staff") { R(p, "uarmR", -0.12f, 0, -0.18f, w); R(p, "farmR", -0.75f, -0.2f, 0, w); R(p, "handR", 0.85f, 0, 0, w); }
            if (weapon == "daggers") { M(p, "uarm", 0, 0, 0.08f, w); M(p, "farm", -0.15f, 0, 0, w); }
            if (weapon == "twinblades") { M(p, "uarm", 0, 0, 0.08f, w); M(p, "farm", -0.15f, 0, 0, w); M(p, "hand", -0.15f, 0, 0, w); }   // both blades low and forward
            if (weapon == "rifle")   // the rifle at low ready (RifleCarry), over the hanging arms set above
            {
                R(p, "uarmR", 0.642f - 0.04f, 0.669f, -0.264f + 0.13f, w); R(p, "farmR", -1.151f + 0.32f, 0, 0, w); R(p, "handR", -0.481f, 0.543f, -0.173f, w);
                R(p, "uarmL", -0.377f - 0.04f, -0.04f, -0.405f - 0.13f, w); R(p, "farmL", -0.421f + 0.32f, 0, 0, w); R(p, "handL", 0.415f, 0.092f, 0.115f, w);
            }
            if (weapon == "scythe") { R(p, "uarmR", -0.04f, 0, 0.1f, w); R(p, "farmR", 0.22f, 0, 0, w); S(p, "chest.y", -0.06f, w); }
        }
        // Darius's rifle, both hands on it. The angles were solved against his skeleton: at low ready the grip at his
        // right hip, the muzzle down and across to his left, the scope up, the left hand on the front of the receiver
        // and the stock clear of his arm; shouldered, the butt in the pocket of his right shoulder, the bore level at
        // whatever he faces, the left hand on the handguard, his chest turned right as a right-handed rifleman's.
        static void RifleCarry(float[] p, float w, float bob)
        {
            R(p, "uarmR", 0.642f + bob, 0.669f, -0.264f, w); R(p, "farmR", -1.151f, 0, 0, w); R(p, "handR", -0.481f, 0.543f, -0.173f, w);
            R(p, "uarmL", -0.377f + bob, -0.04f, -0.405f, w); R(p, "farmL", -0.421f, 0, 0, w); R(p, "handL", 0.415f, 0.092f, 0.115f, w);
        }
        static void RifleAim(float[] p, float w)
        {
            R(p, "uarmR", -0.929f, 0.766f, 0.6f, w); R(p, "farmR", -1.311f, 0, 0, w); R(p, "handR", 0.253f, 0.013f, -0.444f, w);
            R(p, "uarmL", -1.514f, 0.086f, -0.231f, w); R(p, "farmL", -0.05f, 0, 0, w); R(p, "handL", 0.202f, 0.063f, 0.11f, w);
        }

        static void PoseCombat(float[] p, float w, float t, string weapon)
        {
            if (weapon == "rifle")
            {
                Crouch(p, 0.14f, w);
                R(p, "thighL", -0.28f, 0, 0.1f, w); R(p, "thighR", 0.22f, 0, -0.1f, w); R(p, "footR", -0.15f, 0, 0, w);
                S(p, "spine.x", 0.10f, w); S(p, "chest.x", 0.06f, w); S(p, "chest.y", -0.35f, w); S(p, "neck.y", 0.3f, w); S(p, "head.x", 0.05f, w); S(p, "hips.y", -0.1f, w);
                S(p, "hipsY", 0.012f * Sin(t * 5), w);
                RifleAim(p, w);
                return;
            }
            Crouch(p, 0.14f, w);
            R(p, "thighL", -0.28f, 0, 0.1f, w); R(p, "thighR", 0.22f, 0, -0.1f, w); R(p, "footR", -0.15f, 0, 0, w);
            S(p, "spine.x", 0.15f, w); S(p, "chest.y", 0.3f, w); S(p, "neck.y", -0.3f, w); S(p, "hips.y", 0.1f, w);
            S(p, "hipsY", 0.012f * Sin(t * 5), w);
            if (weapon == "staff") { R(p, "uarmR", -0.6f, 0, -0.1f, w); R(p, "farmR", -0.85f, 0, 0, w); R(p, "handR", 1.4f, 0, 0, w); R(p, "uarmL", -0.75f, 0, 0.3f, w); R(p, "farmL", -1.3f, 0, 0, w); }
            else if (weapon == "gun") { R(p, "uarmR", -1.3f, -0.3f, 0.12f, w); R(p, "farmR", -0.3f, 0, 0, w); S(p, "neck.y", -0.15f, w); }
            else if (weapon == "scythe") { R(p, "uarmR", -0.4f, 0, -0.15f, w); R(p, "farmR", -0.35f, 0, 0, w); R(p, "handR", 0.35f, 0, 0, w); }
            else if (weapon == "twinblades") { R(p, "uarmR", -0.7f, 0, -0.25f, w); R(p, "farmR", -1.3f, 0, 0, w); R(p, "uarmL", -0.5f, 0, 0.3f, w); R(p, "farmL", -1.65f, 0, 0, w); M(p, "hand", -0.6f, 0, 0, w); }   // both blades up
            else { R(p, "uarmR", -0.7f, 0, -0.25f, w); R(p, "farmR", -1.3f, 0, 0, w); R(p, "uarmL", -0.5f, 0, 0.3f, w); R(p, "farmL", -1.65f, 0, 0, w); }
        }
        static void GaitLeg(float[] p, string s, float ph, float A, float B, float Bmin, float bas, float w)
        {
            bool L = s == "L";
            float sn = Sin(ph), knee = Bmin + B * Mathf.Pow(Mathf.Max(0, Cos(ph + 0.55f)), 1.3f);
            R(p, L ? "thighL" : "thighR", -A * sn - bas, 0, 0, w);
            R(p, L ? "shinL" : "shinR", knee, 0, 0, w);
            R(p, L ? "footL" : "footR", 0.35f * Mathf.Max(0, -sn) * (A > 0.6f ? 1 : 0.4f) - 0.1f * knee * 0.3f, 0, 0, w);
        }
        // Walking, running and sprinting, grounded and weighty (Dark Souls / RuneScape / Warframe rather than the old
        // arms-back "ninja" sprint): a moderate lean that grows with speed, the hips and shoulders counter-turning, the
        // free arm swinging against the legs (relaxed at a walk, pumping with bent elbows at a sprint), and the weapon
        // carried the way it would be: a sword low at the side, a greatsword, staff or scythe braced and heavy, a rifle
        // at low ready in both hands.
        static void PoseGait(float[] p, float w, float ph, float k, string weapon, GaitStyle st, float t)
        {
            st = st ?? GaitStyle.Plain;
            float run = Clamp(k, 0, 1), spr = Clamp(k - 1, 0, 1);
            float walk = 1 - 0.6f * run;   // how much of the character's walking manner survives at this speed
            bool heavy = weapon == "greatsword" || weapon == "staff" || weapon == "scythe";
            float A = 0.40f + 0.36f * run + 0.14f * spr, B = 0.52f + 0.85f * run + 0.3f * spr, Bmin = 0.06f + 0.18f * run + 0.04f * spr;
            if (heavy) { A *= 0.92f; B *= 0.95f; }
            A *= 1 + (st.stride - 1) * walk; B *= 1 + (st.knee - 1) * walk; Bmin *= 1 + (st.knee - 1) * walk;
            float bas = 0.05f * run + 0.08f * spr, lean = 0.05f + 0.11f * run + 0.13f * spr + (heavy ? 0.03f : 0) + st.lean * walk;
            float sL = Sin(ph), cL = Cos(ph);
            if (st.crouch > 0) Crouch(p, st.crouch * walk, w);   // a low prowl
            GaitLeg(p, "L", ph, A, B, Bmin, bas, w); GaitLeg(p, "R", ph + Mathf.PI, A, B, Bmin, bas, w);
            if (st.narrow != 0) { M(p, "thigh", 0, 0, -st.narrow * walk, w); M(p, "foot", 0, 0, st.narrow * walk, w); }   // feet toward the midline
            // weight: the body drops onto each step and rises between them, heavier with a big weapon
            float bob = (0.022f - 0.06f * run - 0.008f * spr) * Cos(2 * ph) * (heavy ? 1.15f : 1) * (1 + (st.bounce - 1) * walk);
            S(p, "hipsY", bob - 0.02f * run - 0.03f * spr, w);
            float tw = 1 + (st.twist - 1) * walk;
            S(p, "hips.y", -0.12f * sL * (1 - 0.3f * spr) * tw, w); S(p, "chest.y", 0.20f * sL * (1 - 0.35f * spr) * tw, w);
            // the pelvis dips toward the swinging leg and the spine takes it back out, so the shoulders stay level
            // (it used to dip toward the standing leg and carry the whole torso with it: a waddle)
            float roll = -0.035f * cL * (1 - run * 0.7f) * (1 + (st.sway - 1) * walk);
            S(p, "hips.z", roll, w); S(p, "spine.z", -roll * 0.9f, w);
            S(p, "spine.x", lean * 0.55f, w); S(p, "chest.x", lean * 0.45f + st.chest * walk, w); S(p, "neck.x", -lean * 0.65f - st.chest * 0.6f * walk, w); S(p, "head.x", -lean * 0.35f + st.head * walk, w);
            M(p, "clav", 0, st.shoulders * walk, -0.04f * run, w);   // shoulders settle a little at speed; drawn back (+y, as the bullet jump) or rolled forward
            if (st.scan > 0) S(p, "neck.y", st.scan * Sin(t * 0.55f) * Sin(t * 0.23f + 1.3f) * (1 - run), w);   // looking about

            // the free (left) arm: swings opposite the left leg; elbows bend more the faster you go
            float swing = (0.26f + 0.40f * run + 0.16f * spr) * (heavy ? 0.6f : 1) * (1 + (st.arms - 1) * walk);
            float elbow = 0.28f + 0.75f * run + 0.45f * spr + st.elbow * walk;
            void FreeArm(bool left, float s, float zOut)
            {
                R(p, left ? "uarmL" : "uarmR", swing * s, 0, zOut + (left ? 0.04f : -0.04f) * run, w);
                R(p, left ? "farmL" : "farmR", -elbow - 0.22f * Mathf.Max(0, -s) * run, 0, 0, w);   // the forearm comes up as the arm swings forward
                R(p, left ? "handL" : "handR", 0.1f * run, 0, 0, w);
            }

            switch (weapon)
            {
                case "scythe":   // the scythe trailed in the right hand, blade low behind; the left arm swings
                    FreeArm(true, sL, 0.1f);
                    R(p, "uarmR", -0.08f * sL * (1 - run) - 0.22f * run, 0, -0.05f, w); R(p, "farmR", 0.12f - 0.35f * run, 0, 0, w); R(p, "handR", 0.2f * run, 0, 0, w);
                    break;
                case "greatsword":   // carried low and across, braced: little swing on either side
                case "staff":
                    FreeArm(true, sL, 0.1f);
                    R(p, "uarmR", -0.18f - 0.18f * run - 0.04f * sL, 0, -0.12f, w);
                    R(p, "farmR", -0.55f - 0.25f * run, weapon == "staff" ? -0.15f : 0, 0, w);
                    R(p, "handR", weapon == "staff" ? 0.6f : 0.35f + 0.1f * run, 0, 0, w);
                    break;
                case "rifle":   // Darius's rifle at low ready across the body, both hands on it, riding with the stride
                    RifleCarry(p, w, 0.03f * sL);
                    break;
                case "gun":   // rifle at low ready, both hands on it, barely moving with the stride
                    R(p, "uarmR", -0.45f - 0.1f * run + 0.03f * sL, -0.15f, -0.08f, w); R(p, "farmR", -1.15f, 0, 0, w); R(p, "handR", 0.15f, 0, 0, w);
                    R(p, "uarmL", -0.55f - 0.1f * run - 0.03f * sL, 0.25f, 0.18f, w); R(p, "farmL", -1.35f, 0, 0, w);
                    S(p, "chest.y", 0.12f, w);
                    break;
                case "daggers":   // a blade in each hand, both arms swinging close, blades back along the forearms
                    FreeArm(true, sL, 0.08f); FreeArm(false, -sL, -0.08f);
                    break;
                case "none":
                    FreeArm(true, sL, 0.1f); FreeArm(false, -sL, -0.1f);
                    break;
                case "twinblades":   // a blade in each hand, arms a little out and swinging short, wrists turned so the blades trail back
                    foreach (bool lf in new[] { true, false })
                    {
                        float sg = lf ? sL : -sL;
                        R(p, lf ? "uarmL" : "uarmR", swing * 0.45f * sg, 0, (lf ? 0.2f : -0.2f) + (lf ? 0.04f : -0.04f) * run, w);
                        R(p, lf ? "farmL" : "farmR", -0.35f - 0.45f * run - 0.25f * spr, 0, 0, w);
                        R(p, lf ? "handL" : "handR", 2.3f + 0.25f * run + 0.25f * spr, 0, 0, w);   // the blades clear the legs by ~18 cm at any speed
                    }
                    break;
                default:   // a sword or sabre held low at the side, point back and down; a shorter swing on that side
                    FreeArm(true, sL, 0.1f);
                    R(p, "uarmR", -swing * 0.55f * sL - 0.05f * run, 0, -0.1f - 0.04f * run, w);
                    R(p, "farmR", -0.35f - 0.45f * run - 0.25f * spr, 0, 0, w);
                    R(p, "handR", 1.57f + 0.45f * run + 0.25f * spr, 0, 0, w);   // wrist turned against the elbow so the blade points back and down at any speed
                    break;
            }
        }
        static void PoseAir(float[] p, float w, float vy, float spd)
        {
            float rise = Ss(-5, 4, vy);
            R(p, "thighL", -0.95f * rise - 0.3f * (1 - rise), 0, 0.05f, w); R(p, "shinL", 1.55f * rise + 0.55f * (1 - rise), 0, 0, w);
            R(p, "thighR", -0.3f * rise - 0.55f * (1 - rise), 0, -0.05f, w); R(p, "shinR", 0.8f * rise + 1.0f * (1 - rise), 0, 0, w);
            M(p, "foot", 0.3f, 0, 0, w);
            M(p, "uarm", -0.45f * rise - 0.15f * (1 - rise), 0, 0.4f * rise + 0.85f * (1 - rise), w); M(p, "farm", -0.7f * rise - 0.35f * (1 - rise), 0, 0, w);
            S(p, "spine.x", 0.1f + 0.25f * Ss(10, 16, spd), w); S(p, "neck.x", -0.15f, w);
        }
        static void PoseSlide(float[] p, float w, float t)
        {
            S(p, "pivDY", -0.62f, w); S(p, "pivX", -0.12f, w);
            R(p, "thighL", -1.4f, 0, 0.05f, w); R(p, "shinL", 0.12f, 0, 0, w); R(p, "footL", 0.35f, 0, 0, w);
            R(p, "thighR", -0.95f, 0.2f, -0.55f, w); R(p, "shinR", 2.3f, 0, 0, w); R(p, "footR", 0.4f, 0, 0, w);
            S(p, "spine.x", 0.28f, w); S(p, "chest.y", 0.32f, w); S(p, "neck.x", -0.32f, w); S(p, "neck.y", -0.25f, w);
            R(p, "uarmL", 0.45f, 0, 0.75f, w); R(p, "farmL", -0.15f, 0, 0, w);
            R(p, "uarmR", -0.8f, 0, -0.3f, w); R(p, "farmR", -0.85f, 0, 0, w);
            S(p, "hipsY", 0.008f * Sin(t * 40), w);
        }
        static void PoseTuck(float[] p, float w)
        {
            M(p, "thigh", -1.75f, 0, 0.12f, w); M(p, "shin", 2.35f, 0, 0, w); M(p, "foot", 0.3f, 0, 0, w);
            S(p, "spine.x", 0.55f, w); S(p, "chest.x", 0.2f, w); S(p, "neck.x", 0.35f, w);
            M(p, "uarm", -0.75f, 0, 0.3f, w); M(p, "farm", -1.4f, 0, 0, w);
        }
        static void PoseBulletJump(float[] p, float w)
        {
            M(p, "thigh", 0.12f, 0, 0.04f, w); M(p, "shin", 0.18f, 0, 0, w); M(p, "foot", 0.55f, 0, 0, w);
            M(p, "uarm", 0.4f, 0, 0.22f, w); M(p, "farm", -0.1f, 0, 0, w); M(p, "clav", 0, 0.1f, 0, w);
            S(p, "spine.x", -0.05f, w); S(p, "neck.x", -0.75f, w); S(p, "head.x", -0.2f, w);
        }
        static void PoseGlide(float[] p, float w, float t)
        {
            S(p, "pivX", 0.55f, w);
            M(p, "uarm", -0.25f, 0, 1.3f + 0.05f * Sin(t * 3), w); M(p, "farm", -0.2f, 0, 0, w);
            R(p, "thighL", 0.25f, 0, 0.08f, w); R(p, "shinL", 0.45f, 0, 0, w); R(p, "thighR", 0.05f, 0, -0.08f, w); R(p, "shinR", 0.85f, 0, 0, w); M(p, "foot", 0.45f, 0, 0, w);
            S(p, "neck.x", -0.55f, w);
        }
        static void PoseHeroLand(float[] p, float w)
        {
            S(p, "pivDY", -0.5f, w); S(p, "pivX", 0.25f, w);
            R(p, "thighL", -1.45f, 0, 0.12f, w); R(p, "shinL", 1.75f, 0, 0, w); R(p, "footL", -0.25f, 0, 0, w);
            R(p, "thighR", 0.15f, 0, -0.12f, w); R(p, "shinR", 1.3f, 0, 0, w); R(p, "footR", 0.6f, 0, 0, w);
            R(p, "uarmR", -0.55f, 0, -0.1f, w); R(p, "farmR", -0.15f, 0, 0, w);
            R(p, "uarmL", 0.75f, 0, 0.7f, w); R(p, "farmL", -0.45f, 0, 0, w);
            S(p, "spine.x", 0.35f, w); S(p, "neck.x", -0.4f, w);
        }
        static void PoseDance(float[] p, float t)
        {
            float b = Mathf.Abs(Sin(t * 4));
            Crouch(p, 0.04f + 0.1f * b);
            S(p, "hips.z", 0.12f * Sin(t * 4)); S(p, "chest.y", 0.35f * Sin(t * 4)); S(p, "neck.x", -0.15f * b);
            R(p, "uarmL", -0.3f, 0, 2.2f + 0.45f * Sin(t * 8)); R(p, "farmL", -0.7f + 0.5f * Sin(t * 8), 0, 0);
            R(p, "uarmR", -0.3f, 0, -2.2f - 0.45f * Sin(t * 8 + 1)); R(p, "farmR", -0.7f + 0.5f * Sin(t * 8 + 1), 0, 0);
        }
        static void PoseDead(float[] p)
        {
            M(p, "uarm", 0, 0, 0.6f); M(p, "farm", -0.4f, 0, 0); S(p, "neck.y", 0.6f); M(p, "thigh", -0.15f, 0, 0.12f); M(p, "shin", 0.4f, 0, 0);
        }

        // three.js Euler (order XYZ, right-handed) to a Unity rotation (left-handed, X mirrored)
        public static Quaternion FromThree(float x, float y, float z)
        {
            float c1 = Mathf.Cos(x / 2), c2 = Mathf.Cos(y / 2), c3 = Mathf.Cos(z / 2);
            float s1 = Mathf.Sin(x / 2), s2 = Mathf.Sin(y / 2), s3 = Mathf.Sin(z / 2);
            float qx = s1 * c2 * c3 + c1 * s2 * s3;
            float qy = c1 * s2 * c3 - s1 * c2 * s3;
            float qz = c1 * c2 * s3 + s1 * s2 * c3;
            float qw = c1 * c2 * c3 - s1 * s2 * s3;
            return new Quaternion(qx, -qy, -qz, qw);
        }

        // ---------------------------------------------------------------- per frame (animSoldier)
        public void Animate(RigInput e, float dt, float t, bool visible = true)
        {
            var p = e.pos;
            float yaw3 = -e.yaw; // the browser version's yaw (its world is the mirror image of this one)
            if (!started) { started = true; lx = p.x; lz = p.z; ly = p.y; lyaw = yaw3; }
            float id = Mathf.Max(dt, 1e-4f);
            float raw = Mathf.Sqrt((p.x - lx) * (p.x - lx) + (p.z - lz) * (p.z - lz)) / id; if (raw > 70) raw = spd; // teleports don't count
            float vyRaw = (p.y - ly) / id; if (Mathf.Abs(vyRaw) > 60) vyRaw = 0;
            lx = p.x; lz = p.z; ly = p.y;
            spd += (raw - spd) * (1 - Mathf.Exp(-dt * 12));
            vy += ((e.vy ?? vyRaw) - vy) * (1 - Mathf.Exp(-dt * 15));
            float dyaw = WrapA(yaw3 - lyaw); lyaw = yaw3;
            yawRate += (dyaw / id - yawRate) * (1 - Mathf.Exp(-dt * 8));
            // a new attack / ability / emote
            if (e.atk > lastAtk + 0.04f)
            {
                string name = null;
                if (e.actHint != null && SoldierActs.Hints.TryGetValue(e.actHint, out var h)) name = h;
                e.actHint = null;
                if (name == null)
                {
                    if (!SoldierActs.Combos.TryGetValue(weapon, out var c)) c = SoldierActs.Combos["none"];
                    if (actT > 1.1f) combo = 0;
                    name = c[combo % c.Length]; combo++;
                }
                act = SoldierActs.Get(name); actT = 0;
            }
            lastAtk = e.atk;
            actT += dt;
            bool grounded = p.y - e.gy <= 0.02f;
            if (!visible) return;

            System.Array.Clear(T, 0, NCH);
            float k = 16;
            bool dead = e.dead;
            if (dead) { PoseDead(T); k = 6; act = null; }
            else if (e.danceT > 0) { PoseDance(T, t); k = 14; }
            else
            {
                // ---- locomotion
                float gk = Ss(2.4f, 4.6f, spd) + Ss(10.5f, 13, spd);
                float stride = (1.45f + 1.25f * Clamp(gk, 0, 1) + 0.95f * Clamp(gk - 1, 0, 1)) * (style != null ? 1 + (style.strideLen - 1) * (1 - 0.6f * Clamp(gk, 0, 1)) : 1);
                if (grounded && !(e.slideT >= 0)) phase += dt * spd / stride * TAU * e.slow;
                float wMove = Ss(0.25f, 1.1f, spd);
                combatW += ((e.combat ? 1 : 0) - combatW) * (1 - Mathf.Exp(-dt * 6));
                if (wMove < 1) { float wi = 1 - wMove; PoseIdle(T, wi * (1 - combatW), t, seed, weapon); PoseCombat(T, wi * combatW, t, weapon); }
                if (wMove > 0) PoseGait(T, wMove, phase, gk, weapon, style, t);
                // ---- airborne
                air += ((grounded ? 0 : 1) - air) * (1 - Mathf.Exp(-dt * (grounded ? 22 : 12)));
                if (air > 0.01f) { System.Array.Clear(Q, 0, NCH); PoseAir(Q, 1, vy, spd); LerpInto(T, Q, air); }
                // ---- slide
                bool sliding = grounded && e.slideT >= 0;
                slide += ((sliding ? 1 : 0) - slide) * (1 - Mathf.Exp(-dt * (sliding ? 18 : 10)));
                if (slide > 0.01f) { System.Array.Clear(Q, 0, NCH); PoseSlide(Q, 1, t); LerpInto(T, Q, slide); }
                // ---- aim glide
                glideW += ((e.glide ? 1 : 0) - glideW) * (1 - Mathf.Exp(-dt * 8));
                if (glideW > 0.01f) { System.Array.Clear(Q, 0, NCH); PoseGlide(Q, 1, t); LerpInto(T, Q, glideW); }
                // ---- landings
                if (e.landT > 0)
                {
                    if (e.landHard) { float u = e.landT / LAND_HARD, w = u < 0.65f ? 1 : 1 - Ss(0.65f, 1, u); System.Array.Clear(Q, 0, NCH); PoseHeroLand(Q, 1); LerpInto(T, Q, w); k = 24; }
                    else { float u = e.landT / LAND_SOFT; Crouch(T, 0.24f * (1 - u)); }
                }
                // ---- bullet jump, flip, roll
                if (e.bjT > 0) { float u = Clamp(e.bjT / BJ, 0, 1); System.Array.Clear(Q, 0, NCH); PoseBulletJump(Q, 1); LerpInto(T, Q, 1 - Ss(0.8f, 1, u)); k = 26; }
                if (e.flipT > 0) { float u = Clamp(e.flipT / FLIP, 0, 1); System.Array.Clear(Q, 0, NCH); PoseTuck(Q, 1); LerpInto(T, Q, Sin(Mathf.PI * u)); k = 28; }
                if (e.rollT > 0) { float u = Clamp(e.rollT / ROLL, 0, 1); System.Array.Clear(Q, 0, NCH); PoseTuck(Q, 1); S(Q, "pivDY", -0.45f * Sin(Mathf.PI * u)); LerpInto(T, Q, Mathf.Min(1, Sin(Mathf.PI * u) * 1.6f)); k = 30; }
                // ---- blocking: weapon raised across the body, off hand up
                blk += ((e.block ? 1 : 0) - blk) * (1 - Mathf.Exp(-dt * (e.block ? 20 : 10)));
                if (blk > 0.01f)
                {
                    float w = blk;
                    O("uarmR.x", -1.1f, w); O("uarmR.z", 0.35f, w); O("farmR.x", -1.5f, w); O("handR.x", 0.3f, w);
                    O("uarmL.x", -1.0f, w); O("uarmL.z", -0.3f, w); O("farmL.x", -1.8f, w); O("chest.y", 0.15f, w);
                    k = Mathf.Max(k, 22);
                }
                // ---- arms folded across the chest (deputies on duty); fades out if they move, block or fight
                bool gesturing = e.gesture != null && e.gestureT > 0 && e.gestureT < e.gesture.dur;
                bool folding = (e.crossArms || gesturing) && !e.block && !e.combat && wMove < 0.5f && grounded;
                cross += ((folding ? 1 : 0) - cross) * (1 - Mathf.Exp(-dt * 6));
                if (cross > 0.01f) { PoseCrossArms(cross); k = Mathf.Max(k, 12); }
                // ---- a title gesture: keyframes over the folded arms, which it leaves and returns to
                if (gesturing && folding) { e.gesture.Apply(T, e.gestureT); k = Mathf.Max(k, 24); }
                // ---- a Remnant winding up a blow: both arms drawn back overhead
                if (e.windK > 0.001f) { O("uarmR.x", -2.6f, e.windK); O("uarmL.x", -2.6f, e.windK); O("farmR.x", -0.4f, e.windK); O("farmL.x", -0.4f, e.windK); O("spine.x", -0.15f, e.windK); k = Mathf.Max(k, 18); }
                // ---- act overlay (only its own channels)
                if (act != null)
                {
                    float u = actT / act.dur;
                    if (u >= 1) act = null;
                    else
                    {
                        float w = Mathf.Min(1, u / 0.08f) * (u > 0.85f ? (1 - u) / 0.15f : 1);
                        for (int i = 0; i < act.ch.Length; i++) { int ci = act.ch[i]; T[ci] += (SoldierActs.Kf(u, act.keys[i]) - T[ci]) * w; }
                        k = Mathf.Max(k, 26);
                    }
                }
                // lean into turns
                T[PIVZ] += Clamp(-yawRate * spd * 0.011f, -0.38f, 0.38f) * (grounded ? 1 : 0.4f) * (1 - slide * 0.6f);
            }
            // ---- smooth toward the target
            float a = 1 - Mathf.Exp(-dt * k);
            C[PIVX] = T[PIVX] + WrapA(C[PIVX] - T[PIVX]); // never unwind a full turn backwards
            C[PIVY] = T[PIVY] + WrapA(C[PIVY] - T[PIVY]);
            for (int i = 0; i < NCH; i++) C[i] += (T[i] - C[i]) * a;
            // direct (unsmoothed) whole-body rotations
            if (!dead)
            {
                if (e.flipT > 0) C[PIVX] = TAU * EaseIO(Clamp(e.flipT / FLIP, 0, 1));
                if (e.rollT > 0) C[PIVX] = TAU * EaseIO(Clamp(e.rollT / ROLL, 0, 1));
                if (e.bjT > 0)
                {
                    float u = Clamp(e.bjT / BJ, 0, 1);
                    C[PIVX] = 1.35f * Ss(0, 0.2f, u) * (1 - 0.55f * Ss(0.7f, 1, u));
                    C[PIVY] = TAU * EaseIO(Ss(0.05f, 0.85f, u));
                }
                if (act != null && act.name == "spin") C[PIVY] = T[PIVY];
            }
            // ---- apply
            // weapons are put away while the arms are folded (a gesture says when its weapon is out); they come and
            // go quickly in scale, materialising rather than popping
            bool armed = e.gesture != null && e.gestureT > 0 && e.gestureT < e.gesture.dur && !dead ? e.gesture.Shows(e.gestureT) : cross < 0.5f;
            armK = Mathf.MoveTowards(armK, armed ? 1 : 0, dt / 0.22f);
            ShowWeapon(weaponR, ref weaponRScale);
            ShowWeapon(weaponL, ref weaponLScale);
            if (hold != null && cross < 0.5f) foreach (int i in hold) if (i >= 0) C[i * 3] = C[i * 3 + 1] = C[i * 3 + 2] = 0;
            for (int i = 0; i < bones.Length; i++) bones[i].localRotation = FromThree(C[i * 3], C[i * 3 + 1], C[i * 3 + 2]);
            bones[0].localPosition = new Vector3(hipsRest.x, hipsRest.y + C[HIPSY], hipsRest.z);
            pivot.localPosition = new Vector3(0, 1 + C[PIVDY], 0);
            pivot.localRotation = FromThree(C[PIVX], C[PIVY], C[PIVZ]);
        }

        // Arms folded across the chest: upper arms hang a little forward, rotated inward so the bent forearms
        // lie across the body, right forearm over the left. (three.js space like the other poses; tune here.)
        public static float CrossUpX = -0.30f, CrossUpZ = 0.10f, CrossTwist = -1.15f, CrossElbow = -1.95f;
        // per model (TitleGestures.CrossFor): its own numbers, and channels set outright on top of them
        public float crossUpX = CrossUpX, crossUpZ = CrossUpZ, crossTwist = CrossTwist, crossElbow = CrossElbow;
        public Dictionary<string, float> crossExtra;
        void PoseCrossArms(float w)
        {
            float CrossUpX = crossUpX, CrossUpZ = crossUpZ, CrossTwist = crossTwist, CrossElbow = crossElbow;
            O("clavL.x", 0, w); O("clavL.y", 0.05f, w); O("clavL.z", 0, w);
            O("clavR.x", 0, w); O("clavR.y", -0.05f, w); O("clavR.z", 0, w);
            O("uarmL.x", CrossUpX + 0.05f, w); O("uarmL.y", CrossTwist, w); O("uarmL.z", CrossUpZ, w);
            O("uarmR.x", CrossUpX - 0.05f, w); O("uarmR.y", -CrossTwist, w); O("uarmR.z", -CrossUpZ, w);
            O("farmL.x", CrossElbow, w); O("farmL.y", 0, w); O("farmL.z", 0, w);
            O("farmR.x", CrossElbow + 0.12f, w); O("farmR.y", 0, w); O("farmR.z", 0, w);
            O("handL.x", 0.1f, w); O("handL.y", 0, w); O("handL.z", 0.15f, w);
            O("handR.x", 0.1f, w); O("handR.y", 0, w); O("handR.z", -0.15f, w);
            O("chest.x", -0.03f, w); O("chest.y", 0, w); O("chest.z", 0, w); O("hips.z", 0, w);
            if (crossExtra != null) foreach (var kv in crossExtra) O(kv.Key, kv.Value, w);
        }

        float armK = 1; Vector3 weaponRScale, weaponLScale;
        void ShowWeapon(Transform w, ref Vector3 baseScale)
        {
            if (!w) return;
            if (baseScale == Vector3.zero) baseScale = w.localScale;
            bool on = armK > 0.01f;
            if (w.gameObject.activeSelf != on) w.gameObject.SetActive(on);
            float s = armK * armK * (3 - 2 * armK);
            w.localScale = baseScale * s;
        }

        // override a channel toward v by weight w
        void O(string ch, float v, float w) { int ci = CH[ch]; T[ci] += (v - T[ci]) * w; }
    }
}
