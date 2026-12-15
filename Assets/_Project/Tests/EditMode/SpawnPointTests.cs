using CultivationGame.Systems;
using NUnit.Framework;
using UnityEngine;
using CultivationGame.Gameplay.Interaction;
using CultivationGame.Gameplay.Save;

namespace CultivationGame.Tests
{
    public class SpawnPointTests
    {
        [SetUp, TearDown]
        public void Reset() => SceneTransitionData.ResetAll();

        [Test]
        public void SaveAndForeignArrivalsCannotConsumeTheReturnTicket()
        {
            SceneTransitionData.SetReturn("Universe", Vector3.right, 25);
            SceneTransitionData.SetDestination(Vector3.back, 180);
            SceneTransitionData.RestoringSave = true;
            Assert.IsFalse(SpawnPoint.TryConsume("Grotto", out _));
            SceneTransitionData.RestoringSave = false;
            Assert.IsTrue(SpawnPoint.TryConsume("Grotto", out var arrival));
            Assert.AreEqual(Vector3.back, arrival.Position);
            Assert.AreEqual(180, arrival.Yaw);
            Assert.IsFalse(SpawnPoint.TryConsume("Grotto", out _));
            Assert.IsTrue(SpawnPoint.TryConsume("Universe", out var back));
            Assert.AreEqual(Vector3.right, back.Position);
            Assert.AreEqual(25, back.Yaw);
            Assert.IsFalse(SpawnPoint.TryConsume("Universe", out _));
        }
    }
}
