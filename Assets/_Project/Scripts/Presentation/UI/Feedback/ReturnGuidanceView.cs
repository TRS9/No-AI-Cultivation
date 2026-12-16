using CultivationGame.Gameplay;
using CultivationGame.Core;
using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using CultivationGame.Player;
using CultivationGame.Systems;
using CultivationGame.Gameplay.Interaction;
using CultivationGame.UI;

namespace CultivationGame.Presentation.UI.Feedback
{
    /// <summary>Camera-relative guidance to the actual exit, including generated realm exits.</summary>
    public sealed class ReturnGuidanceView : IDisposable
    {
        private readonly VisualElement _root, _card;
        private readonly Label _distance, _direction;
        private readonly IVisualElementScheduledItem _schedule;
        private Portal _exit;
        private Camera _camera;
        private float _nextSearch;

        public ReturnGuidanceView(VisualElement root)
        {
            _root = root;
            _card = root.Q<VisualElement>("ReturnGuidance");
            if (_card == null) return;
            _distance = _card.Q<Label>("ReturnDistance");
            _direction = _card.Q<Label>("ReturnDirection");
            _schedule = _card.schedule.Execute(Refresh).Every(200);
            SceneManager.sceneLoaded += SceneLoaded;
        }

        private void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (CultivationGame.Core.UniverseLayers.IsLayer(scene)) return;
            _exit = null; _camera = null; _nextSearch = 0;
            _card.style.display = DisplayStyle.None;
        }

        public void Dispose()
        {
            _schedule?.Pause();
            SceneManager.sceneLoaded -= SceneLoaded;
        }

        private void Refresh()
        {
            var player = PlayerPersistence.Current;
            var state = Services.Get<GameStateMachine>();
            var stats = player != null ? player.GetComponent<IPlayerVitals>() : null;
            var controls = _root.Q<VisualElement>("ControlsOverlay");
            bool hidden = player == null || state == null || state.IsPaused || state.AnyPanelOpen ||
                (stats != null && stats.isMeditating) ||
                (controls != null && controls.resolvedStyle.display != DisplayStyle.None);
            if (hidden) { _card.style.display = DisplayStyle.None; return; }
            if (_exit == null && Time.unscaledTime >= _nextSearch)
            {
                _nextSearch = Time.unscaledTime + 1;
                float nearest = float.PositiveInfinity;
                foreach (var portal in SceneRegistry<Portal>.All)
                {
                    if (!portal.IsExitPortal || portal.gameObject.scene != SceneManager.GetActiveScene()) continue;
                    float d = (portal.transform.position - player.transform.position).sqrMagnitude;
                    if (d < nearest) { nearest = d; _exit = portal; }
                }
            }
            if (_exit == null || !_exit.isActiveAndEnabled) { _card.style.display = DisplayStyle.None; return; }
            if (_camera == null) _camera = Camera.main;
            Vector3 offset = _exit.transform.position - player.transform.position;
            float distance = offset.magnitude;
            Vector3 forward = _camera != null ? _camera.transform.forward : player.transform.forward;
            forward.y = 0;
            if (forward.sqrMagnitude < .001f) forward = player.transform.forward;
            Vector3 horizontal = new Vector3(offset.x, 0, offset.z);
            float angle = Vector3.SignedAngle(forward, horizontal, Vector3.up);
            string bearing = Mathf.Abs(angle) < 20 ? "Ahead" : Mathf.Abs(angle) > 155 ? "Behind you"
                : angle > 0 ? (angle > 110 ? "Behind and right" : "To your right")
                : (angle < -110 ? "Behind and left" : "To your left");
            if (Mathf.Abs(offset.y) > 6) bearing += offset.y > 0 ? " · uphill" : " · downhill";
            _distance.text = $"RETURN PORTAL · {distance:0} m";
            _direction.text = distance <= 4 ? "Near the arch · face it and press E" : bearing + " · direction follows your camera";
            var hotbar = _root.Q<VisualElement>("HotbarPanel");
            _card.style.bottom = hotbar != null && hotbar.resolvedStyle.display != DisplayStyle.None ? 118 : 24;
            _card.style.display = DisplayStyle.Flex;
        }
    }
}
