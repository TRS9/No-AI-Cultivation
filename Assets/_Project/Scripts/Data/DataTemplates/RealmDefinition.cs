using UnityEngine;

namespace CultivationGame.Data
{
    [CreateAssetMenu(fileName = "NewRealm", menuName = "Cultivation/Realm Definition")]
    public class RealmDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string realmName;
        public int realmIndex;
        [TextArea] public string description;

        [Header("Qi Requirements")]
        public double qiCapacity = 100;
        [Tooltip("Permanent cultivation needed for the next realm. Separate from usable Qi.")]
        public double cultivationRequired = 300;
        [Tooltip("Slow permanent progress per second of meditation; pills supply the bulk.")]
        public double meditationCultivationRate = 0.1;
        [Tooltip("Passive Qi per second from Qi Refinement onward. Meditation adds its own bonus on top.")]
        public double baseQiRate = 1;
        [Range(0f, 1f)] public float breakthroughSuccessRate = 1f;

        [Header("Spirit Sense")]
        [Tooltip("Maximum zoom distance for the Spirit Sense camera at this realm")]
        public float spiritSenseRange = 30f;

        [Header("Sub-Stage")]
        public int subStage;

        [Header("Combat")]
        [Tooltip("Base attack damage at this cultivation realm")]
        public float baseDamage = 5f;
        [Tooltip("Base damage reduction at this cultivation realm")]
        public float baseDefense = 0f;
        [Tooltip("Stamina added on top of the body's base pool at this realm. Sprinting and dodging " +
                 "are how you survive a fight, so endurance should grow with cultivation like everything else.")]
        public float staminaBonus = 0f;

        [Header("Abilities")]
        [Tooltip("Cultivators of this realm can perform a Qi Leap (a second jump in mid-air) to reach ledges.")]
        public bool grantsQiLeap;
        [Tooltip("Short player-facing text shown when this realm is reached (e.g. the ability it unlocks).")]
        [TextArea] public string unlockText;

        [Header("Progression")]
        public RealmDefinition nextRealm;
    }
}
