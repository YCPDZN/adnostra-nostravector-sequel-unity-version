using System;
using UnityEngine;

namespace AdNostra
{
    // The real time of day. The sun follows the player's own clock: it rises in the east (+X), crosses the south (-Z)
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
                       fog = C(.05f,.07f,.12f), ambSky = C(.12f,.15f,.26f), ambEq = C(.09f,.1f,.16f), ambGround = C(.05f,.05f,.06f), light = C(.55f,.65f,.9f), intensity = 0.32f },
            new Mood { e = -5, top = C(.1f,.13f,.28f), horizon = C(.72f,.44f,.4f), ground = C(.2f,.16f,.15f), sun = C(1f,.52f,.32f), cloudLit = C(.85f,.5f,.45f), cloudShade = C(.25f,.22f,.32f),
                       fog = C(.48f,.37f,.38f), ambSky = C(.28f,.3f,.44f), ambEq = C(.44f,.35f,.33f), ambGround = C(.17f,.14f,.13f), light = C(1f,.6f,.45f), intensity = 0.25f },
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

        public static float Hours => (float)DateTime.Now.TimeOfDay.TotalHours;
        public static string Clock => DateTime.Now.ToString("HH:mm");

        // the sun's direction (towards it) for a moment in local time
        public static Vector3 SunDir(DateTime now, out float elevation)
        {
            float season = Mathf.Cos(2 * Mathf.PI * (now.DayOfYear - 172) / 365.25f);   // 1 at midsummer, -1 at midwinter
            float dayLen = 12 + 2.4f * season, noon = 12.5f;
            float rise = noon - dayLen / 2, set = noon + dayLen / 2;
            float maxElev = 55 + 18 * season;
            float h = (float)now.TimeOfDay.TotalHours;
            Vector3 flat;
            if (h >= rise && h <= set)
            {
                float a = (h - rise) / dayLen * Mathf.PI;                        // 0 at sunrise, pi at sunset
                elevation = Mathf.Sin(a) * maxElev;
                flat = new Vector3(Mathf.Cos(a), 0, -Mathf.Sin(a) * 0.6f);      // east, through the south, to west
            }
            else
            {
                float night = 24 - dayLen, since = h > set ? h - set : h + 24 - set;
                float a = since / night * Mathf.PI;                              // 0 at sunset, pi at sunrise
                elevation = -Mathf.Sin(a) * (90 - maxElev + 10);
                flat = new Vector3(-Mathf.Cos(a), 0, Mathf.Sin(a) * 0.6f);       // west, under the north, to east
            }
            flat.Normalize();
            float er = elevation * Mathf.Deg2Rad;
            return (flat * Mathf.Cos(er) + Vector3.up * Mathf.Sin(er)).normalized;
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
            var sun = SunDir(DateTime.Now, out float e);
            Apply(sun, e);
        }

        // the title screen's fixed sunset (the sun low behind the Governor and to his right)
        public void ApplyTitle(Vector3 sunDir)
        {
            paused = true;
            Apply(sunDir, 20, false);
        }

        public void Resume() { paused = false; Update(true); }

        void Apply(Vector3 sun, float e, bool exposure = true)
        {
            SunElevation = e;
            var m = Blend(e);
            float night = 1 - Mathf.SmoothStep(-12, -3, e);         // stars, and the moon taking over the light
            // the light: the sun by day; at night the moon, high in the sky opposite it; a dim handover at dusk
            Vector3 moon = new Vector3(-sun.x, 0, -sun.z).normalized * 0.75f + Vector3.up * 0.66f;
            bool moonlit = e < -4;
            Vector3 lightDir = moonlit ? moon.normalized : sun;
            float fade = moonlit ? Mathf.SmoothStep(-4, -10, e) : Mathf.SmoothStep(-4, 3, e);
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
                // after dark the sky's sun disc is the moon
                sky.SetVector("_SunDir", moonlit ? (Vector4)moon.normalized : (Vector4)sun);
                sky.SetColor("_SunColor", moonlit ? m.sun * 0.55f : m.sun);
                sky.SetFloat("_Night", night);
            }
            RenderSettings.fogColor = m.fog;
            RenderSettings.ambientSkyColor = m.ambSky; RenderSettings.ambientEquatorColor = m.ambEq; RenderSettings.ambientGroundColor = m.ambGround;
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
