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
    public class EnemyAI : MonoBehaviour, IDamageable, IInteractPrompt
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
            GameDataEvents.RaiseEnemySpawned(this);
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

        // --- Idle ---

        private void UpdateIdle()
        {
            _idleTimer -= Time.deltaTime;

            if (CanDetectTarget())
            {
                SetState(EnemyState.Chase);
                AlertNearbyAllies();
                return;
            }

            if (_idleTimer <= 0f)
            {
                SetState(EnemyState.Patrol);
            }
        }

        // --- Patrol ---

        private void UpdatePatrol()
        {
            if (CanDetectTarget())
            {
                SetState(EnemyState.Chase);
                AlertNearbyAllies();
                return;
            }

            if (HasArrivedAtDestination())
            {
                SetState(EnemyState.Idle);
            }

            RotateAlongPath();
        }

        private void PickPatrolTarget()
        {
            Vector2 randomOffset = UnityEngine.Random.insideUnitCircle * enemyData.patrolRadius;
            Vector3 candidate = _spawnPoint + new Vector3(randomOffset.x, 0f, randomOffset.y);

            // Snap patrol target to a valid NavMesh position
            if (_useAgent && NavMesh.SamplePosition(candidate, out NavMeshHit hit, enemyData.patrolRadius, NavMesh.AllAreas))
                _patrolTarget = hit.position;
            else
                _patrolTarget = candidate;
        }

        // --- Chase ---

        private void UpdateChase()
        {
            if (_target == null || !CanDetectTarget())
            {
                // Lost target — check if too far from spawn
                float sqrDistFromSpawn = (transform.position - _spawnPoint).sqrMagnitude;
                SetState(sqrDistFromSpawn > enemyData.leashRange * enemyData.leashRange ? EnemyState.Return : EnemyState.Idle);
                return;
            }

            float sqrDistToTarget = (transform.position - _target.position).sqrMagnitude;

            // Leash check
            float sqrDistFromHome = (transform.position - _spawnPoint).sqrMagnitude;
            if (sqrDistFromHome > enemyData.leashRange * enemyData.leashRange)
            {
                SetState(EnemyState.Return);
                return;
            }

            float engageRange = IsRanged ? enemyData.preferredRange : enemyData.attackRange;

            if (sqrDistToTarget <= engageRange * engageRange && _attackTimer <= 0f)
            {
                SetState(EnemyState.Attack);
                return;
            }

            if (IsRanged)
            {
                // A caster wants the gap open. Back off when the player crowds it, hold
                // position in the band, and close only when out of throwing distance.
                float tooClose = engageRange * 0.6f;
                if (sqrDistToTarget < tooClose * tooClose)
                {
                    Vector3 away = transform.position - _target.position; away.y = 0f;
                    if (away.sqrMagnitude > 0.01f)
                        NavigateTo(transform.position + away.normalized * engageRange);
                }
                else if (sqrDistToTarget > engageRange * engageRange) NavigateTo(_target.position);
                else StopMoving();
                LookAt(_target.position);
                return;
            }

            // Update destination each frame since the player is moving
            if (sqrDistToTarget > enemyData.attackRange * enemyData.attackRange * 0.6f)
                NavigateTo(_target.position);
            else
                StopMoving();
            LookAt(_target.position);
        }

        // --- Attack (telegraphed) ---

        private void BeginAttack()
        {
            CurrentAttackPhase = AttackPhase.Windup;
            _phaseTimer = enemyData.windupTime;
            _strikeResolved = false;
            OnTelegraph?.Invoke(enemyData.windupTime);
        }

        private void UpdateAttack()
        {
            if (_target == null || (_targetDamageable != null && _targetDamageable.IsDead))
            {
                SetState(EnemyState.Idle);
                return;
            }

            _phaseTimer -= Time.deltaTime;
            switch (CurrentAttackPhase)
            {
                case AttackPhase.Windup:
                    // Track the player during the wind-up so the tell stays readable, then commit.
                    LookAt(_target.position, 6f);
                    if (_phaseTimer <= 0f)
                    {
                        CurrentAttackPhase = AttackPhase.Strike;
                        _phaseTimer = enemyData.strikeTime;
                    }
                    break;
                case AttackPhase.Strike:
                    if (!_strikeResolved)
                    {
                        _strikeResolved = true;
                        bool hit = ResolveStrike();
                        OnStrike?.Invoke(hit);
                    }
                    if (_phaseTimer <= 0f)
                    {
                        CurrentAttackPhase = AttackPhase.Recover;
                        _phaseTimer = enemyData.recoverTime;
                    }
                    break;
                case AttackPhase.Recover:
                    if (_phaseTimer <= 0f)
                    {
                        CurrentAttackPhase = AttackPhase.None;
                        _attackTimer = enemyData.attackCooldown;
                        float sqrDist = (transform.position - _target.position).sqrMagnitude;
                        float extended = (IsRanged ? enemyData.preferredRange : enemyData.attackRange) * AttackRangeHysteresis;
                        SetState(sqrDist > extended * extended ? EnemyState.Chase : EnemyState.Idle);
                        _idleTimer = 0.15f; // brief pause, then chase/attack again
                    }
                    break;
            }
        }

        /// <summary>True when this enemy fights at range instead of in melee.</summary>
        public bool IsRanged => enemyData != null && enemyData.archetype == EnemyArchetype.Ranged;

        /// <summary>Applies the strike to the player if still in range and inside the arc.</summary>
        private bool ResolveStrike()
        {
            if (_target == null) return false;

            // A caster throws instead of swinging. The bolt carries the damage, so the hit
            // is decided on impact rather than here — and the player can still sidestep it.
            if (IsRanged)
            {
                Vector3 origin = transform.position + Vector3.up * 1.1f;
                Vector3 aim = _target.position + Vector3.up * 0.9f;
                EnemyProjectile.Launch(origin, aim, enemyData.projectileSpeed, enemyData.damage,
                    enemyData.projectileLifetime, gameObject, enemyData.projectileColor);
                return true;
            }
            Vector3 toTarget = _target.position - transform.position; toTarget.y = 0f;
            float reach = enemyData.attackRange * 1.15f;
            if (toTarget.sqrMagnitude > reach * reach) return false;
            if (toTarget.sqrMagnitude > 0.01f && Vector3.Angle(transform.forward, toTarget) > enemyData.attackArc * 0.5f) return false;

            IDamageable damageable = _targetDamageable ?? _target.GetComponent<IDamageable>();
            if (damageable == null || damageable.IsDead) return false;
            // The player's own dodge i-frames decide whether this actually lands.
            var combat = _target.GetComponent<PlayerCombatController>();
            bool landed = combat == null || !combat.IsInvulnerable;
            damageable.TakeDamage(enemyData.damage, gameObject);
            return landed;
        }

        // --- Return ---

        private void UpdateReturn()
        {
            if (HasArrivedAtDestination())
            {
                SetState(EnemyState.Idle);
                return;
            }

            RotateAlongPath();
        }

        // --- IDamageable Implementation ---

        public void TakeDamage(float damage, GameObject attacker)
        {
            if (IsDead) return;

            // Realm gate: attackers below the required cultivation realm cannot
            // harm this enemy (they still draw aggro).
            if (enemyData != null && enemyData.minimumRealm != null && attacker != null)
            {
                var attackerStats = attacker.GetComponent<PlayerStats>();
                if (attackerStats != null &&
                    (attackerStats.currentRealm == null ||
                     attackerStats.currentRealm.realmIndex < enemyData.minimumRealm.realmIndex))
                {
                    damage = 0f;
                    GameEvents.RaiseNotification($"{enemyData.enemyName} shrugs off your blow — reach {enemyData.minimumRealm.realmName} first.", NotificationKind.Warning);
                }
            }

            if (healthSystem != null && damage > 0f)
            {
                healthSystem.TakeDamage(damage);
                GameDataEvents.RaiseEnemyDamaged(this, damage);
                OnHurt?.Invoke(damage);
                // A hit staggers and can interrupt an early wind-up (rewarding aggression), but
                // never the strike itself, and not more than once per StaggerCooldown — otherwise
                // mashing attack locks the enemy forever and it never lands a hit.
                if (enemyData != null && Time.time >= _nextStaggerTime)
                {
                    _nextStaggerTime = Time.time + StaggerCooldown;
                    _staggerUntil = Time.time + enemyData.hitStagger;
                    bool earlyWindup = CurrentState == EnemyState.Attack && CurrentAttackPhase == AttackPhase.Windup &&
                        _phaseTimer > enemyData.windupTime * 0.6f;
                    if (earlyWindup)
                    {
                        CurrentAttackPhase = AttackPhase.None;
                        _attackTimer = enemyData.attackCooldown * 0.5f;
                        CurrentState = EnemyState.Chase;
                    }
                }
            }

            // Aggro: switch target to attacker
            if (attacker != null && CurrentState != EnemyState.Dead)
            {
                _target = attacker.transform;
                _targetDamageable = attacker.GetComponent<IDamageable>();
                if (CurrentState != EnemyState.Attack)
                {
                    SetState(EnemyState.Chase);
                }
            }
        }

        // --- Death ---

        private void HandleDeath()
        {
            CurrentState = EnemyState.Dead;
            CurrentAttackPhase = AttackPhase.None;
            StopMoving();
            GameDataEvents.RaiseEnemyDied(this);
            OnDeath?.Invoke();

            // Disable colliders so player can walk through
            foreach (var col in GetComponentsInChildren<Collider>()) col.enabled = false;

            // Disable agent so it doesn't interfere with death effects
            if (_agent != null) _agent.enabled = false;

            // Destroy after short delay to allow death effects
            Destroy(gameObject, 2.5f);
        }

        // --- Helpers ---

        private void FindTarget()
        {
            if (_target != null) return;

            _target = FindPlayerTransform();
            _targetDamageable = _target != null ? _target.GetComponent<IDamageable>() : null;
        }

        private static Transform _cachedPlayer;

        private static Transform FindPlayerTransform()
        {
            if (_cachedPlayer != null) return _cachedPlayer;

            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
                _cachedPlayer = player.transform;

            return _cachedPlayer;
        }

        private bool CanDetectTarget()
        {
            if (_target == null) return false;
            // A dead player is no longer a target — enemies disengage instead of
            // standing at the corpse attacking forever.
            if (_targetDamageable != null && _targetDamageable.IsDead) return false;
            float sqrDist = (transform.position - _target.position).sqrMagnitude;
            return sqrDist <= enemyData.detectionRange * enemyData.detectionRange;
        }

        // --- Movement (NavMeshAgent or direct steering) ---

        private void NavigateTo(Vector3 destination)
        {
            if (_useAgent)
            {
                if (_agent == null || !_agent.isOnNavMesh) return;
                _agent.isStopped = false;
                _agent.SetDestination(destination);
            }
            else
            {
                _directDestination = destination;
                _hasDirectDestination = true;
            }
        }

        private void StopMoving()
        {
            if (_useAgent)
            {
                if (_agent == null || !_agent.isOnNavMesh) return;
                _agent.isStopped = true;
                _agent.ResetPath();
            }
            else
            {
                _hasDirectDestination = false;
            }
        }

        private bool HasArrivedAtDestination()
        {
            if (_useAgent)
            {
                if (_agent == null) return false;
                return !_agent.pathPending && _agent.remainingDistance <= _agent.stoppingDistance;
            }
            if (!_hasDirectDestination) return true;
            Vector3 d = _directDestination - transform.position; d.y = 0f;
            return d.sqrMagnitude <= 0.36f;
        }

        private Vector3 _directVelocity;

        private void UpdateDirectMovement()
        {
            if (IsDead || enemyData == null) return;
            Vector3 velocity = Vector3.zero;
            if (_hasDirectDestination && !IsStaggered && CurrentState != EnemyState.Attack)
            {
                Vector3 d = _directDestination - transform.position; d.y = 0f;
                if (d.sqrMagnitude > 0.36f)
                {
                    velocity = d.normalized * enemyData.moveSpeed;
                    // Simple obstacle avoidance: if blocked ahead, slide sideways.
                    if (Physics.SphereCast(transform.position + Vector3.up * 0.6f, 0.35f, d.normalized, out RaycastHit block, 0.9f, _groundMask, QueryTriggerInteraction.Ignore)
                        && Vector3.Dot(block.normal, Vector3.up) < 0.6f)
                        velocity = Vector3.Cross(Vector3.up, d.normalized) * enemyData.moveSpeed;
                }
                else _hasDirectDestination = false;
            }
            _directVelocity = Vector3.MoveTowards(_directVelocity, velocity, 12f * Time.deltaTime);
            Vector3 next = transform.position + _directVelocity * Time.deltaTime;
            // Stick to the ground.
            if (Physics.Raycast(next + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 4f, _groundMask, QueryTriggerInteraction.Ignore))
                next.y = hit.point.y;
            transform.position = next;
        }

        private Vector3 CurrentVelocity => _useAgent && _agent != null ? _agent.velocity : _directVelocity;

        /// <summary>
        /// Smoothly rotates the enemy along its current movement direction.
        /// </summary>
        private void RotateAlongPath()
        {
            var v = CurrentVelocity;
            if (v.sqrMagnitude > 0.01f)
                LookAt(transform.position + v);
        }

        private void LookAt(Vector3 target, float speed = 10f)
        {
            Vector3 direction = target - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.01f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, speed * Time.deltaTime);
            }
        }
    }
}
