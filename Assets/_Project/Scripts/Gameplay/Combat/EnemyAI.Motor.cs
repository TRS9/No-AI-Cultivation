using System;
using UnityEngine;
using UnityEngine.AI;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;

namespace CultivationGame.Systems
{
    internal sealed class EnemyMotor
    {
        private readonly Transform transform;
        private readonly NavMeshAgent _agent;
        private readonly int _groundMask = (1 << PhysicsLayers.Terrain) | 1;
        private Vector3 _directDestination;
        private bool _hasDirectDestination;
        public bool UsesAgent { get; private set; }

        public EnemyMotor(Transform root, NavMeshAgent agent)
        {
            transform = root;
            _agent = agent;
        }

        public void Initialize(EnemyData data)
        {
            UsesAgent = _agent && _agent.enabled && _agent.isOnNavMesh;
            if (!_agent) return;
            if (data)
            {
                _agent.speed = data.moveSpeed;
                _agent.updateRotation = false;
                _agent.stoppingDistance = Mathf.Max(.2f, data.attackRange * .7f);
            }
            if (!UsesAgent) _agent.enabled = false;
        }

        public void Disable()
        {
            if (_agent) _agent.enabled = false;
        }

        public void NavigateTo(Vector3 destination)
        {
            if (UsesAgent)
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

        public void Stop()
        {
            if (UsesAgent)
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

        public bool HasArrivedAtDestination()
        {
            if (UsesAgent)
            {
                if (_agent == null) return false;
                return !_agent.pathPending && _agent.remainingDistance <= _agent.stoppingDistance;
            }
            if (!_hasDirectDestination) return true;
            Vector3 d = _directDestination - transform.position; d.y = 0f;
            return d.sqrMagnitude <= 0.36f;
        }

        private Vector3 _directVelocity;

        public void Step(float speed, bool canMove)
        {
            Vector3 velocity = Vector3.zero;
            if (_hasDirectDestination && canMove)
            {
                Vector3 d = _directDestination - transform.position; d.y = 0f;
                if (d.sqrMagnitude > 0.36f)
                {
                    velocity = d.normalized * speed;
                    // Simple obstacle avoidance: if blocked ahead, slide sideways.
                    if (Physics.SphereCast(transform.position + Vector3.up * 0.6f, 0.35f, d.normalized, out RaycastHit block, 0.9f,
                        _groundMask, QueryTriggerInteraction.Ignore)
                        && Vector3.Dot(block.normal, Vector3.up) < 0.6f)
                        velocity = Vector3.Cross(Vector3.up, d.normalized) * speed;
                }
                else _hasDirectDestination = false;
            }
            _directVelocity = Vector3.MoveTowards(_directVelocity, velocity, 12f * Time.deltaTime);
            Vector3 next = transform.position + _directVelocity * Time.deltaTime;
            // Stick to the ground.
            if (Physics.Raycast(next + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 4f, _groundMask,
                QueryTriggerInteraction.Ignore))
                next.y = hit.point.y;
            transform.position = next;
        }

        private Vector3 CurrentVelocity => UsesAgent && _agent != null ? _agent.velocity : _directVelocity;

        /// <summary>
        /// Smoothly rotates the enemy along its current movement direction.
        /// </summary>
        public void RotateAlongPath()
        {
            var v = CurrentVelocity;
            if (v.sqrMagnitude > 0.01f)
                LookAt(transform.position + v);
        }

        public void LookAt(Vector3 target, float speed = 10f)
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
