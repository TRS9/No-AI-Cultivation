using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using CultivationGame.Systems;
public static class BeastIntegration
{
 public static string Install()
 {
  foreach(string role in new[]{"SpiritWolf","StoneSerpent"})
  {
   string path="Assets/_Project/Characters/StyleCast/"+role+".fbx";var imp=(ModelImporter)AssetImporter.GetAtPath(path);imp.importAnimation=false;imp.importNormals=ModelImporterNormals.Import;imp.isReadable=false;imp.SaveAndReimport();
   foreach(var embedded in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
   {
    string matPath="Assets/_Project/Characters/StyleCast/Beast_"+embedded.name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(matPath);
    if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,matPath);mat.SetColor("_BaseColor",embedded.HasProperty("_BaseColor")?embedded.GetColor("_BaseColor"):embedded.color);mat.SetFloat("_Smoothness",.25f);mat.EnableKeyword("_EMISSION");if(embedded.name=="Eyes")mat.SetColor("_EmissionColor",new Color(.15f,.24f,.03f));EditorUtility.SetDirty(mat);}
    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),embedded.name),mat);
   }
   imp.SaveAndReimport();var instance=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));instance.name=role+"Visual";instance.AddComponent<BeastArticulation>();
   PrefabUtility.SaveAsPrefabAsset(instance,"Assets/_Project/Resources/StyleCast/"+role+"Visual.prefab");UnityEngine.Object.DestroyImmediate(instance);
  }
  string enemyPath="Assets/_Project/Prefab/World/PrisonGuard.prefab";var enemy=PrefabUtility.LoadPrefabContents(enemyPath);
  try{var cast=enemy.GetComponent<EnemyCastVisual>();cast.wolfVisual=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Resources/StyleCast/SpiritWolfVisual.prefab");cast.serpentVisual=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Resources/StyleCast/StoneSerpentVisual.prefab");PrefabUtility.SaveAsPrefabAsset(enemy,enemyPath);}
  finally{PrefabUtility.UnloadPrefabContents(enemy);}
  AssetDatabase.SaveAssets();return "Spirit beasts/AshWolf use articulated wolf art; StoneSerpent uses its coiled serpent model. Standard URP Lit materials retained for these simpler surfaces.";
 }
}
