using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CultivationGame.Editor
{
    public static class AudioRoutingValidator
    {
        [MenuItem("Tools/Cultivation/Validate Audio Routing")]
        public static void Validate()
        {
            var issues = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project/Prefabs" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Check(AssetDatabase.LoadAssetAtPath<GameObject>(path), path, issues);
            }
            foreach (var info in EditorBuildSettings.scenes)
            {
                var scene = SceneManager.GetSceneByPath(info.path);
                bool preview = !scene.isLoaded;
                if (preview) scene = EditorSceneManager.OpenPreviewScene(info.path);
                try
                {
                    foreach (var root in scene.GetRootGameObjects()) Check(root, info.path, issues);
                }
                finally
                {
                    if (preview) EditorSceneManager.ClosePreviewScene(scene);
                }
            }
            if (issues.Count > 0) throw new System.InvalidOperationException(string.Join("\n", issues));
            Debug.Log("All scene and prefab audio sources have a mixer group.");
        }

        private static void Check(GameObject root, string path, List<string> issues)
        {
            if (!root) return;
            foreach (var source in root.GetComponentsInChildren<AudioSource>(true))
                if (!source.outputAudioMixerGroup) issues.Add(path + " / " + source.name);
        }
    }
}
