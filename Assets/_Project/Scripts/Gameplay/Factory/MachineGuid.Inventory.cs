using CultivationGame.Core;
using System.Collections.Generic;
using CultivationGame.Data;
using CultivationGame.Simulation;
using CultivationGame.Simulation.Factory;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Factory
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

            InventoryArchive.Write(input, entry.inputItems);
            InventoryArchive.Write(output, entry.outputItems);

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
            InventoryArchive.Read(connectable.InputInventory, inputItems, ResolveItem);

            // Skipped for a chest, whose single store was already restored above —
            // reloading it from the empty output list would wipe it.
            if (!ReferenceEquals(connectable.OutputInventory, connectable.InputInventory))
                InventoryArchive.Read(connectable.OutputInventory, invEntry.outputItems, ResolveItem);
        }

        private RecipeData FindRecipeByName(string recipeName)
        {
            if (recipeDatabase == null || recipeDatabase.allRecipes == null) return null;
            return recipeDatabase.allRecipes.Find(r => r != null && r.MatchesSaveId(recipeName));
        }

        private ItemData ResolveItem(string saveId)
            => allItems?.Find(i => i != null && i.MatchesSaveId(saveId));
    }
}
