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
        [SerializeField] private RecipeCategory _category;
        public RecipeCategory Category => _category != RecipeCategory.Automatic ? _category : requiredMachine switch
        {
            MachineType.PillPress => RecipeCategory.PillPress,
            MachineType.Mixer or MachineType.Distiller or MachineType.Condenser => RecipeCategory.Brewing,
            MachineType.ResourceExtractor => RecipeCategory.Gathering,
            MachineType.None => RecipeCategory.Handcraft,
            _ => RecipeCategory.Refining
        };
        [Range(0f, 1f)] public float successRate = 1f;
        public double qiCost;

        public bool IsUnlockedAt(RealmDefinition realm) => requiredRealm == null ||
            (realm != null && realm.realmIndex >= requiredRealm.realmIndex);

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
}
