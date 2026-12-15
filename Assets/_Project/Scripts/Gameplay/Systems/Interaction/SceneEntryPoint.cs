using UnityEngine;

namespace CultivationGame.Systems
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
            if (SceneTransitionData.RestoringSave) return;
            if (!SceneTransitionData.HasPendingDestination && !SceneTransitionData.HasPendingReturn)
                return;

            var player = CultivationGame.Player.PlayerPersistence.Current;
            if (player == null) return;

            Vector3 pos;
            float rotY;

            if (SceneTransitionData.HasPendingDestination)
            {
                pos = SceneTransitionData.DestinationPosition;
                rotY = SceneTransitionData.DestinationRotationY;
                SceneTransitionData.ClearDestination();
            }
            else
            {
                // A save loaded inside a side realm retains its return ticket. Only
                // consume it after actually arriving back in the recorded scene.
                if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != SceneTransitionData.ReturnScene) return;
                pos = SceneTransitionData.ReturnPosition;
                rotY = SceneTransitionData.ReturnRotationY;
                SceneTransitionData.ClearReturn();
            }

            player.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, rotY, 0f));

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
