using System.Collections;
using CultivationGame.Core;
using CultivationGame.Data;
using UnityEngine;
using CultivationGame.Gameplay.Effects;

namespace CultivationGame.Systems
{
    /// <summary>Short emissions live independently of the object that triggered them.</summary>
    public static class ParticleEffects
    {
        private static VfxLibrary Library => VisualLibrary.Current.effects;
        public static Material AdditiveMaterial => Library.additive;

        private static PoolService Pool()
        {
            var pool = Services.Get<PoolService>();
            if (!pool) pool = new GameObject("Local effects pool").AddComponent<PoolService>();
            return pool;
        }

        public static ParticleSystem Attach(Transform parent, Vector3 offset, string key, Color? tint = null)
        {
            var pool = Pool();
            var instance = pool.Spawn(Library.Particle(key), parent.TransformPoint(offset), parent.rotation, parent);
            var ps = instance.GetComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (tint.HasValue) Tint(ps, tint.Value);
            return ps;
        }

        private static void Tint(ParticleSystem ps, Color tint)
        {
            var main = ps.main;
            main.startColor = new ParticleSystem.MinMaxGradient(tint, main.startColor.colorMax);
        }

        public static void Release(ref ParticleSystem ps)
        {
            if (!ps) return;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var pool = Services.Get<PoolService>();
            if (pool)
            {
                // During scene unload Unity locks the entire parent hierarchy. The
                // scene owns such children until destruction, and PoolService.Prune
                // removes their leases. Temporary disables can return next frame.
                if (ps.gameObject.activeInHierarchy) pool.Despawn(ps.gameObject);
                else if (pool.isActiveAndEnabled && ps.gameObject.scene.isLoaded)
                    pool.StartCoroutine(ReturnAfter(pool, ps.gameObject, 0));
            }
            ps = null;
        }

        public static void Burst(string key, Vector3 position, int count = 0, Color? tint = null)
        {
            var pool = Pool();
            var instance = pool.Spawn(Library.Particle(key), position, Quaternion.identity);
            var ps = instance.GetComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (tint.HasValue) Tint(ps, tint.Value);
            if (count > 0) ps.Emit(count);
            else ps.Play();
            pool.StartCoroutine(ReturnAfter(pool, instance, ps.main.startLifetime.constantMax + .1f));
        }

        public static void PlayCollection(ItemData item, Vector3 position)
        {
            if (!item || !item.collectionEffect) return;
            var pool = Pool();
            var instance = pool.Spawn(item.collectionEffect, position, Quaternion.identity);
            var ps = instance.GetComponentInChildren<ParticleSystem>();
            if (ps) ps.Play();
            float lifetime = ps ? ps.main.duration + ps.main.startLifetime.constantMax : 3f;
            pool.StartCoroutine(ReturnAfter(pool, instance, lifetime));
        }

        private static IEnumerator ReturnAfter(PoolService pool, GameObject instance, float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (instance && pool) pool.Despawn(instance);
        }
    }
}
