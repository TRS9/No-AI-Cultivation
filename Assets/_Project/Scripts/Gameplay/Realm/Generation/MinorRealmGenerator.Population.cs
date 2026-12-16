using System.Collections.Generic;
using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;
using Unity.AI.Navigation;
using UnityEngine.AI;
using UnityEngine.Rendering;
using CultivationGame.Gameplay.Combat;
using CultivationGame.Gameplay.Factory;
using CultivationGame.Gameplay.Interaction;
using CultivationGame.Gameplay.Save;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Realm
{
    public partial class MinorRealmGenerator
    {
        private sealed class PopulationStep : IRealmGenerationStep
        {
            public void Generate(RealmGenerationContext context)
            {
                var g = context.Generator;
                var config = context.Config;
                g.SpawnCaches(config);
                g.BuildNavigation();
                g.SpawnEnemies(config);
            }
        }

        // -------------------------------------------------------------------------
        // Crash-site caches — slope-checked, spacing-enforced loot
        // -------------------------------------------------------------------------

        /// <summary>
        /// Populates the realm with hostiles. Placed like ore veins — dry, walkable ground,
        /// clear of other objects — but held well away from the arrival point so entering a
        /// realm never drops the player straight into a fight.
        ///
        /// Each point gets an <see cref="EnemySpawner"/> rather than a bare enemy, so a
        /// cleared area repopulates and the realm stays worth returning to.
        /// </summary>
        private void SpawnEnemies(MinorRealmConfig config)
        {
            if (config.availableEnemies == null || config.availableEnemies.Length == 0) return;

            float safeRadius = _halfSize * 0.8f;
            float waterHeight = config.water.enabled ? config.water.waterLevel * config.maxHeight : -1f;
            float clearance = Mathf.Max(spawnClearRadius, config.enemySpawnClearance);
            var placed = new List<Vector2>();
            int index = 0;

            foreach (var entry in config.availableEnemies)
            {
                if (entry.enemyData == null) continue;
                var prefab = entry.prefabOverride != null ? entry.prefabOverride : entry.enemyData.prefab;
                if (prefab == null)
                {
                    // Loud rather than silent: an unmodelled enemy would otherwise just
                    // quietly never appear, and the biome would look intentionally empty.
                    Debug.LogWarning(
                        $"[MinorRealm] '{entry.enemyData.name}' has no prefab and no override — no spawn points placed for it.");
                    continue;
                }

                int count = Random.Range(entry.minCount, entry.maxCount + 1);
                int maxAttempts = Mathf.Max(1, count) * 20;
                int attempts = 0, spawned = 0;

                while (spawned < count && attempts < maxAttempts)
                {
                    attempts++;
                    Vector2 candidate = Random.insideUnitCircle * safeRadius;

                    if (candidate.magnitude < clearance) continue;
                    if (HasNeighbour(placed, candidate, config.minEnemySpacing)) continue;

                    float groundY = SampleY(candidate.x, candidate.y);
                    if (groundY <= waterHeight) continue;
                    if (SampleSlope(candidate.x, candidate.y) > config.maxCacheSlopeDegrees) continue;
                    if (!NavMesh.SamplePosition(new Vector3(candidate.x, groundY, candidate.y), out var navHit, 2f, NavMesh.AllAreas))
                        continue;

                    if (Physics.CheckSphere(new Vector3(candidate.x, groundY + 1.6f, candidate.y), 0.9f,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        continue;

                    var host = new GameObject($"EnemySpawner_{entry.enemyData.name}_{index++}");
                    host.transform.SetParent(transform, false);
                    host.transform.position = navHit.position;

                    var spawner = host.AddComponent<EnemySpawner>();
                    spawner.Configure(prefab, entry.enemyData,
                        entry.respawnSeconds > 0f ? entry.respawnSeconds : 45f);

                    placed.Add(candidate);
                    spawned++;
                }
            }

            if (index > 0) Debug.Log($"[MinorRealm] placed {index} enemy spawn point(s)");
        }

        /// <summary>
        /// Scatters wreckage caches. Minor realms are crash sites: no veins, no building, only
        /// what can be carried home. Loot is rolled here, inside the seeded generation, so a
        /// realm always regenerates the same caches with the same contents.
        /// </summary>
        private void SpawnCaches(MinorRealmConfig config)
        {
            if (config.cacheCount <= 0) return;

            float safeRadius = _halfSize * 0.8f;
            float waterHeight = config.water.enabled ? config.water.waterLevel * config.maxHeight : -1f;
            var placed = new List<Vector2>();
            int attempts = 0;
            int index = 0;

            while (index < config.cacheCount && attempts < config.cacheCount * 30)
            {
                attempts++;
                Vector2 candidate = Random.insideUnitCircle * safeRadius;
                if (candidate.magnitude < spawnClearRadius || _trails.DistanceAt(candidate) < 5f) continue;
                // Most caches can be spotted from a trail; a few reward off-path exploration.
                if (index < Mathf.CeilToInt(config.cacheCount * .7f) && _trails.DistanceAt(candidate) > 24f) continue;
                if (HasNeighbour(placed, candidate, config.minCacheSpacing)) continue;
                float groundY = SampleY(candidate.x, candidate.y);
                if (groundY <= waterHeight) continue;
                if (SampleSlope(candidate.x, candidate.y) > config.maxCacheSlopeDegrees) continue;
                if (Physics.CheckSphere(new Vector3(candidate.x, groundY + 1.6f, candidate.y), 0.9f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    continue;

                var position = new Vector3(candidate.x, groundY, candidate.y);
                var rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                var loot = LootSystem.GenerateLoot(config.cacheLoot);
                RecipeData manual = config.alternateRecipes != null && index < config.alternateRecipes.Length
                    ? config.alternateRecipes[index] : null;
                var cache = BuildCache(config, position, rotation, out var lid);
                if (cache == null) continue;
                var component = cache.GetComponent<LootCache>() ?? cache.AddComponent<LootCache>();
                // Deterministic ID — the same seed regenerates the same realm, so the
                // opened state survives save/load and revisits.
                component.Initialize($"realm_{SceneTransitionData.RealmSeed}_cache_{index}", loot, manual, lid);
                if (_interactableLayer != -1) SetLayerRecursive(cache, _interactableLayer, -1);
                placed.Add(candidate);
                index++;
            }
            if (index > 0) Debug.Log($"[MinorRealm] placed {index} crash-site cache(s)");
        }

        private GameObject BuildCache(MinorRealmConfig config, Vector3 position, Quaternion rotation, out GameObject lid)
        {
            lid = null;
            if (config.cachePrefab != null)
            {
                var instance = TryInstantiate(config.cachePrefab, position, rotation, setTerrainLayer: false);
                if (instance != null) lid = instance.transform.Find("Lid")?.gameObject;
                return instance;
            }
            // A plain crate: body and lid. The lid disappears once the cache is opened.
            var root = new GameObject("Crash Cache");
            root.transform.SetParent(transform, false);
            root.transform.SetPositionAndRotation(position, rotation);
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Body";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, .35f, 0f);
            body.transform.localScale = new Vector3(1.2f, .7f, .8f);
            lid = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lid.name = "Lid";
            lid.transform.SetParent(root.transform, false);
            lid.transform.localPosition = new Vector3(0f, .78f, 0f);
            lid.transform.localScale = new Vector3(1.28f, .16f, .88f);
            Object.Destroy(lid.GetComponent<Collider>());
            var material = CacheMaterial();
            if (material != null)
            {
                body.GetComponent<Renderer>().sharedMaterial = material;
                lid.GetComponent<Renderer>().sharedMaterial = material;
            }
            return root;
        }

        private static Material _cacheMaterial;
        private static Material CacheMaterial()
        {
            if (_cacheMaterial != null) return _cacheMaterial;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return null;
            _cacheMaterial = new Material(shader) { name = "Crash Cache", color = new Color(.55f, .42f, .22f) };
            return _cacheMaterial;
        }

        private void BuildNavigation()
        {
            Physics.SyncTransforms();
            // Terrain is generated in world coordinates even when its scene authoring
            // root has an offset. Keep the NavMesh instance at the same world origin.
            var navigation = new GameObject("Realm Navigation");
            navigation.transform.SetParent(transform);
            navigation.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var surface = navigation.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = ~((1 << 4) | (1 << 2));
            surface.overrideVoxelSize = true;
            surface.voxelSize = .3f;
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(transform, surface.layerMask, surface.useGeometry, 0,
                new List<NavMeshBuildMarkup>(), sources);
            for (int i = 0; i < sources.Count; i++)
            {
                var source = sources[i];
                if (source.component != null && source.component.GetComponentInParent<Portal>() != null)
                    source.area = 1; // Reach the arch from the ground; its roof is not a destination.
                sources[i] = source;
                if (source.shape != NavMeshBuildSourceShape.Mesh || !(source.sourceObject is Mesh mesh) || mesh.isReadable) continue;
                // Imported meshes can bake in the Editor despite being unreadable in
                // builds. Use their bounds only for navigation, keeping real colliders intact.
                source.shape = NavMeshBuildSourceShape.Box;
                source.transform *= Matrix4x4.Translate(mesh.bounds.center);
                source.size = mesh.bounds.size;
                source.sourceObject = null;
                sources[i] = source;
            }
            if (_waterHeight > 0f)
                sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.ModifierBox,
                    transform = Matrix4x4.Translate(new Vector3(0f, _waterHeight * .5f - .5f, 0f)),
                    size = new Vector3(terrainSize, _waterHeight + 1f, terrainSize), area = 1 });
            var bounds = new Bounds(new Vector3(0, _terrain.terrainData.size.y * .5f, 0),
                new Vector3(terrainSize, _terrain.terrainData.size.y + 20f, terrainSize));
            surface.navMeshData = NavMeshBuilder.BuildNavMeshData(surface.GetBuildSettings(), sources, bounds,
                Vector3.zero, Quaternion.identity);
            surface.AddData();
            if (surface.navMeshData != null) _ownedAssets.Add(surface.navMeshData);
        }
    }
}
