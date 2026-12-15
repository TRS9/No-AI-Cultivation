using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEditor;
using CultivationGame.Systems;
public static class SpiritPipeReview
{
 const string Out="ArtSource/Playtests/SpiritPipes";
 public static string Capture()
 {
  if(!Application.isPlaying||!SessionState.GetBool("CharacterPlaytest.SaveGuard",false))throw new Exception("Protected preview required");
  Directory.CreateDirectory(Out);EditorApplication.isPaused=false;Application.runInBackground=true;
  var controls=UnityEngine.Object.FindFirstObjectByType<CultivationGame.UI.ControlsOverlayUI>();if(controls)controls.SetVisible(false);
  CultivationGame.UI.GameStateManager.Instance.CloseAllPanels();CultivationGame.UI.GameStateManager.Instance.Resume();
  var machines=UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Where(m=>m is IMachineConnectable&&!(m is QiConduit)&&m.transform.position.y<1).ToArray();
  var extractor=machines.OfType<ResourceExtractor>().First();
  var crusher=machines.OfType<BaseMachine>().Where(m=>m.MachineData.machineType==CultivationGame.Core.MachineType.Crusher).OrderBy(m=>Vector3.Distance(m.transform.position,extractor.transform.position)).First();
  var furnace=machines.OfType<BaseMachine>().Where(m=>m.MachineData.machineType==CultivationGame.Core.MachineType.Furnace).OrderBy(m=>Vector3.Distance(m.transform.position,crusher.transform.position)).First();
  foreach(var temporary in SpiritPipe.All.Where(p=>p.name=="Preview pipe"&&p.MachineData==null).ToArray())UnityEngine.Object.DestroyImmediate(temporary.gameObject);
  foreach(var pair in SpiritPipe.All.Count==0?new[]{new IMachineConnectable[]{extractor,crusher},new IMachineConnectable[]{crusher,furnace}}:Array.Empty<IMachineConnectable[]>())
  {
   if(!SpiritPipe.All.Any(p=>ReferenceEquals(p.Source,pair[0])&&ReferenceEquals(p.Destination,pair[1])))
   {
    var go=new GameObject("Preview pipe");var pipe=go.AddComponent<SpiritPipe>();pipe.Connect(pair[0],pair[1]);
   }
  }
  var s=new StringBuilder();
  foreach(var pipe in SpiritPipe.All.Where(p=>p.IsConnected))
  {
   var v=pipe.GetComponent<SpiritPipeVisual>();var src=pipe.Source as MonoBehaviour;var dst=pipe.Destination as MonoBehaviour;
   var a=SpiritPipeRoute.Endpoint(src,dst.transform.position,true);var b=SpiritPipeRoute.Endpoint(dst,a.point,false);
   if(Vector3.Distance(v.PointA,a.point)>.002f||Vector3.Distance(v.PointB,b.point)>.002f)throw new Exception("Detached pipe endpoint");
   var mesh=v.GetComponentsInChildren<MeshFilter>().First(f=>f.name=="Pipe_Run").sharedMesh;
   if(mesh.vertices.Any(p=>!float.IsFinite(p.x)||!float.IsFinite(p.y)||!float.IsFinite(p.z)))throw new Exception("Nonfinite pipe mesh");
   s.AppendLine(src.name+" -> "+dst.name+" length="+v.Length.ToString("F2")+" vertices="+mesh.vertexCount+" points="+v.Route.Count+" sockets="+src.GetComponentsInChildren<MachinePipeSocket>().Length+"/"+dst.GetComponentsInChildren<MachinePipeSocket>().Length);
   pipe.GetComponent<SpiritPipeVisual>().Pulse();
  }
  var cameraObject=new GameObject("Pipe review camera");var camera=cameraObject.AddComponent<Camera>();camera.CopyFrom(Camera.main);camera.enabled=false;
  var target=(extractor.transform.position+crusher.transform.position+furnace.transform.position)/3;
  try
  {
   camera.transform.position=target+new Vector3(-11,14,-14);camera.transform.LookAt(target+Vector3.up*.8f);camera.fieldOfView=48;Shot(camera,"Workshop");
   var socket=SpiritPipeRoute.Endpoint(crusher,extractor.transform.position,false);
   camera.transform.position=socket.point+socket.normal*3+Vector3.up*1.9f+Vector3.forward*2;camera.transform.LookAt(socket.point);camera.fieldOfView=42;Shot(camera,"Socket-Closeup");
  }
  finally{UnityEngine.Object.Destroy(cameraObject);}
  File.WriteAllText(Out+"/live.txt",s.ToString());return s.ToString();
 }
 static void Shot(Camera camera,string name)
 {
  var rt=new RenderTexture(1200,900,24);var old=camera.targetTexture;var active=RenderTexture.active;var tex=new Texture2D(1200,900,TextureFormat.RGB24,false);
  try{camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1200,900),0,0);tex.Apply();File.WriteAllBytes(Out+"/"+name+".png",tex.EncodeToPNG());}
  finally{camera.targetTexture=old;RenderTexture.active=active;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);}
 }
 public static string Audit()
 {
  Directory.CreateDirectory(Out);var s=new StringBuilder();
  foreach(var mb in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Where(m=>m is IMachineConnectable))
  {
   s.AppendLine(mb.name+" "+mb.transform.position+" rot="+mb.transform.eulerAngles+" type="+mb.GetType().Name);
   foreach(var v in mb.GetComponentsInChildren<WorkshopMachineVisual>(true))s.AppendLine(" visual="+v.name+" local="+v.transform.localPosition+" rot="+v.transform.localEulerAngles+" scale="+v.transform.localScale);
   foreach(var r in mb.GetComponentsInChildren<MeshRenderer>(true))s.AppendLine("  "+r.name+" bounds="+r.bounds+" parent="+r.transform.parent.name);
  }
  File.WriteAllText(Out+"/audit.txt",s.ToString());return s.ToString();
 }
}
