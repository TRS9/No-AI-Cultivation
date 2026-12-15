using System.Collections.Generic;
using UnityEngine;

namespace CultivationGame.Core
{
    // Entries live with the current service scope, even when domain reload is disabled.
    public sealed class SceneRegistry<T> where T : Component
    {
        private readonly List<T> entries = new();
        private static SceneRegistry<T> Current
        {
            get
            {
                var registry = Services.Get<SceneRegistry<T>>();
                if (registry != null) return registry;
                registry = new SceneRegistry<T>();
                Services.Register(registry);
                return registry;
            }
        }
        public static IReadOnlyList<T> All => Current.entries;
        public static T First => All.Count == 0 ? null : All[0];
        public static void Register(T target)
        {
            var list = Current.entries;
            if (!list.Contains(target)) list.Add(target);
        }
        public static void Unregister(T target) => Current.entries.Remove(target);
    }
}
