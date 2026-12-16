using UnityEngine;

namespace CultivationGame.Data
{
    [CreateAssetMenu(menuName = "Cultivation/Day and night")]
    public sealed class DayNightPreset : ScriptableObject
    {
        [Tooltip("Moon to horizon to noon, indexed by the height of the sun.")]
        public Gradient sunlight = new();
        public Gradient ambient = new();
        public Gradient haze = new();
        public AnimationCurve kelvin = AnimationCurve.Linear(0, 8500, 1, 5650);
        public AnimationCurve brightness = AnimationCurve.Linear(0, .45f, 1, 1);
        [Min(0)] public float fogDensity = .0021f;
        public float ElevationIndex(float phase) => .5f + .5f * Mathf.Cos(phase);
    }
}
