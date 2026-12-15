using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.UI;

namespace CultivationGame.Presentation.UI.Combat
{
    /// <summary>
    /// Gives every enemy a floating health bar as it spawns.
    ///
    /// The attachment lives here rather than on EnemyAI because EnemyAI is in the Systems
    /// assembly, which cannot reference CultivationGame.UI. Listening for the spawn event
    /// from the UI side gets the same result without inverting the assembly graph.
    /// </summary>
    public class EnemyHealthBarSpawner : MonoBehaviour
    {
        [Tooltip("Height above the enemy's origin to float the bar.")]
        [SerializeField] private float heightOffset = 2.2f;
        [Tooltip("Seconds of no damage before a bar hides again.")]
        [SerializeField] private float hideDelay = 3f;

        private static EnemyHealthBarSpawner CurrentService => Services.Get<EnemyHealthBarSpawner>();

        /// <summary>
        /// Creates the spawner without a scene edit. Every enemy prefab and every scene
        /// would otherwise have to be touched by hand to get bars, which is how the
        /// health bar component ended up shipped-but-unused in the first place.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (CurrentService != null) return;
            var go = new GameObject("EnemyHealthBarSpawner");
            Services.Register(go.AddComponent<EnemyHealthBarSpawner>());
            SceneLoader.Keep(go, true);
        }

        private void OnEnable()
        {
            EventBus<EnemySpawnedEvent>.Unsubscribe(ReceiveEnemySpawned);
            EventBus<EnemySpawnedEvent>.Subscribe(ReceiveEnemySpawned);
        }

        private void OnDisable()
        {
            EventBus<EnemySpawnedEvent>.Unsubscribe(ReceiveEnemySpawned);
        }

        private void ReceiveEnemySpawned(EnemySpawnedEvent value) => HandleEnemySpawned(value.Enemy.Resolve<UnityEngine.MonoBehaviour>());

        private void HandleEnemySpawned(MonoBehaviour enemy)
        {
            if (enemy == null) return;
            var go = enemy.gameObject;

            // Enemies restored from a save raise the spawn event again; never stack bars.
            if (go.GetComponentInChildren<EnemyHealthBarUI>(true) != null) return;
            if (go.GetComponentInChildren<HealthSystem>(true) == null) return;

            var bar = go.AddComponent<EnemyHealthBarUI>();
            bar.offset = new Vector3(0f, heightOffset, 0f);
            bar.hideDelay = hideDelay;
        }
    }
}
