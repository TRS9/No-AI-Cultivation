using CultivationGame.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;
using CultivationGame.Core;
using CultivationGame.Player;
using CultivationGame.Systems;
using CultivationGame.Gameplay.Progression;
using CultivationGame.UI;

namespace CultivationGame.Presentation.UI.Breakthrough
{
    public class BreakthroughController : MonoBehaviour
    {
        private const string PanelId = "Breakthrough";
        private VisualElement _overlay;
        private VisualElement _panel;
        private Label _resultLabel;
        private Label _descriptionLabel;
        private Label _titleLabel;
        private IVisualElementScheduledItem _hideSchedule;
        private IVisualElementScheduledItem _finalizeSchedule;
        private IVisualElementScheduledItem _refreshSchedule;

        public void InitializeUI(VisualElement root)
        {
            _overlay = root.Q<VisualElement>("BreakthroughOverlay");
            _panel = root.Q<VisualElement>("BreakthroughPanel");
            _resultLabel = root.Q<Label>("BreakthroughResultLabel");
            _descriptionLabel = root.Q<Label>("BreakthroughDescription");
            _titleLabel = root.Q<Label>("BreakthroughTitle");
            _refreshSchedule?.Pause();
            _refreshSchedule=root.schedule.Execute(()=>{if(_confirmVisible)DescribeAttempt();}).Every(250);

            _overlay?.Q<Button>("ConfirmBtn")?.RegisterCallback<ClickEvent>(OnConfirm);
            _overlay?.Q<Button>("CancelBtn")?.RegisterCallback<ClickEvent>(OnCancel);

            EventBus<BreakthroughConfirmRequestedEvent>.Subscribe(ShowConfirmation);
            EventBus<RealmBreakthroughEvent>.Subscribe(ReceiveRealmBreakthrough);
            EventBus<PanelStateChangedEvent>.Subscribe(ReceivePanelStateChanged);

            // Escape cancels the attempt instead of opening the pause menu behind it.
            GameStateMachine.Unregister(TryCancelOnEscape);
            GameStateMachine.Register(TryCancelOnEscape);
        }

        private void OnDisable()
        {
            EventBus<BreakthroughConfirmRequestedEvent>.Unsubscribe(ShowConfirmation);
            EventBus<RealmBreakthroughEvent>.Unsubscribe(ReceiveRealmBreakthrough);
            EventBus<PanelStateChangedEvent>.Unsubscribe(ReceivePanelStateChanged);
            _hideSchedule?.Pause(); _finalizeSchedule?.Pause();
            _refreshSchedule?.Pause();
            GameStateMachine.Unregister(TryCancelOnEscape);
        }

        /// <summary>True only while the confirm/cancel prompt is actually on screen.</summary>
        private bool _confirmVisible;

        /// <summary>
        /// Claims Escape only while the confirmation prompt is up. The result banner
        /// deliberately does not claim it — that plays out on its own timer and there is
        /// nothing left to cancel.
        ///
        /// Visibility is tracked explicitly rather than read back from
        /// <c>style.display.value</c>: DisplayStyle.Flex is 0, so an element whose inline
        /// display was never set reports "Flex", and this consumer would have swallowed
        /// every Escape press in the game from startup onward.
        /// </summary>
        private bool TryCancelOnEscape()
        {
            if (!_confirmVisible) return false;
            Hide();
            return true;
        }

        private void ShowConfirmation(BreakthroughConfirmRequestedEvent _)
        {
            if (_overlay == null) return;
            _hideSchedule?.Pause(); _finalizeSchedule?.Pause();
            Services.Get<GameStateMachine>()?.OpenPanel(PanelId);
            _overlay.style.display = DisplayStyle.Flex;
            _panel.style.display = DisplayStyle.Flex;
            _confirmVisible = true;
            if (_resultLabel != null) _resultLabel.style.opacity = 0f;
            DescribeAttempt();
        }

        /// <summary>
        /// Spell out the odds and what a failure costs. The decision to spend a
        /// Breakthrough Pill only means anything if the player can see the numbers first.
        /// </summary>
        private void DescribeAttempt()
        {
            if (_descriptionLabel == null) return;

            var stats = PlayerPersistence.Current != null
                ? PlayerPersistence.Current.GetComponent<IPlayerVitals>() : null;
            var realm = stats != null ? stats.currentRealm : null;
            var system = Services.Get<BreakthroughSystem>();

            if (realm == null || realm.nextRealm == null || system == null)
            {
                _descriptionLabel.text = realm != null && realm.nextRealm == null ? "You have reached the final realm."
                    : "Cultivation information is not available yet.";
                _overlay?.Q<Button>("ConfirmBtn")?.SetEnabled(false);
                if (_titleLabel != null) _titleLabel.text = "BREAKTHROUGH";
                return;
            }

            bool bottleneck = BreakthroughSystem.IsMajorBoundary(realm);
            float chance = system.SuccessChance(realm);
            float loss = system.PendingQiLoss(realm);
            float insight = system.CurrentInsight;

            if (_titleLabel != null)
                _titleLabel.text = bottleneck ? "BOTTLENECK" : "BREAKTHROUGH";

            string line = bottleneck
                ? $"{realm.realmName} → {realm.nextRealm.realmName}\nA new realm resists you."
                : $"{realm.realmName} → {realm.nextRealm.realmName}";

            line += $"\n\nCultivation: {stats.cultivationProgress:N0} / {stats.CultivationRequired:N0}";
            line += $"\nQi needed: {stats.BreakthroughQiCost:N0} / available {stats.currentQi:N0}";
            if (!stats.CultivationReady) line += "\nRefine cultivation pills to advance.";
            line += $"\nChance of success: {chance:P0}";
            if (insight > 0f)
                line += $"   (insight +{insight:P0} from {system.FailedAttempts} attempt{(system.FailedAttempts == 1 ? "" : "s")})";
            if (CultivationBuffs.BreakthroughBonus > 0f)
                line += $"\nPill bonus: +{CultivationBuffs.BreakthroughBonus:P0}";
            line += $"\nOn failure you lose {loss:P0} of your Qi.";
            line += " Cultivation is preserved.";
            _overlay?.Q<Button>("ConfirmBtn")?.SetEnabled(stats.CanBreakthrough);

            _descriptionLabel.style.whiteSpace = WhiteSpace.Normal; // several lines now, not one
            _descriptionLabel.text = line;
        }

        private void OnConfirm(ClickEvent evt)
        {
            Hide();
            AttemptBreakthroughEvent.Publish();
        }

        private void OnCancel(ClickEvent evt)
        {
            Hide();
        }

        private void ReceiveRealmBreakthrough(RealmBreakthroughEvent value) => ShowResult(value.Success, value.RealmName);

        private void ShowResult(bool success, string realmName)
        {
            if (_resultLabel == null || _overlay == null) return;
            _hideSchedule?.Pause(); _finalizeSchedule?.Pause();
            Services.Get<GameStateMachine>()?.OpenPanel(PanelId);

            _overlay.style.display = DisplayStyle.Flex;
            _panel.style.display = DisplayStyle.None;
            _confirmVisible = false;

            _resultLabel.RemoveFromClassList("breakthrough-result--success");
            _resultLabel.RemoveFromClassList("breakthrough-result--failure");

            if (success)
            {
                _resultLabel.text = $"BREAKTHROUGH!\n{realmName}";
                _resultLabel.AddToClassList("breakthrough-result--success");
            }
            else
            {
                _resultLabel.text = "BREAKTHROUGH FAILED\nQi Destabilized";
                _resultLabel.AddToClassList("breakthrough-result--failure");
            }

            _resultLabel.style.opacity = 1f;

            _hideSchedule?.Pause();
            _hideSchedule = _resultLabel.schedule.Execute(() =>
            {
                _resultLabel.style.opacity = 0f;
                _finalizeSchedule = _resultLabel.schedule.Execute(Hide);
                _finalizeSchedule.ExecuteLater(800);
            });
            _hideSchedule.ExecuteLater(1500);
        }

        private void Hide()
        {
            Services.Get<GameStateMachine>()?.ClosePanel(PanelId);
            HideVisuals();
        }

        private void ReceivePanelStateChanged(PanelStateChangedEvent value) => HandlePanelState(value.PanelId, value.IsOpen);

        private void HandlePanelState(string id, bool open)
        {
            if (id == PanelId && !open) HideVisuals();
        }

        private void HideVisuals()
        {
            _hideSchedule?.Pause(); _finalizeSchedule?.Pause();
            if (_overlay != null) _overlay.style.display = DisplayStyle.None;
            if (_panel != null) _panel.style.display = DisplayStyle.None;
            _confirmVisible = false;
        }
    }
}
