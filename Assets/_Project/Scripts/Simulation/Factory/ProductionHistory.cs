using System.Collections.Generic;
using CultivationGame.Data;

namespace CultivationGame.Simulation.Factory
{
    /// <summary>Completed production only. Simulation time excludes time spent paused.</summary>
    public sealed class ProductionHistory
    {
        readonly Queue<(float time, ItemData item, int count)> recent = new();
        readonly Dictionary<ItemData, long> totals = new();
        public IReadOnlyDictionary<ItemData, long> Totals => totals;

        public void Record(float now, RecipeData recipe)
        {
            Expire(now);
            if (!recipe || recipe.outputs == null) return;
            foreach (var output in recipe.outputs)
            {
                if (!output.item || output.amount <= 0) continue;
                totals.TryGetValue(output.item, out long previous);
                totals[output.item] = previous + output.amount;
                recent.Enqueue((now, output.item, output.amount));
            }
        }

        public void Expire(float now)
        {
            while (recent.Count > 0 && recent.Peek().time <= now - 60)
            {
                var old = recent.Dequeue();
                long count = totals[old.item] - old.count;
                if (count == 0) totals.Remove(old.item);
                else totals[old.item] = count;
            }
        }

        public void Clear()
        {
            totals.Clear();
            recent.Clear();
        }
    }
}
