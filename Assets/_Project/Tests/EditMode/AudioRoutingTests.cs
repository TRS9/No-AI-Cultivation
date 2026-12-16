using CultivationGame.UI;
using CultivationGame.Core;
using CultivationGame.Systems;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CultivationGame.Gameplay.Audio;

namespace CultivationGame.Tests
{
    public sealed class AudioRoutingTests
    {
        private Soundscape bank;

        [SetUp]
        public void OpenBank()
        {
            bank = AssetDatabase.LoadAssetAtPath<Soundscape>("Assets/_Project/Audio/Soundscape.asset");
            Assert.IsNotNull(bank);
        }

        [TestCase(GamePhase.Playing, false, false, "Explore")]
        [TestCase(GamePhase.Paused, true, true, "Menu")]
        [TestCase(GamePhase.Playing, false, true, "Combat")]
        [TestCase(GamePhase.Playing, true, false, "Meditation")]
        [TestCase(GamePhase.Dialogue, false, true, "Dialogue")]
        public void StateSelectsAnExistingMix(GamePhase phase, bool meditation, bool combat, string expected)
        {
            Assert.AreEqual(expected, AudioService.MixFor(phase, meditation, combat));
            Assert.IsNotNull(bank.mixer.FindSnapshot(expected));
        }

        [Test]
        public void EffectsMusicAndMasterHaveIndependentFaders()
        {
            Assert.AreEqual(-80, AudioService.Decibels(0));
            Assert.AreEqual(-6.02, AudioService.Decibels(.5f), .01f);
            Assert.AreEqual(0, AudioService.Decibels(1));
            foreach (var name in new[] { "MasterVolume", "MusicVolume", "SFXVolume" })
                Assert.IsTrue(bank.mixer.GetFloat(name, out _), name);
            foreach (var bus in new[] { bank.score, bank.world, bank.ambience, bank.machines, bank.ui })
                Assert.AreEqual(bank.mixer, bus.audioMixer);
        }

        [Test]
        public void SurfaceAndHabitatCoverage()
        {
            Assert.AreEqual(bank.stepLeaf, bank.Surface("SpiritForestGround"));
            Assert.AreEqual(bank.stepRock, bank.Surface("WeatheredSlate"));
            Assert.AreEqual(bank.stepWood, bank.Surface("Oak Planks"));
            Assert.IsNull(bank.Surface("TrailEarth"));
            foreach (BiomeType biome in System.Enum.GetValues(typeof(BiomeType)))
                Assert.IsNotNull(bank.Habitat(biome));
            foreach (var type in new[] { MachineType.Crusher, MachineType.Mixer, MachineType.PillPress,
                MachineType.Furnace, MachineType.Condenser, MachineType.Distiller, MachineType.ResourceExtractor })
                Assert.IsNotNull(bank.Motor(type), type.ToString());
        }
    }
}
