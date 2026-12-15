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
