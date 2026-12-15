using System;
using System.Collections.Generic;
using CultivationGame.Data;
using CultivationGame.Simulation;

namespace CultivationGame.Persistence
{
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 3;
        public int schemaVersion;
        public List<ObjectiveProgressSaveEntry> objectiveProgress = new();
        public JourneySave journey = new();
        public WorkshopSaveEntry workshop = new();
        public List<PillBuffSaveEntry> pillBuffs = new();
        public List<PillToleranceSaveEntry> pillTolerance = new();

        // Slot summary for the title screen, so it can describe a save without loading
        // a world. Older saves leave these at their defaults and fall back to the file.
        public long savedAtUtcTicks;
        public double playTimeSeconds;
        public string realmName;

        // Player Stats
        public double currentQi;
        public double cultivationProgress;
        public int currentRealmIndex;

        // Player Health (Phase 8)
        public float currentHealth;
        public float maxHealth;

        // Player Position
        public float positionX, positionY, positionZ;
        public float rotationY;

        // Inventar
        public List<InventorySaveEntry> inventoryEntries = new List<InventorySaveEntry>();
        // Build hotbar layout (MachineData.MachineId per slot; empty slots are null).
        public List<string> hotbarMachineIds = new List<string>();

        // World State
        public List<string> collectedEssenceIds = new List<string>();
        public List<SpawnerSaveEntry> spawnerEntries = new List<SpawnerSaveEntry>();

        // Scene persistence — which scene was active, and where to return in the outer world
        public string currentScene;
        public string returnScene;
        public float returnPositionX, returnPositionY, returnPositionZ;
        public float returnRotationY;

        // Minor Realm persistence — recreate the exact same generated world on load
        public string realmBiome;   // BiomeType.ToString()
        public int    realmSeed;

        // Building State
        public List<BuildingSaveEntry> buildingEntries = new List<BuildingSaveEntry>();

        // Pipe Connections
        public List<PipeConnectionSaveEntry> pipeConnections = new List<PipeConnectionSaveEntry>();

        // Machine Inventories
        public List<MachineInventorySaveEntry> machineInventories = new List<MachineInventorySaveEntry>();

        // Ore Vein State
        public List<OreVeinSaveEntry> oreVeinEntries = new List<OreVeinSaveEntry>();

        // Failed breakthrough attempts at the current realm. Insight is earned progress,
        // so reloading must not hand back a bottleneck the player already softened.
        public int breakthroughFailures;
    }
}
