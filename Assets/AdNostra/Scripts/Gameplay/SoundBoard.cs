using System.Collections.Generic;
using UnityEngine;

namespace AdNostra
{
    // The music: the main menu theme (Resources/AdNostra/Audio/main_menu_theme.mp3), which fades out as you enter the
    // world; the ambient bells over the savannah, made in code as src/audio.js does; The Salt Lantern's own tune in
    // the cantina (the_salt_lantern.mp3); and in a fight, one of six combat tracks (combat_1..6.mp3), chosen at random
    // (never the same one twice running), which carries on to another while the fight lasts and fades out a few
    // seconds after it ends. The tracks stream from disk. (Sound effects are switched off in the browser version too.)
    public class SoundBoard : MonoBehaviour
    {
        public float volume = 0.6f;
        public bool musicOn = true;
        AudioSource theme, bells, cantina, combat;
        AudioClip[] combatClips; int lastCombat = -1;
        float combatHold;          // seconds of fight music left after the last blow
        const float COMBAT_LINGER = 5;
        bool inCantina;
        float themeTarget, bellT = 2;
        bool inWorld, boss;
        readonly Dictionary<float, AudioClip> bellClips = new Dictionary<float, AudioClip>();
        static readonly float[] SAVANNAH = { 293.66f, 329.63f, 369.99f, 440f, 493.88f, 587.33f };
        static readonly float[] BOSS = { 261.63f, 311.13f, 392f, 466.16f, 523.25f };
        const int RATE = 44100;

        void Awake()
        {
            theme = gameObject.AddComponent<AudioSource>();
            theme.clip = Resources.Load<AudioClip>("AdNostra/Audio/main_menu_theme");
            theme.loop = true; theme.volume = 0; theme.playOnAwake = false; theme.spatialBlend = 0;
            var go = new GameObject("Bells");
            go.transform.SetParent(transform, false);
            bells = go.AddComponent<AudioSource>();
            bells.playOnAwake = false; bells.spatialBlend = 0;
            var rv = go.AddComponent<AudioReverbFilter>();
            rv.reverbPreset = AudioReverbPreset.Hallway;
            var cg = new GameObject("Cantina");
            cg.transform.SetParent(transform, false);
            cantina = cg.AddComponent<AudioSource>();
            cantina.loop = true; cantina.playOnAwake = false; cantina.spatialBlend = 0; cantina.volume = 0;
            cg.AddComponent<AudioReverbFilter>().reverbPreset = AudioReverbPreset.Room;
            var song = Resources.Load<AudioClip>("AdNostra/Audio/the_salt_lantern");
            if (song) cantina.clip = song;   // otherwise the tune made in code (CantinaLoop) as before
            var fg = new GameObject("Combat music");
            fg.transform.SetParent(transform, false);
            combat = fg.AddComponent<AudioSource>();
            combat.loop = false; combat.playOnAwake = false; combat.spatialBlend = 0; combat.volume = 0;
            var list = new List<AudioClip>();
            for (int i = 1; i <= 6; i++) { var c = Resources.Load<AudioClip>("AdNostra/Audio/combat_" + i); if (c) list.Add(c); }
            combatClips = list.ToArray();
        }

        // a fight is on: the player has struck or been struck lately, or a boss is up
        bool Fighting()
        {
            var G = Game.I;
            if (!inWorld || G == null || G.mode != Game.Mode.World) return false;
            return boss || G.bossActive || (G.player != null && G.player.combatT > 0);
        }

        AudioClip NextCombat()
        {
            if (combatClips.Length == 0) return null;
            int i = Random.Range(0, combatClips.Length);
            if (combatClips.Length > 1 && i == lastCombat) i = (i + 1 + Random.Range(0, combatClips.Length - 1)) % combatClips.Length;
            lastCombat = i;
            return combatClips[i];
        }

        public void Cantina(bool on) { inCantina = on && inWorld; }

        // The Salt Lantern's tune (audio.js 'cantina' mode): a plucked bass and melody at 108 bpm, a shaker on the
        // off-beats and a soft snare, rendered once into a four-bar loop.
        AudioClip CantinaLoop()
        {
            float step = 60f / 108 / 2; int steps = 64, n = (int)(RATE * step * steps);
            var d = new float[n];
            float[] bass = { 87.31f, 0, 0, 87.31f, 0, 0, 130.81f, 0, 98, 0, 0, 98, 0, 0, 116.54f, 0 };
            float[] mel = { 349.23f, 0, 440, 523.25f, 0, 440, 0, 392, 349.23f, 0, 293.66f, 0, 349.23f, 392, 0, 0 };
            var rnd = new System.Random(108);
            for (int s = 0; s < steps; s++)
            {
                int at = (int)(s * step * RATE), k = s % 16;
                if (bass[k] > 0) Tone(d, at, bass[k], 0.35f, 0.09f, true);
                if (mel[k] > 0 && rnd.NextDouble() < 0.85) { Tone(d, at, mel[k], 0.28f, 0.045f, true); Tone(d, at, mel[k] * 2, 0.12f, 0.012f, false); }
                if (s % 2 == 1) Noise(d, at, 0.05f, 0.03f, 0.75f, rnd);
                if (s % 8 == 4) Noise(d, at, 0.12f, 0.06f, 0.25f, rnd);
            }
            var c = AudioClip.Create("cantina", n, 1, RATE, false);
            c.SetData(d, 0);
            return c;
        }

        static void Tone(float[] d, int at, float f, float dur, float vol, bool triangle)
        {
            int len = (int)(dur * RATE);
            for (int i = 0; i < len && at + i < d.Length; i++)
            {
                float t = i / (float)RATE, ph = f * t % 1;
                float w = triangle ? 4 * Mathf.Abs(ph - 0.5f) - 1 : Mathf.Sin(2 * Mathf.PI * ph);
                d[at + i] += w * Env(t, dur) * vol * 3;
            }
        }

        // white noise through a simple high-pass (bright = 0..1)
        static void Noise(float[] d, int at, float dur, float vol, float bright, System.Random rnd)
        {
            int len = (int)(dur * RATE); float prev = 0, lp = 0;
            for (int i = 0; i < len && at + i < d.Length; i++)
            {
                float x = (float)(rnd.NextDouble() * 2 - 1);
                lp += (x - lp) * (1 - bright);
                float hp = x - lp; prev = hp;
                d[at + i] += prev * vol * 3 * Mathf.Pow(0.0001f, i / (float)len);
            }
        }

        public void PlayTheme()
        {
            inWorld = false;
            if (theme.clip && !theme.isPlaying) theme.Play();
            themeTarget = 0.8f;
        }

        public void EnterWorld() { inWorld = true; themeTarget = 0; }
        public void LeaveWorld() { inWorld = false; inCantina = false; combatHold = 0; }
        public void Boss(bool on) { boss = on; }

        void Update()
        {
            if (theme == null || bells == null || cantina == null || combat == null || combatClips == null) return;   // lost on a recompile during Play
            float dt = Time.unscaledDeltaTime;
            float want = musicOn ? themeTarget * volume : 0;
            theme.volume = Mathf.MoveTowards(theme.volume, want, dt * (want > theme.volume ? 0.4f : 0.6f));
            if (theme.volume <= 0.001f && themeTarget == 0 && theme.isPlaying) theme.Stop();
            float cw = inCantina && musicOn ? volume * 0.8f : 0;
            if (cw > 0 && !cantina.isPlaying) { if (!cantina.clip) cantina.clip = CantinaLoop(); cantina.Play(); }
            cantina.volume = Mathf.MoveTowards(cantina.volume, cw, dt * 0.8f);
            if (cantina.isPlaying && cantina.volume <= 0.001f && cw == 0) cantina.Stop();
            // fight music: fades in fast, plays track after track while the fight lasts, then fades out slowly
            bool fighting = Fighting();
            if (fighting) combatHold = COMBAT_LINGER; else combatHold = Mathf.Max(0, combatHold - dt);
            bool fight = combatHold > 0 && musicOn && combatClips.Length > 0;
            float fw = fight ? volume * 0.75f * (inCantina ? 0.5f : 1) : 0;
            if (fight && fighting && !combat.isPlaying) { combat.clip = NextCombat(); combat.Play(); }
            combat.volume = Mathf.MoveTowards(combat.volume, fw, dt * (fw > combat.volume ? 1.2f : 0.25f));
            if (combat.isPlaying && combat.volume <= 0.001f && fw == 0) combat.Stop();
            if (!inWorld || !musicOn || inCantina || combat.volume > 0.05f) return;   // no bells over the fight music
            bellT -= dt;
            if (bellT <= 0)
            {
                bellT = 2.5f + Random.value * 4;
                var scale = boss ? BOSS : SAVANNAH;
                bells.PlayOneShot(Bell(scale[Random.Range(0, scale.Length)]), volume * 0.9f);
            }
        }

        // a soft bell: a sine at f and a fainter one an octave up, both dying away
        AudioClip Bell(float f)
        {
            if (bellClips.TryGetValue(f, out var c)) return c;
            int n = (int)(RATE * 3.6f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)RATE;
                float a1 = Env(t, 3.5f) * 0.05f, a2 = Env(t, 2.5f) * 0.015f;
                d[i] = (Mathf.Sin(2 * Mathf.PI * f * t) * a1 + Mathf.Sin(2 * Mathf.PI * f * 2.01f * t) * a2) * 4;
            }
            c = AudioClip.Create("bell" + f, n, 1, RATE, false);
            c.SetData(d, 0);
            bellClips[f] = c;
            return c;
        }

        // exponential attack (10 ms) and decay to silence over dur, like WebAudio's exponentialRampToValueAtTime
        static float Env(float t, float dur)
        {
            if (t > dur) return 0;
            if (t < 0.01f) return Mathf.Pow(10000, t / 0.01f) / 10000;
            return Mathf.Pow(0.0001f, (t - 0.01f) / (dur - 0.01f));
        }
    }
}
