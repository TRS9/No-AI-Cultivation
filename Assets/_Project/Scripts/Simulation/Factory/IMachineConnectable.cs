using System;
using System.Collections.Generic;
using CultivationGame.Data;

namespace CultivationGame.Simulation.Factory
{
    /// <summary>
    /// An item buffer a pipe can move items through. Implemented by the flat
    /// <see cref="MachineInventory"/> that machines use and by the slotted
    /// <see cref="SlotInventory"/> behind a storage container, so transport,
    /// save/load and the inspect UI work the same against either.
    /// </summary>
    public interface IItemBuffer
    {
        event Action OnChanged;

        /// <summary>Total items across the whole buffer.</summary>
        int TotalCount();

        /// <summary>Room for <paramref name="amount"/> more items of any kind.</summary>
        bool HasSpace(int amount = 1);

        /// <summary>
        /// Room for this specific item. Distinct from <see cref="HasSpace"/> because a
        /// slotted container can be out of free slots yet still take more of an item it
        /// already holds a partial stack of.
        /// </summary>
        bool HasSpaceFor(ItemData item, int amount = 1);

        bool HasItem(ItemData item, int amount = 1);
        int TryAdd(ItemData item, int amount = 1);
        int TryRemove(ItemData item, int amount = 1);

        /// <summary>Totals per item type. Safe to iterate while mutating the buffer.</summary>
        Dictionary<ItemData, int> GetSnapshot();

        /// <summary>
        /// Flat ceiling on total items, or 0 when there isn't one. A slotted buffer
        /// reports 0: its limit is shaped by slots and stack sizes, so no single number
        /// describes it, and callers render "×5" instead of a misleading "5/30".
        /// </summary>
        int MaxCapacity { get; }

        IReadOnlyDictionary<ItemData, int> Items { get; }
        void LoadFrom(Dictionary<ItemData, int> data);
        void Clear();
    }

    /// <summary>
    /// Common interface for anything a Spirit Pipe can connect to:
    /// BaseMachine, StorageContainer, ResourceExtractor, etc.
    /// InputInventory may be null for output-only machines (e.g. ResourceExtractor).
    /// OutputInventory may be null for input-only machines (future use).
    /// </summary>
    public interface IMachineConnectable
    {
        IItemBuffer InputInventory { get; }
        IItemBuffer OutputInventory { get; }
        MachineData MachineData { get; }
    }

    /// <summary>
    /// Anything a placed prefab can carry that needs its MachineData handed to it.
    /// Implemented by every machine component including SpiritPipe, which is not
    /// itself connectable. Lets placement and save/load wire a prefab without
    /// knowing the component list — adding a machine type no longer means
    /// remembering to extend a dispatch chain.
    /// </summary>
    public interface IMachineDataReceiver
    {
        void SetMachineData(MachineData data);
    }
}
