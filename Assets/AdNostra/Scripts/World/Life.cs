using System.Collections.Generic;
using UnityEngine;

namespace AdNostra
{
    // The life of the savannah and the city (port of main.js WILDLIFE and CITY LIFE): giraffes, elephants, zebras and
    // gazelles in herds on the plains (zebras and gazelles bolt when you come close and spook their herd), vultures
    // circling the dangerous places, townsfolk in the plaza, the market and on the quay, and hover-cars on the sky lanes.
    public class Life
    {
        readonly World W;
        readonly Transform root;

        public Life(World w)
        {
            W = w;
            root = new GameObject("Life").transform;
            root.SetParent(w.root, false);
            SpawnAnimals();
            SpawnBirds();
            SpawnPeople();
            SpawnTraffic();
        }

        // ---------------------------------------------------------------- wildlife
        class Species { public string id; public float walk, run, flee, spread; public int h0, h1; }
        static readonly Species[] SPECIES =
        {
            new Species { id = "giraffe", walk = 1.5f, run = 6.5f, flee = 0, h0 = 3, h1 = 4, spread = 12 },
            new Species { id = "elephant", walk = 1.2f, run = 3.5f, flee = 0, h0 = 3, h1 = 4, spread = 10 },
            new Species { id = "zebra", walk = 1.4f, run = 8.5f, flee = 12, h0 = 5, h1 = 7, spread = 9 },
            new Species { id = "gazelle", walk = 1.2f, run = 10.5f, flee = 14, h0 = 6, h1 = 8, spread = 9 },
        };
        class Range { public float x0, x1, z0, z1; }
        static readonly Range WEST = new Range { x0 = -180, x1 = -100, z0 = 106, z1 = 286 }, EAST = new Range { x0 = 100, x1 = 180, z0 = 106, z1 = 286 };   // inside the plains (City.WEST_PLAINS)
        class Herd { public Range R; public Vector3 c, to; public float t; }
        class Rig { public Transform g, body, neck, head, tail; public Transform[] legs, ears, trunk; public float legLen, neckRest, neckGraze, bodyY; }
        class Animal { public Species S; public Rig rig; public Herd herd; public Vector3 pos, goal; public float yaw, speed, phase, seed, t, fleeT; public string state = "graze"; public Vector3 from; }
        readonly List<Herd> herds = new List<Herd>();
        readonly List<Animal> animals = new List<Animal>();

        static Material _giraffe, _zebra, _zebraLegs;
        static Material Coat(Color c, float smooth = 0.15f) => Mats.Solid(c, 0, smooth);
        static Material Dark => Coat(new Color(0.17f, 0.13f, 0.11f));

        static Material TexMat(Texture2D t) { var m = new Material(Mats.Lit); m.SetTexture("_MainTex", t); m.SetFloat("_Glossiness", 0.15f); return m; }

        // reticulated giraffe coat: a jittered grid of brown patches with cream gaps
        static Material GiraffeMat()
        {
            if (_giraffe) return _giraffe;
            const int N = 128, C = 6; var px = new Color32[N * N]; float cw = N / (float)C;
            var jit = new Vector2[C + 1, C + 1];
            for (int j = 0; j <= C; j++) for (int i = 0; i <= C; i++) jit[i, j] = new Vector2(i * cw + (i % C != 0 ? Random.Range(-0.25f, 0.25f) * cw : 0), j * cw + (j % C != 0 ? Random.Range(-0.25f, 0.25f) * cw : 0));
            var cols = new[] { new Color32(139, 83, 38, 255), new Color32(148, 89, 42, 255), new Color32(126, 74, 34, 255) };
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    int ci = Mathf.Min(C - 1, (int)(x / cw)), cj = Mathf.Min(C - 1, (int)(y / cw));
                    var center = (jit[ci, cj] + jit[ci + 1, cj] + jit[ci + 1, cj + 1] + jit[ci, cj + 1]) / 4;
                    var d = new Vector2(x, y) - center;
                    bool patch = Mathf.Abs(d.x) < cw * 0.38f && Mathf.Abs(d.y) < cw * 0.38f;
                    px[y * N + x] = patch ? cols[(ci * 7 + cj * 3) % 3] : new Color32(238, 220, 176, 255);
                }
            var t = new Texture2D(N, N) { wrapMode = TextureWrapMode.Repeat }; t.SetPixels32(px); t.Apply();
            return _giraffe = TexMat(t);
        }

        static Material ZebraMat(bool legs)
        {
            if (legs && _zebraLegs) return _zebraLegs; if (!legs && _zebra) return _zebra;
            const int N = 128; var px = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float v = legs ? y + Mathf.Sin(x * 0.1f) * 2 : x + Mathf.Sin(y * 0.09f) * 4;
                    bool stripe = (v % (N / 12f)) < N / 24f;
                    px[y * N + x] = stripe ? new Color32(28, 26, 25, 255) : new Color32(236, 230, 218, 255);
                }
            var t = new Texture2D(N, N) { wrapMode = TextureWrapMode.Repeat }; t.SetPixels32(px); t.Apply();
            var m = TexMat(t);
            if (legs) _zebraLegs = m; else _zebra = m;
            return m;
        }

        static Transform G(Transform parent, string name, Vector3 pos, float rx = 0)
        {
            var t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = pos; t.localRotation = Quaternion.Euler(rx * Mathf.Rad2Deg, 0, 0); return t;
        }
        static void Bx(Transform p, float w, float h, float d, Material m, float x, float y, float z) => MeshKit.Part(p, MeshKit.Box(), m, new Vector3(x, y, z), new Vector3(w, h, d));

        // a leg hanging from its hip pivot
        static Transform Limb(Transform parent, float x, float y, float z, float h, float rt, float rb, Material m, Material hoof)
        {
            var p = G(parent, "leg", new Vector3(x, y, z));
            MeshKit.Part(p, MeshKit.Cylinder(rt, rb, 1, 8), m, new Vector3(0, -h / 2, 0), new Vector3(1, h, 1));
            if (hoof) MeshKit.Part(p, MeshKit.Cylinder(rb * 1.1f, rb * 1.3f, 1, 6), hoof, new Vector3(0, -h + 0.05f, 0), new Vector3(1, 0.1f, 1));
            return p;
        }

        Rig Build(string id)
        {
            var r = new Rig { g = new GameObject(id).transform }; r.g.SetParent(root, false);
            var dark = Dark;
            if (id == "giraffe")
            {
                var coat = GiraffeMat();
                r.body = G(r.g, "body", new Vector3(0, 2.45f, 0));
                Bx(r.body, 0.8f, 0.9f, 1.9f, coat, 0, 0, 0); Bx(r.body, 0.72f, 0.62f, 0.55f, coat, 0, 0.16f, 0.8f);
                r.neck = G(r.body, "neck", new Vector3(0, 0.35f, 0.95f), 0.42f);
                Bx(r.neck, 0.3f, 2.4f, 0.42f, coat, 0, 1.15f, 0); Bx(r.neck, 0.06f, 2.2f, 0.1f, dark, 0, 1.15f, -0.24f);
                r.head = G(r.neck, "head", new Vector3(0, 2.35f, 0.04f), -0.17f);
                Bx(r.head, 0.28f, 0.3f, 0.72f, coat, 0, 0, 0.25f); Bx(r.head, 0.2f, 0.2f, 0.2f, dark, 0, -0.04f, 0.6f);
                foreach (int s in new[] { -1, 1 }) { Bx(r.head, 0.06f, 0.26f, 0.06f, dark, s * 0.09f, 0.27f, -0.02f); Bx(r.head, 0.16f, 0.06f, 0.08f, coat, s * 0.2f, 0.12f, -0.05f); }
                r.legs = new[] { Limb(r.body, -0.28f, -0.35f, 0.78f, 2.1f, 0.08f, 0.06f, coat, dark), Limb(r.body, 0.28f, -0.35f, 0.78f, 2.1f, 0.08f, 0.06f, coat, dark), Limb(r.body, -0.28f, -0.35f, -0.78f, 2.1f, 0.08f, 0.06f, coat, dark), Limb(r.body, 0.28f, -0.35f, -0.78f, 2.1f, 0.08f, 0.06f, coat, dark) };
                r.tail = G(r.body, "tail", new Vector3(0, 0.3f, -0.95f), -0.25f); Bx(r.tail, 0.05f, 1, 0.05f, dark, 0, -0.5f, 0);
                r.legLen = 2.1f; r.neckRest = 0.42f; r.neckGraze = 0.62f;
            }
            else if (id == "elephant")
            {
                var skin = Coat(new Color(0.52f, 0.49f, 0.46f)); var ivory = Coat(new Color(0.93f, 0.9f, 0.82f), 0.5f); var toe = Coat(new Color(0.37f, 0.35f, 0.33f));
                r.body = G(r.g, "body", new Vector3(0, 2.15f, 0));
                MeshKit.Part(r.body, MeshKit.Icosahedron(), skin, Vector3.zero, new Vector3(0.95f, 0.95f, 1.45f));
                r.neck = G(r.body, "neck", new Vector3(0, 0.35f, 1.3f));
                MeshKit.Part(r.neck, MeshKit.Icosahedron(), skin, new Vector3(0, 0.1f, 0.35f), new Vector3(0.62f, 0.7f, 0.6f));
                r.ears = new Transform[2];
                for (int i = 0; i < 2; i++) { int s = i == 0 ? -1 : 1; var e = G(r.neck, "ear", new Vector3(s * 0.45f, 0.15f, 0.2f)); e.localRotation = Quaternion.Euler(0, s * 14, 0); Bx(e, 0.07f, 1.1f, 0.95f, skin, s * 0.04f, -0.05f, -0.4f); r.ears[i] = e; }
                r.trunk = new Transform[3]; Transform parent = r.neck; float y0 = -0.25f, z0 = 0.85f; int k = 0;
                foreach (var (len, rad) in new[] { (0.7f, 0.2f), (0.65f, 0.15f), (0.55f, 0.1f) })
                {
                    var seg = G(parent, "trunk", new Vector3(0, y0, z0));
                    MeshKit.Part(seg, MeshKit.Cylinder(rad, rad * 0.8f, 1, 8), skin, new Vector3(0, -len / 2, 0), new Vector3(1, len, 1));
                    r.trunk[k++] = seg; parent = seg; y0 = -len; z0 = 0;
                }
                foreach (int s in new[] { -1, 1 }) MeshKit.Part(r.neck, MeshKit.Cylinder(0.015f, 0.07f, 1, 6), ivory, new Vector3(s * 0.25f, -0.35f, 0.7f), new Vector3(1, 0.75f, 1), Quaternion.Euler(120, 0, 0));
                r.legs = new[] { Limb(r.body, -0.5f, -0.6f, 0.82f, 1.55f, 0.32f, 0.3f, skin, toe), Limb(r.body, 0.5f, -0.6f, 0.82f, 1.55f, 0.32f, 0.3f, skin, toe), Limb(r.body, -0.5f, -0.6f, -0.82f, 1.55f, 0.32f, 0.3f, skin, toe), Limb(r.body, 0.5f, -0.6f, -0.82f, 1.55f, 0.32f, 0.3f, skin, toe) };
                r.tail = G(r.body, "tail", new Vector3(0, 0.3f, -1.4f), -0.15f); Bx(r.tail, 0.06f, 1, 0.06f, skin, 0, -0.5f, 0);
                r.legLen = 1.55f; r.neckRest = 0; r.neckGraze = 0.22f;
            }
            else if (id == "zebra")
            {
                var coat = ZebraMat(false); var legM = ZebraMat(true);
                r.body = G(r.g, "body", new Vector3(0, 1.32f, 0));
                Bx(r.body, 0.5f, 0.62f, 1.35f, coat, 0, 0, 0);
                r.neck = G(r.body, "neck", new Vector3(0, 0.2f, 0.62f), 0.55f);
                Bx(r.neck, 0.2f, 0.78f, 0.38f, coat, 0, 0.36f, 0); Bx(r.neck, 0.06f, 0.78f, 0.12f, dark, 0, 0.38f, -0.21f);
                r.head = G(r.neck, "head", new Vector3(0, 0.75f, 0.04f), 0.55f);
                Bx(r.head, 0.2f, 0.22f, 0.55f, coat, 0, 0, 0.22f); Bx(r.head, 0.16f, 0.16f, 0.14f, dark, 0, -0.02f, 0.5f);
                foreach (int s in new[] { -1, 1 }) Bx(r.head, 0.05f, 0.2f, 0.06f, coat, s * 0.08f, 0.17f, -0.02f);
                r.legs = new[] { Limb(r.body, -0.17f, -0.3f, 0.5f, 1.02f, 0.065f, 0.045f, legM, dark), Limb(r.body, 0.17f, -0.3f, 0.5f, 1.02f, 0.065f, 0.045f, legM, dark), Limb(r.body, -0.17f, -0.3f, -0.5f, 1.02f, 0.065f, 0.045f, legM, dark), Limb(r.body, 0.17f, -0.3f, -0.5f, 1.02f, 0.065f, 0.045f, legM, dark) };
                r.tail = G(r.body, "tail", new Vector3(0, 0.2f, -0.68f), -0.3f); Bx(r.tail, 0.04f, 0.6f, 0.04f, dark, 0, -0.3f, 0);
                r.legLen = 1.02f; r.neckRest = 0.55f; r.neckGraze = 1.95f;
            }
            else
            {
                var coat = Coat(new Color(0.72f, 0.47f, 0.24f)); var white = Coat(new Color(0.94f, 0.9f, 0.84f));
                r.body = G(r.g, "body", new Vector3(0, 0.98f, 0));
                Bx(r.body, 0.32f, 0.36f, 0.85f, coat, 0, 0, 0); Bx(r.body, 0.28f, 0.1f, 0.7f, white, 0, -0.16f, 0); Bx(r.body, 0.22f, 0.24f, 0.05f, white, 0, 0, -0.43f);
                r.neck = G(r.body, "neck", new Vector3(0, 0.12f, 0.38f), 0.5f);
                Bx(r.neck, 0.13f, 0.5f, 0.2f, coat, 0, 0.24f, 0);
                r.head = G(r.neck, "head", new Vector3(0, 0.5f, 0.02f), 0.6f);
                Bx(r.head, 0.13f, 0.14f, 0.34f, coat, 0, 0, 0.13f);
                foreach (int s in new[] { -1, 1 }) MeshKit.Part(r.head, MeshKit.Cylinder(0.008f, 0.022f, 1, 5), dark, new Vector3(s * 0.04f, 0.24f, -0.04f), new Vector3(1, 0.4f, 1), Quaternion.Euler(-26, 0, s * 10));
                r.legs = new[] { Limb(r.body, -0.1f, -0.12f, 0.3f, 0.86f, 0.035f, 0.025f, coat, dark), Limb(r.body, 0.1f, -0.12f, 0.3f, 0.86f, 0.035f, 0.025f, coat, dark), Limb(r.body, -0.1f, -0.12f, -0.3f, 0.86f, 0.035f, 0.025f, coat, dark), Limb(r.body, 0.1f, -0.12f, -0.3f, 0.86f, 0.035f, 0.025f, coat, dark) };
                r.tail = G(r.body, "tail", new Vector3(0, 0.1f, -0.44f), -0.3f); Bx(r.tail, 0.03f, 0.25f, 0.03f, dark, 0, -0.12f, 0);
                r.legLen = 0.86f; r.neckRest = 0.5f; r.neckGraze = 1.95f;
            }
            r.bodyY = r.body.localPosition.y;
            foreach (var t in r.g.GetComponentsInChildren<Transform>()) if (t.childCount > 1) MeshKit.Merge(t);
            return r;
        }

        void SpawnAnimals()
        {
            var list = new (string sp, Range R)[] { ("zebra", WEST), ("gazelle", WEST), ("giraffe", WEST), ("elephant", WEST), ("gazelle", EAST), ("zebra", EAST), ("giraffe", EAST), ("elephant", EAST) };
            foreach (var (sp, R) in list)
            {
                var S = System.Array.Find(SPECIES, x => x.id == sp);
                var h = new Herd { R = R, c = new Vector3(Random.Range(R.x0 + 15, R.x1 - 15), 0, Random.Range(R.z0 + 15, R.z1 - 15)) };
                herds.Add(h);
                int n = Random.Range(S.h0, S.h1 + 1);
                for (int i = 0; i < n; i++)
                {
                    var a = new Animal { S = S, rig = Build(sp), herd = h, yaw = Random.Range(0, 6.28f), phase = Random.Range(0, 6f), seed = Random.Range(0, 100f), t = Random.Range(1f, 6f) };
                    a.pos = h.c + new Vector3(Random.Range(-S.spread, S.spread), 0, Random.Range(-S.spread, S.spread)); a.goal = a.pos;
                    a.rig.g.localScale = Vector3.one * Random.Range(0.9f, 1.08f);
                    animals.Add(a);
                }
            }
        }

        void UpdateAnimals(float dt, float t, Vector3 cam, Player P)
        {
            foreach (var h in herds)
            {   // herds drift slowly across their range
                h.t -= dt; if (h.t <= 0) { h.t = Random.Range(25f, 60f); h.to = new Vector3(Random.Range(h.R.x0 + 12, h.R.x1 - 12), 0, Random.Range(h.R.z0 + 12, h.R.z1 - 12)); }
                var d = h.to - h.c; if (h.to != Vector3.zero && d.magnitude > 0.5f) h.c += d.normalized * 0.5f * dt;
            }
            foreach (var a in animals)
            {
                var S = a.S;
                float dp = P != null && !P.dead ? Flat(a.pos - P.pos) : 1e9f;
                if (S.flee > 0 && dp < S.flee && a.state != "flee") StartFlee(a, P.pos);   // zebras and gazelles bolt, and spook their herd
                float target = 0;
                if (a.state == "flee")
                {
                    a.fleeT -= dt; target = S.run;
                    var away = a.pos - a.from; away.y = 0; if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
                    a.yaw = Mathf.LerpAngle(a.yaw * Mathf.Rad2Deg, Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg, dt * 4) * Mathf.Deg2Rad;
                    if (a.fleeT <= 0 && dp > S.flee * 1.6f) { a.state = "graze"; a.t = Random.Range(2f, 5f); }
                }
                else if (a.state == "graze")
                {
                    a.t -= dt;
                    if (a.t <= 0) { a.state = "walk"; a.goal = a.herd.c + new Vector3(Random.Range(-S.spread, S.spread), 0, Random.Range(-S.spread, S.spread)); }
                }
                else
                {
                    var d = a.goal - a.pos; d.y = 0;
                    if (d.magnitude < 0.6f) { a.state = "graze"; a.t = Random.Range(4f, 12f); }
                    else { target = S.walk; a.yaw = Mathf.LerpAngle(a.yaw * Mathf.Rad2Deg, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, dt * 2) * Mathf.Deg2Rad; }
                }
                a.speed += (target - a.speed) * Mathf.Min(1, dt * 3);
                a.pos += new Vector3(Mathf.Sin(a.yaw), 0, Mathf.Cos(a.yaw)) * a.speed * dt;
                a.pos.x = Mathf.Clamp(a.pos.x, a.herd.R.x0 - 20, a.herd.R.x1 + 20); a.pos.z = Mathf.Clamp(a.pos.z, a.herd.R.z0 - 20, a.herd.R.z1 + 20);
                Blockers.Resolve(ref a.pos, 0.6f);
                bool vis = (a.pos - cam).sqrMagnitude < (Quality.lifeDist + 60) * (Quality.lifeDist + 60);
                if (a.rig.g.gameObject.activeSelf != vis) a.rig.g.gameObject.SetActive(vis);
                if (!vis) continue;
                a.rig.g.position = a.pos; a.rig.g.rotation = Quaternion.Euler(0, a.yaw * Mathf.Rad2Deg, 0);
                Animate(a, dt, t);
            }
        }

        void StartFlee(Animal a, Vector3 from)
        {
            foreach (var b in animals) if (b.herd == a.herd && b.state != "flee" && Flat(b.pos - a.pos) < 18) { b.state = "flee"; b.fleeT = Random.Range(2.5f, 4f); b.from = from; }
        }

        // walk: diagonal pairs; run: front pair then back pair (a gallop)
        static void Animate(Animal a, float dt, float t)
        {
            var r = a.rig; bool run = a.speed > a.S.walk * 1.6f;
            a.phase += dt * a.speed / r.legLen * (run ? 1.7f : 2.4f);
            float amp = Mathf.Min(1, a.speed / a.S.walk) * (run ? 0.75f : 0.36f);
            var off = run ? new[] { 0, 0.4f, Mathf.PI, Mathf.PI + 0.4f } : new[] { 0, Mathf.PI, Mathf.PI, 0 };
            for (int i = 0; i < 4; i++) r.legs[i].localRotation = Quaternion.Euler(Mathf.Sin(a.phase + off[i]) * amp * Mathf.Rad2Deg, 0, 0);
            r.body.localPosition = new Vector3(0, r.bodyY + (run ? Mathf.Abs(Mathf.Sin(a.phase)) * 0.07f * r.legLen : 0), 0);
            float nt = a.state == "graze" ? r.neckGraze : r.neckRest + Mathf.Sin(t * 0.6f + a.seed) * 0.04f;
            float nx = r.neck.localEulerAngles.x; if (nx > 180) nx -= 360;
            nx += (nt * Mathf.Rad2Deg - nx) * Mathf.Min(1, dt * 2);
            r.neck.localRotation = Quaternion.Euler(nx, 0, 0);
            r.tail.localRotation = Quaternion.Euler(r.tail.localEulerAngles.x, 0, Mathf.Sin(t * 2.4f + a.seed) * 20);
            if (r.ears != null) { r.ears[0].localRotation = Quaternion.Euler(0, (-0.25f - Mathf.Max(0, Mathf.Sin(t * 1.3f + a.seed)) * 0.35f) * Mathf.Rad2Deg, 0); r.ears[1].localRotation = Quaternion.Euler(0, (0.25f + Mathf.Max(0, Mathf.Sin(t * 1.3f + a.seed + 0.5f)) * 0.35f) * Mathf.Rad2Deg, 0); }
            if (r.trunk != null)
            {
                r.trunk[0].localRotation = Quaternion.Euler((0.35f + Mathf.Sin(t * 0.9f + a.seed) * 0.12f + (a.state == "graze" ? 0.15f : 0)) * Mathf.Rad2Deg, 0, 0);
                r.trunk[1].localRotation = Quaternion.Euler(0.15f * Mathf.Rad2Deg, 0, 0);
                r.trunk[2].localRotation = Quaternion.Euler((0.25f + Mathf.Sin(t * 1.4f + a.seed) * 0.3f) * Mathf.Rad2Deg, 0, 0);
            }
        }

        // ---------------------------------------------------------------- vultures
        class Bird { public Transform g, wl, wr; public Vector3 c; public float r, h, sp, a, ph; }
        readonly List<Bird> birds = new List<Bird>();

        void SpawnBirds()
        {
            var places = new List<Vector3> { World.CRATER, World.RESV, World.TENE, World.RAIL };
            foreach (var L in Dragon.LAIRS) places.Add(L.c);
            Material black = Mats.Solid(new Color(0.08f, 0.07f, 0.07f), 0, 0.2f), neck = Mats.Solid(new Color(0.75f, 0.55f, 0.5f), 0, 0.2f);
            foreach (var c in places)
                for (int i = 0; i < 3; i++)
                {
                    var b = new Bird { c = c, r = Random.Range(18f, 40f), h = Random.Range(28f, 52f), sp = Random.Range(0.12f, 0.22f) * (Random.value < 0.5f ? 1 : -1), a = Random.Range(0, 6.28f), ph = Random.Range(0, 6f) };
                    b.g = new GameObject("vulture").transform; b.g.SetParent(root, false);
                    MeshKit.Part(b.g, MeshKit.Box(), black, Vector3.zero, new Vector3(0.35f, 0.25f, 1.0f));
                    MeshKit.Part(b.g, MeshKit.Sphere(6, 4), neck, new Vector3(0, 0.05f, 0.6f), Vector3.one * 0.18f);
                    b.wl = G(b.g, "wingL", new Vector3(-0.15f, 0, 0)); MeshKit.Part(b.wl, MeshKit.Box(), black, new Vector3(-1.1f, 0, 0), new Vector3(2.2f, 0.04f, 0.7f));
                    b.wr = G(b.g, "wingR", new Vector3(0.15f, 0, 0)); MeshKit.Part(b.wr, MeshKit.Box(), black, new Vector3(1.1f, 0, 0), new Vector3(2.2f, 0.04f, 0.7f));
                    MeshKit.Merge(b.g, false);
                    birds.Add(b);
                }
        }

        void UpdateBirds(float dt, float t)
        {
            foreach (var b in birds)
            {
                b.a += b.sp * dt;
                var p = b.c + new Vector3(Mathf.Cos(b.a) * b.r, b.h + Mathf.Sin(t * 0.3f + b.ph) * 2, Mathf.Sin(b.a) * b.r);
                var tangent = new Vector3(-Mathf.Sin(b.a), 0, Mathf.Cos(b.a)) * Mathf.Sign(b.sp);
                b.g.position = p; b.g.rotation = Quaternion.LookRotation(tangent) * Quaternion.Euler(0, 0, -Mathf.Sign(b.sp) * 18);
                // soaring, with a few slow beats now and then
                float flap = Mathf.Sin(t * 0.4f + b.ph) > 0.85f ? Mathf.Sin(t * 6 + b.ph) * 25 : 4;
                b.wl.localRotation = Quaternion.Euler(0, 0, -flap); b.wr.localRotation = Quaternion.Euler(0, 0, flap);
            }
        }

        // ---------------------------------------------------------------- townsfolk
        class Person { public Transform g; public Vector3 pos, tgt; public float yaw, sp, wait, ph; public int area; public City.Pave pave; public bool onPave; }
        readonly List<Person> people = new List<Person>();
        static readonly Color[] ROBES = { new Color(0.85f, 0.75f, 0.55f), new Color(0.62f, 0.3f, 0.2f), new Color(0.25f, 0.4f, 0.55f), new Color(0.9f, 0.88f, 0.82f), new Color(0.45f, 0.5f, 0.3f), new Color(0.7f, 0.55f, 0.2f), new Color(0.5f, 0.25f, 0.35f) };
        static readonly Color[] SKINS = { new Color(0.36f, 0.24f, 0.16f), new Color(0.27f, 0.17f, 0.11f), new Color(0.55f, 0.38f, 0.25f), new Color(0.7f, 0.52f, 0.38f), new Color(0.2f, 0.13f, 0.09f) };
        static readonly Color[] WRAPS = { new Color(0.8f, 0.2f, 0.2f), new Color(0.95f, 0.75f, 0.2f), new Color(0.2f, 0.55f, 0.6f), new Color(0.9f, 0.9f, 0.88f), new Color(0.3f, 0.6f, 0.3f) };

        Vector3 AreaPoint(int area)
        {
            for (int i = 0; i < 20; i++)
            {
                Vector3 p;
                switch (area)
                {
                    case 0: { float a = Random.Range(0, Mathf.PI * 2), r = Random.Range(12f, 38f); p = new Vector3(Mathf.Sin(a) * r, 0, Mathf.Cos(a) * r); break; }
                    case 1: p = new Vector3(Random.Range(-6f, 6f), 0, Random.Range(World.MARKET.z - 16, World.MARKET.z + 18)); break;
                    default: p = new Vector3(Random.Range(-60f, 60f), 0, Random.Range(World.SHORE + 5, World.SHORE + 22)); break;
                }
                if (!Blockers.Blocked(p.x, p.z, 0.6f) && (p - W.daisPos).magnitude > 7) return p;
            }
            return new Vector3(-14, 0, -10);
        }

        // townsfolk out in the city keep to the pavements round wherever you are: each walks up and down one stretch of
        // pavement, and one left far behind turns up again on a street near you
        bool PlaceOnPavement(Person p, Vector3 near, float rMin)
        {
            var C = W.city; if (C == null || C.paves.Count == 0) return false;
            if (!C.PaveNear(near, rMin, Quality.lifeDist, out var pv, out float s)) return false;
            p.pave = pv; p.onPave = true; p.pos = pv.At(s); p.tgt = pv.At(Mathf.Clamp(s + Random.Range(-30f, 30f), pv.s0, pv.s1));
            return true;
        }

        void SpawnPeople()
        {
            int crowd = Quality.crowd, city = W.city != null ? Quality.crowd : 0;
            for (int i = 0; i < crowd + city; i++)
            {
                int area = i >= crowd ? 3 : i < crowd * 34 / 64 ? 0 : i < crowd * 50 / 64 ? 1 : 2;
                var p = new Person { area = area, sp = Random.Range(1.05f, 1.55f), ph = Random.Range(0, 6.28f), wait = Random.Range(0, 4f), yaw = Random.Range(0, 6.28f) };
                if (area == 3) { if (!PlaceOnPavement(p, W.spawn, 0)) { p.pos = new Vector3(0, -50, 0); p.tgt = p.pos; } }
                else { p.pos = AreaPoint(area); p.tgt = p.pos; }
                p.g = new GameObject("townsperson").transform; p.g.SetParent(root, false);
                MeshKit.Part(p.g, MeshKit.Cylinder(0.2f, 0.32f, 1.4f, 8), Mats.Solid(ROBES[Random.Range(0, ROBES.Length)], 0, 0.1f), new Vector3(0, 0.7f, 0), Vector3.one);
                MeshKit.Part(p.g, MeshKit.Sphere(8, 6), Mats.Solid(SKINS[Random.Range(0, SKINS.Length)], 0, 0.3f), new Vector3(0, 1.58f, 0), Vector3.one * 0.2f);
                if (Random.value < 0.7f) MeshKit.Part(p.g, MeshKit.Cylinder(0.17f, 0.2f, 0.16f, 8), Mats.Solid(WRAPS[Random.Range(0, WRAPS.Length)], 0, 0.1f), new Vector3(0, 1.7f, 0), Vector3.one);
                p.g.localScale = Vector3.one * Random.Range(0.92f, 1.08f);
                MeshKit.Merge(p.g, Quality.tier >= Quality.Tier.High);
                if (area == 3 && !p.onPave) p.g.gameObject.SetActive(false);   // waits until you're out in the city
                people.Add(p);
            }
        }

        void UpdatePeople(float dt, float t, Vector3 cam)
        {
            foreach (var p in people)
            {
                if (p.area == 3)
                {   // out in the city: left far behind, they turn up on a street ahead of you
                    float far = Quality.lifeDist * 1.25f;
                    if (new Vector3(p.pos.x - cam.x, 0, p.pos.z - cam.z).sqrMagnitude > far * far && (p.wait -= dt) < 0)
                    {
                        if (!PlaceOnPavement(p, new Vector3(cam.x, 0, cam.z), Quality.lifeDist * 0.55f)) { p.wait = 2; if (p.g.gameObject.activeSelf) p.g.gameObject.SetActive(false); continue; }
                    }
                    if (!p.onPave) continue;   // not yet out in the city
                }
                bool vis = p.pos.y > -10 && new Vector3(p.pos.x - cam.x, 0, p.pos.z - cam.z).sqrMagnitude < Quality.lifeDist * Quality.lifeDist;
                if (p.g.gameObject.activeSelf != vis) p.g.gameObject.SetActive(vis);
                bool moving = false;
                if (p.wait > 0) p.wait -= dt;
                else
                {
                    var d = p.tgt - p.pos; d.y = 0;
                    if (d.magnitude < 0.3f)
                    {
                        if (p.area == 3) { p.wait = Random.Range(0.5f, 4f); p.tgt = p.pave.At(Random.Range(p.pave.s0, p.pave.s1)); }
                        else { p.wait = Random.Range(2f, 9f); p.tgt = AreaPoint(p.area); }
                    }
                    else { p.pos += d.normalized * Mathf.Min(d.magnitude, p.sp * 0.75f * dt); p.yaw = Mathf.Atan2(d.x, d.z); moving = true; Blockers.Resolve(ref p.pos, 0.3f); }
                }
                if (!vis) continue;
                float k = moving ? t * p.sp * 5.6f + p.ph : t * 0.8f + p.ph, bob = moving ? Mathf.Abs(Mathf.Sin(k)) * 0.035f : 0;
                p.g.position = new Vector3(p.pos.x, bob, p.pos.z);
                p.g.rotation = Quaternion.Euler(0, (p.yaw + (moving ? 0 : Mathf.Sin(k) * 0.15f)) * Mathf.Rad2Deg, (moving ? Mathf.Sin(k) * 0.035f : Mathf.Sin(k * 0.7f) * 0.01f) * Mathf.Rad2Deg);
            }
        }

        // ---------------------------------------------------------------- sky traffic
        class Car { public Transform g; public bool fx; public float c, dir, y, s, v, ph, half; }
        readonly List<Car> cars = new List<Car>();

        void SpawnTraffic()
        {
            var colours = new[] { new Color(0.91f, 0.89f, 0.85f), new Color(0.6f, 0.64f, 0.68f), new Color(0.11f, 0.13f, 0.16f), new Color(0.88f, 0.65f, 0.15f), new Color(0.11f, 0.48f, 0.52f), new Color(0.7f, 0.19f, 0.12f), new Color(0.17f, 0.25f, 0.56f) };
            var canopy = Mats.Solid(new Color(0.02f, 0.05f, 0.07f), 0.5f, 0.9f);
            var head = Mats.Glow(new Color(0.8f, 0.9f, 1f), 2); var tail = Mats.Glow(0xff2030, 2); var drive = Mats.Glow(0x66e6ff, 2);
            // the sky lanes follow the city's avenues, where no tower stands in the way (x = 0, ±216; z = 0, 216, 432)
            var lanes = new List<Car>();
            foreach (float k in new[] { -216f, 0f, 216f })
                foreach (int dir in new[] { -1, 1 })
                    lanes.Add(new Car { fx = true, c = k + dir * 3.6f, dir = dir, y = dir > 0 ? 36 : 40, half = 540 });
            foreach (float k in new[] { 0f, 216f, 432f })
                foreach (int dir in new[] { -1, 1 })
                    lanes.Add(new Car { fx = false, c = k - dir * 3.6f, dir = dir, y = dir > 0 ? 47 : 51, half = 540 });
            for (int i = 0; i < Quality.traffic * 3 / 2; i++)
            {
                var L = lanes[i % lanes.Count];
                var c = new Car { fx = L.fx, c = L.c, dir = L.dir, y = L.y, half = L.half, s = Random.Range(-L.half, L.half), v = Random.Range(20f, 32f), ph = Random.Range(0, 6.28f) };
                c.g = new GameObject("hover-car").transform; c.g.SetParent(root, false);
                var body = Mats.Solid(colours[Random.Range(0, colours.Length)], 0.6f, 0.68f);
                MeshKit.Part(c.g, MeshKit.Box(), body, Vector3.zero, new Vector3(2.2f, 0.6f, 4.8f), null, false);
                MeshKit.Part(c.g, MeshKit.Box(), body, new Vector3(-1.28f, -0.12f, -0.2f), new Vector3(0.36f, 0.36f, 3.4f), null, false);
                MeshKit.Part(c.g, MeshKit.Box(), body, new Vector3(1.28f, -0.12f, -0.2f), new Vector3(0.36f, 0.36f, 3.4f), null, false);
                MeshKit.Part(c.g, MeshKit.Box(), canopy, new Vector3(0, 0.5f, -0.35f), new Vector3(1.5f, 0.48f, 2.3f), null, false);
                MeshKit.Part(c.g, MeshKit.Box(), head, new Vector3(0, 0.12f, 2.42f), new Vector3(1.9f, 0.1f, 0.08f), null, false);
                MeshKit.Part(c.g, MeshKit.Box(), tail, new Vector3(0, 0.12f, -2.42f), new Vector3(2.0f, 0.12f, 0.08f), null, false);
                MeshKit.Part(c.g, MeshKit.Box(), drive, new Vector3(-1.28f, -0.31f, -0.2f), new Vector3(0.2f, 0.06f, 3.2f), null, false);
                MeshKit.Part(c.g, MeshKit.Box(), drive, new Vector3(1.28f, -0.31f, -0.2f), new Vector3(0.2f, 0.06f, 3.2f), null, false);
                MeshKit.Merge(c.g, false);
                cars.Add(c);
            }
        }

        void UpdateTraffic(float dt, float t)
        {
            foreach (var c in cars)
            {
                c.s += c.dir * c.v * dt;
                if (c.s > c.half) c.s = -c.half; else if (c.s < -c.half) c.s = c.half;
                float y = c.y + Mathf.Sin(t * 0.9f + c.ph) * 0.35f;
                c.g.position = c.fx ? new Vector3(c.c, y, c.s + City.C.z) : new Vector3(c.s, y, c.c);
                c.g.rotation = Quaternion.Euler(0, c.fx ? (c.dir > 0 ? 0 : 180) : (c.dir > 0 ? 90 : -90), Mathf.Sin(t * 0.7f + c.ph) * 1.7f);
            }
        }

        // ---------------------------------------------------------------- per frame
        public void Update(float dt, float t, Vector3 cam, Player P)
        {
            UpdateAnimals(dt, t, cam, P);
            UpdateBirds(dt, t);
            UpdatePeople(dt, t, cam);
            UpdateTraffic(dt, t);
        }

        static float Flat(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.z * v.z);
    }
}
