using System.Collections.Generic;
using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Gameplay.Save;

namespace CultivationGame.Gameplay.Interaction
{
    /// <summary>
    /// Wreckage in a minor realm, like a crash site: opened once for pills, ingredient bundles
    /// and sometimes an alternate recipe manual. Minor realms have no veins and allow no
    /// building, so these caches are the reason to travel there.
    ///
    /// <para>Contents are rolled by the realm generator from the realm seed, so the same realm
    /// always holds the same caches. Opened state is the cache's id in
    /// <see cref="WorldState.CollectedIds"/>, which the save already carries.</para>
    /// </summary>
    public class LootCache : MonoBehaviour, IInteractable, IInteractPrompt
    {
        [SerializeField] private string uniqueId;
        [SerializeField] private List<LootResult> contents = new();
        [SerializeField] private RecipeData manual;
        [Tooltip("Hidden once the cache has been opened (the lid).")]
        [SerializeField] private GameObject closedVisual;

        public string UniqueId => uniqueId;
        public IReadOnlyList<LootResult> Contents => contents;
        public RecipeData Manual => manual;
        public bool IsOpened => !string.IsNullOrEmpty(uniqueId) && WorldState.IsCollected(uniqueId);

        public string InteractPrompt => IsOpened ? "Wreckage — empty" : "Wreckage — search";

        public void Initialize(string id, List<LootResult> loot, RecipeData alternate, GameObject lid = null)
        {
            uniqueId = id;
            contents = loot ?? new List<LootResult>();
            manual = alternate;
            if (lid != null) closedVisual = lid;
            RefreshVisual();
        }

        private void Start() => RefreshVisual();

        public void Interact(GameObject user)
        {
            if (IsOpened) return;
            var inventory = user != null ? user.GetComponent<IInventory>() : null;
            if (inventory == null) return;
            var found = new List<string>();
            foreach (var entry in contents)
            {
                if (entry.item == null || entry.amount <= 0) continue;
                inventory.AddItem(entry.item, entry.amount);
                found.Add($"{entry.amount}× {entry.item.DisplayName}");
            }
            if (manual != null && RecipeUnlocks.Find(manual))
            {
                found.Add($"recipe: {manual.recipeName}");
                NotificationEvent.Publish($"Alternate recipe found — {manual.recipeName}", NotificationKind.Success);
            }
            WorldState.MarkCollected(uniqueId);
            NotificationEvent.Publish(found.Count > 0 ? $"Salvaged {string.Join(", ", found)}" : "The wreckage is empty.",
                found.Count > 0 ? NotificationKind.Success : NotificationKind.Info);
            RefreshVisual();
        }

        private void RefreshVisual()
        {
            if (closedVisual != null) closedVisual.SetActive(!IsOpened);
        }
    }
}
