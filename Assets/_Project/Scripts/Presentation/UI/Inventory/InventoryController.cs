using CultivationGame.Gameplay;
using System.Collections.Generic;
using System.ComponentModel;
using UnityEngine;
using UnityEngine.UIElements;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Gameplay.Factory;
using CultivationGame.Presentation.UI.DataSources;
using CultivationGame.Presentation.UI.RecipeBook;
using CultivationGame.UI;

namespace CultivationGame.Presentation.UI.Inventory
{
    public class InventoryController : MonoBehaviour
    {
        [SerializeField] private InventoryDataSource inventoryData;
        [SerializeField] private MonoBehaviour playerInventory;
        private IInventoryQuery BoundPlayerInventory
        {
            get => playerInventory != null ? playerInventory as IInventoryQuery : null;
            set => playerInventory = value as MonoBehaviour;
        }
        private bool _ownsDataSubscription;
        private VisualElement _panel;
        private ScrollView _grid;
        private VisualElement _detailPanel;
        private Label _detailName;
        private Label _detailType;
        private VisualElement _detailGradeRow;
        private Label _detailGrade;
        private Label _detailQi;
        private Label _detailDesc;
        private Button _detailUseBtn;
        private Button _detailRecipesBtn;
        private int _selectedIndex = -1;
        private InventorySlotData _selectedItem;
        private ItemType? _activeFilter;
        private List<InventorySlotData> _filteredItems = new();

        // Tab buttons
        private Button _tabAll;
        private Button _tabEssences;
        private Button _tabPills;
        private Button _tabMaterials;
        private Button _tabStats;
        private ScrollView _statsPage;
        private bool _showStats;
        private Button _tabRecipes;
        private readonly Dictionary<string, Label> _statValues = new();

        public void InitializeUI(VisualElement root)
        {
            _panel = root.Q<VisualElement>("InventoryPanel");
            _grid = root.Q<ScrollView>("InventoryGrid");
            _detailPanel = root.Q<VisualElement>("ItemDetailPanel");
            _detailName = root.Q<Label>("DetailItemName");
            _detailType = root.Q<Label>("DetailItemType");
            _detailGradeRow = root.Q<VisualElement>("DetailGradeRow");
            _detailGrade = root.Q<Label>("DetailItemGrade");
            _detailQi = root.Q<Label>("DetailItemQi");
            _detailDesc = root.Q<Label>("DetailItemDesc");
            _detailUseBtn = root.Q<Button>("DetailUseBtn");
            _detailRecipesBtn = root.Q<Button>("DetailRecipesBtn");
            if (_detailRecipesBtn != null)
                _detailRecipesBtn.clicked += () => Services.Get<RecipeBookController>()?.Show(_selectedItem.Item);

            var closeBtn = _panel?.Q<Button>("CloseInventoryBtn");
            if (closeBtn != null)
            {
                closeBtn.RegisterCallback<ClickEvent>(e => RequestClose());
                closeBtn.BringToFront();
            }

            _detailUseBtn?.RegisterCallback<ClickEvent>(e => UseSelectedItem());

            // Tab buttons
            _tabAll = root.Q<Button>("TabAll");
            _tabEssences = root.Q<Button>("TabEssences");
            _tabPills = root.Q<Button>("TabPills");
            _tabMaterials = root.Q<Button>("TabMaterials");
            _tabStats = root.Q<Button>("TabStats");
            _tabRecipes = root.Q<Button>("TabRecipes");
            // The recipe book is its own panel now; the tab is a shortcut into it.
            if (_tabRecipes != null) _tabRecipes.clicked += () => Services.Get<RecipeBookController>()?.Show();
            _statsPage = root.Q<ScrollView>("PlayerStatsPage");
            BuildStatsPage();
            _tabStats?.RegisterCallback<ClickEvent>(e => ShowStats());
            _panel?.schedule.Execute(RefreshStats).Every(250);

            _tabAll?.RegisterCallback<ClickEvent>(e => SetFilter(null));
            _tabEssences?.RegisterCallback<ClickEvent>(e => SetFilter(ItemType.Essence));
            _tabPills?.RegisterCallback<ClickEvent>(e => SetFilter(ItemType.Pill));
            _tabMaterials?.RegisterCallback<ClickEvent>(e => SetFilter(ItemType.RawMaterial));

            if (inventoryData != null)
            {
                inventoryData.Inventory = BoundPlayerInventory;
                inventoryData.ResetState();
                inventoryData.Subscribe();
                _ownsDataSubscription = true;
                inventoryData.PropertyChanged += OnPropertyChanged;
            }

            EventBus<PanelStateChangedEvent>.Subscribe(ReceivePanelStateChanged);
            EventBus<PlayerSpawnedEvent>.Unsubscribe(ReceivePlayerSpawned);
            EventBus<PlayerSpawnedEvent>.Subscribe(ReceivePlayerSpawned);
        }

        private void OnDisable()
        {
            if (_ownsDataSubscription && inventoryData != null)
            {
                inventoryData.Unsubscribe();
                inventoryData.PropertyChanged -= OnPropertyChanged;
                _ownsDataSubscription = false;
            }
            EventBus<PanelStateChangedEvent>.Unsubscribe(ReceivePanelStateChanged);
            EventBus<PlayerSpawnedEvent>.Unsubscribe(ReceivePlayerSpawned);
        }

        private void ReceivePlayerSpawned(PlayerSpawnedEvent value) => OnPlayerSpawned(value.Player);

        /// <summary>
        /// The inventory panel survives scene loads but the player does not: after New
        /// Game the old IInventoryQuery is destroyed and the list would keep showing the
        /// previous run's items. Bind to the new player and rebuild.
        /// </summary>
        private void OnPlayerSpawned(GameObject player)
        {
            BoundPlayerInventory = player != null ? player.GetComponent<IInventoryQuery>() : Services.Get<IInventoryQuery>();
            if (inventoryData != null)
            {
                inventoryData.Inventory = BoundPlayerInventory;
                inventoryData.RebuildItems();
            }
        }

        private void ReceivePanelStateChanged(PanelStateChangedEvent value) => OnPanelStateChanged(value.PanelId, value.IsOpen);

        private void OnPanelStateChanged(string panelId, bool isOpen)
        {
            if (panelId != "Inventory") return;

            if (isOpen)
            {
                _selectedIndex = -1;
                _activeFilter = null;
                _showStats = false;
                if (_statsPage != null) _statsPage.style.display = DisplayStyle.None;
                if (_grid != null) _grid.style.display = DisplayStyle.Flex;
                UpdateTabVisuals();
                HideDetail();
                if (_panel != null) _panel.style.display = DisplayStyle.Flex;
                inventoryData?.RebuildItems();
            }
            else
            {
                if (_panel != null) _panel.style.display = DisplayStyle.None;
            }
        }

        private void RequestClose()
        {
            Services.Get<GameStateMachine>()?.ClosePanel("Inventory");
        }

        private void OnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            switch (e.PropertyName)
            {
                case nameof(InventoryDataSource.Items):
                    // The grid is rebuilt on open anyway — skip rebuilds while hidden
                    // so automated extractors don't churn UI elements in the background.
                    if (_panel == null || _panel.style.display == DisplayStyle.None || _showStats) return;
                    ApplyFilterAndRebuild();
                    break;
            }
        }

        private void SetFilter(ItemType? filter)
        {
            _showStats = false;
            if (_statsPage != null) _statsPage.style.display = DisplayStyle.None;
            if (_grid != null) _grid.style.display = DisplayStyle.Flex;
            _activeFilter = filter;
            _selectedIndex = -1;
            HideDetail();
            UpdateTabVisuals();
            ApplyFilterAndRebuild();
        }

        private void UpdateTabVisuals()
        {
            _tabAll?.EnableInClassList("archive-tab--active", !_showStats && _activeFilter == null);
            _tabEssences?.EnableInClassList("archive-tab--active", !_showStats && _activeFilter == ItemType.Essence);
            _tabPills?.EnableInClassList("archive-tab--active", !_showStats && _activeFilter == ItemType.Pill);
            _tabMaterials?.EnableInClassList("archive-tab--active", !_showStats && _activeFilter == ItemType.RawMaterial);
            _tabStats?.EnableInClassList("archive-tab--active", _showStats);
        }

        private void BuildStatsPage()
        {
            if (_statsPage == null) return;
            _statsPage.Clear(); _statValues.Clear();
            void Heading(string text) { var label = new Label(text); label.AddToClassList("player-stat-heading"); _statsPage.Add(label); }
            void Row(string key, string title)
            {
                var row = new VisualElement(); row.AddToClassList("player-stat-row");
                var label = new Label(title); label.AddToClassList("player-stat-key"); row.Add(label);
                var value = new Label { name = "Stat" + key }; value.AddToClassList("player-stat-value"); row.Add(value);
                _statValues[key] = value; _statsPage.Add(row);
            }
            Heading("Cultivation & Qi balance");
            Row("Realm", "Realm"); Row("Qi", "Stored Qi");
            Row("Cultivation", "Cultivation progress"); Row("Study", "Meditation cultivation");
            Row("Passive", "Passive regeneration"); Row("Meditation", "Meditation bonus");
            Row("Demand", "Active machine consumption"); Row("NetPassive", "Balance while exploring");
            Row("NetCurrent", "Balance right now"); Row("Reserve", "Qi reserve at current draw");
            var note = new Label("Crafted pills are the main source of permanent cultivation. " +
                "Meditation adds slow progress and restores usable Qi. Machine " +
                "power, healing and combat spend Qi without consuming cultivation. " +
                "Passive Qi begins at Qi Refinement and grows with your realm.");
            note.AddToClassList("player-stat-note"); _statsPage.Add(note);
            Heading("Body & abilities");
            Row("Health", "Health"); Row("Stamina", "Stamina"); Row("Damage", "Base attack damage (with buffs)");
            Row("Defense", "Damage reduction (with buffs)"); Row("Speed", "Movement speed bonus");
            Row("Leap", "Qi Leap / double jump"); Row("Breakthrough", "Breakthrough success chance");
        }

        private void ShowStats()
        {
            _showStats = true; HideDetail();
            _grid.style.display = DisplayStyle.None; _statsPage.style.display = DisplayStyle.Flex;
            UpdateTabVisuals(); RefreshStats();
        }

        private void RefreshStats()
        {
            if (!_showStats || _panel == null || _panel.style.display == DisplayStyle.None) return;
            var player = PlayerPersistence.Current;
            if (player == null) return;
            var stats = player.GetComponent<IPlayerVitals>();
            var movement = player.GetComponent<PlayerLocomotion>();
            var health = player.GetComponent<HealthSystem>();
            var realm = stats.currentRealm;
            double demand = Services.Get<QiNetwork>() != null ? Services.Get<QiNetwork>().TotalDemand : 0;
            double net = stats.CurrentQiRegenRate - demand;
            void Value(string key, string text) { if (_statValues.TryGetValue(key, out var label)) label.text = text; }
            string Rate(double rate) => $"{rate:+0.00;-0.00;0.00} Qi/s";
            Value("Realm", stats.RealmName); Value("Qi", $"{stats.currentQi:F1} / {stats.MaxQi:F0}");
            Value("Cultivation", $"{stats.cultivationProgress:N0} / {stats.CultivationRequired:N0}");
            Value("Study", $"{stats.MeditationCultivationRate * 60:N1} / min (while meditating)");
            Value("Passive", Rate(stats.PassiveQiRate));
            Value("Meditation", Rate(stats.MeditationBonusRate) + (stats.isMeditating ? " (active)" : " (while meditating)"));
            Value("Demand", $"{demand:F2} Qi/s"); Value("NetPassive", Rate(stats.PassiveQiRate - demand));
            Value("NetCurrent", Rate(net));
            Value("Reserve", net < -.001 ? $"About {stats.currentQi / -net:F0} seconds until empty" : "Sustainable at current consumption");
            Value("Health", health != null ? $"{health.CurrentHealth:F0} / {health.MaxHealth:F0}" : "—");
            Value("Stamina", movement != null ? $"{movement.currentStamina:F0} / {movement.EffectiveMaxStamina:F0}" : "—");
            Value("Damage", $"{(realm != null ? realm.baseDamage : 5) * CultivationBuffs.DamageMultiplier:F1}");
            Value("Defense", $"{(realm != null ? realm.baseDefense : 0) * CultivationBuffs.DefenseMultiplier:F1}");
            Value("Speed", $"{(CultivationBuffs.SpeedMultiplier - 1) * 100:+0;-0;0}%");
            Value("Leap", stats.HasQiLeap ? "Unlocked — press Jump again in the air" : "Unlocks at Qi Refinement");
            // Ask the system rather than recomputing: it owns the bottleneck penalty and
            // accumulated insight, and a stats page that disagreed with the confirm
            // dialog would be worse than showing nothing.
            var breakthrough = Services.Get<CultivationGame.Gameplay.Progression.BreakthroughSystem>();
            if (realm == null || realm.nextRealm == null)
                Value("Breakthrough", "Final realm");
            else if (breakthrough == null)
                Value("Breakthrough", $"{Mathf.Clamp01(realm.breakthroughSuccessRate + CultivationBuffs.BreakthroughBonus):P0}");
            else
            {
                bool bottleneck = CultivationGame.Gameplay.Progression.BreakthroughSystem.IsMajorBoundary(realm);
                string insight = breakthrough.CurrentInsight > 0f ? $"  ·  insight +{breakthrough.CurrentInsight:P0}" : "";
                Value("Breakthrough", $"{breakthrough.SuccessChance(realm):P0}{(bottleneck ? "  ·  BOTTLENECK" : "")}{insight}");
                Value("OnFailure", $"Lose {breakthrough.PendingQiLoss(realm):P0} of your Qi");
            }
        }

        private void ApplyFilterAndRebuild()
        {
            _filteredItems.Clear();

            if (inventoryData?.Items == null) return;

            foreach (var item in inventoryData.Items)
            {
                if (_activeFilter == null || item.ItemType == _activeFilter)
                    _filteredItems.Add(item);
            }

            if (_selectedIndex >= 0)
            {
                _selectedIndex = _filteredItems.FindIndex(i => i.Item == _selectedItem.Item);
                if (_selectedIndex >= 0) { _selectedItem = _filteredItems[_selectedIndex]; ShowDetail(_selectedItem); }
                else { _selectedItem = default; HideDetail(); }
            }

            RebuildGrid();
        }

        private void RebuildGrid()
        {
            if (_grid == null) return;

            _grid.contentContainer.Clear();

            if (_filteredItems.Count == 0)
            {
                var empty = new Label(_activeFilter == null ? "Your inventory is empty. Gather resources with E."
                    : "No items in this category.");
                empty.name = "InventoryEmptyState";
                empty.AddToClassList("inventory-empty-state");
                _grid.contentContainer.Add(empty);
            }

            for (int i = 0; i < _filteredItems.Count; i++)
            {
                var data = _filteredItems[i];
                int index = i;

                var slot = new VisualElement();
                slot.tooltip = data.Name + " ×" + data.Quantity;
                slot.userData = data.Item;
                slot.AddToClassList("shelf-slot");

                // Quantity badge
                if (data.Quantity > 1)
                {
                    var qty = new Label { text = $"x{data.Quantity}" };
                    qty.AddToClassList("shelf-slot__qty");
                    slot.Add(qty);
                }

                // Item icon
                var icon = new VisualElement();
                icon.AddToClassList("shelf-slot__icon");
                if (data.Icon != null)
                    icon.style.backgroundImage = new StyleBackground(data.Icon);
                slot.Add(icon);

                var caption = new Label(data.Name);
                caption.AddToClassList("shelf-slot__name");
                slot.Add(caption);

                // Jade platform
                var platform = new VisualElement();
                platform.AddToClassList("shelf-slot__platform");
                slot.Add(platform);
                slot.Q<Label>(className: "shelf-slot__qty")?.BringToFront();

                // Selection
                slot.RegisterCallback<ClickEvent>(e => SelectSlot(index));

                if (index == _selectedIndex)
                    slot.AddToClassList("shelf-slot--selected");

                _grid.contentContainer.Add(slot);
            }
        }

        private void SelectSlot(int index)
        {
            if (index < 0 || index >= _filteredItems.Count) return;

            _selectedIndex = index;
            _selectedItem = _filteredItems[index];

            // Update selection visuals
            int i = 0;
            foreach (var slot in _grid.contentContainer.Children())
            {
                slot.EnableInClassList("shelf-slot--selected", i == index);
                i++;
            }

            ShowDetail(_selectedItem);
        }

        private void ShowDetail(InventorySlotData data)
        {
            if (_detailPanel == null) return;

            _detailPanel.style.display = DisplayStyle.Flex;

            // Name: prefer type-specific name, fall back to generic
            string displayName = data.Name;
            if (data.Item is PillData pill && !string.IsNullOrEmpty(pill.pillName))
                displayName = pill.pillName;

            if (_detailName != null) _detailName.text = displayName;
            if (_detailType != null) _detailType.text = data.ItemType.ToString();
            if (_detailQi != null)
                _detailQi.text = data.Item is PillData dose ? $"{dose.qiBoost:N0} restored" : data.Item != null
                ? data.Item.qiValue.ToString() : "0";

            // Description
            if (_detailDesc != null)
                _detailDesc.text = data.Item != null ? data.Item.description : "";
            if (_detailDesc != null && data.Item is PillData cultivationPill && cultivationPill.cultivationBoost > 0)
                _detailDesc.text = $"+{cultivationPill.cultivationBoost:N0} permanent cultivation per dose.\n" +
                    (cultivationPill.requiredRealm != null ? $"Requires {cultivationPill.requiredRealm.realmName}.\n" : "") +
                    "Cultivation potency does not diminish with repeated use.\n\n" + _detailDesc.text;

            // Grade row: only for pills
            bool isPill = data.Item is PillData;
            if (_detailGradeRow != null)
                _detailGradeRow.style.display = isPill ? DisplayStyle.Flex : DisplayStyle.None;

            if (isPill)
            {
                var pillData = (PillData)data.Item;
                if (_detailGrade != null)
                    _detailGrade.text = pillData.grade.ToString();
                if (_detailUseBtn != null)
                    _detailUseBtn.text = $"Use (Grade: {pillData.grade})";
            }
            else
            {
                if (_detailUseBtn != null)
                    _detailUseBtn.text = "Use";
            }

            // Use button: only for Essence/Pill
            bool usable = data.ItemType == ItemType.Essence || data.ItemType == ItemType.Pill;
            if (_detailUseBtn != null)
                _detailUseBtn.style.display = usable ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void HideDetail()
        {
            if (_detailPanel != null)
                _detailPanel.style.display = DisplayStyle.None;
        }

        private void UseSelectedItem()
        {
            if (BoundPlayerInventory == null || _selectedItem.Item == null) return;

            if (_selectedItem.Item is PillData pill)
                BoundPlayerInventory.UsePill(pill);
            else if (_selectedItem.Item is EssenceData essence)
                BoundPlayerInventory.UseEssence(essence);
        }
    }
}
