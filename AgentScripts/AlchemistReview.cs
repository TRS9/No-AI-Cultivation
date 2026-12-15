using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEngine.Playables;
using UnityEngine.Animations;
using UnityEngine.Rendering.Universal;
using System.Threading.Tasks;
using CultivationGame.Player;
using CultivationGame.Core;
using CultivationGame.UI;
using CultivationGame.Systems;
public static class AlchemistReview
{
 const string Folder="ArtSource/AlchemistAtelier/QA/";
 static void Capture(Camera camera,string file)
 {
  var rt=new RenderTexture(1000,1200,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);var before=RenderTexture.active;var image=new Texture2D(1000,1200,TextureFormat.RGB24,false);
  try{camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,1000,1200),0,0);image.Apply();File.WriteAllBytes(Folder+file+".png",image.EncodeToPNG());}
  finally{camera.targetTexture=null;RenderTexture.active=before;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(image);}
 }
 public static string Diagnostic()
 {
  Directory.CreateDirectory(Folder);var root=new GameObject("Atelier temporary review");root.transform.position=Vector3.up*600;
  var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Characters/PrisonAlchemist/PrisonAlchemistVisual.prefab");var player=UnityEngine.Object.Instantiate(prefab,root.transform);
  var skin=player.GetComponentsInChildren<SkinnedMeshRenderer>().First(r=>r.name.EndsWith("_Body"));foreach(var r in player.GetComponentsInChildren<Renderer>())r.enabled=false;
  var graph=PlayableGraph.Create();graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);var animator=player.GetComponent<Animator>();animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
  var clip=AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Characters/PrisonAlchemist/PrisonAlchemist.fbx").OfType<AnimationClip>().First(c=>c.name=="Idle");var pose=AnimationClipPlayable.Create(graph,clip);var output=AnimationPlayableOutput.Create(graph,"review",animator);output.SetSourcePlayable(pose);graph.Play();graph.Evaluate(0);
  var mesh=new Mesh();skin.BakeMesh(mesh);var obj=new GameObject("Review mesh");obj.transform.SetParent(root.transform);obj.layer=31;obj.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);obj.transform.localScale=skin.transform.lossyScale;obj.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=obj.AddComponent<MeshRenderer>();
  var camera=new GameObject("Review camera").AddComponent<Camera>();camera.enabled=false;camera.transform.SetParent(root.transform);camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.21f,.28f,.32f);camera.cullingMask=1<<31;camera.fieldOfView=32;camera.GetUniversalAdditionalCameraData().antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;
  var front=-skin.transform.up;front.y=0;front.Normalize();camera.transform.position=root.transform.position+Vector3.up*1.1f+front*4f+Vector3.right*.7f;camera.transform.LookAt(root.transform.position+Vector3.up*1.04f);
  var light=new GameObject("Review key").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.5f;light.color=new Color(1,.94f,.86f);light.cullingMask=1<<31;light.transform.rotation=Quaternion.Euler(35,-30,0);
  var standard=new Material(Shader.Find("Universal Render Pipeline/Unlit"));standard.SetColor("_BaseColor",Color.white);standard.SetTexture("_BaseMap",skin.sharedMaterial.GetTexture("_BaseMap"));standard.SetFloat("_Cull",0);
  var original=skin.sharedMaterials;
  try
  {
   foreach(string mode in new[]{"full","no-contour","standard"})
   {
    var copy=UnityEngine.Object.Instantiate(mesh);copy.subMeshCount=mode=="full"?3:2;obj.GetComponent<MeshFilter>().sharedMesh=copy;
    renderer.sharedMaterials=mode=="full"?original:mode=="standard"?new[]{standard,original[1]}:new[]{original[0],original[1]};Capture(camera,"diagnostic-"+mode);UnityEngine.Object.DestroyImmediate(copy);
   }
  }
  finally{graph.Destroy();UnityEngine.Object.DestroyImmediate(light.gameObject);UnityEngine.Object.DestroyImmediate(standard);UnityEngine.Object.DestroyImmediate(mesh);UnityEngine.Object.DestroyImmediate(root);}
  return "Three render diagnostics captured.";
 }
 public static async Task<string> Gameplay()
 {
  if(!Application.isPlaying||!SessionState.GetBool("CharacterPlaytest.SaveGuard",false))throw new Exception("Protected Play Mode required");
  Directory.CreateDirectory(Folder);GameStateManager.Instance.CloseAllPanels();GameStateManager.Instance.Resume();Application.runInBackground=true;
  var player=UnityEngine.Object.FindFirstObjectByType<PlayerMovement>();var original=player.transform.position;var rotation=player.animator.transform.rotation;
  var camera=new GameObject("Atelier gameplay review camera").AddComponent<Camera>();camera.CopyFrom(Camera.main);camera.enabled=false;
  var data=camera.GetUniversalAdditionalCameraData();data.renderPostProcessing=true;data.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;data.antialiasingQuality=AntialiasingQuality.High;
  GameObject npc=null;
  try
  {
   var stand=new Vector3(393,0,271);stand.y=Terrain.activeTerrain.SampleHeight(stand)+.92f;player.rb.linearVelocity=Vector3.zero;player.rb.position=stand;player.transform.position=stand;Physics.SyncTransforms();
   Vector3 sunlight=-RenderSettings.sun.transform.forward;sunlight.y=0;sunlight.Normalize();player.animator.transform.rotation=Quaternion.LookRotation(sunlight);await Task.Delay(900);
   var skin=player.animator.GetComponentsInChildren<SkinnedMeshRenderer>().First(s=>s.name.EndsWith("_Body"));var center=skin.bounds.center;var front=-skin.transform.up;front.y=0;front.Normalize();var right=Vector3.Cross(Vector3.up,front);
   camera.fieldOfView=34;camera.transform.position=center+front*4.2f+right*.55f+Vector3.up*.18f;camera.transform.LookAt(center);Capture(camera,"gameplay-front");
   camera.transform.position=center-front*4.2f-right*.55f+Vector3.up*.18f;camera.transform.LookAt(center);Capture(camera,"gameplay-back");
   var head=player.animator.GetBoneTransform(HumanBodyBones.Head).position+Vector3.up*.10f;
   camera.fieldOfView=29;camera.transform.position=head+right*1.40f+front*.09f;camera.transform.LookAt(head);Capture(camera,"gameplay-profile");
   var waist=player.animator.GetBoneTransform(HumanBodyBones.Hips).position+Vector3.up*.05f;
   camera.fieldOfView=30;camera.transform.position=waist+right*.85f+front*.35f;camera.transform.LookAt(waist);Capture(camera,"gameplay-waist");
   var hand=player.animator.GetBoneTransform(HumanBodyBones.LeftHand).position-Vector3.up*.045f;
   var handSide=hand-waist;handSide.y=0;handSide.Normalize();
   camera.fieldOfView=27;camera.transform.position=hand+handSide*.52f+front*.36f;camera.transform.LookAt(hand);Capture(camera,"gameplay-hand");
   var face=center+Vector3.up*.79f;camera.fieldOfView=26;camera.transform.position=face+front*1.45f+right*.12f+Vector3.up*.03f;camera.transform.LookAt(face);Capture(camera,"gameplay-face");
   int blink=Enumerable.Range(0,skin.sharedMesh.blendShapeCount).First(i=>skin.sharedMesh.GetBlendShapeName(i).EndsWith("Blink"));float before=skin.GetBlendShapeWeight(blink);var polish=player.animator.GetComponent<CharacterPosePolish>();polish.enabled=false;skin.SetBlendShapeWeight(blink,100);await Task.Delay(150);Capture(camera,"gameplay-blink");skin.SetBlendShapeWeight(blink,before);polish.enabled=true;
   npc=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Resources/StyleCast/ElderVisual.prefab"));npc.name="Atelier temporary elder review";var np=stand+Vector3.right*3;np.y=Terrain.activeTerrain.SampleHeight(np);npc.transform.SetPositionAndRotation(np,Quaternion.LookRotation(sunlight));await Task.Delay(400);
   var elder=npc.GetComponentsInChildren<SkinnedMeshRenderer>().First(s=>s.name.EndsWith("_Body"));var target=elder.bounds.center;camera.fieldOfView=34;camera.transform.position=target+sunlight*4.2f+Vector3.up*.18f;camera.transform.LookAt(target);Capture(camera,"gameplay-elder");
   return "Eight live views captured: front, back, profile, waist, hand, face, blink and elder.";
  }
  finally{player.rb.linearVelocity=Vector3.zero;player.rb.position=original;player.transform.position=original;player.animator.transform.rotation=rotation;Physics.SyncTransforms();if(npc)UnityEngine.Object.Destroy(npc);UnityEngine.Object.Destroy(camera.gameObject);}
 }
}



