using UnityEngine;
using CultivationGame.Core;

namespace CultivationGame.Data
{
    [System.Serializable]
    public struct NoiseOctave
    {
        [Range(0.5f, 30f)] public float frequency;
        [Range(0f, 1f)]    public float amplitude;
    }

    [System.Serializable]
    public struct TerrainShapeProfile
    {
        [Tooltip("Noise octaves that build the base heightmap. If empty, uses default 3-octave Perlin.")]
        public NoiseOctave[] octaves;

        [Tooltip("0 = pure Perlin, 1 = full ridge noise (abs-inverted Perlin). Creates sharp mountain ridges.")]
        [Range(0f, 1f)] public float ridgeWeight;

        [Tooltip("Terrace step count. 0 = no terracing. Higher = more cliff steps (mesas, plateaus).")]
        [Range(0, 20)] public int terraceSteps;

        [Tooltip("How sharp terrace edges are. 0 = smooth ramps, 1 = hard cliff steps.")]
        [Range(0f, 1f)] public float terraceSharpness;

        [Tooltip("Amplifies height variation around midpoint. >1 = deeper valleys + taller peaks. " +
            "<1 = flatter, more uniform. 0 = treated as 1.")]
        [Range(0.2f, 4f)] public float heightContrast;

        [Tooltip("Normalized height floor. Everything below is clamped up.")]
        [Range(0f, 0.5f)] public float heightFloor;

        [Tooltip("Normalized height ceiling. 0 = treated as 1 (no ceiling).")]
        [Range(0f, 1f)] public float heightCeiling;
    }

    [System.Serializable]
    public struct WaterConfig
    {
        [Tooltip("If true, places a single water plane at waterLevel covering the entire realm.")]
        public bool enabled;

        public GameObject waterPrefab;

        [Tooltip("Normalized water level (0-1 of maxHeight). Terrain below this is underwater.")]
        [Range(0f, 0.5f)] public float waterLevel;

        [Tooltip("Width of the beach flattening band above waterLevel (normalized height).")]
        [Range(0f, 0.15f)] public float beachBandWidth;

        [Tooltip("How much terrain in the beach band flattens toward waterLevel. 0=none, 1=fully flat.")]
        [Range(0f, 1f)] public float beachFlattenStrength;

        [Tooltip("Number of lake basins carved into terrain. Lakes form independently of heightContrast.")]
        [Range(0, 8)] public int lakeCount;

        [Tooltip("Radius of each lake basin as a fraction of map size. 0.05 = small pond, 0.15 = large lake.")]
        [Range(0.03f, 0.2f)] public float lakeRadius;

        [Tooltip("How deep lake basins are carved below waterLevel. Higher = deeper lakes.")]
        [Range(0f, 0.4f)] public float lakeDepth;
    }

    [System.Serializable]
    public struct CaveConfig
    {
        public GameObject[] cavePrefabs;
        [Range(0, 6)] public int caveCount;

        [Tooltip("Minimum terrain slope (degrees) for cave placement.")]
        [Range(10f, 60f)] public float minSlopeDegrees;

        [Tooltip("Maximum terrain slope (degrees) for cave placement.")]
        [Range(20f, 80f)] public float maxSlopeDegrees;

        [Tooltip("Minimum normalized height for cave placement.")]
        [Range(0f, 1f)] public float minHeight;

        [Tooltip("Maximum normalized height for cave placement.")]
        [Range(0f, 1f)] public float maxHeight;
    }

    [System.Serializable]
    public struct MultiBiomeConfig
    {
        [Tooltip("If true, this realm can become multi-biome (decided by seed-based random chance).")]
        public bool allowMultiBiome;

        [Tooltip("Chance (0-1) that this realm becomes multi-biome.")]
        [Range(0f, 1f)] public float multiBiomeChance;

        [Tooltip("Secondary biomes that can appear as Voronoi zones alongside the primary biome.")]
        public BiomeType[] secondaryBiomes;

        [Tooltip("Number of Voronoi cells. More = smaller zones. Typically 4-8.")]
        [Range(3, 12)] public int voronoiCellCount;

        [Tooltip("Width of the blending band at zone boundaries, in heightmap texels.")]
        [Range(5, 40)] public int blendRadius;
    }

    [System.Serializable]
    public struct DecorationGroup
    {
        public string label;
        public GameObject[] prefabs;
        [Range(0f, 1f)] public float minHeight;
        [Range(0f, 1f)] public float maxHeight;
    }

    /// <summary>
    /// A kind of hostile that inhabits this biome. Without these a realm is a risk-free
    /// resource field: the Qi absorbed from a kill is the main reason to leave the hub,
    /// and it could not be earned out here at all.
    /// </summary>
    [System.Serializable]
    public struct EnemySpawnEntry
    {
        [Tooltip("Enemy data asset defining stats, loot and Qi reward.")]
        public EnemyData enemyData;

        [Tooltip("Prefab to spawn. Falls back to the prefab on the enemy data when empty.")]
        public GameObject prefabOverride;

        [Tooltip("Minimum number of spawn points for this enemy.")]
        public int minCount;

        [Tooltip("Maximum number of spawn points for this enemy.")]
        public int maxCount;

        [Tooltip("Seconds before a cleared spawn point repopulates.")]
        [Min(5f)] public float respawnSeconds;
    }

    [CreateAssetMenu(fileName = "NewRealmConfig", menuName = "Cultivation/Minor Realm Config")]
    public class MinorRealmConfig : ScriptableObject
    {
        [Header("Identity")]
        public BiomeType biome;

        [Tooltip("Player-facing name for this realm, shown when choosing where to travel. Falls back to the biome name.")]
        public string displayName;

        [Tooltip("Cultivation realm needed before this biome can be entered. Empty = open from the start. " +
                 "Gives the ladder somewhere to lead: deeper biomes hold richer veins and deadlier inhabitants.")]
        public RealmDefinition requiredRealm;

        /// <summary>Name to show the player.</summary>
        public string DisplayName => string.IsNullOrEmpty(displayName) ? biome.ToString() : displayName;

        /// <summary>Whether a cultivator at this realm index may enter.</summary>
        public bool IsUnlockedAt(int realmIndex)
            => requiredRealm == null || realmIndex >= requiredRealm.realmIndex;

        [Header("Terrain Shape")]
        public TerrainShapeProfile shapeProfile;

        [Header("Terrain")]
        public TerrainLayer[] terrainLayers;
        public float maxHeight = 20f;

        [Header("Water")]
        public WaterConfig water;

        [Header("Caves")]
        public CaveConfig caves;

        [Header("Multi-Biome")]
        public MultiBiomeConfig multiBiome;

        [Header("Decorations")]
        public GameObject[] decorationPrefabs;
        public DecorationGroup[] decorationGroups;
        public int decorationCount = 60;
        [Min(1f)] public float minDecorSpacing = 2f;

        [Header("Water Decorations")]
        [Tooltip("Prefabs that spawn underwater (seaweed, coral, etc). Normal decorations are blocked from water.")]
        public GameObject[] waterDecorationPrefabs;
        [Tooltip("Number of water decorations to scatter across submerged terrain.")]
        public int waterDecorationCount = 10;

        [Header("Points of Interest")]
        [Range(3, 8)] public int poiCount = 4;
        [Range(30f, 80f)] public float poiSpacing = 50f;
        [Range(3, 8)] public int poiRingCount = 6;

        [Header("Clustering")]
        [Range(2, 5)] public int clusterSize = 3;
        [Range(1f, 5f)] public float clusterSpread = 3f;

        [Header("Essences")]
        public GameObject[] essencePrefabs;
        public int essenceCount = 5;

        [Header("Crash Site Caches")]
        [Tooltip("Wreckage caches scattered through the realm. Minor realms have no ore veins and allow " +
                 "no building; these caches (pills, ingredient bundles, recipe manuals) are why you come.")]
        [Min(0)] public int cacheCount = 5;
        [Tooltip("Rolled once per cache from the realm seed.")]
        public LootDrop[] cacheLoot;
        [Tooltip("Alternate recipes this realm's caches can hold, one manual per cache, in order.")]
        public RecipeData[] alternateRecipes;
        [Tooltip("Optional cache model. Without one a plain crate is built.")]
        public GameObject cachePrefab;

        [Header("Hostiles")]
        [Tooltip("Which enemies inhabit this biome, and how many spawn points each gets.")]
        public EnemySpawnEntry[] availableEnemies;

        [Tooltip("Enemies never spawn closer than this to the arrival point, so you are not ambushed on entry.")]
        [Min(10f)] public float enemySpawnClearance = 35f;

        [Tooltip("Minimum distance between two enemy spawn points.")]
        [Min(2f)] public float minEnemySpacing = 18f;

        [Tooltip("Minimum world-space distance between any two caches.")]
        [UnityEngine.Serialization.FormerlySerializedAs("minVeinSpacing")]
        [Min(1f)] public float minCacheSpacing = 5f;

        [Tooltip("Maximum terrain slope (degrees) on which a cache can sit.")]
        [UnityEngine.Serialization.FormerlySerializedAs("maxVeinSlopeDegrees")]
        [Range(0f, 60f)] public float maxCacheSlopeDegrees = 30f;

        [Header("Heightmap Smoothing")]
        [Tooltip("Box-blur iterations on the final heightmap. Higher = smoother terrain.")]
        [Range(0, 10)] public int smoothingIterations = 2;

        [Tooltip("Extra smoothing iterations applied right after terracing to soften cliff edges.")]
        [Range(0, 5)] public int postTerraceSmoothIterations = 1;

        [Header("Slope Texturing")]
        [Tooltip("Slope angle (degrees) where cliff/rock texture begins blending in.")]
        [Range(15f, 60f)] public float slopeTextureThreshold = 30f;

        [Tooltip("Degrees over which the blend transitions from base texture to cliff texture.")]
        [Range(1f, 20f)] public float slopeBlendRange = 10f;

        [Tooltip("TerrainLayer used on steep slopes. Assign TL_Rock or similar.")]
        public TerrainLayer cliffTerrainLayer;

        [Tooltip("Soft earth texture painted along generated exploration trails.")]
        public TerrainLayer trailTerrainLayer;

        [Header("Realm Rendering")]
        public Material waterMaterial;
        public Material skyboxMaterial;

        [Header("Edge Falloff")]
        [Tooltip("Width of the edge falloff border as fraction of terrain (0-0.5). Larger = more gradual boundaries.")]
        [Range(0.05f, 0.5f)] public float edgeFalloffWidth = 0.25f;

        [Header("Atmosphere")]
        public Color fogColor = new Color(0.7f, 0.75f, 0.8f);
        [Range(0f, 0.05f)] public float fogDensity = 0.01f;
        public Color ambientLight = Color.white;

    }
}
