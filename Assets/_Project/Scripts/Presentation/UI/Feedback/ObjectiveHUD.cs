using UnityEngine;
using UnityEngine.UIElements;
using CultivationGame.Core;
using CultivationGame.UI;

namespace CultivationGame.Presentation.UI.Feedback
{
    /// <summary>Top-right objective card: current step, hint and progress counter.</summary>
    public class ObjectiveHUD : MonoBehaviour
    {
        private VisualElement _panel;
        private Label _counter;
        private VisualElement _progress;
        private float _refresh;
        private int _stepIndex, _stepTotal;

        private void Update()
        {
            if (_progress == null || _showingWorkshop || _stepTotal < 1 || Time.unscaledTime < _refresh) return;
            _refresh = Time.unscaledTime + .25f;
            var system = Services.Get<CultivationGame.Gameplay.Progression.ObjectiveSystem>();
            if (!system || system.CurrentStep == null || system.CurrentIndex != _stepIndex) return;
            int need = Mathf.Max(1, system.CurrentStep.amount);
            int have = Mathf.Clamp(system.CurrentProgress, 0, need);
            _counter.text = $"OBJECTIVE  {_stepIndex + 1} / {_stepTotal}" + (need > 1 ? $"      {have} / {need}" : "");
            _progress.style.width = Length.Percent(100 * (_stepIndex + (float)have / need) / _stepTotal);
        }
        private Label _title;
        private Label _hint;
        private IVisualElementScheduledItem _flash;
        private IVisualElementScheduledItem _completionHide;
        private bool _completionShown;
        private bool _showingWorkshop;

        public void InitializeUI(VisualElement root)
        {
            _panel = root.Q<VisualElement>("ObjectivePanel");
            if (_panel == null)
            {
                _panel = new VisualElement { name = "ObjectivePanel" };
                _panel.AddToClassList("objective-panel");
                _panel.pickingMode = PickingMode.Ignore;
                _counter = new Label { name = "ObjectiveCounter" }; _counter.AddToClassList("objective-panel__counter");
                _title = new Label { name = "ObjectiveTitle" }; _title.AddToClassList("objective-panel__title");
                _hint = new Label { name = "ObjectiveHint" }; _hint.AddToClassList("objective-panel__hint");
                _panel.Add(_counter); _panel.Add(_title); _panel.Add(_hint);
                root.Add(_panel);
            }
            else
            {
                _counter = _panel.Q<Label>("ObjectiveCounter");
                _title = _panel.Q<Label>("ObjectiveTitle");
                _hint = _panel.Q<Label>("ObjectiveHint");
            }
            _progress = _panel.Q("StepProgress");
            if (_progress == null)
            {
                var track = new VisualElement();
                track.AddToClassList("step-track");
                _progress = new VisualElement { name = "StepProgress" };
                track.Add(_progress);
                _panel.Add(track);
            }
            _panel.style.display = DisplayStyle.None;
            EventBus<ObjectiveChangedEvent>.Unsubscribe(ReceiveObjectiveChanged);
            EventBus<ObjectiveChangedEvent>.Subscribe(ReceiveObjectiveChanged);
            EventBus<WorkshopObjectiveChangedEvent>.Unsubscribe(ReceiveWorkshopObjectiveChanged);
            EventBus<WorkshopObjectiveChangedEvent>.Subscribe(ReceiveWorkshopObjectiveChanged);
            EventBus<ObjectiveCompletedEvent>.Unsubscribe(ReceiveObjectiveCompleted);
            _completionHide?.Pause();
            EventBus<ObjectiveCompletedEvent>.Subscribe(ReceiveObjectiveCompleted);
        }

        private void OnDisable()
        {
            _completionHide?.Pause();
            _flash?.Pause();
            EventBus<ObjectiveChangedEvent>.Unsubscribe(ReceiveObjectiveChanged);
            EventBus<WorkshopObjectiveChangedEvent>.Unsubscribe(ReceiveWorkshopObjectiveChanged);
            EventBus<ObjectiveCompletedEvent>.Unsubscribe(ReceiveObjectiveCompleted);
        }

        private void ReceiveObjectiveChanged(ObjectiveChangedEvent value) =>
            HandleChanged(value.Title, value.Hint, value.Index, value.Total);

        private void HandleChanged(string title, string hint, int index, int total)
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Grotto") return;
            DisplayObjective(title, hint, index, total, false);
        }

        private void ReceiveWorkshopObjectiveChanged(WorkshopObjectiveChangedEvent value) =>
            HandleWorkshop(value.Title, value.Hint, value.Index, value.Total);

        private void HandleWorkshop(string title, string hint, int index, int total)
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Grotto") return;
            DisplayObjective(title, hint, index, total, true);
        }

        private void DisplayObjective(string title, string hint, int index, int total, bool workshop)
        {
            if (_panel == null) return;
            if (_showingWorkshop != workshop) _completionShown = false;
            _showingWorkshop = workshop;
            _stepIndex = index;
            _stepTotal = total;
            _progress.style.width = Length.Percent(100f * index / Mathf.Max(1,total));
            bool done = index >= total;
            if (done && _completionShown) return;
            _completionHide?.Pause();
            _completionShown = done;
            _panel.style.display = DisplayStyle.Flex;
            if (_counter != null) _counter.text = done ? (workshop ? "WORKSHOP COMPLETE" : "OBJECTIVES COMPLETE")
                : $"{(workshop ? "WORKSHOP" : "OBJECTIVE")} {index + 1} / {total}";
            if (_title != null) _title.text = title;
            if (_hint != null)
            {
                _hint.text = hint;
                _hint.style.display = string.IsNullOrEmpty(hint) ? DisplayStyle.None : DisplayStyle.Flex;
            }
            if (done) _completionHide = _panel.schedule.Execute(() => _panel.style.display = DisplayStyle.None).StartingIn(5000);
        }

        private void ReceiveObjectiveCompleted(ObjectiveCompletedEvent value) => HandleCompleted(value.Title, value.Index);

        private void HandleCompleted(string title, int index)
        {
            if (_panel == null) return;
            _panel.AddToClassList("objective-panel--flash");
            _flash?.Pause();
            _flash = _panel.schedule.Execute(() => _panel.RemoveFromClassList("objective-panel--flash"));
            _flash.ExecuteLater(900);
        }
    }
}
