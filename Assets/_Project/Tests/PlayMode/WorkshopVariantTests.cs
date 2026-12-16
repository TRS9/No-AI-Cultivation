#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Systems;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using CultivationGame.Gameplay.Building;
using CultivationGame.Gameplay.Factory;
using CultivationGame.Simulation.Factory;

namespace CultivationGame.Tests
{
    public sealed class WorkshopVariantTests
    {
        [UnityTest]
        public IEnumerator CatalogSpawnsAndRestoresIdentityWithoutLosingCollisionLayers()
        {
            var position = new Vector3(550, 240, 560);
            var ids = AssetDatabase.FindAssets("t:MachineData", new[] { "Assets/_Project/Data/Machines" });
            Assert.AreEqual(15, ids.Length);
            var seen = new HashSet<string>();
            var tool = new GameObject("Test workshop");
            tool.SetActive(false);
            var grid = tool.AddComponent<BuildGrid>();
            var placement = tool.AddComponent<BuildModeController>();
            var serialized = new SerializedObject(placement);
            serialized.FindProperty("buildGrid").objectReferenceValue = grid;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            GameObject current = null;
            var network = Services.Get<QiNetwork>();
            try
            {
                foreach (string id in ids)
                {
                    var data = AssetDatabase.LoadAssetAtPath<MachineData>(AssetDatabase.GUIDToAssetPath(id));
                    string key = null;
                    for (int pass = 0; pass < 2; pass++)
                    {
                        current = MachineBehaviour.Spawn(data, position, Quaternion.Euler(0, 90, 0), key);
                        Assert.IsNotNull(current, data.name);
                        var identity = current.GetComponent<MachineGuid>();
                        if (pass == 0) Assert.IsTrue(seen.Add(identity.Guid));
                        else Assert.AreEqual(key, identity.Guid);
                        key = identity.Guid;
                        Assert.IsTrue(MachineGuid.Active.Contains(identity));
                        var receiver = current.GetComponent<IMachineConnectable>();
                        Assert.AreSame(data, receiver.MachineData);
                        Assert.IsTrue(current.transform.Find("Collision").GetComponentsInChildren<Collider>()
                            .All(c => c.gameObject.layer == PhysicsLayers.Machine && !c.isTrigger));
                        var sensor = current.transform.Find("Interaction").GetComponentInChildren<Collider>();
                        Assert.IsTrue(sensor.isTrigger && sensor.gameObject.layer == PhysicsLayers.Interactable);
                        var pipe = current.GetComponent<SpiritPipe>();
                        if (pipe) placement.Dismantle(null, pipe);
                        else placement.Dismantle(receiver, null);
                        yield return null;
                        Assert.IsTrue(!current);
                        Assert.IsFalse(MachineGuid.Active.Contains(identity));
                    }
                }
            }
            finally
            {
                if (current) Object.DestroyImmediate(current);
                if (!network && Services.Get<QiNetwork>()) Object.DestroyImmediate(Services.Get<QiNetwork>().gameObject);
                Object.DestroyImmediate(tool);
            }
        }
    }
}
#endif
