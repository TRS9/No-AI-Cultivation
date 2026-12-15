using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEngine.Playables;
using UnityEngine.Animations;
using CultivationGame.Player;
using CultivationGame.Systems;
public static class AlchemistActionReview
{
 public static async Task<string> Review()
 {
  if(!Application.isPlaying||!SessionState.GetBool("CharacterPlaytest.SaveGuard",false))throw new Exception("Protected preview required");
  var player=UnityEngine.Object.FindFirstObjectByType<PlayerMovement>();var a=player.animator;
  var driver=a.GetComponent<PlayerAnimationDriver>();var polish=a.GetComponent<CharacterPosePolish>();bool driven=driver.enabled,polished=polish.enabled;
  var clips=AssetDatabase.FindAssets("t:AnimationClip",new[]{"Assets/_Project/Characters/StyleCast"}).Select(g=>AssetDatabase.GUIDToAssetPath(g)).Where(p=>p.EndsWith(".anim")&&Path.GetFileName(p).StartsWith("Refined")).OrderBy(p=>p).ToArray();
  var camera=new GameObject("Temporary action review camera").AddComponent<Camera>();camera.CopyFrom(Camera.main);camera.enabled=false;camera.fieldOfView=38;
  var old=player.transform.position;var velocity=player.rb.linearVelocity;
  var records=new List<object>();var graph=PlayableGraph.Create("Protected action review");graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);var output=AnimationPlayableOutput.Create(graph,"review",a);
  Directory.CreateDirectory("ArtSource/AlchemistAtelier/QA/Actions");
  try
  {
   driver.enabled=polish.enabled=false;var stand=new Vector3(393,0,271);stand.y=Terrain.activeTerrain.SampleHeight(stand)+.92f;player.rb.position=stand;player.transform.position=stand;player.rb.linearVelocity=Vector3.zero;Physics.SyncTransforms();
   foreach(var path in clips)
   {
    var original=AssetDatabase.LoadAssetAtPath<AnimationClip>(path);var clip=UnityEngine.Object.Instantiate(original);AnimationUtility.SetAnimationEvents(clip,Array.Empty<AnimationEvent>());
    var pose=AnimationClipPlayable.Create(graph,clip);pose.SetTime(clip.length*.25);output.SetSourcePlayable(pose);graph.Play();
    foreach(var cloth in a.GetComponentsInChildren<Cloth>())cloth.ClearTransformMotion();
    await Task.Delay(300);
    var skin=a.GetComponentsInChildren<SkinnedMeshRenderer>().First(s=>s.name.EndsWith("_Body"));var center=skin.bounds.center;var front=-skin.transform.up;front.y=0;front.Normalize();
    camera.transform.position=center+front*4.5f+Vector3.Cross(Vector3.up,front)*1.1f+Vector3.up*.15f;camera.transform.LookAt(center);
    float furthest=0;int particles=0;
    foreach(var cloth in a.GetComponentsInChildren<Cloth>().Where(c=>c.enabled))foreach(var v in cloth.vertices){if(!float.IsFinite(v.x)||!float.IsFinite(v.y)||!float.IsFinite(v.z)||v.magnitude>4)throw new Exception("Invalid fabric in "+original.name);furthest=Mathf.Max(furthest,v.magnitude);particles++;}
    var rt=new RenderTexture(720,900,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);var before=RenderTexture.active;var image=new Texture2D(720,900,TextureFormat.RGB24,false);
    try{camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,720,900),0,0);image.Apply();File.WriteAllBytes("ArtSource/AlchemistAtelier/QA/Actions/"+original.name+".jpg",image.EncodeToJPG(88));}
    finally{camera.targetTexture=null;RenderTexture.active=before;rt.Release();UnityEngine.Object.Destroy(rt);UnityEngine.Object.Destroy(image);}
    records.Add(new{name=original.name,length=clip.length,particles,furthest});graph.DestroyPlayable(pose);UnityEngine.Object.Destroy(clip);
   }
   if(records.Count!=28)throw new Exception("Expected 28 action clips, found "+records.Count);
   File.WriteAllText("ArtSource/AlchemistAtelier/QA/action-audit.json",Unity.Plastic.Newtonsoft.Json.JsonConvert.SerializeObject(records,Unity.Plastic.Newtonsoft.Json.Formatting.Indented));
   return records.Count+" action poses captured with finite bounded native fabric particles";
  }
  finally{graph.Destroy();driver.enabled=driven;polish.enabled=polished;player.rb.position=old;player.transform.position=old;player.rb.linearVelocity=velocity;Physics.SyncTransforms();UnityEngine.Object.Destroy(camera.gameObject);}
 }
}
