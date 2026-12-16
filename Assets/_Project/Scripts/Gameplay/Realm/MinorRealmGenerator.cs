using System.Collections.Generic;
using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;
using Unity.AI.Navigation;
using UnityEngine.AI;
using UnityEngine.Rendering;
using CultivationGame.Gameplay.Save;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Realm
{
    /// <summary>
    /// Procedurally generates the Minor Realm scene using a Unity Terrain.
    /// Supports biome-specific terrain shapes, logical water, caves, and multi-biome Voronoi zones.
    /// Runs in Awake (order -90) so it finishes before SceneEntryPoint.Start()
    /// positions the player.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public partial class MinorRealmGenerator : MonoBehaviour
    {
        private void OnDisable() => Services.Unregister(this);

        private void OnEnable() => Services.Register(this);

        [Header("Biome Configs — assign one per biome")]
        [SerializeField]
        [Tooltip("Array of biome configuration assets; the generator selects one based on the loaded realm's biome type.")]
        private MinorRealmConfig[] biomeConfigs;

        [Header("Shared Prefabs")]
        [SerializeField] [Tooltip("Prefab instantiated as the exit portal at the realm boundary.")] private GameObject exitPortalPrefab;

        [Header("World Settings")]
        [SerializeField] [Tooltip("Width and depth of the generated terrain in world units.")] private int   terrainSize         = 400;
        [SerializeField]
        [Tooltip("Resolution of the terrain heightmap; must be 2^n+1 (e.g. 257, 513).")]
        private int   heightmapResolution = 257;
        [SerializeField]
        [Tooltip("Local offset from terrain centre where the exit portal is placed.")]
        private Vector3 exitPortalOffset  = new Vector3(0f, 0f, 160f);

        [Header("Spawn Safety")]
        [SerializeField]
        [Tooltip("Radius in world units that must be free of obstacles around the player spawn point.")]
        private float spawnClearRadius = 12f;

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
        public void AtmosphereAt(Vector2 point, out Color mist, out Color light, out float falloff)
        {
            mist = light = Color.clear;
            falloff = 0f;
            float total = 0f;
            foreach (var config in biomeConfigs)
            {
                if (!config) continue;
                float weight = BiomeWeightAt(config.biome, point);
                if (weight <= 0f) continue;
                mist += config.fogColor * weight;
                light += config.ambientLight * weight;
                falloff += config.fogDensity * weight;
                total += weight;
            }
            if (total > .001f)
            {
                mist /= total;
                light /= total;
                falloff /= total;
            }
            else
            {
                mist = new Color(.68f, .81f, .88f);
                light = Color.white;
                falloff = .0015f;
            }
        }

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
                    Debug.LogWarning(
                        $"[MinorRealmGenerator] Biome {SceneTransitionData.RealmBiome} is not configured; using {config.biome}.");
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

            var context = new RealmGenerationContext(this, config);
            var previous = Random.state;
            try
            {
                Random.InitState(SceneTransitionData.RealmSeed);
                foreach (var step in Steps) step.Generate(context);
            }
            finally
            {
                Random.state = previous;
            }
        }

        private interface IRealmGenerationStep
        {
            void Generate(RealmGenerationContext context);
        }

        private sealed class RealmGenerationContext
        {
            internal readonly MinorRealmGenerator Generator;
            internal readonly MinorRealmConfig Config;
            internal List<Vector2> Centers;

            internal RealmGenerationContext(MinorRealmGenerator generator, MinorRealmConfig config)
            {
                Generator = generator;
                Config = config;
            }
        }

        private static readonly IRealmGenerationStep[] Steps =
        {
            new TerrainStep(),
            new WaterStep(),
            new CavesStep(),
            new LandmarksStep(),
            new VegetationStep(),
            new TrailsStep(),
            new PopulationStep(),
            new ArrivalStep(),
        };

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
