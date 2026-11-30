using System;
using System.Collections.Generic;

namespace AdNostra
{
    // Who governs Ad-Nostra today. Like any office, the Governor's has bad days: Croxian Mascar falls ill or is called
    // away, and one of his three deputies stands on the dais for that one day, giving out his orders for the day.
    //
    // The schedule comes from the real calendar and is the same for everyone: for each year, exactly 80% of the days
    // are Croxian's and the other 20% are spread at random over the year, each given to one deputy at random (never
    // the same deputy two days running). The day turns over at local midnight.
    public static class Deputy
    {
        public class Info
        {
            public string id, name, title, lines;
            public int pl;   // their power level while they hold the office
        }

        public static readonly Info[] ALL =
        {
            new Info { id = "orion", name = "Orion Mascar", title = "Deputy Governor of Ad-Nostra", lines = "DEPUTY_ORION", pl = 9 },
            new Info { id = "darius", name = "Darius Ancin", title = "Deputy Governor of Ad-Nostra", lines = "DEPUTY_DARIUS", pl = 8 },
            new Info { id = "malia", name = "Malia Mascar", title = "Deputy Governor of Ad-Nostra", lines = "DEPUTY_MALIA", pl = 7 },
        };

        public const float CROXIAN_SHARE = 0.8f;

        // per year: for each day of the year (0-based), -1 for Croxian or the index of the deputy
        static readonly Dictionary<int, sbyte[]> years = new Dictionary<int, sbyte[]>();

        static sbyte[] Year(int year)
        {
            if (years.TryGetValue(year, out var days)) return days;
            int n = DateTime.IsLeapYear(year) ? 366 : 365;
            days = new sbyte[n];
            for (int i = 0; i < n; i++) days[i] = -1;
            // our own generator (not System.Random), so the schedule is identical on every platform and runtime
            uint s = (uint)year * 2654435761u ^ 0xAD2137u;
            uint Next() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return s; }
            for (int k = 0; k < 8; k++) Next();
            var order = new int[n];
            for (int i = 0; i < n; i++) order[i] = i;
            for (int i = n - 1; i > 0; i--) { int j = (int)(Next() % (uint)(i + 1)); (order[i], order[j]) = (order[j], order[i]); }
            int deputyDays = (int)Math.Round(n * (1 - CROXIAN_SHARE));
            var picked = new List<int>(deputyDays);
            for (int i = 0; i < deputyDays; i++) picked.Add(order[i]);
            picked.Sort();
            int prev = -1, prevDay = -10;
            foreach (int d in picked)
            {
                int who = (int)(Next() % (uint)ALL.Length);
                if (d == prevDay + 1 && who == prev) who = (who + 1 + (int)(Next() % (uint)(ALL.Length - 1))) % ALL.Length;
                days[d] = (sbyte)who;
                prev = who; prevDay = d;
            }
            years[year] = days;
            return days;
        }

        // the deputy holding the office on that date, or null when Croxian governs
        public static Info On(DateTime date)
        {
            int who = Year(date.Year)[date.DayOfYear - 1];
            return who < 0 ? null : ALL[who];
        }

        public static Info Today => On(DateTime.Now);

        // the deputy taking the day off to recover: whoever held the office the day before (never the same person
        // as today's deputy, since no one deputises two days running)
        public static Info OffOn(DateTime date) => On(date.Date.AddDays(-1));

        public static string Line(Info d, string key, string playerName = null) => Lines.Get(d.lines, key, playerName);
    }
}
