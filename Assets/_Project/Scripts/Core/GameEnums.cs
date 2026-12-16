namespace CultivationGame.Core
{
    public enum BiomeType
    {
        DeepVoid,
        StarSea,
        BarrenWastes,
        NebulaBeach,
        Plains,
        StoneMountain,
        SpiritForest,
        CelestialPeak
    }

    public enum MachineType
    {
        None,
        Furnace,
        Crusher,
        Mixer,
        Distiller,
        Condenser,
        PillPress,
        Storage,
        SpiritPipe,
        ResourceExtractor,
        Splitter,
        Merger,
        QiConduit,
        // Append only. These are serialized by ordinal in every MachineData asset, so
        // inserting above would silently repoint existing assets at the wrong machine.
        ItemBarrel,
        // The major-realm breakthrough: filled by pipe like the Space Elevator, then stepped into.
        MedicineBath,
        // Farming from Foundation: plants a seed herb with fertiliser and returns several.
        SpiritField
    }

    /// <summary>How an enemy fights. Append only — serialized on EnemyData assets.</summary>
    public enum EnemyArchetype
    {
        Melee,
        Ranged
    }

    public enum EnemyState
    {
        Idle,
        Patrol,
        Chase,
        Attack,
        Return,
        Dead
    }

    public enum NotificationKind
    {
        Info,
        Warning,
        Success
    }

    /// <summary>Why a machine cannot be placed at the current ghost position.</summary>
    public enum PlacementBlock {
        None,
        NoTerrain,
        Occupied,
        Obstructed,
        TooSteep,
        TooFar,
        TooClose,
        MissingResources,
        RealmTooLow,
        NoVein,     // extractor without an ore vein in reach
        TooLong,    // pipe run longer than allowed
        Warning,    // buildable, but the machine will have no Qi there
        NoBuildZone // minor realms are crash sites: nothing can be built there
    }
}
