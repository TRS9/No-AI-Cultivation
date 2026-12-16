using UnityEngine;

namespace CultivationGame.Data
{
    [CreateAssetMenu(menuName = "Cultivation/Workshop schedule")]
    public sealed class WorkshopSchedule : ScriptableObject
    {
        public enum Activity { Prepare, Meditate, Patrol }
        public Vector3 workbench, retreat;
        public Vector3[] rounds;
        [Min(1)] public int rotationsPerDay = 3;

        public Activity Duty(float daylight, int resident)
        {
            float phase = Mathf.Repeat(daylight / ValleyJourney.CycleSeconds, 1f);
            int shift = Mathf.FloorToInt(phase * 3 * rotationsPerDay);
            return (Activity)((shift + resident) % 3);
        }

        public Vector3 Goal(Activity duty, int point) => duty switch
        {
            Activity.Prepare => workbench,
            Activity.Meditate => retreat,
            _ => rounds[point % rounds.Length]
        };
    }
}
