using System.Collections.Generic;
using CultivationGame.Data;

namespace CultivationGame.Simulation.Factory
{
    public static class InventoryArchive
    {
        public static void Write(IItemBuffer buffer, List<InventorySaveEntry> into)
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

        public static void Read(IItemBuffer buffer, List<InventorySaveEntry> entries, System.Func<string, ItemData> resolve)
        {
            if (buffer == null || entries == null || entries.Count == 0) return;

            if (buffer is SlotInventory slots)
            {
                var placed = new List<(int, ItemData, int)>(entries.Count);
                foreach (var entry in entries)
                {
                    var item = resolve(entry.essenceId);
                    if (item != null) placed.Add((entry.slotIndex, item, entry.count));
                }
                slots.LoadSlots(placed);
                return;
            }

            var items = new Dictionary<ItemData, int>();
            foreach (var e in entries)
            {
                var item = resolve(e.essenceId);
                if (item != null) items[item] = e.count;
            }
            buffer.LoadFrom(items);
        }

    }
}
