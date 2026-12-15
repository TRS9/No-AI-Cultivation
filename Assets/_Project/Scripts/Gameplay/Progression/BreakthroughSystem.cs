using System.Collections.Generic;
using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Progression
{
    /// <summary>
    /// Advancing a realm. Sub-stages inside a realm are routine; crossing into a new
    /// realm is a bottleneck — harder, and far more costly to fail.
    ///
    /// Failure is not purely punitive: each attempt leaves insight behind that makes the
    /// next one likelier, so a player can never be permanently walled, only delayed. The
    /// cost of that delay is the Qi they have to rebuild, which is what makes preparation
    /// (a Breakthrough Pill, a full reserve) worth the trouble.
    /// </summary>
    public class BreakthroughSystem : MonoBehaviour
    {
        private static BreakthroughSystem CurrentService => Services.Get<BreakthroughSystem>();

        /// <summary>The live system, or null once destroyed (see CraftingSystem for why).</summary>

        [SerializeField] [Tooltip("Reference to the player's stats, used to read current realm and Qi.")] private PlayerStats playerStats;
        [SerializeField] [Tooltip("Fraction of maximum Qi lost when a sub-stage attempt fails (0–1).")] private float failureQiLoss = 0.1f;

        [Header("Bottlenecks")]
        [SerializeField]
        [Tooltip("Fraction of the realm's own success rate removed when " +
            "the next realm starts a new realm family rather than another sub-stage. " +
                 "Proportional, not flat: the authored rates already fall to 5% in the deepest realms, " +
                     "and subtracting a flat amount there " +
                 "would pin those gates at a literal 0% and flatten the whole late-game curve.")]
        [Range(0f, 1f)] private float majorBoundaryPenalty = 0.3f;
        [SerializeField]
        [Tooltip("Fraction of maximum Qi lost when a bottleneck attempt fails. Rebuilding it is the real cost of failure.")]
        [Range(0f, 1f)] private float majorBoundaryQiLoss = 0.4f;

        [Header("Insight")]
        [SerializeField] [Tooltip("Success chance gained per failed attempt at the current realm. Cleared on success.")]
        [Range(0f, 1f)] private float insightPerFailure = 0.08f;
        [SerializeField] [Tooltip("Ceiling on accumulated insight, so a bottleneck stays a real obstacle.")]
        [Range(0f, 1f)] private float maxInsight = 0.45f;

        private int _failedAttempts;

        private void Awake()
        {
            if (CurrentService != null && CurrentService != this) { Destroy(this); return; }
            Services.Register(this);
        }

        private void OnDestroy()
        {
            if (CurrentService == this) Services.Unregister(this);
        }

        private void Start() => BindPlayer();

        private void BindPlayer()
        {
            if (PlayerPersistence.Current != null)
                playerStats = PlayerPersistence.Current.GetComponent<PlayerStats>();
        }

        private void OnEnable()
        {
            EventBus<AttemptBreakthroughEvent>.Subscribe(ReceiveAttemptBreakthrough);
            EventBus<PlayerSpawnedEvent>.Subscribe(ReceivePlayerSpawned);
        }

        private void OnDisable()
        {
            EventBus<AttemptBreakthroughEvent>.Unsubscribe(ReceiveAttemptBreakthrough);
            EventBus<PlayerSpawnedEvent>.Unsubscribe(ReceivePlayerSpawned);
        }

        private void ReceivePlayerSpawned(PlayerSpawnedEvent value) => HandlePlayerSpawned(value.Player);

        private void HandlePlayerSpawned(UnityEngine.GameObject player) => BindPlayer();

        // ------------------------------------------------------------------ //
        //  Odds, readable by the UI so the player can decide before committing
        // ------------------------------------------------------------------ //

        /// <summary>
        /// True when the next realm opens a new realm family rather than another sub-stage.
        /// Sub-stages count upward (Qi Refinement I…IX) and reset at a boundary
        /// (Foundation Establishment Initial), so a reset is the boundary.
        /// </summary>
        public static bool IsMajorBoundary(RealmDefinition realm)
            => realm != null && realm.nextRealm != null && realm.nextRealm.subStage <= realm.subStage;

        /// <summary>Attempts failed at the current realm; cleared by a success.</summary>
        public int FailedAttempts => _failedAttempts;

        public float CurrentInsight => Mathf.Min(maxInsight, _failedAttempts * insightPerFailure);

        /// <summary>The real odds, including the bottleneck penalty, pills and insight.</summary>
        public float SuccessChance(RealmDefinition realm)
        {
            if (realm == null || realm.nextRealm == null) return 0f;
            float baseRate = realm.breakthroughSuccessRate;
            if (IsMajorBoundary(realm)) baseRate *= 1f - majorBoundaryPenalty;
            return Mathf.Clamp01(baseRate + CultivationBuffs.BreakthroughBonus + CurrentInsight);
        }

        /// <summary>Fraction of the Qi pool a failure would cost right now.</summary>
        public float PendingQiLoss(RealmDefinition realm)
            => IsMajorBoundary(realm) ? majorBoundaryQiLoss : failureQiLoss;

        /// <summary>Restored from a save — insight is earned progress and must survive a reload.</summary>
        public void RestoreFailedAttempts(int attempts) => _failedAttempts = Mathf.Max(0, attempts);

        private void ReceiveAttemptBreakthrough(AttemptBreakthroughEvent value) => AttemptBreakthrough();

        public void AttemptBreakthrough()
        {
            if (playerStats == null)
            {
                Debug.LogWarning("BreakthroughSystem: PlayerStats reference missing.");
                return;
            }

            var realm = playerStats.currentRealm;
            if (realm == null || realm.nextRealm == null)
            {
                Debug.Log("No further realm available.");
                return;
            }

            // Cultivation is permanent; usable Qi only pays for stabilising the attempt.
            if (!playerStats.CultivationReady)
            {
                NotificationEvent.Publish(
                    $"Cultivation {playerStats.cultivationProgress:N0}/{playerStats.CultivationRequired:N0} — refine and " +
                    $"consume cultivation pills", NotificationKind.Warning);
                return;
            }
            if (playerStats.currentQi < playerStats.BreakthroughQiCost)
            {
                NotificationEvent.Publish(
                    $"Recover {playerStats.BreakthroughQiCost:N0} Qi to attempt a breakthrough. Your cultivation is preserved.",
                    NotificationKind.Warning);
                return;
            }

            bool success = Random.Range(0f, 1f) <= SuccessChance(realm);

            if (success)
                PerformSuccess();
            else
                PerformFailure(realm);

            AfterRealmBreakthroughEvent.Publish();
        }

        private void PerformSuccess()
        {
            var previous = playerStats.currentRealm;
            var nextRealm = previous.nextRealm;
            playerStats.cultivationProgress = System.Math.Max(0, playerStats.cultivationProgress - playerStats.CultivationRequired);
            playerStats.currentQi = System.Math.Max(0, playerStats.currentQi - playerStats.BreakthroughQiCost);
            playerStats.currentRealm = nextRealm;
            playerStats.BroadcastCultivation();
            _failedAttempts = 0; // insight was spent getting here

            AnnounceGains(previous, nextRealm);

            // Realm-based combat scaling is read from currentRealm.baseDamage/baseDefense
            // at the point of use — CultivationBuffs stays reserved for temporary pill buffs.

            Debug.Log($"Breakthrough successful! New realm: {nextRealm.realmName}");

            QiChangedEvent.Publish(playerStats.currentQi, playerStats.MaxQi);
            RealmChangedEvent.Publish(playerStats.RealmName, playerStats.SubStage);
            RealmBreakthroughEvent.Publish(true, nextRealm.realmName);
        }

        /// <summary>
        /// Says what the realm actually bought. Derived from the two realm assets rather
        /// than read from authored text: only one realm of the seventy-nine fills in
        /// unlockText, and baked strings would drift the moment the numbers are retuned.
        /// Authored flavour still wins where it exists — the HUD shows that separately.
        /// </summary>
        private static void AnnounceGains(RealmDefinition from, RealmDefinition to)
        {
            if (from == null || to == null) return;

            var gains = new List<string>();
            if (to.baseDamage > from.baseDamage) gains.Add($"Damage {from.baseDamage:F0}→{to.baseDamage:F0}");
            if (to.baseDefense > from.baseDefense) gains.Add($"Defense {from.baseDefense:F0}→{to.baseDefense:F0}");
            if (to.qiCapacity > from.qiCapacity) gains.Add($"Qi {from.qiCapacity:F0}→{to.qiCapacity:F0}");
            if (to.baseQiRate > from.baseQiRate) gains.Add($"Regen {from.baseQiRate:F1}→{to.baseQiRate:F1}/s");
            if (to.spiritSenseRange > from.spiritSenseRange) gains.Add($"Spirit Sense {to.spiritSenseRange:F0}m");

            if (gains.Count > 0)
                NotificationEvent.Publish($"{to.realmName} — {string.Join(" · ", gains)}", NotificationKind.Success);

            // Qi Leap is the one ability the ladder actually grants; it would otherwise
            // arrive with no explanation of what changed or how to use it.
            bool hadLeap = from.realmIndex >= 1 || from.grantsQiLeap;
            bool hasLeap = to.realmIndex >= 1 || to.grantsQiLeap;
            if (hasLeap && !hadLeap)
                NotificationEvent.Publish("Qi Leap unlocked — press Jump again in mid-air", NotificationKind.Success);
        }

        private void PerformFailure(RealmDefinition realm)
        {
            bool bottleneck = IsMajorBoundary(realm);
            playerStats.currentQi *= 1.0 - PendingQiLoss(realm);
            _failedAttempts++;

            Debug.Log($"Breakthrough failed! Qi destabilized (attempt {_failedAttempts} at {realm.realmName}).");

            // Say what the failure bought, so the loss reads as progress rather than a tax.
            float insight = CurrentInsight;
            string gained = insight > 0f ? $" Insight +{insight:P0} on your next attempt." : "";
            NotificationEvent.Publish(
                bottleneck
                    ? $"The bottleneck holds — your Qi scatters.{gained}"
                    : $"Breakthrough failed — your Qi destabilised.{gained}",
                NotificationKind.Warning);

            QiChangedEvent.Publish(playerStats.currentQi, playerStats.MaxQi);
            RealmBreakthroughEvent.Publish(false, playerStats.RealmName);
        }
    }
}
