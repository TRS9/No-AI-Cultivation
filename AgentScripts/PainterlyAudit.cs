using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
public static class PainterlyAudit
{
 public static string Read() => JsonUtility.ToJson(new Snapshot(),true);
 [System.Serializable] class Snapshot {
 public string scene=SceneManager.GetActiveScene().path;
 public string[] roots=SceneManager.GetActiveScene().GetRootGameObjects().Select(o=>o.name).ToArray();
 public string[] terrains=Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None).Select(t=>t.name+" "+t.transform.position+" "+t.terrainData.size+" layers="+string.Join(",",t.terrainData.terrainLayers.Select(l=>l.name))).ToArray();
 public string[] lights=Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Select(l=>l.name+" "+l.type+" "+l.intensity).ToArray();
 public string[] skins=Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None).Select(r=>r.name+" "+r.sharedMesh.vertexCount+" "+string.Join(",",r.sharedMaterials.Select(m=>m.name+":"+m.shader.name))).ToArray();
 public string[] materials=Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).SelectMany(r=>r.sharedMaterials).Where(m=>m!=null).Distinct().Select(m=>AssetDatabase.GetAssetPath(m)+" "+m.shader.name).Take(55).ToArray();
 }
}
