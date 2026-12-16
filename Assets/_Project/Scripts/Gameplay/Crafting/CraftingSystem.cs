using CultivationGame.Gameplay;
using System;
using System.Collections;
using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Player;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Crafting
{
    public class CraftingSystem : MonoBehaviour, ICraftingQuery
    {
        IInventoryQuery ICraftingQuery.Inventory => playerInventory;
        private static CraftingSystem CurrentService => Services.Get<CraftingSystem>();

        /// <summary>
        /// The live crafting system, or null once it has been destroyed.
        /// <para>
        /// The `!=` here is Unity's overload, which reports a destroyed object as null.
        /// Callers reach this through `Services.Get<CraftingSystem>()?.TryCraft(...)`, and `?.`
        /// is plain reference equality — it would happily call straight into a torn-down
        /// object left over from the previous scene, whose player references are stale.
        /// Collapsing that to a real null here makes every call site behave.
        /// </para>
        /// </summary>

        [UnityEngine.Serialization.FormerlySerializedAs("playerInventory")]
        [SerializeField] private PlayerInventory _playerInventory;
        public PlayerInventory playerInventory { get => _playerInventory; set => _playerInventory = value; }
        [UnityEngine.Serialization.FormerlySerializedAs("playerStats")]
        [SerializeField] private PlayerStats _playerStats;
        public PlayerStats playerStats { get => _playerStats; set => _playerStats = value; }

        private bool _isCrafting;
        private RecipeData _activeRecipe;
        public bool IsCrafting => _isCrafting;

        public void CancelCrafting()
        {
            if (!_isCrafting) return;
            StopAllCoroutines();
            _isCrafting = false;
            var recipe = _activeRecipe;
            _activeRecipe = null;
            CraftingFailedEvent.Publish(recipe);
        }

        private void OnDisable()
        {
            CancelCrafting();
            EventBus<PlayerSpawnedEvent>.Unsubscribe(ReceivePlayerSpawned);
        }

        private void OnEnable() => EventBus<PlayerSpawnedEvent>.Subscribe(ReceivePlayerSpawned);

        private void Awake()
        {
            // Every other singleton here discards the duplicate rather than letting two
            // run side by side, one of them unreachable through Instance.
            if (CurrentService != null && CurrentService != this) { Destroy(this); return; }
            Services.Register(this);
            Services.Register<ICraftingQuery>(this);
        }

        private void Start() => BindPlayer();

        private void ReceivePlayerSpawned(PlayerSpawnedEvent value) => HandlePlayerSpawned(value.Player);

        /// <summary>
        /// New Game and scene reloads replace the player object, so a reference resolved
        /// once at Start goes stale exactly like the persistent UI's does.
        /// </summary>
        private void HandlePlayerSpawned(GameObject player) => BindPlayer();

        private void BindPlayer()
        {
            // A scene's serialized player may be a discarded duplicate after portal travel.
            var player = PlayerPersistence.Current;
            if (player == null) return;
            playerInventory = player.GetComponent<PlayerInventory>();
            playerStats = player.GetComponent<PlayerStats>();
        }

        private void OnDestroy()
        {
            Services.Unregister(this);
            Services.Unregister<ICraftingQuery>(this);
        }

        public bool CanCraft(RecipeData recipe)
        {
            if (recipe == null || !recipe.IsValid || _isCrafting || playerInventory == null) return false;
            return HasRequirements(recipe);
        }

        /// <summary>
        /// Checks qi, realm, and ingredients. Used both before starting a craft and
        /// again when it finishes — the player may have spent ingredients or qi
        /// during the crafting duration.
        /// </summary>
        private bool HasRequirements(RecipeData recipe)
        {
            if (!recipe.IsValid) return false;
            if (playerStats != null && playerStats.currentQi < recipe.ScaledQiCost) return false;
            if (!recipe.IsUnlockedAt(playerStats != null ? playerStats.currentRealm : null)) return false;

            foreach (var ingredient in recipe.inputs)
            {
                if (ingredient.item == null) continue;
                long required = recipe.TotalRequired(ingredient.item);
                if (required > int.MaxValue || !playerInventory.HasItem(ingredient.item, (int)required))
                    return false;
            }
            return true;
        }

        /// <summary>Human-readable reason a recipe cannot be crafted right now, or null when it can.</summary>
        public string DescribeBlock(RecipeData recipe)
        {
            if (recipe == null || !recipe.IsValid) return "Invalid recipe";
            if (_isCrafting) return "Already crafting";
            if (playerInventory == null) return "No inventory";
            if (playerStats != null && playerStats.currentQi < recipe.ScaledQiCost)
                return $"Need {recipe.ScaledQiCost:N0} Qi (have {playerStats.currentQi:N0}) — meditate with G";
            if (!recipe.IsUnlockedAt(playerStats != null ? playerStats.currentRealm : null))
                return recipe.LockedReason(playerStats != null ? playerStats.currentRealm : null);
            var missing = new System.Collections.Generic.List<string>();
            var seen = new System.Collections.Generic.HashSet<ItemData>();
            foreach (var ingredient in recipe.inputs)
            {
                if (ingredient.item == null || !seen.Add(ingredient.item)) continue;
                long required = recipe.TotalRequired(ingredient.item);
                playerInventory.GetItems().TryGetValue(ingredient.item, out int have);
                if (have < required) missing.Add($"{required - have} more {ingredient.item.DisplayName}");
            }
            return missing.Count > 0 ? "Missing " + string.Join(", ", missing) : null;
        }

        public void TryCraft(RecipeData recipe, Action<bool> onComplete = null)
        {
            if (!CanCraft(recipe)) { onComplete?.Invoke(false); return; }
            StartCoroutine(CraftCoroutine(recipe, onComplete));
        }

        private IEnumerator CraftCoroutine(RecipeData recipe, Action<bool> onComplete)
        {
            _isCrafting = true;
            _activeRecipe = recipe;
            CraftingStartedEvent.Publish(recipe);

            if (recipe.craftingDuration > 0f)
            {
                float elapsed = 0f;
                while (elapsed < recipe.craftingDuration)
                {
                    elapsed += Time.deltaTime;
                    float progress = Mathf.Clamp01(elapsed / recipe.craftingDuration);
                    CraftingProgressChangedEvent.Publish(recipe, progress);
                    yield return null;
                }
            }

            // Re-validate — ingredients/qi may have been consumed elsewhere while
            // the craft was running. Never deduct what the player no longer has.
            if (!HasRequirements(recipe))
            {
                _isCrafting = false;
                _activeRecipe = null;
                CraftingFailedEvent.Publish(recipe);
                onComplete?.Invoke(false);
                yield break;
            }

            if (recipe.ScaledQiCost > 0)
                AddQiEvent.Publish(-recipe.ScaledQiCost);

            foreach (var ingredient in recipe.inputs)
            {
                if (ingredient.item == null) continue;
                playerInventory.RemoveItem(ingredient.item, ingredient.amount);
            }

            bool success = recipe.successRate >= 1f || UnityEngine.Random.value <= recipe.successRate;

            // Listeners must see the completed state when they refresh availability.
            _isCrafting = false;
            _activeRecipe = null;
            if (success)
            {
                foreach (var output in recipe.outputs)
                    playerInventory.AddItem(output.item, output.amount);

                CraftingCompletedEvent.Publish(recipe);
            }
            else
            {
                CraftingFailedEvent.Publish(recipe);
            }

            onComplete?.Invoke(success);
        }
    }
}
