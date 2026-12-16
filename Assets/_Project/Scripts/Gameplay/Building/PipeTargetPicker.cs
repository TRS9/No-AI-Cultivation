using System;
using UnityEngine;
using CultivationGame.Gameplay.Factory;
using CultivationGame.Simulation.Factory;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Building
{
    /// <summary>Includes pipe picking triggers, while solid scenery still occludes machines.</summary>
    public static class PipeTargetPicker
    {
        private static readonly RaycastHit[] Hits = new RaycastHit[64];
        private static readonly HitComparer Comparer = new();

        public static bool TryPick(Ray ray, int mask, Transform ignoredRoot,
            out RaycastHit hit, out IMachineConnectable target)
        {
            hit = default;
            target = null;
            int count = Physics.RaycastNonAlloc(ray, Hits, 500f, mask, QueryTriggerInteraction.Collide);
            // Dense overlaps must not make the non-alloc buffer silently omit the nearest hit.
            var hits = count == Hits.Length
                ? Physics.RaycastAll(ray, 500f, mask, QueryTriggerInteraction.Collide) : Hits;
            if (hits != Hits) count = hits.Length;
            Array.Sort(hits, 0, count, Comparer);
            for (int i = 0; i < count; i++)
            {
                var collider = hits[i].collider;
                if (ignoredRoot != null && collider.transform.IsChildOf(ignoredRoot)) continue;
                var candidate = collider.GetComponentInParent<IMachineConnectable>();
                // Resource and interaction volumes do not block aiming. Pipe triggers do.
                if (collider.isTrigger && candidate == null) continue;
                hit = hits[i];
                target = candidate is QiConduit ? null : candidate;
                return true;
            }
            return false;
        }

        private sealed class HitComparer : System.Collections.Generic.IComparer<RaycastHit>
        {
            public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
        }
    }
}
