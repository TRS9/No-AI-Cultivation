using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Gameplay.Factory;
using CultivationGame.Player;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Progression
{
    /// <summary>
    /// The scene's breakthrough service. Sub-stages advance on their own as maximum Qi rises
    /// (<see cref="PlayerStats.AdvanceSubStages"/>); a major realm is entered only by stepping
    /// into a prepared <see cref="MedicineBath"/>, which this service performs for the UI.
    /// </summary>
    public class BreakthroughSystem : MonoBehaviour
    {
        private static BreakthroughSystem CurrentService => Services.Get<BreakthroughSystem>();

        [SerializeField] [Tooltip("Reference to the player's stats, used to read current realm and Qi.")] private PlayerStats playerStats;

        private void Awake()
        {
            if (CurrentService != null && CurrentService != this) { Destroy(this); return; }
            Services.Register(this);
        }

        private void OnDestroy()
        {
            if (CurrentService == this) Services.Unregister(this);
        }

        private void Start() => BindPlayer();

        private void BindPlayer()
        {
            if (PlayerPersistence.Current != null)
                playerStats = PlayerPersistence.Current.GetComponent<PlayerStats>();
        }

        private void OnEnable() => EventBus<PlayerSpawnedEvent>.Subscribe(ReceivePlayerSpawned);
        private void OnDisable() => EventBus<PlayerSpawnedEvent>.Unsubscribe(ReceivePlayerSpawned);

        private void ReceivePlayerSpawned(PlayerSpawnedEvent value) => BindPlayer();

        public static bool IsMajorBoundary(RealmDefinition realm)
            => realm && realm.nextRealm && realm.nextRealm.majorRealm != realm.majorRealm;

        /// <summary>Steps the player into the bath. False when the bath or the player is not ready.</summary>
        public bool StepIntoBath(MedicineBath bath)
        {
            if (playerStats == null) BindPlayer();
            if (playerStats == null || bath == null) return false;
            return bath.TryStepIn(playerStats);
        }
    }
}
