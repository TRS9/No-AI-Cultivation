using System.Collections.Generic;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Gameplay.Factory;
using CultivationGame.Player;
using CultivationGame.Simulation.Factory;
using NUnit.Framework;
using UnityEngine;

namespace CultivationGame.Tests
{
    /// <summary>
    /// The one Qi pool on a small synthetic ladder: Mortal (100, ceiling 400) → Qi Refinement
    /// I (400) → II (1000) → III (1600, ceiling 3000) → Foundation (3000).
    /// </summary>
    public class QiPoolTests
    {
        private readonly List<Object> _owned = new();
        private RealmDefinition[] _steps;
        private PlayerStats _stats;
        private ItemData _ingot, _herb;

        private T Own<T>(T obj) where T : Object { _owned.Add(obj); return obj; }

        private RealmDefinition Step(int index, MajorRealm major, double threshold, double ceiling = 0)
        {
            var r = Own(ScriptableObject.CreateInstance<RealmDefinition>());
            r.realmIndex = index; r.majorRealm = major; r.realmName = $"{major} {index}";
            r.qiThreshold = threshold; r.qiCeiling = ceiling; r.baseQiRate = threshold / 100;
            return r;
        }

        [SetUp]
        public void SetUp()
        {
            _steps = new[]
            {
                Step(0, MajorRealm.Mortal, 100, 400),
                Step(1, MajorRealm.QiRefinement, 400),
                Step(2, MajorRealm.QiRefinement, 1000),
                Step(3, MajorRealm.QiRefinement, 1600, 3000),
                Step(4, MajorRealm.FoundationEstablishment, 3000, 15000),
            };
            for (int i = 0; i + 1 < _steps.Length; i++) _steps[i].nextRealm = _steps[i + 1];
            _steps[0].meridianCap = 0.5;
            _steps[3].meridianCap = 8;
            _steps[4].meridianCap = 40;
            _ingot = Own(ScriptableObject.CreateInstance<RawMaterialData>()); _ingot.name = "Ingot";
            _herb = Own(ScriptableObject.CreateInstance<RawMaterialData>()); _herb.name = "Herb";
            _steps[0].bathRequirements = new List<RecipeIngredient>
            {
                new() { item = _ingot, amount = 5 }, new() { item = _herb, amount = 2 }
            };
            var go = Own(new GameObject("Qi pool test"));
            _stats = go.AddComponent<PlayerStats>();
            _stats.currentRealm = _steps[0];
            Services.Register(_stats);
        }

        [TearDown]
        public void TearDown()
        {
            Services.Unregister(_stats);
            foreach (var obj in _owned) if (obj) Object.DestroyImmediate(obj);
            _owned.Clear();
        }

        [Test]
        public void MaxQiStartsAtTheThresholdAndRefillsNeverRaiseIt()
        {
            Assert.That(_stats.MaxQi, Is.EqualTo(100));
            _stats.AddQi(10_000);
            Assert.That(_stats.currentQi, Is.EqualTo(100));
            Assert.That(_stats.MaxQi, Is.EqualTo(100), "Regeneration, essences and drains only move the pool.");
            _stats.AddQi(-10_000);
            Assert.That(_stats.currentQi, Is.Zero);
            Assert.That(_stats.MaxQi, Is.EqualTo(100), "Draining the pool must never undo a pill.");
        }

        [Test]
        public void CultivationPillOverflowBecomesTheNewMaximum()
        {
            _stats.currentRealm = _steps[1];
            _stats.MaxQi = 500;
            _stats.currentQi = 450;
            double gained = _stats.AbsorbCultivationQi(70, 3000);
            Assert.That(gained, Is.EqualTo(20).Within(1e-9), "450/500 + 70 → 520/520");
            Assert.That(_stats.MaxQi, Is.EqualTo(520).Within(1e-9));
            Assert.That(_stats.currentQi, Is.EqualTo(520).Within(1e-9));
            _stats.AddQi(-300);
            gained = _stats.AbsorbCultivationQi(70, 3000);
            Assert.That(gained, Is.Zero, "Below the maximum a pill only refills.");
            Assert.That(_stats.currentQi, Is.EqualTo(290).Within(1e-9));
        }

        [Test]
        public void PillCapAndRealmCeilingStopGrowth()
        {
            _stats.currentQi = _stats.MaxQi;
            _stats.AbsorbCultivationQi(1000, 250);
            Assert.That(_stats.MaxQi, Is.EqualTo(250), "The pill's own cap");
            _stats.AbsorbCultivationQi(1000, 250);
            Assert.That(_stats.MaxQi, Is.EqualTo(250), "Above its cap a pill only refills");
            _stats.AbsorbCultivationQi(10_000, 1_000_000);
            Assert.That(_stats.MaxQi, Is.EqualTo(400), "The realm's ceiling");
            Assert.That(_stats.currentRealm, Is.SameAs(_steps[0]), "Only the bath crosses a major ceiling");
            Assert.That(_stats.AtRealmCeiling, Is.True);
            _stats.AbsorbCultivationQi(double.NaN, 1e9);
            _stats.AbsorbCultivationQi(double.PositiveInfinity, 1e9);
            Assert.That(_stats.MaxQi, Is.EqualTo(400));
        }

        [Test]
        public void SubStagesAdvanceAutomaticallyAndStopAtTheLastStep()
        {
            _stats.currentRealm = _steps[1];
            _stats.MaxQi = 400;
            _stats.currentQi = 400;
            _stats.AbsorbCultivationQi(1500, 1e9);
            Assert.That(_stats.currentRealm, Is.SameAs(_steps[3]), "1900 passes both 1000 and 1600 in one dose");
            Assert.That(_stats.NextTarget, Is.EqualTo(3000), "On the last step the goal is the ceiling");
            _stats.AbsorbCultivationQi(1e6, 1e9);
            Assert.That(_stats.MaxQi, Is.EqualTo(3000));
            Assert.That(_stats.currentRealm, Is.SameAs(_steps[3]));
            Assert.That(_stats.AtRealmCeiling, Is.True);
        }

        [Test]
        public void EnteringTheNextMajorRealmNeedsTheCeiling()
        {
            Assert.That(_stats.EnterNextMajorRealm(), Is.False);
            Assert.That(_stats.currentRealm, Is.SameAs(_steps[0]));
            _stats.MaxQi = 400;
            Assert.That(_stats.EnterNextMajorRealm(), Is.True);
            Assert.That(_stats.currentRealm, Is.SameAs(_steps[1]));
            Assert.That(_stats.currentQi, Is.EqualTo(_stats.MaxQi), "The bath leaves the pool full");
            Assert.That(_stats.RealmCeiling, Is.EqualTo(3000));
        }

        [Test]
        public void MeridianPillsRaiseRegenUpToTheRealmCap()
        {
            _stats.currentRealm = _steps[3];
            double baseRate = _stats.PassiveQiRate;
            Assert.That(_stats.AddMeridian(5), Is.EqualTo(5));
            Assert.That(_stats.AddMeridian(5), Is.EqualTo(3), "Capped at 8 Qi/s in Qi Refinement");
            Assert.That(_stats.PassiveQiRate, Is.EqualTo(baseRate + 8).Within(1e-9));
            _stats.currentRealm = _steps[4];
            Assert.That(_stats.AddMeridian(100), Is.EqualTo(32), "The next major realm raises the cap");
            Assert.That(_stats.AddMeridian(-5), Is.Zero);
        }

        [Test]
        public void BreakerTripsAtZeroAndRestartsAtAQuarter()
        {
            var breaker = new QiBreaker();
            Assert.That(breaker.Update(50, 100), Is.False);
            Assert.That(breaker.Update(0, 100), Is.True);
            Assert.That(breaker.Tripped, Is.True);
            Assert.That(breaker.Update(24.9, 100), Is.False, "No flicker: still tripped below 25%");
            Assert.That(breaker.Update(25, 100), Is.True);
            Assert.That(breaker.Tripped, Is.False);

            _stats.currentQi = 100;
            _stats.AddQi(-100);
            Assert.That(_stats.FactoryTripped, Is.True);
            _stats.AddQi(20);
            Assert.That(_stats.FactoryTripped, Is.True);
            _stats.AddQi(5);
            Assert.That(_stats.FactoryTripped, Is.False);
        }

        [Test]
        public void HealingCostsLessThanDying()
        {
            // Both are shares of the pool, so the comparison holds in every realm.
            Assert.Less(_stats.healCostShare, .2f);
            Assert.Greater(_stats.healCostShare, 0f);
        }

        [Test]
        public void MedicineBathTakesOnlyTheListAndCarriesThePlayerOver()
        {
            var bath = Own(new GameObject("Bath")).AddComponent<MedicineBath>();
            Assert.That(bath.AcceptsItem(_ingot), Is.True);
            Assert.That(bath.AcceptsItem(Own(ScriptableObject.CreateInstance<RawMaterialData>())), Is.False);
            bath.Contents.TryAdd(_ingot, 5);
            Assert.That(bath.AcceptsItem(_ingot), Is.False, "A full entry backs the pipe up");
            Assert.That(bath.IsComplete, Is.False);
            bath.Contents.TryAdd(_herb, 2);
            Assert.That(bath.IsComplete, Is.True);
            Assert.That(bath.OutputInventory.TryAdd(_herb), Is.Zero, "Nothing can be pulled back out");
            Assert.That(bath.TryStepIn(_stats), Is.False, "The list alone is not enough below the ceiling");
            Assert.That(bath.Held(_ingot), Is.EqualTo(5), "A refused attempt keeps the contents");
            _stats.MaxQi = 400;
            Assert.That(bath.TryStepIn(_stats), Is.True);
            Assert.That(_stats.currentRealm, Is.SameAs(_steps[1]));
            Assert.That(bath.Contents.TotalCount(), Is.Zero, "The contents are used up");
        }
    }
}
