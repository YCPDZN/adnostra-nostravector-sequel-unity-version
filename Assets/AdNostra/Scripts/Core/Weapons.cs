using System.Collections.Generic;
using UnityEngine;

namespace AdNostra
{
    // The weapons held on the hand bones (soldier.js makeWeapon) and the Governor's scythe (main.js makeScythe).
    // Coordinates are the browser version's; P() and Tris() mirror them into Unity's space.
    public static class Weapons
    {
        static Vector3 P(float x, float y, float z) => new Vector3(-x, y, z);

        // mirror a list of three.js triangles into Unity (flip X, reverse each triangle's winding)
        static List<Vector3> Tris(List<Vector3> three)
        {
            var r = new List<Vector3>(three.Count);
            for (int i = 0; i + 2 < three.Count; i += 3)
            {
                Vector3 a = three[i], b = three[i + 1], c = three[i + 2];
                r.Add(new Vector3(-a.x, a.y, a.z)); r.Add(new Vector3(-c.x, c.y, c.z)); r.Add(new Vector3(-b.x, b.y, b.z));
            }
            return r;
        }

        static GameObject Box(Transform g, float w, float h, float d, Material m, float x, float y, float z)
        {
            return MeshKit.Part(g, MeshKit.Box(), m, P(x, y, z), new Vector3(w, h, d));
        }

        public static Transform Make(string kind, Color accent)
        {
            var g = new GameObject("weapon_" + kind).transform;
            g.localPosition = P(0, -0.105f, 0.03f); // the middle of the fist
            if (kind == "blade")
            {
                g.localRotation = SoldierRig.FromThree(1.22f, 0, 0);
                Box(g, 0.045f, 0.045f, 0.22f, Mats.Dark(), 0, 0, 0);
                Box(g, 0.06f, 0.16f, 0.035f, Mats.Armor(0x59626e), 0, 0, 0.12f);
                Box(g, 0.022f, 0.085f, 0.98f, Mats.Armor(0x8996a6), 0, 0.005f, 0.63f);
                Box(g, 0.026f, 0.014f, 0.98f, Mats.Glow(accent, 2.6f), 0, -0.045f, 0.63f);
            }
            else if (kind == "daggers")
            {
                g.localRotation = SoldierRig.FromThree(-0.28f, 0, 0);
                Box(g, 0.04f, 0.12f, 0.04f, Mats.Dark(), 0, 0, 0);
                Box(g, 0.02f, 0.46f, 0.06f, Mats.Armor(0x8996a6), 0, 0.29f, -0.02f);
                Box(g, 0.024f, 0.46f, 0.012f, Mats.Glow(accent, 2.8f), 0, 0.29f, -0.056f);
            }
            else if (kind == "staff")
            {
                MeshKit.Part(g, MeshKit.Cylinder(0.022f, 0.026f, 1.9f, 8), Mats.Dark(), P(0, 0.25f, 0), Vector3.one);
                foreach (float y in new[] { 0.85f, -0.55f }) Box(g, 0.06f, 0.08f, 0.06f, Mats.Armor(0x59626e), 0, y, 0);
                var orb = MeshKit.Part(g, MeshKit.Octahedron(), Mats.Glow(accent, 3), P(0, 1.32f, 0), Vector3.one * 0.11f, null, false);
                orb.name = "orb";
                orb.AddComponent<Spin>().speed = new Vector3(0, 170, 0);
            }
            else if (kind == "greatsword" || kind == "twinblades")
            {   // Orion's and Tama's energy sword; Ines Alvarez carries a pair of them, made for one hand each
                g.localRotation = SoldierRig.FromThree(1.32f, 0, 0);
                if (kind == "twinblades") g.localScale = Vector3.one * 0.62f;
                Material DARK = Mats.Dark(), FRAME = Mats.Armor(0x3a4048), STEEL = Mats.Armor(0x6d7682), GLOW = Mats.Glow(accent, 2.8f);
                Box(g, 0.042f, 0.042f, 0.26f, DARK, 0, 0, 0);
                for (int i = 0; i < 5; i++) Box(g, 0.048f, 0.048f, 0.012f, FRAME, 0, 0, -0.09f + i * 0.045f);
                Box(g, 0.06f, 0.07f, 0.06f, STEEL, 0, 0, -0.15f);
                Box(g, 0.075f, 0.2f, 0.07f, DARK, 0, 0, 0.15f);
                Box(g, 0.06f, 0.05f, 0.05f, FRAME, 0, 0.12f, 0.13f).transform.localRotation = SoldierRig.FromThree(0.5f, 0, 0);
                Box(g, 0.06f, 0.05f, 0.05f, FRAME, 0, -0.12f, 0.13f).transform.localRotation = SoldierRig.FromThree(-0.5f, 0, 0);
                Box(g, 0.078f, 0.12f, 0.012f, GLOW, 0, 0, 0.187f);
                Slab(g, new[] { -0.056f, 0.18f, 0.056f, 0.18f, 0.056f, 1.36f, -0.056f, 1.5f }, 0.026f, FRAME);
                Slab(g, new[] { -0.03f, 0.24f, 0.03f, 0.24f, 0.03f, 1.33f, -0.03f, 1.41f }, 0.034f, GLOW);
                Slab(g, new[] { -0.005f, 0.3f, 0.005f, 0.3f, 0.005f, 1.3f, -0.005f, 1.34f }, 0.038f, STEEL);
            }
            else if (kind == "sabre")
            {   // Malia's short energy blade: slim, straight, with a glowing edge and an angled tip
                g.localRotation = SoldierRig.FromThree(1.4f, 0, 0);
                Material DARK = Mats.Dark(), STEEL = Mats.Armor(0x7d8794), GLOW = Mats.Glow(accent, 2.8f);
                Box(g, 0.034f, 0.034f, 0.16f, DARK, 0, 0, 0);
                Box(g, 0.04f, 0.04f, 0.03f, STEEL, 0, 0, -0.095f);
                Box(g, 0.045f, 0.11f, 0.03f, DARK, 0, 0, 0.095f);
                Box(g, 0.048f, 0.06f, 0.008f, GLOW, 0, 0, 0.113f);
                Box(g, 0.012f, 0.042f, 0.56f, STEEL, 0, 0.004f, 0.39f);
                Box(g, 0.016f, 0.01f, 0.56f, GLOW, 0, -0.021f, 0.39f);
                Box(g, 0.012f, 0.042f, 0.09f, STEEL, 0, 0, 0.69f).transform.localRotation = SoldierRig.FromThree(-0.45f, 0, 0);
            }
            else if (kind == "gun")
            {   // Darius Ancin's rifle, gripped by its pistol grip, muzzle along the forearm's line
                g.localPosition = P(0, -0.09f, 0.035f);
                Material DARK = Mats.Dark(), FRAME = Mats.Armor(0x3a4048), STEEL = Mats.Armor(0x6d7682), GLOW = Mats.Glow(accent, 2.6f);
                Box(g, 0.035f, 0.09f, 0.05f, DARK, 0, 0, 0);
                Box(g, 0.06f, 0.34f, 0.085f, FRAME, 0, -0.12f, 0.065f);
                Box(g, 0.05f, 0.16f, 0.06f, DARK, 0, 0.1f, 0.055f);
                Box(g, 0.04f, 0.13f, 0.05f, STEEL, 0, -0.1f, 0.13f);
                Box(g, 0.05f, 0.16f, 0.07f, DARK, 0, -0.33f, 0.06f);
                MeshKit.Part(g, MeshKit.Cylinder(0.014f, 0.014f, 0.26f, 8), STEEL, P(0, -0.5f, 0.06f), Vector3.one);
                Box(g, 0.008f, 0.3f, 0.012f, GLOW, 0.032f, -0.15f, 0.065f);
                Box(g, 0.008f, 0.3f, 0.012f, GLOW, -0.032f, -0.15f, 0.065f);
                Box(g, 0.03f, 0.06f, 0.03f, FRAME, 0, -0.06f, 0.115f);
            }
            else if (kind == "rifle")
            {   // Darius Ancin's battle rifle, about 1.2 m from butt to muzzle: gripped as the old rifle (bore along the
                // forearm's line, so his title gesture still aims with it), with a full stock for the shoulder, a scope,
                // a magazine, a long handguard where his left hand goes, and a muzzle brake
                g.localPosition = P(0, -0.09f, 0.035f);
                Material DARK = Mats.Dark(), FRAME = Mats.Armor(0x3a4048), STEEL = Mats.Armor(0x6d7682), GLOW = Mats.Glow(accent, 2.6f);
                Box(g, 0.035f, 0.10f, 0.05f, DARK, 0, 0, 0);              // pistol grip
                Box(g, 0.065f, 0.40f, 0.09f, FRAME, 0, -0.10f, 0.075f);   // receiver
                Box(g, 0.05f, 0.24f, 0.095f, FRAME, 0, 0.24f, 0.065f);    // stock
                Box(g, 0.06f, 0.035f, 0.13f, DARK, 0, 0.375f, 0.055f);    // butt pad
                Box(g, 0.045f, 0.12f, 0.03f, DARK, 0, 0.20f, 0.125f);     // cheek riser
                Box(g, 0.06f, 0.28f, 0.075f, DARK, 0, -0.44f, 0.075f);    // handguard
                MeshKit.Part(g, MeshKit.Cylinder(0.016f, 0.016f, 0.22f, 8), STEEL, P(0, -0.69f, 0.08f), Vector3.one);   // barrel
                Box(g, 0.036f, 0.07f, 0.036f, FRAME, 0, -0.83f, 0.08f);   // muzzle brake
                Box(g, 0.04f, 0.075f, 0.17f, DARK, 0, -0.20f, -0.015f);   // magazine
                Box(g, 0.042f, 0.24f, 0.045f, DARK, 0, -0.12f, 0.155f);   // scope
                foreach (float y in new[] { -0.05f, -0.19f }) Box(g, 0.03f, 0.02f, 0.03f, STEEL, 0, y, 0.125f);   // its rings
                Box(g, 0.034f, 0.006f, 0.034f, GLOW, 0, -0.243f, 0.155f); // the lens
                foreach (float x in new[] { 0.034f, -0.034f }) Box(g, 0.008f, 0.36f, 0.012f, GLOW, x, -0.12f, 0.075f);
                foreach (float x in new[] { 0.031f, -0.031f }) Box(g, 0.008f, 0.24f, 0.012f, GLOW, x, -0.44f, 0.075f);
            }
            else
            {
                Object.Destroy(g.gameObject);
                return null;
            }
            MeshKit.Merge(g);
            return g;
        }

        // where a gun's shots leave it, in the weapon's own space
        public static Vector3 Muzzle(string kind) => kind == "rifle" ? P(0, -0.87f, 0.08f) : P(0, -0.68f, 0.06f);

        // a flat polygon in (y, z) with thickness th along x (the greatsword's blade)
        static void Slab(Transform g, float[] yz, float th, Material m)
        {
            int n = yz.Length / 2;
            var p = new List<Vector3>();
            Vector3 F(int i, float s) { i %= n; return new Vector3(s * th / 2, yz[i * 2], yz[i * 2 + 1]); }
            for (int i = 1; i < n - 1; i++)
            {
                p.Add(F(0, 1)); p.Add(F(i, 1)); p.Add(F(i + 1, 1));
                p.Add(F(0, -1)); p.Add(F(i + 1, -1)); p.Add(F(i, -1));
            }
            for (int i = 0; i < n; i++)
            {
                p.Add(F(i, 1)); p.Add(F(i, -1)); p.Add(F(i + 1, 1));
                p.Add(F(i + 1, 1)); p.Add(F(i, -1)); p.Add(F(i + 1, -1));
            }
            MeshKit.Part(g, MeshKit.FromTriangles(Tris(p), "slab"), m, Vector3.zero, Vector3.one);
        }

        // ---------------------------------------------------------------- Croxian Mascar's scythe
        // In the model's own units, fixed in his right fist (main.js makeScythe).
        public static Transform Scythe()
        {
            const float X = -0.19f, Z = 0.07f, TOP = 1.3f;
            var g = new GameObject("scythe").transform;
            Material metal = Mats.Solid(Mats.Hex(0x5b6169), 0.75f, 0.58f), blade = Mats.Solid(Mats.Hex(0x2b3038), 0.8f, 0.68f);
            Material dark = Mats.Solid(Mats.Hex(0x171b21), 0.5f, 0.4f), glow = Mats.Glow(0x3ee6ff, 2.4f);
            MeshKit.Part(g, MeshKit.Cylinder(0.0085f, 0.0085f, TOP - 0.05f, 10), metal, P(X, 0.05f + (TOP - 0.05f) / 2, Z), Vector3.one);
            MeshKit.Part(g, MeshKit.Cylinder(0.0085f, 0.001f, 0.05f, 10), metal, P(X, 0.025f, Z), Vector3.one);
            Box(g, 0.004f, 0.32f, 0.005f, glow, X - 0.0085f, 0.22f, Z);
            var ring = MeshKit.Cylinder(0.0115f, 0.0115f, 0.007f, 10);
            for (int i = 0; i < 9; i++) MeshKit.Part(g, ring, dark, P(X, 0.545f + i * 0.016f, Z), Vector3.one);
            // blade outline in (out, up) from its root: a sharp lower edge and a thicker spine, meeting at a drooping tip
            const int N = 28; const float TH = 0.006f;
            var lo = new Vector2[N + 1]; var up = new Vector2[N + 1];
            for (int i = 0; i <= N; i++)
            {
                float t = i / (float)N;
                lo[i] = Bez(new Vector2(0, -0.016f), new Vector2(0.1f, -0.004f), new Vector2(0.27f, -0.02f), new Vector2(0.4f, -0.135f), t);
                up[i] = Bez(new Vector2(0, 0.018f), new Vector2(0.13f, 0.055f), new Vector2(0.3f, 0.045f), new Vector2(0.4f, -0.135f), t);
            }
            var bp = new List<Vector3>();
            Vector3 L(int i) => new Vector3(-lo[i].x, lo[i].y, 0);
            Vector3 U(int i, float s) => new Vector3(-up[i].x, up[i].y, s * TH);
            void Tri(Vector3 a, Vector3 b, Vector3 c) { bp.Add(a); bp.Add(b); bp.Add(c); }
            for (int i = 0; i < N; i++)
            {
                Tri(L(i), U(i, 1), L(i + 1)); Tri(L(i + 1), U(i, 1), U(i + 1, 1));
                Tri(L(i), L(i + 1), U(i, -1)); Tri(L(i + 1), U(i + 1, -1), U(i, -1));
                Tri(U(i, 1), U(i, -1), U(i + 1, 1)); Tri(U(i + 1, 1), U(i, -1), U(i + 1, -1));
            }
            Tri(L(0), U(0, -1), U(0, 1));
            var bladeMesh = MeshKit.FromTriangles(Tris(bp), "scythe_blade");
            var lp = new List<Vector3>();
            const float A = 0.17f, B = 0.38f; const int I0 = 2, I1 = N - 2;
            Vector3 At(int i, float f, float s) { float x = lo[i].x + (up[i].x - lo[i].x) * f, y = lo[i].y + (up[i].y - lo[i].y) * f; return new Vector3(-x, y, s * (f * TH + 0.0012f)); }
            foreach (float s in new[] { 1f, -1f })
                for (int i = I0; i < I1; i++)
                {
                    lp.Add(At(i, A, s)); lp.Add(At(i, B, s)); lp.Add(At(i + 1, A, s));
                    lp.Add(At(i + 1, A, s)); lp.Add(At(i, B, s)); lp.Add(At(i + 1, B, s));
                }
            // the glowing line is seen from both sides: add each triangle both ways round
            var both = Tris(lp); int cnt = both.Count;
            for (int i = 0; i < cnt; i += 3) { both.Add(both[i]); both.Add(both[i + 2]); both.Add(both[i + 1]); }
            var lineMesh = MeshKit.FromTriangles(both, "scythe_line");
            var knuckle = MeshKit.Box();
            foreach (float y in new[] { 1.28f, 1.185f, 1.09f, 0.995f })
            {
                MeshKit.Part(g, knuckle, dark, P(X, y, Z), Vector3.one * 0.03f);
                MeshKit.Part(g, bladeMesh, blade, P(X - 0.012f, y, Z), Vector3.one);
                MeshKit.Part(g, lineMesh, glow, P(X - 0.012f, y, Z), Vector3.one, null, false);
            }
            Box(g, 0.022f, 0.014f, 0.022f, dark, X, TOP + 0.007f, Z);
            return g;
        }

        static Vector2 Bez(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float t)
        {
            float u = 1 - t;
            return u * u * u * a + 3 * u * u * t * b + 3 * u * t * t * c + t * t * t * d;
        }
    }
}
