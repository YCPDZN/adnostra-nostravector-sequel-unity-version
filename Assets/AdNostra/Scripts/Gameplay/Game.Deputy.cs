using System;
using UnityEngine;

namespace AdNostra
{
    // The Governor of the day (Deputy.cs): Croxian Mascar, or one of his deputies standing in on his dais. The deputy
    // gives out Croxian's quest for the day (in his words, framed by their own), and stays on the dais rather than
    // joining your party. Checked against the real clock, so the office changes hands at local midnight.
    public partial class Game
    {
        [System.NonSerialized] public Deputy.Info deputy;     // today's deputy, or null when Croxian governs
        Npc deputyNpc;
        DateTime governorDate;
        float governorCheckT;

        public string GovernorName => deputy != null ? deputy.name : "Croxian Mascar";
        public string GovernorTitle => deputy != null ? "Deputy Governor of Ad-Nostra" : "Governor of Ad-Nostra";
        public Vector3 DaisSpot => world.daisPos + new Vector3(0, World.DAIS_H, 0);

        // who governs today (cheap; the title screen asks every frame)
        public Deputy.Info GovernorToday()
        {
            var today = DateTime.Now.Date;
            if (today != governorDate) { governorDate = today; deputy = Deputy.On(today); }
            return deputy;
        }

        // The day after their stint, the deputy takes the day off to recover: they are out of the city (taken off the
        // list of people, so they're not on the map, in fights or in your party) and back the day after.
        [System.NonSerialized] public Deputy.Info offDuty;   // yesterday's deputy, resting today
        Npc restingNpc;
        DateTime seatedDate;

        // put today's Governor on the dais (Croxian, or the deputy taken from the people walking the city), and send
        // yesterday's deputy home to rest
        void SeatGovernor(bool announce)
        {
            var before = deputyNpc != null ? deputyNpc.deputy : null;
            string restingBefore = restingNpc != null ? restingNpc.id : null;
            var d = GovernorToday();
            seatedDate = governorDate;
            offDuty = Deputy.OffOn(governorDate);
            string who = save != null ? save.name : null;

            // yesterday's deputy steps down first, so they can be the one who goes home to rest
            if (deputyNpc != null && (d == null || deputyNpc.deputy != d)) { deputyNpc.SetDeputy(null, Vector3.zero); deputyNpc = null; }
            // whoever rested yesterday comes back to the city
            if (restingNpc != null && (offDuty == null || restingNpc.id != offDuty.id))
            {
                restingNpc.pos = world.PlazaPoint(); restingNpc.idleT = UnityEngine.Random.Range(4f, 10f);
                npcs.Add(restingNpc); restingNpc = null;   // their rig shows again on their next update
            }
            if (offDuty != null && restingNpc == null)
            {
                var r = npcs.Find(x => x.id == offDuty.id);
                if (r != null)
                {
                    bool wasWithYou = r.party;
                    if (r.party) r.LeaveParty();
                    npcs.Remove(r);
                    if (r.rig != null && r.rig.group) r.rig.group.SetActive(false);
                    restingNpc = r;
                    if (wasWithYou && mode == Mode.World) Chat(r.name + ": " + Deputy.Line(offDuty, "rest", who), SAY);
                }
            }

            Npc n = d != null ? npcs.Find(x => x.id == d.id) : null;
            if (n != null && deputyNpc != n)
            {
                bool wasWithYou = n.party;
                n.SetDeputy(d, DaisSpot); deputyNpc = n;
                if (wasWithYou && mode == Mode.World) Chat(n.name + ": " + Deputy.Line(d, "party", who), SAY);
            }
            LegendStore.Save(npcs);   // everyone's level and XP as they stand, whatever the day brings
            // Croxian stays home on a deputy's day (if the deputy's model is missing, he governs after all)
            bool croxianIn = d == null || n == null;
            if (n == null && d != null) deputy = null;
            if (world.governor && world.governor.activeSelf != croxianIn) world.governor.SetActive(croxianIn);
            if (announce && mode == Mode.World)
            {
                if (deputy != before)
                {
                    if (deputy != null)
                    {
                        Chat(Deputy.Line(deputy, "announce"), GOV);
                        Banner("DEPUTY GOVERNOR", deputy.name.ToUpperInvariant(), "STANDING IN FOR CROXIAN MASCAR TODAY");
                    }
                    else Chat("[Governor's Office] Governor Croxian Mascar is back on his dais.", GOV);
                }
                if (restingNpc != null && restingNpc.id != restingBefore) Chat(Deputy.Line(offDuty, "offday"), GOV);
            }
        }

        // once a minute: has the day turned over?
        void UpdateGovernorOfDay(float dt)
        {
            if ((governorCheckT -= dt) > 0) return;
            governorCheckT = 60;
            if (DateTime.Now.Date != seatedDate || deputyNpc == null && deputy != null) SeatGovernor(true);
        }

        // the dialogue on the dais when a deputy holds it: Croxian's orders, in a frame of the deputy's own words
        void OpenDeputy(QuestDef q)
        {
            var d = deputy; string nm = save.name;
            dialogueTitle = d.name.ToUpperInvariant() + " · " + d.title.ToUpperInvariant();
            dialogueSub = "◆ POWER LEVEL " + d.pl + " · STANDING IN FOR CROXIAN MASCAR TODAY";
            if (q == null) { dialogueText = Deputy.Line(d, "none", nm); dialogueButtons.Add(("Farewell", () => dialogueOpen = false)); return; }
            if (save.questState == "offer")
            {
                dialogueText = Deputy.Line(d, "away", nm) + "\n\n" + Deputy.Line(d, "intro", nm) + " " + Deputy.Line(d, "orders", nm)
                    + "\n\n<i>“" + Fill(q.offer) + "”</i>\n\n<b>" + q.title.ToUpperInvariant() + "</b>\n" + q.obj + " (" + q.count + ")\n" + q.zone + "\nReward: " + q.xp + " XP · " + q.cr + " credits";
            }
            else if (save.questState == "active") dialogueText = Deputy.Line(d, "active", nm) + "\n\n" + q.obj + ": " + save.questProgress + " / " + q.count;
            else dialogueText = Deputy.Line(d, "done", nm);
        }
    }
}
