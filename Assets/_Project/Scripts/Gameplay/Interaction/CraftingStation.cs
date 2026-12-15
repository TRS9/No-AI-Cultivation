using CultivationGame.Core;
using UnityEngine;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Interaction
{
    public class CraftingStation : MonoBehaviour, IInteractable, IInteractPrompt
    {
        private void OnDisable() => SceneRegistry<CraftingStation>.Unregister(this);

        private void OnEnable() => SceneRegistry<CraftingStation>.Register(this);

        [SerializeField] [Tooltip("Name shown in the interact prompt.")] private string displayName = "Alchemy Table";
        public string InteractPrompt => $"{displayName} — Refine pills";

        private void Start() => PainterlyMeadow.RegisterWorkshop(transform);
        private void OnDestroy() => PainterlyMeadow.RemoveWorkshop(transform);

        public void Interact(GameObject user)
        {
            CraftingStationInteractedEvent.Publish();
        }
    }
}
