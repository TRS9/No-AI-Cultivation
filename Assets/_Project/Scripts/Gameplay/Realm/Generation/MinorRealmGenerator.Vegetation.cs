using System.Collections.Generic;
using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;
using Unity.AI.Navigation;
using UnityEngine.AI;
using UnityEngine.Rendering;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Realm
{
    public partial class MinorRealmGenerator
    {
        private sealed class VegetationStep : IRealmGenerationStep
        {
            public void Generate(RealmGenerationContext context)
            {
                var g = context.Generator;
                var config = context.Config;
                g.GenerateDecorations(config, context.Centers);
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
    }
}
