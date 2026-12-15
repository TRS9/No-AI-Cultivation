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
    public class MachineInspectUI : MonoBehaviour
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

        // ------------------------------------------------------------------ //
        //  Status display
        // ------------------------------------------------------------------ //

        private void UpdateStatus()
        {
            if (_statusLabel == null || _currentConnectable == null) return;

            var mono = _currentConnectable as MonoBehaviour;
            var feedback = mono != null ? mono.GetComponent<MachineView>() : null;
            string status;
            if (_currentMachine != null)
            {
                var state = MachineView.EvaluateProduction(_currentMachine);
                status = MachineView.Describe(state, _currentMachine);
                // The progress bar owns the live percentage. Repeating it here on
                // the slower status refresh made the two numbers disagree.
                if (state == MachineView.Status.Running) status = "Running";
                if (state == MachineView.Status.NoInput)
                    status = "Waiting for input — " + MissingInputSummary(_currentMachine);
            }
            else if (_currentConnectable is SpiritPipe pipe)
            {
                status = pipe.FlowStatus;
                if (_pipeRouteLabel != null)
                    _pipeRouteLabel.text = $"{pipe.ConnectionSummary}\n{SpiritPipeRoute.ModeLabel(pipe.RoutingMode)} · {pipe.Length:0.#} m";
            }
            else if (feedback != null)
            {
                status = MachineView.Describe(feedback.CurrentStatus, _currentMachine);
            }
            else if (_currentConnectable is ResourceExtractor ext)
                status = ext.HasTarget ? "Mining" : "No vein beneath the drill";
            else
                status = "Active";

            _statusLabel.text = $"Status: {status}";
            if (_standbyButton != null && _currentMachine != null)
                _standbyButton.text = _currentMachine.IsStandby ? "Resume machine" : "Standby";

            if (_powerLabel != null)
            {
                var data = _currentConnectable.MachineData;
                float rate = data != null ? data.qiConsumptionRate : 0f;
                if (rate <= 0f) _powerLabel.text = "Power: none needed";
                else
                {
                    bool powered = _currentMachine != null && _currentMachine.IsPowered;
                    bool drawing = powered && _currentMachine.IsProcessing && !_currentMachine.IsWaitingForOutput && !_currentMachine.IsStandby;
                    string supply = powered ? (drawing ? "drawing Qi" : "connected") : MachineView.PowerProblem(_currentMachine);
                    if (_currentMachine != null && _currentMachine.IsStandby) supply = "standby — no Qi draw";
                    _powerLabel.text = $"Power: {rate:0.#} Qi/s while working  ·  {supply}";
                }
            }
        }

        private string MissingInputSummary(BaseMachine machine)
        {
            var recipe = machine.CurrentRecipe;
            if (recipe == null || recipe.inputs == null) return "";
            var parts = new List<string>();
            foreach (var input in recipe.inputs)
            {
                if (input.item == null) continue;
                int have = 0;
                if (machine.InputInventory != null && machine.InputInventory.Items.TryGetValue(input.item, out int c)) have = c;
                if (have < input.amount) parts.Add($"{input.item.DisplayName} {have}/{input.amount}");
            }
            return parts.Count == 0 ? "output space" : "need " + string.Join(", ", parts);
        }

        private void UpdateProgress()
        {
            if (_progressBar == null || _currentMachine == null) return;

            float progress = _currentMachine.ProcessingProgress;
            _progressBar.value = progress * 100f;

            // The bar slides every frame, but its caption takes at most 101 distinct
            // values per batch — so only build the string when one of them changes.
            int percent = _currentMachine.IsProcessing ? Mathf.RoundToInt(progress * 100f) : -1;
            if (percent == _lastPercent) return;
            _lastPercent = percent;
            _progressBar.title = percent >= 0 ? $"{percent}%" : "Idle";
        }

        private void UpdateTime()
        {
            if (_timeLabel == null || _currentMachine == null) return;

            // Shown to a tenth of a second, so it can only change ten times a second.
            int tenths = _currentMachine.IsProcessing
                ? Mathf.RoundToInt(_currentMachine.ProcessingTimer * 10f) : -1;
            if (tenths == _lastTimeTenths) return;
            _lastTimeTenths = tenths;
            _timeLabel.text = tenths >= 0
                ? $"Time: {_currentMachine.ProcessingTimer:F1}s / {_currentMachine.ProcessingDuration:F1}s"
                : "Time: --";
        }

        private void UpdateRecipeLabel()
        {
            if (_recipeLabel == null || _currentMachine == null) return;

            var recipe = _currentMachine.CurrentRecipe;
            if (recipe == null)
            {
                _recipeLabel.text = "Recipe: none selected";
                return;
            }

            string inputNames = BuildIngredientNames(recipe.inputs);
            string outputNames = BuildIngredientNames(recipe.outputs);
            _recipeLabel.text = $"Recipe: {inputNames} → {outputNames}  ({recipe.craftingDuration:0.#}s)";
        }

        private static string BuildIngredientNames(List<RecipeIngredient> ingredients)
        {
            if (ingredients == null || ingredients.Count == 0) return "---";

            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < ingredients.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                var ing = ingredients[i];
                sb.Append(ing.amount).Append("× ").Append((ing.item != null ? ing.item.DisplayName : "?"));
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ //
        //  Recipe dropdown
        // ------------------------------------------------------------------ //

        private void PopulateRecipes()
        {
            if (_recipeDropdown == null || _currentMachine == null) return;

            _availableRecipes.Clear();

            if (recipeDatabase != null && _currentMachine.MachineData != null)
                _availableRecipes = recipeDatabase.GetRecipesForMachine(
                    _currentMachine.MachineData.machineType).FindAll(r => r.IsValid && !r.hideFromPlayerMenu);

            var choices = new List<string>();
            int selectedIndex = -1;

            for (int i = 0; i < _availableRecipes.Count; i++)
            {
                var recipe = _availableRecipes[i];
                choices.Add(recipe.recipeName + (_currentMachine.IsRecipeUnlocked(recipe) ? "" : $" — requires {recipe.requiredRealm.realmName}"));
                if (_currentMachine.CurrentRecipe == _availableRecipes[i])
                    selectedIndex = i;
            }

            _recipeDropdown.choices = choices;
            _recipeDropdown.SetValueWithoutNotify(selectedIndex >= 0 ? choices[selectedIndex] : (choices.Count > 0 ? choices[0] : ""));

            // Auto-select first recipe if none is set
            if (_currentMachine.CurrentRecipe == null && _availableRecipes.Count > 0)
                _currentMachine.SetRecipe(_availableRecipes[0]);
        }

        // ------------------------------------------------------------------ //
        //  Slot display
        // ------------------------------------------------------------------ //

        private void UpdateSlots()
        {
            if (_currentConnectable == null) return;
            RebuildSlotContainer(_inputContainer, _currentConnectable.InputInventory, true);
            if (_outputContainer != null && _currentConnectable.InputInventory != null &&
                ReferenceEquals(_currentConnectable.InputInventory, _currentConnectable.OutputInventory))
            {
                _outputContainer.Clear();
                var shared = new Label("Outgoing pipes draw from the same buffer.");
                shared.AddToClassList("inspect-slot__empty");
                _outputContainer.Add(shared);
                return;
            }
            RebuildSlotContainer(_outputContainer, _currentConnectable.OutputInventory, false);
        }

        private void RebuildSlotContainer(VisualElement container, IItemBuffer inventory, bool isInput)
        {
            if (container == null) return;
            container.Clear();
            if (inventory == null)
            {
                var none = new Label(isInput ? "(no input)" : "(no output)");
                none.AddToClassList("inspect-slot__empty");
                container.Add(none);
                return;
            }

            var snapshot = inventory.Items;
            int capacity = inventory.MaxCapacity;
            var listed = new HashSet<ItemData>();

            // Recipe requirements first (have/need), then whatever else is stored.
            if (isInput && _currentMachine != null && _currentMachine.CurrentRecipe != null && _currentMachine.CurrentRecipe.inputs != null)
            {
                foreach (var req in _currentMachine.CurrentRecipe.inputs)
                {
                    if (req.item == null || !listed.Add(req.item)) continue;
                    snapshot.TryGetValue(req.item, out int have);
                    int playerHas = 0;
                    if (BoundPlayerInventory != null) BoundPlayerInventory.GetItems().TryGetValue(req.item, out playerHas);
                    AddSlot(container, req.item, $"{req.item.DisplayName}\nIn machine: {have} / {req.amount} per batch\nYou carry: {playerHas}", have >= req.amount);
                }
            }
            foreach (var kv in snapshot)
            {
                if (listed.Contains(kv.Key)) continue;
                AddSlot(container, kv.Key, capacity > 0 ? $"{kv.Key.DisplayName} ×{kv.Value}\nBuffer: {inventory.TotalCount()}/{capacity}"
                    : $"{kv.Key.DisplayName}  ×{kv.Value}", true);
            }

            if (container.childCount == 0)
            {
                var empty = new Label("(empty)");
                empty.AddToClassList("inspect-slot__empty");
                container.Add(empty);
            }
        }

        private static void AddSlot(VisualElement container, ItemData item, string text, bool satisfied)
        {
            var slot = new VisualElement();
            slot.AddToClassList("inspect-slot");
            if (item != null && item.icon != null)
            {
                var icon = new VisualElement();
                icon.AddToClassList("inspect-slot__icon");
                icon.style.backgroundImage = new StyleBackground(item.icon);
                slot.Add(icon);
            }
            var label = new Label(text);
            label.AddToClassList("inspect-slot__label");
            // Missing ingredient — the shared "blocked" red, not a one-off orange.
            if (!satisfied) label.AddToClassList("is-bad");
            slot.Add(label);
            container.Add(slot);
        }

        // ------------------------------------------------------------------ //
        //  "Take all" – empty all items to player
        // ------------------------------------------------------------------ //

        private void EmptyAllToPlayer()
        {
            if (_currentConnectable == null) return;
            if (BoundPlayerInventory == null) BoundPlayerInventory = Services.Get<IInventoryQuery>();
            if (BoundPlayerInventory == null) return;

            int moved = TransferAllFromInventory(_currentConnectable.InputInventory);
            if (!ReferenceEquals(_currentConnectable.InputInventory, _currentConnectable.OutputInventory))
                moved += TransferAllFromInventory(_currentConnectable.OutputInventory);

            if (moved == 0) NotificationEvent.Publish("Nothing to take", NotificationKind.Info);
            InventoryChangedEvent.Publish();
            if (_currentConnectable is MonoBehaviour mb)
                MachineInventoryChangedEvent.Publish(mb);
        }

        // ------------------------------------------------------------------ //
        //  "Insert" – transfer recipe inputs from player to machine
        // ------------------------------------------------------------------ //

        private void TransferFromPlayer()
        {
            if (_currentMachine == null) return;
            if (BoundPlayerInventory == null) BoundPlayerInventory = Services.Get<IInventoryQuery>();
            if (BoundPlayerInventory == null) return;

            var recipe = _currentMachine.CurrentRecipe;
            if (recipe == null || recipe.inputs == null)
            {
                NotificationEvent.Publish("Select a recipe first", NotificationKind.Warning);
                return;
            }

            int inserted = 0;
            var missing = new List<string>();
            foreach (var ingredient in recipe.inputs)
            {
                if (ingredient.item == null) continue;

                int needed = ingredient.amount;
                int have = 0; BoundPlayerInventory.GetItems().TryGetValue(ingredient.item, out have);
                int give = Mathf.Min(needed, have);
                if (give <= 0) { missing.Add($"{needed} {ingredient.item.DisplayName}"); continue; }

                int added = _currentMachine.InputInventory.TryAdd(ingredient.item, give);
                if (added > 0) { BoundPlayerInventory.RemoveItem(ingredient.item, added); inserted += added; }
                if (give < needed) missing.Add($"{needed - give} more {ingredient.item.DisplayName}");
            }

            if (missing.Count > 0)
                NotificationEvent.Publish("Missing: " + string.Join(", ", missing), NotificationKind.Warning);
            else if (inserted > 0)
                NotificationEvent.Publish($"Inserted one batch into {(_currentMachine.MachineData != null ? _currentMachine.MachineData.machineName : "the machine")}", NotificationKind.Info);

            InventoryChangedEvent.Publish();
            MachineInventoryChangedEvent.Publish(_currentMachine);
        }

        private int TransferAllFromInventory(IItemBuffer inventory)
        {
            if (inventory == null) return 0;
            int moved = 0;
            var snapshot = inventory.GetSnapshot();
            foreach (var kv in snapshot)
            {
                int removed = inventory.TryRemove(kv.Key, kv.Value);
                if (removed <= 0) continue;
                BoundPlayerInventory.AddItem(kv.Key, removed); // one event per stack, not per item
                ResourceExtractedEvent.Publish(kv.Key, removed); // taken by hand: show "+N item"
                moved += removed;
            }
            return moved;
        }
    }
}
