using System;
using UnityEngine;
using UnityEngine.AI;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;

namespace CultivationGame.Systems
{
    public partial class EnemyAI
    {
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
                    NotificationEvent.Publish($"{enemyData.enemyName} shrugs off your blow — reach {enemyData.minimumRealm.realmName} first.", NotificationKind.Warning);
                }
            }

            if (healthSystem != null && damage > 0f)
            {
                healthSystem.TakeDamage(damage);
                EnemyDamagedEvent.Publish(this, damage);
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
            EnemyDiedEvent.Publish(this);
            OnDeath?.Invoke();

            // Disable colliders so player can walk through
            foreach (var col in GetComponentsInChildren<Collider>()) col.enabled = false;

            // Disable agent so it doesn't interfere with death effects
            if (_agent != null) _agent.enabled = false;

            // Destroy after short delay to allow death effects
            Destroy(gameObject, 2.5f);
        }
    }
}
