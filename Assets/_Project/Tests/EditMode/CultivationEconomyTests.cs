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
        public void TenMinutesMeditationCannotAdvanceEvenTheFirstRealm()
        {
            foreach(var r in Assets<RealmDefinition>().Where(r=>r.nextRealm!=null))
            {
                Assert.That(r.meditationCultivationRate*600,Is.LessThan(r.cultivationRequired*.25),r.realmName);
                Assert.That(r.cultivationRequired,Is.GreaterThan(r.qiCapacity),r.realmName);
                Assert.That(r.baseQiRate,Is.GreaterThan(0),"Usable Qi recovery remains available.");
            }
        }

        [Test]
        public void EveryTierHasAnUnlockedAcyclicProductionChainAndUsableMachine()
        {
            var recipes=Assets<RecipeData>().Where(r=>r.IsValid&&!r.hideFromPlayerMenu).ToArray();
            var machines=Assets<MachineData>();
            bool Reach(ItemData item,int realm,HashSet<ItemData> path)
            {
                if(!path.Add(item))return false;
                var sources=recipes.Where(r=>r.outputs.Any(o=>o.item==item)).ToArray();
                bool result=sources.Length==0 ? item is RawMaterialData || item is EssenceData
                    : sources.Any(r=>(r.requiredRealm==null||r.requiredRealm.realmIndex<=realm)&&
                        (r.requiredMachine==MachineType.None || machines.Any(m=>m.machineType==r.requiredMachine&&
                            (m.requiredCultivationRealm==null||m.requiredCultivationRealm.realmIndex<=realm)&&m.inputSlots>=r.inputs.Select(i=>i.item).Distinct().Count()))&&
                        r.inputs.All(i=>Reach(i.item,realm,new HashSet<ItemData>(path))));
                return result;
            }
            var pills=Assets<PillData>().Where(p=>p.cultivationBoost>0).ToArray();
            Assert.That(pills.Length,Is.GreaterThanOrEqualTo(15));
            foreach (var p in Assets<PillData>())
            {
                // Buffs can be consumed before the player learns to produce them.
                // Verify the earliest advertised recipe for these ungated consumables.
                int unlock = p.requiredRealm ? p.requiredRealm.realmIndex : 0;
                if (!p.requiredRealm && p.cultivationBoost <= 0)
                    unlock = recipes.Where(r => r.outputs.Any(o => o.item == p))
                        .Select(r => r.requiredRealm ? r.requiredRealm.realmIndex : 0)
                        .DefaultIfEmpty(0).Min();
                Assert.That(Reach(p, unlock, new HashSet<ItemData>()), Is.True, p.name);
            }
            foreach(var r in Assets<RealmDefinition>().Where(r=>r.nextRealm!=null))
            {
                double best=pills.Where(p=>p.requiredRealm==null||p.requiredRealm.realmIndex<=r.realmIndex).Max(p=>p.cultivationBoost);
                Assert.That(r.cultivationRequired/best,Is.InRange(1,18),"Viable pill tier at "+r.realmName);
            }
        }

        [Test]
        public void QiDrainCannotEraseCultivationAndOverflowIsBounded()
        {
            var go=new GameObject("cultivation test");
            try
            {
                var stats=go.AddComponent<PlayerStats>();stats.currentRealm=Assets<RealmDefinition>().First(r=>r.realmIndex==1);
                stats.currentQi=stats.MaxQi;stats.AddCultivation(900);
                stats.AddQi(-100000);
                Assert.That(stats.currentQi,Is.Zero);Assert.That(stats.cultivationProgress,Is.EqualTo(900));
                stats.AddCultivation(double.NaN);stats.AddCultivation(double.PositiveInfinity);
                Assert.That(stats.cultivationProgress,Is.EqualTo(900));
                stats.AddCultivation(100000);Assert.That(stats.cultivationProgress,Is.EqualTo(stats.CultivationRequired*2));
                Assert.That(stats.CanBreakthrough,Is.False);stats.AddQi(stats.BreakthroughQiCost);
                Assert.That(stats.CanBreakthrough,Is.True);
            }
            finally{UnityEngine.Object.DestroyImmediate(go);}
        }
    }
}
