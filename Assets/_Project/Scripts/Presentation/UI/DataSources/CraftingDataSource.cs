using CultivationGame.Gameplay;
using System;
using System.Collections.Generic;
using System.ComponentModel; // Hinzugefügt für INotifyPropertyChanged
using System.Text;
using UnityEngine;
using Unity.Properties;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Systems;
using CultivationGame.UI;

namespace CultivationGame.Presentation.UI.DataSources
{
    [Serializable]
    public struct RecipeSlotData
    {
        public RecipeData Recipe;
        public string Name;
        public bool CanCraft;
    }

    [CreateAssetMenu(menuName = "Cultivation/UI/Crafting Data Source")]
    // Geändert: INotifyPropertyChanged
    public class CraftingDataSource : ScriptableObject, INotifyPropertyChanged
    {
        // Geändert: Standard PropertyChangedEventHandler
        public event PropertyChangedEventHandler PropertyChanged;

        private string _selectedRecipeName = "";
        private string _selectedRecipeDescription = "";
        private string _inputsText = "";
        private string _outputsText = "";
        private bool _canCraft;
        private bool _isCrafting;
        private float _craftProgress;

        [CreateProperty]
        public string SelectedRecipeName
        {
            get => _selectedRecipeName;
            private set
            {
                if (_selectedRecipeName == value) return;
                _selectedRecipeName = value;
                Notify(nameof(SelectedRecipeName));
            }
        }

        [CreateProperty]
        public string SelectedRecipeDescription
        {
            get => _selectedRecipeDescription;
            private set
            {
                if (_selectedRecipeDescription == value) return;
                _selectedRecipeDescription = value;
                Notify(nameof(SelectedRecipeDescription));
            }
        }

        [CreateProperty]
        public string InputsText
        {
            get => _inputsText;
            private set
            {
                if (_inputsText == value) return;
                _inputsText = value;
                Notify(nameof(InputsText));
            }
        }

        [CreateProperty]
        public string OutputsText
        {
            get => _outputsText;
            private set
            {
                if (_outputsText == value) return;
                _outputsText = value;
                Notify(nameof(OutputsText));
            }
        }

        [CreateProperty] // Hinzugefügt für Binding im UI Builder (z.B. Button Enable/Disable)
        public bool CanCraft
        {
            get => _canCraft;
            private set
            {
                if (_canCraft == value) return;
                _canCraft = value;
                Notify(nameof(CanCraft));
            }
        }

        [CreateProperty] // Hinzugefügt für Binding
        public bool IsCrafting
        {
            get => _isCrafting;
            private set
            {
                if (_isCrafting == value) return;
                _isCrafting = value;
                Notify(nameof(IsCrafting));
            }
        }

        [CreateProperty]
        public float CraftProgress
        {
            get => _craftProgress;
            private set
            {
                if (Mathf.Approximately(_craftProgress, value)) return;
                _craftProgress = value;
                Notify(nameof(CraftProgress));
            }
        }

        private string _craftBlockReason = "";
        [CreateProperty]
        public string CraftBlockReason
        {
            get => _craftBlockReason;
            private set
            {
                if (_craftBlockReason == value) return;
                _craftBlockReason = value;
                Notify(nameof(CraftBlockReason));
            }
        }

        [CreateProperty] // Hinzugefügt für Binding der ListView
        public List<RecipeSlotData> Recipes { get; private set; } = new();

        public RecipeData SelectedRecipe { get; private set; }

        [NonSerialized] public RecipeDatabase RecipeDatabase;
        public MachineType FilterMachine = MachineType.None;

        // Geändert: Nutzt jetzt PropertyChangedEventArgs
        private void Notify(string name)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        public void Subscribe()
        {
            EventBus<InventoryChangedEvent>.Subscribe(ReceiveInventoryChanged);
            EventBus<QiChangedEvent>.Subscribe(ReceiveQiChanged);
            EventBus<RealmChangedEvent>.Subscribe(ReceiveRealmChanged);
            EventBus<CraftingStartedEvent>.Subscribe(ReceiveCraftingStarted);
            EventBus<CraftingCompletedEvent>.Subscribe(ReceiveCraftingCompleted);
            EventBus<CraftingFailedEvent>.Subscribe(ReceiveCraftingFailed);
            EventBus<CraftingProgressChangedEvent>.Subscribe(ReceiveCraftingProgressChanged);
        }

        public void Unsubscribe()
        {
            EventBus<InventoryChangedEvent>.Unsubscribe(ReceiveInventoryChanged);
            EventBus<QiChangedEvent>.Unsubscribe(ReceiveQiChanged);
            EventBus<RealmChangedEvent>.Unsubscribe(ReceiveRealmChanged);
            EventBus<CraftingStartedEvent>.Unsubscribe(ReceiveCraftingStarted);
            EventBus<CraftingCompletedEvent>.Unsubscribe(ReceiveCraftingCompleted);
            EventBus<CraftingFailedEvent>.Unsubscribe(ReceiveCraftingFailed);
            EventBus<CraftingProgressChangedEvent>.Unsubscribe(ReceiveCraftingProgressChanged);
        }

        public void ResetState()
        {
            SelectedRecipe = null;
            SelectedRecipeName = "";
            SelectedRecipeDescription = "";
            InputsText = "";
            OutputsText = "";
            CraftBlockReason = "";
            CanCraft = false;
            IsCrafting = false;
            CraftProgress = 0f;
            Recipes.Clear();
            Notify(nameof(Recipes));
        }

        public void BuildRecipeList()
        {
            Recipes.Clear();
            var recipes = RecipeDatabase != null
                ? RecipeDatabase.GetRecipesForMachine(FilterMachine)
                : new List<RecipeData>();

            foreach (var recipe in recipes)
            {
                if (recipe == null || !recipe.IsValid || recipe.hideFromPlayerMenu) continue;
                bool canCraft = Services.Get<ICraftingQuery>() != null && Services.Get<ICraftingQuery>().CanCraft(recipe);
                Recipes.Add(new RecipeSlotData
                {
                    Recipe = recipe,
                    Name = recipe.recipeName,
                    CanCraft = canCraft
                });
            }

            if (Recipes.Count > 0)
                SelectRecipe(Recipes.Exists(r => r.Recipe == SelectedRecipe) ? SelectedRecipe : Recipes[0].Recipe);
            Notify(nameof(Recipes));
        }

        public void SelectRecipe(RecipeData recipe)
        {
            if (recipe == null || !recipe.IsValid) return;
            SelectedRecipe = recipe;
            SelectedRecipeName = recipe.recipeName;
            SelectedRecipeDescription = recipe.description;

            var sb = new StringBuilder();
            foreach (var i in recipe.inputs)
            {
                int have = 0;
                Services.Get<ICraftingQuery>()?.Inventory?.GetItems().TryGetValue(i.item, out have);
                sb.AppendLine($"{DisplayName(i.item)}  {have}/{i.amount}");
            }
            InputsText = sb.ToString();

            sb.Clear();
            foreach (var o in recipe.outputs)
                sb.AppendLine($"{DisplayName(o.item)} ×{o.amount}");
            OutputsText = sb.ToString();

            CanCraft = !IsCrafting && Services.Get<ICraftingQuery>() != null && Services.Get<ICraftingQuery>().CanCraft(recipe);
            CraftBlockReason = Services.Get<ICraftingQuery>() != null ? (Services.Get<ICraftingQuery>().DescribeBlock(recipe) ?? "") : "";
        }

        private void ReceiveInventoryChanged(InventoryChangedEvent value) => RefreshCraftableState();

        private void RefreshCraftableState()
        {
            // Runs on every inventory change — pointless while the panel is closed,
            // since BuildRecipeList recomputes everything on open.
            if (Services.Get<GameStateMachine>() == null || !Services.Get<GameStateMachine>().IsPanelOpen("Crafting"))
                return;

            bool changed = false;
            for (int i = 0; i < Recipes.Count; i++)
            {
                var slot = Recipes[i];
                bool canCraft = Services.Get<ICraftingQuery>() != null && Services.Get<ICraftingQuery>().CanCraft(slot.Recipe);
                changed |= slot.CanCraft != canCraft;
                slot.CanCraft = canCraft;
                Recipes[i] = slot;
            }
            if (changed) Notify(nameof(Recipes));

            if (SelectedRecipe != null)
                SelectRecipe(SelectedRecipe);
        }

        private void ReceiveCraftingStarted(CraftingStartedEvent value) => HandleCraftingStarted(value.Recipe);

        private void HandleCraftingStarted(RecipeData recipe)
        {
            IsCrafting = true;
            CanCraft = false;
            CraftProgress = 0f;
            CraftBlockReason = "Refining in progress…";
        }

        private void ReceiveCraftingCompleted(CraftingCompletedEvent value) => HandleCraftingDone(value.Recipe);

        private void ReceiveCraftingFailed(CraftingFailedEvent value) => HandleCraftingDone(value.Recipe);

        private void HandleCraftingDone(RecipeData recipe)
        {
            IsCrafting = false;
            CraftProgress = 0f;
            RefreshCraftableState();
        }

        private void ReceiveCraftingProgressChanged(CraftingProgressChangedEvent value) =>
            HandleCraftingProgress(value.Recipe, value.Progress);

        private void HandleCraftingProgress(RecipeData recipe, float normalizedProgress)
        {
            CraftProgress = normalizedProgress * 100f;
        }

        public void TryCraftSelected()
        {
            if (SelectedRecipe == null || IsCrafting) return;
            Services.Get<ICraftingQuery>()?.TryCraft(SelectedRecipe);
        }

        private void ReceiveQiChanged(QiChangedEvent value) => HandleQiChanged(value.Current, value.Max);

        private void HandleQiChanged(double current, double max) => RefreshCraftableState();
        private void ReceiveRealmChanged(RealmChangedEvent value) => HandleRealmChanged(value.RealmName, value.SubStage);

        private void HandleRealmChanged(string realm, string subStage) => RefreshCraftableState();

        private static string DisplayName(ItemData item) => item is PillData pill ? pill.pillName :
            item is RawMaterialData raw ? raw.materialName : item != null ? item.name : "?";
    }
}
