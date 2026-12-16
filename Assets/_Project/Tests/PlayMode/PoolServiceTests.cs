using System.Collections;
using System.Collections.Generic;
using CultivationGame.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CultivationGame.Tests
{
    public sealed class PoolServiceTests
    {
        [UnityTest]
        public IEnumerator ReusedPreviewKeepsNewPositionAndMaterial()
        {
            var owner = new GameObject("Preview pool");
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            var old = new Material(shader);
            var fresh = new Material(shader);
            try
            {
                owner.AddComponent<PoolService>();
                static GameObject Template() => new GameObject("Preview", typeof(CultivationGame.Gameplay.Factory.SpiritPipeVisual));
                var pipe = PoolService.Rent<CultivationGame.Gameplay.Factory.SpiritPipeVisual>(Template, Vector3.zero);
                pipe.SetPreviewMaterials(old, old);
                pipe.Layout(Vector3.right * 5, Vector3.right * 9);
                var center = pipe.transform.position;
                PoolService.Return(pipe.gameObject);
                var reused = PoolService.Rent<CultivationGame.Gameplay.Factory.SpiritPipeVisual>(Template, Vector3.zero);
                Assert.AreSame(pipe, reused);
                reused.SetPreviewMaterials(fresh, fresh);
                reused.Layout(Vector3.right * 5, Vector3.right * 9);
                Assert.AreEqual(center, reused.transform.position);
                Assert.AreSame(fresh, reused.GetComponentInChildren<MeshRenderer>().sharedMaterial);
                PoolService.Return(reused.gameObject);
            }
            finally
            {
                Object.Destroy(owner);
                Object.Destroy(old);
                Object.Destroy(fresh);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator ThousandCyclesReusePrewarmedInstances()
        {
            var owner = new GameObject("Pool test");
            var prefab = new GameObject("Prefab test");
            try
            {
                var pool = owner.AddComponent<PoolService>();
                pool.Prewarm(prefab, 4);
                var originals = new HashSet<GameObject>();
                foreach (Transform child in owner.transform.GetChild(0)) originals.Add(child.gameObject);
                Assert.AreEqual(4, originals.Count);
                var batch = new GameObject[4];
                for (int i = 0; i < 1000; i++)
                {
                    for (int j = 0; j < batch.Length; j++)
                    {
                        batch[j] = pool.Spawn(prefab, Vector3.right * j, Quaternion.identity);
                        Assert.IsTrue(originals.Contains(batch[j]));
                        Assert.IsTrue(batch[j].activeInHierarchy);
                        Assert.AreEqual(Vector3.right * j, batch[j].transform.position);
                    }
                    foreach (var obj in batch)
                    {
                        Assert.IsTrue(pool.Despawn(obj));
                        Assert.IsFalse(obj.activeInHierarchy);
                        Assert.IsFalse(pool.Despawn(obj));
                    }
                }
            }
            finally
            {
                Object.Destroy(owner);
                Object.Destroy(prefab);
            }
            yield return null;
        }
    }
}
