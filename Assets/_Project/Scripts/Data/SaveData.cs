using System;
using System.Collections.Generic;

namespace CultivationGame.Data
{
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 2;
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

    [Serializable]
    public class WorkshopSaveEntry
    {
        public bool suppliesClaimed, pillCrafted, rewardClaimed;
        public int ingotsProduced;
    }

    [Serializable]
    public class InventorySaveEntry
    {
        public string essenceId; // ItemData.ItemId of any item, not only essences
        public int count;

        /// <summary>
        /// Which slot this stack sat in, for slotted containers. -1 on everything else,
        /// meaning "place it wherever".
        /// </summary>
        public int slotIndex = -1;
    }

    [Serializable]
    public class ObjectiveProgressSaveEntry { public string id; public int count; }

    [Serializable]
    public class PillBuffSaveEntry
    {
        public string type, buffName, pillName;
        public float delta, remaining;
    }

    [Serializable]
    public class PillToleranceSaveEntry
    {
        public string pillId;
        public int count;
        public long windowStartUtcTicks;
    }

    [Serializable]
    public class SpawnerSaveEntry
    {
        public string spawnerId;
        public long collectedAtTicks;
    }

    [Serializable]
    public class BuildingSaveEntry
    {
        public string guid;      // persistent unique ID for this machine instance
        public string machineId; // MachineData.MachineId
        public float posX, posY, posZ;
        public int rotation; // 0-3

        // Scene this machine belongs to ("Universe", "Grotto", "MinorRealm#<seed>").
        public string sceneKey;
    }

    [Serializable]
    public class PipeConnectionSaveEntry
    {
        public string pipeGuid;         // GUID of the pipe itself
        public string sourceGuid;       // GUID of source machine
        public string destGuid;         // GUID of destination machine, or the next pipe in a chain
        public string filterItemId;     // optional filter item
        public int costUnits;           // build cost multiplier paid for the run
        public int routingMode;         // PipeRoutingMode value; 0 remains rounded for older saves

        // A run laid to a free end, waiting to be continued. It has a source but no
        // destination, so the end point is the only way to rebuild its shape.
        public bool openEnd;
        public float endX, endY, endZ;
    }

    [Serializable]
    public class MachineInventorySaveEntry
    {
        public bool standby;       // switched off by the player
        public string machineGuid; // GUID as identifier
        public string recipeId;    // RecipeData.RecipeId of the selected recipe
        public string processingRecipeId; // paid-for batch; may differ from next selected recipe
        public float processingTimer;
        public float processingDuration;
        public List<InventorySaveEntry> inputItems = new List<InventorySaveEntry>();
        public List<InventorySaveEntry> outputItems = new List<InventorySaveEntry>();
    }

    [Serializable]
    public class OreVeinSaveEntry
    {
        public string veinId;
        public int remainingYield;
    }
}
