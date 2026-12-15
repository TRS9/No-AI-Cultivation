using CultivationGame.Gameplay;
using UnityEngine;
using System.Collections.Generic;
using CultivationGame.Core;
using CultivationGame.Data;

namespace CultivationGame.Player
{
    public class PlayerInventory : MonoBehaviour, IInventory, IInventoryQuery
    {
        private void OnDisable()
        {
            Services.Unregister(this);
            Services.Unregister<IInventoryQuery>(this);
        }

        private void OnEnable()
        {
            Services.Register(this);
            Services.Register<IInventoryQuery>(this);
        }

        [UnityEngine.Serialization.FormerlySerializedAs("playerStats")]
        [SerializeField] private PlayerStats _playerStats;
        public PlayerStats playerStats { get => _playerStats; set => _playerStats = value; }

        private Dictionary<ItemData, int> items = new Dictionary<ItemData, int>();

        public void AddItem(ItemData item)
        {
            AddItem(item, 1);
        }

        /// <summary>
        /// Adds a whole stack in one call and raises a single InventoryChanged event.
        /// Loot drops and storage transfers use this to avoid one UI rebuild per item.
        /// </summary>
        public void AddItem(ItemData item, int amount)
        {
            if (item == null || amount <= 0) return;

            if (items.TryGetValue(item, out int count))
                items[item] = count + amount;
            else
                items.Add(item, amount);

            InventoryChangedEvent.Publish();
        }

        public void UsePill(PillData pill)
        {
            if (pill == null || !items.ContainsKey(pill) || items[pill] <= 0) return;
            playerStats ??= GetComponent<PlayerStats>();
            if (pill.requiredRealm != null && (playerStats == null || playerStats.currentRealm == null ||
                playerStats.currentRealm.realmIndex < pill.requiredRealm.realmIndex))
            {
                NotificationEvent.Publish($"{pill.DisplayName} requires {pill.requiredRealm.realmName}.", NotificationKind.Warning);
                return;
            }
            if (pill.cultivationBoost > 0 && playerStats != null &&
                (playerStats.currentRealm?.nextRealm == null || playerStats.CultivationReady))
            {
                NotificationEvent.Publish("Cultivation is full — break through before taking another cultivation pill.",
                    NotificationKind.Warning);
                return;
            }

            items[pill]--;
            if (items[pill] <= 0) items.Remove(pill);

            PillConsumedEvent.Publish(pill);
            InventoryChangedEvent.Publish();
        }

        public void UseEssence(EssenceData essence)
        {
            if (!items.ContainsKey(essence) || items[essence] <= 0) return;

            items[essence]--;
            if (items[essence] <= 0) items.Remove(essence);

            double amount = essence.qiValue;
            if (playerStats != null && playerStats.isMeditating)
            {
                amount *= playerStats.meditationEssenceMultiplier;
                MeditationBonusAppliedEvent.Publish(playerStats.meditationEssenceMultiplier);
            }

            AddQiEvent.Publish(amount);
            InventoryChangedEvent.Publish();
        }

        public Dictionary<ItemData, int> GetItems()
        {
            return items;
        }

        public bool HasItem(ItemData item, int amount = 1)
        {
            if (item == null) return false;
            return items.TryGetValue(item, out int count) && count >= amount;
        }

        public bool RemoveItem(ItemData item, int amount = 1)
        {
            if (item == null || amount <= 0) return false;
            if (!items.TryGetValue(item, out int count) || count < amount) return false;

            count -= amount;
            if (count <= 0)
                items.Remove(item);
            else
                items[item] = count;

            InventoryChangedEvent.Publish();
            return true;
        }

        public void LoadInventory(Dictionary<ItemData, int> loaded)
        {
            items = new Dictionary<ItemData, int>(loaded);
            InventoryChangedEvent.Publish();
        }
    }
}
