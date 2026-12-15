using System.Collections.Generic;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Systems;
using NUnit.Framework;
using UnityEngine;
using CultivationGame.Simulation;
using CultivationGame.Simulation.Factory;

namespace CultivationGame.Tests
{
    public class FactoryWorldTests
    {
        private readonly List<Object> owned = new();
        private T Keep<T>(T asset) where T : Object { owned.Add(asset); return asset; }
        private MachineData Machine(MachineType type)
        {
            var def = Keep(ScriptableObject.CreateInstance<MachineData>());
            def.machineType = type;
            def.processingSpeed = 1;
            return def;
        }

        [TearDown]
        public void Cleanup()
        {
            foreach (var obj in owned) Object.DestroyImmediate(obj);
            owned.Clear();
        }

        [Test]
        public void LastOreFitsIntoTheLastFreeSlotEvenWithALargerExtractionBatch()
        {
            var site = new FactorySite();
            var ore = Keep(RecipeTestHelper.CreateItem("Ore"));
            var output = new MachineInventory(2);
            output.TryAdd(ore, 1);
            var deposit = new OreVeinSaveEntry { remainingYield = 1 };
            var drill = new BuildingSaveEntry
            {
                guid = "last-ore",
                factory = new FactoryProfile { interval = .1f, amount = 5 }
            };
            site.Add(drill, Machine(MachineType.ResourceExtractor), null, output, resource: ore, deposit: deposit);
            site.Advance(1, 0, null);
            Assert.AreEqual(0, deposit.remainingYield);
            Assert.AreEqual(2, output.TotalCount());
            Assert.AreEqual(0, ExtractionModel.Available(-1, false, 1));
            Assert.AreEqual(5, ExtractionModel.Available(5, true, 0));
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(240)]
        public void HourOfOreProcessingMatchesSingleAdvance(int fps)
        {
            var ore = Keep(RecipeTestHelper.CreateItem("Ore"));
            var pill = Keep(RecipeTestHelper.CreateItem("Pill"));
            var recipe = Keep(RecipeTestHelper.CreateRecipe("Test",
                new[] { new RecipeIngredient { item = ore, amount = 2 } },
                new[] { new RecipeIngredient { item = pill, amount = 1 } }, MachineType.PillPress, 1));
            var drill = Machine(MachineType.ResourceExtractor);
            var pipe = Machine(MachineType.SpiritPipe);
            var press = Machine(MachineType.PillPress);
            press.qiConsumptionRate = 2;
            BuildingSaveEntry Place(string id) => new()
            {
                sceneKey = "Grotto", guid = id,
                factory = new FactoryProfile { amount = 1, connected = true, interval = .5f }
            };
            (int, int, double) Run(bool single)
            {
                var deposit = new OreVeinSaveEntry { remainingYield = 9000 };
                var site = new FactorySite();
                var input = new MachineInventory(50);
                var output = new MachineInventory(5000);
                var transit = new MachineInventory(8);
                var processor = new Processor(press, recipe, input, output);
                site.Add(Place("drill"), drill, null, new MachineInventory(50), resource: ore, deposit: deposit);
                site.Add(Place("pipe"), pipe, transit, transit);
                site.Add(Place("press"), press, input, output, processor);
                site.Connect(new PipeConnectionSaveEntry { pipeGuid = "pipe", sourceGuid = "drill", destGuid = "press" }, ore);
                double spent = 0;
                int count = single ? 1 : fps * 3600;
                for (int i = 0; i < count; i++) spent += site.Advance(3600d / count, 100000, null);
                return (deposit.remainingYield, output.TotalCount(), System.Math.Round(spent, 4));
            }
            var expected = Run(true);
            Assert.AreEqual(1800, expected.Item1);
            Assert.AreEqual(3599, expected.Item2);
            Assert.AreEqual(7198.2, expected.Item3, .001);
            Assert.AreEqual(expected, Run(false));
        }

        [Test]
        public void UnloadedDepositRespectsRegrowthAndReportsExhaustionOnce()
        {
            var site = new FactorySite();
            var ore = Keep(RecipeTestHelper.CreateItem("Ore"));
            var output = new MachineInventory(10);
            var deposit = new OreVeinSaveEntry { veinId = "limited", remainingYield = 1 };
            var drill = new BuildingSaveEntry
            {
                guid = "drill",
                factory = new FactoryProfile { interval = .1f, amount = 1, renewableYield = 3, respawnSeconds = .5f }
            };
            var events = new List<string>();
            site.DepositExhausted += events.Add;
            site.Add(drill, Machine(MachineType.ResourceExtractor), null, output, resource: ore, deposit: deposit);
            site.Advance(.5, 0, null);
            Assert.AreEqual(0, deposit.remainingYield);
            Assert.AreEqual(1, output.TotalCount());
            site.Advance(.1, 0, null);
            Assert.AreEqual(2, deposit.remainingYield);
            Assert.AreEqual(2, output.TotalCount());
            CollectionAssert.AreEqual(new[] { "limited" }, events);
        }

        [Test]
        public void RemoteSiteSavesPaidBatchAndNeverSpendsMoreThanItsBudget()
        {
            var item = Keep(RecipeTestHelper.CreateItem("Raw"));
            var product = Keep(RecipeTestHelper.CreateItem("Smelted"));
            var recipe = Keep(RecipeTestHelper.CreateRecipe("Smelt",
                new[] { new RecipeIngredient { item = item, amount = 1 } },
                new[] { new RecipeIngredient { item = product, amount = 1 } }));
            recipe.name = "Smelt";
            var data = Machine(MachineType.Furnace);
            data.qiConsumptionRate = 5;
            var input = new MachineInventory(5);
            var output = new MachineInventory(5);
            input.TryAdd(item);
            var profile = new FactoryProfile { connected = true };
            var model = new Processor(data, recipe, input, output);
            var site = new FactorySite();
            site.Add(new BuildingSaveEntry { guid = "m", factory = profile }, data, input, output, model);
            var world = new FactoryWorld();
            world.Include("Universe", site);
            Assert.AreEqual(.25, world.Tick(.25, null), .00001);
            Assert.AreEqual(0, world.Tick(0, null));
            Assert.AreEqual(0, input.TotalCount());
            var records = new List<MachineInventorySaveEntry>();
            world.Flush(records);
            world.Flush(records);
            Assert.AreEqual(1, records.Count);
            Assert.AreEqual(recipe.RecipeId, records[0].processingRecipeId);
            Assert.AreEqual(.05, records[0].processingTimer, .00001);
            world.Clear();
            Assert.AreEqual(0, world.Tick(100, null));
        }
    }
}
