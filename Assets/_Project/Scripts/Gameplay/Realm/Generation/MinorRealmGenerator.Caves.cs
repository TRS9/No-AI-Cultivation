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
        private sealed class CavesStep : IRealmGenerationStep
        {
            public void Generate(RealmGenerationContext context)
            {
                var g = context.Generator;
                var config = context.Config;
                g.GenerateCaves(config);
            }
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
    }
}
