using CultivationGame.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Presets;

namespace CultivationGame.Tests
{
    public sealed class CharacterImportTests
    {
        [Test]
        public void RequiredBonesAndRetargetingAvatarsAreValid()
        {
            CollectionAssert.IsEmpty(CharacterImportPolicy.Inspect());
        }

        [TestCase(CharacterImportPolicy.BodyPreset)]
        [TestCase(CharacterImportPolicy.MotionPreset)]
        public void ImportPresetExistsAndTargetsModels(string path)
        {
            var preset = AssetDatabase.LoadAssetAtPath<Preset>(path);
            Assert.IsNotNull(preset);
            Assert.IsTrue(preset.CanBeAppliedTo(AssetImporter.GetAtPath(
                CharacterImportPolicy.Root + "StyleCast/Player.fbx")));
        }
    }
}
