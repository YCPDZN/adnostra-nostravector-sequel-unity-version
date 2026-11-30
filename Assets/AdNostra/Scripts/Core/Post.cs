using UnityEngine;

namespace AdNostra
{
    // The camera's finishing pass: bloom, ACES tonemapping and a golden-hour grade (shader: Hidden/AdNostra/Post).
    // Bloom is off on Low and computed at half size on Medium; the sharpen, tonemap and grade always run (one pass).
    [RequireComponent(typeof(Camera))]
    public class Post : MonoBehaviour
    {
        public bool bloom = true, halfRes, lite;   // lite: Low's single-tap tonemap and grade, no bloom or sharpen
        public float threshold = 1.0f, knee = 0.5f, intensity = 0.55f, exposure = 1.0f, saturation = 1.1f, vignette = 0.45f;
        public float sharpen = 0.35f, fringe = 0f, contrast = 0.22f, grain = 1f;
        public bool shafts;            // light shafts from the sun (High and Ultra)
        public float shaftStrength = 0.9f;
        Camera cam;
        public Color tint = new Color(1.04f, 1.0f, 0.95f);
        Material mat;
        readonly RenderTexture[] chain = new RenderTexture[8];

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (!mat)
            {
                var sh = Shader.Find("Hidden/AdNostra/Post");
                if (!sh) { Graphics.Blit(src, dst); return; }
                mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            }
            mat.SetFloat("_Threshold", threshold); mat.SetFloat("_Knee", knee); mat.SetFloat("_Intensity", bloom ? intensity : 0);
            mat.SetFloat("_Exposure", exposure); mat.SetFloat("_Saturation", saturation); mat.SetFloat("_Vignette", vignette); mat.SetColor("_Tint", tint);
            // on the title screen the menu text sits over the image: no colour fringing or sharpening, and only a
            // trace of grain, so the edges stay clean and steady
            bool menu = Game.I != null && Game.I.mode != Game.Mode.World;
            mat.SetFloat("_Sharpen", menu ? 0 : sharpen); mat.SetFloat("_Fringe", menu ? 0 : fringe); mat.SetFloat("_Contrast", contrast); mat.SetFloat("_Grain", menu ? grain * 0.35f : grain);
            if (lite) { Graphics.Blit(src, dst, mat, 4); return; }
            // light shafts: only when the sun (or moon) is in front of the camera, strongest low in the sky
            RenderTexture sh1 = null, sh2 = null;
            float shaftK = 0;
            if (shafts)
            {
                if (!cam) cam = GetComponent<Camera>();
                Vector3 sd = Shader.GetGlobalVector("_AdSunDir");
                Color sc = Shader.GetGlobalColor("_AdSunColor");
                var vp = cam.WorldToViewportPoint(cam.transform.position + sd.normalized * 1000);
                float onScreen = Mathf.Clamp01(1 - Mathf.Max(Mathf.Abs(vp.x - 0.5f), Mathf.Abs(vp.y - 0.5f)) * 2 + 0.6f);
                float low = 1 - Mathf.Clamp01((sd.y - 0.15f) / 0.6f);
                shaftK = vp.z > 0 ? onScreen * (0.35f + 0.65f * low) * shaftStrength : 0;
                if (shaftK > 0.01f)
                {
                    int w = Mathf.Max(8, src.width / 4), h = Mathf.Max(8, src.height / 4);
                    sh1 = RenderTexture.GetTemporary(w, h, 0, src.format); sh2 = RenderTexture.GetTemporary(w, h, 0, src.format);
                    sh1.filterMode = sh2.filterMode = FilterMode.Bilinear;
                    mat.SetVector("_SunVP", new Vector4(vp.x, vp.y, shaftK, 0));
                    Graphics.Blit(src, sh1, mat, 5);
                    Graphics.Blit(sh1, sh2, mat, 6);
                    mat.SetTexture("_Shafts", sh2);
                    var tint = sc.maxColorComponent > 0.001f ? sc / sc.maxColorComponent : Color.white;
                    mat.SetColor("_ShaftColor", Color.Lerp(Color.white, tint, 0.6f));
                }
            }
            if (shaftK <= 0.01f) { mat.SetTexture("_Shafts", Texture2D.blackTexture); mat.SetVector("_SunVP", Vector4.zero); }
            int levels = 0;
            if (bloom)
            {
                int w = src.width / (halfRes ? 4 : 2), h = src.height / (halfRes ? 4 : 2);
                var fmt = src.format;
                for (int i = 0; i < chain.Length; i++)
                {
                    if (w < 8 || h < 8) break;
                    chain[i] = RenderTexture.GetTemporary(w, h, 0, fmt);
                    chain[i].filterMode = FilterMode.Bilinear;
                    Graphics.Blit(i == 0 ? src : chain[i - 1], chain[i], mat, i == 0 ? 0 : 1);
                    levels++; w /= 2; h /= 2;
                }
                for (int i = levels - 1; i > 0; i--) Graphics.Blit(chain[i], chain[i - 1], mat, 2);
                mat.SetTexture("_Bloom", levels > 0 ? (Texture)chain[0] : Texture2D.blackTexture);
            }
            else mat.SetTexture("_Bloom", Texture2D.blackTexture);
            Graphics.Blit(src, dst, mat, 3);
            for (int i = 0; i < levels; i++) { RenderTexture.ReleaseTemporary(chain[i]); chain[i] = null; }
            if (sh1) RenderTexture.ReleaseTemporary(sh1);
            if (sh2) RenderTexture.ReleaseTemporary(sh2);
        }

        void OnDestroy() { if (mat) Destroy(mat); }
    }
}
