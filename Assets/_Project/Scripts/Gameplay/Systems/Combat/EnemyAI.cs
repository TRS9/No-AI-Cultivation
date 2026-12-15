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
        public EnemyData enemyData;

        [Header("References")]
        public HealthSystem healthSystem;

        [Header("Pack Behaviour")]
        [Tooltip("Distance at which this enemy calls nearby allies onto the player when it first " +
                 "spots them. 0 disables alerting — the enemy fights alone.")]
        public float alertRadius = 12f;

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

        private Transform _target;
        private IDamageable _targetDamageable;
        private Vector3 _spawnPoint;
        private Vector3 _patrolTarget;
        private float _attackTimer;
        private float _idleTimer;
        private float _phaseTimer;
        private float _staggerUntil;
        private bool _strikeResolved;
        private NavMeshAgent _agent;
        private bool _useAgent;
        private Vector3 _directDestination;
        private bool _hasDirectDestination;
        private LayerMask _groundMask;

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
            _agent = GetComponent<NavMeshAgent>();
            int terrain = LayerMask.NameToLayer("Terrain");
            _groundMask = terrain >= 0 ? (1 << terrain) | 1 : 1;
        }

        private void Start()
        {
            _spawnPoint = transform.position;

            _useAgent = _agent != null && _agent.enabled && _agent.isOnNavMesh;
            if (_agent != null && enemyData != null)
            {
                _agent.speed = enemyData.moveSpeed;
                _agent.updateRotation = false; // We handle rotation with smooth slerp
                _agent.stoppingDistance = Mathf.Max(0.2f, enemyData.attackRange * 0.7f);
            }
            if (_agent != null && !_useAgent) _agent.enabled = false;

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

            FindTarget();
            _attackTimer -= Time.deltaTime;

            if (IsStaggered && CurrentState != EnemyState.Attack)
            {
                StopMoving();
                return;
            }

            switch (CurrentState)
            {
                case EnemyState.Idle:
                    UpdateIdle();
                    break;
                case EnemyState.Patrol:
                    UpdatePatrol();
                    break;
                case EnemyState.Chase:
                    UpdateChase();
                    break;
                case EnemyState.Attack:
                    UpdateAttack();
                    break;
                case EnemyState.Return:
                    UpdateReturn();
                    break;
            }

            if (!_useAgent) UpdateDirectMovement();
        }

        // --- State Machine ---

        private void SetState(EnemyState newState)
        {
            CurrentState = newState;
            CurrentAttackPhase = AttackPhase.None;

            switch (newState)
            {
                case EnemyState.Idle:
                    _idleTimer = UnityEngine.Random.Range(IdleDurationMin, IdleDurationMax);
                    StopMoving();
                    break;
                case EnemyState.Patrol:
                    PickPatrolTarget();
                    NavigateTo(_patrolTarget);
                    break;
                case EnemyState.Chase:
                    // Destination is updated each frame in UpdateChase
                    break;
                case EnemyState.Attack:
                    StopMoving();
                    BeginAttack();
                    break;
                case EnemyState.Return:
                    NavigateTo(_spawnPoint);
                    break;
            }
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
            _target = alertTarget;
            _targetDamageable = alertTarget.GetComponent<IDamageable>();
            SetState(EnemyState.Chase);
        }
    }
}
