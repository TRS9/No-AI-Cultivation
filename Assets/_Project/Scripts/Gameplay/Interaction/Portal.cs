using UnityEngine;
using UnityEngine.SceneManagement;
using CultivationGame.Core;

namespace CultivationGame.Systems
{
    public class Portal : MonoBehaviour, IInteractable, IInteractPrompt
    {
        private void OnDisable() => SceneRegistry<Portal>.Unregister(this);

        private void OnEnable() => SceneRegistry<Portal>.Register(this);

        public string InteractPrompt => isExitPortal ? "Portal — Return" : $"Portal — Travel to {destinationScene}";

        [SerializeField] [Tooltip("Name of the scene to load when the player interacts with this portal.")] private string destinationScene;
        [SerializeField] [Tooltip("When true, this portal returns the player to their previous scene and position.")] private bool isExitPortal;
        [SerializeField] private string fallbackReturnScene = "Universe";
        [SerializeField] private Vector3 fallbackReturnPosition = new Vector3(346, 1, 260);

        // World-space position where the player will appear in the destination scene.
        // Set this in the Inspector to the grotto entrance spawn coordinates.
        [SerializeField] [Tooltip("World-space position where the player spawns in the destination scene.")] private Vector3 destinationSpawnPosition;
        [SerializeField] [Tooltip("Yaw (Y-axis rotation) applied to the player upon entering the destination scene.")] private float destinationSpawnRotationY;

        public void SetAsExitPortal() => isExitPortal = true;
        public bool IsExitPortal => isExitPortal;

        public void Interact(GameObject user)
        {
            if (CultivationGame.Core.UniverseLayers.Loading) return;
            if (isExitPortal)
            {
                if (!SceneTransitionData.HasPendingReturn || string.IsNullOrEmpty(SceneTransitionData.ReturnScene) ||
                    SceneTransitionData.ReturnScene == SceneManager.GetActiveScene().name ||
                    !Application.CanStreamedLevelBeLoaded(SceneTransitionData.ReturnScene))
                    SceneTransitionData.SetReturn(fallbackReturnScene, fallbackReturnPosition, 0);
                SceneTransitionData.CaptureBeforeTransition();
                SceneTransitionData.RestoringSave = false;
                // Leaving the minor realm — clear the flag so saves made afterwards
                // don't carry stale realm data.
                SceneTransitionData.IsMinorRealm = false;
                SceneLoader.Load(SceneTransitionData.ReturnScene);
            }
            else
            {
                SceneTransitionData.CaptureBeforeTransition();
                SceneTransitionData.SetReturn(
                    SceneManager.GetActiveScene().name,
                    user.transform.position,
                    user.transform.eulerAngles.y);
                SceneTransitionData.SetDestination(destinationSpawnPosition, destinationSpawnRotationY);
                SceneLoader.Load(destinationScene);
            }
        }
    }
}
