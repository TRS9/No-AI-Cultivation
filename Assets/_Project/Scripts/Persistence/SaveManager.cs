using UnityEngine;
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
    public class SaveManager : MonoBehaviour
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
        private SaveData _data;               // in-memory save state (carries all scenes)
        private bool _pendingPlayerRestore;   // apply player block on next scene restore
        private string _startupRedirect;

        private static SaveManager CurrentService => Services.Get<SaveManager>();

        public static SaveManager Instance => CurrentService;

        // ------------------------------------------------------------------ //
        //  Lifecycle
        // ------------------------------------------------------------------ //

        private void Awake()
        {
            if (CurrentService != null && CurrentService != this)
            {
                Destroy(gameObject);
                return;
            }
            Services.Register(this);
            SceneLoader.Keep(gameObject);
            ValleyJourney.Reset();
            gameObject.AddComponent<JourneyTracker>();
            gameObject.AddComponent<ValleyScore>();
            DeferAutosave(); // never autosave on the very first frame, before the world exists

            _interactableLayerIndex = LayerMask.NameToLayer("Interactable");
            if (_interactableLayerIndex < 0)
            {
                Debug.LogWarning("[SaveManager] 'Interactable' layer not found — falling back to machineLayer.");
                _interactableLayerIndex = LayerHelper.GetLayerFromMask(machineLayer);
            }

            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneTransitionData.BeforeSceneTransition += Save;
            _playtimeMark = Time.unscaledTime;

            // The title screen chose a slot and whether to resume it or start it afresh.
            // Opened directly (editor, tests) the world keeps loading the active slot.
            var (launch, slot) = GameLaunch.Consume();
            if (launch != GameLaunch.Mode.Direct) SaveSystem.ActiveSlot = slot;
            if (launch == GameLaunch.Mode.NewGame) SaveSystem.DeleteSave();

            _data = SaveSystem.LoadGame();
            if (_data == null) return;

            ApplyWorldState(_data);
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

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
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
            DeferAutosave();
            if (_data == null) _data = new SaveData();
            _data.workshop = WorkshopProgress.Capture();
            _data.journey = ValleyJourney.Capture();

            if (playerStats != null && playerInventory != null && playerTransform != null)
            {
                _data.currentQi = playerStats.currentQi;
                _data.cultivationProgress = playerStats.cultivationProgress;
                _data.currentRealmIndex = playerStats.currentRealm?.realmIndex ?? 0;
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
                Debug.LogWarning("[SaveManager] Player references missing — saving machines only.");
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

            // World state
            _data.collectedEssenceIds = new List<string>(WorldState.CollectedIds);
            _data.spawnerEntries.Clear();
            foreach (var kv in WorldState.SpawnerTimestamps)
                _data.spawnerEntries.Add(new SpawnerSaveEntry { spawnerId = kv.Key, collectedAtTicks = kv.Value });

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

            var removedGuids = new HashSet<string>();
            _data.buildingEntries.RemoveAll(e =>
            {
                if (e.sceneKey != key) return false;
                removedGuids.Add(e.guid);
                return true;
            });
            _data.pipeConnections.RemoveAll(p => removedGuids.Contains(p.pipeGuid));
            _data.machineInventories.RemoveAll(m => removedGuids.Contains(m.machineGuid));

            SaveMachinesOfType<BaseMachine>(_data, key);
            SaveMachinesOfType<ResourceExtractor>(_data, key);
            SaveMachinesOfType<StorageContainer>(_data, key);
            SaveMachinesOfType<ItemBarrel>(_data, key);
            SaveMachinesOfType<QiConduit>(_data, key);
            SaveMachinesOfType<Splitter>(_data, key);
            SaveMachinesOfType<Merger>(_data, key);
            SaveSpiritPipes(_data, key);
            SaveOreVeins(_data);
        }

        private void SaveMachinesOfType<T>(SaveData data, string sceneKey) where T : MonoBehaviour, IMachineConnectable
        {
            var machines = FindObjectsByType<T>(FindObjectsSortMode.None);
            foreach (var machine in machines)
            {
                var md = machine.MachineData;
                if (md == null)
                {
                    Debug.LogWarning($"[SaveManager] Skipping {typeof(T).Name} '{machine.name}' at {machine.transform.position} — MachineData is null.");
                    continue;
                }

                string guid = EnsureGuid(machine.gameObject, md.name);

                int rot = Mathf.RoundToInt(machine.transform.eulerAngles.y / 90f) % 4;
                data.buildingEntries.Add(new BuildingSaveEntry
                {
                    guid = guid,
                    machineId = md.MachineId,
                    posX = machine.transform.position.x,
                    posY = machine.transform.position.y,
                    posZ = machine.transform.position.z,
                    rotation = rot,
                    sceneKey = sceneKey
                });

                SaveMachineInventory(data, machine, guid);
            }
        }

        private void SaveSpiritPipes(SaveData data, string sceneKey)
        {
            var pipes = FindObjectsByType<SpiritPipe>(FindObjectsSortMode.None);
            foreach (var pipe in pipes)
            {
                var md = pipe.MachineData;
                if (md == null) continue;

                string guid = EnsureGuid(pipe.gameObject, md.name);

                int rot = Mathf.RoundToInt(pipe.transform.eulerAngles.y / 90f) % 4;
                data.buildingEntries.Add(new BuildingSaveEntry
                {
                    guid = guid,
                    machineId = md.MachineId,
                    posX = pipe.transform.position.x,
                    posY = pipe.transform.position.y,
                    posZ = pipe.transform.position.z,
                    rotation = rot,
                    sceneKey = sceneKey
                });

                // Cargo in flight inside a chained run is real inventory: without this a
                // reload would quietly swallow whatever the pipes were carrying.
                SaveMachineInventory(data, pipe, guid);

                // Save connection state. An open-ended run is saved too: it is a real,
                // paid-for pipe the player is mid-way through chaining.
                if (!pipe.IsConnected && !pipe.IsOpenEnded) continue;
                var srcMb = pipe.Source as MonoBehaviour;
                var dstMb = pipe.Destination as MonoBehaviour;
                if (srcMb == null || (dstMb == null && !pipe.IsOpenEnded)) continue;

                string sourceGuid = srcMb.GetComponent<MachineGuid>()?.Guid;
                string destGuid = dstMb != null ? dstMb.GetComponent<MachineGuid>()?.Guid : null;
                if (string.IsNullOrEmpty(sourceGuid) || (string.IsNullOrEmpty(destGuid) && !pipe.IsOpenEnded)) continue;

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
        }

        private static string EnsureGuid(GameObject machineObject, string machineName)
        {
            var guidComp = machineObject.GetComponent<MachineGuid>();
            if (guidComp == null) guidComp = machineObject.AddComponent<MachineGuid>();
            if (string.IsNullOrEmpty(guidComp.Guid))
            {
                Debug.LogWarning($"[SaveManager] Machine '{machineName}' had no GUID — assigning one now.");
                guidComp.AssignNewGuid();
            }
            return guidComp.Guid;
        }

        private void SaveOreVeins(SaveData data)
        {
            // Vein IDs are globally unique — update entries for veins present in this
            // scene, keep the rest (they belong to other scenes / other realm seeds).
            var veins = FindObjectsByType<OreVein>(FindObjectsSortMode.None);
            var sceneVeinIds = new HashSet<string>();
            foreach (var vein in veins)
                if (!string.IsNullOrEmpty(vein.UniqueId))
                    sceneVeinIds.Add(vein.UniqueId);

            data.oreVeinEntries.RemoveAll(e => sceneVeinIds.Contains(e.veinId));

            foreach (var vein in veins)
            {
                if (string.IsNullOrEmpty(vein.UniqueId)) continue;
                data.oreVeinEntries.Add(new OreVeinSaveEntry
                {
                    veinId = vein.UniqueId,
                    remainingYield = vein.RemainingYield
                });
            }
        }

        private void SaveMachineInventory(SaveData data, IMachineConnectable connectable, string machineGuid)
        {
            var input = connectable.InputInventory;
            // A chest exposes one store as both input and output on purpose, so pipes
            // push and pull from the slots the player sees. Persist that store once.
            var output = ReferenceEquals(connectable.OutputInventory, input)
                ? null : connectable.OutputInventory;
            string recipeId = (connectable is BaseMachine bm && bm.CurrentRecipe != null)
                ? bm.CurrentRecipe.RecipeId : null;

            bool hasContent = recipeId != null
                || (connectable is BaseMachine active && (active.IsProcessing || active.IsStandby))
                || (input != null && input.TotalCount() > 0)
                || (output != null && output.TotalCount() > 0);

            if (!hasContent) return;

            var entry = new MachineInventorySaveEntry
            {
                machineGuid = machineGuid,
                recipeId = recipeId,
                standby = connectable is BaseMachine controlled && controlled.IsStandby
            };

            if (connectable is BaseMachine processing && processing.IsProcessing && processing.ProcessingRecipe != null)
            {
                entry.processingRecipeId = processing.ProcessingRecipe.RecipeId;
                entry.processingTimer = processing.ProcessingTimer;
                entry.processingDuration = processing.ProcessingDuration;
            }

            WriteBuffer(input, entry.inputItems);
            WriteBuffer(output, entry.outputItems);

            data.machineInventories.Add(entry);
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
            var fresh = SaveSystem.LoadGame();
            if (fresh == null) return;
            if (CraftingSystem.Instance != null) CraftingSystem.Instance.CancelCrafting();

            _data = fresh;
            _playtimeMark = Time.unscaledTime;
            ApplyWorldState(_data);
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
            foreach (var guidComp in FindObjectsByType<MachineGuid>(FindObjectsSortMode.None))
                DestroyImmediate(guidComp.gameObject);
            if (buildGrid != null) buildGrid.ClearAllCells();

            RestoreCurrentScene();
        }

        /// <summary>
        /// Deletes the save and restarts with a genuinely clean state: persistent
        /// player destroyed, static world/buff/transition state reset.
        /// </summary>
        public void NewGame()
        {
            _startupRedirect = null;
            if (GameStateMachine.Instance != null) GameStateMachine.Instance.Resume();
            if (GameStateMachine.Instance != null) GameStateMachine.Instance.CloseAllPanels();
            PlayerPersistence.RetireCurrentPlayer();
            MeditationToggledEvent.Publish(false);
            SaveSystem.DeleteSave();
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
        /// launch. Only the SoundManager stays, so music can cross-fade into the title theme.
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

        private void ApplyWorldState(SaveData data)
        {
            WorkshopProgress.Restore(data.workshop);
            ValleyJourney.Restore(data.journey);
            WorldState.Clear();
            foreach (var id in data.collectedEssenceIds)
                WorldState.CollectedIds.Add(id);
            foreach (var e in data.spawnerEntries)
                WorldState.SpawnerTimestamps[e.spawnerId] = e.collectedAtTicks;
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
            RestoreMachinesForScene(_data);
            RestoreOreVeins(_data);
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
                Debug.LogWarning("[SaveManager] Player references missing — skipping player state restoration.");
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
                playerRigidbody.linearVelocity = Vector3.zero;
                playerRigidbody.angularVelocity = Vector3.zero;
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
                Debug.LogWarning("[SaveManager] allMachines list is empty — cannot load machines. Assign MachineData assets in the inspector.");
                return;
            }

            string key = CurrentSceneKey();

            // Idempotency: never instantiate a machine whose GUID already exists
            // (protects against double restoration).
            var existingGuids = new HashSet<string>();
            foreach (var existing in FindObjectsByType<MachineGuid>(FindObjectsSortMode.None))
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
                    Debug.LogWarning($"[SaveManager] Machine data '{entry.machineId}' not found — skipping.");
                    continue;
                }

                string guid = entry.guid;
                if (string.IsNullOrEmpty(guid) || existingGuids.Contains(guid)) continue;

                Vector3 position = new Vector3(entry.posX, entry.posY, entry.posZ);
                // Older extractors could sit beside a deposit; restore them on its anchor.
                if (md.machineType == MachineType.ResourceExtractor &&
                    OreVeinMount.TrySnap(position, buildGrid, out var veinAnchor)) position = veinAnchor;
                Quaternion rotation = Quaternion.Euler(0f, entry.rotation * 90f, 0f);

                GameObject placed = Instantiate(md.prefab, position, rotation);
                placed.name = md.machineName;

                // Restore persistent GUID
                var guidComp = placed.GetComponent<MachineGuid>();
                if (guidComp == null) guidComp = placed.AddComponent<MachineGuid>();
                guidComp.SetGuid(guid);
                existingGuids.Add(guid);

                // Wire machine data (shared with PlacementController)
                MachineWiring.Wire(placed, md);
                if (md.machineType != MachineType.SpiritPipe)
                    MachineWiring.SettleOnGround(placed, buildGrid); // never float above the terrain

                // Set layer for interaction and removal detection
                LayerHelper.SetLayerRecursive(placed, _interactableLayerIndex);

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

            RestoreMachineInventories(data, machinesByGuid);
            RestorePipeConnections(data, pipesByGuid, machinesByGuid);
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
            for (int pass = 0; pending.Count > 0 && pass <= pending.Count; pass++)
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
                        Debug.LogWarning($"[SaveManager] Pipe connection missing source or dest — pipe:{conn.pipeGuid} src:{conn.sourceGuid} dst:{conn.destGuid}");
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

        private void RestoreOreVeins(SaveData data)
        {
            if (data.oreVeinEntries == null || data.oreVeinEntries.Count == 0) return;

            var yieldByVeinId = new Dictionary<string, int>();
            foreach (var entry in data.oreVeinEntries)
                yieldByVeinId[entry.veinId] = entry.remainingYield;

            var veins = FindObjectsByType<OreVein>(FindObjectsSortMode.None);
            foreach (var vein in veins)
            {
                if (string.IsNullOrEmpty(vein.UniqueId)) continue;
                if (yieldByVeinId.TryGetValue(vein.UniqueId, out int yield))
                    vein.LoadRemainingYield(yield);
            }
        }

        private void RestoreMachineInventories(SaveData data, Dictionary<string, IMachineConnectable> machinesByGuid)
        {
            if (data.machineInventories == null || data.machineInventories.Count == 0) return;

            foreach (var invEntry in data.machineInventories)
            {
                if (string.IsNullOrEmpty(invEntry.machineGuid)) continue;
                if (!machinesByGuid.TryGetValue(invEntry.machineGuid, out var connectable)) continue;

                if (connectable is BaseMachine controlled) controlled.SetStandby(invEntry.standby);

                // Restore recipe
                if (!string.IsNullOrEmpty(invEntry.recipeId) && connectable is BaseMachine bm)
                {
                    var recipe = FindRecipeByName(invEntry.recipeId);
                    if (recipe != null) bm.SetRecipe(recipe);
                }

                if (!string.IsNullOrEmpty(invEntry.processingRecipeId) && connectable is BaseMachine processing)
                    processing.RestoreProcessing(FindRecipeByName(invEntry.processingRecipeId),
                        invEntry.processingTimer, invEntry.processingDuration);

                // Older mergers stored their only buffer as output. New routing
                // nodes expose one shared buffer and serialize it as input.
                var inputItems = connectable is Merger && (invEntry.inputItems == null || invEntry.inputItems.Count == 0)
                    ? invEntry.outputItems : invEntry.inputItems;
                RestoreBuffer(connectable.InputInventory, inputItems);

                // Skipped for a chest, whose single store was already restored above —
                // reloading it from the empty output list would wipe it.
                if (!ReferenceEquals(connectable.OutputInventory, connectable.InputInventory))
                    RestoreBuffer(connectable.OutputInventory, invEntry.outputItems);
            }
        }

        // ------------------------------------------------------------------ //
        //  Helpers
        // ------------------------------------------------------------------ //

        private RecipeData FindRecipeByName(string recipeName)
        {
            if (recipeDatabase == null || recipeDatabase.allRecipes == null) return null;
            return recipeDatabase.allRecipes.Find(r => r != null && r.MatchesSaveId(recipeName));
        }

        /// <summary>
        /// Writes a buffer out. A slotted container records which slot each stack sat
        /// in, so a chest the player arranged comes back arranged; a flat buffer just
        /// records totals, as it has no placement to preserve.
        /// </summary>
        private static void WriteBuffer(IItemBuffer buffer, List<InventorySaveEntry> into)
        {
            if (buffer == null) return;

            if (buffer is SlotInventory slots)
            {
                for (int i = 0; i < slots.SlotCount; i++)
                {
                    var slot = slots.GetSlot(i);
                    if (slot.IsEmpty) continue;
                    into.Add(new InventorySaveEntry { essenceId = slot.Item.ItemId, count = slot.Count, slotIndex = i });
                }
                return;
            }

            foreach (var kvp in buffer.GetSnapshot())
                into.Add(new InventorySaveEntry { essenceId = kvp.Key.ItemId, count = kvp.Value, slotIndex = -1 });
        }

        private void RestoreBuffer(IItemBuffer buffer, List<InventorySaveEntry> entries)
        {
            if (buffer == null || entries == null || entries.Count == 0) return;

            if (buffer is SlotInventory slots)
            {
                var placed = new List<(int, ItemData, int)>(entries.Count);
                foreach (var entry in entries)
                {
                    var item = ResolveItem(entry.essenceId);
                    if (item != null) placed.Add((entry.slotIndex, item, entry.count));
                }
                slots.LoadSlots(placed);
                return;
            }

            buffer.LoadFrom(ResolveItems(entries));
        }

        private ItemData ResolveItem(string saveId)
            => allItems?.Find(i => i != null && i.MatchesSaveId(saveId));

        private Dictionary<ItemData, int> ResolveItems(List<InventorySaveEntry> entries)
        {
            var result = new Dictionary<ItemData, int>();
            foreach (var entry in entries)
            {
                var item = allItems?.Find(i => i != null && i.MatchesSaveId(entry.essenceId));
                if (item != null) result[item] = entry.count;
            }
            return result;
        }
    }
}
