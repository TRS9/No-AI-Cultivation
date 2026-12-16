using System;
using System.Collections.Generic;
using CultivationGame.Core;

namespace CultivationGame.Data
{
    /// <summary>
    /// Walks the recipe tree behind a list of products and adds up the machine time each step
    /// needs. This is how the volume rule (GAME_DESIGN 4.2) is measured: the total is what one
    /// machine would take for everything, and the machines needed to finish within a target
    /// window describe a balanced line.
    /// </summary>
    public sealed class ProductionPlan
    {
        /// <summary>Machine-seconds per recipe, already divided by that machine's speed.</summary>
        public readonly Dictionary<RecipeData, double> MachineSeconds = new();
        /// <summary>Raw materials (no machine recipe produces them) the plan consumes.</summary>
        public readonly Dictionary<ItemData, double> RawMaterials = new();

        public double TotalMachineSeconds
        {
            get { double sum = 0; foreach (var s in MachineSeconds.Values) sum += s; return sum; }
        }

        /// <summary>Machines a line needs so that every step finishes within <paramref name="window"/> seconds.</summary>
        public int MachinesFor(double window)
        {
            int count = 0;
            foreach (var s in MachineSeconds.Values) count += (int)Math.Ceiling(s / Math.Max(1d, window));
            return count;
        }

        /// <summary>The single step that takes longest, which sets the pace of a one-of-each line.</summary>
        public double SlowestStepSeconds
        {
            get { double max = 0; foreach (var s in MachineSeconds.Values) max = Math.Max(max, s); return max; }
        }

        /// <param name="recipes">Candidate recipes; alternates and hand-only recipes are skipped.</param>
        /// <param name="machineSpeed">Processing speed per machine type (1 when missing).</param>
        /// <param name="realm">If given, only recipes unlocked at this step are used.</param>
        public static ProductionPlan For(IEnumerable<RecipeIngredient> products, IEnumerable<RecipeData> recipes,
            Func<MachineType, float> machineSpeed = null, RealmDefinition realm = null)
        {
            var producers = new Dictionary<ItemData, RecipeData>();
            foreach (var r in recipes)
            {
                if (r == null || r.isAlternate || r.requiredMachine == MachineType.None || r.outputs == null) continue;
                if (realm != null && r.requiredRealm != null && r.requiredRealm.realmIndex > realm.realmIndex) continue;
                foreach (var o in r.outputs)
                {
                    if (o.item == null || o.amount <= 0) continue;
                    if (!producers.TryGetValue(o.item, out var known) || Tier(r) < Tier(known)) producers[o.item] = r;
                }
            }
            var plan = new ProductionPlan();
            foreach (var p in products) plan.Add(p.item, p.amount, producers, machineSpeed, 0);
            return plan;
        }

        private static int Tier(RecipeData r) => r.requiredRealm != null ? r.requiredRealm.realmIndex : -1;

        private void Add(ItemData item, double amount, Dictionary<ItemData, RecipeData> producers,
            Func<MachineType, float> machineSpeed, int depth)
        {
            if (item == null || amount <= 0) return;
            if (depth > 32 || !producers.TryGetValue(item, out var recipe))
            {
                RawMaterials[item] = RawMaterials.TryGetValue(item, out var have) ? have + amount : amount;
                return;
            }
            // A self-seeding recipe (a field planting one herb to grow four) only nets the difference.
            int perCraft = 0;
            foreach (var o in recipe.outputs) if (o.item == item) perCraft += o.amount;
            if (recipe.inputs != null) foreach (var i in recipe.inputs) if (i.item == item) perCraft -= i.amount;
            if (perCraft <= 0)
            {
                RawMaterials[item] = RawMaterials.TryGetValue(item, out var have) ? have + amount : amount;
                return;
            }
            double crafts = amount / perCraft;
            float speed = machineSpeed != null ? Math.Max(.01f, machineSpeed(recipe.requiredMachine)) : 1f;
            double seconds = crafts * Math.Max(0f, recipe.craftingDuration) / speed;
            MachineSeconds[recipe] = MachineSeconds.TryGetValue(recipe, out var t) ? t + seconds : seconds;
            if (recipe.inputs == null) return;
            foreach (var i in recipe.inputs)
                if (i.item != item) Add(i.item, crafts * i.amount, producers, machineSpeed, depth + 1);
        }
    }
}
