using UnityEngine;

namespace AdNostra
{
    // The savannah's seasons, by the real date, as the sun follows the real clock. Ad-Nostra keeps an East African
    // savannah's calendar: the short rains turn the plains green from November, a drier spell eases off in January and
    // February, the long rains peak in April, and from June the grass dries back to gold through the dry season,
    // driest in September. (The city's lawns, palms and paved wards are watered and stay as they are.)
    //
    // Green is 0 (the dry season's gold) to 1 (the height of the rains). The shaders read it as _AdGreen
    // (AdNostraSeason.cginc): the open ground and the savannah's trees, marked with vertex alpha MARK, and the grass,
    // which also grows taller and flowers in the rains. /season in the chat overrides it (kept in PlayerPrefs).
    public static class Season
    {
        // how green the plains are in the middle of each month, January to December
        static readonly float[] MONTH = { 0.75f, 0.7f, 0.85f, 1f, 0.9f, 0.55f, 0.25f, 0.05f, 0f, 0.15f, 0.6f, 0.85f };

        // vertex alpha marking a surface that follows the season (the shader: alpha 0.1 fully, 0.3 and above not at all)
        public const float MARK = 0.1f;
        public static Color Mark(Color c, float amount = 1) { c.a = 0.3f - 0.2f * Mathf.Clamp01(amount); return c; }

        static float over = -1; static bool loaded;
        public static float Override { get { Load(); return over; } }   // >= 0: a fixed season (/season), else the calendar

        public static float Green => Override >= 0 ? Mathf.Clamp01(Override) : ByDate(WebClock.Now);

        public static float ByDate(System.DateTime d)
        {
            float days = System.DateTime.IsLeapYear(d.Year) ? 366 : 365;
            float m = (d.DayOfYear - 1 + (float)d.TimeOfDay.TotalHours / 24) / days * 12 - 0.5f;   // 0 = mid-January
            int i = Mathf.FloorToInt(m); float f = m - i;
            float a = MONTH[((i % 12) + 12) % 12], b = MONTH[(((i + 1) % 12) + 12) % 12];
            return Mathf.Lerp(a, b, f * f * (3 - 2 * f));
        }

        public static string Describe(float g, bool calendar)
        {
            string s = g > 0.8f ? "the rains: the savannah is green" : g > 0.5f ? "the green season" : g > 0.2f ? "the grass is turning" : "the dry season: the savannah is gold";
            return s + " (" + Mathf.RoundToInt(g * 100) + "% green" + (calendar ? ", by the calendar)" : ", fixed with /season)");
        }

        static void Load() { if (loaded) return; loaded = true; over = PlayerPrefs.GetFloat("adnostra.season", -1); }

        // a fixed season (0..1), or -1 to follow the calendar again
        public static void Set(float v) { loaded = true; over = v; PlayerPrefs.SetFloat("adnostra.season", v); PlayerPrefs.Save(); Apply(); }

        // DayCycle calls this with the light every few seconds
        public static void Apply() { Shader.SetGlobalFloat("_AdGreen", Green); }
    }
}
