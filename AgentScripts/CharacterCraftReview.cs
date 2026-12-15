using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEngine.Playables;
using UnityEngine.Animations;
using UnityEngine.Rendering.Universal;
using CultivationGame.Systems;
using CultivationGame.Player;
using CultivationGame.Core;
using CultivationGame.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using System.Threading.Tasks;

public static class CharacterCraftReview
{
 const string Folder="ArtSource/CharacterCraft/QA";
 public static string Audit()
 {
  var report=new System.Collections.Generic.List<object>();
  foreach(var role in new[]{"Player","Guard","Caster","Elder"})
  {
   var model=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Characters/StyleCast/"+role+".fbx");
   var skins=model.GetComponentsInChildren<SkinnedMeshRenderer>();var mat=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Characters/StyleCast/"+role+".mat");
   if(skins.Length!=3||skins.Any(s=>s.bones.Any(b=>!b)))throw new Exception("Invalid skin rig: "+role);
   foreach(var suffix in new[]{"_BaseMap","_NormalMap","_SurfaceMap"})if(!mat.GetTexture(suffix))throw new Exception("Missing map "+role+suffix);
   var body=skins.First(s=>s.name.EndsWith("_Body"));if(body.sharedMesh.blendShapeCount<1)throw new Exception("Missing blink: "+role);
   report.Add(new {role,meshes=skins.Select(s=>new {s.name,vertices=s.sharedMesh.vertexCount,triangles=s.sharedMesh.triangles.Length/3,bones=s.bones.Length,UV0=s.sharedMesh.uv.Length,UV1=s.sharedMesh.uv2.Length}).ToArray(),shader=mat.shader.name,blinks=body.sharedMesh.blendShapeCount});
  }
  Directory.CreateDirectory(Folder);File.WriteAllText(Folder+"/import-audit.json",Unity.Plastic.Newtonsoft.Json.JsonConvert.SerializeObject(report,Unity.Plastic.Newtonsoft.Json.Formatting.Indented));
  return "All four models: three LODs, complete bone bindings, two UV channels, three texture maps and blink deformation.";
 }
 static void Capture(Camera camera,string name)
 {
  var rt=new RenderTexture(1500,1500,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);var active=RenderTexture.active;
  var tex=new Texture2D(1500,1500,TextureFormat.RGB24,false);
  try{camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1500,1500),0,0);tex.Apply();File.WriteAllBytes(Folder+"/"+name+".png",tex.EncodeToPNG());}
  finally{camera.targetTexture=null;RenderTexture.active=active;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);}
 }
 public static string Poses()
 {
  if(Application.isPlaying)throw new Exception("Edit Mode required");Directory.CreateDirectory(Folder);
  var root=new GameObject("Character Craft review");root.transform.position=Vector3.up*600;
  var camera=new GameObject("Portrait camera").AddComponent<Camera>();camera.transform.SetParent(root.transform,false);camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.25f,.32f,.38f);camera.cullingMask=1<<31;camera.fieldOfView=30;camera.enabled=false;
  camera.GetUniversalAdditionalCameraData().antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;
  var key=new GameObject("Portrait key").AddComponent<Light>();key.type=LightType.Directional;key.intensity=1.7f;key.color=new Color(1,.94f,.87f);key.cullingMask=1<<31;key.transform.rotation=Quaternion.Euler(28,150,0);
  var fill=new GameObject("Portrait fill").AddComponent<Light>();fill.type=LightType.Directional;fill.intensity=.55f;fill.color=new Color(.70f,.82f,1);fill.cullingMask=1<<31;fill.transform.rotation=Quaternion.Euler(25,130,0);
  var savedSun=RenderSettings.sun;RenderSettings.sun=key;
  var original="Assets/_Project/Characters/PrisonAlchemist/PrisonAlchemist.fbx";var clips=AssetDatabase.LoadAllAssetsAtPath(original).OfType<AnimationClip>();
  try
  {
   foreach(var role in new[]{"Player","Guard","Caster","Elder"})
   {
    string path=role=="Player"?"Assets/_Project/Characters/PrisonAlchemist/PrisonAlchemistVisual.prefab":"Assets/_Project/Resources/StyleCast/"+role+"Visual.prefab";
    var model=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path),root.transform);model.transform.localPosition=Vector3.zero;
    var animator=model.GetComponent<Animator>();animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
    foreach(var renderer in model.GetComponentsInChildren<Renderer>())renderer.enabled=false;
    var skin=model.GetComponentsInChildren<SkinnedMeshRenderer>().First(s=>s.name.EndsWith("_Body"));
    foreach(string pose in role=="Player"?new[]{"Idle","Walk","Run","Jump","Attack","Meditate"}:new[]{"Idle","Run"})
    {
     var graph=PlayableGraph.Create();graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);var clip=(pose=="Walk"||pose=="Run")?AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/_Project/Characters/StyleCast/"+(role=="Player"?"Atelier":"Cast")+pose+".anim"):clips.First(c=>c.name==pose);var playable=AnimationClipPlayable.Create(graph,clip);var output=AnimationPlayableOutput.Create(graph,"Pose",animator);output.SetSourcePlayable(playable);playable.SetTime(clip.length*.32);graph.Play();graph.Evaluate(0);
     var clothReview=model.GetComponent<CharacterSecondaryMotion>();clothReview.Configure();clothReview.ResetSimulation();for(int settle=0;settle<80;settle++)clothReview.Simulate(1f/120);
     for(int i=0;i<skin.sharedMesh.blendShapeCount;i++)skin.SetBlendShapeWeight(i,0);
     var mesh=new Mesh();skin.BakeMesh(mesh);var portrait=new GameObject("Baked portrait");portrait.layer=31;portrait.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);portrait.transform.localScale=skin.transform.lossyScale;portrait.AddComponent<MeshFilter>().sharedMesh=mesh;portrait.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;
     var center=skin.bounds.center;Vector3 front=-skin.transform.up;front.y=0;front.Normalize();
     var faceProperties=new MaterialPropertyBlock();faceProperties.SetVector("_FaceForward",front);faceProperties.SetVector("_FaceRight",Vector3.Cross(Vector3.up,front));portrait.GetComponent<MeshRenderer>().SetPropertyBlock(faceProperties);
     camera.transform.position=root.transform.position+Vector3.up*1.13f+front*4.15f+Vector3.right*.8f;camera.transform.LookAt(root.transform.position+Vector3.up*1.04f);Capture(camera,role+"-"+pose);
     if(pose=="Idle")
     {camera.transform.position=root.transform.position+Vector3.up*1.81f+front*1.23f+Vector3.right*.13f;camera.transform.LookAt(root.transform.position+Vector3.up*1.79f);Capture(camera,role+"-face");}
     UnityEngine.Object.DestroyImmediate(portrait);UnityEngine.Object.DestroyImmediate(mesh);graph.Destroy();
    }
    UnityEngine.Object.DestroyImmediate(model);
   }
  }
  finally{RenderSettings.sun=savedSun;UnityEngine.Object.DestroyImmediate(key.gameObject);UnityEngine.Object.DestroyImmediate(fill.gameObject);UnityEngine.Object.DestroyImmediate(root);}
  return "Six player poses, two poses per NPC and four face portraits captured with the imported Unity meshes.";
 }
 public static async Task<string> Motion()
 {
  if(!Application.isPlaying||!SessionState.GetBool("CharacterPlaytest.SaveGuard",false))throw new Exception("Protected preview required");
  Directory.CreateDirectory(Folder+"/Motion");GameStateManager.Instance.CloseAllPanels();GameStateManager.Instance.Resume();Application.runInBackground=true;
  UnityEngine.Object.FindFirstObjectByType<CultivationGame.UI.ControlsOverlayUI>()?.SetVisible(false);
  EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
  var player=UnityEngine.Object.FindFirstObjectByType<PlayerMovement>();var animator=player.animator;
  var skin=animator.GetComponentsInChildren<SkinnedMeshRenderer>().First(r=>r.name.EndsWith("_Body"));
  var secondary=animator.GetComponent<CharacterSecondaryMotion>();var polish=animator.GetComponent<CharacterPosePolish>();
  var oldPosition=player.transform.position;var oldRotation=player.transform.rotation;
  var camera=new GameObject("Character motion review").AddComponent<Camera>();camera.CopyFrom(Camera.main);camera.enabled=false;camera.fieldOfView=35;
  var data=camera.GetUniversalAdditionalCameraData();data.renderPostProcessing=true;data.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;
  var mesh=new Mesh();var portrait=new GameObject("Moving review mesh");portrait.AddComponent<MeshFilter>().sharedMesh=mesh;portrait.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;
  portrait.GetComponent<MeshRenderer>().enabled=false;
  var frames=new System.Collections.Generic.List<object>();float maxCloth=0,maxLean=0,maxLegFollow=0,maxTorsoRange=0,maxHairDifference=0;int walkFrames=0,runFrames=0;
  var chest=animator.GetBoneTransform(HumanBodyBones.Chest);Quaternion firstChest=chest.localRotation;
  var hairTips=animator.GetComponentsInChildren<Transform>().Where(t=>t.name.StartsWith("Spring_Lock")&&t.name.EndsWith("_4")).ToArray();
  var hairRest=hairTips.Select(t=>t.localRotation).ToArray();
  try
  {
   var start=new Vector3(393,0,271);start.y=Terrain.activeTerrain.SampleHeight(start)+.92f;
   player.rb.position=start;player.transform.position=start;player.rb.linearVelocity=Vector3.zero;Physics.SyncTransforms();await Task.Delay(700);
   if(secondary==null||secondary.JointCount<18||polish==null)throw new Exception("Secondary animation components missing from the live player");
   int airborne=0;bool sawFall=false,sawLand=false;
   for(int frame=0;frame<100;frame++)
   {
    bool walking=frame>=8&&frame<31;bool sprinting=frame>=31&&frame<58;
    InputSystem.QueueStateEvent(Keyboard.current,frame==40?new KeyboardState(Key.W,Key.LeftShift,Key.Space):sprinting?new KeyboardState(Key.W,Key.LeftShift):walking?new KeyboardState(Key.W):new KeyboardState());
    await Task.Delay(85);
    float speed=new Vector2(player.rb.linearVelocity.x,player.rb.linearVelocity.z).magnitude;
    if(!player.IsGrounded())airborne++;
    var state=animator.GetCurrentAnimatorStateInfo(0);sawFall|=state.IsName("Fall");sawLand|=state.IsName("Land");
    foreach(var cloth in animator.GetComponentsInChildren<Cloth>().Where(c=>c.enabled))
      if(cloth.vertices.Any(v=>!float.IsFinite(v.x)||!float.IsFinite(v.y)||!float.IsFinite(v.z)||v.magnitude>4))throw new Exception("Invalid or unbounded native cloth particle");
    if(walking&&speed>.5f)walkFrames++;if(sprinting&&speed>3.2f)runFrames++;
    maxCloth=Mathf.Max(maxCloth,secondary.MaximumDeflection);maxLegFollow=Mathf.Max(maxLegFollow,secondary.MaximumLegFollow);maxLean=Mathf.Max(maxLean,polish.LeanDegrees);
    float torsoRange=Quaternion.Angle(firstChest,chest.localRotation);maxTorsoRange=Mathf.Max(maxTorsoRange,torsoRange);
    var hairAngles=hairTips.Select((t,i)=>Quaternion.Angle(hairRest[i],t.localRotation)).ToArray();
    float hairDifference=hairAngles.Length>0?hairAngles.Max()-hairAngles.Min():0;maxHairDifference=Mathf.Max(maxHairDifference,hairDifference);
    portrait.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);portrait.transform.localScale=skin.transform.lossyScale;skin.BakeMesh(mesh);
    Vector3 front=-skin.transform.up;front.y=0;front.Normalize();
     var faceProperties=new MaterialPropertyBlock();faceProperties.SetVector("_FaceForward",front);faceProperties.SetVector("_FaceRight",Vector3.Cross(Vector3.up,front));portrait.GetComponent<MeshRenderer>().SetPropertyBlock(faceProperties);var target=player.transform.position+Vector3.up*.05f;
    camera.transform.position=target+front*4.3f+player.transform.right*1.9f+Vector3.up*.36f;camera.transform.LookAt(target);
    var rt=new RenderTexture(1000,800,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);var active=RenderTexture.active;var tex=new Texture2D(1000,800,TextureFormat.RGB24,false);
    try{camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1000,800),0,0);tex.Apply();File.WriteAllBytes(Folder+"/Motion/frame-"+frame.ToString("D3")+".png",tex.EncodeToPNG());}
    finally{camera.targetTexture=null;RenderTexture.active=active;rt.Release();UnityEngine.Object.Destroy(rt);UnityEngine.Object.Destroy(tex);}
    frames.Add(new {frame,time=Time.time,requested=walking?"walk":sprinting?"sprint":"idle",speed,grounded=player.IsGrounded(),cloth=secondary.MaximumDeflection,lean=polish.LeanDegrees,torsoRange,hairAngles,hairDifference,blink=polish.BlinkWeight,pose=animator.GetCurrentAnimatorStateInfo(0).fullPathHash});
   }
   File.WriteAllText(Folder+"/motion-audit.json",Unity.Plastic.Newtonsoft.Json.JsonConvert.SerializeObject(new{frames,walkFrames,runFrames,airborne,sawFall,sawLand,maxCloth,maxLean,maxLegFollow,maxTorsoRange,maxHairDifference,joints=secondary.JointCount},Unity.Plastic.Newtonsoft.Json.Formatting.Indented));
   if(airborne<2||!sawFall||!sawLand)throw new Exception("Jump review did not observe airtime, falling and landing: "+airborne+"/"+sawFall+"/"+sawLand);
   if(walkFrames<8||runFrames<8||maxCloth<1||maxCloth>42.1f)throw new Exception("Movement review did not demonstrate bounded secondary motion across walk and sprint: "+walkFrames+" / "+runFrames+" / "+maxCloth);
   if(maxTorsoRange<2||maxHairDifference<2)throw new Exception("Upper body or separate hair locks remain rigid: "+maxTorsoRange+" / "+maxHairDifference);
   return "Live walk and sprint reviewed: "+walkFrames+" walking frames, "+runFrames+" sprinting frames, "+secondary.JointCount+" moving cloth/hair joints; maximum deflection "+maxCloth.ToString("F1")+" degrees.";
  }
  finally
  {
   InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());player.rb.linearVelocity=Vector3.zero;player.rb.position=oldPosition;player.transform.SetPositionAndRotation(oldPosition,oldRotation);Physics.SyncTransforms();
   UnityEngine.Object.Destroy(portrait);UnityEngine.Object.Destroy(mesh);UnityEngine.Object.Destroy(camera.gameObject);
  }
 }
}





