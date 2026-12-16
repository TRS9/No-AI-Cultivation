using System.Collections.Generic;
using CultivationGame.Systems;
using NUnit.Framework;
using UnityEngine;
using CultivationGame.Gameplay.Effects;

namespace CultivationGame.Tests
{
    public sealed class ParticleLibraryTests
    {
        [Test]
        public void EffectsAreUniqueWithMaterialAndExplicitStart()
        {
            var lib = VisualLibrary.Current.effects;
            var seen = new HashSet<string>();
            Assert.IsNotNull(lib.additive);
            Assert.AreEqual((float)UnityEngine.Rendering.BlendMode.SrcAlpha, lib.additive.GetFloat("_SrcBlend"));
            Assert.AreEqual((float)UnityEngine.Rendering.BlendMode.One, lib.additive.GetFloat("_DstBlend"));
            foreach (var entry in lib.particles)
            {
                Assert.IsTrue(seen.Add(entry.key), entry.key);
                Assert.IsTrue(entry.prefab, entry.key);
                Assert.AreEqual(lib.additive, entry.prefab.GetComponent<ParticleSystemRenderer>().sharedMaterial);
                var ps = entry.prefab.GetComponent<ParticleSystem>();
                Assert.IsFalse(ps.main.playOnAwake);
                Assert.Greater(ps.main.startLifetime.constantMax, 0);
            }
            foreach (var key in new[] { "VeinChips", "InexhaustibleMotes", "MeditationMotes", "QiLeapRing", "LandingDust",
                "SprintDust", "BreakthroughBurst", "Sparkle", "HitSpark", "HurtBurst", "StrikeBurst", "DeathBurst",
                "PickupGlimmer", "Furnace embers", "Drifting pollen", "Seal dust" })
                Assert.IsTrue(lib.Particle(key), key);
        }
    }
}
