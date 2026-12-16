using CultivationGame.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;
using CultivationGame.Core;
using CultivationGame.Player;
using CultivationGame.Systems;
using CultivationGame.Gameplay.Factory;
using CultivationGame.Gameplay.Progression;
using CultivationGame.UI;

namespace CultivationGame.Presentation.UI.Breakthrough
{
    /// <summary>
    /// The medicine bath's panel: the current major realm's requirement list, what is already
    /// in the bath, a button to add what the player carries, and Step In once the list is
    /// complete and maximum Qi stands at the ceiling. Also plays the breakthrough banner when
    /// a major realm is entered.
    /// </summary>
    public class BreakthroughController : MonoBehaviour
    {
        private const string PanelId = "Breakthrough";
        private VisualElement _overlay;
        private VisualElement _panel;
        private VisualElement _list;
        private Label _resultLabel;
        private Label _descriptionLabel;
        private Label _titleLabel;
        private Button _confirm;
        private Button _deposit;
        private MedicineBath _bath;
        private IVisualElementScheduledItem _hideSchedule;
        private IVisualElementScheduledItem _finalizeSchedule;
        private IVisualElementScheduledItem _refreshSchedule;

        public void InitializeUI(VisualElement root)
        {
            _overlay = root.Q<VisualElement>("BreakthroughOverlay");
            _panel = root.Q<VisualElement>("BreakthroughPanel");
            _list = root.Q<VisualElement>("BathRequirements");
            _resultLabel = root.Q<Label>("BreakthroughResultLabel");
            _descriptionLabel = root.Q<Label>("BreakthroughDescription");
            _titleLabel = root.Q<Label>("BreakthroughTitle");
            _confirm = _overlay?.Q<Button>("ConfirmBtn");
            _deposit = _overlay?.Q<Button>("DepositBtn");
            _refreshSchedule?.Pause();
            _refreshSchedule = root.schedule.Execute(() => { if (_confirmVisible) Describe(); }).Every(250);

            _confirm?.RegisterCallback<ClickEvent>(OnConfirm);
            _deposit?.RegisterCallback<ClickEvent>(OnDeposit);
            _overlay?.Q<Button>("CancelBtn")?.RegisterCallback<ClickEvent>(OnCancel);

            EventBus<MedicineBathInteractedEvent>.Unsubscribe(ReceiveBathInteracted);
            EventBus<MedicineBathInteractedEvent>.Subscribe(ReceiveBathInteracted);
            EventBus<RealmBreakthroughEvent>.Unsubscribe(ReceiveRealmBreakthrough);
            EventBus<RealmBreakthroughEvent>.Subscribe(ReceiveRealmBreakthrough);
            EventBus<PanelStateChangedEvent>.Unsubscribe(ReceivePanelStateChanged);
            EventBus<PanelStateChangedEvent>.Subscribe(ReceivePanelStateChanged);

            // Escape closes the bath instead of opening the pause menu behind it.
            GameStateMachine.Unregister(TryCancelOnEscape);
            GameStateMachine.Register(TryCancelOnEscape);
        }

        private void OnDisable()
        {
            EventBus<MedicineBathInteractedEvent>.Unsubscribe(ReceiveBathInteracted);
            EventBus<RealmBreakthroughEvent>.Unsubscribe(ReceiveRealmBreakthrough);
            EventBus<PanelStateChangedEvent>.Unsubscribe(ReceivePanelStateChanged);
            _hideSchedule?.Pause(); _finalizeSchedule?.Pause();
            _refreshSchedule?.Pause();
            GameStateMachine.Unregister(TryCancelOnEscape);
        }

        /// <summary>True only while the bath panel is actually on screen.</summary>
        private bool _confirmVisible;

        /// <summary>
        /// Claims Escape only while the bath panel is up. Visibility is tracked explicitly
        /// rather than read back from <c>style.display.value</c>: DisplayStyle.Flex is 0, so an
        /// element whose inline display was never set reports "Flex", and this consumer would
        /// swallow every Escape press in the game.
        /// </summary>
        private bool TryCancelOnEscape()
        {
            if (!_confirmVisible) return false;
            Hide();
            return true;
        }

        private void ReceiveBathInteracted(MedicineBathInteractedEvent value) => Show(value.Bath);

        public void Show(MedicineBath bath)
        {
            if (_overlay == null || bath == null) return;
            _bath = bath;
            _hideSchedule?.Pause(); _finalizeSchedule?.Pause();
            Services.Get<GameStateMachine>()?.OpenPanel(PanelId);
            _overlay.style.display = DisplayStyle.Flex;
            _panel.style.display = DisplayStyle.Flex;
            _confirmVisible = true;
            if (_resultLabel != null) _resultLabel.style.opacity = 0f;
            Describe();
        }

        private void Describe()
        {
            if (_descriptionLabel == null) return;
            var stats = PlayerPersistence.Current != null ? PlayerPersistence.Current.GetComponent<IPlayerVitals>() : null;
            var realm = stats != null ? stats.currentRealm : null;
            _descriptionLabel.style.whiteSpace = WhiteSpace.Normal;
            _list?.Clear();

            if (_bath == null || realm == null)
            {
                _descriptionLabel.text = "The bath is cold.";
                _confirm?.SetEnabled(false);
                _deposit?.SetEnabled(false);
                return;
            }
            var next = realm.LastStep.nextRealm;
            if (next == null)
            {
                if (_titleLabel != null) _titleLabel.text = "MEDICINE BATH";
                _descriptionLabel.text = "You stand at the summit. There is no realm beyond this one yet.";
                _confirm?.SetEnabled(false);
                _deposit?.SetEnabled(false);
                return;
            }

            if (_titleLabel != null) _titleLabel.text = $"MEDICINE BATH — {next.majorRealm.ToString().ToUpperInvariant()}";
            string qiLine = stats.AtRealmCeiling
                ? $"Max Qi {stats.MaxQi:N0} — at the ceiling."
                : $"Max Qi {stats.MaxQi:N0} / {stats.RealmCeiling:N0} — take cultivation pills to reach the ceiling.";
            _descriptionLabel.text = $"{realm.realmName} → {next.realmName}\n{qiLine}";

            var inventory = PlayerPersistence.Current.GetComponent<IInventoryQuery>();
            var carried = inventory?.GetItems();
            bool canDeposit = false;
            foreach (var entry in _bath.Requirements)
            {
                if (entry.item == null) continue;
                int held = Mathf.Min(_bath.Held(entry.item), entry.amount);
                var row = new VisualElement();
                row.AddToClassList("bath-row");
                row.EnableInClassList("bath-row--done", held >= entry.amount);
                var name = new Label(entry.item.DisplayName);
                name.AddToClassList("bath-row__name");
                var count = new Label($"{held:N0} / {entry.amount:N0}");
                count.AddToClassList("bath-row__count");
                row.Add(name);
                row.Add(count);
                _list?.Add(row);
                if (held < entry.amount && carried != null && carried.TryGetValue(entry.item, out int have) && have > 0)
                    canDeposit = true;
            }
            _deposit?.SetEnabled(canDeposit);
            _confirm?.SetEnabled(_bath.BlockedReason() == null);
        }

        private void OnDeposit(ClickEvent evt)
        {
            if (_bath == null || PlayerPersistence.Current == null) return;
            int moved = _bath.DepositFrom(PlayerPersistence.Current.GetComponent<IInventoryQuery>());
            if (moved > 0) NotificationEvent.Publish($"Added {moved:N0} items to the bath.");
            Describe();
        }

        private void OnConfirm(ClickEvent evt)
        {
            var bath = _bath;
            Hide();
            var system = Services.Get<BreakthroughSystem>();
            if (system != null) system.StepIntoBath(bath);
        }

        private void OnCancel(ClickEvent evt) => Hide();

        private void ReceiveRealmBreakthrough(RealmBreakthroughEvent value)
        {
            // Sub-stages are a notification; only a major realm earns the banner.
            if (value.Major) ShowResult(value.RealmName);
        }

        private void ShowResult(string realmName)
        {
            if (_resultLabel == null || _overlay == null) return;
            _hideSchedule?.Pause(); _finalizeSchedule?.Pause();
            Services.Get<GameStateMachine>()?.OpenPanel(PanelId);

            _overlay.style.display = DisplayStyle.Flex;
            _panel.style.display = DisplayStyle.None;
            _confirmVisible = false;

            _resultLabel.RemoveFromClassList("breakthrough-result--failure");
            _resultLabel.text = $"BREAKTHROUGH!\n{realmName}";
            _resultLabel.AddToClassList("breakthrough-result--success");
            _resultLabel.style.opacity = 1f;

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
