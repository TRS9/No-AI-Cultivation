using UnityEngine;
using UnityEngine.Serialization;

namespace CultivationGame.Data
{
    public enum PillGrade { Mortal, Earth, Heaven, Divine }

    /// <summary>What a pill does to the Qi pool. Append only — serialized by ordinal on pill assets.</summary>
    public enum PillKind
    {
        /// <summary>Temporary boosts; its Qi only refills the pool.</summary>
        Utility,
        /// <summary>Its Qi refills the pool and the overflow raises maximum Qi, up to the pill's cap.</summary>
        Cultivation,
        /// <summary>Permanently raises regeneration, up to the realm's meridian cap.</summary>
        Meridian
    }

    [CreateAssetMenu(fileName = "NewPill", menuName = "Cultivation/Pill Data")]
    public class PillData : ItemData
    {
        [Header("Identity")]
        public string pillName;
        public Color pillColor = Color.white;
        public PillGrade grade;

        public override string DisplayName =>
            string.IsNullOrEmpty(pillName) ? base.DisplayName : pillName;

        [Header("Effects")]
        public PillKind kind = PillKind.Utility;
        [Tooltip("Ordering within the pill catalogue; higher tiers come later in the ladder.")]
        public int pillTier = 1;
        [Tooltip("Qi the pill gives. It refills the pool first; for a cultivation pill the overflow " +
                 "becomes new maximum Qi (150/200 + 70 → 220/220).")]
        [FormerlySerializedAs("qiBoost")]
        public double qiAmount;
        [Tooltip("Cultivation pills only: the maximum Qi above which this pill no longer raises it. " +
                 "Above the cap it still refills the pool.")]
        public double qiCap;
        [Tooltip("Meridian pills only: share of the current major realm's meridian cap one dose fills " +
                 "(0.1 = ten doses). A share rather than a flat Qi/s, so the same pill keeps its worth " +
                 "as the cap rises realm by realm.")]
        [Range(0f, 1f)] public float meridianShare;
        [Tooltip("Meridian pills only: any step of the major realm this pill belongs to. It fills meridians up to " +
                 "that realm's cap and no further, so each major realm needs its own, better meridian pill " +
                 "(closes the build-cap-delete loophole, GAME_DESIGN 2.3).")]
        public RealmDefinition meridianTier;

        /// <summary>Highest meridian bonus (Qi/s) this pill can reach: its tier realm's cap.</summary>
        public double MeridianReach => meridianTier != null ? meridianTier.MeridianCap : double.PositiveInfinity;
        [Tooltip("Multiplier applied to meditationQiRate for buffDuration seconds (1 = no bonus)")]
        public float cultivationSpeedMultiplier = 1f;
        [Tooltip("Duration of temporal buffs in seconds")]
        public float buffDuration;

        [Header("Combat Buffs")]
        [Tooltip("Additive damage multiplier bonus for buffDuration seconds (0 = no bonus)")]
        public float damageBoost;
        [Tooltip("Additive defense multiplier bonus for buffDuration seconds (0 = no bonus)")]
        public float defenseBoost;
        [Tooltip("Additive speed multiplier bonus for buffDuration seconds (0 = no bonus)")]
        public float speedBoost;

        [Header("Tolerance & Lore")]
        [Tooltip("Utility pills only: beneficial uses per day before the boosts weaken. 0 = no limit. " +
                 "Cultivation and meridian pills ignore it, or the bath's volumes could never be met.")]
        public int maxDailyUses = 1;
        [Tooltip("Flavor text describing side effects")]
        [TextArea] public string sideEffects;

        /// <summary>True when tolerance applies to this pill.</summary>
        public bool UsesTolerance => kind == PillKind.Utility && maxDailyUses > 0;
    }
}
