using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
public static class PainterlyCharacter
{
 const string Model="Assets/_Project/Characters/PrisonAlchemist/PrisonAlchemistSculpt.fbx";
 public static string Install()
 {
  if(Application.isPlaying)throw new Exception("Edit mode required");
  AssetDatabase.ImportAsset(Model,ImportAssetOptions.ForceSynchronousImport);
  var importer=(ModelImporter)AssetImporter.GetAtPath(Model);importer.animationType=ModelImporterAnimationType.Generic;
  importer.importAnimation=false;importer.importNormals=ModelImporterNormals.Import;importer.isReadable=true;importer.SaveAndReimport();
  var source=AssetDatabase.LoadAssetAtPath<GameObject>(Model).GetComponentInChildren<SkinnedMeshRenderer>();
  if(source==null || source.sharedMesh.vertexCount>60000)throw new Exception("Unexpected sculpt mesh");
  void Replace(SkinnedMeshRenderer target)
  {
   var byName=target.bones.ToDictionary(b=>b.name);
   var bones=source.bones.Select(b=>byName[b.name]).ToArray();
   if(bones.Length!=source.sharedMesh.bindposes.Length)throw new Exception("Bind pose count mismatch");
   target.sharedMesh=source.sharedMesh;target.bones=bones;target.localBounds=source.localBounds;
   EditorUtility.SetDirty(target);PrefabUtility.RecordPrefabInstancePropertyModifications(target);
  }
  string prefab="Assets/_Project/Characters/PrisonAlchemist/PrisonAlchemistVisual.prefab";
  var root=PrefabUtility.LoadPrefabContents(prefab);
  try {Replace(root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r=>r.name=="PrisonAlchemist_Body"));PrefabUtility.SaveAsPrefabAsset(root,prefab);}
  finally{PrefabUtility.UnloadPrefabContents(root);}
  int count=0;
  foreach(var target in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
   if(target.name=="PrisonAlchemist_Body"){Replace(target);count++;}
  var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
  return "Sculpt vertices="+source.sharedMesh.vertexCount+" bones="+source.bones.Length+" scene renderers="+count+". Existing avatar, controller and lower LODs retained.";
 }
 public static string AuditResources()
 {
  return string.Join("\n",AssetDatabase.FindAssets("t:OreVeinData").Select(g=>AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(AssetDatabase.GUIDToAssetPath(g))).Select(o=>o.name+" "+EditorJsonUtility.ToJson(o)));
 }
 public static string ResourcePrefab()
 {
  string path=AssetDatabase.GUIDToAssetPath("3180ddbc10c4eb24c8f67629877a4020");
  var root=AssetDatabase.LoadAssetAtPath<GameObject>(path);
  return path+" scale="+root.transform.localScale+" rotation="+root.transform.localEulerAngles+" mesh="+root.GetComponent<MeshFilter>().sharedMesh.bounds+"\n"+string.Join("\n",root.GetComponentsInChildren<Renderer>(true).Select(r=>r.name+" "+r.bounds+" "+string.Join(",",r.sharedMaterials.Select(m=>m?m.name:"null"))))+"\n"+string.Join("\n",root.GetComponentsInChildren<Collider>(true).Select(c=>c.name+" "+c.GetType().Name+" "+c.bounds));
 }
}
