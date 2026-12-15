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
