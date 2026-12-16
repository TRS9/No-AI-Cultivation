using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Simulation.Factory;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Factory
{
    public interface IMachineStatus { string Description { get; } }

    /// <summary>
    /// Core machine component. Handles input/output inventories, recipe selection,
    /// and timer-based processing. Attach to any placed machine prefab.
    /// Requires Qi from the QiNetwork to operate (IsPowered must be true).
    /// Idle machines only re-check their recipe when something relevant changed
    /// (inventory contents, recipe, power) instead of every frame.
    /// </summary>
    public class BaseMachine : MonoBehaviour, IFactoryNode, IInteractable, IMachineConnectable, IMachineDataReceiver, IInteractPrompt
    {
        public string InteractPrompt
        {
            get
            {
                string name = machineData != null ? machineData.machineName : "Machine";
                var feedback = GetComponent<IMachineStatus>();
                string status = feedback != null ? feedback.Description
                    : IsProcessing ? $"Running {Mathf.RoundToInt(ProcessingProgress * 100)}%" : "Idle";
                return $"{name} — {status}";
            }
        }

        [Header("Machine Configuration")]
        [SerializeField]
        [Tooltip("ScriptableObject containing the machine's name, icon, type, and processing speed.")]
        private MachineData machineData;

        [Header("Recipe")]
        [SerializeField] [Tooltip("Recipe currently assigned to this machine.")] private RecipeData currentRecipe;

        [Header("Inventory Capacities")]
        [SerializeField] [Tooltip("Maximum item count the input inventory can hold.")] private int inputCapacity = 50;
        [SerializeField] [Tooltip("Maximum item count the output inventory can hold.")] private int outputCapacity = 50;

        private Processor _processor;
        private MachineModel _model => _processor.Batch;
        private IItemBuffer _inputInventory => _processor?.Input;
        private IItemBuffer _outputInventory => _processor?.Output;
        public MachineState State => _model.State;
        private bool _isStalled;
        private bool _isPowered;
        private bool _recheckRecipe = true;
        private bool _warnedOutputFull;
        private RecipeData _processingRecipe => _processor.Paid;
        private PlayerStats _playerStats;

        // --- Public API ---
        public MachineData MachineData => machineData;
        public RecipeData CurrentRecipe => currentRecipe;
        public IItemBuffer InputInventory => _inputInventory;
        public IItemBuffer OutputInventory => _outputInventory;
        public bool IsProcessing => _model.Running;
        public bool IsWaitingForOutput => _model.Ready;
        public RecipeData ProcessingRecipe => _processingRecipe;
        public bool IsStandby => _processor != null && _processor.Standby;

        public void SetStandby(bool standby)
        {
            if (IsStandby == standby) return;
            _processor.Standby = standby;
            MarkRecipeDirty();
        }

        public bool IsRecipeUnlocked(RecipeData recipe)
        {
            if (recipe == null) return false;
            if (recipe.requiredRealm == null) return true;
            if (_playerStats == null) _playerStats = PlayerPersistence.Current != null
                ? PlayerPersistence.Current.GetComponent<PlayerStats>() : Services.Get<PlayerStats>();
            return recipe.IsUnlockedAt(_playerStats != null ? _playerStats.currentRealm : null);
        }

        private void OnEnable()
        {
            FactoryTicker.Register(this);
            EventBus<RealmChangedEvent>.Subscribe(ReceiveRealmChanged);
            EventBus<PlayerSpawnedEvent>.Subscribe(ReceivePlayerSpawned);
        }
        private void OnDisable()
        {
            FactoryTicker.Unregister(this);
            EventBus<RealmChangedEvent>.Unsubscribe(ReceiveRealmChanged);
            EventBus<PlayerSpawnedEvent>.Unsubscribe(ReceivePlayerSpawned);
        }
        private void ReceiveRealmChanged(RealmChangedEvent value) => OnRealmChanged(value.RealmName, value.SubStage);

        private void OnRealmChanged(string realm, string stage) => MarkRecipeDirty();
        private void ReceivePlayerSpawned(PlayerSpawnedEvent value) => OnPlayerSpawned(value.Player);

        private void OnPlayerSpawned(GameObject player)
        {
            _playerStats = player != null ? player.GetComponent<PlayerStats>() : null;
            MarkRecipeDirty();
        }

        /// <summary>
        /// Raised when anything feeding the machine's visible status changed: power,
        /// recipe, inventory contents, or a processing transition. Lets presentation
        /// (status lamp, inspect panel) react instead of re-deriving state every frame.
        /// </summary>
        public event System.Action StateChanged;

        /// <summary>
        /// Set by QiNetwork. Machine only processes when powered.
        /// A rising edge triggers a recipe re-check so idle machines wake up.
        /// </summary>
        public bool IsPowered
        {
            get => _isPowered;
            set
            {
                if (value == _isPowered) return;
                if (value) _recheckRecipe = true;
                _isPowered = value;
                StateChanged?.Invoke();
            }
        }

        public float ProcessingProgress => ProcessingDuration > 0f
            ? Mathf.Clamp01(ProcessingTimer / ProcessingDuration) : 0f;

        public float ProcessingTimer => (float)_model.Progress;
        public float ProcessingDuration => (float)_model.Duration;

        private void Awake()
        {
            _processor = new Processor(machineData, currentRecipe,
                new MachineInventory(inputCapacity), new MachineInventory(outputCapacity));

            // Any inventory change may unblock processing (inputs arrived, output drained).
            _inputInventory.OnChanged += MarkRecipeDirty;
            _outputInventory.OnChanged += MarkRecipeDirty;
        }

        private void Start()
        {
            QiNetwork.GetOrCreate().RegisterMachine(this);
        }

        private void OnDestroy()
        {
            if (Services.Get<QiNetwork>() != null)
                Services.Get<QiNetwork>().UnregisterMachine(this);
        }

        public void FactoryTick(float delta)
        {
            if (IsStandby) { _model.Advance(0, true, IsPowered, false); return; }
            var network = Services.Get<QiNetwork>();
            double budget = network ? network.RemainingQi : 0;
            if (!_model.Running && _recheckRecipe)
            {
                if (machineData && machineData.qiConsumptionRate > 0 && budget <= 0) return;
                _recheckRecipe = false;
                TryStartProcessing();
            }
            if (_model.Running)
            {
                if (IsWaitingForOutput)
                {
                    _model.Advance(0, false, IsPowered, HasOutputSpace(_processingRecipe));
                    CompleteProcessing();
                    return;
                }
                if (!IsPowered)
                {
                    _model.Advance(0, false, false, false);
                    if (!_isStalled)
                    {
                        _isStalled = true;
                        MachineStalledEvent.Publish(this);
                        StateChanged?.Invoke();
                    }
                    return;
                }

                _isStalled = false;
                double cost = _processor.WorkWithinBudget(delta, true, budget);
                if (network) network.RecordWork(cost);
                if (_model.Ready) CompleteProcessing();
            }
        }

        private void MarkRecipeDirty()
        {
            _recheckRecipe = true;
            if (_processor != null)
            {
                _processor.Definition = machineData;
                _processor.Recipe = currentRecipe;
            }
            StateChanged?.Invoke();
        }

        public void SetMachineData(MachineData data)
        {
            machineData = data;
            if (currentRecipe == null && data != null && data.defaultRecipe != null &&
                data.defaultRecipe.IsValid && data.defaultRecipe.requiredMachine == data.machineType)
                currentRecipe = data.defaultRecipe;
            MarkRecipeDirty();
        }

        public void SetRecipe(RecipeData recipe)
        {
            currentRecipe = recipe;
            MarkRecipeDirty();
        }

        public void Interact(GameObject user)
        {
            MachineInteractedEvent.Publish(this);
        }

        /// <summary>
        /// Convenience method: add an item to the input inventory.
        /// </summary>
        public int AddInput(ItemData item, int amount = 1)
        {
            return _inputInventory.TryAdd(item, amount);
        }

        /// <summary>Automation reserves room for every ingredient of one complete batch.</summary>
        public bool CanReceiveAutomatically(ItemData item) => _processor.CanReceiveAutomatically(item);

        /// <summary>
        /// Convenience method: remove an item from the output inventory.
        /// </summary>
        public int RemoveOutput(ItemData item, int amount = 1)
        {
            return _outputInventory.TryRemove(item, amount);
        }

        // --- Processing Logic ---

        private void TryStartProcessing()
        {
            if (!_processor.TryStart(IsPowered, IsRecipeUnlocked(currentRecipe))) return;
            _isStalled = false;
            StateChanged?.Invoke();
        }

        public bool HasRequiredInputs(RecipeData recipe) => RecipeExecutor.HasIngredients(recipe, _inputInventory);

        public bool HasOutputSpace(RecipeData recipe) => RecipeExecutor.CanUnload(recipe, _outputInventory);

        /// <summary>Resume a paid-for batch without consuming its ingredients again.</summary>
        public void RestoreProcessing(RecipeData recipe, float timer, float duration)
        {
            if (_processor.Restore(recipe, timer, duration)) StateChanged?.Invoke();
        }

        private void CompleteProcessing()
        {
            // Other systems can fill the output while a batch is running. Keep
            // the completed batch until its entire output fits, avoiding item loss.
            if (_processingRecipe == null || !HasOutputSpace(_processingRecipe))
            {
                // A finished batch that cannot be unloaded looks identical to a stalled
                // one from a distance. Say it once, not every frame it stays blocked.
                if (_processingRecipe != null && !_warnedOutputFull)
                {
                    _warnedOutputFull = true;
                    string name = machineData != null ? machineData.machineName : "Machine";
                    NotificationEvent.Publish($"{name} is backed up — its output is full", NotificationKind.Warning);
                }
                return;
            }
            _warnedOutputFull = false;
            var completedRecipe = _processor.Complete();
            MarkRecipeDirty();
            MachineProcessingCompletedEvent.Publish(this, completedRecipe);
        }
    }
}
