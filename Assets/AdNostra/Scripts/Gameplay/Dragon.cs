using System.Collections.Generic;
using UnityEngine;

namespace AdNostra
{
    // THE DRAGONS: Tuldran and Taiman (port of src/dragons.js). Each lies in a power level 8 lair: Tuldran, the Crimson
    // Wing, to the west; Taiman, the Dune Sleeper, to the east. They never leave their spot. They claw what stands at
    // their heads, breathe down the ground in front of them, sweep everything round them with wing and tail, and spit
    // bolts at anything out of reach. When a Remnant in the lair is fighting, its dragon joins in from where it lies.
    // Below 60% and 30% health they call up their Sworn.
    //
    // Both are rigged (assets/tuldran.glb, taiman.glb): every bone rests unrotated, so a rotation's x, y and z are
    // pitch, turn and roll in the dragon's own frame. The poses below are the browser's numbers, converted when applied.
    public class Dragon : Remnant
    {
        public class Lair
        {
            public string id, name, title; public Vector3 c; public float yaw, length; public Vector3 mouthTip;
            public Color glow, breath, bolt; public float ember; public string[] guards;
            public string wake, call, rise, fall, back, burn;
        }
        public const float LAIR_R = 110;
        public static readonly Lair[] LAIRS =
        {
            new Lair { id = "tuldran", name = "Tuldran", title = "The Crimson Wing", c = new Vector3(-430, 0, 150), yaw = Mathf.PI / 2, length = 34, mouthTip = new Vector3(0, 0.29f, 0.5f),
                glow = Mats.Hex(0xff2b4a), breath = Mats.Hex(0xff5a1e), bolt = Mats.Hex(0xff3a2a), ember = 0.35f, guards = new[] { "roostsworn", "emberwing" }, burn = "BURN.",
                wake = "The Catharsis remembers what you burned at Carax. I remember it for them.", call = "You lay hands on the Sworn? Then burn with them.",
                rise = "Sworn of the Catharsis, rise! Feed my fire!", fall = "Zark... the fire... was yours...", back = "Tuldran stirs again in the Roost. The Remnants of the west howl." },
            new Lair { id = "taiman", name = "Taiman", title = "The Dune Sleeper", c = new Vector3(430, 0, 150), yaw = -Mathf.PI / 2, length = 42, mouthTip = new Vector3(-0.02f, 0.06f, 0.5f),
                glow = Mats.Hex(0xe8a040), breath = Mats.Hex(0xf0c060), bolt = Mats.Hex(0xe8b04a), ember = 0, guards = new[] { "dunesworn", "sanddrone" }, burn = "BE BURIED.",
                wake = "Sand buries every city in the end. Ad-Nostra will be the first.", call = "The Sworn are mine to keep. Come and take them.",
                rise = "Rise from the dune, Sworn of the Catharsis!", fall = "The dune... remembers...", back = "The dunes to the east shift. Taiman has woken." },
        };
        public const int PL = 8;

        public static Lair LairAt(Vector3 p)
        {
            foreach (var L in LAIRS) if ((p - L.c).sqrMagnitude < LAIR_R * LAIR_R) return L;
            return null;
        }

        public Lair lair;
        public Vector3 fwd, mouth;
        Transform mouthMark, inner;
        readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
        readonly Dictionary<string, Vector3> rot = new Dictionary<string, Vector3>();
        float atkT2 = 1.5f, breathT = 7, sweepT = 11, boltT = 2.5f, smokeT, callT, alert, look, down;
        public bool engaged;
        class Act { public string k; public float t, dur, at; public bool done; public int side; public System.Action fn; public Vector3? far; }
        Act act;
        static readonly Dictionary<string, float> ACT_DUR = new Dictionary<string, float> { { "claw", 1.0f }, { "breath", 2.5f }, { "sweep", 2.5f }, { "bolt", 0.75f }, { "roar", 2.0f } };

        public static Dragon Make(Lair L)
        {
            var model = Models.Instance(L.id);
            if (!model) return null;   // without a model, that lair keeps its Sworn but has no dragon
            var d = new Dragon { lair = L, dragon = true, type = "dragon", name = L.name, level = 30, pl = PL };
            d.spawn = d.pos = L.c; d.yaw = L.yaw;
            d.maxHp = L.id == "taiman" ? 21000 : 18000; d.dmg = L.id == "taiman" ? 110 : 125; d.atkCd = 2.6f; d.atkR = 6; d.aggroR = 46; d.xp = 6000;
            d.respawn = 300; d.hp = d.maxHp; d.anim = Random.Range(0, 10f);
            d.Build(model);
            return d;
        }

        void Build(GameObject model)
        {
            group = new GameObject(lair.name);
            group.transform.position = lair.c;
            group.transform.rotation = Quaternion.Euler(0, lair.yaw * Mathf.Rad2Deg, 0);   // facing the city
            inner = new GameObject("inner").transform; inner.SetParent(group.transform, false);
            model.transform.SetParent(inner, false);
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (!bones.ContainsKey(t.name)) bones[t.name] = t;
            // size: bounds of the skinned mesh in model space
            var smr = model.GetComponentInChildren<SkinnedMeshRenderer>();
            var b = smr ? smr.sharedMesh.bounds : new Bounds(Vector3.zero, Vector3.one);
            float s = lair.length / Mathf.Max(b.size.x, b.size.z);
            inner.localScale = Vector3.one * s;
            model.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
            height = b.size.y * s; radius = lair.length * 0.36f;
            if (smr)
            {
                smr.updateWhenOffscreen = true; // the wings beat outside the rest pose's bounds
                if (lair.ember > 0)
                {   // Tuldran's scales smoulder
                    var mpb = new MaterialPropertyBlock(); smr.GetPropertyBlock(mpb);
                    var tex = smr.sharedMaterial.GetTexture("_MainTex");
                    if (tex) mpb.SetTexture("_EmissionMap", tex);
                    mpb.SetColor("_EmissionColor", lair.glow * lair.ember);
                    smr.SetPropertyBlock(mpb);
                }
            }
            foreach (var kv in bones) if (kv.Value != model.transform) rot[kv.Key] = Vector3.zero;
            // a marker at the tip of the jaws, carried by the head bone: breath and bolts come from here
            if (bones.TryGetValue("head", out var head))
            {
                mouthMark = new GameObject("mouth").transform; mouthMark.SetParent(head, false);
                var tip = new Vector3(-lair.mouthTip.x, lair.mouthTip.y, lair.mouthTip.z);
                mouthMark.localPosition = tip - model.transform.InverseTransformPoint(head.position);
            }
            fwd = new Vector3(Mathf.Sin(lair.yaw), 0, Mathf.Cos(lair.yaw));
            mouth = pos + fwd * lair.length * 0.46f + Vector3.up * height * 0.5f;
            group.name = lair.name + " · " + lair.title;
        }

        // ---------------------------------------------------------------- behaviour
        // in the chat only when you are near enough to hear it (Ines Alvarez keeps both dragons busy when nobody else is about)
        void Say(Game G, string line)
        {
            if (G.player == null || Flat(G.player.pos - pos) > 220) return;
            G.Chat(lair.name + ": \"" + line + "\"", new Color(1, 0.55f, 0.5f));
        }

        public override void Engage(Game G, Npc who = null) { Engage(G, who, "wake"); }

        void Engage(Game G, Npc who, string why)
        {
            npcTarget = who; chasing = true; returning = false;
            if (engaged) return;
            engaged = true; Say(G, why == "call" ? lair.call : lair.wake); Do("roar");
            G.fx.Ring(pos, lair.glow, radius + 14, 1.2f); G.fx.Burst(mouth, lair.breath, 60, 7);
        }

        bool InLair(Vector3 p) => (p - lair.c).magnitude < LAIR_R + 6;
        static float Flat(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.z * v.z);

        public override void Update(Game G, float dt)
        {
            var P = G.player;
            anim += dt;
            bool visible = Vector3.Distance(G.cam.transform.position, pos) < 460;   // out in the fog, don't draw it
            if (group.activeSelf != visible) group.SetActive(visible);
            down += ((alive ? 0 : 1) - down) * Mathf.Min(1, dt * (alive ? 0.9f : 1.4f));
            inner.localPosition = new Vector3(0, -down * height * 0.08f, 0); inner.localRotation = Quaternion.Euler(0, 0, -down * 0.05f * Mathf.Rad2Deg);
            if (visible) Pose(G, dt);
            if (mouthMark) mouth = mouthMark.position;
            if (!alive)
            {
                deadT += dt; act = null;
                if (deadT > respawn)
                {
                    alive = true; hp = maxHp; chasing = false; returning = false; npcTarget = null; tagged = false; phase = 0; engaged = false; dots.Clear(); deadT = 0;
                    G.fx.Burst(mouth, lair.glow, 80, 6); Do("roar");
                    G.Chat(lair.back, new Color(0.8f, 0.8f, 0.8f));
                }
                return;
            }
            for (int i = dots.Count - 1; i >= 0; i--)
            {
                var d = dots[i]; d.t -= dt; d.tick -= dt;
                if (d.tick <= 0) { d.tick = 1; G.HitEnemy(this, d.dps, false, 0, true); }
                if (d.t <= 0) dots.RemoveAt(i);
            }
            if (!alive) return;
            // smoke curling from its jaws
            alert += ((chasing ? 1 : 0) - alert) * Mathf.Min(1, dt * 1.5f);
            smokeT -= dt;
            if (smokeT <= 0 && visible) { smokeT = chasing ? 0.35f : 1.4f; G.fx.Burst(mouth + fwd, chasing ? lair.breath : new Color(0.42f, 0.35f, 0.31f), chasing ? 10 : 5, 1.4f); }

            if (!chasing && !returning)
            {
                if (P.alive && Flat(P.pos - pos) < aggroR) Engage(G, null, "wake");
                else if ((callT -= dt) <= 0)
                {   // loyal to its Sworn: when a Remnant in the lair is fighting, the dragon joins in
                    callT = 0.5f;
                    foreach (var o in G.enemies)
                        if (o != this && o.alive && !o.dragon && o.chasing && InLair(o.pos))
                        {
                            if (o.npcTarget == null && P.alive && InLair(P.pos)) { Engage(G, null, "call"); break; }
                            if (o.npcTarget != null && o.npcTarget.alive && InLair(o.npcTarget.pos)) { Engage(G, o.npcTarget, "call"); break; }
                        }
                }
            }
            else if (chasing)
            {
                bool ok(Npc n) => n == null ? P.alive && InLair(P.pos) && Flat(P.pos - pos) < 100 : n.alive && InLair(n.pos) && Flat(n.pos - pos) < 100;
                if (!ok(npcTarget))
                {   // it never leaves its spot: it turns on whoever else is still in the lair, or settles
                    if (npcTarget != null && ok(null)) npcTarget = null;
                    else
                    {
                        Npc best = null; float bd = 1e9f;
                        foreach (var n in G.npcs) if (ok(n)) { float d = Flat(n.pos - pos); if (d < bd) { bd = d; best = n; } }
                        if (best != null) npcTarget = best;
                        else if (ok(null)) npcTarget = null;
                        else { chasing = false; returning = true; npcTarget = null; }
                    }
                }
                if (chasing) Attack(G, dt);
            }
            else if (returning)
            {
                hp = Mathf.Min(maxHp, hp + maxHp * 0.2f * dt); dots.Clear(); tagged = false;
                if (P.alive && Flat(P.pos - pos) < aggroR) { engaged = false; Engage(G, null, "wake"); }
                else if (hp >= maxHp) { returning = false; engaged = false; phase = 0; }
            }
            if (alive && chasing && P.alive && Flat(P.pos - pos) < 150) G.activeDragon = this;
            else if (G.activeDragon == this) G.activeDragon = null;
        }

        Vector3 TPos(Game G) => npcTarget != null ? npcTarget.pos : G.player.pos;

        // everyone a wide attack can catch: you, and the Ascendants and allies standing in the lair
        void HitAround(Game G, System.Func<Vector3, bool> test, float amt, HashSet<object> once = null)
        {
            var P = G.player;
            if (P.alive && test(P.pos) && (once == null || once.Add(P))) G.HitPlayer(amt * Random.Range(0.9f, 1.1f), this, false, true);
            foreach (var n in G.npcs) if (n.alive && test(n.pos) && (once == null || once.Add(n))) n.TakeDamage(amt * Random.Range(0.9f, 1.1f), this);
        }

        void Attack(Game G, float dt)
        {
            var tp = TPos(G); var rel = tp - pos; rel.y = 0;
            var right = new Vector3(fwd.z, 0, -fwd.x);   // its own right; its left (the L bones) is the other way
            float dist = rel.magnitude, along = Vector3.Dot(rel, fwd), sideSigned = Vector3.Dot(rel, right), side = Mathf.Abs(sideSigned), edge = dist - radius;
            atkT2 -= dt; breathT -= dt; sweepT -= dt; boltT -= dt;
            bool busy = act != null && (act.k != "roar" || act.t < 1.2f);   // one move at a time (a roar can be cut short)
            var nt = npcTarget;
            if (busy) { }
            else if (edge < atkR && along > -radius * 0.4f && atkT2 <= 0)
            {   // claws and jaws, for whatever stands at its head or flanks
                atkT2 = atkCd;
                Do("claw", sideSigned < 0 ? 1 : -1, 0.42f, () =>
                {
                    var p2 = nt != null ? nt.pos : G.player.pos;
                    if (!alive || Flat(p2 - pos) - radius > atkR + 2) return;   // stepped back in time
                    float d = dmg * Random.Range(0.9f, 1.1f);
                    if (nt != null) nt.TakeDamage(d, this); else G.HitPlayer(d, this, true, false);
                    G.fx.Burst(p2 + Vector3.up * 1.2f, lair.glow, 22, 4);
                });
            }
            else if (sweepT <= 0 && edge < 10)
            {   // wing and tail: the ground all round it
                sweepT = Random.Range(10f, 14f); float R = radius + 10; var at = pos;
                Do("sweep");
                G.fx.Telegraph(at, R, 2, () =>
                {
                    G.fx.Ring(at, lair.glow, R, 0.6f); G.fx.Burst(at + Vector3.up, lair.breath, 70, 9);
                    HitAround(G, p => Flat(p - at) < R, dmg * 1.2f);
                });
            }
            else if (breathT <= 0 && along > 0 && side < along * 0.55f + 8 && dist < 85)
            {   // its breath, down the ground in front of it
                breathT = Random.Range(9f, 13f); var hit = new HashSet<object>();
                var bas = pos + fwd * lair.length * 0.46f;
                Say(G, lair.burn);
                Do("breath"); act.far = bas + fwd * 56;
                for (int i = 0; i < 6; i++)
                {
                    var sp = bas + fwd * (6 + i * 10); float r = 5 + i * 2.2f; int ii = i;
                    G.fx.Telegraph(sp, r, 1.6f + i * 0.08f, () =>
                    {
                        G.fx.Burst(sp + Vector3.up * 1.2f, lair.breath, 40, 6 + ii); G.fx.Ring(sp, lair.breath, r, 0.5f);
                        HitAround(G, p => Flat(p - sp) < r, dmg * 1.7f, hit);
                    });
                }
            }
            else if (boltT <= 0 && edge >= atkR)
            {   // bolts for anything out of reach
                boltT = Random.Range(2.6f, 3.6f);
                Do("bolt", 0, 0.3f, () =>
                {
                    if (!alive) return;
                    float d = dmg * 0.7f * Random.Range(0.9f, 1.1f);
                    if (nt != null) G.fx.Bolt(mouth, () => nt.pos + Vector3.up, lair.bolt, 0.55f, 24, () => { if (alive) nt.TakeDamage(d, this); });
                    else G.fx.Bolt(mouth, () => G.player.pos + Vector3.up, lair.bolt, 0.55f, 24, () => { if (alive) G.HitPlayer(d, this, false, false); });
                });
            }
            // when it is hurt, it calls up its Sworn
            float pct = hp / maxHp;
            if ((phase == 0 && pct < 0.6f) || (phase == 1 && pct < 0.3f))
            {
                phase++; Say(G, lair.rise); G.fx.Ring(pos, lair.glow, radius + 20, 1); Do("roar");
                for (int i = 0; i < 3; i++)
                {
                    float a = Mathf.Atan2(tp.x - pos.x, tp.z - pos.z) + Random.Range(-0.8f, 0.8f), r = radius + Random.Range(6f, 12f);
                    var m = new Remnant("hollowed", 28, pos.x + Mathf.Sin(a) * r, pos.z + Mathf.Cos(a) * r, true, lair.guards[0]);
                    m.Engage(G, nt);
                    G.enemies.Add(m); G.fx.Burst(m.pos + Vector3.up, lair.glow, 30, 3);
                }
            }
        }

        public void Slain(Game G)
        {
            Say(G, lair.fall);
            G.fx.Burst(mouth, lair.glow, 160, 10); G.fx.Ring(pos, lair.glow, radius + 24, 1.6f);
            if (tagged) G.Chat(G.save.name + " has slain " + lair.name + ", " + lair.title + "!", Mats.Hex(0x6fe3ff));
            if (G.activeDragon == this) G.activeDragon = null;
        }

        // ---------------------------------------------------------------- animation (pose)
        void Do(string k, int side = 0, float at = 0, System.Action fn = null)
        {
            act = new Act { k = k, dur = ACT_DUR[k], side = side, at = at, fn = fn };
        }

        static float Ease(float x) => x <= 0 ? 0 : x >= 1 ? 1 : x * x * (3 - 2 * x);
        static float Env(float u, float a, float b, float c, float d) => u < a ? 0 : u < b ? Ease((u - a) / (b - a)) : u < c ? 1 : u < d ? 1 - Ease((u - c) / (d - c)) : 0;

        void Add(string n, float x, float y, float z) { if (rot.TryGetValue(n, out var r)) rot[n] = r + new Vector3(x, y, z); }

        void Pose(Game G, float dt)
        {
            var keys = new List<string>(rot.Keys);
            foreach (var k in keys) rot[k] = Vector3.zero;
            bool T = lair.id == "taiman"; float t = anim;
            float live = 1 - down, al = alert * live;
            // breathing, and the tail never quite still
            float br = Mathf.Sin(t * 1.1f) * live;
            Add("chest", -0.03f * br, 0, 0); Add("neck1", 0.02f * br, 0, 0); Add("spine", 0.01f * br, 0, 0);
            for (int i = 1; i <= 7; i++) Add("tail" + i, 0, (0.05f + 0.05f * al) * Mathf.Sin(t * (0.55f + 0.6f * al) - i * 0.7f) * live, 0.02f * Mathf.Sin(t * 0.4f - i) * live);
            Add("wing1L", 0, 0, 0.035f * Mathf.Sin(t * 0.8f) * live); Add("wing1R", 0, 0, -0.035f * Mathf.Sin(t * 0.8f + 0.4f) * live);
            // it watches: the neck and head turn toward its target as far as they reach
            float lk = Mathf.Sin(t * 0.21f) * 0.3f;
            if (chasing)
            {
                var rel = TPos(G) - pos; rel.y = 0;
                float ux = Vector3.Dot(rel, new Vector3(fwd.z, 0, -fwd.x)), uz = Vector3.Dot(rel, fwd);   // in its own frame; a turn of +y (the browser's sense) is toward its left
                lk = Mathf.Clamp(Mathf.Atan2(-ux, Mathf.Max(uz, -5)), -0.8f, 0.8f);
            }
            look += (lk * live - look) * Mathf.Min(1, dt * 2.2f);
            Add("neck1", 0, look * 0.35f, 0); Add("neck2", 0, look * 0.35f, 0); Add("head", 0, look * 0.3f, 0);
            if (T)
            {
                Add("chest", -0.08f * al, 0, 0); Add("neck1", -0.32f * al, 0, 0); Add("neck2", -0.12f * al, 0, 0); Add("head", 0.3f * al, 0, 0);
                Add("wing1L", 0, 0, 0.12f * al); Add("wing1R", 0, 0, -0.22f * al); Add("wing2R", 0, 0, -0.08f * al);
            }
            else
            {
                Add("neck1", 0.08f * al, 0, 0); Add("head", -0.06f * al, 0, 0); Add("wing1L", 0, 0, 0.14f * al); Add("wing1R", 0, 0, -0.14f * al);
                Add("jaw", (0.05f + 0.05f * Mathf.Sin(t * 2.3f)) * al, 0, 0);
            }
            var A = act;
            if (A != null && live > 0.5f)
            {
                A.t += dt; float u = A.t / A.dur;
                if (A.fn != null && !A.done && A.t >= A.at * A.dur) { A.done = true; A.fn(); }
                if (u >= 1) act = null;
                else if (A.k == "claw")
                {
                    float lift = Env(u, 0, 0.32f, 0.36f, 0.5f), strike = Env(u, 0.36f, 0.46f, 0.6f, 0.95f); string sd = A.side > 0 ? "L" : "R";
                    if (T) { Add("neck1", -0.15f * lift + 0.32f * strike, 0.15f * A.side * strike, 0); Add("neck2", -0.1f * lift + 0.12f * strike, 0, 0); Add("head", 0.2f * strike, 0, 0); Add("wing1" + sd, 0, 0, 0.3f * A.side * lift - 0.1f * A.side * strike); }
                    else
                    {
                        Add("uarm" + sd, -1.0f * lift + 0.15f * strike, 0, 0); Add("farm" + sd, 0.9f * lift - 0.2f * strike, 0, 0); Add("hand" + sd, -0.4f * lift + 0.3f * strike, 0, 0);
                        Add("chest", 0.1f * strike - 0.05f * lift, 0, 0.05f * A.side * lift); Add("neck1", 0.12f * strike, 0, 0); Add("jaw", 0.3f * strike, 0, 0);
                    }
                }
                else if (A.k == "breath")
                {
                    float rear = Env(u, 0, 0.5f, 0.58f, 0.66f), thrust = Env(u, 0.58f, 0.66f, 0.86f, 1);
                    Add("chest", -0.12f * rear + 0.06f * thrust, 0, 0); Add("neck1", -0.32f * rear + 0.2f * thrust, 0, 0); Add("neck2", -0.2f * rear + 0.1f * thrust, 0, 0);
                    Add("head", -0.2f * rear + 0.2f * thrust, 0, 0); Add("jaw", 0.15f * rear + 0.6f * thrust, 0, 0);
                    Add("wing1L", 0, 0, 0.3f * rear); Add("wing1R", 0, 0, -0.3f * rear);
                    if (thrust > 0.3f && A.far.HasValue)
                        for (int k = 0; k < 2; k++) { float f = Random.value; var p = Vector3.Lerp(mouth, A.far.Value, f); p.y = Mathf.Max(0.6f, p.y); G.fx.Burst(p, f < 0.5f ? lair.breath : lair.glow, 6, 2 + f * 3); }
                }
                else if (A.k == "sweep")
                {
                    float raise = Env(u, 0, 0.55f, 0.7f, 0.82f), beat = Env(u, 0.72f, 0.82f, 0.88f, 1), swing = Mathf.Sin(Mathf.Clamp01((u - 0.5f) / 0.45f) * Mathf.PI * 2);
                    Add("wing1L", 0, 0, 0.75f * raise - 0.3f * beat); Add("wing1R", 0, 0, -0.75f * raise + 0.3f * beat);
                    Add("wing2L", 0, 0, 0.35f * raise - 0.1f * beat); Add("wing2R", 0, 0, -0.35f * raise + 0.1f * beat);
                    Add("chest", -0.08f * raise + 0.05f * beat, 0, 0); Add("neck1", -0.1f * raise, 0, 0);
                    for (int i = 1; i <= 7; i++) Add("tail" + i, 0, 0.28f * swing * (0.5f + i * 0.1f), 0);
                }
                else if (A.k == "bolt")
                {
                    float back = Env(u, 0, 0.25f, 0.28f, 0.4f), snap = Env(u, 0.28f, 0.36f, 0.55f, 1);
                    Add("neck1", -0.12f * back + 0.12f * snap, 0, 0); Add("head", -0.12f * back + 0.15f * snap, 0, 0); Add("jaw", 0.45f * snap, 0, 0);
                }
                else if (A.k == "roar")
                {
                    float up = Env(u, 0, 0.25f, 0.75f, 1), shake = Mathf.Sin(A.t * 30) * 0.03f * up;
                    Add("chest", -0.1f * up, 0, 0); Add("neck1", -0.3f * up, 0, 0); Add("neck2", -0.2f * up, shake, 0); Add("head", (T ? 0.05f : -0.3f) * up, shake, 0); Add("jaw", 0.75f * up, 0, 0);
                    Add("wing1L", 0, 0, 0.55f * up); Add("wing1R", 0, 0, -0.55f * up); Add("wing2L", 0, 0, 0.25f * up); Add("wing2R", 0, 0, -0.25f * up);
                    if (T) { Add("neck1", 0.08f * up, 0, 0); Add("wing1R", 0, 0, -0.2f * up); }
                }
            }
            else if (A != null && live <= 0.5f) act = null;
            // slain: the head goes down to the ground, the wings sag open, the tail lies still
            float kk = down;
            if (kk > 0.001f)
            {
                if (T) { Add("neck1", 0.08f * kk, 0.1f * kk, 0); Add("neck2", 0.05f * kk, 0.15f * kk, 0); Add("head", 0.06f * kk, 0.25f * kk, -0.15f * kk); Add("wing1L", 0, 0, -0.2f * kk); Add("wing1R", 0, 0, 0.05f * kk); }
                else
                {
                    Add("chest", 0.18f * kk, 0, 0.04f * kk); Add("neck1", 0.4f * kk, 0.12f * kk, 0); Add("neck2", 0.3f * kk, 0.1f * kk, 0); Add("head", 0.25f * kk, 0, -0.2f * kk); Add("jaw", 0.3f * kk, 0, 0);
                    Add("wing1L", 0, 0, -0.35f * kk); Add("wing1R", 0, 0, 0.35f * kk); Add("wing2L", 0, 0, -0.25f * kk); Add("wing2R", 0, 0, 0.25f * kk);
                    Add("uarmL", 0.25f * kk, 0, 0); Add("uarmR", 0.25f * kk, 0, 0); Add("thighL", 0.15f * kk, 0, 0); Add("thighR", 0.15f * kk, 0, 0);
                }
                for (int i = 1; i <= 7; i++) Add("tail" + i, 0.06f * kk, 0, 0);
            }
            foreach (var kv in rot) if (bones.TryGetValue(kv.Key, out var b)) b.localRotation = SoldierRig.FromThree(kv.Value.x, kv.Value.y, kv.Value.z);
        }
    }
}
