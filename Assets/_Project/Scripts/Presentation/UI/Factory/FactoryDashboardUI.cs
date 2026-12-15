using CultivationGame.Gameplay;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Systems;
using CultivationGame.Gameplay.Factory;
using CultivationGame.Simulation.Factory;
using CultivationGame.UI;

namespace CultivationGame.Presentation.UI.Factory
{
    /// <summary>Current processing capacity, actionable bottlenecks and Qi balance in Spirit Sense.</summary>
    public class FactoryDashboardUI : MonoBehaviour
    {
        [SerializeField] private float updateInterval = .5f;
        private VisualElement _panel, _productionContainer, _bottleneckContainer;
        private Label _statusLabel, _qiLabel;
        private VisualElement _root, _details, _tabs;
        private readonly List<VisualElement> _pages = new();
        private readonly List<Button> _tabButtons = new();
        private Button _collapse;
        private bool _collapsed;
        private int _selectedTab;
        private readonly List<BaseMachine> _orderedMachines = new();
        private readonly List<(string text, bool unpowered, BaseMachine machine)> _issues = new();
        private readonly List<string> _outputLines = new();
        private float _updateTimer;
        private bool _isSpiritSense;
        private readonly HashSet<string> _openPanels = new();
        private readonly ProductionHistory history = new();
        private readonly List<string> completed = new();
        private VisualElement actual;
        private readonly Dictionary<ItemData, float> _rates = new();

        public void InitializeUI(VisualElement root)
        {
            _root = root;
            // Keep the authored template parent: it owns the dashboard stylesheet.
            _panel = root.Q<VisualElement>("FactoryDashboardPanel");
            if (_panel == null) { _panel = new VisualElement { name = "FactoryDashboardPanel" }; root.Add(_panel); }
            _panel.Clear(); _pages.Clear(); _tabButtons.Clear();
            _panel.AddToClassList("dashboard-panel");
            var header = new VisualElement(); header.AddToClassList("dashboard-header"); _panel.Add(header);
            AddLabel(header, "FACTORY", "dashboard-title");
            _collapse = new Button(() => { _collapsed = !_collapsed; ApplyExpandedState(); }) { text = "Hide", name = "FactoryCollapse" };
            _collapse.AddToClassList("dashboard-toggle"); header.Add(_collapse);
            _statusLabel = AddLabel(_panel, "", "dashboard-line", "FactoryMachineStatus");
            _details = new VisualElement(); _details.AddToClassList("dashboard-details"); _panel.Add(_details);
            _tabs = new VisualElement(); _tabs.AddToClassList("dashboard-tabs"); _details.Add(_tabs);
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "FactoryDashboardScroll" };
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.style.flexShrink = 1;
            scroll.style.minHeight = 0;
            _details.Add(scroll);
            foreach (var title in new[] { "Qi balance", "Output", "Issues" })
            {
                int index = _pages.Count;
                var page = new VisualElement(); page.AddToClassList("dashboard-page"); scroll.Add(page); _pages.Add(page);
                var button = new Button(() => SelectTab(index)) { text = title, name = "FactoryTab" + index };
                button.AddToClassList("dashboard-tab"); _tabs.Add(button); _tabButtons.Add(button);
            }
            _qiLabel = AddLabel(_pages[0], "", "dashboard-readout", "FactoryQiBalance");
            AddLabel(_pages[0], "Exploring uses passive regeneration. Meditation adds its bonus. Only working machines draw Qi.",
                "dashboard-note");
            AddLabel(_pages[1], "MADE IN THE LAST 60 SECONDS", "dashboard-section");
            actual = new VisualElement { name = "ActualProduction" };
            _pages[1].Add(actual);
            AddLabel(_pages[1], "OUTPUT WHILE RUNNING", "dashboard-section");
            AddLabel(_pages[1], "Estimated items/min for current batches. Mining and transport are not included.", "dashboard-note");
            _productionContainer = new VisualElement { name = "ProductionRates" };
            _pages[1].Add(_productionContainer);
            AddLabel(_pages[2], "NEEDS ATTENTION", "dashboard-section");
            AddLabel(_pages[2], "Select a machine to open its controls.", "dashboard-note");
            _bottleneckContainer = new VisualElement { name = "Bottlenecks" };
            _bottleneckContainer.RegisterCallback<ClickEvent>(evt => InspectIssue(evt.target as VisualElement));
            _bottleneckContainer.RegisterCallback<NavigationSubmitEvent>(evt =>
            { if (InspectIssue(evt.target as VisualElement)) evt.StopPropagation(); });
            _pages[2].Add(_bottleneckContainer);
            SelectTab(_selectedTab); ApplyExpandedState();
            _panel.style.display = DisplayStyle.None;
        }

        private void SelectTab(int index)
        {
            _selectedTab = index;
            for (int i = 0; i < _pages.Count; i++)
            {
                _pages[i].style.display = i == index ? DisplayStyle.Flex : DisplayStyle.None;
                _tabButtons[i].EnableInClassList("dashboard-tab--selected", i == index);
            }
            var scroll = _panel.Q<ScrollView>("FactoryDashboardScroll");
            if (scroll != null) scroll.scrollOffset = Vector2.zero;
        }

        private bool InspectIssue(VisualElement target)
        {
            if (target?.userData is not BaseMachine machine || machine == null) return false;
            MachineInteractedEvent.Publish(machine);
            return true;
        }

        private void ApplyExpandedState()
        {
            _details.style.display = _collapsed ? DisplayStyle.None : DisplayStyle.Flex;
            _collapse.text = _collapsed ? "Show" : "Hide";
            _collapse.tooltip = _collapsed ? "Expand factory overview" : "Collapse factory overview";
        }

        private bool ShouldShow => _isSpiritSense && _openPanels.Count == 0 &&
            (Services.Get<GameStateMachine>() == null || !Services.Get<GameStateMachine>().IsPaused) &&
            (_root?.Q<VisualElement>("ControlsOverlay") is not VisualElement controls || controls.style.display.value == DisplayStyle.None);

        private void PositionPanel()
        {
            if (_root == null || _root.worldBound.height <= 0) return;
            var objective = _root.Q<VisualElement>("ObjectivePanel");
            float top = 110;
            if (objective != null && objective.resolvedStyle.display != DisplayStyle.None && objective.worldBound.height > 0)
                top = objective.worldBound.yMax - _root.worldBound.y + 12;
            _panel.style.top = top;
            _panel.style.maxHeight = Mathf.Max(100, _root.worldBound.height - top - 96);
        }

        /// <summary>
        /// Adds a styled line. Appearance is a USS class, never an inline colour —
        /// this panel used to hardcode a dozen Color literals and was the reason it
        /// looked nothing like the rest of the UI.
        /// </summary>
        private static Label AddLabel(VisualElement parent, string text, string ussClass, string name = null)
        {
            var label = new Label(text) { name = name };
            label.AddToClassList(ussClass);
            label.style.flexShrink = 0;
            parent.Add(label);
            return label;
        }

        private void OnEnable()
        {
            EventBus<MachineProcessingCompletedEvent>.Subscribe(ReceiveMachineProcessingCompleted);
            UnityEngine.SceneManagement.SceneManager.activeSceneChanged += ChangeScene;
            EventBus<MeditationToggledEvent>.Subscribe(ReceiveMeditationToggled);
            EventBus<PanelStateChangedEvent>.Subscribe(ReceivePanelStateChanged);
            EventBus<PauseStateChangedEvent>.Subscribe(ReceivePauseStateChanged);
        }
        private void OnDisable()
        {
            EventBus<MachineProcessingCompletedEvent>.Unsubscribe(ReceiveMachineProcessingCompleted);
            UnityEngine.SceneManagement.SceneManager.activeSceneChanged -= ChangeScene;
            history.Clear();
            EventBus<MeditationToggledEvent>.Unsubscribe(ReceiveMeditationToggled);
            EventBus<PanelStateChangedEvent>.Unsubscribe(ReceivePanelStateChanged);
            EventBus<PauseStateChangedEvent>.Unsubscribe(ReceivePauseStateChanged);
            _openPanels.Clear();
        }
        private void ChangeScene(UnityEngine.SceneManagement.Scene from, UnityEngine.SceneManagement.Scene to) => history.Clear();
        private void ReceiveMachineProcessingCompleted(MachineProcessingCompletedEvent value) =>
            RecordBatch(value.Machine.Resolve<UnityEngine.MonoBehaviour>(), value.Recipe);

        private void RecordBatch(MonoBehaviour source, RecipeData recipe) => history.Record(Time.time, recipe);
        private void ReceiveMeditationToggled(MeditationToggledEvent value) => HandleMeditationToggled(value.IsMeditating);

        private void HandleMeditationToggled(bool active) { _isSpiritSense = active; ApplyVisibility(); }
        private void ReceivePanelStateChanged(PanelStateChangedEvent value) => HandlePanelState(value.PanelId, value.IsOpen);

        private void HandlePanelState(string id, bool open)
        {
            if (open)
                _openPanels.Add(id);
            else _openPanels.Remove(id);
            ApplyVisibility();
        }
        private void ReceivePauseStateChanged(PauseStateChangedEvent value) => HandlePauseState(value.IsPaused);

        private void HandlePauseState(bool paused) => ApplyVisibility();
        private void ApplyVisibility()
        {
            if (_panel == null) return;
            bool show = ShouldShow;
            _panel.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (show) { PositionPanel(); RefreshDashboard(); _updateTimer = updateInterval; }
        }
        private void Update()
        {
            if (_panel == null) return;
            if (ShouldShow != (_panel.style.display.value != DisplayStyle.None)) ApplyVisibility();
            if (_panel.style.display.value == DisplayStyle.None) return;
            _updateTimer -= Time.unscaledDeltaTime;
            if (_updateTimer > 0) return;
            _updateTimer = updateInterval;
            PositionPanel(); RefreshDashboard();
        }

        private void RefreshDashboard()
        {
            var network = Services.Get<QiNetwork>();
            var machines = network != null ? network.RegisteredMachines : null;
            var stats = PlayerPersistence.Current != null ? PlayerPersistence.Current.GetComponent<IPlayerVitals>()
                : Services.Get<IPlayerVitals>();
            double demand = network != null ? network.TotalDemand : 0;
            if (stats != null)
            {
                double exploring = stats.PassiveQiRate - demand;
                double balance = stats.CurrentQiRegenRate - demand;
                _qiLabel.text = $"Qi reserve: {stats.currentQi:0.#} / {stats.MaxQi:0.#}\n\nPassive gain: " +
                    $"+{stats.PassiveQiRate:0.##} Qi/s\nMachine draw: " +
                    $"{demand:0.##} Qi/s\n\nExploring balance: {exploring:+0.##;-0.##;0} Qi/s\nMeditating balance: " +
                    $"{stats.PassiveQiRate + stats.MeditationBonusRate - demand:+0.##;-0.##;0} Qi/s";
                if (balance < -.001)
                    _qiLabel.text += $"\n\nReserve lasts about {stats.currentQi / -balance:0} s at this load.";
            }
            else _qiLabel.text = "Qi source unavailable.";
            history.Expire(Time.time);
            completed.Clear();
            foreach (var pair in history.Totals)
                if (pair.Key) completed.Add($"{pair.Key.DisplayName}    × {pair.Value}");
            completed.Sort(System.StringComparer.CurrentCulture);
            if (completed.Count == 0) completed.Add("No completed batches yet.");
            SyncRows(actual, completed.Count, i => completed[i], "dashboard-rate");
            _rates.Clear(); _issues.Clear(); _outputLines.Clear(); _orderedMachines.Clear();
            int running = 0, blocked = 0, waiting = 0, ready = 0, standby = 0, count = 0;
            if (machines != null) foreach (var machine in machines) if (machine != null) _orderedMachines.Add(machine);
            _orderedMachines.Sort((a, b) => a.GetInstanceID().CompareTo(b.GetInstanceID()));
            foreach (var machine in _orderedMachines)
            {
                if (machine == null) continue;
                count++;
                var status = MachineView.EvaluateProduction(machine);
                if (status == MachineView.Status.Standby) { standby++; continue; }
                if (status == MachineView.Status.Running)
                {
                    running++;
                    // Key by the item asset, so similarly named resources stay distinct.
                    foreach (var output in machine.ProcessingRecipe.outputs)
                    {
                        if (output.item == null) continue;
                        float value = machine.ProcessingDuration > 0 ? output.amount * 60f / machine.ProcessingDuration : 0;
                        _rates.TryGetValue(output.item, out float existing);
                        _rates[output.item] = existing + value;
                    }
                    continue;
                }
                if (status == MachineView.Status.NoInput) waiting++;
                else if (status == MachineView.Status.Idle) ready++;
                else blocked++;
                string machineName = machine.MachineData != null ? machine.MachineData.machineName : "Machine";
                string reason = MachineView.Describe(status, machine);
                if (status == MachineView.Status.OutputFull) reason += " — collect output or connect storage";
                if (status == MachineView.Status.NoInput) reason += " — supply ingredients or check incoming pipes";
                _issues.Add(($"{machineName} ({machine.transform.position.x:0}, {machine.transform.position.z:0})\n{reason}",
                    status == MachineView.Status.Unpowered, machine));
            }
            foreach (var pair in _rates)
                _outputLines.Add($"{(pair.Key != null ? pair.Key.DisplayName : "?")}: {pair.Value:0.#}/min");
            _outputLines.Sort(System.StringComparer.CurrentCulture);
            if (_rates.Count == 0) _outputLines.Add("No batches running.");
            _statusLabel.text = count == 0 ? "No production machines placed."
                : $"{running} running  ·  {blocked} blocked  ·  {standby} standby\n{waiting} waiting for input  ·  {ready} ready";
            _tabButtons[2].text = $"Issues ({count - running - standby})";
            if (_issues.Count == 0) _issues.Add((count == 0 ? "Place and supply a production machine to begin." : running == 0
                ? "Machines are on standby. Open a machine to resume it." : "All enabled production machines are running.", false, null));
            // Update existing rows to preserve scroll position and pointer targets.
            SyncRows(_productionContainer, _outputLines.Count, i => _outputLines[i], "dashboard-rate");
            SyncRows(_bottleneckContainer, _issues.Count, i => _issues[i].text, "dashboard-bottleneck");
            for (int i = 0; i < _issues.Count; i++)
            {
                var row = _bottleneckContainer[i];
                row.userData = _issues[i].machine;
                row.focusable = _issues[i].machine != null;
                row.tooltip = row.focusable ? "Open machine controls" : "";
                row.EnableInClassList("dashboard-bottleneck--interactive", row.focusable);
                row.EnableInClassList("dashboard-bottleneck--unpowered", _issues[i].unpowered);
            }
        }

        private static void SyncRows(VisualElement container, int count, System.Func<int, string> text, string style)
        {
            while (container.childCount > count) container.RemoveAt(container.childCount - 1);
            for (int i = 0; i < count; i++)
            {
                if (i >= container.childCount) AddLabel(container, "", style);
                ((Label)container[i]).text = text(i);
            }
        }
    }
}
