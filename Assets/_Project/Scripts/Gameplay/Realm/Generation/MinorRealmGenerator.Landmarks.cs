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
        private sealed class LandmarksStep : IRealmGenerationStep
        {
            public void Generate(RealmGenerationContext context)
            {
                var g = context.Generator;
                var config = context.Config;
                context.Centers = g.GeneratePOIs(config);
            }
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
    }
}
