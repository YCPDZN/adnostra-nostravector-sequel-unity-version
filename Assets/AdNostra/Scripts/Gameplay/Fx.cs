using System;
using System.Collections.Generic;
using UnityEngine;

namespace AdNostra
{
    // Bursts, rings, slashes, bolts, the boss's red telegraphs and the floating combat numbers.
    public class Fx : MonoBehaviour
    {
        public static Fx I;

        public class Floater { public Vector3 p; public string text; public Color col; public float t, life; public bool big; }
        public readonly List<Floater> floaters = new List<Floater>();

        class Anim { public float t, life; public Action<float> step; public Action end; public GameObject go; }
        readonly List<Anim> anims = new List<Anim>();
        ParticleSystem ps, air;
        float airT;
        readonly List<Renderer> rends = new List<Renderer>();

        void Awake()
        {
            I = this;
            var go = new GameObject("Particles");
            go.transform.SetParent(transform, false);
            ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Quality.particles;
            main.loop = true;
            main.playOnAwake = false;
            main.gravityModifier = 0.55f;
            main.startLifetime = 0.8f;
            main.startSpeed = 0;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
            col.color = g;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0.25f));
            var limit = ps.limitVelocityOverLifetime; limit.enabled = true; limit.drag = 2.2f; limit.multiplyDragByParticleSize = false; limit.limit = 100;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.material = new Material(Shader.Find("AdNostra/Particle")) { mainTexture = Mats.Dot };
            r.renderMode = ParticleSystemRenderMode.Billboard;
            ps.Play();
            MakeAir();
        }

        // Dust drifting in the air around the camera, catching the light: lit by the sun of the hour (warm at the golden
        // hour, faint at night). How many depends on the tier (a few dozen on Low).
        void MakeAir()
        {
            var go = new GameObject("Air");
            go.transform.SetParent(transform, false);
            air = go.AddComponent<ParticleSystem>();
            air.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = air.main;
            int n = Quality.tier == Quality.Tier.Low ? 40 : Quality.tier == Quality.Tier.Medium ? 90 : Quality.tier == Quality.Tier.High ? 150 : 220;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = n; main.loop = true; main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(7, 13);
            main.startSpeed = 0; main.gravityModifier = -0.004f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.07f);
            main.startColor = new Color(1, 0.92f, 0.78f, 0.5f);
            var em = air.emission; em.rateOverTime = n / 10f;
            var shp = air.shape; shp.enabled = true; shp.shapeType = ParticleSystemShapeType.Box; shp.scale = new Vector3(26, 9, 26);
            var vel = air.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.25f); vel.y = new ParticleSystem.MinMaxCurve(-0.05f, 0.08f); vel.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.2f);
            var col = air.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.25f), new GradientAlphaKey(1, 0.75f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.material = new Material(Shader.Find("AdNostra/Particle")) { mainTexture = Mats.Dot, name = "Air" };
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            air.Play();
        }

        void LateUpdate()
        {
            if (!air) return;
            var G = Game.I;
            bool on = G != null && G.mode == Game.Mode.World && G.cam;
            if (air.gameObject.activeSelf != on) air.gameObject.SetActive(on);
            if (!on) return;
            air.transform.position = G.cam.transform.position + G.cam.transform.forward * 6;
            if ((airT -= Time.deltaTime) > 0) return;
            airT = 2;
            // tint and strength from the light of the hour
            Color sc = Shader.GetGlobalColor("_AdSunColor");
            float k = Mathf.Clamp01(sc.maxColorComponent / 1.3f);
            var tint = sc.maxColorComponent > 0.001f ? sc / sc.maxColorComponent : Color.white;
            var main = air.main;
            main.startColor = new Color(Mathf.Lerp(1, tint.r, 0.5f), Mathf.Lerp(0.95f, tint.g, 0.5f), Mathf.Lerp(0.85f, tint.b, 0.5f), 0.12f + 0.38f * k);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = anims.Count - 1; i >= 0; i--)
            {
                var a = anims[i];
                a.t += dt;
                float u = Mathf.Clamp01(a.t / a.life);
                try { a.step?.Invoke(u); } catch (Exception e) { Debug.LogException(e); }
                if (a.t >= a.life)
                {
                    anims.RemoveAt(i);
                    try { a.end?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
                    if (a.go)
                    {   // each effect made its own material instances (named "Fx"): free them with it
                        a.go.GetComponentsInChildren(true, rends);
                        foreach (var r in rends) if (r.sharedMaterial && r.sharedMaterial.name == "Fx") Destroy(r.sharedMaterial);
                        Destroy(a.go);
                    }
                }
            }
            for (int i = floaters.Count - 1; i >= 0; i--) { floaters[i].t += dt; floaters[i].p.y += dt * 0.9f; if (floaters[i].t > floaters[i].life) floaters.RemoveAt(i); }
        }

        Anim Run(float life, Action<float> step, Action end = null, GameObject go = null)
        {
            var a = new Anim { life = life, step = step, end = end, go = go };
            anims.Add(a);
            return a;
        }

        public void After(float sec, Action fn) { Run(sec, null, fn); }

        // n sparks flying out from pos
        public void Burst(Vector3 pos, Color c, int n, float speed)
        {
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < n; i++)
            {
                ep.position = pos;
                ep.velocity = UnityEngine.Random.insideUnitSphere * speed + Vector3.up * speed * 0.4f;
                ep.startColor = c;
                ep.startSize = UnityEngine.Random.Range(0.12f, 0.3f);
                ep.startLifetime = UnityEngine.Random.Range(0.45f, 0.9f);
                ps.Emit(ep, 1);
            }
        }

        // an expanding ring on the ground
        public void Ring(Vector3 pos, Color c, float radius, float life)
        {
            var mat = Mats.AddNew(c, Mats.Ring);
            var go = MeshKit.Part(null, MeshKit.Quad(), mat, new Vector3(pos.x, pos.y + 0.08f, pos.z), Vector3.one * 0.5f, null, false);
            Run(life, u =>
            {
                float s = Mathf.Lerp(0.3f, radius * 2.2f, 1 - (1 - u) * (1 - u));
                go.transform.localScale = new Vector3(s, 1, s);
                mat.SetColor("_Color", c * (1 - u));
            }, null, go);
        }

        // a bright arc across the target
        public void Slash(Vector3 pos, Color c, float scale)
        {
            var mat = Mats.AddNew(c * 1.5f, Mats.Dot);
            var go = MeshKit.Part(null, MeshKit.Billboard(), mat, pos, new Vector3(1.6f, 0.18f, 1) * scale, null, false);
            float rot = UnityEngine.Random.Range(-50f, 50f);
            Run(0.22f, u =>
            {
                var cam = Camera.main;
                if (cam) go.transform.rotation = cam.transform.rotation * Quaternion.Euler(0, 0, rot);
                go.transform.localScale = new Vector3(1.6f + u * 1.2f, 0.18f * (1 - u) + 0.02f, 1) * scale;
                mat.SetColor("_Color", c * 1.5f * (1 - u));
            }, null, go);
            Burst(pos, c, 8, 3);
        }

        // a glowing bolt that flies to a moving target and calls onHit when it arrives
        public void Bolt(Vector3 from, Func<Vector3> target, Color c, float size, float speed, Action onHit)
        {
            var go = new GameObject("bolt");
            go.transform.position = from;
            MeshKit.Part(go.transform, MeshKit.Sphere(10, 6), Mats.Glow(c, 3), Vector3.zero, Vector3.one * size * 2, null, false);
            var halo = Mats.AddNew(c * 0.8f, Mats.Dot);
            var h = MeshKit.Part(go.transform, MeshKit.Billboard(), halo, Vector3.zero, Vector3.one * size * 7, null, false);
            bool done = false;
            Run(4, u =>
            {
                if (done) return;
                var cam = Camera.main;
                if (cam) h.transform.rotation = cam.transform.rotation;
                var tp = target();
                var d = tp - go.transform.position;
                float step = speed * Time.deltaTime;
                if (d.magnitude <= step + 0.3f)
                {
                    done = true;
                    go.transform.position = tp;
                    onHit?.Invoke();
                    Burst(tp, c, 10, 3);
                    go.SetActive(false);
                }
                else go.transform.position += d.normalized * step;
                if ((Time.frameCount & 1) == 0) Burst(go.transform.position, c * 0.6f, 1, 0.3f);
            }, null, go);
        }

        // a red circle that fills over delay seconds, then fires
        public void Telegraph(Vector3 at, float radius, float delay, Action then)
        {
            var c = Mats.Hex(0xff2b4a);
            var ringMat = Mats.AddNew(c, Mats.Ring);
            var fillMat = Mats.AddNew(c * 0.35f, Mats.Dot);
            var root = new GameObject("telegraph");
            root.transform.position = new Vector3(at.x, 0.06f, at.z);
            MeshKit.Part(root.transform, MeshKit.Quad(), ringMat, Vector3.zero, new Vector3(radius * 2.3f, 1, radius * 2.3f), null, false);
            var fill = MeshKit.Part(root.transform, MeshKit.Quad(), fillMat, new Vector3(0, 0.01f, 0), Vector3.one * 0.1f, null, false);
            Run(delay, u =>
            {
                float s = radius * 2.6f * u;
                fill.transform.localScale = new Vector3(s, 1, s);
                ringMat.SetColor("_Color", c * (0.6f + 0.4f * Mathf.Sin(u * 40)));
            }, then, root);
        }

        // the red glint over a Remnant winding up a blow (drawn over everything)
        public GameObject Glint()
        {
            var mat = Mats.AddNew(Mats.Hex(0xff3b2a), Mats.Dot, true);
            var go = MeshKit.Part(null, MeshKit.Billboard(), mat, Vector3.zero, Vector3.one, null, false);
            go.name = "glint";
            go.SetActive(false);
            return go;
        }

        public void Float(Vector3 pos, string text, Color c, float h = 2.2f, bool big = false)
        {
            floaters.Add(new Floater
            {
                p = new Vector3(pos.x + UnityEngine.Random.Range(-0.4f, 0.4f), pos.y + h, pos.z + UnityEngine.Random.Range(-0.4f, 0.4f)),
                text = text, col = c, life = big ? 1.4f : 1.1f, big = big,
            });
        }
    }
}
