using System.Collections.Generic;
using System.Reflection;
using CultivationGame.Data;
using CultivationGame.Systems;
using NUnit.Framework;
using UnityEngine;
using CultivationGame.Gameplay.Building;
using CultivationGame.Gameplay.Factory;

namespace CultivationGame.Tests
{
    public class WorkshopGameplayTests
    {
        private readonly List<Object> created = new();
        private static readonly Vector3 Origin = new(4000, 4000, 4000);
        private T Keep<T>(T value) where T : Object { created.Add(value); return value; }
        private GameObject ObjectAt(string name, float z)
        {
            var go = Keep(new GameObject(name));
            go.transform.position = Origin + Vector3.forward * z;
            return go;
        }
        private static void Invoke(object component, string method) => component.GetType()
            .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(component, null);

        [TearDown]
        public void Cleanup()
        {
            for (int i = created.Count - 1; i >= 0; i--) Object.DestroyImmediate(created[i]);
            created.Clear();
        }

        [Test]
        public void PipeTriggerIsSelectableBehindAnUnrelatedTrigger()
        {
            ObjectAt("Interaction volume", 1).AddComponent<BoxCollider>().isTrigger = true;
            var pipe = ObjectAt("Open pipe", 3).AddComponent<SpiritPipe>();
            var child = new GameObject("Pipe pick collider");
            child.transform.SetParent(pipe.transform, false);
            child.AddComponent<BoxCollider>().isTrigger = true;
            Physics.SyncTransforms();
            Assert.That(PipeTargetPicker.TryPick(new Ray(Origin, Vector3.forward), ~0, null, out var hit, out var target), Is.True);
            Assert.That(target, Is.SameAs(pipe));
            Assert.That(hit.collider.gameObject, Is.SameAs(child));
        }

        [Test]
        public void SolidWallBlocksMachineSelection()
        {
            var wall = ObjectAt("Wall", 2).AddComponent<BoxCollider>();
            var machine = ObjectAt("Machine behind wall", 4).AddComponent<StorageContainer>();
            machine.gameObject.AddComponent<BoxCollider>();
            Physics.SyncTransforms();
            Assert.That(PipeTargetPicker.TryPick(new Ray(Origin, Vector3.forward), ~0, null, out var hit, out var target), Is.True);
            Assert.That(target, Is.Null);
            Assert.That(hit.collider, Is.SameAs(wall));
        }

        [Test]
        public void PlayerBodyDoesNotObstructThirdPersonPipeSelection()
        {
            var player = ObjectAt("Player body", 1);
            player.AddComponent<BoxCollider>();
            var source = ObjectAt("Default layer source", 3).AddComponent<StorageContainer>();
            source.gameObject.AddComponent<BoxCollider>();
            Physics.SyncTransforms();
            PipeTargetPicker.TryPick(new Ray(Origin, Vector3.forward), ~0, player.transform, out _, out var target);
            Assert.That(target, Is.SameAs(source));
        }

        private (StorageContainer source, BaseMachine dest, SpiritPipe pipe, ItemData ore, ItemData other) ProductionLine()
        {
            var ore = Keep(RecipeTestHelper.CreateItem("Ore"));
            var other = Keep(RecipeTestHelper.CreateItem("Herb"));
            var recipe = Keep(RecipeTestHelper.CreateRecipe("Smelt", new[] { new RecipeIngredient { item = ore, amount = 1 } },
                new[] { new RecipeIngredient { item = other, amount = 1 } }));
            var source = ObjectAt("Mixed storage", 2).AddComponent<StorageContainer>();
            Invoke(source, "Awake");
            var dest = ObjectAt("Recipe machine", 8).AddComponent<BaseMachine>();
            Invoke(dest, "Awake");
            dest.SetRecipe(recipe);
            source.OutputInventory.TryAdd(other, 5); // first stack is deliberately unsuitable
            source.OutputInventory.TryAdd(ore, 5);
            var pipe = ObjectAt("Pipe", 4).AddComponent<SpiritPipe>();
            pipe.Connect(source, dest);
            return (source, dest, pipe, ore, other);
        }

        [Test]
        public void MixedStorageFeedsOnlyIngredientsAndConservesOtherItems()
        {
            var line = ProductionLine();
            Invoke(line.pipe, "TransferItems");
            Assert.That(line.dest.InputInventory.HasItem(line.ore), Is.True);
            Assert.That(line.dest.InputInventory.HasItem(line.other), Is.False);
            Assert.That(line.source.OutputInventory.HasItem(line.other, 5), Is.True);
            Assert.That(line.source.StoredCount + line.dest.InputInventory.TotalCount(), Is.EqualTo(10));
        }

        [Test]
        public void MissingRecipeKeepsStockInSourceUntilRecipeIsSelected()
        {
            var line = ProductionLine();
            var recipe = line.dest.CurrentRecipe;
            line.dest.SetRecipe(null);
            Invoke(line.pipe, "TransferItems");
            Assert.That(line.source.StoredCount, Is.EqualTo(10));
            line.dest.SetRecipe(recipe);
            Invoke(line.pipe, "TransferItems");
            Assert.That(line.dest.InputInventory.HasItem(line.ore), Is.True);
        }

        [Test]
        public void LongChainRejectsUnwantedCargoBeforeItEntersTransit()
        {
            var line = ProductionLine();
            var downstream = ObjectAt("Second run", 6).AddComponent<SpiritPipe>();
            downstream.Connect(line.pipe, line.dest);
            line.pipe.Connect(line.source, downstream);
            Invoke(line.pipe, "TransferItems");
            Assert.That(downstream.Transit.HasItem(line.ore), Is.True);
            Assert.That(downstream.Transit.HasItem(line.other), Is.False);
            Invoke(downstream, "TransferItems");
            Assert.That(line.dest.InputInventory.HasItem(line.ore), Is.True);
            Assert.That(line.source.OutputInventory.HasItem(line.other, 5), Is.True);
        }

        [Test]
        public void PlentifulIngredientCannotCrowdOutMissingRecipeIngredient()
        {
            var line = ProductionLine();
            line.dest.CurrentRecipe.inputs.Add(new RecipeIngredient { item = line.other, amount = 2 });
            line.dest.InputInventory.TryAdd(line.ore, line.dest.InputInventory.MaxCapacity - 2);
            // Ore has space in the flat buffer, but those slots are needed for herb.
            Assert.That(line.dest.CanReceiveAutomatically(line.ore), Is.False);
            Invoke(line.pipe, "TransferItems");
            Invoke(line.pipe, "TransferItems");
            Assert.That(line.dest.InputInventory.HasItem(line.other, 2), Is.True);
            Assert.That(line.dest.InputInventory.TotalCount(), Is.EqualTo(line.dest.InputInventory.MaxCapacity));
        }

        [Test]
        public void FullDestinationRetainsStockAndReportsBlockedFlow()
        {
            var line = ProductionLine();
            line.dest.InputInventory.TryAdd(line.ore, line.dest.InputInventory.MaxCapacity);
            Invoke(line.pipe, "TransferItems");
            Assert.That(line.source.StoredCount, Is.EqualTo(10));
            Assert.That(line.pipe.InteractPrompt, Does.Contain("blocked"));
        }
    }
}
