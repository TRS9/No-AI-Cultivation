using System;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Systems;
using NUnit.Framework;
using UnityEngine;
using CultivationGame.Gameplay.Building;
using CultivationGame.Gameplay.Factory;
using CultivationGame.Simulation.Factory;

namespace CultivationGame.Tests
{
    public class MachineVariantTests
    {
        [TestCase(MachineType.Furnace, typeof(BaseMachine))]
        [TestCase(MachineType.Crusher, typeof(BaseMachine))]
        [TestCase(MachineType.Mixer, typeof(BaseMachine))]
        [TestCase(MachineType.Distiller, typeof(BaseMachine))]
        [TestCase(MachineType.Condenser, typeof(BaseMachine))]
        [TestCase(MachineType.PillPress, typeof(BaseMachine))]
        [TestCase(MachineType.Storage, typeof(StorageContainer))]
        [TestCase(MachineType.SpiritPipe, typeof(SpiritPipe))]
        [TestCase(MachineType.ResourceExtractor, typeof(ResourceExtractor))]
        [TestCase(MachineType.Splitter, typeof(Splitter))]
        [TestCase(MachineType.Merger, typeof(Merger))]
        [TestCase(MachineType.QiConduit, typeof(QiConduit))]
        [TestCase(MachineType.ItemBarrel, typeof(ItemBarrel))]
        public void VariantContainsOneBoundReceiverAndPreviewIsInert(MachineType type, Type componentType)
        {
            var data = UnityEditor.AssetDatabase.LoadAssetAtPath<MachineData>(
                $"Assets/_Project/Data/Machines/{type}.asset");
            Assert.That(data && data.prefab);
            var prefab = data.prefab;
            Assert.That(UnityEditor.PrefabUtility.GetPrefabAssetType(prefab), Is.EqualTo(UnityEditor.PrefabAssetType.Variant));
            Assert.That(prefab.GetComponents(componentType).Length, Is.EqualTo(1));
            Assert.That(prefab.GetComponent<IMachineConnectable>().MachineData, Is.SameAs(data));
            Assert.That(prefab.GetComponent<MachineBehaviour>(), Is.Not.Null);
            Assert.That(prefab.GetComponents<MachineGuid>().Length, Is.EqualTo(1));
            Assert.That(prefab.GetComponent<MachineGuid>().Guid, Is.Null.Or.Empty);
            if (type != MachineType.SpiritPipe)
                Assert.That(prefab.GetComponent<UnityEngine.AI.NavMeshObstacle>().carving, Is.True);
            var preview = PlacementGhost.Create(data, out var offset);
            try
            {
                Assert.That(offset, Is.EqualTo(0f).Within(.01f));
                Assert.IsEmpty(preview.GetComponentsInChildren<MachineBehaviour>(true));
                Assert.IsEmpty(preview.GetComponentsInChildren<MachineGuid>(true));
                Assert.IsEmpty(preview.GetComponentsInChildren<UnityEngine.AI.NavMeshObstacle>(true));
                Assert.IsEmpty(preview.GetComponentsInChildren<Collider>(true));
            }
            finally { UnityEngine.Object.DestroyImmediate(preview); }
        }
    }
}
