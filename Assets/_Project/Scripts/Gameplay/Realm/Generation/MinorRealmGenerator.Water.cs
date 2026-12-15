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
        private sealed class WaterStep : IRealmGenerationStep
        {
            public void Generate(RealmGenerationContext context)
            {
                var g = context.Generator;
                var config = context.Config;
                g.GenerateWater(config);
            }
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
    }
}
