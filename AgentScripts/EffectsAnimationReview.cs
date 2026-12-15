using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine.Playables;
using UnityEngine.Animations;
using CultivationGame.Player;
using CultivationGame.Systems;
using CultivationGame.UI;
public static class EffectsAnimationReview
{
 const string Out="ArtSource/Playtests/EffectsPolish";
 public static string RefreshEvents()
 {
  if(Application.isPlaying)throw new Exception("Stop preview first");
  AssetDatabase.ImportAsset("Assets/_Project/Characters/PrisonAlchemist/PrisonAlchemist.fbx",ImportAssetOptions.ForceUpdate);
  CultivationGame.Editor.CharacterGameplaySetup.ConfigureClipEvents();
  return "Refined FBX imported; contact and footstep events preserved.";
 }
 public static string Audit()
 {
  Directory.CreateDirectory(Out);var s=new StringBuilder();
  foreach(var guid in AssetDatabase.FindAssets("t:Shader",new[]{"Assets/_Project/Shaders"}))
  {
   var path=AssetDatabase.GUIDToAssetPath(guid);if(!path.EndsWith(".shadergraph"))continue;
   var shader=AssetDatabase.LoadAssetAtPath<Shader>(path);
   s.AppendLine(path+": supported="+shader.isSupported+" errors="+ShaderUtil.ShaderHasError(shader));
   foreach(var message in ShaderUtil.GetShaderMessages(shader))s.AppendLine(message.severity+": "+message.message);
  }
  var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/_Project/Animations/PlayerAnimator.controller");
  foreach(var layer in controller.layers)foreach(var state in layer.stateMachine.states)
  {
   s.AppendLine(layer.name+"/"+state.state.name+" motion="+state.state.motion?.name);
   foreach(var t in state.state.transitions)s.AppendLine(" ->"+t.destinationState?.name+" exit="+t.hasExitTime+":"+t.exitTime+" duration="+t.duration);
  }
  foreach(var clip in controller.animationClips.Distinct())s.AppendLine(clip.name+" "+clip.length+"s loop="+clip.isLooping+" events="+string.Join(",",clip.events.Select(e=>e.functionName+"@"+e.time)));
  File.WriteAllText(Out+"/audit.txt",s.ToString());return s.ToString();
 }
 static PlayerMovement Player()
 {
  if(!Application.isPlaying||!SessionState.GetBool("CharacterPlaytest.SaveGuard",false))throw new Exception("Protected preview required");
  GameStateManager.Instance.Resume();GameStateManager.Instance.CloseAllPanels();
  return UnityEngine.Object.FindFirstObjectByType<PlayerMovement>();
 }
 static Texture2D Shot(Camera cam,int w=900,int h=700)
 {
  var rt=new RenderTexture(w,h,24);var old=cam.targetTexture;var active=RenderTexture.active;var tex=new Texture2D(w,h,TextureFormat.RGB24,false);
  try{cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,w,h),0,0);tex.Apply();return tex;}
  finally{cam.targetTexture=old;RenderTexture.active=active;rt.Release();UnityEngine.Object.DestroyImmediate(rt);}
 }
 public static async Task<string> RuneBefore()=>await Rune("Before");
 public static async Task<string> RuneAfter()=>await Rune("After");
 static async Task<string> Rune(string label)
 {
  var p=Player();
  var stats=p.GetComponent<PlayerStats>();if(!stats.isMeditating)stats.ToggleMeditation();
  await Task.Delay(300);GameStateManager.Instance.CloseAllPanels();GameStateManager.Instance.Resume();await Task.Delay(1300);
  var go=new GameObject("Effect review camera");var cam=go.AddComponent<Camera>();cam.CopyFrom(Camera.main);cam.enabled=false;
  cam.transform.position=p.transform.position+p.transform.forward*4+p.transform.right*2+Vector3.up*2.5f;cam.transform.LookAt(p.transform.position-Vector3.up*.2f);cam.fieldOfView=43;
  var tex=Shot(cam);File.WriteAllBytes(Out+"/Meditation-"+label+".png",tex.EncodeToPNG());UnityEngine.Object.Destroy(tex);UnityEngine.Object.Destroy(go);
  var rune=p.GetComponentInChildren<GroundRune>();
  var result="Player="+p.transform.position+" capsule floor="+p.GetComponent<Collider>().bounds.min.y+" rune="+rune?.transform.position;
  if(stats.isMeditating)stats.ToggleMeditation();return result;
 }
 public static string PosesBefore()=>Poses("Before");
 public static async Task<string> LiveActions()
 {
  var p=Player();var stats=p.GetComponent<PlayerStats>();if(stats.isMeditating)stats.ToggleMeditation();
  var controls=UnityEngine.Object.FindFirstObjectByType<ControlsOverlayUI>();if(controls)controls.SetVisible(false);
  GameStateManager.Instance.Resume();p.animator.Rebind();p.animator.Update(0);await Task.Delay(250);
  var combat=p.GetComponent<PlayerCombatController>();var report=new StringBuilder();
  var go=new GameObject("Live action review camera");var cam=go.AddComponent<Camera>();cam.CopyFrom(Camera.main);cam.enabled=false;
  cam.transform.position=p.transform.position+p.transform.forward*4+p.transform.right*2+Vector3.up*1.2f;cam.transform.LookAt(p.transform.position);cam.fieldOfView=36;
  try
  {
   for(int swing=0;swing<2;swing++)
   {
    float began=Time.time;combat.PerformAttack();bool impact=false;float deadline=Time.realtimeSinceStartup+3;
    while(!impact&&Time.realtimeSinceStartup<deadline)
    {
     await Task.Delay(10);impact=combat.AttackImpactApplied;
     if(impact)
     {
      var state=p.animator.GetCurrentAnimatorStateInfo(1);var clips=p.animator.GetCurrentAnimatorClipInfo(1);
      report.AppendLine("Swing "+swing+" contact at "+(Time.time-began).ToString("F3")+"s, state time "+state.normalizedTime.ToString("F3")+" clip "+string.Join(",",clips.Select(c=>c.clip.name)));
      if(Time.time-began<.15f)throw new Exception("Contact occurred before extension");
      var tex=Shot(cam);File.WriteAllBytes(Out+"/Live-Strike-"+swing+".png",tex.EncodeToPNG());UnityEngine.Object.Destroy(tex);
     }
    }
    if(!impact)throw new Exception("Attack never contacted");await Task.Delay(400);
   }
   CultivationGame.Core.GameEvents.RaiseRealmBreakthrough(true,"Visual QA");
   for(int i=0;i<4;i++)
   {
    await Task.Delay(i==0?200:260);var tex=Shot(cam);File.WriteAllBytes(Out+"/Breakthrough-Live-"+i+".png",tex.EncodeToPNG());UnityEngine.Object.Destroy(tex);
   }
   await Task.Delay(1700);
   int pulses=UnityEngine.Object.FindObjectsByType<GroundRune>(FindObjectsSortMode.None).Count(r=>r.name=="RunePulse");
   if(pulses!=0)throw new Exception("Expired pulses survived: "+pulses);
   report.AppendLine("Breakthrough gather/release captured; all transient sigils cleaned up.");
   File.WriteAllText(Out+"/live-actions.txt",report.ToString());return report.ToString();
  }
  finally{UnityEngine.Object.Destroy(go);}
 }
 public static string PosesAfter()=>Poses("After");
 public static string MovementPoses()=>Poses("Movement",new[]{"Meditate","Walk","Run"});
 static string Poses(string label,string[] names=null)
 {
  var p=Player();var animator=p.animator;var skin=animator.GetComponentsInChildren<SkinnedMeshRenderer>().First(r=>r.name=="PrisonAlchemist_Body");
  var lod=skin.GetComponentInParent<LODGroup>();if(lod)lod.ForceLOD(0);
  var clips=animator.runtimeAnimatorController.animationClips.Distinct().ToArray();
  var go=new GameObject("Animation review camera");var cam=go.AddComponent<Camera>();cam.enabled=false;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.11f,.15f,.18f);cam.cullingMask=1<<31;cam.orthographic=true;cam.orthographicSize=1.18f;
  var origin=p.transform.position;cam.transform.position=origin+p.transform.forward*4+p.transform.right*2+Vector3.up*.35f;cam.transform.LookAt(origin);
  var report=new StringBuilder();var driver=animator.GetComponent<PlayerAnimationDriver>();bool wasEnabled=driver.enabled;driver.enabled=false;
  try{
   foreach(var name in names??new[]{"Attack","Attack2","HeavyAttack","Dodge","QiLeap","Breakthrough","Meditate","DrinkPill"})
   {
    var clip=clips.First(c=>c.name==name);var sheet=new Texture2D(1440,320,TextureFormat.RGB24,false);
    var graph=PlayableGraph.Create("Action QA");graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);var play=AnimationClipPlayable.Create(graph,clip);play.SetApplyFootIK(false);play.SetApplyPlayableIK(false);var output=AnimationPlayableOutput.Create(graph,"Pose",animator);output.SetSourcePlayable(play);graph.Play();
    try{for(int i=0;i<6;i++){
     play.SetTime(clip.length*i/5);graph.Evaluate(0);var mesh=new Mesh();skin.BakeMesh(mesh);
     if(mesh.vertices.Any(v=>!float.IsFinite(v.x)||!float.IsFinite(v.y)||!float.IsFinite(v.z)))throw new Exception(name+" nonfinite skin");
     var baked=new GameObject("Pose");baked.layer=31;baked.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);baked.transform.localScale=skin.transform.lossyScale;baked.AddComponent<MeshFilter>().sharedMesh=mesh;baked.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;
     var tex=Shot(cam,240,320);sheet.SetPixels(i*240,0,240,320,tex.GetPixels());UnityEngine.Object.DestroyImmediate(tex);UnityEngine.Object.DestroyImmediate(baked);UnityEngine.Object.DestroyImmediate(mesh);
    }sheet.Apply();File.WriteAllBytes(Out+"/"+name+"-"+label+".png",sheet.EncodeToPNG());report.AppendLine(name+": 6 finite retargeted poses");}
    finally{graph.Destroy();UnityEngine.Object.DestroyImmediate(sheet);}
   }
  }finally{driver.enabled=wasEnabled;animator.Rebind();animator.Update(0);if(lod)lod.ForceLOD(-1);UnityEngine.Object.Destroy(go);}
  return report.ToString();
 }
}
