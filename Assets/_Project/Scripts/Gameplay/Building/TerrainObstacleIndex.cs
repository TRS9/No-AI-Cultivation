using System.Collections.Generic;
using UnityEngine;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Building
{
    /// <summary>
    /// Spatial hash of terrain tree instances. Tree colliders live inside the
    /// TerrainCollider, so a physics overlap on the terrain layer cannot tell a
    /// trunk from flat ground; this index answers "does a tree stand inside this
    /// footprint?" without touching physics. Rebuilt lazily per scene.
    /// </summary>
    public static class TerrainObstacleIndex
    {
        private struct Tree { public Vector3 position; public float radius; }

        private const float BucketSize = 8f;
        private static readonly Dictionary<Vector2Int, List<Tree>> _buckets = new();
        private static int _builtForScene = -1;
        private static int _builtTreeCount = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { _buckets.Clear(); _builtForScene = -1; _builtTreeCount = -1; }

        public static void Invalidate() { _builtForScene = -1; }

        private static void EnsureBuilt()
        {
            int scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            int count = 0;
            foreach (var t in Terrain.activeTerrains) if (t.terrainData != null) count += t.terrainData.treeInstanceCount;
            if (_builtForScene == scene && _builtTreeCount == count) return;
            _buckets.Clear();
            _builtForScene = scene;
            _builtTreeCount = count;

            foreach (var terrain in Terrain.activeTerrains)
            {
                var data = terrain.terrainData;
                if (data == null) continue;
                var prototypes = data.treePrototypes;
                var radii = new float[prototypes.Length];
                for (int i = 0; i < prototypes.Length; i++)
                {
                    float r = 0.5f;
                    var prefab = prototypes[i].prefab;
                    if (prefab != null)
                    {
                        var col = prefab.GetComponentInChildren<Collider>();
                        if (col is CapsuleCollider cap)
                            r = cap.radius * Mathf.Max(prefab.transform.localScale.x, prefab.transform.localScale.z);
                        else if (col is BoxCollider box) r = Mathf.Max(box.size.x, box.size.z) * 0.5f;
                        else if (col != null) r = Mathf.Max(col.bounds.extents.x, col.bounds.extents.z);
                    }
                    radii[i] = Mathf.Max(0.25f, r);
                }
                foreach (var instance in data.treeInstances)
                {
                    Vector3 world = Vector3.Scale(instance.position, data.size) + terrain.transform.position;
                    float radius = instance.prototypeIndex < radii.Length ? radii[instance.prototypeIndex] * instance.widthScale : 0.5f;
                    var key = Key(world);
                    if (!_buckets.TryGetValue(key, out var list)) _buckets[key] = list = new List<Tree>();
                    list.Add(new Tree { position = world, radius = radius });
                }
            }
        }

        private static Vector2Int Key(Vector3 p) => new Vector2Int(Mathf.FloorToInt(p.x / BucketSize), Mathf.FloorToInt(p.z / BucketSize));

        /// <summary>True when a tree trunk intersects the XZ rectangle described by the bounds (expanded by 'margin').</summary>
        public static bool OverlapsTree(Bounds footprint, float margin = 0.2f)
        {
            EnsureBuilt();
            if (_buckets.Count == 0) return false;
            Vector3 min = footprint.min - new Vector3(margin, 0, margin);
            Vector3 max = footprint.max + new Vector3(margin, 0, margin);
            var kmin = Key(min - Vector3.one * 2f);
            var kmax = Key(max + Vector3.one * 2f);
            for (int x = kmin.x; x <= kmax.x; x++)
                for (int z = kmin.y; z <= kmax.y; z++)
                {
                    if (!_buckets.TryGetValue(new Vector2Int(x, z), out var list)) continue;
                    foreach (var tree in list)
                    {
                        float cx = Mathf.Clamp(tree.position.x, min.x, max.x);
                        float cz = Mathf.Clamp(tree.position.z, min.z, max.z);
                        float dx = tree.position.x - cx, dz = tree.position.z - cz;
                        if (dx * dx + dz * dz <= tree.radius * tree.radius) return true;
                    }
                }
            return false;
        }

        /// <summary>Removes tree instances inside the bounds at runtime (used by tests and the slice setup).</summary>
        public static int RemoveTrees(Bounds worldBounds)
        {
            int removed = 0;
            foreach (var terrain in Terrain.activeTerrains)
            {
                var data = terrain.terrainData;
                var keep = new List<TreeInstance>();
                foreach (var tree in data.treeInstances)
                {
                    Vector3 world = Vector3.Scale(tree.position, data.size) + terrain.transform.position;
                    world.y = worldBounds.center.y;
                    if (worldBounds.Contains(world)) removed++; else keep.Add(tree);
                }
                if (removed > 0) { data.SetTreeInstances(keep.ToArray(), true); terrain.Flush(); }
            }
            Invalidate();
            return removed;
        }
    }
}
