using CultivationGame.Systems;
using NUnit.Framework;
using UnityEditor;
using CultivationGame.Gameplay.Effects;

namespace CultivationGame.Tests
{
    public class VisualLibraryTests
    {
        [Test]
        public void AllRuntimeEffectsArePreloadedAndHaveResolvedReferences()
        {
            var library = VisualLibrary.Current;
            Assert.That(PlayerSettings.GetPreloadedAssets(), Does.Contain(library));
            var properties = new SerializedObject(library);
            var iter = properties.GetIterator();
            int references = 0;
            while (iter.NextVisible(true))
            {
                if (iter.name == "m_Script" || iter.propertyType != SerializedPropertyType.ObjectReference) continue;
                Assert.That(iter.objectReferenceValue, Is.Not.Null, iter.displayName);
                references++;
            }
            Assert.That(references, Is.GreaterThanOrEqualTo(11));
        }
    }
}
