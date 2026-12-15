using System.Collections.Generic;
using UnityEngine;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Realm
{
    /// <summary>A seeded walking circuit, graded before props and encounters are placed.</summary>
    public sealed class RealmTrailNetwork
    {
        public const float ClearWidth = 4.5f;
        readonly List<Vector3> points = new List<Vector3>();
        readonly List<Vector2> landmarks = new List<Vector2>();
        readonly float[,] distance;
        readonly float size;
        public IReadOnlyList<Vector3> Points => points;
        public IReadOnlyList<Vector2> Landmarks => landmarks;
        public Vector2 Exit { get; private set; }

        public RealmTrailNetwork(float[,] heights, float worldSize, float maxHeight, float waterHeight,
            Vector2 exit, int seed)
        {
            size = worldSize;
            int res = heights.GetLength(0);
            distance = new float[res, res];
            var targets = new float[res, res];
            var random = new System.Random(seed ^ 0x51a72);
            float half = size * .5f;
            float Jitter() => (float)random.NextDouble() * .14f - .07f;
            if (exit.magnitude < half * .25f) exit = new Vector2(0, half * .72f);
            Exit = Vector2.ClampMagnitude(exit, half * .76f);
            // Rotate the circuit toward the authored exit while keeping arrival at the origin.
            Vector2 forward = Exit.normalized, right = new Vector2(forward.y, -forward.x);
            Vector2 Local(float x, float z) => (right * x + forward * z) * half;
            var anchors = new[] { Vector2.zero, Local(.62f + Jitter(), -.48f + Jitter()),
                Local(.65f + Jitter(), .28f + Jitter()), Exit,
                Local(-.65f + Jitter(), .3f + Jitter()), Local(-.6f + Jitter(), -.48f + Jitter()) };
            landmarks.Add(anchors[1]); landmarks.Add(anchors[2]);
            landmarks.Add(anchors[4]); landmarks.Add(anchors[5]);

            for (int a = 0; a < anchors.Length; a++)
            {
                Vector2 p0 = anchors[(a + anchors.Length - 1) % anchors.Length], p1 = anchors[a];
                Vector2 p2 = anchors[(a + 1) % anchors.Length], p3 = anchors[(a + 2) % anchors.Length];
                int steps = Mathf.CeilToInt(Vector2.Distance(p1, p2) / 2f);
                for (int s = 0; s < steps; s++)
                {
                    float t = s / (float)steps;
                    Vector2 p = .5f * ((2f * p1) + (-p0 + p2) * t +
                        (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t +
                        (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t);
                    points.Add(new Vector3(p.x, Mathf.Max(Sample(heights, p) * maxHeight, waterHeight + 3f), p.y));
                }
            }
            // Smooth along the circuit and limit sustained climbs to an easy walking grade.
            var buffer = new float[points.Count];
            for (int pass = 0; pass < 32; pass++)
            {
                for (int i = 0; i < points.Count; i++)
                    buffer[i] = (points[(i + points.Count - 1) % points.Count].y + 2f * points[i].y + points[(i +
                        1) % points.Count].y) * .25f;
                for (int i = 0; i < points.Count; i++) SetHeight(i, buffer[i]);
            }
            // Lower high segments toward neighbours; dry minimum is preserved because
            // all initial heights are above it. Circular sweeps include the closing seam.
            for (int pass = 0; pass < points.Count; pass++)
            {
                bool changed = false;
                for (int i = 0; i < points.Count; i++)
                {
                    int j = (i + 1) % points.Count;
                    float limit = Vector2.Distance(XZ(points[i]), XZ(points[j])) * .22f;
                    if (points[i].y > points[j].y + limit) { SetHeight(i, points[j].y + limit); changed = true; }
                    if (points[j].y > points[i].y + limit) { SetHeight(j, points[i].y + limit); changed = true; }
                }
                if (!changed) break;
            }
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++) distance[z, x] = float.MaxValue;

            float cell = size / (res - 1);
            const float shoulder = 22f;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 a = points[i], b = points[(i + 1) % points.Count];
                Vector2 ab = XZ(b - a);
                int minX = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(a.x, b.x) - shoulder + half) / cell), 0, res - 1);
                int maxX = Mathf.Clamp(Mathf.CeilToInt((Mathf.Max(a.x, b.x) + shoulder + half) / cell), 0, res - 1);
                int minZ = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(a.z, b.z) - shoulder + half) / cell), 0, res - 1);
                int maxZ = Mathf.Clamp(Mathf.CeilToInt((Mathf.Max(a.z, b.z) + shoulder + half) / cell), 0, res - 1);
                for (int z = minZ; z <= maxZ; z++)
                for (int x = minX; x <= maxX; x++)
                {
                    Vector2 p = new Vector2(x * cell - half, z * cell - half);
                    float t = Mathf.Clamp01(Vector2.Dot(p - XZ(a), ab) / Mathf.Max(.001f, ab.sqrMagnitude));
                    float d = Vector2.Distance(p, XZ(a) + ab * t);
                    if (d >= distance[z, x]) continue;
                    distance[z, x] = d;
                    targets[z, x] = Mathf.Lerp(a.y, b.y, t) / maxHeight;
                }
            }
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                float t = Mathf.Clamp01((distance[z, x] - 6f) / (shoulder - 6f));
                heights[z, x] = Mathf.Lerp(targets[z, x], heights[z, x], t * t * (3f - 2f * t));
            }
            FlattenPad(heights, Vector2.zero, 13f, maxHeight);
            FlattenPad(heights, Exit, 9f, maxHeight);
            foreach (var p in landmarks) FlattenPad(heights, p, 7f, maxHeight);
            // Match wayfinding and QA data to the final, padded terrain.
            for (int i = 0; i < points.Count; i++) SetHeight(i, Sample(heights, XZ(points[i])) * maxHeight);
        }

        void FlattenPad(float[,] heights, Vector2 p, float radius, float maxHeight)
        {
            float target = Sample(heights, p);
            int res = heights.GetLength(0);
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                float d = Vector2.Distance(p, new Vector2(x / (float)(res - 1) * size - size * .5f,
                    z / (float)(res - 1) * size - size * .5f));
                if (d > radius + 14f) continue;
                float t = Mathf.Clamp01((d - radius) / 14f);
                heights[z, x] = Mathf.Lerp(target, heights[z, x], t * t * (3f - 2f * t));
            }
        }
        void SetHeight(int index, float height) { var p = points[index]; p.y = height; points[index] = p; }
        static Vector2 XZ(Vector3 p) => new Vector2(p.x, p.z);
        float Sample(float[,] map, Vector2 p)
        {
            int res = map.GetLength(0);
            float x = Mathf.Clamp((p.x / size + .5f) * (res - 1), 0, res - 1);
            float z = Mathf.Clamp((p.y / size + .5f) * (res - 1), 0, res - 1);
            int x0 = Mathf.Min((int)x, res - 2), z0 = Mathf.Min((int)z, res - 2);
            return Mathf.Lerp(Mathf.Lerp(map[z0, x0], map[z0, x0 + 1], x - x0),
                Mathf.Lerp(map[z0 + 1, x0], map[z0 + 1, x0 + 1], x - x0), z - z0);
        }
        public float DistanceAt(Vector2 p) => Sample(distance, p);
        public float PaintAt(Vector2 p)
        {
            float width = 1.7f + Mathf.PerlinNoise(p.x * .06f + 13f, p.y * .06f + 31f) * .9f;
            float t = Mathf.Clamp01((DistanceAt(p) - width) / 2.4f);
            return (1f - t * t * (3f - 2f * t)) * .7f;
        }
        public bool IsReserved(Bounds bounds)
        {
            Vector2 p = XZ(bounds.center);
            float radius = new Vector2(bounds.extents.x, bounds.extents.z).magnitude;
            if (p.magnitude < 14f + radius || Vector2.Distance(p, Exit) < 10f + radius) return true;
            foreach (var landmark in landmarks) if (Vector2.Distance(p, landmark) < 7f + radius) return true;
            return DistanceAt(p) < ClearWidth + radius;
        }
    }
}
