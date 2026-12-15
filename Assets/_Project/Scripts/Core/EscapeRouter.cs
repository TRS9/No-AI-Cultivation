using System;
using System.Collections.Generic;

namespace CultivationGame.Core
{
    /// <summary>
    /// Escape is wanted by several systems at once (cancel a placement, close a panel,
    /// pause). Only one of them may react to a single press, so the pause handler asks
    /// the registered consumers first and only pauses when nobody claimed the key.
    /// Consumers are asked most-recently-registered first and return true when they
    /// handled the press.
    /// </summary>
    public static class EscapeRouter
    {
        private static readonly List<Func<bool>> Consumers = new();

        public static void Register(Func<bool> consumer)
        {
            if (consumer != null && !Consumers.Contains(consumer))
                Consumers.Add(consumer);
        }

        public static void Unregister(Func<bool> consumer)
        {
            Consumers.Remove(consumer);
        }

        /// <summary>Offers the Escape press to the consumers. True when one of them used it.</summary>
        public static bool TryConsume()
        {
            for (int i = Consumers.Count - 1; i >= 0; i--)
            {
                var consumer = Consumers[i];
                if (consumer == null) { Consumers.RemoveAt(i); continue; }
                if (consumer()) return true;
            }
            return false;
        }

        public static void Clear() => Consumers.Clear();
    }
}
