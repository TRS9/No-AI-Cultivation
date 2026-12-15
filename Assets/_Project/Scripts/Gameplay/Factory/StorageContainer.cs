using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Simulation.Factory;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Factory
{
    /// <summary>
    /// A chest. Holds a grid of slots the player opens and sorts by hand, each slot a
    /// stack of one item type, and accepts any mix of items.
    ///
    /// Its slots are the whole container: pipes push into and pull out of the same
    /// storage the player sees, so there is no hidden buffer that could hold items the
    /// chest screen does not show. A <see cref="ItemBarrel"/> is the opposite trade —
    /// one deep flat buffer for plumbing.
    /// </summary>
    public class StorageContainer : MonoBehaviour, IInteractable, IMachineConnectable, IMachineDataReceiver, IInteractPrompt
    {
        public string InteractPrompt =>
            $"{(machineData != null ? machineData.machineName : "Storage")} — {StoredCount} items ({UsedSlots}/{SlotCount} slots)";

        [Header("Machine Configuration")]
        [SerializeField] private MachineData machineData;

        [Header("Storage Settings")]
        [SerializeField]
        [Min(1)]
        [Tooltip("How many stacks the container holds. Each slot takes one item type, up to that item's stack size.")]
        private int slotCount = 30;

        private SlotInventory _slots;

        // --- Public API ---
        public MachineData MachineData => machineData;

        // Pipes deliver into and draw from the same slots the player sees.
        public IItemBuffer InputInventory => _slots;
        public IItemBuffer OutputInventory => _slots;

        /// <summary>The chest itself, for the storage screen and save/load.</summary>
        public SlotInventory Slots => _slots;

        public int SlotCount => _slots != null ? _slots.SlotCount : slotCount;
        public int StoredCount => _slots != null ? _slots.TotalCount() : 0;

        public int UsedSlots
        {
            get
            {
                if (_slots == null) return 0;
                int used = 0;
                for (int i = 0; i < _slots.SlotCount; i++)
                    if (!_slots.GetSlot(i).IsEmpty) used++;
                return used;
            }
        }

        private void Awake()
        {
            _slots = new SlotInventory(slotCount);
        }

        public void SetMachineData(MachineData data)
        {
            machineData = data;
        }

        public void Interact(GameObject user)
        {
            MachineInteractedEvent.Publish(this);
        }

        /// <summary>A chest takes anything; the filter belongs to the barrel.</summary>
        public bool AcceptsItem(ItemData item) => item != null;
    }
}
