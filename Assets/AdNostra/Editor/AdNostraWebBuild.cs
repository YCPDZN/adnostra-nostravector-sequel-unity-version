using System.IO;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AdNostra.EditorTools
{
    // One-click browser build (computers, phones and tablets): menu Ad-Nostra → Build for Web.
    // Puts the project on the plain Web platform, applies player settings that suit this game in a browser, adds the
    // main scene to the build and writes a release build to Builds/Web (next to Assets). "Build and Run" also starts
    // Unity's local web server and opens the game in your browser.
    static class AdNostraWebBuild
    {
        const string SCENE = "Assets/Scenes/AdNostra.unity";
        const string OUT = "Builds/Web";

        [MenuItem("Ad-Nostra/Build for Web", priority = 100)]
        static void BuildMenu() => Build(false);

        [MenuItem("Ad-Nostra/Build and Run for Web", priority = 101)]
        static void BuildRunMenu() => Build(true);

        [MenuItem("Ad-Nostra/Apply Web player settings", priority = 102)]
        static void ApplyMenu() { ApplySettings(); Debug.Log("Ad-Nostra: Web player settings applied."); }

        static void Build(bool run)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
            {
                EditorUtility.DisplayDialog("Web Build Support is not installed",
                    "Add the Web Build Support module to this editor in Unity Hub (Installs → the gear next to your Unity 6 editor → Add modules → Web Build Support), then try again.", "OK");
                return;
            }
            if (!File.Exists(SCENE))
            {
                EditorUtility.DisplayDialog("Main scene missing", "Run Ad-Nostra → Set up the main scene first, then build again.", "OK");
                return;
            }
            if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            // The Development build profiles in Assets/Settings carry their own player settings. Build from the plain
            // Web platform instead, so the release settings below are the ones used.
            try { if (BuildProfile.GetActiveBuildProfile() != null) BuildProfile.SetActiveBuildProfile(null); }
            catch (System.Exception e) { Debug.LogWarning("Ad-Nostra: could not switch off the active build profile (" + e.Message + "). If the build comes out as a Development build, pick the plain Web platform in File → Build Profiles."); }

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL &&
                !EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL))
            {
                EditorUtility.DisplayDialog("Could not switch to Web", "Unity could not switch the project to the Web platform. See the Console for details.", "OK");
                return;
            }

            ApplySettings();

            Directory.CreateDirectory(OUT);
            var options = new BuildPlayerOptions
            {
                scenes = new[] { SCENE },
                locationPathName = OUT,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = run ? BuildOptions.AutoRunPlayer : BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            if (s.result == BuildResult.Succeeded)
            {
                // the page's extra files (Unity copies the template folder too; this makes sure): the double-click
                // launcher for this PC, and what makes the game installable and playable offline
                foreach (var f in new[] { "Play Ad-Nostra.bat", "serve.ps1", "sw.js", "manifest.webmanifest", "icon-192.png", "icon-512.png", "apple-touch-icon.png" })
                {
                    var src = Path.Combine("Assets/WebGLTemplates/AdNostra", f);
                    if (File.Exists(src)) File.Copy(src, Path.Combine(OUT, f), true);
                }
                WriteOfflineList();
                Debug.Log($"Ad-Nostra: web build done in {s.totalTime.TotalMinutes:0.0} min, {s.totalSize / (1024f * 1024f):0} MB → {Path.GetFullPath(OUT)}. To play it on this PC, double-click \"Play Ad-Nostra.bat\" there.");
                if (!run) EditorUtility.RevealInFinder(Path.Combine(OUT, "Play Ad-Nostra.bat"));
            }
            else
            {
                Debug.LogError($"Ad-Nostra: web build {s.result} with {s.totalErrors} error(s). See the Console above.");
            }
        }

        // offline.json: this build's version and every file the game needs, so the page's service worker (sw.js) can
        // save them all for offline play, and replace them when a new build goes up
        static void WriteOfflineList()
        {
            var root = Path.GetFullPath(OUT);
            var files = new System.Collections.Generic.List<string>();
            foreach (var f in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
            {
                string rel = f.Substring(root.Length).TrimStart('/', '\\').Replace('\\', '/');
                string ext = Path.GetExtension(rel).ToLowerInvariant();
                if (rel == "offline.json" || rel == "sw.js" || ext == ".bat" || ext == ".ps1") continue;
                var parts = rel.Split('/');
                for (int i = 0; i < parts.Length; i++) parts[i] = System.Uri.EscapeDataString(parts[i]);
                files.Add("\"" + string.Join("/", parts) + "\"");
            }
            files.Sort(System.StringComparer.Ordinal);
            string version = System.DateTime.UtcNow.ToString("yyyyMMddHHmmss");
            File.WriteAllText(Path.Combine(root, "offline.json"), "{\n  \"version\": \"" + version + "\",\n  \"files\": [\n    " + string.Join(",\n    ", files) + "\n  ]\n}\n");
        }

        static void ApplySettings()
        {
            // the lighting is tuned for linear colour (WebGL 2 supports it)
            PlayerSettings.colorSpace = ColorSpace.Linear;

            // Gzip with a decompression fallback works on any web host (itch.io, GitHub Pages, Netlify, a plain
            // server) without setting special Content-Encoding headers.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.nameFilesAsHashes = false;

            // the page's service worker (sw.js) keeps every file for offline play, so Unity's own cache would only
            // store the game a second time
            PlayerSettings.WebGL.dataCaching = false;

            // The 18 character models are decoded, simplified and compressed in memory at start-up, so give the page
            // room to grow (4 GB is the WebAssembly limit; the browser only takes what's used).
            PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Geometric;
            PlayerSettings.WebGL.maximumMemorySize = 4096;

            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.powerPreference = WebGLPowerPreference.HighPerformance;   // ask laptops for the discrete GPU

            // our page (Assets/WebGLTemplates/AdNostra): full window, phone-friendly (no zoom, fullscreen on first tap,
            // landscape, "turn your device" in portrait) and a cap on render resolution
            if (File.Exists("Assets/WebGLTemplates/AdNostra/index.html")) PlayerSettings.WebGL.template = "PROJECT:AdNostra";

            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;
            PlayerSettings.productName = "AD-NOSTRA";

            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!list.Exists(x => x.path == SCENE)) { list.Insert(0, new EditorBuildSettingsScene(SCENE, true)); EditorBuildSettings.scenes = list.ToArray(); }
        }
    }
}
