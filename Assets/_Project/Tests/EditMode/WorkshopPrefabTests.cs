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
