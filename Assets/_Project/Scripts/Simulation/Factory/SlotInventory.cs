using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using UnityEngine;
using CultivationGame.Data;

namespace CultivationGame.Simulation.Factory
{
    /// <summary>One slot of a <see cref="SlotInventory"/>: an item and how many of it.</summary>
    public struct ItemSlot
    {
        public ItemData Item;
        public int Count;

        public bool IsEmpty => Item == null || Count <= 0;
        public int Capacity => Item != null ? Item.StackSize : 0;
        public int FreeSpace => Item != null ? Mathf.Max(0, Item.StackSize - Count) : 0;
    }

    /// <summary>
    /// A chest: a fixed grid of slots, each holding a stack of one item type up to that
    /// item's <see cref="ItemData.StackSize"/>. Unlike the flat <see cref="MachineInventory"/>
    /// its capacity is shaped, so it can be out of free slots while still accepting more
    /// of something it already stocks — and the player sees where each stack sits.
    ///
    /// Per-item totals are mirrored into a dictionary so lookups and the transport
    /// interface stay O(1) rather than scanning every slot.
    /// </summary>
    public class SlotInventory : IItemBuffer
    {
        private readonly ItemSlot[] _slots;
        private readonly Dictionary<ItemData, int> _totals = new();
        private ReadOnlyDictionary<ItemData, int> _readOnlyTotals;
        private int _totalCount;

        public event Action OnChanged;

        public SlotInventory(int slotCount)
        {
            _slots = new ItemSlot[Mathf.Max(1, slotCount)];
        }

        public int SlotCount => _slots.Length;
        public ItemSlot GetSlot(int index) => index >= 0 && index < _slots.Length ? _slots[index] : default;

        /// <summary>
        /// Always 0: a chest's limit is slots × per-item stack size, so there is no one
        /// number to compare a total against. Use <see cref="SlotCount"/> instead.
        /// </summary>
        public int MaxCapacity => 0;

        public IReadOnlyDictionary<ItemData, int> Items =>
            _readOnlyTotals ??= new ReadOnlyDictionary<ItemData, int>(_totals);

        public int TotalCount() => _totalCount;

        public bool HasItem(ItemData item, int amount = 1)
            => item != null && _totals.TryGetValue(item, out int count) && count >= amount;

        /// <summary>True when any slot is free — the only answer possible without an item.</summary>
        public bool HasSpace(int amount = 1)
        {
            if (amount <= 0) return true;
            foreach (var slot in _slots)
                if (slot.IsEmpty) return true;
            return false;
        }

        public bool HasSpaceFor(ItemData item, int amount = 1)
        {
            if (item == null || amount <= 0) return item != null;
            long room = 0;
            for (int i = 0; i < _slots.Length && room < amount; i++)
            {
                if (_slots[i].IsEmpty) room += item.StackSize;
                else if (_slots[i].Item == item) room += _slots[i].FreeSpace;
            }
            return room >= amount;
        }

        /// <summary>
        /// Tops up existing stacks before opening a new slot, so a chest does not
        /// fragment into many part-filled stacks of the same item.
        /// </summary>
        public int TryAdd(ItemData item, int amount = 1)
        {
            if (item == null || amount <= 0) return 0;
            int remaining = amount;

            for (int i = 0; i < _slots.Length && remaining > 0; i++)
            {
                if (_slots[i].IsEmpty || _slots[i].Item != item) continue;
                int room = _slots[i].FreeSpace;
                if (room <= 0) continue;
                int moved = Mathf.Min(room, remaining);
                _slots[i].Count += moved;
                remaining -= moved;
            }

            for (int i = 0; i < _slots.Length && remaining > 0; i++)
            {
                if (!_slots[i].IsEmpty) continue;
                int moved = Mathf.Min(item.StackSize, remaining);
                _slots[i].Item = item;
                _slots[i].Count = moved;
                remaining -= moved;
            }

            int added = amount - remaining;
            if (added > 0) { Track(item, added); OnChanged?.Invoke(); }
            return added;
        }

        /// <summary>Drains the least-full stacks first, so partial stacks get consolidated away.</summary>
        public int TryRemove(ItemData item, int amount = 1)
        {
            if (item == null || amount <= 0) return 0;
            int remaining = amount;

            for (int i = _slots.Length - 1; i >= 0 && remaining > 0; i--)
            {
                if (_slots[i].IsEmpty || _slots[i].Item != item) continue;
                int taken = Mathf.Min(_slots[i].Count, remaining);
                _slots[i].Count -= taken;
                if (_slots[i].Count <= 0) _slots[i] = default;
                remaining -= taken;
            }

            int removed = amount - remaining;
            if (removed > 0) { Track(item, -removed); OnChanged?.Invoke(); }
            return removed;
        }

        /// <summary>Empties one slot, for a player clicking a specific stack.</summary>
        public int RemoveFromSlot(int index, int amount)
        {
            if (index < 0 || index >= _slots.Length || _slots[index].IsEmpty || amount <= 0) return 0;
            var item = _slots[index].Item;
            int taken = Mathf.Min(_slots[index].Count, amount);
            _slots[index].Count -= taken;
            if (_slots[index].Count <= 0) _slots[index] = default;
            Track(item, -taken);
            OnChanged?.Invoke();
            return taken;
        }

        public Dictionary<ItemData, int> GetSnapshot() => new(_totals);

        /// <summary>
        /// Merges partial stacks and packs everything to the front, leaving the free slots
        /// contiguous at the end. Hand-sorting a chest that pipes have been dribbling into
        /// is otherwise the least pleasant thing in the game.
        /// </summary>
        public void Consolidate()
        {
            // Rebuild from totals: TryAdd already fills partial stacks before opening new
            // ones, so replaying the contents into a cleared grid is the whole sort.
            var contents = _totals
                .Where(kv => kv.Key != null && kv.Value > 0)
                .OrderByDescending(kv => kv.Value)
                .ThenBy(kv => kv.Key.DisplayName)
                .ToList();

            Array.Clear(_slots, 0, _slots.Length);
            _totals.Clear();
            _totalCount = 0;
            foreach (var entry in contents) TryAdd(entry.Key, entry.Value);
            OnChanged?.Invoke();
        }

        public void Clear()
        {
            Array.Clear(_slots, 0, _slots.Length);
            _totals.Clear();
            _totalCount = 0;
            OnChanged?.Invoke();
        }

        /// <summary>Refills from per-item totals when no slot placement is known.</summary>
        public void LoadFrom(Dictionary<ItemData, int> data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            Array.Clear(_slots, 0, _slots.Length);
            _totals.Clear();
            _totalCount = 0;
            foreach (var entry in data)
                if (entry.Key != null && entry.Value > 0) TryAdd(entry.Key, entry.Value);
            OnChanged?.Invoke();
        }

        /// <summary>Restores exact slot placement, so a chest looks untouched after loading.</summary>
        public void LoadSlots(IEnumerable<(int index, ItemData item, int count)> entries)
        {
            if (entries == null) throw new ArgumentNullException(nameof(entries));
            Array.Clear(_slots, 0, _slots.Length);
            _totals.Clear();
            _totalCount = 0;

            foreach (var (index, item, count) in entries)
            {
                if (item == null || count <= 0) continue;
                if (index < 0 || index >= _slots.Length || !_slots[index].IsEmpty)
                {
                    // A slot count that shrank since the save, or a duplicate index:
                    // keep the items rather than dropping them on the floor.
                    TryAdd(item, count);
                    continue;
                }
                int placed = Mathf.Min(count, item.StackSize);
                _slots[index].Item = item;
                _slots[index].Count = placed;
                Track(item, placed);
                if (placed < count) TryAdd(item, count - placed);
            }
            OnChanged?.Invoke();
        }

        private void Track(ItemData item, int delta)
        {
            _totals.TryGetValue(item, out int current);
            int next = current + delta;
            if (next > 0) _totals[item] = next;
            else _totals.Remove(item);
            _totalCount += delta;
        }
    }
}
