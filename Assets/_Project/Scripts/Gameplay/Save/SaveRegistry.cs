using System.Collections.Generic;
using System.Linq;
using CultivationGame.Core;
using UnityEngine;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Save
{
    /// <summary>The world ledger is authoritative. Reapply it to scene participants after restoring the player.</summary>
    public static class SaveRegistry
    {
        private static readonly HashSet<ISaveable> participants = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Clear() => participants.Clear();
        public static void Register(ISaveable target) => participants.Add(target);
        public static void Unregister(ISaveable target) => participants.Remove(target);

        public static void RestoreWorld()
        {
            foreach (var target in participants.OrderBy(t => t.Order).ToArray())
                if (target is Component component && component) target.Restore(target.Capture());
        }
    }
}
