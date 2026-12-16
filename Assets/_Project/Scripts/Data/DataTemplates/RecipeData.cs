using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CultivationGame.Core;

namespace CultivationGame.Data
{
    public enum RecipeCategory { Automatic, Gathering, Refining, Brewing, PillPress, Handcraft }

    [Serializable]
    public struct RecipeIngredient
    {
        public ItemData item;
        public int amount;
    }

    [CreateAssetMenu(fileName = "NewRecipe", menuName = "Cultivation/Recipe Data")]
    public class RecipeData : ScriptableObject
    {
        [SerializeField, HideInInspector] private string recipeId;
        public string RecipeId => string.IsNullOrEmpty(recipeId) ? name : recipeId;
        public bool MatchesSaveId(string value) => value == RecipeId;
#if UNITY_EDITOR
        private void OnValidate() => SaveIdentity.Assign(this, ref recipeId);
#endif
        public string recipeName;
        public string description;
        [Tooltip("Keep development recipes available to tests and saves but hide them from player menus.")]
        public bool hideFromPlayerMenu;
        public List<RecipeIngredient> inputs;
        public List<RecipeIngredient> outputs;
        public float craftingDuration;
        public MachineType requiredMachine;
        public RealmDefinition requiredRealm;
        [Tooltip("An alternate recipe stays locked until the player finds its manual in a minor realm, " +
                 "whatever their realm.")]
        public bool isAlternate;
        [SerializeField] private RecipeCategory _category;
        public RecipeCategory Category => _category != RecipeCategory.Automatic ? _category : requiredMachine switch
        {
            MachineType.PillPress => RecipeCategory.PillPress,
            MachineType.Mixer or MachineType.Distiller or MachineType.Condenser => RecipeCategory.Brewing,
            MachineType.ResourceExtractor or MachineType.SpiritField => RecipeCategory.Gathering,
            MachineType.None => RecipeCategory.Handcraft,
            _ => RecipeCategory.Refining
        };
        [Range(0f, 1f)] public float successRate = 1f;
        [Tooltip("Hand-crafting Qi cost at the recipe's own tier, in Mortal units; see ScaledQiCost.")]
        public double qiCost;

        /// <summary>
        /// Qi prices of this recipe are multiples of the base regeneration of the realm that unlocks it
        /// (Mortal = 1 Qi/s). Qi grows exponentially up the ladder, so a flat price would fade to nothing;
        /// tied to the recipe's tier, a new tier always costs about what the first one did at Mortal,
        /// while old recipes stay cheap and can run in volume.
        /// </summary>
        public double QiScale => requiredRealm != null ? System.Math.Max(1d, requiredRealm.baseQiRate) : 1d;

        /// <summary>Qi spent to hand-craft one batch.</summary>
        public double ScaledQiCost => System.Math.Max(0d, qiCost) * QiScale;

        public bool IsUnlockedAt(RealmDefinition realm) =>
            (!isAlternate || RecipeUnlocks.IsFound(RecipeId)) &&
            (requiredRealm == null || (realm != null && realm.realmIndex >= requiredRealm.realmIndex));

        /// <summary>Why the recipe is locked at <paramref name="realm"/>: the realm comes first; past it,
        /// an alternate recipe still waits for its manual from crash-site wreckage.</summary>
        public string LockedReason(RealmDefinition realm)
        {
            if (requiredRealm != null && (realm == null || realm.realmIndex < requiredRealm.realmIndex))
                return $"Requires {requiredRealm.realmName}";
            return isAlternate && !RecipeUnlocks.IsFound(RecipeId)
                ? "Alternate recipe — search minor-realm wreckage" : "Locked";
        }

        /// <summary>
        /// Returns true if the recipe has valid inputs and outputs.
        /// </summary>
        /// <remarks>Read on the machine processing path, so it avoids LINQ's enumerator boxing.</remarks>
        public bool IsValid
        {
            get
            {
                if (inputs == null || inputs.Count == 0 || outputs == null || outputs.Count == 0) return false;
                foreach (var i in inputs) if (i.item == null || i.amount <= 0) return false;
                foreach (var o in outputs) if (o.item == null || o.amount <= 0) return false;
                return true;
            }
        }

        /// <summary>
        /// Total amount of <paramref name="item"/> one batch consumes. An ingredient may
        /// be listed on several rows; every caller must treat those as one requirement,
        /// or a recipe splitting "4 ore" into two rows of 2 would pass an availability
        /// check against only 2.
        /// </summary>
        public long TotalRequired(ItemData item)
        {
            if (item == null || inputs == null) return 0;
            long total = 0;
            foreach (var row in inputs)
                if (row.item == item) total += row.amount;
            return total;
        }

        /// <summary>
        /// Validates the recipe and returns a list of warning/error messages.
        /// </summary>
        public List<string> Validate()
        {
            var messages = new List<string>();

            if (inputs == null || inputs.Count == 0)
                messages.Add("Recipe has no inputs.");
            else if (inputs.Any(i => i.item == null))
                messages.Add("Recipe has input with null item.");

            if (outputs == null || outputs.Count == 0)
                messages.Add("Recipe has no outputs.");
            else if (outputs.Any(o => o.item == null))
                messages.Add("Recipe has output with null item.");

            if (craftingDuration <= 0f)
                messages.Add("craftingDuration is <= 0.");

            return messages;
        }
    }

    /// <summary>
    /// Alternate recipes the player has found in minor realms. Session state: saved with the
    /// game and cleared on New Game, like the valley journey.
    /// </summary>
    public static class RecipeUnlocks
    {
        private static readonly HashSet<string> Found = new(StringComparer.Ordinal);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => Found.Clear();

        public static bool IsFound(string recipeId) => !string.IsNullOrEmpty(recipeId) && Found.Contains(recipeId);

        /// <summary>Records a find. Returns false when it was already known.</summary>
        public static bool Find(RecipeData recipe) => recipe != null && Found.Add(recipe.RecipeId);

        public static List<string> Capture() => Found.OrderBy(id => id, StringComparer.Ordinal).ToList();

        public static void Restore(List<string> ids)
        {
            Found.Clear();
            if (ids == null) return;
            foreach (string id in ids) if (!string.IsNullOrEmpty(id)) Found.Add(id);
        }
    }
}
