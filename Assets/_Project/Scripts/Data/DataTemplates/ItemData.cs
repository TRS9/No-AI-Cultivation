using UnityEngine;

namespace CultivationGame.Data
{
    public enum ItemType
    {
        Essence,
        Pill,
        RawMaterial
    }

    public abstract class ItemData : ScriptableObject
    {
        [SerializeField, Tooltip("Stable save ID — set once, never rename. Falls back to asset name if empty.")]
        private string itemId;

        /// <summary>Stable identifier used for save/load. Falls back to the asset's file name.</summary>
        public string ItemId => string.IsNullOrEmpty(itemId) ? name : itemId;

        /// <summary>Player-facing name. Subclasses override with their authored display field.</summary>
        public virtual string DisplayName => name;

        [SerializeField, Min(1), Tooltip("How many of this item fit in one storage slot.")]
        private int stackSize = 100;

        /// <summary>Items per slot in slot-based containers. Never below 1.</summary>
        public int StackSize => Mathf.Max(1, stackSize);
        public bool MatchesSaveId(string value) => value == ItemId;
#if UNITY_EDITOR
        protected virtual void OnValidate() => SaveIdentity.Assign(this, ref itemId);
#endif

        public string description;
        public int qiValue;
        public Sprite icon;
        public GameObject collectionEffect;
        public ItemType itemType;
    }
}
