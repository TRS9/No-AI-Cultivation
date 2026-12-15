using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using CultivationGame.Core;

namespace CultivationGame.UI
{
    /// <summary>
    /// Owns pause and the set of open UI panels. One Escape press does exactly one
    /// thing, in this order: a registered <see cref="EscapeRouter"/> consumer (placement
    /// tool) → close the open panels → pause. E also closes an open panel (it is the key
    /// that opened it), never on the frame the panel opened. While a panel is open the
    /// Player action map is disabled and the cursor is free; closing restores whatever
    /// the state was before (so Spirit Sense keeps its free cursor and disabled map).
    /// </summary>
    public class GameStateManager : MonoBehaviour
    {
        private static GameStateManager _instance;

        /// <summary>Live instance, or null once destroyed. A plain auto-property here is unsafe:
        /// callers use Instance?.Foo(), and ?. is reference equality, so a torn-down object
        /// from the previous scene would still be called. See CraftingSystem.</summary>
        public static GameStateManager Instance => _instance != null ? _instance : null;

        [SerializeField] [Tooltip("Input action that toggles the pause menu (Escape).")] private InputActionReference pauseAction;
        [SerializeField] [Tooltip("Input action that opens or closes the inventory panel.")] private InputActionReference toggleInventoryAction;
        [SerializeField] [Tooltip("Name of the Player input action map, used to disable player controls when panels are open.")] private string playerMapName = "Player";

        public bool IsPaused { get; private set; }
        public bool AnyPanelOpen => _openPanels.Count > 0;

        private readonly HashSet<string> _openPanels = new();
        private int _openedFrame = -10;

        // The Player map may already be disabled by other systems (Spirit Sense).
        // Capture its state before blocking input and restore THAT state afterwards
        // instead of force-enabling, so we never re-enable movement mid-meditation.
        private bool _playerMapWasEnabled = true;
        private bool _inputStateCaptured;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(this);
                return;
            }
            _instance = this;
            DontDestroyOnLoad(gameObject);
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
            // A fresh scene starts in third person: Spirit Sense's free cursor must not
            // leak across New Game / scene loads.
            CursorState.SetFreeCursorMode(false);
        }

        private void OnDestroy()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            if (_instance == this) _instance = null;
        }

        private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            if (_instance != this) return;
            Resume();
            // These actions must remain available even while the Player map is blocked.
            pauseAction?.action.Enable();
            toggleInventoryAction?.action.Enable();
        }

        private void OnEnable()
        {
            if (pauseAction != null)
                pauseAction.action.performed += OnPauseInput;
            if (toggleInventoryAction != null)
                toggleInventoryAction.action.performed += OnInventoryInput;
        }

        private void OnDisable()
        {
            if (pauseAction != null)
                pauseAction.action.performed -= OnPauseInput;
            if (toggleInventoryAction != null)
                toggleInventoryAction.action.performed -= OnInventoryInput;
        }

        private void Update()
        {
            if (IsPaused || _openPanels.Count == 0) return;
            // E closes the panel it opened — but never on the frame that opened it.
            var kb = Keyboard.current;
            if (kb != null && Time.frameCount > _openedFrame + 1 && kb.eKey.wasPressedThisFrame && !IsTextInputFocused())
                CloseAllPanels();
        }

        /// <summary>
        /// True while a text field has keyboard focus. Letter hotkeys (E, I, J) must not fire
        /// while the player is typing a search — "iron" would otherwise close the panel.
        /// </summary>
        public static bool IsTextInputFocused()
        {
            var root = UIManager.Instance != null ? UIManager.Instance.Root : null;
            var focused = root?.panel?.focusController?.focusedElement as VisualElement;
            return focused != null && (focused is TextField || focused.GetFirstAncestorOfType<TextField>() != null);
        }

        private void OnPauseInput(InputAction.CallbackContext ctx)
        {
            if (IsPaused) { Resume(); return; }
            if (EscapeRouter.TryConsume()) return;          // e.g. cancel a placement
            if (_openPanels.Count > 0) { CloseAllPanels(); return; }
            Pause();
        }

        private void OnInventoryInput(InputAction.CallbackContext ctx)
        {
            if (IsPaused || IsTextInputFocused()) return;

            if (IsPanelOpen("Inventory"))
                ClosePanel("Inventory");
            else
                OpenPanel("Inventory");
        }

        public void Pause()
        {
            IsPaused = true;
            // timeScale 0 already halts FixedUpdate, so physics stops with it.
            Time.timeScale = 0f;
            // Ambience and combat loops kept playing straight through the pause menu,
            // which is most of why it never felt like the game had stopped.
            AudioListener.pause = true;
            CapturePlayerInputState();
            SetPlayerInputEnabled(false);
            CursorState.Free();
            GameEvents.RaisePauseStateChanged(true);
        }

        public void Resume()
        {
            IsPaused = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            CloseAllPanels();
            RestorePlayerInputState();
            CursorState.ApplyDefault();
            GameEvents.RaisePauseStateChanged(false);
        }

        public void OpenPanel(string panelId)
        {
            // Close other exclusive panels
            var toClose = new List<string>(_openPanels);
            foreach (var id in toClose)
                ClosePanel(id);

            _openPanels.Add(panelId);
            _openedFrame = Time.frameCount;
            CursorState.Free();
            CapturePlayerInputState();
            SetPlayerInputEnabled(false);
            GameEvents.RaisePanelStateChanged(panelId, true);
        }

        public void ClosePanel(string panelId)
        {
            if (!_openPanels.Remove(panelId)) return;
            GameEvents.RaisePanelStateChanged(panelId, false);

            if (_openPanels.Count == 0 && !IsPaused)
            {
                CursorState.ApplyDefault();
                RestorePlayerInputState();
            }
        }

        private void CapturePlayerInputState()
        {
            if (_inputStateCaptured) return;
            var map = ResolvePlayerMap();
            _playerMapWasEnabled = map == null || map.enabled;
            _inputStateCaptured = true;
        }

        private void RestorePlayerInputState()
        {
            if (!_inputStateCaptured) return;
            _inputStateCaptured = false;
            if (_playerMapWasEnabled)
                SetPlayerInputEnabled(true);
        }

        public bool IsPanelOpen(string panelId) => _openPanels.Contains(panelId);

        public void CloseAllPanels()
        {
            var toClose = new List<string>(_openPanels);
            foreach (var id in toClose)
                ClosePanel(id);
        }

        private InputActionMap ResolvePlayerMap()
        {
            if (pauseAction == null) return null;
            return pauseAction.action.actionMap?.asset?.FindActionMap(playerMapName);
        }

        private void SetPlayerInputEnabled(bool enabled)
        {
            var actionMap = ResolvePlayerMap();
            if (actionMap == null) return;
            if (enabled) actionMap.Enable();
            else actionMap.Disable();
        }
    }
}
