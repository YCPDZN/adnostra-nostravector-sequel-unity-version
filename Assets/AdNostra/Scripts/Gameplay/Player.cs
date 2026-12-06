using System.Collections.Generic;
using UnityEngine;

namespace AdNostra
{
    // You: an Ascendant. Warframe-style movement (sprint, slide, bullet jump, double-jump flip, aim glide, dodge roll)
    // and Souls combat (stamina, light/heavy attacks, block, parry, riposte, backstab, lock-on, Concord Flasks).
    // Port of main.js updateMotion / updatePlayer / startAttack / landAttack / defend / useAbility.
    public class Player
    {
        readonly Game G;
        public SaveData D;
        public ClassDef cls;
        public Data.ClassAttacks A;
        public SoldierRig rig;
        readonly RigInput ri = new RigInput();

        public Vector3 pos, vel, rollDir;
        public float vy, yaw, gy, radius = 0.5f;
        public float hp, en, st, stT, blockT, staggerT, invulnT, combatT, shield, shieldT, gcd, flaskT, atk, danceT;
        public float slideT = -1, rollT, bjT, flipT, landT, glideT, airCap, dustT;
        public bool landHard, glide, bjUsed, jumpHeld, qHeld, block, dead, critNext, flaskDone;
        public int airJumps = 1, combo;
        public Remnant lockOn, target;
        public readonly Dictionary<string, float> cds = new Dictionary<string, float>();
        public bool alive => !dead;

        public class AttackState { public string kind; public Data.AttackDef def; public float t; public bool hit; public string special; public Remnant tgt; public string queued; }
        public AttackState atkS;

        public float MaxHp => Mathf.Round(cls.hp * (1 + 0.1f * (D.level - 1)) + 20 * Mathf.Clamp(D.armour, 0, 9));
        public float MaxEn => cls.en;
        public float MaxSt => 100 + 2 * (D.level - 1);
        public const int MAX_TUNING = 10;   // weapon tuning: +10% a rank, up to +100%
        public float DmgScale => (1 + 0.12f * (D.level - 1)) * (1 + 0.1f * Mathf.Min(D.wpn, MAX_TUNING));
        public Color Energy => Mats.Hex(D.visor);
        public Color ClassColour => Mats.Hex(cls.color);

        public Player(Game g, SaveData save, Vector3 at)
        {
            G = g; D = save;
            cls = Data.Class(D.cls);
            A = Data.Attacks.TryGetValue(cls.id, out var a) ? a : Data.Attacks["vanguard"];
            rig = Models.Rig(Appearance.ModelFor(Races.Get(D.race), D.gender), cls.weapon, Energy, Energy);
            Appearance.Apply(rig, D);   // the Ascendant maker's choices: build, face, cape, colours
            rig.group.name = "Player · " + D.name;
            pos = at; yaw = Mathf.PI; // facing the Governor's dais
            hp = MaxHp; en = MaxEn; st = MaxSt;
        }

        public bool Busy => atkS != null || flaskT > 0 || staggerT > 0;
        bool Grounded => pos.y <= gy + 0.001f && vy <= 0.001f;

        public void ResetMotion()
        {
            vel = Vector3.zero; vy = 0; slideT = -1; rollT = 0; bjT = 0; flipT = 0; landT = 0; glide = false; glideT = 0; airJumps = 1; bjUsed = false;
        }

        bool SpendSt(float n)
        {
            if (st <= 0) { G.Msg("Out of stamina"); return false; }
            st -= n; stT = Data.Soul.delay; return true; // any stamina left starts a move; it may go negative
        }

        // ---------------------------------------------------------------- movement
        public void Jump()
        {
            if (dead || !G.Playing) return;
            jumpHeld = true; if (Busy) return;
            if (Grounded)
            {
                if (slideT >= 0 || qHeld) { BulletJump(); return; }
                if (rollT > 0) return;
                vy = Data.Mv.jump; airCap = vel.magnitude; landT = 0;
            }
            else if (airJumps > 0)
            {
                airJumps--; vy = Data.Mv.airJump; flipT = 1e-4f; glideT = 0;
                var d = G.InputDir();
                if (d.HasValue) { float sp = Mathf.Max(vel.magnitude, Data.Mv.run); vel = d.Value * sp; airCap = Mathf.Max(airCap, sp); }
            }
        }

        void BulletJump()
        {
            if (!SpendSt(Data.Soul.bjump)) return;
            var d = G.InputDir() ?? G.CamForward();
            vel = d * Data.Mv.bjH; vy = Data.Mv.bjV; airCap = Data.Mv.bjH; bjT = 1e-4f; bjUsed = true; slideT = -1; landT = 0; airJumps = 1; glideT = 0;
            yaw = Mathf.Atan2(d.x, d.z);
            G.fx.Ring(pos, Energy, 2.6f, 0.35f); G.fx.Burst(pos + Vector3.up * 0.4f, Energy, 18, 4); G.fx.Burst(pos + Vector3.up * 0.1f, Mats.Hex(0xc9a160), 10, 2.5f);
        }

        public void Crouch(bool down)
        {
            qHeld = down;
            if (!down || dead || !G.Playing) return;
            if (pos.y > gy + 0.001f || rollT > 0 || slideT >= 0) return;
            float sp = vel.magnitude;
            if (sp > 6) { slideT = 0; landT = 0; vel *= (Mathf.Max(sp, Data.Mv.sprint) + Data.Mv.slideBoost) / sp; }
            else
            {
                if (atkS != null && atkS.hit) atkS = null; // a roll can cut the end of a swing short
                if (Busy || !SpendSt(Data.Soul.roll)) return;
                var d = G.InputDir() ?? new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw));
                rollT = 1e-4f; rollDir = d; yaw = Mathf.Atan2(d.x, d.z); landT = 0;
            }
        }

        void Land()
        {
            float impact = vy;
            airJumps = 1; glideT = 0; glide = false; bjT = 0; flipT = 0; bjUsed = false;
            if (impact < Data.Mv.hardLand)
            {
                landT = 1e-4f; landHard = true; vel *= 0.2f;
                G.fx.Ring(pos, Mats.Hex(0xc9a160), 3.2f, 0.5f); G.fx.Burst(pos + Vector3.up * 0.15f, Mats.Hex(0xc9a160), 22, 3.5f); G.fx.Burst(pos + Vector3.up * 0.3f, Energy, 10, 2);
            }
            else { landT = 1e-4f; landHard = false; if (impact < -6) G.fx.Burst(pos + Vector3.up * 0.1f, Mats.Hex(0xc9a160), 6, 1.5f); }
            if (qHeld && vel.magnitude > 6) { slideT = 0; landT = 0; landHard = false; } // land straight into a slide
        }

        void Motion(float dt)
        {
            var d = G.InputDir();
            bool sprint = G.Sprint && st > 0 && !block && !Busy && lockOn == null;
            float slow = staggerT > 0 ? 0 : atkS != null ? 0.15f : flaskT > 0 ? 0.35f : block ? 0.45f : lockOn != null ? 0.75f : 1;
            gy = G.home != null ? G.home.Ground(pos) : 0;   // the top of a block you built, or the ground
            bool grounded = pos.y <= gy + 0.001f && vy <= 0;
            if (flipT > 0 && (flipT += dt) >= SoldierRig.FLIP) flipT = 0;
            if (bjT > 0 && (bjT += dt) >= SoldierRig.BJ) bjT = 0;
            if (landT > 0 && (landT += dt) >= (landHard ? SoldierRig.LAND_HARD : SoldierRig.LAND_SOFT)) landT = 0;
            if (rollT > 0)
            {
                rollT += dt; float u = Mathf.Min(1, rollT / SoldierRig.ROLL);
                vel = rollDir * Data.Mv.rollSpeed * (1 - 0.55f * u);
                if (rollT >= SoldierRig.ROLL) { rollT = 0; vel *= 0.6f; }
            }
            else if (slideT >= 0)
            {
                slideT += dt;
                float sp = vel.magnitude; sp = Mathf.Max(0, sp - Data.Mv.slideFric * dt * (sp > Data.Mv.sprint ? 1.6f : 1));
                if (sp > 0.01f)
                {
                    float y = Mathf.Atan2(vel.x, vel.z);
                    if (d.HasValue) { float dd = Mathf.DeltaAngle(y * Mathf.Rad2Deg, Mathf.Atan2(d.Value.x, d.Value.z) * Mathf.Rad2Deg) * Mathf.Deg2Rad; y += Mathf.Clamp(dd, -2.2f * dt, 2.2f * dt); }
                    vel = new Vector3(Mathf.Sin(y) * sp, 0, Mathf.Cos(y) * sp);
                }
                if (!qHeld || sp < Data.Mv.slideMin || !grounded) slideT = -1;
                if ((dustT -= dt) <= 0) { dustT = 0.07f; G.fx.Burst(pos + Vector3.up * 0.08f, Mats.Hex(0xc9a160), 3, 1.4f); }
            }
            else if (grounded)
            {
                bool locked = landT > 0 && landHard && landT < SoldierRig.LAND_HARD * 0.55f; // hero landings plant you for a beat
                Vector3 want = d.HasValue && !locked ? d.Value * ((sprint ? Data.Mv.sprint : Data.Mv.run) * slow) : Vector3.zero;
                if (sprint && d.HasValue && vel.magnitude > Data.Mv.run) { st -= Data.Soul.sprint * dt; stT = Mathf.Max(stT, 0.3f); }
                Vector3 diff = want - vel; float step = (d.HasValue && !locked ? Data.Mv.accel : Data.Mv.brake) * dt, dl = diff.magnitude;
                if (dl <= step) vel += diff; else vel += diff * (step / dl);
            }
            else if (d.HasValue)
            {   // in the air: keep the momentum, steer a little
                vel += d.Value * Data.Mv.airAccel * dt;
                float cap = Mathf.Max(airCap, Data.Mv.run), l = vel.magnitude; if (l > cap) vel *= cap / l;
            }
            pos += vel * dt;
            // vertical: gravity, or a slow aim glide while jump is held on the way down
            bool airborne = pos.y > gy + 0.001f || vy > 0;
            glide = airborne && jumpHeld && vy < 0 && glideT < Data.Mv.glideMax && (airJumps == 0 || bjUsed) && rollT == 0;
            if (glide) { glideT += dt; vy = Mathf.Max(vy - Data.Mv.g * 0.3f * dt, -Data.Mv.glideFall); vel *= 1 - dt * 0.2f; }
            else vy -= Data.Mv.g * dt;
            pos.y += vy * dt;
            if (pos.y <= gy) { if (airborne && vy < 0) Land(); pos.y = gy; vy = 0; }
            Blockers.Resolve(ref pos, radius);
            if (G.home != null) { G.home.Push(ref pos, ref vy, radius); gy = G.home.Ground(pos); }
            G.world.KeepInside(ref pos);
            // facing: along the motion for moves, toward the input otherwise
            float hsp = vel.magnitude;
            if (atkS != null || flaskT > 0 || staggerT > 0) { }
            else if (rollT > 0 || slideT >= 0 || bjT > 0 || (airborne && hsp > 2)) { if (hsp > 0.5f) yaw = Mathf.Atan2(vel.x, vel.z); }
            else if (lockOn != null && lockOn.alive) FaceTo(lockOn.pos);
            else if (d.HasValue && hsp > 0.3f) yaw = Mathf.Atan2(d.Value.x, d.Value.z);
            if (d.HasValue) danceT = 0;
        }

        public void FaceTo(Vector3 p) { yaw = Mathf.Atan2(p.x - pos.x, p.z - pos.z); }

        // ---------------------------------------------------------------- per frame
        float shownYaw;
        public void Update(float dt)
        {
            D.played += dt;
            gcd = Mathf.Max(0, gcd - dt);
            var keys = new List<string>(cds.Keys);
            foreach (var k in keys) cds[k] = Mathf.Max(0, cds[k] - dt);
            combatT = Mathf.Max(0, combatT - dt);
            if (shieldT > 0) { shieldT -= dt; if (shieldT <= 0) shield = 0; }
            if (dead) { Animate(dt); return; }
            en = Mathf.Min(MaxEn, en + 9 * dt);
            stT -= dt; if (stT <= 0 && atkS == null && rollT <= 0) st = Mathf.Min(MaxSt, st + Data.Soul.regen * (block ? 0.35f : 1) * dt);
            blockT += dt; staggerT = Mathf.Max(0, staggerT - dt); invulnT = Mathf.Max(0, invulnT - dt);
            if (block && (Busy || rollT > 0)) block = false;
            if (!block && G.BlockHeld && !Busy && rollT <= 0) { block = true; blockT = 0; }
            if (!G.BlockHeld) block = false;
            UpdateAttack(dt); UpdateFlask(dt); UpdateLock(dt);
            if (combatT <= 0) hp = Mathf.Min(MaxHp, hp + MaxHp * 0.035f * dt);
            Motion(dt);
            atk = Mathf.Max(0, atk - dt); danceT = Mathf.Max(0, danceT - dt);
            Animate(dt);
        }

        void Animate(float dt)
        {
            float target = yaw + (danceT > 0 ? G.time * 6 : 0);
            shownYaw = Mathf.LerpAngle(shownYaw * Mathf.Rad2Deg, target * Mathf.Rad2Deg, 1 - Mathf.Exp(-dt * (danceT > 0 ? 50 : 14))) * Mathf.Deg2Rad;
            rig.group.transform.position = dead ? new Vector3(pos.x, 0.3f, pos.z) : pos;
            rig.group.transform.rotation = Quaternion.Euler(0, shownYaw * Mathf.Rad2Deg, 0) * (dead ? Quaternion.Euler(-90, 0, 0) : Quaternion.identity);
            ri.pos = pos; ri.yaw = shownYaw; ri.vy = vy; ri.gy = gy;
            ri.slideT = slideT; ri.rollT = rollT; ri.bjT = bjT; ri.flipT = flipT; ri.landT = landT; ri.landHard = landHard; ri.glide = glide;
            ri.block = block; ri.combat = combatT > 0; ri.dead = dead; ri.danceT = danceT;
            ri.atk = atk; if (pendingHint != null) { ri.actHint = pendingHint; pendingHint = null; }
            rig.Animate(ri, dt, G.time);
        }

        public void Emote(string hint) { if (!dead && !Busy) Act(hint); }

        string pendingHint;
        void Act(string hint) { pendingHint = hint; atk = 0.3f; } // the rising edge of atk starts the act on the rig

        // ---------------------------------------------------------------- attacks
        public Remnant AimTarget(float range, float cone = 1.1f)
        {
            if (lockOn != null && lockOn.alive && Flat(lockOn.pos - pos) - lockOn.radius <= range) return lockOn;
            var fwd = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw));
            var inp = G.InputDir(); if (inp.HasValue) fwd = inp.Value;
            Remnant best = null; float bs = float.MaxValue;
            foreach (var e in G.enemies)
            {
                if (!e.alive || (G.CatharsisFriend && !e.dragon)) continue;   // an enemy of Ad-Nostra doesn't aim at the Catharsis' creatures
                float dx = e.pos.x - pos.x, dz = e.pos.z - pos.z, h = Mathf.Sqrt(dx * dx + dz * dz), d = h - e.radius;
                if (d > range) continue;
                float ang = Mathf.Acos(Mathf.Clamp((dx * fwd.x + dz * fwd.z) / Mathf.Max(1e-4f, h), -1, 1));
                if (ang > cone && d > 1.2f) continue;
                float sc = d + ang * 3; if (sc < bs) { bs = sc; best = e; }
            }
            return best;
        }

        static float Flat(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.z * v.z);

        public void StartAttack(string kind)
        {
            if (dead || !G.Playing) return;
            if (atkS != null) { if (atkS.t > atkS.def.at + 0.05f && atkS.queued == null) atkS.queued = kind; return; } // chain the next swing
            if (Busy || rollT > 0 || slideT >= 0 || bjT > 0 || pos.y > gy + 0.05f) return;
            var def = kind == "heavy" ? A.heavy : A.light;
            string special = null; Remnant tgt = null;
            if (kind == "light" && !def.ranged)
            {
                foreach (var e in G.enemies)
                {
                    if (!e.alive || e.dragon || G.CatharsisFriend || Flat(pos - e.pos) - e.radius > 2.4f) continue;
                    if (e.ripT > 0) { special = "riposte"; tgt = e; break; }
                    if (!e.isBoss && !e.dragon && e.wind <= 0 && e.FacingAway(pos) && special == null) { special = "backstab"; tgt = e; }
                }
            }
            if (special == null && !SpendSt(def.st)) return;
            if (special != null) { st -= 8; stT = Data.Soul.delay; }
            tgt = tgt ?? AimTarget(def.ranged ? def.reach : def.reach + 2.5f);
            var foe = tgt == null ? G.AimHostile(def.ranged ? def.reach : def.reach + 2.5f) : null;   // a Legend coming for you (Game.Outlaw.cs)
            if (tgt != null) FaceTo(tgt.pos); else if (foe != null) FaceTo(foe.pos); else { var d = G.InputDir(); if (d.HasValue) yaw = Mathf.Atan2(d.Value.x, d.Value.z); }
            combo++;
            atkS = new AttackState { kind = kind, def = def, special = special, tgt = tgt };
            Act(special == "riposte" ? "riposte" : special == "backstab" ? (cls.id == "shade" ? "stabA" : "heavyH") : def.hints[combo % def.hints.Length]);
            combatT = 6; vel *= 0.3f;
            if (special != null) { invulnT = def.at + 0.35f; if (special == "riposte") { tgt.ripT = 0; tgt.stagT = Mathf.Max(tgt.stagT, 1.2f); } }
        }

        void UpdateAttack(float dt)
        {
            var S = atkS; if (S == null) return;
            S.t += dt;
            if (S.tgt != null && S.tgt.alive && S.t < S.def.at) FaceTo(S.tgt.pos); // track your target until the blow lands
            if (!S.hit && S.t >= S.def.at) { S.hit = true; LandAttack(S); }
            float end = S.special != null ? S.def.at + 0.45f : S.def.t;
            if (S.t >= end || (S.queued != null && S.t >= S.def.at + 0.12f && S.special == null))
            {
                var q = S.queued; atkS = null; if (q != null) StartAttack(q);
            }
        }

        Vector3 Hand => pos + Vector3.up * 1.4f + new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)) * 0.5f;

        void LandAttack(AttackState S)
        {
            var def = S.def;
            if (def.ranged)
            {
                var t = S.tgt != null && S.tgt.alive ? S.tgt : AimTarget(def.reach);
                var col = S.kind == "heavy" ? Color.white : ClassColour;
                var foe = t == null ? G.AimHostile(def.reach) : null;
                if (foe != null)
                {   // a shot at a Legend who's after you
                    G.fx.Bolt(Hand, () => foe.pos + Vector3.up * 1.2f, col, def.size, S.kind == "heavy" ? 44 : 34, () => { if (foe.alive) G.PlayerHitNpc(foe, def.dmg); });
                    return;
                }
                if (t != null) G.fx.Bolt(Hand, () => t.pos + Vector3.up * t.height * 0.6f, col, def.size, S.kind == "heavy" ? 44 : 34, () => { if (t.alive) G.PlayerHit(t, def.dmg, def.poise); });
                else { var far = pos + new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)) * 22 + Vector3.up * 1.4f; G.fx.Bolt(Hand, () => far, col, def.size, 34, null); }
                return;
            }
            if (S.special != null)
            {
                var e = S.tgt; if (e == null || !e.alive) return;
                float mul = S.special == "riposte" ? Data.Soul.riposte : A.backstab;
                G.PlayerHit(e, def.dmg * mul, 60, true);
                G.fx.Float(e.pos, S.special == "riposte" ? "RIPOSTE" : "BACKSTAB", Mats.Hex(0xffd166), e.height + 0.4f, true);
                G.fx.Slash(e.pos + Vector3.up * e.height * 0.6f, Mats.Hex(0xffd166), 1.8f);
                G.fx.Burst(e.pos + Vector3.up * e.height * 0.6f, Mats.Hex(0xff5a6e), 30, 4);
                return;
            }
            int n = 0; float fx = Mathf.Sin(yaw), fz = Mathf.Cos(yaw);
            foreach (var e in G.enemies.ToArray())
            {
                if (!e.alive) continue;
                float dx = e.pos.x - pos.x, dz = e.pos.z - pos.z, d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d - e.radius > def.reach) continue;
                if (def.arc < 6 && d > 0.6f && Mathf.Acos(Mathf.Clamp((dx * fx + dz * fz) / d, -1, 1)) > def.arc / 2) continue;
                if (G.CatharsisFriend && !e.dragon) continue;   // your allies, as an enemy of Ad-Nostra
                G.PlayerHit(e, def.dmg, def.poise); n++;
                if (n <= 2) G.fx.Slash(e.pos + Vector3.up * e.height * 0.6f, ClassColour, S.kind == "heavy" ? 1.6f : 1.1f);
            }
            foreach (var h in G.HostileLegends().ToArray())
            {   // and the Legends who came for you
                float dx = h.pos.x - pos.x, dz = h.pos.z - pos.z, d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d - h.radius > def.reach) continue;
                if (def.arc < 6 && d > 0.6f && Mathf.Acos(Mathf.Clamp((dx * fx + dz * fz) / d, -1, 1)) > def.arc / 2) continue;
                G.PlayerHitNpc(h, def.dmg); n++;
                if (n <= 2) G.fx.Slash(h.pos + Vector3.up * 1.2f, ClassColour, S.kind == "heavy" ? 1.6f : 1.1f);
            }
        }

        // a Remnant's blow arriving: dodged, parried, blocked, or taken. Returns the damage still to take.
        public float Defend(float amt, Remnant src, bool melee, bool aoe)
        {
            if (invulnT > 0) return 0;
            if (rollT > 0 && rollT < SoldierRig.ROLL * Data.Soul.rollIframes) { G.fx.Float(pos, "DODGE", Mats.Hex(0x9fdcff), 2.3f); return 0; }
            if (!block || Busy || aoe || src == null) return amt;
            float dx = src.pos.x - pos.x, dz = src.pos.z - pos.z, l = Mathf.Max(1e-4f, Mathf.Sqrt(dx * dx + dz * dz));
            if ((Mathf.Sin(yaw) * dx + Mathf.Cos(yaw) * dz) / l < 0.3f) return amt; // from the side or behind
            var spark = pos + Vector3.up * 1.3f + new Vector3(dx / l, 0, dz / l) * 0.7f;
            if (melee && blockT < Data.Soul.parryWin && !src.isBoss && !src.dragon)
            {   // PARRY
                src.wind = 0; src.stagT = 2.6f; src.ripT = 2.6f; src.poise = src.poiseMax;
                G.fx.Float(src.pos, "PARRIED", Mats.Hex(0xffd166), src.height + 0.3f, true);
                G.fx.Burst(spark, Mats.Hex(0xffd166), 26, 4);
                combatT = 6; return 0;
            }
            float cost = Mathf.Max(8, amt * 1.1f);
            st -= cost; stT = Data.Soul.delay; combatT = 6;
            if (st < 0)
            {   // guard broken: staggered, and the rest of the blow gets through
                st = 0; block = false; staggerT = 1.0f; Act("guard");
                G.fx.Float(pos, "GUARD BROKEN", Mats.Hex(0xff9a3c), 2.5f); return amt * 0.6f;
            }
            G.fx.Burst(spark, Mats.Hex(0x9fdcff), 10, 2.5f);
            return amt * (1 - A.block);
        }

        // ---------------------------------------------------------------- flasks and lock-on
        public void UseFlask()
        {
            if (dead || Busy || rollT > 0) return;
            if (D.flasks <= 0) { G.Msg("Your flasks are empty: rest at a Concord Beacon"); return; }
            D.flasks--; flaskT = 1e-4f; flaskDone = false; Act("restore");
        }

        void UpdateFlask(float dt)
        {
            if (!(flaskT > 0)) return;
            flaskT += dt;
            if (!flaskDone && flaskT > Data.Soul.flaskDur * 0.55f)
            {
                flaskDone = true; float h = Mathf.Round(MaxHp * Data.Soul.flaskHeal); hp = Mathf.Min(MaxHp, hp + h);
                G.fx.Float(pos, "+" + h, Mats.Hex(0x4dff9a), 2.4f); G.fx.Burst(pos + Vector3.up, Mats.Hex(0x4dff9a), 24, 2);
            }
            if (flaskT >= Data.Soul.flaskDur) flaskT = 0;
        }

        public void ToggleLock()
        {
            if (dead) return;
            var fwd = G.CamForward();
            var list = new List<(Remnant e, float score)>();
            foreach (var e in G.enemies)
            {
                if (!e.alive) continue;
                float dx = e.pos.x - pos.x, dz = e.pos.z - pos.z, d = Mathf.Max(1e-4f, Mathf.Sqrt(dx * dx + dz * dz));
                if (d > 26) continue;
                float ang = Mathf.Acos(Mathf.Clamp((dx * fwd.x + dz * fwd.z) / d, -1, 1));
                if (ang < 1.2f || d < 6) list.Add((e, ang * 8 + d));
            }
            list.Sort((a, b) => a.score.CompareTo(b.score));
            if (lockOn != null && list.Count < 2) { SetLock(null); return; }
            if (list.Count == 0) { G.Msg("No enemies nearby"); return; }
            var next = list[0].e;
            if (lockOn != null) { int i = list.FindIndex(o => o.e == lockOn); next = list[(i + 1) % list.Count].e; }
            SetLock(next);
        }

        public void SetLock(Remnant e) { lockOn = e; target = e; }

        void UpdateLock(float dt)
        {
            var e = lockOn; if (e == null) return;
            if (!e.alive || Flat(pos - e.pos) > 32 || dead)
            {   // it fell or got away: move on to the next one close by, or let go
                Remnant nx = null; float bd = 12;
                if (!e.alive) foreach (var x in G.enemies) { if (!x.alive) continue; float d = Flat(pos - x.pos); if (d < bd) { bd = d; nx = x; } }
                SetLock(nx); return;
            }
            float want = Mathf.Atan2(-(e.pos.x - pos.x), -(e.pos.z - pos.z));
            float dy = Mathf.DeltaAngle(G.camYaw * Mathf.Rad2Deg, want * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            G.camYaw += dy * Mathf.Min(1, dt * 8); G.camPitch += (0.28f - G.camPitch) * Mathf.Min(1, dt * 3);
        }

        // ---------------------------------------------------------------- a targeted ability on a Legend (Game.Outlaw.cs)
        void AbilityOnLegend(AbilityDef ab, Npc foe, float range)
        {
            if (Flat(pos - foe.pos) - foe.radius > range) { G.Msg("Out of range"); return; }
            FaceTo(foe.pos);
            en -= ab.cost; cds[ab.id] = ab.cd; gcd = cls.gcd; combatT = 6; st -= 10; stT = Data.Soul.delay;
            Act(ab.id);
            var c = ClassColour; var at = foe.pos + Vector3.up * 1.2f;
            switch (ab.id)
            {
                case "judge": G.PlayerHitNpc(foe, ab.dmg); G.fx.Slash(at, Mats.Hex(0xe8c46a), 1.8f); G.fx.Ring(foe.pos, Mats.Hex(0xe8c46a), 3, 0.4f); break;
                case "chain":
                    G.fx.Bolt(Hand, () => foe.pos + Vector3.up * 1.2f, c, 0.14f, 60, null);
                    G.PlayerHitNpc(foe, ab.dmg);
                    foreach (var h in G.HostileLegends().ToArray()) if (h != foe && Flat(h.pos - foe.pos) < ab.jump) { G.PlayerHitNpc(h, ab.dmg * 0.75f); break; }
                    break;
                case "bleed": G.PlayerHitNpc(foe, ab.dmg + ab.dot * ab.dur * 0.6f); G.fx.Slash(at, Mats.Hex(0xff2b4a), 1); break;   // the bleed, taken up front
                case "blink":
                    {
                        G.fx.Burst(pos + Vector3.up, c, 20, 2);
                        var dir = pos - foe.pos; dir.y = 0; dir.Normalize();
                        var behind = foe.pos - dir * (foe.radius + 1.0f); behind.y = 0;
                        pos = behind; Blockers.Resolve(ref pos, radius); FaceTo(foe.pos); critNext = true;
                        G.fx.Burst(pos + Vector3.up, c, 20, 2); break;
                    }
                default: G.PlayerHitNpc(foe, ab.dmg); break;
            }
        }

        // ---------------------------------------------------------------- class abilities (1, 2)
        public void UseAbility(int i)
        {
            if (dead || !G.Playing) return;
            if (i >= cls.abil.Length) { UseFlask(); return; }
            var ab = cls.abil[i]; if (Busy || rollT > 0) return;
            cds.TryGetValue(ab.id, out float cd);
            if (cd > 0 || gcd > 0) { if (cd > 0) G.Msg("Ability not ready"); return; }
            if (en < ab.cost) { G.Msg("Not enough energy"); return; }
            Remnant t = target;
            if (t != null && G.CatharsisFriend && !t.dragon) t = null;   // not your allies
            float range = ab.range > 0 ? ab.range : cls.range;
            if (ab.target)
            {
                if (t == null || !t.alive)
                {
                    t = AimTarget(range + 2, 1.6f);
                    if (t == null) { var foe = G.AimHostile(range + 2, 1.6f); if (foe != null) AbilityOnLegend(ab, foe, range); else G.Msg("No target"); return; }
                    if (lockOn == null) target = t;
                }
                if (Flat(pos - t.pos) - t.radius > range) { G.Msg("Out of range"); return; }
                FaceTo(t.pos);
            }
            en -= ab.cost; cds[ab.id] = ab.cd; gcd = cls.gcd; combatT = 6; st -= 10; stT = Data.Soul.delay;
            Act(ab.id);
            var c = ClassColour;
            switch (ab.id)
            {
                case "judge":
                    G.PlayerHit(t, ab.dmg, 40); G.fx.Slash(t.pos + Vector3.up * t.height * 0.6f, Mats.Hex(0xe8c46a), 1.8f); G.fx.Ring(t.pos, Mats.Hex(0xe8c46a), 3, 0.4f); break;
                case "slam":
                    G.fx.Ring(pos, c, ab.radius, 0.45f);
                    foreach (var e in G.enemies.ToArray()) if (e.alive && !(G.CatharsisFriend && !e.dragon) && Flat(pos - e.pos) - e.radius < ab.radius) G.PlayerHit(e, ab.dmg, 20);
                    foreach (var h in G.HostileLegends().ToArray()) if (Flat(pos - h.pos) - h.radius < ab.radius) G.PlayerHitNpc(h, ab.dmg);
                    break;
                case "chain":
                    {
                        G.PlayerHit(t, ab.dmg, 0);
                        G.fx.Bolt(Hand, () => t.pos + Vector3.up * t.height * 0.6f, c, 0.14f, 60, null);
                        var last = t; var hit = new List<Remnant> { t };
                        for (int k = 0; k < 3; k++)
                        {
                            Remnant nx = null; float bd = ab.jump;
                            foreach (var e in G.enemies) { if (!e.alive || hit.Contains(e) || (G.CatharsisFriend && !e.dragon)) continue; float dd = Flat(last.pos - e.pos); if (dd < bd) { bd = dd; nx = e; } }
                            if (nx == null) break;
                            hit.Add(nx); var from = last.pos + Vector3.up * last.height * 0.6f; var to = nx;
                            G.fx.Bolt(from, () => to.pos + Vector3.up * to.height * 0.6f, c, 0.12f, 60, null);
                            G.PlayerHit(nx, ab.dmg * 0.75f, 0); last = nx;
                        }
                        break;
                    }
                case "restore":
                    {
                        float h = Mathf.Round(MaxHp * ab.heal); hp = Mathf.Min(MaxHp, hp + h);
                        G.fx.Float(pos, "+" + h, Mats.Hex(0x4dff9a), 2.4f); G.fx.Burst(pos + Vector3.up, Mats.Hex(0x4dff9a), 30, 2); G.fx.Ring(pos, Mats.Hex(0x4dff9a), 3, 0.6f);
                        break;
                    }
                case "bleed":
                    G.PlayerHit(t, ab.dmg, 0); t.dots.Add(new Remnant.Dot { dps = ab.dot * DmgScale * Game.PlScale(G.PlayerPL, t.pl), t = ab.dur, tick = 1 });
                    G.fx.Slash(t.pos + Vector3.up * t.height * 0.6f, Mats.Hex(0xff2b4a), 1); break;
                case "blink":
                    {
                        G.fx.Burst(pos + Vector3.up, c, 20, 2);
                        var dir = pos - t.pos; dir.y = 0; dir.Normalize();
                        var behind = t.pos - dir * (t.radius + 1.0f); behind.y = 0;
                        pos = behind; Blockers.Resolve(ref pos, radius); FaceTo(t.pos); critNext = true;
                        G.fx.Burst(pos + Vector3.up, c, 20, 2); break;
                    }
            }
        }

        public bool RollCrit()
        {
            if (critNext) { critNext = false; return true; }
            return Random.value < cls.crit;
        }

        public void Die()
        {
            ResetMotion(); hp = 0; dead = true; atkS = null; flaskT = 0; block = false; SetLock(null); D.deaths++;
        }

        public void Respawn(Vector3 at)
        {
            ResetMotion(); dead = false; hp = MaxHp; en = MaxEn; st = MaxSt; pos = at; shield = 0; D.flasks = D.flaskMax; target = null;
            G.fx.Burst(pos + Vector3.up, Mats.Hex(0x3ee6ff), 40, 3);
        }
    }
}
