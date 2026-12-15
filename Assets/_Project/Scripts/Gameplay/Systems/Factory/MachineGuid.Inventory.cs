using CultivationGame.Core;
using System.Collections.Generic;
using CultivationGame.Data;

namespace CultivationGame.Systems
{
    /// <summary>One persistence participant per placed machine, including storage and pipes.</summary>
    public partial class MachineGuid : ISaveable
    {
        public string SaveKey => "machine/" + Guid;
        public int Order => 20;

        private List<ItemData> allItems;
        private RecipeDatabase recipeDatabase;

        public void BindCatalog(List<ItemData> items, RecipeDatabase recipes)
        {
            allItems = items;
            recipeDatabase = recipes;
        }

        public object Capture()
        {
            var connectable = GetComponent<IMachineConnectable>();
            if (connectable == null) return null;
            var input = connectable.InputInventory;
            // A chest exposes one store as both input and output on purpose, so pipes
            // push and pull from the slots the player sees. Persist that store once.
            var output = ReferenceEquals(connectable.OutputInventory, input)
                ? null : connectable.OutputInventory;
            string recipeId = (connectable is BaseMachine bm && bm.CurrentRecipe != null)
                ? bm.CurrentRecipe.RecipeId : null;

            bool hasContent = recipeId != null
                || (connectable is BaseMachine active && (active.IsProcessing || active.IsStandby))
                || (input != null && input.TotalCount() > 0)
                || (output != null && output.TotalCount() > 0);

            if (!hasContent) return null;

            var entry = new MachineInventorySaveEntry
            {
                machineGuid = Guid,
                recipeId = recipeId,
                standby = connectable is BaseMachine controlled && controlled.IsStandby
            };

            if (connectable is BaseMachine processing && processing.IsProcessing && processing.ProcessingRecipe != null)
            {
                entry.processingRecipeId = processing.ProcessingRecipe.RecipeId;
                entry.processingTimer = processing.ProcessingTimer;
                entry.processingDuration = processing.ProcessingDuration;
            }

            WriteBuffer(input, entry.inputItems);
            WriteBuffer(output, entry.outputItems);

            return entry;
        }

        public void Restore(object snapshot)
        {
            if (snapshot is not MachineInventorySaveEntry invEntry || invEntry.machineGuid != Guid)
                throw new System.ArgumentException("Wrong inventory snapshot for " + SaveKey);
            var connectable = GetComponent<IMachineConnectable>();
            if (connectable == null) throw new System.InvalidOperationException("No machine at " + SaveKey);
            if (connectable is BaseMachine controlled) controlled.SetStandby(invEntry.standby);

            // Restore recipe
            if (!string.IsNullOrEmpty(invEntry.recipeId) && connectable is BaseMachine bm)
            {
                var recipe = FindRecipeByName(invEntry.recipeId);
                if (recipe != null) bm.SetRecipe(recipe);
            }

            if (!string.IsNullOrEmpty(invEntry.processingRecipeId) && connectable is BaseMachine processing)
                processing.RestoreProcessing(FindRecipeByName(invEntry.processingRecipeId),
                    invEntry.processingTimer, invEntry.processingDuration);

            // Older mergers stored their only buffer as output. New routing
            // nodes expose one shared buffer and serialize it as input.
            var inputItems = connectable is Merger && (invEntry.inputItems == null || invEntry.inputItems.Count == 0)
                ? invEntry.outputItems : invEntry.inputItems;
            RestoreBuffer(connectable.InputInventory, inputItems);

            // Skipped for a chest, whose single store was already restored above —
            // reloading it from the empty output list would wipe it.
            if (!ReferenceEquals(connectable.OutputInventory, connectable.InputInventory))
                RestoreBuffer(connectable.OutputInventory, invEntry.outputItems);
        }

        private RecipeData FindRecipeByName(string recipeName)
        {
            if (recipeDatabase == null || recipeDatabase.allRecipes == null) return null;
            return recipeDatabase.allRecipes.Find(r => r != null && r.MatchesSaveId(recipeName));
        }

        /// <summary>
        /// Writes a buffer out. A slotted container records which slot each stack sat
        /// in, so a chest the player arranged comes back arranged; a flat buffer just
        /// records totals, as it has no placement to preserve.
        /// </summary>
        private static void WriteBuffer(IItemBuffer buffer, List<InventorySaveEntry> into)
        {
            if (buffer == null) return;

            if (buffer is SlotInventory slots)
            {
                for (int i = 0; i < slots.SlotCount; i++)
                {
                    var slot = slots.GetSlot(i);
                    if (slot.IsEmpty) continue;
                    into.Add(new InventorySaveEntry { essenceId = slot.Item.ItemId, count = slot.Count, slotIndex = i });
                }
                return;
            }

            foreach (var kvp in buffer.GetSnapshot())
                into.Add(new InventorySaveEntry { essenceId = kvp.Key.ItemId, count = kvp.Value, slotIndex = -1 });
        }

        private void RestoreBuffer(IItemBuffer buffer, List<InventorySaveEntry> entries)
        {
            if (buffer == null || entries == null || entries.Count == 0) return;

            if (buffer is SlotInventory slots)
            {
                var placed = new List<(int, ItemData, int)>(entries.Count);
                foreach (var entry in entries)
                {
                    var item = ResolveItem(entry.essenceId);
                    if (item != null) placed.Add((entry.slotIndex, item, entry.count));
                }
                slots.LoadSlots(placed);
                return;
            }

            buffer.LoadFrom(ResolveItems(entries));
        }

        private ItemData ResolveItem(string saveId)
            => allItems?.Find(i => i != null && i.MatchesSaveId(saveId));

        private Dictionary<ItemData, int> ResolveItems(List<InventorySaveEntry> entries)
        {
            var result = new Dictionary<ItemData, int>();
            foreach (var entry in entries)
            {
                var item = allItems?.Find(i => i != null && i.MatchesSaveId(entry.essenceId));
                if (item != null) result[item] = entry.count;
            }
            return result;
        }
    }
}
