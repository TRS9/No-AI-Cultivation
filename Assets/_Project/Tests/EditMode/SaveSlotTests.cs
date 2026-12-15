using System;
using System.IO;
using CultivationGame.Data;
using CultivationGame.Systems;
using NUnit.Framework;
using UnityEngine;
using CultivationGame.Persistence;

namespace CultivationGame.Tests
{
    /// <summary>Exercise slot selection and summaries in a fresh temporary directory.</summary>
    public class SaveSlotTests
    {
        private int _previousSlot;
        private string directory;

        [SetUp]
        public void SetUp()
        {
            _previousSlot = SaveSystem.ActiveSlot;
            directory = Path.Combine(Application.temporaryCachePath, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            SaveSystem.ValidationSlotDirectory = directory;
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                for (int slot = 0; slot < SaveSystem.SlotCount; slot++)
                    File.Delete(SaveSystem.SlotPath(slot));
                Directory.Delete(directory);
            }
            finally
            {
                SaveSystem.ValidationSlotDirectory = null;
                SaveSystem.ActiveSlot = _previousSlot;
                GameLaunch.Consume();
            }
        }

        private static void Write(int slot, int realm, string realmName, DateTime savedUtc, double playSeconds)
        {
            SaveSystem.ActiveSlot = slot;
            SaveSystem.SaveGame(new SaveData
            {
                currentRealmIndex = realm, realmName = realmName, currentScene = "Universe",
                savedAtUtcTicks = savedUtc.Ticks, playTimeSeconds = playSeconds
            });
        }

        [Test]
        public void FirstSlot_KeepsTheOriginalFileName_SoExistingSavesStillLoad()
        {
            Assert.That(Path.GetFileName(SaveSystem.SlotPath(0)), Is.EqualTo("cultivator_save.json"));
            Assert.That(Path.GetFileName(SaveSystem.SlotPath(1)), Is.Not.EqualTo(Path.GetFileName(SaveSystem.SlotPath(0))));
        }

        [Test]
        public void EachSlotIsIndependent_AndSummariesReadWithoutLoadingAWorld()
        {
            Write(0, 3, "Qi Refinement III", DateTime.UtcNow.AddHours(-2), 600);
            Write(2, 20, "Nascent Soul Middle", DateTime.UtcNow.AddHours(-1), 7200);

            var first = SaveSystem.ReadSlot(0);
            var empty = SaveSystem.ReadSlot(1);
            var third = SaveSystem.ReadSlot(2);
            Assert.That(first.Exists && !first.Corrupt, Is.True);
            Assert.That(first.RealmName, Is.EqualTo("Qi Refinement III"));
            Assert.That(empty.Exists, Is.False);
            Assert.That(third.RealmIndex, Is.EqualTo(20));
            Assert.That(third.PlaySeconds, Is.EqualTo(7200).Within(.01));

            SaveSystem.ActiveSlot = 0;
            Assert.That(SaveSystem.LoadGame().realmName, Is.EqualTo("Qi Refinement III"), "Loading reads the active slot only.");
        }

        [Test]
        public void Continue_ResumesTheMostRecentlyPlayedSlot_NotTheFirst()
        {
            Assert.That(SaveSystem.MostRecentSlot(), Is.EqualTo(-1), "No saves: nothing to continue.");
            Write(0, 1, "A", DateTime.UtcNow.AddDays(-3), 10);
            Write(1, 2, "B", DateTime.UtcNow.AddMinutes(-5), 10);
            Write(2, 3, "C", DateTime.UtcNow.AddDays(-1), 10);
            Assert.That(SaveSystem.MostRecentSlot(), Is.EqualTo(1));
        }

        [Test]
        public void DamagedSlot_ReadsAsCorrupt_AndIsNeverOfferedToContinue()
        {
            File.WriteAllText(SaveSystem.SlotPath(1), "{ not json");
            var info = SaveSystem.ReadSlot(1);
            Assert.That(info.Exists, Is.True);
            Assert.That(info.Corrupt, Is.True);
            Assert.That(SaveSystem.MostRecentSlot(), Is.EqualTo(-1));
        }

        [Test]
        public void DeleteSlot_RemovesOnlyThatSlot()
        {
            Write(0, 1, "Keep", DateTime.UtcNow, 1);
            Write(1, 1, "Drop", DateTime.UtcNow, 1);
            SaveSystem.DeleteSlot(1);
            Assert.That(SaveSystem.ReadSlot(1).Exists, Is.False);
            Assert.That(SaveSystem.ReadSlot(0).RealmName, Is.EqualTo("Keep"));
        }

        [Test]
        public void LaunchRequest_IsConsumedOnce_ThenFallsBackToDirect()
        {
            GameLaunch.Request(GameLaunch.Mode.NewGame, 2);
            Assert.That(GameLaunch.Consume(), Is.EqualTo((GameLaunch.Mode.NewGame, 2)));
            Assert.That(GameLaunch.Consume().mode, Is.EqualTo(GameLaunch.Mode.Direct),
                "A second world load (a test, a portal) must not repeat the title's request.");
        }
    }
}
