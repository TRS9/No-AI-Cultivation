using CultivationGame.Gameplay;
using UnityEngine;
using System.Linq;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Systems;
using CultivationGame.Gameplay.Building;
using CultivationGame.Gameplay.Save;
using CultivationGame.Simulation.Factory;

namespace CultivationGame.Persistence
{
    [DefaultExecutionOrder(-100)]
    public sealed class SaveService : SaveBindings
    {
        private ProgressArchive progress;
        [Tooltip("Layer mask that placed machines should be assigned to (must match PlayerInteractor's interactableLayer).")]
        [SerializeField] private LayerMask machineLayer;

        [Header("Scenes")]
        [Tooltip("Scene loaded when starting a new game.")]
        [SerializeField] private string mainSceneName = "Universe";

        [Header("Autosave")]
        [Tooltip("Seconds between automatic saves. 0 disables autosaving and leaves saving " +
                 "to quit and scene transitions, as before.")]
        [SerializeField] private float autosaveIntervalSeconds = 120f;

        private float _nextAutosave;
        private float _playtimeMark;

        [Tooltip("Scene the pause menu's Main Menu button returns to.")]
        [SerializeField] private string titleSceneName = "TitleScreen";

        private int _interactableLayerIndex;
        private BackgroundProduction _production;
        private SaveData _data;               // in-memory save state (carries all scenes)
        private bool _pendingPlayerRestore;   // apply player block on next scene restore
        private string _startupRedirect;
        private SessionService session;
        private WorkshopArchive workshop;
        private PlayerArchive playerBlock;
        private HotbarArchive hotbar;

        private static SaveService CurrentService => Services.Get<SaveService>();


        private void Awake()
        {
            if (CurrentService != null && CurrentService != this)
            {
                Destroy(gameObject);
                return;
            }
            Services.Register(this);
            Services.Register<ISaveCommands>(this);
            _production = new BackgroundProduction(this);
            Services.Register<IBackgroundProduction>(_production);
            AttachBindings();
            SceneLoader.Keep(gameObject);
            progress = new ProgressArchive(transform);
            DeferAutosave(); // never autosave on the very first frame, before the world exists

            _interactableLayerIndex = LayerMask.NameToLayer("Interactable");
            if (_interactableLayerIndex < 0)
            {
                Debug.LogWarning("[SaveService] 'Interactable' layer not found — falling back to machineLayer.");
                _interactableLayerIndex = LayerHelper.GetLayerFromMask(machineLayer);
            }

            SceneManager.sceneLoaded += OnSceneLoaded;
            WorkshopArchive.RegisterAuthoredMachines(SceneManager.GetActiveScene());
            SceneTransitionData.BeforeSceneTransition += Save;
            _playtimeMark = Time.unscaledTime;
            var (launch, slot) = GameLaunch.Consume();
            if (launch != GameLaunch.Mode.Direct) SaveSystem.ActiveSlot = slot;
            session = new SessionService(this);
            workshop = new WorkshopArchive(this);
            playerBlock = new PlayerArchive(this);
            hotbar = new HotbarArchive(this);
            if (launch == GameLaunch.Mode.NewGame) SaveSystem.DeleteSave();

            _data = SaveSystem.LoadGame();
            if (_data == null) return;

            SessionArchive.Restore(_data);
            _pendingPlayerRestore = true;
            _startupRedirect = SessionService.PrepareDestination(_data, mainSceneName, true);
        }

        private System.Collections.IEnumerator Start()
        {
            if (string.IsNullOrEmpty(_startupRedirect)) yield break;
            while (UniverseLayers.Loading) yield return null;
            yield return null;
            progress.RestoreObjectives(_data);
            string destination = _startupRedirect;
            _startupRedirect = null;
            SceneLoader.Load(destination);
        }

        private void OnDestroy()
        {
            if (session != null) session.End();
            if (CurrentService == this)
            {
                DetachBindings();
                Services.Unregister<IBackgroundProduction>(_production);
                Services.Unregister(this);
                Services.Unregister<ISaveCommands>(this);
                SceneManager.sceneLoaded -= OnSceneLoaded;
                SceneTransitionData.BeforeSceneTransition -= Save;
            }
        }

        private void OnApplicationQuit()
        {
            var loader = Services.Get<SceneLoader>();
            if (loader == null || !loader.IsLoading) Save();
        }
        private void Update()
        {
            if (autosaveIntervalSeconds <= 0f) return;
            var loader = Services.Get<SceneLoader>();
            if (loader != null && loader.IsLoading) return;
            if (!string.IsNullOrEmpty(_startupRedirect)) return;
            if (Services.Get<GameStateMachine>() != null && Services.Get<GameStateMachine>().IsPaused) return;
            if (Time.unscaledTime < _nextAutosave) return;
            Save(); // defers the next autosave itself
        }
        private void DeferAutosave() => _nextAutosave = Time.unscaledTime + autosaveIntervalSeconds;

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (CultivationGame.Core.UniverseLayers.IsLayer(scene)) return;
            WorkshopArchive.RegisterAuthoredMachines(scene);
            RefreshSceneRefs();
            progress.Prepare();
            if (!string.IsNullOrEmpty(_startupRedirect)) return;
            if (_data == null) return;
            if (UniverseLayers.Loading)
            {
                Services.Get<UniverseLayers>().Loaded += RestoreCurrentScene;
                return;
            }
            RestoreCurrentScene();
        }
        public override void Save()
        {
            if (UniverseLayers.Loading || session == null || !session.Active) return;
            var scene = SceneManager.GetActiveScene();
            if (!scene.isLoaded || (SaveSystem.UsesPlayerFiles &&
                (scene.buildIndex < 0 || scene.name == titleSceneName || scene.name == "Boot"))) return;
            DeferAutosave();
            if (_data == null) _data = new SaveData();
            _production.Flush();
            SessionArchive.Capture(_data);

            playerBlock.Write(_data);
            progress.Write(_data);
            _data.schemaVersion = SaveData.CurrentVersion;
            _data.savedAtUtcTicks = System.DateTime.UtcNow.Ticks;
            _data.playTimeSeconds += Mathf.Max(0f, Time.unscaledTime - _playtimeMark);
            _playtimeMark = Time.unscaledTime;

            SessionService.CaptureTravel(_data);
            workshop.Capture(_data);
            hotbar.Write(_data);
            SaveSystem.SaveGame(_data);
        }
        public override void Load()
        {
            if (UniverseLayers.Loading || session == null || !session.Active) return;
            var fresh = SaveSystem.LoadGame();
            if (fresh == null) return;
            ProgressArchive.CancelCraft();

            _production.Clear();
            _data = fresh;
            _playtimeMark = Time.unscaledTime;
            SessionArchive.Restore(_data);
            _pendingPlayerRestore = true;

            string destination = SessionService.PrepareDestination(_data, mainSceneName, false);
            if (destination != null)
            {
                SceneLoader.Load(destination);
                return;
            }

            workshop.ClearScene();
            RestoreCurrentScene();
        }

        public override void NewGame()
        {
            if (UniverseLayers.Loading || session == null || !session.Active) return;
            _startupRedirect = null;
            _production.Clear();
            _data = null;
            _playtimeMark = Time.unscaledTime;
            _pendingPlayerRestore = false;
            session.Restart(mainSceneName);
        }

        public override void ReturnToTitle() => session.Exit(titleSceneName);

        private void RestoreCurrentScene()
        {
            if (!this || session == null || !session.Active || _data == null) return;
            _production.Activate(_data, WorkshopArchive.CurrentSceneKey());
            workshop.Restore(_data);
            hotbar.Read(_data);
            if (_pendingPlayerRestore)
            {
                playerBlock.Restore(_data);
                _pendingPlayerRestore = false;
            }
            progress.Restore(_data);
            SaveRegistry.RestoreWorld();
        }
    }
}
