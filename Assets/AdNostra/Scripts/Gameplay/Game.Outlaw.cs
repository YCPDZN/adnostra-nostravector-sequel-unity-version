using System.Collections.Generic;
using UnityEngine;

namespace AdNostra
{
    // Fighting back, as an enemy of Ad-Nostra (Game.Social.cs: Outlaw). The Legends who come for you in town can be
    // struck like any foe: your swings and shots (Player.LandAttack), and your class abilities (Player.UseAbility)
    // find them when there's no Remnant to aim at. A Legend struck down falls where they stand (sanctuary or not),
    // and gets back up in Concordia Plaza later; a deputy, on the dais. Their power level counts against yours (though
    // never below 60% of your damage), so a power level 9 deputy is still a hard fight for a new Ascendant.
    public partial class Game
    {
        readonly List<Npc> hostileNow = new List<Npc>();

        // the Legends fighting you right now
        public List<Npc> HostileLegends()
        {
            hostileNow.Clear();
            foreach (var n in npcs) if (n.hostile && n.alive) hostileNow.Add(n);
            return hostileNow;
        }

        // the hostile Legend you're facing (or steering towards), within range: as Player.AimTarget picks a Remnant
        public Npc AimHostile(float range, float cone = 1.1f)
        {
            var P = player; if (P == null || !Outlaw) return null;
            var fwd = new Vector3(Mathf.Sin(P.yaw), 0, Mathf.Cos(P.yaw));
            var inp = InputDir(); if (inp.HasValue) fwd = inp.Value;
            Npc best = null; float bs = float.MaxValue;
            foreach (var n in npcs)
            {
                if (!n.hostile || !n.alive) continue;
                float dx = n.pos.x - P.pos.x, dz = n.pos.z - P.pos.z, h = Mathf.Sqrt(dx * dx + dz * dz), d = h - n.radius;
                if (d > range) continue;
                float ang = Mathf.Acos(Mathf.Clamp((dx * fwd.x + dz * fwd.z) / Mathf.Max(1e-4f, h), -1, 1));
                if (ang > cone && d > 1.2f) continue;
                float sc = d + ang * 3; if (sc < bs) { bs = sc; best = n; }
            }
            return best;
        }

        // your blow on a Legend: your damage, crits and weapon tuning, scaled by power level as against a Remnant
        public void PlayerHitNpc(Npc n, float baseDmg, bool forcedCrit = false)
        {
            if (n == null || !n.alive || player == null) return;
            bool crit = forcedCrit || player.RollCrit();
            float amt = baseDmg * player.DmgScale * (crit && !forcedCrit ? 1.8f : 1) * Random.Range(0.92f, 1.08f) * Mathf.Max(0.6f, PlScale(PlayerPL, n.pl));   // (softened: a Legend can be worn down)
            player.combatT = 6;
            n.TakeHit(amt, crit);
        }

        // a Legend struck down by you
        public void LegendDown(Npc n)
        {
            int xp = 120 + 18 * n.level;
            GainXp(xp);
            Chat("You have struck down " + n.name + ". The city will not forget it.", ERR);
            Notify("LEGEND DOWN", n.name + " has fallen. +" + xp + " XP", BEEF_C, null, null, 6, "down:" + n.id);
        }
    }
}
