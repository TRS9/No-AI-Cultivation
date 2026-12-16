namespace CultivationGame.Core
{
    /// <summary>Fixed project indices. Trigger-only interaction volumes are excluded by ground queries.</summary>
    public static class PhysicsLayers
    {
        public const int Water = 4;
        public const int Terrain = 6;
        public const int Interactable = 7;
        public const int Machine = 8;
        public const int Enemy = 9;
        public const int Player = 10;
        public const int Environment = 11;
        public const int Pickup = 12;
        public const int Projectile = 13;

        // Some authored harvest nodes still share the interaction layer with a solid base.
        public const int WalkableMask = 1 | (1 << Terrain) | (1 << Machine) | (1 << Environment) | (1 << Interactable);
        public const int InteractionMask = (1 << Interactable) | (1 << Pickup) | (1 << Machine);
    }
}
