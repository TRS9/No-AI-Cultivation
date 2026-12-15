using System.Collections.Generic;
using System.Linq;
using CultivationGame.Core;
using CultivationGame.Data;
using NUnit.Framework;
using UnityEditor;

namespace CultivationGame.Tests
{
    public class DataIntegrityTests
    {
        private static IEnumerable<T> All<T>() where T : UnityEngine.Object =>
            AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { "Assets/_Project" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid)));

        [Test]
        public void LiveCatalogueExcludesFixturesAndInstantRecipes()
        {
            var db = All<RecipeDatabase>().Single();
            Assert.IsNotEmpty(db.allRecipes);
            foreach (var recipe in db.allRecipes)
            {
                Assert.IsNotNull(recipe);
                StringAssert.StartsWith("Assets/_Project/Data/Recipes/", AssetDatabase.GetAssetPath(recipe));
                Assert.IsTrue(float.IsFinite(recipe.craftingDuration) && recipe.craftingDuration > 0, recipe.name);
                // Older machines can still restore this alternate Qi Gathering formula by ID.
                if (recipe.hideFromPlayerMenu)
                    Assert.AreEqual("3291197f94bdf004584c2bcb0374ae35", recipe.RecipeId, recipe.name);
            }
            Assert.AreEqual("61f5032f560871c4588e730b4e7b49c0",
                db.allRecipes.Single(r => r.name == "RefineSpiritPill").RecipeId);
        }

        [Test]
        public void RecipesHaveUsableIngredientsOutputsAndStations()
        {
            var stations = All<MachineData>().Select(m => m.machineType).ToHashSet();
            var recipes = All<RecipeData>().ToArray();
            Assert.IsNotEmpty(recipes);
            foreach (var recipe in recipes)
            {
                Assert.IsTrue(recipe.IsValid, recipe.name);
                Assert.IsTrue(recipe.requiredMachine == MachineType.None || stations.Contains(recipe.requiredMachine), recipe.name);
            }
        }

        [Test]
        public void MachineTypesAndPersistentIdentifiersAreUnique()
        {
            var types = new HashSet<MachineType>();
            var ids = new HashSet<string>();
            void Claim(string id, string owner)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(id), owner);
                Assert.IsTrue(ids.Add(id), owner + " duplicates " + id);
            }

            foreach (var machine in All<MachineData>())
            {
                Assert.IsNotNull(machine.prefab, machine.name);
                Assert.IsTrue(types.Add(machine.machineType), machine.name);
                Claim(machine.MachineId, machine.name);
                foreach (var alias in machine.PreviousMachineIds) Claim(alias, machine.name);
            }
            Assert.IsNotEmpty(types);
            foreach (var item in All<ItemData>())
            {
                Assert.IsNotNull(item.icon, item.name);
                Claim(item.ItemId, item.name);
            }
            foreach (var recipe in All<RecipeData>()) Claim(recipe.RecipeId, recipe.name);
        }

        [TestCase("7f66a4a5601d68443957884e113e263d", "9c4d0c8e21364c9c86e37a6fd50fd627")]
        [TestCase("4f4fe18b26eaa7f468113e07e1fc69a3", "b615ef5d928340ca9ad2cc584d40bd65")]
        [TestCase("ffad30f8f7357f94e99039a3f3bc1944", "49faeffc41264b2bbed58a3fec3a6100")]
        public void RemovedCatalogueIdsResolveToOneCanonicalStation(string oldId, string expected)
        {
            Assert.AreEqual(expected, All<MachineData>().Single(m => m.MatchesSaveId(oldId)).MachineId);
        }
    }
}
