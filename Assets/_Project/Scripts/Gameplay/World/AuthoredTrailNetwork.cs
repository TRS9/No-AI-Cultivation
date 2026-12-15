using CultivationGame.Core;
using System;
using System.Collections.Generic;
using UnityEngine;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.World
{
    /// <summary>Authored world-space paths shared by terrain painting and grass clearance.</summary>
    public sealed class AuthoredTrailNetwork : MonoBehaviour
    {
        private void OnDisable() => Services.Unregister(this);

        private void OnEnable() => Services.Register(this);

        [Serializable]
        public struct Trail
        {
            public Vector3[] points;
            [Min(.1f)] public float halfWidth;
            public Trail(float width, params Vector3[] route) { halfWidth = width * .5f; points = route; }
        }

        [SerializeField] private Trail[] trails = Array.Empty<Trail>();
        private Bounds _bounds;
        private const float CellSize = 12f;
        private readonly Dictionary<Vector2Int, List<(Vector2 start, Vector2 span, float inverse, float width)>> cells = new();

        static Vector2Int Cell(Vector2 p) => Vector2Int.FloorToInt(p / CellSize);

        // Only callers looking for the trail or its first metre of shoulder use this index.
        public bool WithinShoulder(Vector2 point, float margin)
        {
            if (margin > 1) return DistanceToEdge(point) <= margin;
            if (!cells.TryGetValue(Cell(point), out var segments)) return false;
            foreach (var segment in segments)
            {
                var offset = point - segment.start;
                float t = Mathf.Clamp01(Vector2.Dot(offset, segment.span) * segment.inverse);
                float radius = segment.width + margin;
                if (radius >= 0 && (offset - t * segment.span).sqrMagnitude <= radius * radius) return true;
            }
            return false;
        }

        void IndexTrail(Trail trail)
        {
            if (trail.points == null) return;
            Vector2 pad = Vector2.one * (trail.halfWidth + 1);
            for (int i = 1; i < trail.points.Length; i++)
            {
                Vector2 a = new(trail.points[i-1].x, trail.points[i-1].z);
                Vector2 b = new(trail.points[i].x, trail.points[i].z);
                Vector2 span = b - a;
                float inverse = span.sqrMagnitude > .0001f ? 1f / span.sqrMagnitude : 0;
                var first = Cell(Vector2.Min(a,b) - pad);
                var last = Cell(Vector2.Max(a,b) + pad);
                for (int x = first.x; x <= last.x; x++)
                    for (int y = first.y; y <= last.y; y++)
                    {
                        Vector2Int key = new(x,y);
                        if (!cells.TryGetValue(key, out var list)) cells[key] = list = new();
                        list.Add((a, span, inverse, trail.halfWidth));
                    }
            }
        }
        public Trail[] Trails => trails;

        private void Awake() => RebuildBounds();
        public void SetTrails(Trail[] value) { trails = value ?? Array.Empty<Trail>(); RebuildBounds(); }

        private void RebuildBounds()
        {
            cells.Clear();
            _bounds = default;
            foreach (var trail in trails) IndexTrail(trail);
            bool first = true;
            foreach (var trail in trails)
                foreach (var point in trail.points ?? Array.Empty<Vector3>())
                {
                    var bounds = new Bounds(new Vector3(point.x,0,point.z), new Vector3(trail.halfWidth * 2 + 6,2,trail.halfWidth * 2 + 6));
                    if (first) { _bounds = bounds; first = false; } else _bounds.Encapsulate(bounds);
                }
        }

        public float DistanceToEdge(Vector2 point)
        {
            if (!_bounds.Contains(new Vector3(point.x,0,point.y))) return float.PositiveInfinity;
            float nearest = float.PositiveInfinity;
            foreach (var trail in trails)
            {
                if (trail.points == null) continue;
                for (int i = 1; i < trail.points.Length; i++)
                {
                    var a = new Vector2(trail.points[i-1].x,trail.points[i-1].z);
                    var b = new Vector2(trail.points[i].x,trail.points[i].z);
                    var span = b - a;
                    float t = span.sqrMagnitude > .0001f ? Mathf.Clamp01(Vector2.Dot(point-a,span)/span.sqrMagnitude) : 0;
                    nearest = Mathf.Min(nearest, Vector2.Distance(point,a+span*t)-trail.halfWidth);
                }
            }
            return nearest;
        }
    }
}
