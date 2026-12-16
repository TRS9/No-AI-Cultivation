using System;
using System.Collections.Generic;
using CultivationGame.Data;
using CultivationGame.Simulation.Factory;

namespace CultivationGame.Simulation
{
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

        // A missing profile in a legacy save defers simulation until that scene has been visited.
        public FactoryProfile factory;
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
