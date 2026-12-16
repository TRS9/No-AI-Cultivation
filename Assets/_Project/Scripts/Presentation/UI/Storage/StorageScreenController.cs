using CultivationGame.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Systems;
using CultivationGame.Player;
using CultivationGame.Gameplay.Factory;
using CultivationGame.UI;

namespace CultivationGame.Presentation.UI.Storage
{
    /// <summary>
    /// The chest screen: the container's slots on the left, the player's items on the
    /// right, click a stack to move it across. Opens when the player interacts with a
    /// <see cref="StorageContainer"/>; barrels and production machines keep using the
    /// machine inspect panel. Managed by GameStateMachine with panel ID "Storage".
    /// </summary>
    public class StorageScreenController : MonoBehaviour
    {
        private const string PanelId = "Storage";

        [SerializeField] private MonoBehaviour playerInventory;
        private IInventoryQuery BoundPlayerInventory
        {
            get => playerInventory != null ? playerInventory as IInventoryQuery : null;
            set => playerInventory = value as MonoBehaviour;
        }

        private VisualElement _root;
        private VisualElement _panel;
        private Label _nameLabel;
        private Label _subtitleLabel;
        private Label _itemLabel;
        private ScrollView _containerGrid;
        private ScrollView _playerGrid;
        private Button _closeButton;
        private Button _takeAllButton;
        private Button _depositAllButton;
        private Button _sortButton;
        private Button _quickStackButton;

        private StorageContainer _container;
        private bool _dirty;

        public void InitializeUI(VisualElement root)
        {
            _root = root;
            TryBindPanel();
        }

        private void OnEnable()
        {
            EventBus<MachineInteractedEvent>.Unsubscribe(ReceiveMachineInteracted);
            EventBus<MachineInteractedEvent>.Subscribe(ReceiveMachineInteracted);
            EventBus<PanelStateChangedEvent>.Unsubscribe(ReceivePanelStateChanged);
            EventBus<PanelStateChangedEvent>.Subscribe(ReceivePanelStateChanged);
            EventBus<InventoryChangedEvent>.Unsubscribe(ReceiveInventoryChanged);
            EventBus<InventoryChangedEvent>.Subscribe(ReceiveInventoryChanged);
            EventBus<PlayerSpawnedEvent>.Unsubscribe(ReceivePlayerSpawned);
            EventBus<PlayerSpawnedEvent>.Subscribe(ReceivePlayerSpawned);
        }

        private void OnDisable()
        {
            EventBus<MachineInteractedEvent>.Unsubscribe(ReceiveMachineInteracted);
            EventBus<PanelStateChangedEvent>.Unsubscribe(ReceivePanelStateChanged);
            EventBus<InventoryChangedEvent>.Unsubscribe(ReceiveInventoryChanged);
            EventBus<PlayerSpawnedEvent>.Unsubscribe(ReceivePlayerSpawned);
            Unbind();
        }

        private void Start()
        {
            if (_panel == null) TryBindPanel();
            if (BoundPlayerInventory == null) BoundPlayerInventory = Services.Get<IInventoryQuery>();
        }

        private void ReceivePlayerSpawned(PlayerSpawnedEvent value) => OnPlayerSpawned(value.Player);

        private void OnPlayerSpawned(GameObject player)
        {
            BoundPlayerInventory = player != null ? player.GetComponent<IInventoryQuery>() : null;
            if (_container != null) RequestClose(); // the open chest belonged to the old scene
        }

        private bool TryBindPanel()
        {
            if (_panel != null) return true;

            var root = _root ?? Services.Get<UIManager>()?.Root;
            if (root == null) return false;
            _root = root;

            _panel = root.Q<VisualElement>("StoragePanel");
            if (_panel == null)
            {
                Debug.LogWarning("[StorageScreenController] 'StoragePanel' not found in the UI root — will retry on next interaction.");
                return false;
            }

            _nameLabel = _panel.Q<Label>("StorageName");
            _subtitleLabel = _panel.Q<Label>("StorageSubtitle");
            _itemLabel = _panel.Q<Label>("StorageItemInfo");
            _containerGrid = _panel.Q<ScrollView>("StorageGrid");
            _playerGrid = _panel.Q<ScrollView>("StoragePlayerGrid");
            _closeButton = _panel.Q<Button>("StorageCloseButton");
            _takeAllButton = _panel.Q<Button>("StorageTakeAll");
            _depositAllButton = _panel.Q<Button>("StorageDepositAll");

            _sortButton = _panel.Q<Button>("StorageSort");
            _quickStackButton = _panel.Q<Button>("StorageQuickStack");

            if (_closeButton != null) _closeButton.clicked += RequestClose;
            if (_takeAllButton != null) _takeAllButton.clicked += TakeAll;
            if (_depositAllButton != null) _depositAllButton.clicked += DepositAll;
            if (_sortButton != null) _sortButton.clicked += SortContainer;
            if (_quickStackButton != null) _quickStackButton.clicked += QuickStack;

            _panel.style.display = DisplayStyle.None;
            return true;
        }

        // ------------------------------------------------------------------ //
        //  Open / close
        // ------------------------------------------------------------------ //

        private void ReceiveMachineInteracted(MachineInteractedEvent value) =>
            OnMachineInteracted(value.Machine.Resolve<UnityEngine.MonoBehaviour>());

        private void OnMachineInteracted(MonoBehaviour machine)
        {
            if (machine is not StorageContainer container) return;
            if (_panel == null && !TryBindPanel()) return;

            Unbind();
            _container = container;
            _container.Slots.OnChanged += MarkDirty;
            Services.Get<GameStateMachine>()?.OpenPanel(PanelId);
        }

        private void ReceivePanelStateChanged(PanelStateChangedEvent value) => OnPanelStateChanged(value.PanelId, value.IsOpen);

        private void OnPanelStateChanged(string panelId, bool isOpen)
        {
            if (panelId != PanelId) return;
            if (isOpen) Open();
            else Close();
        }

        private void Open()
        {
            if (_panel == null || _container == null) return;
            _panel.style.display = DisplayStyle.Flex;
            ShowItem(null, 0);
            Refresh();
        }

        private void Close()
        {
            if (_panel != null) _panel.style.display = DisplayStyle.None;
            Unbind();
        }

        private void Unbind()
        {
            if (_container != null) _container.Slots.OnChanged -= MarkDirty;
            _container = null;
        }

        private void RequestClose() => Services.Get<GameStateMachine>()?.ClosePanel(PanelId);

        private void ReceiveInventoryChanged(InventoryChangedEvent value) => MarkDirty();

        private void MarkDirty() => _dirty = true;

        private void Update()
        {
            if (ReferenceEquals(_container, null) || _panel == null) return;
            if (_panel.style.display == DisplayStyle.None) return;

            // The chest was dismantled while its screen was open.
            if (_container == null) { RequestClose(); return; }

            if (_dirty) { _dirty = false; Refresh(); }
        }

        // ------------------------------------------------------------------ //
        //  Rendering
        // ------------------------------------------------------------------ //

        private void Refresh()
        {
            if (_container == null) return;

            if (_nameLabel != null)
                _nameLabel.text = _container.MachineData != null ? _container.MachineData.machineName : "Storage";
            if (_subtitleLabel != null)
                _subtitleLabel.text = $"{_container.StoredCount} items · {_container.UsedSlots}/{_container.SlotCount} slots used";

            BuildContainerGrid();
            BuildPlayerGrid();
        }

        private void BuildContainerGrid()
        {
            if (_containerGrid == null) return;
            _containerGrid.Clear();

            var slots = _container.Slots;
            for (int i = 0; i < slots.SlotCount; i++)
            {
                int index = i; // captured per slot
                var slot = slots.GetSlot(i);
                var tile = BuildSlotTile(slot.Item, slot.Count);
                tile.RegisterCallback<PointerEnterEvent>(_ => ShowItem(slot.Item, slot.Count));
                tile.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (_container == null || BoundPlayerInventory == null || (evt.button != 0 && evt.button != 1)) return;
                    var current = _container.Slots.GetSlot(index);
                    if (current.IsEmpty) return;
                    // Right click peels one off, left click takes the stack.
                    int amount = evt.button == 1 ? 1 : current.Count;
                    int taken = _container.Slots.RemoveFromSlot(index, amount);
                    if (taken <= 0) return;
                    var item = current.Item;
                    BoundPlayerInventory.AddItem(item, taken);
                    ResourceExtractedEvent.Publish(item, taken);
                });
                _containerGrid.Add(tile);
            }
        }

        private void BuildPlayerGrid()
        {
            if (_playerGrid == null) return;
            _playerGrid.Clear();

            if (BoundPlayerInventory == null)
            {
                _playerGrid.Add(new Label("No inventory.") { });
                return;
            }

            bool any = false;
            foreach (var pair in BoundPlayerInventory.GetItems())
            {
                if (pair.Key == null || pair.Value <= 0) continue;
                any = true;
                var item = pair.Key;
                int held = pair.Value;
                var tile = BuildSlotTile(item, held);
                tile.RegisterCallback<PointerEnterEvent>(_ => ShowItem(item, held));
                tile.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (_container == null || BoundPlayerInventory == null || (evt.button != 0 && evt.button != 1)) return;
                    if (!BoundPlayerInventory.HasItem(item)) return;
                    int want = evt.button == 1 ? 1 : BoundPlayerInventory.GetItems()[item];
                    int accepted = _container.Slots.TryAdd(item, want);
                    if (accepted > 0) BoundPlayerInventory.RemoveItem(item, accepted);
                    else NotificationEvent.Publish("The container is full", NotificationKind.Warning);
                });
                _playerGrid.Add(tile);
            }

            if (!any)
            {
                var empty = new Label("You are carrying nothing.");
                empty.AddToClassList("storage-empty-note");
                _playerGrid.Add(empty);
            }
        }

        private void ShowItem(ItemData item, int count)
        {
            if (_itemLabel != null)
                _itemLabel.text = item == null ? "Hover over an item to see its name"
                : $"{item.DisplayName} · {count} items · {item.StackSize} per chest slot";
        }

        private static VisualElement BuildSlotTile(ItemData item, int count)
        {
            var tile = new VisualElement();
            tile.AddToClassList("storage-slot");
            if (item == null || count <= 0) return tile;

            tile.AddToClassList("storage-slot--filled");
            tile.tooltip = $"{item.DisplayName} ×{count}";

            if (item.icon != null)
            {
                var icon = new VisualElement();
                icon.AddToClassList("storage-slot__icon");
                icon.style.backgroundImage = new StyleBackground(item.icon);
                tile.Add(icon);
            }
            else
            {
                // No icon authored yet — show the name so the slot is still readable.
                var initials = new Label(item.DisplayName);
                initials.AddToClassList("storage-slot__initials");
                tile.Add(initials);
            }

            var countLabel = new Label(count.ToString());
            countLabel.AddToClassList("storage-slot__count");
            tile.Add(countLabel);
            return tile;
        }

        // ------------------------------------------------------------------ //
        //  Bulk transfer
        // ------------------------------------------------------------------ //

        private void SortContainer()
        {
            if (_container == null) return;
            _container.Slots.Consolidate();
            NotificationEvent.Publish("Container sorted", NotificationKind.Info);
        }

        private void TakeAll()
        {
            if (_container == null || BoundPlayerInventory == null) return;
            int moved = 0;
            foreach (var pair in _container.Slots.GetSnapshot())
            {
                int taken = _container.Slots.TryRemove(pair.Key, pair.Value);
                if (taken <= 0) continue;
                BoundPlayerInventory.AddItem(pair.Key, taken);
                ResourceExtractedEvent.Publish(pair.Key, taken);
                moved += taken;
            }
            NotificationEvent.Publish(moved > 0 ? $"Took {moved} items" : "Nothing to take", NotificationKind.Info);
        }

        /// <summary>
        /// Deposits only what the chest already stocks. "Deposit all" is useless once you
        /// carry a pickaxe and pills you want to keep — this is the move that makes a wall
        /// of sorted chests worth building.
        /// </summary>
        private void QuickStack()
        {
            if (_container == null || BoundPlayerInventory == null) return;
            var stocked = _container.Slots.GetSnapshot();
            if (stocked.Count == 0)
            {
                NotificationEvent.Publish("Nothing here to stack onto", NotificationKind.Info);
                return;
            }

            int moved = 0;
            // Snapshot first: depositing mutates the inventory being read.
            foreach (var pair in new System.Collections.Generic.Dictionary<ItemData, int>(BoundPlayerInventory.GetItems()))
            {
                if (pair.Key == null || pair.Value <= 0 || !stocked.ContainsKey(pair.Key)) continue;
                int accepted = _container.Slots.TryAdd(pair.Key, pair.Value);
                if (accepted <= 0) continue;
                BoundPlayerInventory.RemoveItem(pair.Key, accepted);
                moved += accepted;
            }

            NotificationEvent.Publish(
                moved > 0 ? $"Stacked {moved} items" : "Nothing matched what this container holds",
                NotificationKind.Info);
        }

        private void DepositAll()
        {
            if (_container == null || BoundPlayerInventory == null) return;
            int moved = 0;
            bool rejected = false;
            // Snapshot first: depositing mutates the inventory being read.
            foreach (var pair in new System.Collections.Generic.Dictionary<ItemData, int>(BoundPlayerInventory.GetItems()))
            {
                if (pair.Key == null || pair.Value <= 0) continue;
                int accepted = _container.Slots.TryAdd(pair.Key, pair.Value);
                if (accepted > 0)
                {
                    BoundPlayerInventory.RemoveItem(pair.Key, accepted);
                    moved += accepted;
                }
                if (accepted < pair.Value) rejected = true;
            }
            NotificationEvent.Publish(
                moved == 0 ? "Nothing fits in the container"
                : rejected ? $"Stored {moved} items — the container is now full"
                : $"Stored {moved} items",
                rejected ? NotificationKind.Warning : NotificationKind.Info);
        }
    }
}
