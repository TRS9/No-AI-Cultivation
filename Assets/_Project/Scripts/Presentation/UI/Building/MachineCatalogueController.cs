using CultivationGame.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Systems;
using CultivationGame.UI;

namespace CultivationGame.Presentation.UI.Building
{
    /// <summary>
    /// Grid-based machine catalogue that opens inside Build Mode (Tab key).
    /// Machines are dragged from the catalogue grid onto HotbarController slots.
    ///
    /// Cursor handling:
    ///   - Build mode keeps the cursor locked (CameraSystem).
    ///   - When the catalogue opens, the cursor is freed for drag interaction
    ///     and CameraSystem disables camera look via the PanelStateChanged event.
    ///   - When the catalogue closes, the cursor re-locks and camera look resumes.
    ///
    /// Does NOT use GameStateMachine.OpenPanel because that disables the Player
    /// action map, which would block the B and Tab keys.
    /// </summary>
    public class MachineCatalogueController : MonoBehaviour
    {
        [SerializeField] private BuildMenuDataSource catalogueSource;
        [SerializeField] private HotbarDataSource hotbarData;
        [SerializeField] private MonoBehaviour playerInventory;
        private IInventoryQuery BoundPlayerInventory
        {
            get => playerInventory != null ? playerInventory as IInventoryQuery : null;
            set => playerInventory = value as MonoBehaviour;
        }
        [SerializeField] private InputActionReference catalogueToggleAction;

        private VisualElement _root;
        private VisualElement _panel;
        private ScrollView _grid;
        private bool _isOpen;
        private bool _inBuildMode;

        // Drag state
        private bool _isDragging;
        private MachineData _dragPayload;
        private VisualElement _dragGhost;
        private int _dragOverSlotIndex = -1;
        private Vector2 _dragStart;
        private int _pointerId = -1;
        private IPlacementCommands _placement;

        private const string PanelId = "MachineCatalogue";

        // ------------------------------------------------------------------ //
        //  Lifecycle
        // ------------------------------------------------------------------ //

        public void InitializeUI(VisualElement root)
        {
            _root = root;
            _placement = Services.Get<IPlacementCommands>();

            // Prefer elements defined in UXML; fall back to programmatic creation
            _panel = root.Q<VisualElement>("MachineCataloguePanel");
            if (_panel == null)
            {
                _panel = new VisualElement { name = "MachineCataloguePanel" };
                _panel.AddToClassList("panel");
                _panel.AddToClassList("catalogue-panel");
                root.Add(_panel);

                var header = new VisualElement();
                header.AddToClassList("panel-header");

                var title = new Label("MACHINE CATALOGUE");
                title.AddToClassList("panel-title");
                title.AddToClassList("catalogue-title");
                header.Add(title);

                var closeBtn = new Button { name = "CloseCatalogueBtn", text = "\u2715" };
                closeBtn.AddToClassList("close-btn");
                header.Add(closeBtn);

                _panel.Add(header);
            }

            _grid = _panel.Q<ScrollView>("CatalogueGrid");
            if (_grid == null)
            {
                _grid = new ScrollView(ScrollViewMode.Vertical) { name = "CatalogueGrid" };
                _grid.AddToClassList("catalogue-grid");
                _panel.Add(_grid);
            }

            // Close button (works whether from UXML or auto-created)
            _panel.Q<Button>("CloseCatalogueBtn")
                ?.RegisterCallback<ClickEvent>(e => Close());

            _panel.style.display = DisplayStyle.None;

            // Event subscriptions (unsubscribe first to prevent double-registration)
            EventBus<BuildModeToggledEvent>.Unsubscribe(ReceiveBuildModeToggled);
            EventBus<BuildModeToggledEvent>.Subscribe(ReceiveBuildModeToggled);
            EventBus<PlayerSpawnedEvent>.Unsubscribe(ReceivePlayerSpawned);
            EventBus<PlayerSpawnedEvent>.Subscribe(ReceivePlayerSpawned);

            if (catalogueToggleAction != null)
            {
                catalogueToggleAction.action.performed -= OnToggleInput;
                catalogueToggleAction.action.performed += OnToggleInput;
            }

            // Escape must close this panel rather than fall through to the pause menu.
            // The catalogue deliberately stays out of GameStateMachine's panel set (see
            // the class summary), so it claims the key through the router instead.
            GameStateMachine.Unregister(TryCloseOnEscape);
            GameStateMachine.Register(TryCloseOnEscape);

            // Root-level pointer tracking for drag move and drop
            _root.UnregisterCallback<PointerMoveEvent>(OnPointerMove);
            _root.UnregisterCallback<PointerUpEvent>(OnPointerUp);
            _root.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            _root.RegisterCallback<PointerUpEvent>(OnPointerUp);
        }

        /// <summary>Claims Escape only while the catalogue is actually open.</summary>
        private bool TryCloseOnEscape()
        {
            if (!_isOpen) return false;
            Close();
            return true;
        }

        private void OnDisable()
        {
            EventBus<BuildModeToggledEvent>.Unsubscribe(ReceiveBuildModeToggled);
            EventBus<PlayerSpawnedEvent>.Unsubscribe(ReceivePlayerSpawned);
            GameStateMachine.Unregister(TryCloseOnEscape);

            if (catalogueToggleAction != null)
                catalogueToggleAction.action.performed -= OnToggleInput;

            if (_root != null)
            {
                _root.UnregisterCallback<PointerMoveEvent>(OnPointerMove);
                _root.UnregisterCallback<PointerUpEvent>(OnPointerUp);
            }
        }

        // ------------------------------------------------------------------ //
        //  Toggle
        // ------------------------------------------------------------------ //

        private void OnToggleInput(InputAction.CallbackContext ctx)
        {
            if (!_inBuildMode) return;
            if (_isOpen) Close(); else Open();
        }

        private void ReceivePlayerSpawned(PlayerSpawnedEvent value) => OnPlayerSpawned(value.Player);

        /// <summary>New Game reloads the scene under this persistent UI: re-resolve scene objects.</summary>
        private void OnPlayerSpawned(GameObject player)
        {
            _placement = Services.Get<IPlacementCommands>();
            BoundPlayerInventory = player != null ? player.GetComponent<IInventoryQuery>() : Services.Get<IInventoryQuery>();
            if (_isOpen) RebuildGrid();
        }

        private void ReceiveBuildModeToggled(BuildModeToggledEvent value) => OnBuildModeToggled(value.IsBuildMode);

        private void OnBuildModeToggled(bool isBuildMode)
        {
            _inBuildMode = isBuildMode;
            if (!isBuildMode && _isOpen)
                Close();
        }

        private void Open()
        {
            if (_isOpen) return;
            _isOpen = true;

            if (catalogueSource != null && catalogueSource.Machines.Count == 0)
                catalogueSource.BuildMachineList();

            RebuildGrid();
            _panel.style.display = DisplayStyle.Flex;

            // Free cursor so the player can click and drag
            GameStateMachine.Free();

            // Tell CameraSystem to pause camera look input
            PanelStateChangedEvent.Publish(PanelId, true);
        }

        private void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;

            CancelDrag();
            _panel.style.display = DisplayStyle.None;

            // Back to the mode's default (locked in third person, free in Spirit Sense)
            GameStateMachine.ApplyDefault();

            // Tell CameraSystem to resume camera look input
            PanelStateChangedEvent.Publish(PanelId, false);
        }

        // ------------------------------------------------------------------ //
        //  Grid construction (mirrors InventoryController shelf-slot pattern)
        // ------------------------------------------------------------------ //

        private void RebuildGrid()
        {
            if (_grid == null || catalogueSource == null) return;
            _grid.contentContainer.Clear();

            foreach (var data in catalogueSource.Machines)
            {
                var machine = data.Machine;
                if (machine == null) continue;

                bool canAfford = CanAfford(machine);
                var vitals = Services.Get<IPlayerVitals>();
                bool unlocked = machine.IsUnlockedAt(vitals != null ? vitals.currentRealm : null);

                var slot = new VisualElement();
                slot.AddToClassList("catalogue-slot");
                if (!canAfford || !unlocked)
                    slot.AddToClassList("catalogue-slot--locked");

                // Machine icon
                if (data.Icon != null)
                {
                    var icon = new VisualElement();
                    icon.AddToClassList("catalogue-slot__icon");
                    icon.style.backgroundImage = new StyleBackground(data.Icon);
                    slot.Add(icon);
                }

                // Jade platform (decoration, same as inventory)
                var platform = new VisualElement();
                platform.AddToClassList("catalogue-slot__platform");
                slot.Add(platform);

                // Machine name
                var label = new Label(data.Name);
                label.AddToClassList("catalogue-slot__label");
                slot.Add(label);

                // Cost and power at a glance
                string costText = machine.buildCost == null || machine.buildCost.Length == 0 ? "free" :
                    string.Join(", ", System.Array.ConvertAll(machine.buildCost, cost =>
                        cost.item != null ? cost.amount + " " + cost.item.DisplayName : ""));
                var costLabel = new Label(!unlocked ? $"Unlocks at {machine.requiredCultivationRealm.realmName}"
                    : costText + (machine.qiConsumptionRate > 0f ? $"  ⚡{machine.qiConsumptionRate:0.#}/s+" : ""));
                costLabel.AddToClassList("catalogue-slot__cost");
                if (!canAfford) costLabel.AddToClassList("catalogue-slot__cost--missing");
                slot.Add(costLabel);
                slot.tooltip = (string.IsNullOrEmpty(machine.description) ? "" : machine.description + "\n") +
                    "Cost: " + costText + (machine.qiConsumptionRate > 0f
                        ? $"\nDraws {machine.qiConsumptionRate:0.#} Qi/s on Mortal recipes, " +
                          "times the recipe's tier on higher ones"
                        : "\nNeeds no Qi") +
                    "\nClick to place · drag to a hotbar slot";

                // Drag start
                var captured = machine;
                var capturedIcon = data.Icon;
                slot.RegisterCallback<PointerDownEvent>(evt =>
                    OnSlotPointerDown(evt, captured, capturedIcon));

                _grid.contentContainer.Add(slot);
            }
        }

        // ------------------------------------------------------------------ //
        //  Drag & Drop
        // ------------------------------------------------------------------ //

        private void OnSlotPointerDown(PointerDownEvent evt, MachineData machine, Sprite icon)
        {
            if (evt.button != 0) return;

            _isDragging = true;
            _dragPayload = machine;
            _dragStart = evt.position;
            _pointerId = evt.pointerId;
            _root.CapturePointer(_pointerId);

            // Floating ghost that follows the pointer
            _dragGhost = new VisualElement();
            _dragGhost.AddToClassList("catalogue-drag-ghost");
            _dragGhost.style.position = Position.Absolute;
            _dragGhost.pickingMode = PickingMode.Ignore;

            if (icon != null)
                _dragGhost.style.backgroundImage = new StyleBackground(icon);

            PositionGhost(evt.position);
            _root.Add(_dragGhost);

            evt.StopPropagation();
        }

        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (!_isDragging || _dragGhost == null) return;
            PositionGhost(evt.position);
            UpdateDragOverHighlight(evt.position);
        }

        private void OnPointerUp(PointerUpEvent evt)
        {
            if (!_isDragging) return;

            int slotIndex = FindHotbarSlotAtPosition(evt.position);
            if (slotIndex >= 0 && hotbarData != null && _dragPayload != null)
                hotbarData.SetSlot(slotIndex, _dragPayload);
            else if (Vector2.Distance(_dragStart, evt.position) < 12 && _dragPayload != null)
            {
                var machine = _dragPayload;
                Close();
                if (_placement == null) _placement = Services.Get<IPlacementCommands>();
                if (_placement != null) _placement.StartPlacement(machine);
                return;
            }

            ClearDragOverHighlight();
            CancelDrag();
        }

        private void CancelDrag()
        {
            if (_pointerId >= 0 && _root != null && _root.HasPointerCapture(_pointerId))
                _root.ReleasePointer(_pointerId);
            _pointerId = -1;
            if (_dragGhost != null)
            {
                _dragGhost.parent?.Remove(_dragGhost);
                _dragGhost = null;
            }
            _isDragging = false;
            _dragPayload = null;
        }

        private void PositionGhost(Vector2 pos)
        {
            if (_dragGhost == null) return;
            _dragGhost.style.left = pos.x - 24;
            _dragGhost.style.top = pos.y - 24;
        }

        // ------------------------------------------------------------------ //
        //  Drag-over highlight on hotbar slots
        // ------------------------------------------------------------------ //

        private void UpdateDragOverHighlight(Vector2 pos)
        {
            int idx = FindHotbarSlotAtPosition(pos);
            if (idx == _dragOverSlotIndex) return;

            ClearDragOverHighlight();
            _dragOverSlotIndex = idx;

            if (idx >= 0)
            {
                var slots = _root.Query(className: "hotbar-slot").ToList();
                if (idx < slots.Count)
                    slots[idx].AddToClassList("hotbar-slot--drag-over");
            }
        }

        private void ClearDragOverHighlight()
        {
            if (_dragOverSlotIndex >= 0)
            {
                var slots = _root.Query(className: "hotbar-slot").ToList();
                if (_dragOverSlotIndex < slots.Count)
                    slots[_dragOverSlotIndex].RemoveFromClassList("hotbar-slot--drag-over");
            }
            _dragOverSlotIndex = -1;
        }

        private int FindHotbarSlotAtPosition(Vector2 pos)
        {
            if (_root == null) return -1;

            var slots = _root.Query(className: "hotbar-slot").ToList();
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i].worldBound.Contains(pos))
                    return i;
            }
            return -1;
        }

        // ------------------------------------------------------------------ //
        //  Cost checking
        // ------------------------------------------------------------------ //

        private bool CanAfford(MachineData machine)
        {
            if (machine == null || machine.buildCost == null || machine.buildCost.Length == 0)
                return true;
            if (BoundPlayerInventory == null) BoundPlayerInventory = Services.Get<IInventoryQuery>();
            if (BoundPlayerInventory == null) return true;

            foreach (var cost in machine.buildCost)
            {
                if (cost.item == null) continue;
                long total = 0;
                foreach (var other in machine.buildCost)
                    if (other.item == cost.item) total += other.amount;
                if (total > int.MaxValue || !BoundPlayerInventory.HasItem(cost.item, (int)total))
                    return false;
            }
            return true;
        }
    }
}
