using System;
using System.Linq;
using CultivationGame.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace CultivationGame.Editor
{
    public static class ValleyAuthoring
    {
        public const string Main = "Assets/_Project/Scenes/Universe.unity";
        public const string Workshop = "Assets/_Project/Scenes/Universe_Workshop.unity";

        public static string LayerPath(string name) => $"Assets/_Project/Scenes/{name}.unity";

        [MenuItem("Tools/Cultivation/Open complete valley")]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before editing the valley.");

            var paths = UniverseLayers.Names.Select(LayerPath).Prepend(Main).ToArray();
            foreach (string path in paths)
                if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(path))
                    throw new InvalidOperationException("Missing valley scene " + path);

            var setup = EditorSceneManager.GetSceneManagerSetup();
            if (setup.Any(scene => !paths.Contains(scene.path)))
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(Main);
            }
            foreach (string path in paths)
                if (!SceneManager.GetSceneByPath(path).isLoaded)
                    EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(SceneManager.GetSceneByPath(Main));
        }

        public static void RequireUniverse()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != Main)
                throw new InvalidOperationException("Open Universe in Edit Mode before rebuilding the valley.");
        }

        public static Scene EnsureLayer(string path)
        {
            RequireUniverse();
            var scene = SceneManager.GetSceneByPath(path);
            if (!scene.isLoaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            return scene;
        }
    }
}
