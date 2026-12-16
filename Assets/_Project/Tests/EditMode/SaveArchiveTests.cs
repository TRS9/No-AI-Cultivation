using System;
using System.IO;
using CultivationGame.Data;
using CultivationGame.Systems;
using NUnit.Framework;
using UnityEngine;
using CultivationGame.Persistence;
using CultivationGame.Simulation;

namespace CultivationGame.Tests
{
    public sealed class SaveArchiveTests
    {
        [Test]
        public void RoundTripIncludesEachBlockAndPreservesTicksAndEscapedText()
        {
            var data = new SaveData
            {
                savedAtUtcTicks = 638709202009000001L, currentScene = "Grotto",
                currentQi = 127.5, returnScene = "Universe", realmSeed = 147, positionY = -7.25f,
                journey = new JourneySave { tracked = "A \"name\" — 水", seals = 5 },
                workshop = new WorkshopSaveEntry { ingotsProduced = 9 }
            };
            data.oreVeinEntries.Add(new OreVeinSaveEntry { veinId = "jade", remainingYield = 0 });
            data.machineInventories.Add(new MachineInventorySaveEntry { machineGuid = "test", processingTimer = 4.25f });
            data.pipeConnections.Add(new PipeConnectionSaveEntry { pipeGuid = "abc", openEnd = true, endZ = 21 });
            var json = SaveArchive.Write(data);
            var decoded = SaveArchive.Read(json);
            Assert.That(JsonUtility.ToJson(decoded), Is.EqualTo(JsonUtility.ToJson(data)));
            Assert.That(decoded.savedAtUtcTicks, Is.EqualTo(638709202009000001L));
        }

        [Test]
        public void LegacyFlatSaveRetainsPlayerAndFactoryState()
        {
            var old = new SaveData { schemaVersion = 2, positionX = 45, currentQi = 55 };
            old.buildingEntries.Add(new BuildingSaveEntry { machineId = "extractor", guid = "placed" });
            var data = SaveArchive.Read(JsonUtility.ToJson(old));
            Assert.That(data.positionX, Is.EqualTo(45));
            Assert.That(data.currentQi, Is.EqualTo(55));
            Assert.That(data.buildingEntries[0].guid, Is.EqualTo("placed"));
        }

        [Test]
        public void IncompleteOrFutureBlockCannotSilentlyOverwriteProgress()
        {
            var json = SaveArchive.Write(new SaveData());
            Assert.Throws<NotSupportedException>(() => SaveArchive.Read(json.Replace("\"version\": 1", "\"version\": 99")));
            Assert.Throws<InvalidDataException>(() => SaveArchive.Read(json.Replace("\"currentQi\"", "\"lostQi\"")));
            Assert.Throws<InvalidDataException>(() => SaveArchive.Read("{\"schemaVersion\":" + SaveData.CurrentVersion + "}"));
        }
    }
}
