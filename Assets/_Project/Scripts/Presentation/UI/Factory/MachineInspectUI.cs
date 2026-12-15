using CultivationGame.Gameplay;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Systems;
using CultivationGame.Player;

namespace CultivationGame.UI
{
    /// <summary>
    /// Inspect panel that opens when a player presses E on a placed machine.
    /// Shows live status (with the reason a machine is not working), Qi draw,
    /// processing progress and time, input/output inventories with recipe
    /// requirements (have/need), recipe switching, "Insert" and "Take all".
    /// Managed by GameStateMachine with panel ID "MachineInspect".
    /// </summary>
    public partial class MachineInspectUI : MonoBehaviour
    {
        private const string PanelId = "MachineInspect";

        [SerializeField] private RecipeDatabase recipeDatabase;
        [SerializeField] private MonoBehaviour playerInventory;
        private IInventoryQuery BoundPlayerInventory
        {
            get => playerInventory != null ? playerInventory as IInventoryQuery : null;
            set => playerInventory = value as MonoBehaviour;
        }

        // --- UI Elements ---
        private VisualElement _panel;
        private Label _machineNameLabel;
        private Label _statusLabel;
        private Label _powerLabel;
        private ProgressBar _progressBar;
        private Label _recipeLabel;
        private Label _timeLabel;
        private VisualElement _inputContainer;
        private VisualElement _outputContainer;
        private DropdownField _recipeDropdown;
        private VisualElement _pipeControls;
        private DropdownField _pipeFilterDropdown;
        private Button _pipeClearButton;
        private Label _pipeRouteLabel, _inputHeading;
        private VisualElement _outputColumn;
        private Button _emptyButton;
        private Button _transferInButton;
        private Button _closeButton;
        private Button _standbyButton;

        // --- State ---
        private IMachineConnectable _currentConnectable;   // any machine type
        private BaseMachine _currentMachine;               // null for non-BaseMachine types
        private List<RecipeData> _availableRecipes = new();
        private readonly List<ItemData> _pipeFilterItems = new();
        private bool _slotsDirty;
        private VisualElement _root;                       // cached for lazy panel retry
        private float _statusTimer;
        private int _lastPercent = int.MinValue;
        private int _lastTimeTenths = int.MinValue;
        private int _openedFrame;

        // ------------------------------------------------------------------ //
        //  Lifecycle
        // ------------------------------------------------------------------ //

        public void InitializeUI(VisualElement root)
        {
            _root = root;
            TryBindPanel();
        }

        private void OnEnable()
        {
            EventBus<MachineInteractedEvent>.Unsubscribe(ReceiveMachineInteracted);
            EventBus<PanelStateChangedEvent>.Unsubscribe(ReceivePanelStateChanged);
            EventBus<InventoryChangedEvent>.Unsubscribe(ReceiveInventoryChanged);
            EventBus<MachineInteractedEvent>.Subscribe(ReceiveMachineInteracted);
            EventBus<PanelStateChangedEvent>.Subscribe(ReceivePanelStateChanged);
            EventBus<InventoryChangedEvent>.Subscribe(ReceiveInventoryChanged);
            EventBus<PlayerSpawnedEvent>.Unsubscribe(ReceivePlayerSpawned);
            EventBus<PlayerSpawnedEvent>.Subscribe(ReceivePlayerSpawned);
            EventBus<RealmChangedEvent>.Subscribe(ReceiveRealmChanged);
        }

        private void ReceiveRealmChanged(RealmChangedEvent value) => OnRealmChanged(value.RealmName, value.SubStage);

        private void OnRealmChanged(string realm, string stage)
        {
            if (_currentMachine == null) return;
            PopulateRecipes(); UpdateStatus();
        }

        private void ReceivePlayerSpawned(PlayerSpawnedEvent value) => OnPlayerSpawned(value.Player);

        private void OnPlayerSpawned(GameObject player)
        {
            BoundPlayerInventory = player != null ? player.GetComponent<IInventoryQuery>() : null;
            if (_currentConnectable != null) Close(); // the inspected machine belonged to the old scene
        }

        private void Start()
        {
            if (_panel == null)
                TryBindPanel();
            if (BoundPlayerInventory == null) BoundPlayerInventory = Services.Get<IInventoryQuery>();
        }

        private void OnDisable()
        {
            EventBus<MachineInteractedEvent>.Unsubscribe(ReceiveMachineInteracted);
            EventBus<PanelStateChangedEvent>.Unsubscribe(ReceivePanelStateChanged);
            EventBus<InventoryChangedEvent>.Unsubscribe(ReceiveInventoryChanged);
            EventBus<PlayerSpawnedEvent>.Unsubscribe(ReceivePlayerSpawned);
            EventBus<RealmChangedEvent>.Unsubscribe(ReceiveRealmChanged);
            UnsubscribeFromMachine();
        }

        private bool TryBindPanel()
        {
            if (_panel != null) return true;

            var root = _root ?? Services.Get<UIManager>()?.Root;
            if (root == null)
            {
                Debug.LogWarning($"[MachineInspectUI] TryBindPanel: root is null (_root={_root != null}, Services.Get<UIManager>()={Services.Get<UIManager>() != null})");
                return false;
            }
            _root = root;

            _panel = root.Q<VisualElement>("MachineInspectPanel");
            if (_panel == null)
            {
                Debug.LogWarning("[MachineInspectUI] Could not find 'MachineInspectPanel' in UI root — will retry on next interaction.");
                return false;
            }

            _machineNameLabel = _panel.Q<Label>("InspectMachineName");
            _statusLabel = _panel.Q<Label>("InspectStatus");
            _powerLabel = _panel.Q<Label>("InspectPower");
            _progressBar = _panel.Q<ProgressBar>("InspectProgress");
            _recipeLabel = _panel.Q<Label>("InspectRecipe");
            _timeLabel = _panel.Q<Label>("InspectTime");
            _inputContainer = _panel.Q<VisualElement>("InspectInputSlots");
            _outputContainer = _panel.Q<VisualElement>("InspectOutputSlots");
            _recipeDropdown = _panel.Q<DropdownField>("InspectRecipeDropdown");
            _pipeControls = _panel.Q<VisualElement>("InspectPipeControls");
            _pipeFilterDropdown = _panel.Q<DropdownField>("InspectPipeFilterDropdown");
            _pipeClearButton = _panel.Q<Button>("InspectPipeClearButton");
            _pipeRouteLabel = _panel.Q<Label>("InspectPipeRoute");
            _inputHeading = _panel.Q<Label>("InspectInputHeading");
            _outputColumn = _panel.Q<VisualElement>("InspectOutputColumn");
            _emptyButton = _panel.Q<Button>("InspectEmptyButton");
            _transferInButton = _panel.Q<Button>("InspectTransferIn");
            _closeButton = _panel.Q<Button>("InspectCloseButton");
            _standbyButton = _panel.Q<Button>("InspectStandby");
            if (_standbyButton != null) _standbyButton.clicked += ToggleStandby;

            // Fallback for older markup that lacks the power row — styled by class,
            // not inline, so it matches the authored one exactly.
            if (_powerLabel == null && _statusLabel != null)
            {
                _powerLabel = new Label { name = "InspectPower" };
                _powerLabel.AddToClassList("inspect-power");
                _statusLabel.parent.Insert(_statusLabel.parent.IndexOf(_statusLabel) + 1, _powerLabel);
            }
            if (_recipeDropdown != null) _recipeDropdown.label = "Recipe";
            if (_transferInButton != null) _transferInButton.text = "+  Insert inputs";
            if (_emptyButton != null) _emptyButton.text = "Take all";

            _panel.style.display = DisplayStyle.None;

            if (_closeButton != null)
            {
                _closeButton.clicked += RequestClose;
                _closeButton.BringToFront();
            }

            if (_emptyButton != null)
                _emptyButton.clicked += EmptyAllToPlayer;

            if (_transferInButton != null)
                _transferInButton.clicked += TransferFromPlayer;

            if (_recipeDropdown != null)
                _recipeDropdown.RegisterValueChangedCallback(OnRecipeSelected);

            if (_pipeFilterDropdown != null)
                _pipeFilterDropdown.RegisterValueChangedCallback(OnPipeFilterSelected);
            if (_pipeClearButton != null)
                _pipeClearButton.clicked += ClearPipeFilter;

            return true;
        }

        private void Update()
        {
            if (_currentConnectable == null || _panel == null) return;
            if (_panel.style.display == DisplayStyle.None) return;

            // Close the panel when the inspected machine is removed from the world.
            if (_currentConnectable is MonoBehaviour mb && mb == null)
            {
                RequestClose();
                return;
            }

            _statusTimer -= Time.unscaledDeltaTime;
            if (_statusTimer <= 0f) { _statusTimer = 0.2f; UpdateStatus(); }
            if (_currentMachine != null)
            {
                UpdateProgress();
                UpdateTime();
            }

            if (_slotsDirty)
            {
                UpdateSlots();
                _slotsDirty = false;
            }
        }

        // ------------------------------------------------------------------ //
        //  Event handlers
        // ------------------------------------------------------------------ //

        private void ReceiveMachineInteracted(MachineInteractedEvent value) => OnMachineInteracted(value.Machine.Resolve<UnityEngine.MonoBehaviour>());

        private void OnMachineInteracted(MonoBehaviour machine)
        {
            // A chest opens its own screen; this panel is for machines with a process.
            if (machine is StorageContainer) return;

            if (_panel == null)
                TryBindPanel();

            if (machine is IMachineConnectable connectable)
            {
                // Close first: OpenPanel closes an existing inspector synchronously,
                // and its Close callback must not erase the new selection.
                Services.Get<GameStateMachine>()?.ClosePanel(PanelId);
                UnsubscribeFromMachine();
                _currentConnectable = connectable;
                _currentMachine = machine as BaseMachine; // null for Splitter, Merger, etc.
                _lastPercent = _lastTimeTenths = int.MinValue; // force a redraw for the new machine
                Services.Get<GameStateMachine>()?.OpenPanel(PanelId);
            }
        }

        private void ReceivePanelStateChanged(PanelStateChangedEvent value) => OnPanelStateChanged(value.PanelId, value.IsOpen);

        private void OnPanelStateChanged(string panelId, bool isOpen)
        {
            if (panelId != PanelId) return;

            if (isOpen)
                Open();
            else
                Close();
        }

        private void OnRecipeSelected(ChangeEvent<string> evt)
        {
            if (_currentMachine == null || _availableRecipes == null) return;

            int index = _recipeDropdown.index;
            if (index >= 0 && index < _availableRecipes.Count)
            {
                _currentMachine.SetRecipe(_availableRecipes[index]);
                UpdateRecipeLabel();
                _slotsDirty = true;
            }
        }

        private void OnPipeFilterSelected(ChangeEvent<string> evt)
        {
            if (_currentConnectable is not SpiritPipe pipe || _pipeFilterDropdown == null) return;
            int index = _pipeFilterDropdown.index;
            if (index < 0 || index > _pipeFilterItems.Count) return;
            pipe.SetFilter(index > 0 ? _pipeFilterItems[index - 1] : null);
            if (Services.Get<ISaveCommands>() != null) Services.Get<ISaveCommands>().Save();
            UpdatePipeFilterUI();
            NotificationEvent.Publish(pipe.FilterItem != null
                ? $"Pipe filter: {pipe.FilterItem.DisplayName}"
                : "Pipe filter cleared", NotificationKind.Info);
        }

        private void ClearPipeFilter()
        {
            if (_currentConnectable is not SpiritPipe pipe) return;
            pipe.SetFilter(null);
            if (Services.Get<ISaveCommands>() != null) Services.Get<ISaveCommands>().Save();
            UpdatePipeFilterUI();
            NotificationEvent.Publish("Pipe filter cleared", NotificationKind.Info);
        }

        private void ReceiveInventoryChanged(InventoryChangedEvent value) => MarkSlotsDirty();

        private void MarkSlotsDirty() => _slotsDirty = true;

        private void ToggleStandby()
        {
            if (_currentMachine == null) return;
            _currentMachine.SetStandby(!_currentMachine.IsStandby);
            UpdateStatus();
        }

        // ------------------------------------------------------------------ //
        //  Open / Close
        // ------------------------------------------------------------------ //

        private void Open()
        {
            if (_panel == null || _currentConnectable == null)
                return;

            _panel.style.display = DisplayStyle.Flex;
            _openedFrame = Time.frameCount;

            if (_machineNameLabel != null)
            {
                string name = _currentConnectable.MachineData != null
                    ? _currentConnectable.MachineData.machineName
                    : "Machine";
                _machineNameLabel.text = name;
            }

            // Processing UI is only meaningful for BaseMachine
            bool isBaseMachine = _currentMachine != null;
            bool isPipe = _currentConnectable is SpiritPipe;
            if (_inputHeading != null) _inputHeading.text = isPipe ? "IN TRANSIT" : "INPUT";
            if (_outputColumn != null) _outputColumn.style.display = isPipe ? DisplayStyle.None : DisplayStyle.Flex;
            if (_standbyButton != null) _standbyButton.style.display = isBaseMachine ? DisplayStyle.Flex : DisplayStyle.None;
            if (_progressBar != null)    _progressBar.style.display    = isBaseMachine ? DisplayStyle.Flex : DisplayStyle.None;
            if (_recipeLabel != null)    _recipeLabel.style.display    = isBaseMachine ? DisplayStyle.Flex : DisplayStyle.None;
            if (_timeLabel != null)      _timeLabel.style.display      = isBaseMachine ? DisplayStyle.Flex : DisplayStyle.None;
            if (_recipeDropdown != null) _recipeDropdown.style.display = isBaseMachine ? DisplayStyle.Flex : DisplayStyle.None;
            if (_pipeControls != null) _pipeControls.style.display = isPipe ? DisplayStyle.Flex : DisplayStyle.None;
            if (_transferInButton != null) _transferInButton.style.display = isBaseMachine ? DisplayStyle.Flex : DisplayStyle.None;
            bool hasInventory = _currentConnectable.InputInventory != null || _currentConnectable.OutputInventory != null;
            if (_emptyButton != null) _emptyButton.style.display = hasInventory ? DisplayStyle.Flex : DisplayStyle.None;

            SubscribeToMachine();
            if (isBaseMachine)
            {
                PopulateRecipes();
                UpdateRecipeLabel();
            }
            if (isPipe) PopulatePipeFilters();
            UpdateStatus();
            UpdateProgress();
            UpdateTime();

            _slotsDirty = true;
            UpdateSlots();
            _slotsDirty = false;
        }

        private void PopulatePipeFilters()
        {
            if (_pipeFilterDropdown == null || _currentConnectable is not SpiritPipe pipe) return;

            _pipeFilterItems.Clear();
            var seen = new HashSet<ItemData>();
            if (Services.Get<ISaveCommands>() != null && Services.Get<ISaveCommands>().Items != null)
            {
                foreach (var item in Services.Get<ISaveCommands>().Items)
                    if (item != null && seen.Add(item)) _pipeFilterItems.Add(item);
            }
            // A partially configured ISaveCommands should not make a pipe unusable:
            // include items already visible in the local chain and inventory as a fallback.
            AddPipeItems(pipe.Source?.OutputInventory, seen);
            AddPipeItems(pipe.Transit, seen);
            if (pipe.FilterItem != null && seen.Add(pipe.FilterItem)) _pipeFilterItems.Add(pipe.FilterItem);
            if (pipe.Destination is BaseMachine destination && destination.CurrentRecipe != null)
                foreach (var ingredient in destination.CurrentRecipe.inputs)
                    if (ingredient.item != null && seen.Add(ingredient.item)) _pipeFilterItems.Add(ingredient.item);
            if (BoundPlayerInventory != null)
                foreach (var item in BoundPlayerInventory.GetItems().Keys)
                    if (item != null && seen.Add(item)) _pipeFilterItems.Add(item);
            _pipeFilterItems.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, System.StringComparison.OrdinalIgnoreCase));

            var choices = new List<string>(_pipeFilterItems.Count + 1) { "Any item" };
            var nameCounts = new Dictionary<string, int>();
            foreach (var item in _pipeFilterItems)
            {
                nameCounts.TryGetValue(item.DisplayName, out int count);
                nameCounts[item.DisplayName] = count + 1;
            }
            foreach (var item in _pipeFilterItems)
                choices.Add(nameCounts[item.DisplayName] > 1 || item.DisplayName == "Any item"
                    ? $"{item.DisplayName} ({item.ItemId})" : item.DisplayName);
            _pipeFilterDropdown.choices = choices;
            UpdatePipeFilterUI();
        }

        private void AddPipeItems(IItemBuffer buffer, HashSet<ItemData> seen)
        {
            if (buffer == null) return;
            foreach (var item in buffer.Items.Keys)
                if (item != null && seen.Add(item)) _pipeFilterItems.Add(item);
        }

        private void UpdatePipeFilterUI()
        {
            if (_pipeFilterDropdown == null || _currentConnectable is not SpiritPipe pipe) return;
            int selected = 0;
            if (pipe.FilterItem != null)
            {
                int index = _pipeFilterItems.IndexOf(pipe.FilterItem);
                if (index >= 0) selected = index + 1;
            }
            if (_pipeFilterDropdown.choices != null && _pipeFilterDropdown.choices.Count > selected)
                _pipeFilterDropdown.SetValueWithoutNotify(_pipeFilterDropdown.choices[selected]);
            _pipeClearButton?.SetEnabled(pipe.FilterItem != null);
            UpdateStatus();
        }

        private void Close()
        {
            UnsubscribeFromMachine();

            if (_panel != null)
                _panel.style.display = DisplayStyle.None;

            _currentConnectable = null;
            _currentMachine = null;
        }

        private void RequestClose()
        {
            Services.Get<GameStateMachine>()?.ClosePanel(PanelId);
        }

        private void SubscribeToMachine()
        {
            if (_currentConnectable == null) return;
            if (_currentConnectable.InputInventory != null)
                _currentConnectable.InputInventory.OnChanged += MarkSlotsDirty;
            // A chest hands out one store as both input and output; subscribing twice
            // would run the handler twice per change.
            if (_currentConnectable.OutputInventory != null
                && !ReferenceEquals(_currentConnectable.OutputInventory, _currentConnectable.InputInventory))
                _currentConnectable.OutputInventory.OnChanged += MarkSlotsDirty;
        }

        private void UnsubscribeFromMachine()
        {
            if (_currentConnectable == null) return;
            if (_currentConnectable.InputInventory != null)
                _currentConnectable.InputInventory.OnChanged -= MarkSlotsDirty;
            if (_currentConnectable.OutputInventory != null
                && !ReferenceEquals(_currentConnectable.OutputInventory, _currentConnectable.InputInventory))
                _currentConnectable.OutputInventory.OnChanged -= MarkSlotsDirty;
        }
    }
}
