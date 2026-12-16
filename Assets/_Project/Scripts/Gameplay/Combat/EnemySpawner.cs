using CultivationGame.Core;
using System.Collections;
using UnityEngine;
using CultivationGame.Data;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Combat
{
    /// <summary>
    /// Keeps one enemy alive at a spawn point. When it dies, a replacement appears
    /// after 'respawnSeconds' so the encounter can be replayed during testing.
    /// </summary>
    public class EnemySpawner : MonoBehaviour
    {
        [SerializeField] private GameObject enemyPrefab;
        [SerializeField] private EnemyData enemyData;
        [SerializeField] private float respawnSeconds = 45f;
        [SerializeField] private bool spawnOnStart = true;

        private GameObject _current;
        private bool _respawning;

        public GameObject Current => _current;

        public void Configure(GameObject prefab, EnemyData data, float respawn)
        {
            enemyPrefab = prefab; enemyData = data; respawnSeconds = respawn;
        }

        private void Start()
        {
            if (spawnOnStart) Spawn();
        }

        private void OnEnable() => EventBus<EnemyDiedEvent>.Subscribe(ReceiveEnemyDied);
        private void OnDisable() => EventBus<EnemyDiedEvent>.Unsubscribe(ReceiveEnemyDied);

        private void ReceiveEnemyDied(EnemyDiedEvent value) => HandleEnemyDied(value.Enemy.Resolve<UnityEngine.MonoBehaviour>());

        /// <summary>
        /// The respawn clock starts when our enemy dies rather than when its corpse is
        /// finally destroyed, so the delay no longer includes the death-effect linger.
        /// </summary>
        private void HandleEnemyDied(MonoBehaviour enemy)
        {
            if (_respawning || enemyPrefab == null) return;
            if (enemy == null || _current == null || enemy.gameObject != _current) return;
            StartCoroutine(RespawnAfterDelay());
        }

        public GameObject Spawn()
        {
            if (enemyPrefab == null) return null;
            _current = Instantiate(enemyPrefab, transform.position, transform.rotation);
            _current.name = enemyData != null ? enemyData.enemyName : enemyPrefab.name;
            var ai = _current.GetComponent<EnemyAI>();
            if (ai != null && enemyData != null) ai.enemyData = enemyData;
            var loot = _current.GetComponent<EnemyLoot>();
            if (loot != null && enemyData != null) loot.enemyData = enemyData;
            return _current;
        }

        private IEnumerator RespawnAfterDelay()
        {
            _respawning = true;
            yield return new WaitForSeconds(respawnSeconds);
            Spawn();
            _respawning = false;
        }
    }
}
