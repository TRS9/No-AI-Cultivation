using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Simulation.Factory;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Building
{
    internal sealed class BuildCostService
    {
        private readonly BuildModeController build;
        internal BuildCostService(BuildModeController build) => this.build = build;

        private readonly StringBuilder _sb = new StringBuilder();
        private readonly HashSet<ItemData> _costItemsSeen = new();
        /// <summary>Human-readable list of missing build resources, or null when affordable.</summary>
        public string DescribeMissingResources(MachineData machine, int units = 1)
        {
            if (machine.buildCost == null || machine.buildCost.Length == 0) return null;
            if (build.playerInventory == null) build.ResolvePlayer();
            if (build.playerInventory == null) return "an inventory";
            units = Mathf.Max(1, units);

            _sb.Clear();
            _costItemsSeen.Clear();
            foreach (var cost in machine.buildCost)
            {
                if (cost.item == null || !_costItemsSeen.Add(cost.item)) continue;
                long total = 0;
                foreach (var other in machine.buildCost)
                    if (other.item == cost.item) total += (long)other.amount * units;
                int have = 0;
                build.playerInventory.GetItems().TryGetValue(cost.item, out have);
                if (total > int.MaxValue || have < total)
                {
                    if (_sb.Length > 0) _sb.Append(", ");
                    _sb.Append(total).Append(' ').Append(cost.item.DisplayName).Append(" (have ").Append(have).Append(')');
                }
            }
            return _sb.Length > 0 ? _sb.ToString() : null;
        }

        /// <summary>"2 Iron Ore" style cost text, scaled by <paramref name="units"/>.</summary>
        public static string CostText(MachineData machine, int units = 1)
        {
            if (machine == null || machine.buildCost == null || machine.buildCost.Length == 0) return "free";
            units = Mathf.Max(1, units);
            var parts = new List<string>();
            foreach (var cost in machine.buildCost)
                if (cost.item != null) parts.Add($"{cost.amount * units} {cost.item.DisplayName}");
            return parts.Count == 0 ? "free" : string.Join(", ", parts);
        }

        internal void DeductBuildResources(MachineData machine, int units = 1)
        {
            if (machine.buildCost == null || build.playerInventory == null) return;
            units = Mathf.Max(1, units);

            foreach (var cost in machine.buildCost)
            {
                if (cost.item == null) continue;
                build.playerInventory.RemoveItem(cost.item, cost.amount * units);
            }
        }

        internal void RefundBuildResources(MachineData machine, int units = 1)
        {
            if (machine.buildCost == null || build.playerInventory == null || build.dismantleRefund <= 0f) return;
            units = Mathf.Max(1, units);
            foreach (var cost in machine.buildCost)
            {
                if (cost.item == null) continue;
                int amount = Mathf.FloorToInt(cost.amount * units * build.dismantleRefund);
                if (amount > 0) build.playerInventory.AddItem(cost.item, amount);
            }
        }

        internal void ReturnStoredItems(IMachineConnectable connectable)
        {
            if (build.playerInventory == null) return;
            Return(connectable.InputInventory);
            if (!ReferenceEquals(connectable.InputInventory, connectable.OutputInventory))
                Return(connectable.OutputInventory);

            void Return(IItemBuffer inv)
            {
                if (inv == null) return;
                foreach (var kv in inv.GetSnapshot())
                {
                    int removed = inv.TryRemove(kv.Key, kv.Value);
                    if (removed > 0) build.playerInventory.AddItem(kv.Key, removed);
                }
            }
        }
    }
}
