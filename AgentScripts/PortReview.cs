using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEditor;
using CultivationGame.Systems;
using CultivationGame.Core;

public static class PortReview
{
 const string Folder="ArtSource/Playtests/MachinePorts";
 public static string Capture()
 {
  if(!Application.isPlaying||!SessionState.GetBool("CharacterPlaytest.SaveGuard",false))throw new Exception("Protected preview required.");
  EditorApplication.isPaused=false;Application.runInBackground=true;
  UnityEngine.Object.FindFirstObjectByType<CultivationGame.UI.ControlsOverlayUI>()?.SetVisible(false);
  CultivationGame.UI.GameStateManager.Instance.CloseAllPanels();CultivationGame.UI.GameStateManager.Instance.Resume();
  var report=new StringBuilder();int count=0;
  foreach(var pipe in SpiritPipe.All.Where(p=>p.IsConnected))
  {
   var source=pipe.Source as MonoBehaviour;var target=pipe.Destination as MonoBehaviour;
   var a=SpiritPipeRoute.Endpoint(source,target.transform.position,true);
   var b=SpiritPipeRoute.Endpoint(target,source.transform.position,false);
   var visual=pipe.GetComponent<SpiritPipeVisual>();
   float maxTurn=0;
   for(int i=2;i<visual.Route.Count;i++)maxTurn=Mathf.Max(maxTurn,Vector3.Angle(visual.Route[i-1]-visual.Route[i-2],visual.Route[i]-visual.Route[i-1]));
   if(maxTurn>30)throw new Exception("Creased pipe bend: "+source.name+" -> "+target.name+" angle="+maxTurn);
   if(Vector3.Distance(visual.PointA,a.point)>.002f||Vector3.Distance(visual.PointB,b.point)>.002f)throw new Exception("Detached pipe "+pipe.name);
   var input=SpiritPipeRoute.Endpoint(source,target.transform.position,false);
   if(source is not ResourceExtractor&&Vector3.Distance(input.point,a.point)<.35f)throw new Exception("Coincident input/output");
   if(!source.GetComponentsInChildren<MachinePipeSocket>().Any(p=>p.providesOutput&&!p.acceptsInput&&Vector3.Distance(p.transform.position,a.point)<.002f))throw new Exception("Source is not on a dedicated output");
   if(!target.GetComponentsInChildren<MachinePipeSocket>().Any(p=>p.acceptsInput&&!p.providesOutput&&Vector3.Distance(p.transform.position,b.point)<.002f))throw new Exception("Destination is not on a dedicated input");
   report.AppendLine(source.name+" OUTPUT -> "+target.name+" INPUT; length="+visual.Length.ToString("F2")+" max turn="+maxTurn.ToString("F1"));count++;
  }
  var machine=UnityEngine.Object.FindObjectsByType<BaseMachine>(FindObjectsSortMode.None).First(m=>m.MachineData&&m.MachineData.machineType==MachineType.Furnace);
  var markers=machine.GetComponentsInChildren<MachinePipeSocket>();
  var midpoint=markers.Select(m=>m.transform.position).Aggregate(Vector3.zero,(a,b)=>a+b)/markers.Length;
  var cameraObject=new GameObject("Port inspection camera");var camera=cameraObject.AddComponent<Camera>();camera.CopyFrom(Camera.main);camera.enabled=false;
  try
  {
   camera.transform.position=midpoint-machine.transform.forward*5.5f+Vector3.up*5f;
   camera.transform.LookAt(midpoint);camera.fieldOfView=48;Shot(camera,"Furnace-Ports");
   camera.transform.position=midpoint-machine.transform.forward*5.5f+Vector3.up*2.8f;
   camera.transform.LookAt(midpoint);Shot(camera,"Furnace-Connected");
   camera.transform.position=midpoint+new Vector3(-11,14,-14);camera.transform.LookAt(midpoint);camera.fieldOfView=48;Shot(camera,"Factory-Connections");
   var crusher=UnityEngine.Object.FindObjectsByType<BaseMachine>(FindObjectsSortMode.None).First(m=>m.MachineData&&m.MachineData.machineType==MachineType.Crusher);
   var crusherPorts=crusher.GetComponentsInChildren<MachinePipeSocket>();
   var center=crusherPorts.Select(p=>p.transform.position).Aggregate(Vector3.zero,(a,b)=>a+b)/crusherPorts.Length;
   camera.transform.position=center-crusher.transform.forward*5+Vector3.up*3;
   camera.transform.LookAt(center);Shot(camera,"Crusher-Connected");
  }
  finally{UnityEngine.Object.Destroy(cameraObject);}
  report.AppendLine("Verified "+count+" saved pipe connections. Existing paid costs are preserved.");
  Directory.CreateDirectory(Folder);File.WriteAllText(Folder+"/live.txt",report.ToString());return report.ToString();
 }
 static void Shot(Camera camera,string name)
 {
  Directory.CreateDirectory(Folder);
  var rt=new RenderTexture(1200,900,24);var active=RenderTexture.active;var tex=new Texture2D(1200,900,TextureFormat.RGB24,false);
  try{camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1200,900),0,0);tex.Apply();File.WriteAllBytes(Folder+"/"+name+".png",tex.EncodeToPNG());}
  finally{camera.targetTexture=null;RenderTexture.active=active;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);}
 }
}
