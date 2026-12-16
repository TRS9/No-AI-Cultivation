using System.Collections.Generic;
using UnityEngine;

namespace CultivationGame.Data
{
    public enum MajorRealm
    {
        Mortal, QiRefinement, FoundationEstablishment, GoldenCore, NascentSoul, SoulTransformation, Ascension
    }

    [CreateAssetMenu(fileName = "NewRealm", menuName = "Cultivation/Realm Definition")]
    public class RealmDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string realmName;
        public int realmIndex;
        public MajorRealm majorRealm;
        [TextArea] public string description;

        [Header("Qi Requirements")]
        [Tooltip("Maximum Qi required to enter this step.")]
        public double qiThreshold;
        [Tooltip("Hard limit on growth. Only the last step of each major realm has a ceiling.")]
        public double qiCeiling;
        [Tooltip("Base Qi per second while at this step, authored as a share of the threshold.")]
        public double baseQiRate = 1;
        [Tooltip("Most permanent regeneration (Qi/s) meridian pills can add while in this major realm. " +
                 "Only read on the last step of a major realm. It rises with each major realm so the " +
                 "meridian line never becomes obsolete.")]
        public double meridianCap;

        [Header("Medicine Bath")]
        [Tooltip("What the medicine bath must hold before stepping into the next major realm. " +
                 "Only read on the last step of a major realm.")]
        public List<RecipeIngredient> bathRequirements = new();

        [Header("Sub-stage perks (running totals at this step)")]
        [Tooltip("Extra movement speed as a fraction (0.08 = +8%), walking and sprinting.")]
        public float perkMoveSpeed;
        [Tooltip("Extra jump height as a fraction (0.1 = +10%). Qi Leap is unaffected.")]
        public float perkJumpHeight;
        [Tooltip("Extra build reach in metres.")]
        public float perkBuildReach;
        [Tooltip("Extra length a single Spirit Pipe run may span, in metres.")]
        public float perkPipeReach;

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

        /// <summary>True for the step that ends a major realm (the one the medicine bath leads out of).</summary>
        public bool IsLastStep => nextRealm == null || nextRealm.majorRealm != majorRealm;

        /// <summary>The last step of this step's major realm.</summary>
        public RealmDefinition LastStep
        {
            get
            {
                var step = this;
                for (int guard = 0; guard < 64 && !step.IsLastStep; guard++) step = step.nextRealm;
                return step;
            }
        }

        /// <summary>Maximum Qi cannot grow past this until the medicine bath opens the next major realm.</summary>
        public double MajorCeiling
        {
            get
            {
                var last = LastStep;
                return last.qiCeiling > 0 ? last.qiCeiling : double.PositiveInfinity;
            }
        }

        /// <summary>Most regeneration meridian pills can add while in this major realm.</summary>
        public double MeridianCap => System.Math.Max(0, LastStep.meridianCap);

        /// <summary>What the bath asks for to leave this major realm.</summary>
        public IReadOnlyList<RecipeIngredient> BathRequirements => LastStep.bathRequirements;
    }
}
