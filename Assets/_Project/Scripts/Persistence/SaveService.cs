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
    /// <summary>
    /// Persistent save/load coordinator.
    ///
    /// Lives across scene loads (DontDestroyOnLoad) so saving works from every
    /// scene, quitting anywhere autosaves, and portal transitions no longer
    /// re-read the save file (which used to roll back unsaved progress).
    ///
    /// Machines are tagged with a scene key ("Universe", "Grotto",
    /// "MinorRealm#&lt;seed&gt;") so each scene only saves/restores its own
    /// buildings while entries from other scenes are preserved in the file.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public partial class SaveService : MonoBehaviour
    {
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
        private uint _saveContext;

        private static SaveService CurrentService => Services.Get<SaveService>();

        public static SaveService Instance => CurrentService;

        // ------------------------------------------------------------------ //
        //  Lifecycle
        // ------------------------------------------------------------------ //

        private void Awake()
        {
            _saveContext = SaveSystem.SaveContext;
            if (CurrentService != null && CurrentService != this)
            {
                Destroy(gameObject);
                return;
            }
            Services.Register(this);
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
            RegisterAuthoredMachines(SceneManager.GetActiveScene());
            SceneTransitionData.BeforeSceneTransition += Save;
            _playtimeMark = Time.unscaledTime;

            // The title screen chose a slot and whether to resume it or start it afresh.
            // Opened directly (editor, tests) the world keeps loading the active slot.
            var (launch, slot) = GameLaunch.Consume();
            if (launch != GameLaunch.Mode.Direct) SaveSystem.ActiveSlot = slot;
            if (launch == GameLaunch.Mode.NewGame) SaveSystem.DeleteSave();

            _data = SaveSystem.LoadGame();
            if (_data == null) return;

            RestoreSession(_data);
            _pendingPlayerRestore = true;

            // Redirect to the scene that was active when the game was saved.
            // Scene restoration happens in OnSceneLoaded (fires for the initial
            // scene as well, since we subscribed during Awake).
            string savedScene = string.IsNullOrEmpty(_data.currentScene)
                ? mainSceneName : _data.currentScene;
            PrepareSceneTransition(_data);
            if (savedScene != mainSceneName)
            {
                _startupRedirect = savedScene;
            }
        }

        private System.Collections.IEnumerator Start()
        {
            // Awake runs before the player, camera and persistent UI have initialized.
            // Let the bootstrap scene finish Start before unloading it for a saved realm.
            if (string.IsNullOrEmpty(_startupRedirect)) yield break;
            yield return null;
            // Side scenes do not contain the tutorial system. Restore its HUD while
            // the bootstrap system still exists, before the persistent UI travels.
            if (ObjectiveSystem.Instance != null)
                ObjectiveSystem.Instance.RestoreProgress(_data.objectiveProgress);
            string destination = _startupRedirect;
            _startupRedirect = null;
            SceneLoader.Load(destination);
        }

        private void OnDestroy()
        {
            if (CurrentService == this)
            {
                EventBus<PlayerSpawnedEvent>.Unsubscribe(BindPlayer);
                Services.Unregister<IBackgroundProduction>(_production);
                Services.Unregister(this);
                SceneManager.sceneLoaded -= OnSceneLoaded;
                SceneTransitionData.BeforeSceneTransition -= Save;
            }
        }

        private void OnApplicationQuit()
        {
            var loader = Services.Get<SceneLoader>();
            if (loader == null || !loader.IsLoading) Save();
        }

        /// <summary>
        /// Periodic autosave. Until now progress was only written on quit or a portal
        /// transition, so a crash — or any session that ends without a clean quit — lost
        /// everything since the last scene change.
        /// </summary>
        private void Update()
        {
            if (autosaveIntervalSeconds <= 0f) return;
            var loader = Services.Get<SceneLoader>();
            if (loader != null && loader.IsLoading) return;
            // A startup redirect is still in flight: the scene on screen is not the one
            // the save describes, and writing now would capture a half-restored world.
            if (!string.IsNullOrEmpty(_startupRedirect)) return;
            // Autosave runs on unscaled time, so it would otherwise fire while the game
            // is paused — and the player may be sitting in the menu about to load.
            if (GameStateMachine.Instance != null && GameStateMachine.Instance.IsPaused) return;
            if (Time.unscaledTime < _nextAutosave) return;
            Save(); // defers the next autosave itself
        }

        /// <summary>Pushes the next autosave out — used after any save, so a manual
        /// save or a portal transition does not get followed by a redundant write.</summary>
        private void DeferAutosave() => _nextAutosave = Time.unscaledTime + autosaveIntervalSeconds;

        private static void RegisterAuthoredMachines(Scene scene)
        {
            if (!scene.isLoaded) return;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var machine in root.GetComponentsInChildren<IMachineConnectable>(true))
            {
                if (machine is MonoBehaviour mb && machine.MachineData != null)
                    MachineGuid.Ensure(mb.gameObject);
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            RegisterAuthoredMachines(scene);
            RefreshSceneRefs();
            PillBuffSystem.EnsureInstance(transform);
            if (!string.IsNullOrEmpty(_startupRedirect)) return;
            if (_data == null) return;
            RestoreCurrentScene();
        }

        /// <summary>
        /// Re-resolves references that are scene-local (build grid) or may have
        /// been replaced (player after New Game).
        /// </summary>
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
            if (buildGrid == null) buildGrid = FindFirstObjectByType<BuildGrid>();

            // Prefer the live persistent player: right after New Game the old one may
            // still exist for a frame and must not be picked up again.
            if (playerStats == null && PlayerPersistence.Current != null) playerStats = PlayerPersistence.Current.GetComponent<PlayerStats>();
            if (playerStats == null) playerStats = FindFirstObjectByType<PlayerStats>();
            if (playerStats != null)
            {
                if (playerInventory == null) playerInventory = playerStats.GetComponent<PlayerInventory>();
                if (playerTransform == null) playerTransform = playerStats.transform;
                if (playerRigidbody == null) playerRigidbody = playerStats.GetComponent<Rigidbody>();
            }
        }

        /// <summary>
        /// Scene identity used to partition machine save entries. Minor realms are
        /// keyed by seed so each generated world keeps its own buildings.
        /// </summary>
        private static string CurrentSceneKey()
        {
            string name = SceneManager.GetActiveScene().name;
            return SceneTransitionData.IsMinorRealm
                ? $"{name}#{SceneTransitionData.RealmSeed}"
                : name;
        }

        // ------------------------------------------------------------------ //
        //  Save
        // ------------------------------------------------------------------ //

        public void Save()
        {
            if (_saveContext != SaveSystem.SaveContext || CurrentService != this) return;
            var scene = SceneManager.GetActiveScene();
            if (!scene.isLoaded || (SaveSystem.UsesPlayerFiles &&
                (scene.buildIndex < 0 || scene.name == titleSceneName || scene.name == "Boot"))) return;
            DeferAutosave();
            if (_data == null) _data = new SaveData();
            _production.Flush();
            CaptureSession(_data);

            if (playerStats != null && playerInventory != null && playerTransform != null)
            {
                _data.currentQi = playerStats.currentQi;
                _data.cultivationProgress = playerStats.cultivationProgress;
                _data.currentRealmIndex = playerStats.currentRealm != null ? playerStats.currentRealm.realmIndex : 0;
                _data.realmName = playerStats.currentRealm != null ? playerStats.currentRealm.realmName : null;
                _data.positionX = playerTransform.position.x;
                _data.positionY = playerTransform.position.y;
                _data.positionZ = playerTransform.position.z;
                _data.rotationY = playerTransform.eulerAngles.y;

                _data.inventoryEntries.Clear();
                foreach (var kvp in playerInventory.GetItems())
                    _data.inventoryEntries.Add(new InventorySaveEntry { essenceId = kvp.Key.ItemId, count = kvp.Value });

                var health = playerStats.GetComponent<HealthSystem>();
                if (health != null && !health.IsDead)
                {
                    _data.currentHealth = health.CurrentHealth;
                    _data.maxHealth = health.MaxHealth;
                }
            }
            else
            {
                Debug.LogWarning("[SaveService] Player references missing — saving machines only.");
            }
            if (ObjectiveSystem.Instance != null)
                _data.objectiveProgress = ObjectiveSystem.Instance.CaptureProgress();
            if (PillBuffSystem.Instance != null)
            {
                _data.pillBuffs = PillBuffSystem.Instance.CaptureBuffs();
                _data.pillTolerance = PillBuffSystem.Instance.CaptureTolerance();
            }
            if (BreakthroughSystem.Instance != null)
                _data.breakthroughFailures = BreakthroughSystem.Instance.FailedAttempts;
            _data.schemaVersion = SaveData.CurrentVersion;
            _data.savedAtUtcTicks = System.DateTime.UtcNow.Ticks;
            _data.playTimeSeconds += Mathf.Max(0f, Time.unscaledTime - _playtimeMark);
            _playtimeMark = Time.unscaledTime;


            // Scene persistence
            _data.currentScene = SceneManager.GetActiveScene().name;
            if (SceneTransitionData.HasPendingReturn)
            {
                _data.returnScene = SceneTransitionData.ReturnScene;
                _data.returnPositionX = SceneTransitionData.ReturnPosition.x;
                _data.returnPositionY = SceneTransitionData.ReturnPosition.y;
                _data.returnPositionZ = SceneTransitionData.ReturnPosition.z;
                _data.returnRotationY = SceneTransitionData.ReturnRotationY;
            }
            else
            {
                _data.returnScene = null;
            }

            // Minor Realm — persist biome + seed so the same world can be regenerated on load
            if (SceneTransitionData.IsMinorRealm)
            {
                _data.realmBiome = SceneTransitionData.RealmBiome.ToString();
                _data.realmSeed  = SceneTransitionData.RealmSeed;
            }
            else
            {
                _data.realmBiome = null;
                _data.realmSeed = 0;
            }

            // Placed machines — replace this scene's entries, keep all other scenes'
            MergeMachineEntries();

            SaveHotbar(_data);

            SaveSystem.SaveGame(_data);
        }

        /// <summary>
        /// Replaces the current scene's machine/pipe/inventory entries with a fresh
        /// scan while preserving entries belonging to other scenes.
        /// </summary>
        private void MergeMachineEntries()
        {
            string key = CurrentSceneKey();

            var network = Services.Get<QiNetwork>();
            if (network) network.PrepareForSave();
            var removedGuids = new HashSet<string>();
            _data.buildingEntries.RemoveAll(e =>
            {
                if (e.sceneKey != key) return false;
                removedGuids.Add(e.guid);
                return true;
            });
            _data.pipeConnections.RemoveAll(p => removedGuids.Contains(p.pipeGuid));
            _data.machineInventories.RemoveAll(m => removedGuids.Contains(m.machineGuid));

            var scene = SceneManager.GetActiveScene();
            var machines = MachineGuid.Active.Where(id => id && id.gameObject.scene == scene &&
                id.GetComponent<IMachineConnectable>()?.MachineData != null).ToArray();

            var deposits = OreVein.Active
                .Where(v => v.gameObject.scene == scene && !string.IsNullOrEmpty(v.UniqueId)).ToArray();
            var activeIds = deposits.Select(v => v.UniqueId).ToHashSet();
            _data.oreVeinEntries.RemoveAll(e => activeIds.Contains(e.veinId));
            foreach (var participant in Ordered(deposits.Cast<ISaveable>().Concat(machines)))
            {
                if (participant is MachineGuid identity)
                {
                    var machine = identity.GetComponent<IMachineConnectable>();
                    var t = identity.transform;
                    var position = t.position;
                    _data.buildingEntries.Add(new BuildingSaveEntry
                    {
                        factory = BackgroundProduction.Describe(machine),
                        guid = identity.Guid, machineId = machine.MachineData.MachineId, sceneKey = key,
                        posX = position.x, posY = position.y, posZ = position.z,
                        rotation = Mathf.RoundToInt(t.eulerAngles.y / 90f) % 4
                    });
                    if (machine is SpiritPipe pipe) SaveConnection(_data, pipe, identity.Guid);
                }
                switch (participant.Capture())
                {
                    case MachineInventorySaveEntry inventory: _data.machineInventories.Add(inventory); break;
                    case OreVeinSaveEntry deposit: _data.oreVeinEntries.Add(deposit); break;
                }
            }
        }

        private static IEnumerable<ISaveable> Ordered(IEnumerable<ISaveable> participants)
        {
            var seen = new HashSet<string>();
            foreach (var participant in participants.OrderBy(p => p.Order).ThenBy(p => p.SaveKey, System.StringComparer.Ordinal))
            {
                if (!seen.Add(participant.SaveKey))
                    throw new System.InvalidOperationException("Duplicate save key " + participant.SaveKey);
                yield return participant;
            }
        }

        private static void SaveConnection(SaveData data, SpiritPipe pipe, string guid)
        {
            // Save connection state. An open-ended run is saved too: it is a real,
            // paid-for pipe the player is mid-way through chaining.
            if (!pipe.IsConnected && !pipe.IsOpenEnded) return;
            var srcMb = pipe.Source as MonoBehaviour;
            var dstMb = pipe.Destination as MonoBehaviour;
            if (srcMb == null || (dstMb == null && !pipe.IsOpenEnded)) return;

            string sourceGuid = srcMb.TryGetComponent<MachineGuid>(out var source) ? source.Guid : null;
            string destGuid = dstMb != null && dstMb.TryGetComponent<MachineGuid>(out var dest) ? dest.Guid : null;
            if (string.IsNullOrEmpty(sourceGuid) || (string.IsNullOrEmpty(destGuid) && !pipe.IsOpenEnded)) return;

            data.pipeConnections.Add(new PipeConnectionSaveEntry
            {
                pipeGuid = guid,
                sourceGuid = sourceGuid,
                destGuid = destGuid,
                filterItemId = pipe.FilterItem != null ? pipe.FilterItem.ItemId : null,
                costUnits = pipe.CostUnits,
                routingMode = (int)pipe.RoutingMode,
                openEnd = pipe.IsOpenEnded,
                endX = pipe.OpenEndPoint.x,
                endY = pipe.OpenEndPoint.y,
                endZ = pipe.OpenEndPoint.z
            });
        }

        // ------------------------------------------------------------------ //
        //  Load
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Re-reads the save file mid-session (pause menu "Load"). Existing placed
        /// machines are removed before restoring so nothing is duplicated.
        /// </summary>
        public void Load()
        {
            if (_saveContext != SaveSystem.SaveContext || CurrentService != this) return;
            var fresh = SaveSystem.LoadGame();
            if (fresh == null) return;
            if (CraftingSystem.Instance != null) CraftingSystem.Instance.CancelCrafting();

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
            PrepareSceneTransition(_data);
            if (savedScene != SceneManager.GetActiveScene().name || regenerateRealm)
            {
                SceneLoader.Load(savedScene);
                return; // OnSceneLoaded restores the target scene
            }

            // Same scene: clear existing machines, then restore from the file.
            foreach (var identity in MachineGuid.Active.ToArray())
                if (identity && identity.gameObject.scene == SceneManager.GetActiveScene()) DestroyImmediate(identity.gameObject);
            if (buildGrid != null) buildGrid.ClearAllCells();

            RestoreCurrentScene();
        }

        /// <summary>
        /// Deletes the save and restarts with a genuinely clean state: persistent
        /// player destroyed, static world/buff/transition state reset.
        /// </summary>
        public void NewGame()
        {
            if (_saveContext != SaveSystem.SaveContext || CurrentService != this) return;
            _startupRedirect = null;
            if (GameStateMachine.Instance != null) GameStateMachine.Instance.Resume();
            if (GameStateMachine.Instance != null) GameStateMachine.Instance.CloseAllPanels();
            PlayerPersistence.RetireCurrentPlayer();
            MeditationToggledEvent.Publish(false);
            SaveSystem.DeleteSave();
            _production.Clear();
            _data = null;
            _playtimeMark = Time.unscaledTime;
            _pendingPlayerRestore = false;
            ClearHotbar();

            WorldState.Clear();
            if (PillBuffSystem.Instance != null) PillBuffSystem.Instance.ResetSession();
            WorkshopProgress.Reset();
            ValleyJourney.Reset();
            CultivationBuffs.ResetAll();
            SceneTransitionData.ResetAll();
            Time.timeScale = 1f;

            // The persistent player carries qi/realm/inventory — it must go so the
            // freshly loaded scene's player (with default values) takes over.
            playerStats = null;
            playerInventory = null;
            playerTransform = null;
            playerRigidbody = null;
            buildGrid = null;

            // The pause menu lives on the persistent UI; the new scene's state manager
            // starts unpaused, so hide the menu now.
            PauseStateChangedEvent.Publish(false);

            SceneLoader.Load(mainSceneName);
        }

        /// <summary>
        /// Saves, then tears down everything that survives scene loads — player, camera rig,
        /// HUD, this manager — and opens the title screen, so it starts as clean as a fresh
        /// launch. Only the AudioService stays, so music can cross-fade into the title theme.
        /// </summary>
        public void ReturnToTitle()
        {
            Save();
            _startupRedirect = null;
            if (GameStateMachine.Instance != null) GameStateMachine.Instance.Resume();
            if (GameStateMachine.Instance != null) GameStateMachine.Instance.CloseAllPanels();
            MeditationToggledEvent.Publish(false);
            PauseStateChangedEvent.Publish(false);
            ClearHotbar();

            WorldState.Clear();
            WorkshopProgress.Reset();
            ValleyJourney.Reset();
            CultivationBuffs.ResetAll();
            SceneTransitionData.ResetAll();
            Time.timeScale = 1f;
            PlayerPersistence.RetireCurrentPlayer();

            SceneLoader.EndSession();
            SceneLoader.Load(titleSceneName);
        }

        /// <summary>Restores return point and realm seed before redirecting scenes.</summary>
        private static void PrepareSceneTransition(SaveData data)
        {
            SceneTransitionData.ResetAll();
            SceneTransitionData.RestoringSave = true;
            if (!string.IsNullOrEmpty(data.returnScene))
                SceneTransitionData.SetReturn(data.returnScene,
                    new Vector3(data.returnPositionX, data.returnPositionY, data.returnPositionZ),
                    data.returnRotationY);

            if (!string.IsNullOrEmpty(data.realmBiome) &&
                System.Enum.TryParse<BiomeType>(data.realmBiome, out var biome))
                SceneTransitionData.SetRealm(biome, data.realmSeed);
        }

        private void RestoreCurrentScene()
        {
            _production.Activate(_data, CurrentSceneKey());
            var yields = _data.oreVeinEntries.Where(e => !string.IsNullOrEmpty(e.veinId))
                .GroupBy(e => e.veinId).ToDictionary(g => g.Key, g => g.Last());
            var deposits = OreVein.Active
                .Where(v => v.gameObject.scene == SceneManager.GetActiveScene() && !string.IsNullOrEmpty(v.UniqueId));
            foreach (OreVein vein in Ordered(deposits))
                if (yields.TryGetValue(vein.UniqueId, out var saved)) vein.Restore(saved);

            RestoreMachinesForScene(_data);

            RestoreHotbar(_data);

            if (_pendingPlayerRestore)
            {
                ApplyPlayerState(_data);
                _pendingPlayerRestore = false;
            }
            // Objectives belong to the session, including ordinary portal/scene travel.
            if (ObjectiveSystem.Instance != null)
                ObjectiveSystem.Instance.RestoreProgress(_data.objectiveProgress);
            if (BreakthroughSystem.Instance != null)
                BreakthroughSystem.Instance.RestoreFailedAttempts(_data.breakthroughFailures);
            PillBuffSystem.EnsureInstance(transform).RestoreState(_data.pillBuffs, _data.pillTolerance);
            foreach (var pickup in FindObjectsByType<ItemPickup>(FindObjectsSortMode.None)) pickup.RestoreWorldState();
            foreach (var spawner in FindObjectsByType<EssenceSpawner>(FindObjectsSortMode.None)) spawner.RestoreWorldState();
            foreach (var essence in FindObjectsByType<SpiritEssence>(FindObjectsInactive.Include, FindObjectsSortMode.None)) essence.RestoreWorldState();
            foreach (var gate in FindObjectsByType<RealmGate>(FindObjectsSortMode.None)) gate.RestoreWorldState();
        }

        private void SaveHotbar(SaveData data)
        {
            var source = Services.Get<HotbarDataSource>();
            if (source == null) return;

            data.hotbarMachineIds = new List<string>(source.SlotCount);
            for (int i = 0; i < source.SlotCount; i++)
                {
                var slot = source.GetSlot(i);
                data.hotbarMachineIds.Add(slot != null ? slot.MachineId : null);
            }
        }

        private void RestoreHotbar(SaveData data)
        {
            // Old saves have no hotbar field. Leave the catalogue defaults intact in that case.
            if (data?.hotbarMachineIds == null) return;
            var source = Services.Get<HotbarDataSource>();
            if (source == null) return;

            for (int i = 0; i < source.SlotCount; i++)
            {
                string id = i < data.hotbarMachineIds.Count ? data.hotbarMachineIds[i] : null;
                var machine = string.IsNullOrEmpty(id)
                    ? null
                    : allMachines?.Find(m => m != null && m.MatchesSaveId(id));
                if (machine == null) source.ClearSlot(i);
                else source.SetSlot(i, machine);
            }
        }

        private void ClearHotbar()
        {
            var source = Services.Get<HotbarDataSource>();
            if (source != null) source.ClearAll();
        }

        private void ApplyPlayerState(SaveData data)
        {
            if (playerStats == null || playerInventory == null || playerTransform == null)
            {
                Debug.LogWarning("[SaveService] Player references missing — skipping player state restoration.");
                return;
            }

            // Restore realm
            var realm = allRealms?.Find(r => r.realmIndex == data.currentRealmIndex);
            if (realm != null) playerStats.currentRealm = realm;
            playerStats.currentQi = data.currentQi;
            playerStats.cultivationProgress = data.cultivationProgress;
            if (double.IsNaN(playerStats.cultivationProgress) || double.IsInfinity(playerStats.cultivationProgress)) playerStats.cultivationProgress = 0;
            playerStats.cultivationProgress = System.Math.Clamp(playerStats.cultivationProgress, 0, playerStats.CultivationRequired * 2);
            playerStats.BroadcastCultivation();
            QiChangedEvent.Publish(playerStats.currentQi, playerStats.MaxQi);
            RealmChangedEvent.Publish(playerStats.RealmName, playerStats.SubStage);

            // Restore position — must set rb.position directly so the physics world
            // matches the transform; otherwise the Rigidbody overrides the teleport.
            var pos = new Vector3(data.positionX, data.positionY, data.positionZ);
            playerTransform.position = pos;
            playerTransform.eulerAngles = new Vector3(0f, data.rotationY, 0f);
            if (playerRigidbody != null)
            {
                playerRigidbody.position = pos;
                if (playerRigidbody.TryGetComponent<CultivationGame.Player.PlayerLocomotion>(out var locomotion))
                    locomotion.ResetMotion();
                else if (!playerRigidbody.isKinematic)
                {
                    playerRigidbody.linearVelocity = Vector3.zero;
                    playerRigidbody.angularVelocity = Vector3.zero;
                }
            }

            // Save restoration owns this position. A stale destination ticket could
            // otherwise teleport to Grotto coordinates on the next return to Universe.
            SceneTransitionData.ClearDestination();
            SceneTransitionData.RestoringSave = true;

            // Restore inventory
            var loaded = new Dictionary<ItemData, int>();
            foreach (var entry in data.inventoryEntries)
            {
                var item = allItems?.Find(i => i != null && i.MatchesSaveId(entry.essenceId));
                if (item != null) loaded[item] = entry.count;
            }
            playerInventory.LoadInventory(loaded);

            // Restore health (a save taken while dead has none recorded: keep full health)
            var health = playerStats.GetComponent<HealthSystem>();
            if (health != null && data.currentHealth > 0f)
            {
                health.Revive();
                health.TakeDamage(Mathf.Max(0f, health.MaxHealth - data.currentHealth));
            }

        }

        // ------------------------------------------------------------------ //
        //  Machine restore
        // ------------------------------------------------------------------ //

        private void RestoreMachinesForScene(SaveData data)
        {
            if (data.buildingEntries == null || data.buildingEntries.Count == 0) return;
            if (allMachines == null || allMachines.Count == 0)
            {
                Debug.LogWarning("[SaveService] allMachines list is empty — cannot load machines. Assign MachineData assets in the inspector.");
                return;
            }

            string key = CurrentSceneKey();

            // Idempotency: never instantiate a machine whose GUID already exists
            // (protects against double restoration).
            var existingGuids = new HashSet<string>();
            foreach (var existing in MachineGuid.Active.ToArray())
                if (!string.IsNullOrEmpty(existing.Guid))
                    existingGuids.Add(existing.Guid);

            var machinesByGuid = new Dictionary<string, IMachineConnectable>();
            var pipesByGuid = new Dictionary<string, SpiritPipe>();

            foreach (var entry in data.buildingEntries)
            {
                if (entry.sceneKey != key) continue;

                var md = allMachines.Find(m => m != null && m.MatchesSaveId(entry.machineId));
                if (md == null || md.prefab == null)
                {
                    Debug.LogWarning($"[SaveService] Machine data '{entry.machineId}' not found — skipping.");
                    continue;
                }

                string guid = entry.guid;
                if (string.IsNullOrEmpty(guid) || existingGuids.Contains(guid)) continue;

                Vector3 position = new Vector3(entry.posX, entry.posY, entry.posZ);
                // Older extractors could sit beside a deposit; restore them on its anchor.
                if (md.machineType == MachineType.ResourceExtractor &&
                    OreVeinMount.TrySnap(position, buildGrid, out var veinAnchor)) position = veinAnchor;
                Quaternion rotation = Quaternion.Euler(0f, entry.rotation * 90f, 0f);

                var placed = MachineBehaviour.Spawn(md, position, rotation, guid);
                if (!placed) continue;
                existingGuids.Add(guid);
                if (md.machineType != MachineType.SpiritPipe)
                    MachinePlacement.SettleOnGround(placed, buildGrid);

                // Occupy grid cells
                if (buildGrid != null && md.machineType != MachineType.SpiritPipe)
                    buildGrid.OccupyCells(position, md.gridSize, entry.rotation);

                // Register for inventory restoration
                var connectable = placed.GetComponent<IMachineConnectable>();
                if (connectable != null)
                    machinesByGuid[guid] = connectable;

                // Track pipes separately for connection restoration
                var pipe = placed.GetComponent<SpiritPipe>();
                if (pipe != null)
                    pipesByGuid[guid] = pipe;
            }

            var inventories = data.machineInventories.Where(e => !string.IsNullOrEmpty(e.machineGuid))
                .GroupBy(e => e.machineGuid).ToDictionary(g => g.Key, g => g.Last());
            var participants = machinesByGuid.Values.Cast<MonoBehaviour>().Select(m => m.GetComponent<MachineGuid>());
            foreach (MachineGuid machine in Ordered(participants))
            {
                machine.BindCatalog(allItems, recipeDatabase);
                if (inventories.TryGetValue(machine.Guid, out var inventory)) machine.Restore(inventory);
            }
            RestorePipeConnections(data, pipesByGuid, machinesByGuid);
            foreach (var b in data.buildingEntries)
            {
                if (b.sceneKey != key || b.factory == null || b.factory.version != 1 ||
                    !machinesByGuid.TryGetValue(b.guid, out var component)) continue;
                if (component is SpiritPipe pipe) pipe.Elapsed = b.factory.elapsed;
                if (component is ResourceExtractor drill) drill.Elapsed = b.factory.elapsed;
                if (component is Splitter fork && !string.IsNullOrEmpty(b.factory.lastOutput) &&
                    pipesByGuid.TryGetValue(b.factory.lastOutput, out var last)) fork.ResumeAfter(last);
            }
        }

        private void RestorePipeConnections(SaveData data,
            Dictionary<string, SpiritPipe> pipesByGuid,
            Dictionary<string, IMachineConnectable> machinesByGuid)
        {
            if (data.pipeConnections == null || data.pipeConnections.Count == 0) return;

            // A chained run couples to the end of the run that feeds it, so a pipe can only
            // be laid out after its upstream pipe is. Restore in feed order: machine-fed runs
            // first, then whatever those unlock, rather than in save order.
            var pending = new List<PipeConnectionSaveEntry>(data.pipeConnections);
            while (pending.Count > 0)
            {
                bool progressed = false;
                for (int i = pending.Count - 1; i >= 0; i--)
                {
                    var conn = pending[i];
                    if (string.IsNullOrEmpty(conn.pipeGuid) || !pipesByGuid.TryGetValue(conn.pipeGuid, out var pipe))
                    { pending.RemoveAt(i); continue; }

                    machinesByGuid.TryGetValue(conn.sourceGuid ?? "", out var source);
                    machinesByGuid.TryGetValue(conn.destGuid ?? "", out var dest);

                    if (source == null || (dest == null && !conn.openEnd))
                    {
                        Debug.LogWarning($"[SaveService] Pipe connection missing source or dest — pipe:{conn.pipeGuid} src:{conn.sourceGuid} dst:{conn.destGuid}");
                        pending.RemoveAt(i);
                        continue;
                    }

                    // Wait for the upstream run to be laid out before coupling onto its end.
                    if (source is SpiritPipe feed && !feed.IsConnected && !feed.IsOpenEnded) continue;

                    pipe.SetCostUnits(Mathf.Max(1, conn.costUnits));
                    pipe.SetRoutingMode((PipeRoutingMode)Mathf.Clamp(conn.routingMode, 0, 3));
                    if (conn.openEnd) pipe.OpenEnd(source, new Vector3(conn.endX, conn.endY, conn.endZ));
                    else pipe.Connect(source, dest);
                    if (source is SpiritPipe upstream) upstream.Connect(upstream.Source, pipe);

                    // Restore filter
                    if (!string.IsNullOrEmpty(conn.filterItemId))
                    {
                        var filterItem = allItems?.Find(i => i != null && i.MatchesSaveId(conn.filterItemId));
                        if (filterItem != null) pipe.SetFilter(filterItem);
                    }
                    pending.RemoveAt(i);
                    progressed = true;
                }
                if (!progressed) break;
            }
        }

    }
}
