using System.Collections.Generic;
using UnityEngine;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Factory
{
    /// <summary>Reduces picking segments with bounded deviation from the rendered centerline.</summary>
    public static class PipePickingPath
    {
        // The 0.18 m picking radius still encloses the 0.115 m tube after reduction.
        public const float MaxDeviation = 0.04f;

        public static void Simplify(IReadOnlyList<Vector3> points, List<Vector3> result)
        {
            result.Clear();
            if (points == null || points.Count == 0) return;
            result.Add(points[0]);
            if (points.Count > 1) AppendSection(points, 0, points.Count - 1, result);
        }

        private static void AppendSection(IReadOnlyList<Vector3> points, int first, int last, List<Vector3> result)
        {
            var origin = points[first];
            var span = points[last] - origin;
            float lengthSquared = span.sqrMagnitude;
            float maxDistanceSquared = MaxDeviation * MaxDeviation;
            int split = -1;
            for (int i = first + 1; i < last; i++)
            {
                float t = lengthSquared > 0 ? Mathf.Clamp01(Vector3.Dot(points[i] - origin, span) / lengthSquared) : 0;
                float distanceSquared = (points[i] - (origin + span * t)).sqrMagnitude;
                if (distanceSquared <= maxDistanceSquared) continue;
                maxDistanceSquared = distanceSquared;
                split = i;
            }

            if (split >= 0)
            {
                AppendSection(points, first, split, result);
                AppendSection(points, split, last, result);
            }
            else result.Add(points[last]);
        }
    }
}
