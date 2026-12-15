using System;
using UnityEngine;
using UnityEngine.AI;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;

namespace CultivationGame.Systems
{
    /// <summary>
    /// Melee enemy state machine: idle / patrol / chase / attack / return / dead.
    /// Attacks are telegraphed (wind-up → strike → recover) so the player can read
    /// and dodge them. Moves with a NavMeshAgent when a NavMesh exists and falls
    /// back to direct ground-following steering when it does not.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public partial class EnemyAI : MonoBehaviour, IDamageable, IInteractPrompt
    {
        public enum AttackPhase { None, Windup, Strike, Recover }

        [Header("Configuration")]
        [UnityEngine.Serialization.FormerlySerializedAs("enemyData")]
        [SerializeField] private EnemyData _enemyData;
        public EnemyData enemyData { get => _enemyData; set => _enemyData = value; }

        [Header("References")]
        [UnityEngine.Serialization.FormerlySerializedAs("healthSystem")]
        [SerializeField] private HealthSystem _healthSystem;
        public HealthSystem healthSystem { get => _healthSystem; set => _healthSystem = value; }

        [Header("Pack Behaviour")]
        [Tooltip("Distance at which this enemy calls nearby allies onto the player when it first " +
                 "spots them. 0 disables alerting — the enemy fights alone.")]
        [UnityEngine.Serialization.FormerlySerializedAs("alertRadius")]
        [SerializeField] private float _alertRadius = 12f;
        public float alertRadius { get => _alertRadius; set => _alertRadius = value; }

        public EnemyState CurrentState { get; private set; } = EnemyState.Idle;
        public AttackPhase CurrentAttackPhase { get; private set; } = AttackPhase.None;
        public bool IsDead => healthSystem != null && healthSystem.IsDead;
        public bool IsStaggered => Time.time < _staggerUntil;
        public Transform Target => _target;
        public string InteractPrompt => enemyData != null ? $"{enemyData.enemyName} — hostile" : "Enemy";

        /// <summary>Fired when the wind-up starts (seconds until the strike).</summary>
        public event Action<float> OnTelegraph;
        /// <summary>Fired on the strike frame (true when the player was hit).</summary>
        public event Action<bool> OnStrike;
        public event Action<float> OnHurt;
        public event Action OnDeath;

        private readonly EnemyPerception perception = new();
        private EnemyMotor motor;
        private Transform _target => perception.Target;
        private IDamageable _targetDamageable => perception.Damageable;

        private Vector3 _spawnPoint;
        private Vector3 _patrolTarget;
        private float _attackTimer;
        private float _idleTimer;
        private float _phaseTimer;
        private float _staggerUntil;
        private bool _strikeResolved;
        private const float IdleDurationMin = 1f;
        private const float IdleDurationMax = 3f;
        private const float AttackRangeHysteresis = 1.2f;
        private const float StaggerCooldown = 1.2f;
        private float _nextStaggerTime;

        // Alerting walks a registry rather than Physics.OverlapSphere: enemies are few,
        // and this avoids both an allocation per sighting and a dependency on collider layers.
        private static readonly System.Collections.Generic.List<EnemyAI> Active =
            new System.Collections.Generic.List<EnemyAI>();

        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);

        private void Awake()
        {
            motor = new EnemyMotor(transform, GetComponent<NavMeshAgent>());
        }

        private void Start()
        {
            _spawnPoint = transform.position;

            motor.Initialize(enemyData);

            if (healthSystem == null) healthSystem = GetComponent<HealthSystem>();
            if (healthSystem != null && enemyData != null)
            {
                healthSystem.Initialize(enemyData.maxHealth);
                healthSystem.OnDied += HandleDeath;
            }

            SetState(EnemyState.Idle);
            EnemySpawnedEvent.Publish(this);
        }

        private void OnDestroy()
        {
            if (healthSystem != null)
                healthSystem.OnDied -= HandleDeath;
        }

        private void Update()
        {
            if (IsDead) return;
            if (enemyData == null) return;

            perception.AcquirePlayer();
            _attackTimer -= Time.deltaTime;

            if (IsStaggered && CurrentState != EnemyState.Attack)
            {
                motor.Stop();
                return;
            }

            StateFor(CurrentState).Tick(this);
            if (!motor.UsesAgent) motor.Step(enemyData.moveSpeed, !IsStaggered && CurrentState != EnemyState.Attack);
        }

        private void SetState(EnemyState next)
        {
            CurrentState = next;
            CurrentAttackPhase = AttackPhase.None;
            StateFor(next).Enter(this);
        }

        // --- Alerting ---

        /// <summary>
        /// Calls unaware allies in when this enemy spots the player. Fighting one guard
        /// while three identical ones stand idle a few metres away read as broken; a pack
        /// that answers a sighting also makes stealth and positioning matter.
        /// </summary>
        private void AlertNearbyAllies()
        {
            if (alertRadius <= 0f || _target == null) return;
            float sqrRadius = alertRadius * alertRadius;
            for (int i = 0; i < Active.Count; i++)
            {
                var ally = Active[i];
                if (ally == null || ally == this || ally.IsDead) continue;
                // Only the unaware are worth calling — anyone already engaged stays on their own target.
                if (ally.CurrentState != EnemyState.Idle && ally.CurrentState != EnemyState.Patrol) continue;
                if ((ally.transform.position - transform.position).sqrMagnitude > sqrRadius) continue;
                ally.ReceiveAlert(_target);
            }
        }

        /// <summary>
        /// Joins an ally's fight. Deliberately does not alert further allies: one sighting
        /// pulls one ring of neighbours, instead of cascading across the whole level.
        /// </summary>
        private void ReceiveAlert(Transform alertTarget)
        {
            if (IsDead || alertTarget == null) return;
            perception.Focus(alertTarget);
            SetState(EnemyState.Chase);
        }
    }
}
