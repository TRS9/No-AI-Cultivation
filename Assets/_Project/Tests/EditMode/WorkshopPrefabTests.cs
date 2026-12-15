using CultivationGame.Editor;
using NUnit.Framework;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Systems;
using UnityEditor;
using UnityEngine;

namespace CultivationGame.Tests
{
    public sealed class WorkshopPrefabTests
    {
        [Test]
        public void MachineVariantsRetainTheirBodyAtDistance()
        {
            int count = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:MachineData", new[] { "Assets/_Project/Data/Machines" }))
            {
                var data = AssetDatabase.LoadAssetAtPath<MachineData>(AssetDatabase.GUIDToAssetPath(guid));
                if (!data.prefab) continue;
                var group = data.prefab.transform.Find("Visual").GetComponent<LODGroup>();
                Assert.IsNotNull(group, data.name);
                var lods = group.GetLODs();
                Assert.AreEqual(3, lods.Length, data.name);
                Assert.Greater(lods[0].renderers.Length, lods[2].renderers.Length);
                int budget = data.machineType == MachineType.Crusher ? 6 : 4;
                Assert.LessOrEqual(lods[0].renderers.Length, budget, data.name);
                foreach (var renderer in lods[0].renderers)
                {
                    Assert.IsTrue(renderer.enabled, renderer.name);
                    if (!renderer.name.StartsWith("WorkshopBody")) continue;
                    var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                    Assert.IsNotNull(mesh);
                    Assert.Greater(mesh.vertexCount, 0);
                    Assert.AreEqual(mesh.subMeshCount, renderer.sharedMaterials.Length, data.name);
                    if (AssetDatabase.GetAssetPath(mesh).StartsWith("Assets/_Project/Art/WorkshopBakes/"))
                    {
                        Assert.AreEqual(1, mesh.subMeshCount, data.name);
                        Assert.AreEqual(4, mesh.GetVertexAttributeDimension(UnityEngine.Rendering.VertexAttribute.TexCoord0));
                        Assert.AreEqual(4, mesh.GetVertexAttributeDimension(UnityEngine.Rendering.VertexAttribute.TexCoord2));
                        Assert.AreEqual(4, mesh.GetVertexAttributeDimension(UnityEngine.Rendering.VertexAttribute.TexCoord3));
                        Assert.AreEqual(mesh.vertexCount, mesh.colors.Length);
                    }
                    Assert.IsFalse(System.Array.Exists(renderer.sharedMaterials, m => !m), data.name);
                }
                Assert.Greater(lods[2].renderers.Length, 0);
                foreach (var lod in lods)
                    foreach (var renderer in lod.renderers) Assert.IsNotNull(renderer, data.name);
                count++;
            }
            Assert.AreEqual(13, count);
        }

        [TestCase(MachineType.Furnace)]
        [TestCase(MachineType.Crusher)]
        [TestCase(MachineType.Mixer)]
        [TestCase(MachineType.Distiller)]
        [TestCase(MachineType.Condenser)]
        [TestCase(MachineType.PillPress)]
        public void ProductionMachinesHaveAnAuthoredWorkEffectAndMechanism(MachineType type)
        {
            var data = AssetDatabase.LoadAssetAtPath<MachineData>($"Assets/_Project/Data/Machines/{type}.asset");
            var view = data.prefab.GetComponent<MachineView>();
            Assert.IsNotNull(view);
            var serialized = new SerializedObject(view);
            var library = serialized.FindProperty("library").objectReferenceValue as VfxLibrary;
            Assert.IsNotNull(library);
            var effect = library.WorkEffect(type);
            Assert.IsNotNull(effect);
            var particles = effect.GetComponent<ParticleSystem>();
            Assert.IsTrue(particles && particles.main.loop && !particles.main.playOnAwake);
            Assert.IsNotNull(effect.GetComponent<ParticleSystemRenderer>().sharedMaterial);
            Assert.IsNotNull(view.GetComponentInChildren<MachineMechanism>());
        }

        [Test]
        public void EveryCatalogMachineHasSeparateScaledPhysicsAndInteractionVolumes()
        {
            CollectionAssert.IsEmpty(MachinePrefabValidator.Inspect());
        }
    }
}
