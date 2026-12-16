using System;
using System.Linq;
using System.Collections.Generic;
using CultivationGame.Data;
using CultivationGame.Core;
using CultivationGame.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CultivationGame.Tests
{
    public class CultivationEconomyTests
    {
        static T[] Assets<T>() where T:UnityEngine.Object => AssetDatabase.FindAssets("t:"+typeof(T).Name,new[]{"Assets/_Project"})
            .Select(g=>AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g))).Where(a=>a!=null).ToArray();

        [Test]
        public void RealmLadderIsContinuousWithOneCeilingPerMajor()
        {
            var steps = Assets<RealmDefinition>().OrderBy(x => x.realmIndex).ToArray();
            Assert.AreEqual(25, steps.Length);
            CollectionAssert.AreEqual(new[]
            {
                MajorRealm.Mortal, MajorRealm.QiRefinement, MajorRealm.FoundationEstablishment, MajorRealm.GoldenCore,
                MajorRealm.NascentSoul, MajorRealm.SoulTransformation, MajorRealm.Ascension
            }, steps.Select(x => x.majorRealm).Distinct());
            for (int i = 0; i < steps.Length; i++)
            {
                var r = steps[i];
                var next = steps.ElementAtOrDefault(i + 1);
                Assert.AreEqual(i, r.realmIndex, r.name);
                Assert.AreEqual((MajorRealm)((i + 3) / 4), r.majorRealm, r.name);
                Assert.AreEqual(i == 0 ? 0 : (i - 1) % 4 + 1, r.subStage, r.name);
                Assert.AreSame(next, r.nextRealm, r.name);
                Assert.IsTrue(double.IsFinite(r.qiThreshold) && r.qiThreshold > 0, r.name);
                if (next) Assert.Greater(next.qiThreshold, r.qiThreshold, r.name);
                Assert.That(r.baseQiRate / r.qiThreshold, Is.EqualTo(.01).Within(1e-8), r.name);
                if (next && next.majorRealm == r.majorRealm) Assert.AreEqual(0, r.qiCeiling, r.name);
                else
                {
                    Assert.IsTrue(double.IsFinite(r.qiCeiling) && r.qiCeiling > r.qiThreshold, r.name);
                    if (next) Assert.AreEqual(next.qiThreshold, r.qiCeiling, r.name);
                }
            }
        }

        [Test]
        public void EachMajorRealmUnlocksThePillForTheNext()
        {
            var steps = Assets<RealmDefinition>().OrderBy(x => x.realmIndex).ToArray();
            var recipes = Assets<RecipeDatabase>().Single().allRecipes;
            RealmDefinition First(MajorRealm major) => steps.First(s => s.majorRealm == major);
            // A cultivation pill belongs to the first major realm whose ceiling its cap fits under;
            // its recipe opens on entering the major realm before that, so it is ready before it is needed.
            var cultivation = Assets<PillData>().Where(p => p.kind == PillKind.Cultivation).ToArray();
            Assert.AreEqual(15, cultivation.Length);
            foreach (var pill in cultivation)
            {
                var home = steps.First(s => s.MajorCeiling >= pill.qiCap);
                var gate = First((MajorRealm)Math.Max(0, (int)home.majorRealm - 1));
                Assert.Greater(pill.qiAmount, 0, pill.name);
                Assert.LessOrEqual(pill.qiCap, steps.Last().MajorCeiling, pill.name);
                Assert.AreEqual(0, pill.maxDailyUses, pill.name + ": tolerance is for utility pills only");
                var makers = recipes.Where(r => !r.isAlternate && r.outputs.Any(o => o.item == pill)).ToArray();
                Assert.IsNotEmpty(makers, pill.name);
                foreach (var recipe in makers)
                {
                    Assert.AreSame(gate, recipe.requiredRealm, recipe.name);
                    if (gate.realmIndex > 0) Assert.IsFalse(recipe.IsUnlockedAt(steps[gate.realmIndex - 1]), recipe.name);
                    Assert.IsTrue(recipe.IsUnlockedAt(gate), recipe.name);
                }
            }
            // Every major realm that has a bath can be filled to its ceiling by a pill unlocked on entry.
            foreach (var major in steps.Select(s => s.majorRealm).Distinct())
            {
                var first = First(major);
                Assert.IsTrue(cultivation.Any(p => p.qiCap >= first.MajorCeiling &&
                    recipes.Any(r => r.outputs.Any(o => o.item == p) && r.IsUnlockedAt(first))), major.ToString());
            }
            Assert.IsNull(Assets<MachineData>().Single(m => m.machineType == MachineType.PillPress).requiredCultivationRealm);
            Assert.IsFalse(Assets<PillData>().Any(p => p.name == "BreakthroughPill"));
            Assert.IsFalse(recipes.Any(r => r == null || r.name.Contains("Breakthrough")));
            foreach (var meridian in Assets<PillData>().Where(p => p.kind == PillKind.Meridian))
                Assert.That(meridian.meridianShare, Is.InRange(0.01f, 1f), meridian.name);
            var biomes = Assets<MinorRealmConfig>().ToDictionary(x => x.name);
            Assert.AreSame(steps[1], biomes["Biome_StoneMountain"].requiredRealm);
            Assert.AreSame(steps[3], biomes["Biome_SpiritForest"].requiredRealm);
            Assert.AreSame(steps[5], biomes["Biome_BarrenWastes"].requiredRealm);
            Assert.AreSame(steps[9], biomes["Biome_CelestialPeak"].requiredRealm);
            var objective = Assets<ObjectiveSequence>().Single(o => o.name == "VerticalSliceObjectives")
                .steps.Single(o => o.condition == ObjectiveConditionType.Breakthrough);
            Assert.AreSame(steps[1], objective.realm);
            Assert.IsNull(typeof(PillData).GetField("requiredRealm"));
        }

        [Test]
        public void EveryMajorBoundaryHasAReachableBathListAndARisingMeridianCap()
        {
            var steps = Assets<RealmDefinition>().OrderBy(x => x.realmIndex).ToArray();
            var recipes = Assets<RecipeData>().Where(r => r.IsValid && !r.isAlternate).ToArray();
            var raw = new HashSet<ItemData>(Assets<OreVeinData>().Select(v => (ItemData)v.resource)
                .Concat(new ItemData[] { Assets<ItemData>().Single(i => i.name == "SpiritHerb") }));
            bool Reach(ItemData item, int realm, HashSet<ItemData> path)
            {
                if (raw.Contains(item)) return true;
                if (!path.Add(item)) return false;
                return recipes.Where(r => r.outputs.Any(o => o.item == item)).Any(r =>
                    (r.requiredRealm == null || r.requiredRealm.realmIndex <= realm) &&
                    r.inputs.All(i => Reach(i.item, realm, new HashSet<ItemData>(path))));
            }
            double cap = 0;
            foreach (var last in steps.Where(s => s.IsLastStep))
            {
                var first = steps.First(s => s.majorRealm == last.majorRealm);
                Assert.Greater(last.meridianCap, cap, last.name + ": the meridian cap rises every major realm");
                Assert.Less(last.meridianCap, last.baseQiRate, last.name + ": meridians top up regen, never replace it");
                cap = last.meridianCap;
                if (last.nextRealm == null) { Assert.IsEmpty(last.bathRequirements, last.name); continue; }
                Assert.IsNotEmpty(last.bathRequirements, last.name);
                foreach (var need in last.bathRequirements)
                {
                    Assert.IsNotNull(need.item, last.name);
                    Assert.Greater(need.amount, 0, last.name);
                    Assert.IsTrue(Reach(need.item, first.realmIndex, new HashSet<ItemData>()),
                        $"{last.name}: {need.item.name} must be producible from home-world materials on entering the realm");
                }
            }
            foreach (var step in steps.Where(s => !s.IsLastStep))
            {
                Assert.AreEqual(0, step.meridianCap, step.name);
                Assert.IsEmpty(step.bathRequirements ?? new List<RecipeIngredient>(), step.name);
            }
            var bath = Assets<MachineData>().Single(m => m.machineType == MachineType.MedicineBath);
            Assert.AreEqual(0, bath.qiConsumptionRate, "the bath draws no Qi");
            Assert.IsNull(bath.requiredCultivationRealm);
            Assert.IsNotNull(bath.prefab);
            Assert.IsNotNull(bath.prefab.GetComponent<CultivationGame.Gameplay.Factory.MedicineBath>());
        }

        [Test]
        public void CrashSitesHideAlternateRecipesButNoVeins()
        {
            var configs = Assets<MinorRealmConfig>();
            Assert.IsNotEmpty(configs);
            var alternates = Assets<RecipeData>().Where(r => r.isAlternate).ToArray();
            Assert.IsNotEmpty(alternates);
            foreach (var config in configs)
            {
                Assert.Greater(config.cacheCount, 0, config.name);
                Assert.IsNotEmpty(config.cacheLoot, config.name);
                Assert.IsTrue(config.cacheLoot.All(d => d.item != null), config.name);
                Assert.IsNotEmpty(config.alternateRecipes, config.name);
                Assert.IsTrue(config.alternateRecipes.All(r => r != null && r.isAlternate), config.name);
            }
            CollectionAssert.IsSubsetOf(alternates, configs.SelectMany(c => c.alternateRecipes).Distinct().ToArray(),
                "every alternate recipe is hidden in at least one crash site");
            Assert.IsNull(typeof(MinorRealmConfig).GetField("availableResources"));
            RecipeUnlocks.Restore(null);
            try
            {
                var recipe = alternates[0];
                var top = Assets<RealmDefinition>().OrderBy(x => x.realmIndex).Last();
                Assert.IsFalse(recipe.IsUnlockedAt(top), "an alternate stays locked until its manual is found");
                RecipeUnlocks.Find(recipe);
                Assert.IsTrue(recipe.IsUnlockedAt(top));
                var saved = RecipeUnlocks.Capture();
                RecipeUnlocks.Restore(null);
                Assert.IsFalse(recipe.IsUnlockedAt(top));
                RecipeUnlocks.Restore(saved);
                Assert.IsTrue(recipe.IsUnlockedAt(top));
            }
            finally { RecipeUnlocks.Restore(null); }
        }

        [Test]
        public void EveryTierHasAnUnlockedAcyclicProductionChainAndUsableMachine()
        {
            var recipes=Assets<RecipeData>().Where(r=>r.IsValid&&!r.hideFromPlayerMenu).ToArray();
            var machines=Assets<MachineData>();
            bool Reach(ItemData item,int realm,HashSet<ItemData> path)
            {
                if(!path.Add(item))return false;
                // Self-seeding recipes (spirit fields) multiply a crop that already exists in the wild.
                var sources=recipes.Where(r=>r.outputs.Any(o=>o.item==item)&&r.inputs.All(i=>i.item!=item)).ToArray();
                bool result=sources.Length==0 ? item is RawMaterialData || item is EssenceData
                    : sources.Any(r=>(r.requiredRealm==null||r.requiredRealm.realmIndex<=realm)&&
                        (r.requiredMachine==MachineType.None || machines.Any(m=>m.machineType==r.requiredMachine&&
                            (m.requiredCultivationRealm==null||m.requiredCultivationRealm.realmIndex<=realm)&&m.inputSlots>=r.inputs.Select(i=>i.item).Distinct().Count()))&&
                        r.inputs.All(i=>Reach(i.item,realm,new HashSet<ItemData>(path))));
                return result;
            }
            var pills = Assets<PillData>();
            Assert.AreEqual(22, pills.Length);
            foreach (var pill in pills)
            {
                var sources = recipes.Where(r => r.outputs.Any(o => o.item == pill)).ToArray();
                Assert.IsNotEmpty(sources, pill.name);
                int unlock = sources.Min(r => r.requiredRealm ? r.requiredRealm.realmIndex : 0);
                Assert.IsTrue(Reach(pill, unlock, new HashSet<ItemData>()), pill.name);
            }
        }
    }
}
