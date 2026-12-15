using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace CultivationGame.Tests
{
    public class SerializationTests
    {
        [Test]
        public void ProjectAssetsAreDiffableAndBakedDataIsExternal()
        {
            Assert.AreEqual(SerializationMode.ForceText, EditorSettings.serializationMode);
            string[] formats = { ".unity", ".prefab", ".asset", ".mat", ".controller", ".anim" };
            foreach (string path in AssetDatabase.GetAllAssetPaths())
            {
                if (!path.StartsWith("Assets/_Project/", StringComparison.Ordinal) ||
                    !formats.Contains(Path.GetExtension(path))) continue;
                var type = AssetDatabase.GetMainAssetTypeAtPath(path);
                // Unity bakes these three data types as binary blobs, even under ForceText.
                if (type == typeof(TerrainData) || type == typeof(LightingDataAsset) || type == typeof(NavMeshData)) continue;
                using var reader = File.OpenText(path);
                var header = new char[5];
                reader.ReadBlock(header, 0, header.Length);
                Assert.AreEqual("%YAML", new string(header), path);
            }
        }
    }
}
