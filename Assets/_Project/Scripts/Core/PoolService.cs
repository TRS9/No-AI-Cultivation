using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace CultivationGame.Core
{
    public interface IPoolable
    {
        void OnSpawn();
        void OnDespawn();
    }

    /// <summary>One owning pool per prefab. All inactive instances live below this service.</summary>
    public sealed class PoolService : MonoBehaviour
    {
        [SerializeField] private PoolConfig _config;
        private readonly Dictionary<GameObject, ObjectPool<GameObject>> _pools = new();
        private readonly Dictionary<GameObject, ObjectPool<GameObject>> _active = new();
        private readonly Dictionary<GameObject, IPoolable[]> _callbacks = new();
        private Transform _storage;

        private void Awake()
        {
            _storage = new GameObject("Inactive instances").transform;
            _storage.SetParent(transform, false);
            _storage.gameObject.SetActive(false);
            Services.Register(this);
            UnityEngine.SceneManagement.SceneManager.sceneUnloaded += Prune;
            if (_config == null) return;
            foreach (var item in _config.Entries)
                if (item.Prefab != null) Prewarm(item.Prefab, item.Count);
        }

        private ObjectPool<GameObject> For(GameObject prefab)
        {
            if (prefab == null) throw new ArgumentNullException(nameof(prefab));
            if (_pools.TryGetValue(prefab, out var existing)) return existing;
            var pool = new ObjectPool<GameObject>(() =>
            {
                var obj = Instantiate(prefab, _storage);
                obj.SetActive(false);
                _callbacks[obj] = obj.GetComponentsInChildren<IPoolable>(true);
                return obj;
            }, actionOnDestroy: obj =>
            {
                _callbacks.Remove(obj);
                if (obj != null) Destroy(obj);
            }, maxSize: 1024);
            _pools.Add(prefab, pool);
            return pool;
        }

        // A runtime template stays inactive with the owning service. Detached
        // instances live in the active content scene, so portals retire them too.
        private readonly Dictionary<Type, GameObject> templates = new();

        public static T Rent<T>(Func<GameObject> create, Vector3 position, Transform parent = null)
            where T : Component
        {
            var service = Services.Get<PoolService>();
            GameObject go;
            if (service)
            {
                if (!service.templates.TryGetValue(typeof(T), out var template) || !template)
                {
                    template = create();
                    template.SetActive(false);
                    template.transform.SetParent(service._storage, false);
                    service.templates[typeof(T)] = template;
                }
                go = service.Spawn(template, position, Quaternion.identity, parent);
                if (!parent)
                {
                    go.transform.SetParent(null, true);
                    var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                    if (go.scene != scene) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
                }
            }
            else
            {
                go = create();
                go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(position, Quaternion.identity);
            }
            return go.GetComponent<T>();
        }

        public static void Return(GameObject instance)
        {
            var service = Services.Get<PoolService>();
            if (!service || !service.Despawn(instance)) Destroy(instance);
        }

        public void Prewarm(GameObject prefab, int count)
        {
            var pool = For(prefab);
            count = Mathf.Clamp(count, 0, 1024);
            if (pool.CountInactive >= count) return;
            var batch = new GameObject[count];
            for (int i = 0; i < count; ++i) batch[i] = pool.Get();
            foreach (var obj in batch) pool.Release(obj);
        }

        public GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent = null)
        {
            var pool = For(prefab);
            GameObject obj = pool.Get();
            _active.Add(obj, pool);
            obj.transform.SetParent(parent != null ? parent : transform, false);
            obj.transform.SetPositionAndRotation(position, rotation);
            obj.transform.localScale = prefab.transform.localScale;
            obj.SetActive(true);
            foreach (var callback in _callbacks[obj]) callback.OnSpawn();
            return obj;
        }

        public bool Despawn(GameObject obj)
        {
            if (obj == null || !_active.Remove(obj, out var pool)) return false;
            foreach (var callback in _callbacks[obj]) callback.OnDespawn();
            obj.SetActive(false);
            obj.transform.SetParent(_storage, false);
            pool.Release(obj);
            return true;
        }

        // A scene can own long-lived children such as glimmers or ambient emitters.
        // Unity destroys those with the scene, so drop the dead callback references too.
        private void Prune(UnityEngine.SceneManagement.Scene scene)
        {
            var retired = new List<GameObject>();
            foreach (var obj in _active.Keys)
                if (!obj) retired.Add(obj);
            foreach (var obj in retired)
            {
                _active.Remove(obj);
                _callbacks.Remove(obj);
            }
        }

        private void OnDestroy()
        {
            UnityEngine.SceneManagement.SceneManager.sceneUnloaded -= Prune;
            Services.Unregister(this);
            foreach (var pair in _active)
                if (pair.Key != null && !pair.Key.transform.IsChildOf(transform)) Destroy(pair.Key);
            _active.Clear();
            _callbacks.Clear();
            _pools.Clear();
        }
    }
}
