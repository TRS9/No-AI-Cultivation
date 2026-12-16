using System.Collections.Generic;
using System.ComponentModel;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Unity.Properties;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Presentation.UI.DataSources;
using CultivationGame.Presentation.UI.RecipeBook;
using CultivationGame.UI;

namespace CultivationGame.Presentation.UI.Crafting
{
    public class CraftingController : MonoBehaviour
    {
        [SerializeField] private CraftingDataSource craftingData;
        [SerializeField] private RecipeDatabase recipeDatabase;

        private VisualElement _panel;
        private ListView _recipeList;
        private Button _craftBtn;
        private ProgressBar _craftProgress;
        private int _openedFrame;
        private bool _ownsDataSubscription;
        private Label _requirements;
        private Label _facts;
        private TextField _search;

        /// <summary>
        /// What the list actually shows. Points at the data source's list while the search
        /// box is empty, so filtering costs nothing until the player types.
        /// </summary>
        private List<RecipeSlotData> _visible;
        private readonly List<RecipeSlotData> _filtered = new List<RecipeSlotData>();

        public void InitializeUI(VisualElement root)
        {
            _panel = root.Q<VisualElement>("CraftingPanel");
            _recipeList = root.Q<ListView>("RecipeList");
            _craftBtn = root.Q<Button>("CraftBtn");
            _craftProgress = root.Q<ProgressBar>("CraftProgress");
            _requirements = root.Q<Label>("CraftRequirements");
            _facts = root.Q<Label>("CraftFacts");
            _search = root.Q<TextField>("RecipeSearch");
            if (_search != null)
            {
                // textEdition.placeholder keeps the hint out of the actual value.
                _search.textEdition.placeholder = "Search recipes…";
                _search.RegisterValueChangedCallback(e => ApplyFilter(e.newValue));
            }

            _craftBtn?.RegisterCallback<ClickEvent>(OnCraftClicked);
            var closeBtn = _panel?.Q<Button>("CloseCraftingBtn");
            if (closeBtn != null)
            {
                closeBtn.RegisterCallback<ClickEvent>(e => RequestClose());
                closeBtn.BringToFront(); // absolute-positioned: later siblings (the labels) were picked instead
            }

            SetupRecipeList();

            // The table only lists what it can refine; the book explains where every ingredient comes from.
            root.Q<Button>("OpenRecipeBookBtn")?.RegisterCallback<ClickEvent>(e =>
                Services.Get<RecipeBookController>()?.Show(craftingData != null && craftingData.SelectedRecipe != null
                    ? craftingData.SelectedRecipe.outputs[0].item : null, MachineType.None));

            if (craftingData != null)
            {
                craftingData.RecipeDatabase = recipeDatabase;
                craftingData.ResetState();
                craftingData.Subscribe();
                _ownsDataSubscription = true;

                // Declarative bindings via UI Toolkit data binding
                var craftingRight = root.Q<VisualElement>("CraftingRight");
                craftingRight.dataSource = craftingData;

                root.Q<Label>("RecipeName")?.SetBinding("text", new DataBinding
                {
                    dataSourcePath = new PropertyPath(nameof(CraftingDataSource.SelectedRecipeName)),
                    bindingMode = BindingMode.ToTarget
                });

                root.Q<Label>("RecipeDesc")?.SetBinding("text", new DataBinding
                {
                    dataSourcePath = new PropertyPath(nameof(CraftingDataSource.SelectedRecipeDescription)),
                    bindingMode = BindingMode.ToTarget
                });

                root.Q<Label>("RecipeInputs")?.SetBinding("text", new DataBinding
                {
                    dataSourcePath = new PropertyPath(nameof(CraftingDataSource.InputsText)),
                    bindingMode = BindingMode.ToTarget
                });

                root.Q<Label>("RecipeOutputs")?.SetBinding("text", new DataBinding
                {
                    dataSourcePath = new PropertyPath(nameof(CraftingDataSource.OutputsText)),
                    bindingMode = BindingMode.ToTarget
                });

                _craftProgress?.SetBinding("value", new DataBinding
                {
                    dataSourcePath = new PropertyPath(nameof(CraftingDataSource.CraftProgress)),
                    bindingMode = BindingMode.ToTarget
                });

                // Manual bindings for properties that need logic
                craftingData.PropertyChanged += OnPropertyChanged;
            }

            EventBus<CraftingStationInteractedEvent>.Subscribe(OnStationInteracted);
            EventBus<PanelStateChangedEvent>.Subscribe(ReceivePanelStateChanged);
            SceneManager.sceneLoaded += OnSceneLoaded;
            RefreshView();
        }

        private void OnDisable()
        {
            if (_ownsDataSubscription && craftingData != null)
            {
                craftingData.Unsubscribe();
                craftingData.PropertyChanged -= OnPropertyChanged;
                _ownsDataSubscription = false;
            }
            EventBus<CraftingStationInteractedEvent>.Unsubscribe(OnStationInteracted);
            EventBus<PanelStateChangedEvent>.Unsubscribe(ReceivePanelStateChanged);
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (CultivationGame.Core.UniverseLayers.IsLayer(scene)) return;
            // Hand crafting is scene-local; a cancelled old coroutine must not leave
            // the persistent panel stuck in its "crafting" state after a restart/travel.
            if (mode == LoadSceneMode.Single) craftingData?.ResetState();
        }

        private void OnStationInteracted(CraftingStationInteractedEvent _)
        {
            Services.Get<GameStateMachine>()?.OpenPanel("Crafting");
        }

        private void ReceivePanelStateChanged(PanelStateChangedEvent value) => OnPanelStateChanged(value.PanelId, value.IsOpen);

        private void OnPanelStateChanged(string panelId, bool isOpen)
        {
            if (panelId != "Crafting") return;

            if (isOpen)
            {
                if (_panel != null) _panel.style.display = DisplayStyle.Flex;
                craftingData?.BuildRecipeList();
                RefreshView();
                _openedFrame = Time.frameCount;
            }
            else
            {
                if (_panel != null) _panel.style.display = DisplayStyle.None;
            }
        }

        private void OnCraftClicked(ClickEvent evt) => craftingData?.TryCraftSelected();

        private void RequestClose()
        {
            Services.Get<GameStateMachine>()?.ClosePanel("Crafting");
        }

        private void OnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            RefreshView();
            switch (e.PropertyName)
            {
                case nameof(CraftingDataSource.CanCraft):
                    if (_craftBtn != null) _craftBtn.SetEnabled(craftingData.CanCraft);
                    break;
                case nameof(CraftingDataSource.CraftBlockReason):
                    break;
                case nameof(CraftingDataSource.IsCrafting):
                    if (_craftProgress != null)
                        _craftProgress.style.display = craftingData.IsCrafting
                            ? DisplayStyle.Flex : DisplayStyle.None;
                    break;
                case nameof(CraftingDataSource.Recipes):
                    // Re-apply the active search instead of resetting to the full list,
                    // or every crafted item would wipe what the player typed.
                    ApplyFilter(_search != null ? _search.value : null);
                    break;
            }
        }

        private void RefreshView()
        {
            if (craftingData == null) return;
            if (_craftBtn != null)
            {
                _craftBtn.SetEnabled(craftingData.CanCraft && !craftingData.IsCrafting);
                _craftBtn.text = craftingData.IsCrafting ? "Refining…" : "Refine";
            }
            if (_requirements != null) _requirements.text = craftingData.SelectedRecipe == null
                ? "Select a recipe to see its ingredients." : craftingData.CraftBlockReason;
            var recipe = craftingData.SelectedRecipe;
            if (_facts != null) _facts.text = recipe == null ? "" :
                $"{recipe.craftingDuration:0.#} seconds  ·  {recipe.ScaledQiCost:N0} Qi  ·  {recipe.successRate * 100:0}% success";
            if (_craftProgress != null)
                _craftProgress.style.display = craftingData.IsCrafting ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void SetupRecipeList()
        {
            if (_recipeList == null) return;

            _recipeList.makeItem = () =>
            {
                var slot = new Label();
                slot.AddToClassList("recipe-slot");
                return slot;
            };

            _recipeList.bindItem = (element, index) =>
            {
                var source = _visible ?? craftingData?.Recipes;
                if (source == null || index >= source.Count) return;
                var data = source[index];
                var label = element as Label;
                if (label != null) label.text = data.Name;
                element.EnableInClassList("recipe-slot--disabled", !data.CanCraft);
            };

            _recipeList.selectionChanged += items =>
            {
                foreach (var item in items)
                {
                    if (item is RecipeSlotData slot)
                        craftingData.SelectRecipe(slot.Recipe);
                }
            };

            _visible = craftingData?.Recipes;
            _recipeList.itemsSource = _visible;
        }

        /// <summary>
        /// Narrows the recipe list to name matches. The progression added enough recipes
        /// that scrolling to find one became the slowest part of crafting.
        /// </summary>
        private void ApplyFilter(string query)
        {
            var all = craftingData?.Recipes;
            if (all == null) return;

            if (string.IsNullOrWhiteSpace(query))
            {
                _visible = all;
            }
            else
            {
                _filtered.Clear();
                foreach (var slot in all)
                {
                    if (slot.Name != null &&
                        slot.Name.IndexOf(query.Trim(), System.StringComparison.OrdinalIgnoreCase) >= 0)
                        _filtered.Add(slot);
                }
                _visible = _filtered;
            }

            if (_recipeList == null) return;
            _recipeList.itemsSource = _visible;
            _recipeList.RefreshItems();
            // Keep the selection visible when it survives the filter, clear the highlight when it doesn't.
            _recipeList.SetSelectionWithoutNotify(
                new[] { _visible.FindIndex(r => r.Recipe == craftingData.SelectedRecipe) });
        }
    }
}
