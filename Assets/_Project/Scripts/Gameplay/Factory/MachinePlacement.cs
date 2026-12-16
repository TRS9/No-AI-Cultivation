using UnityEngine;
using CultivationGame.Data;
using CultivationGame.Core;
using CultivationGame.Gameplay.Building;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Factory
{
    public static class MachinePlacement
    {
        /// <summary>
        /// Lowest world-space point of an object's placement volume: its non-trigger
        /// colliders (read from their local shape, so disabled ghost colliders count too),
        /// else its renderers.
        /// </summary>
        public static float BottomY(GameObject go)
        {
            bool found = false; float min = float.MaxValue;
            foreach (var c in go.GetComponentsInChildren<Collider>(true))
            {
                if (c.isTrigger || c.GetComponentInParent<SpiritPipeVisual>() != null) continue;
                float b = ColliderBottom(c);
                if (b < min) { min = b; found = true; }
            }
            if (!found)
            {
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (r is LineRenderer || r is ParticleSystemRenderer) continue;
                    if (r.bounds.min.y < min) { min = r.bounds.min.y; found = true; }
                }
            }
            return found ? min : go.transform.position.y;
        }

        private static float ColliderBottom(Collider c)
        {
            var t = c.transform;
            switch (c)
            {
                case BoxCollider box:
                {
                    float min = float.MaxValue;
                    Vector3 h = box.size * 0.5f;
                    for (int i = 0; i < 8; i++)
                    {
                        var corner = box.center + new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z
                            : h.z);
                        min = Mathf.Min(min, t.TransformPoint(corner).y);
                    }
                    return min;
                }
                case SphereCollider s:
                {
                    var scale = t.lossyScale;
                    float r = s.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
                    return t.TransformPoint(s.center).y - r;
                }
                case CapsuleCollider cap:
                {
                    var scale = t.lossyScale;
                    float r = cap.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
                    float half = cap.direction == 1 ? Mathf.Max(cap.height * 0.5f * Mathf.Abs(scale.y), r) : r;
                    return t.TransformPoint(cap.center).y - half;
                }
                default:
                    return c.enabled ? c.bounds.min.y : t.position.y;
            }
        }

        /// <summary>Moves the object so the bottom of its placement volume sits at <paramref name="groundY"/>.</summary>
        public static void SettleOnGround(GameObject go, float groundY)
        {
            float delta = groundY - BottomY(go);
            if (Mathf.Abs(delta) <= .0005f) return;
            go.transform.position += Vector3.up * delta;
            // Picking, occupancy and visibility queries may run before the next physics step.
            Physics.SyncTransforms();
        }

        /// <summary>Settles the object on the terrain sampled under its XZ position.</summary>
        public static void SettleOnGround(GameObject go, BuildGrid grid)
        {
            if (go == null || grid == null) return;
            var p = go.transform.position;
            if (grid.SampleGround(p.x, p.z, out var hit)) SettleOnGround(go, hit.point.y);
        }
    }
}
