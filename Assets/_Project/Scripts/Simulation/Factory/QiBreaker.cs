namespace CultivationGame.Simulation.Factory
{
    /// <summary>
    /// The factory's fuse. When the player's Qi pool runs dry the whole factory trips off,
    /// and it only closes again once the pool has refilled to <see cref="RestartFraction"/>
    /// of its maximum. Without that gap a factory drawing more than regeneration would
    /// flicker on and off every tick, as it did when power returned at the first sliver of Qi.
    ///
    /// Shared by the live Qi network and background production, so a site behaves the same
    /// whether or not the player is standing in it.
    /// </summary>
    public sealed class QiBreaker
    {
        public const double RestartFraction = 0.25;

        public bool Tripped { get; private set; }

        /// <summary>Updates the state from the pool. Returns true when it changed.</summary>
        public bool Update(double current, double max)
        {
            bool before = Tripped;
            if (!Tripped && current <= 0) Tripped = true;
            else if (Tripped && max > 0 && current >= max * RestartFraction) Tripped = false;
            return before != Tripped;
        }

        public void Restore(bool tripped) => Tripped = tripped;
    }
}
