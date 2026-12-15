using CultivationGame.Core;
using CultivationGame.Systems;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace CultivationGame.Editor
{
    /// <summary>Start the open valley through Boot, retaining the editor scene setup on stop.</summary>
    [InitializeOnLoad]
    internal static class ValleyPlayStart
    {
        private const string OwnsStartScene = "CultivationGame.OwnsValleyStart";
        private const string BootPath = "Assets/_Project/Scenes/Boot.unity";

        static ValleyPlayStart()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChange;
        }

        private static void OnPlayModeChange(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode || change == PlayModeStateChange.EnteredPlayMode)
            {
                if (!SessionState.GetBool(OwnsStartScene, false)) return;
                if (AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) == BootPath)
                    EditorSceneManager.playModeStartScene = null;
                SessionState.EraseBool(OwnsStartScene);
                if (change == PlayModeStateChange.EnteredEditMode)
                    SessionState.EraseBool(SceneLoader.ValleyStartKey);
                return;
            }

            if (change != PlayModeStateChange.ExitingEditMode || EditorSceneManager.playModeStartScene ||
                SceneManager.GetActiveScene().path != ValleyAuthoring.Main ||
                !string.IsNullOrEmpty(SessionState.GetString(SaveSystem.TestDirectoryKey, "")) ||
                SessionState.GetBool("CharacterPlaytest.SaveGuard", false) ||
                SessionState.GetBool("VerticalSlicePlaytest.SaveGuard", false)) return;

            var boot = AssetDatabase.LoadAssetAtPath<SceneAsset>(BootPath);
            if (!boot) return;
            SessionState.SetBool(OwnsStartScene, true);
            SessionState.SetBool(SceneLoader.ValleyStartKey, true);
            EditorSceneManager.playModeStartScene = boot;
        }
    }
}
