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
    public partial class MinorRealmGenerator
    {
        private sealed class TerrainStep : IRealmGenerationStep
        {
            public void Generate(RealmGenerationContext context)
            {
                var g = context.Generator;
                var config = context.Config;
                g.DetermineMultiBiome(config);
                g._terrain = g.GenerateTerrain(config);
            }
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
    }
}
