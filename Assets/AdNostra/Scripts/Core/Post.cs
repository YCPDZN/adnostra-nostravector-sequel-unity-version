using UnityEngine;

namespace AdNostra
{
    // The camera's finishing pass: bloom, ACES tonemapping and a golden-hour grade (shader: Hidden/AdNostra/Post).
    // Bloom is off on Low and computed at half size on Medium; the sharpen, tonemap and grade always run (one pass).
    [RequireComponent(typeof(Camera))]
    public class Post : MonoBehaviour
    {
        public bool bloom = true, halfRes, lite;   // lite: Potato's single-tap tonemap and grade, no bloom or sharpen
        public float threshold = 1.0f, knee = 0.5f, intensity = 0.55f, exposure = 1.0f, saturation = 1.1f, vignette = 0.45f;
        public float sharpen = 0.35f, fringe = 0.6f, contrast = 0.22f, grain = 1f;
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
            mat.SetFloat("_Sharpen", sharpen); mat.SetFloat("_Fringe", fringe); mat.SetFloat("_Contrast", contrast); mat.SetFloat("_Grain", grain);
            if (lite) { Graphics.Blit(src, dst, mat, 4); return; }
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
        }

        void OnDestroy() { if (mat) Destroy(mat); }
    }
}
