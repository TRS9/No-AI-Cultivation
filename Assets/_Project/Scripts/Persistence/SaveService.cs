using CultivationGame.Gameplay;
using UnityEngine;
using System.Linq;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Systems;

namespace CultivationGame.UI
{
    [DefaultExecutionOrder(-100)]
    public partial class SaveService : MonoBehaviour, ISaveCommands
    {
        RecipeDatabase ISaveCommands.Recipes => recipeDatabase;
        IReadOnlyList<ItemData> ISaveCommands.Items => allItems;
        [Header("Player References")]
        public PlayerStats playerStats;
        public PlayerInventory playerInventory;
        public Transform playerTransform;
        public Rigidbody playerRigidbody;

        [Header("Data References")]
        public List<RealmDefinition> allRealms;
        public List<ItemData> allItems;

        [Header("Machine References")]
        [Tooltip("All MachineData assets in the project. Used to look up machines by name when loading.")]
        public List<MachineData> allMachines;
        [Tooltip("The build grid used to track occupied cells. Re-resolved per scene.")]
        public BuildGrid buildGrid;
        [Tooltip("Recipe database for restoring machine recipes on load.")]
        public RecipeDatabase recipeDatabase;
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
            EventBus<PlayerSpawnedEvent>.Subscribe(BindPlayer);
            SceneLoader.Keep(gameObject);
            ValleyJourney.Reset();
            gameObject.AddComponent<JourneyTracker>();
            gameObject.AddComponent<ValleyScore>();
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

            RestoreSession(_data);
            _pendingPlayerRestore = true;
            string savedScene = string.IsNullOrEmpty(_data.currentScene)
                ? mainSceneName : _data.currentScene;
            SessionService.PrepareSceneTransition(_data);
            if (savedScene != mainSceneName)
            {
                _startupRedirect = savedScene;
            }
        }

        private System.Collections.IEnumerator Start()
        {
            if (string.IsNullOrEmpty(_startupRedirect)) yield break;
            while (UniverseLayers.Loading) yield return null;
            yield return null;
            if (Services.Get<ObjectiveSystem>() != null)
                Services.Get<ObjectiveSystem>().RestoreProgress(_data.objectiveProgress);
            string destination = _startupRedirect;
            _startupRedirect = null;
            SceneLoader.Load(destination);
        }

        private void OnDestroy()
        {
            if (session != null) session.End();
            if (CurrentService == this)
            {
                EventBus<PlayerSpawnedEvent>.Unsubscribe(BindPlayer);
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
            PillBuffSystem.EnsureInstance(transform);
            if (!string.IsNullOrEmpty(_startupRedirect)) return;
            if (_data == null) return;
            if (UniverseLayers.Loading)
            {
                Services.Get<UniverseLayers>().Loaded += RestoreCurrentScene;
                return;
            }
            RestoreCurrentScene();
        }
        private void BindPlayer(PlayerSpawnedEvent spawn)
        {
            var player = spawn.Player;
            if (player == null) return;
            playerStats = player.GetComponent<PlayerStats>();
            playerInventory = player.GetComponent<PlayerInventory>();
            playerTransform = player.transform;
            playerRigidbody = player.GetComponent<Rigidbody>();
        }

        private void RefreshSceneRefs()
        {
            if (buildGrid == null) buildGrid = Services.Get<BuildGrid>();
            if (playerStats == null && PlayerPersistence.Current != null) playerStats = PlayerPersistence.Current.GetComponent<PlayerStats>();
            if (playerStats == null) playerStats = Services.Get<PlayerStats>();
            if (playerStats != null)
            {
                if (playerInventory == null) playerInventory = playerStats.GetComponent<PlayerInventory>();
                if (playerTransform == null) playerTransform = playerStats.transform;
                if (playerRigidbody == null) playerRigidbody = playerStats.GetComponent<Rigidbody>();
            }
        }

        public void Save()
        {
            if (UniverseLayers.Loading || session == null || !session.Active) return;
            var scene = SceneManager.GetActiveScene();
            if (!scene.isLoaded || (SaveSystem.UsesPlayerFiles &&
                (scene.buildIndex < 0 || scene.name == titleSceneName || scene.name == "Boot"))) return;
            DeferAutosave();
            if (_data == null) _data = new SaveData();
            _production.Flush();
            CaptureSession(_data);

            playerBlock.Write(_data);
            if (Services.Get<ObjectiveSystem>() != null)
                _data.objectiveProgress = Services.Get<ObjectiveSystem>().CaptureProgress();
            if (Services.Get<PillBuffSystem>() != null)
            {
                _data.pillBuffs = Services.Get<PillBuffSystem>().CaptureBuffs();
                _data.pillTolerance = Services.Get<PillBuffSystem>().CaptureTolerance();
            }
            if (Services.Get<BreakthroughSystem>() != null)
                _data.breakthroughFailures = Services.Get<BreakthroughSystem>().FailedAttempts;
            _data.schemaVersion = SaveData.CurrentVersion;
            _data.savedAtUtcTicks = System.DateTime.UtcNow.Ticks;
            _data.playTimeSeconds += Mathf.Max(0f, Time.unscaledTime - _playtimeMark);
            _playtimeMark = Time.unscaledTime;

            SessionService.CaptureTravel(_data);
            workshop.Capture(_data);
            hotbar.Write(_data);
            SaveSystem.SaveGame(_data);
        }
        public void Load()
        {
            if (UniverseLayers.Loading || session == null || !session.Active) return;
            var fresh = SaveSystem.LoadGame();
            if (fresh == null) return;
            if (Services.Get<CraftingSystem>() != null) Services.Get<CraftingSystem>().CancelCrafting();

            _production.Clear();
            _data = fresh;
            _playtimeMark = Time.unscaledTime;
            RestoreSession(_data);
            _pendingPlayerRestore = true;

            string savedScene = string.IsNullOrEmpty(_data.currentScene)
                ? mainSceneName : _data.currentScene;
            bool savedMinorRealm = !string.IsNullOrEmpty(_data.realmBiome);
            bool regenerateRealm = savedMinorRealm &&
                (!SceneTransitionData.IsMinorRealm || SceneTransitionData.RealmSeed != _data.realmSeed ||
                 SceneTransitionData.RealmBiome.ToString() != _data.realmBiome);
            SessionService.PrepareSceneTransition(_data);
            if (savedScene != SceneManager.GetActiveScene().name || regenerateRealm)
            {
                SceneLoader.Load(savedScene);
                return; // OnSceneLoaded restores the target scene
            }

            workshop.ClearScene();
            RestoreCurrentScene();
        }

        public void NewGame()
        {
            if (UniverseLayers.Loading || session == null || !session.Active) return;
            _startupRedirect = null;
            _production.Clear();
            _data = null;
            _playtimeMark = Time.unscaledTime;
            _pendingPlayerRestore = false;
            session.Restart(mainSceneName);
        }

        public void ReturnToTitle() => session.Exit(titleSceneName);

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
            if (Services.Get<ObjectiveSystem>() != null)
                Services.Get<ObjectiveSystem>().RestoreProgress(_data.objectiveProgress);
            if (Services.Get<BreakthroughSystem>() != null)
                Services.Get<BreakthroughSystem>().RestoreFailedAttempts(_data.breakthroughFailures);
            PillBuffSystem.EnsureInstance(transform).RestoreState(_data.pillBuffs, _data.pillTolerance);
            SaveRegistry.RestoreWorld();
        }
    }
}
