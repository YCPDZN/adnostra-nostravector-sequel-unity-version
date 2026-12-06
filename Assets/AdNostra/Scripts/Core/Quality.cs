using UnityEngine;

namespace AdNostra
{
    // Graphics quality. Every tier, Ultra included, is built to run on a 4 GB laptop with basic integrated graphics:
    // the expensive things are gone everywhere (110k-triangle characters, uncompressed textures, 4K rendering,
    // multi-sample HDR, long soft-shadow cascades), and the tiers differ only in extras that stay cheap: how far you
    // see grass and people, shadows, bloom, surface grain, cloud detail and the size of the crowd.
    //
    // On first run it picks a tier from the hardware (Auto); while on Auto it watches the frame rate and steps down a
    // tier if frames run long. Every setting is kept in PlayerPrefs and can be changed in Settings.
    public static class Quality
    {
        public enum Tier { Low, Medium, High, Ultra }
        public static readonly string[] NAMES = { "Low", "Medium", "High", "Ultra" };

        public static int choice = -1;          // -1 Auto, else a Tier
        public static Tier tier = Tier.High;    // what's in force
        public static bool showFps, bloom = true, invertY;
        public static float music = 0.6f, sensitivity = 1, fov = 60;

        // what the world reads (set by Apply)
        public static float grassDist = 120, grassDensity = 0.7f, charDist = 80, lifeDist = 110, fogEnd = 1100;
        public static int msaa, renderHeight, crowd, bots, traffic, particles, maxTexture;

        public static string Device => SystemInfo.graphicsDeviceName + " · " + SystemInfo.graphicsMemorySize + " MB";

        public static void Load()
        {
            choice = Mathf.Clamp(PlayerPrefs.GetInt("adnostra.q.choice", -1), -1, (int)Tier.Ultra);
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

        // A guess from the hardware. Since every tier is light, this mostly decides how much of the extras to add:
        // software renderers and very weak machines get Low, most laptops High, dedicated graphics cards Ultra.
        public static Tier Detect()
        {
            string n = SystemInfo.graphicsDeviceName.ToLowerInvariant();
            if (WebClock.IsWeb) return DetectWeb(n);
            int vram = SystemInfo.graphicsMemorySize, ram = SystemInfo.systemMemorySize, cores = SystemInfo.processorCount;
            bool integrated = n.Contains("intel") || n.Contains("uhd") || n.Contains("iris") || n.Contains("radeon(tm) graphics") || n.Contains("vega") || n.Contains("adreno") || n.Contains("mali") || n.Contains("apple");
            bool software = n.Contains("llvmpipe") || n.Contains("swiftshader") || n.Contains("microsoft basic") || n.Contains("lavapipe");
            if (software || cores <= 2 || ram < 3500 || SystemInfo.graphicsShaderLevel < 35) return Tier.Low;
            if (ram < 6000 || SystemInfo.deviceType == DeviceType.Handheld) return Tier.Medium;
            if (integrated || vram < 3000) return Tier.High;
            return Tier.Ultra;
        }

        // In a browser, memory and VRAM aren't reported and the page shares the machine with everything else in the
        // browser, so the guess is more careful: phones Low, integrated graphics Medium, the rest High. Ultra (the
        // Legends' full sculpts) is left to the player, and the frame-rate monitor still steps down if it's slow.
        static Tier DetectWeb(string n)
        {
            bool software = n.Contains("llvmpipe") || n.Contains("swiftshader") || n.Contains("microsoft basic") || n.Contains("lavapipe");
            if (software || WebClock.IsMobileBrowser || SystemInfo.deviceType == DeviceType.Handheld) return Tier.Low;
            bool integrated = n.Contains("intel") || n.Contains("uhd") || n.Contains("iris") || n.Contains("radeon(tm) graphics") || n.Contains("vega") || n.Contains("apple") || n.Contains("adreno") || n.Contains("mali");
            return integrated ? Tier.Medium : Tier.High;
        }

        static void Settings()
        {
            switch (tier)
            {
                case Tier.Low:
                    grassDist = 55; grassDensity = 0.3f; charDist = 50; lifeDist = 70; fogEnd = 600;
                    renderHeight = 720; crowd = 20; bots = 6; traffic = 8; particles = 800; maxTexture = 512; break;
                case Tier.Medium:
                    grassDist = 90; grassDensity = 0.5f; charDist = 65; lifeDist = 90; fogEnd = 850;
                    renderHeight = 900; crowd = 32; bots = 8; traffic = 16; particles = 1500; maxTexture = 512; break;
                case Tier.High:
                    grassDist = 120; grassDensity = 0.7f; charDist = 80; lifeDist = 110; fogEnd = 1100;
                    renderHeight = 1080; crowd = 44; bots = 10; traffic = 24; particles = 2500; maxTexture = 1024; break;
                default:
                    grassDist = 150; grassDensity = 0.9f; charDist = 100; lifeDist = 140; fogEnd = 1400;
                    renderHeight = 1080; crowd = 56; bots = 12; traffic = 32; particles = 3500; maxTexture = 1024; break;
            }
            msaa = 0;   // with HDR, MSAA costs more than the whole frame on integrated graphics; the post pass sharpens instead
        }

        // In fullscreen, never render more than renderHeight lines (a 4K screen gets a 1080p image scaled up, which is
        // what keeps the frame cheap on a high-resolution laptop panel). Windows keep their size.
        static int nativeW, nativeH;

        static void ApplyResolution()
        {
            if (Application.isEditor || WebClock.IsWeb) return;   // in a browser the page sizes the canvas
            var mode = Screen.fullScreenMode;
            if (mode != FullScreenMode.FullScreenWindow && mode != FullScreenMode.ExclusiveFullScreen) return;
            if (nativeW == 0) { nativeW = Display.main.systemWidth; nativeH = Display.main.systemHeight; }
            if (nativeW <= 0 || nativeH <= 0) return;
            int h = renderHeight > 0 && nativeH > renderHeight ? renderHeight : nativeH;
            int w = Mathf.RoundToInt(nativeW * (h / (float)nativeH));
            if (Screen.width != w || Screen.height != h) Screen.SetResolution(w, h, mode);
        }

        // put the tier into force
        public static void Apply(Camera cam)
        {
            Settings();
            bool low = tier == Tier.Low, ultra = tier == Tier.Ultra;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = WebClock.IsWeb ? -1 : 60;   // browsers pace frames to the display themselves; a fixed rate there only adds stutter
            QualitySettings.antiAliasing = msaa;
            QualitySettings.pixelLightCount = 0;     // the sun is the only per-pixel light; the glows are emissive
            QualitySettings.anisotropicFiltering = low ? AnisotropicFiltering.Disable : AnisotropicFiltering.Enable;
            QualitySettings.globalTextureMipmapLimit = 0;
            // characters switch from their simplified model to the shipped low-poly copy at a distance
            QualitySettings.lodBias = low ? 0.5f : tier == Tier.Medium ? 0.7f : ultra ? 1.3f : 1;
            QualitySettings.maximumLODLevel = 0;
            // shadows: none on Low, one hard cascade on Medium, soft from High; short distances throughout
            QualitySettings.shadows = low ? ShadowQuality.Disable : tier == Tier.Medium ? ShadowQuality.HardOnly : ShadowQuality.All;
            QualitySettings.shadowResolution = ultra ? ShadowResolution.High : tier == Tier.High ? ShadowResolution.Medium : ShadowResolution.Low;
            QualitySettings.shadowDistance = low ? 0 : tier == Tier.Medium ? 35 : ultra ? 70 : 50;
            QualitySettings.shadowCascades = ultra ? 4 : tier == Tier.High ? 2 : 1;
            QualitySettings.shadowProjection = ShadowProjection.StableFit;
            QualitySettings.softParticles = false;
            QualitySettings.realtimeReflectionProbes = false;
            QualitySettings.skinWeights = ultra ? SkinWeights.FourBones : SkinWeights.TwoBones;
            QualitySettings.particleRaycastBudget = 64;
            RenderSettings.fogEndDistance = fogEnd;
            RenderSettings.fogStartDistance = Mathf.Min(110, fogEnd * 0.2f);
            // shader extras: surface grain from High, cloud detail by tier
            Shader.SetGlobalFloat("_AdDetail", tier >= Tier.High ? 1 : 0);
            Shader.SetGlobalFloat("_AdCloudOctaves", low ? 2 : tier == Tier.Medium ? 3 : ultra ? 5 : 4);
            Shader.SetGlobalFloat("_AdCloudShadow", low ? 0 : 1);   // cloud shadows over the land from Medium
            Shader.SetGlobalFloat("_AdGrassDist", grassDist);        // the grass shader sinks the blades into the ground at its edge
            ApplyResolution();
            if (cam)
            {
                cam.farClipPlane = fogEnd + 400;
                cam.allowMSAA = msaa > 0;
                cam.allowHDR = true;
                var post = cam.GetComponent<Post>();
                // bloom always at quarter resolution; Low uses the single-pass finish (no bloom or sharpen)
                if (post) { post.bloom = bloom && !low; post.halfRes = true; post.lite = low; post.shafts = tier >= Tier.High; }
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
