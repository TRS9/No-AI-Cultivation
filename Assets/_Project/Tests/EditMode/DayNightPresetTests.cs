using CultivationGame.Data;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CultivationGame.Tests
{
    public class DayNightPresetTests
    {
        [Test]
        public void LightingIsContinuousAtMidnightAndUsesWarmTwilight()
        {
            var preset = AssetDatabase.LoadAssetAtPath<DayNightPreset>(
                "Assets/_Project/Settings/Rendering/DN_JadeValley.asset");
            Assert.IsNotNull(preset);
            Assert.AreEqual(preset.ElevationIndex(0), preset.ElevationIndex(2 * Mathf.PI), .00001f);
            Assert.That(preset.brightness.Evaluate(0), Is.InRange(.2f, .6f));
            Assert.That(preset.brightness.Evaluate(1), Is.GreaterThan(preset.brightness.Evaluate(.5f)));
            Assert.That(preset.kelvin.Evaluate(.5f), Is.LessThan(preset.kelvin.Evaluate(1)));
            Assert.That(preset.haze.Evaluate(.5f).r, Is.GreaterThan(preset.haze.Evaluate(.5f).b));
            Assert.That(preset.ambient.Evaluate(0).b, Is.GreaterThan(preset.ambient.Evaluate(0).r));
        }
    }
}
