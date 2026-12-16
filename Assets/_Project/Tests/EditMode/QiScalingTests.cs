using System.Linq;
using CultivationGame.Core;
using CultivationGame.Data;
using NUnit.Framework;
using UnityEditor;

namespace CultivationGame.Tests
{
    /// <summary>
    /// Qi grows exponentially up the ladder (1 Qi/s base at Mortal, tens of thousands at Ascension), so every
    /// Qi price must be a multiple of a rate or a share of the pool. These tests hold the authored data to that.
    /// </summary>
    public class QiScalingTests
    {
        static T[] Assets<T>() where T : UnityEngine.Object => AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { "Assets/_Project" })
            .Select(g => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g))).Where(a => a != null).ToArray();

        static RealmDefinition[] Steps() => Assets<RealmDefinition>().OrderBy(x => x.realmIndex).ToArray();

        static RecipeData[] Playable() => Assets<RecipeData>().Where(r => r.IsValid && !r.hideFromPlayerMenu).ToArray();

        [Test]
        public void MachineDrawIsTheMachineRateTimesTheRecipeTier()
        {
            var machines = Assets<MachineData>();
            foreach (var recipe in Playable().Where(r => r.requiredMachine != MachineType.None))
            {
                var machine = machines.First(m => m.machineType == recipe.requiredMachine);
                double tier = recipe.requiredRealm != null ? recipe.requiredRealm.baseQiRate : 1;
                Assert.That(machine.QiDraw(recipe), Is.EqualTo(machine.qiConsumptionRate * tier).Within(1e-6), recipe.name);
            }
            // The same press costs more on a late recipe than on an early one, by the ratio of their tiers.
            var press = machines.Single(m => m.machineType == MachineType.PillPress);
            var early = Playable().Single(r => r.name == "PressIronMarrowPill");
            var late = Playable().Single(r => r.name == "PressOpenHeavenPill");
            Assert.Greater(press.QiDraw(late) / press.QiDraw(early), 1000);
        }

        [Test]
        public void EveryUnlockedTierCanBeRunAndGrowsThroughItsRealm()
        {
            var steps = Steps();
            var machines = Assets<MachineData>();
            double MaxDraw(RealmDefinition gate) => Playable()
                .Where(r => r.requiredMachine != MachineType.None && r.requiredRealm == gate)
                .Select(r => machines.First(m => m.machineType == r.requiredMachine).QiDraw(r))
                .DefaultIfEmpty(0).Max();
            foreach (var gate in steps)
            {
                double draw = MaxDraw(gate);
                if (draw <= 0) continue;
                var last = gate.LastStep;
                // With the realm's meridians open, the unlocking step runs at least one of its newest machines…
                Assert.GreaterOrEqual(gate.baseQiRate + gate.MeridianCap, draw, gate.name);
                // …and a new major realm's recipes can run two-wide by the time its bath is filled.
                bool firstStep = gate.realmIndex == 0 || steps[gate.realmIndex - 1].majorRealm != gate.majorRealm;
                if (firstStep && gate.realmIndex > 0)
                    Assert.GreaterOrEqual(last.baseQiRate + last.MeridianCap, 2 * draw, gate.name);
            }
        }

        [Test]
        public void HandCraftingCostsAShareOfTheTiersPool()
        {
            foreach (var recipe in Playable().Where(r => r.qiCost > 0))
            {
                var gate = recipe.requiredRealm != null ? recipe.requiredRealm : Steps()[0];
                Assert.That(recipe.ScaledQiCost, Is.EqualTo(recipe.qiCost * recipe.QiScale).Within(1e-9), recipe.name);
                Assert.LessOrEqual(recipe.ScaledQiCost, gate.qiThreshold * .1, recipe.name + " must be affordable at its tier");
            }
        }
    }
}
