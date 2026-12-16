using System.Linq;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Systems;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CultivationGame.Gameplay.Factory;
using CultivationGame.Simulation.Factory;

namespace CultivationGame.Tests
{
    public class MachinePipePortTests
    {
        [Test]
        public void HeightChangesKeepSocketLeadsLevelAndUseSmoothGrades()
        {
            var a=new SpiritPipeRoute.Socket(new Vector3(1,1,0),Vector3.right);
            var b=new SpiritPipeRoute.Socket(new Vector3(8,2,0),Vector3.left);
            var route=SpiritPipeRoute.Build(a,b,new Bounds(new Vector3(0,1,0),new Vector3(2,2,2)),
                new Bounds(new Vector3(9,2,0),new Vector3(2,3,2)));
            Assert.That(Vector3.Distance(route[0],a.point),Is.LessThan(.001f));
            Assert.That(Vector3.Distance(route[^1],b.point),Is.LessThan(.001f));
            foreach(var p in route)
            {
                if(p.x<1.7f)Assert.That(p.y,Is.EqualTo(1).Within(.001f),"Straight source lead");
                if(p.x>7.3f)Assert.That(p.y,Is.EqualTo(2).Within(.001f),"Straight destination lead");
            }
            for(int i=2;i<route.Count;i++)
                Assert.That(Vector3.Angle(route[i-1]-route[i-2],route[i]-route[i-1]),Is.LessThan(12),"No short height dogleg");
        }

        [Test]
        public void SameSidePortsDoNotFoldBackAtTheSocket()
        {
            var a=new SpiritPipeRoute.Socket(new Vector3(1,1,0),Vector3.right);
            var b=new SpiritPipeRoute.Socket(new Vector3(1,1,5),Vector3.right);
            var route=SpiritPipeRoute.Build(a,b,new Bounds(new Vector3(0,1,0),new Vector3(2,2,2)),
                new Bounds(new Vector3(0,1,5),new Vector3(2,2,2)));
            Assert.That(Vector3.Dot((route[1]-route[0]).normalized,a.normal),Is.GreaterThan(.99f));
            Assert.That(Vector3.Dot((route[^2]-route[^1]).normalized,b.normal),Is.GreaterThan(.99f));
            for(int i=2;i<route.Count;i++)
                Assert.That(Vector3.Angle(route[i-1]-route[i-2],route[i]-route[i-1]),Is.LessThan(12),"Rounded elbows must not crease");
        }

        [Test]
        public void WorkshopPrefabsHaveExclusiveSpatiallySeparatedPorts()
        {
            var machines = new System.Collections.Generic.List<MachineType>();
            foreach(var guid in AssetDatabase.FindAssets("t:MachineData",new[]{"Assets/_Project/Data/Machines"}))
            {
                var data=AssetDatabase.LoadAssetAtPath<MachineData>(AssetDatabase.GUIDToAssetPath(guid));
                if(!data.prefab || data.machineType==MachineType.QiConduit || data.machineType==MachineType.SpiritPipe)continue;
                var sockets=data.prefab.GetComponentsInChildren<MachinePipeSocket>(true);
                Assert.That(sockets.Length,Is.GreaterThan(0),data.name);
                foreach(var socket in sockets)Assert.That(socket.acceptsInput^socket.providesOutput,Is.True,data.name+" has ambiguous port");
                var inputs=sockets.Where(s=>s.acceptsInput).ToArray();var outputs=sockets.Where(s=>s.providesOutput).ToArray();
                // The medicine bath only swallows its list; everything else hands something on.
                if(data.machineType==MachineType.MedicineBath)Assert.That(outputs.Length,Is.Zero,data.name);
                else Assert.That(outputs.Length,Is.GreaterThan(0),data.name);
                if(data.machineType==MachineType.ResourceExtractor)Assert.That(inputs.Length,Is.Zero,data.name);
                else Assert.That(inputs.Length,Is.GreaterThan(0),data.name);
                foreach(var input in inputs)foreach(var output in outputs)
                    Assert.That(Vector3.Distance(input.transform.position,output.transform.position),Is.GreaterThan(.35f),data.name);
                var machine=data.prefab.GetComponents<MonoBehaviour>().FirstOrDefault(m=>m is IMachineConnectable);
                if(machine&&inputs.Length>0&&outputs.Length>0)
                {
                    var target=machine.transform.position+machine.transform.right*10;
                    var a=SpiritPipeRoute.Endpoint(machine,target,false);var b=SpiritPipeRoute.Endpoint(machine,target,true);
                    Assert.That(Vector3.Distance(a.point,b.point),Is.GreaterThan(.35f),"Same-side neighbours must still use distinct ports: "+data.name);
                }
                machines.Add(data.machineType);
            }
            var expected = System.Enum.GetValues(typeof(MachineType)).Cast<MachineType>()
                .Where(type => type != MachineType.None && type != MachineType.SpiritPipe && type != MachineType.QiConduit);
            CollectionAssert.AreEquivalent(expected, machines, "Every station with material ports must occur exactly once.");
        }

        [Test]
        public void LegacyPortsUseOppositeSidesAndFollowMachineRotation()
        {
            var go=new GameObject("Legacy machine");
            try
            {
                go.AddComponent<BoxCollider>().size=new Vector3(2,2,2);
                var machine=go.AddComponent<BaseMachine>();
                var old=new GameObject("Ambiguous socket");old.transform.SetParent(go.transform,false);
                var socket=old.AddComponent<MachinePipeSocket>();socket.acceptsInput=socket.providesOutput=true;
                foreach(float angle in new[]{0,90,180,270})
                {
                    go.transform.rotation=Quaternion.Euler(0,angle,0);
                    Physics.SyncTransforms();
                    var input=SpiritPipeRoute.Endpoint(machine,Vector3.right*10,false);
                    var output=SpiritPipeRoute.Endpoint(machine,Vector3.right*10,true);
                    Assert.That(Vector3.Distance(input.point,output.point),Is.GreaterThan(1.9f));
                    Assert.That(Vector3.Dot(output.normal,go.transform.right),Is.GreaterThan(.99f));
                    Assert.That(Vector3.Dot(input.normal,go.transform.right),Is.LessThan(-.99f));
                }
            }
            finally{Object.DestroyImmediate(go);}
        }
    }
}
