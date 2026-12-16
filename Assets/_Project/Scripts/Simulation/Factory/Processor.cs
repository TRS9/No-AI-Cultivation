using System;
using CultivationGame.Data;

namespace CultivationGame.Simulation.Factory
{
    /// <summary>Owns paid batches and both buffers, with no scene or clock dependencies.</summary>
    public sealed class Processor
    {
        public readonly MachineModel Batch = new();
        public readonly IItemBuffer Input, Output;
        public MachineData Definition { get; set; }
        public RecipeData Recipe { get; set; }
        public RecipeData Paid { get; private set; }
        public bool Standby { get; set; }

        public Processor(MachineData machine, RecipeData recipe, IItemBuffer input, IItemBuffer output)
        {
            Definition = machine;
            Recipe = recipe;
            Input = input;
            Output = output;
        }

        public bool TryStart(bool powered, bool unlocked)
        {
            if (Batch.Running || Standby || !powered || !unlocked || !Definition || !Recipe || !Recipe.IsValid ||
                Recipe.requiredMachine != Definition.machineType) return false;
            if (!RecipeExecutor.HasIngredients(Recipe, Input)) { Batch.AwaitInput(); return false; }
            if (!RecipeExecutor.CanUnload(Recipe, Output)) return false;
            var selected = Recipe;
            foreach (var row in selected.inputs) Input.TryRemove(row.item, row.amount);
            Paid = selected;
            Batch.Begin(RecipeExecutor.Duration(selected, Definition.processingSpeed));
            return true;
        }

        public bool Restore(RecipeData recipe, double elapsed, double duration)
        {
            if (!recipe || !recipe.IsValid || !Definition || recipe.requiredMachine != Definition.machineType ||
                !double.IsFinite(elapsed) || !double.IsFinite(duration) || duration < 0) return false;
            Paid = recipe;
            Batch.Begin(duration, elapsed);
            return true;
        }

        public double WorkWithinBudget(double dt, bool powered, double available)
        {
            if (!Definition) return 0;
            double rate = Definition.QiDraw(Paid != null ? Paid : Recipe);
            if (rate == 0) { Work(dt, powered); return 0; }
            double seconds = Math.Min(dt, Math.Max(0, available) / rate);
            return Work(seconds, powered && seconds > 0) * rate;
        }

        public double Work(double dt, bool powered)
        {
            double before = Batch.Progress;
            Batch.Advance(dt, Standby, powered, !Batch.Ready || RecipeExecutor.CanUnload(Paid, Output));
            return Math.Max(0, Batch.Progress - before);
        }

        public RecipeData Complete()
        {
            if (!Paid || !RecipeExecutor.CanUnload(Paid, Output)) return null;
            var completed = Paid;
            Batch.Finish();
            Paid = null;
            foreach (var row in completed.outputs) Output.TryAdd(row.item, row.amount);
            return completed;
        }

        public bool CanReceiveAutomatically(ItemData item)
        {
            if (Recipe == null || Recipe.TotalRequired(item) <= 0 ||
                Input == null || !Input.HasSpaceFor(item)) return false;
            if (Input.MaxCapacity <= 0) return true;
            long reserved = 0;
            var inputs = Recipe.inputs;
            for (int i = 0; i < inputs.Count; i++)
            {
                var other = inputs[i].item;
                if (other == null || other == item) continue;
                bool duplicate = false;
                for (int j = 0; j < i; j++)
                    if (inputs[j].item == other) { duplicate = true; break; }
                if (duplicate) continue;
                Input.Items.TryGetValue(other, out int stored);
                reserved += System.Math.Max(0, Recipe.TotalRequired(other) - stored);
            }
            return (long)Input.TotalCount() + 1 + reserved <= Input.MaxCapacity;
        }

    }
}
