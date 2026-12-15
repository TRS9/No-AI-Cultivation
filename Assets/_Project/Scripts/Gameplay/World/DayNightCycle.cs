using CultivationGame.Core;
using CultivationGame.Data;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using CultivationGame.Gameplay.Interaction;
using CultivationGame.Gameplay.Realm;
using CultivationGame.Gameplay.World;

namespace CultivationGame.Systems
{
    /// <summary>One local copy of the sky and one directional light per outdoor scene.</summary>
    [DefaultExecutionOrder(500)]
    public sealed class DayNightCycle : MonoBehaviour
    {
        [SerializeField] private DayNightPreset preset;
        private static readonly int ValleyWind = Shader.PropertyToID("_ValleyWind");
        private static readonly int GrassContact = Shader.PropertyToID("_GrassContact");
        public static Vector3 Breeze { get; private set; }
        private ParticleSystem pollen;
        [SerializeField] private Light sun;
        Material sky, original;
        Color noon, haze, ambient, equator, ground;
        float intensity, rotation, elevation, density, nextTick;
        bool valley;
        Light fill;
        readonly System.Collections.Generic.List<Light> lanterns = new();

        static Light LocalLight(Transform parent, float height, float range, Color color)
        {
            var lamp = new GameObject("Light pool").AddComponent<Light>();
            lamp.transform.SetParent(parent, false);
            lamp.transform.position = parent.position + Vector3.up * height;
            lamp.type = LightType.Point;
            lamp.shadows = LightShadows.None;
            lamp.color = color;
            lamp.range = range;
            lamp.enabled = false;
            return lamp;
        }

        void Start()
        {
            var scene = gameObject.scene;
            valley = scene.name == "Universe";
            if (scene.name == "Grotto")
            {
                foreach (var station in SceneRegistry<CraftingStation>.All)
                    if (station.gameObject.scene == scene) Motes(station.transform, true);
                enabled = false;
                return;
            }
            if (valley) StartCoroutine(AttachValleyLights(scene));
            fill = LocalLight(transform, 0, 7, new Color(.56f,.81f,1));
            if (!valley) AttachBeacons();
            if (!sun) sun = RenderSettings.sun;
            if (!sun) { enabled = false; return; }
            intensity = sun.intensity;
            rotation = sun.transform.eulerAngles.y;
            elevation = sun.transform.eulerAngles.x;
            noon = sun.color;
            haze = RenderSettings.fogColor;
            density = RenderSettings.fogDensity;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            ambient = RenderSettings.ambientSkyColor;
            equator = RenderSettings.ambientEquatorColor;
            ground = RenderSettings.ambientGroundColor;
            original = RenderSettings.skybox;
            if (original && original.HasProperty(ShaderIds.Twilight))
            {
                sky = new Material(original);
                RenderSettings.skybox = sky;
            }
            pollen = Motes(transform, false);
        }

        private System.Collections.IEnumerator AttachValleyLights(Scene scene)
        {
            while (UniverseLayers.Loading) yield return null;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var prop in root.GetComponentsInChildren<Transform>())
                    if (prop.name == "WayLantern")
                        lanterns.Add(LocalLight(prop, 2.45f, 9.5f, new Color(1, .52f, .16f)));
            AttachBeacons();
        }

        private static void AttachBeacons()
        {
            foreach (var mark in SceneRegistry<WorldTrigger>.All)
                if (ValleyJourney.IndexOf(mark.TriggerId) >= 0 && !mark.TryGetComponent<SealBeacon>(out _))
                    mark.gameObject.AddComponent<SealBeacon>();
        }

        public static ParticleSystem Motes(Transform parent, bool sparks)
        {
            var system = ParticleEffects.Attach(parent, Vector3.up * (sparks ? .6f : 0), sparks ? "Furnace embers" : "Drifting pollen");
            var drift = system.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;
            drift.x = sparks ? .08f : .38f;
            system.Play();
            return system;
        }

        void Update()
        {
            if (SceneManager.GetActiveScene() != gameObject.scene) return;
            var state = ValleyJourney.State;
            state.daylight = Mathf.Repeat(state.daylight + Time.deltaTime, ValleyJourney.CycleSeconds);
            var player = CultivationGame.Player.PlayerPersistence.Current;
            Vector3 foot = player ? player.transform.position - Vector3.up : Vector3.zero;
            Shader.SetGlobalVector(GrassContact, new Vector4(foot.x, foot.y, foot.z, player ? 1 : 0));
            if (Time.time < nextTick) return;
            float gust = .9f + .18f * Mathf.Sin(Time.time * .52f) + .11f * Mathf.Sin(Time.time * .87f);
            Breeze = new Vector3(.78f, 0, .37f + .22f * Mathf.Sin(Time.time * .13f)) * gust;
            Shader.SetGlobalVector(ValleyWind, new Vector4(Breeze.x, Breeze.z, 0, 1));
            nextTick = Time.time + .1f;
            var camera = Camera.main;
            if (camera) transform.position = camera.transform.position - Vector3.up * 2;
            if (!sun) return;
            float phase = state.daylight / ValleyJourney.CycleSeconds * Mathf.PI * 2 - .65f;
            float altitude = Mathf.Cos(phase);
            float night = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.12f,-.58f,altitude));
            if (valley) BlendIndirectLight(night);
            float amber = 1 - Mathf.SmoothStep(0, 1, Mathf.Abs(altitude) / .64f);
            float noonWeight = Mathf.Clamp01(altitude);
            float lightLevel = Mathf.Clamp01(night + amber * .6f);
            if (pollen)
            {
                var main = pollen.main;
                var drift = pollen.velocityOverLifetime;
                drift.x = Breeze.x * .45f;
                drift.z = Breeze.z * .45f;
                main.startColor = new ParticleSystem.MinMaxGradient(
                    Color.Lerp(new Color(1.7f, 1.3f, .48f), new Color(1.6f, 2.4f, .64f), night),
                    Color.Lerp(new Color(.54f, 1, .85f), new Color(.22f, 2.1f, 1.65f), night));
            }
            if (player && camera)
            {
                Vector3 target = player.transform.position;
                fill.transform.position = target + Vector3.up * 1.65f - camera.transform.forward * 1.5f;
                fill.enabled = true;
                fill.intensity = 1.25f + lightLevel * 5;
                foreach (var lamp in lanterns)
                {
                    if (!lamp) continue;
                    float distance = (lamp.transform.position - target).sqrMagnitude;
                    lamp.enabled = lightLevel > .025f && distance < 1600;
                    if (lamp.enabled) lamp.intensity = 24 * lightLevel * Mathf.InverseLerp(1600, 625, distance)
                        * (1 + .035f * Mathf.Sin(Time.time * 4 + lamp.transform.position.x));
                }
            }
            sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(14, elevation, noonWeight + night * .38f),
                rotation + Mathf.Sin(phase) * 64, 0);
            float t = preset ? preset.ElevationIndex(phase) : 1f;
            sun.useColorTemperature = preset != null;
            if (preset) sun.colorTemperature = preset.kelvin.Evaluate(t);
            sun.intensity = intensity * (preset ? preset.brightness.Evaluate(t) : 1);
            sun.color = preset ? preset.sunlight.Evaluate(t) : noon;
            RenderSettings.ambientSkyColor = preset ? preset.ambient.Evaluate(t) : ambient;
            RenderSettings.ambientEquatorColor = Tint(equator * 1.12f, new Color(.62f,.47f,.42f), new Color(.32f,.44f,.57f), amber, night);
            RenderSettings.ambientGroundColor = Color.Lerp(ground,new Color(.15f,.23f,.28f),night);
            if (!valley && player && Services.Get<MinorRealmGenerator>() is { } generator)
            {
                var point = new Vector2(foot.x, foot.z);
                generator.AtmosphereAt(point, out var mist, out var light, out float falloff);
                float blend = 1f - Mathf.Exp(-3f * .1f);
                haze = Color.Lerp(haze, mist, blend);
                density = Mathf.Lerp(density, falloff, blend);
                var tint = Color.Lerp(Color.white, light, .65f);
                RenderSettings.ambientSkyColor *= tint;
                RenderSettings.ambientEquatorColor *= tint;
                RenderSettings.ambientGroundColor *= tint;
            }
            Color skyHaze = preset ? preset.haze.Evaluate(t) : haze;
            RenderSettings.fogColor = valley ? skyHaze : Color.Lerp(skyHaze, haze, .16f + .44f * noonWeight);
            RenderSettings.fogDensity = (valley && preset ? preset.fogDensity : density) * (1 + amber * .24f + night * .12f);
            if (sky)
            {
                sky.SetFloat(ShaderIds.Twilight, amber);
                sky.SetFloat(ShaderIds.Night, night);
            }
        }

        // A different baking set is installed when entering the grotto. Resolve it
        // after the additive layers have loaded, including on the return journey.
        private static void BlendIndirectLight(float night)
        {
            var probes = ProbeReferenceVolume.instance;
            var set = probes.currentBakingSet;
            if (!probes.isInitialized || !set || !set.HasBakedData("Default") || !set.HasBakedData("Night")) return;
            if (probes.lightingScenario != "Default") probes.lightingScenario = "Default";
            probes.BlendLightingScenario(night > 0 ? "Night" : null, night);
        }

        static Color Tint(Color day, Color sunset, Color moon, float warm, float dark) =>
            Color.Lerp(Color.Lerp(day, sunset, warm), moon, dark);

        void OnDestroy()
        {
            if (valley)
            {
                Breeze = Vector3.zero;
                Shader.SetGlobalVector(GrassContact, Vector4.zero);
                Shader.SetGlobalVector(ValleyWind, Vector4.zero);
            }
            if (!sky) return;
            if (RenderSettings.skybox == sky) RenderSettings.skybox = original;
            Destroy(sky);
        }
    }
}
