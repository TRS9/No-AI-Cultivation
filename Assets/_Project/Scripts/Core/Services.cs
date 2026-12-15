using System;
using System.Collections.Generic;
using UnityEngine;

namespace CultivationGame.Core
{
    /// <summary>Session services keyed by contract. A retiring owner cannot unregister its replacement.</summary>
    public static class Services
    {
        private static readonly Dictionary<Type, object> Entries = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            Entries.Clear();
            PlayerObject = null;
        }

        public static GameObject PlayerObject { get; set; }

        public static void Register<T>(T service) where T : class
        {
            if (service == null || (service is UnityEngine.Object obj && obj == null))
                throw new ArgumentNullException(nameof(service));
            Entries[typeof(T)] = service;
        }

        public static T Get<T>() where T : class
        {
            if (!Entries.TryGetValue(typeof(T), out var value)) return null;
            if (value is UnityEngine.Object obj && obj == null)
            {
                Entries.Remove(typeof(T));
                return null;
            }
            return (T)value;
        }

        public static void Unregister<T>(T service) where T : class
        {
            if (Entries.TryGetValue(typeof(T), out var current) && ReferenceEquals(service, current))
                Entries.Remove(typeof(T));
        }
    }
}
