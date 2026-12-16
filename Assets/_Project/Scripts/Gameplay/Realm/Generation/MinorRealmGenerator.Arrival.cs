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
        private sealed class ArrivalStep : IRealmGenerationStep
        {
            public void Generate(RealmGenerationContext context)
            {
                var g = context.Generator;
                var config = context.Config;
                g.ApplyAtmosphere(config);
                Physics.SyncTransforms();
                SceneTransitionData.SetDestination(g.FindSpawnPosition(config));
            }
        }

        private MinorRealmConfig atmosphereConfig;

        private void Start()
        {
            if (atmosphereConfig) ApplyAtmosphere(atmosphereConfig);
        }

        private void ApplyAtmosphere(MinorRealmConfig config)
        {
            // In additive mode, Awake can run before SceneLoader marks this
            // realm active. Apply the environment to its own RenderSettings.
            atmosphereConfig = config;
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene() != gameObject.scene) return;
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
    }
}
