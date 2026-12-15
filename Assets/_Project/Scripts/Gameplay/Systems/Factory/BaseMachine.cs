using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;

namespace CultivationGame.Systems
{
    /// <summary>
    /// Core machine component. Handles input/output inventories, recipe selection,
    /// and timer-based processing. Attach to any placed machine prefab.
    /// Requires Qi from the QiNetwork to operate (IsPowered must be true).
    /// Idle machines only re-check their recipe when something relevant changed
    /// (inventory contents, recipe, power) instead of every frame.
    /// </summary>
    public class BaseMachine : MonoBehaviour, IInteractable, IMachineConnectable, IMachineDataReceiver, IInteractPrompt
    {
        public string InteractPrompt
        {
            get
            {
                string name = machineData != null ? machineData.machineName : "Machine";
                var feedback = GetComponent<MachineFeedback>();
                string status = feedback != null ? MachineFeedback.Describe(feedback.CurrentStatus, this)
                    : IsProcessing ? $"Running {Mathf.RoundToInt(ProcessingProgress * 100)}%" : "Idle";
                return $"{name} — {status}";
            }
        }

        [Header("Machine Configuration")]
        [SerializeField] [Tooltip("ScriptableObject containing the machine's name, icon, type, and processing speed.")] private MachineData machineData;

        [Header("Recipe")]
        [SerializeField] [Tooltip("Recipe currently assigned to this machine.")] private RecipeData currentRecipe;

        [Header("Inventory Capacities")]
        [SerializeField] [Tooltip("Maximum item count the input inventory can hold.")] private int inputCapacity = 50;
        [SerializeField] [Tooltip("Maximum item count the output inventory can hold.")] private int outputCapacity = 50;

        private MachineInventory _inputInventory;
        private MachineInventory _outputInventory;
        private float _processingTimer;
        private float _processingDuration;
        private bool _isProcessing;
        private bool _isStalled;
        private bool _isPowered;
        private bool _recheckRecipe = true;
        private bool _warnedOutputFull;
        private RecipeData _processingRecipe;
        private PlayerStats _playerStats;

        // --- Public API ---
        public MachineData MachineData => machineData;
        public RecipeData CurrentRecipe => currentRecipe;
        public IItemBuffer InputInventory => _inputInventory;
        public IItemBuffer OutputInventory => _outputInventory;
        public bool IsProcessing => _isProcessing;
        public bool IsWaitingForOutput => _isProcessing && _processingTimer >= _processingDuration;
        public RecipeData ProcessingRecipe => _processingRecipe;
        public bool IsStandby { get; private set; }

        public void SetStandby(bool standby)
        {
            if (IsStandby == standby) return;
            IsStandby = standby;
            MarkRecipeDirty();
        }

        public bool IsRecipeUnlocked(RecipeData recipe)
        {
            if (recipe == null) return false;
            if (recipe.requiredRealm == null) return true;
            if (_playerStats == null) _playerStats = PlayerPersistence.Current != null
                ? PlayerPersistence.Current.GetComponent<PlayerStats>() : FindFirstObjectByType<PlayerStats>();
            return recipe.IsUnlockedAt(_playerStats != null ? _playerStats.currentRealm : null);
        }

        private void OnEnable()
        {
            EventBus<RealmChangedEvent>.Subscribe(ReceiveRealmChanged);
            EventBus<PlayerSpawnedEvent>.Subscribe(ReceivePlayerSpawned);
        }
        private void OnDisable()
        {
            EventBus<RealmChangedEvent>.Unsubscribe(ReceiveRealmChanged);
            EventBus<PlayerSpawnedEvent>.Unsubscribe(ReceivePlayerSpawned);
        }
        private void ReceiveRealmChanged(RealmChangedEvent value) => OnRealmChanged(value.RealmName, value.SubStage);

        private void OnRealmChanged(string realm, string stage) => MarkRecipeDirty();
        private void ReceivePlayerSpawned(PlayerSpawnedEvent value) => OnPlayerSpawned(value.Player);

        private void OnPlayerSpawned(GameObject player) { _playerStats = player != null ? player.GetComponent<PlayerStats>() : null; MarkRecipeDirty(); }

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

        public float ProcessingProgress => _processingDuration > 0f
            ? Mathf.Clamp01(_processingTimer / _processingDuration) : 0f;

        public float ProcessingTimer => _processingTimer;
        public float ProcessingDuration => _processingDuration;

        private void Awake()
        {
            _inputInventory = new MachineInventory(inputCapacity);
            _outputInventory = new MachineInventory(outputCapacity);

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
            if (QiNetwork.Instance != null)
                QiNetwork.Instance.UnregisterMachine(this);
        }

        private void Update()
        {
            if (IsStandby) return;
            if (_isProcessing)
            {
                if (IsWaitingForOutput)
                {
                    CompleteProcessing();
                    return;
                }
                if (!IsPowered)
                {
                    if (!_isStalled)
                    {
                        _isStalled = true;
                        MachineStalledEvent.Publish(this);
                        StateChanged?.Invoke();
                    }
                    return;
                }

                _isStalled = false;
                _processingTimer = Mathf.Min(_processingTimer + Time.deltaTime, _processingDuration);
                if (_processingTimer >= _processingDuration)
                {
                    CompleteProcessing();
                }
            }
            else if (_recheckRecipe)
            {
                _recheckRecipe = false;
                TryStartProcessing();
            }
        }

        private void MarkRecipeDirty()
        {
            _recheckRecipe = true;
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
        public bool CanReceiveAutomatically(ItemData item)
        {
            if (currentRecipe == null || currentRecipe.TotalRequired(item) <= 0 ||
                _inputInventory == null || !_inputInventory.HasSpaceFor(item)) return false;
            if (_inputInventory.MaxCapacity <= 0) return true;
            long reserved = 0;
            var inputs = currentRecipe.inputs;
            for (int i = 0; i < inputs.Count; i++)
            {
                var other = inputs[i].item;
                if (other == null || other == item) continue;
                bool duplicate = false;
                for (int j = 0; j < i; j++)
                    if (inputs[j].item == other) { duplicate = true; break; }
                if (duplicate) continue;
                _inputInventory.Items.TryGetValue(other, out int stored);
                reserved += System.Math.Max(0, currentRecipe.TotalRequired(other) - stored);
            }
            return (long)_inputInventory.TotalCount() + 1 + reserved <= _inputInventory.MaxCapacity;
        }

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
            if (currentRecipe == null || !currentRecipe.IsValid || machineData == null) return;
            if (currentRecipe.requiredMachine != machineData.machineType) return;
            if (!IsPowered || IsStandby || !IsRecipeUnlocked(currentRecipe)) return;

            if (!HasRequiredInputs(currentRecipe)) return;

            // Check output has space for all outputs
            if (!HasOutputSpace(currentRecipe)) return;

            // Consume inputs
            foreach (var input in currentRecipe.inputs)
            {
                if (input.item == null) continue;
                _inputInventory.TryRemove(input.item, input.amount);
            }

            // Start processing timer
            float speedMult = machineData.processingSpeed > 0f ? machineData.processingSpeed : 1f;
            _processingDuration = currentRecipe.craftingDuration / speedMult;
            _processingRecipe = currentRecipe;
            _processingTimer = 0f;
            _isProcessing = true;
            _isStalled = false;
            StateChanged?.Invoke();
        }

        public bool HasRequiredInputs(RecipeData recipe)
        {
            if (recipe == null || !recipe.IsValid || _inputInventory == null) return false;
            foreach (var input in recipe.inputs)
            {
                if (input.item == null) continue;
                long required = recipe.TotalRequired(input.item);
                if (required > int.MaxValue || !_inputInventory.HasItem(input.item, (int)required)) return false;
            }
            return true;
        }

        public bool HasOutputSpace(RecipeData recipe)
        {
            if (recipe == null || !recipe.IsValid || _outputInventory == null) return false;
            long total = 0;
            foreach (var output in recipe.outputs) total += output.amount;
            return total <= int.MaxValue && _outputInventory.HasSpace((int)total);
        }

        /// <summary>Resume a paid-for batch without consuming its ingredients again.</summary>
        public void RestoreProcessing(RecipeData recipe, float timer, float duration)
        {
            if (recipe == null || !recipe.IsValid || machineData == null ||
                recipe.requiredMachine != machineData.machineType ||
                float.IsNaN(timer) || float.IsInfinity(timer) ||
                float.IsNaN(duration) || float.IsInfinity(duration) || duration < 0f) return;

            _processingRecipe = recipe;
            _processingDuration = duration;
            _processingTimer = Mathf.Clamp(timer, 0f, duration);
            _isProcessing = true;
            StateChanged?.Invoke();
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
            var completedRecipe = _processingRecipe;
            _isProcessing = false;
            _processingRecipe = null;
            MarkRecipeDirty(); // immediately try the next cycle

            // Produce outputs (always succeeds — factory precision)
            foreach (var output in completedRecipe.outputs)
            {
                if (output.item == null) continue;
                _outputInventory.TryAdd(output.item, output.amount);
            }

            MachineProcessingCompletedEvent.Publish(this, completedRecipe);
        }
    }
}
