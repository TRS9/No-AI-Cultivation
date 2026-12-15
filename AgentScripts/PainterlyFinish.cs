using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
public static class PainterlyFinish
{
 const string Root="Assets/_Project/Resources/RealmVisuals/";
 public static string AuditHub()
 {
  var t=UnityEngine.Object.FindFirstObjectByType<Terrain>();
  return "Trees="+t.terrainData.treeInstanceCount+" prototypes="+string.Join(";",t.terrainData.treePrototypes.Select(p=>p.prefab.name))+"\n"+
  string.Join("\n",UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None).Select(r=>r.name+" enabled="+r.enabled+" active="+r.gameObject.activeInHierarchy));
 }
 public static string Finish()
 {
  if(Application.isPlaying)throw new Exception("Edit mode required");
  var palette=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Characters/PrisonAlchemist/Materials/AlchemistPalette.mat");
  palette.SetColor("_ShadowColor",new Color(.75f,.76f,.80f));EditorUtility.SetDirty(palette);
  var leaves=AssetDatabase.LoadAssetAtPath<Material>(Root+"ScholarLeaves.mat");
  leaves.SetColor("_ShadowColor",new Color(.62f,.70f,.66f));EditorUtility.SetDirty(leaves);
  var stone=AssetDatabase.LoadAssetAtPath<Material>(Root+"OutcropSlate.mat");
  stone.SetColor("_BaseColor",new Color(.50f,.55f,.51f));stone.SetColor("_ShadowColor",new Color(.68f,.73f,.77f));EditorUtility.SetDirty(stone);
  AssetDatabase.SaveAssets();return "Balanced character skin tones and canopy shadows.";
 }
 public static string HubTrees()
 {
  if(Application.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Universe")throw new Exception("Universe edit mode required");
  var terrain=UnityEngine.Object.FindFirstObjectByType<Terrain>();var data=terrain.terrainData;
  var prototypes=data.treePrototypes.ToList();
  var tree=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"ScholarTree0.prefab");
  int index=prototypes.FindIndex(p=>p.prefab==tree);
  if(index<0){index=prototypes.Count;prototypes.Add(new TreePrototype{prefab=tree,bendFactor=0});data.treePrototypes=prototypes.ToArray();}
  var instances=data.treeInstances;int count=0;
  var placed=new List<Vector3>();
  for(int i=0;i<instances.Length;i++)
  {
   var p=Vector3.Scale(instances[i].position,data.size)+terrain.transform.position;
   float distance=Vector2.Distance(new Vector2(p.x,p.z),new Vector2(344,263));
   if(distance<42 || distance>155 || i%3!=0 || placed.Any(q=>(q-p).sqrMagnitude<100))continue;
   var entry=instances[i];entry.prototypeIndex=index;entry.color=Color.white;entry.lightmapColor=Color.white;entry.widthScale=1;entry.heightScale=1;
   instances[i]=entry;placed.Add(p);count++;
   if(count>=90)break;
  }
  data.SetTreeInstances(instances,true);EditorUtility.SetDirty(data);AssetDatabase.SaveAssets();
  return "Added "+count+" broadleaf trees around the hub using existing tree positions.";
 }
 public static string BevelHub()
 {
  if(Application.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Universe")throw new Exception("Universe edit mode required");
  string path=Root+"SoftBox.asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
  if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,path);}else mesh.Clear();
  var v=new List<Vector3>();var n=new List<Vector3>();var uv=new List<Vector2>();var tri=new List<int>();
  float[] step={-.5f,-.46f,.46f,.5f};
  foreach(Vector3 axis in new[]{Vector3.right,Vector3.left,Vector3.up,Vector3.down,Vector3.forward,Vector3.back})
  {
   var u=Vector3.Cross(axis,Mathf.Abs(axis.y)>.5f?Vector3.forward:Vector3.up);var w=Vector3.Cross(axis,u);
   int start=v.Count;
   for(int y=0;y<4;y++)for(int x=0;x<4;x++)
   {
    var p=axis*.5f+u*step[x]+w*step[y];var core=new Vector3(Mathf.Clamp(p.x,-.46f,.46f),Mathf.Clamp(p.y,-.46f,.46f),Mathf.Clamp(p.z,-.46f,.46f));
    var normal=(p-core).normalized;v.Add(core+normal*.04f);n.Add(normal);uv.Add(new Vector2(step[x]+.5f,step[y]+.5f));
    if(x==3 || y==3)continue;int k=start+y*4+x;tri.AddRange(new[]{k,k+1,k+4,k+1,k+5,k+4});
   }
  }
  mesh.SetVertices(v);mesh.SetNormals(n);mesh.SetUVs(0,uv);mesh.SetTriangles(tri,0);mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
  int count=0;
  foreach(var filter in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
  {
   if(!filter.sharedMesh || filter.sharedMesh.name!="Cube")continue;
   if(filter.GetComponentInParent<CultivationGame.Player.PlayerMovement>())continue;
   filter.sharedMesh=mesh;EditorUtility.SetDirty(filter);PrefabUtility.RecordPrefabInstancePropertyModifications(filter);count++;
  }
  var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
  return "Softened "+count+" scene prop meshes; original collision shapes preserved.";
 }
}
