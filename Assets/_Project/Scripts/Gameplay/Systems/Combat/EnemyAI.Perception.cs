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
        // --- Helpers ---

        private void FindTarget()
        {
            if (_target != null) return;

            _target = FindPlayerTransform();
            _targetDamageable = _target != null ? _target.GetComponent<IDamageable>() : null;
        }

        private static Transform FindPlayerTransform()
        {
            var player = Services.PlayerObject;
            return player ? player.transform : null;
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
    }
}
