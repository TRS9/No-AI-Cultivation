using CultivationGame.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using CultivationGame.Core;
using CultivationGame.Systems;
using CultivationGame.Gameplay.Audio;
using CultivationGame.Gameplay.Save;
using CultivationGame.Presentation.UI.Feedback;
using CultivationGame.UI;

namespace CultivationGame.Presentation.UI.Pause
{
    public class PauseMenuController : MonoBehaviour
    {
        private VisualElement _panel;
        private Slider _masterSlider;
        private Slider _sfxSlider;
        private Slider _musicSlider;
        private Toggle _controlsStartupToggle;
        private Toggle _sprintToggle;

        public void InitializeUI(VisualElement root)
        {
            _panel = root.Q<VisualElement>("PausePanel");

            _panel?.Q<Button>("ResumeBtn")?.RegisterCallback<ClickEvent>(e => OnResume());
            _panel?.Q<Button>("SaveBtn")?.RegisterCallback<ClickEvent>(e => OnSave());
            _panel?.Q<Button>("LoadBtn")?.RegisterCallback<ClickEvent>(e => OnLoad());
            _panel?.Q<Button>("NewGameBtn")?.RegisterCallback<ClickEvent>(e => OnNewGame());
            _panel?.Q<Button>("MainMenuBtn")?.RegisterCallback<ClickEvent>(e => OnMainMenu());
            _panel?.Q<Button>("QuitBtn")?.RegisterCallback<ClickEvent>(e => OnQuit());
            _panel?.Q<Button>("ControlsBtn")?.RegisterCallback<ClickEvent>(e => OnControls());

            _masterSlider = _panel?.Q<Slider>("MasterVolumeSlider");
            _sfxSlider = _panel?.Q<Slider>("SFXVolumeSlider");
            _musicSlider = _panel?.Q<Slider>("MusicVolumeSlider");
            _controlsStartupToggle = _panel?.Q<Toggle>("ControlsStartupToggle");
            _sprintToggle = _panel?.Q<Toggle>("SprintToggle");

            if (_masterSlider != null)
                _masterSlider.RegisterValueChangedCallback(e =>
                {
                    if (Services.Get<AudioService>())
                        Services.Get<AudioService>().SetMasterVolume(e.newValue);
                });
            if (_sfxSlider != null)
                _sfxSlider.RegisterValueChangedCallback(e =>
                {
                    if (Services.Get<AudioService>())
                        Services.Get<AudioService>().SetSFXVolume(e.newValue);
                });
            if (_musicSlider != null)
                _musicSlider.RegisterValueChangedCallback(e =>
                {
                    if (Services.Get<AudioService>())
                        Services.Get<AudioService>().SetMusicVolume(e.newValue);
                });
            if (_controlsStartupToggle != null)
                _controlsStartupToggle.RegisterValueChangedCallback(e => GameSettings.ControlsOnStartup = e.newValue);
            if (_sprintToggle != null)
                _sprintToggle.RegisterValueChangedCallback(e => GameSettings.SprintToggle = e.newValue);

            EventBus<PauseStateChangedEvent>.Subscribe(ReceivePauseStateChanged);
        }

        private void OnDisable()
        {
            EventBus<PauseStateChangedEvent>.Unsubscribe(ReceivePauseStateChanged);
        }

        private void ReceivePauseStateChanged(PauseStateChangedEvent value) => OnPauseStateChanged(value.IsPaused);

        private void OnPauseStateChanged(bool isPaused)
        {
            if (_panel != null)
                _panel.style.display = isPaused ? DisplayStyle.Flex : DisplayStyle.None;

            if (isPaused)
                SyncOptions();
        }

        private void SyncOptions()
        {
            GameSettings.Load();
            if (Services.Get<AudioService>() != null)
            {
                if (_masterSlider != null) _masterSlider.SetValueWithoutNotify(Services.Get<AudioService>().MasterVolume);
                if (_sfxSlider != null) _sfxSlider.SetValueWithoutNotify(Services.Get<AudioService>().SFXVolume);
                if (_musicSlider != null) _musicSlider.SetValueWithoutNotify(Services.Get<AudioService>().MusicVolume);
            }
            if (_controlsStartupToggle != null) _controlsStartupToggle.SetValueWithoutNotify(GameSettings.ControlsOnStartup);
            if (_sprintToggle != null) _sprintToggle.SetValueWithoutNotify(GameSettings.SprintToggle);
        }

        private void OnControls()
        {
            _panel.style.display = DisplayStyle.None;
            Services.Get<ControlsOverlayUI>()?.OpenFromMenu();
        }

        private void OnResume() => Services.Get<GameStateMachine>()?.Resume();

        private void OnSave()
        {
            if (Services.Get<ISaveCommands>() != null)
            {
                Services.Get<ISaveCommands>().Save();
                Services.Get<GameStateMachine>()?.Resume();
            }
        }

        private void OnLoad()
        {
            if (Services.Get<ISaveCommands>() != null)
            {
                Services.Get<ISaveCommands>().Load();
                Services.Get<GameStateMachine>()?.Resume();
            }
        }

        private void OnNewGame()
        {
            if (Services.Get<ISaveCommands>() != null)
            {
                Services.Get<ISaveCommands>().NewGame();
                return;
            }

            // Fallback when no ISaveCommands exists (e.g. testing a sub-scene directly)
            CultivationGame.Player.PlayerPersistence.RetireCurrentPlayer();
            SaveSystem.DeleteSave();
            WorldState.Clear();
            CultivationBuffs.ResetAll();
            SceneTransitionData.ResetAll();
            Time.timeScale = 1f;
            SceneLoader.Load("Universe");
        }

        /// <summary>Saves and returns to the title screen, where slots and options live.</summary>
        private void OnMainMenu()
        {
            if (Services.Get<ISaveCommands>() != null) { Services.Get<ISaveCommands>().ReturnToTitle(); return; }
            Time.timeScale = 1f;
            SceneLoader.Load("TitleScreen");
        }

        private void OnQuit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
