using System;

namespace CultivationGame.Simulation.Factory
{
    /// <summary>A final partial load needs only the space it actually consumes.</summary>
    public static class ExtractionModel
    {
        public static int Available(int requested, bool unlimited, int remaining) =>
            Math.Max(0, unlimited ? requested : Math.Min(requested, remaining));
    }
}
