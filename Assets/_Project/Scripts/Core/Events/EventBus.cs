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
        private static Delegate[] snapshot = Array.Empty<Delegate>();

        static EventBus() => EventBus.Register(Clear);

        private static void Clear()
        {
            Handlers = null;
            snapshot = Array.Empty<Delegate>();
        }

        public static void Subscribe(Action<T> handler)
        {
            Handlers += handler;
            snapshot = Handlers?.GetInvocationList() ?? Array.Empty<Delegate>();
        }

        public static void Unsubscribe(Action<T> handler)
        {
            Handlers -= handler;
            snapshot = Handlers?.GetInvocationList() ?? Array.Empty<Delegate>();
        }

        public static void Raise(T value)
        {
            // Changes to subscriptions during dispatch take effect on the next raise.
            foreach (Action<T> handler in snapshot)
            {
                try { handler(value); }
                catch (Exception error)
                {
                    Debug.LogError($"Event {typeof(T).FullName} failed in {handler.Method.Name}\n{error}");
                }
            }
        }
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
