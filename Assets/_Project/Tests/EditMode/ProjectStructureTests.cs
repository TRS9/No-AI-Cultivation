using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace CultivationGame.Tests
{
    public sealed class ProjectStructureTests
    {
        private const string Root = "Assets/_Project/";

        [TestCase("Prefabs/Machines", "*.prefab", "P_")]
        [TestCase("Prefabs/Effects", "*.prefab", "VFX_")]
        [TestCase("Data/Biomes", "*.asset", "Biome_")]
        [TestCase("Audio", "*.wav", "SFX_")]
        public void AssetNamesFollowFolderConvention(string directory, string pattern, string prefix)
        {
            var files = Directory.GetFiles(Root + directory, pattern, SearchOption.AllDirectories);
            Assert.IsNotEmpty(files);
            foreach (var file in files)
                StringAssert.IsMatch("^" + prefix + "[A-Z][A-Za-z0-9]*$", Path.GetFileNameWithoutExtension(file), file);
        }

        [Test]
        public void MenusDependOnContracts()
        {
            var implementation = new Regex(@"\b(PlayerInventory|PlayerStats|SaveService|CraftingSystem|BuildModeController)\b");
            foreach (var file in Directory.GetFiles(Root + "Scripts/Presentation/UI", "*.cs", SearchOption.AllDirectories))
                Assert.IsFalse(implementation.IsMatch(File.ReadAllText(file)), file);
        }

        [Test]
        public void RuntimeResolvesObjectsThroughRegistries()
        {
            var global = new Regex(@"\b(FindObjectsByType|FindFirstObjectByType|FindAnyObjectByType|FindObjectOfType|" +
                                   @"FindObjectsOfType|GameObject\.Find|GameObject\.FindWithTag|GameObject\.FindGameObjectWithTag)\b");
            foreach (var folder in new[] { "Gameplay", "Persistence", "Presentation", "Simulation", "Core", "Dev" })
            foreach (var file in Directory.GetFiles(Root + "Scripts/" + folder, "*.cs", SearchOption.AllDirectories))
                Assert.IsFalse(global.IsMatch(File.ReadAllText(file)), file);
        }
    }
}
