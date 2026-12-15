using System.Collections.Generic;
using UnityEngine;

namespace CultivationGame.Core
{
    /// <summary>World-space water queries independent of render meshes and trigger callbacks.</summary>
    [ExecuteAlways]
    public sealed class WaterVolume : MonoBehaviour
    {
        public Vector2 size = new Vector2(80, 60);
        public float depth = 8f;
        public bool elliptical = true;
        [Range(0, .15f)] public float shorelineVariation;
        static readonly List<WaterVolume> volumes = new List<WaterVolume>();
        public float SurfaceHeight => transform.position.y;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRegistry() => volumes.Clear();
        void OnEnable() { if (!volumes.Contains(this)) volumes.Add(this); }
        void OnDisable() => volumes.Remove(this);

        public bool Contains(Vector3 point)
        {
            Vector3 local = transform.InverseTransformPoint(point);
            float x = local.x / Mathf.Max(.01f, size.x * .5f);
            float z = local.z / Mathf.Max(.01f, size.y * .5f);
            float angle = Mathf.Atan2(z, x);
            float radius = Mathf.Sqrt(x*x + z*z) * (1 + shorelineVariation * Mathf.Sin(angle*3)
                + shorelineVariation/3 * Mathf.Sin(angle*7 + .6f));
            return (elliptical ? radius <= 1f : Mathf.Abs(x) <= 1f && Mathf.Abs(z) <= 1f)
                && point.y <= SurfaceHeight && point.y >= SurfaceHeight - depth;
        }

        public static bool TryGetSurface(Vector3 point, out float surface)
        {
            surface = float.NegativeInfinity;
            foreach (var volume in volumes)
                if (volume && volume.isActiveAndEnabled && volume.Contains(point))
                    surface = Mathf.Max(surface, volume.SurfaceHeight);
            return !float.IsNegativeInfinity(surface);
        }
    }
}
