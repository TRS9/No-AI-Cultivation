using System.Linq;
using CultivationGame.Data;
using NUnit.Framework;
using UnityEditor;

namespace CultivationGame.Tests
{
    public class ContentIconTests
    {
        [Test]
        public void EveryItemDataAssetHasAnInventoryIcon()
        {
            var items = AssetDatabase.FindAssets("t:ItemData", new[] { "Assets/_Project/Data/Items" })
                .Select(g => AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(item => item != null).ToArray();
            Assert.That(items.Length, Is.GreaterThan(0));
            var missing = items.Where(item => item.icon == null).Select(item => item.name).ToArray();
            Assert.That(missing, Is.Empty, "Missing icons: " + string.Join(", ", missing));
        }
    }
}
