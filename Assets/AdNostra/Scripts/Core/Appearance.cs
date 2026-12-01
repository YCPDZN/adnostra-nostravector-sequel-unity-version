using System.Collections.Generic;
using UnityEngine;

namespace AdNostra
{
    // The Ascendant maker's choices, put on a rigged body (a SoldierRig of any race):
    //   body:    a race with its own female sculpt (Races: female) gives women that body, with the headgear and cape fitted
    //            to it; the human (and non-binary Ascendants of every race) wear the race's main body, shaped:
    //   gender:  the build: height, shoulders, hips and how slim the frame is (one sculpt per race, shaped), and each
    //            race model's "female" blend shape (a bust, a narrower waist, fuller hips, smaller shoulder pads, slimmer
    //            arms, neck and jaw): full for women, part of the way for non-binary Ascendants;
    //   face:    bare, a visor helm, a half-mask or a hood, built to fit the race's head (Races: helm, helmR);
    //            the human's "bare" is the Ascendant helmet the armour already has;
    //   cape:    a cloth cape on a chain of bones that sways as you move (CapeSway); Erisian wears or sheds her own
    //            sculpted cape instead (with it off, the back the sculpt never had is filled by "erisian_back");
    //   colours: armour, skin and hair, through the model's tint mask (the AdNostra/Lit shader's _Tint*).
    //   beards:  no woman of any race has one: a bearded race (Chompy, Grek) carries its beard as "<model>_beard" and
    //            a shaved chin beside it ("<model>_shaved", the beard's shape smoothed back to the jaw, in skin).
    // Apply builds once per rig; Colours can be called again whenever the colours change (the maker's preview).
    public static class Appearance
    {
        public static readonly string[] Genders = { "male", "female", "nonbinary" };
        public static readonly string[] GenderNames = { "MALE", "FEMALE", "NON-BINARY" };
        public static string Pronouns(string g) => g == "female" ? "she/her" : g == "nonbinary" ? "they/them" : "he/him";

        // "" keeps the model's own colour
        public static readonly string[] ArmourColours = { "", "#d8dce2", "#5b636e", "#16181d", "#b3262e", "#e0a530", "#2f78d0", "#27a36a", "#7b42c9", "#e2559c", "#ff7b22", "#3fd6e0" };
        public static readonly string[] SkinColours = { "", "#f1c9a5", "#d79e76", "#a8704a", "#6b4127", "#8fb3e8", "#4f6fd0", "#8fb894", "#b9b2c9", "#ece8e0" };
        public static readonly string[] HairColours = { "", "#14110f", "#4a2e1d", "#8a5a32", "#d8b56a", "#efe9dc", "#9a9a9a", "#b8322c", "#3b6fd6", "#7d3fc0" };

        public static string[] Faces(Races.Race r) => r.id == "human" ? new[] { "bare", "hood" } : new[] { "bare", "helm", "mask", "hood" };
        public static string FaceName(Races.Race r, string f) =>
            f == "helm" ? "VISOR HELM" : f == "mask" ? "HALF-MASK" : f == "hood" ? "HOOD" : r.id == "human" ? "ASCENDANT HELM" : "BARE FACE";

        // the cape's cloth and the hood when no armour colour is picked
        static Color DefaultCloth(Races.Race r) => Mats.Hex(r.id == "chompy" ? "#3b2a63" : r.id == "grek" ? "#5b4636" : r.id == "erisian" ? "#7a2150" : "#26303d");
        static readonly Color STEEL = new Color(0.36f, 0.39f, 0.44f);

        // the body a gender wears: the race's female sculpt for a woman, when it has one; otherwise its main body
        public static Races.Race BodyOf(Races.Race r, string gender) => gender == "female" && r.female != null ? r.female : r;
        public static string ModelFor(Races.Race r, string gender) => BodyOf(r, gender).model;

        public static Color Tint(string hex) => string.IsNullOrEmpty(hex) ? new Color(1, 1, 1, 0) : Opaque(Mats.Hex(hex));
        static Color Opaque(Color c) { c.a = 1; return c; }

        // a random look for one of the city's other Ascendants
        public static SaveData Roll(string race)
        {
            var r = Races.Get(race);
            var faces = Faces(r);
            return new SaveData
            {
                race = r.id,
                gender = Genders[Random.Range(0, Genders.Length)],
                face = faces[Random.Range(0, faces.Length)],
                cape = Random.value < (r.ownCape ? 0.8f : 0.35f),
                armourColour = Random.value < 0.45f ? "" : ArmourColours[Random.Range(1, ArmourColours.Length)],
                skin = r.skin && Random.value < 0.3f ? SkinColours[Random.Range(1, SkinColours.Length)] : "",
                hair = r.hair && Random.value < 0.3f ? HairColours[Random.Range(1, HairColours.Length)] : "",
            };
        }

        // ---------------------------------------------------------------- the whole look, once per rig
        public static void Apply(SoldierRig rig, SaveData s)
        {
            if (rig == null || s == null) return;
            var race = Races.Get(s.race);
            var body = BodyOf(race, s.gender);
            Shape(rig, s.gender, body != race);
            Beard(rig, body, s.gender);
            Headgear(rig, body, s);
            Cape(rig, body, s);
            Colours(rig, s);
        }

        // the build: one sculpt per race, so gender changes proportions rather than the body
        static void Shape(SoldierRig rig, string g, bool ownBody)
        {
            if (ownBody) return;   // a female sculpt is already shaped
            float h = g == "female" ? 0.955f : g == "nonbinary" ? 0.975f : 1;
            float slim = g == "female" ? 0.93f : g == "nonbinary" ? 0.965f : 1;
            float shoulders = g == "female" ? 0.88f : g == "nonbinary" ? 0.94f : 1;
            float hips = g == "female" ? 1.07f : g == "nonbinary" ? 1.035f : 1;
            rig.model.localScale = new Vector3(slim * h, h, (0.4f + 0.6f * slim) * h);
            float fem = g == "female" ? 100 : g == "nonbinary" ? 40 : 0;
            foreach (var smr in rig.model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var m = smr.sharedMesh; if (!m) continue;
                int i = m.GetBlendShapeIndex("female");
                if (i >= 0) smr.SetBlendShapeWeight(i, fem);
            }
            foreach (var side in new[] { "L", "R" })
            {
                Widen(rig.Bone("clav" + side), shoulders);
                Widen(rig.Bone("uarm" + side), shoulders);
                Widen(rig.Bone("thigh" + side), hips);
            }
        }

        public static bool Bearded(Races.Race r) => r.id == "chompy" || r.id == "grek";

        static void Beard(SoldierRig rig, Races.Race race, string g)
        {
            bool shaved = g == "female";
            foreach (var t in rig.model.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == race.model + "_beard") t.gameObject.SetActive(!shaved);
                else if (t.name == race.model + "_shaved") t.gameObject.SetActive(shaved);
            }
        }

        static void Widen(Transform b, float k) { if (b) b.localPosition = new Vector3(b.localPosition.x * k, b.localPosition.y, b.localPosition.z); }

        // ---------------------------------------------------------------- headgear
        static void Headgear(SoldierRig rig, Races.Race race, SaveData s)
        {
            string f = s.face;
            if (string.IsNullOrEmpty(f) || f == "bare" || (race.id == "human" && f != "hood")) return;
            var head = rig.Bone("head");
            if (!head) return;
            var g = new GameObject("headgear").transform;
            g.SetParent(head, false);
            // the head's ellipsoid, from the model's space into the head bone's (built at rest, before any animation)
            g.position = rig.model.TransformPoint(race.helm);
            g.localRotation = Quaternion.identity;
            var R = race.helmR;
            if (f == "helm")
            {
                Part(g, "helm shell", Rings(Dome(R * 1.07f, -55, 90), -180, 180, 36, true), HeadMat);
                // the visor: a glowing band across the eyes, a touch proud of the shell
                Part(g, "visor", Rings(Dome(R * 1.085f, -7, 15, 4), -62, 62, 20, false), VisorMat);
            }
            else if (f == "mask")
                Part(g, "mask", Rings(Dome(R * 1.06f, -72, -6, 6), -78, 78, 22, false), HeadMat);
            else if (f == "hood")
            {
                // the hood: the head's shape grown roomier, open at the face, falling to the shoulders behind
                var rings = Dome(new Vector3(R.x * 1.22f, R.y * 1.16f, R.z * 1.25f), -62, 90, 12);
                float y0 = rings[0].y;
                rings.Insert(0, (y0 - R.y * 0.6f, R.x * 1.95f, R.z * 1.55f));   // the drape, out over the shoulders
                rings.Insert(1, (y0 - R.y * 0.28f, R.x * 1.3f, R.z * 1.25f));
                var hood = Part(g, "hood", Rings(rings, 72, 288, 30, true), ClothMat);
                hood.localPosition = new Vector3(0, 0.005f, -R.z * 0.06f);
            }
        }

        // rings (height, x radius, z radius) up an ellipsoid from latitude lat0 to lat1 (degrees; 0 is the equator)
        static List<(float y, float rx, float rz)> Dome(Vector3 R, float lat0, float lat1, int n = 12)
        {
            var l = new List<(float, float, float)>();
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.Lerp(lat0, lat1, i / (float)n) * Mathf.Deg2Rad;
                float c = Mathf.Max(0.0001f, Mathf.Cos(a));
                l.Add((R.y * Mathf.Sin(a), R.x * c, R.z * c));
            }
            return l;
        }

        // a surface swept through rings, between two angles around (0 is straight ahead); both sides when it can be
        // seen into (a hood, a helm from below)
        static Mesh Rings(List<(float y, float rx, float rz)> rings, float lon0, float lon1, int segs, bool twoSided)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            int cols = segs + 1;
            for (int side = 0; side < (twoSided ? 2 : 1); side++)
            {
                int b = v.Count;
                for (int r = 0; r < rings.Count; r++)
                    for (int c = 0; c < cols; c++)
                    {
                        float a = Mathf.Lerp(lon0, lon1, c / (float)segs) * Mathf.Deg2Rad;
                        v.Add(new Vector3(rings[r].rx * Mathf.Sin(a), rings[r].y, rings[r].rz * Mathf.Cos(a)));
                    }
                for (int r = 0; r < rings.Count - 1; r++)
                    for (int c = 0; c < segs; c++)
                    {
                        int i0 = b + r * cols + c, i1 = i0 + 1, i2 = i0 + cols, i3 = i2 + 1;
                        // side 0 faces out (clockwise seen from outside, Unity's front face); side 1 faces in
                        if (side == 0) { t.Add(i0); t.Add(i1); t.Add(i2); t.Add(i1); t.Add(i3); t.Add(i2); }
                        else { t.Add(i0); t.Add(i2); t.Add(i1); t.Add(i1); t.Add(i2); t.Add(i3); }
                    }
            }
            var m = new Mesh { name = "headgear" };
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();   // each side has its own vertices
            return m;
        }

        static Transform Part(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        // white materials, coloured per renderer (MaterialPropertyBlock) so every Ascendant shares them
        static Material headMat, clothMat, visorMat;
        static Material HeadMat => headMat ? headMat : (headMat = Plain("Headgear", 0.7f, 0.62f));
        static Material ClothMat => clothMat ? clothMat : (clothMat = Plain("Cloth", 0.03f, 0.18f));
        static Material VisorMat
        {
            get
            {
                if (visorMat) return visorMat;
                visorMat = Plain("Visor", 0.2f, 0.85f);
                visorMat.SetTexture("_EmissionMap", Texture2D.whiteTexture);
                return visorMat;
            }
        }
        static Material Plain(string name, float metal, float smooth)
        {
            var m = new Material(Mats.Lit) { name = name };   // no world-space grain: it would swim over a moving body
            m.SetColor("_Color", Color.white); m.SetFloat("_Metallic", metal); m.SetFloat("_Glossiness", smooth);
            m.enableInstancing = true;
            return m;
        }

        // ---------------------------------------------------------------- the cape
        static void Cape(SoldierRig rig, Races.Race race, SaveData s)
        {
            if (race.ownCape)
            {   // Erisian: her sculpted cape, or the back filled in under it
                foreach (var t in rig.model.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == race.model + "_cape") t.gameObject.SetActive(s.cape);
                    else if (t.name == race.model + "_back") t.gameObject.SetActive(!s.cape);
                }
                return;
            }
            if (!s.cape) return;
            var chest = rig.Bone("chest");
            if (!chest) return;
            const int SEG = 4, COLS = 9, ROWS = 12;
            float L = race.capeTop - race.capeBottom, W = race.capeWidth;
            // a chain of bones down the back, hung from the chest
            var bones = new Transform[SEG];
            for (int j = 0; j < SEG; j++)
            {
                var b = new GameObject("cape" + j).transform;
                b.SetParent(j == 0 ? chest : bones[j - 1], false);
                float tj = j / (float)SEG;
                b.position = rig.model.TransformPoint(CapePoint(race, 0, tj, L, W));
                b.localRotation = Quaternion.identity;
                bones[j] = b;
            }
            // the cloth: a grid across the shoulders, wider at the hem, curving round the back, both sides
            var host = new GameObject("cape cloth");
            host.transform.SetParent(rig.model, false);
            var v = new List<Vector3>(); var bw = new List<BoneWeight>(); var tri = new List<int>();
            for (int side = 0; side < 2; side++)
            {
                int b0 = v.Count;
                for (int r = 0; r <= ROWS; r++)
                    for (int c = 0; c < COLS; c++)
                    {
                        float t = r / (float)ROWS, u = c / (float)(COLS - 1) * 2 - 1;
                        v.Add(CapePoint(race, u, t, L, W));
                        float f = Mathf.Clamp(t * SEG, 0, SEG - 1); int i0 = Mathf.Min(SEG - 1, Mathf.FloorToInt(f)), i1 = Mathf.Min(SEG - 1, i0 + 1); float k = f - i0;
                        bw.Add(new BoneWeight { boneIndex0 = i0, weight0 = 1 - k, boneIndex1 = i1, weight1 = k });
                    }
                for (int r = 0; r < ROWS; r++)
                    for (int c = 0; c < COLS - 1; c++)
                    {
                        int a = b0 + r * COLS + c, b = a + 1, d = a + COLS, e = d + 1;
                        if (side == 0) { tri.Add(a); tri.Add(b); tri.Add(d); tri.Add(b); tri.Add(e); tri.Add(d); }
                        else { tri.Add(a); tri.Add(d); tri.Add(b); tri.Add(b); tri.Add(d); tri.Add(e); }
                    }
            }
            var mesh = new Mesh { name = "cape" };
            mesh.SetVertices(v); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.boneWeights = bw.ToArray();
            var binds = new Matrix4x4[SEG];
            for (int j = 0; j < SEG; j++) binds[j] = bones[j].worldToLocalMatrix * host.transform.localToWorldMatrix;
            mesh.bindposes = binds;
            mesh.RecalculateBounds();
            var smr = host.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh; smr.bones = bones; smr.rootBone = bones[0]; smr.sharedMaterial = ClothMat;
            smr.quality = SkinQuality.Bone2;
            var lb = mesh.bounds; lb.Expand(L);   // it lifts and flutters well outside its rest shape
            smr.localBounds = new Bounds(bones[0].InverseTransformPoint(host.transform.TransformPoint(lb.center)), lb.size);
            var sway = bones[0].gameObject.AddComponent<CapeSway>();
            sway.bones = bones; sway.body = rig.group.transform;
        }

        // a point on the cape at rest, in the model's space: u across (-1..1), t down (0 at the shoulders, 1 at the hem)
        static Vector3 CapePoint(Races.Race r, float u, float t, float L, float W)
        {
            float w = Mathf.Lerp(W * 0.92f, W * 1.3f, t);
            return new Vector3(u * w / 2, r.capeTop - t * L, r.capeBack + 0.1f * u * u * (1 - 0.4f * t) - 0.07f * t);
        }

        // ---------------------------------------------------------------- colours (again whenever they change)
        public static void Colours(SoldierRig rig, SaveData s)
        {
            if (rig == null || s == null) return;
            var race = Races.Get(s.race);
            Color armour = Tint(s.armourColour), skin = race.skin ? Tint(s.skin) : new Color(1, 1, 1, 0), hair = race.hair ? Tint(s.hair) : new Color(1, 1, 1, 0);
            Color head = armour.a > 0 ? armour : STEEL;
            Color cloth = armour.a > 0 ? armour * 0.62f : DefaultCloth(race); cloth.a = 1;
            Color energy = Mats.Hex(string.IsNullOrEmpty(s.visor) ? "#3ee6ff" : s.visor);
            var mpb = new MaterialPropertyBlock();
            foreach (var r in rig.group.GetComponentsInChildren<Renderer>(true))
            {
                r.GetPropertyBlock(mpb);
                var mat = r.sharedMaterial;
                if (mat == headMat && headMat) mpb.SetColor("_Color", head);
                else if (mat == clothMat && clothMat) mpb.SetColor("_Color", cloth);
                else if (mat == visorMat && visorMat) { mpb.SetColor("_Color", energy * 0.3f); mpb.SetColor("_EmissionColor", energy * 2.2f); }
                else if (r is SkinnedMeshRenderer) { mpb.SetColor("_TintArmour", armour); mpb.SetColor("_TintSkin", skin); mpb.SetColor("_TintHair", hair); }
                else continue;   // a weapon
                r.SetPropertyBlock(mpb);
            }
        }
    }
}
