using System;
using UnityEngine;

namespace CultivationGame.Core
{
    public interface IGameEvent { }

    public static class EventBus
    {
        private static event Action ResetChannels;

        // Closed generic channel types initialize once, including when a second play
        // session starts without domain reload. Keep their reset hooks registered.
        internal static void Register(Action clear) => ResetChannels += clear;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetAll() => ResetChannels?.Invoke();
    }

    /// <summary>Synchronous main-thread dispatch. Each payload is a value type.</summary>
    public static class EventBus<T> where T : struct, IGameEvent
    {
        private static event Action<T> Handlers;

        static EventBus() => EventBus.Register(Clear);

        private static void Clear() => Handlers = null;
        public static void Subscribe(Action<T> handler) => Handlers += handler;
        public static void Unsubscribe(Action<T> handler) => Handlers -= handler;
        public static void Raise(T value) => Handlers?.Invoke(value);
    }

    /// <summary>Session-local reference for synchronous signals. Never serialize into a save.</summary>
    public readonly struct ComponentId
    {
        private readonly int _id;

        public ComponentId(Component source) => _id = source != null ? source.GetInstanceID() : 0;

        public T Resolve<T>() where T : Component =>
            _id == 0 ? null : Resources.InstanceIDToObject(_id) as T;
    }
}
