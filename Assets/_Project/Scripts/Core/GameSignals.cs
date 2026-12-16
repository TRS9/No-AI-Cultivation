using UnityEngine;

namespace CultivationGame.Core
{
    public readonly struct QiChangedEvent : IGameEvent
    {
        public double Current { get; }
        public double Max { get; }

        public QiChangedEvent(double current, double max)
        {
            Current = current;
            Max = max;
        }

        public static void Publish(double current, double max) =>
            EventBus<QiChangedEvent>.Raise(new QiChangedEvent(current, max));
    }

    /// <summary>Maximum Qi moved, or the next goal did (the next sub-stage threshold or the realm's ceiling).</summary>
    public readonly struct MaxQiChangedEvent : IGameEvent
    {
        public double Max { get; }
        /// <summary>The next sub-stage threshold, or the major realm's ceiling on its last step.</summary>
        public double Target { get; }
        /// <summary>True when the target is the ceiling: only the medicine bath goes further.</summary>
        public bool AtCeilingStep { get; }

        public MaxQiChangedEvent(double max, double target, bool atCeilingStep)
        {
            Max = max;
            Target = target;
            AtCeilingStep = atCeilingStep;
        }

        public static void Publish(double max, double target, bool atCeilingStep) =>
            EventBus<MaxQiChangedEvent>.Raise(new MaxQiChangedEvent(max, target, atCeilingStep));
    }

    /// <summary>The factory's fuse tripped (pool empty) or closed again (refilled to the restart share).</summary>
    public readonly struct QiBreakerChangedEvent : IGameEvent
    {
        public bool Tripped { get; }
        public QiBreakerChangedEvent(bool tripped) => Tripped = tripped;
        public static void Publish(bool tripped) =>
            EventBus<QiBreakerChangedEvent>.Raise(new QiBreakerChangedEvent(tripped));
    }

    public readonly struct AddQiEvent : IGameEvent
    {
        public double Amount { get; }

        public AddQiEvent(double amount)
        {
            Amount = amount;
        }

        public static void Publish(double amount) =>
            EventBus<AddQiEvent>.Raise(new AddQiEvent(amount));
    }

    public readonly struct RealmBreakthroughEvent : IGameEvent
    {
        public bool Success { get; }
        public string RealmName { get; }
        /// <summary>A new major realm through the medicine bath, rather than a sub-stage reached by pills.</summary>
        public bool Major { get; }

        public RealmBreakthroughEvent(bool success, string realmName, bool major = true)
        {
            Success = success;
            RealmName = realmName;
            Major = major;
        }

        public static void Publish(bool success, string realmName, bool major = true) =>
            EventBus<RealmBreakthroughEvent>.Raise(new RealmBreakthroughEvent(success, realmName, major));
    }

    public readonly struct AfterRealmBreakthroughEvent : IGameEvent
    {
        public static void Publish() =>
            EventBus<AfterRealmBreakthroughEvent>.Raise(new AfterRealmBreakthroughEvent());
    }

    public readonly struct MeditationToggledEvent : IGameEvent
    {
        public bool IsMeditating { get; }

        public MeditationToggledEvent(bool isMeditating)
        {
            IsMeditating = isMeditating;
        }

        public static void Publish(bool isMeditating) =>
            EventBus<MeditationToggledEvent>.Raise(new MeditationToggledEvent(isMeditating));
    }

    public readonly struct RealmChangedEvent : IGameEvent
    {
        public string RealmName { get; }
        public string SubStage { get; }

        public RealmChangedEvent(string realmName, string subStage)
        {
            RealmName = realmName;
            SubStage = subStage;
        }

        public static void Publish(string realmName, string subStage) =>
            EventBus<RealmChangedEvent>.Raise(new RealmChangedEvent(realmName, subStage));
    }

    public readonly struct StaminaChangedEvent : IGameEvent
    {
        public float Current { get; }
        public float Max { get; }

        public StaminaChangedEvent(float current, float max)
        {
            Current = current;
            Max = max;
        }

        public static void Publish(float current, float max) =>
            EventBus<StaminaChangedEvent>.Raise(new StaminaChangedEvent(current, max));
    }

    public readonly struct InventoryChangedEvent : IGameEvent
    {
        public static void Publish() =>
            EventBus<InventoryChangedEvent>.Raise(new InventoryChangedEvent());
    }

    public readonly struct MeditationBonusAppliedEvent : IGameEvent
    {
        public float Multiplier { get; }

        public MeditationBonusAppliedEvent(float multiplier)
        {
            Multiplier = multiplier;
        }

        public static void Publish(float multiplier) =>
            EventBus<MeditationBonusAppliedEvent>.Raise(new MeditationBonusAppliedEvent(multiplier));
    }

    public readonly struct CraftingStationInteractedEvent : IGameEvent
    {
        public static void Publish() =>
            EventBus<CraftingStationInteractedEvent>.Raise(new CraftingStationInteractedEvent());
    }

    public readonly struct InteractPromptChangedEvent : IGameEvent
    {
        public bool Visible { get; }

        public InteractPromptChangedEvent(bool visible)
        {
            Visible = visible;
        }

        public static void Publish(bool visible) =>
            EventBus<InteractPromptChangedEvent>.Raise(new InteractPromptChangedEvent(visible));
    }

    public readonly struct InteractTargetChangedEvent : IGameEvent
    {
        public string Label { get; }

        public InteractTargetChangedEvent(string label)
        {
            Label = label;
        }

        public static void Publish(string label) =>
            EventBus<InteractTargetChangedEvent>.Raise(new InteractTargetChangedEvent(label));
    }

    public readonly struct WorkshopObjectiveChangedEvent : IGameEvent
    {
        public string Title { get; }
        public string Hint { get; }
        public int Index { get; }
        public int Total { get; }

        public WorkshopObjectiveChangedEvent(string title, string hint, int index, int total)
        {
            Title = title;
            Hint = hint;
            Index = index;
            Total = total;
        }

        public static void Publish(string title, string hint, int index, int total) =>
            EventBus<WorkshopObjectiveChangedEvent>.Raise(new WorkshopObjectiveChangedEvent(title, hint, index, total));
    }

    public readonly struct ObjectiveChangedEvent : IGameEvent
    {
        public string Title { get; }
        public string Hint { get; }
        public int Index { get; }
        public int Total { get; }

        public ObjectiveChangedEvent(string title, string hint, int index, int total)
        {
            Title = title;
            Hint = hint;
            Index = index;
            Total = total;
        }

        public static void Publish(string title, string hint, int index, int total) =>
            EventBus<ObjectiveChangedEvent>.Raise(new ObjectiveChangedEvent(title, hint, index, total));
    }

    public readonly struct ObjectiveCompletedEvent : IGameEvent
    {
        public string Title { get; }
        public int Index { get; }

        public ObjectiveCompletedEvent(string title, int index)
        {
            Title = title;
            Index = index;
        }

        public static void Publish(string title, int index) =>
            EventBus<ObjectiveCompletedEvent>.Raise(new ObjectiveCompletedEvent(title, index));
    }

    public readonly struct WorldTriggerReachedEvent : IGameEvent
    {
        public string TriggerId { get; }

        public WorldTriggerReachedEvent(string triggerId)
        {
            TriggerId = triggerId;
        }

        public static void Publish(string triggerId) =>
            EventBus<WorldTriggerReachedEvent>.Raise(new WorldTriggerReachedEvent(triggerId));
    }

    public readonly struct PlacementValidityChangedEvent : IGameEvent
    {
        public bool Valid { get; }
        public PlacementBlock Block { get; }
        public string Detail { get; }

        public PlacementValidityChangedEvent(bool valid, PlacementBlock block, string detail)
        {
            Valid = valid;
            Block = block;
            Detail = detail;
        }

        public static void Publish(bool valid, PlacementBlock block, string detail) =>
            EventBus<PlacementValidityChangedEvent>.Raise(new PlacementValidityChangedEvent(valid, block, detail));
    }

    public readonly struct BuildModeToggledEvent : IGameEvent
    {
        public bool IsBuildMode { get; }

        public BuildModeToggledEvent(bool isBuildMode)
        {
            IsBuildMode = isBuildMode;
        }

        public static void Publish(bool isBuildMode) =>
            EventBus<BuildModeToggledEvent>.Raise(new BuildModeToggledEvent(isBuildMode));
    }

    public readonly struct BuildLayerChangedEvent : IGameEvent
    {
        public int Layer { get; }
        public float WorldY { get; }

        public BuildLayerChangedEvent(int layer, float worldY)
        {
            Layer = layer;
            WorldY = worldY;
        }

        public static void Publish(int layer, float worldY) =>
            EventBus<BuildLayerChangedEvent>.Raise(new BuildLayerChangedEvent(layer, worldY));
    }
}
