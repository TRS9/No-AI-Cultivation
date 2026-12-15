using System.Collections.Generic;
using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;
using Unity.AI.Navigation;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace CultivationGame.Systems
{
    /// <summary>
    /// Procedurally generates the Minor Realm scene using a Unity Terrain.
    /// Supports biome-specific terrain shapes, logical water, caves, and multi-biome Voronoi zones.
    /// Runs in Awake (order -90) so it finishes before SceneEntryPoint.Start()
    /// positions the player.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class MinorRealmGenerator : MonoBehaviour
    {
        private void OnDisable() => Services.Unregister(this);

        private void OnEnable() => Services.Register(this);

        [Header("Biome Configs — assign one per biome")]
        [SerializeField] [Tooltip("Array of biome configuration assets; the generator selects one based on the loaded realm's biome type.")] private MinorRealmConfig[] biomeConfigs;

        [Header("Shared Prefabs")]
        [SerializeField] [Tooltip("Prefab instantiated as the exit portal at the realm boundary.")] private GameObject exitPortalPrefab;

        [Header("World Settings")]
        [SerializeField] [Tooltip("Width and depth of the generated terrain in world units.")] private int   terrainSize         = 400;
        [SerializeField] [Tooltip("Resolution of the terrain heightmap; must be 2^n+1 (e.g. 257, 513).")] private int   heightmapResolution = 257;
        [SerializeField] [Tooltip("Local offset from terrain centre where the exit portal is placed.")] private Vector3 exitPortalOffset  = new Vector3(0f, 0f, 160f);

        [Header("Spawn Safety")]
        [SerializeField] [Tooltip("Radius in world units that must be free of obstacles around the player spawn point.")] private float spawnClearRadius = 12f;

        private Terrain _terrain;
        private float   _halfSize;
        private int     _terrainLayer;
        private int     _interactableLayer;
        private BiomeZoneMap _zoneMap;
        private RealmTrailNetwork _trails;
        private float _waterHeight;
        private readonly List<Object> _ownedAssets = new List<Object>();
        public BiomeType BiomeAt(Vector3 pos) => _zoneMap != null
            ? _zoneMap.GetBiomeAt(pos.x, pos.z, _halfSize) : SceneTransitionData.RealmBiome;
        public RealmTrailNetwork Trails => _trails;
        public float BiomeWeightAt(BiomeType biome, Vector2 worldPosition)
            => _zoneMap != null ? _zoneMap.WeightAt(biome, worldPosition, _halfSize)
                : (SceneTransitionData.RealmBiome == biome ? 1f : 0f);

        // -------------------------------------------------------------------------

        private void Awake()
        {
            var config = FindConfig(SceneTransitionData.RealmBiome);
            // Portals and legacy saves can name biomes that have no authored config
            // yet. Generate an available biome instead of stranding the player in
            // an empty scene without an exit, and persist the biome actually used.
            if (config == null && biomeConfigs != null)
            {
                foreach (var candidate in biomeConfigs)
                    if (candidate != null) { config = candidate; break; }
                if (config != null)
                {
                    Debug.LogWarning($"[MinorRealmGenerator] Biome {SceneTransitionData.RealmBiome} is not configured; using {config.biome}.");
                    SceneTransitionData.SetRealm(config.biome, SceneTransitionData.RealmSeed);
                }
            }
            if (config == null)
            {
                Debug.LogWarning($"[MinorRealmGenerator] No config found for biome {SceneTransitionData.RealmBiome}");
                return;
            }

            _halfSize          = terrainSize / 2f;
            _waterHeight = config.water.enabled ? config.water.waterLevel * config.maxHeight : -1f;
            _terrainLayer      = LayerMask.NameToLayer("Terrain");
            _interactableLayer = LayerMask.NameToLayer("Interactable");

            Random.InitState(SceneTransitionData.RealmSeed);

            DetermineMultiBiome(config);
            _terrain = GenerateTerrain(config);
            GenerateWater(config);
            GenerateCaves(config);

            var poiCenters = GeneratePOIs(config);
            GenerateDecorations(config, poiCenters);

            PlaceExitPortal();
            CreateTrailLandmarks(config);
            Physics.SyncTransforms();
            SpawnResources(config);
            BuildNavigation();
            SpawnEnemies(config);
            ApplyAtmosphere(config);

            // Queries below run in Awake, before the first physics tick has seen the
            // generated terrain and prop transforms.
            Physics.SyncTransforms();
            Vector3 spawnPos = FindSpawnPosition(config);
            SceneTransitionData.SetDestination(spawnPos);

        }

        // -------------------------------------------------------------------------
        // Spawn Position — find dry land above water
        // -------------------------------------------------------------------------

        private Vector3 FindSpawnPosition(MinorRealmConfig config)
        {
            float waterHeight = config.water.enabled ? config.water.waterLevel * config.maxHeight : -1f;
            float searchRadius = _halfSize * 0.7f;
            float maxSlope = 30f;

            // Try center first
            float centerY = SampleY(0f, 0f);
            if (centerY > waterHeight && HasWalkableArrival(0f, 0f, waterHeight, maxSlope)
                && !SpawnObstructed(0f, centerY, 0f))
                return new Vector3(0f, centerY + 1.5f, 0f);

            // Spiral search outward
            for (float r = 15f; r < searchRadius; r += 10f)
            {
                int steps = Mathf.Max(8, (int)(r * 0.5f));
                for (int i = 0; i < steps; i++)
                {
                    float angle = (i / (float)steps) * Mathf.PI * 2f;
                    float x = Mathf.Cos(angle) * r;
                    float z = Mathf.Sin(angle) * r;

                    float y = SampleY(x, z);
                    if (y <= waterHeight) continue;
                    if (!HasWalkableArrival(x, z, waterHeight, maxSlope)) continue;
                    if (SpawnObstructed(x, y, z)) continue;

                    return new Vector3(x, y + 1.5f, z);
                }
            }

            // Fallback — center clamped above water
            float fallbackY = Mathf.Max(SampleY(0f, 0f), waterHeight) + 1.5f;
            return new Vector3(0f, fallbackY, 0f);
        }

        /// <summary>
        /// True when decorations/props occupy the candidate spawn spot. The sphere
        /// floats above the surface so the terrain collider itself is not detected,
        /// while prop colliders extending upward are.
        /// </summary>
        private bool SpawnObstructed(float x, float groundY, float z)
        {
            foreach (var collider in Physics.OverlapSphere(new Vector3(x, groundY + 3f, z), 2.5f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                // The persistent player still occupies their previous realm's position
                // during Awake. They must not reject their own arrival clearing.
                if (collider.GetComponentInParent<CultivationGame.Player.PlayerLocomotion>() != null) continue;
                if (collider.gameObject.scene != gameObject.scene) continue;
                return true;
            }
            return false;
        }

        // A flat pixel on a cliff edge is not a safe arrival. Require room to walk
        // several steps in every direction before the player meets steep terrain.
        private bool HasWalkableArrival(float x, float z, float waterHeight, float maxSlope)
        {
            float center = SampleY(x, z);
            if (center <= waterHeight || SampleSlope(x, z) > maxSlope) return false;
            for (int ring = 1; ring <= 2; ring++)
            {
                float radius = ring * 4f;
                for (int i = 0; i < 8; i++)
                {
                    float angle = i * Mathf.PI / 4f;
                    float sx = x + Mathf.Cos(angle) * radius, sz = z + Mathf.Sin(angle) * radius;
                    float height = SampleY(sx, sz);
                    if (height <= waterHeight || Mathf.Abs(height - center) > radius * .45f || SampleSlope(sx, sz) > maxSlope)
                        return false;
                }
            }
            return true;
        }

        // -------------------------------------------------------------------------
        // Multi-Biome
        // -------------------------------------------------------------------------

        private void DetermineMultiBiome(MinorRealmConfig config)
        {
            if (!config.multiBiome.allowMultiBiome) return;
            if (Random.value > config.multiBiome.multiBiomeChance) return;
            if (config.multiBiome.secondaryBiomes == null ||
                config.multiBiome.secondaryBiomes.Length == 0) return;

            int cellCount = Mathf.Max(3, config.multiBiome.voronoiCellCount);
            var centers = new Vector2[cellCount];

            centers[0] = new Vector2(0.5f + Random.Range(-0.1f, 0.1f),
                                     0.5f + Random.Range(-0.1f, 0.1f));

            for (int i = 1; i < cellCount; i++)
                centers[i] = new Vector2(Random.Range(0.05f, 0.95f), Random.Range(0.05f, 0.95f));

            var cellBiomes = new BiomeType[cellCount];
            cellBiomes[0] = config.biome;
            var secondary = config.multiBiome.secondaryBiomes;
            for (int i = 1; i < cellCount; i++)
                cellBiomes[i] = secondary[Random.Range(0, secondary.Length)];

            int blendRadius = Mathf.Max(5, config.multiBiome.blendRadius);
            HeightmapBuilder.BuildVoronoiMap(heightmapResolution, centers, blendRadius,
                                              out var indices, out var weights);

            _zoneMap = new BiomeZoneMap(indices, weights, cellBiomes, heightmapResolution);
        }

        // -------------------------------------------------------------------------
        // Terrain
        // -------------------------------------------------------------------------

        private Terrain GenerateTerrain(MinorRealmConfig config)
        {
            var terrainData = new TerrainData
            {
                heightmapResolution = heightmapResolution,
            };
            terrainData.size = new Vector3(terrainSize, config.maxHeight, terrainSize);
            _ownedAssets.Add(terrainData);

            float offX = Random.Range(0f, 1000f);
            float offZ = Random.Range(0f, 1000f);

            int   res = heightmapResolution;
            float[,] heights;

            if (_zoneMap != null)
            {
                var uniqueBiomes    = _zoneMap.GetUniqueBiomes();
                var perBiomeHeights = new Dictionary<BiomeType, float[,]>();

                foreach (var biome in uniqueBiomes)
                {
                    var biomeConfig = FindConfig(biome);
                    if (biomeConfig == null) biomeConfig = config;

                    perBiomeHeights[biome] = HeightmapBuilder.Build(
                        res, biomeConfig.shapeProfile, offX, offZ, biome);
                }

                heights = _zoneMap.BlendHeightmaps(perBiomeHeights);
            }
            else
            {
                heights = HeightmapBuilder.Build(res, config.shapeProfile, offX, offZ, config.biome);
            }

            // Post-processing
            if (config.shapeProfile.terraceSteps > 0)
                HeightmapBuilder.ApplyTerracing(heights,
                    config.shapeProfile.terraceSteps, config.shapeProfile.terraceSharpness);

            // Smooth after terracing to soften hard cliff edges while keeping shelf shapes
            HeightmapBuilder.SmoothHeightmap(heights, config.postTerraceSmoothIterations);

            // Raise terrain at map edges so water stays interior — use configurable width
            if (config.water.enabled)
            {
                float falloff = config.edgeFalloffWidth;
                float raiseTarget = config.water.waterLevel + 0.15f;
                HeightmapBuilder.ApplyEdgeFalloff(heights, res, falloff, raiseTarget);
            }

            // Carve lake basins AFTER edge falloff — Min() always wins over raised edges
            if (config.water.enabled && config.water.lakeCount > 0)
            {
                float radius = config.water.lakeRadius > 0.01f ? config.water.lakeRadius : 0.08f;
                float depth  = config.water.lakeDepth  > 0.01f ? config.water.lakeDepth  : 0.15f;
                var lakeCenters = new List<Vector2>();
                for (int attempt = 0; attempt < config.water.lakeCount * 40 && lakeCenters.Count < config.water.lakeCount; attempt++)
                {
                    var p = new Vector2(Random.Range(.18f, .82f), Random.Range(.18f, .82f));
                    if (Vector2.Distance(p, Vector2.one * .5f) * terrainSize < radius * terrainSize + spawnClearRadius) continue;
                    bool gentle = true;
                    for (int ring = 0; ring < 9; ring++)
                    {
                        float angle = ring * Mathf.PI / 4f;
                        var q = p + (ring == 8 ? Vector2.zero : new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
                        int x = Mathf.Clamp(Mathf.RoundToInt(q.x * (res - 1)), 0, res - 1);
                        int z = Mathf.Clamp(Mathf.RoundToInt(q.y * (res - 1)), 0, res - 1);
                        if ((heights[z, x] - config.water.waterLevel) * config.maxHeight > radius * terrainSize * .38f)
                            { gentle = false; break; }
                    }
                    if (gentle && !HasNeighbour(lakeCenters, p, radius * 1.7f)) lakeCenters.Add(p);
                }
                HeightmapBuilder.CarveLakeBasins(heights, res, lakeCenters.ToArray(), radius,
                    config.water.waterLevel, depth);
            }

            // Beach flattening AFTER lake carving so lake shores also get a gentle slope
            if (config.water.enabled && config.water.beachBandWidth > 0f)
                HeightmapBuilder.ApplyBeachFlattening(heights, config.water.waterLevel,
                    config.water.beachBandWidth, config.water.beachFlattenStrength);

            // Extra smoothing focused on the shore band — keeps cliffs crisp elsewhere
            if (config.water.enabled)
                HeightmapBuilder.SmoothNearWaterLevel(heights, config.water.waterLevel,
                    config.water.beachBandWidth + 0.05f, 3);

            // Final smoothing pass — softens all remaining sharp transitions
            float wl = config.water.enabled ? config.water.waterLevel : -1f;
            HeightmapBuilder.SmoothHeightmap(heights, config.smoothingIterations, wl);

            _trails = new RealmTrailNetwork(heights, terrainSize, config.maxHeight, _waterHeight,
                new Vector2(exitPortalOffset.x, exitPortalOffset.z), SceneTransitionData.RealmSeed);

            terrainData.SetHeights(0, 0, heights);

            // Compute slope map for texture blending
            var slopeMap = HeightmapBuilder.ComputeSlopeMap(heights, res, config.maxHeight, terrainSize);

            ApplyRealmSplatmap(terrainData, config, slopeMap);

            var go = Terrain.CreateTerrainGameObject(terrainData);
            go.name = "Terrain";
            go.transform.SetParent(transform);
            go.transform.position = new Vector3(-_halfSize, 0f, -_halfSize);

            if (_terrainLayer != -1)
                go.layer = _terrainLayer;

            var terrain = go.GetComponent<Terrain>();
            terrain.heightmapPixelError = 3f;
            terrain.basemapDistance = terrainSize * 2f;
            return terrain;
        }

        private void ApplyRealmSplatmap(TerrainData data, MinorRealmConfig config, float[,] slopes)
        {
            var layers = new List<TerrainLayer>();
            var biomes = _zoneMap != null ? _zoneMap.CellBiomes : new[] { config.biome };
            var indices = new int[biomes.Length];
            int AddLayer(TerrainLayer layer)
            {
                if (layer == null) return -1;
                int index = layers.IndexOf(layer);
                if (index >= 0) return index;
                layers.Add(layer); return layers.Count - 1;
            }
            for (int i = 0; i < biomes.Length; i++)
            {
                var c = FindConfig(biomes[i]) ?? config;
                var layer = c.terrainLayers != null && c.terrainLayers.Length > 0 ? c.terrainLayers[0] : null;
                indices[i] = AddLayer(layer);
            }
            int cliff = AddLayer(config.cliffTerrainLayer), trail = AddLayer(config.trailTerrainLayer);
            if (layers.Count == 0) return;
            data.terrainLayers = layers.ToArray();
            int res = data.alphamapResolution;
            var maps = new float[res, res, layers.Count];
            var weights = new float[biomes.Length];
            int hmRes = slopes.GetLength(0);
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                float nx = x / (float)(res - 1), nz = z / (float)(res - 1);
                var p = new Vector2((nx - .5f) * terrainSize, (nz - .5f) * terrainSize);
                if (_zoneMap != null) _zoneMap.GetBlendWeightsAt(p.x, p.y, _halfSize, weights);
                else weights[0] = 1f;
                for (int c = 0; c < weights.Length; c++) maps[z, x, Mathf.Max(0, indices[c])] += weights[c];
                float hx = nx * (hmRes - 1), hz = nz * (hmRes - 1);
                int ix = Mathf.Min((int)hx, hmRes - 2), iz = Mathf.Min((int)hz, hmRes - 2);
                float slope = Mathf.Lerp(Mathf.Lerp(slopes[iz, ix], slopes[iz, ix + 1], hx - ix),
                    Mathf.Lerp(slopes[iz + 1, ix], slopes[iz + 1, ix + 1], hx - ix), hz - iz);
                float rock = cliff < 0 ? 0f : ComputeCliffBlend(slope, config.slopeTextureThreshold, config.slopeBlendRange);
                float path = trail < 0 ? 0f : _trails.PaintAt(p);
                for (int l = 0; l < layers.Count; l++) maps[z, x, l] *= (1f - rock) * (1f - path);
                if (cliff >= 0) maps[z, x, cliff] += rock * (1f - path);
                if (trail >= 0) maps[z, x, trail] += path;
            }
            data.SetAlphamaps(0, 0, maps);
        }


        private static float ComputeCliffBlend(float slopeDegrees, float threshold, float blendRange)
        {
            if (slopeDegrees <= threshold) return 0f;
            float t = Mathf.Clamp01((slopeDegrees - threshold) / Mathf.Max(blendRange, 0.01f));
            return t * t * (3f - 2f * t); // smoothstep
        }

        // -------------------------------------------------------------------------
        // Water — single plane at water level
        // -------------------------------------------------------------------------

        private void GenerateWater(MinorRealmConfig config)
        {
            if (!config.water.enabled || config.water.waterPrefab == null) return;

            float waterY = config.water.waterLevel * config.maxHeight;
            var water = Instantiate(config.water.waterPrefab,
                new Vector3(0f, waterY, 0f), Quaternion.identity, transform);

            // Account for prefab's base mesh size (Unity Plane = 10x10, Quad = 1x1).
            // Measure actual renderer bounds to scale correctly.
            var renderers = water.GetComponentsInChildren<Renderer>();
            var renderer = renderers.Length > 0 ? renderers[0] : null;
            if (renderer != null)
            {
                if (config.waterMaterial != null)
                {
                    var material = new Material(config.waterMaterial);
                    var data = _terrain.terrainData;
                    int res = data.heightmapResolution;
                    var heights = data.GetHeights(0, 0, res, res);
                    var texture = new Texture2D(res, res, TextureFormat.RFloat, false, true);
                    texture.wrapMode = TextureWrapMode.Clamp;
                    var colors = new Color[res * res];
                    for (int z = 0; z < res; z++)
                    for (int x = 0; x < res; x++) colors[z * res + x] = new Color(heights[z, x] * data.size.y, 0, 0, 1);
                    texture.SetPixels(colors); texture.Apply(false, true);
                    material.SetTexture(ShaderIds.RealmHeightmap, texture);
                    material.SetFloat(ShaderIds.RealmSize, terrainSize);
                    material.SetFloat(ShaderIds.WaterHeight, waterY);
                    foreach (var surface in renderers) surface.sharedMaterial = material;
                    _ownedAssets.Add(material); _ownedAssets.Add(texture);
                }
                var bounds = renderer.bounds;
                foreach (var surface in renderers) bounds.Encapsulate(surface.bounds);
                var scale = water.transform.localScale;
                if (bounds.size.x > .01f && bounds.size.z > .01f)
                    water.transform.localScale = new Vector3(scale.x * terrainSize / bounds.size.x,
                        scale.y, scale.z * terrainSize / bounds.size.z);
            }
            else
            {
                water.transform.localScale = new Vector3(terrainSize, 1f, terrainSize);
            }

            foreach (var existing in water.GetComponentsInChildren<Collider>()) existing.enabled = false;
            if (water.GetComponent<Collider>() == null)
            {
                // Trigger only — a solid collider on the ground-check layer would let
                // the player walk on the water surface instead of wading into lakes.
                var col = water.AddComponent<BoxCollider>();
                col.size      = new Vector3(1f, 0.1f, 1f);
                col.center    = Vector3.zero;
                col.isTrigger = true;
            }

            // Built-in Water layer (4) — excluded from ground checks and build raycasts.
            SetLayerRecursive(water, 4, -1);
            // A separate unscaled volume supplies the same wading/swimming physics
            // as authored lakes, regardless of the imported water mesh dimensions.
            var physics = new GameObject("Realm water physics");
            physics.transform.SetParent(transform);
            physics.transform.position = new Vector3(0, waterY, 0);
            physics.layer = 4;
            var volume = physics.AddComponent<WaterVolume>();
            volume.elliptical = false;
            volume.size = Vector2.one * terrainSize;
            volume.depth = Mathf.Max(1, config.maxHeight);
        }

        // -------------------------------------------------------------------------
        // Caves — slope-aware placement
        // -------------------------------------------------------------------------

        private void GenerateCaves(MinorRealmConfig config)
        {
            if (config.caves.cavePrefabs == null || config.caves.cavePrefabs.Length == 0) return;
            if (config.caves.caveCount <= 0) return;

            float safeRadius     = _halfSize * 0.8f;
            float minCaveSpacing = 40f;
            var   placed         = new List<Vector2>();
            int   maxAttempts    = config.caves.caveCount * 40;
            int   attempts       = 0;
            int   spawned        = 0;

            while (spawned < config.caves.caveCount && attempts < maxAttempts)
            {
                attempts++;
                Vector2 candidate = Random.insideUnitCircle * safeRadius;

                if (candidate.magnitude < spawnClearRadius + 20f) continue;
                if (HasNeighbour(placed, candidate, minCaveSpacing)) continue;

                float groundY     = SampleY(candidate.x, candidate.y);
                float normalizedH = groundY / config.maxHeight;

                if (normalizedH < config.caves.minHeight || normalizedH > config.caves.maxHeight) continue;

                float slopeDeg = SampleSlope(candidate.x, candidate.y);
                if (slopeDeg < config.caves.minSlopeDegrees || slopeDeg > config.caves.maxSlopeDegrees) continue;

                var prefab = config.caves.cavePrefabs[spawned % config.caves.cavePrefabs.Length];
                if (prefab == null) continue;

                Vector3 normal     = SampleTerrainNormal(candidate.x, candidate.y);
                Vector3 flatNormal = new Vector3(normal.x, 0f, normal.z).normalized;
                Quaternion rot = flatNormal.sqrMagnitude > 0.01f
                    ? Quaternion.LookRotation(flatNormal, Vector3.up)
                    : Quaternion.identity;

                var instance = TryInstantiate(prefab,
                    new Vector3(candidate.x, groundY, candidate.y), rot);

                if (instance != null)
                {
                    placed.Add(candidate);
                    spawned++;
                }
            }
        }

        private float SampleSlope(float worldX, float worldZ)
        {
            float d  = 1f;
            float hL = SampleY(worldX - d, worldZ);
            float hR = SampleY(worldX + d, worldZ);
            float hD = SampleY(worldX, worldZ - d);
            float hU = SampleY(worldX, worldZ + d);

            float dx = (hR - hL) / (2f * d);
            float dz = (hU - hD) / (2f * d);

            return Mathf.Atan(Mathf.Sqrt(dx * dx + dz * dz)) * Mathf.Rad2Deg;
        }

        private Vector3 SampleTerrainNormal(float worldX, float worldZ)
        {
            float d  = 1f;
            float hL = SampleY(worldX - d, worldZ);
            float hR = SampleY(worldX + d, worldZ);
            float hD = SampleY(worldX, worldZ - d);
            float hU = SampleY(worldX, worldZ + d);

            return new Vector3(hL - hR, 2f * d, hD - hU).normalized;
        }

        // -------------------------------------------------------------------------
        // Points of Interest — essences surrounded by decoration rings
        // -------------------------------------------------------------------------

        private List<Vector2> GeneratePOIs(MinorRealmConfig config)
        {
            var poiCenters = new List<Vector2>();

            if (config.essencePrefabs == null || config.essencePrefabs.Length == 0)
                return poiCenters;

            int   count       = Mathf.Min(config.poiCount, config.essenceCount);
            float safeRadius  = _halfSize * 0.8f;
            int   maxAttempts = count * 30;
            int   attempts    = 0;

            while (poiCenters.Count < count && attempts < maxAttempts)
            {
                attempts++;
                Vector2 candidate = Random.insideUnitCircle * safeRadius;

                if (candidate.magnitude < spawnClearRadius + 15f) continue;
                if (HasNeighbour(poiCenters, candidate, config.poiSpacing)) continue;

                poiCenters.Add(candidate);
            }

            for (int i = 0; i < poiCenters.Count; i++)
            {
                var   center  = poiCenters[i];
                float groundY = SampleY(center.x, center.y);
                var   pos     = new Vector3(center.x, groundY + 1f, center.y);
                var   prefab  = config.essencePrefabs[i % config.essencePrefabs.Length];

                if (prefab != null)
                    TryInstantiate(prefab, pos, Quaternion.identity, setTerrainLayer: false);

                PlacePOIRing(config, center, config.poiRingCount);
            }

            for (int i = count; i < config.essenceCount; i++)
            {
                Vector2 rng = Random.insideUnitCircle * safeRadius;
                if (rng.magnitude < spawnClearRadius) continue;

                float groundY = SampleY(rng.x, rng.y);
                var   pos     = new Vector3(rng.x, groundY + 1f, rng.y);
                var   prefab  = config.essencePrefabs[i % config.essencePrefabs.Length];
                if (prefab != null)
                    TryInstantiate(prefab, pos, Quaternion.identity, setTerrainLayer: false);
            }

            return poiCenters;
        }

        private void PlacePOIRing(MinorRealmConfig config, Vector2 center, int ringCount)
        {
            float ringRadius = 8f;
            float angleStep  = 360f / ringCount;

            for (int j = 0; j < ringCount; j++)
            {
                float angle = angleStep * j + Random.Range(-10f, 10f);
                float rad   = angle * Mathf.Deg2Rad;
                float r     = ringRadius + Random.Range(-2f, 2f);

                float x = center.x + Mathf.Cos(rad) * r;
                float z = center.y + Mathf.Sin(rad) * r;
                float groundY = SampleY(x, z);

                var prefab = PickDecorationForHeight(config, groundY / config.maxHeight);
                if (prefab == null) continue;

                var rot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                TryInstantiate(prefab, new Vector3(x, groundY, z), rot);
            }
        }

        // -------------------------------------------------------------------------
        // Decorations — clustered, height-aware, density-varied, zone-aware
        // -------------------------------------------------------------------------

        private void GenerateDecorations(MinorRealmConfig config, List<Vector2> poiCenters)
        {
            // Shared placement list — decorations from all biomes respect each other's spacing
            var placed = new List<Vector2>();

            if (_zoneMap != null)
            {
                // Multi-biome: each biome gets its own budget placed within its zone
                var uniqueBiomes = _zoneMap.GetUniqueBiomes();
                foreach (var biome in uniqueBiomes)
                {
                    var biomeConfig = FindConfig(biome);
                    if (biomeConfig == null) biomeConfig = config;
                    PlaceDecorationsForBiome(biomeConfig, biome, poiCenters, placed);
                    PlaceWaterDecorations(biomeConfig, biome, placed);
                }
            }
            else
            {
                // Single biome
                PlaceDecorationsForBiome(config, config.biome, poiCenters, placed);
                PlaceWaterDecorations(config, config.biome, placed);
            }
        }

        private void PlaceWaterDecorations(MinorRealmConfig config, BiomeType biome, List<Vector2> placed)
        {
            if (!config.water.enabled) return;
            if (config.waterDecorationPrefabs == null || config.waterDecorationPrefabs.Length == 0) return;
            if (config.waterDecorationCount <= 0) return;

            float safeRadius  = _halfSize - 5f;
            float waterHeight = config.water.waterLevel * config.maxHeight;
            int   budget      = config.waterDecorationCount;
            int   maxAttempts = budget * 15;
            int   attempts    = 0;
            int   spawned     = 0;

            while (spawned < budget && attempts < maxAttempts)
            {
                attempts++;
                Vector2 pos = Random.insideUnitCircle * safeRadius;

                if (pos.magnitude < spawnClearRadius) continue;
                if (HasNeighbour(placed, pos, config.minDecorSpacing)) continue;

                if (_zoneMap != null)
                {
                    var dominant = _zoneMap.GetBiomeAt(pos.x, pos.y, _halfSize);
                    if (dominant != biome) continue;
                }

                float groundY = SampleY(pos.x, pos.y);
                if (groundY >= waterHeight) continue; // only underwater

                var prefab = config.waterDecorationPrefabs[Random.Range(0, config.waterDecorationPrefabs.Length)];
                if (prefab == null) continue;

                var rot      = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                var instance = TryInstantiate(prefab, new Vector3(pos.x, groundY, pos.y), rot);

                if (instance != null)
                {
                    placed.Add(pos);
                    spawned++;
                }
            }
        }

        /// <summary>
        /// Places decorationCount decorations for a single biome.
        /// In multi-biome, only places within zones where this biome is dominant.
        /// </summary>
        private void PlaceDecorationsForBiome(MinorRealmConfig biomeConfig, BiomeType biome,
                                                List<Vector2> poiCenters, List<Vector2> placed)
        {
            bool hasDecorations =
                (biomeConfig.decorationPrefabs != null && biomeConfig.decorationPrefabs.Length > 0) ||
                (biomeConfig.decorationGroups != null && biomeConfig.decorationGroups.Length > 0);
            if (!hasDecorations) return;

            int   budget       = biomeConfig.decorationCount;
            if (_zoneMap != null) budget = Mathf.RoundToInt(budget * _zoneMap.Coverage(biome));
            float minDist      = biomeConfig.minDecorSpacing;
            float safeRadius   = _halfSize - 5f;
            float poiClearDist = 15f;
            int   clusterSize  = Mathf.Max(1, biomeConfig.clusterSize);
            float clusterSpread = biomeConfig.clusterSpread;
            int   maxAttempts  = budget * 10;
            int   attempts     = 0;
            int   spawned      = 0;

            while (spawned < budget && attempts < maxAttempts)
            {
                attempts++;

                Vector2 anchor = Random.insideUnitCircle * safeRadius;

                if (anchor.magnitude < spawnClearRadius) continue;
                if (IsInsidePOI(anchor, poiCenters, poiClearDist)) continue;

                // In multi-biome, only place within this biome's zone
                if (_zoneMap != null)
                {
                    if (Random.value > _zoneMap.WeightAt(biome, anchor, _halfSize)) continue;
                }

                float normalizedHeight = SampleY(anchor.x, anchor.y) / biomeConfig.maxHeight;
                if (Random.value > HeightDensityCurve(normalizedHeight)) continue;

                int thisCluster = Random.Range(1, clusterSize + 1);

                for (int c = 0; c < thisCluster && spawned < budget; c++)
                {
                    Vector2 offset = (c == 0) ? Vector2.zero : Random.insideUnitCircle * clusterSpread;
                    Vector2 pos2D  = anchor + offset;

                    if (pos2D.magnitude > safeRadius) continue;
                    if (pos2D.magnitude < spawnClearRadius) continue;
                    if (HasNeighbour(placed, pos2D, minDist)) continue;

                    float groundY = SampleY(pos2D.x, pos2D.y);

                    // Skip underwater positions — water decorations are placed separately
                    float nHeight = groundY / biomeConfig.maxHeight;
                    if (groundY <= _waterHeight) continue;

                    // Skip steep slopes (terrace edges, cliff faces) to avoid floating decorations
                    if (SampleSlope(pos2D.x, pos2D.y) > 35f) continue;

                    var prefab = PickDecorationForHeight(biomeConfig, nHeight);
                    if (prefab == null) continue;

                    var rot      = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                    var instance = TryInstantiate(prefab, new Vector3(pos2D.x, groundY, pos2D.y), rot);

                    if (instance != null)
                    {
                        placed.Add(pos2D);
                        spawned++;
                    }
                }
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
                    Debug.LogWarning($"[MinorRealm] '{entry.enemyData.name}' has no prefab and no override — no spawn points placed for it.");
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
                    if (!NavMesh.SamplePosition(new Vector3(candidate.x, groundY, candidate.y), out var navHit, 2f, NavMesh.AllAreas)) continue;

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

        // -------------------------------------------------------------------------
        // Exit portal & atmosphere
        // -------------------------------------------------------------------------

        private void PlaceExitPortal()
        {
            var prefab = VisualLibrary.Current.ReturnGate;
            if (!prefab) prefab = exitPortalPrefab;
            if (prefab == null) return;

            Vector2 exit = _trails.Exit;
            float groundY = SampleY(exit.x, exit.y);
            var   pos      = new Vector3(exit.x, groundY, exit.y);
            var   portal   = Instantiate(prefab, pos, Quaternion.identity, transform);

            if (_interactableLayer != -1)
                SetLayerRecursive(portal, _interactableLayer, -1);

            var portalScript = portal.GetComponent<Portal>();
            if (portalScript == null)
                portalScript = portal.AddComponent<Portal>();
            portalScript.SetAsExitPortal();

            if (portal.GetComponent<Collider>() == null)
                portal.AddComponent<BoxCollider>();
        }

        private void ApplyAtmosphere(MinorRealmConfig config)
        {
            RenderSettings.fog          = true;
            RenderSettings.fogMode      = FogMode.ExponentialSquared;
            RenderSettings.fogColor     = config.fogColor;
            RenderSettings.fogDensity   = config.fogDensity;
            RenderSettings.ambientLight = config.ambientLight;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.56f, .70f, .87f);
            RenderSettings.ambientEquatorColor = new Color(.46f, .57f, .61f);
            RenderSettings.ambientGroundColor = new Color(.29f, .34f, .29f);
            if (config.skyboxMaterial != null) RenderSettings.skybox = config.skyboxMaterial;
            var light = RenderSettings.sun;
            if (light && light.type == LightType.Directional && light.gameObject.scene == gameObject.scene)
            {
                light.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
                light.color = new Color(1f, .94f, .82f);
                light.intensity = 1.35f;
                light.shadows = LightShadows.Soft;
                RenderSettings.sun = light;
            }
        }

        // -------------------------------------------------------------------------
        // Central instantiation — spawn safety + layer assignment
        // -------------------------------------------------------------------------

        private GameObject TryInstantiate(GameObject prefab, Vector3 position, Quaternion rotation,
                                          bool setTerrainLayer = true)
        {
            var instance = Instantiate(prefab, position, rotation, transform);

            if (OverlapsSpawn(instance) || (setTerrainLayer && OverlapsTrail(instance)))
            {
                instance.SetActive(false);
                Destroy(instance);
                return null;
            }

            if (setTerrainLayer && _terrainLayer != -1)
                SetLayerRecursive(instance, _terrainLayer, _interactableLayer);

            return instance;
        }

        private bool OverlapsTrail(GameObject instance)
        {
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
                if (_trails.IsReserved(renderer.bounds)) return true;
            foreach (var collider in instance.GetComponentsInChildren<Collider>())
                if (_trails.IsReserved(collider.bounds)) return true;
            return false;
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

        private void CreateTrailLandmarks(MinorRealmConfig config)
        {
            // Distinct, low silhouettes leave sightlines open and mark the four loop clearings.
            var material = VisualLibrary.Current.Waystone;
            if (material == null) return;
            for (int i = 0; i < _trails.Landmarks.Count; i++)
            {
                var p = _trails.Landmarks[i];
                for (int j = 0; j < 3; j++)
                {
                    var stone = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    stone.name = $"Waystone_{i}_{j}";
                    stone.transform.SetParent(transform);
                    Vector2 offset = new Vector2(8f + j * 1.1f, 2f);
                    if (_trails.DistanceAt(p + offset) < 6f) { Destroy(stone); continue; }
                    float y = SampleY(p.x + offset.x, p.y + offset.y);
                    stone.transform.position = new Vector3(p.x + offset.x, y + 1f + j * .45f, p.y + offset.y);
                    stone.transform.localScale = new Vector3(.65f, 2f + j * .9f, .7f);
                    stone.transform.rotation = Quaternion.Euler(0f, 20f + i * 37f, -5f + j * 3f);
                    stone.GetComponent<Renderer>().sharedMaterial = material;
                    if (_terrainLayer >= 0) stone.layer = _terrainLayer;
                }
            }
        }

        private void OnDestroy()
        {
            foreach (var asset in _ownedAssets) if (asset != null) Destroy(asset);
            _ownedAssets.Clear();
        }

        private bool OverlapsSpawn(GameObject instance)
        {
            float centerY = _terrain.SampleHeight(Vector3.zero);
            var spawnBounds = new Bounds(
                new Vector3(0f, centerY + 1f, 0f),
                Vector3.one * spawnClearRadius * 2f
            );

            var renderers = instance.GetComponentsInChildren<Renderer>();
            foreach (var r in renderers)
                if (r.bounds.Intersects(spawnBounds))
                    return true;

            var colliders = instance.GetComponentsInChildren<Collider>();
            foreach (var c in colliders)
                if (c.bounds.Intersects(spawnBounds))
                    return true;

            return false;
        }

        // -------------------------------------------------------------------------
        // Helpers
        // -------------------------------------------------------------------------

        private float SampleY(float worldX, float worldZ)
            => _terrain.SampleHeight(new Vector3(worldX, 0f, worldZ));

        private MinorRealmConfig FindConfig(BiomeType biome)
        {
            if (biomeConfigs == null) return null;
            foreach (var c in biomeConfigs)
                if (c != null && c.biome == biome) return c;
            return null;
        }

        private static bool HasNeighbour(List<Vector2> placed, Vector2 candidate, float minDist)
        {
            float sq = minDist * minDist;
            foreach (var p in placed)
                if ((p - candidate).sqrMagnitude < sq) return true;
            return false;
        }

        private static bool IsInsidePOI(Vector2 pos, List<Vector2> poiCenters, float clearRadius)
        {
            float sq = clearRadius * clearRadius;
            foreach (var poi in poiCenters)
                if ((pos - poi).sqrMagnitude < sq) return true;
            return false;
        }

        private static void SetLayerRecursive(GameObject root, int targetLayer, int preserveLayer)
        {
            if (root.layer != preserveLayer)
                root.layer = targetLayer;

            for (int i = 0; i < root.transform.childCount; i++)
                SetLayerRecursive(root.transform.GetChild(i).gameObject, targetLayer, preserveLayer);
        }

        private static GameObject PickDecorationForHeight(MinorRealmConfig config, float normalizedHeight)
        {
            bool hasGeneral = config.decorationPrefabs != null && config.decorationPrefabs.Length > 0;

            if (config.decorationGroups != null && config.decorationGroups.Length > 0)
            {
                int matchCount = 0;
                for (int i = 0; i < config.decorationGroups.Length; i++)
                {
                    var g = config.decorationGroups[i];
                    if (normalizedHeight >= g.minHeight && normalizedHeight <= g.maxHeight
                        && g.prefabs != null && g.prefabs.Length > 0)
                        matchCount++;
                }

                if (matchCount > 0)
                {
                    // When both groups and general prefabs exist, mix them (30% general)
                    if (hasGeneral && Random.value < 0.3f)
                        return config.decorationPrefabs[Random.Range(0, config.decorationPrefabs.Length)];

                    int pick = Random.Range(0, matchCount);
                    int seen = 0;
                    for (int i = 0; i < config.decorationGroups.Length; i++)
                    {
                        var g = config.decorationGroups[i];
                        if (normalizedHeight >= g.minHeight && normalizedHeight <= g.maxHeight
                            && g.prefabs != null && g.prefabs.Length > 0)
                        {
                            if (seen == pick)
                                return g.prefabs[Random.Range(0, g.prefabs.Length)];
                            seen++;
                        }
                    }
                }
            }

            if (hasGeneral)
                return config.decorationPrefabs[Random.Range(0, config.decorationPrefabs.Length)];

            return null;
        }

        private static float HeightDensityCurve(float h)
        {
            float curve = 4f * h * (1f - h);
            return Mathf.Clamp(curve, 0.15f, 1f);
        }
    }
}
