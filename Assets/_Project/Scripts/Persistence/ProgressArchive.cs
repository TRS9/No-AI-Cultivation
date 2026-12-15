using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Systems;
using UnityEngine;
using CultivationGame.Gameplay.Crafting;
using CultivationGame.Gameplay.Progression;

namespace CultivationGame.Persistence
{
    internal sealed class ProgressArchive : ISaveable
    {
        private readonly Transform root;
        public ProgressArchive(Transform root) => this.root = root;
        public string SaveKey => "progress";
        public int Order => 20;

        public void Prepare() => PillBuffSystem.EnsureInstance(root);

        public object Capture()
        {
            var data = new SaveData();
            Write(data);
            return data;
        }

        // A system may not exist in a side realm. Retain the previous snapshot in that case.
        public void Write(SaveData data)
        {
            var objectives = Services.Get<ObjectiveSystem>();
            if (objectives) data.objectiveProgress = objectives.CaptureProgress();
            var buffs = Services.Get<PillBuffSystem>();
            if (buffs)
            {
                data.pillBuffs = buffs.CaptureBuffs();
                data.pillTolerance = buffs.CaptureTolerance();
            }
            var attempts = Services.Get<BreakthroughSystem>();
            if (attempts) data.breakthroughFailures = attempts.FailedAttempts;
        }

        public void RestoreObjectives(SaveData data)
        {
            var objectives = Services.Get<ObjectiveSystem>();
            if (objectives) objectives.RestoreProgress(data.objectiveProgress);
        }

        public void Restore(object snapshot)
        {
            var data = (SaveData)snapshot;
            RestoreObjectives(data);
            var attempts = Services.Get<BreakthroughSystem>();
            if (attempts) attempts.RestoreFailedAttempts(data.breakthroughFailures);
            PillBuffSystem.EnsureInstance(root).RestoreState(data.pillBuffs, data.pillTolerance);
        }

        public static void CancelCraft()
        {
            var crafting = Services.Get<CraftingSystem>();
            if (crafting) crafting.CancelCrafting();
        }
    }
}
