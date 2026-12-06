using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AdNostra
{
    // The title screen, as in the browser version: Croxian Mascar, Governor of Ad-Nostra, with his scythe, on a dark
    // pedestal with a glowing cyan rim, out on the savannah at sunset. A wide cyan ring on the ground around him and a
    // holographic sigil (a circle and two crossed triangles) turning slowly behind. The camera looks west into the low
    // sun, with acacias, baobabs and grazing giraffes beyond, and the frame is graded darker than the game.
    //
    // Whoever holds the pedestal (Croxian, or the deputy of the day) stands with arms folded and every so often acts
    // (TitleGestures): Croxian takes up his scythe, Malia blows the camera a kiss and then gives it the finger, Darius
    // shoots the screen and mends it, Orion holds his sword upright before him. Each time, a new line of theirs shows
    // under their name (lines.json, TITLE_QUOTES).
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
        public float previewYaw = 100;   // where the drag has turned them (degrees; 100 faces the camera, like the Governor)
        float previewShown = 100;        // where they are drawn, easing after previewYaw
        public bool Previewing => preview != null;

        // shows (or rebuilds, when the body, face, cape or class changed) the draft; colours apply every call
        public void Preview(SaveData d)
        {
            if (d == null) { EndPreview(); return; }
            var cls = Data.Class(d.cls);
            string model = Appearance.ModelFor(Races.Get(d.race), d.gender);
            string key = d.race + "|" + d.gender + "|" + d.face + "|" + d.cape + "|" + cls.id + "|" + Models.Has(model);   // rebuilt once the body has loaded (it loads behind the title)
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
                preview.group.transform.localRotation = Quaternion.Euler(0, previewShown, 0);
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
        // Croxian, rigged (Models.CroxianRig) so he can fold his arms and take up his scythe; the static sculpt stays
        // as the fallback
        SoldierRig croxRig; readonly RigInput croxIn = new RigInput();

        // ---- the gestures: who is acting, how far in, and when the next one starts
        string actor; float gestT = -1, nextGest = 3;
        Transform finger, thumb, flash; Light flashL;
        bool shot, mended;
        float shakeT;
        public string Quote { get; private set; }
        public float QuoteAge => Time.unscaledTime - quoteAt;
        float quoteAt; readonly Dictionary<string, int> quoteNext = new Dictionary<string, int>();
        // Darius's crack in the screen (drawn by the Hud): how visible, how far mended, and where, in GUI pixels
        public float crackShow, crackHeal; public Vector2 crackAt;

        void NextQuote(string who)
        {
            var g = Lines.Group("TITLE_QUOTES");
            var l = g != null && g.TryGetValue(who, out var v) ? v as List<object> : null;
            if (l == null || l.Count == 0) { Quote = null; return; }
            if (!quoteNext.TryGetValue(who, out int i)) i = Random.Range(0, l.Count);
            Quote = l[i % l.Count] as string; quoteNext[who] = (i + 1) % l.Count;
            quoteAt = Time.unscaledTime;
        }

        // a small piece held on a bone (the finger, the thumb), in the hand's own space
        static Transform Bit(SoldierRig rig, string bone, Vector3 centre, Vector3 size, Color c)
        {
            var go = MeshKit.Part(rig.Bone(bone), MeshKit.Box(), Mats.Solid(c, 0.2f, 0.4f), new Vector3(-centre.x, centre.y, centre.z), size);
            go.layer = LAYER; go.SetActive(false);
            return go.transform;
        }

        void SetOccupant(Deputy.Info d)
        {
            string want = d != null ? d.id : null;
            if (want == depId && (d == null || depRig != null)) return;   // (their model may still be loading: try again)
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
                    // her middle finger; his thumb (the hands have no finger bones); his muzzle flash
                    finger = d.id == "malia" ? Bit(depRig, "handR", new Vector3(0, -0.15f, 0.025f), new Vector3(0.02f, 0.07f, 0.02f), new Color(0.12f, 0.16f, 0.18f)) : null;
                    thumb = d.id == "darius" ? Bit(depRig, "handL", new Vector3(0, -0.06f, 0.08f), new Vector3(0.024f, 0.024f, 0.05f), new Color(0.21f, 0.235f, 0.24f)) : null;
                    flash = null;
                    if (flashL) { Object.Destroy(flashL.gameObject); flashL = null; }
                    if (d.id == "darius" && depRig.weaponR)
                    {
                        var f = MeshKit.Part(depRig.weaponR, MeshKit.Octahedron(), Mats.Glow(new Color(1f, 0.85f, 0.55f), 4), Weapons.Muzzle(depRig.weapon), Vector3.one * 0.09f, null, false);
                        f.layer = LAYER; f.SetActive(false); flash = f.transform;
                        flashL = Lamp("muzzle flash", Vector3.zero, new Color(1f, 0.8f, 0.5f), 0, 6);
                    }
                }
            }
            governor.gameObject.SetActive(depRig == null && croxRig == null && preview == null);   // Croxian, unless a deputy (with a model) holds the day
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
            croxRig = Models.CroxianRig();
            if (croxRig != null)
            {
                croxRig.group.name = "Croxian Mascar (title, rigged)";
                croxRig.group.transform.SetParent(root, false);
                croxRig.group.transform.localPosition = new Vector3(0, PED_H + 0.02f, 0);
                croxRig.group.transform.localRotation = Quaternion.Euler(0, 100, 0);
                croxRig.group.transform.localScale = Vector3.one * (2.25f / Models.RIG_HEIGHT);
                governor.gameObject.SetActive(false);
            }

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

            // contact shadows on the pedestal top: a broad soft one under the body and one under each boot, following
            // the feet. The stage lights cast no shadows (and Low has none at all), so without them whoever stands
            // here seems to hover over the bronze.
            var shSh = Shader.Find("AdNostra/Shadow");
            if (shSh)
            {
                shMat = new Material(shSh) { name = "title contact shadow" };
                shMat.SetTexture("_MainTex", Mats.Dot);
                shBody = Quad("contact shadow", shMat, new Vector3(0, PED_H + 0.022f, 0), Quaternion.identity, Vector3.one);
                shFootL = Quad("contact shadow L", shMat, new Vector3(0, PED_H + 0.023f, 0), Quaternion.identity, Vector3.one);
                shFootR = Quad("contact shadow R", shMat, new Vector3(0, PED_H + 0.024f, 0), Quaternion.identity, Vector3.one);
                shBlock = new MaterialPropertyBlock();
            }

            SetLayer(root, LAYER);
            root.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- contact shadows
        Material shMat; Transform shBody, shFootL, shFootR; MaterialPropertyBlock shBlock;

        void Shade(Transform q, Vector3 at, float size, float strength)
        {
            q.localPosition = new Vector3(at.x, q.localPosition.y, at.z);
            q.localScale = new Vector3(size, 1, size);
            shBlock.SetColor("_Color", new Color(0, 0, 0, Mathf.Clamp01(strength)));
            q.GetComponent<MeshRenderer>().SetPropertyBlock(shBlock);
        }

        // lays the shadows under whoever is on the pedestal (null: the static sculpt, standing at the centre)
        void Contact(SoldierRig rig)
        {
            if (shMat == null) return;
            float k = rig != null ? rig.group.transform.lossyScale.y : 2.25f / Models.RIG_HEIGHT;   // about 1 for a 1.9 m body
            if (rig == null)
            {
                Shade(shBody, Vector3.zero, 1.25f * k, 0.55f);
                shFootL.gameObject.SetActive(false); shFootR.gameObject.SetActive(false);
                return;
            }
            float top = root.position.y + PED_H + 0.02f;
            var fwd = rig.group.transform.forward;
            var hips = root.InverseTransformPoint(rig.Bone("hips").position);
            Shade(shBody, hips, 1.25f * k, 0.5f);
            for (int s = 0; s < 2; s++)
            {
                var q = s == 0 ? shFootL : shFootR;
                var foot = rig.Bone(s == 0 ? "footL" : "footR").position;
                // the ankle sits about 0.14 m up in the rest pose; the shadow fades as the boot leaves the floor
                float lift = foot.y - top - 0.14f * k;
                q.gameObject.SetActive(true);
                Shade(q, root.InverseTransformPoint(foot + fwd * 0.06f * k), 0.42f * k, 0.75f * (1 - Mathf.Clamp01(lift / (0.3f * k))));
            }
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
            if (croxRig != null) croxRig.group.SetActive(depRig == null && preview == null);
            governor.gameObject.SetActive(depRig == null && croxRig == null && preview == null);
            var who = depRig != null ? depId : "croxian";
            if (who != actor) { actor = who; gestT = -1; nextGest = 3; NextQuote(who); EndGesture(); }
            if (preview != null)
            {
                // standing on the pedestal: its top is the ground (left at 0, the rig thought it was in mid-air
                // and drew the jump pose, knees tucked and feet off the pedestal)
                // turned by dragging (Hud.Create): the rig only leans into turns, so the turn itself is applied here
                previewShown = Mathf.LerpAngle(previewShown, previewYaw, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 14));
                preview.group.transform.localRotation = Quaternion.Euler(0, previewShown, 0);
                prevIn.pos = preview.group.transform.position; prevIn.gy = prevIn.pos.y; prevIn.yaw = previewShown * Mathf.Deg2Rad;
                preview.Animate(prevIn, Time.deltaTime, t);
                Contact(preview);
                if (gestT >= 0) { EndGesture(); gestT = -1; nextGest = 3; depIn.gesture = croxIn.gesture = null; }
            }
            else
            {
                var rig = depRig ?? croxRig;
                var inp = depRig != null ? depIn : croxIn;
                if (rig != null)
                {
                    Gestures(rig, inp, cam, Time.deltaTime);
                    inp.pos = rig.group.transform.position; inp.gy = inp.pos.y; inp.yaw = 100 * Mathf.Deg2Rad; inp.crossArms = true;
                    rig.Animate(inp, Time.deltaTime, t);
                }
                Contact(rig);   // null: the static sculpt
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
            if (shakeT > 0)
            {   // the shot jolts the view
                shakeT -= Time.deltaTime;
                float a = Mathf.Max(0, shakeT) / 0.35f;
                pos += new Vector3(0, Mathf.Sin(t * 90) * 0.04f, Mathf.Cos(t * 77) * 0.05f) * a;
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

        // ---------------------------------------------------------------- the gestures
        // Folded arms for 7 to 11 seconds, then the gesture, then folded again; a new line each time.
        void Gestures(SoldierRig rig, RigInput inp, Camera cam, float dt)
        {
            var g = TitleGestures.For(actor);
            if (g == null) { inp.gesture = null; return; }
            if (gestT < 0)
            {
                if ((nextGest -= dt) > 0) { inp.gesture = null; return; }
                gestT = 0; shot = mended = false; NextQuote(actor);
            }
            gestT += dt;
            inp.gesture = g; inp.gestureT = gestT;
            if (finger) finger.gameObject.SetActive(gestT > 4.1f && gestT < 6.3f);
            if (thumb) thumb.gameObject.SetActive(gestT > 4.8f && gestT < 6.7f);
            if (actor == "darius") DariusShot(rig, cam, dt);
            if (gestT >= g.dur) { EndGesture(); gestT = -1; nextGest = Random.Range(7f, 11f); inp.gesture = null; }
        }

        // Darius: the shot at 1.55 s (flash, jolt, crack), the palm on the glass from 3.3 s mending it by 4.5 s
        void DariusShot(SoldierRig rig, Camera cam, float dt)
        {
            if (!shot && gestT >= 1.55f && rig.weaponR)
            {
                shot = true; shakeT = 0.35f;
                var muzzle = rig.weaponR.TransformPoint(Weapons.Muzzle(rig.weapon));
                var sp = cam.WorldToScreenPoint(muzzle);
                crackAt = new Vector2(sp.x, Screen.height - sp.y);
                crackShow = 1; crackHeal = 0;
                CrackSeed = Random.Range(0, 1 << 20);
                if (flash) { flash.gameObject.SetActive(true); flash.localScale = Vector3.one * 0.09f; }
                if (flashL) { flashL.transform.position = muzzle; flashL.intensity = 6; }
            }
            if (flash && flash.gameObject.activeSelf)
            {
                flash.localScale *= Mathf.Exp(-dt * 18);
                if (flash.localScale.x < 0.01f) flash.gameObject.SetActive(false);
            }
            if (flashL && flashL.intensity > 0) flashL.intensity = Mathf.Max(0, flashL.intensity - dt * 50);
            if (shot && gestT >= 3.3f) crackHeal = Mathf.Clamp01((gestT - 3.3f) / 1.2f);
            if (shot && crackHeal >= 1 && !mended) { mended = true; crackShow = 0; }
        }

        void EndGesture()
        {
            crackShow = 0; crackHeal = 0;
            if (finger) finger.gameObject.SetActive(false);
            if (thumb) thumb.gameObject.SetActive(false);
            if (flash) flash.gameObject.SetActive(false);
            if (flashL) flashL.intensity = 0;
        }

        // the crack, drawn once per shot: jagged lines out from the centre, branching, with rings of short cracks
        // between them, white on clear
        public static int CrackSeed;
        static Texture2D crackTex; static int crackTexSeed = -1;
        public static Texture2D CrackTex
        {
            get
            {
                if (crackTex && crackTexSeed == CrackSeed) return crackTex;
                crackTexSeed = CrackSeed;
                var rnd = new System.Random(CrackSeed);
                float R() => (float)rnd.NextDouble();
                const int N = 1024; var a = new float[N * N]; var c = new Vector2(N / 2f, N / 2f);
                int spokes = 13 + (int)(R() * 5);
                var ends = new List<Vector2>[spokes];
                for (int i = 0; i < spokes; i++)
                {
                    ends[i] = new List<Vector2>();
                    float ang = (i + R() * 0.6f) / spokes * Mathf.PI * 2, len = 260 + R() * 250, w = 3.2f;
                    var p = c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * (6 + R() * 10);
                    while ((p - c).magnitude < len)
                    {
                        ang += (R() - 0.5f) * 0.5f;
                        var q = p + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * (18 + R() * 26);
                        Line(a, N, p, q, w); w = Mathf.Max(1.1f, w * 0.93f);
                        if (R() < 0.16f)
                        {   // a branch
                            float b = ang + (R() < 0.5f ? -1 : 1) * (0.4f + R() * 0.5f); var bp = q;
                            for (int k = 0, n = 2 + (int)(R() * 4); k < n; k++) { var bq = bp + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * (14 + R() * 20); Line(a, N, bp, bq, 1.2f); bp = bq; b += (R() - 0.5f) * 0.6f; }
                        }
                        ends[i].Add(q); p = q;
                    }
                }
                // the rings: short cracks joining neighbouring spokes at a few distances out
                foreach (float rr in new[] { 40f, 95f, 170f })
                    for (int i = 0; i < spokes; i++)
                    {
                        if (R() < 0.25f) continue;
                        Vector2 Near(List<Vector2> l) { var best = c; float bd = 1e9f; foreach (var v in l) { float d = Mathf.Abs((v - c).magnitude - rr * (0.85f + R() * 0.3f)); if (d < bd) { bd = d; best = v; } } return best; }
                        var u = Near(ends[i]); var v2 = Near(ends[(i + 1) % spokes]);
                        var mid = (u + v2) / 2 + (R() - 0.5f) * 14 * Vector2.one;
                        Line(a, N, u, mid, 1.4f); Line(a, N, mid, v2, 1.4f);
                    }
                Circle(a, N, c, 7, 5);   // the hole
                if (crackTex) Object.Destroy(crackTex);
                crackTex = ToTex(a, N, "title crack");
                return crackTex;
            }
        }

        // back to the world
        public void Leave(Camera cam)
        {
            EndPreview();
            EndGesture(); gestT = -1; nextGest = 3;
            root.gameObject.SetActive(false);
            cam.cullingMask = ~(1 << LAYER);
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = Quality.fov;
            if (post && postExposure >= 0) { post.exposure = postExposure; post.vignette = postVignette; postExposure = -1; }
            if (sunSet) { sunSet = false; world.day?.Resume(); }   // the real time of day again
        }
    }
}
