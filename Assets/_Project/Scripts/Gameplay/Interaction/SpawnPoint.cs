using UnityEngine;
using CultivationGame.Gameplay.Save;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Interaction
{
    public readonly struct SpawnPoint
    {
        public Vector3 Position { get; }
        public float Yaw { get; }

        public SpawnPoint(Vector3 position, float yaw)
        {
            Position = position;
            Yaw = yaw;
        }

        public static bool TryConsume(string scene, out SpawnPoint point)
        {
            point = default;
            if (SceneTransitionData.RestoringSave) return false;
            if (SceneTransitionData.HasPendingDestination)
            {
                point = new SpawnPoint(SceneTransitionData.DestinationPosition, SceneTransitionData.DestinationRotationY);
                SceneTransitionData.ClearDestination();
                return true;
            }
            // A save inside a side realm still needs its ticket when the player actually returns.
            if (!SceneTransitionData.HasPendingReturn || scene != SceneTransitionData.ReturnScene) return false;
            point = new SpawnPoint(SceneTransitionData.ReturnPosition, SceneTransitionData.ReturnRotationY);
            SceneTransitionData.ClearReturn();
            return true;
        }
    }
}
