using System.Collections.Generic;
using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Simulation.Factory;

namespace CultivationGame.Gameplay.Factory
{
    /// <summary>The player opened a medicine bath.</summary>
    public readonly struct MedicineBathInteractedEvent : IGameEvent
    {
        public MedicineBath Bath { get; }
        public MedicineBathInteractedEvent(MedicineBath bath) => Bath = bath;
        public static void Publish(MedicineBath bath) =>
            EventBus<MedicineBathInteractedEvent>.Raise(new MedicineBathInteractedEvent(bath));
    }

    /// <summary>
    /// The major-realm breakthrough, built like a Space Elevator. Each major realm asks the bath
    /// for a list of items (<see cref="RealmDefinition.BathRequirements"/>); pipes and the player
    /// fill it, and once the list is complete and maximum Qi has reached the realm's ceiling the
    /// player steps in and enters the next major realm. The contents are used up.
    ///
    /// <para>It does nothing else: it draws no Qi, gives no Qi and never feeds anything back out.
    /// It only accepts what the current list still lacks, so a pipe backs up instead of
    /// flooding it.</para>
    /// </summary>
    public class MedicineBath : MonoBehaviour, IInteractable, IMachineConnectable, IMachineDataReceiver, IInteractPrompt
    {
        private static readonly List<RecipeIngredient> NoRequirements = new();

        [Header("Machine Configuration")]
        [SerializeField] private MachineData machineData;

        private readonly MachineInventory _contents = new(0);
        private readonly SealedBuffer _sealed = new();

        public MachineData MachineData => machineData;
        public IItemBuffer InputInventory => _contents;
        public IItemBuffer OutputInventory => _sealed;
        public IItemBuffer Contents => _contents;

        public void SetMachineData(MachineData data) => machineData = data;

        private static PlayerStats Player => Services.Get<PlayerStats>();

        /// <summary>The list for the player's current major realm.</summary>
        public IReadOnlyList<RecipeIngredient> Requirements => RequirementsFor(Player != null ? Player.currentRealm : null);

        public static IReadOnlyList<RecipeIngredient> RequirementsFor(RealmDefinition realm)
        {
            if (realm == null || realm.LastStep.nextRealm == null) return NoRequirements;
            return realm.BathRequirements ?? NoRequirements;
        }

        public int Held(ItemData item) => item != null && _contents.Items.TryGetValue(item, out int n) ? n : 0;

        public int Needed(ItemData item) => Needed(Requirements, item);

        public static int Needed(IReadOnlyList<RecipeIngredient> list, ItemData item)
        {
            int total = 0;
            if (item == null || list == null) return 0;
            foreach (var entry in list) if (entry.item == item) total += Mathf.Max(0, entry.amount);
            return total;
        }

        public int Remaining(ItemData item) => Mathf.Max(0, Needed(item) - Held(item));

        /// <summary>Pipes deliver only what the list still lacks.</summary>
        public bool AcceptsItem(ItemData item) => Remaining(item) > 0;

        /// <summary>Every entry of the current list is present. False when there is no list (the last realm).</summary>
        public bool IsComplete
        {
            get
            {
                var list = Requirements;
                if (Player == null || Player.currentRealm == null || Player.currentRealm.LastStep.nextRealm == null)
                    return false;
                foreach (var entry in list)
                    if (entry.item != null && Held(entry.item) < Needed(list, entry.item)) return false;
                return true;
            }
        }

        public int DeliveredCount
        {
            get
            {
                int done = 0;
                foreach (var entry in Requirements) if (entry.item != null) done += Mathf.Min(Held(entry.item), entry.amount);
                return done;
            }
        }

        public int RequiredCount
        {
            get
            {
                int total = 0;
                foreach (var entry in Requirements) if (entry.item != null) total += Mathf.Max(0, entry.amount);
                return total;
            }
        }

        public string InteractPrompt
        {
            get
            {
                string name = machineData != null ? machineData.machineName : "Medicine Bath";
                if (Requirements.Count == 0) return $"{name} — nothing further to prepare";
                return IsComplete ? $"{name} — ready, step in" : $"{name} — {DeliveredCount}/{RequiredCount} prepared";
            }
        }

        public void Interact(GameObject user) => MedicineBathInteractedEvent.Publish(this);

        /// <summary>Moves whatever the list still lacks out of the player's inventory. Returns the item count moved.</summary>
        public int DepositFrom(IInventoryQuery inventory)
        {
            if (inventory == null) return 0;
            int moved = 0;
            foreach (var entry in Requirements)
            {
                if (entry.item == null) continue;
                int carried = 0;
                var items = inventory.GetItems();
                if (items != null) items.TryGetValue(entry.item, out carried);
                int amount = Mathf.Min(Remaining(entry.item), carried);
                if (amount <= 0 || !inventory.RemoveItem(entry.item, amount)) continue;
                moved += _contents.TryAdd(entry.item, amount);
            }
            if (moved > 0) InventoryChangedEvent.Publish();
            return moved;
        }

        /// <summary>Why the registered player cannot step in yet, or null when they can.</summary>
        public string BlockedReason() => BlockedReason(Player);

        /// <summary>Why the player cannot step in yet, or null when they can.</summary>
        public string BlockedReason(PlayerStats stats)
        {
            if (stats == null || stats.currentRealm == null) return "No cultivator.";
            if (stats.currentRealm.LastStep.nextRealm == null) return "There is no realm beyond this one yet.";
            if (!IsComplete) return "The bath is not prepared.";
            if (!stats.AtRealmCeiling)
                return $"Your Qi must reach the ceiling of {stats.RealmCeiling:N0} first (now {stats.MaxQi:N0}).";
            return null;
        }

        /// <summary>
        /// Step in: uses the list up and carries the player into the next major realm.
        /// Returns false (and leaves everything untouched) when <see cref="BlockedReason"/> is set.
        /// </summary>
        public bool TryStepIn(PlayerStats stats)
        {
            string blocked = BlockedReason(stats);
            if (blocked != null)
            {
                NotificationEvent.Publish(blocked, NotificationKind.Warning);
                return false;
            }
            var list = new List<RecipeIngredient>(Requirements);
            var used = new HashSet<ItemData>();
            foreach (var entry in list)
                if (entry.item != null && used.Add(entry.item)) _contents.TryRemove(entry.item, Needed(list, entry.item));
            return stats.EnterNextMajorRealm();
        }
    }
}
