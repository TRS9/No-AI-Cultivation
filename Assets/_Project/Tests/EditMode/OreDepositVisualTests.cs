using NUnit.Framework;
using UnityEngine;
using UnityEditor;
using CultivationGame.Systems;
using CultivationGame.Data;
using CultivationGame.Gameplay.Factory;

namespace CultivationGame.Tests
{
    public class OreDepositVisualTests
    {
        GameObject deposit;
        OreDepositVisual visual;
        OreVeinData data;
        [SetUp] public void Setup()
        {
            deposit=new GameObject("Imported vein anchor");
            deposit.transform.SetPositionAndRotation(new Vector3(8000,4,8000),Quaternion.Euler(-90,28,0));
            deposit.transform.localScale=Vector3.one*100;
            deposit.AddComponent<MeshRenderer>();deposit.AddComponent<BoxCollider>();
            visual=deposit.AddComponent<OreDepositVisual>();
            visual.crownMesh=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/Art/Environment/World/Beauty/Meshes/CopperOreCrown.asset");
            visual.hostMesh=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/Art/Environment/World/Beauty/Meshes/OreHostRock.asset");
            visual.crownMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Environment/World/Beauty/Materials/CopperOre.mat");
            visual.hostMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Environment/World/Beauty/Materials/WeatheredStone.mat");
            Assert.NotNull(visual.crownMesh);Assert.NotNull(visual.hostMesh);
        }
        [TearDown] public void Cleanup(){if(deposit)Object.DestroyImmediate(deposit);if(data)Object.DestroyImmediate(data);}
        [Test] public void ImportedScaleDoesNotMoveAnchorOrInflateTheNewDeposit()
        {
            var anchor=deposit.transform.position;var rotation=deposit.transform.rotation;
            visual.Build();Physics.SyncTransforms();
            Assert.AreEqual(anchor,deposit.transform.position);Assert.AreEqual(rotation,deposit.transform.rotation);
            var group=deposit.transform.Find("Anime deposit");
            Assert.That(group.lossyScale.x,Is.EqualTo(1).Within(.001));
            var crown=group.Find("Mineral crown").GetComponent<Renderer>();
            Assert.That(crown.bounds.size.y,Is.InRange(.25f,1.5f));
            Assert.That(crown.bounds.size.x,Is.InRange(.5f,3f));
            var collider=deposit.GetComponent<BoxCollider>();
            Assert.IsTrue(collider.isTrigger);
            Assert.That(group.GetComponentsInChildren<Collider>().Length, Is.EqualTo(3));
            Assert.That(group.GetComponentsInChildren<Collider>(), Has.All.Matches<Collider>(
                c => !c.isTrigger && c.gameObject.layer == LayerMask.NameToLayer("Environment")));
            foreach(var filter in group.GetComponentsInChildren<MeshFilter>())
                foreach(var vertex in filter.sharedMesh.vertices)
                {
                    var local=deposit.transform.InverseTransformPoint(filter.transform.TransformPoint(vertex));
                    var offset=local-collider.center;
                    Assert.That(Mathf.Abs(offset.x),Is.LessThanOrEqualTo(collider.size.x*.5f+.0001f));
                    Assert.That(Mathf.Abs(offset.y),Is.LessThanOrEqualTo(collider.size.y*.5f+.0001f));
                    Assert.That(Mathf.Abs(offset.z),Is.LessThanOrEqualTo(collider.size.z*.5f+.0001f));
                }
            Assert.False(deposit.GetComponent<MeshRenderer>().enabled);
        }
        [Test] public void RebuildingPreservesOneDepositAndItsTint()
        {
            visual.SetTint(Color.cyan,Color.blue);visual.Build();visual.Build();
            Assert.AreEqual(1,deposit.transform.childCount);
            Assert.AreEqual(2,deposit.GetComponentsInChildren<MeshRenderer>().Length-1);
            var block=new MaterialPropertyBlock();
            deposit.transform.Find("Anime deposit/Mineral crown").GetComponent<Renderer>().GetPropertyBlock(block);
            Assert.AreEqual(Color.cyan,block.GetColor("_BaseColor"));
            Assert.AreEqual(Color.blue,block.GetColor("_EmissionColor"));
        }
        [Test] public void SavedDepletionDimsMineralsAndLeavesHostRockUnchanged()
        {
            data=ScriptableObject.CreateInstance<OreVeinData>();data.veinColor=new Color(.8f,.4f,.12f,1);data.totalYield=30;
            var vein=deposit.AddComponent<OreVein>();
            // Normal MonoBehaviour Awake is not invoked by AddComponent in EditMode.
            typeof(OreVein).GetMethod("Awake",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(vein,null);vein.Initialize(data,"visual-depletion-test");visual.Build();
            vein.LoadRemainingYield(0);
            var snapshot = vein.Capture();
            vein.LoadRemainingYield(9);
            vein.Restore(snapshot);
            Assert.That(vein.RemainingYield, Is.Zero);
            var block=new MaterialPropertyBlock();var group=deposit.transform.Find("Anime deposit");
            group.Find("Mineral crown").GetComponent<Renderer>().GetPropertyBlock(block);
            Assert.That(Vector4.Distance(data.veinColor*.3f,block.GetColor("_BaseColor")),Is.LessThan(.00001f));
            Assert.AreEqual(Color.black,block.GetColor("_EmissionColor"));
            block.Clear();group.Find("Weathered host rock").GetComponent<Renderer>().GetPropertyBlock(block);
            Assert.True(block.isEmpty,"Depletion must affect minerals without recolouring the host stone.");
            vein.LoadRemainingYield(20);
            group.Find("Mineral crown").GetComponent<Renderer>().GetPropertyBlock(block);
            Assert.That(Vector4.Distance(data.veinColor,block.GetColor("_BaseColor")),Is.LessThan(.00001f));
        }
    }
}
