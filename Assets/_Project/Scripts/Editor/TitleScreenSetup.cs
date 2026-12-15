using System.Collections.Generic;
using System.Linq;
using CultivationGame.Data;
using CultivationGame.Systems;
using CultivationGame.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using CultivationGame.Gameplay.Audio;
using CultivationGame.Presentation.UI.Title;

namespace CultivationGame.Editor
{
    /// <summary>
    /// Rebuilds the title scene directly after Boot, so a player
    /// lands on the menu instead of directly in the world. Re-runnable: it regenerates the
    /// scene from the assets it references.
    /// </summary>
    public static class TitleScreenSetup
    {
        public const string ScenePath = "Assets/_Project/Scenes/TitleScreen.unity";
        private const string Uxml = "Assets/_Project/UI/Title/TitleScreen.uxml";
        private const string PanelSettingsPath = "Assets/UI Toolkit/PanelSettings.asset";
        private const string Backdrop = "Assets/_Project/Art/UI/Icons/Biomes/biome_celestial_peak.png";
        private const string Theme = "Assets/_Project/Audio/Music/SFX_TitleTheme.wav";
        private const string Click = "Assets/_Project/Audio/Clips/ui_click.asset";

        [MenuItem("Tools/Cultivation/Build Title Screen")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new System.InvalidOperationException("Stop Play Mode before rebuilding the title screen.");
            var previous = EditorSceneManager.GetSceneManagerSetup();
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new System.InvalidOperationException("Save your scene changes before rebuilding the title screen.");
            var scenes = BuildOrder(EditorBuildSettings.scenes);
            try { WriteScene(); }
            finally
            {
                if (previous.All(s => !string.IsNullOrEmpty(s.path))) EditorSceneManager.RestoreSceneManagerSetup(previous);
            }
            EditorBuildSettings.scenes = scenes;
        }

        public static EditorBuildSettingsScene[] BuildOrder(EditorBuildSettingsScene[] current)
        {
            const string boot = "Assets/_Project/Scenes/Boot.unity";
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(boot))
                throw new System.InvalidOperationException("Boot scene missing.");
            var scenes = new List<EditorBuildSettingsScene>
            {
                new(boot, true), new(ScenePath, true)
            };
            scenes.AddRange(current.Where(s => s.path != boot && s.path != ScenePath));
            return scenes.ToArray();
        }

        private static void WriteScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.cullingMask = 0;   // the whole screen is UI; render nothing behind it
            var cameraData = cameraGo.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = false;
            cameraData.stopNaN = true;

            var events = new GameObject("EventSystem");
            events.AddComponent<EventSystem>();
            events.AddComponent<InputSystemUIInputModule>();

            // The title owns the persistent AudioService, so music fades straight into the
            // game; the world scene's copy retires itself as a duplicate.
            var service = new GameObject("AudioService").AddComponent<AudioService>();
            var audioSettings = new SerializedObject(service);
            audioSettings.FindProperty("bank").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Soundscape>("Assets/_Project/Audio/Soundscape.asset");
            audioSettings.ApplyModifiedPropertiesWithoutUndo();

            var ui = new GameObject("TitleScreen");
            var document = ui.AddComponent<UIDocument>();
            document.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Uxml);
            var controller = ui.AddComponent<TitleScreenController>();

            var so = new SerializedObject(controller);
            so.FindProperty("backdrop").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(Backdrop);
            so.FindProperty("titleTheme").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(Theme);
            so.FindProperty("clickSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<SoundClip>(Click);
            var realms = AssetDatabase.FindAssets("t:RealmDefinition", new[] { "Assets/_Project/Data/Realms" })
                .Select(g => AssetDatabase.LoadAssetAtPath<RealmDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(r => r != null).OrderBy(r => r.realmIndex).ToList();
            var realmList = so.FindProperty("realms");
            realmList.arraySize = realms.Count;
            for (int i = 0; i < realms.Count; i++) realmList.GetArrayElementAtIndex(i).objectReferenceValue = realms[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new System.InvalidOperationException("Could not save title screen.");
            Debug.Log($"[TitleScreenSetup] Built {ScenePath} after Boot ({realms.Count} realms linked).");
        }
    }
}
