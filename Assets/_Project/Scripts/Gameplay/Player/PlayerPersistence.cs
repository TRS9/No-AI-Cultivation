using UnityEngine;
using CultivationGame.Core;

namespace CultivationGame.Player
{
    /// <summary>
    /// Attach to the Player root GameObject.
    /// Keeps the player (and its camera child) alive across scene loads so portals
    /// work without duplicating the player setup in every scene.
    /// Destroys duplicates automatically when the scene is reloaded (e.g. New Game).
    /// </summary>
    [DefaultExecutionOrder(-90)] // Reject duplicate players before PlayerInput pairs devices.
    public class PlayerPersistence : MonoBehaviour
    {
        private static PlayerPersistence CurrentService => Services.Get<PlayerPersistence>();

        /// <summary>The live persistent player, if any.</summary>
        public static PlayerPersistence Current => CurrentService;

        /// <summary>
        /// Set by New Game: the next scene's player replaces the current one instead of
        /// being discarded as a duplicate (the old player's deferred Destroy may not have
        /// landed yet when the reloaded scene awakes).
        /// </summary>
        public static bool ReplaceOnNextLoad { get; set; }

        /// <summary>Retire the old player before a new scene can query or bind to it.</summary>
        public static void RetireCurrentPlayer()
        {
            CameraSystem.RetireCurrentRig();
            var old = CurrentService;
            Services.Unregister(old);
            Services.PlayerObject = null;
            ReplaceOnNextLoad = false;
            var player = old != null ? old.gameObject : null;
            if (player == null) return;
            // Destroy is deferred. Deactivation stops input, events and scene queries now.
            player.SetActive(false);
            Destroy(player);
        }

        private void Awake()
        {
            if (CurrentService != null && CurrentService != this)
            {
                if (ReplaceOnNextLoad)
                {
                    var old = CurrentService;
                    Services.Unregister(old);
                    old.gameObject.SetActive(false);
                    Destroy(old.gameObject);
                }
                else
                {
                    // A persistent player already exists — this one is a duplicate from a scene reload.
                    gameObject.SetActive(false);
                    Destroy(gameObject);
                    return;
                }
            }

            ReplaceOnNextLoad = false;
            Services.Register(this);
            Services.PlayerObject = gameObject;
            SceneLoader.Keep(gameObject);
        }

        private void Start()
        {
            // Scene objects (placement controller, crafting station) exist by now, so
            // the persistent UI can re-resolve everything it points at.
            if (CurrentService == this) PlayerSpawnedEvent.Publish(gameObject);
        }

        private void OnDestroy()
        {
            if (Services.PlayerObject == gameObject) Services.PlayerObject = null;
            if (CurrentService == this)
                Services.Unregister(this);
        }
    }
}
