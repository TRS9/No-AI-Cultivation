using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CultivationGame.Core;
using CultivationGame.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CultivationGame.Tests
{
    public sealed class ValleyAssetTests
    {
        [Test]
        public void TitleRebuildKeepsBootFirstAndDoesNotDropOtherScenes()
        {
            var current = EditorBuildSettings.scenes;
            var order = TitleScreenSetup.BuildOrder(current.Reverse().ToArray());
            Assert.AreEqual("Assets/_Project/Scenes/Boot.unity", order[0].path);
            Assert.AreEqual(TitleScreenSetup.ScenePath, order[1].path);
            Assert.IsTrue(order[0].enabled && order[1].enabled);
            CollectionAssert.AreEqual(current.Take(2).Select(s => s.path), order.Take(2).Select(s => s.path));
            CollectionAssert.AreEqual(current.Skip(2).Reverse().Select(s => (s.path, s.enabled)),
                order.Skip(2).Select(s => (s.path, s.enabled)));
        }

        [Test]
        public void AllValleyScenesShipOnceAndStayWithinTheAuthoringBudget()
        {
            var paths = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            foreach (var path in UniverseLayers.Names.Select(ValleyAuthoring.LayerPath).Prepend(ValleyAuthoring.Main))
            {
                Assert.AreEqual(1, paths.Count(p => p == path), path);
                Assert.IsTrue(AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null, path);
                Assert.Less(new FileInfo(path).Length, 2000000L, path);
            }
        }

        [Test]
        public void WorkshopOwnsTheOnlyTraversalCourse()
        {
            int courses = 0;
            foreach (var path in UniverseLayers.Names.Select(ValleyAuthoring.LayerPath).Prepend(ValleyAuthoring.Main))
            {
                var preview = EditorSceneManager.OpenPreviewScene(path);
                try
                {
                    foreach (var root in preview.GetRootGameObjects())
                    {
                        if (root.name != "TraversalCourse") continue;
                        Assert.AreEqual(ValleyAuthoring.Workshop, path);
                        courses++;
                    }
                }
                finally { EditorSceneManager.ClosePreviewScene(preview); }
            }
            Assert.AreEqual(1, courses);
        }

        [Test]
        public void ShadersCompileAndSupportTheSrpBatcher()
        {
            var check = typeof(ShaderUtil).GetMethod("GetSRPBatcherCompatibilityCode",
                BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static, null,
                new[] { typeof(Shader), typeof(int) }, null);
            Assert.NotNull(check, "Check the ShaderUtil API after upgrading Unity.");
            var shaders = Directory.GetFiles("Assets/_Project/Art/Shaders", "*", SearchOption.AllDirectories)
                .Where(p => p.EndsWith(".shader") || p.EndsWith(".shadergraph")).ToArray();
            Assert.IsNotEmpty(shaders);
            foreach (string file in shaders)
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(file.Replace('\\', '/'));
                Assert.IsTrue(shader != null, file);
                // A cold Shader Graph reports "Not initialized" until a pass is compiled.
                if ((int)check.Invoke(null, new object[] { shader, 0 }) == 1)
                {
                    var material = new Material(shader);
                    try { ShaderUtil.CompilePass(material, 0, true); }
                    finally { Object.DestroyImmediate(material); }
                }
                Assert.IsFalse(ShaderUtil.ShaderHasError(shader), file);
                Assert.AreEqual(0, (int)check.Invoke(null, new object[] { shader, 0 }), file);
            }
        }

        [TestCase("Materials")]
        [TestCase("Environment/RealmVisuals")]
        public void WorldMaterialsFollowFolderConvention(string folder)
        {
            var files = Directory.GetFiles($"Assets/_Project/Art/{folder}", "*.mat", SearchOption.AllDirectories);
            Assert.IsNotEmpty(files);
            foreach (var path in files)
            {
                string name = Path.GetFileNameWithoutExtension(path);
                if (name is "GuardArmor" or "GuardEyes" or "GuardSkin" or "GuardCloth") continue;
                StringAssert.IsMatch("^M_[A-Z][A-Za-z0-9]*$", name, path);
            }
        }

        [Test]
        public void ProjectPrefabsHaveNoMissingScriptsOrBrokenReferences()
        {
            var issues = new List<string>();
            var paths = AssetDatabase.GetAllAssetPaths()
                .Where(p => p.StartsWith("Assets/_Project/") && p.EndsWith(".prefab")).ToArray();
            Assert.IsNotEmpty(paths);
            foreach (string path in paths)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsTrue(prefab != null, path);
                foreach (var component in prefab.GetComponentsInChildren<Component>(true))
                {
                    if (!component) { issues.Add(path + " missing component"); continue; }
                    if (component is Transform) continue;
                    using var serialized = new SerializedObject(component);
                    using var field = serialized.GetIterator();
                    while (field.Next(true))
                    {
                        if (field.propertyType != SerializedPropertyType.ObjectReference) continue;
                        if (!field.objectReferenceValue && field.objectReferenceInstanceIDValue != 0)
                            issues.Add($"{path} {component.name} {field.propertyPath}");
                    }
                }
            }
            Assert.IsEmpty(issues, string.Join("\n", issues));
        }
    }
}
