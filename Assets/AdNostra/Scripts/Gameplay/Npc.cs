using System.Collections.Generic;
using UnityEngine;

namespace AdNostra
{
    // The people of Ad-Nostra who move about the world: the Mascars and the other legends (Orion, Malia, Nico, James,
    // Darius, Josiah, Tama), and the simulated Ascendants. Port of main.js's bots and ALLIES.
    //
    // They live in Concordia Plaza and set out from there: to hunt the districts their power level allows, to stand a
    // while in the Salt Lantern, or back home. Allies come to your aid when Remnants go for you, and will fight at your
    // side if you ask (up to three, one Mascar at a time). Malia heals you; Orion draws Remnants off you. Everyone
    // levels up from their kills, and gets back up in the plaza when they fall.
    //
    // Ines Alvarez (lairs) is the exception: she keeps to the dragons' lairs and nowhere else (see "the lairs" below).
    // The Traveller, a stranger who won't say who he is, goes about like the legends but walks with no one. So does
    // Augustus Mentar, President of the Human Federation of Sol: power level 11, the strongest of them all.
    public class Npc
    {
        public string id, name, title, cls, guild = "", who, linesKey, weapon;
        public string race = "human";   // bots and Residents (Races.All)
        public string gender = "male";
        // where they come from (Races.Home): a Resident's is the one you chose; another Ascendant's is settled by their name
        public string Home => (resSave != null ? Races.HomeOf(resSave) : Races.HomeFor(race, Bios.Hash((name ?? "") + "|home")))?.name;
        string bio;
        // who they say they are (Bios.cs): a Resident's is the one you wrote; another Ascendant's is made up, the same
        // every time; the Legends' stories are in their own lines
        public string Bio => resSave != null ? resSave.bio : bio ?? (bio = Bios.For(name, race, cls, gender, Home));
        public bool ally, legend, mascar, noParty, grows, party, gun, lairs;
        // another Ascendant who answered your call for help (Game.Social.cs): in your group for a while, then home.
        // 'asked' when it was they who asked you; helpKills, what you killed together
        public bool helper, asked; public float helperT; public int helpKills;
        // Deputy Governor for the day (Deputy.cs): on the dais, giving out the Governor's orders, not joining parties
        public Deputy.Info deputy;
        string keepTitle, keepWho; bool keepNoParty; Vector3 daisSpot;
        public int level = 1, pl = 1, xp;
        public float hp, maxHp, dmg, reach = 2.2f, atkMin = 1.4f, atkMax = 1.9f, respawnT = 45, height = 2;
        public Vector3 pos; public float yaw; public bool alive = true; public float radius = 0.5f;
        public string state = "idle", next = "idle", act = "plaza";
        public float actT, idleT, atkT, thinkT, supT, medT, hitT, talkT, deadT, chatAge;
        public int swings;
        public Color glow;
        public List<(string label, string key)> topics = new List<(string, string)>();
        public string lounge;
        public readonly List<Vector3> path = new List<Vector3>();
        public Remnant target;
        public SoldierRig rig;
        readonly RigInput ri = new RigInput();
        (string state, string act, float actT, Vector3? dest)? resume;
        Vector3 lookAt; bool hasLook;
        float stuckClock; int stuckN; Vector3 lastP;
        Game G;

        public static readonly Color[] BOT_TINTS = { new Color(0.75f, 0.75f, 0.78f), new Color(0.62f, 0.6f, 0.58f), new Color(0.8f, 0.78f, 0.72f), new Color(0.55f, 0.6f, 0.68f), new Color(0.7f, 0.62f, 0.6f), Color.white };

        // ---------------------------------------------------------------- making them
        public static Npc Legend(Game g, Dictionary<string, object> d)
        {
            string model = d.S("model");
            if (!Models.Has(model)) return null; // without their model they simply aren't in the world
            var n = new Npc { G = g, ally = true, legend = true };
            n.id = d.S("id"); n.name = d.S("name"); n.title = d.S("title"); n.cls = d.S("cls"); n.who = d.S("who"); n.linesKey = d.S("lines");
            n.weapon = d.S("weapon"); n.gun = n.weapon == "gun" || n.weapon == "rifle";
            n.level = d.I("level", 15); n.pl = d.I("pl", 3); n.maxHp = d.F("hp", 600); n.dmg = d.F("dmg", 20); n.reach = d.F("reach", 2.4f);
            var cd = d.Floats("atkCd"); if (cd != null) { n.atkMin = cd[0]; n.atkMax = cd[1]; }
            n.mascar = d.B("mascar"); n.noParty = d.B("noParty"); n.grows = d.B("grows");
            n.glow = Mats.Hex(d.S("accent", "#8fe6ff")); n.lounge = d.S("lounge");
            var tl = d.A("topics"); if (tl != null) foreach (var t in tl) { var p = (List<object>)t; n.topics.Add(((string)p[0], (string)p[1])); }
            string[] hold = null; var hl = d.A("hold"); if (hl != null) { hold = new string[hl.Count]; for (int i = 0; i < hold.Length; i++) hold[i] = (string)hl[i]; }
            n.rig = Models.Rig(model, n.weapon, n.glow, null, null, hold);
            n.rig.style = GaitStyle.For(n.id);   // each of them walks like themselves
            if (d.B("ownWeapon") && n.rig.weaponR) Object.Destroy(n.rig.weaponR.gameObject); // his rifle is part of his model
            n.rig.group.name = n.name;
            LegendStore.Load(n);
            n.ApplyLevel(); n.hp = n.maxHp;
            n.pos = g.world.PlazaPoint();
            n.idleT = Random.Range(6f, 16f);
            n.lairs = d.B("lairs");
            if (n.lairs) { n.act = Random.value < 0.5f ? "tuldran" : "taiman"; n.pos = LairStop(n.act); n.ToLair(n.act, true); }
            return n;
        }

        public static Npc Bot(Game g, string name)
        {
            var classes = Data.D.classes;
            var c = classes[Random.Range(0, classes.Length)];
            var visorHex = Data.D.visors[Random.Range(0, Data.D.visors.Length)]; var visor = Mats.Hex(visorHex);
            var n = new Npc { G = g, id = "bot:" + name, name = name, cls = c.id, weapon = c.weapon };
            var guilds = Lines.List("GUILDS"); n.guild = guilds.Count > 0 ? guilds[Random.Range(0, guilds.Count)] : "";
            n.level = Random.Range(3, 19); n.pl = Mathf.Clamp(1 + n.level / 4, 1, 5);
            n.maxHp = 260 + n.level * 12; n.hp = n.maxHp; n.dmg = 6 + n.level * 0.7f; n.glow = Mats.Hex(c.color);
            // other Ascendants are of every race (humans the most); only the human armour takes a paint tint
            float rr = Random.value;
            var race = rr < 0.4f ? Races.All[0] : Races.All[1 + Mathf.Min(2, (int)((rr - 0.4f) / 0.2f))];
            n.race = race.id;
            var look = Appearance.Roll(race.id);
            n.gender = look.gender;
            // a human in the plain armour keeps one of the old paint tints; a picked armour colour replaces it
            n.rig = Models.Rig(Appearance.ModelFor(race, look.gender), c.weapon, Mats.Hex(c.color), visor, race.id == "human" && look.armourColour == "" ? BOT_TINTS[Random.Range(0, BOT_TINTS.Length)] : (Color?)null);
            look.visor = visorHex;
            Appearance.Apply(n.rig, look);
            n.rig.group.name = name;
            n.respawnT = 12;
            n.pos = g.world.PlazaPoint();
            n.idleT = Random.Range(2f, 20f);
            if (Random.value < 0.6f) { n.act = n.PickHuntZone(); n.pos = g.world.ZonePoint(n.act); n.state = "hunt"; n.actT = Random.Range(40f, 160f); }
            return n;
        }

        // one of your retired Ascendants, living in the city as an ally
        public SaveData resSave;
        public static Npc Resident(Game g, SaveData s)
        {
            var c = Data.Class(s.cls);
            var n = new Npc { G = g, ally = true, id = "res:" + s.id, name = s.name, title = "Resident of Ad-Nostra", who = "RESIDENT OF AD-NOSTRA", cls = c.id, weapon = c.weapon, linesKey = "RESIDENT_LINES", resSave = s };
            n.level = s.level; n.pl = Mathf.Max(1, s.armour); n.xp = s.xp; n.respawnT = 15;
            n.maxHp = Mathf.Round(c.hp * (1 + 0.1f * (s.level - 1)) * 1.6f); n.hp = n.maxHp; n.dmg = 6 + s.level * 1.4f; n.glow = Mats.Hex(c.color);
            n.race = Races.Get(s.race).id; n.gender = s.gender;
            n.rig = Models.Rig(Appearance.ModelFor(Races.Get(s.race), s.gender), c.weapon, Mats.Hex(c.color), Mats.Hex(s.visor));
            Appearance.Apply(n.rig, s);
            n.rig.group.name = s.name + " (Resident)";
            n.pos = g.world.PlazaPoint(); n.idleT = Random.Range(3f, 15f);
            if (Random.value < 0.6f) { n.act = n.PickHuntZone(); n.pos = g.world.ZonePoint(n.act); n.state = "hunt"; n.actT = Random.Range(40f, 160f); }
            return n;
        }

        // Tama grows the way you do; the others start at level 15 and their power level rises every five levels
        public void ApplyLevel()
        {
            if (!legend) return;
            if (grows) { pl = Mathf.Clamp(1 + (level - 1) / 5, 1, 6); maxHp = Mathf.Round(170 * (1 + 0.1f * (level - 1)) + 20 * pl); dmg = 7 * (1 + 0.12f * (level - 1)); }
            else
            {
                var b = LegendStore.Base(id);
                float k = 1 + 0.04f * (level - 15);
                // nobody climbs past 9; Augustus Mentar's 11 is his own, and stays 11
                pl = Mathf.Clamp(b.pl + Mathf.FloorToInt((level - 15) / 5f), 0, Mathf.Max(9, b.pl)); maxHp = Mathf.Round(b.hp * k); dmg = b.dmg * k;
            }
            // in office they hold the deputy's power level, or their own if they've already climbed past it; the level
            // and XP they earned in combat are untouched, so stepping down returns them to exactly where they were
            if (deputy != null) pl = Mathf.Max(pl, deputy.pl);
            hp = Mathf.Min(hp <= 0 ? maxHp : hp, maxHp);
        }

        public string Line(string key) => Lines.Get(linesKey ?? "RESIDENT_LINES", key, G.save != null ? G.save.name : null);

        // ---------------------------------------------------------------- per frame
        // take the dais for the day, or step down from it (level and XP never change here: only the power level for the
        // day, recomputed from their level by ApplyLevel when they step down)
        public void SetDeputy(Deputy.Info d, Vector3 spot)
        {
            if (d != null && deputy == null)
            {
                keepTitle = title; keepWho = who; keepNoParty = noParty;
                if (party) LeaveParty();
                deputy = d; daisSpot = spot;
                title = d.title; who = d.title.ToUpperInvariant(); noParty = true;
                state = "idle"; path.Clear(); target = null; resume = null;
                alive = true; deadT = 0;
                ApplyLevel(); hp = maxHp;
                pos = spot; yaw = Mathf.PI; shownYaw = yaw;
            }
            else if (d == null && deputy != null)
            {
                deputy = null;
                title = keepTitle; who = keepWho; noParty = keepNoParty;
                ApplyLevel(); hp = Mathf.Min(hp, maxHp);
                pos = G.world.PlazaPoint(); idleT = Random.Range(4f, 10f); state = "idle";   // steps down into the plaza
            }
        }

        public void Update(float dt)
        {
            talkT = Mathf.Max(0, talkT - dt);
            if (deputy != null)
            {   // on the dais: stand there, and turn to watch you when you come near (as Croxian does); an enemy of
                // Ad-Nostra in town brings them down off it (HostileCheck), and afterwards they walk back up
                var was = pos;
                if (!alive)
                {   // struck down by an enemy of the city: down for a while, then back on the dais
                    deadT += dt; Animate(dt);
                    if (deadT > respawnT) { alive = true; hp = maxHp; deadT = 0; state = "idle"; pos = daisSpot; G.fx.Burst(pos + Vector3.up, Mats.Hex(0x3ee6ff), 20, 2); }
                    return;
                }
                if (HostileCheck(dt)) { FaceMove(was, dt); Animate(dt); return; }
                if (Flat(pos - daisSpot) > 0.3f) { MoveToward(daisSpot, 7, dt, 0.1f); FaceMove(was, dt); Animate(dt); return; }
                pos = daisSpot;
                var P = G.player;
                if (P != null && Flat(P.pos - daisSpot) < 14) Face(P.pos); else yaw = Mathf.PI;
                Animate(dt);
                return;
            }
            var before = pos;
            if (!alive)
            {
                deadT += dt;
                Animate(dt);
                if (deadT > respawnT) Revive();
                return;
            }
            bool hunting = HostileCheck(dt);   // a Legend, and you an enemy of Ad-Nostra in town
            if (ally && !hunting) Support(dt);
            if (hunting) { }
            else if (party) Escort(dt);
            else if (state == "assist") Assist(dt);
            else
            {
                if (ally) AssistCheck(dt);
                switch (state)
                {
                    case "idle": if (lairs) ToLair(act, true); else Idle(dt); break;
                    case "travel": Travel(dt); break;
                    case "hunt": if (lairs) HuntLair(dt); else Hunt(dt); break;
                    case "lounge": Lounge(dt); break;
                    case "tram": Tram(); break;
                    case "regroup": Regroup(dt); break;
                }
            }
            // The walk cycle always plays forwards, so whenever they're actually on the move, they face the way
            // they're going. Looking at you (after a chat) or at a target only applies while they stand still;
            // otherwise a companion following you would moonwalk.
            Vector3 mv = pos - before; mv.y = 0;
            float spd = mv.magnitude / Mathf.Max(dt, 1e-4f);
            bool moving = spd > 0.8f && spd < 40;   // 40+: a teleport (catching up, reviving), not a step
            if (moving) yaw = Mathf.Atan2(mv.x, mv.z);
            else if (talkT > 0 && G.player != null) Face(G.player.pos);
            Animate(dt);
        }

        // ---------------------------------------------------------------- an enemy of Ad-Nostra (Game.Outlaw)
        // The Legends (and today's deputy, off the dais) attack an Ascendant whose bio is loyal to Hawthorne on sight, in
        // town: within ~30 m they turn, call it out, and come for you; they give up when you
        // leave town, fall, or get well away. Out in the districts and on the savannah they leave you be. Ines keeps to
        // the lairs and never comes into town.
        public bool hostile;

        bool HostileCheck(float dt)
        {
            var P = G.player;
            bool can = legend && !lairs && P != null && G.mode == Game.Mode.World && G.Outlaw;
            if (!can) { if (hostile) StopHostile(); return false; }
            bool inTown = G.InTown(P.pos);
            float d = Flat(P.pos - pos);
            if (!hostile)
            {
                if (!alive || P.dead || !inTown || d > 32) return false;
                hostile = true; resume = null; target = null; path.Clear(); thinkT = 0;
                if (party) LeaveParty(true);
                string shout = id == "tama" && G.Loyalist ? Lines.Any("TAMA_LOYALIST") : id == "traveller" ? Lines.Any("TRAVELLER_HOSTILE") : id == "augustus" ? Lines.Any("AUGUSTUS_HOSTILE") : Lines.Any("HOSTILE_SHOUTS");
                if (shout != null) G.Say(name, shout);
                G.Notify("UNDER ATTACK", name + " has turned on you", new Color(1f, 0.45f, 0.4f), null, null, 5, "hostile:" + id);
            }
            if (!alive || P.dead || !inTown || d > 70) { StopHostile(); return false; }
            HuntPlayer(dt);
            return true;
        }

        // your blow (Game.PlayerHitNpc): it lands in town too, where nothing else can hurt them
        public void TakeHit(float amt, bool crit)
        {
            if (!alive) return;
            int a = Mathf.Max(1, Mathf.RoundToInt(amt));
            hp -= a; hitT = 5;
            G.fx.Float(pos, a.ToString(), crit ? Mats.Hex(0xffd166) : Color.white, 2.3f, crit);
            if (hp <= 0) { Die(); G.LegendDown(this); }
        }

        void StopHostile()
        {
            hostile = false; target = null; path.Clear();
            if (alive && deputy == null && !party) GoHome();
        }

        void HuntPlayer(float dt)
        {
            var P = G.player;
            bool ranged = gun || Data.Class(cls).range > 5;
            float r = ranged ? 13 : reach + 0.4f, d = Flat(P.pos - pos);
            if (d > r)
            {
                if (d > 20)
                {   // across the streets: by the walk graph, re-planned now and then as you move
                    if ((thinkT -= dt) <= 0 || path.Count == 0) { thinkT = 1.5f; path.Clear(); path.AddRange(G.world.Route(pos, P.pos)); }
                    if (path.Count > 1) { if (MoveToward(path[0], 11, dt, 1.2f)) path.RemoveAt(0); Stuck(dt, true); return; }
                }
                path.Clear();
                MoveToward(P.pos, 10.5f, dt, r * 0.85f);
                return;
            }
            path.Clear(); Face(P.pos);
            if ((atkT -= dt) > 0) return;
            atkT = Random.Range(atkMin, atkMax) * 1.25f; ri.atk += 1; swings++;
            float dm = dmg * Random.Range(0.9f, 1.1f);
            if (id == "augustus") dm = Mathf.Min(dm, P.MaxHp * 0.3f);   // (at most doubled by power level: never one blow from full health)
            var self = this;
            if (gun)
            {
                ri.actHint = weapon == "rifle" ? "shootRifle" : "shoot";
                G.fx.Bolt(pos + Vector3.up * 1.4f, () => G.player != null ? G.player.pos + Vector3.up * 1.2f : self.pos, glow, 0.06f, 70, () => G.HitPlayerBy(self, dm, false));
                return;
            }
            if (ranged)
            {
                ri.actHint = "cast";
                G.fx.Bolt(pos + Vector3.up * 1.4f, () => G.player != null ? G.player.pos + Vector3.up * 1.2f : self.pos, glow, 0.12f, 30, () => G.HitPlayerBy(self, dm, false));
                return;
            }
            G.HitPlayerBy(this, dm, true);
            G.fx.Slash(P.pos + Vector3.up * 1.2f, glow, 1.2f);
        }

        // face the way they moved this frame (as Update does at its end)
        void FaceMove(Vector3 before, float dt)
        {
            Vector3 mv = pos - before; mv.y = 0;
            float spd = mv.magnitude / Mathf.Max(dt, 1e-4f);
            if (spd > 0.8f && spd < 40) yaw = Mathf.Atan2(mv.x, mv.z);
        }

        void Idle(float dt)
        {
            idleT -= dt;
            if (path.Count > 0) { if (MoveToward(path[0], 2.1f, dt, 0.6f)) path.RemoveAt(0); }
            else if (Random.value < dt * 0.15f) path.Add(G.world.PlazaPoint());
            if (idleT > 0 || talkT > 0) return;
            float r = Random.value;
            if (r < (legend ? 0.45f : 0.55f)) { act = PickHuntZone(); GoTo(G.world.ZonePoint(act), "hunt"); actT = Random.Range(40f, 160f); }
            else if (r < (legend ? 0.75f : 0.65f)) { act = "lantern"; GoTo(G.world.LanternSpot(lounge), "lounge"); actT = Random.Range(20f, 60f); }
            else idleT = Random.Range(6f, 16f);
        }

        void GoTo(Vector3 dest, string then)
        {
            path.Clear(); path.AddRange(G.world.Route(pos, dest));
            state = "travel"; next = then;
            hasLook = false;
        }

        void GoHome()
        {
            if (lairs) { ToLair(act, true); return; }   // her home is the lair she is watching
            act = "plaza"; GoTo(G.world.PlazaPoint(), "idle"); idleT = Random.Range(6f, 16f);
        }

        void Travel(float dt)
        {
            if (path.Count == 0) { state = next; if (state == "lounge") { var l = G.world.LanternLook(lounge); lookAt = l; hasLook = true; } return; }
            if (MoveToward(path[0], legend ? 7.5f : 9, dt, path.Count == 1 ? 0.5f : 1.4f)) path.RemoveAt(0);
            Stuck(dt, true);
        }

        void Hunt(float dt)
        {
            actT -= dt;
            if ((thinkT -= dt) <= 0)
            {
                thinkT = 0.5f;
                if (target == null || !target.alive || Flat(target.pos - pos) > 30)
                {
                    target = null; float bd = 24;
                    foreach (var e in G.enemies) { if (!e.alive || e.isBoss || e.dragon || (e == unreachable && Time.time < unreachableT)) continue; float d = Flat(e.pos - pos); if (d < bd) { bd = d; target = e; } }
                }
            }
            if (target != null && target.alive) { Fight(target, dt); return; }
            if (actT <= 0) { GoHome(); return; }
            if (path.Count == 0) path.Add(G.world.ZonePoint(act));
            if (MoveToward(path[0], 4.5f, dt, 0.8f)) path.Clear();
            else Stuck(dt, true);   // wedged on a wagon or a wall: sidestep, then pick somewhere else to walk to
        }

        void Lounge(float dt)
        {
            actT -= dt;
            ri.combat = false;
            if (hasLook && talkT <= 0) Face(lookAt);
            if (actT <= 0 && talkT <= 0) GoHome();
        }

        // ---------------------------------------------------------------- fighting (botFight)
        void Fight(Remnant t, float dt)
        {
            if (lairs && t is Dragon dg && !FlankOf(dg, dt)) return;   // into position first: behind its shoulder, never in front of it
            var c = Data.Class(cls);
            bool ranged = c.range > 5 && !gun;
            float r = (ranged || gun ? 14 : reach) + t.radius;
            if (Flat(pos - t.pos) > r) { MoveToward(t.pos, party ? 12 : legend ? 7.5f : 10, dt, r * 0.9f); Stuck(dt, true, t.pos); return; }
            fightStuck = 0;
            Face(t.pos);
            if (!t.chasing) t.Engage(G, this);
            atkT -= dt;
            if (atkT > 0) return;
            atkT = Random.Range(atkMin, atkMax); ri.atk += 1; swings++;
            float d = dmg * Random.Range(0.9f, 1.1f);
            if (lairs && t.dragon) d *= 1.5f;   // she has spent years learning where a dragon's scales part
            bool near = G.player != null && Flat(pos - G.player.pos) < 30;
            var self = this;
            if (ranged)
            {
                ri.actHint = "cast";
                G.fx.Bolt(pos + Vector3.up * 1.4f, () => t.pos + Vector3.up * t.height * 0.6f, glow, 0.12f, 30, () => G.HitEnemy(t, d, false, 0, false, self));
                return;
            }
            if (gun)
            {
                ri.actHint = weapon == "rifle" ? "shootRifle" : "shoot";
                var from = rig.weaponR != null ? rig.weaponR.TransformPoint(Weapons.Muzzle(weapon)) : rig.Bone("handR").position + new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)) * 0.75f;
                G.fx.Bolt(from, () => t.pos + Vector3.up * t.height * 0.6f, glow, 0.06f, 70, () => G.HitEnemy(t, d, false, 0, false, self));
                if (near) G.fx.Burst(from, glow, 6, 0.5f);
                return;
            }
            if (id == "orion" && swings % 5 == 0)
            {   // a wide greatsword sweep through everything around him
                ri.actHint = "judge";
                foreach (var e in G.enemies.ToArray()) if (e.alive && Flat(e.pos - pos) < 5 + e.radius) G.HitEnemy(e, d * (e == t ? 1.2f : 0.6f), false, 0, false, this);
                if (near) { G.fx.Ring(pos, glow, 5, 0.45f); G.fx.Slash(t.pos + Vector3.up * t.height * 0.6f, glow, 1.8f); }
                return;
            }
            G.HitEnemy(t, d, false, 0, false, this);
            if (lairs && swings % 2 == 0) G.fx.After(0.18f, () => { if (t.alive && alive) { G.HitEnemy(t, d * 0.6f, false, 0, false, self); if (near) G.fx.Slash(t.pos + Vector3.up * t.height * 0.6f, glow, 1.0f); } });   // the second blade
            if (id == "malia" && swings % 3 == 0) G.fx.After(0.22f, () => { if (t.alive && alive) { G.HitEnemy(t, d * 0.7f, false, 0, false, self); if (near) G.fx.Slash(t.pos + Vector3.up * t.height * 0.6f, glow, 0.9f); } });
            if (near && (ally || Random.value < 0.5f)) G.fx.Slash(t.pos + Vector3.up * t.height * 0.6f, glow, legend ? 1.3f : 0.9f);
        }

        public void TakeDamage(float amt, Remnant src)
        {
            if (!alive) return;
            if (G.world.SafeAt(pos)) return;   // sanctuary protects the Ascendants and allies too
            if (src != null) amt *= Game.PlScale(src.pl, pl);
            hp -= amt; hitT = 5;
            if (G.player != null && Flat(pos - G.player.pos) < 25) G.fx.Float(pos, "-" + Mathf.RoundToInt(amt), new Color(1, 0.6f, 0.6f, 0.8f), 2.3f);
            if (target == null && src != null && src.alive && (state == "hunt" || state == "idle" || state == "travel")) target = src;
            if (hp <= 0) Die();
        }

        void Die()
        {
            alive = false; hp = 0; deadT = 0; target = null; path.Clear(); resume = null; state = "dead";
            foreach (var e in G.enemies) if (e.npcTarget == this) e.npcTarget = null;
            bool near = G.player != null && Flat(pos - G.player.pos) < 45;
            if (ally && (party || legend || near))
            {
                var z = G.world.ZoneAt(pos);
                G.Chat(name + " has fallen" + (z != null ? " in " + Title(z.name) : " on the savannah") + ". " + (lairs ? "She will regroup at the " + Lair(act).name + " tram stop." : "They will return to Concordia Plaza."), new Color(0.8f, 0.8f, 0.8f));
                var l = Line("fallen"); if (near && l != null) G.fx.After(0.5f, () => G.Say(name, l));
            }
            else if (!ally && Random.value < 0.3f) G.fx.After(0.8f, () => G.Chat((helper ? "[Group] " : "[Zone] ") + name + ": " + new[] { "ugh", "rip", "that thing hits HARD", "brb corpse run", "nooo" }[Random.Range(0, 5)], new Color(0.75f, 0.85f, 1f), false));
        }

        static string Title(string s) => s.Length > 0 ? System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(s.ToLowerInvariant()) : s;

        void Revive()
        {
            alive = true; hp = maxHp; deadT = 0; target = null; path.Clear();
            pos = lairs ? LairStop(act) : G.world.PlazaPoint();
            G.fx.Burst(pos + Vector3.up, Mats.Hex(0x3ee6ff), 20, 2);
            if (party && G.player != null)
            {
                state = "escort";
                var l = Line("back"); if (l != null) G.Say(name, l);
            }
            else if (lairs) ToLair(act, true);
            else { state = "idle"; idleT = Random.Range(4f, 10f); }
        }

        // ---------------------------------------------------------------- at your side
        public void JoinParty()
        {
            party = true; resume = null; target = null; path.Clear(); if (alive) state = "escort";
            G.Chat(name + " is now fighting at your side.", new Color(0.8f, 0.8f, 0.8f));
            var l = Line("joinSay"); if (l != null) G.fx.After(0.7f, () => G.Say(name, l));
        }

        // answering a call for help: into your group, running to you
        public void JoinAsHelper(float secs, bool theyAsked)
        {
            helper = true; asked = theyAsked; helperT = secs; helpKills = 0;
            party = true; resume = null; target = null; path.Clear(); if (alive) state = "escort";
            G.Chat(name + " has joined your group.", new Color(0.8f, 0.8f, 0.8f));
        }

        public void LeaveParty(bool quiet = false)
        {
            if (World.South(pos)) { pos = G.world.FreeSpot(World.HARBOUR + new Vector3(0, 0, 10), 3, 10); path.Clear(); }   // parting in Antarctica: they take the ferry back
            if (helper)
            {   // a helper goes back to their own day
                helper = false; asked = false; party = false; target = null; path.Clear();
                if (alive) GoHome();
                if (!quiet) G.Chat(name + " has left your group.", new Color(0.8f, 0.8f, 0.8f));
                return;
            }
            party = false; target = null; path.Clear();
            if (alive) GoHome();
            if (quiet) return;
            G.Chat(name + " has left your side.", new Color(0.8f, 0.8f, 0.8f));
            var l = Line("partSay"); if (l != null) G.fx.After(0.6f, () => G.Say(name, l));
        }

        public void PlaceBeside(Player P)
        {
            var o = PartyOffset(P);
            pos = new Vector3(P.pos.x + o.x, 0, P.pos.z + o.z);
            Blockers.Resolve(ref pos, 0.4f);
        }

        static readonly float[][] SLOTS = { new[] { -1.9f, -2.2f }, new[] { 1.9f, -2.2f }, new[] { 0f, -3.9f }, new[] { -3.4f, -4.4f }, new[] { 3.4f, -4.4f } };   // three companions and two helpers
        Vector3 PartyOffset(Player P)
        {
            int i = Mathf.Max(0, G.Party().IndexOf(this));
            float sx = SLOTS[i % SLOTS.Length][0], fz = SLOTS[i % SLOTS.Length][1], s = Mathf.Sin(P.yaw), c = Mathf.Cos(P.yaw);
            // forward is (sin, cos) in Unity's yaw, right is (cos, -sin)
            return new Vector3(s * fz + c * sx, 0, c * fz - s * sx);
        }

        void Escort(float dt)
        {
            var P = G.player;
            if (P == null) return;
            if ((thinkT -= dt) <= 0) { thinkT = 0.3f; target = PickTarget(); }
            if (target != null && target.alive) { Fight(target, dt); return; }
            target = null;
            if (World.South(pos) != World.South(P.pos)) { PlaceBeside(P); path.Clear(); return; }   // across the sea: they came on the ferry
            float d = Flat(pos - P.pos);
            if (d > 40 && path.Count == 0 && !World.South(P.pos)) path.AddRange(G.world.Route(pos, P.pos));   // (the walk graph is the city's)
            if (d < 18) path.Clear();
            if (path.Count > 1) { if (MoveToward(path[0], 14.5f, dt, 1.2f)) path.RemoveAt(0); Stuck(dt, true); return; }
            var o = PartyOffset(P); var dest = new Vector3(P.pos.x + o.x, 0, P.pos.z + o.z); float dd = Flat(dest - pos);
            float sp = d > 16 ? 14.5f : Mathf.Clamp(P.vel.magnitude * 1.1f + dd * 0.8f, 3.5f, 14.5f);
            if (dd > 0.9f) { MoveToward(dest, sp, dt, 0.6f); Stuck(dt, dd > 6); }
            else { stuckN = 0; if (talkT <= 0) yaw = Mathf.LerpAngle(yaw * Mathf.Rad2Deg, P.yaw * Mathf.Rad2Deg, dt * 3) * Mathf.Deg2Rad; }
        }

        // whatever is going for you or your companions, near you; otherwise whatever you're fighting
        Remnant PickTarget()
        {
            var P = G.player; var anchor = P.dead ? pos : P.pos;
            if (target != null && target.alive && target.chasing && Flat(target.pos - anchor) < 30) return target;
            Remnant best = null; float bd = 1e9f;
            foreach (var e in G.enemies)
            {
                if (!e.alive || !e.chasing || (e.npcTarget != null && !e.npcTarget.party) || Flat(e.pos - anchor) > 30) continue;
                float d = Flat(e.pos - pos); if (d < bd) { bd = d; best = e; }
            }
            if (best != null) return best;
            var pt = P.target;
            if (!P.dead && pt != null && pt.alive && P.combatT > 0 && Flat(pt.pos - P.pos) < 30) return pt;
            return null;
        }

        // not in your party, but near when a Remnant goes for you: they drop what they were doing and help
        void AssistCheck(float dt)
        {
            if ((thinkT -= dt) > 0) return; thinkT = 0.4f;
            var P = G.player;
            if (P == null || P.dead || state == "lounge" || state == "dead" || Flat(pos - P.pos) > 30) return;
            if (legend && G.Outlaw) return;   // the Legends don't come to the aid of an enemy of Ad-Nostra
            if (lairs && (state == "regroup" || state == "tram" || Dragon.LairAt(P.pos) == null)) return;   // she does not leave the lairs
            var e = EnemyOnPlayer(24);
            if (e == null) return;
            resume = (state, act, actT, path.Count > 0 ? path[path.Count - 1] : (Vector3?)null);
            state = "assist"; target = e; path.Clear();
        }

        Remnant EnemyOnPlayer(float range)
        {
            Remnant best = null; float bd = range;
            foreach (var e in G.enemies)
            {
                if (!e.alive || !e.chasing || (e.npcTarget != null && !e.npcTarget.party)) continue;
                float d = Flat(e.pos - pos); if (d < bd) { bd = d; best = e; }
            }
            return best;
        }

        void Assist(float dt)
        {
            var P = G.player;
            if (target == null || !target.alive || !target.chasing) target = EnemyOnPlayer(24);
            if (target == null || P == null || P.dead || Flat(pos - P.pos) > 45)
            {
                target = null;
                if (resume.HasValue)
                {
                    var r = resume.Value; resume = null;
                    state = r.state; act = r.act; actT = r.actT;
                    if (r.state == "travel" && r.dest.HasValue) GoTo(r.dest.Value, next);
                    else if (r.state == "travel") GoHome();
                }
                else GoHome();
                return;
            }
            Fight(target, dt);
        }

        // Malia heals you, Orion pulls Remnants off you; everyone carries a medkit
        void Support(float dt)
        {
            supT = Mathf.Max(0, supT - dt); medT = Mathf.Max(0, medT - dt); hitT = Mathf.Max(0, hitT - dt);
            if (hitT <= 0) hp = Mathf.Min(maxHp, hp + maxHp * 0.03f * dt);
            bool near = G.player != null && Flat(pos - G.player.pos) < 30;
            if (hp < maxHp * 0.3f && medT <= 0)
            {
                medT = 30; float h = Mathf.Round(maxHp * 0.4f); hp = Mathf.Min(maxHp, hp + h);
                if (near) { G.fx.Burst(pos + Vector3.up, Mats.Hex(0x4dff9a), 14, 2); G.fx.Float(pos, "+" + h, Mats.Hex(0x4dff9a), 2.4f); }
            }
            var P = G.player;
            if (!legend || G.Outlaw || supT > 0 || P == null || P.dead || talkT > 0 || Flat(pos - P.pos) > (party ? 28 : 20)) return;
            if (id == "malia" && P.hp < P.MaxHp * 0.4f)
            {
                float amt = Mathf.Round(P.MaxHp * 0.22f);
                P.hp = Mathf.Min(P.MaxHp, P.hp + amt); supT = 24; ri.atk += 1; ri.actHint = "restore"; Face(P.pos);
                G.fx.Ring(P.pos, Mats.Hex(0x4dff9a), 2.4f, 0.6f); G.fx.Burst(P.pos + Vector3.up * 1.1f, Mats.Hex(0x4dff9a), 22, 2.2f);
                G.fx.Float(P.pos, "+" + amt, Mats.Hex(0x4dff9a), 2.7f);
                var l = Line("heal"); if (l != null) G.Say(name, l);
            }
            else if (id == "orion" && P.hp < P.MaxHp * 0.3f)
            {
                var foes = new List<Remnant>();
                foreach (var e in G.enemies) if (e.alive && e.chasing && e.npcTarget == null && Flat(e.pos - P.pos) < 20) foes.Add(e);
                if (foes.Count == 0) return;
                supT = 30; ri.atk += 1; ri.actHint = "slam";
                foreach (var e in foes) e.npcTarget = this;
                G.fx.Ring(pos, Mats.Hex(0xe8c46a), 6, 0.5f); G.fx.Float(pos, "HOLD THE LINE", Mats.Hex(0xe8c46a), 2.9f);
                var l = Line("taunt"); if (l != null) G.Say(name, l);
                if (!party && state != "assist") { resume = (state, act, actT, null); state = "assist"; }
                target = foes[0];
            }
        }

        // a share of a kill, as you'd get it, scaled down for Remnants far below them
        public void GainXp(Remnant e)
        {
            if (level >= 30) return;
            float x = e.xp; int diff = level - e.level; if (diff >= 4) x *= 0.2f; else if (diff >= 2) x *= 0.6f;
            xp += Mathf.RoundToInt(x);
            while (xp >= Data.XpNext(level) && level < 30)
            {
                xp -= Data.XpNext(level); level++;
                int oldPl = pl;
                if (legend) ApplyLevel();
                else if (resSave != null) { var c = Data.Class(cls); maxHp = Mathf.Round(c.hp * (1 + 0.1f * (level - 1)) * 1.6f); dmg = 6 + level * 1.4f; resSave.level = level; resSave.xp = xp; resSave.Save(); }
                else { maxHp = 260 + level * 12; dmg = 6 + level * 0.7f; pl = Mathf.Clamp(1 + level / 4, 1, 5); }
                hp = maxHp;
                if (G.player != null && Flat(pos - G.player.pos) < 40) { G.fx.Ring(pos, Mats.Hex(0xe8c46a), 5, 1.1f); G.fx.Float(pos, "LEVEL UP", Mats.Hex(0xe8c46a), 2.8f, true); }
                if (ally) G.Chat(name + " has reached level " + level + (pl > oldPl ? " and power level " + pl : "") + "!", Mats.Hex(0x6fe3ff));
                if (resSave != null) G.Notify("RESIDENT LEVEL UP", name + " is now level " + level, Mats.Hex(0xe8c46a));   // one of your retired Ascendants
                if (legend) LegendStore.Save(G.npcs);
            }
        }

        // ---------------------------------------------------------------- where to go
        public string PickHuntZone()
        {
            if (lairs) return Random.value < 0.5f ? "tuldran" : "taiman";
            var l = new List<string>();
            // only districts they can walk to and know their way round: not the dragons' lairs (Ines's watch) nor
            // Antarctica across the sea. A high power level used to pick those often, and every one of them fell
            // through to "hunting" round Concordia Plaza, where nothing spawns, walking into the dais and the fountains
            foreach (var z in G.world.zones)
                if (z.pl > 0 && z.pl <= pl && z.pl >= pl - (legend ? 9 : 2) && z.id != "tuldran" && z.id != "taiman" && !World.South(z.c)) l.Add(z.id);
            if (id == "orion") l.Add("crater");
            return l.Count > 0 ? l[Random.Range(0, l.Count)] : "reservoir";
        }

        // ---------------------------------------------------------------- the lairs (Ines Alvarez)
        // She keeps to Tuldran's Roost and Taiman's Dune and nowhere else. In a lair she deals with the Sworn that come
        // at her, and otherwise goes for the dragon with her two energy swords from behind its shoulder: out of its
        // breath, which runs down the ground in front of it, and where its claws can't turn to reach; only its wing-and-
        // tail sweep finds her there. She holds its attention and wears it down while an Ascendant fights it, but she
        // won't finish one alone: with no Ascendant in the lair she pulls back once it is down to 40%, and it heals
        // while it is left in peace. Badly hurt with her medkit spent, she falls back to the lair's tram stop, out of
        // its reach, and goes back in when she has recovered. Every few minutes she rides the tram to the other lair.
        static Dragon.Lair Lair(string id) { foreach (var L in Dragon.LAIRS) if (L.id == id) return L; return Dragon.LAIRS[0]; }

        // the lair's tram stop (as Places builds it), just outside the lair on the city side
        static Vector3 LairStop(string id)
        {
            var L = Lair(id);
            return L.c + (L.id == "taiman" ? new Vector3(-Dragon.LAIR_R - 16, 0, 12) : new Vector3(Dragon.LAIR_R + 16, 0, 12));
        }

        static Vector3 Fwd(Dragon.Lair L) => new Vector3(Mathf.Sin(L.yaw), 0, Mathf.Cos(L.yaw));
        static float DragonR(Dragon.Lair L) => L.length * 0.36f;   // as Dragon.Build

        // a spot on the dragon's flank, a little behind its shoulder
        static Vector3 Flank(Dragon.Lair L, float side, float dist)
        {
            var f = Fwd(L); var right = new Vector3(f.z, 0, -f.x);
            return L.c + right * side * dist - f * 3;
        }

        Vector3 lairDest;
        void ToLair(string id, bool walk = false)
        {
            if (string.IsNullOrEmpty(id) || (id != "tuldran" && id != "taiman")) id = Random.value < 0.5f ? "tuldran" : "taiman";
            var L = Lair(id);
            lairDest = Flank(L, Random.value < 0.5f ? 1 : -1, Random.Range(DragonR(L) + 12, 50));
            actT = Random.Range(240f, 420f); target = null;
            bool here = Dragon.LairAt(pos) == L || Flat(pos - LairStop(id)) < 40;
            string from = act; act = id;
            if (walk || here || (from != "tuldran" && from != "taiman")) { GoTo(lairDest, "hunt"); return; }
            GoTo(LairStop(from), "tram");   // the other lair is across the city: by tram, from this lair's stop
        }

        // off at the other lair's stop, and on into the lair
        void Tram()
        {
            pos = LairStop(act);
            if (G.player != null && Flat(pos - G.player.pos) < 60) G.fx.Burst(pos + Vector3.up, Mats.Hex(0x3ee6ff), 14, 2);
            GoTo(lairDest, "hunt");
        }

        void HuntLair(float dt)
        {
            actT -= dt;
            var L = Lair(act);
            if ((thinkT -= dt) <= 0)
            {
                thinkT = 0.5f;
                // the Sworn that come at her first, then the dragon, then whatever else keeps the lair
                Remnant best = null; float bd = 18;
                foreach (var e in G.enemies)
                {
                    if (!e.alive || e.dragon || e.isBoss || Dragon.LairAt(e.pos) != L) continue;
                    float d = Flat(e.pos - pos); if (d < bd) { bd = d; best = e; }
                }
                if (best == null) foreach (var e in G.enemies) if (e is Dragon dg && dg.lair == L && dg.alive) { best = dg; break; }
                if (best == null)
                {
                    bd = 70;
                    foreach (var e in G.enemies)
                    {
                        if (!e.alive || e.dragon || e.isBoss || Dragon.LairAt(e.pos) != L) continue;
                        float d = Flat(e.pos - pos); if (d < bd) { bd = d; best = e; }
                    }
                }
                target = best;
            }
            if (hp < maxHp * 0.3f && medT > 0) { StartRegroup(); return; }
            // she leaves the killing blow to the Ascendants: alone in the lair, she lets it go at 40% and falls back
            if (target is Dragon dk && dk.hp < dk.maxHp * 0.4f && (G.player == null || !G.player.alive || Dragon.LairAt(G.player.pos) != L)) { StartRegroup(); return; }
            if (target != null && target.alive) { Fight(target, dt); return; }
            if (actT <= 0) { ToLair(act == "tuldran" ? "taiman" : "tuldran"); return; }
            if (path.Count == 0) path.Add(Flank(L, Random.value < 0.5f ? 1 : -1, Random.Range(DragonR(L) + 12, 60)));
            if (MoveToward(path[0], 4.5f, dt, 0.8f)) path.Clear();
        }

        // into position behind the dragon's shoulder, within a blade's reach of it (its claws reach only what is level
        // with its shoulders or ahead of them, and its body is a wall about 0.3 of its length to either side); true
        // once she is there
        bool FlankOf(Dragon dg, float dt)
        {
            var right = new Vector3(dg.fwd.z, 0, -dg.fwd.x);
            float side = Vector3.Dot(pos - dg.pos, right) >= 0 ? 1 : -1;
            float rr = dg.radius + 1.2f, along = -0.55f * dg.radius, lat = Mathf.Sqrt(rr * rr - along * along);
            var spot = dg.pos + dg.fwd * along + right * side * lat;
            if (Flat(pos - spot) <= 3) return true;
            MoveToward(spot, 7.5f, dt, 2.5f);
            return false;
        }

        void StartRegroup()
        {
            target = null; path.Clear();
            GoTo(LairStop(act), "regroup");
            bool near = G.player != null && Flat(pos - G.player.pos) < 40;
            var l = Line("regroup"); if (near && l != null) G.Say(name, l);
        }

        // at the stop, out of the dragon's reach, until she has her strength back
        void Regroup(float dt)
        {
            if (Flat(pos - LairStop(act)) > 6) { GoTo(LairStop(act), "regroup"); return; }
            if (hp >= maxHp * 0.9f) GoTo(lairDest = Flank(Lair(act), Random.value < 0.5f ? 1 : -1, Random.Range(DragonR(Lair(act)) + 12, 50)), "hunt");
        }

        // ---------------------------------------------------------------- moving
        bool MoveToward(Vector3 dest, float speed, float dt, float stopAt)
        {
            Vector3 d = dest - pos; d.y = 0;
            float l = d.magnitude;
            if (l <= stopAt) return true;
            var dir = d / l;
            // steer round whatever is in the way
            if (Blockers.Blocked(pos.x + dir.x * 1.2f, pos.z + dir.z * 1.2f, 0.45f))
                foreach (float a in new[] { 35f, -35f, 70f, -70f, 105f, -105f })
                {
                    var r = Quaternion.Euler(0, a, 0) * dir;
                    if (!Blockers.Blocked(pos.x + r.x * 1.2f, pos.z + r.z * 1.2f, 0.45f)) { dir = r; break; }
                }
            pos += dir * Mathf.Min(l - stopAt, speed * dt);
            Blockers.Resolve(ref pos, 0.45f);
            yaw = Mathf.Atan2(dir.x, dir.z);
            return false;
        }

        // wedged on scenery: a companion catches up the quick way; anyone else sidesteps, to one side and then the
        // other (always the same side could push them back into the same wall). Hunting, they then walk somewhere
        // else; going for a Remnant they can't get round to, they give up on it after a few tries
        int stuckSide = 1, fightStuck; Remnant unreachable; float unreachableT;
        void Stuck(float dt, bool moving, Vector3? toward = null)
        {
            stuckClock += dt; if (stuckClock < 1) return; stuckClock = 0;
            float moved = Flat(pos - lastP); lastP = pos;
            if (!moving || moved > 1.2f) { stuckN = 0; return; }
            if (++stuckN < 3) return;
            stuckN = 0;
            if (party && G.player != null) { path.Clear(); PlaceBeside(G.player); G.fx.Burst(pos + Vector3.up, Mats.Hex(0x3ee6ff), 16, 2); return; }
            Vector3? goal = toward ?? (path.Count > 0 ? path[0] : (Vector3?)null);
            if (goal.HasValue)
            {
                var d = goal.Value - pos; d.y = 0;
                if (d.sqrMagnitude > 0.01f) { pos += Quaternion.Euler(0, 90 * stuckSide, 0) * d.normalized * 2; Blockers.Resolve(ref pos, 0.45f); }
                stuckSide = -stuckSide;
            }
            if (state == "hunt")
            {
                if (toward == null) path.Clear();
                else if (!lairs && ++fightStuck >= 3) { fightStuck = 0; unreachable = target; unreachableT = Time.time + 20; target = null; path.Clear(); }
            }
        }

        void Face(Vector3 p) { var d = p - pos; if (d.sqrMagnitude > 0.01f) yaw = Mathf.Atan2(d.x, d.z); }

        float shownYaw;
        void Animate(float dt)
        {
            bool visible = Vector3.Distance(G.cam.transform.position, pos) < Quality.charDist + 20;
            shownYaw = Mathf.LerpAngle(shownYaw * Mathf.Rad2Deg, yaw * Mathf.Rad2Deg, 1 - Mathf.Exp(-dt * 10)) * Mathf.Deg2Rad;
            var t = rig.group.transform;
            if (!alive) { t.position = new Vector3(pos.x, 0.3f, pos.z); t.rotation = Quaternion.Euler(0, shownYaw * Mathf.Rad2Deg, 0) * Quaternion.Euler(-90, 0, 0); }
            else { t.position = pos; t.rotation = Quaternion.Euler(0, shownYaw * Mathf.Rad2Deg, 0); }
            if (rig.group.activeSelf != visible) rig.group.SetActive(visible);
            // they never jump, so where they stand is the ground (a deputy on the dais is 1.2 m up and was drawn mid-jump)
            ri.pos = pos; ri.gy = pos.y; ri.yaw = shownYaw; ri.dead = !alive; ri.combat = target != null && target.alive; ri.crossArms = deputy != null;
            if (visible) rig.Animate(ri, dt, G.time);
        }

        public void Wave() { ri.atk += 1; ri.actHint = "wave"; }
        public void Salute() { ri.atk += 1; ri.actHint = "salute"; }
        public void Dance() { ri.danceT = 5; }

        public string Where()
        {
            if (!alive) return "FALLEN";
            if (party) return helper ? "IN YOUR GROUP" : "FIGHTING AT YOUR SIDE";
            var z = G.world.ZoneAt(pos);
            return z != null ? z.name : "THE SAVANNAH";
        }

        static float Flat(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.z * v.z);

        public void Destroy() { if (rig != null && rig.group) Object.Destroy(rig.group); }
    }

    // The legends' levels, kept for the whole realm (not per Ascendant), as the browser's adnostra_mascars.
    public static class LegendStore
    {
        const string KEY = "adnostra.legends";
        public struct BaseStats { public int pl; public float hp, dmg; }
        public static BaseStats Base(string id)
        {
            switch (id)
            {
                case "orion": return new BaseStats { pl = 4, hp = 820, dmg = 28 };
                case "darius": return new BaseStats { pl = 6, hp = 1250, dmg = 42 };
                case "malia": return new BaseStats { pl = 3, hp = 640, dmg = 20 };
                case "ines": return new BaseStats { pl = 8, hp = 1500, dmg = 48 };
                case "traveller": return new BaseStats { pl = 8, hp = 1600, dmg = 56 };   // fewer, heavier blows than Ines
                case "augustus": return new BaseStats { pl = 11, hp = 1900, dmg = 56 };   // at level 15; he is level 30, so 3040 and 90
                default: return new BaseStats { pl = 3, hp = 610, dmg = 19.5f };
            }
        }

        public static void Load(Npc n)
        {
            var s = PlayerPrefs.GetString(KEY, "");
            foreach (var part in s.Split(';'))
            {
                var f = part.Split(':');
                if (f.Length == 3 && f[0] == n.id && int.TryParse(f[1], out int lv) && int.TryParse(f[2], out int x) && lv >= n.level) { n.level = Mathf.Min(30, lv); n.xp = x; }
            }
        }

        public static void Save(List<Npc> all)
        {
            var sb = new System.Text.StringBuilder();
            var written = new HashSet<string>();
            foreach (var n in all) if (n.legend) { sb.Append(n.id).Append(':').Append(n.level).Append(':').Append(n.xp).Append(';'); written.Add(n.id); }
            // keep what's stored for legends not in the list (a deputy at home resting is out of the city for the day)
            foreach (var part in PlayerPrefs.GetString(KEY, "").Split(';'))
            {
                var f = part.Split(':');
                if (f.Length == 3 && !written.Contains(f[0])) { sb.Append(part).Append(';'); written.Add(f[0]); }
            }
            PlayerPrefs.SetString(KEY, sb.ToString());
        }
    }
}
