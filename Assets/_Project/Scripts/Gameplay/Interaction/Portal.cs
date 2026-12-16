using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Interaction
{
    public class Portal : ScenePortal
    {
        private void OnDisable() => SceneRegistry<Portal>.Unregister(this);

        private void OnEnable() => SceneRegistry<Portal>.Register(this);

        public override string InteractPrompt => isExitPortal ? "Portal — Return" : $"Portal — Travel to {destinationScene}";

        [SerializeField]
        [Tooltip("Name of the scene to load when the player interacts with this portal.")]
        private string destinationScene;
        [SerializeField]
        [Tooltip("When true, this portal returns the player to their previous scene and position.")]
        private bool isExitPortal;
        [SerializeField] private string fallbackReturnScene = "Universe";
        [SerializeField] private Vector3 fallbackReturnPosition = new Vector3(346, 1, 260);

        // World-space position where the player will appear in the destination scene.
        // Set this in the Inspector to the grotto entrance spawn coordinates.
        [SerializeField]
        [Tooltip("World-space position where the player spawns in the destination scene.")]
        private Vector3 destinationSpawnPosition;
        [SerializeField]
        [Tooltip("Yaw (Y-axis rotation) applied to the player upon entering the destination scene.")]
        private float destinationSpawnRotationY;

        public void SetAsExitPortal() => isExitPortal = true;
        public bool IsExitPortal => isExitPortal;

        protected override void Travel(Transform traveller)
        {
            if (isExitPortal)
                Return(fallbackReturnScene, new SpawnPoint(fallbackReturnPosition, 0));
            else
                Enter(traveller, destinationScene, new SpawnPoint(destinationSpawnPosition, destinationSpawnRotationY));
        }
    }
}
