using System;
using System.Collections.Generic;
using System.Linq;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Systems;
using CultivationGame.Gameplay.Progression;
using CultivationGame.Gameplay.Save;
using CultivationGame.Simulation;

namespace CultivationGame.Persistence
{
    internal static class SessionArchive
    {
        private interface IGlobal : ISaveable
        {
            void Write(SaveData target);
            void Read(SaveData source);
        }

        private sealed class Global<T> : IGlobal
        {
            private readonly Func<T> _capture;
            private readonly Action<T> _restore;
            private readonly Func<SaveData, T> _read;
            private readonly Action<SaveData, T> _write;
            public string SaveKey { get; }
            public int Order { get; }

            public Global(string key, int order, Func<SaveData, T> read, Action<SaveData, T> write,
                Func<T> capture, Action<T> restore)
            {
                SaveKey = key;
                Order = order;
                _read = read;
                _write = write;
                _capture = capture;
                _restore = restore;
            }

            public void Write(SaveData target) => _write(target, (T)Capture());
            public void Read(SaveData source) => Restore(_read(source));
            public object Capture() => _capture();
            public void Restore(object snapshot) => _restore((T)snapshot);
        }

        private static readonly ISaveable[] Session =
        {
            new Global<WorkshopSaveEntry>("workshop", 0, d => d.workshop, (d, v) => d.workshop = v,
                WorkshopProgress.Capture, WorkshopProgress.Restore),
            new Global<JourneySave>("journey", 1, d => d.journey, (d, v) => d.journey = v,
                ValleyJourney.Capture, ValleyJourney.Restore),
            new Global<List<string>>("collected", 2, d => d.collectedEssenceIds, (d, v) => d.collectedEssenceIds = v,
                () => WorldState.CollectedIds.ToList(), ids =>
            {
                WorldState.Clear();
                WorldState.CollectedIds.UnionWith(ids);
            }),
            new Global<List<string>>("recipes", 4, d => d.foundRecipeIds, (d, v) => d.foundRecipeIds = v,
                RecipeUnlocks.Capture, RecipeUnlocks.Restore),
            new Global<List<SpawnerSaveEntry>>("spawners", 3, d => d.spawnerEntries, (d, v) => d.spawnerEntries = v,
                () => WorldState.SpawnerTimestamps.Select(pair =>
                new SpawnerSaveEntry { spawnerId = pair.Key, collectedAtTicks = pair.Value }).ToList(), entries =>
            {
                foreach (var entry in entries) WorldState.SpawnerTimestamps[entry.spawnerId] = entry.collectedAtTicks;
            })
        };

        internal static void Capture(SaveData data)
        {
            foreach (IGlobal participant in WorkshopArchive.Ordered(Session)) participant.Write(data);
        }

        internal static void Restore(SaveData data)
        {
            foreach (IGlobal participant in WorkshopArchive.Ordered(Session)) participant.Read(data);
        }
    }
}
