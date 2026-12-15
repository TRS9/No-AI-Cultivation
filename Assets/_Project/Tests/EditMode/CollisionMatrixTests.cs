using CultivationGame.Core;
using NUnit.Framework;
using UnityEngine;

namespace CultivationGame.Tests
{
    public sealed class CollisionMatrixTests
    {
        [Test]
        public void ProjectLayerIndicesAndAllPairsMatchTheDesign()
        {
            string[] names = { "Terrain", "Interactable", "Machine", "Enemy", "Player", "Environment", "Pickup", "Projectile" };
            for (int i = 0; i < names.Length; i++)
                Assert.That(LayerMask.NameToLayer(names[i]), Is.EqualTo(i + 6), names[i]);
            Assert.That(LayerMask.NameToLayer("Water"), Is.EqualTo(PhysicsLayers.Water));
            Assert.IsFalse(Physics.queriesHitTriggers);
            bool Limited(int i) => i is 4 or 7 or 12;
            for (int a = 0; a < 32; a++)
            for (int b = 0; b < 32; b++)
            {
                bool limited = Limited(a) || Limited(b);
                bool ignore = limited ? a != 10 && b != 10 : a == 13 && b == 13;
                Assert.That(Physics.GetIgnoreLayerCollision(a, b), Is.EqualTo(ignore), $"Layers {a} and {b}");
            }
        }

        [Test]
        public void TriggerQueriesRequireExplicitOptIn()
        {
            var go = new GameObject("Interaction probe");
            try
            {
                go.layer = PhysicsLayers.Interactable;
                go.transform.position = new Vector3(-500, 300, -500);
                go.AddComponent<BoxCollider>().isTrigger = true;
                Physics.SyncTransforms();
                var ray = new Ray(go.transform.position + Vector3.up, Vector3.down);
                int mask = 1 << go.layer;
                Assert.IsFalse(Physics.Raycast(ray, 2, mask));
                Assert.IsTrue(Physics.Raycast(ray, 2, mask, QueryTriggerInteraction.Collide));
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
