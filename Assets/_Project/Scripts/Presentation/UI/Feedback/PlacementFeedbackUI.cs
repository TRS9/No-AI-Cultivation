using CultivationGame.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.UI;

namespace CultivationGame.Presentation.UI.Feedback
{
    /// <summary>
    /// Compact placement status above the centered hotbar. Hidden when no ghost
    /// is active; controls are available in the help screen instead of a HUD legend.
    /// </summary>
    public class PlacementFeedbackUI : MonoBehaviour
    {
        private VisualElement _panel;
        private Label _machineLabel;
        private Label _reasonLabel;
        private bool _placing;
        private bool _pipeTool;
        private bool _buildMode;
        private VisualElement _root;

        public void InitializeUI(VisualElement root)
        {
            _root = root;
            _panel = root.Q<VisualElement>("PlacementFeedback");
            if (_panel == null)
            {
                _panel = new VisualElement { name = "PlacementFeedback" };
                _panel.AddToClassList("placement-feedback");
                _panel.pickingMode = PickingMode.Ignore;
                _machineLabel = new Label { name = "PlacementMachine" }; _machineLabel.AddToClassList("placement-feedback__machine");
                _reasonLabel = new Label { name = "PlacementReason" }; _reasonLabel.AddToClassList("placement-feedback__reason");
                _panel.Add(_machineLabel); _panel.Add(_reasonLabel);
                root.Add(_panel);
            }
            else
            {
                _machineLabel = _panel.Q<Label>("PlacementMachine");
                _reasonLabel = _panel.Q<Label>("PlacementReason");
            }
            _panel.style.display = DisplayStyle.None;

            EventBus<BuildModeToggledEvent>.Unsubscribe(ReceiveBuildModeToggled);
            EventBus<BuildModeToggledEvent>.Subscribe(ReceiveBuildModeToggled);
            EventBus<BuildModeGhostStartedEvent>.Unsubscribe(ReceiveBuildModeGhostStarted);
            EventBus<BuildModeGhostStartedEvent>.Subscribe(ReceiveBuildModeGhostStarted);
            EventBus<BuildModeGhostCancelledEvent>.Unsubscribe(ReceiveBuildModeGhostCancelled);
            EventBus<BuildModeGhostCancelledEvent>.Subscribe(ReceiveBuildModeGhostCancelled);
            EventBus<PlacementValidityChangedEvent>.Unsubscribe(ReceivePlacementValidityChanged);
            EventBus<PlacementValidityChangedEvent>.Subscribe(ReceivePlacementValidityChanged);
        }

        private void OnDisable()
        {
            EventBus<BuildModeToggledEvent>.Unsubscribe(ReceiveBuildModeToggled);
            EventBus<BuildModeGhostStartedEvent>.Unsubscribe(ReceiveBuildModeGhostStarted);
            EventBus<BuildModeGhostCancelledEvent>.Unsubscribe(ReceiveBuildModeGhostCancelled);
            EventBus<PlacementValidityChangedEvent>.Unsubscribe(ReceivePlacementValidityChanged);
        }

        private void Update()
        {
            if (_panel == null || !_buildMode || _panel.panel == null) return;
            var state = Services.Get<GameStateMachine>();
            var catalogue = _root.Q<VisualElement>("MachineCataloguePanel");
            bool obscured = state != null && (state.IsPaused || state.AnyPanelOpen) ||
                catalogue != null && catalogue.resolvedStyle.display != DisplayStyle.None;
            _panel.style.display = obscured || !_placing ? DisplayStyle.None : DisplayStyle.Flex;
            _panel.style.width = Mathf.Min(300, Mathf.Max(120, _root.worldBound.width - 32));
            if (_reasonLabel != null)
                _reasonLabel.style.display = string.IsNullOrEmpty(_reasonLabel.text) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private void ReceiveBuildModeToggled(BuildModeToggledEvent value) => HandleBuildMode(value.IsBuildMode);

        private void HandleBuildMode(bool on)
        {
            _buildMode = on;
            if (!on) { _placing = false; _pipeTool = false; }
            Refresh();
        }

        private void ReceiveBuildModeGhostStarted(BuildModeGhostStartedEvent value) => HandleGhostStarted(value.Machine);

        private void HandleGhostStarted(MachineData machine)
        {
            _placing = true;
            _pipeTool = machine.machineType == MachineType.SpiritPipe;
            if (_machineLabel != null)
            {
                string cost = Services.Get<IPlacementCommands>()?.CostText(machine) ?? "";
                string power = machine.qiConsumptionRate > 0f ? $"  ·  from {machine.qiConsumptionRate:0.#} Qi/s" : "";
                var placement = Services.Get<IPlacementCommands>();
                _machineLabel.text = _pipeTool
                    ? $"Laying {machine.machineName}  ·  {cost} per 4 m  ·  " +
                        $"{placement?.CurrentPipeRoutingModeLabel ?? "Rounded bends"}  ·  R cycles"
                    : $"Placing {machine.machineName}  ·  {cost}{power}";
            }
            if (_reasonLabel != null) { _reasonLabel.text = ""; SetReasonClass("placement-feedback__reason--good"); }
            Refresh();
        }

        private void ReceiveBuildModeGhostCancelled(BuildModeGhostCancelledEvent value) => HandleGhostCancelled();

        private void HandleGhostCancelled()
        {
            _placing = false;
            _pipeTool = false;
            Refresh();
        }

        private void ReceivePlacementValidityChanged(PlacementValidityChangedEvent value) =>
            HandleValidity(value.Valid, value.Block, value.Detail);

        private void HandleValidity(bool valid, PlacementBlock block, string detail)
        {
            if (_reasonLabel == null) return;
            if (block == PlacementBlock.Warning)
            {
                _reasonLabel.text = detail;
                SetReasonClass("placement-feedback__reason--warn");
            }
            else if (valid || block == PlacementBlock.None)
            {
                _reasonLabel.text = !string.IsNullOrEmpty(detail) ? detail : (_placing ? "Valid position" : "");
                SetReasonClass("placement-feedback__reason--good");
            }
            else
            {
                _reasonLabel.text = string.IsNullOrEmpty(detail) ? block.ToString() : detail;
                SetReasonClass("placement-feedback__reason--bad");
            }
        }

        private void SetReasonClass(string cls)
        {
            _reasonLabel.RemoveFromClassList("placement-feedback__reason--good");
            _reasonLabel.RemoveFromClassList("placement-feedback__reason--bad");
            _reasonLabel.RemoveFromClassList("placement-feedback__reason--warn");
            _reasonLabel.AddToClassList(cls);
        }

        private void Refresh()
        {
            if (_panel == null) return;
            _panel.style.display = _buildMode && _placing ? DisplayStyle.Flex : DisplayStyle.None;
            if (!_placing && _machineLabel != null) _machineLabel.text = "";
            if (!_placing && _reasonLabel != null) _reasonLabel.text = "";
        }
    }
}
