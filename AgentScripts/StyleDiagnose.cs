using System;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEditor;
public static class StyleDiagnose
{
 public static string Live()
 {
  var player=UnityEngine.Object.FindFirstObjectByType<CultivationGame.Player.PlayerMovement>();var s=new StringBuilder();s.AppendLine(string.Join(";",player.GetComponentsInChildren<MonoBehaviour>().Select(x=>x.GetType().Name)));
  var skins=player.GetComponentsInChildren<SkinnedMeshRenderer>();foreach(var r in skins)
  {
   var src=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Characters/StyleCast/Player.fbx").GetComponentsInChildren<SkinnedMeshRenderer>().First(x=>x.name.EndsWith(r.name.Contains("Medium")?"_Medium":r.name.Contains("Far")?"_Far":"_Body"));
   s.AppendLine(r.name+" mesh "+AssetDatabase.GetAssetPath(r.sharedMesh)+" src? "+(r.sharedMesh==src.sharedMesh)+" matrix "+r.transform.localToWorldMatrix+" rootBone "+r.rootBone+" animator "+r.GetComponentInParent<Animator>().avatar.name);
   for(int i=0;i<r.bones.Length;i++)if(r.bones[i].name!=src.bones[i].name)s.AppendLine("Bone mismatch "+i+" "+r.bones[i].name+" should "+src.bones[i].name);
   if(r.name=="PrisonAlchemist_Body")for(int i=0;i<r.bones.Length;i++)if(new[]{"Root","Hips","Chest","Head"}.Contains(r.bones[i].name))s.AppendLine(r.bones[i].name+" "+r.bones[i].localToWorldMatrix+" bind "+r.sharedMesh.bindposes[i]+" src bind "+src.sharedMesh.bindposes[i]);
  }
  foreach(var a in player.GetComponentsInChildren<Animator>(true))s.AppendLine("Animator "+a.name+" enabled "+a.enabled+" avatar "+AssetDatabase.GetAssetPath(a.avatar)+" parent "+a.transform.parent+" position "+a.transform.localPosition+" rot "+a.transform.localEulerAngles+" root "+a.transform.root.name+" ctrl "+a.runtimeAnimatorController+" hips "+(a.isHuman?a.GetBoneTransform(HumanBodyBones.Hips):null)+" chest "+(a.isHuman?a.GetBoneTransform(HumanBodyBones.Chest):null));
  s.AppendLine("Duplicates "+string.Join(";",player.GetComponentsInChildren<Transform>().GroupBy(t=>t.name).Where(g=>g.Count()>1).Select(g=>g.Key+":"+g.Count())));return s.ToString();
 }
 public static string Inspect()
 {
  var s=new StringBuilder();
  foreach(string path in new[]{"Assets/_Project/Characters/StyleCast/Player.fbx","Assets/_Project/Characters/PrisonAlchemist/PrisonAlchemist.fbx"})
  {
   var root=AssetDatabase.LoadAssetAtPath<GameObject>(path);var r=root.GetComponentsInChildren<SkinnedMeshRenderer>().First(x=>x.name.EndsWith("_Body"));var mesh=r.sharedMesh;
   s.AppendLine(path+" skins "+string.Join(";",root.GetComponentsInChildren<SkinnedMeshRenderer>().Select(x=>x.name+":"+x.sharedMesh.vertexCount)));s.AppendLine("transform "+r.transform.localToWorldMatrix+" bounds "+mesh.bounds);
   for(int i=0;i<r.bones.Length;i++)if(new[]{"Head","Chest","Hips","LeftUpperArm"}.Contains(r.bones[i].name))s.AppendLine(r.bones[i].name+" bone "+r.bones[i].localToWorldMatrix+" bind "+mesh.bindposes[i]+" product "+(r.transform.worldToLocalMatrix*r.bones[i].localToWorldMatrix*mesh.bindposes[i]));
  }
  var mat=Resources.Load<Material>("RealmVisuals/Meadow");s.AppendLine("Grass "+mat.shader.name+" trans "+mat.GetFloat("_Translucency"));
  return s.ToString();
 }
}
