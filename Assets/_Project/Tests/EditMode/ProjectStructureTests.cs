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
        public void RuntimeFilesRespectTheSizeBudget()
        {
            var excluded = new System.Collections.Generic.HashSet<string>
            {
                "GameControls.cs", "PlayerAnimator.cs", "CharacterSecondaryMotion.cs", "CharacterFabric.cs",
                "CharacterPosePolish.cs", "CharacterFaceLighting.cs", "BeastArticulation.cs", "EnemyCastVisual.cs",
                "EnemyVisual.cs", "WorkshopAnimation.cs"
            };
            foreach (var file in Directory.EnumerateFiles(Root + "Scripts", "*.cs", SearchOption.AllDirectories))
            {
                if (excluded.Contains(Path.GetFileName(file)) || file.Replace('\\', '/').Contains("/Editor/")) continue;
                var lines = File.ReadAllLines(file);
                if (lines.Length > 450) Assert.Fail($"{file} has {lines.Length} lines");
                for (int i = 0; i < lines.Length; i++)
                    if (lines[i].Length > 140) Assert.Fail($"{file}:{i + 1} has {lines[i].Length} characters");
            }
        }

        // Files shared with the authored rigs, the UXML controls or the test runner keep their public names.
        [Test]
        public void NamespacesMatchAssemblyAndDomain()
        {
            var legacy = new System.Collections.Generic.HashSet<string>
            {
                "Persistence/SaveSystem", "Simulation/WorkshopSchedule", "Simulation/ValleyJourney",
                "Gameplay/Building/BuildModeController", "Gameplay/Combat/EnemyAI", "Gameplay/World/DayNightCycle",
                "Gameplay/World/PainterlyMeadow", "Gameplay/Effects/GroundRune", "Gameplay/Effects/ParticleEffects",
                "Gameplay/Interaction/GuideMotion", "Presentation/PlayerAnimator", "Presentation/WorkshopResident",
                "Presentation/UI/Qi/LiquidCircle", "Presentation/UI/Qi/VitalBar"
            };
            var scripts = Root + "Scripts/";
            foreach (var file in Directory.EnumerateFiles(scripts, "*.cs", SearchOption.AllDirectories))
            {
                var path = Path.GetRelativePath(scripts, file).Replace('\\', '/');
                var parts = path.Split('/');
                var expected = "CultivationGame." + parts[0];
                if (path.StartsWith("Gameplay/Player/") || path == "Presentation/PlayerAnimator.cs")
                    expected = "CultivationGame.Player";
                else if (path.StartsWith("Gameplay/Systems/Combat/") || path.StartsWith("Presentation/Machines/") ||
                         legacy.Contains(path.Split('.')[0]))
                {
                    if (path.StartsWith("Simulation/")) expected = "CultivationGame.Data";
                    else if (path.StartsWith("Presentation/UI/")) expected = "CultivationGame.UI";
                    else expected = "CultivationGame.Systems";
                }
                else if (parts.Length > 2 && (parts[0] == "Simulation" || parts[0] == "Gameplay" || parts[0] == "Presentation"))
                {
                    expected += "." + parts[1];
                }
                var matches = Regex.Matches(File.ReadAllText(file), @"(?m)^namespace ([\w.]+)");
                Assert.IsNotEmpty(matches, path);
                foreach (Match match in matches)
                {
                    var value = match.Groups[1].Value;
                    Assert.IsTrue(value == expected || value.StartsWith(expected + "."), path + " uses " + value);
                }
            }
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
