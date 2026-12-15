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

        private void ReceivePillEffectsApplied(PillEffectsAppliedEvent value) => HandlePill(value.Pill, value.Effectiveness);

        private void HandlePill(PillData pill, float effectiveness)
        {
            if (pill == null) return;
            string text = effectiveness >= 0.99f ? $"{pill.pillName} consumed"
                : $"{pill.pillName} consumed ({Mathf.RoundToInt(effectiveness * 100)}% potency — tolerance)";
            if (pill.cultivationBoost > 0) text = $"{pill.pillName}: +{pill.cultivationBoost:N0} cultivation" +
                (effectiveness < .99f ? " (temporary buffs reduced by tolerance)" : "");
            Show(text, effectiveness > 0.3f ? NotificationKind.Success : NotificationKind.Warning);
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
