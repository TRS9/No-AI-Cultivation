using CultivationGame.Core;
using CultivationGame.Data;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CultivationGame.Systems
{
    /// <summary>One local copy of the sky and one directional light per outdoor scene.</summary>
    [DefaultExecutionOrder(500)]
    public sealed class ValleyLight : MonoBehaviour
    {
        Light sun;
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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register()
        {
            SceneManager.sceneLoaded -= Enter;
            SceneManager.sceneLoaded += Enter;
        }

        static void Enter(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "Universe" && scene.name != "MinorRealm" && scene.name != "Grotto") return;
            var host = new GameObject("Realm atmosphere");
            SceneManager.MoveGameObjectToScene(host, scene);
            host.AddComponent<ValleyLight>();
        }

        void Start()
        {
            var scene = gameObject.scene;
            valley = scene.name == "Universe";
            if (scene.name == "Grotto")
            {
                foreach (var station in FindObjectsByType<CraftingStation>(FindObjectsSortMode.None))
                    if (station.gameObject.scene == scene) Motes(station.transform, true);
                enabled = false;
                return;
            }
            if (valley)
            {
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var prop in root.GetComponentsInChildren<Transform>())
                        if (prop.name == "WayLantern")
                            lanterns.Add(LocalLight(prop, 2.45f, 9.5f, new Color(1,.52f,.16f)));
            }
            fill = LocalLight(transform, 0, 7, new Color(.56f,.81f,1));
            foreach (var mark in FindObjectsByType<WorldTrigger>(FindObjectsSortMode.None))
                    if (ValleyJourney.IndexOf(mark.TriggerId) >= 0) mark.gameObject.AddComponent<SealBeacon>();
            foreach (var candidate in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (candidate.gameObject.scene == scene && candidate.type == LightType.Directional &&
                    (!sun || candidate.intensity > sun.intensity)) sun = candidate;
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
            Motes(transform, false);
        }

        public static void Motes(Transform parent, bool sparks)
        {
            var system = EffectFactory.Create(parent, Vector3.up * (sparks ? .6f : 0), new EffectFactory.Spec
            {
                name = sparks ? "Furnace embers" : "Drifting pollen",
                colorA = new Color(1.7f,1.3f,.48f), colorB = sparks ? new Color(1,.34f,.08f) : new Color(.54f,1,.85f),
                lifetime = sparks ? 2 : 6, speedMin = .14f, speedMax = sparks ? 1 : .45f,
                radius = sparks ? .55f : 11, sizeMin = .024f, sizeMax = sparks ? .08f : .115f,
                upward = true, coneAngle = 24, loop = true, worldSpace = true,
                rate = sparks ? 6 : 16, maxParticles = sparks ? 20 : 100
            });
            var drift = system.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;
            drift.x = sparks ? .08f : .38f;
            system.Play();
        }

        void Update()
        {
            var state = ValleyJourney.State;
            state.daylight = Mathf.Repeat(state.daylight + Time.deltaTime, ValleyJourney.CycleSeconds);
            if (Time.time < nextTick) return;
            nextTick = Time.time + .1f;
            var camera = Camera.main;
            if (camera) transform.position = camera.transform.position - Vector3.up * 2;
            if (!sun || SceneManager.GetActiveScene() != gameObject.scene) return;
            float phase = state.daylight / ValleyJourney.CycleSeconds * Mathf.PI * 2 - .65f;
            float altitude = Mathf.Cos(phase);
            float night = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.12f,-.58f,altitude));
            float amber = 1 - Mathf.SmoothStep(0, 1, Mathf.Abs(altitude) / .64f);
            float noonWeight = Mathf.Clamp01(altitude);
            float lightLevel = Mathf.Clamp01(night + amber * .6f);
            var player = CultivationGame.Player.PlayerPersistence.Current;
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
            sun.intensity = intensity * Mathf.Lerp(.72f + .28f * noonWeight, .52f, night);
            sun.color = Tint(noon, new Color(1,.65f,.4f), new Color(.53f,.69f,1), amber, night);
            RenderSettings.ambientSkyColor = Tint(ambient * 1.12f, new Color(.76f,.63f,.69f), new Color(.47f,.58f,.78f), amber, night);
            RenderSettings.ambientEquatorColor = Tint(equator * 1.12f, new Color(.62f,.47f,.42f), new Color(.32f,.44f,.57f), amber, night);
            RenderSettings.ambientGroundColor = Color.Lerp(ground,new Color(.15f,.23f,.28f),night);
            RenderSettings.fogColor = Tint(haze, new Color(.97f,.65f,.45f), new Color(.13f,.23f,.39f), amber, night);
            RenderSettings.fogDensity = density * (1 + amber * .24f + night * .12f);
            if (sky)
            {
                sky.SetFloat(ShaderIds.Twilight, amber);
                sky.SetFloat(ShaderIds.Night, night);
            }
        }

        static Color Tint(Color day, Color sunset, Color moon, float warm, float dark) =>
            Color.Lerp(Color.Lerp(day, sunset, warm), moon, dark);

        void OnDestroy()
        {
            if (!sky) return;
            if (RenderSettings.skybox == sky) RenderSettings.skybox = original;
            Destroy(sky);
        }
    }
}
