using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Gameplay.Save;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Interaction
{
    [RequireComponent(typeof(MeshRenderer))]
    public class SpiritEssence : MonoBehaviour, IAutoCollectable, ISaveable
    {
        [UnityEngine.Serialization.FormerlySerializedAs("essenceData")]
        [SerializeField] private EssenceData _essenceData;
        public EssenceData essenceData { get => _essenceData; set => _essenceData = value; }
        [SerializeField]
        [Tooltip("Unique identifier for this essence node, used to persist collection state across sessions.")]
        private string uniqueId;

        private MeshRenderer meshRenderer;
        private static MaterialPropertyBlock propertyBlock;

        private void Awake()
        {
            meshRenderer = GetComponent<MeshRenderer>();
        }

        public string SaveKey => "SpiritEssence/" + uniqueId;
        public int Order => 32;
        public object Capture() =>
            WorldState.IsCollected(uniqueId);
        public void Restore(object snapshot)
        {
            if (snapshot is true) WorldState.MarkCollected(uniqueId);
            else WorldState.CollectedIds.Remove(uniqueId);
            RestoreWorldState();
        }
        // Collected essences deactivate, but must be restorable by an earlier save.
        private void OnEnable() => SaveRegistry.Register(this);
        private void OnDestroy() => SaveRegistry.Unregister(this);

        private void Start()
        {
            gameObject.layer = PhysicsLayers.Pickup;
            RestoreWorldState();
            ApplyVisuals();
        }

        public void RestoreWorldState() => gameObject.SetActive(!WorldState.IsCollected(uniqueId));

        private void OnValidate()
        {
#if UNITY_EDITOR
            // Never bake a GUID into the prefab asset itself — every instance
            // would silently share it, so collecting one essence would mark
            // all copies as collected.
            if (string.IsNullOrEmpty(uniqueId) &&
                !UnityEditor.PrefabUtility.IsPartOfPrefabAsset(gameObject))
                uniqueId = System.Guid.NewGuid().ToString();
#endif
            if (meshRenderer == null) meshRenderer = GetComponent<MeshRenderer>();
            ApplyVisuals();
        }

        private void ApplyVisuals()
        {
            if (essenceData == null || meshRenderer == null) return;

            if (propertyBlock == null) propertyBlock = new MaterialPropertyBlock();

            meshRenderer.GetPropertyBlock(propertyBlock);
            propertyBlock.SetColor(ShaderIds.BaseColor, essenceData.essenceColor);
            meshRenderer.SetPropertyBlock(propertyBlock);
        }

        public void Interact(GameObject user)
        {
            if (essenceData == null || !gameObject.activeSelf) return;
            var inventory = user.GetComponent<IInventory>();
            if (inventory == null) return;

            if (!string.IsNullOrEmpty(uniqueId))
                WorldState.MarkCollected(uniqueId);

            inventory.AddItem(essenceData);

            // Essences were the one pickup with no feedback at all: no toast, no effect.
            ResourceExtractedEvent.Publish(essenceData, 1);
            ParticleEffects.PlayCollection(essenceData, transform.position);

            gameObject.SetActive(false);
        }
    }
}
