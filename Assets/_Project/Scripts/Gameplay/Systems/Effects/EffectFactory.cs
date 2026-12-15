using CultivationGame.Core;
using UnityEngine;
using CultivationGame.Data;

namespace CultivationGame.Systems
{
    /// <summary>
    /// Builds small, self-contained particle effects at runtime so the slice needs
    /// no hand-authored VFX assets. Every effect uses an additive unlit material and
    /// a soft round sprite generated once.
    /// </summary>
    public static class EffectFactory
    {
        private static Material _additive;
        private static Texture2D _softDot;

        /// <summary>
        /// Plays an item's authored pickup effect at a world position. ItemData has carried
        /// a collectionEffect field all along and nothing ever spawned it, so the few items
        /// that author one showed no feedback when collected.
        /// </summary>
        public static void PlayCollection(ItemData item, Vector3 position)
        {
            if (item == null || item.collectionEffect == null) return;
            var instance = Object.Instantiate(item.collectionEffect, position, Quaternion.identity);

            // Effects are fire-and-forget; clean up by the particle system's own lifetime
            // so an unparented prefab cannot accumulate in the scene.
            float life = 3f;
            var ps = instance.GetComponentInChildren<ParticleSystem>();
            if (ps != null) life = Mathf.Max(0.5f, ps.main.duration + ps.main.startLifetime.constantMax);
            Object.Destroy(instance, life);
        }

        public static Material AdditiveMaterial
        {
            get
            {
                if (_additive != null) return _additive;
                // A preloaded material keeps the runtime shader and its transparent
                // variant in builds. Shader.Find alone is stripped when no scene uses it.
                var template = VisualLibrary.Current.AdditiveParticles;
                _additive = template != null ? new Material(template) :
                    new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                _additive.name = "Slice Additive Particles";
                _additive.SetFloat(ShaderIds.Surface, 1); _additive.SetFloat(ShaderIds.Blend, 1);
                _additive.SetFloat(ShaderIds.SrcBlend, (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _additive.SetFloat(ShaderIds.DstBlend, (float)UnityEngine.Rendering.BlendMode.One);
                _additive.SetFloat(ShaderIds.ZWrite, 0);
                _additive.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _additive.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                _additive.mainTexture = SoftDot;
                return _additive;
            }
        }

        public static Texture2D SoftDot
        {
            get
            {
                if (_softDot != null) return _softDot;
                const int size = 32;
                _softDot = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "SoftDot", wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x + 0.5f) / size - 0.5f, dy = (y + 0.5f) / size - 0.5f;
                        float d = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
                        float a = Mathf.Clamp01(1f - d);
                        a = a * a * (3f - 2f * a);
                        _softDot.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                _softDot.Apply();
                return _softDot;
            }
        }

        public struct Spec
        {
            public string name;
            public Color colorA, colorB;
            public float lifetime, speedMin, speedMax, sizeMin, sizeMax, gravity, radius, coneAngle, rate;
            public int burst, maxParticles;
            public bool loop, worldSpace, upward;
        }

        public static ParticleSystem Create(Transform parent, Vector3 localPosition, Spec spec)
        {
            var go = new GameObject(spec.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            var ps = go.AddComponent<ParticleSystem>();
            // AddComponent starts the system immediately (playOnAwake); duration can only
            // be changed while stopped and cleared.
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = spec.loop;
            main.duration = spec.loop ? 2f : Mathf.Max(0.2f, spec.lifetime);
            main.startLifetime = new ParticleSystem.MinMaxCurve(spec.lifetime * 0.7f, spec.lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(spec.speedMin, spec.speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(spec.sizeMin, spec.sizeMax);
            main.startColor = new ParticleSystem.MinMaxGradient(spec.colorA, spec.colorB);
            main.gravityModifier = spec.gravity;
            main.simulationSpace = spec.worldSpace ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.maxParticles = Mathf.Max(8, spec.maxParticles);
            var emission = ps.emission;
            emission.rateOverTime = spec.loop ? spec.rate : 0f;
            if (spec.burst > 0) emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)spec.burst) });
            var shape = ps.shape;
            shape.shapeType = spec.upward ? ParticleSystemShapeType.Cone : ParticleSystemShapeType.Sphere;
            // Unity's cone emits along local +Z; tip it upward for meditation/smoke.
            if (spec.upward) shape.rotation = new Vector3(-90f, 0f, 0f);
            shape.radius = Mathf.Max(0.01f, spec.radius);
            shape.angle = spec.coneAngle;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var size = ps.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.15f));
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = AdditiveMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Stop();
            return ps;
        }

        public static void Burst(ParticleSystem ps, Vector3 worldPosition, int count = 0)
        {
            if (ps == null) return;
            ps.transform.position = worldPosition;
            if (count > 0) ps.Emit(count); else ps.Play();
        }
    }
}
