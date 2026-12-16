using UnityEngine;
using CultivationGame.Core;

namespace CultivationGame.Systems
{
    internal sealed class EnemyPerception
    {
        public Transform Target { get; private set; }
        public IDamageable Damageable { get; private set; }

        public void Focus(Transform target)
        {
            Target = target;
            Damageable = target ? target.GetComponent<IDamageable>() : null;
        }

        public void AcquirePlayer()
        {
            if (Target) return;
            var player = Services.PlayerObject;
            Focus(player ? player.transform : null);
        }

        public bool Detect(Vector3 origin, float range)
        {
            if (!Target || (Damageable != null && Damageable.IsDead)) return false;
            return (origin - Target.position).sqrMagnitude <= range * range;
        }
    }
}
