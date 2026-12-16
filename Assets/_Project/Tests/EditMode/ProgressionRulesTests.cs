using System.Collections.Generic;
using System.Linq;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CultivationGame.Tests
{
    /// <summary>
    /// The decided progression rules from GAME_DESIGN: pipes open with Qi Refinement, sub-stages pay out
    /// building perks, each major realm has its own meridian pill, and the factory volume grows fast.
    /// </summary>
    public class ProgressionRulesTests
    {
        static T[] Assets<T>() where T : Object => AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { "Assets/_Project" })
            .Select(g => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g))).Where(a => a != null).ToArray();

        static RealmDefinition[] Steps() => Assets<RealmDefinition>().OrderBy(x => x.realmIndex).ToArray();

        static readonly List<Object> Created = new();
        static T Make<T>() where T : ScriptableObject { var o = ScriptableObject.CreateInstance<T>(); Created.Add(o); return o; }

        [TearDown]
        public void Cleanup()
        {
            foreach (var o in Created) if (o != null) Object.DestroyImmediate(o, true);
            Created.Clear();
        }

        [Test]
        public void TransportOpensWithQiRefinement_MortalCarriesByHand()
        {
            var steps = Steps();
            var machines = Assets<MachineData>();
            foreach (var type in new[] { MachineType.SpiritPipe, MachineType.Splitter, MachineType.Merger })
            {
                var m = machines.Single(x => x.machineType == type);
                Assert.That(m.IsUnlockedAt(steps[0]), Is.False, $"{type} must stay locked at Mortal");
                Assert.That(m.IsUnlockedAt(steps[1]), Is.True, $"{type} opens with Qi Refinement");
            }
            // The Mortal factory still has to be buildable without them.
            foreach (var type in new[] { MachineType.QiConduit, MachineType.ResourceExtractor, MachineType.Crusher,
                         MachineType.Furnace, MachineType.MedicineBath })
                Assert.That(machines.Single(x => x.machineType == type).IsUnlockedAt(steps[0]), Is.True, type.ToString());

            var open = Make<MachineData>();
            Assert.That(open.IsUnlockedAt(null), Is.True, "No requirement means open to everyone");
            open.requiredCultivationRealm = steps[1];
            Assert.That(open.IsUnlockedAt(null), Is.False);
        }

        [Test]
        public void SlicePipeObjectiveComesAfterTheBreakthrough()
        {
            var seq = AssetDatabase.LoadAssetAtPath<ObjectiveSequence>("Assets/_Project/Data/VerticalSliceObjectives.asset");
            int bath = seq.steps.FindIndex(s => s.condition == ObjectiveConditionType.Breakthrough);
            int pipes = seq.steps.FindIndex(s => s.condition == ObjectiveConditionType.MachinePlaced
                && s.machine != null && s.machine.machineType == MachineType.SpiritPipe);
            Assert.That(bath, Is.GreaterThanOrEqualTo(0));
            Assert.That(pipes, Is.GreaterThan(bath), "Pipes are asked for only once they are unlocked");
        }

        [Test]
        public void SubStagePerksGrowAlongTheLadder()
        {
            var steps = Steps();
            Assert.That(steps[0].perkMoveSpeed + steps[0].perkJumpHeight + steps[0].perkBuildReach + steps[0].perkPipeReach,
                Is.Zero, "Mortal starts without perks");
            for (int i = 1; i < steps.Length; i++)
            {
                var a = steps[i - 1]; var b = steps[i];
                Assert.That(b.perkMoveSpeed, Is.GreaterThan(a.perkMoveSpeed), b.name);
                Assert.That(b.perkJumpHeight, Is.GreaterThan(a.perkJumpHeight), b.name);
                Assert.That(b.perkBuildReach, Is.GreaterThan(a.perkBuildReach), b.name);
                Assert.That(b.perkPipeReach, Is.GreaterThan(a.perkPipeReach), b.name);
            }
            var top = steps[^1];
            Assert.That(top.perkMoveSpeed, Is.LessThanOrEqualTo(.5f), "Movement stays controllable at the top");
            Assert.That(top.perkJumpHeight, Is.LessThanOrEqualTo(.6f), "Jumps stay under the fall-damage safe height");
        }

        [Test]
        public void EveryMajorRealmHasItsOwnMeridianPill()
        {
            var steps = Steps();
            var pills = Assets<PillData>().Where(p => p.kind == PillKind.Meridian).ToArray();
            var recipes = Assets<RecipeData>().Where(r => !r.isAlternate).ToArray();
            foreach (var major in steps.Where(s => s.realmIndex > 0).Select(s => s.majorRealm).Distinct())
            {
                var tiered = pills.Where(p => p.meridianTier != null && p.meridianTier.majorRealm == major).ToArray();
                Assert.That(tiered.Length, Is.EqualTo(1), $"{major} needs exactly one meridian pill");
                var recipe = recipes.SingleOrDefault(r => r.outputs.Any(o => o.item == tiered[0]));
                Assert.That(recipe, Is.Not.Null, $"{tiered[0].name} needs a recipe");
                var first = steps.First(s => s.majorRealm == major);
                Assert.That(recipe.requiredRealm, Is.Not.Null);
                Assert.That(recipe.requiredRealm.realmIndex, Is.LessThanOrEqualTo(first.realmIndex),
                    $"{recipe.name} must be unlocked as soon as {major} begins");
            }
            Assert.That(pills.All(p => p.meridianTier != null), "Every meridian pill names its tier");
        }

        [Test]
        public void AMeridianPillStopsAtItsOwnTiersCap()
        {
            var steps = Steps();
            var go = new GameObject("meridian-test");
            try
            {
                var stats = go.AddComponent<PlayerStats>();
                var low = Assets<PillData>().Single(p => p.name == "MeridianPill");
                var foundation = steps.First(s => s.majorRealm == low.meridianTier.majorRealm + 1);
                stats.currentRealm = foundation;
                double reach = low.MeridianReach;
                Assert.That(reach, Is.LessThan(foundation.MeridianCap), "The Foundation cap is above the old pill's reach");
                for (int i = 0; i < 40; i++) stats.AddMeridian(low.meridianShare * reach, reach);
                Assert.That(stats.MeridianBonus, Is.EqualTo(reach).Within(1e-6), "An old pill can't fill a new realm's meridians");
                Assert.That(stats.AddMeridian(1, reach), Is.Zero);
                Assert.That(stats.AddMeridian(1), Is.EqualTo(1).Within(1e-9), "A pill without a lower reach still fills to the realm cap");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void ProductionPlanAddsUpTheWholeChain()
        {
            var ore = Make<RawMaterialData>(); ore.name = "ore";
            var dust = Make<RawMaterialData>(); dust.name = "dust";
            var ingot = Make<RawMaterialData>(); ingot.name = "ingot";
            var crush = Make<RecipeData>();
            crush.requiredMachine = MachineType.Crusher; crush.craftingDuration = 4;
            crush.inputs = new() { new RecipeIngredient { item = ore, amount = 2 } };
            crush.outputs = new() { new RecipeIngredient { item = dust, amount = 3 } };
            var smelt = Make<RecipeData>();
            smelt.requiredMachine = MachineType.Furnace; smelt.craftingDuration = 5;
            smelt.inputs = new() { new RecipeIngredient { item = dust, amount = 3 } };
            smelt.outputs = new() { new RecipeIngredient { item = ingot, amount = 1 } };
            var alternate = Make<RecipeData>();
            alternate.isAlternate = true; alternate.requiredMachine = MachineType.Furnace; alternate.craftingDuration = 1;
            alternate.inputs = new() { new RecipeIngredient { item = ore, amount = 1 } };
            alternate.outputs = new() { new RecipeIngredient { item = ingot, amount = 1 } };

            var plan = ProductionPlan.For(new[] { new RecipeIngredient { item = ingot, amount = 6 } },
                new[] { crush, smelt, alternate }, t => t == MachineType.Furnace ? 2f : 1f);
            Assert.That(plan.MachineSeconds[smelt], Is.EqualTo(6 * 5 / 2.0).Within(1e-9), "Six smelts at double speed");
            Assert.That(plan.MachineSeconds[crush], Is.EqualTo(6 * 4).Within(1e-9), "Six crushes for 18 dust");
            Assert.That(plan.MachineSeconds.ContainsKey(alternate), Is.False, "Alternates aren't the standard route");
            Assert.That(plan.RawMaterials[ore], Is.EqualTo(12).Within(1e-9));
            Assert.That(plan.TotalMachineSeconds, Is.EqualTo(39).Within(1e-9));
            Assert.That(plan.MachinesFor(10), Is.EqualTo(2 + 3));
        }

        [Test]
        public void BathVolumeOutgrowsASingleMachineFromTheSecondMajorRealm()
        {
            var recipes = Assets<RecipeData>();
            var speeds = Assets<MachineData>().GroupBy(m => m.machineType).ToDictionary(g => g.Key, g => g.First().processingSpeed);
            double previousSeconds = 0; int previousMachines = 0;
            foreach (var last in Steps().Where(s => s.realmIndex > 0 && s.IsLastStep && s.bathRequirements.Count > 0))
            {
                var plan = ProductionPlan.For(last.bathRequirements, recipes, t => speeds.TryGetValue(t, out var s) ? s : 1f, last);
                double hours = plan.TotalMachineSeconds / 3600;
                Assert.That(hours, Is.GreaterThanOrEqualTo(1.5), $"{last.name}: one machine should need hours ({hours:F1} h)");
                Assert.That(plan.TotalMachineSeconds, Is.GreaterThan(previousSeconds), $"{last.name}: volume grows per realm");
                Assert.That(plan.MachinesFor(15 * 60), Is.GreaterThan(previousMachines), $"{last.name}: the 15-minute line grows");
                previousSeconds = plan.TotalMachineSeconds; previousMachines = plan.MachinesFor(15 * 60);
            }
            Assert.That(previousMachines, Is.GreaterThan(0), "At least one bath list was measured");
        }

        [Test]
        public void EachMajorRealmTakesMorePillsByHandThanTheLast()
        {
            var steps = Steps();
            var cultivation = Assets<PillData>().Where(p => p.kind == PillKind.Cultivation && p.qiAmount > 0).ToArray();
            double previous = 0;
            foreach (var major in steps.Where(s => s.realmIndex > 0).Select(s => s.majorRealm).Distinct())
            {
                var first = steps.First(s => s.majorRealm == major);
                double ceiling = first.MajorCeiling;
                // The realm's own pill: the strongest one whose cap reaches this realm's ceiling.
                var pill = cultivation.Where(p => p.qiCap >= ceiling).OrderBy(p => p.qiCap).ThenByDescending(p => p.qiAmount).First();
                double count = (ceiling - first.qiThreshold) / pill.qiAmount;
                Assert.That(count, Is.InRange(20, 250), $"{major}: {count:F0} {pill.name}s to climb the sub-stages");
                Assert.That(count, Is.GreaterThan(previous), $"{major}: pill counts grow per realm");
                previous = count;
            }
        }

        [Test]
        public void SpiritFieldsFarmHerbsFromFoundation()
        {
            var steps = Steps();
            var field = Assets<MachineData>().Single(m => m.machineType == MachineType.SpiritField);
            var foundation = steps.First(s => s.majorRealm == MajorRealm.FoundationEstablishment);
            Assert.That(field.IsUnlockedAt(steps[foundation.realmIndex - 1]), Is.False);
            Assert.That(field.IsUnlockedAt(foundation), Is.True);
            Assert.That(field.prefab, Is.Not.Null);
            var plant = Assets<RecipeData>().Where(r => r.requiredMachine == MachineType.SpiritField).ToArray();
            Assert.That(plant.Select(r => r.outputs[0].item.name), Is.EquivalentTo(new[] { "SpiritHerb", "SpiritGrass" }));
            foreach (var r in plant)
            {
                var crop = r.outputs[0].item;
                int seed = r.inputs.Where(i => i.item == crop).Sum(i => i.amount);
                Assert.That(seed, Is.GreaterThan(0), $"{r.name} plants its own crop as seed");
                Assert.That(r.outputs[0].amount, Is.GreaterThan(seed), $"{r.name} must harvest more than it plants");
                Assert.That(r.inputs.Count, Is.LessThanOrEqualTo(field.inputSlots), r.name);
                Assert.That(r.requiredRealm, Is.SameAs(foundation), r.name);
            }
            // A self-seeding recipe only counts what it nets in a production plan.
            var herb = plant.Single(r => r.outputs[0].item.name == "SpiritHerb");
            var plan = ProductionPlan.For(new[] { new RecipeIngredient { item = herb.outputs[0].item, amount = 30 } }, new[] { herb });
            double crafts = 30.0 / (herb.outputs[0].amount - 1);
            Assert.That(plan.MachineSeconds[herb], Is.EqualTo(crafts * herb.craftingDuration).Within(1e-6));
            Assert.That(plan.RawMaterials.ContainsKey(herb.outputs[0].item), Is.False, "Seed comes from the harvest");
        }
    }
}
