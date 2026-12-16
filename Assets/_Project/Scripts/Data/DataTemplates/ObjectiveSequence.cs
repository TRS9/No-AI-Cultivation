using System;
using System.Collections.Generic;
using UnityEngine;

namespace CultivationGame.Data
{
    public enum ObjectiveConditionType
    {
        /// <summary>Player inventory holds 'amount' of 'item'.</summary>
        HaveItems,
        /// <summary>A machine of type 'machine' was placed ('amount' times in total).</summary>
        MachinePlaced,
        /// <summary>Machines produced 'amount' of 'item' in total (recipe outputs).</summary>
        MachineProduced,
        /// <summary>The player hand-crafted 'recipe' ('amount' times).</summary>
        RecipeCrafted,
        /// <summary>The player consumed the pill 'item'.</summary>
        PillConsumed,
        /// <summary>A successful realm breakthrough happened.</summary>
        Breakthrough,
        /// <summary>The player reached the world trigger named 'triggerId'.</summary>
        WorldTrigger,
        /// <summary>Any machine of type 'machine' is currently powered.</summary>
        MachinePowered,
        /// <summary>The player started meditating.</summary>
        Meditated,
        /// <summary>Maximum Qi stands at the current major realm's ceiling (only the medicine bath goes on).</summary>
        QiCeilingReached
    }

    [Serializable]
    public class ObjectiveStep
    {
        [Tooltip("Stable progress ID; assigned once in the editor.")] public string id;
        public string title;
        [TextArea(2, 4)] public string hint;
        public ObjectiveConditionType condition;
        public ItemData item;
        public int amount = 1;
        public MachineData machine;
        public RecipeData recipe;
        public string triggerId;
        [Tooltip("Breakthrough steps: the realm that counts as reached (lets the step complete when the player is already there).")]
        public RealmDefinition realm;
    }

    /// <summary>Ordered list of objectives that guides a player through the vertical slice.</summary>
    [CreateAssetMenu(fileName = "ObjectiveSequence", menuName = "Cultivation/Objective Sequence")]
    public class ObjectiveSequence : ScriptableObject
    {
        public List<ObjectiveStep> steps = new List<ObjectiveStep>();
#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrEmpty(UnityEditor.AssetDatabase.GetAssetPath(this))) return;
            var seen = new HashSet<string>();
            foreach (var step in steps)
            {
                if (string.IsNullOrEmpty(step.id) || !seen.Add(step.id))
                {
                    step.id = System.Guid.NewGuid().ToString("N");
                    seen.Add(step.id);
                }
            }
        }
#endif
        [TextArea] public string completionMessage = "All objectives complete.";
    }
}
