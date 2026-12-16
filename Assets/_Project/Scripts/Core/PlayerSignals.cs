using UnityEngine;

namespace CultivationGame.Core
{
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
