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
    //
    // To play a build on this PC, open Builds/Web/index.html: browsers won't let a page opened from disk fetch its
    // files, but they do run its scripts, so every game file is also written as a script in Builds/Web/local
    // (WriteLocalPacks), and the page (index.html) loads each one as the game asks for it.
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
            // Unity can't build while the game is playing, or while scripts are still compiling
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                if (EditorUtility.DisplayDialog("Stop playing first", "The game is still running in Play mode. Stop it, then choose " + (run ? "Build and Run for Web" : "Build for Web") + " again.", "Stop Play mode", "Cancel"))
                    EditorApplication.isPlaying = false;
                return;
            }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorUtility.DisplayDialog("Still compiling", "Unity is still compiling the scripts. Wait for the spinner at the bottom right to stop, then build again.", "OK");
                return;
            }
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
                // the page's extra files (Unity copies the template folder too; this makes sure): what makes the game
                // installable and playable offline
                foreach (var f in new[] { "sw.js", "manifest.webmanifest", "icon-192.png", "icon-512.png", "apple-touch-icon.png" })
                {
                    var src = Path.Combine("Assets/WebGLTemplates/AdNostra", f);
                    if (File.Exists(src)) File.Copy(src, Path.Combine(OUT, f), true);
                }
                // the old double-click launcher isn't needed any more: index.html opens by itself
                foreach (var f in new[] { "Play Ad-Nostra.bat", "serve.ps1" }) { var old = Path.Combine(OUT, f); if (File.Exists(old)) File.Delete(old); }
                WriteLocalPacks();
                WriteOfflineList();
                Debug.Log($"Ad-Nostra: web build done in {s.totalTime.TotalMinutes:0.0} min, {s.totalSize / (1024f * 1024f):0} MB → {Path.GetFullPath(OUT)}. To play it on this PC, open index.html there.");
                if (!run) EditorUtility.RevealInFinder(Path.Combine(OUT, "index.html"));
            }
            else
            {
                if (s.result == BuildResult.Cancelled) Debug.LogWarning("Ad-Nostra: web build cancelled. Nothing is wrong with the game; choose Build for Web again when you're ready (a full web build takes several minutes).");
                else Debug.LogError($"Ad-Nostra: web build {s.result} with {s.totalErrors} error(s). See the Console above.");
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
                if (rel == "offline.json" || rel == "sw.js" || ext == ".bat" || ext == ".ps1" || rel.StartsWith("local/")) continue;   // (local/: only for playing from disk)
                var parts = rel.Split('/');
                for (int i = 0; i < parts.Length; i++) parts[i] = System.Uri.EscapeDataString(parts[i]);
                files.Add("\"" + string.Join("/", parts) + "\"");
            }
            files.Sort(System.StringComparer.Ordinal);
            string version = System.DateTime.UtcNow.ToString("yyyyMMddHHmmss");
            File.WriteAllText(Path.Combine(root, "offline.json"), "{\n  \"version\": \"" + version + "\",\n  \"files\": [\n    " + string.Join(",\n    ", files) + "\n  ]\n}\n");
        }

        // local/: every file the game fetches (the build's data, framework and code, and the models in StreamingAssets),
        // each written as a script that hands its bytes (base64) to the page: __adnPut("Build/Web.data.unityweb", "...").
        // local/local.js lists them. Opened from disk, index.html loads local.js, then each file's script when the game
        // first asks for that file (so they aren't all in memory at once). Online, the page fetches the files as
        // usual and never touches local/ (it can be left out of an upload).
        static void WriteLocalPacks()
        {
            var root = Path.GetFullPath(OUT);
            var dir = Path.Combine(root, "local");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            var entries = new System.Collections.Generic.List<string>();
            var files = new System.Collections.Generic.List<string>(Directory.GetFiles(root, "*", SearchOption.AllDirectories));
            files.Sort(System.StringComparer.Ordinal);
            int n = 0;
            try
            {
                foreach (var f in files)
                {
                    string rel = f.Substring(root.Length).TrimStart('/', '\\').Replace('\\', '/');
                    if (!(rel.StartsWith("Build/") || rel.StartsWith("StreamingAssets/"))) continue;
                    if (rel.EndsWith(".loader.js")) continue;   // the page loads Unity's loader as a script already
                    EditorUtility.DisplayProgressBar("Ad-Nostra", "Packing for playing from index.html: " + rel, n / (float)files.Count);
                    string js = "p" + n++ + ".js";
                    var bytes = File.ReadAllBytes(f);
                    using (var w = new StreamWriter(Path.Combine(dir, js), false, new System.Text.UTF8Encoding(false)))
                    {
                        w.Write("__adnPut(" + JsString(rel) + ",\"");
                        w.Write(System.Convert.ToBase64String(bytes));
                        w.Write("\");\n");
                    }
                    entries.Add("  " + JsString(rel) + ": { \"src\": \"local/" + js + "\", \"size\": " + bytes.Length + " }");
                }
            }
            finally { EditorUtility.ClearProgressBar(); }
            File.WriteAllText(Path.Combine(dir, "local.js"),
                "// AD-NOSTRA: the game's files, for playing from index.html opened from disk (written by Ad-Nostra → Build for Web)\n" +
                "window.__adnLocal = {\n" + string.Join(",\n", entries) + "\n};\n");
        }

        static string JsString(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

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
