using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using CultivationGame.Core;
using CultivationGame.UI;

namespace CultivationGame.Presentation.UI.Feedback
{
    /// <summary>
    /// Onboarding card shown on a fresh start: controls and the first objective.
    /// Fades out once the player has moved for a few seconds; F1 toggles it back.
    /// </summary>
    public class ControlsOverlayUI : MonoBehaviour
    {
        private void OnEnable() => Services.Register(this);

        [SerializeField] private InputActionReference toggleAction;
        [SerializeField] [Tooltip("Seconds of movement input after which the card hides itself.")] private float autoHideAfterMovement = 5f;

        private VisualElement _panel;
        private Label _hintLabel;
        private bool _visible;
        private bool _autoHidden;
        private float _movementSeconds;
        private bool _openedFromMenu;

        private static readonly (string key, string what)[] Bindings =
        {
            ("W A S D", "Move"), ("Shift", "Sprint"), ("Space", "Jump (again in mid-air: Qi Leap, once unlocked)"),
            ("Water", "Wade in the shallows; swim with W A S D; hold Space to rise"),
            ("Mouse", "Look"), ("E", "Interact / mine / take"), ("G", "Meditate (gain Qi, powers machines, Spirit Sense view)"),
            ("M", "Valley map and Five Seals journal"), ("I", "Inventory and player stats"), ("J",
                "Recipe book: every recipe, where ingredients come from, what you can make now"),
            ("B", "Build mode"), ("Q", "Machine catalogue (in build mode)"),
            ("V (build)", "Show / hide the world placement grid"),
            ("F3", "Switch first-person / third-person view"),
            ("Shift + LMB", "Place a machine and keep the same preview ready to place another"),
            ("1-0", "Hotbar (drag machines from the catalogue)"), ("R / X", "Rotate preview / dismantle"),
            ("LMB", "Tap: attack · hold and release: heavy strike · place while building"), ("Spirit Pipe",
                "Select it, click the source machine, then the destination"),
            ("Qi Sense", "Meditate (G) for a free cursor: point and click to build, MMB orbits, scroll zooms"),
            ("C", "Dodge through a hit, then strike within 1.5 s for +50% damage"), ("Esc", "Cancel placement · close panel · pause"),
                ("F1", "Show / hide this card")
        };

        public void InitializeUI(VisualElement root)
        {
            _panel = root.Q<VisualElement>("ControlsOverlay");
            if (_panel == null)
            {
                _panel = new VisualElement { name = "ControlsOverlay" };
                _panel.AddToClassList("controls-overlay");
                _panel.pickingMode = PickingMode.Ignore;
                root.Add(_panel);
            }
            _panel.Clear();
            var card = new VisualElement(); card.AddToClassList("controls-card"); card.pickingMode = PickingMode.Position;
            var title = new Label("PRISON REALM — CONTROLS"); title.AddToClassList("controls-card__title"); card.Add(title);
            var intro = new Label("You are a chemist reborn into a cultivator's prison. " +
                "Mine, build, refine a pill, and break through to open the Spirit Gate.");
            intro.AddToClassList("controls-card__intro"); card.Add(intro);
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "ControlsScroll" };
            scroll.AddToClassList("controls-scroll");
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            card.Add(scroll);
            foreach (var (key, what) in Bindings)
            {
                var row = new VisualElement(); row.AddToClassList("controls-row");
                var k = new Label(key); k.AddToClassList("controls-row__key");
                var w = new Label(what); w.AddToClassList("controls-row__what");
                row.Add(k); row.Add(w); scroll.Add(row);
            }
            _hintLabel = new Label("Start moving to dismiss · F1 brings this back"); _hintLabel.AddToClassList("controls-card__footer");
            card.Add(_hintLabel);
            var close = new Button(CloseFromMenu) { text = "BACK" };
            close.AddToClassList("controls-card__close");
            card.Add(close);
            _panel.Add(card);

            if (toggleAction != null)
            {
                toggleAction.action.performed -= OnToggle;
                toggleAction.action.performed += OnToggle;
                toggleAction.action.Enable();
            }
            SetVisible(GameSettings.ControlsOnStartup);
            EventBus<PanelStateChangedEvent>.Subscribe(ReceivePanelStateChanged);
            EventBus<PauseStateChangedEvent>.Subscribe(ReceivePauseStateChanged);
            EventBus<BuildModeToggledEvent>.Subscribe(ReceiveBuildModeToggled);
        }

        private void OnDisable()
        {
            Services.Unregister(this);
            EventBus<PanelStateChangedEvent>.Unsubscribe(ReceivePanelStateChanged);
            EventBus<PauseStateChangedEvent>.Unsubscribe(ReceivePauseStateChanged);
            EventBus<BuildModeToggledEvent>.Unsubscribe(ReceiveBuildModeToggled);
            if (toggleAction != null) toggleAction.action.performed -= OnToggle;
        }

        private void Update()
        {
            // The menu entry is a deliberate reference screen. Keep it open until
            // BACK instead of applying the onboarding card's movement timeout.
            if (!_visible || _autoHidden || _openedFromMenu) return;
            bool moving = SessionInput.Axis("Player/Move").sqrMagnitude > .01f;
            if (!moving) return;
            _movementSeconds += Time.unscaledDeltaTime;
            if (_movementSeconds >= autoHideAfterMovement)
            {
                _autoHidden = true;
                SetVisible(false);
                NotificationEvent.Publish("F1 shows the controls again", NotificationKind.Info);
            }
        }

        private void OnToggle(InputAction.CallbackContext ctx)
        {
            _autoHidden = true;
            SetVisible(!_visible);
        }

        public void OpenFromMenu()
        {
            _openedFromMenu = true;
            _autoHidden = false;
            SetVisible(true);
        }

        private void CloseFromMenu()
        {
            SetVisible(false);
            if (_openedFromMenu)
            {
                _openedFromMenu = false;
                Services.Get<GameStateMachine>()?.Resume();
            }
        }

        public void SetVisible(bool visible)
        {
            _visible = visible;
            if (_panel != null) _panel.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void ReceivePanelStateChanged(PanelStateChangedEvent value) => OnPanelStateChanged(value.PanelId, value.IsOpen);

        private void OnPanelStateChanged(string panel, bool open) { if (open) SetVisible(false); }
        private void ReceivePauseStateChanged(PauseStateChangedEvent value) => OnPauseChanged(value.IsPaused);

        private void OnPauseChanged(bool paused) { if (paused) SetVisible(false); }
        private void ReceiveBuildModeToggled(BuildModeToggledEvent value) => OnBuildModeChanged(value.IsBuildMode);

        private void OnBuildModeChanged(bool building) { if (building) SetVisible(false); }
    }
}
