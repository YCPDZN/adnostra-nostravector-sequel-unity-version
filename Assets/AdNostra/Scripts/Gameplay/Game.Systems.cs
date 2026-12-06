using System.Collections.Generic;
using UnityEngine;

namespace AdNostra
{
    // Skills, gathering, crafting, the Quartermaster, power levels, the Concord tram, the Homestead and the roster of
    // Ascendants (with Residents). Port of main.js SKILLS, ITEMS AND CRAFTING / THE HOMESTEAD / power level / trams.
    public partial class Game
    {
        [System.NonSerialized] public Homestead home;
        [System.NonSerialized] public Places places;
        public string ui;          // an open window: satchel | map | guild | null
        public int satTab, satSel = -1;
        public class Gather { public GatherNode n; public float t, period, anim; }
        [System.NonSerialized] public Gather gather;
        SoldierRig ilse; readonly RigInput ilseIn = new RigInput();
        static readonly Vector3 ILSE = new Vector3(-13, 0, -6);
        public Vector3 IlsePos => ILSE;

        // ---------------------------------------------------------------- setting up
        void BuildSystems()
        {
            places = new Places(world);
            home = new Homestead(world.root);
            ilse = Models.Rig("soldier", "none", Color.white, new Color(1, 0.8f, 0.4f), new Color(0.55f, 0.6f, 0.68f));
            ilse.group.name = "Ilse Varn · Concord Quartermaster";
            ilse.group.transform.position = ILSE;
            ilse.group.transform.rotation = Quaternion.Euler(0, 110, 0);
        }

        void EnterSystems()
        {
            Crafting.Ensure(save);
            home.Load(save.home);
            gather = null; ui = null;
            if (home.building) home.SetBuilding(false);
        }

        void UpdateSystems(float dt)
        {
            places.Update(dt);
            UpdateGather(dt);
            if (home.building)
            {
                if (!Homestead.InArea(player.pos, 10)) ToggleBuild(false);
                else
                {
                    home.Target(cam.ScreenPointToRay(TouchControls.Active ? TouchControls.Crosshair : Input.mousePosition));   // on a touch screen, the crosshair
                    var id = Crafting.BLOCK_IDS[home.sel - 1];
                    home.GhostColour(home.remove ? new Color(1, 0.3f, 0.36f, 0.45f) : Crafting.Count(save, id) > 0 ? new Color(0.3f, 1, 0.6f, 0.4f) : new Color(1, 0.85f, 0.3f, 0.4f));
                }
            }
            // tram stops: walking past one adds it to your network
            foreach (var t in places.trams)
                if (!save.trams.Contains(t.id) && Flat(player.pos - t.pos) < 12)
                {
                    save.trams.Add(t.id);
                    Chat("Tram stop discovered: " + t.name + ". You can now ride the tram here from any stop.", new Color(0.4f, 0.9f, 1f));
                    Banner("TRAM STOP", t.name.ToUpperInvariant(), "ADDED TO YOUR NETWORK");
                }
            if (ilse != null)
            {
                ilseIn.pos = ILSE; ilseIn.yaw = 110 * Mathf.Deg2Rad;
                if (Vector3.Distance(cam.transform.position, ILSE) < 60) ilse.Animate(ilseIn, dt, time);
            }
        }

        bool InteractSystems()
        {
            var P = player;
            if (Flat(P.pos - ILSE) < 3.4f) { prompt = "Talk to Ilse Varn, Concord Quartermaster"; promptAction = () => Vendor(); return true; }
            foreach (var t in places.trams) if (Flat(P.pos - t.pos) < 3.5f) { var tt = t; prompt = "Ride the Concord tram"; promptAction = () => OpenTram(tt); return true; }
            // the Talina, at the end of either pier
            if (Flat(P.pos - World.FERRY_N) < 5) { prompt = "Board the Talina: the ferry to Antarctica"; promptAction = () => OpenFerry(true); return true; }
            if (Flat(P.pos - World.FERRY_S) < 5) { prompt = "Board the Talina: the ferry back to Ad-Nostra"; promptAction = () => OpenFerry(false); return true; }
            if (Flat(P.pos - World.RESOLVE_S) < 3) { prompt = "Board the Iron Resolve: Terra Imperia's launch to Hawthorne's Cove"; promptAction = () => OpenResolve(false); return true; }
            if (Flat(P.pos - World.RESOLVE_N) < 4) { prompt = "Board the Iron Resolve: back to Antarctica"; promptAction = () => OpenResolve(true); return true; }
            { int pg = world.PenguinNear(P.pos, 1.6f); if (pg >= 0) { prompt = "Pat the penguin"; promptAction = () => { var l = world.PatPenguin(pg); if (l != null) Chat(l, new Color(0.85f, 0.93f, 1f)); }; return true; } }
            if (Homestead.InArea(P.pos, 6) && !home.building) { prompt = "Build at your Homestead (H)"; promptAction = () => ToggleBuild(true); }
            GatherNode best = null; float bd = 3.3f;
            foreach (var n in places.nodes) { float d = Flat(n.pos - P.pos); if (d < bd) { bd = d; best = n; } }
            if (best != null && gather == null)
            {
                var b = best;
                prompt = b.down > 0 ? b.N.name + " (depleted)" : b.N.verb + " the " + b.N.name.ToLowerInvariant() + "  ·  " + Crafting.SkillDef(b.N.skill).name + " " + b.N.level;
                promptAction = () => StartGather(b);
                return true;
            }
            return prompt != null;
        }

        // ---------------------------------------------------------------- power levels
        public int PlayerPL => Mathf.Clamp(save != null ? save.armour : 1, 0, 9);
        public static int ZonePL(World w, Vector3 p) { var z = w.ZoneAt(p); return z != null ? Mathf.Max(1, z.pl) : 1; }

        // damage multiplier for an attacker of power level a hitting a target of power level b.
        // The same curve both ways: each level of gap is worth 25%, capped at x3 (stronger) and x1/3 (weaker),
        // so a Remnant far above you is very dangerous but can't one-shot you, and your blows still count.
        public const float PL_STEP = 1.25f, PL_CAP = 3f;
        public static float PlScale(int a, int b)
        {
            int gap = a - b; if (gap == 0) return 1;
            return Mathf.Clamp(Mathf.Pow(PL_STEP, gap), 1f / PL_CAP, PL_CAP);
        }

        // ---------------------------------------------------------------- skills
        public void GainSkill(string id, int n)
        {
            var S = Crafting.SkillDef(id);
            fx.Float(player.pos, "+" + n + " " + S.name, S.col, 3.0f);
            int lv = Crafting.AddSkillXp(save, id, n);
            if (lv > 0)
            {
                Banner(S.icon + " " + S.name.ToUpperInvariant(), "LEVEL " + lv, lv == 99 ? "99 / 99 · MASTERED" : lv + " / 99");
                fx.Ring(player.pos, Mats.Hex(0xe8c46a), 4, 0.9f); fx.Burst(player.pos + Vector3.up * 1.2f, Mats.Hex(0xe8c46a), 24, 3);
                Chat("Congratulations, you've just advanced a " + S.name + " level. You are now level " + lv + ".", Mats.Hex(0x6fe3ff));
                save.Save();
            }
        }

        // ---------------------------------------------------------------- gathering
        void StartGather(GatherNode n)
        {
            var N = n.N; var S = Crafting.SkillDef(N.skill);
            if (n.down > 0) { Msg("Nothing left here. It will be back soon."); return; }
            if (Crafting.SkillLv(save, N.skill) < N.level) { Msg("You need " + S.name + " level " + N.level + "."); return; }
            int tier = Crafting.ToolTier(save, N.skill);
            if (tier == 0) { Msg("You need a " + Crafting.ToolName(N.skill) + "."); return; }
            if (Crafting.Room(save, N.item) == 0) { Msg("Your satchel is full."); return; }
            gather = new Gather { n = n, period = 2.4f / new[] { 1, 1, 1.35f, 1.8f }[tier] };
            player.FaceTo(n.pos);
            Chat("You " + N.verb.ToLowerInvariant() + " the " + N.name.ToLowerInvariant() + "...", new Color(0.8f, 0.8f, 0.8f));
        }

        void UpdateGather(float dt)
        {
            var g = gather; if (g == null) return;
            var P = player; var n = g.n; var N = n.N;
            if (P.dead || home.building || n.down > 0 || Flat(P.pos - n.pos) > 3.6f || P.vel.magnitude > 1.5f) { gather = null; return; }
            g.t += dt; P.FaceTo(n.pos);
            if ((g.anim -= dt) <= 0) { g.anim = 0.75f; P.Emote(N.skill == "woodcutting" ? "lightA" : "heavyH"); fx.Burst(n.pos + Vector3.up, Crafting.ITEMS[N.item].col, 4, 1.5f); }
            if (g.t < g.period) return;
            g.t = 0;
            float p = Mathf.Clamp(0.4f + 0.012f * (Crafting.SkillLv(save, N.skill) - N.level), 0.4f, 0.95f);
            if (Random.value > p) return;   // a miss: keep at it
            Crafting.Add(save, N.item, 1); GainSkill(N.skill, N.xp);
            Chat("You get some " + Crafting.ITEMS[N.item].name.ToLowerInvariant() + ".", new Color(0.7f, 0.88f, 0.95f));
            if (--n.uses <= 0) { n.down = N.respawn; n.full.SetActive(false); n.gone.SetActive(true); gather = null; return; }
            if (Crafting.Room(save, N.item) == 0) { Msg("Your satchel is full."); gather = null; }
        }

        // ---------------------------------------------------------------- crafting
        public void Craft(Crafting.Recipe r, int times)
        {
            if (player.combatT > 0) { Msg("You cannot craft in combat."); return; }
            int made = 0;
            for (int k = 0; k < times && Crafting.CanCraft(save, r); k++)
            {
                if (Crafting.Room(save, r.outId) < r.outN) { Msg("Your satchel is full."); break; }
                foreach (var (id, n) in r.inp) Crafting.Take(save, id, n);
                Crafting.Add(save, r.outId, r.outN); made++;
            }
            if (made == 0) { Msg(Crafting.SkillLv(save, r.skill) < r.level ? "You need " + Crafting.SkillDef(r.skill).name + " level " + r.level + "." : "You do not have the materials."); return; }
            Chat("You make " + r.outN * made + " × " + Crafting.ITEMS[r.outId].name + ".", new Color(0.7f, 0.88f, 0.95f));
            GainSkill(r.skill, r.xp * made); save.Save();
        }

        // ---------------------------------------------------------------- Ilse Varn, Concord Quartermaster
        void Vendor(string text = null)
        {
            var D = save; int pl = PlayerPL;
            Dialog("ILSE VARN · CONCORD QUARTERMASTER", "CREDITS " + D.credits.ToString("N0") + " · FLASKS " + D.flasks + "/" + D.flaskMax + " · ARMOUR " + Crafting.ARMOUR[pl].name.ToUpperInvariant() + " (◆" + pl + ")",
                text ?? "Armour, flasks and a sharper edge. The Concord pays for itself, Ascendant, and so do you.\n\nEach tier of armour raises your power level by one: the Remnants beyond the wall hit far harder than anything above your own power, and shrug off your blows.");
            if (D.flaskMax < 8) { int cost = 150 * (D.flaskMax - 2); dialogueButtons.Add(("FLASK CHARGE · ⬡" + cost, () => Buy(cost, 0, () => { D.flaskMax++; D.flasks++; }, "Flask Charge: you now carry " + (D.flaskMax + 1) + " Concord Flasks."))); }
            if (D.wpn < Player.MAX_TUNING) { int cost = 120 * (D.wpn + 1); dialogueButtons.Add(("WEAPON TUNING " + (D.wpn + 1) + " · ⬡" + cost, () => Buy(cost, 0, () => D.wpn++, "Weapon Tuning, rank " + (D.wpn + 1) + ": +10% damage with all attacks."))); }
            if (pl + 1 < Crafting.ARMOUR.Count)
            {
                var nx = Crafting.ARMOUR[pl + 1];
                dialogueButtons.Add((nx.name.ToUpperInvariant() + " · ◆" + (pl + 1) + " · ⬡" + nx.cost.ToString("N0"), () => Buy(nx.cost, nx.lvl, () =>
                {
                    D.armour = pl + 1; player.hp = Mathf.Min(player.MaxHp, player.hp + 20);
                    Banner("POWER LEVEL " + (pl + 1), nx.name.ToUpperInvariant(), "YOUR ARMOUR GROWS STRONGER");
                }, nx.name + ": power level " + (pl + 1) + ", +20 maximum health.")));
            }
            dialogueButtons.Add(("LEAVE", () => dialogueOpen = false));
        }

        void Buy(int cost, int needLevel, System.Action fn, string what)
        {
            if (save.credits < cost) { Vendor("That is " + cost.ToString("N0") + " credits, Ascendant. Come back when the Remnants have paid you."); return; }
            if (save.level < needLevel) { Vendor("Not yet. That plate is for level " + needLevel + " and up. It would crush you."); return; }
            save.credits -= cost; fn();
            Chat("Purchased: " + what, new Color(0.7f, 0.88f, 0.95f));
            save.Save(); Vendor("Wear it well.");
        }

        // ---------------------------------------------------------------- the Concord tram
        void OpenTram(TramStop t)
        {
            var dests = places.trams.FindAll(x => x != t && save.trams.Contains(x.id));
            int unknown = places.trams.FindAll(x => !save.trams.Contains(x.id)).Count;
            string more = unknown > 0 ? "\n\n" + unknown + " more stop" + (unknown == 1 ? " is" : "s are") + " out there that you have not found yet. Walk past a stop to add it to your network." : "";
            Dialog("CONCORD TRAM · " + t.name.ToUpperInvariant(), "", (dests.Count > 0 ? "The Concord tram runs from the Plaza out to the districts, the lairs and down to the Harbour.\n\nWhere to?" : "This is the only stop on your network so far.") + more);
            foreach (var d in dests)
            {
                var dd = d;
                var z = world.ZoneAt(d.pos);
                dialogueButtons.Add((d.name.ToUpperInvariant() + (z != null && z.pl > 0 ? " · ◆" + z.pl : ""), () => Ride(dd)));
            }
            dialogueButtons.Add(("CANCEL", () => dialogueOpen = false));
        }

        void Ride(TramStop t)
        {
            dialogueOpen = false;
            if (player.combatT > 0) { Msg("You cannot board the tram while in combat."); return; }
            gather = null; if (home.building) ToggleBuild(false);
            foreach (var e in enemies) if (e.chasing && e.npcTarget == null) { e.chasing = false; e.returning = true; }
            player.ResetMotion(); player.pos = t.pos + new Vector3(0, 0, 3.6f); Blockers.Resolve(ref player.pos, 0.5f);
            player.SetLock(null);
            foreach (var b in Party()) if (b.alive) b.PlaceBeside(player);
            cam.transform.position = player.pos + new Vector3(Mathf.Sin(camYaw) * 5, 2.5f, Mathf.Cos(camYaw) * 5);
            fx.Burst(player.pos + Vector3.up, Mats.Hex(0x3ee6ff), 40, 3);
            var z = world.ZoneAt(t.pos);
            Banner("CONCORD TRAM", t.name.ToUpperInvariant(), z != null && z.pl > 0 ? "◆ POWER LEVEL " + z.pl : "ARRIVED");
            save.Save();
        }

        // ---------------------------------------------------------------- the Talina: Ad-Nostra's Harbour and Antarctica
        void OpenFerry(bool south)
        {
            string text = south
                ? "The Talina's southern run: across the cold sea to the Ice Shelf Landing, in Antarctica. A continent of ice, three times the city's span, under the Transantarctic peaks and Mount Erebus. Fort Hawthorne still stands out there, they say, and worse than the cold walks the White Waste.\n\nWrap up warm."
                : "Back north across the sea to Ad-Nostra's Harbour." + (Outlaw ? "\n\nThe Harbour is part of town: the Legends will attack you on sight." : "")
                  + (Loyalist ? " The Iron Resolve, on the other side of this pier, lands Hawthorne's own at a cove outside town." : "");
            Dialog("THE TALINA · FERRY", south ? "AD-NOSTRA HARBOUR  →  ANTARCTICA" : "ANTARCTICA  →  AD-NOSTRA HARBOUR", text);
            dialogueButtons.Add((south ? "SAIL TO ANTARCTICA" : "SAIL TO AD-NOSTRA", () => Sail(south)));
            dialogueButtons.Add(("STAY", () => dialogueOpen = false));
        }

        void Sail(bool south) => Voyage("THE TALINA", south ? World.FERRY_S + new Vector3(0, 0, -5) : World.FERRY_N + new Vector3(0, 0, 5), south,
            south ? "THE ICE SHELF LANDING" : "THE HARBOUR",
            south ? "The Talina noses in under the ice cliffs and ties up at the Ice Shelf Landing. Antarctica. Your breath smokes." : "The Talina comes alongside Ad-Nostra's Harbour pier. The warm air smells of salt and spice.");

        // the Iron Resolve: Terra Imperia's own launch, between the Ice Shelf Landing and Hawthorne's Cove (World/Cove.cs)
        void OpenResolve(bool south)
        {
            if (!Loyalist)
            {
                Dialog("THE IRON RESOLVE", "TERRA IMPERIA · PATROL LAUNCH",
                    "A crewman in an old Imperia greatcoat steps into the gangway. \"Hawthorne's own only.\" He looks you up and down. \"" + (south ? "The Talina sails from the Harbour, if you want Antarctica that badly." : "The Talina's at the end of the pier, if you want a boat.") + "\"");
                dialogueButtons.Add(("LEAVE", () => dialogueOpen = false));
                return;
            }
            string text = south
                ? "Back south to Antarctica: the Ice Shelf Landing, a march from Fort Hawthorne. The crew salute as you come aboard."
                : "Terra Imperia's last patrol launch, crewed by Hawthorne's own. She runs north without lights to Hawthorne's Cove, an old smugglers' jetty below Ad-Nostra's western bastion, on the African coast.\n\nThe cove is outside town: the Legends don't watch it, and its beacon will be yours to rise at. Past the cove, the city's wards are town again.";
            Dialog("THE IRON RESOLVE", south ? "HAWTHORNE'S COVE  →  ANTARCTICA" : "ANTARCTICA  →  HAWTHORNE'S COVE", text);
            dialogueButtons.Add((south ? "SAIL TO ANTARCTICA" : "SAIL TO HAWTHORNE'S COVE", () => Voyage("THE IRON RESOLVE",
                south ? World.RESOLVE_S + new Vector3(1.6f, 0, -4) : World.RESOLVE_N + new Vector3(0, 0, 5), south,
                south ? "THE ICE SHELF LANDING" : "HAWTHORNE'S COVE",
                south ? "The Iron Resolve slides in under the ice cliffs, beside the Landing's pier. The crew make her fast without a word. Antarctica again." : "The Iron Resolve comes in dark under the western bastion and ties up at the cove's old jetty. The African coast: warm air, surf, the city's lights along the shore.")));
            dialogueButtons.Add(("STAY", () => dialogueOpen = false));
        }

        // across the sea, by either boat: off at the far pier's end, facing the land
        void Voyage(string boat, Vector3 at, bool south, string where, string text)
        {
            dialogueOpen = false;
            if (player.combatT > 0) { Msg(boat == "THE TALINA" ? "The Talina won't cast off while you're fighting." : "The Iron Resolve won't cast off while you're fighting."); return; }
            gather = null; if (home.building) ToggleBuild(false);
            foreach (var e in enemies) if (e.chasing && e.npcTarget == null) { e.chasing = false; e.returning = true; }
            player.ResetMotion(); player.pos = at; player.SetLock(null);
            player.yaw = south ? Mathf.PI : 0;
            camYaw = south ? 0 : Mathf.PI;   // the camera behind you, looking where you face
            foreach (var b in Party()) if (b.alive) b.PlaceBeside(player);
            cam.transform.position = player.pos + new Vector3(Mathf.Sin(camYaw) * 5, 2.5f, Mathf.Cos(camYaw) * 5);
            fx.Burst(player.pos + Vector3.up, Mats.Hex(boat == "THE TALINA" ? 0x3ee6ffu : 0xff4a3au), 30, 3);
            Banner(boat, south ? "ANTARCTICA" : where == "THE HARBOUR" ? "AD-NOSTRA" : "THE AFRICAN COAST", where);
            Chat(text, new Color(0.6f, 0.9f, 1f));
            if (south && !save.trams.Contains("antarctica"))
            {   // the first crossing (kept with the tram stops you've found)
                save.trams.Add("antarctica");
                Notify("NEW REGION", "Antarctica: the frozen continent", new Color(0.6f, 0.9f, 1f), null, null, 8);
            }
            if (where == "HAWTHORNE'S COVE" && Loyalist && save.rest != "cove")
            {   // the cove's beacon is the loyalists' on the mainland
                save.rest = "cove";
                Chat("Hawthorne's Cove's beacon is yours now: if you fall on the mainland, you'll rise here.", new Color(1f, 0.55f, 0.5f));
            }
            save.Save();
        }

        // ---------------------------------------------------------------- the Homestead
        public void ToggleBuild(bool on)
        {
            if (on && !Homestead.InArea(player.pos, 8)) { Msg("Build at your Homestead, south-west of the city (tram: Homestead)."); return; }
            gather = null; ui = null;
            home.SetBuilding(on);
            if (on)
            {
                if (Crafting.Count(save, Crafting.BLOCK_IDS[home.sel - 1]) == 0) { int k = Crafting.BLOCK_IDS.FindIndex(id => Crafting.Count(save, id) > 0); if (k >= 0) home.sel = k + 1; }
                Chat("Building. Left click places a block, right click takes one back. 1-8 choose a block, R switches to removing, H or Esc to stop.", new Color(0.4f, 0.9f, 1f));
            }
        }

        public void BuildAction(bool remove)
        {
            var P = player;
            if (remove)
            {
                if (!home.hit.HasValue) return;
                var (x, y, z) = home.hit.Value; int t = home.At(x, y, z); var id = Crafting.BLOCK_IDS[t - 1];
                if (Crafting.Room(save, id) == 0) { Msg("Your satchel is full."); return; }
                home.Set(x, y, z, 0); Crafting.Add(save, id, 1);
            }
            else
            {
                if (!home.place.HasValue) return;
                var (x, y, z) = home.place.Value; var id = Crafting.BLOCK_IDS[home.sel - 1];
                if (x < 0 || z < 0 || y < 0 || x >= Homestead.N || z >= Homestead.N || y >= Homestead.H) { Msg("That is outside your plot."); return; }
                if (home.At(x, y, z) != 0) return;
                if (Crafting.Count(save, id) == 0) { Msg("You have no " + Crafting.ITEMS[id].name.ToLowerInvariant() + "s. Make some under Construction (I, then Crafting)."); return; }
                float wx = Homestead.ORIGIN.x + x, wz = Homestead.ORIGIN.z + z;
                if (P.pos.x + P.radius > wx && P.pos.x - P.radius < wx + 1 && P.pos.z + P.radius > wz && P.pos.z - P.radius < wz + 1 && y + 1 > P.pos.y + 0.05f && y < P.pos.y + 1.9f) { Msg("You are standing there."); return; }
                if (Vector3.Distance(new Vector3(wx + 0.5f, y + 0.5f, wz + 0.5f), P.pos) > 12) { Msg("Too far away."); return; }
                home.Set(x, y, z, home.sel); Crafting.Take(save, id, 1);
            }
            home.SaveTo(save.home);
        }

        // ---------------------------------------------------------------- the roster: Ascendants and Residents
        public void PlayAscendant(SaveData s)
        {
            if (s.resident) return;   // Residents live in the city: recall them first to play them again
            save = s; Roster.SetCurrent(s); s.Save();
            EnterWorld();
        }

        public void MakeResident(SaveData s)
        {
            s.resident = true; s.residentSince = WebClock.Now.ToString("d MMM yyyy");
            s.Save();
            if (save != null && save.id == s.id) { save = null; }
        }

        public void Recall(SaveData s) { s.resident = false; s.residentSince = null; s.Save(); }

        public void DeleteAscendant(SaveData s)
        {
            Roster.Remove(s);
            if (save != null && save.id == s.id) save = null;
        }

        void SpawnResidents()
        {
            int n = 0;
            foreach (var s in Roster.All)
            {
                if (!s.resident || (save != null && s.id == save.id) || n >= 16) continue;
                npcs.Add(Npc.Resident(this, s)); n++;
            }
        }
    }
}
