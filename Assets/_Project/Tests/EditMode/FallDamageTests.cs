using CultivationGame.Player;
using NUnit.Framework;
using UnityEngine;

namespace CultivationGame.Tests
{
    public class FallDamageTests
    {
        PlayerCombatController _combat;

        [SetUp] public void SetUp() => _combat = new GameObject("FallDamageProbe").AddComponent<PlayerCombatController>();
        [TearDown] public void TearDown() => Object.DestroyImmediate(_combat.gameObject);

        // Realm defense on the shipped ladder is 2 per realm index.
        float Damage(float height, int realm) => _combat.FallDamage(height, realm, realm * 2f, 100f);

        [Test]
        public void JumpAndQiLeapOffAChest_IsHarmless()
        {
            // Chest (~1 m) + jump apex (~1.8 m) + Qi Leap (~2.2 m) is about 5 m of drop.
            Assert.That(Damage(5.5f, 1), Is.Zero);
            Assert.That(Damage(2.5f, 0), Is.Zero, "a plain jump off a chest must never hurt a Mortal");
        }

        [Test]
        public void RealDrops_StillHurt_ButNeverOutright()
        {
            Assert.That(Damage(15f, 1), Is.InRange(20f, 40f));
            Assert.That(Damage(500f, 0), Is.LessThanOrEqualTo(60f + 1e-3f), "one fall is capped below a full health bar");
        }

        [Test]
        public void HigherCultivation_RaisesSafeHeight_AndMitigatesDamage()
        {
            float previous = float.MaxValue;
            foreach (int realm in new[] { 0, 5, 10, 20, 40 })
            {
                float d = Damage(45f, realm);
                Assert.That(d, Is.LessThan(previous), $"realm {realm} must take less from the same fall");
                previous = d;
            }
            Assert.That(Damage(40f, 78), Is.Zero, "a peak cultivator shrugs off a 40 m drop");
            Assert.That(Damage(30f, 20), Is.LessThan(Damage(30f, 1) * 0.5f));
        }
    }
}
