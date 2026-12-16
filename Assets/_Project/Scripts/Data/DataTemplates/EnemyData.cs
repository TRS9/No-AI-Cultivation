using System;
using UnityEngine;
using CultivationGame.Core;

namespace CultivationGame.Data
{
    [Serializable]
    public struct LootDrop
    {
        public ItemData item;
        public int minAmount;
        public int maxAmount;
        [Range(0f, 1f)] public float dropChance;
    }

    [CreateAssetMenu(fileName = "NewEnemy", menuName = "Cultivation/Enemy Data")]
    public class EnemyData : ScriptableObject
    {
        [Header("Identity")]
        public string enemyName;
        [TextArea] public string description;
        public Sprite icon;

        [Header("Stats")]
        public float maxHealth = 50f;
        public float damage = 10f;
        [Tooltip("Seconds between attacks")]
        public float attackCooldown = 1.5f;
        public float moveSpeed = 3f;

        [Header("Attack Timing (telegraph)")]
        [Tooltip("Seconds the enemy winds up (visible tell) before the hit lands. The player can dodge during this.")]
        public float windupTime = 0.55f;
        [Tooltip("Seconds the strike hitbox stays active.")]
        public float strikeTime = 0.12f;
        [Tooltip("Seconds of recovery after a strike before the enemy can act again.")]
        public float recoverTime = 0.6f;
        [Tooltip("Total angle (degrees) in front of the enemy that the strike covers.")]
        public float attackArc = 100f;
        [Tooltip("Seconds the enemy is staggered (no movement) when hit.")]
        public float hitStagger = 0.25f;

        [Header("Archetype")]
        [Tooltip("Melee closes to attackRange and swings in an arc. Ranged holds preferredRange and throws Qi bolts.")]
        public EnemyArchetype archetype = EnemyArchetype.Melee;
        [Tooltip("Ranged only: distance the enemy tries to hold. It backs away when the player closes inside it.")]
        public float preferredRange = 9f;
        [Tooltip("Ranged only: bolt travel speed in metres per second.")]
        public float projectileSpeed = 16f;
        [Tooltip("Ranged only: seconds before an un-hit bolt expires.")]
        public float projectileLifetime = 3f;
        [Tooltip("Ranged only: colour of the Qi bolt.")]
        public Color projectileColor = new Color(0.7f, 0.45f, 1f);

        [Header("AI Ranges")]
        [Tooltip("Distance at which the enemy detects the player")]
        public float detectionRange = 10f;
        [Tooltip("Distance at which the enemy can attack")]
        public float attackRange = 2f;
        [Tooltip("Max distance from spawn point for patrol")]
        public float patrolRadius = 5f;
        [Tooltip("Distance beyond which the enemy gives up chasing and returns")]
        public float leashRange = 20f;

        [Header("Requirements")]
        [Tooltip("Minimum cultivation realm needed to deal damage to this enemy")]
        public RealmDefinition minimumRealm;

        [Header("Loot")]
        public LootDrop[] lootTable;

        [Header("Qi")]
        [Tooltip("Qi absorbed from this foe when it dies. The only Qi source that is not meditation " +
                 "or a pill, so it is what makes fighting worth the risk. Scaled down once the player " +
                 "far outclasses the enemy — see EnemyLoot.")]
        public float qiReward;

        [Header("Visuals")]
        public GameObject prefab;
    }
}
