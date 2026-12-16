using UnityEngine;

namespace CultivationGame.Core
{
    public interface IInteractable
    {
        void Interact(GameObject user);
    }

    /// <summary>How the player's body sells an interaction.</summary>
    public enum InteractGesture { Reach, Mine, None }

    /// <summary>Optional: interactables that want something other than the default reach.</summary>
    public interface IInteractGesture
    {
        InteractGesture Gesture { get; }
    }
}
