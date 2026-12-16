using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using CultivationGame.Core;

namespace CultivationGame.Core
{
    public enum GamePhase { Boot, Title, Playing, Building, SpiritSense, InMenu, Dialogue, Paused, Loading, Dead }

    public sealed class GameStateMachine : MonoBehaviour
    {
        [SerializeField] private InputActionReference pauseAction;
        [SerializeField] private InputActionReference toggleInventoryAction;
        [SerializeField] private string playerMapName = "Player";

        public static GamePhase Phase { get; private set; }
        public static bool FreeCursorMode { get; private set; }
        public bool IsPaused { get; private set; }
        public bool AnyPanelOpen => _panel != null;
        private string _panel;
        private int _openedFrame;
        private bool _building, _dead;
        private static readonly List<Func<bool>> BackHandlers = new();
        private InputActionMap _player, _build, _spirit;
        private InputAction _toggle, _meditate;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            Phase = GamePhase.Boot;
            BackHandlers.Clear();
            FreeCursorMode = false;
        }

        public static void Register(Func<bool> callback)
        {
            if (callback != null && !BackHandlers.Contains(callback)) BackHandlers.Add(callback);
        }

        public static void Unregister(Func<bool> callback) => BackHandlers.Remove(callback);

        private void Awake()
        {
            if (Services.Get<GameStateMachine>() != null && Services.Get<GameStateMachine>() != this) { Destroy(this); return; }
            Services.Register(this);
            SceneLoader.Keep(gameObject);
            var asset = pauseAction != null ? pauseAction.action.actionMap.asset : InputSystem.actions;
            if (asset != null)
            {
                _player = asset.FindActionMap(playerMapName);
                _build = asset.FindActionMap("Build");
                _spirit = asset.FindActionMap("SpiritSense");
                _toggle = _player?.FindAction("BuildToggle");
                _meditate = _player?.FindAction("Meditate");
                asset.FindActionMap("UI")?.Enable();
            }
            FreeCursorMode = false;
            ApplyContext();
        }

        private void OnEnable()
        {
            if (Services.Get<GameStateMachine>() != this) return;
            SceneManager.sceneLoaded += OnSceneLoaded;
            if (pauseAction != null) pauseAction.action.performed += OnPauseInput;
            if (toggleInventoryAction != null) toggleInventoryAction.action.performed += OnInventoryInput;
            EventBus<BuildModeToggledEvent>.Subscribe(BuildChanged);
            EventBus<PlayerDiedEvent>.Subscribe(Died);
            EventBus<PlayerRespawnedEvent>.Subscribe(Respawned);
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (pauseAction != null) pauseAction.action.performed -= OnPauseInput;
            if (toggleInventoryAction != null) toggleInventoryAction.action.performed -= OnInventoryInput;
            EventBus<BuildModeToggledEvent>.Unsubscribe(BuildChanged);
            EventBus<PlayerDiedEvent>.Unsubscribe(Died);
            EventBus<PlayerRespawnedEvent>.Unsubscribe(Respawned);
        }

        private void OnDestroy() => Services.Unregister(this);

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Additive && scene != SceneManager.GetActiveScene()) return;
            _building = _dead = FreeCursorMode = false;
            Resume();
        }

        private void BuildChanged(BuildModeToggledEvent value) { _building = value.IsBuildMode; ApplyContext(); }
        private void Died(PlayerDiedEvent _) { _dead = true; ApplyContext(); }
        private void Respawned(PlayerRespawnedEvent _) { _dead = false; ApplyContext(); }

        public static void SetFreeCursorMode(bool enabled)
        {
            FreeCursorMode = enabled;
            if (Services.Get<GameStateMachine>() != null) Services.Get<GameStateMachine>().ApplyContext();
            else ApplyDefault();
        }

        public static void EnterTitle()
        {
            Phase = GamePhase.Title;
            FreeCursorMode = false;
            SessionInput.EnterTitle();
            Free();
        }

        public static void BeginLoading()
        {
            Phase = GamePhase.Loading;
            if (Services.Get<GameStateMachine>() != null) Services.Get<GameStateMachine>().SetMaps(false, false, false);
            Free();
        }

        private void ApplyContext()
        {
            Phase = IsPaused ? GamePhase.Paused : _dead ? GamePhase.Dead :
                _panel == "Dialogue" ? GamePhase.Dialogue : AnyPanelOpen ? GamePhase.InMenu :
                _building ? GamePhase.Building : FreeCursorMode ? GamePhase.SpiritSense : GamePhase.Playing;
            bool active = !IsPaused && !_dead && !AnyPanelOpen;
            // Construction overlays third-person movement or Spirit Sense, depending on perspective.
            SetMaps(active && !FreeCursorMode, active && _building, active && FreeCursorMode);
            ApplyDefault();
        }

        private void SetMaps(bool player, bool build, bool sense)
        {
            if (player) _player?.Enable();
            else
            {
                _player?.Disable();
                if (sense) { _meditate?.Enable(); _toggle?.Enable(); }
            }
            if (build) _build?.Enable(); else _build?.Disable();
            if (sense) _spirit?.Enable(); else _spirit?.Disable();
        }

        public static void Free()
        {
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
        }

        public static void ApplyDefault()
        {
            if (FreeCursorMode || Phase is GamePhase.Title or GamePhase.Loading or GamePhase.Dead or
                GamePhase.InMenu or GamePhase.Dialogue or GamePhase.Paused) { Free(); return; }
            UnityEngine.Cursor.visible = false;
            UnityEngine.Cursor.lockState = CursorLockMode.Locked;
        }

        private void Update()
        {
            if (!IsPaused && AnyPanelOpen && Phase != GamePhase.Dialogue && Time.frameCount > _openedFrame + 1 &&
                SessionInput.Pressed("UI/CloseInteraction") && !IsTextInputFocused()) CloseAllPanels();
        }

        public static bool IsTextInputFocused()
        {
            var root = Services.Get<VisualElement>();
            var focused = root?.panel?.focusController?.focusedElement as VisualElement;
            return focused != null && (focused is TextField || focused.GetFirstAncestorOfType<TextField>() != null);
        }

        private void OnPauseInput(InputAction.CallbackContext ctx) => Back();

        public void Back()
        {
            if (IsPaused) { Resume(); return; }
            for (int i = BackHandlers.Count - 1; i >= 0; --i)
                if (i < BackHandlers.Count && BackHandlers[i]()) return;
            if (AnyPanelOpen) { CloseAllPanels(); return; }
            Pause();
        }

        private void OnInventoryInput(InputAction.CallbackContext ctx)
        {
            if (IsPaused || _dead || IsTextInputFocused()) return;
            if (IsPanelOpen("Inventory")) ClosePanel("Inventory");
            else OpenPanel("Inventory");
        }

        public void Pause()
        {
            IsPaused = true;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            ApplyContext();
            PauseStateChangedEvent.Publish(true);
        }

        public void Resume()
        {
            IsPaused = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            CloseAllPanels();
            ApplyContext();
            PauseStateChangedEvent.Publish(false);
        }

        public void OpenPanel(string panelId)
        {
            if (string.IsNullOrEmpty(panelId) || _panel == panelId) return;
            CloseAllPanels();
            _panel = panelId;
            _openedFrame = Time.frameCount;
            ApplyContext();
            PanelStateChangedEvent.Publish(panelId, true);
        }

        public void ClosePanel(string panelId)
        {
            if (_panel == null || _panel != panelId) return;
            _panel = null;
            PanelStateChangedEvent.Publish(panelId, false);
            ApplyContext();
        }

        public bool IsPanelOpen(string panelId) => _panel != null && _panel == panelId;
        public void CloseAllPanels() => ClosePanel(_panel);
    }
}
