using CultivationGame.Data;
using NUnit.Framework;
using UnityEditor;

namespace CultivationGame.Tests
{
    public sealed class WorkshopScheduleTests
    {
        [Test]
        public void EveryShiftHasThreeDistinctDutiesIncludingMidnight()
        {
            var schedule = AssetDatabase.LoadAssetAtPath<WorkshopSchedule>("Assets/_Project/Settings/WorkshopSchedule.asset");
            Assert.IsNotNull(schedule);
            Assert.GreaterOrEqual(schedule.rounds.Length, 3);
            for (int i = 0; i <= 144; ++i)
            {
                float t = ValleyJourney.CycleSeconds * i / 144f;
                int mask = 0;
                for (int j = 0; j < 3; j++) mask |= 1 << (int)schedule.Duty(t, j);
                Assert.AreEqual(7, mask);
            }
            Assert.AreEqual(schedule.Duty(0, 1), schedule.Duty(ValleyJourney.CycleSeconds, 1));
        }
    }
}
