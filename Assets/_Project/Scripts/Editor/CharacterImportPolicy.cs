using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Presets;
using UnityEngine;

namespace CultivationGame.Editor
{
    /// <summary>Apply to new character deliveries only. Existing cloth rigs need CPU mesh access.</summary>
    public sealed class CharacterImportPolicy : AssetPostprocessor
    {
        public const string Root = "Assets/_Project/Art/Characters/";
        public const string BodyPreset = "Assets/_Project/Settings/CharacterBody.preset";
        public const string MotionPreset = "Assets/_Project/Settings/CharacterMotion.preset";
        private const string DefaultAvatarPath = Root + "StyleCast/Player.fbx";

        internal static bool IsBody(string path) => path.StartsWith(Root, System.StringComparison.Ordinal)
            && Path.GetFileName(path).StartsWith("SK_", System.StringComparison.OrdinalIgnoreCase);
        internal static bool IsMotion(string path) => path.StartsWith(Root + "Animations/", System.StringComparison.Ordinal)
            && !IsBody(path);

        private void OnPreprocessModel()
        {
            if (!assetPath.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase)) return;
            bool body = IsBody(assetPath);
            if (!body && !IsMotion(assetPath)) return;
            var model = (ModelImporter)assetImporter;
            if (model.importSettingsMissing)
            {
                var preset = AssetDatabase.LoadAssetAtPath<Preset>(body ? BodyPreset : MotionPreset);
                if (preset && preset.CanBeAppliedTo(model)) preset.ApplyTo(model);
            }
            model.animationType = ModelImporterAnimationType.Human;
            model.importCameras = false;
            model.importLights = false;
            model.importNormals = ModelImporterNormals.Import;
            model.isReadable = false;
            model.importBlendShapes = true;
            model.importAnimation = !body;
            if (body)
            {
                model.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                model.optimizeGameObjects = true;
            }
            else
            {
                model.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                if (!model.sourceAvatar)
                    model.sourceAvatar = AssetDatabase.LoadAssetAtPath<Avatar>(DefaultAvatarPath);
            }
        }

        private void OnPreprocessAnimation()
        {
            if (!IsMotion(assetPath)) return;
            var model = (ModelImporter)assetImporter;
            var clips = model.clipAnimations;
            if (clips.Length == 0) clips = model.defaultClipAnimations;
            foreach (var clip in clips)
            {
                string key = (assetPath + "/" + clip.name).ToLowerInvariant();
                bool loop = new[] { "idle", "walk", "jog", "run", "sprint", "loop" }.Any(key.Contains);
                clip.loopTime = clip.loopPose = loop;
                clip.lockRootHeightY = clip.lockRootPositionXZ = clip.lockRootRotation = true;
            }
            model.clipAnimations = clips;
        }

        private void OnPostprocessModel(GameObject model)
        {
            if (!IsBody(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            var names = importer.humanDescription.human
                .Where(h => h.humanName == "Head" || h.humanName == "LeftHand" || h.humanName == "RightHand")
                .Select(h => h.boneName).ToHashSet();
            var paths = model.GetComponentsInChildren<Transform>(true)
                .Where(t => names.Contains(t.name))
                .Select(t => AnimationUtility.CalculateTransformPath(t, model.transform));
            importer.extraExposedTransformPaths = importer.extraExposedTransformPaths.Union(paths).ToArray();
        }

        [MenuItem("Tools/Cultivation/Validate Character Avatars")]
        public static void Validate()
        {
            var issues = Inspect().ToArray();
            if (issues.Length > 0) Debug.LogError(string.Join("\n", issues));
            else Debug.Log("All required humanoid bones are mapped.");
        }

        public static IEnumerable<string> Inspect()
        {
            var assets = AssetDatabase.FindAssets("t:Model", new[] { Root.TrimEnd('/') });
            int found = 0;
            foreach (var guid in assets)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (!importer || importer.animationType != ModelImporterAnimationType.Human) continue;
                if (importer.avatarSetup == ModelImporterAvatarSetup.CopyFromOther)
                {
                    if (!importer.sourceAvatar || !importer.sourceAvatar.isValid || !importer.sourceAvatar.isHuman)
                        yield return path + " has no valid retargeting avatar.";
                    continue;
                }
                found++;
                var avatar = AssetDatabase.LoadAssetAtPath<Avatar>(path);
                if (!avatar || !avatar.isHuman || !avatar.isValid)
                {
                    yield return path + " is missing a valid humanoid avatar.";
                    continue;
                }
                var map = avatar.humanDescription.human;
                for (int i = 0; i < HumanTrait.BoneCount; i++)
                {
                    string bone = HumanTrait.BoneName[i];
                    if (HumanTrait.RequiredBone(i) && !map.Any(h => h.humanName == bone && !string.IsNullOrEmpty(h.boneName)))
                        yield return path + " is missing " + bone;
                }
            }
            if (found == 0) yield return "Character catalog contains no humanoids.";
        }
    }
}
