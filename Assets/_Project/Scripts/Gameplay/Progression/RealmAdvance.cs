using System.Collections.Generic;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;

namespace CultivationGame.Gameplay.Progression
{
    /// <summary>
    /// Everything that happens when the player reaches a new realm step, whether a sub-stage
    /// reached by pills or a major realm entered through the medicine bath.
    /// </summary>
    public static class RealmAdvance
    {
        public static void Announce(PlayerStats stats, RealmDefinition from, RealmDefinition to, bool major)
        {
            if (stats == null || from == null || to == null) return;
            AnnounceGains(from, to, major);
            QiChangedEvent.Publish(stats.currentQi, stats.MaxQi);
            RealmChangedEvent.Publish(stats.RealmName, stats.SubStage);
            RealmBreakthroughEvent.Publish(true, to.realmName, major);
            AfterRealmBreakthroughEvent.Publish();
        }

        private static void AnnounceGains(RealmDefinition from, RealmDefinition to, bool major)
        {
            var gains = new List<string>();
            if (to.baseDamage > from.baseDamage) gains.Add($"Damage {from.baseDamage:F0}→{to.baseDamage:F0}");
            if (to.baseDefense > from.baseDefense) gains.Add($"Defense {from.baseDefense:F0}→{to.baseDefense:F0}");
            if (to.baseQiRate > from.baseQiRate) gains.Add($"Regen {from.baseQiRate:0.#}→{to.baseQiRate:0.#}/s");
            if (to.spiritSenseRange > from.spiritSenseRange) gains.Add($"Spirit Sense {to.spiritSenseRange:F0}m");
            if (major && to.MeridianCap > from.MeridianCap) gains.Add($"Meridian cap {to.MeridianCap:0.#}/s");
            if (to.perkMoveSpeed > from.perkMoveSpeed) gains.Add($"Move speed +{to.perkMoveSpeed:P0}");
            if (to.perkJumpHeight > from.perkJumpHeight) gains.Add($"Jump +{to.perkJumpHeight:P0}");
            if (to.perkBuildReach > from.perkBuildReach) gains.Add($"Build reach +{to.perkBuildReach:0.#} m");
            if (to.perkPipeReach > from.perkPipeReach) gains.Add($"Pipe reach +{to.perkPipeReach:0.#} m");

            string title = major ? $"Breakthrough — {to.realmName}" : to.realmName;
            NotificationEvent.Publish(gains.Count > 0 ? $"{title} — {string.Join(" · ", gains)}" : title,
                NotificationKind.Success);
            if (!string.IsNullOrEmpty(to.unlockText)) NotificationEvent.Publish(to.unlockText, NotificationKind.Success);

            // Qi Leap is the one ability the ladder actually grants; it would otherwise
            // arrive with no explanation of what changed or how to use it.
            bool hadLeap = from.realmIndex >= 1 || from.grantsQiLeap;
            bool hasLeap = to.realmIndex >= 1 || to.grantsQiLeap;
            if (hasLeap && !hadLeap)
                NotificationEvent.Publish("Qi Leap unlocked — press Jump again in mid-air", NotificationKind.Success);
        }
    }
}
