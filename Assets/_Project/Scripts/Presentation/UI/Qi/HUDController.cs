using CultivationGame.Gameplay;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Unity.Properties;
using CultivationGame.Core;
using CultivationGame.Presentation.UI.DataSources;
using CultivationGame.UI;

namespace CultivationGame.Presentation.UI.Qi
{
    public class HUDController : MonoBehaviour
    {
        [SerializeField] private HUDDataSource hudData;
        private bool _ownsDataSubscription;

        private LiquidCircle _qiCircle;
        private Label _realmNameLabel;
        private Button _breakthroughBtn;
        private Label _meditationBonusLabel;
        private Label _interactPrompt;
        private VisualElement _crosshair;
        private ProgressBar _healthBar;
        private Label _healthLabel;
        private VisualElement _buffContainer;
        private Label _momentumChip;
        private ProgressBar _chargeBar;
        private IVisualElementScheduledItem _chargeSchedule;
        private IVisualElementScheduledItem _meditationFadeSchedule;
        private IVisualElementScheduledItem _breakthroughBlinkSchedule;
        private IVisualElementScheduledItem _powerSchedule;
        private Label _qiGoalLabel;
        private Label _powerLabel;
        private double _smoothedDemand;
        private bool _blinkState;
        private bool _buildMode;
        private string _interactionLabel;
        private IPlacementCommands _placementController;
        private VisualElement _root;

        // Track buff UI elements by key
        private readonly Dictionary<string, VisualElement> _buffElements = new();
        private IVisualElementScheduledItem _buffTimerSchedule;

        public void InitializeUI(VisualElement root)
        {
            _root = root;
            var hud = root.Q<VisualElement>("HUD");
            _qiCircle = root.Q<LiquidCircle>("QiCircle");
            _realmNameLabel = root.Q<Label>("RealmNameLabel");
            EventBus<MaxQiChangedEvent>.Unsubscribe(ReceiveMaxQiChanged);
            EventBus<MaxQiChangedEvent>.Subscribe(ReceiveMaxQiChanged);
            EventBus<QiBreakerChangedEvent>.Unsubscribe(ReceiveBreakerChanged);
            EventBus<QiBreakerChangedEvent>.Subscribe(ReceiveBreakerChanged);
            _qiGoalLabel = root.Q<Label>("QiGoalLabel");
            _powerLabel = root.Q<Label>("PowerLabel");
            _powerSchedule = root.schedule.Execute(RefreshPower).Every(250);
            _breakthroughBtn = root.Q<Button>("BreakthroughBtn");
            _meditationBonusLabel = root.Q<Label>("MeditationBonusLabel");
            _interactPrompt = root.Q<Label>("InteractPrompt");
            _crosshair = root.Q<VisualElement>("Crosshair");
            _healthBar = root.Q<ProgressBar>("HealthBar");
            _healthLabel = root.Q<Label>("HealthLabel");
            _buffContainer = root.Q<VisualElement>("BuffContainer");
            _momentumChip = root.Q<Label>("MomentumChip");
            _chargeBar = root.Q<ProgressBar>("HeavyAttackCharge");
            _chargeSchedule = root.schedule.Execute(() => { RefreshCharge(); RefreshInteractPrompt(); }).Every(50);

            _breakthroughBtn?.RegisterCallback<ClickEvent>(OnBreakthroughClicked);

            if (hudData != null)
            {
                hudData.ResetState();
                hudData.Subscribe();
                _ownsDataSubscription = true;

                // Declarative bindings via UI Toolkit data binding
                hud.dataSource = hudData;

                var staminaBar = root.Q<ProgressBar>("StaminaBar");
                staminaBar?.SetBinding("value", new DataBinding
                {
                    dataSourcePath = new PropertyPath(nameof(HUDDataSource.StaminaPercent)),
                    bindingMode = BindingMode.ToTarget
                });

                _healthBar?.SetBinding("value", new DataBinding
                {
                    dataSourcePath = new PropertyPath(nameof(HUDDataSource.HealthPercent)),
                    bindingMode = BindingMode.ToTarget
                });

                var qiLabel = root.Q<Label>("QiLabel");
                qiLabel?.SetBinding("text", new DataBinding
                {
                    dataSourcePath = new PropertyPath(nameof(HUDDataSource.QiLabel)),
                    bindingMode = BindingMode.ToTarget
                });

                _healthLabel?.SetBinding("text", new DataBinding
                {
                    dataSourcePath = new PropertyPath(nameof(HUDDataSource.HealthLabel)),
                    bindingMode = BindingMode.ToTarget
                });

                // Manual bindings for properties that need logic
                hudData.PropertyChanged += OnPropertyChanged;
                hudData.OnBuffAdded += HandleBuffAdded;
                hudData.OnBuffRemoved += HandleBuffRemoved;
            }

            StartBuffTimerUpdates(root);

            EventBus<InteractTargetChangedEvent>.Unsubscribe(ReceiveInteractTargetChanged);
            EventBus<InteractTargetChangedEvent>.Subscribe(ReceiveInteractTargetChanged);
            EventBus<BuildModeToggledEvent>.Unsubscribe(ReceiveBuildModeToggled);
            EventBus<BuildModeToggledEvent>.Subscribe(ReceiveBuildModeToggled);
            EventBus<RealmChangedEvent>.Unsubscribe(ReceiveRealmChanged);
            EventBus<RealmChangedEvent>.Subscribe(ReceiveRealmChanged);
            EventBus<MeditationToggledEvent>.Unsubscribe(ReceiveMeditationToggled);
            EventBus<MeditationToggledEvent>.Subscribe(ReceiveMeditationToggled);
            EventBus<PlayerSpawnedEvent>.Unsubscribe(ReceivePlayerSpawned);
            EventBus<PlayerSpawnedEvent>.Subscribe(ReceivePlayerSpawned);
            EventBus<PanelStateChangedEvent>.Unsubscribe(ReceivePanelStateChanged);
            EventBus<PanelStateChangedEvent>.Subscribe(ReceivePanelStateChanged);
            EventBus<PauseStateChangedEvent>.Unsubscribe(ReceivePauseStateChanged);
            EventBus<PauseStateChangedEvent>.Subscribe(ReceivePauseStateChanged);
            EventBus<MomentumChangedEvent>.Unsubscribe(ReceiveMomentumChanged);
            EventBus<MomentumChangedEvent>.Subscribe(ReceiveMomentumChanged);
        }

        private void ReceiveMomentumChanged(MomentumChangedEvent value) => HandleMomentumChanged(value.Stacks, value.Multiplier);

        /// <summary>
        /// Shows the kill-streak chip. Hidden entirely at zero stacks rather than shown
        /// as "×1", so the HUD stays quiet when nothing is happening.
        /// </summary>
        private void HandleMomentumChanged(int stacks, float multiplier)
        {
            if (_momentumChip == null) return;
            bool active = stacks > 0;
            if (active)
                _momentumChip.text = $"MOMENTUM ×{stacks}  ·  +{(multiplier - 1f) * 100f:0}% DMG";
            _momentumChip.EnableInClassList("momentum-chip--visible", active);
        }

        private void RefreshCharge()
        {
            if (_chargeBar == null) return;
            var player = CultivationGame.Player.PlayerPersistence.Current;
            var combat = player != null ? player.GetComponent<CultivationGame.Player.PlayerCombatController>() : null;
            var state = Services.Get<GameStateMachine>();
            bool visible = combat != null && (combat.ChargeProgress > .01f || combat.CounterReady) && !combat.IsDead &&
                state != null && !state.IsPaused && !state.AnyPanelOpen;
            _chargeBar.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible) return;
            if (combat.CounterReady && combat.ChargeProgress <= .01f)
            {
                _chargeBar.value = combat.CounterRemaining * 100f;
                _chargeBar.title = "Counterstrike   +50%";
                _chargeBar.EnableInClassList("heavy-attack-charge--tired", false);
                return;
            }
            _chargeBar.value = combat.ChargeProgress * 100f;
            var movement = player.GetComponent<CultivationGame.Player.PlayerLocomotion>();
            bool affordable = movement == null || movement.currentStamina >= combat.ChargeStaminaCost;
            _chargeBar.title = !affordable ? "Low stamina"
                : combat.ChargeProgress >= .999f ? "Heavy strike ready"
                : $"Heavy strike {combat.ChargeProgress:P0}";
            _chargeBar.EnableInClassList("heavy-attack-charge--tired", !affordable);
        }

        private void ReceivePlayerSpawned(PlayerSpawnedEvent value) => HandlePlayerSpawned(value.Player);

        private void HandlePlayerSpawned(GameObject player)
        {
            _interactionLabel = null;
            _placementController = null;
            if (hudData == null || player == null) return;
            _lastRealm = null;
            hudData.ResetState();
            var stats = player.GetComponent<IPlayerVitals>();
            if (stats != null)
            {
                QiChangedEvent.Publish(stats.currentQi, stats.MaxQi);
                RealmChangedEvent.Publish(stats.RealmName, stats.SubStage);
                stats.BroadcastMaxQi();
                HandleMeditation(stats.isMeditating);
            }
            // The HUD is persistent and survives scene reloads, so a stale streak chip
            // would otherwise hang over a freshly spawned player.
            HandleMomentumChanged(0, 1f);
            var health = player.GetComponent<HealthSystem>();
            if (health != null) PlayerHealthChangedEvent.Publish(health.CurrentHealth, health.MaxHealth);
            var movement = player.GetComponent<CultivationGame.Player.PlayerLocomotion>();
            if (movement != null) StaminaChangedEvent.Publish(movement.currentStamina, movement.EffectiveMaxStamina);
            Services.Get<CultivationGame.Gameplay.Progression.PillBuffSystem>()?.PublishActiveBuffs();
        }

        private void ReceiveMeditationToggled(MeditationToggledEvent value) => HandleMeditation(value.IsMeditating);

        /// <summary>Spirit Sense frees the mouse cursor — the centre crosshair would only mislead.</summary>
        private void HandleMeditation(bool meditating)
        {
            if (_crosshair != null) _crosshair.style.display = meditating ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private void ReceiveInteractTargetChanged(InteractTargetChangedEvent value) => HandleInteractTarget(value.Label);

        private void HandleInteractTarget(string label)
        {
            _interactionLabel = label;
            RefreshInteractPrompt();
        }

        private void ReceiveBuildModeToggled(BuildModeToggledEvent value) => HandleBuildMode(value.IsBuildMode);

        private void HandleBuildMode(bool active) { _buildMode = active; RefreshInteractPrompt(); }

        private string _lastRealm;
        private void ReceiveRealmChanged(RealmChangedEvent value) => HandleRealmUnlock(value.RealmName, value.SubStage);

        private void HandleRealmUnlock(string realm, string sub)
        {
            // Unlock texts are announced by RealmAdvance with the rest of the gains.
            _lastRealm = realm;
        }

        private void OnDisable()
        {
            EventBus<MaxQiChangedEvent>.Unsubscribe(ReceiveMaxQiChanged);
            EventBus<QiBreakerChangedEvent>.Unsubscribe(ReceiveBreakerChanged);
            EventBus<PanelStateChangedEvent>.Unsubscribe(ReceivePanelStateChanged);
            EventBus<PauseStateChangedEvent>.Unsubscribe(ReceivePauseStateChanged);
            EventBus<InteractTargetChangedEvent>.Unsubscribe(ReceiveInteractTargetChanged);
            EventBus<BuildModeToggledEvent>.Unsubscribe(ReceiveBuildModeToggled);
            EventBus<RealmChangedEvent>.Unsubscribe(ReceiveRealmChanged);
            EventBus<MeditationToggledEvent>.Unsubscribe(ReceiveMeditationToggled);
            EventBus<PlayerSpawnedEvent>.Unsubscribe(ReceivePlayerSpawned);
            EventBus<MomentumChangedEvent>.Unsubscribe(ReceiveMomentumChanged);
            if (_ownsDataSubscription && hudData != null)
            {
                hudData.Unsubscribe();
                hudData.PropertyChanged -= OnPropertyChanged;
                hudData.OnBuffAdded -= HandleBuffAdded;
                hudData.OnBuffRemoved -= HandleBuffRemoved;
                _ownsDataSubscription = false;
            }
            _breakthroughBlinkSchedule?.Pause();
            _buffTimerSchedule?.Pause();
            _chargeSchedule?.Pause();
            _powerSchedule?.Pause();
        }

        private void OnBreakthroughClicked(ClickEvent evt) =>
            NotificationEvent.Publish("Your Qi has reached this realm's ceiling. Fill a Medicine Bath's list and step in " +
                "to break through.", NotificationKind.Info);

        private void ReceiveMaxQiChanged(MaxQiChangedEvent value) => HandleMaxQi(value.Max, value.Target, value.AtCeilingStep);

        /// <summary>The goal line under the realm name: next sub-stage, or the ceiling the bath opens.</summary>
        private void HandleMaxQi(double max, double target, bool atCeilingStep)
        {
            if (_qiGoalLabel == null) return;
            var stats = Services.Get<IPlayerVitals>();
            bool last = stats != null && stats.currentRealm != null && stats.currentRealm.LastStep.nextRealm == null;
            _qiGoalLabel.text = FormatGoal(max, target, atCeilingStep, last);
        }

        public static string FormatGoal(double max, double target, bool atCeilingStep, bool finalRealm)
        {
            if (finalRealm && atCeilingStep && max >= target) return $"Max Qi {max:N0} · the summit";
            if (atCeilingStep)
                return max >= target ? $"Max Qi {max:N0} · ceiling — Medicine Bath" : $"Max Qi {max:N0} / {target:N0} ceiling";
            return $"Max Qi {max:N0} / {target:N0} next stage";
        }

        private void ReceiveBreakerChanged(QiBreakerChangedEvent value) => RefreshPower();

        /// <summary>Regeneration against what the factory is drawing, smoothed so batch starts don't flicker it.</summary>
        private void RefreshPower()
        {
            if (_powerLabel == null) return;
            var stats = Services.Get<IPlayerVitals>();
            var network = Services.Get<CultivationGame.Gameplay.Factory.QiNetwork>();
            if (stats == null) { _powerLabel.text = ""; return; }
            double demand = network != null ? network.TotalDemand : 0;
            _smoothedDemand += (demand - _smoothedDemand) * 0.35;
            if (demand <= 0 && _smoothedDemand < 0.05) _smoothedDemand = 0;
            _powerLabel.text = FormatPower(stats.CurrentQiRegenRate, _smoothedDemand, stats.FactoryTripped);
            _powerLabel.EnableInClassList("power-label--tripped", stats.FactoryTripped);
            bool draining = !stats.FactoryTripped && _smoothedDemand > stats.CurrentQiRegenRate + 1e-3;
            _powerLabel.EnableInClassList("power-label--draining", draining);
        }

        public static string FormatPower(double regenPerSecond, double demandPerSecond, bool tripped)
        {
            string regen = $"{regenPerSecond * 60:N0}/min";
            if (tripped) return $"FACTORY TRIPPED · regen {regen} · restarts at 25%";
            if (demandPerSecond <= 0) return $"Regen {regen} · factory idle";
            return $"Regen {regen} · factory {demandPerSecond * 60:N0}/min";
        }

        private void OnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            switch (e.PropertyName)
            {
                case nameof(HUDDataSource.QiProgress):
                    if (_qiCircle != null) _qiCircle.progress = hudData.QiProgress;
                    break;
                case nameof(HUDDataSource.BreakthroughReady):
                    if (_breakthroughBtn != null)
                    {
                        _breakthroughBtn.EnableInClassList("breakthrough-btn--ready", hudData.BreakthroughReady);
                        UpdateBreakthroughBlink(hudData.BreakthroughReady);
                    }
                    break;
                case nameof(HUDDataSource.RealmName):
                    if (_realmNameLabel != null)
                        _realmNameLabel.text = hudData.RealmName;
                    break;
                case nameof(HUDDataSource.InteractPromptVisible):
                    RefreshInteractPrompt();
                    break;
                case nameof(HUDDataSource.MeditationBonusVisible):
                    HandleMeditationBonus();
                    break;
            }
        }

        private void HandleMeditationBonus()
        {
            if (_meditationBonusLabel == null || !hudData.MeditationBonusVisible) return;

            _meditationBonusLabel.text = hudData.MeditationBonusText;
            _meditationBonusLabel.style.opacity = 1f;
            _meditationFadeSchedule?.Pause();

            var fadeOut = _meditationBonusLabel.schedule.Execute(() =>
            {
                _meditationBonusLabel.style.opacity = 0f;
                var hide = _meditationBonusLabel.schedule.Execute(() => hudData.HideMeditationBonus());
                hide.ExecuteLater(800);
            });
            fadeOut.ExecuteLater(500);
            _meditationFadeSchedule = fadeOut;
        }

        // --- Breakthrough Blink ---
        private void UpdateBreakthroughBlink(bool ready)
        {
            _breakthroughBlinkSchedule?.Pause();
            if (!ready || _breakthroughBtn == null)
            {
                _breakthroughBtn?.RemoveFromClassList("breakthrough-blink-on");
                return;
            }

            _blinkState = false;
            _breakthroughBlinkSchedule = _breakthroughBtn.schedule.Execute(() =>
            {
                _blinkState = !_blinkState;
                _breakthroughBtn.EnableInClassList("breakthrough-blink-on", _blinkState);
            }).Every(600);
        }

        private void ReceivePanelStateChanged(PanelStateChangedEvent value) => HandlePanelState(value.PanelId, value.IsOpen);

        private void HandlePanelState(string panel, bool open) => RefreshInteractPrompt();
        private void ReceivePauseStateChanged(PauseStateChangedEvent value) => HandlePauseState(value.IsPaused);

        private void HandlePauseState(bool paused) => RefreshInteractPrompt();
        private void RefreshInteractPrompt()
        {
            if (_interactPrompt == null) return;
            bool blocked = Services.Get<GameStateMachine>() != null &&
                (Services.Get<GameStateMachine>().AnyPanelOpen || Services.Get<GameStateMachine>().IsPaused);
            bool visible;
            if (_buildMode)
            {
                if (_placementController == null) _placementController = Services.Get<IPlacementCommands>();
                var machine = _placementController != null ? _placementController.HoveredMachine : null;
                visible = machine && !_placementController.IsPlacing;
                _interactPrompt.text = machine is IInteractPrompt prompt ? prompt.InteractPrompt : machine ? machine.name : "";
            }
            else
            {
                visible = hudData != null && hudData.InteractPromptVisible;
                _interactPrompt.text = string.IsNullOrEmpty(_interactionLabel) ? "E  ·  Interact" : $"E  ·  {_interactionLabel}";
            }
            _interactPrompt.style.bottom = _buildMode ? 120 : 132;
            _interactPrompt.style.maxWidth = Mathf.Min(460, Mathf.Max(120, _root.worldBound.width * .9f));
            _interactPrompt.style.display = visible && !blocked ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // One card per pill. A dose may grant several effects, each with its own
        // gameplay record; those records must not look like extra consumed pills.
        private void HandleBuffAdded(ActiveBuff buff) => RefreshBuffGroups();
        private void HandleBuffRemoved(ActiveBuff buff) => RefreshBuffGroups();
        private void RefreshBuffGroups()
        {
            if (_buffContainer == null || hudData == null) return;
            if (hudData.ActiveBuffs.Count == 0 && _buffElements.Count == 0) return;
            var groups = hudData.ActiveBuffs.GroupBy(b => b.PillName ?? "Pill").ToList();
            foreach (var key in _buffElements.Keys.ToArray())
            {
                if (groups.Any(g => g.Key == key)) continue;
                _buffElements[key].RemoveFromHierarchy();
                _buffElements.Remove(key);
            }
            foreach (var group in groups)
            {
                if (!_buffElements.TryGetValue(group.Key, out var icon))
                {
                    icon = new VisualElement();
                    icon.AddToClassList("buff-icon");
                    foreach (var kind in new[] { "name", "effects", "timer" })
                    {
                        var label = new Label(); label.AddToClassList("buff-icon__" + kind); icon.Add(label);
                    }
                    _buffContainer.Add(icon);
                    _buffElements[group.Key] = icon;
                }
                int doses = group.GroupBy(b => b.BuffName).Max(g => g.Count());
                var next = group.OrderBy(b => b.RemainingTime).First();
                icon.Q<Label>(className: "buff-icon__name").text = group.Key + (doses > 1 ? $" ×{doses}" : "");
                icon.Q<Label>(className: "buff-icon__effects").text = string.Join(" · ", group.Select(b => b.BuffName).Distinct());
                icon.Q<Label>(className: "buff-icon__timer").text = (doses > 1 ? "Next expires: " : "Remaining: ") + next.FormattedTime;
                icon.tooltip = "Active pill effects. Stacks expire separately; the timer shows the next expiry.";
            }
        }

        private void StartBuffTimerUpdates(VisualElement root)
        {
            _buffTimerSchedule = root.schedule.Execute(RefreshBuffGroups).Every(500);
        }
    }
}
