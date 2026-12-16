using System;
using System.Collections.Generic;
using CultivationGame.Data;

namespace CultivationGame.Simulation.Factory
{
    /// <summary>
    /// An output that never holds anything. Given to input-only machines such as the medicine
    /// bath so a pipe laid out of them simply finds nothing to carry.
    /// </summary>
    public sealed class SealedBuffer : IItemBuffer
    {
        private static readonly Dictionary<ItemData, int> Empty = new();
        public event Action OnChanged { add { } remove { } }
        public int TotalCount() => 0;
        public bool HasSpace(int amount = 1) => amount <= 0;
        public bool HasSpaceFor(ItemData item, int amount = 1) => false;
        public bool HasItem(ItemData item, int amount = 1) => false;
        public int TryAdd(ItemData item, int amount = 1) => 0;
        public int TryRemove(ItemData item, int amount = 1) => 0;
        public Dictionary<ItemData, int> GetSnapshot() => new();
        public int MaxCapacity => 0;
        public IReadOnlyDictionary<ItemData, int> Items => Empty;
        public void LoadFrom(Dictionary<ItemData, int> data) { }
        public void Clear() { }
    }
}
