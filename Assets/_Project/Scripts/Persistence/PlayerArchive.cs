using UnityEngine;
using System.Linq;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Systems;
using CultivationGame.Gameplay.Save;
using CultivationGame.Simulation;

namespace CultivationGame.Persistence
{
    internal sealed class PlayerArchive : ISaveable
    {
        private readonly SaveService owner;
        public PlayerArchive(SaveService owner) => this.owner = owner;
        public string SaveKey => "player";
        public int Order => 10;
        public object Capture()
        {
            var data = new SaveData();
            Write(data);
            return data;
        }
        public void Restore(object snapshot) => ApplyPlayerState((SaveData)snapshot);
        public void Write(SaveData _data)
        {
            if (owner.playerStats != null && owner.playerInventory != null && owner.playerTransform != null)
            {
                _data.currentQi = owner.playerStats.currentQi;
                _data.cultivationProgress = owner.playerStats.cultivationProgress;
                _data.currentRealmIndex = owner.playerStats.currentRealm != null ? owner.playerStats.currentRealm.realmIndex : 0;
                _data.realmName = owner.playerStats.currentRealm != null ? owner.playerStats.currentRealm.realmName : null;
                _data.positionX = owner.playerTransform.position.x;
                _data.positionY = owner.playerTransform.position.y;
                _data.positionZ = owner.playerTransform.position.z;
                _data.rotationY = owner.playerTransform.eulerAngles.y;

                _data.inventoryEntries.Clear();
                foreach (var kvp in owner.playerInventory.GetItems())
                    _data.inventoryEntries.Add(new InventorySaveEntry { essenceId = kvp.Key.ItemId, count = kvp.Value });

                var health = owner.playerStats.GetComponent<HealthSystem>();
                if (health != null && !health.IsDead)
                {
                    _data.currentHealth = health.CurrentHealth;
                    _data.maxHealth = health.MaxHealth;
                }
            }
            else
            {
                Debug.LogWarning("[SaveService] Player references missing — saving machines only.");
            }
        }

        private void ApplyPlayerState(SaveData data)
        {
            if (owner.playerStats == null || owner.playerInventory == null || owner.playerTransform == null)
            {
                Debug.LogWarning("[SaveService] Player references missing — skipping player state restoration.");
                return;
            }

            // Restore realm
            var realm = owner.allRealms?.Find(r => r.realmIndex == data.currentRealmIndex);
            if (realm != null) owner.playerStats.currentRealm = realm;
            owner.playerStats.currentQi = data.currentQi;
            owner.playerStats.cultivationProgress = data.cultivationProgress;
            if (double.IsNaN(owner.playerStats.cultivationProgress) || double.IsInfinity(owner.playerStats.cultivationProgress))
                owner.playerStats.cultivationProgress = 0;
            owner.playerStats.cultivationProgress = System.Math.Clamp(owner.playerStats.cultivationProgress, 0,
                owner.playerStats.CultivationRequired * 2);
            owner.playerStats.BroadcastCultivation();
            QiChangedEvent.Publish(owner.playerStats.currentQi, owner.playerStats.MaxQi);
            RealmChangedEvent.Publish(owner.playerStats.RealmName, owner.playerStats.SubStage);

            // Restore position — must set rb.position directly so the physics world
            // matches the transform; otherwise the Rigidbody overrides the teleport.
            var pos = new Vector3(data.positionX, data.positionY, data.positionZ);
            owner.playerTransform.position = pos;
            owner.playerTransform.eulerAngles = new Vector3(0f, data.rotationY, 0f);
            if (owner.playerRigidbody != null)
            {
                owner.playerRigidbody.position = pos;
                if (owner.playerRigidbody.TryGetComponent<CultivationGame.Player.PlayerLocomotion>(out var locomotion))
                    locomotion.ResetMotion();
                else if (!owner.playerRigidbody.isKinematic)
                {
                    owner.playerRigidbody.linearVelocity = Vector3.zero;
                    owner.playerRigidbody.angularVelocity = Vector3.zero;
                }
            }

            // Save restoration owns this position. A stale destination ticket could
            // otherwise teleport to Grotto coordinates on the next return to Universe.
            SceneTransitionData.ClearDestination();
            SceneTransitionData.RestoringSave = true;

            // Restore inventory
            var loaded = new Dictionary<ItemData, int>();
            foreach (var entry in data.inventoryEntries)
            {
                var item = owner.allItems?.Find(i => i != null && i.MatchesSaveId(entry.essenceId));
                if (item != null) loaded[item] = entry.count;
            }
            owner.playerInventory.LoadInventory(loaded);

            // Restore health (a save taken while dead has none recorded: keep full health)
            var health = owner.playerStats.GetComponent<HealthSystem>();
            if (health != null && data.currentHealth > 0f)
            {
                health.Revive();
                health.TakeDamage(Mathf.Max(0f, health.MaxHealth - data.currentHealth));
            }

        }
    }
}
