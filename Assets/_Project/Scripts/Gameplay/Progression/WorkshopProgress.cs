using UnityEngine;
using CultivationGame.Data;
using CultivationGame.Simulation;
using CultivationGame.Systems;

namespace CultivationGame.Gameplay.Progression
{
    public static class WorkshopProgress
    {
        public static WorkshopSaveEntry State { get; private set; } = new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset() => State = new WorkshopSaveEntry();
        public static bool Produced(RecipeData recipe, ItemData ingot = null)
        {
            if (!recipe || recipe.outputs == null || State.ingotsProduced >= 3) return false;
            int before = State.ingotsProduced;
            foreach (var output in recipe.outputs)
            {
                if (!output.item || output.amount <= 0) continue;
                if (ingot ? output.item == ingot : output.item.MatchesSaveId("iron_ingot"))
                    State.ingotsProduced = (int)System.Math.Min(3L, (long)State.ingotsProduced + output.amount);
            }
            return before != State.ingotsProduced;
        }

        public static WorkshopSaveEntry Capture() => new WorkshopSaveEntry
        {
            suppliesClaimed = State.suppliesClaimed, pillCrafted = State.pillCrafted,
            rewardClaimed = State.rewardClaimed, ingotsProduced = State.ingotsProduced
        };
        public static void Restore(WorkshopSaveEntry saved)
        {
            State = saved == null ? new WorkshopSaveEntry() : new WorkshopSaveEntry
            {
                suppliesClaimed = saved.suppliesClaimed, pillCrafted = saved.pillCrafted,
                rewardClaimed = saved.rewardClaimed, ingotsProduced = Mathf.Clamp(saved.ingotsProduced, 0, 3)
            };
        }
    }
}
