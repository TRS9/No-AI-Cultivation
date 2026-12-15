using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;
using CultivationGame.Player;
using CultivationGame.Data;
using CultivationGame.Systems;
using CultivationGame.UI;

public static class MeditationMovementReview
{
 const string Out="ArtSource/Playtests/MeditationMovement";
 public static string Import()
 {
  CultivationGame.Editor.CharacterGameplaySetup.ApplyAnimationClips();
  return "Three Blender clips imported; controller stride speeds and seated transitions updated.";
 }
 static void Resume()
 {
  EditorApplication.isPaused=false; Application.runInBackground=true;
  var controls=UnityEngine.Object.FindFirstObjectByType<ControlsOverlayUI>();if(controls)controls.SetVisible(false);
  GameStateManager.Instance.CloseAllPanels();GameStateManager.Instance.Resume();
 }
 static void Shot(Camera cam,string name)
 {
  var rt=new RenderTexture(1000,800,24);var old=cam.targetTexture;var active=RenderTexture.active;var tex=new Texture2D(1000,800,TextureFormat.RGB24,false);
  try{cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1000,800),0,0);tex.Apply();File.WriteAllBytes(Out+"/"+name+".png",tex.EncodeToPNG());}
  finally{cam.targetTexture=old;RenderTexture.active=active;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);}
 }
 public static async Task<string> Live()
 {
  if(!Application.isPlaying||!SessionState.GetBool("CharacterPlaytest.SaveGuard",false))throw new Exception("Protected preview required");
  Directory.CreateDirectory(Out);Resume();
  var p=UnityEngine.Object.FindFirstObjectByType<PlayerMovement>();var stats=p.GetComponent<PlayerStats>();var a=p.animator;var driver=a.GetComponent<PlayerAnimationDriver>();
  var original=stats.currentRealm;var realms=AssetDatabase.FindAssets("t:RealmDefinition").Select(g=>AssetDatabase.LoadAssetAtPath<RealmDefinition>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
  var go=new GameObject("Meditation review camera");var cam=go.AddComponent<Camera>();cam.CopyFrom(Camera.main);cam.enabled=false;
  var report=new StringBuilder();
  try
  {
   if(stats.isMeditating)stats.ToggleMeditation();await Task.Delay(700);Resume();
   var root=p.transform.position;var capsule=p.GetComponent<CapsuleCollider>();var size=capsule.bounds.size;var rest=a.transform.localPosition;
   // Camera frames both the floor and the floating seated silhouette.
   cam.transform.position=root+p.transform.forward*3.5f+p.transform.right*2+Vector3.up*.5f;
   cam.transform.LookAt(root-Vector3.up*.25f);cam.fieldOfView=35;
   foreach(int index in new[]{1,10,16})
   {
    stats.currentRealm=realms.First(r=>r.realmIndex==index);
    if(!stats.isMeditating)stats.ToggleMeditation();await Task.Delay(300);Resume();await Task.Delay(2400);
    if(!a.GetCurrentAnimatorStateInfo(0).IsName("Meditate"))throw new Exception("Meditation state did not advance; check preview pause and script reload");
    var hip=a.GetBoneTransform(HumanBodyBones.Hips);var knee=a.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
    report.AppendLine(stats.RealmName+" index="+index+" hover="+driver.MeditationHoverHeight.ToString("F3")+" hips above floor="+(hip.position.y-capsule.bounds.min.y).ToString("F3")+" knee="+(knee.position.y-capsule.bounds.min.y).ToString("F3")+" state="+a.GetCurrentAnimatorStateInfo(0).IsName("Meditate"));
    if((p.transform.position-root).magnitude>.08f||Vector3.Distance(size,capsule.bounds.size)>.001f)throw new Exception("Meditation moved the collider");
    if(index==1&&driver.MeditationHoverHeight>.001f)throw new Exception("Early realm floats");
    if(index>=10&&driver.MeditationHoverHeight<.28f)throw new Exception("Higher realm did not float");
    Shot(cam,index==1?"Seated":index==10?"Foundation-Hover":"Golden-Core-Hover");
   }
   stats.ToggleMeditation();await Task.Delay(900);Resume();
   if(Vector3.Distance(a.transform.localPosition,rest)>.001f)throw new Exception("Visual offset survived cancellation");
   report.AppendLine("Cancel returned visual to rest; collider dimensions and root stable.");
   Shot(cam,"Standing-After");File.WriteAllText(Out+"/live.txt",report.ToString());return report.ToString();
  }
  catch(Exception e){File.WriteAllText(Out+"/live.txt",report+"\nFAILED: "+e);return report+"\nFAILED: "+e;}
  finally{if(stats.isMeditating)stats.ToggleMeditation();stats.currentRealm=original;UnityEngine.Object.Destroy(go);Resume();}
 }
}
