using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AdNostra.EditorTools
{
    // First time the project opens: make Assets/Scenes/AdNostra.unity, add it to the build, open it, and switch the
    // project to linear colour (the lighting was tuned for it). After that, just press Play.
    [InitializeOnLoad]
    static class AdNostraSetup
    {
        const string SCENE = "Assets/Scenes/AdNostra.unity";
        const string DONE = "ProjectSettings/AdNostraSetupDone.txt";

        static AdNostraSetup()
        {
            EditorApplication.delayCall += () =>
            {
                // The lighting, materials and post-processing are tuned for linear colour. The first-time setup used to be
                // the only place this was set, so a project cloned with the setup marker already present stayed in Gamma.
                if (PlayerSettings.colorSpace != ColorSpace.Linear && !EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    PlayerSettings.colorSpace = ColorSpace.Linear;
                    Debug.Log("Ad-Nostra: switched the project to linear colour space.");
                }
                if (File.Exists(DONE) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
                Setup(true);
            };
        }

        [MenuItem("Ad-Nostra/Set up the main scene")]
        static void SetupMenu() { Setup(false); }

        static void Setup(bool first)
        {
            if (!File.Exists(SCENE))
            {
                Directory.CreateDirectory("Assets/Scenes");
                var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                var go = new GameObject("AD-NOSTRA");
                go.AddComponent<Game>();
                EditorSceneManager.SaveScene(scene, SCENE);
            }
            else if (!first || EditorSceneManager.GetActiveScene().path != SCENE)
            {
                if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(SCENE);
            }
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!list.Exists(s => s.path == SCENE)) { list.Insert(0, new EditorBuildSettingsScene(SCENE, true)); EditorBuildSettings.scenes = list.ToArray(); }
            if (first)
            {
                PlayerSettings.colorSpace = ColorSpace.Linear;
                PlayerSettings.productName = "AD-NOSTRA";
                PlayerSettings.companyName = "Ad-Nostra";
                File.WriteAllText(DONE, "Ad-Nostra first-time setup ran. Delete this file to run it again.\n");
                Debug.Log("Ad-Nostra: scene ready at " + SCENE + ". Press Play.");
            }
        }

        [MenuItem("Ad-Nostra/Delete saved Ascendant")]
        static void DeleteSave()
        {
            if (EditorUtility.DisplayDialog("Delete save", "Delete your saved Ascendant (PlayerPrefs)?", "Delete", "Cancel")) SaveData.Delete();
        }
    }
}
