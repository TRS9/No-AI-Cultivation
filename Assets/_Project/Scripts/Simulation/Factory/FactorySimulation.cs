using System;
using CultivationGame.Data;

namespace CultivationGame.Simulation.Factory
{
    /// <summary>One integral clock for processing, extraction and transport. One second is ten ticks.</summary>
    public sealed class FactorySimulation
    {
        public const double Step = .1;
        public long Ticks { get; private set; }
        private double _fraction;
        public double Remainder => _fraction;

        public void Advance(double seconds, Action tick)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0)
                throw new ArgumentOutOfRangeException(nameof(seconds));
            _fraction += seconds;
            long count = checked((long)Math.Floor((_fraction + 1e-10) / Step));
            _fraction = Math.Max(0, _fraction - count * Step);
            for (long i = 0; i < count; i++)
            {
                tick();
                Ticks++;
            }
        }
    }

    public enum MachineState { Idle, Starved, Processing, OutputBlocked, Unpowered, Disabled }

    public sealed class MachineModel
    {
        public double Progress { get; private set; }
        public double Duration { get; private set; }
        public MachineState State { get; private set; }
        public bool Running { get; private set; }
        public bool Ready => Running && Progress + 1e-7 >= Duration;

        public void Begin(double duration, double elapsed = 0)
        {
            Duration = Math.Max(0, duration);
            Progress = Math.Clamp(elapsed, 0, Duration);
            Running = true;
            State = MachineState.Processing;
        }

        public void Advance(double elapsed, bool standby, bool powered, bool canUnload)
        {
            if (standby) { State = MachineState.Disabled; return; }
            if (Ready && !canUnload) { State = MachineState.OutputBlocked; return; }
            if (!powered) { State = MachineState.Unpowered; return; }
            if (!Running) { State = MachineState.Idle; return; }
            Progress = Math.Min(Duration, Progress + elapsed);
            State = Ready && !canUnload ? MachineState.OutputBlocked : MachineState.Processing;
        }

        public void Finish()
        {
            Running = false;
            State = MachineState.Idle;
        }

        public void AwaitInput() => State = MachineState.Starved;
    }

    public static class RecipeExecutor
    {
        public static double Duration(RecipeData recipe, float speed)
            => recipe.craftingDuration / (speed > 0 ? speed : 1);

        public static bool HasIngredients(RecipeData recipe, IItemBuffer input)
        {
            if (!recipe || !recipe.IsValid || input == null) return false;
            foreach (var row in recipe.inputs)
            {
                long n = recipe.TotalRequired(row.item);
                if (n > int.MaxValue || !input.HasItem(row.item, (int)n)) return false;
            }
            return true;
        }

        public static bool CanUnload(RecipeData recipe, IItemBuffer output)
        {
            if (!recipe || !recipe.IsValid || output == null) return false;
            long n = 0;
            foreach (var row in recipe.outputs) n += row.amount;
            return n <= int.MaxValue && output.HasSpace((int)n);
        }
    }

    public sealed class TransportModel
    {
        private double _elapsed;
        public double Elapsed
        {
            get => _elapsed;
            set => _elapsed = double.IsFinite(value) && value >= 0 ? value : 0;
        }
        public bool Due(double dt, double interval)
        {
            _elapsed += dt;
            if (_elapsed + 1e-7 < interval) return false;
            _elapsed = Math.Max(0, _elapsed - Math.Max(interval, FactorySimulation.Step));
            return true;
        }

        public static int Transfer(IItemBuffer from, IItemBuffer to, ItemData item, int requested)
        {
            if (from == null || to == null || ReferenceEquals(from, to) || !item || requested < 1) return 0;
            int removed = from.TryRemove(item, requested);
            if (removed <= 0) return 0;
            int accepted = to.TryAdd(item, removed);
            if (accepted < removed) from.TryAdd(item, removed - accepted);
            return accepted;
        }
    }
}
