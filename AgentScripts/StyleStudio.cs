using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;
using UnityEngine.Playables;
using UnityEngine.Animations;
public static class StyleStudio
{
 public static string Poses()
 {
  if(Application.isPlaying)throw new Exception("Edit Mode required");
  var root=new GameObject("Style inspection");root.transform.position=new Vector3(0,600,0);
  var camera=new GameObject("Inspection camera").AddComponent<Camera>();camera.transform.SetParent(root.transform,false);camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.17f,.22f,.27f);camera.cullingMask=1<<31;camera.fieldOfView=32;
  var rt=new RenderTexture(1200,1200,24);camera.targetTexture=rt;camera.enabled=false;
  var key=new GameObject("Inspection light").AddComponent<Light>();key.type=LightType.Directional;key.intensity=1.5f;key.cullingMask=1<<31;key.transform.rotation=Quaternion.Euler(45,-30,0);
  var clips=AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Characters/PrisonAlchemist/PrisonAlchemist.fbx").OfType<AnimationClip>();
  try
  {
   foreach(string role in new[]{"Player","Guard","Caster","Elder"})
   {
    var asset=AssetDatabase.LoadAssetAtPath<GameObject>(role=="Player"?"Assets/_Project/Characters/PrisonAlchemist/PrisonAlchemistVisual.prefab":"Assets/_Project/Characters/StyleCast/"+role+".fbx");var model=UnityEngine.Object.Instantiate(asset,root.transform);model.transform.localPosition=Vector3.zero;
    var animator=model.GetComponent<Animator>();animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;animator.avatar=AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Characters/PrisonAlchemist/PrisonAlchemist.fbx").OfType<Avatar>().Single();
    foreach(var r in model.GetComponentsInChildren<Renderer>())r.enabled=false;
    var skin=model.GetComponentsInChildren<SkinnedMeshRenderer>().First(x=>x.name.EndsWith("_Body"));
    foreach(string pose in role=="Player"?new[]{"Idle","Run","Jump","Attack","Meditate"}:new[]{"Idle"})
    {
     var graph=PlayableGraph.Create();graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);var clip=clips.First(c=>c.name==pose);var playable=AnimationClipPlayable.Create(graph,clip);var output=AnimationPlayableOutput.Create(graph,"Pose",animator);output.SetSourcePlayable(playable);playable.SetTime(clip.length*.35);graph.Play();graph.Evaluate(0);
     var mesh=new Mesh();skin.BakeMesh(mesh);var baked=new GameObject("Baked mesh");baked.layer=31;baked.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);baked.transform.localScale=skin.transform.lossyScale;baked.AddComponent<MeshFilter>().sharedMesh=mesh;baked.AddComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Characters/StyleCast/"+role+".mat");
     camera.transform.localPosition=new Vector3(.9f,1.25f,4.2f);camera.transform.LookAt(root.transform.position+Vector3.up);
     camera.Render();var active=RenderTexture.active;RenderTexture.active=rt;var tex=new Texture2D(1200,1200,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1200,1200),0,0);tex.Apply();File.WriteAllBytes("ArtSource/StyleCast/Unity-"+role+"-"+pose+".png",tex.EncodeToPNG());RenderTexture.active=active;
     UnityEngine.Object.DestroyImmediate(tex);UnityEngine.Object.DestroyImmediate(baked);UnityEngine.Object.DestroyImmediate(mesh);graph.Destroy();
    }
    UnityEngine.Object.DestroyImmediate(model);
   }
  }
  finally{camera.targetTexture=null;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(key.gameObject);UnityEngine.Object.DestroyImmediate(root);}
  return "Eight isolated Unity skinning poses captured.";
 }
}
