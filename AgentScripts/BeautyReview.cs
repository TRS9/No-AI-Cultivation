using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.InputSystem;
using CultivationGame.Core;
using CultivationGame.Player;
using CultivationGame.Systems;
using CultivationGame.UI;
public static class BeautyReview
{
 const string Folder="ArtSource/GraphicsBeauty/QA";
 public static string TestFocus()
 {
  SessionState.SetInt("BeautyQA.Input",(int)InputSystem.settings.editorInputBehaviorInPlayMode);SessionState.SetInt("BeautyQA.Background",(int)InputSystem.settings.backgroundBehavior);
  InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
  InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
  EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();return "Input routed to focused game view for automated testing.";
 }
 public static string RestoreFocus()
 {
  InputSystem.settings.editorInputBehaviorInPlayMode=(InputSettings.EditorInputBehaviorInPlayMode)SessionState.GetInt("BeautyQA.Input",0);
  InputSystem.settings.backgroundBehavior=(InputSettings.BackgroundBehavior)SessionState.GetInt("BeautyQA.Background",0);
  return "Previous editor input preferences restored.";
 }
 static void Guard()
 {
  if(!Application.isPlaying||!SessionState.GetBool("CharacterPlaytest.SaveGuard",false))throw new Exception("Protected preview required");
  EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
  GameStateManager.Instance.CloseAllPanels();GameStateManager.Instance.Resume();
  UnityEngine.Object.FindFirstObjectByType<ControlsOverlayUI>()?.SetVisible(false);Application.runInBackground=true;
 }
 static void Teleport(PlayerMovement player,Vector3 p){player.rb.position=p;player.transform.position=p;player.rb.linearVelocity=Vector3.zero;Physics.SyncTransforms();}
 static async Task Shot(Camera camera,Vector3 eye,Vector3 target,string name,float fov=55)
 {
  camera.fieldOfView=fov;camera.transform.position=eye;camera.transform.LookAt(target);await Task.Delay(180);
  var rt=new RenderTexture(1600,1000,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);var previous=RenderTexture.active;var tex=new Texture2D(1600,1000,TextureFormat.RGB24,false);
  try{camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1600,1000),0,0);tex.Apply();File.WriteAllBytes(Folder+"/"+name+".png",tex.EncodeToPNG());}
  finally{camera.targetTexture=null;RenderTexture.active=previous;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);}
 }
 public static async Task<string> Capture()
 {
  Guard();Directory.CreateDirectory(Folder);var player=UnityEngine.Object.FindFirstObjectByType<PlayerMovement>();var old=player.transform.position;
  var camera=new GameObject("Anime beauty review").AddComponent<Camera>();camera.CopyFrom(Camera.main);camera.enabled=false;camera.allowHDR=true;
  var data=camera.GetUniversalAdditionalCameraData();data.renderPostProcessing=true;data.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;data.antialiasingQuality=AntialiasingQuality.High;
  try
  {
   foreach(var view in new[]{(new Vector3(417,6,241),new Vector3(443,3,205),"lake-shore"),(new Vector3(406,25,261),new Vector3(444,3,207),"jade-lake"),(new Vector3(502,11,303),new Vector3(525,6,327),"copper-ridge"),(new Vector3(218,19,458),new Vector3(238,4,407),"willow-spring")})
   {var p=view.Item1;p.y=Terrain.activeTerrain.SampleHeight(p)+1;Teleport(player,p);await Task.Delay(1600);await Shot(camera,view.Item1,view.Item2,view.Item3);}
   foreach(string kind in new[]{"Iron","Copper","Spirit"})
   {
    var vein=UnityEngine.Object.FindObjectsByType<OreVein>(FindObjectsSortMode.None).Where(v=>v.veinData&&v.veinData.resource&&v.veinData.resource.name.Contains(kind)).OrderBy(v=>v.transform.position.x>385?0:1).ThenBy(v=>v.transform.position.x).First();
    var p=vein.transform.Find("Anime deposit").position;
    var stand=p+new Vector3(-3,1,3);stand.y=Terrain.activeTerrain.SampleHeight(stand)+1;Teleport(player,stand);await Task.Delay(1600);
    var eye=p+new Vector3(2.8f,2.5f,3.8f);eye.y=Mathf.Max(eye.y,Terrain.activeTerrain.SampleHeight(eye)+1.8f);
    await Shot(camera,eye,p+Vector3.up*.45f,kind.ToLower()+"-deposit",42);
   }
   // The live player, its existing avatar/controller, and the same daylight as the world.
   var ground=new Vector3(416,0,242);ground.y=Terrain.activeTerrain.SampleHeight(ground)+.9f;Teleport(player,ground);await Task.Delay(1700);
   var skin=player.GetComponentsInChildren<SkinnedMeshRenderer>().First(r=>r.enabled&&r.name.EndsWith("_Body"));
   var face=skin.bounds.center+Vector3.up*.55f;var direction=-skin.transform.up;direction.y=0;direction.Normalize();
   var baked=new Mesh();skin.BakeMesh(baked);var portrait=new GameObject("Player portrait mesh");portrait.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);portrait.transform.localScale=skin.transform.lossyScale;
   portrait.AddComponent<MeshFilter>().sharedMesh=baked;portrait.AddComponent<MeshRenderer>().sharedMaterial=skin.sharedMaterial;
   try{await Shot(camera,face+direction*3.1f+Vector3.right*.3f+Vector3.up*.12f,face,"main-character",28);}
   finally{UnityEngine.Object.Destroy(portrait);UnityEngine.Object.Destroy(baked);}
   foreach(var role in new[]{"Guard","Caster","Elder"})
   {
    var npc=UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None).FirstOrDefault(r=>r.enabled&&r.name==role+"_Body");if(!npc)continue;
    var p=npc.bounds.center;var stand=p+Vector3.right*4;stand.y=Terrain.activeTerrain.SampleHeight(stand)+1;Teleport(player,stand);await Task.Delay(1000);
    var front=-npc.transform.up;front.y=0;front.Normalize();await Shot(camera,p+front*4+Vector3.up*.1f,p+Vector3.up*.25f,role.ToLower()+"-character",30);
   }
  }
  finally{Teleport(player,old);UnityEngine.Object.Destroy(camera.gameObject);}
  return "World, three deposits, and live character views captured with the game's post-processing.";
 }
 public static string Audit()
 {
  var report=new StringBuilder();
  foreach(string name in new[]{"JadeLake","LivingFoliage","WeatheredStone","AnimeCharacter","OreCrystal"})
  {
   string path="Assets/_Project/Shaders/Beauty/"+name+".shadergraph";var shader=AssetDatabase.LoadAssetAtPath<Shader>(path);
   if(!shader||ShaderUtil.ShaderHasError(shader)||File.ReadAllText(path).Contains("CustomFunctionNode"))throw new Exception("Invalid native graph "+name);
   report.AppendLine(name+": native nodes, compiled without errors.");
  }
  var root=GameObject.Find("BeautyWorld");report.AppendLine("Blender environment instances="+root.transform.childCount);
  foreach(var probe in root.GetComponentsInChildren<ReflectionProbe>())
  {if(!probe.texture)throw new Exception("Unbaked reflection probe");report.AppendLine(probe.name+": HDR reflection texture "+probe.texture.width);}
  var veins=UnityEngine.Object.FindObjectsByType<OreVein>(FindObjectsSortMode.None);
  if(veins.Select(v=>v.UniqueId).Distinct().Count()!=veins.Length)throw new Exception("Duplicate vein identity");
  foreach(var vein in veins)
  {
   var visual=vein.GetComponent<OreDepositVisual>();if(!visual)throw new Exception("Missing deposit art: "+vein.name);
   var group=vein.transform.Find("Anime deposit");if(group.lossyScale.x<.99f||group.lossyScale.x>1.01f)throw new Exception("Wrong imported deposit scale");
   var mineral=group.Find("Mineral crown").GetComponent<Renderer>();if(mineral.bounds.size.y<.2f||mineral.bounds.size.y>1.6f)throw new Exception("Flat or inflated ore: "+vein.name);
  }
  report.AppendLine("Ore deposits="+veins.Length+"; metre-scale crowns; unique persistent anchors.");
  foreach(string role in new[]{"Player","Guard","Caster","Elder"})
  {
   var path="Assets/_Project/Characters/StyleCast/"+role+".fbx";
   var avatar=AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().Single();if(!avatar.isValid||!avatar.isHuman)throw new Exception("Invalid avatar "+role);
   var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);var skins=model.GetComponentsInChildren<SkinnedMeshRenderer>();
   if(skins.Length!=3||skins.Any(s=>s.bones.Any(b=>!b)))throw new Exception("Incomplete LOD/bones "+role);
   report.AppendLine(role+": valid humanoid; three LODs; "+skins[0].bones.Length+" skin bones.");
  }
  int missing=0;foreach(var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None))missing+=GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
  if(missing>0)throw new Exception("Missing scripts="+missing);
  report.AppendLine("Missing scripts=0.");
  Directory.CreateDirectory(Folder);File.WriteAllText(Folder+"/graphics-audit.txt",report.ToString());return report.ToString();
 }
 public static string Mining()
 {
  Guard();var report=new StringBuilder();var player=UnityEngine.Object.FindFirstObjectByType<PlayerInventory>();
  var veins=UnityEngine.Object.FindObjectsByType<OreVein>(FindObjectsSortMode.None);
  var permanent=veins.First(v=>v.IsUnlimited);var resource=permanent.veinData.resource;var items=player.GetItems();int before=items.TryGetValue(resource,out int count)?count:0;
  permanent.Interact(player.gameObject);int after=items[resource];
  if(after-before!=permanent.veinData.yieldPerExtraction||permanent.IsDepleted)throw new Exception("Manual mining regression");
  if(permanent.Extract(3)!=3)throw new Exception("Extractor mining regression");
  report.AppendLine("Live manual and automated mining yield correctly on the persistent unlimited anchor.");
  // Universe's authored veins are unlimited. Exercise finite depletion on a temporary
  // copy of the same art without retuning a shared resource asset or persistent anchor.
  var temporary=UnityEngine.Object.Instantiate(permanent.gameObject);temporary.name="Temporary depletion QA";
  var limited=temporary.GetComponent<OreVein>();var data=UnityEngine.Object.Instantiate(permanent.veinData);data.kind=CultivationGame.Data.OreVeinKind.Limited;data.canRespawn=false;
  limited.Initialize(data,"beauty-depletion-preview");limited.GetComponent<OreDepositVisual>().Build();
  try
  {
   limited.LoadRemainingYield(1);if(limited.Extract(1)!=1||!limited.IsDepleted)throw new Exception("Depletion regression");
   var group=limited.transform.Find("Anime deposit");var block=new MaterialPropertyBlock();group.Find("Mineral crown").GetComponent<Renderer>().GetPropertyBlock(block);
   if(Vector4.Distance(block.GetColor("_BaseColor"),limited.veinData.veinColor*.3f)>.00001f)throw new Exception("Minerals do not dim on depletion");
   block.Clear();group.Find("Weathered host rock").GetComponent<Renderer>().GetPropertyBlock(block);if(!block.isEmpty)throw new Exception("Host stone changed on depletion");
   limited.LoadRemainingYield(10);group.Find("Mineral crown").GetComponent<Renderer>().GetPropertyBlock(block);
   if(limited.IsDepleted||Vector4.Distance(block.GetColor("_BaseColor"),limited.veinData.veinColor)>.00001f)throw new Exception("Restored mineral appearance regression");
   report.AppendLine("Finite deposit depletes, dims minerals only, and restores its colour and yield.");
  }
  finally{UnityEngine.Object.Destroy(temporary);UnityEngine.Object.Destroy(data);}
  foreach(var probe in GameObject.Find("BeautyWorld").GetComponentsInChildren<ReflectionProbe>())
  {if(!probe.texture)throw new Exception("Shoreline reflection was lost entering Play Mode");report.AppendLine(probe.name+": reflection available during gameplay.");}
  File.WriteAllText(Folder+"/live-mining.txt",report.ToString());return report.ToString();
 }
}
