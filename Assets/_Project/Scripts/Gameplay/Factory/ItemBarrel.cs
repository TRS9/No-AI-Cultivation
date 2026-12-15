using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;

namespace CultivationGame.Systems
{
    /// <summary>
    /// A bulk barrel for one kind of item: a deep, flat buffer between production
    /// steps. Pipes deliver into a landing buffer that empties into the barrel, and
    /// pipes pull back out of it.
    ///
    /// Where a <see cref="StorageContainer"/> is a chest the player sorts by hand,
    /// this is plumbing — no slots, no screen, just throughput and a filter.
    /// </summary>
    public class ItemBarrel : MonoBehaviour, IFactoryNode, IInteractable, IMachineConnectable, IMachineDataReceiver, IInteractPrompt
    {
        public string InteractPrompt =>
            $"{(machineData != null ? machineData.machineName : "Barrel")} — {StoredCount}/{capacity} items";

        [Header("Machine Configuration")]
        [SerializeField] private MachineData machineData;

        [Header("Barrel Settings")]
        [SerializeField] [Tooltip("How many items the barrel itself holds.")] private int capacity = 500;
        [SerializeField] [Tooltip("Landing buffer incoming pipes deliver into. It empties into the barrel, and only backs up once the barrel is full.")]
        private int inputBufferCapacity = 50;

        [Header("Filter (optional)")]
        [Tooltip("If set, only these items are accepted. Leave empty for any item.")]
        [SerializeField] private ItemData[] acceptedItems;

        private MachineInventory _inputInventory;
        private MachineInventory _store;
        private bool _drainPending;

        // --- Public API ---
        public MachineData MachineData => machineData;
        public IItemBuffer InputInventory => _inputInventory;
        public IItemBuffer OutputInventory => _store;
        public int Capacity => capacity;
        public int StoredCount => _store != null ? _store.TotalCount() : 0;

        private void Awake()
        {
            _inputInventory = new MachineInventory(inputBufferCapacity);
            _store = new MachineInventory(capacity);

            // Deliveries obviously need draining; so does the store making room again,
            // otherwise a buffer that backed up against a full barrel would sit there
            // until the next delivery happened to poke it.
            _inputInventory.OnChanged += MarkDrainPending;
            _store.OnChanged += MarkDrainPending;
        }

        private void MarkDrainPending() => _drainPending = true;

        public ItemData[] AcceptedItems => acceptedItems;
        private void OnEnable() => FactoryTicker.Register(this);
        private void OnDisable() => FactoryTicker.Unregister(this);
        public void FactoryTick(float delta)
        {
            if (!_drainPending) return;
            _drainPending = false;
            Drain();
        }

        /// <summary>
        /// Moves whatever currently fits from the landing buffer into the barrel.
        /// Anything that does not fit stays put and back-pressures the pipes feeding it.
        /// </summary>
        private void Drain()
        {
            if (_inputInventory.TotalCount() == 0 || !_store.HasSpace()) return;

            foreach (var entry in _inputInventory.GetSnapshot())
            {
                int accepted = _store.TryAdd(entry.Key, entry.Value);
                if (accepted > 0) _inputInventory.TryRemove(entry.Key, accepted);
                if (!_store.HasSpace()) return;
            }
        }

        public void SetMachineData(MachineData data)
        {
            machineData = data;
        }

        public void Interact(GameObject user)
        {
            MachineInteractedEvent.Publish(this);
        }

        /// <summary>Check if this barrel accepts a given item (respects filter).</summary>
        public bool AcceptsItem(ItemData item)
        {
            if (acceptedItems == null || acceptedItems.Length == 0) return true;
            foreach (var accepted in acceptedItems)
                if (accepted == item) return true;
            return false;
        }
    }
}
