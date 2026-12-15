using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;
using CultivationGame.Systems;
using CultivationGame.Player;
using UnityEngine.Playables;
using UnityEngine.Animations;
using CultivationGame.UI;
public static class PainterlyReview
{
 static void Guard()
 {
  if(!Application.isPlaying || !SessionState.GetBool("CharacterPlaytest.SaveGuard",false))throw new Exception("Protected preview required");
  Application.runInBackground=true;EditorApplication.isPaused=false;
  EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
  GameStateManager.Instance.Resume();GameStateManager.Instance.CloseAllPanels();
  UIManager.Instance.GetComponent<ControlsOverlayUI>().SetVisible(false);
 }
 public static async Task<string> Capture(string label)
 {
  Guard();await Task.Delay(2500);
  Render(Camera.main,label);
  return "scene="+UnityEngine.SceneManagement.SceneManager.GetActiveScene().name+" player="+PlayerPersistence.Current.transform.position+" meadows="+UnityEngine.Object.FindObjectsByType<PainterlyMeadow>(FindObjectsSortMode.None).Length+" chunks="+UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None).Count(m=>m.name.StartsWith("Meadow "));
 }
 public static async Task<string> Portrait()
 {
  Guard();await Task.Delay(500);
  var p=PlayerPersistence.Current.transform;
  var g=new GameObject("Portrait Camera");var c=g.AddComponent<Camera>();c.CopyFrom(Camera.main);
  c.transform.position=p.position+p.forward*4+p.right*1.3f+Vector3.up*.3f;c.transform.LookAt(p.position+Vector3.up*.15f);c.fieldOfView=30;
  Render(c,"Painterly-Character");UnityEngine.Object.Destroy(g);return "Portrait captured";
 }
 public static async Task<string> Performance()
 {
  Guard();await Task.Delay(1500);float total=0,max=0;int frames=0,last=-1;double start=Time.realtimeSinceStartupAsDouble;
  while(Time.realtimeSinceStartupAsDouble-start<5){await Task.Delay(1);if(last==Time.frameCount)continue;last=Time.frameCount;float ms=Time.unscaledDeltaTime*1000;total+=ms;max=Mathf.Max(max,ms);frames++;}
  return "Editor sample frames="+frames+" meanMs="+(total/frames)+" maxMs="+max+" renderers="+UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Length;
 }
 public static string SculptPoses()
 {
  Guard();
  var player=PlayerPersistence.Current;
  var skin=player.GetComponentsInChildren<SkinnedMeshRenderer>().First(r=>r.name=="PrisonAlchemist_Body");
  var animator=skin.GetComponentInParent<Animator>();
  var lod=skin.GetComponentInParent<LODGroup>();if(lod)lod.ForceLOD(0);
  var clips=AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Characters/PrisonAlchemist/PrisonAlchemist.fbx").OfType<AnimationClip>().ToArray();
  var go=new GameObject("Sculpt QA Camera");var cam=go.AddComponent<Camera>();cam.CopyFrom(Camera.main);
  cam.transform.position=player.transform.position+player.transform.forward*4+player.transform.right*1.3f+Vector3.up*.3f;
  cam.transform.LookAt(player.transform.position+Vector3.up*.1f);cam.fieldOfView=32;
  var report=new System.Text.StringBuilder();
  try
  {
   foreach(string name in new[]{"Idle","Run","Jump","Meditate"})
   {
    var clip=clips.First(c=>c.name==name);var graph=PlayableGraph.Create("Sculpt pose QA");
    var baked=new Mesh();
    try
    {
     graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);var playable=AnimationClipPlayable.Create(graph,clip);
     var output=AnimationPlayableOutput.Create(graph,"Pose",animator);output.SetSourcePlayable(playable);
     playable.SetTime(clip.length*.35);graph.Play();graph.Evaluate(0);
     skin.BakeMesh(baked);var bounds=baked.bounds;
     if(baked.vertices.Any(v=>float.IsNaN(v.x) || float.IsInfinity(v.x) || float.IsNaN(v.y) || float.IsInfinity(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.z)))throw new Exception(name+" nonfinite pose");
     if(bounds.size.magnitude>5 || bounds.size.y<.25f)throw new Exception(name+" unexpected bounds "+bounds);
     // Camera.Render can reuse this frame's GPU skinning result. Render the freshly
     // baked mesh explicitly so each captured pose matches the measured vertices.
     var poseObject=new GameObject("Baked pose capture");
     var skins=player.GetComponentsInChildren<SkinnedMeshRenderer>();var states=skins.Select(s=>s.enabled).ToArray();
     try
     {
      foreach(var s in skins)s.enabled=false;
      poseObject.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);poseObject.transform.localScale=skin.transform.lossyScale;
      poseObject.AddComponent<MeshFilter>().sharedMesh=baked;poseObject.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;
      Render(cam,"Painterly-Pose-"+name);
     }
     finally{UnityEngine.Object.DestroyImmediate(poseObject);for(int i=0;i<skins.Length;i++)skins[i].enabled=states[i];}
     report.AppendLine(name+" vertices="+baked.vertexCount+" bounds="+bounds);
    }
    finally {graph.Destroy();UnityEngine.Object.Destroy(baked);}
   }
  }
  finally {UnityEngine.Object.Destroy(go);if(lod)lod.ForceLOD(-1);animator.Rebind();animator.Update(0);}
  File.WriteAllText(Path.GetFullPath("ArtSource/Playtests/Painterly-Pose-QA.txt"),report.ToString());return report.ToString();
 }
 static void Render(Camera c,string name)
 {
  var rt=new RenderTexture(1600,1000,24);var old=c.targetTexture;var active=RenderTexture.active;
  var tex=new Texture2D(1600,1000,TextureFormat.RGB24,false);
  try{c.targetTexture=rt;c.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1600,1000),0,0);tex.Apply();File.WriteAllBytes(Path.GetFullPath("ArtSource/Playtests/"+name+".png"),tex.EncodeToPNG());}
  finally{c.targetTexture=old;RenderTexture.active=active;UnityEngine.Object.Destroy(tex);rt.Release();UnityEngine.Object.Destroy(rt);}
 }
}
