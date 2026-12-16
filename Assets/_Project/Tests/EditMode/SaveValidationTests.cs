using CultivationGame.Data;
using CultivationGame.Systems;
using NUnit.Framework;
using UnityEngine;
using CultivationGame.Persistence;
using CultivationGame.Simulation;

namespace CultivationGame.Tests
{
    public class SaveValidationTests
    {
        [Test]
        public void RoundTripKeepsProgressAndWorldCoordinates()
        {
            var source = new SaveData { schemaVersion = SaveData.CurrentVersion, currentQi = 42, currentRealmIndex = 3, positionX = 123, maxQi = 800, meridianBonus = 1.5, factoryTripped = true };
            source.buildingEntries.Add(new BuildingSaveEntry { guid = "g1", machineId = "crusher-id", posX = 10, sceneKey = "Universe" });
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(source));
            SaveSystem.Validate(data);
            Assert.That(data.currentQi, Is.EqualTo(42));
            Assert.That(data.currentRealmIndex, Is.EqualTo(3));
            Assert.That(data.positionX, Is.EqualTo(123));
            Assert.That(data.maxQi, Is.EqualTo(800));
            Assert.That(data.meridianBonus, Is.EqualTo(1.5));
            Assert.That(data.factoryTripped, Is.True);
            Assert.That(data.buildingEntries[0].posX, Is.EqualTo(10));
            Assert.That(data.buildingEntries[0].machineId, Is.EqualTo("crusher-id"));
            Assert.That(data.buildingEntries[0].sceneKey, Is.EqualTo("Universe"));
        }

        [Test]
        public void MissingListsAreFilledIn()
        {
            var data = new SaveData { schemaVersion = SaveData.CurrentVersion, pillBuffs = null, objectiveProgress = null, buildingEntries = null };
            SaveSystem.Validate(data);
            Assert.That(data.pillBuffs, Is.Not.Null);
            Assert.That(data.objectiveProgress, Is.Not.Null);
            Assert.That(data.buildingEntries, Is.Not.Null);
        }

        [Test]
        public void UnsupportedFutureVersionIsRejected()
        {
            Assert.Throws<System.NotSupportedException>(() => SaveSystem.Validate(new SaveData { schemaVersion = SaveData.CurrentVersion + 1 }));
        }

        [Test]
        public void MachineIdentitySurvivesRename()
        {
            var machine = ScriptableObject.CreateInstance<MachineData>();
            try
            {
                JsonUtility.FromJsonOverwrite("{\"machineId\":\"fixed-id\"}", machine);
                machine.name = "RenamedCrusher";
                Assert.That(machine.MachineId, Is.EqualTo("fixed-id"));
                Assert.That(machine.MatchesSaveId("fixed-id"), Is.True);
                Assert.That(machine.MatchesSaveId("RenamedCrusher"), Is.False, "Saves resolve by id only, never by asset name.");
            }
            finally { Object.DestroyImmediate(machine); }
        }
    }
}
