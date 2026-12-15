using UnityEngine;
using CultivationGame.Data;

namespace CultivationGame.Systems
{
    public static class WorkshopProgress
    {
        public static WorkshopSaveEntry State { get; private set; } = new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset() => State = new WorkshopSaveEntry();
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
