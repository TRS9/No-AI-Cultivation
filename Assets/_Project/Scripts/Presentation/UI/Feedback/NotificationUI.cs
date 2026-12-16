using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.UI;

namespace CultivationGame.Presentation.UI.Feedback
{
    /// <summary>
    /// Stacked toast messages (top centre) for anything the player needs to know
    /// right now: missing resources, placement rejections, objective completions,
    /// unlocked abilities. Duplicate messages refresh instead of stacking.
    /// </summary>
    public class NotificationUI : MonoBehaviour
    {
        [SerializeField] private float visibleSeconds = 3.2f;
        [SerializeField] private int maxVisible = 4;

        private VisualElement _container;
        private string _lastMessage;
        private float _lastMessageTime;

        public void InitializeUI(VisualElement root)
        {
            _container = root.Q<VisualElement>("NotificationContainer");
            if (_container == null)
            {
                _container = new VisualElement { name = "NotificationContainer" };
                _container.AddToClassList("notification-container");
                _container.pickingMode = PickingMode.Ignore;
                root.Add(_container);
            }
            EventBus<NotificationEvent>.Unsubscribe(ReceiveNotification);
            EventBus<NotificationEvent>.Subscribe(ReceiveNotification);
            EventBus<RealmChangedEvent>.Unsubscribe(ReceiveRealmChanged);
            EventBus<RealmChangedEvent>.Subscribe(ReceiveRealmChanged);
            EventBus<PillEffectsAppliedEvent>.Unsubscribe(ReceivePillEffectsApplied);
            EventBus<PillEffectsAppliedEvent>.Subscribe(ReceivePillEffectsApplied);
        }

        private void OnDisable()
        {
            EventBus<NotificationEvent>.Unsubscribe(ReceiveNotification);
            EventBus<RealmChangedEvent>.Unsubscribe(ReceiveRealmChanged);
            EventBus<PillEffectsAppliedEvent>.Unsubscribe(ReceivePillEffectsApplied);
            StopAllCoroutines();
            _container?.Clear();
        }

        private void ReceiveRealmChanged(RealmChangedEvent value) => HandleRealmChanged(value.RealmName, value.SubStage);

        private void HandleRealmChanged(string realm, string sub) { }

        private void ReceivePillEffectsApplied(PillEffectsAppliedEvent value) => Show(DescribePill(value),
            value.Effectiveness > 0.3f ? NotificationKind.Success : NotificationKind.Warning);

        /// <summary>One line on what a dose did: maximum gained, regen gained, Qi refilled, tolerance.</summary>
        public static string DescribePill(PillEffectsAppliedEvent value)
        {
            var pill = value.Pill;
            if (pill == null) return null;
            string name = pill.DisplayName;
            var parts = new System.Collections.Generic.List<string>();
            if (value.MaxQiGained > 0.5) parts.Add($"+{value.MaxQiGained:N0} max Qi");
            if (value.RegenGained > 0) parts.Add($"+{value.RegenGained * 60:0.#} Qi/min regen");
            if (value.Refilled > 0.5) parts.Add($"{value.Refilled:N0} Qi restored");
            if (pill.kind == PillKind.Cultivation && value.MaxQiGained <= 0.5) parts.Add("no further growth from this pill");
            if (pill.kind == PillKind.Meridian && value.RegenGained <= 0)
                parts.Add(pill.meridianTier != null && pill.MeridianReach < double.PositiveInfinity
                    ? $"meridians already open as far as this pill reaches ({pill.MeridianReach * 60:0.#} Qi/min)"
                    : "meridians are full for this realm");
            string text = parts.Count > 0 ? $"{name}: {string.Join(" · ", parts)}" : $"{name} consumed";
            if (value.Effectiveness < 0.99f) text += $" ({Mathf.RoundToInt(value.Effectiveness * 100)}% potency — tolerance)";
            return text;
        }

        private void ReceiveNotification(NotificationEvent value) => Show(value.Message, value.Kind);

        public void Show(string message, NotificationKind kind)
        {
            if (_container == null || string.IsNullOrEmpty(message)) return;
            // Collapse rapid duplicates (e.g. mashing place on an invalid spot).
            if (message == _lastMessage && Time.unscaledTime - _lastMessageTime < 1.5f) return;
            _lastMessage = message; _lastMessageTime = Time.unscaledTime;

            while (_container.childCount >= maxVisible)
                _container.RemoveAt(0);

            var label = new Label(message);
            label.AddToClassList("toast");
            label.AddToClassList(kind switch
            {
                NotificationKind.Warning => "toast--warning",
                NotificationKind.Success => "toast--success",
                _ => "toast--info"
            });
            label.pickingMode = PickingMode.Ignore;
            _container.Add(label);
            StartCoroutine(Lifetime(label));
        }

        private IEnumerator Lifetime(Label label)
        {
            yield return null;
            label.AddToClassList("toast--visible");
            yield return new WaitForSecondsRealtime(visibleSeconds);
            label.RemoveFromClassList("toast--visible");
            yield return new WaitForSecondsRealtime(0.35f);
            label.RemoveFromHierarchy();
        }
    }
}
