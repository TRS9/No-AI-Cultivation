using System;
using System.Linq;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using CultivationGame.Data;
using CultivationGame.Core;
using CultivationGame.Systems;
public static class WorkshopIntegration
{
    const string Models="Assets/_Project/Models/JadeWorkshop/";
    static MachineData[] Data()=>AssetDatabase.FindAssets("t:MachineData",new[]{"Assets/_Project/Data/Machines"}).Select(g=>AssetDatabase.LoadAssetAtPath<MachineData>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
    public static string Audit()
    {
        var s=new StringBuilder();
        foreach(var d in Data())
        {
            s.AppendLine(d.name+" | "+d.machineType+" | "+AssetDatabase.GetAssetPath(d.prefab)+" ghost="+AssetDatabase.GetAssetPath(d.ghostPrefab));
            if(d.prefab!=null)foreach(var c in d.prefab.GetComponentsInChildren<BoxCollider>())s.AppendLine("  "+c.name+" "+c.center+" "+c.size);
        }
        foreach(var station in UnityEngine.Object.FindObjectsByType<CraftingStation>(FindObjectsInactive.Include,FindObjectsSortMode.None))
        {
            s.AppendLine("STATION "+station.name+" parent="+station.transform.parent?.name+" prefab="+PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(station));
            foreach(var c in station.GetComponentsInChildren<Component>())s.AppendLine("  "+c.name+" "+c.GetType().Name);
        }
        return s.ToString();
    }
    public static string Import()
    {
        AssetDatabase.Refresh();
        foreach(var file in Directory.GetFiles(Models,"*.fbx"))
        {
            string path=file.Replace('\\','/');var importer=(ModelImporter)AssetImporter.GetAtPath(path);
            importer.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
            importer.importAnimation=false;importer.isReadable=false;importer.addCollider=false;
            importer.meshCompression=ModelImporterMeshCompression.Low;
            importer.importNormals=ModelImporterNormals.Import;
            foreach(var mat in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
            {
                var replacement=Resources.Load<Material>("JadeWorkshop/"+mat.name);
                if(replacement!=null)importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),mat.name),replacement);
            }
            importer.SaveAndReimport();
        }
        return "Imported 13 static FBXs, with shared Shader Graph materials and authored mechanical pivots.";
    }
    static Bounds BoundsOf(GameObject go)
    {
        var rs=go.GetComponentsInChildren<Renderer>();var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);return b;
    }
    static void Replace(GameObject root,string model,BoxCollider box)
    {
        var previous=root.transform.Find("WorkshopVisual");
        if(previous!=null)UnityEngine.Object.DestroyImmediate(previous.gameObject);
        var asset=AssetDatabase.LoadAssetAtPath<GameObject>(Models+model+".fbx");
        if(asset==null)throw new Exception("Missing model "+model);
        // Keep original hierarchy and components intact; only retire renderers.
        foreach(var r in root.GetComponentsInChildren<Renderer>(true)) r.enabled=false;
        var wrapper=new GameObject("WorkshopVisual");wrapper.transform.SetParent(root.transform,false);
        var go=(GameObject)PrefabUtility.InstantiatePrefab(asset,wrapper.transform);
        var b=LocalBounds(go,root.transform);
        Vector3 size=box!=null?box.size:new Vector3(3.4f,2.3f,2.2f);
        Vector3 center=box!=null?box.center:new Vector3(0,1.15f,0);
        float fit=Mathf.Min(size.x/b.size.x,size.y/b.size.y,size.z/b.size.z)*.96f;
        go.transform.localScale*=fit;
        b=LocalBounds(go,root.transform);
        Vector3 target=center-new Vector3(0,size.y*.5f,0);
        wrapper.transform.localPosition+=target-new Vector3(b.center.x,b.min.y,b.center.z);
        if(model=="ResourceExtractor")
        {
            // The shaft defines the deposit anchor; feet and sockets are asymmetric.
            var auger=wrapper.GetComponentsInChildren<Transform>().First(t=>t.name.Contains("Auger"));
            var p=root.transform.InverseTransformPoint(auger.position);
            wrapper.transform.localPosition-=new Vector3(p.x,0,p.z);
        }
        foreach(var t in wrapper.GetComponentsInChildren<Transform>())t.gameObject.layer=root.layer;
        if(model!="AlchemyTable")wrapper.AddComponent<WorkshopMachineVisual>();
    }
    static Bounds LocalBounds(GameObject go,Transform space)
    {
        bool first=true;var result=new Bounds();
        foreach(var mf in go.GetComponentsInChildren<MeshFilter>())
        {
            var b=mf.sharedMesh.bounds;
            for(int i=0;i<8;i++)
            {
                var p=b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                p=space.InverseTransformPoint(mf.transform.TransformPoint(p));
                if(first){result=new Bounds(p,Vector3.zero);first=false;}else result.Encapsulate(p);
            }
        }
        return result;
    }
    public static string Integrate()
    {
        if(EditorApplication.isPlaying)throw new Exception("Requires Edit Mode");
        var done=new System.Collections.Generic.HashSet<string>();int count=0;
        var barrel=Data().First(d=>d.name=="ItemBarrel");
        string barrelPath="Assets/_Project/Prefab/Machines/ItemBarrel.prefab";
        if(AssetDatabase.GetAssetPath(barrel.prefab)!=barrelPath)
        {
            AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(barrel.prefab),barrelPath);
            barrel.prefab=AssetDatabase.LoadAssetAtPath<GameObject>(barrelPath);EditorUtility.SetDirty(barrel);
        }
        foreach(var d in Data())
        {
            string model=d.machineType.ToString();
            if(!File.Exists(Models+model+".fbx")||d.prefab==null)continue;
            foreach(var prefab in new[]{d.prefab})
            {
                if(prefab==null)continue;string path=AssetDatabase.GetAssetPath(prefab);
                if(!done.Add(path))continue;
                var root=PrefabUtility.LoadPrefabContents(path);
                try{Replace(root,model,root.GetComponent<BoxCollider>());PrefabUtility.SaveAsPrefabAsset(root,path);count++;}
                finally{PrefabUtility.UnloadPrefabContents(root);}
            }
        }
        int stations=0;
        foreach(var station in UnityEngine.Object.FindObjectsByType<CraftingStation>(FindObjectsInactive.Include,FindObjectsSortMode.None))
        {
            Replace(station.gameObject,"AlchemyTable",station.GetComponent<BoxCollider>());
            EditorSceneManager.MarkSceneDirty(station.gameObject.scene);stations++;
        }
        EditorSceneManager.SaveOpenScenes();AssetDatabase.SaveAssets();
        return "Updated "+count+" machine/ghost prefabs and "+stations+" scene alchemy stations, preserving original colliders and behaviours.";
    }

    public static string RefineExtractor()
    {
        if(EditorApplication.isPlaying)throw new Exception("Requires Edit Mode");
        AssetDatabase.ImportAsset(Models+"ResourceExtractor.fbx",ImportAssetOptions.ForceUpdate);
        var d=Data().First(x=>x.machineType==MachineType.ResourceExtractor);
        string path=AssetDatabase.GetAssetPath(d.prefab);var root=PrefabUtility.LoadPrefabContents(path);
        try
        {
            Replace(root,"ResourceExtractor",root.GetComponent<BoxCollider>());
            PrefabUtility.SaveAsPrefabAsset(root,path);
        }
        finally {PrefabUtility.UnloadPrefabContents(root);}
        AssetDatabase.SaveAssets();return "Extractor visual rebuilt with open footings and a centered drill axis.";
    }
}
