using System;
using UnityEngine;
using UnityEngine.AI;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Gameplay.Combat;

namespace CultivationGame.Systems
{
    public partial class EnemyAI
    {
        // --- Idle ---

        private abstract class State
        {
            public virtual void Enter(EnemyAI ai) { }
            public abstract void Tick(EnemyAI ai);
        }

        private sealed class Idle : State
        {
            public override void Enter(EnemyAI ai)
            {
                ai._idleTimer = UnityEngine.Random.Range(IdleDurationMin, IdleDurationMax);
                ai.motor.Stop();
            }

            public override void Tick(EnemyAI ai) => ai.UpdateIdle();
        }

        private sealed class Patrol : State
        {
            public override void Enter(EnemyAI ai)
            {
                ai.PickPatrolTarget();
                ai.motor.NavigateTo(ai._patrolTarget);
            }

            public override void Tick(EnemyAI ai) => ai.UpdatePatrol();
        }

        private sealed class Chase : State
        {
            public override void Tick(EnemyAI ai) => ai.UpdateChase();
        }

        private sealed class Attack : State
        {
            public override void Enter(EnemyAI ai)
            {
                ai.motor.Stop();
                ai.BeginAttack();
            }

            public override void Tick(EnemyAI ai) => ai.UpdateAttack();
        }

        private sealed class ReturnHome : State
        {
            public override void Enter(EnemyAI ai) => ai.motor.NavigateTo(ai._spawnPoint);
            public override void Tick(EnemyAI ai) => ai.UpdateReturn();
        }

        private sealed class Inactive : State
        {
            public override void Tick(EnemyAI ai) { }
        }

        // All per-enemy state lives on the owner. The behaviours are shared and allocation free.
        private static readonly State IdleState = new Idle();
        private static readonly State PatrolState = new Patrol();
        private static readonly State ChaseState = new Chase();
        private static readonly State AttackState = new Attack();
        private static readonly State ReturnState = new ReturnHome();
        private static readonly State InactiveState = new Inactive();

        private static State StateFor(EnemyState state) => state switch
        {
            EnemyState.Idle => IdleState,
            EnemyState.Patrol => PatrolState,
            EnemyState.Chase => ChaseState,
            EnemyState.Attack => AttackState,
            EnemyState.Return => ReturnState,
            _ => InactiveState
        };

        private void UpdateIdle()
        {
            _idleTimer -= Time.deltaTime;

            if (perception.Detect(transform.position, enemyData.detectionRange))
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
            if (perception.Detect(transform.position, enemyData.detectionRange))
            {
                SetState(EnemyState.Chase);
                AlertNearbyAllies();
                return;
            }

            if (motor.HasArrivedAtDestination())
            {
                SetState(EnemyState.Idle);
            }

            motor.RotateAlongPath();
        }

        private void PickPatrolTarget()
        {
            Vector2 randomOffset = UnityEngine.Random.insideUnitCircle * enemyData.patrolRadius;
            Vector3 candidate = _spawnPoint + new Vector3(randomOffset.x, 0f, randomOffset.y);

            // Snap patrol target to a valid NavMesh position
            if (motor.UsesAgent && NavMesh.SamplePosition(candidate, out NavMeshHit hit, enemyData.patrolRadius, NavMesh.AllAreas))
                _patrolTarget = hit.position;
            else
                _patrolTarget = candidate;
        }

        // --- Chase ---

        private void UpdateChase()
        {
            if (_target == null || !perception.Detect(transform.position, enemyData.detectionRange))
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
                        motor.NavigateTo(transform.position + away.normalized * engageRange);
                }
                else if (sqrDistToTarget > engageRange * engageRange) motor.NavigateTo(_target.position);
                else motor.Stop();
                motor.LookAt(_target.position);
                return;
            }

            // Update destination each frame since the player is moving
            if (sqrDistToTarget > enemyData.attackRange * enemyData.attackRange * 0.6f)
                motor.NavigateTo(_target.position);
            else
                motor.Stop();
            motor.LookAt(_target.position);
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
                    motor.LookAt(_target.position, 6f);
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
            if (motor.HasArrivedAtDestination())
            {
                SetState(EnemyState.Idle);
                return;
            }

            motor.RotateAlongPath();
        }
    }
}
