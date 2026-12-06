using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace AdNostra
{
    // Bios: who everyone says they are, generously exaggerated (lines.json BIO_ORIGIN, BIO_FEAT, BIO_QUIRK, BIO_GOAL).
    // The other Ascendants each have one, the same every time you meet them (it's seeded by their name). Your own
    // Ascendants write theirs in the Ascendant maker (or roll one), and Residents keep theirs in the city.
    public static class Bios
    {
        public const int MAX = 400;   // characters in a bio you write

        // the same bio for the same name, every time
        public static string For(string name, string race, string cls, string gender, string home = null)
        {
            var rng = new System.Random(Hash(name ?? ""));
            var parts = new List<string>
            {
                Pick("BIO_ORIGIN", rng),
                Pick("BIO_FEAT", rng),
                Pick("BIO_QUIRK", rng),
            };
            if (rng.NextDouble() < 0.6) parts.Add(Pick("BIO_GOAL", rng));
            if (home != null && rng.NextDouble() < 0.5) parts.Insert(1, Pick("BIO_HOME", rng));   // where they're from, and what they say about it
            return Fill(string.Join(" ", parts.FindAll(s => s != null)), name, race, cls, gender, home);
        }

        // someone known only by name (a guild member who isn't about): race, class and gender settled from the name
        public static string ForName(string name)
        {
            int h = Hash(name + "|look");
            var races = Races.All; var classes = Data.D.classes;
            string race = races.Length > 0 ? races[h % races.Length].id : "human";
            string cls = classes.Length > 0 ? classes[(h / 7) % classes.Length].id : "vanguard";
            string gender = Appearance.Genders[(h / 31) % Appearance.Genders.Length];
            return For(name, race, cls, gender, Races.HomeFor(race, h / 97)?.name);
        }

        // "WRITE ONE FOR ME" in the Ascendant maker: a fresh one each time, about your draft
        public static string Roll(SaveData d)
        {
            var rng = new System.Random(Random.Range(int.MinValue, int.MaxValue));
            string first = Random.value < 0.5f ? Pick("BIO_PLAYER", rng) : Pick("BIO_ORIGIN", rng);
            string s = first + " " + Pick("BIO_FEAT", rng) + " " + Pick("BIO_QUIRK", rng);
            var home = Races.HomeOf(Races.Get(d.race), d.homeworld);
            if (home != null && Random.value < 0.6f) s = first + " " + Pick("BIO_HOME", rng) + " " + Pick("BIO_QUIRK", rng);
            s = Fill(s, string.IsNullOrWhiteSpace(d.name) ? "This Ascendant" : d.name.Trim(), d.race, d.cls, d.gender, home?.name);
            return s.Length > MAX ? s.Substring(0, MAX) : s;
        }

        static string Pick(string key, System.Random rng)
        {
            var l = Lines.List(key);
            return l.Count > 0 ? l[rng.Next(l.Count)] : null;
        }

        static string Fill(string s, string name, string race, string cls, string gender, string home = null)
        {
            bool m = gender == "male", f = gender == "female";
            return s.Replace("{name}", name)
                    .Replace("{home}", home != null ? Races.Proper(home) : "somewhere far away")
                    .Replace("{race}", Races.Get(race).name)
                    .Replace("{cls}", Data.Class(cls).name)
                    .Replace("{they}", m ? "he" : f ? "she" : "they")
                    .Replace("{them}", m ? "him" : f ? "her" : "them")
                    .Replace("{their}", m ? "his" : f ? "her" : "their")
                    .Replace("{own}", m || f ? "owns" : "own");
        }

        // ---------------------------------------------------------------- what a bio says about your past
        // A bio is read for three sides: Terra Imperia (or Hawthorne), the Catharsis (or Zark), and the city (Ad-Nostra,
        // the Concord, the Governor, the Mascars). For each it says one of:
        //   Loyal:   still with them: a member, soldier, affiliate or follower ("a Catharsis affiliate", "serves Lord Zark"),
        //            or loyal ("still loyal to Hawthorne", "the Imperia will rise again")
        //   Ex:      gone from them ("ex", "former", "deserted", "veteran", "walked away"...), and not still loyal
        //   Against: against them ("fought against", "enemy to", "hates", "sworn enemy of")
        //   None:    not mentioned
        // It is read clause by clause (commas, "but", "while"...), so "loyal to Hawthorne, enemy to both Ad-Nostra and
        // the Catharsis" is loyal to the Imperia and against the city and the Catharsis; a clause with nothing to say for
        // itself ("Former soldier, Terra Imperia 3rd Legion") borrows its sentence's words. Across the bio, Loyal
        // outweighs Against, which outweighs Ex.
        //
        // What that means in the city (Game.Social.cs):
        //   an enemy of Ad-Nostra (Outlaw): Loyal to the Imperia or the Catharsis, or Against the city
        //   spared by the Catharsis' creatures (CatharsisFriend): Loyal to the Catharsis, or Loyal to Hawthorne and not
        //     Against the Catharsis. Loyal to Hawthorne and against the Catharsis: hunted by both sides
        public enum Past { None, Ex, Loyal, Against }
        public enum Side { Imperia, Catharsis, City }
        public const string TERRA_IMPERIA = "ti", CATHARSIS = "cr", LOYALIST = "hl", CATHARSIS_LOYALIST = "crl";
        static readonly Regex TI_RX = new Regex(@"hawthorne|terra\s*imperia|\bimperia\b|\bimperial\b", RegexOptions.IgnoreCase);
        static readonly Regex CR_RX = new Regex(@"catharsis|\bzark\b", RegexOptions.IgnoreCase);
        static readonly Regex CITY_RX = new Regex(@"ad[\s-]*nostra|\bconcord\b|\bgovernor\b|croxian|\bmascars?\b", RegexOptions.IgnoreCase);
        static readonly Regex EX_RX = new Regex(@"\b(ex|former|formerly|once|used to|deserted|deserter|defected|defector|escaped|left|quit|walked away|walked out|retired|reformed|recovering|renounced|renounces|turned (his|her|their) back|no longer|broke away|broke from|redeemed|veteran|vet|survivor|got out)\b", RegexOptions.IgnoreCase);
        static readonly Regex MEMBER_RX = new Regex(@"\b(serve|serves|served|serving|servant|member|affiliate|affiliated|cultist|cult|follower|follows|acolyte|disciple|devotee|zealot|believer|believes|agent|operative|spy|soldier|trooper|legionary|officer|sergeant|captain|commander|general|worships?|worshipper|sworn|fights for|fought for|works for|worked for|part of|joined|recruit|recruited|enforcer|herald|vessel|priest|warlord|commissar)\b", RegexOptions.IgnoreCase);
        static readonly Regex LOYAL_RX = new Regex(@"\b(loyal|loyalist|loyalists|still serves?|still believes?|true believer|revive|revival|reviving|restore|restoring|rebuild|rebuilding|return of|rise again|will rise|will return|bring back|devoted to|faithful to|never left|long live|hail|avenge)\b|will of zark|praise zark", RegexOptions.IgnoreCase);
        static readonly Regex AGAINST_RX = new Regex(@"\b(against|fought the|fighting the|fights the|hunts?|hunted|hunting|killed|slew|slays?|destroy|destroyed|hates?|hated|enemy|enemies|foe|foes|victim|stop|stopping|prevent|resist|resisted|opposes?|opposed|hostile|at war|despises?|loathes?|traitor to|betray|betrayed|burn|overthrow|topple)\b", RegexOptions.IgnoreCase);
        // against the city: only words of enmity ("hunts for the Governor" is work, not war)
        static readonly Regex CITY_AGAINST_RX = new Regex(@"\b(against|destroy|destroyed|hates?|hated|enemy|enemies|foe|foes|hostile|at war|despises?|loathes?|traitor to|betray|betrayed|burn|overthrow|topple)\b", RegexOptions.IgnoreCase);
        static readonly Regex SENTENCES = new Regex(@"[.!?;\n]+");
        static readonly Regex CLAUSES = new Regex(@",|\bbut\b|\byet\b|\bwhile\b|\bthough\b|\balthough\b|\bwhereas\b|\bhowever\b", RegexOptions.IgnoreCase);

        static Past Judge(string text, Side side)
        {
            if ((side == Side.City ? CITY_AGAINST_RX : AGAINST_RX).IsMatch(text)) return Past.Against;
            if (side == Side.City) return Past.None;   // the city has no members to be, or leave
            if (LOYAL_RX.IsMatch(text)) return Past.Loyal;
            if (EX_RX.IsMatch(text)) return Past.Ex;
            if (MEMBER_RX.IsMatch(text)) return Past.Loyal;   // still one of them
            return Past.None;
        }

        public static Past PastWith(string bio, Side side)
        {
            if (string.IsNullOrWhiteSpace(bio)) return Past.None;
            var key = side == Side.Imperia ? TI_RX : side == Side.Catharsis ? CR_RX : CITY_RX;
            bool loyal = false, against = false, ex = false;
            foreach (var sentence in SENTENCES.Split(bio))
            {
                if (!key.IsMatch(sentence)) continue;
                foreach (var clause in CLAUSES.Split(sentence))
                {
                    if (!key.IsMatch(clause)) continue;
                    var j = Judge(clause, side);
                    if (j == Past.None) j = Judge(sentence, side);   // the clause says nothing itself: its sentence does
                    if (j == Past.Loyal) loyal = true; else if (j == Past.Against) against = true; else if (j == Past.Ex) ex = true;
                }
            }
            return loyal ? Past.Loyal : against ? Past.Against : ex ? Past.Ex : Past.None;
        }

        // The anarchist: a bio that hates everything ("hates everything", "an anarchist", "no gods, no masters", "trusts no
        // one", "bows to no one"), said of nothing in particular (not "hates everything about the Catharsis") and loyal
        // to nobody (not "loyal to Hawthorne, hates everyone else"). An enemy of every side: the city's (the Legends
        // attack in town, no quests), and the Catharsis' (their creatures hunt them as anyone); no guild takes them, and
        // nobody comes when they call for help.
        static readonly Regex ANARCHY_RX = new Regex(@"\banarch(y|ist|ists|ism|ic)\b|\b(hates?|hated|despises?|loathes?)\s+(everything|everyone|everybody|all of (it|them)|the (whole )?world|it all|all)\b|\benem(y|ies) (of|to) (all|everyone|everything|everybody|the world)\b|\bagainst (everything|everyone|everybody|all)\b|\bno (gods|masters|rulers|kings|lords|flags)\b|\btrusts? no ?(one|body)\b|\bburn (it all|everything|the world)\b|\b(loyal|answers?|bows?|kneels?) to no ?(one|body)\b|\bserves? no ?(one|body)\b", RegexOptions.IgnoreCase);

        public static bool IsAnarchist(string bio)
        {
            if (string.IsNullOrWhiteSpace(bio)) return false;
            if (PastWith(bio, Side.Imperia) == Past.Loyal || PastWith(bio, Side.Catharsis) == Past.Loyal) return false;   // loyal to someone, then
            foreach (var sentence in SENTENCES.Split(bio))
                foreach (var clause in CLAUSES.Split(sentence))
                    if (ANARCHY_RX.IsMatch(clause) && !TI_RX.IsMatch(clause) && !CR_RX.IsMatch(clause) && !CITY_RX.IsMatch(clause)) return true;
            return false;
        }

        // an enemy of Ad-Nostra: still with Terra Imperia or the Catharsis, against the city itself, or against everything
        public static bool IsOutlaw(string bio) => PastWith(bio, Side.Imperia) == Past.Loyal || PastWith(bio, Side.Catharsis) == Past.Loyal || PastWith(bio, Side.City) == Past.Against || IsAnarchist(bio);

        // spared by the Catharsis' creatures: one of theirs, or Hawthorne's (who served the Catharsis at the end) unless
        // the bio sets them against the Catharsis
        public static bool IsCatharsisFriend(string bio)
        {
            var cr = PastWith(bio, Side.Catharsis);
            return cr == Past.Loyal || (cr != Past.Against && PastWith(bio, Side.Imperia) == Past.Loyal && !IsAnarchist(bio));
        }

        // which = TERRA_IMPERIA / CATHARSIS (walked away: the Remnants' channels), LOYALIST / CATHARSIS_LOYALIST (still with them)
        public static bool Affiliated(string bio, string which)
        {
            switch (which)
            {
                case TERRA_IMPERIA: return PastWith(bio, Side.Imperia) == Past.Ex;
                case LOYALIST: return PastWith(bio, Side.Imperia) == Past.Loyal;
                case CATHARSIS: return PastWith(bio, Side.Catharsis) == Past.Ex;
                case CATHARSIS_LOYALIST: return PastWith(bio, Side.Catharsis) == Past.Loyal;
            }
            return false;
        }

        public static int Hash(string s)
        {
            unchecked
            {
                int h = (int)2166136261u;
                foreach (char c in s) h = (h ^ c) * 16777619;
                return h & 0x7fffffff;
            }
        }
    }
}
