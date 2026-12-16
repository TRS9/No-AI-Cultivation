using UnityEngine;

namespace CultivationGame.Core
{
    /// <summary>Preferences that belong to the player profile, not to a cultivation save slot.</summary>
    public static class GameSettings
    {
        private const string SprintToggleKey = "cultivation.settings.sprintToggle";
        private const string FirstPersonKey = "cultivation.settings.firstPerson";
        private const string ControlsStartupKey = "cultivation.settings.controlsStartup";
        private const string MasterVolumeKey = "cultivation.settings.masterVolume";
        private const string SfxVolumeKey = "cultivation.settings.sfxVolume";
        private const string MusicVolumeKey = "cultivation.settings.musicVolume";
        private static bool _loaded;
        private static bool _sprintToggle;
        private static bool _firstPerson;
        private static bool _controlsOnStartup;
        private static float _masterVolume = 1f;
        private static float _sfxVolume = 1f;
        private static float _musicVolume = 1f;

        public static bool SprintToggle
        {
            get
            {
                EnsureLoaded();
                return _sprintToggle;
            }
            set
            {
                EnsureLoaded();
                _sprintToggle = value;
                Save();
            }
        }

        public static bool FirstPerson
        {
            get
            {
                EnsureLoaded();
                return _firstPerson;
            }
            set
            {
                EnsureLoaded();
                _firstPerson = value;
                Save();
            }
        }

        public static bool ControlsOnStartup
        {
            get
            {
                EnsureLoaded();
                return _controlsOnStartup;
            }
            set
            {
                EnsureLoaded();
                _controlsOnStartup = value;
                Save();
            }
        }

        public static float MasterVolume
        {
            get
            {
                EnsureLoaded();
                return _masterVolume;
            }
            set
            {
                EnsureLoaded();
                _masterVolume = Mathf.Clamp01(value);
                Save();
            }
        }

        public static float SfxVolume
        {
            get
            {
                EnsureLoaded();
                return _sfxVolume;
            }
            set
            {
                EnsureLoaded();
                _sfxVolume = Mathf.Clamp01(value);
                Save();
            }
        }

        public static float MusicVolume
        {
            get
            {
                EnsureLoaded();
                return _musicVolume;
            }
            set
            {
                EnsureLoaded();
                _musicVolume = Mathf.Clamp01(value);
                Save();
            }
        }


        public static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _sprintToggle = PlayerPrefs.GetInt(SprintToggleKey, 0) != 0;
            _firstPerson = PlayerPrefs.GetInt(FirstPersonKey, 0) != 0;
            _controlsOnStartup = PlayerPrefs.GetInt(ControlsStartupKey, 0) != 0;
            _masterVolume = PlayerPrefs.GetFloat(MasterVolumeKey, 1f);
            _sfxVolume = PlayerPrefs.GetFloat(SfxVolumeKey, 1f);
            _musicVolume = PlayerPrefs.GetFloat(MusicVolumeKey, 1f);
        }

        private static void EnsureLoaded() { if (!_loaded) Load(); }

        private static void Save()
        {
            PlayerPrefs.SetInt(SprintToggleKey, _sprintToggle ? 1 : 0);
            PlayerPrefs.SetInt(FirstPersonKey, _firstPerson ? 1 : 0);
            PlayerPrefs.SetInt(ControlsStartupKey, _controlsOnStartup ? 1 : 0);
            PlayerPrefs.SetFloat(MasterVolumeKey, _masterVolume);
            PlayerPrefs.SetFloat(SfxVolumeKey, _sfxVolume);
            PlayerPrefs.SetFloat(MusicVolumeKey, _musicVolume);
            PlayerPrefs.Save();
        }
    }
}
