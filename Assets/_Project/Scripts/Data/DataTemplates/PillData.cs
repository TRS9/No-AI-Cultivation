using UnityEngine;

namespace CultivationGame.Data
{
    public enum PillGrade { Mortal, Earth, Heaven, Divine }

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
        [Tooltip("1-5, matches the Tier hierarchy in the GAMEPLAN")]
        public int pillTier = 1;
        [Tooltip("Immediate Qi gain on consumption")]
        public double qiBoost;
        [Tooltip("Permanent cultivation per dose. Not reduced by temporary buff tolerance.")]
        public double cultivationBoost;
        [Tooltip("Minimum cultivation realm that can safely absorb this pill.")]
        public RealmDefinition requiredRealm;
        [Tooltip("Multiplier applied to meditationQiRate for buffDuration seconds (1 = no bonus)")]
        public float cultivationSpeedMultiplier = 1f;
        [Tooltip("Additive bonus to breakthroughSuccessRate for buffDuration seconds")]
        public float breakthroughBonus;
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
        [Tooltip("Maximum beneficial uses per session; additional uses have diminishing effect")]
        public int maxDailyUses = 1;
        [Tooltip("Flavor text describing side effects")]
        [TextArea] public string sideEffects;
    }
}
