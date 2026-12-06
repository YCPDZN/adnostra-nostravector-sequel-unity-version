using System;
using UnityEngine;

namespace AdNostra
{
    // The real time of day, with the real sun: its position comes from the solar formulas for the player's place
    // (guessed from the time zone), so sunrise, sunset and its height match the sky outside. It follows the player's own clock: it rises in the east (+X), crosses the south (-Z)
    // and sets in the west (-X), with longer, higher days in (northern) summer. At night the moon lights the savannah
    // and the stars come out. Sky, sunlight, fog and ambient light blend through five moods by the sun's height:
    // night, blue hour, sunset, golden hour (the look the game was built around) and full day.
    //
    // It updates every few seconds (the sun moves a quarter of a degree a minute), re-renders the sky reflection when
    // the light has changed enough, and stands aside for the title screen, which keeps its own sunset.
    public class DayCycle
    {
        struct Mood
        {
            public float e;   // sun elevation (degrees) at which this mood is pure
            public Color top, horizon, ground, sun, cloudLit, cloudShade, fog, ambSky, ambEq, ambGround, light;
            public float intensity;
        }

        static Color C(float r, float g, float b) => new Color(r, g, b);

        static readonly Mood[] MOODS =
        {
            new Mood { e = -16, top = C(.015f,.022f,.05f), horizon = C(.05f,.07f,.13f), ground = C(.025f,.025f,.03f), sun = C(.42f,.5f,.7f), cloudLit = C(.12f,.14f,.2f), cloudShade = C(.05f,.06f,.09f),
                       fog = C(.05f,.07f,.12f), ambSky = C(.21f,.26f,.42f), ambEq = C(.15f,.17f,.27f), ambGround = C(.08f,.08f,.1f), light = C(.6f,.7f,.95f), intensity = 0.55f },
            new Mood { e = -5, top = C(.1f,.13f,.28f), horizon = C(.72f,.44f,.4f), ground = C(.2f,.16f,.15f), sun = C(1f,.52f,.32f), cloudLit = C(.85f,.5f,.45f), cloudShade = C(.25f,.22f,.32f),
                       fog = C(.48f,.37f,.38f), ambSky = C(.32f,.34f,.5f), ambEq = C(.46f,.37f,.36f), ambGround = C(.18f,.15f,.14f), light = C(1f,.6f,.45f), intensity = 0.35f },
            new Mood { e = 4, top = C(.22f,.3f,.5f), horizon = C(1f,.58f,.32f), ground = C(.38f,.28f,.2f), sun = C(1f,.66f,.38f), cloudLit = C(1f,.75f,.55f), cloudShade = C(.45f,.4f,.5f),
                       fog = C(.9f,.62f,.42f), ambSky = C(.42f,.45f,.58f), ambEq = C(.68f,.5f,.38f), ambGround = C(.3f,.24f,.18f), light = C(1f,.7f,.45f), intensity = 1.1f },
            new Mood { e = 20, top = C(.30f,.42f,.60f), horizon = C(1f,.70f,.40f), ground = C(.42f,.32f,.22f), sun = C(1f,.78f,.48f), cloudLit = C(1f,.86f,.70f), cloudShade = C(.44f,.42f,.52f),
                       fog = C(.95f,.74f,.5f), ambSky = C(.5f,.55f,.66f), ambEq = C(.72f,.58f,.43f), ambGround = C(.34f,.27f,.2f), light = C(1f,.8f,.58f), intensity = 1.35f },
            new Mood { e = 45, top = C(.22f,.42f,.78f), horizon = C(.72f,.8f,.88f), ground = C(.5f,.43f,.34f), sun = C(1f,.95f,.85f), cloudLit = C(1f,1f,.98f), cloudShade = C(.6f,.64f,.72f),
                       fog = C(.74f,.8f,.86f), ambSky = C(.55f,.63f,.78f), ambEq = C(.7f,.68f,.62f), ambGround = C(.4f,.34f,.27f), light = C(1f,.96f,.88f), intensity = 1.45f },
        };

        readonly World W;
        float nextT, reflE = 999;
        public float SunElevation { get; private set; }
        public bool paused;   // the title screen sets its own sky

        public DayCycle(World w) { W = w; }

        public static float Hours => (float)WebClock.Now.TimeOfDay.TotalHours;
        public static string Clock => WebClock.Now.ToString("HH:mm");

        // Where on Earth the player is, for the real sun: guessed from the computer's time zone (no location access
        // needed). Can be set directly (latitude north +, longitude east +).
        public static float Latitude = float.NaN, Longitude = float.NaN;
        static readonly (string key, float lat, float lon)[] ZONES =
        {
            ("London", 51.51f, -0.13f), ("GMT Standard", 51.51f, -0.13f), ("Dublin", 53.35f, -6.26f), ("Lisbon", 38.72f, -9.14f),
            ("Belfast", 54.6f, -5.93f), ("Edinburgh", 55.95f, -3.19f),
            ("Paris", 48.86f, 2.35f), ("Romance", 48.86f, 2.35f), ("Berlin", 52.52f, 13.4f), ("W. Europe", 52.52f, 13.4f),
            ("Madrid", 40.42f, -3.7f), ("Rome", 41.9f, 12.5f), ("Amsterdam", 52.37f, 4.9f), ("Stockholm", 59.33f, 18.07f),
            ("Athens", 37.98f, 23.73f), ("GTB", 37.98f, 23.73f), ("Istanbul", 41.0f, 28.98f), ("Moscow", 55.76f, 37.62f), ("Russian", 55.76f, 37.62f),
            ("New_York", 40.71f, -74f), ("Eastern", 40.71f, -74f), ("Chicago", 41.88f, -87.63f), ("Central", 41.88f, -87.63f),
            ("Denver", 39.74f, -104.99f), ("Mountain", 39.74f, -104.99f), ("Los_Angeles", 34.05f, -118.24f), ("Pacific", 34.05f, -118.24f),
            ("Toronto", 43.65f, -79.38f), ("Sao_Paulo", -23.55f, -46.63f), ("Johannesburg", -26.2f, 28.05f), ("South Africa", -26.2f, 28.05f),
            ("Lagos", 6.52f, 3.38f), ("Nairobi", -1.29f, 36.82f), ("E. Africa", -1.29f, 36.82f), ("Cairo", 30.04f, 31.24f), ("Egypt", 30.04f, 31.24f),
            ("Dubai", 25.2f, 55.27f), ("Arabian", 25.2f, 55.27f), ("Kolkata", 22.57f, 88.36f), ("India", 28.61f, 77.21f),
            ("Singapore", 1.35f, 103.82f), ("Shanghai", 31.23f, 121.47f), ("China", 39.9f, 116.4f), ("Tokyo", 35.68f, 139.69f),
            ("Seoul", 37.57f, 126.98f), ("Sydney", -33.87f, 151.21f), ("AUS Eastern", -33.87f, 151.21f), ("Melbourne", -37.81f, 144.96f),
            ("Perth", -31.95f, 115.86f), ("Auckland", -36.85f, 174.76f), ("New Zealand", -36.85f, 174.76f),
        };

        static void Locate()
        {
            if (!float.IsNaN(Latitude) && !float.IsNaN(Longitude)) return;
            string id = WebClock.ZoneId;
            foreach (var z in ZONES) if (id.IndexOf(z.key, StringComparison.OrdinalIgnoreCase) >= 0) { Latitude = z.lat; Longitude = z.lon; return; }
            // unknown zone: the zone's own meridian, at a mid-northern latitude
            Longitude = (float)WebClock.UtcOffsetHours * 15; Latitude = 45;
        }

        // the sun this morning or afternoon? (for the names of the hours)
        public static bool Morning { get; private set; } = true;
        static float noonE = 45;   // how high the sun climbs today

        // The sun's direction (towards it) at a moment, from the real solar position at the player's location (the
        // NOAA solar calculator's formulas): it rises, crosses and sets when and where it does outside their window.
        // The world's east is +X and south -Z.
        public static Vector3 SunDir(DateTime now, out float elevation) => Solar(now, out elevation, true);

        // The moon: its phase from the date (a synodic month of 29.53 days counted from a known new moon), and its place
        // in the sky as the sun's path a phase's worth of hours later (it rises about 50 minutes later each day: new
        // with the sun, full opposite it). Good to a few degrees, which is what the eye can tell.
        public static float MoonPhase(DateTime now)
        {
            double days = (WebClock.ToUtc(now) - new DateTime(2000, 1, 6, 18, 14, 0, DateTimeKind.Utc)).TotalDays;
            double p = days / 29.530588853; return (float)(p - Math.Floor(p));
        }
        public static float MoonLit(float phase) => 0.5f - 0.5f * Mathf.Cos(phase * 2 * Mathf.PI);
        public static Vector3 MoonDir(DateTime now, out float elevation) => Solar(now.AddHours(-MoonPhase(now) * 24.84), out elevation, false);

        static Vector3 Solar(DateTime now, out float elevation, bool track)
        {
            Locate();
            var utc = WebClock.ToUtc(now);
            double hour = utc.TimeOfDay.TotalHours;
            int days = DateTime.IsLeapYear(utc.Year) ? 366 : 365;
            double g = 2 * Math.PI / days * (utc.DayOfYear - 1 + (hour - 12) / 24);
            double eqTime = 229.18 * (0.000075 + 0.001868 * Math.Cos(g) - 0.032077 * Math.Sin(g) - 0.014615 * Math.Cos(2 * g) - 0.040849 * Math.Sin(2 * g));
            double decl = 0.006918 - 0.399912 * Math.Cos(g) + 0.070257 * Math.Sin(g) - 0.006758 * Math.Cos(2 * g) + 0.000907 * Math.Sin(2 * g)
                          - 0.002697 * Math.Cos(3 * g) + 0.00148 * Math.Sin(3 * g);
            double trueSolar = hour * 60 + eqTime + 4 * Longitude;                 // minutes
            double ha = (trueSolar / 4 - 180) * Math.PI / 180;                     // hour angle, negative in the morning
            double lat = Latitude * Math.PI / 180;
            double sinEl = Math.Sin(lat) * Math.Sin(decl) + Math.Cos(lat) * Math.Cos(decl) * Math.Cos(ha);
            double el = Math.Asin(Math.Max(-1, Math.Min(1, sinEl)));
            double az = Math.Atan2(Math.Sin(ha), Math.Cos(ha) * Math.Sin(lat) - Math.Tan(decl) * Math.Cos(lat)) + Math.PI;   // from north, clockwise
            if (track)
            {
                Morning = Math.Sin(ha) < 0;
                noonE = 90 - Mathf.Abs(Latitude - (float)(decl * 180 / Math.PI));
            }
            elevation = (float)(el * 180 / Math.PI);
            var flat = new Vector3((float)Math.Sin(az), 0, (float)Math.Cos(az));   // north +Z, east +X
            return (flat * Mathf.Cos((float)el) + Vector3.up * Mathf.Sin((float)el)).normalized;
        }

        static Mood Blend(float e)
        {
            if (e <= MOODS[0].e) return MOODS[0];
            for (int i = 0; i < MOODS.Length - 1; i++)
            {
                var a = MOODS[i]; var b = MOODS[i + 1];
                if (e > b.e) continue;
                float k = Mathf.SmoothStep(0, 1, (e - a.e) / (b.e - a.e));
                return new Mood
                {
                    e = e,
                    top = Color.Lerp(a.top, b.top, k), horizon = Color.Lerp(a.horizon, b.horizon, k), ground = Color.Lerp(a.ground, b.ground, k),
                    sun = Color.Lerp(a.sun, b.sun, k), cloudLit = Color.Lerp(a.cloudLit, b.cloudLit, k), cloudShade = Color.Lerp(a.cloudShade, b.cloudShade, k),
                    fog = Color.Lerp(a.fog, b.fog, k), ambSky = Color.Lerp(a.ambSky, b.ambSky, k), ambEq = Color.Lerp(a.ambEq, b.ambEq, k),
                    ambGround = Color.Lerp(a.ambGround, b.ambGround, k), light = Color.Lerp(a.light, b.light, k), intensity = Mathf.Lerp(a.intensity, b.intensity, k),
                };
            }
            return MOODS[MOODS.Length - 1];
        }

        // every few seconds in the world (force: now)
        public void Update(bool force = false)
        {
            if (paused) return;
            if (!force && Time.unscaledTime < nextT) return;
            nextT = Time.unscaledTime + 5;
            var sun = SunDir(WebClock.Now, out float e);
            Apply(sun, e);
        }

        // The title screen at the real time of day, keeping its composition: the sun stands at its true height, but
        // always behind the Governor and to his right (titleFlat, the direction the camera looks into); after dark it
        // swings round behind the camera so the moon (opposite the sun) hangs in view instead.
        public void ApplyTitle(Vector3 titleSun)
        {
            paused = true;
            SunDir(WebClock.Now, out float e);
            var flat = new Vector3(titleSun.x, 0, titleSun.z).normalized;
            if (e < -4) flat = -flat;
            // a sun higher than ~38 degrees would be out of the frame; keep the day's light but let it stay visible
            float shown = Mathf.Min(e, 38) * Mathf.Deg2Rad;
            // after dark the moon is put in the shot (low behind the Governor, to his right) instead
            Vector3? moon = null;
            if (e < -4) { var tf = new Vector3(titleSun.x, 0, titleSun.z).normalized; float me = 16 * Mathf.Deg2Rad; moon = (tf * Mathf.Cos(me) + Vector3.up * Mathf.Sin(me)).normalized; }
            Apply((flat * Mathf.Cos(shown) + Vector3.up * Mathf.Sin(shown)).normalized, e, false, moon);
        }

        // what the sky looks like now, in words (the title screen shows it)
        public static string Phase(float e)
        {
            bool morning = Morning;
            if (e < -12) return "NIGHT";
            if (e < -4) return morning ? "BEFORE DAWN" : "BLUE HOUR";
            if (e < 4) return morning ? "SUNRISE" : "SUNSET";
            if (e < 20) return "GOLDEN HOUR";
            return e > 0 && Mathf.Abs(e - noonE) < 4 ? "MIDDAY" : morning ? "MORNING" : "AFTERNOON";
        }

        public void Resume() { paused = false; Update(true); }

        // 1 in Antarctica (World.UpdateAntarctica): the same sun and sky, but cold white fog, and the ambient light
        // thrown back up off the snow, cool and bright
        public static float Polar;

        void Apply(Vector3 sun, float e, bool exposure = true, Vector3? moonAt = null)
        {
            SunElevation = e;
            var m = Blend(e);
            float night = 1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01((e + 12) / 9f));   // stars, and the moon taking over the light
            // the moon, where it really is tonight, and how much of it is lit
            float phase = MoonPhase(WebClock.Now), lit = MoonLit(phase);
            Vector3 moonSky = moonAt ?? MoonDir(WebClock.Now, out _);
            // the light: the sun by day; at night the moon (if it's up; otherwise a faint skylight from high above),
            // as bright as its phase; a dim handover at dusk
            Vector3 moon = moonSky.y > 0.08f ? moonSky : (new Vector3(-sun.x, 0, -sun.z).normalized * 0.75f + Vector3.up * 0.66f).normalized;
            bool moonlit = e < -4;
            Vector3 lightDir = moonlit ? moon : sun;
            float fade = moonlit ? Mathf.SmoothStep(0, 1, Mathf.Clamp01((-4 - e) / 6f)) * (moonSky.y > 0.08f ? 0.35f + 0.65f * lit : 0.3f)
                                 : Mathf.SmoothStep(0, 1, Mathf.Clamp01((e + 4) / 7f));
            var L = W.sun;
            if (L)
            {
                L.transform.rotation = Quaternion.LookRotation(-lightDir);
                L.color = m.light;
                L.intensity = Mathf.Max(0.02f, m.intensity * fade);
                L.shadowStrength = moonlit ? 0.45f : 0.78f;
            }
            var sky = RenderSettings.skybox;
            if (sky)
            {
                sky.SetColor("_Top", m.top); sky.SetColor("_Horizon", m.horizon); sky.SetColor("_Ground", m.ground);
                sky.SetColor("_CloudLit", m.cloudLit); sky.SetColor("_CloudShade", m.cloudShade);
                sky.SetVector("_SunDir", sun);
                sky.SetColor("_SunColor", m.sun);
                sky.SetVector("_MoonDir", moonSky);
                sky.SetFloat("_MoonPhase", phase);
                // the moon looks paler and fainter against a day sky
                sky.SetColor("_MoonColor", Color.Lerp(new Color(0.75f, 0.78f, 0.85f), new Color(1f, 0.97f, 0.9f), night) * Mathf.Lerp(0.5f, 0.95f, night));
                sky.SetFloat("_Night", night);
                // the photographed sky: night until the sun is 3 degrees from rising, then the sunrise (or, in the
                // evening, sunset) photo, giving way to the day photo as the sun climbs from 6 to 18 degrees
                float wNight = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-10, -3, e));
                float wDay = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(6, 18, e));
                float wTwi = Mathf.Max(0, 1 - wNight - wDay);
                sky.SetVector("_SkyW", new Vector4(wDay, wNight, Morning ? wTwi : 0, Morning ? 0 : wTwi));
            }
            RenderSettings.fogColor = m.fog;
            // the season: the light bounced up from the land is greener when the plains are green
            Season.Apply();
            float g = Season.Green;
            var bounce = new Color(m.ambGround.r * 0.78f, m.ambGround.g * 1.04f, m.ambGround.b * 0.72f);
            RenderSettings.ambientSkyColor = m.ambSky;
            RenderSettings.ambientEquatorColor = Color.Lerp(m.ambEq, new Color(m.ambEq.r * 0.94f, m.ambEq.g * 1.01f, m.ambEq.b * 0.92f), g);
            RenderSettings.ambientGroundColor = Color.Lerp(m.ambGround, bounce, g * 0.85f);
            if (Polar > 0)
            {
                float lum = Mathf.Clamp01(m.fog.grayscale * 1.5f);   // how much light there is (dark at night, bright by day)
                var cold = new Color(0.8f, 0.87f, 0.95f) * Mathf.Lerp(0.18f, 1.05f, lum);
                RenderSettings.fogColor = Color.Lerp(m.fog, cold, 0.85f * Polar);
                RenderSettings.ambientSkyColor = Color.Lerp(RenderSettings.ambientSkyColor, new Color(m.ambSky.r * 0.88f, m.ambSky.g * 0.98f, m.ambSky.b * 1.18f), Polar);
                RenderSettings.ambientEquatorColor = Color.Lerp(RenderSettings.ambientEquatorColor, new Color(0.62f, 0.68f, 0.76f) * Mathf.Lerp(0.25f, 1.1f, lum), Polar);
                RenderSettings.ambientGroundColor = Color.Lerp(RenderSettings.ambientGroundColor, new Color(0.7f, 0.76f, 0.84f) * Mathf.Lerp(0.2f, 1.15f, lum), Polar);   // the snow's bounce
            }
            Shader.SetGlobalVector("_AdSunDir", lightDir);
            Shader.SetGlobalColor("_AdSunColor", m.light * m.intensity * fade);
            // eyes adjust a little to the dark
            if (exposure && Game.I && Game.I.cam)
            {
                var post = Game.I.cam.GetComponent<Post>();
                if (post) post.exposure = Mathf.Lerp(1.3f, 1f, Mathf.SmoothStep(-12, 2, e));
            }
            if (Mathf.Abs(e - reflE) > 4) { reflE = e; W.RefreshSkyReflection(); }
        }
    }
}
