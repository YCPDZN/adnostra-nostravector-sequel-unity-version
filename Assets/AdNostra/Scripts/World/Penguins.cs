using System.Collections.Generic;
using UnityEngine;

namespace AdNostra
{
    // Antarctica's penguins (Antarctica.cs builds the continent; this is its wildlife).
    //
    // Three kinds, each built once as shaped, vertex-coloured meshes shared by every bird of that kind:
    //   Emperor   tall (1.1 m), slate-grey back, white front with a pale yellow breast, orange ear patches, a long
    //             curved beak with an orange-pink stripe, black feet. The colony by the Ice Shelf Landing.
    //   Adelie    small (0.65 m), black and white, white eye rings, a short beak, pink feet. Busier: they toboggan.
    //             A group on the shelf, a few round the cliff edge, some swimming (porpoising) off the Landing, and a
    //             handful who have moved into Fort Hawthorne, one of them on the Imperia's fallen banner.
    //   Chick     an emperor chick: grey fluff, a black cap and a white face, staying close to the colony.
    // Each bird has a body, a head on its neck, two flippers and its feet, posed every frame: they stand about, look
    // round, preen, stretch and flap, call with their heads thrown back, sleep standing up, waddle, toboggan on their
    // bellies, edge closer to see what you are, and scatter if you run at them or fight near them. Walk up to one and
    // press E to give it a pat (Game.Systems.cs). Only the birds near the camera are drawn and moved.
    public partial class World
    {
        // the Ascendant, for the penguins (Game sets these every frame)
        public Vector3 watcher; public float watcherSpeed; public bool watcherFighting;

        enum PKind { Emperor, Adelie, Chick }
        enum PAct { Stand, Look, Preen, Stretch, Call, Sleep, Walk, Flee, Curious, Gaze, Happy, Sit, Swim }

        class PShape { public Mesh body, head, flipper, feet; public Vector3 neck, shoulder; public float walk, thick; }

        class Penguin
        {
            public PKind kind; public PShape shape;
            public Transform root, body, head, flipL, flipR;
            public Vector3 pos, tgt, home; public float rx, rz;           // where it lives: an ellipse round home
            public float yaw, ph, size;
            public PAct act; public float actT, actLen, step;
            public bool slide, sitter;
            public float headYaw, headPitch, bodyPitch, roll, lift, flip;   // the pose, eased toward what the act wants
            public float hy, hp;                                            // the act's head targets
            public Vector3 swimC; public float swimR, swimA, swimDir;        // a swimmer's loop in the sea
        }

        readonly List<Penguin> penguins = new List<Penguin>();
        Material penguinMat; bool penguinsShown = true;

        static readonly Color P_BLACK = new Color(0.05f, 0.055f, 0.07f), P_SLATE = new Color(0.17f, 0.2f, 0.25f), P_WHITE = new Color(0.95f, 0.95f, 0.93f);
        static readonly Color P_YELLOW = new Color(1f, 0.88f, 0.52f), P_ORANGE = new Color(1f, 0.6f, 0.1f), P_PINK = new Color(0.95f, 0.5f, 0.38f);

        // ---------------------------------------------------------------- shapes
        // a mesh made of shaped pieces, coloured by vertex
        class PBuild
        {
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); readonly List<Color> c = new List<Color>(); readonly List<int> t = new List<int>();

            // an ellipsoid at o with radii r, turned by q, coloured by the direction d on the unit sphere (+z the front)
            public void Ellipsoid(Vector3 o, Vector3 r, Quaternion q, System.Func<Vector3, Color> col, int lon = 14, int lat = 9)
            {
                int s = v.Count;
                for (int y = 0; y <= lat; y++)
                    for (int x = 0; x <= lon; x++)
                    {
                        float th = y / (float)lat * Mathf.PI, ph = x / (float)lon * Mathf.PI * 2;
                        var d = new Vector3(Mathf.Sin(th) * Mathf.Sin(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Cos(ph));
                        v.Add(o + q * Vector3.Scale(d, r));
                        n.Add((q * new Vector3(d.x / r.x, d.y / r.y, d.z / r.z)).normalized);
                        c.Add(col(d));
                    }
                Grid(s, lon, lat);
            }

            // a surface of revolution round y through the profile (radius, height), squashed front to back by zs, then
            // turned by q and moved to o; coloured by the direction round (+z the front) and the height up the profile
            public void Lathe(Vector2[] prof, float zs, System.Func<Vector3, float, Color> col, Vector3 o, Quaternion q, int seg = 18)
            {
                int s = v.Count;
                for (int i = 0; i < prof.Length; i++)
                {
                    var a = prof[Mathf.Max(0, i - 1)]; var b = prof[Mathf.Min(prof.Length - 1, i + 1)];
                    float dr = b.x - a.x, dy = b.y - a.y;   // the profile's slope here
                    for (int x = 0; x <= seg; x++)
                    {
                        float ph = x / (float)seg * Mathf.PI * 2;
                        var d = new Vector3(Mathf.Sin(ph), 0, Mathf.Cos(ph));
                        v.Add(o + q * new Vector3(d.x * prof[i].x, prof[i].y, d.z * prof[i].x * zs));
                        n.Add((q * new Vector3(d.x * dy, -dr, d.z * dy / zs)).normalized);
                        c.Add(col(d, prof[i].y));
                    }
                }
                Grid(s, seg, prof.Length - 1);
            }

            void Grid(int s, int cols, int rows)
            {
                for (int y = 0; y < rows; y++)
                    for (int x = 0; x < cols; x++)
                    {
                        int a = s + y * (cols + 1) + x, b = a + cols + 1;
                        Tri(a, b, a + 1); Tri(a + 1, b, b + 1);
                    }
            }

            // a triangle, wound to face along its normals (Unity: clockwise seen from the front)
            void Tri(int i, int j, int k)
            {
                var f = Vector3.Cross(v[j] - v[i], v[k] - v[i]);
                if (f.sqrMagnitude < 1e-14f) return;   // collapsed at a pole
                if (Vector3.Dot(f, n[i] + n[j] + n[k]) < 0) { int x = j; j = k; k = x; }
                t.Add(i); t.Add(j); t.Add(k);
            }

            public Mesh Build(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds();
                return m;
            }
        }

        static float SS(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));
        static Color Fluff(Vector3 d, Color c) { float k = Mathf.PerlinNoise(d.x * 9 + 3, d.y * 9 + d.z * 5); return c * (0.88f + 0.2f * k); }

        PShape Emperor()
        {
            var S = new PShape { neck = new Vector3(0, 0.86f, 0), shoulder = new Vector3(0.222f, 0.7f, -0.02f), walk = 0.42f, thick = 0.21f };
            var b = new PBuild();
            b.Lathe(new[] { new Vector2(0, 0.04f), new Vector2(0.1f, 0.045f), new Vector2(0.18f, 0.09f), new Vector2(0.235f, 0.18f), new Vector2(0.26f, 0.3f), new Vector2(0.258f, 0.42f),
                            new Vector2(0.235f, 0.55f), new Vector2(0.19f, 0.68f), new Vector2(0.14f, 0.79f), new Vector2(0.115f, 0.86f), new Vector2(0.1f, 0.9f), new Vector2(0, 0.93f) }, 0.82f,
                (d, y) =>
                {
                    var back = Color.Lerp(P_SLATE, P_BLACK, SS(-0.4f, 0.02f, d.z) + SS(0.7f, 0.84f, y));            // slate back, black down its edges and up the neck
                    var front = Color.Lerp(P_WHITE, P_YELLOW, SS(0.6f, 0.74f, y));                                  // the pale yellow breast
                    float w = SS(0.02f, 0.3f, d.z) * (1 - SS(0.8f, 0.86f, y));
                    return Color.Lerp(back, front, w);
                }, Vector3.zero, Quaternion.identity, 20);
            // a stub of a tail behind
            b.Ellipsoid(new Vector3(0, 0.08f, -0.2f), new Vector3(0.07f, 0.03f, 0.08f), Quaternion.Euler(-20, 0, 0), d => P_BLACK, 8, 5);
            S.body = b.Build("emperor penguin body");

            b = new PBuild();   // the head, round its neck
            b.Ellipsoid(new Vector3(0, 0.1f, 0.03f), new Vector3(0.1f, 0.105f, 0.125f), Quaternion.identity, d =>
            {
                float ear = SS(0.5f, 0.75f, Mathf.Abs(d.x)) * SS(0.3f, -0.1f, d.y) * SS(0.45f, 0.1f, d.z);
                return Color.Lerp(P_BLACK, Color.Lerp(P_ORANGE, P_YELLOW, SS(-0.2f, -0.7f, d.y)), ear);
            });
            b.Lathe(new[] { new Vector2(0.028f, 0), new Vector2(0.025f, 0.05f), new Vector2(0.017f, 0.11f), new Vector2(0.006f, 0.155f), new Vector2(0, 0.165f) }, 1,
                (d, h) => d.z > 0.25f && h > 0.015f && h < 0.13f ? P_PINK : P_BLACK, new Vector3(0, 0.09f, 0.12f), Quaternion.Euler(100, 0, 0), 10);
            S.head = b.Build("emperor penguin head");

            b = new PBuild();   // a flipper (the right one; the left is its mirror), hanging from the shoulder
            b.Ellipsoid(new Vector3(0.01f, -0.2f, 0), new Vector3(0.022f, 0.22f, 0.07f), Quaternion.Euler(0, 0, 4), d => d.x > 0.1f ? Color.Lerp(P_SLATE, P_BLACK, 0.5f) : P_WHITE, 10, 8);
            S.flipper = b.Build("emperor penguin flipper");

            b = new PBuild();
            foreach (float x in new[] { -0.075f, 0.075f }) b.Ellipsoid(new Vector3(x, 0.018f, 0.08f), new Vector3(0.05f, 0.02f, 0.085f), Quaternion.Euler(0, x * 120, 0), d => new Color(0.1f, 0.1f, 0.11f), 8, 5);
            S.feet = b.Build("emperor penguin feet");
            return S;
        }

        PShape Adelie()
        {
            var S = new PShape { neck = new Vector3(0, 0.5f, 0), shoulder = new Vector3(0.148f, 0.42f, 0), walk = 0.62f, thick = 0.14f };
            var b = new PBuild();
            b.Lathe(new[] { new Vector2(0, 0.03f), new Vector2(0.08f, 0.035f), new Vector2(0.135f, 0.08f), new Vector2(0.165f, 0.16f), new Vector2(0.172f, 0.25f),
                            new Vector2(0.16f, 0.35f), new Vector2(0.13f, 0.44f), new Vector2(0.1f, 0.5f), new Vector2(0.085f, 0.54f), new Vector2(0, 0.56f) }, 0.85f,
                (d, y) => Color.Lerp(P_BLACK, P_WHITE, SS(0.02f, 0.28f, d.z) * (1 - SS(0.45f, 0.5f, y))), Vector3.zero, Quaternion.identity, 18);
            b.Ellipsoid(new Vector3(0, 0.06f, -0.13f), new Vector3(0.05f, 0.025f, 0.07f), Quaternion.Euler(-25, 0, 0), d => P_BLACK, 8, 5);
            S.body = b.Build("adelie penguin body");

            b = new PBuild();
            b.Ellipsoid(new Vector3(0, 0.075f, 0.015f), new Vector3(0.072f, 0.078f, 0.085f), Quaternion.identity, d => P_BLACK);
            foreach (float s in new[] { -1f, 1f })
            {   // the white eye rings, and the eyes in them
                b.Ellipsoid(new Vector3(s * 0.055f, 0.09f, 0.05f), new Vector3(0.016f, 0.019f, 0.019f), Quaternion.Euler(0, s * 35, 0), d => P_WHITE, 8, 6);
                b.Ellipsoid(new Vector3(s * 0.068f, 0.09f, 0.058f), new Vector3(0.006f, 0.009f, 0.009f), Quaternion.Euler(0, s * 35, 0), d => new Color(0.02f, 0.02f, 0.02f), 6, 4);
            }
            b.Lathe(new[] { new Vector2(0.022f, 0), new Vector2(0.018f, 0.03f), new Vector2(0.01f, 0.055f), new Vector2(0, 0.07f) }, 1,
                (d, h) => d.z > 0.2f && h < 0.025f ? new Color(0.6f, 0.22f, 0.18f) : P_BLACK, new Vector3(0, 0.068f, 0.075f), Quaternion.Euler(98, 0, 0), 8);
            S.head = b.Build("adelie penguin head");

            b = new PBuild();
            b.Ellipsoid(new Vector3(0.006f, -0.13f, 0), new Vector3(0.016f, 0.14f, 0.048f), Quaternion.Euler(0, 0, 4), d => d.x > 0.1f ? P_BLACK : P_WHITE, 10, 8);
            S.flipper = b.Build("adelie penguin flipper");

            b = new PBuild();
            foreach (float x in new[] { -0.05f, 0.05f }) b.Ellipsoid(new Vector3(x, 0.015f, 0.055f), new Vector3(0.035f, 0.015f, 0.06f), Quaternion.Euler(0, x * 160, 0), d => new Color(0.92f, 0.62f, 0.6f), 8, 5);
            S.feet = b.Build("adelie penguin feet");
            return S;
        }

        PShape Chick()
        {
            var S = new PShape { neck = new Vector3(0, 0.4f, 0), shoulder = new Vector3(0.15f, 0.33f, 0), walk = 0.32f, thick = 0.16f };
            var grey = new Color(0.64f, 0.64f, 0.66f);
            var b = new PBuild();
            b.Lathe(new[] { new Vector2(0, 0.03f), new Vector2(0.09f, 0.035f), new Vector2(0.15f, 0.1f), new Vector2(0.175f, 0.2f), new Vector2(0.17f, 0.3f),
                            new Vector2(0.14f, 0.38f), new Vector2(0.1f, 0.43f), new Vector2(0, 0.45f) }, 0.92f,
                (d, y) => Fluff(d + Vector3.up * y * 3, grey), Vector3.zero, Quaternion.identity, 16);
            S.body = b.Build("emperor chick body");

            b = new PBuild();
            b.Ellipsoid(new Vector3(0, 0.075f, 0.01f), new Vector3(0.08f, 0.08f, 0.082f), Quaternion.identity, d => d.z > -0.15f && d.y < 0.4f ? P_WHITE : P_BLACK);   // a black cap and a white face
            foreach (float s in new[] { -1f, 1f }) b.Ellipsoid(new Vector3(s * 0.032f, 0.085f, 0.077f), new Vector3(0.01f, 0.011f, 0.008f), Quaternion.identity, d => new Color(0.02f, 0.02f, 0.02f), 6, 4);
            b.Lathe(new[] { new Vector2(0.014f, 0), new Vector2(0.01f, 0.025f), new Vector2(0, 0.045f) }, 1, (d, h) => P_BLACK, new Vector3(0, 0.06f, 0.075f), Quaternion.Euler(100, 0, 0), 8);
            S.head = b.Build("emperor chick head");

            b = new PBuild();
            b.Ellipsoid(new Vector3(0.005f, -0.08f, 0), new Vector3(0.016f, 0.09f, 0.04f), Quaternion.Euler(0, 0, 4), d => grey * 0.9f, 8, 6);
            S.flipper = b.Build("emperor chick flipper");

            b = new PBuild();
            foreach (float x in new[] { -0.05f, 0.05f }) b.Ellipsoid(new Vector3(x, 0.015f, 0.05f), new Vector3(0.032f, 0.014f, 0.05f), Quaternion.identity, d => new Color(0.18f, 0.18f, 0.19f), 8, 5);
            S.feet = b.Build("emperor chick feet");
            return S;
        }

        // ---------------------------------------------------------------- the birds
        Penguin AddPenguin(PKind kind, PShape S, Vector3 home, float rx, float rz)
        {
            var p = new Penguin { kind = kind, shape = S, home = home, rx = rx, rz = rz, ph = Random.Range(0, 10f), yaw = Random.Range(0, Mathf.PI * 2) };
            p.size = (kind == PKind.Emperor ? Random.Range(0.92f, 1.06f) : Random.Range(0.9f, 1.08f)) * 1.15f;   // a little larger than life, to read at a distance
            p.pos = p.tgt = HomeSpot(p);
            p.root = new GameObject(kind + " penguin").transform; p.root.SetParent(root, false);
            p.root.localScale = Vector3.one * p.size;
            MeshKit.Part(p.root, S.feet, penguinMat, Vector3.zero, Vector3.one);
            p.body = new GameObject("body").transform; p.body.SetParent(p.root, false);
            MeshKit.Part(p.body, S.body, penguinMat, Vector3.zero, Vector3.one);
            p.head = MeshKit.Part(p.body, S.head, penguinMat, S.neck, Vector3.one).transform;
            p.flipR = MeshKit.Part(p.body, S.flipper, penguinMat, S.shoulder, Vector3.one).transform;
            p.flipL = MeshKit.Part(p.body, S.flipper, penguinMat, new Vector3(-S.shoulder.x, S.shoulder.y, S.shoulder.z), new Vector3(-1, 1, 1)).transform;
            p.actT = Random.Range(0, 4f); p.actLen = 0;
            penguins.Add(p);
            return p;
        }

        Vector3 HomeSpot(Penguin p)
        {
            float a = Random.Range(0, Mathf.PI * 2), r = Mathf.Sqrt(Random.value);
            return p.home + new Vector3(Mathf.Sin(a) * p.rx * r, 0, Mathf.Cos(a) * p.rz * r);
        }

        void Penguins()
        {
            penguinMat = Mats.Solid(Color.white, 0, 0.5f, true);
            var emp = Emperor(); var ade = Adelie(); var chick = Chick();
            // the emperor colony on the shelf by the Landing, their chicks among them
            for (int i = 0; i < 26; i++) AddPenguin(PKind.Emperor, emp, COLONY, 24, 12);
            for (int i = 0; i < 8; i++) AddPenguin(PKind.Chick, chick, COLONY + new Vector3(Random.Range(-6f, 6f), 0, Random.Range(-3f, 3f)), 12, 6);
            // Adelies: a crowd east of the station, and a line of them along the cliff edge to the west
            for (int i = 0; i < 16; i++) AddPenguin(PKind.Adelie, ade, new Vector3(75, 0, -5172), 17, 11);
            for (int i = 0; i < 10; i++) AddPenguin(PKind.Adelie, ade, new Vector3(-200, 0, ANT_SHORE - 10), 30, 5);
            // some out swimming off the Landing, porpoising as they go
            foreach (var (c, r) in new[] { (new Vector3(24, 0, ANT_SHORE + 95), 12f), (new Vector3(-26, 0, ANT_SHORE + 90), 11f) })
                for (int i = 0; i < 5; i++)
                {
                    var p = AddPenguin(PKind.Adelie, ade, c, 0, 0);
                    p.act = PAct.Swim; p.swimC = c; p.swimR = r + Random.Range(-2f, 2f); p.swimA = i * 0.35f + Random.Range(0, 0.15f); p.swimDir = r > 11.5f ? 1 : -1;
                }
            // and the ones who have moved into Fort Hawthorne: a few in the courtyard, and one on the fallen banner
            float gy = Mathf.Atan2(LANDING.x - FORT.x, LANDING.z - FORT.z) * Mathf.Rad2Deg; var fr = Quaternion.Euler(0, gy, 0);
            for (int i = 0; i < 4; i++) AddPenguin(PKind.Adelie, ade, FORT + fr * new Vector3(-8, 0, 2), 4, 4);
            var flag = FORT + fr * new Vector3(6, 0, -1);
            batch.Add(MeshKit.Box(), flag + new Vector3(0, 0.03f, 0), fr * Quaternion.Euler(0, 20, 0), new Vector3(1.7f, 0.05f, 2.8f), painted, new Color(0.48f, 0.06f, 0.08f));   // the old colours, in the snow
            batch.Add(MeshKit.Box(), flag + new Vector3(0, 0.06f, 0), fr * Quaternion.Euler(0, 20, 0), new Vector3(0.4f, 0.05f, 2.8f), painted, new Color(0.16f, 0.16f, 0.18f));
            batch.Add(MeshKit.Cylinder(0.05f, 0.05f, 3.4f, 6), flag + fr * new Vector3(-1.6f, 0.06f, 0.4f), fr * Quaternion.Euler(90, 20, 0), Vector3.one, metal, new Color(0.24f, 0.24f, 0.26f));
            var sit = AddPenguin(PKind.Adelie, ade, flag, 0, 0);
            sit.sitter = true; sit.act = PAct.Sit; sit.pos = sit.tgt = flag; sit.yaw = gy * Mathf.Deg2Rad;
        }

        // ---------------------------------------------------------------- what they do
        void Begin(Penguin p, PAct a, float len)
        {
            p.act = a; p.actT = 0; p.actLen = len;
            switch (a)
            {
                case PAct.Look: p.hy = Random.Range(-70f, 70f); p.hp = Random.Range(-15f, 12f); break;
                case PAct.Preen: p.hy = Random.value < 0.5f ? -75 : 75; p.hp = 50; break;
                case PAct.Sleep: p.hy = 0; p.hp = 38; break;
                default: p.hy = 0; p.hp = 0; break;
            }
        }

        void Choose(Penguin p)
        {
            float w = Flat(watcher - p.pos);
            if (South(watcher) && w < 14 && w > 3.2f && watcherSpeed < 1.5f && !watcherFighting && Random.value < 0.12f)
            {   // curious: come and see what you are
                Begin(p, PAct.Curious, 12);
                var away = p.pos - watcher; away.y = 0;
                p.tgt = watcher + (away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward) * Random.Range(2.2f, 3f);
                return;
            }
            float r = Random.value;
            if (r < 0.34f)
            {   // off somewhere else in the colony, on foot or (some way off, for an Adelie) on its belly
                Begin(p, PAct.Walk, 30);
                p.tgt = HomeSpot(p);
                p.slide = p.kind != PKind.Chick && Flat(p.tgt - p.pos) > 9 && Random.value < (p.kind == PKind.Adelie ? 0.45f : 0.2f);
            }
            else if (r < 0.58f) Begin(p, PAct.Look, Random.Range(1.5f, 4f));
            else if (r < 0.68f) Begin(p, PAct.Preen, Random.Range(2f, 4.5f));
            else if (r < 0.76f) Begin(p, PAct.Stretch, Random.Range(1.2f, 2f));
            else if (r < 0.84f && p.kind != PKind.Chick) Begin(p, PAct.Call, 2.6f);
            else if (r < 0.9f) Begin(p, PAct.Sleep, Random.Range(6f, 14f));
            else Begin(p, PAct.Stand, Random.Range(1.5f, 5f));
        }

        // walk (or slide) toward tgt; true once there
        bool Travel(Penguin p, float speed, float dt)
        {
            var d = p.tgt - p.pos; d.y = 0;
            float m = d.magnitude;
            if (m < 0.25f) return true;
            var step = d / m * Mathf.Min(m, speed * dt);
            p.pos += step;
            Blockers.Resolve(ref p.pos, 0.22f * p.size);
            if (p.pos.z > ANT_SHORE - 1.5f) p.pos.z = ANT_SHORE - 1.5f;   // not over the cliff
            float want = Mathf.Atan2(d.x, d.z);
            p.yaw = Mathf.LerpAngle(p.yaw * Mathf.Rad2Deg, want * Mathf.Rad2Deg, 1 - Mathf.Exp(-dt * 6)) * Mathf.Deg2Rad;
            p.step += dt * speed / p.shape.walk * Mathf.PI * 2 * (p.slide ? 0.8f : 1.9f);
            return false;
        }

        void UpdatePenguins(Vector3 cam, float t, float dt)
        {
            if (penguins.Count == 0) return;
            bool here = South(cam);
            if (!here)
            {   // up north: put them all away once, then nothing to do
                if (penguinsShown) foreach (var p in penguins) p.root.gameObject.SetActive(false);
                penguinsShown = false;
                return;
            }
            penguinsShown = true;
            foreach (var p in penguins)
            {
                bool near = here && Flat(cam - p.pos) < 140;
                if (p.root.gameObject.activeSelf != near) p.root.gameObject.SetActive(near);
                if (!near || dt <= 0) continue;
                if (p.act == PAct.Swim) { Swim(p, t, dt); continue; }

                // pose targets: (body pitch, roll, lift, flipper angle, head yaw, head pitch)
                float bp = 0, rl = 0, lf = 0, fl = 8, hy = p.hy, hp = p.hp;
                bool moving = false;
                float w = Flat(watcher - p.pos);
                bool spooked = South(watcher) && !p.sitter && p.act != PAct.Happy && p.act != PAct.Flee
                               && (w < 0.7f * p.size || (w < 1.15f * p.size && watcherSpeed > 4) || (w < 4.5f && watcherSpeed > 11) || (watcherFighting && w < 9));   // underfoot, barged into, sprinted at (you run at 9 m/s, sprint at 14.5), or a fight nearby
                if (spooked)
                {   // scatter, away from you (and back toward home, not out over the ice)
                    Begin(p, PAct.Flee, 6);
                    var away = p.pos - watcher; away.y = 0; if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
                    p.tgt = p.pos + away.normalized * Random.Range(6f, 11f) + new Vector3(Random.Range(-2f, 2f), 0, Random.Range(-2f, 2f));
                    var off = p.tgt - p.home; float lim = Mathf.Max(p.rx, p.rz) * 1.6f + 4;
                    if (off.magnitude > lim) p.tgt = p.home + off.normalized * lim;
                    p.slide = p.kind != PKind.Chick && Random.value < (p.kind == PKind.Adelie ? 0.6f : 0.3f);
                }
                p.actT += dt;
                switch (p.act)
                {
                    case PAct.Walk:
                    case PAct.Flee:
                    case PAct.Curious:
                        float sp = p.shape.walk * (p.act == PAct.Flee ? 2.1f : 1) * (p.slide ? (p.kind == PKind.Adelie ? 3.4f : 2.6f) : 1);
                        if (Travel(p, sp, dt) || p.actT > p.actLen)
                        {
                            p.slide = false;
                            if (p.act == PAct.Curious && w < 5) Begin(p, PAct.Gaze, Random.Range(3f, 6f));
                            else Begin(p, PAct.Stand, Random.Range(0.6f, 2.5f));
                        }
                        else moving = true;
                        break;
                    case PAct.Gaze:
                    {   // look you over, head cocked
                        float a = Mathf.DeltaAngle(p.yaw * Mathf.Rad2Deg, Mathf.Atan2(watcher.x - p.pos.x, watcher.z - p.pos.z) * Mathf.Rad2Deg);
                        if (Mathf.Abs(a) > 60) p.yaw += Mathf.Sign(a) * Mathf.Min(Mathf.Abs(a) - 60, 90 * dt) * Mathf.Deg2Rad;
                        hy = Mathf.Clamp(a, -70, 70); hp = -12 + Mathf.Sin(t * 1.3f + p.ph) * 8;
                        rl = Mathf.Sin(t * 0.9f + p.ph) * 6;   // the cocked head reads as a lean
                        if (p.actT > p.actLen) Choose(p);
                        break;
                    }
                    case PAct.Preen: hy += Mathf.Sin(t * 11 + p.ph) * 6; hp += Mathf.Sin(t * 17 + p.ph) * 5; bp = 8; if (p.actT > p.actLen) Choose(p); break;
                    case PAct.Stretch: fl = 30 + 50 * Mathf.Abs(Mathf.Sin(p.actT * 13)); bp = -5; hp = -20; if (p.actT > p.actLen) Choose(p); break;
                    case PAct.Call:
                        if (p.kind == PKind.Emperor && p.actT < 1) { hp = 55; bp = 18; }       // an emperor bows, head to its chest...
                        else { hp = -70; bp = -6; fl = 22 + (p.kind == PKind.Adelie ? 20 * Mathf.Abs(Mathf.Sin(p.actT * 6)) : 0); }   // ...then throws it back and calls
                        if (p.actT > p.actLen) Choose(p);
                        break;
                    case PAct.Sleep: bp = 4; hp += Mathf.Sin(t * 0.7f + p.ph) * 2; fl = 4; if (p.actT > p.actLen) Choose(p); break;
                    case PAct.Happy:
                    {   // patted: flaps, bobs, a little hop
                        float a = Mathf.DeltaAngle(p.yaw * Mathf.Rad2Deg, Mathf.Atan2(watcher.x - p.pos.x, watcher.z - p.pos.z) * Mathf.Rad2Deg);
                        p.yaw += Mathf.Clamp(a, -200 * dt, 200 * dt) * Mathf.Deg2Rad;
                        fl = 25 + 55 * Mathf.Abs(Mathf.Sin(p.actT * 14)); hp = -35 + Mathf.Sin(p.actT * 9) * 20; bp = -4;
                        lf = p.sitter ? 0 : Mathf.Max(0, Mathf.Sin(p.actT * 7)) * 0.06f;
                        if (p.actT > p.actLen) { if (p.sitter) Begin(p, PAct.Sit, 0); else Choose(p); }
                        break;
                    }
                    case PAct.Sit:   // lying on its belly, head up, keeping watch over the colours
                        hy = Mathf.Sin(t * 0.4f + p.ph) * 50; hp = -55;
                        break;
                    default: if (p.actT > p.actLen) Choose(p); break;
                }

                if (p.sitter && p.act != PAct.Happy) { bp = 72; lf = p.shape.thick; fl = 12; }
                else if (moving && p.slide) { bp = 80; lf = p.shape.thick; fl = 70 + Mathf.Sin(p.step * 2) * 6; hy = 0; hp = -68; rl = Mathf.Sin(p.step) * 3; }   // tobogganing, pushing with its feet
                else if (moving)
                {   // the waddle: rolling side to side, flippers out for balance
                    rl = Mathf.Sin(p.step) * (p.kind == PKind.Chick ? 11 : 9);
                    lf = Mathf.Abs(Mathf.Sin(p.step)) * 0.025f;
                    fl = p.act == PAct.Flee ? 40 : 24; bp = p.act == PAct.Flee ? 10 : 5;
                    hy = 0; hp = -4 + Mathf.Sin(p.step * 2) * 3;
                }
                if (!moving && p.act != PAct.Sit && !p.sitter) bp += Mathf.Sin(t * 1.6f + p.ph) * 0.8f;   // breathing

                float k = 1 - Mathf.Exp(-dt * 7);
                p.bodyPitch = Mathf.Lerp(p.bodyPitch, bp, k); p.roll = Mathf.Lerp(p.roll, rl, 1 - Mathf.Exp(-dt * 14)); p.lift = Mathf.Lerp(p.lift, lf, k);
                p.flip = Mathf.Lerp(p.flip, fl, 1 - Mathf.Exp(-dt * 16)); p.headYaw = Mathf.Lerp(p.headYaw, hy, 1 - Mathf.Exp(-dt * 5)); p.headPitch = Mathf.Lerp(p.headPitch, hp, 1 - Mathf.Exp(-dt * 5));
                Pose(p);
            }
        }

        void Pose(Penguin p)
        {
            p.root.SetPositionAndRotation(p.pos + new Vector3(0, p.lift * p.size, 0), Quaternion.Euler(0, p.yaw * Mathf.Rad2Deg, 0));
            p.body.localRotation = Quaternion.Euler(p.bodyPitch, 0, p.roll);
            p.head.localRotation = Quaternion.Euler(p.headPitch, p.headYaw, 0);
            p.flipR.localRotation = Quaternion.Euler(0, 0, p.flip);
            p.flipL.localRotation = Quaternion.Euler(0, 0, -p.flip);   // (mirrored)
        }

        // a swimmer: round its loop just under the surface, leaping clear every few seconds
        void Swim(Penguin p, float t, float dt)
        {
            float sp = 3.4f;
            p.swimA += p.swimDir * sp / p.swimR * dt;
            var c = p.swimC + new Vector3(Mathf.Sin(p.swimA), 0, Mathf.Cos(p.swimA)) * p.swimR;
            p.yaw = Mathf.Atan2(Mathf.Cos(p.swimA), -Mathf.Sin(p.swimA)) + (p.swimDir < 0 ? Mathf.PI : 0);   // along the loop
            const float PERIOD = 2.6f, LEAP = 0.62f;
            float u = Mathf.Repeat(t + p.ph, PERIOD);
            float y, pitch;
            if (u < LEAP) { float s = u / LEAP; y = ANT_SEA_Y - 0.15f + Mathf.Sin(s * Mathf.PI) * 0.75f; pitch = 90 - Mathf.Cos(s * Mathf.PI) * 38; }   // porpoising
            else { y = ANT_SEA_Y - 0.45f; pitch = 90; }
            p.pos = new Vector3(c.x, y, c.z);
            p.bodyPitch = pitch; p.roll = Mathf.Sin(t * 3 + p.ph) * 6; p.lift = 0;
            p.flip = 60 + Mathf.Sin(t * 16 + p.ph) * 25; p.headPitch = -75; p.headYaw = 0;
            p.root.SetPositionAndRotation(p.pos, Quaternion.Euler(0, p.yaw * Mathf.Rad2Deg, 0));
            p.body.localRotation = Quaternion.Euler(p.bodyPitch, 0, p.roll);
            p.head.localRotation = Quaternion.Euler(p.headPitch, 0, 0);
            p.flipR.localRotation = Quaternion.Euler(0, 0, p.flip); p.flipL.localRotation = Quaternion.Euler(0, 0, -p.flip);
        }

        // ---------------------------------------------------------------- a pat (Game.Systems.cs)
        public int PenguinNear(Vector3 at, float r)
        {
            if (!South(at)) return -1;
            int best = -1; float bd = r;
            for (int i = 0; i < penguins.Count; i++)
            {
                var p = penguins[i]; if (p.act == PAct.Swim) continue;
                float d = Flat(p.pos - at) - 0.25f * p.size;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        static readonly string[] PAT_EMPEROR = { "The emperor penguin regards you with enormous dignity, then allows it.", "The emperor penguin leans into your hand and makes a long, low noise like a kazoo in a cathedral.", "The emperor penguin bows its head to its chest, then throws it back and trumpets. Half the colony answers.", "The emperor penguin is very warm under all that. It looks at you as if you've been told a secret." };
        static readonly string[] PAT_ADELIE = { "The penguin leans into your hand and makes a noise like a rusty hinge.", "The penguin flaps both flippers at you. It's either delighted or furious.", "The penguin looks at you, looks at your hand, and slaps it with a flipper. Fair.", "The penguin honks. Three more penguins honk back.", "The penguin tolerates this. Just about." };
        static readonly string[] PAT_CHICK = { "The chick is mostly fluff. Your hand sinks in up to the wrist.", "The chick peeps and tries to stand on your boot.", "The chick wobbles, sits down hard, and looks very pleased with itself." };

        public string PatPenguin(int i)
        {
            if (i < 0 || i >= penguins.Count) return null;
            var p = penguins[i];
            Begin(p, PAct.Happy, 2.2f);
            if (p.sitter) return "The penguin on Terra Imperia's fallen banner flaps at you and settles straight back down. It isn't moving. The colours are its now.";
            var lines = p.kind == PKind.Emperor ? PAT_EMPEROR : p.kind == PKind.Chick ? PAT_CHICK : PAT_ADELIE;
            return lines[Random.Range(0, lines.Length)];
        }
    }
}
