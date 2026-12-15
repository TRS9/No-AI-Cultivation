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

    public readonly struct CultivationChangedEvent : IGameEvent
    {
        public double Current { get; }
        public double Required { get; }

        public CultivationChangedEvent(double current, double required)
        {
            Current = current;
            Required = required;
        }

        public static void Publish(double current, double required) =>
            EventBus<CultivationChangedEvent>.Raise(new CultivationChangedEvent(current, required));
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

    public readonly struct BreakthroughConfirmRequestedEvent : IGameEvent
    {
        public static void Publish() =>
            EventBus<BreakthroughConfirmRequestedEvent>.Raise(new BreakthroughConfirmRequestedEvent());
    }

    public readonly struct AttemptBreakthroughEvent : IGameEvent
    {
        public static void Publish() =>
            EventBus<AttemptBreakthroughEvent>.Raise(new AttemptBreakthroughEvent());
    }

    public readonly struct RealmBreakthroughEvent : IGameEvent
    {
        public bool Success { get; }
        public string RealmName { get; }

        public RealmBreakthroughEvent(bool success, string realmName)
        {
            Success = success;
            RealmName = realmName;
        }

        public static void Publish(bool success, string realmName) =>
            EventBus<RealmBreakthroughEvent>.Raise(new RealmBreakthroughEvent(success, realmName));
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

    public readonly struct PlayerHealthChangedEvent : IGameEvent
    {
        public float Current { get; }
        public float Max { get; }

        public PlayerHealthChangedEvent(float current, float max)
        {
            Current = current;
            Max = max;
        }

        public static void Publish(float current, float max) =>
            EventBus<PlayerHealthChangedEvent>.Raise(new PlayerHealthChangedEvent(current, max));
    }

    public readonly struct PlayerDiedEvent : IGameEvent
    {
        public static void Publish() =>
            EventBus<PlayerDiedEvent>.Raise(new PlayerDiedEvent());
    }

    public readonly struct PlayerRespawnedEvent : IGameEvent
    {
        public static void Publish() =>
            EventBus<PlayerRespawnedEvent>.Raise(new PlayerRespawnedEvent());
    }

    public readonly struct PlayerSpawnedEvent : IGameEvent
    {
        public UnityEngine.GameObject Player { get; }

        public PlayerSpawnedEvent(UnityEngine.GameObject player)
        {
            Player = player;
        }

        public static void Publish(UnityEngine.GameObject player) =>
            EventBus<PlayerSpawnedEvent>.Raise(new PlayerSpawnedEvent(player));
    }

    public readonly struct PlayerAttackEvent : IGameEvent
    {
        public static void Publish() =>
            EventBus<PlayerAttackEvent>.Raise(new PlayerAttackEvent());
    }

    public readonly struct PlayerDodgeEvent : IGameEvent
    {
        public static void Publish() =>
            EventBus<PlayerDodgeEvent>.Raise(new PlayerDodgeEvent());
    }

    public readonly struct PlayerAttackHitEvent : IGameEvent
    {
        public UnityEngine.Vector3 Point { get; }
        public int Hits { get; }

        public PlayerAttackHitEvent(UnityEngine.Vector3 point, int hits)
        {
            Point = point;
            Hits = hits;
        }

        public static void Publish(UnityEngine.Vector3 point, int hits) =>
            EventBus<PlayerAttackHitEvent>.Raise(new PlayerAttackHitEvent(point, hits));
    }

    public readonly struct PlayerDamagedEvent : IGameEvent
    {
        public float Damage { get; }
        public UnityEngine.Vector3 SourcePosition { get; }

        public PlayerDamagedEvent(float damage, UnityEngine.Vector3 sourcePosition)
        {
            Damage = damage;
            SourcePosition = sourcePosition;
        }

        public static void Publish(float damage, UnityEngine.Vector3 sourcePosition) =>
            EventBus<PlayerDamagedEvent>.Raise(new PlayerDamagedEvent(damage, sourcePosition));
    }

    public readonly struct PlayerFootstepEvent : IGameEvent
    {
        public UnityEngine.Vector3 Position { get; }

        public PlayerFootstepEvent(UnityEngine.Vector3 position)
        {
            Position = position;
        }

        public static void Publish(UnityEngine.Vector3 position) =>
            EventBus<PlayerFootstepEvent>.Raise(new PlayerFootstepEvent(position));
    }

    public readonly struct PlayerLandedEvent : IGameEvent
    {
        public UnityEngine.Vector3 Position { get; }
        public float Strength { get; }

        public PlayerLandedEvent(UnityEngine.Vector3 position, float strength)
        {
            Position = position;
            Strength = strength;
        }

        public static void Publish(UnityEngine.Vector3 position, float strength) =>
            EventBus<PlayerLandedEvent>.Raise(new PlayerLandedEvent(position, strength));
    }

    public readonly struct QiLeapEvent : IGameEvent
    {
        public UnityEngine.Vector3 Position { get; }

        public QiLeapEvent(UnityEngine.Vector3 position)
        {
            Position = position;
        }

        public static void Publish(UnityEngine.Vector3 position) =>
            EventBus<QiLeapEvent>.Raise(new QiLeapEvent(position));
    }

    public readonly struct MomentumChangedEvent : IGameEvent
    {
        public int Stacks { get; }
        public float Multiplier { get; }

        public MomentumChangedEvent(int stacks, float multiplier)
        {
            Stacks = stacks;
            Multiplier = multiplier;
        }

        public static void Publish(int stacks, float multiplier) =>
            EventBus<MomentumChangedEvent>.Raise(new MomentumChangedEvent(stacks, multiplier));
    }

    public readonly struct NotificationEvent : IGameEvent
    {
        public string Message { get; }
        public NotificationKind Kind { get; }

        public NotificationEvent(string message, NotificationKind kind = NotificationKind.Info)
        {
            Message = message;
            Kind = kind;
        }

        public static void Publish(string message, NotificationKind kind = NotificationKind.Info) =>
            EventBus<NotificationEvent>.Raise(new NotificationEvent(message, kind));
    }

    public readonly struct BuffStartedEvent : IGameEvent
    {
        public string BuffName { get; }
        public string PillName { get; }
        public float Duration { get; }

        public BuffStartedEvent(string buffName, string pillName, float duration)
        {
            BuffName = buffName;
            PillName = pillName;
            Duration = duration;
        }

        public static void Publish(string buffName, string pillName, float duration) =>
            EventBus<BuffStartedEvent>.Raise(new BuffStartedEvent(buffName, pillName, duration));
    }

    public readonly struct BuffExpiredEvent : IGameEvent
    {
        public string BuffName { get; }
        public string PillName { get; }

        public BuffExpiredEvent(string buffName, string pillName)
        {
            BuffName = buffName;
            PillName = pillName;
        }

        public static void Publish(string buffName, string pillName) =>
            EventBus<BuffExpiredEvent>.Raise(new BuffExpiredEvent(buffName, pillName));
    }

    public readonly struct PauseStateChangedEvent : IGameEvent
    {
        public bool IsPaused { get; }

        public PauseStateChangedEvent(bool isPaused)
        {
            IsPaused = isPaused;
        }

        public static void Publish(bool isPaused) =>
            EventBus<PauseStateChangedEvent>.Raise(new PauseStateChangedEvent(isPaused));
    }

    public readonly struct PanelStateChangedEvent : IGameEvent
    {
        public string PanelId { get; }
        public bool IsOpen { get; }

        public PanelStateChangedEvent(string panelId, bool isOpen)
        {
            PanelId = panelId;
            IsOpen = isOpen;
        }

        public static void Publish(string panelId, bool isOpen) =>
            EventBus<PanelStateChangedEvent>.Raise(new PanelStateChangedEvent(panelId, isOpen));
    }

    public readonly struct DialogueStateChangedEvent : IGameEvent
    {
        public bool IsActive { get; }

        public DialogueStateChangedEvent(bool isActive)
        {
            IsActive = isActive;
        }

        public static void Publish(bool isActive) =>
            EventBus<DialogueStateChangedEvent>.Raise(new DialogueStateChangedEvent(isActive));
    }
}
