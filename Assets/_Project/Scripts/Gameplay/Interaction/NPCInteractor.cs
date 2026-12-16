using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Interaction
{
    /// <summary>
    /// Makes an NPC interactable: pressing E starts its dialogue tree.
    /// Place on an NPC GameObject (Interactable layer, with a collider) and
    /// assign the NPCData asset. DialogueUI listens for the raised event.
    /// </summary>
    public class NPCInteractor : MonoBehaviour, IInteractable, IInteractPrompt
    {
        private void OnDisable() => SceneRegistry<NPCInteractor>.Unregister(this);

        private void OnEnable() => SceneRegistry<NPCInteractor>.Register(this);

        [SerializeField] [Tooltip("NPC identity and dialogue entry point shown when the player interacts.")]
        private NPCData npcData;
        public bool OffersSeals => npcData && npcData.offersSeals;
        private void Start()
        {
            if (OffersSeals && !GetComponent<GuideMotion>()) gameObject.AddComponent<GuideMotion>();
        }
        public string InteractPrompt => npcData != null ? $"{npcData.npcName} — Talk" : "Talk";

        public void Interact(GameObject user)
        {
            if (npcData == null || npcData.startNode == null) return;
            DialogueRequestedEvent.Publish(npcData);
        }
    }
}
