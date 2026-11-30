using UnityEngine;

namespace AdNostra
{
    // Graphics quality, so the game runs well on anything from integrated graphics to a big GPU. On first run it picks a
    // tier from the hardware (Auto); while on Auto it watches the frame rate and steps down a tier if frames run long.
    // Every setting is kept in PlayerPrefs and can be changed in Settings.
    public static class Quality
    {
        // Potato: old laptops, 4 GB of RAM, basic integrated graphics. Low-poly characters only, no shadows, a lower
        // render resolution in fullscreen, small compressed textures, a thinner crowd and the cheap post pass.
        public enum Tier { Potato, Low, Medium, High, Ultra }
        public static readonly string[] NAMES = { "Potato", "Low", "Medium", "High", "Ultra" };
        public static bool IsLow => tier <= Tier.Low;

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
            // v2 added Potato as tier 0; a choice saved before that is shifted up by one
            if (PlayerPrefs.HasKey("adnostra.q.choice2")) choice = PlayerPrefs.GetInt("adnostra.q.choice2", -1);
            else { int old = PlayerPrefs.GetInt("adnostra.q.choice", -1); choice = old >= 0 ? Mathf.Min(old + 1, (int)Tier.Ultra) : -1; }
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
            PlayerPrefs.SetInt("adnostra.q.choice2", choice);
            PlayerPrefs.SetInt("adnostra.q.fps", showFps ? 1 : 0);
            PlayerPrefs.SetInt("adnostra.q.bloom", bloom ? 1 : 0);
            PlayerPrefs.SetInt("adnostra.q.invy", invertY ? 1 : 0);
            PlayerPrefs.SetFloat("adnostra.q.music", music);
            PlayerPrefs.SetFloat("adnostra.q.sens", sensitivity);
            PlayerPrefs.SetFloat("adnostra.q.fov", fov);
            PlayerPrefs.Save();
        }

        // A guess from the hardware. System memory matters as much as the GPU: a 4 GB laptop gets Potato whatever its
        // graphics, basic integrated graphics get Low (Potato if short of memory or cores), big GPUs Ultra.
        public static Tier Detect()
        {
            string n = SystemInfo.graphicsDeviceName.ToLowerInvariant();
            int vram = SystemInfo.graphicsMemorySize, ram = SystemInfo.systemMemorySize, cores = SystemInfo.processorCount;
            bool integrated = n.Contains("intel") || n.Contains("uhd") || n.Contains("iris") || n.Contains("radeon(tm) graphics") || n.Contains("vega") || n.Contains("adreno") || n.Contains("mali") || n.Contains("apple m1");
            bool basicIntegrated = integrated && !n.Contains("iris xe") && !n.Contains("arc") && !n.Contains("apple") && !n.Contains("780m") && !n.Contains("680m");
            bool software = n.Contains("llvmpipe") || n.Contains("swiftshader") || n.Contains("microsoft basic") || n.Contains("lavapipe");
            if (software || ram < 6000 || cores <= 2 || SystemInfo.graphicsShaderLevel < 45 || vram < 1000) return Tier.Potato;
            if (SystemInfo.deviceType == DeviceType.Handheld) return Tier.Low;
            if (basicIntegrated) return ram < 7000 || cores <= 4 ? Tier.Potato : Tier.Low;
            if (integrated) return ram < 12000 ? Tier.Low : Tier.Medium;
            if (vram < 2500) return Tier.Low;
            if (vram >= 7500 && cores >= 8 && ram >= 16000) return Tier.Ultra;
            if (vram >= 3500) return Tier.High;
            return Tier.Medium;
        }

        static void Settings()
        {
            switch (tier)
            {
                case Tier.Potato: grassDist = 55; grassDensity = 0.25f; charDist = 45; lifeDist = 65; fogEnd = 520; msaa = 0; renderHeight = 720; break;
                case Tier.Low: grassDist = 85; grassDensity = 0.45f; charDist = 60; lifeDist = 90; fogEnd = 750; msaa = 0; renderHeight = 900; break;
                case Tier.Medium: grassDist = 130; grassDensity = 0.75f; charDist = 80; lifeDist = 120; fogEnd = 1100; msaa = 2; renderHeight = 0; break;
                case Tier.High: grassDist = 175; grassDensity = 1; charDist = 100; lifeDist = 150; fogEnd = 1500; msaa = 4; renderHeight = 0; break;
                default: grassDist = 220; grassDensity = 1.25f; charDist = 130; lifeDist = 190; fogEnd = 1700; msaa = 8; renderHeight = 0; break;
            }
        }

        // the most pixels a tier renders in fullscreen (0 = the display's own); the image is scaled up to fill the screen
        public static int renderHeight;
        static int nativeW, nativeH;

        static void ApplyResolution()
        {
            if (Application.isEditor) return;
            var mode = Screen.fullScreenMode;
            if (mode != FullScreenMode.FullScreenWindow && mode != FullScreenMode.ExclusiveFullScreen) return;   // windows keep their size
            if (nativeW == 0) { nativeW = Display.main.systemWidth; nativeH = Display.main.systemHeight; }
            if (nativeW <= 0 || nativeH <= 0) return;
            int h = renderHeight > 0 && nativeH > renderHeight ? renderHeight : nativeH;
            int w = Mathf.RoundToInt(nativeW * (h / (float)nativeH));
            if (Screen.width != w || Screen.height != h) Screen.SetResolution(w, h, mode);
        }

        // textures: largest size kept (the models' 1024 maps are halved on the low tiers) and compressed on load
        public static int MaxTexture => tier <= Tier.Low ? 512 : 2048;

        // put the tier into force: shadows, anti-aliasing, texture filtering, draw distances
        public static void Apply(Camera cam)
        {
            Settings();
            bool potato = tier == Tier.Potato, low = tier == Tier.Low;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = tier <= Tier.Low ? 60 : 120;
            QualitySettings.antiAliasing = msaa;
            QualitySettings.pixelLightCount = tier <= Tier.Low ? 0 : 1;
            QualitySettings.anisotropicFiltering = tier <= Tier.Low ? AnisotropicFiltering.Disable : AnisotropicFiltering.Enable;
            QualitySettings.globalTextureMipmapLimit = potato ? 1 : 0;
            // characters switch to their low-poly copies (the models' own _lod meshes) sooner on the low tiers
            QualitySettings.lodBias = potato ? 0.35f : low ? 0.6f : tier == Tier.Ultra ? 2 : 1.2f;
            QualitySettings.maximumLODLevel = 0;
            QualitySettings.shadows = potato ? ShadowQuality.Disable : low ? ShadowQuality.HardOnly : ShadowQuality.All;
            QualitySettings.shadowResolution = tier <= Tier.Low ? ShadowResolution.Low : tier == Tier.Medium ? ShadowResolution.Medium : tier == Tier.High ? ShadowResolution.High : ShadowResolution.VeryHigh;
            QualitySettings.shadowDistance = potato ? 0 : low ? 35 : tier == Tier.Medium ? 75 : tier == Tier.High ? 110 : 160;
            QualitySettings.shadowCascades = tier <= Tier.Low ? 1 : tier == Tier.Ultra ? 4 : 2;
            QualitySettings.shadowProjection = ShadowProjection.StableFit;
            QualitySettings.softParticles = false;
            QualitySettings.realtimeReflectionProbes = false;
            QualitySettings.billboardsFaceCameraPosition = false;
            QualitySettings.skinWeights = tier <= Tier.Low ? SkinWeights.TwoBones : SkinWeights.FourBones;
            QualitySettings.particleRaycastBudget = potato ? 16 : 256;
            RenderSettings.fogEndDistance = fogEnd;
            RenderSettings.fogStartDistance = Mathf.Min(110, fogEnd * 0.2f);
            // shader work that only pays off on a capable GPU: surface grain, cloud detail
            Shader.SetGlobalFloat("_AdDetail", tier <= Tier.Low ? 0 : 1);
            Shader.SetGlobalFloat("_AdCloudOctaves", potato ? 2 : low ? 3 : 5);
            ApplyResolution();
            if (cam)
            {
                cam.farClipPlane = fogEnd + 400;
                cam.allowMSAA = msaa > 0;
                cam.allowHDR = true;
                var post = cam.GetComponent<Post>();
                if (post) { post.bloom = bloom && tier > Tier.Low; post.halfRes = tier <= Tier.Medium; post.lite = potato; }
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
            if (choice >= 0 || tier == Tier.Potato) return null;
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
