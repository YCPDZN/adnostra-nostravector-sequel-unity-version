using UnityEngine;

namespace AdNostra
{
    // Graphics quality, so the game runs well on anything from integrated graphics to a big GPU. On first run it picks a
    // tier from the hardware (Auto); while on Auto it watches the frame rate and steps down a tier if frames run long.
    // Every setting is kept in PlayerPrefs and can be changed in Settings.
    public static class Quality
    {
        public enum Tier { Low, Medium, High, Ultra }
        public static readonly string[] NAMES = { "Low", "Medium", "High", "Ultra" };

        public static int choice = -1;          // -1 Auto, else a Tier
        public static Tier tier = Tier.High;    // what's in force
        public static bool showFps, bloom = true, invertY;
        public static float music = 0.6f, sensitivity = 1, fov = 60;

        // what the world reads (set by Apply)
        public static float grassDist = 175, grassDensity = 1, charDist = 100, lifeDist = 150, fogEnd = 1500;
        public static int msaa = 4;

        public static string Device => SystemInfo.graphicsDeviceName + " · " + SystemInfo.graphicsMemorySize + " MB";

        public static void Load()
        {
            choice = PlayerPrefs.GetInt("adnostra.q.choice", -1);
            showFps = PlayerPrefs.GetInt("adnostra.q.fps", 0) == 1;
            bloom = PlayerPrefs.GetInt("adnostra.q.bloom", 1) == 1;
            invertY = PlayerPrefs.GetInt("adnostra.q.invy", 0) == 1;
            music = PlayerPrefs.GetFloat("adnostra.q.music", 0.6f);
            sensitivity = PlayerPrefs.GetFloat("adnostra.q.sens", 1);
            fov = PlayerPrefs.GetFloat("adnostra.q.fov", 60);
            tier = choice >= 0 ? (Tier)choice : Detect();
            Settings();
        }

        public static void Save()
        {
            PlayerPrefs.SetInt("adnostra.q.choice", choice);
            PlayerPrefs.SetInt("adnostra.q.fps", showFps ? 1 : 0);
            PlayerPrefs.SetInt("adnostra.q.bloom", bloom ? 1 : 0);
            PlayerPrefs.SetInt("adnostra.q.invy", invertY ? 1 : 0);
            PlayerPrefs.SetFloat("adnostra.q.music", music);
            PlayerPrefs.SetFloat("adnostra.q.sens", sensitivity);
            PlayerPrefs.SetFloat("adnostra.q.fov", fov);
            PlayerPrefs.Save();
        }

        // a guess from the hardware: integrated graphics get Medium (Low if short of memory), big GPUs Ultra
        public static Tier Detect()
        {
            string n = SystemInfo.graphicsDeviceName.ToLowerInvariant();
            int mem = SystemInfo.graphicsMemorySize, cores = SystemInfo.processorCount;
            bool integrated = n.Contains("intel") || n.Contains("uhd") || n.Contains("iris") || n.Contains("radeon(tm) graphics") || n.Contains("vega") || n.Contains("adreno") || n.Contains("mali") || n.Contains("apple m1");
            if (SystemInfo.deviceType == DeviceType.Handheld || mem < 1500 || SystemInfo.graphicsShaderLevel < 45) return Tier.Low;
            if (integrated) return mem < 2500 ? Tier.Low : Tier.Medium;
            if (mem >= 7500 && cores >= 8) return Tier.Ultra;
            if (mem >= 3500) return Tier.High;
            return Tier.Medium;
        }

        static void Settings()
        {
            switch (tier)
            {
                case Tier.Low: grassDist = 85; grassDensity = 0.45f; charDist = 60; lifeDist = 90; fogEnd = 750; msaa = 0; break;
                case Tier.Medium: grassDist = 130; grassDensity = 0.75f; charDist = 80; lifeDist = 120; fogEnd = 1100; msaa = 2; break;
                case Tier.High: grassDist = 175; grassDensity = 1; charDist = 100; lifeDist = 150; fogEnd = 1500; msaa = 4; break;
                default: grassDist = 220; grassDensity = 1.25f; charDist = 130; lifeDist = 190; fogEnd = 1700; msaa = 8; break;
            }
        }

        // put the tier into force: shadows, anti-aliasing, texture filtering, draw distances
        public static void Apply(Camera cam)
        {
            Settings();
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = tier == Tier.Low ? 60 : 120;
            QualitySettings.antiAliasing = msaa;
            QualitySettings.pixelLightCount = tier == Tier.Low ? 0 : 1;
            QualitySettings.anisotropicFiltering = tier == Tier.Low ? AnisotropicFiltering.Disable : AnisotropicFiltering.Enable;
            QualitySettings.globalTextureMipmapLimit = tier == Tier.Low ? 1 : 0;
            QualitySettings.lodBias = tier == Tier.Low ? 0.7f : tier == Tier.Ultra ? 2 : 1.2f;
            QualitySettings.shadows = tier == Tier.Low ? ShadowQuality.HardOnly : ShadowQuality.All;
            QualitySettings.shadowResolution = tier == Tier.Low ? ShadowResolution.Low : tier == Tier.Medium ? ShadowResolution.Medium : tier == Tier.High ? ShadowResolution.High : ShadowResolution.VeryHigh;
            QualitySettings.shadowDistance = tier == Tier.Low ? 45 : tier == Tier.Medium ? 75 : tier == Tier.High ? 110 : 160;
            QualitySettings.shadowCascades = tier == Tier.Low ? 1 : tier == Tier.Ultra ? 4 : 2;
            QualitySettings.shadowProjection = ShadowProjection.StableFit;
            QualitySettings.softParticles = false;
            QualitySettings.skinWeights = tier == Tier.Low ? SkinWeights.TwoBones : SkinWeights.FourBones;
            RenderSettings.fogEndDistance = fogEnd;
            if (cam)
            {
                cam.farClipPlane = fogEnd + 400;
                cam.allowMSAA = msaa > 0;
                cam.allowHDR = true;
                var post = cam.GetComponent<Post>();
                if (post) { post.bloom = bloom && tier != Tier.Low; post.halfRes = tier <= Tier.Medium; }
            }
        }

        // ---------------------------------------------------------------- the frame-rate watch (Auto only)
        static float acc; static int frames; static float window, settle = 8;
        public static float fps;

        // returns a message when it stepped down a tier
        public static string Monitor(float unscaledDt, Camera cam)
        {
            acc += unscaledDt; frames++;
            if (acc >= 0.5f) { fps = frames / acc; window += acc; acc = 0; frames = 0; }
            if (choice >= 0 || tier == Tier.Low) return null;
            if ((settle -= unscaledDt) > 0) { window = 0; slowFor = 0; return null; }
            if (fps < 30) slowFor += unscaledDt; else slowFor = Mathf.Max(0, slowFor - unscaledDt * 2);
            if (slowFor > 6)
            {
                slowFor = 0; settle = 10; tier--; Apply(cam);
                return "Graphics set to " + NAMES[(int)tier] + " to keep the game smooth (Settings to change).";
            }
            return null;
        }
        static float slowFor;
    }
}
