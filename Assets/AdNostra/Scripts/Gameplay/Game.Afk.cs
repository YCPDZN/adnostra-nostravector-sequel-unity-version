using System.Collections.Generic;
using UnityEngine;

namespace AdNostra
{
    // AFK mode: your Ascendant plays on its own while you're away, for grinding. B starts and stops it; moving yourself
    // (WASD, the arrows, Space, Q, or the touch stick) hands the controls straight back.
    //
    // Three jobs:
    //   HUNT    fight the Remnants of a district (the best one for your power level, one you pick, or right where you are)
    //   GATHER  mine, chop and salvage at the nodes, walking from one to the next
    //   GRIND   hunt, and gather nearby while the district's Remnants are coming back
    // Whatever the job, it fights back when something comes for it, drinks a flask when it's hurt, walks back to a beacon
    // to rest when the flasks run out, and gets up again after falling.
    //
    // The bot plays through the same controls you do: it steers through InputDir, Sprint and BlockHeld, and attacks
    // through Player.StartAttack and UseAbility, so the stamina, cooldowns and power levels all hold for it too.
    public partial class Game
    {
        public enum AfkJob { Hunt, Gather, Grind }
        public static readonly string[] AFK_JOB_NAMES = { "HUNT", "GATHER", "GRIND" };
        public const string AFK_AUTO = "auto", AFK_HERE = "here", AFK_ANY = "any";

        // settings (kept between sessions)
        public AfkJob afkJob;
        public string afkZone = AFK_AUTO, afkSkill = AFK_ANY;
        public bool afkFlasks = true, afkRest = true, afkRise = true;

        // state
        public bool afkOn;
        public string afkStatus = "";
        public float afkTime; public int afkXp, afkDeaths;
        int afkKills0, afkCredits0, afkItems0;
        public int AfkKills => save != null ? save.kills - afkKills0 : 0;
        public int AfkCredits => save != null ? save.credits - afkCredits0 : 0;
        public int AfkItems => save != null ? Mathf.Max(0, InvTotal() - afkItems0) : 0;

        Vector3? afkMove; bool afkSprint, afkBlock;
        Player afkPlayer; Vector3 afkAnchor; bool afkResting; float afkDt, afkAtkT, afkRollT, afkDeadT, afkWanderT, afkBlockHoldT, afkRestT = -100;
        Vector3 afkWander;
        readonly List<Vector3> afkPath = new List<Vector3>(); Vector3 afkGoal; float afkRepathT;
        float afkStuckT; Vector3 afkStuckPos; int afkStuck; float afkDetourT; int afkSide = 1; object afkGoalKey;
        readonly Dictionary<object, float> afkSkip = new Dictionary<object, float>();   // targets it couldn't reach, until a time
        bool afkKeepBg; int afkKeepSleep, afkKeepFps; bool afkSaver;

        // on a phone or tablet: keep the screen on (a sleeping phone stops the game) and run at 30 fps to save the battery
        public static bool AfkOnPhone => TouchControls.Active || Application.isMobilePlatform || WebClock.IsMobileBrowser;
        void AfkDevice(bool on)
        {
            if (on)
            {
                afkKeepSleep = Screen.sleepTimeout; Screen.sleepTimeout = SleepTimeout.NeverSleep;
                WebClock.WakeLock(true);
                afkSaver = AfkOnPhone;
                if (afkSaver) { afkKeepFps = Application.targetFrameRate; Application.targetFrameRate = 30; }
            }
            else
            {
                Screen.sleepTimeout = afkKeepSleep;
                WebClock.WakeLock(false);
                if (afkSaver) { Application.targetFrameRate = afkKeepFps; afkSaver = false; }
            }
        }

        // after a save is imported (SaveTransfer): AFK mode's settings may have come with it
        public void AfkReload() { afkLoaded = false; AfkEnsureLoaded(); }

        // ---------------------------------------------------------------- settings
        void AfkLoad()
        {
            afkJob = (AfkJob)Mathf.Clamp(PlayerPrefs.GetInt("afk.job", 0), 0, 2);
            afkZone = PlayerPrefs.GetString("afk.zone", AFK_AUTO);
            afkSkill = PlayerPrefs.GetString("afk.skill", AFK_ANY);
            afkFlasks = PlayerPrefs.GetInt("afk.flasks", 1) == 1;
            afkRest = PlayerPrefs.GetInt("afk.rest", 1) == 1;
            afkRise = PlayerPrefs.GetInt("afk.rise", 1) == 1;
        }
        bool afkLoaded;

        public void AfkSave()
        {
            PlayerPrefs.SetInt("afk.job", (int)afkJob); PlayerPrefs.SetString("afk.zone", afkZone); PlayerPrefs.SetString("afk.skill", afkSkill);
            PlayerPrefs.SetInt("afk.flasks", afkFlasks ? 1 : 0); PlayerPrefs.SetInt("afk.rest", afkRest ? 1 : 0); PlayerPrefs.SetInt("afk.rise", afkRise ? 1 : 0);
            PlayerPrefs.Save();
        }

        public void AfkEnsureLoaded() { if (!afkLoaded) { afkLoaded = true; AfkLoad(); } }

        // the districts it can hunt in: the dangerous ones on this side of the sea (no dragon lairs, no open ice)
        public List<World.Zone> AfkZones()
        {
            var l = new List<World.Zone>();
            if (world == null || player == null) return l;
            bool south = World.South(player.pos);
            foreach (var z in world.zones)
            {
                if (z.safe || z.pl <= 0 || z.id == "antarctica" || World.South(z.c) != south) continue;
                bool lair = false; foreach (var L in Dragon.LAIRS) if (L.id == z.id) lair = true;
                if (!lair) l.Add(z);
            }
            l.Sort((a, b) => a.pl.CompareTo(b.pl));
            return l;
        }

        // the zone for "auto": the toughest one at or under your power level (the nearest of those), else the easiest
        World.Zone AfkAutoZone()
        {
            var l = AfkZones(); if (l.Count == 0) return null;
            int pl = Mathf.Max(1, PlayerPL);
            World.Zone best = null;
            foreach (var z in l)
                if (z.pl <= pl && (best == null || z.pl > best.pl || (z.pl == best.pl && Flat(z.c - player.pos) < Flat(best.c - player.pos)))) best = z;
            return best ?? l[0];
        }

        public string AfkZoneLabel()
        {
            if (afkZone == AFK_AUTO) { var z = player != null ? AfkAutoZone() : null; return "BEST FOR ME" + (z != null ? "  ·  " + z.name + " ◆" + z.pl : ""); }
            if (afkZone == AFK_HERE) return "RIGHT HERE";
            var zz = world != null ? world.zones.Find(x => x.id == afkZone) : null;
            return zz != null ? zz.name + "  ◆" + zz.pl : "BEST FOR ME";
        }

        public void AfkCycleZone(int dir)
        {
            var ids = new List<string> { AFK_AUTO, AFK_HERE };
            foreach (var z in AfkZones()) ids.Add(z.id);
            int i = Mathf.Max(0, ids.IndexOf(afkZone));
            afkZone = ids[(i + dir + ids.Count) % ids.Count]; AfkSave();
        }

        public static List<string> AfkSkills()
        {
            var l = new List<string> { AFK_ANY };
            foreach (var n in Crafting.NODES) if (!l.Contains(n.skill)) l.Add(n.skill);
            return l;
        }

        public string AfkSkillLabel()
        {
            if (afkSkill == AFK_ANY) return "ANY SKILL";
            var s = Crafting.SkillDef(afkSkill); return s != null ? s.icon + " " + s.name.ToUpperInvariant() : "ANY SKILL";
        }

        public void AfkCycleSkill(int dir)
        {
            var l = AfkSkills(); int i = Mathf.Max(0, l.IndexOf(afkSkill));
            afkSkill = l[(i + dir + l.Count) % l.Count]; AfkSave();
        }

        // ---------------------------------------------------------------- on and off
        public void ToggleAfk() { if (afkOn) StopAfk(null); else StartAfk(); }

        public void StartAfk()
        {
            if (mode != Mode.World || player == null) return;
            AfkEnsureLoaded();
            afkOn = true; afkPlayer = player; afkAnchor = player.pos;
            afkTime = 0; afkXp = 0; afkDeaths = 0; afkKills0 = save.kills; afkCredits0 = save.credits; afkItems0 = InvTotal();
            afkPath.Clear(); afkSkip.Clear(); afkStuck = 0; afkResting = false; afkStatus = "Getting started";
            if (home != null && home.building) ToggleBuild(false);
            afkKeepBg = Application.runInBackground; Application.runInBackground = true;   // keep playing while you're in another window
            AfkDevice(true);
            string where = afkJob == AfkJob.Gather ? AfkSkillLabel().ToLowerInvariant() : AfkZoneLabel();
                        bool phone = AfkOnPhone;
            Chat("AFK mode on: " + AFK_JOB_NAMES[(int)afkJob].ToLowerInvariant() + " (" + where + "). " + (phone ? "Touch the left side of the screen to take back the controls." : "Press B or move to take back the controls."), Mats.Hex(0x6fe3ff));
            Banner("AFK MODE", AFK_JOB_NAMES[(int)afkJob], phone ? "TOUCH THE LEFT SIDE TO TAKE BACK THE CONTROLS" : "PRESS B OR MOVE TO TAKE BACK THE CONTROLS");
        }

        public void StopAfk(string why)
        {
            if (!afkOn) return;
            afkOn = false; afkMove = null; afkSprint = false; afkBlock = false; afkPath.Clear();
            Application.runInBackground = afkKeepBg; AfkDevice(false);
            if (player != null) { player.jumpHeld = false; if (player.lockOn != null) player.SetLock(null); }
            int m = Mathf.FloorToInt(afkTime / 60);
            Chat("AFK mode off" + (why != null ? " (" + why + ")" : "") + ". " + m + " min · " + AfkKills + " kills · " + afkXp.ToString("N0") + " XP · " + AfkCredits.ToString("N0") + " credits · " + AfkItems + " items gathered.", Mats.Hex(0x6fe3ff));
        }

        int InvTotal() { int t = 0; if (save != null && save.inv != null) foreach (var s in save.inv) if (s != null && !string.IsNullOrEmpty(s.id)) t += s.n; return t; }

        // input overrides, read by InputDir, Sprint and BlockHeld
        bool AfkDriving => afkOn && Playing;

        // ---------------------------------------------------------------- the frame
        void UpdateAfk(float dt)
        {
            if (!afkOn) return;
            if (player == null || player != afkPlayer || mode != Mode.World) { afkOn = false; Application.runInBackground = afkKeepBg; AfkDevice(false); return; }
            // you take the controls back by moving
            bool typing = chatOpen || chatTyping || GUIUtility.keyboardControl != 0;   // (letters typed in the chat aren't moves)
            if ((!typing && (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.D) ||
                Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.RightArrow) ||
                Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Q))) || TouchControls.Move.sqrMagnitude > 0.12f)
            { StopAfk("you took the controls"); return; }

            afkDt = dt; afkTime += dt;
            afkAtkT -= dt; afkRollT -= dt; afkDetourT -= dt; afkBlockHoldT -= dt;
            afkMove = null; afkSprint = false; afkBlock = false;
            var P = player;

            if (P.dead)
            {
                if (afkDeadT <= 0) afkDeaths++;
                afkDeadT += dt; afkResting = false; afkPath.Clear();
                afkStatus = afkRise ? "Fallen · rising in " + Mathf.CeilToInt(Mathf.Max(0, 5 - afkDeadT)) + "s" : "Fallen · waiting for you";
                if (afkRise && afkDeadT > 5) { Respawn(); afkDeadT = 0; }
                return;
            }
            afkDeadT = 0;
            if (!Playing) { afkStatus = "Paused while a window is open"; return; }
            if (dialogueOpen) return;

            AfkThink(P);
            AfkStuckCheck(P);
            AfkCamera(dt);
        }

        void AfkThink(Player P)
        {
            // walk back to a beacon to rest when it's hurt and out of flasks
            bool noFlask = !afkFlasks || save.flasks <= 0;
            if (afkRest && !afkResting && P.hp < P.MaxHp * 0.3f && noFlask) { afkResting = true; afkPath.Clear(); P.SetLock(null); }
            if (afkResting)
            {
                if (P.hp >= P.MaxHp * 0.95f && (!afkFlasks || save.flasks >= save.flaskMax) && AfkTooStrong(P) == null) { afkResting = false; }
                else
                {
                    var b = AfkNearestBeacon(P.pos);
                    if (b != null)
                    {
                        afkStatus = (AfkTooStrong(P) != null ? "Running from something too strong · to " : "Hurt and out of flasks · back to ") + b.name;
                        afkGoalKey = b;
                        if (Travel(b.pos, 2.6f, true))
                        {
                            bool needRest = P.hp < P.MaxHp * 0.95f || save.flasks < save.flaskMax;
                            if (needRest && time - afkRestT > 15) { RestAt(b); afkRestT = time; }
                            afkPath.Clear();
                            if (AfkTooStrong(P) == null) afkResting = false;
                            else afkStatus = "Holding at " + b.name + " until it's safe";
                        }
                        return;
                    }
                    afkResting = false;
                }
            }

            // a flask when it's hurt and nothing is about to land
            if (afkFlasks && save.flasks > 0 && P.hp < P.MaxHp * 0.45f && !P.Busy && P.rollT <= 0 && !AfkThreatened(P)) { P.UseFlask(); afkStatus = "Drinking a flask"; return; }

            // something far above its power after it (a dragon's Sworn, say): run for a beacon instead of fighting
            var big = AfkTooStrong(P);
            if (big != null) { afkResting = true; afkPath.Clear(); P.SetLock(null); return; }

            // anything coming for it gets fought first, whatever the job
            var foe = AfkAttacker(P);
            if (foe != null) { AfkFight(P, foe); return; }
            var legend = AfkHostileLegend(P);
            if (legend != null) { AfkFightLegend(P, legend); return; }

            switch (afkJob)
            {
                case AfkJob.Hunt: AfkHunt(P, false); break;
                case AfkJob.Gather: AfkGather(P, null, 0); break;
                case AfkJob.Grind: AfkHunt(P, true); break;
            }
        }

        // ---------------------------------------------------------------- the jobs
        void AfkHunt(Player P, bool gatherBetween)
        {
            Vector3 c; float r; string name;
            if (afkZone == AFK_HERE) { c = afkAnchor; r = 55; name = "nearby"; }
            else
            {
                var z = afkZone == AFK_AUTO ? AfkAutoZone() : world.zones.Find(x => x.id == afkZone);
                if (z == null || World.South(z.c) != World.South(P.pos)) z = AfkAutoZone();
                if (z == null) { afkStatus = "No district to hunt in on this side of the sea"; return; }
                c = z.c; r = z.r; name = z.name;
            }
            var e = AfkPrey(P, c, r);
            if (e != null) { AfkFight(P, e); return; }
            if (P.lockOn != null) P.SetLock(null);
            if (Flat(P.pos - c) > r + 5)
            {
                afkStatus = "Walking to " + Title(name);
                afkGoalKey = name;
                Travel(c, r * 0.5f, true);
                return;
            }
            if (gatherBetween && AfkGather(P, c, r + 40)) return;
            // nothing to fight: walk about the district while they come back
            if ((afkWanderT -= afkDt) <= 0 || Flat(P.pos - afkWander) < 3)
            {
                afkWanderT = Random.Range(7f, 12f);
                afkWander = world.FreeSpot(c, r * 0.35f, r * 0.7f); afkWander.y = 0;
            }
            afkStatus = "Waiting for Remnants to come back · " + Title(name);
            afkGoalKey = "wander";
            Travel(afkWander, 2.5f, false);
        }

        // returns true while it has gathering to do
        bool AfkGather(Player P, Vector3? near, float within)
        {
            if (gather != null) { afkStatus = gather.n.N.verb + " the " + gather.n.N.name.ToLowerInvariant(); return true; }
            GatherNode best = null, waitAt = null; float bd = float.MaxValue, wd = float.MaxValue;
            bool south = World.South(P.pos); string why = null;
            foreach (var n in places.nodes)
            {
                var N = n.N;
                if (World.South(n.pos) != south) continue;
                if (near.HasValue && Flat(n.pos - near.Value) > within) continue;
                if (afkSkill != AFK_ANY && N.skill != afkSkill) continue;
                if (afkSkip.TryGetValue(n, out float until) && until > time) continue;
                if (Crafting.SkillLv(save, N.skill) < N.level) { why = why ?? "Your skill level is too low for the nodes here"; continue; }
                if (Crafting.ToolTier(save, N.skill) == 0) { why = "You need a " + Crafting.ToolName(N.skill); continue; }
                if (Crafting.Room(save, N.item) == 0) { why = "Your satchel is full"; continue; }
                float d = Flat(n.pos - P.pos);
                if (n.down > 0) { if (d < wd) { wd = d; waitAt = n; } continue; }
                if (d < bd) { bd = d; best = n; }
            }
            if (best != null)
            {
                afkStatus = "Heading to the " + best.N.name.ToLowerInvariant();
                afkGoalKey = best;
                if (Travel(best.pos, 3.0f, bd > 25))
                {
                    if (P.vel.magnitude < 1.2f && !P.Busy) { StartGather(best); afkStatus = best.N.verb + " the " + best.N.name.ToLowerInvariant(); }
                }
                return true;
            }
            if (near.HasValue) return false;   // (grinding: back to the hunt)
            if (waitAt != null)
            {
                afkStatus = "Waiting for the " + waitAt.N.name.ToLowerInvariant() + " to grow back";
                afkGoalKey = waitAt;
                Travel(waitAt.pos, 3f, false);
                return true;
            }
            afkStatus = why ?? "Nothing to gather here";
            return false;
        }

        // ---------------------------------------------------------------- picking fights
        bool CanFight(Remnant e) => e != null && e.alive && !e.removed && !(CatharsisFriend && !e.dragon);

        // something already after it (not a dragon: those it runs from, by not picking a fight)
        Remnant AfkAttacker(Player P)
        {
            Remnant best = null; float bd = 22;
            foreach (var e in enemies)
            {
                if (!CanFight(e) || e.dragon || e.isBoss || !e.chasing || e.npcTarget != null || e.pl > Mathf.Max(1, PlayerPL) + 2) continue;
                float d = Flat(e.pos - P.pos); if (d < bd) { bd = d; best = e; }
            }
            return best;
        }

        Remnant AfkTooStrong(Player P)
        {
            foreach (var e in enemies)
                if (e.alive && !e.removed && e.chasing && e.npcTarget == null && !(CatharsisFriend && !e.dragon) && (e.dragon || e.isBoss || e.pl > Mathf.Max(1, PlayerPL) + 2) && Flat(e.pos - P.pos) < 18) return e;
            return null;
        }

        // the best Remnant to go after in a district: near, not a boss or dragon, not far above its power
        Remnant AfkPrey(Player P, Vector3 c, float r)
        {
            int pl = Mathf.Max(1, PlayerPL);
            Remnant best = null; float bs = float.MaxValue;
            foreach (var e in enemies)
            {
                if (!CanFight(e) || e.dragon || e.isBoss || e.returning || e.pl > pl + 1) continue;
                if (Flat(e.pos - c) > r + 6) continue;
                if (afkSkip.TryGetValue(e, out float until) && until > time) continue;
                float s = Flat(e.pos - P.pos) + (e.pl > pl ? 25 : 0) + (e.chasing && e.npcTarget != null ? 15 : 0);   // leave others' fights for last
                if (s < bs) { bs = s; best = e; }
            }
            return best;
        }

        Npc AfkHostileLegend(Player P)
        {
            if (!Outlaw) return null;
            Npc best = null; float bd = 14;
            foreach (var h in HostileLegends()) { if (!h.alive) continue; float d = Flat(h.pos - P.pos); if (d < bd) { bd = d; best = h; } }
            return best;
        }

        bool AfkThreatened(Player P)
        {
            foreach (var e in enemies) if (e.alive && e.wind > 0 && Flat(e.pos - P.pos) - e.radius < e.atkR + 1.5f) return true;
            return false;
        }

        // ---------------------------------------------------------------- fighting
        void AfkFight(Player P, Remnant e)
        {
            float d = Flat(e.pos - P.pos) - e.radius;
            var A = P.A; bool ranged = A.light.ranged;
            float want = ranged ? Mathf.Min(A.light.reach * 0.7f, 14f) : Mathf.Max(1.0f, A.light.reach * 0.7f);
            afkStatus = "Fighting " + (string.IsNullOrEmpty(e.name) ? "a Remnant" : e.name) + " · lv " + e.level;
            afkGoalKey = e;
            if (d < 16) { if (P.lockOn != e) P.SetLock(e); }
            else { P.target = e; if (P.lockOn != null && P.lockOn != e) P.SetLock(null); }

            // its blow is coming: block it (and parry, with luck), or roll out of it without the stamina to block
            if (afkBlockHoldT > 0 && P.st > 15 && !P.Busy) { afkBlock = true; return; }   // a bolt on its way
            if (e.wind > 0 && d < e.atkR + 1.5f && !P.Busy && P.rollT <= 0)
            {
                if (P.st > 30)
                {
                    if (e.type == "drone") { afkBlockHoldT = e.wind + 0.9f; afkBlock = true; return; }
                    if (e.wind <= 0.17f) { afkBlock = true; return; }   // inside the parry window as it lands
                    afkMove = null; return;                             // wait for it, ready to parry
                }
                if (afkRollT <= 0 && P.st >= Data.Soul.roll)
                {
                    var away = P.pos - e.pos; away.y = 0;
                    var side = new Vector3(away.z, 0, -away.x) * afkSide;
                    afkMove = (away.normalized + side.normalized * 0.6f).normalized;
                    P.Crouch(true); P.Crouch(false); afkRollT = 1.4f; afkSide = -afkSide;
                    return;
                }
            }
            if (P.rollT > 0) return;

            AfkAbilities(P, e, d);

            if (d > want)
            {
                if (d > 30) Travel(e.pos, want, true);
                else { var to = e.pos - P.pos; to.y = 0; afkMove = to.normalized; afkSprint = d > 10 && P.st > 40; }
                return;
            }
            if (ranged && d < want * 0.35f && P.st > 20) { var away = P.pos - e.pos; away.y = 0; afkMove = away.normalized; return; }
            if (afkAtkT <= 0 && P.st > 16)
            {
                // riposte and backstab come by themselves with a light attack; a heavy one on a staggered Remnant
                P.StartAttack(e.stagT > 0 && e.ripT <= 0 ? "heavy" : "light");
                afkAtkT = 0.22f;
            }
        }

        void AfkAbilities(Player P, Remnant e, float d)
        {
            if (P.Busy || P.gcd > 0) return;
            for (int i = 0; i < P.cls.abil.Length; i++)
            {
                var ab = P.cls.abil[i];
                P.cds.TryGetValue(ab.id, out float cd);
                if (cd > 0 || P.en < ab.cost) continue;
                float range = ab.range > 0 ? ab.range : P.cls.range;
                bool use;
                switch (ab.id)
                {
                    case "restore": use = P.hp < P.MaxHp * 0.65f; break;
                    case "slam": use = d < ab.radius - 0.3f; break;
                    case "blink": use = d < range && d > 2.5f; break;
                    default: use = !ab.target || d < range - 0.3f; break;
                }
                if (use) { P.UseAbility(i); return; }
            }
        }

        // a Legend coming for an enemy of Ad-Nostra
        void AfkFightLegend(Player P, Npc h)
        {
            float d = Flat(h.pos - P.pos) - h.radius;
            var A = P.A; bool ranged = A.light.ranged;
            float want = ranged ? Mathf.Min(A.light.reach * 0.7f, 14f) : Mathf.Max(1.0f, A.light.reach * 0.7f);
            afkStatus = "Fighting off " + h.name;
            if (P.lockOn != null) P.SetLock(null);
            if (d > want) { var to = h.pos - P.pos; to.y = 0; afkMove = to.normalized; afkSprint = d > 8; return; }
            P.FaceTo(h.pos);
            if (afkAtkT <= 0 && P.st > 16) { P.StartAttack("light"); afkAtkT = 0.22f; }
        }

        // ---------------------------------------------------------------- getting about
        World.Beacon AfkNearestBeacon(Vector3 p)
        {
            World.Beacon best = null; float bd = float.MaxValue; bool south = World.South(p);
            foreach (var b in world.beacons) { if (World.South(b.pos) != south) continue; float d = Flat(b.pos - p); if (d < bd) { bd = d; best = b; } }
            return best;
        }

        // walks toward a spot along the streets and through the gates; true once it's there
        bool Travel(Vector3 to, float arrive, bool sprint)
        {
            var P = player;
            if (Flat(P.pos - to) <= arrive) return true;
            if (afkPath.Count == 0 || Flat(afkGoal - to) > 4 || (afkRepathT -= afkDt) <= 0)
            {
                afkPath.Clear(); afkGoal = to; afkRepathT = 4;
                if (World.South(P.pos)) afkPath.Add(new Vector3(to.x, 0, to.z));   // (the walk graph is the city's)
                else afkPath.AddRange(world.Route(P.pos, to));
            }
            while (afkPath.Count > 1 && Flat(afkPath[0] - P.pos) < 2.5f) afkPath.RemoveAt(0);
            var wp = afkPath.Count > 0 ? afkPath[0] : to;
            var dir = wp - P.pos; dir.y = 0;
            if (dir.sqrMagnitude < 0.01f) { dir = to - P.pos; dir.y = 0; }
            dir.Normalize();
            if (afkDetourT > 0) dir = (dir + new Vector3(dir.z, 0, -dir.x) * afkSide * 1.4f).normalized;   // round whatever it's stuck on
            afkMove = dir;
            afkSprint = sprint && P.st > 30 && P.lockOn == null;
            return false;
        }

        // stuck against something: hop, step round it, and give up on that target after a while
        void AfkStuckCheck(Player P)
        {
            bool trying = afkMove.HasValue && !P.Busy && P.rollT <= 0 && gather == null;
            if (!trying) { afkStuckT = 0; afkStuckPos = P.pos; return; }
            if ((afkStuckT += afkDt) < 1.5f) return;
            float moved = Flat(P.pos - afkStuckPos);
            afkStuckT = 0; afkStuckPos = P.pos;
            if (moved > 2.5f) { afkStuck = 0; return; }
            if (moved > 1.0f) return;
            afkStuck++;
            P.Jump(); afkDetourT = 1.0f; afkSide = -afkSide; afkPath.Clear();
            if (afkStuck >= 4 && afkGoalKey != null) { afkSkip[afkGoalKey] = time + 60; afkStuck = 0; }
        }

        // the camera swings round behind it as it walks (unless you're turning it yourself)
        void AfkCamera(float dt)
        {
            if (player.lockOn != null || !afkMove.HasValue || Input.GetMouseButton(0) || Input.GetMouseButton(1) || TouchControls.LookDelta.sqrMagnitude > 0.01f) return;
            var m = afkMove.Value;
            float want = Mathf.Atan2(-m.x, -m.z);
            camYaw = Mathf.LerpAngle(camYaw * Mathf.Rad2Deg, want * Mathf.Rad2Deg, 1 - Mathf.Exp(-dt * 1.5f)) * Mathf.Deg2Rad;
        }

        static string Title(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var w = s.ToLowerInvariant().Split(' ');
            for (int i = 0; i < w.Length; i++) if (w[i].Length > 0 && (i == 0 || (w[i] != "the" && w[i] != "of"))) w[i] = char.ToUpperInvariant(w[i][0]) + w[i].Substring(1);
            return string.Join(" ", w);
        }
    }
}
