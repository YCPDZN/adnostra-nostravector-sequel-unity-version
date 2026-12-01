using UnityEngine;
using UnityEngine.Rendering;

namespace AdNostra
{
    // The title screen, as in the browser version: Croxian Mascar, Governor of Ad-Nostra, with his scythe, on a dark
    // pedestal with a glowing cyan rim, out on the savannah at sunset. A wide cyan ring on the ground around him and a
    // holographic sigil (a circle and two crossed triangles) turning slowly behind. The camera looks west into the low
    // sun, with acacias, baobabs and grazing giraffes beyond, and the frame is graded darker than the game.
    //
    // The stage is only switched on while the title screen is up. Its lights touch only the stage (layer 31).
    public class TitleStage
    {
        public const int LAYER = 31;
        public static readonly Vector3 AT = new Vector3(-105, 0, 118);   // a clearing in the western savannah (World.Clear keeps it free)
        static readonly Color CYAN = new Color(0.3f, 0.88f, 1f);
        const float PED_H = 0.55f, PED_R = 1.3f;

        readonly Transform root, governor, sigil;
        readonly Material sigilMat, groundRingMat, rimMat, topRingMat;
        readonly Vector3 govScale;
        Post post; float postExposure = -1, postVignette;

        // the title follows the real time of day (DayCycle.ApplyTitle), with the sun or the moon kept in the shot,
        // low behind the Governor and to his right, as in the browser version; re-lit every half minute
        static readonly Vector3 TITLE_SUN = new Vector3(-0.945f, 0.113f, 0.307f).normalized;
        readonly World world;
        bool sunSet; float sunT;
        Light keyL, rimL, edgeL; float titleExposure = 0.68f;

        // the Ascendant maker's preview: your draft Ascendant on the pedestal in the Governor's place, turned by dragging
        SoldierRig preview; string previewKey; readonly RigInput prevIn = new RigInput();
        public float previewYaw = 100;
        public bool Previewing => preview != null;

        // shows (or rebuilds, when the body, face, cape or class changed) the draft; colours apply every call
        public void Preview(SaveData d)
        {
            if (d == null) { EndPreview(); return; }
            var cls = Data.Class(d.cls);
            string key = d.race + "|" + d.gender + "|" + d.face + "|" + d.cape + "|" + cls.id;
            if (key != previewKey || preview == null)
            {
                EndPreview();
                previewKey = key;
                var energy = Mats.Hex(string.IsNullOrEmpty(d.visor) ? "#3ee6ff" : d.visor);
                preview = Models.Rig(Appearance.ModelFor(Races.Get(d.race), d.gender), cls.weapon, Mats.Hex(cls.color), energy);
                Appearance.Apply(preview, d);
                preview.group.name = "Ascendant maker preview";
                preview.group.transform.SetParent(root, false);
                preview.group.transform.localPosition = new Vector3(0, PED_H + 0.02f, 0);
                SetLayer(preview.group.transform, LAYER);
            }
            preview.SetEnergy(Mats.Hex(string.IsNullOrEmpty(d.visor) ? "#3ee6ff" : d.visor));
            Appearance.Colours(preview, d);
        }

        public void EndPreview()
        {
            if (preview != null) Object.Destroy(preview.group);
            preview = null; previewKey = null;
        }

        // on a deputy's day the deputy stands on the pedestal instead (Deputy.cs), idling with their own weapon
        SoldierRig depRig; string depId; readonly RigInput depIn = new RigInput();

        void SetOccupant(Deputy.Info d)
        {
            string want = d != null ? d.id : null;
            if (want == depId) return;
            depId = want;
            if (depRig != null) { Object.Destroy(depRig.group); depRig = null; }
            if (d != null)
            {
                var c = Lines.Characters().Find(x => x.S("id") == d.id);
                string model = c != null ? c.S("model") : null;
                if (model != null && Models.Has(model))
                {
                    string[] hold = null; var hl = c.A("hold");
                    if (hl != null) { hold = new string[hl.Count]; for (int i = 0; i < hold.Length; i++) hold[i] = (string)hl[i]; }
                    depRig = Models.Rig(model, c.S("weapon"), Mats.Hex(c.S("accent", "#8fe6ff")), null, null, hold);
                    if (c.B("ownWeapon") && depRig.weaponR) Object.Destroy(depRig.weaponR.gameObject);
                    depRig.group.name = d.name + " (title)";
                    depRig.group.transform.SetParent(root, false);
                    depRig.group.transform.localPosition = new Vector3(0, PED_H + 0.02f, 0);
                    depRig.group.transform.localRotation = Quaternion.Euler(0, 100, 0);
                    SetLayer(depRig.group.transform, LAYER);
                }
            }
            governor.gameObject.SetActive(depRig == null && preview == null);   // Croxian, unless a deputy (with a model) holds the day
        }

        public TitleStage(World world)
        {
            this.world = world;
            root = new GameObject("Title stage").transform;
            root.position = AT;

            // the pedestal: a dark, slightly tapered drum, a worn bronze top, and a glowing cyan rim
            var dark = Mats.Solid(new Color(0.06f, 0.065f, 0.075f), 0.6f, 0.62f);
            Part(MeshKit.Cylinder(PED_R, PED_R * 1.22f, PED_H, 48), dark, new Vector3(0, PED_H / 2, 0), Vector3.one);
            Part(MeshKit.Cylinder(PED_R - 0.05f, PED_R - 0.05f, 0.02f, 48), Mats.Solid(new Color(0.24f, 0.15f, 0.11f), 0.3f, 0.35f), new Vector3(0, PED_H + 0.01f, 0), Vector3.one);
            rimMat = new Material(Mats.Glow(CYAN, 2.6f)) { name = "title rim" };
            Part(MeshKit.Cylinder(PED_R + 0.02f, PED_R + 0.02f, 0.045f, 64, false), rimMat, new Vector3(0, PED_H - 0.005f, 0), Vector3.one);
            // the rim seen from above (the band alone would only show its front half)
            topRingMat = Mats.AddNew(CYAN * 1.3f, RingTex);
            Quad("top ring", topRingMat, new Vector3(0, PED_H + 0.025f, 0), Quaternion.identity, Vector3.one * ((PED_R + 0.01f) / 0.47f));

            // the Governor, on the pedestal, facing the camera (the camera looks west, so he faces east), scythe in hand
            var g = Models.Mascar(2.25f);
            g.name = "Croxian Mascar (title)";
            governor = g.transform;
            governor.SetParent(root, false);
            governor.localPosition = new Vector3(0, PED_H + 0.02f, 0);
            governor.localRotation = Quaternion.Euler(0, 100, 0);
            govScale = governor.localScale;

            // the wide ring on the ground, and the sigil behind him
            groundRingMat = Mats.AddNew(CYAN * 0.55f, RingTex);
            Quad("ground ring", groundRingMat, new Vector3(0, 0.04f, 0), Quaternion.identity, new Vector3(7.6f, 1, 7.6f));
            sigilMat = Mats.AddNew(new Color(CYAN.r, CYAN.g, CYAN.b, 0.5f), SigilTex);
            var sg = new GameObject("sigil").transform;
            sg.SetParent(root, false);
            sg.localPosition = new Vector3(-1.0f, 2.5f, 0.7f);   // up and to his right, as in the browser version
            sg.localRotation = Quaternion.Euler(0, 90 - 12, 0);   // facing the camera, turned a little
            sigil = Quad("sigil quad", sigilMat, Vector3.zero, Quaternion.Euler(90, 0, 0), new Vector3(3.8f, 1, 3.8f));
            sigil.SetParent(sg, false);
            sigil.localPosition = Vector3.zero;

            // light for the stage alone: a warm key on his face from the camera side, a cyan glow up from the rim, and a
            // cold edge light from behind against the sunset
            keyL = Lamp("key", new Vector3(4.2f, 3.4f, -1.8f), new Color(1f, 0.86f, 0.7f), 2.2f, 12);
            rimL = Lamp("rim glow", new Vector3(1.1f, PED_H + 0.15f, 0), CYAN, 0.5f, 1.6f);
            edgeL = Lamp("edge", new Vector3(-2.2f, 2.8f, 1.4f), new Color(0.55f, 0.8f, 1f), 2.2f, 6);

            SetLayer(root, LAYER);
            root.gameObject.SetActive(false);
        }

        void Part(Mesh mesh, Material m, Vector3 p, Vector3 s)
        {
            var go = new GameObject(mesh.name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            go.transform.localPosition = p; go.transform.localScale = s;
        }

        Transform Quad(string name, Material m, Vector3 p, Quaternion r, Vector3 s)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = MeshKit.Quad();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
            go.transform.localPosition = p; go.transform.localRotation = r; go.transform.localScale = s;
            return go.transform;
        }

        Light Lamp(string name, Vector3 p, Color c, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = p;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;   // per-pixel even though the quality tiers allow no extra pixel lights
            l.cullingMask = 1 << LAYER;   // light the title stage only
            return l;
        }

        static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i), layer);
        }

        // ---------------------------------------------------------------- line art, drawn once
        // anti-aliased lines into an alpha texture (white; the material colours them)
        static void Line(float[] a, int n, Vector2 p, Vector2 q, float w)
        {
            int x0 = Mathf.Max(0, (int)(Mathf.Min(p.x, q.x) - w - 2)), x1 = Mathf.Min(n - 1, (int)(Mathf.Max(p.x, q.x) + w + 2));
            int y0 = Mathf.Max(0, (int)(Mathf.Min(p.y, q.y) - w - 2)), y1 = Mathf.Min(n - 1, (int)(Mathf.Max(p.y, q.y) + w + 2));
            var d = q - p; float len2 = Mathf.Max(1e-4f, d.sqrMagnitude);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var c = new Vector2(x + 0.5f, y + 0.5f);
                    float t = Mathf.Clamp01(Vector2.Dot(c - p, d) / len2);
                    float dist = (c - (p + d * t)).magnitude;
                    float v = Mathf.Clamp01(w * 0.5f + 0.5f - dist);
                    if (v > a[y * n + x]) a[y * n + x] = v;
                }
        }

        static void Circle(float[] a, int n, Vector2 c, float r, float w)
        {
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dist = Mathf.Abs((new Vector2(x + 0.5f, y + 0.5f) - c).magnitude - r);
                    float v = Mathf.Clamp01(w * 0.5f + 0.5f - dist);
                    if (v > a[y * n + x]) a[y * n + x] = v;
                }
        }

        static Texture2D ToTex(float[] a, int n, string name)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = name, anisoLevel = 4 };
            var px = new Color32[n * n];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, (byte)(a[i] * 255));
            t.SetPixels32(px); t.Apply(true, true);
            return t;
        }

        // a circle with two crossed triangles inside it, and a fainter inner circle
        static Texture2D SigilTex
        {
            get
            {
                const int N = 512; var a = new float[N * N]; var c = new Vector2(N / 2f, N / 2f);
                float R = N * 0.47f;
                Circle(a, N, c, R, 2.2f);
                Circle(a, N, c, R * 0.93f, 1.2f);
                for (int t = 0; t < 2; t++)
                {
                    float rot = t == 0 ? 90 : -90 + 18;   // one triangle pointing up, the other down and twisted
                    var v = new Vector2[3];
                    for (int k = 0; k < 3; k++) { float ang = (rot + k * 120) * Mathf.Deg2Rad; v[k] = c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * R * 0.93f; }
                    for (int k = 0; k < 3; k++) Line(a, N, v[k], v[(k + 1) % 3], 1.8f);
                }
                return ToTex(a, N, "title sigil");
            }
        }

        // a thin ring for the ground
        static Texture2D _ring;
        static Texture2D RingTex
        {
            get
            {
                if (_ring) return _ring;
                const int N = 512; var a = new float[N * N];
                Circle(a, N, new Vector2(N / 2f, N / 2f), N * 0.47f, 2.6f);
                return _ring = ToTex(a, N, "title ring");
            }
        }

        // ---------------------------------------------------------------- each frame on the title screen
        public void Frame(Camera cam, float t)
        {
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            if (world != null && world.day != null && (!sunSet || Time.unscaledTime > sunT))
            {
                sunSet = true; sunT = Time.unscaledTime + 30; world.day.ApplyTitle(TITLE_SUN);
                // the stage lights follow the hour: a warm key by day and at sunset, cool moonlight at night, and the
                // cyan rim glowing brighter in the dark
                float e = world.day.SunElevation, day = Mathf.SmoothStep(0, 1, Mathf.Clamp01((e + 10) / 14f)), noon = Mathf.SmoothStep(0, 1, Mathf.Clamp01((e - 20) / 20f));
                keyL.color = Color.Lerp(new Color(0.55f, 0.65f, 0.95f), Color.Lerp(new Color(1f, 0.86f, 0.7f), new Color(1f, 0.97f, 0.92f), noon), day);
                keyL.intensity = Mathf.Lerp(1.3f, 2.2f, day);
                rimL.intensity = Mathf.Lerp(0.9f, 0.5f, day);
                edgeL.color = Color.Lerp(new Color(0.45f, 0.6f, 1f), new Color(0.55f, 0.8f, 1f), day);
                edgeL.intensity = Mathf.Lerp(2.6f, 2.2f, day) * (1 - 0.4f * noon);
                titleExposure = Mathf.Lerp(0.95f, 0.68f, day) * (1 + 0.08f * noon);
            }
            SetOccupant(Game.I != null ? Game.I.GovernorToday() : null);
            if (depRig != null) depRig.group.SetActive(preview == null);
            governor.gameObject.SetActive(depRig == null && preview == null);
            if (preview != null)
            {
                prevIn.pos = preview.group.transform.position; prevIn.yaw = previewYaw * Mathf.Deg2Rad;
                preview.Animate(prevIn, Time.deltaTime, t);
            }
            else if (depRig != null)
            {
                depIn.pos = depRig.group.transform.position; depIn.yaw = 100 * Mathf.Deg2Rad; depIn.crossArms = true;
                depRig.Animate(depIn, Time.deltaTime, t);
            }
            cam.cullingMask = ~0;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 40;
            // looking west into the sun; the Governor sits right of centre, the menu has the left
            float sway = Mathf.Sin(t * 0.11f) * 0.25f, bob = Mathf.Sin(t * 0.19f) * 0.05f;
            var pos = AT + new Vector3(7.2f, 1.85f + bob, -1.3f + sway);
            var look = AT + new Vector3(0, 1.6f, -0.8f + sway * 0.3f);
            if (preview != null)
            {   // the maker: in close, your Ascendant right of centre, the maker's panel on the left
                pos = AT + new Vector3(4.4f, 1.55f + bob * 0.4f, -1.15f + sway * 0.2f);
                look = AT + new Vector3(0, 1.42f, -1.15f + sway * 0.2f);
            }
            cam.transform.position = pos;
            cam.transform.rotation = Quaternion.LookRotation(look - pos);
            // the title is graded darker than the game, with a heavier vignette
            if (!post) post = cam.GetComponent<Post>();
            if (post && postExposure < 0) { postExposure = post.exposure; postVignette = post.vignette; post.vignette = 0.85f; }
            if (post) post.exposure = Mathf.MoveTowards(post.exposure, titleExposure, Time.unscaledDeltaTime * 0.5f);   // brighter at night, so it reads
            // he breathes; the sigil turns; the rim and the rings pulse
            governor.localScale = new Vector3(govScale.x, govScale.y * (1 + Mathf.Sin(t * 1.1f) * 0.004f), govScale.z);
            sigil.localRotation = Quaternion.Euler(90, 0, 0) * Quaternion.Euler(0, t * 4, 0);
            float pulse = 0.8f + 0.2f * Mathf.Sin(t * 1.3f);
            sigilMat.SetColor("_Color", new Color(CYAN.r, CYAN.g, CYAN.b, 0.42f + 0.08f * Mathf.Sin(t * 0.7f)));
            groundRingMat.SetColor("_Color", CYAN * 0.55f * pulse);
            topRingMat.SetColor("_Color", CYAN * 1.3f * pulse);
            rimMat.SetColor("_EmissionColor", CYAN * 2.6f * 0.9f * pulse);
        }

        // back to the world
        public void Leave(Camera cam)
        {
            EndPreview();
            root.gameObject.SetActive(false);
            cam.cullingMask = ~(1 << LAYER);
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = Quality.fov;
            if (post && postExposure >= 0) { post.exposure = postExposure; post.vignette = postVignette; postExposure = -1; }
            if (sunSet) { sunSet = false; world.day?.Resume(); }   // the real time of day again
        }
    }
}
