using System;
using UnityEngine;

namespace CultivationGame.Core
{
    /// <summary>The UI supplies hit testing without making player or world systems depend on Game.UI.</summary>
    public static class UiPointerGuard
    {
        public static Func<bool> HitTest;
        public static bool IsBlocked => HitTest?.Invoke() == true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => HitTest = null;
    }
}
