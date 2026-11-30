using UnityEngine;
using UnityEngine.Rendering;

namespace AdNostra
{
    // The title screen's backdrop: Croxian Mascar, Governor of Ad-Nostra, with his scythe, alone on a dark stage. A warm
    // key light from the front, cold Concord-cyan light raking his edges from behind, a faint halo, a slowly turning
    // ring of light at his feet and motes drifting up. The stage lives on its own layer far below the city, and while
    // the title screen is up the camera sees nothing else, so it costs a handful of draw calls.
    public class TitleStage
    {
        public const int LAYER = 31;
        static readonly Vector3 AT = new Vector3(0, -400, 0);
        static readonly Color BACK = new Color(0.012f, 0.018f, 0.026f);
        static readonly Color CYAN = new Color(0.24f, 0.86f, 1f);

        readonly Transform root, governor, ring, halo;
        readonly Material ringMat, haloMat;
        readonly Vector3 govScale;

        public TitleStage()
        {
            root = new GameObject("Title stage").transform;
            root.position = AT;

            // the Governor, facing the camera, scythe in hand (the model prototype carries it)
            var g = Models.Mascar(2.25f);
            g.name = "Croxian Mascar (title)";
            governor = g.transform;
            governor.SetParent(root, false);
            governor.localRotation = Quaternion.Euler(0, 200, 0);
            govScale = governor.localScale;

            // a dark, faintly glossy floor that fades into the background
            var floor = new GameObject("floor");
            floor.transform.SetParent(root, false);
            floor.AddComponent<MeshFilter>().sharedMesh = MeshKit.Cylinder(9, 9, 0.1f, 48);
            var fr = floor.AddComponent<MeshRenderer>();
            fr.sharedMaterial = Mats.Solid(new Color(0.035f, 0.045f, 0.06f), 0.2f, 0.45f);
            fr.shadowCastingMode = ShadowCastingMode.Off;
            floor.transform.localPosition = new Vector3(0, -0.05f, 0);

            // the ring of light at his feet
            ringMat = Mats.AddNew(CYAN * 0.9f, Mats.Ring);
            ring = Glow("ring", ringMat, new Vector3(0, 0.02f, 0), Quaternion.identity, new Vector3(3.6f, 1, 3.6f));
            // the halo behind him: a soft cyan bloom that outlines his silhouette
            haloMat = Mats.AddNew(new Color(0.1f, 0.45f, 0.6f, 0.55f), Mats.Dot);
            halo = Glow("halo", haloMat, new Vector3(0.1f, 1.45f, 1.6f), Quaternion.Euler(-90, 0, 0), new Vector3(5.5f, 1, 6.5f));

            // lights: warm key from the front left, cyan rims from behind on both sides (these lights only touch the stage)
            Lamp("key", new Vector3(-2.4f, 3.2f, -3.2f), new Color(1f, 0.82f, 0.62f), 2.6f, 11);
            Lamp("rim left", new Vector3(-1.5f, 2.4f, 1.6f), CYAN, 4.5f, 5);
            Lamp("rim right", new Vector3(1.6f, 1.8f, 1.4f), CYAN, 3.5f, 5);
            Lamp("fill", new Vector3(1.8f, 0.6f, -2.5f), new Color(0.35f, 0.5f, 0.75f), 0.8f, 7);

            Motes();
            SetLayer(root, LAYER);
            root.gameObject.SetActive(false);
        }

        Transform Glow(string name, Material m, Vector3 p, Quaternion r, Vector3 s)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = MeshKit.Quad();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
            go.transform.localPosition = p; go.transform.localRotation = r; go.transform.localScale = s;
            return go.transform;
        }

        void Lamp(string name, Vector3 p, Color c, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = p;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;   // per-pixel even though the tiers allow no extra pixel lights in the world
            l.cullingMask = 1 << LAYER;
        }

        void Motes()
        {
            var go = new GameObject("motes");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0, 0.2f, 0.4f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = true; main.prewarm = true; main.duration = 8;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6, 10);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.18f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.06f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.5f, 0.9f, 1f, 0.8f), new Color(1f, 0.85f, 0.6f, 0.6f));
            main.gravityModifier = -0.012f;
            main.maxParticles = 90;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 10;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(5, 0.4f, 3);
            var col = ps.colorOverLifetime; col.enabled = true;
            var gr = new Gradient();
            gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                       new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.25f), new GradientAlphaKey(1, 0.7f), new GradientAlphaKey(0, 1) });
            col.color = gr;
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.08f; noise.frequency = 0.4f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.material = new Material(Shader.Find("AdNostra/Particle")) { mainTexture = Mats.Dot };
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            ps.Play();
        }

        static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i), layer);
        }

        // each frame on the title screen: show the stage, frame the Governor on the right of the screen, slow drift
        public void Frame(Camera cam, float t)
        {
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            cam.cullingMask = 1 << LAYER;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = BACK;
            cam.fieldOfView = 38;
            float sway = Mathf.Sin(t * 0.13f) * 0.35f, bob = Mathf.Sin(t * 0.21f) * 0.06f;
            var pos = AT + new Vector3(-0.9f + sway, 1.45f + bob, -5.6f);
            var look = AT + new Vector3(-1.6f + sway * 0.4f, 1.28f, 0);
            cam.transform.position = pos;
            cam.transform.rotation = Quaternion.LookRotation(look - pos);
            // he breathes; the ring turns and pulses; the halo flickers faintly
            governor.localScale = new Vector3(govScale.x, govScale.y * (1 + Mathf.Sin(t * 1.1f) * 0.004f), govScale.z);
            ring.localRotation = Quaternion.Euler(0, t * 6, 0);
            float pulse = 0.75f + 0.25f * Mathf.Sin(t * 0.9f);
            ringMat.SetColor("_Color", CYAN * 0.9f * pulse);
            haloMat.SetColor("_Color", new Color(0.1f, 0.45f, 0.6f, 0.5f + 0.06f * Mathf.Sin(t * 2.3f)));
        }

        // back to the world: the camera sees everything but the stage again
        public void Leave(Camera cam)
        {
            root.gameObject.SetActive(false);
            cam.cullingMask = ~(1 << LAYER);
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = Quality.fov;
        }
    }
}
