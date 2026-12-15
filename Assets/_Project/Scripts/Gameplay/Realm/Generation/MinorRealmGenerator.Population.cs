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
                g.SpawnResources(config);
                g.BuildNavigation();
                g.SpawnEnemies(config);
            }
        }

        // -------------------------------------------------------------------------
        // Ore Veins — weighted, slope-checked, spacing-enforced resource spawning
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
                    if (SampleSlope(candidate.x, candidate.y) > config.maxVeinSlopeDegrees) continue;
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

        private void SpawnResources(MinorRealmConfig config)
        {
            if (config.availableResources == null || config.availableResources.Length == 0) return;

            float safeRadius = _halfSize * 0.8f;
            float waterHeight = config.water.enabled ? config.water.waterLevel * config.maxHeight : -1f;
            var   placed      = new List<Vector2>();
            int   veinIndex   = 0;

            foreach (var entry in config.availableResources)
            {
                if (entry.oreVeinData == null || entry.oreVeinData.prefab == null) continue;

                int count       = Random.Range(entry.minCount, entry.maxCount + 1);
                int maxAttempts = count * 20;
                int attempts    = 0;
                int spawned     = 0;

                while (spawned < count && attempts < maxAttempts)
                {
                    attempts++;
                    Vector2 candidate = Random.insideUnitCircle * safeRadius;

                    if (candidate.magnitude < spawnClearRadius || _trails.DistanceAt(candidate) < 5f) continue;
                    // Most veins can be discovered from a trail; a few reward off-path exploration.
                    if (spawned < Mathf.CeilToInt(count * .7f) && _trails.DistanceAt(candidate) > 24f) continue;
                    if (HasNeighbour(placed, candidate, config.minVeinSpacing)) continue;

                    float groundY = SampleY(candidate.x, candidate.y);

                    // Skip underwater positions
                    if (groundY <= waterHeight) continue;

                    // Slope check — reject steep terrain
                    if (SampleSlope(candidate.x, candidate.y) > config.maxVeinSlopeDegrees) continue;

                    // Physics overlap check — avoid spawning inside other objects.
                    // The probe floats above the surface so the terrain collider
                    // itself never triggers a rejection.
                    Vector3 worldPos = new Vector3(candidate.x, groundY + 0.5f, candidate.y);
                    if (Physics.CheckSphere(new Vector3(candidate.x, groundY + 1.6f, candidate.y), 0.9f,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        continue;

                    // Imported deposits can have a corrective root rotation (e.g. -90 X).
                    // Replacing that with identity stood flat ore meshes on their edge.
                    var instance = TryInstantiate(entry.oreVeinData.prefab, worldPos, entry.oreVeinData.prefab.transform.localRotation,
                                                  setTerrainLayer: false);

                    if (instance != null)
                    {
                        var depositRenderers = instance.GetComponentsInChildren<Renderer>();
                        if (depositRenderers.Length > 0)
                        {
                            var depositBounds = depositRenderers[0].bounds;
                            for (int r = 1; r < depositRenderers.Length; r++) depositBounds.Encapsulate(depositRenderers[r].bounds);
                            instance.transform.position += Vector3.up * (groundY - .03f - depositBounds.min.y);
                        }
                        var oreVein = instance.GetComponent<OreVein>();
                        if (oreVein != null)
                        {
                            // Deterministic ID — the same seed regenerates the same
                            // world, so vein identity must survive regeneration for
                            // depletion state to persist across save/load.
                            oreVein.Initialize(entry.oreVeinData,
                                $"realm_{SceneTransitionData.RealmSeed}_vein_{veinIndex}");
                            veinIndex++;
                        }

                        if (_interactableLayer != -1)
                            SetLayerRecursive(instance, _interactableLayer, -1);

                        placed.Add(candidate);
                        spawned++;
                    }
                }
            }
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
