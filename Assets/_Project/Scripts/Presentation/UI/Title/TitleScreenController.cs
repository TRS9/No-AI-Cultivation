using CultivationGame.Gameplay;
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Systems;

namespace CultivationGame.UI
{
    /// <summary>
    /// The first screen of the game: continue the latest save, start a new game in a slot,
    /// load any slot, change options, or quit. It owns no world — the choice is handed to
    /// the world scene's ISaveCommands through <see cref="GameLaunch"/>.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class TitleScreenController : MonoBehaviour
    {
        [SerializeField] private string worldScene = "Universe";
        [SerializeField] private Texture2D backdrop;
        [SerializeField] private AudioClip titleTheme;
        [SerializeField] private SoundClip clickSound;
        [Tooltip("Realm names for saves written before the save file carried one.")]
        [SerializeField] private RealmDefinition[] realms;

        private VisualElement _root, _backdrop, _slotsPanel, _optionsPanel, _confirm, _fade, _slotList;
        private Label _slotsTitle, _slotsHint, _confirmTitle, _confirmText, _fadeText;
        private Button _continue, _confirmOk;
        private Action _onConfirm;
        private bool _pickingNewGame, _leaving, _subPanelOpen;
        private float _time;

        private void OnEnable()
        {
            _root = GetComponent<UIDocument>().rootVisualElement;
            Time.timeScale = 1f;
            GameStateMachine.EnterTitle();

            _backdrop = _root.Q("Backdrop");
            if (backdrop != null) _backdrop.style.backgroundImage = backdrop;
            var titleRoot = _root.Q("TitleRoot");
            // Left-to-right ink, so the menu sits on dark and the painting stays visible.
            titleRoot.Insert(1, new GradientScrim(new Color(.02f, .06f, .03f, .93f), new Color(.02f, .06f, .03f, .15f),
                                                  new Color(.02f, .05f, .03f, .97f), new Color(.02f, .05f, .03f, .45f)) { name = "Scrim" });
            titleRoot.Insert(2, new QiMotes { name = "Motes" });

            _root.Q<Label>("GameTitle").text = Application.productName.ToUpperInvariant();
            _root.Q<Label>("VersionLabel").text = "v" + Application.version;

            _slotsPanel = _root.Q("SlotsPanel");
            _optionsPanel = _root.Q("OptionsPanel");
            _confirm = _root.Q("ConfirmScrim");
            _slotList = _root.Q("SlotList");
            _slotsTitle = _root.Q<Label>("SlotsTitle");
            _slotsHint = _root.Q<Label>("SlotsHint");
            _confirmTitle = _root.Q<Label>("ConfirmTitle");
            _confirmText = _root.Q<Label>("ConfirmText");
            _confirmOk = _root.Q<Button>("ConfirmOkBtn");
            _fade = _root.Q("Fade");
            _fadeText = _root.Q<Label>("FadeText");

            _continue = _root.Q<Button>("ContinueBtn");
            Bind(_continue, Continue);
            Bind(_root.Q<Button>("NewGameBtn"), () => OpenSlots(newGame: true));
            Bind(_root.Q<Button>("LoadBtn"), () => OpenSlots(newGame: false));
            Bind(_root.Q<Button>("OptionsBtn"), OpenOptions);
            Bind(_root.Q<Button>("QuitBtn"), Quit);
            Bind(_root.Q<Button>("SlotsBackBtn"), CloseSubPanels);
            Bind(_root.Q<Button>("OptionsBackBtn"), CloseSubPanels);
            Bind(_root.Q<Button>("ConfirmCancelBtn"), CloseConfirm);
            Bind(_confirmOk, () => { var act = _onConfirm; CloseConfirm(); act?.Invoke(); });

            BindOptions();
            RefreshContinue();

            // Lift the fade on the first frame, so the screen eases in rather than popping.
            _root.schedule.Execute(() => _fade.AddToClassList("title-fade--clear")).ExecuteLater(50);
            _root.schedule.Execute(() => (_continue.enabledSelf ? _continue : _root.Q<Button>("NewGameBtn")).Focus()).ExecuteLater(120);
        }

        private void Start()
        {
            if (titleTheme != null && Services.Get<AudioService>() != null) Services.Get<AudioService>().FadeMusicTo(titleTheme, 2f);
        }

        private void Update()
        {
            // A slow drift over the painting: enough to feel alive, too slow to notice as motion.
            _time += Time.unscaledDeltaTime;
            // The menu always wants the pointer. Returning from the world, teardown of the
            // gameplay objects can re-lock it after this screen woke up, hiding the mouse.
            if (UnityEngine.Cursor.lockState != CursorLockMode.None || !UnityEngine.Cursor.visible) GameStateMachine.Free();
            if (_backdrop != null)
            {
                float s = 1.04f + .03f * Mathf.Sin(_time * .05f);
                _backdrop.style.scale = new Scale(new Vector3(s, s, 1f));
                _backdrop.style.translate = new Translate(14f * Mathf.Sin(_time * .037f), 8f * Mathf.Sin(_time * .029f));
            }

            if (SessionInput.Pressed("UI/Back")) Back();
        }

        private void Back()
        {
            if (_leaving) return;
            if (_onConfirm != null) { CloseConfirm(); return; }
            CloseSubPanels();
        }

        private void Bind(Button button, Action action)
        {
            if (button == null) return;
            button.clicked += () =>
            {
                if (_leaving) return;
                if (clickSound != null && Services.Get<AudioService>() != null) Services.Get<AudioService>().PlaySFX(clickSound, ui: true);
                action();
            };
        }

        // ------------------------------------------------------------------ //
        //  Main actions
        // ------------------------------------------------------------------ //

        private void RefreshContinue()
        {
            int slot = SaveSystem.MostRecentSlot();
            _continue.SetEnabled(slot >= 0);
            _root.Q<Label>("ContinueDetail").text = slot >= 0 ? Describe(SaveSystem.ReadSlot(slot), withSlot: true) : "No saved journey yet";
        }

        private void Continue()
        {
            int slot = SaveSystem.MostRecentSlot();
            if (slot >= 0) Launch(GameLaunch.Mode.Continue, slot, "Returning to the path");
        }

        private void Launch(GameLaunch.Mode mode, int slot, string caption)
        {
            if (_leaving) return;
            _leaving = true;
            GameLaunch.Request(mode, slot);
            StartCoroutine(LaunchRoutine(caption));
        }

        private IEnumerator LaunchRoutine(string caption)
        {
            _fadeText.text = caption.ToUpperInvariant();
            _fade.pickingMode = PickingMode.Position;   // swallow clicks during the fade
            _fade.RemoveFromClassList("title-fade--clear");
            if (Services.Get<AudioService>() != null) Services.Get<AudioService>().FadeMusicTo(null, 1.1f);
            yield return new WaitForSecondsRealtime(1.15f);
            GameStateMachine.BeginLoading();
            SceneLoader.Load(worldScene);
        }

        private void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ------------------------------------------------------------------ //
        //  Slots
        // ------------------------------------------------------------------ //

        private void OpenSlots(bool newGame)
        {
            _pickingNewGame = newGame;
            _subPanelOpen = true;
            _optionsPanel.style.display = DisplayStyle.None;
            _slotsPanel.style.display = DisplayStyle.Flex;
            _slotsTitle.text = newGame ? "NEW GAME" : "LOAD GAME";
            _slotsHint.text = newGame
                ? "Choose where this journey is kept. An occupied slot is overwritten only after you confirm."
                : "Choose a journey to resume.";
            BuildSlots();
        }

        private void BuildSlots()
        {
            _slotList.Clear();
            for (int slot = 0; slot < SaveSystem.SlotCount; slot++)
                _slotList.Add(SlotCard(SaveSystem.ReadSlot(slot)));
            _slotList.Q(className: "slot-card")?.Focus();
        }

        private VisualElement SlotCard(SaveSlotInfo info)
        {
            // A focusable element rather than a Button: a Button inside a Button (Delete)
            // lets one click activate both, which here would load the save being deleted.
            var card = new VisualElement { focusable = true, tabIndex = 0 };
            card.AddToClassList("slot-card");
            Action activate = null;
            card.RegisterCallback<ClickEvent>(e => activate?.Invoke());
            card.RegisterCallback<NavigationSubmitEvent>(e => activate?.Invoke());
            card.Add(new Label((info.Slot + 1).ToString()) { pickingMode = PickingMode.Ignore }.WithClass("slot-card__number"));
            var body = new VisualElement { pickingMode = PickingMode.Ignore }.WithClass("slot-card__body");
            card.Add(body);

            bool usable = info.Exists && !info.Corrupt;
            if (!info.Exists)
            {
                body.Add(new Label(_pickingNewGame ? "Empty — begin here" : "Empty").WithClass("slot-card__empty"));
                card.AddToClassList("slot-card--empty");
            }
            else if (info.Corrupt)
            {
                body.Add(new Label("Damaged save — cannot be read").WithClass("slot-card__bad"));
            }
            else
            {
                body.Add(new Label(RealmName(info)).WithClass("slot-card__realm"));
                body.Add(new Label(Describe(info, withSlot: false)).WithClass("slot-card__meta"));
            }

            if (_pickingNewGame)
            {
                activate = () =>
                {
                    if (_leaving || _onConfirm != null) return;
                    if (!info.Exists) { Click(); StartNew(info.Slot); return; }
                    Click();
                    Ask($"Overwrite slot {info.Slot + 1}?",
                        info.Corrupt ? "The damaged save in this slot will be replaced by a new journey."
                                     : $"{RealmName(info)} — {PlayTime(info.PlaySeconds)} of progress will be lost. This cannot be undone.",
                        "OVERWRITE", () => StartNew(info.Slot));
                };
            }
            else
            {
                if (!usable) card.AddToClassList("slot-card--locked");
                activate = () => { if (!usable || _leaving || _onConfirm != null) return; Click(); Launch(GameLaunch.Mode.Continue, info.Slot, "Returning to the path"); };
            }

            if (info.Exists)
            {
                var delete = new Button { text = "DELETE" };
                delete.AddToClassList("slot-delete");
                delete.clicked += () =>
                {
                    Click();
                    Ask($"Delete slot {info.Slot + 1}?",
                        info.Corrupt ? "The damaged file will be removed." : $"{RealmName(info)} — {PlayTime(info.PlaySeconds)} of progress will be erased for good.",
                        "DELETE", () => { SaveSystem.DeleteSlot(info.Slot); BuildSlots(); RefreshContinue(); });
                };
                // The click must stop here, not also activate the card underneath.
                delete.RegisterCallback<ClickEvent>(e => e.StopPropagation());
                delete.RegisterCallback<NavigationSubmitEvent>(e => e.StopPropagation());
                card.Add(delete);
            }
            return card;
        }

        private void StartNew(int slot) => Launch(GameLaunch.Mode.NewGame, slot, "A new path begins");

        private void Click()
        {
            if (clickSound != null && Services.Get<AudioService>() != null) Services.Get<AudioService>().PlaySFX(clickSound, ui: true);
        }

        private string RealmName(SaveSlotInfo info)
        {
            if (!string.IsNullOrEmpty(info.RealmName)) return info.RealmName;
            if (realms != null)
                foreach (var realm in realms)
                    if (realm != null && realm.realmIndex == info.RealmIndex) return realm.realmName;
            return info.RealmIndex == 0 ? "Mortal" : $"Realm {info.RealmIndex}";
        }

        private string Describe(SaveSlotInfo info, bool withSlot)
        {
            if (!info.Exists) return "";
            string where = info.Scene switch
            {
                "Universe" => "Home realm",
                "Grotto" => "Grotto",
                "MinorRealm" => "Minor realm",
                null or "" => "",
                _ => info.Scene
            };
            var parts = new System.Collections.Generic.List<string>();
            if (withSlot) parts.Add($"Slot {info.Slot + 1} · {RealmName(info)}");
            if (!string.IsNullOrEmpty(where)) parts.Add(where);
            if (info.Seals > 0) parts.Add(info.HasOath ? "Oath of the Five" : $"{info.Seals}/5 seals");
            if (info.PlaySeconds > 1) parts.Add(PlayTime(info.PlaySeconds));
            parts.Add(WhenPlayed(info.SavedAtLocal));
            return string.Join("  ·  ", parts);
        }

        private static string PlayTime(double seconds)
        {
            if (seconds < 60) return "under a minute";
            var span = TimeSpan.FromSeconds(seconds);
            return span.TotalHours >= 1 ? $"{(int)span.TotalHours} h {span.Minutes} min" : $"{span.Minutes} min";
        }

        private static string WhenPlayed(DateTime local)
        {
            var today = DateTime.Now.Date;
            if (local.Date == today) return "today " + local.ToString("HH:mm");
            if (local.Date == today.AddDays(-1)) return "yesterday " + local.ToString("HH:mm");
            return local.ToString("d MMM yyyy");
        }

        // ------------------------------------------------------------------ //
        //  Options
        // ------------------------------------------------------------------ //

        private void OpenOptions()
        {
            _subPanelOpen = true;
            _slotsPanel.style.display = DisplayStyle.None;
            _optionsPanel.style.display = DisplayStyle.Flex;
            SyncOptions();
            _optionsPanel.Q<Slider>("MasterVolumeSlider")?.Focus();
        }

        private void BindOptions()
        {
            BindVolume("MasterVolumeSlider", "MasterValue", v => { if (Services.Get<AudioService>() != null) Services.Get<AudioService>().SetMasterVolume(v); else GameSettings.MasterVolume = v; });
            BindVolume("SFXVolumeSlider", "SFXValue", v => { if (Services.Get<AudioService>() != null) Services.Get<AudioService>().SetSFXVolume(v); else GameSettings.SfxVolume = v; });
            BindVolume("MusicVolumeSlider", "MusicValue", v => { if (Services.Get<AudioService>() != null) Services.Get<AudioService>().SetMusicVolume(v); else GameSettings.MusicVolume = v; });
            _root.Q<Toggle>("SprintToggle")?.RegisterValueChangedCallback(e => GameSettings.SprintToggle = e.newValue);
            _root.Q<Toggle>("FirstPersonToggle")?.RegisterValueChangedCallback(e => GameSettings.FirstPerson = e.newValue);
            _root.Q<Toggle>("ControlsStartupToggle")?.RegisterValueChangedCallback(e => GameSettings.ControlsOnStartup = e.newValue);
            _root.Q<Toggle>("FullscreenToggle")?.RegisterValueChangedCallback(e => Screen.fullScreen = e.newValue);
        }

        private void BindVolume(string slider, string value, Action<float> apply)
        {
            var s = _root.Q<Slider>(slider);
            var label = _root.Q<Label>(value);
            if (s == null) return;
            s.RegisterValueChangedCallback(e =>
            {
                apply(e.newValue);
                if (label != null) label.text = Mathf.RoundToInt(e.newValue * 100f).ToString();
            });
        }

        private void SyncOptions()
        {
            GameSettings.Load();
            void Set(string slider, string value, float v)
            {
                _root.Q<Slider>(slider)?.SetValueWithoutNotify(v);
                var label = _root.Q<Label>(value);
                if (label != null) label.text = Mathf.RoundToInt(v * 100f).ToString();
            }
            Set("MasterVolumeSlider", "MasterValue", GameSettings.MasterVolume);
            Set("SFXVolumeSlider", "SFXValue", GameSettings.SfxVolume);
            Set("MusicVolumeSlider", "MusicValue", GameSettings.MusicVolume);
            _root.Q<Toggle>("SprintToggle")?.SetValueWithoutNotify(GameSettings.SprintToggle);
            _root.Q<Toggle>("FirstPersonToggle")?.SetValueWithoutNotify(GameSettings.FirstPerson);
            _root.Q<Toggle>("ControlsStartupToggle")?.SetValueWithoutNotify(GameSettings.ControlsOnStartup);
            _root.Q<Toggle>("FullscreenToggle")?.SetValueWithoutNotify(Screen.fullScreen);
        }

        // ------------------------------------------------------------------ //
        //  Panels and confirmation
        // ------------------------------------------------------------------ //

        private void CloseSubPanels()
        {
            bool wasOpen = _subPanelOpen;
            _subPanelOpen = false;
            _slotsPanel.style.display = DisplayStyle.None;
            _optionsPanel.style.display = DisplayStyle.None;
            RefreshContinue();
            if (wasOpen) (_continue.enabledSelf ? _continue : _root.Q<Button>("NewGameBtn")).Focus();
        }

        private void Ask(string title, string text, string confirmLabel, Action onConfirm)
        {
            _confirmTitle.text = title;
            _confirmText.text = text;
            _confirmOk.text = confirmLabel;
            _onConfirm = onConfirm;
            _confirm.style.display = DisplayStyle.Flex;
            _root.Q<Button>("ConfirmCancelBtn").Focus();
        }

        private void CloseConfirm()
        {
            _onConfirm = null;
            _confirm.style.display = DisplayStyle.None;
        }
    }

    internal static class TitleElementExtensions
    {
        public static T WithClass<T>(this T element, string className) where T : VisualElement
        {
            element.AddToClassList(className);
            return element;
        }
    }

    /// <summary>A full-screen quad with a colour at each corner — USS has no gradients.</summary>
    public class GradientScrim : VisualElement
    {
        private readonly Color _topLeft, _topRight, _bottomLeft, _bottomRight;

        public GradientScrim(Color topLeft, Color topRight, Color bottomLeft, Color bottomRight)
        {
            _topLeft = topLeft; _topRight = topRight; _bottomLeft = bottomLeft; _bottomRight = bottomRight;
            pickingMode = PickingMode.Ignore;
            AddToClassList("title-scrim");
            generateVisualContent += Draw;
        }

        private void Draw(MeshGenerationContext context)
        {
            var r = contentRect;
            if (r.width <= 0 || r.height <= 0) return;
            var mesh = context.Allocate(4, 6);
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.xMin, r.yMin, Vertex.nearZ), tint = _topLeft });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.xMax, r.yMin, Vertex.nearZ), tint = _topRight });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.xMax, r.yMax, Vertex.nearZ), tint = _bottomRight });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.xMin, r.yMax, Vertex.nearZ), tint = _bottomLeft });
            mesh.SetNextIndex(0); mesh.SetNextIndex(1); mesh.SetNextIndex(2);
            mesh.SetNextIndex(0); mesh.SetNextIndex(2); mesh.SetNextIndex(3);
        }
    }

    /// <summary>Motes of qi rising slowly through the painting.</summary>
    public class QiMotes : VisualElement
    {
        private struct Mote { public float x, y, speed, size, phase, sway; }
        private readonly Mote[] _motes = new Mote[48];
        private readonly System.Random _rng = new(17);
        private float _time;

        public QiMotes()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("title-motes");
            for (int i = 0; i < _motes.Length; i++) _motes[i] = Spawn(randomHeight: true);
            generateVisualContent += Draw;
            schedule.Execute(Tick).Every(33);
        }

        private float Next() => (float)_rng.NextDouble();

        private Mote Spawn(bool randomHeight) => new Mote
        {
            x = Next(), y = randomHeight ? Next() : 1.05f,
            speed = .008f + Next() * .02f, size = 1.2f + Next() * 2.6f,
            phase = Next() * 6.28f, sway = .004f + Next() * .01f
        };

        private void Tick()
        {
            const float dt = .033f;
            _time += dt;
            for (int i = 0; i < _motes.Length; i++)
            {
                _motes[i].y -= _motes[i].speed * dt;
                if (_motes[i].y < -.05f) _motes[i] = Spawn(randomHeight: false);
            }
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            var r = contentRect;
            if (r.width <= 0) return;
            var painter = context.painter2D;
            foreach (var m in _motes)
            {
                // Fade in from the bottom and out near the top, twinkling gently.
                float life = Mathf.Clamp01((1.05f - m.y) / .25f) * Mathf.Clamp01(m.y / .3f);
                float twinkle = .55f + .45f * Mathf.Sin(_time * 1.3f + m.phase);
                float alpha = .55f * life * twinkle;
                if (alpha <= .01f) continue;
                float x = (m.x + Mathf.Sin(_time * .6f + m.phase) * m.sway) * r.width;
                var centre = new Vector2(x, m.y * r.height);
                painter.fillColor = new Color(1f, .9f, .6f, alpha * .25f);
                painter.BeginPath(); painter.Arc(centre, m.size * 2.6f, 0f, 360f); painter.Fill();
                painter.fillColor = new Color(1f, .95f, .78f, alpha);
                painter.BeginPath(); painter.Arc(centre, m.size, 0f, 360f); painter.Fill();
            }
        }
    }
}
