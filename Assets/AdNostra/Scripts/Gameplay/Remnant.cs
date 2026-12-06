using System.Collections.Generic;
using UnityEngine;

namespace AdNostra
{
    // A Remnant of the Catharsis: Hollowed (the Catharsis aliens, catharsis_alien.glb), Echo Drones (ranged)
    // and the boss in the Crater. Port of main.js makeEnemy / updateEnemies / bossLogic.
    public class Remnant
    {
        public string type, name;
        public int level;
        public Vector3 spawn, pos;
        public bool alive = true, isBoss, temp, tagged, removed, chasing, returning;
        public float hp, maxHp, dmg, atkCd, atkR, speed, aggroR, xp, height, radius, respawn;
        public float atkT, wanderT, yaw, anim, move, deadT, atk;
        public float poiseMax, poise, poiseT, stagT, ripT, wind, windDur;
        public float slamT = 7; public int phase;
        public Vector3? wanderTo;
        public class Dot { public float dps, t, tick; }
        public readonly List<Dot> dots = new List<Dot>();

        public GameObject group;
        SoldierRig rig;
        Transform[] tail;          // the alien's tail bones (tail1..tail7), swayed here: the body animation doesn't reach them
        float tailPh;
        readonly RigInput ri = new RigInput();
        Transform body, ring, shell, orbit, core, armL, armR;
        GameObject glint;

        static readonly Color RED = Mats.Hex(0xff2b4a);

        // the variants that keep each district, and the dragons' Sworn (main.js VARIANTS, dragons.js DRAGON_VARIANTS)
        public class Variant { public string bas, name; public uint armor, accent; public float scale = 1, hp = 1, dmg = 1, speed = 1, aggro = 1, atkCd, radius; }
        public static readonly Dictionary<string, Variant> VARIANTS = new Dictionary<string, Variant>
        {
            { "rusthollow", new Variant { bas = "hollowed", name = "Rail-Yard Hollowed", armor = 0x2e1e14, accent = 0xff8a2b, scale = 1.12f, hp = 1.15f, dmg = 1.05f } },
            { "scrapdrone", new Variant { bas = "drone", name = "Scrap Drone", accent = 0xff8a2b, scale = 1.1f } },
            { "stalker", new Variant { bas = "hollowed", name = "Ashfall Stalker", armor = 0x18161a, accent = 0xb07bff, scale = 1.15f, hp = 1.1f, dmg = 1.15f, speed = 1.3f, aggro = 1.3f } },
            { "cinderdrone", new Variant { bas = "drone", name = "Cinder Drone", accent = 0xffb030, scale = 1.15f, hp = 1.1f } },
            { "brute", new Variant { bas = "hollowed", name = "Reservoir Brute", armor = 0x2a0a10, accent = 0xff2b4a, scale = 1.65f, hp = 2.1f, dmg = 1.5f, speed = 0.8f, atkCd = 2.3f, radius = 0.9f } },
            { "sentinel", new Variant { bas = "drone", name = "Catharsis Sentinel", accent = 0xff2b4a, scale = 1.5f, hp = 1.7f, dmg = 1.3f, radius = 1.2f } },
            { "roostsworn", new Variant { bas = "hollowed", name = "Roost-Sworn Hollowed", armor = 0x2a0c0c, accent = 0xff3a2a, scale = 1.3f, hp = 1.5f, dmg = 1.3f, atkCd = 2.0f, radius = 0.7f } },
            { "emberwing", new Variant { bas = "drone", name = "Emberwing Drone", accent = 0xff5a1e, scale = 1.35f, hp = 1.4f, dmg = 1.25f, radius = 1.1f } },
            { "dunesworn", new Variant { bas = "hollowed", name = "Dune-Sworn Hollowed", armor = 0x3a2c18, accent = 0xe8a040, scale = 1.3f, hp = 1.6f, dmg = 1.2f, speed = 0.9f, atkCd = 2.1f, radius = 0.7f } },
            // Antarctica's (World/Antarctica.cs)
            { "frosthollow", new Variant { bas = "hollowed", name = "Frostbound Hollowed", armor = 0xa9bfd2, accent = 0x7fe8ff, scale = 1.1f, hp = 1.2f, dmg = 1.05f, speed = 0.9f } },
            { "icedrone", new Variant { bas = "drone", name = "Rime Drone", accent = 0x9ff4ff, scale = 1.15f, hp = 1.1f } },
            { "glacierbrute", new Variant { bas = "hollowed", name = "Glacier Brute", armor = 0x22344a, accent = 0x5fd8ff, scale = 1.7f, hp = 2.3f, dmg = 1.5f, speed = 0.75f, atkCd = 2.4f, radius = 0.95f } },
            { "emberhollow", new Variant { bas = "hollowed", name = "Erebus Hollowed", armor = 0x1c1010, accent = 0xff6a1e, scale = 1.2f, hp = 1.4f, dmg = 1.25f, aggro = 1.2f } },
            { "sanddrone", new Variant { bas = "drone", name = "Sandstorm Drone", accent = 0xf0c060, scale = 1.35f, hp = 1.5f, dmg = 1.2f, radius = 1.1f } },
        };
        public string variant;
        public bool dragon;
        public int pl = 1;   // power level: the district's (dragons 8)

        protected Remnant() { }   // for the dragons, who build themselves

        // Remnants grow at the same rate you do: their health keeps pace with your damage (+12% a level)
        // and their blows keep pace with your health (+11% a level), so a fight at your own level feels
        // the same at level 2 as at level 28. Power level (PlScale) is what makes a district harder.
        public static float HpCurve(int level) => 1 + 0.12f * (level - 1);
        public static float DmgCurve(int level) => 1 + 0.11f * (level - 1);

        public Remnant(string type, int level, float x, float z, bool temp = false, string variant = null)
        {
            VARIANTS.TryGetValue(variant ?? "", out var V);
            if (V != null) type = V.bas;
            this.variant = variant;
            this.type = type; this.level = level; this.temp = temp;
            spawn = pos = new Vector3(x, 0, z);
            atkT = Random.Range(0.5f, 1.5f); wanderT = Random.Range(1f, 6f); yaw = Random.Range(0, 6.28f); anim = Random.Range(0, 10f);
            if (type == "hollowed")
            {
                name = level >= 4 ? "Beacon-Bound Hollowed" : "Hollowed";
                maxHp = Mathf.Round(110 * HpCurve(level)); dmg = 10 * DmgCurve(level); atkCd = 1.7f; atkR = 2.1f; speed = 3.4f + 0.25f * level; aggroR = 13; xp = 36 + 16 * level; height = 2.15f; radius = 0.55f; respawn = 16;
                var glowC = V != null ? Mats.Hex(V.accent) : RED;
                // the Catharsis alien in its own hide; a district's variant gives it a cast of that district's colour.
                // glowC lights its eyes and mouth (the model's emissive mask).
                Color? tint = V != null ? AlienTint(Mats.Hex(V.armor)) : (Color?)null;
                rig = Models.Rig("alien", "none", glowC, glowC, tint);
                group = rig.group;
                rig.model.localScale = Vector3.one * (2.15f / ALIEN_MODEL_HEIGHT);   // a Hollowed stands about 2.15 m
                tail = FindTail(rig.model);
                group.transform.localScale = Vector3.one * (V != null ? V.scale : 1 + level * 0.03f);
                ri.slow = 0.8f;
            }
            else if (type == "drone")
            {
                name = "Echo Drone";
                maxHp = Mathf.Round(80 * HpCurve(level)); dmg = 9 * DmgCurve(level); atkCd = 2.2f; atkR = 13; speed = 4.6f; aggroR = 16; xp = 42 + 17 * level; height = 3.5f; radius = 0.85f; respawn = 18;
                MakeDrone(V != null ? Mats.Hex(V.accent) : RED);
                if (V != null) group.transform.localScale = Vector3.one * V.scale;
            }
            else
            {
                name = "Remnant of the Catharsis"; isBoss = true;
                maxHp = 2600; dmg = 24 * DmgCurve(level); atkCd = 2.3f; atkR = 4.8f; speed = 3.3f; aggroR = 20; xp = 950; height = 8.4f; radius = 2.2f; respawn = 120;
                MakeBoss();
            }
            if (V != null)
            {
                name = V.name; maxHp = Mathf.Round(maxHp * V.hp); dmg *= V.dmg; speed *= V.speed; aggroR *= V.aggro;
                if (V.atkCd > 0) atkCd = V.atkCd; if (V.radius > 0) radius = V.radius;
                height = V.bas == "hollowed" ? 2 * V.scale : 3.3f * V.scale; xp = Mathf.Round(xp * 1.15f); respawn += 6;
            }
            hp = maxHp;
            var Gm = Game.I;   // the district's power level (the boss: one above the Crater)
            pl = Gm != null && Gm.world != null ? Game.ZonePL(Gm.world, spawn) : 1;
            if (isBoss) pl += 1;
            group.name = name;
            group.transform.position = pos;
            InitPoise();
            glint = Fx.I.Glint();
        }

        public void InitPoise()
        {
            poiseMax = isBoss ? 160 : type == "drone" ? 22 : 30;
            poise = poiseMax; poiseT = 0; stagT = 0; ripT = 0; wind = 0;
            windDur = isBoss ? 0.95f : type == "drone" ? 0.75f : 0.6f;
        }

        // ---------------------------------------------------------------- bodies
        void MakeDrone(Color glowC)
        {
            var g = new GameObject("drone"); group = g;
            body = new GameObject("body").transform; body.SetParent(g.transform, false); body.localPosition = new Vector3(0, 2.6f, 0);
            core = MeshKit.Part(body, MeshKit.Octahedron(), Mats.Glow(glowC, 3), Vector3.zero, new Vector3(0.42f, 0.55f, 0.42f)).transform;
            var shellMat = Mats.Solid(Mats.Hex(0x1d2229), 0.8f, 0.7f);
            shell = new GameObject("shell").transform; shell.SetParent(body, false);
            for (int i = 0; i < 3; i++) // a gimballed cage instead of the browser's wireframe shell
                MeshKit.Part(shell, MeshKit.Torus(0.72f, 0.018f, 4, 28), shellMat, Vector3.zero, Vector3.one, Quaternion.Euler(i == 1 ? 90 : 0, i * 60, i == 2 ? 90 : 0));
            ring = new GameObject("ring").transform; ring.SetParent(body, false);
            MeshKit.Part(ring, MeshKit.Torus(0.95f, 0.05f, 6, 32), Mats.Armor(0x39424d), Vector3.zero, Vector3.one, Quaternion.Euler(90, 0, 0));
            for (int i = 0; i < 3; i++)
            {
                var p = new GameObject("fin").transform; p.SetParent(ring, false); p.localRotation = Quaternion.Euler(0, i * 120, 0);
                MeshKit.Part(p, MeshKit.Box(), Mats.Armor(0x39424d), new Vector3(0.95f, 0, 0), new Vector3(0.08f, 0.5f, 0.35f));
            }
            MeshKit.Part(body, MeshKit.Sphere(10, 6), Mats.Glow(0xffe0e5, 4), new Vector3(0, 0, 0.42f), Vector3.one * 0.1f);
            MeshKit.Merge(shell); MeshKit.Merge(ring);
        }

        void MakeBoss()
        {
            var g = new GameObject("boss"); group = g;
            body = new GameObject("body").transform; body.SetParent(g.transform, false);
            var obs = Mats.Solid(Mats.Hex(0x14080b), 0.6f, 0.75f);
            var crim = Mats.Glow(RED, 3.2f);
            var oct = MeshKit.Octahedron();
            core = MeshKit.Part(body, oct, crim, new Vector3(0, 4.4f, 0), new Vector3(1.3f, 2.0f, 1.3f)).transform;
            for (int i = 0; i < 7; i++)
            {
                float a = i / 7f * Mathf.PI * 2;
                MeshKit.Part(body, oct, obs, new Vector3(-Mathf.Cos(a) * 1.35f, 4.2f + Random.Range(-0.6f, 0.6f), Mathf.Sin(a) * 1.35f), new Vector3(0.7f, Random.Range(1.6f, 2.6f), 0.5f),
                    SoldierRig.FromThree(Random.Range(-0.3f, 0.3f), -a, 0.25f * Mathf.Cos(a)));
            }
            MeshKit.Part(body, oct, obs, new Vector3(0, 7.0f, 0), new Vector3(0.8f, 1.1f, 0.8f));
            MeshKit.Part(body, MeshKit.Sphere(10, 6), Mats.Glow(0xffd0d8, 5), new Vector3(0, 7.05f, 0.62f), Vector3.one * 0.22f);
            foreach (int s in new[] { -1, 1 })
                MeshKit.Part(body, oct, obs, new Vector3(-0.9f * s, 1.7f, 0), new Vector3(0.5f, 1.9f, 0.5f), SoldierRig.FromThree(0, 0, 0.15f * s));
            var arms = new List<Transform>();
            foreach (int s in new[] { -1, 1 })
            {
                var p = new GameObject("arm").transform; p.SetParent(body, false); p.localPosition = new Vector3(-2.1f * s, 5.6f, 0);
                MeshKit.Part(p, oct, obs, new Vector3(0, -2, 0), new Vector3(0.45f, 2.4f, 0.45f));
                MeshKit.Part(p, oct, crim, new Vector3(0, -3.6f, 0), new Vector3(0.2f, 1.0f, 0.2f));
                arms.Add(p);
            }
            armL = arms[0]; armR = arms[1];
            orbit = new GameObject("orbit").transform; orbit.SetParent(body, false); orbit.localPosition = new Vector3(0, 4.4f, 0);
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * Mathf.PI * 2;
                MeshKit.Part(orbit, oct, i % 3 != 0 ? obs : crim, new Vector3(Mathf.Cos(a) * 3.2f, Random.Range(-1.5f, 1.5f), Mathf.Sin(a) * 3.2f), new Vector3(0.18f, 0.5f, 0.18f));
            }
        }

        // ---------------------------------------------------------------- per frame
        public virtual void Update(Game G, float dt)
        {
            var P = G.player;
            anim += dt;
            if (!alive)
            {
                glint.SetActive(false);
                deadT += dt;
                if (deadT < 2)
                {
                    if (rig != null) { ri.dead = true; ri.pos = pos; ri.yaw = yaw; rig.Animate(ri, dt, G.time); SwayTail(dt, true); }
                    group.transform.position = new Vector3(pos.x, -deadT * (type == "drone" ? 1.3f : 0.5f), pos.z);
                    group.transform.rotation = Quaternion.Euler(0, yaw * Mathf.Rad2Deg, 0) * Quaternion.Euler(Mathf.Min(1.4f, deadT * 2) * Mathf.Rad2Deg * (type == "drone" ? 0.7f : 0.6f), 0, 0);
                }
                else group.SetActive(false);
                if (temp && deadT > 2.2f) { Object.Destroy(group); Object.Destroy(glint); removed = true; return; }
                if (!temp && deadT > respawn)
                {
                    alive = true; hp = maxHp; pos = spawn; chasing = false; returning = false; tagged = false; phase = 0; deadT = 0;
                    group.SetActive(true); ri.dead = false; InitPoise();
                    G.fx.Burst(pos + Vector3.up, RED, 20, 2);
                }
                return;
            }
            // damage over time (Bleed Mark)
            for (int i = dots.Count - 1; i >= 0; i--)
            {
                var d = dots[i]; d.t -= dt; d.tick -= dt;
                if (d.tick <= 0) { d.tick = 1; G.HitEnemy(this, d.dps, false, 0, true); }
                if (d.t <= 0) dots.RemoveAt(i);
            }
            if (!alive) return;
            if (!chasing && World.South(pos) != World.South(P.pos)) { move = 0; return; }   // the other side of the sea sleeps (Antarctica or Ad-Nostra)

            // poise comes back once it hasn't been hit for a while; a stagger holds it in place
            if ((poiseT -= dt) <= 0) poise = poiseMax;
            ripT = Mathf.Max(0, ripT - dt);
            if (stagT > 0)
            {
                stagT -= dt; move = 0; wind = 0; Glint(0);
                float tilt = -0.28f * Mathf.Min(1, stagT * 3) + Mathf.Sin(G.time * 18) * 0.03f;
                Pose(G, dt, -tilt);
                return;
            }
            float leash = isBoss ? 40 : 44;
            // a Hawthorne loyalist (unless set against the Catharsis) is no prey of the Catharsis' creatures; the
            // dragons answer to nobody
            bool pSafe = G.world.SafeAt(P.pos) || (G.CatharsisFriend && !dragon);
            if (!chasing && !returning)
            {
                wanderT -= dt;
                if (wanderT <= 0) { wanderT = Random.Range(3f, 8f); wanderTo = spawn + new Vector3(Random.Range(-6f, 6f), 0, Random.Range(-6f, 6f)); }
                if (wanderTo.HasValue) { if (MoveToward(wanderTo.Value, speed * 0.35f, dt)) wanderTo = null; }
                else move = Mathf.Max(0, move - dt * 4);
                if (P.alive && !pSafe && Flat(P.pos - pos) < aggroR) Engage(G);
                else if ((aggroScanT -= dt) <= 0)
                {   // an Ascendant or an ally wandering into range
                    aggroScanT = 0.5f;
                    foreach (var b in G.npcs)
                        if (b.alive && !G.world.SafeAt(b.pos) && Flat(b.pos - pos) < aggroR) { Engage(G, b); break; }
                }
            }
            else if (chasing)
            {
                if (npcTarget != null && (!npcTarget.alive || G.world.SafeAt(npcTarget.pos))) npcTarget = null;   // it fell or got away: look for you instead
                bool onPlayer = npcTarget == null;
                Vector3 tp = onPlayer ? P.pos : npcTarget.pos;
                bool tAlive = onPlayer ? P.alive && !pSafe : true;
                if (!tAlive || Flat(pos - spawn) > leash) { chasing = false; returning = true; npcTarget = null; }
                else
                {
                    float reach = atkR + 0.5f;
                    bool inRange = Flat(pos - tp) <= reach;
                    if (wind > 0)
                    {   // winding up a blow: it turns to follow its target, but slowly, so you can roll round it
                        move = Mathf.Max(0, move - dt * 6);
                        float want = Mathf.Atan2(tp.x - pos.x, tp.z - pos.z), dy = Mathf.DeltaAngle(yaw * Mathf.Rad2Deg, want * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                        yaw += Mathf.Clamp(dy, -1.6f * dt, 1.6f * dt);
                        wind -= dt; Glint(1 - wind / windDur);
                        if (wind <= 0)
                        {   // the blow
                            Glint(0); atkT = atkCd; atk = 0.3f; ri.atk += 1; ri.actHint = Random.value < 0.5f ? "lightA" : "heavyH";
                            var nt = npcTarget;
                            float d = dmg * Random.Range(0.9f, 1.1f);
                            if (type == "drone")
                            {
                                if (nt == null) G.fx.Bolt(pos + Vector3.up * 2.6f, () => P.pos + Vector3.up * 1.2f, RED, 0.16f, 18, () => G.HitPlayer(d, this, false, false));
                                else G.fx.Bolt(pos + Vector3.up * 2.6f, () => nt.pos + Vector3.up * 1.2f, RED, 0.16f, 18, () => nt.TakeDamage(d, this));
                            }
                            else
                            {
                                Vector3 dd = tp - pos; dd.y = 0; float dist = dd.magnitude, front = dist > 0 ? (Mathf.Sin(yaw) * dd.x + Mathf.Cos(yaw) * dd.z) / dist : 1;
                                if (dist <= reach * 1.25f && front > 0.35f) { if (nt == null) G.HitPlayer(d, this, true, false); else nt.TakeDamage(d, this); }
                                else if (nt == null && dist < reach * 2.5f) G.fx.Float(pos, "MISS", Mats.Hex(0x9fdcff), height);
                            }
                        }
                    }
                    else
                    {
                        if (!inRange) MoveToward(tp, speed, dt, reach * 0.85f);
                        else { move = Mathf.Max(0, move - dt * 5); yaw = Mathf.Atan2(tp.x - pos.x, tp.z - pos.z); }
                        atkT -= dt;
                        if (inRange && atkT <= 0) wind = windDur; // the tell
                    }
                    if (isBoss) BossLogic(G, dt);
                }
            }
            else
            {   // returning home
                wind = 0; Glint(0);
                hp = Mathf.Min(maxHp, hp + maxHp * 0.25f * dt); dots.Clear(); tagged = false;
                if (MoveToward(spawn, speed * 1.6f, dt, 0.5f)) { returning = false; hp = maxHp; if (isBoss) { phase = 0; G.BossDisengage(); } }
            }
            // separation
            foreach (var o in G.enemies)
            {
                if (o == this || !o.alive) continue;
                float dx = pos.x - o.pos.x, dz = pos.z - o.pos.z, dd = Mathf.Sqrt(dx * dx + dz * dz), m = radius + o.radius;
                if (dd < m && dd > 0.001f) { pos.x += dx / dd * (m - dd) * 0.5f; pos.z += dz / dd * (m - dd) * 0.5f; }
            }
            Blockers.Resolve(ref pos, radius);
            Pose(G, dt, 0);
        }

        public Npc npcTarget;   // null: you
        float aggroScanT;

        // start a fight with you (who == null) or with an Ascendant / ally
        public virtual void Engage(Game G, Npc who = null)
        {
            if (chasing) return;
            chasing = true; returning = false; npcTarget = who;
            if (isBoss && who == null) G.BossEngage();
        }

        static float Flat(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.z * v.z);

        bool MoveToward(Vector3 dest, float spd, float dt, float stopAt = 0.2f)
        {
            Vector3 d = dest - pos; d.y = 0;
            float l = d.magnitude;
            if (l <= stopAt) { move = Mathf.Max(0, move - dt * 4); return true; }
            float step = Mathf.Min(l - stopAt, spd * dt);
            var next = pos + d / l * step;
            var W = Game.I != null ? Game.I.world : null;
            if (W != null && W.SafeAt(next) && !W.SafeAt(pos)) { move = Mathf.Max(0, move - dt * 4); return true; }   // Remnants never set foot in a sanctuary
            pos = next;
            yaw = Mathf.Atan2(d.x, d.z);
            move = Mathf.Min(1, spd / 4.5f);
            return false;
        }

        float shownYaw;
        void Pose(Game G, float dt, float tiltX)
        {
            float camD = Vector3.Distance(G.cam.transform.position, pos);
            bool vis = camD < Quality.charDist + (type == "drone" || isBoss ? 60 : 30);
            if (group.activeSelf != vis) group.SetActive(vis);
            if (!vis) return;
            shownYaw = Mathf.LerpAngle(shownYaw * Mathf.Rad2Deg, yaw * Mathf.Rad2Deg, 1 - Mathf.Exp(-dt * 8)) * Mathf.Deg2Rad;
            group.transform.position = new Vector3(pos.x, 0, pos.z);
            group.transform.rotation = Quaternion.Euler(tiltX * Mathf.Rad2Deg, shownYaw * Mathf.Rad2Deg, 0);
            atk = Mathf.Max(0, atk - dt);
            if (rig != null)
            {
                ri.pos = pos; ri.yaw = shownYaw; ri.combat = chasing; ri.dead = false;
                ri.windK = wind > 0 ? 1 - wind / windDur : 0;
                rig.Animate(ri, dt, G.time, camD < Quality.charDist);
                if (camD < Quality.charDist) SwayTail(dt, false);
            }
            else if (type == "drone")
            {
                body.localPosition = new Vector3(0, 2.6f + Mathf.Sin(anim * 2) * 0.25f, 0);
                ring.localRotation *= Quaternion.Euler(0, dt * 115, 0);
                shell.localRotation *= Quaternion.Euler(dt * 30, -dt * 57, 0);
                body.localRotation = Quaternion.Euler(move * 14, 0, 0);
            }
            else
            {
                orbit.localRotation *= Quaternion.Euler(0, dt * 46, 0);
                body.localPosition = new Vector3(0, Mathf.Sin(anim) * 0.2f, 0);
                float k = atk > 0 ? Mathf.Sin((1 - atk / 0.3f) * Mathf.PI) : wind > 0 ? -0.6f * (1 - wind / windDur) : 0;
                armR.localRotation = Quaternion.Euler(1.6f * k * Mathf.Rad2Deg, 0, 0);
                armL.localRotation = Quaternion.Euler(-Mathf.Sin(anim * 0.7f) * 0.1f * Mathf.Rad2Deg, 0, 0);
                core.localRotation *= Quaternion.Euler(0, dt * 57, 0);
            }
        }

        void Glint(float k)
        {
            glint.SetActive(k > 0);
            if (k <= 0) return;
            var cam = Camera.main;
            glint.transform.position = new Vector3(pos.x, type == "drone" ? 3.2f : height * 0.92f * group.transform.localScale.y, pos.z);
            if (cam) glint.transform.rotation = cam.transform.rotation;
            float s = 0.35f + 0.9f * k + (k > 0.85f ? Mathf.Sin(Time.time * 60) * 0.25f : 0);
            if (isBoss) s *= 2.5f;
            glint.transform.localScale = Vector3.one * s;
        }

        void BossLogic(Game G, float dt)
        {
            slamT -= dt;
            if (slamT <= 0)
            {
                slamT = Random.Range(7f, 10f);
                var at = G.player.pos; at.y = 0;
                G.fx.Telegraph(at, 6, 1.8f, () =>
                {
                    G.fx.Ring(at, RED, 7, 0.5f); G.fx.Burst(at + Vector3.up * 0.5f, RED, 50, 6);
                    if (G.player.alive && Flat(G.player.pos - at) < 6) G.HitPlayer(dmg * 1.5f, this, false, true);
                });
            }
            float pct = hp / maxHp;
            if ((phase == 0 && pct < 0.6f) || (phase == 1 && pct < 0.3f))
            {
                phase++;
                G.Chat("The Remnant of the Catharsis: \"RISE. SERVE THE CATHARSIS.\"", Mats.Hex(0xff5a6e));
                for (int i = 0; i < 3; i++)
                {
                    float a = Random.Range(0, 6.28f);
                    var m = new Remnant("hollowed", 5, pos.x + Mathf.Cos(a) * 6, pos.z + Mathf.Sin(a) * 6, true);
                    m.chasing = true;
                    G.enemies.Add(m);
                    G.fx.Burst(m.pos + Vector3.up, RED, 30, 3);
                }
            }
        }

        // ---------------------------------------------------------------- the Catharsis alien
        const float ALIEN_MODEL_HEIGHT = 2.4f;   // catharsis_alien.glb's height in metres

        // a light cast of a variant's armour colour over the alien's own texture (the colours are dark, so take the hue)
        static Color AlienTint(Color c)
        {
            float m = Mathf.Max(0.01f, Mathf.Max(c.r, Mathf.Max(c.g, c.b)));
            var t = Color.Lerp(Color.white, new Color(c.r / m, c.g / m, c.b / m), 0.35f);
            t.a = 1;
            return t;
        }

        static Transform[] FindTail(Transform model)
        {
            var byName = new Dictionary<string, Transform>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (!byName.ContainsKey(t.name)) byName[t.name] = t;
            var list = new List<Transform>();
            for (int i = 1; i <= 16; i++)
            {
                if (!byName.TryGetValue("tail" + i, out var bone)) break;
                list.Add(bone);
            }
            return list.Count > 0 ? list.ToArray() : null;
        }

        // The tail sways slowly at rest, lashes faster on the move, rises while a blow winds up, and hangs limp in death.
        // Each link lags the one before it, so the motion runs down the tail as a wave.
        void SwayTail(float dt, bool dead)
        {
            if (tail == null) return;
            tailPh += dt * (dead ? 0 : 1.6f + 3.2f * move + (chasing ? 1.2f : 0));
            float amp = dead ? 0 : 7 + 9 * move + (wind > 0 ? 8 : 0);
            float lift = dead ? -4 : 4 * move + (wind > 0 && windDur > 0 ? 10 * (1 - wind / windDur) : 0);
            float k = 1 - Mathf.Exp(-dt * 10);
            for (int i = 0; i < tail.Length; i++)
            {
                if (!tail[i]) continue;
                float swing = Mathf.Sin(tailPh - i * 0.55f) * amp * (0.5f + (i + 1f) / tail.Length);
                var want = Quaternion.Euler(i == 0 ? lift : lift * 0.3f, swing, 0);
                tail[i].localRotation = Quaternion.Slerp(tail[i].localRotation, want, k);
            }
        }

        public virtual void Dispose()
        {
            if (group) Object.Destroy(group);
            if (glint) Object.Destroy(glint);
            removed = true;
        }

        public void Kill()
        {
            alive = false; hp = 0; deadT = 0; dots.Clear(); chasing = false; returning = false; wind = 0; npcTarget = null;
            if (glint) glint.SetActive(false);
        }

        public bool FacingAway(Vector3 from)
        {
            float dx = from.x - pos.x, dz = from.z - pos.z, l = Mathf.Sqrt(dx * dx + dz * dz);
            if (l < 1e-4f) return false;
            return (Mathf.Sin(yaw) * dx + Mathf.Cos(yaw) * dz) / l < -0.45f;
        }
    }
}
