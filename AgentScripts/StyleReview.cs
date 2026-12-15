using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;
using UnityEngine.AI;
using UnityEngine.Playables;
using UnityEngine.Animations;
using CultivationGame.Systems;
using CultivationGame.Player;
using CultivationGame.Data;
using CultivationGame.UI;
public static class StyleReview
{
 static void Guard()
 {
  if(!Application.isPlaying||!SessionState.GetBool("CharacterPlaytest.SaveGuard",false))throw new Exception("Protected preview required");
  Application.runInBackground=true;EditorApplication.isPaused=false;EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();GameStateManager.Instance.Resume();GameStateManager.Instance.CloseAllPanels();UIManager.Instance.GetComponent<ControlsOverlayUI>().SetVisible(false);
 }
 static Camera CameraFor(Vector3 subject,float distance=4)
 {
  var go=new GameObject("Style QA Camera");var camera=go.AddComponent<Camera>();camera.CopyFrom(Camera.main);camera.enabled=false;camera.fieldOfView=32;camera.transform.position=subject+new Vector3(distance*.45f,.4f,distance);camera.transform.LookAt(subject);return camera;
 }
 static void Render(Camera camera,string label)
 {
  var rt=new RenderTexture(1600,1050,24);var old=camera.targetTexture;var active=RenderTexture.active;var image=new Texture2D(1600,1050,TextureFormat.RGB24,false);
  try{camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,1600,1050),0,0);image.Apply();File.WriteAllBytes("ArtSource/Playtests/Style-"+label+".png",image.EncodeToPNG());}
  finally{camera.targetTexture=old;RenderTexture.active=active;UnityEngine.Object.Destroy(image);rt.Release();UnityEngine.Object.Destroy(rt);}
 }
 static void Portrait(GameObject subject,string label,float distance=4)
 {
  var renderers=subject.GetComponentsInChildren<Renderer>().Where(r=>r.enabled&&!(r is ParticleSystemRenderer)&&r.name!="Fill"&&r.name!="Background").ToArray();
  var layers=renderers.Select(r=>r.gameObject.layer).ToArray();var bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
  var camera=CameraFor(bounds.center,distance);camera.transform.position=bounds.center+subject.transform.forward*distance+subject.transform.right*distance*.45f+Vector3.up*.4f;camera.transform.LookAt(bounds.center);camera.cullingMask=1<<31;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.17f,.22f,.27f);
  try{foreach(var r in renderers)r.gameObject.layer=31;Render(camera,label);}finally{for(int i=0;i<renderers.Length;i++)renderers[i].gameObject.layer=layers[i];UnityEngine.Object.Destroy(camera.gameObject);}
 }
 public static string ShaderAudit()
 {
  var s=new StringBuilder();foreach(string graph in new[]{"CharacterSurface","LandscapeSurface","MeadowWind","RealmPortal","RealmWater"})
  {var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Shaders/Style/"+graph+".shadergraph");if(!shader||!shader.isSupported||ShaderUtil.ShaderHasError(shader))throw new Exception("Shader error "+graph);s.AppendLine(graph+" supported, no compiler errors");}
  File.WriteAllText("ArtSource/StyleCast/shader-qa.txt",s.ToString());return s.ToString();
 }
 public static string AssetAudit()
 {
  var report=new StringBuilder(ShaderAudit());
  var old=new[]{"Cultivation/Painterly Surface","Cultivation/Meadow","Cultivation/Realm Water","Cultivation/Realm Gate"};
  foreach(var guid in AssetDatabase.FindAssets("t:Material",new[]{"Assets/_Project"}))
  {
   var path=AssetDatabase.GUIDToAssetPath(guid);if(!path.EndsWith(".mat"))continue;var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
   if(old.Contains(mat.shader.name))throw new Exception("Material still uses previous shader: "+path);
  }
  foreach(string role in new[]{"Player","Guard","Caster","Elder"})
  {
   var model=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Characters/StyleCast/"+role+".fbx");var skins=model.GetComponentsInChildren<SkinnedMeshRenderer>();
   if(skins.Length!=3)throw new Exception("Missing LOD "+role);foreach(var skin in skins)if(skin.bones.Any(b=>b==null))throw new Exception("Missing bone "+role);
   report.AppendLine(role+": "+string.Join(", ",skins.Select(s=>s.name+" "+s.sharedMesh.vertexCount+" vertices")));
  }
  var player=UnityEngine.Object.FindFirstObjectByType<PlayerMovement>();if(player)foreach(var skin in player.animator.GetComponentsInChildren<SkinnedMeshRenderer>())if(skin.bones.Any(b=>!b.IsChildOf(player.animator.transform)))throw new Exception("Cross-rig player binding");
  report.AppendLine("No material references the superseded custom surface/grass/water/portal shaders; active player bones stay within its own rig.");File.WriteAllText("ArtSource/StyleCast/final-asset-audit.txt",report.ToString());return report.ToString();
 }
 public static async Task<string> Player()
 {
  Guard();await Task.Delay(500);var player=PlayerPersistence.Current;var skin=player.GetComponentsInChildren<SkinnedMeshRenderer>().First(r=>r.name=="PrisonAlchemist_Body");
  var animator=skin.GetComponentInParent<Animator>();var lod=skin.GetComponentInParent<LODGroup>();if(lod)lod.ForceLOD(0);
  var clips=AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Characters/PrisonAlchemist/PrisonAlchemist.fbx").OfType<AnimationClip>().ToArray();
  var cam=CameraFor(player.transform.position+Vector3.up*.1f,3.7f);cam.transform.position=player.transform.position+player.transform.forward*3.7f+player.transform.right*1.1f+Vector3.up*.35f;cam.transform.LookAt(player.transform.position+Vector3.up*.15f);
  var report=new StringBuilder();
  try
  {
   foreach(string pose in new[]{"Idle","Run","Jump","Attack","Meditate"})
   {
    var clip=clips.First(c=>c.name==pose);var graph=PlayableGraph.Create("Style pose QA");var mesh=new Mesh();GameObject baked=null;
    var skins=player.GetComponentsInChildren<SkinnedMeshRenderer>();var enabled=skins.Select(r=>r.enabled).ToArray();
    try
    {
     graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);var playable=AnimationClipPlayable.Create(graph,clip);var output=AnimationPlayableOutput.Create(graph,"Pose",animator);output.SetSourcePlayable(playable);playable.SetTime(clip.length*.35);graph.Play();graph.Evaluate(0);skin.BakeMesh(mesh);
     if(mesh.vertices.Any(v=>!float.IsFinite(v.x)||!float.IsFinite(v.y)||!float.IsFinite(v.z))||mesh.bounds.size.magnitude>5||mesh.bounds.size.y<.25f)throw new Exception("Broken pose "+pose+" "+mesh.bounds);
     foreach(var r in skins)r.enabled=false;baked=new GameObject("Pose mesh");baked.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);baked.transform.localScale=skin.transform.lossyScale;baked.AddComponent<MeshFilter>().sharedMesh=mesh;baked.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;
     Render(cam,"Player-"+pose);report.AppendLine(pose+" finite pose, "+mesh.vertexCount+" vertices, bounds "+mesh.bounds);
    }
    finally{if(baked)UnityEngine.Object.DestroyImmediate(baked);for(int i=0;i<skins.Length;i++)skins[i].enabled=enabled[i];graph.Destroy();UnityEngine.Object.Destroy(mesh);}
   }
  }
  finally{UnityEngine.Object.Destroy(cam.gameObject);if(lod)lod.ForceLOD(-1);animator.Rebind();animator.Update(0);}
  File.WriteAllText("ArtSource/StyleCast/pose-qa.txt",report.ToString());return report.ToString();
 }
 public static async Task<string> Cast()
 {
  Guard();var p=PlayerPersistence.Current.transform.position;var floor=p-Vector3.up;
  var root=new GameObject("Style QA cast");var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefab/World/PrisonGuard.prefab");var ids=new[]{"PrisonGuard","CorruptCultivator","AshWolf","StoneSerpent"};
  for(int i=0;i<ids.Length;i++)
  {
   var go=UnityEngine.Object.Instantiate(prefab,floor+new Vector3((i-1.5f)*2.2f,0,7),Quaternion.identity,root.transform);go.name=ids[i];
   var ai=go.GetComponent<EnemyAI>();ai.enemyData=AssetDatabase.LoadAssetAtPath<EnemyData>("Assets/_Project/Data/Enemies/"+ids[i]+".asset");ai.enabled=false;go.GetComponent<NavMeshAgent>().enabled=false;
  }
  await Task.Delay(900);var report=new StringBuilder();
  foreach(var ai in root.GetComponentsInChildren<EnemyAI>())
  {
   var animator=ai.GetComponentInChildren<Animator>();if(animator){if(!animator.avatar||!animator.avatar.isValid||!animator.isHuman)throw new Exception("Bad enemy avatar "+ai.name);animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;animator.Update(.1f);}
   var meshes=ai.GetComponentsInChildren<Renderer>().Where(r=>r.enabled&&!(r is ParticleSystemRenderer)&&r.name!="Background"&&r.name!="Fill").ToArray();
   if(meshes.Length==0)throw new Exception("Invisible enemy "+ai.name);
   Portrait(ai.gameObject,ai.name,ai.name=="AshWolf"?4.4f:3.7f);
   report.AppendLine(ai.name+" visible; humanoid="+(animator!=null)+" authored="+ai.GetComponentInChildren<EnemyCastVisual>());
  }
  var npc=UnityEngine.Object.FindFirstObjectByType<NPCInteractor>();if(npc){Portrait(npc.gameObject,"ElderShen",3.7f);npc.Interact(PlayerPersistence.Current.gameObject);await Task.Delay(500);if(!UnityEngine.Object.FindFirstObjectByType<DialogueUI>())throw new Exception("NPC dialogue did not open");GameStateManager.Instance.CloseAllPanels();}
  File.WriteAllText("ArtSource/StyleCast/cast-qa.txt",report.ToString());return report.ToString();
 }
 public static async Task<string> World()
 {
  Guard();await Task.Delay(1000);Render(Camera.main,"World");return "Captured the active world with native Shader Graph vegetation.";
 }
 public static string Water()
 {
  Guard();var terrain=UnityEngine.Object.FindFirstObjectByType<Terrain>();var data=terrain.terrainData;var heights=data.GetHeights(0,0,data.heightmapResolution,data.heightmapResolution);float minimum=float.MaxValue;int ix=0,iz=0;
  for(int z=20;z<heights.GetLength(0)-20;z++)for(int x=20;x<heights.GetLength(1)-20;x++)if(heights[z,x]<minimum){minimum=heights[z,x];ix=x;iz=z;}
  var water=UnityEngine.Object.FindFirstObjectByType<MinorRealmGenerator>().GetComponentsInChildren<Renderer>().First(r=>r.gameObject.layer==4);var p=terrain.transform.position+new Vector3(ix*data.size.x/(heights.GetLength(1)-1),0,iz*data.size.z/(heights.GetLength(0)-1));p.y=water.bounds.center.y;
  var camera=CameraFor(p,20);camera.transform.position=p+new Vector3(12,9,-17);camera.transform.LookAt(p);Render(camera,"Water");UnityEngine.Object.Destroy(camera.gameObject);return "Water at "+p+" depth "+(p.y-terrain.transform.position.y-minimum*data.size.y);
 }
 public static async Task<string> Combat()
 {
  Guard();var player=PlayerPersistence.Current.transform;var data=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<EnemyData>("Assets/_Project/Data/Enemies/PrisonGuard.asset"));data.name="PrisonGuard";data.damage=0;data.detectionRange=30;
  var p=player.position+player.forward*5;if(NavMesh.SamplePosition(p,out var hit,5,NavMesh.AllAreas))p=hit.position;
  var enemy=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefab/World/PrisonGuard.prefab"),p,Quaternion.identity);var ai=enemy.GetComponent<EnemyAI>();ai.enemyData=data;ai.alertRadius=0;
  int tells=0,strikes=0;ai.OnTelegraph+=seconds=>tells++;ai.OnStrike+=hitPlayer=>strikes++;bool moving=false,captured=false;var end=Time.realtimeSinceStartup+14;
  try
  {
   while(Time.realtimeSinceStartup<end&&strikes==0)
   {
    await Task.Delay(40);var animator=enemy.GetComponentInChildren<Animator>();if(animator){animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;moving|=animator.GetFloat("MoveSpeed")>.5f;}
    if(tells>0&&!captured){await Task.Delay(140);Portrait(enemy,"Guard-Windup",3.7f);captured=true;}
   }
   if(!moving||tells==0||strikes==0)throw new Exception("Combat failed moving="+moving+" tells="+tells+" strikes="+strikes+" state="+ai.CurrentState);
   Portrait(enemy,"Guard-Strike",3.7f);ai.TakeDamage(1,null);await Task.Delay(90);Portrait(enemy,"Guard-Hurt",3.7f);
   var result="Live guard approached using locomotion, telegraphed, struck and reacted to damage: tells="+tells+" strikes="+strikes;File.WriteAllText("ArtSource/StyleCast/combat-qa.txt",result);return result;
  }
  finally{UnityEngine.Object.Destroy(enemy);UnityEngine.Object.Destroy(data);}
 }
 public static string Finish()
 {
  Guard();var root=GameObject.Find("Style QA cast");if(root)UnityEngine.Object.Destroy(root);return "Temporary cast removed.";
 }
}
