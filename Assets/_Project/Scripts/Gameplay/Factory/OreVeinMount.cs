using UnityEngine;
using CultivationGame.Gameplay.Building;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Factory
{
    /// <summary>Shared vein anchor for build previews, placement, saves and extraction.</summary>
    public static class OreVeinMount
    {
        public const float SnapDistance = 4f;
        public const float CenterTolerance = .15f;
        private static readonly Collider[] Colliders = new Collider[64];

        public static OreVein Find(Vector3 point, float radius)
        {
            int count = Physics.OverlapSphereNonAlloc(point, Mathf.Max(radius, 2f), Colliders, ~0, QueryTriggerInteraction.Collide);
            OreVein nearest = null;
            float best = radius * radius;
            for (int i = 0; i < count; i++)
            {
                var vein = Colliders[i] ? Colliders[i].GetComponentInParent<OreVein>() : null;
                if (!vein || vein.IsDepleted || !vein.VeinData || !vein.VeinData.resource) continue;
                var delta = vein.transform.position - point;
                if (Mathf.Abs(delta.y) > 4f) continue;
                float distance = delta.x * delta.x + delta.z * delta.z;
                if (distance > best) continue;
                if (nearest && Mathf.Approximately(distance, best) && vein.GetInstanceID() > nearest.GetInstanceID()) continue;
                best = distance; nearest = vein;
            }
            return nearest;
        }

        public static bool TrySnap(Vector3 point, BuildGrid grid, out Vector3 ground)
        {
            ground = point;
            var vein = Find(point, SnapDistance);
            if (!vein || !grid || !grid.SampleGround(vein.transform.position.x, vein.transform.position.z, out var hit)) return false;
            ground = new Vector3(vein.transform.position.x, hit.point.y, vein.transform.position.z);
            return true;
        }

        public static bool IsCentered(Vector3 point, OreVein vein)
        {
            if (!vein) return false;
            var delta = vein.transform.position - point;
            return delta.x * delta.x + delta.z * delta.z <= CenterTolerance * CenterTolerance;
        }
    }
}
