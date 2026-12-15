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

namespace CultivationGame.Editor
{
    /// <summary>
    /// Builds the title screen scene and makes it the first scene in the build, so a player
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
            // Keep open edits rather than discarding them (no dialog: this also runs from the CLI).
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var open = SceneManager.GetSceneAt(i);
                if (open.isDirty && !string.IsNullOrEmpty(open.path)) EditorSceneManager.SaveScene(open);
            }
            string previous = SceneManager.GetActiveScene().path;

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

            EditorSceneManager.SaveScene(scene, ScenePath);

            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes.Where(s => s.path != ScenePath));
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();

            Debug.Log($"[TitleScreenSetup] Built {ScenePath} and placed it first in the build ({realms.Count} realms linked).");
            if (!string.IsNullOrEmpty(previous) && previous != ScenePath) EditorSceneManager.OpenScene(previous);
        }
    }
}
