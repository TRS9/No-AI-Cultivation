using System;
using System.Linq;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor;
using CultivationGame.Systems;
public static class CharacterStyleAudit
{
 public static string Run()
 {
  var s=new StringBuilder();
  foreach(var g in AssetDatabase.FindAssets("t:Material",new[]{"Assets/_Project"}))
  {
   string p=AssetDatabase.GUIDToAssetPath(g);var m=AssetDatabase.LoadAssetAtPath<Material>(p);
   if(m&&m.shader&&m.shader.name.StartsWith("Cultivation/"))s.AppendLine("MATERIAL "+p+" | "+m.shader.name);
  }
  foreach(var g in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/_Project"}))
  {
   string p=AssetDatabase.GUIDToAssetPath(g);var root=AssetDatabase.LoadAssetAtPath<GameObject>(p);
   if(!root.GetComponentInChildren<EnemyAI>(true)&&!root.GetComponentInChildren<NPCInteractor>(true))continue;
   s.AppendLine("ACTOR PREFAB "+p+"\n"+EditorJsonUtility.ToJson(root.GetComponentInChildren<EnemyAI>(true) as UnityEngine.Object ?? root.GetComponentInChildren<NPCInteractor>(true)));
   foreach(var t in root.GetComponentsInChildren<Transform>(true))s.AppendLine("  "+t.name+" pos="+t.localPosition+" scale="+t.localScale+" components="+string.Join(",",t.GetComponents<Component>().Select(c=>c?c.GetType().Name:"missing")));
  }
  foreach(var npc in UnityEngine.Object.FindObjectsByType<NPCInteractor>(FindObjectsInactive.Include,FindObjectsSortMode.None))s.AppendLine("SCENE NPC "+npc.name+" "+EditorJsonUtility.ToJson(npc)+" prefab="+PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(npc));
  foreach(var enemy in UnityEngine.Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include,FindObjectsSortMode.None))s.AppendLine("SCENE ENEMY "+enemy.name+" prefab="+PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(enemy));
  File.WriteAllText("ArtSource/character-shader-audit.txt",s.ToString());return s.ToString();
 }
}
