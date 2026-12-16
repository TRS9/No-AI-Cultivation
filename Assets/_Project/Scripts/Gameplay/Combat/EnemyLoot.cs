using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Combat
{
    /// <summary>
    /// What a defeated enemy pays out: its loot table, and the Qi absorbed from it.
    /// </summary>
    public class EnemyLoot : MonoBehaviour
    {
        [Header("References")]
        [UnityEngine.Serialization.FormerlySerializedAs("enemyData")]
        [SerializeField] private EnemyData _enemyData;
        public EnemyData enemyData { get => _enemyData; set => _enemyData = value; }

        [Header("Qi Absorption")]
        [Tooltip("Qi reward that counts as one realm of enemy tier. The reward itself is the tier " +
                 "signal — a foe worth 200 Qi is self-evidently deeper than one worth 8 — which keeps " +
                 "this working without a second field to author and forget.")]
        [SerializeField] private float qiPerTier = 20f;
        [Tooltip("Realms the player may outrank this foe by before its Qi starts thinning out.")]
        [SerializeField] private int graceRealms = 3;
        [Tooltip("Fraction of the Qi reward lost per realm beyond the grace window.")]
        [Range(0f, 1f)] [SerializeField] private float decayPerRealm = 0.1f;
        [Tooltip("Floor on the reward, so an old hunting ground is never literally worthless.")]
        [Range(0f, 1f)] [SerializeField] private float minimumFraction = 0.1f;
        [Tooltip("Share of the player's Qi capacity a kill is worth, per tier of enemy " +
                 "(tier = qiReward / qiPerTier). At 0.01 a Realm Boss — ten tiers deep — pays a " +
                 "tenth of your bar at any realm. Without this, rewards are flat numbers measured " +
                 "against an exponential capacity: a boss was one full realm at Qi Refinement and " +
                 "0.5% of one at Open Heaven, so fighting stopped being a way to progress at all.")]
        [Range(0f, 0.1f)] [SerializeField] private float capacitySharePerTier = 0.01f;

        private HealthSystem _healthSystem;

        private void Awake()
        {
            _healthSystem = GetComponent<HealthSystem>();
        }

        private void OnEnable()
        {
            if (_healthSystem != null)
                _healthSystem.OnDied += DropLoot;
        }

        private void OnDisable()
        {
            if (_healthSystem != null)
                _healthSystem.OnDied -= DropLoot;
        }

        private void DropLoot()
        {
            if (enemyData == null) return;

            AbsorbQi();

            var loot = LootSystem.GenerateLoot(enemyData.lootTable);
            if (loot.Count == 0)
            {
                NotificationEvent.Publish($"{enemyData.enemyName} defeated", NotificationKind.Success);
                return;
            }

            // Cache the player reference once for the whole drop sequence
            GameObject player = Services.PlayerObject;
            IInventory inventory = player != null ? player.GetComponent<IInventory>() : null;

            foreach (LootResult result in loot)
            {
                LootDroppedEvent.Publish(result.item, result.amount, transform.position);
                // Batch add — one inventory event per stack instead of one per item.
                inventory?.AddItem(result.item, result.amount);
                // Reuse the pickup toast so loot is announced like mined ore.
                ResourceExtractedEvent.Publish(result.item, result.amount);
            }
            NotificationEvent.Publish($"{enemyData.enemyName} defeated — loot collected", NotificationKind.Success);
        }

        /// <summary>
        /// Draws the foe's Qi into the player. Fighting is the only Qi source that does not
        /// require sitting still, which is what pays for the reserve a failed breakthrough burns.
        ///
        /// The reward thins out once the player has outgrown the enemy, so an early hunting
        /// ground cannot be farmed forever — the way forward is tougher prey, not more of it.
        /// </summary>
        private void AbsorbQi()
        {
            if (enemyData.qiReward <= 0f) return;

            float fraction = RewardFraction();
            double qi = BaseReward() * fraction;
            if (qi <= 0.01) return;

            AddQiEvent.Publish(qi);
            NotificationEvent.Publish(
                fraction < 0.999f
                    ? $"Absorbed {qi:F0} Qi — {enemyData.enemyName} is far beneath you now"
                    : $"Absorbed {qi:F0} Qi from {enemyData.enemyName}",
                NotificationKind.Info);
        }

        /// <summary>
        /// The kill's Qi before the outgrown-foe decay: the larger of the authored flat
        /// reward and a share of the player's own capacity.
        ///
        /// Taking the max is what keeps both ends honest — early on the authored number is
        /// the bigger one, so a boss is still the windfall it reads as; later the
        /// proportional term takes over and combat keeps pace with the ladder.
        /// </summary>
        private double BaseReward()
        {
            var stats = PlayerPersistence.Current != null
                ? PlayerPersistence.Current.GetComponent<PlayerStats>() : null;
            if (stats == null || capacitySharePerTier <= 0f || qiPerTier <= 0f)
                return enemyData.qiReward;

            float tier = enemyData.qiReward / qiPerTier;
            double proportional = stats.MaxQi * tier * capacitySharePerTier;
            return System.Math.Max(enemyData.qiReward, proportional);
        }

        private float RewardFraction()
        {
            var stats = PlayerPersistence.Current != null
                ? PlayerPersistence.Current.GetComponent<PlayerStats>() : null;
            if (stats == null || stats.currentRealm == null) return 1f;

            // Rank the foe by what it is worth rather than by minimumRealm, which is
            // unset on the whole roster and would quietly decay a boss like a rat.
            float enemyTier = qiPerTier > 0f ? enemyData.qiReward / qiPerTier : 0f;
            float gap = stats.currentRealm.realmIndex - enemyTier - graceRealms;
            if (gap <= 0f) return 1f;

            return Mathf.Max(minimumFraction, 1f - gap * decayPerRealm);
        }
    }
}
