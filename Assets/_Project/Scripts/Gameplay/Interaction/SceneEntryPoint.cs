using UnityEngine;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Interaction
{
    /// <summary>
    /// Place one instance of this in every scene that can be entered via a Portal.
    /// Runs in Start (after SaveService.Awake) and teleports the player to the
    /// position stored by SceneTransitionData when entering through a portal.
    /// Does nothing when loading from a save file (SaveService handles that path).
    /// </summary>
    public class SceneEntryPoint : MonoBehaviour
    {
        private void Start()
        {
            var player = CultivationGame.Player.PlayerPersistence.Current;
            if (player == null || !SpawnPoint.TryConsume(gameObject.scene.name, out var spawn)) return;
            var pos = spawn.Position;
            player.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, spawn.Yaw, 0f));

            var rb = player.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.position = pos;
                if (rb.TryGetComponent<CultivationGame.Player.PlayerLocomotion>(out var locomotion))
                    locomotion.ResetMotion();
                else if (!rb.isKinematic)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
            }
        }
    }
}
