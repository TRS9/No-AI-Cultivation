using System.Collections.Generic;
using System.Linq;
using CultivationGame.Core;
using CultivationGame.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CultivationGame.Tests
{
    public sealed class ValleyCollisionTests
    {
        [Test]
        public void ValleyLanternsAndSheltersHaveSolidPostsAndOpenCentres()
        {
            int lamps = 0, shelters = 0;
            foreach (var name in new[] { "Universe_Terrain", "Universe_Decoration", "Universe_Outpost" })
            {
                var scene = EditorSceneManager.OpenPreviewScene(ValleyAuthoring.LayerPath(name));
                try
                {
                    foreach (var root in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)))
                    {
                        if (root.name != "ScholarShelter" && root.name != "WayLantern") continue;
                        if (!PrefabUtility.IsAnyPrefabInstanceRoot(root.gameObject)) continue;
                        var colliders = root.GetComponentsInChildren<Collider>(true)
                            .Where(c => c.enabled && !c.isTrigger).ToArray();
                        foreach (var c in colliders)
                        {
                            Assert.AreNotEqual(0, PhysicsLayers.WalkableMask & (1 << c.gameObject.layer), root.name);
                            Assert.IsNull(c.GetComponent<MeshRenderer>(), root.name);
                        }
                        if (root.name == "WayLantern")
                        {
                            lamps++;
                            Assert.AreEqual(1, colliders.Length, name);
                            Assert.IsInstanceOf<BoxCollider>(colliders[0]);
                            var box = (BoxCollider)colliders[0];
                            Assert.That(box.size.x, Is.InRange(.12f, .4f));
                            Assert.That(box.center.y - box.size.y * .5f, Is.EqualTo(0f).Within(.02f));
                        }
                        else
                        {
                            shelters++;
                            Assert.AreEqual(4, colliders.Length, name);
                            var corners = new HashSet<Vector2Int>();
                            foreach (var post in colliders.Cast<CapsuleCollider>())
                            {
                                Assert.AreEqual(PhysicsLayers.Environment, post.gameObject.layer);
                                Assert.That(Mathf.Abs(post.center.x), Is.EqualTo(2.8f).Within(.02f));
                                Assert.That(Mathf.Abs(post.center.z), Is.EqualTo(2.1f).Within(.02f));
                                Assert.That(post.center.y - post.height * .5f, Is.EqualTo(0f).Within(.02f));
                                Assert.Less(post.radius, .32f);
                                corners.Add(new Vector2Int(System.Math.Sign(post.center.x), System.Math.Sign(post.center.z)));
                            }
                            Assert.AreEqual(4, corners.Count);
                        }
                    }
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
            Assert.GreaterOrEqual(lamps, 38);
            Assert.GreaterOrEqual(shelters, 4);
        }

        [Test]
        public void EnvironmentMeshesAndTreesStaySolid()
        {
            const string root = "Assets/_Project/Art/Environment";
            int models = 0;
            foreach (var id in AssetDatabase.FindAssets("t:Prefab", new[] { root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(id);
                if (!path.EndsWith(".prefab")) continue;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!prefab.name.StartsWith("ScholarTree") && !prefab.name.StartsWith("Outcrop") &&
                    !prefab.name.StartsWith("Cliff")) continue;
                var bodies = prefab.GetComponentsInChildren<Collider>(true);
                Assert.AreEqual(1, bodies.Length, path);
                var body = bodies[0];
                Assert.IsTrue(body.enabled && !body.isTrigger, path);
                Assert.AreNotEqual(0, PhysicsLayers.WalkableMask & (1 << body.gameObject.layer), path);
                if (body is MeshCollider hull)
                {
                    Assert.IsTrue(hull.sharedMesh != null, path);
                    Assert.IsNull(hull.attachedRigidbody, path);
                    Assert.Greater(hull.sharedMesh.vertexCount, 3, path);
                }
                else Assert.IsInstanceOf<CapsuleCollider>(body, path);
                models++;
            }
            Assert.GreaterOrEqual(models, 11);
        }
    }
}
