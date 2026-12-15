using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using CultivationGame.Systems;
using UnityEngine.Rendering;

public static class JadeOutpostSetup
{
    const string Root="Assets/_Project/World/JadeOutpost";
    const string Models="Assets/_Project/Models/JadeOutpost/";
    static readonly Dictionary<string,Color> Palette=new()
    {
        {"Limestone",new Color(.58f,.56f,.44f)}, {"StoneShade",new Color(.32f,.37f,.34f)},
        {"Plaster",new Color(.83f,.77f,.60f)}, {"Cedar",new Color(.24f,.12f,.065f)},
        {"JadeTile",new Color(.065f,.29f,.25f)}, {"JadeLight",new Color(.12f,.39f,.31f)},
        {"JadeDark",new Color(.035f,.18f,.18f)}, {"Bronze",new Color(.64f,.40f,.13f)},
        {"Slate",new Color(.43f,.48f,.46f)}, {"Moss",new Color(.29f,.37f,.20f)},
        {"Paper",new Color(1,.69f,.28f)}, {"Ink",new Color(.035f,.055f,.052f)}
    };
    static Dictionary<string,Material> materials;
    static Transform root;
    static Terrain terrain;
    static int terrainLayer;
    static void Folder(string path)
    {
        if(AssetDatabase.IsValidFolder(path))return;
        Folder(Path.GetDirectoryName(path).Replace('\\','/'));
        AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\','/'),Path.GetFileName(path));
    }
    static Vector3 P(float x,float z,float y=0)=>new Vector3(x,y,z);
    public static string Apply()
    {
        if(Application.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Universe")throw new Exception("Universe edit mode required.");
        Folder(Root);Folder(Root+"/Materials");Folder(Root+"/Prefabs");
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        string backup="ArtSource/LevelDesign/Sep29/Universe-before.unity";
        if(!File.Exists(backup))File.Copy(scene.path,backup);
        terrain=UnityEngine.Object.FindFirstObjectByType<Terrain>();terrainLayer=LayerMask.NameToLayer("Terrain");
        materials=new();
        foreach(var entry in Palette)
        {
            string path=Root+"/Materials/"+entry.Key+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!material){material=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(material,path);}
            material.SetColor("_BaseColor",entry.Value);material.SetFloat("_Smoothness",entry.Key.Contains("Jade")?.38f:.18f);
            material.SetFloat("_Metallic",entry.Key=="Bronze"?.6f:0);material.enableInstancing=true;
            if(entry.Key.Contains("Jade"))material.SetFloat("_Cull",0);
            if(entry.Key=="Paper"){material.EnableKeyword("_EMISSION");material.SetColor("_EmissionColor",entry.Value*.6f);}
            EditorUtility.SetDirty(material);materials[entry.Key]=material;
        }
        foreach(var name in new[]{"JadeGate","CourtyardWall","WayLantern","ScholarShelter","Cliff0","Cliff1"})MakePrefab(name);
        var old=GameObject.Find("JadeOutpost");if(old)Undo.DestroyObjectImmediate(old);
        root=new GameObject("JadeOutpost").transform;Undo.RegisterCreatedObjectUndo(root.gameObject,"Author Jade Outpost");
        var hub=GameObject.Find("VerticalSliceHub").transform;
        foreach(var name in new[]{"GateWall_W","GateWall_E","GatePillar_W","GatePillar_E","GateLintel","GateOrb"})
        {
            var existing=hub.Find(name);if(!existing)continue;
            foreach(var renderer in existing.GetComponentsInChildren<Renderer>()){Undo.RecordObject(renderer,"Replace prototype architecture");renderer.enabled=false;}
        }
        foreach(Transform child in hub)if(child.name=="Signpost"){Undo.RecordObject(child.gameObject,"Retire prototype sign");child.gameObject.SetActive(false);}
        var course=GameObject.Find("TraversalCourse");if(course){Undo.RecordObject(course,"Retain developer course outside playable presentation");course.SetActive(false);}
        var oldGateRocks=GameObject.Find("WorldDressing")?.transform.Find("GateRocks");
        if(oldGateRocks){Undo.RecordObject(oldGateRocks.gameObject,"Replace dressed prototype wall");oldGateRocks.gameObject.SetActive(false);}
        Model("JadeGate",P(339,310),180);
        for(int i=0;i<5;i++)
        {
            Model("CourtyardWall",P(312.6f+i*5.2f,310));
            Model("CourtyardWall",P(344.6f+i*5.2f,310));
        }
        // A walkable approach replaces the abrupt step and the narrow 45-degree fallback.
        foreach(var name in new[]{"TerraceStep","TerraceRamp","TerraceLip"})
        {var existing=hub.Find(name);if(existing){Undo.RecordObject(existing.gameObject,"Replace terrace access");existing.gameObject.SetActive(false);}}
        for(int i=0;i<11;i++)
        {
            float height=(i+1)*3.2f/11;
            Box("Terrace stair "+i,P(338,316.425f+i*.85f,height*.5f),new Vector3(3.2f,height,.88f),"Limestone");
        }
        var terrace=hub.Find("Terrace");if(terrace){Undo.RecordObject(terrace.GetComponent<Renderer>(),"Terrace stone");terrace.GetComponent<Renderer>().sharedMaterial=materials["StoneShade"];}
        // The roof is a destination landmark behind the mining terrace; its posts do not occupy the build plot.
        Model("ScholarShelter",P(339,339.5f,3.2f),180);
        PathsAndTerrain();
        foreach(var point in new[]{P(334,254),P(344,257),P(315.7f,270),P(315.5f,281),P(321,292),P(333.5f,300),P(344.5f,300),P(333.8f,314),P(344.2f,314),P(335.3f,325,3.2f),P(342.7f,325,3.2f),P(358.5f,281)})
        {var lantern=Model("WayLantern",point,180);var col=lantern.AddComponent<BoxCollider>();col.center=Vector3.up*1.2f;col.size=new Vector3(.28f,2.4f,.28f);}
        DressLandscape();
        GroundEssences();
        TuneLighting();
        CultivationGame.Editor.VerticalSliceSetup.BakeNavMesh();
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        return "Jade Outpost authored: gateway, 10 wall modules, study shelter, 12 lanterns, terrain paths, walkable terrace access, landscape framing and grounded essence pickups.";
    }
    static void MakePrefab(string name)
    {
        AssetDatabase.ImportAsset(Models+name+".fbx",ImportAssetOptions.ForceSynchronousImport);
        var asset=AssetDatabase.LoadAssetAtPath<GameObject>(Models+name+".fbx");if(!asset)throw new Exception("Missing Blender model: "+name);
        var instance=new GameObject(name);
        var imported=UnityEngine.Object.Instantiate(asset,instance.transform);imported.name="Blender geometry";
        foreach(var renderer in instance.GetComponentsInChildren<Renderer>())
        {
            renderer.sharedMaterials=renderer.sharedMaterials.Select(m=>materials.TryGetValue(m.name,out var mapped)?mapped:materials["Limestone"]).ToArray();
            GameObjectUtility.SetStaticEditorFlags(renderer.gameObject,StaticEditorFlags.BatchingStatic);
            if(name.StartsWith("Cliff") && renderer.TryGetComponent<MeshFilter>(out var filter))renderer.gameObject.AddComponent<MeshCollider>().sharedMesh=filter.sharedMesh;
        }
        PrefabUtility.SaveAsPrefabAsset(instance,Root+"/Prefabs/"+name+".prefab");UnityEngine.Object.DestroyImmediate(instance);
    }
    static GameObject Model(string name,Vector3 position,float yaw=0)
    {
        var asset=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/"+name+".prefab");
        var instance=(GameObject)PrefabUtility.InstantiatePrefab(asset,root);instance.transform.SetPositionAndRotation(position,Quaternion.Euler(0,yaw,0));
        foreach(var transform in instance.GetComponentsInChildren<Transform>())transform.gameObject.layer=terrainLayer;
        return instance;
    }
    static GameObject Box(string name,Vector3 position,Vector3 size,string material)
    {
        var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=name;o.transform.SetParent(root);o.transform.position=position;o.transform.localScale=size;o.layer=terrainLayer;
        o.GetComponent<Renderer>().sharedMaterial=materials[material];
        var softened=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/Resources/RealmVisuals/SoftBox.asset");if(softened)o.GetComponent<MeshFilter>().sharedMesh=softened;
        GameObjectUtility.SetStaticEditorFlags(o,StaticEditorFlags.BatchingStatic);return o;
    }
    static void PathsAndTerrain()
    {
        const string path=Root+"/OutpostTerrain.asset";
        var data=AssetDatabase.LoadAssetAtPath<TerrainData>(path);
        if(!data){data=UnityEngine.Object.Instantiate(terrain.terrainData);data.name="Jade Outpost Terrain";AssetDatabase.CreateAsset(data,path);}
        Undo.RecordObject(terrain,"Outpost terrain");terrain.terrainData=data;terrain.GetComponent<TerrainCollider>().terrainData=data;
        var trails=terrain.GetComponent<AuthoredTrailNetwork>()??Undo.AddComponent<AuthoredTrailNetwork>(terrain.gameObject);
        trails.SetTrails(new[]{
            new AuthoredTrailNetwork.Trail(4.8f,P(339,250),P(338,267),P(341,281),P(339,293),P(339,310),P(339,326)),
            new AuthoredTrailNetwork.Trail(3.8f,P(338,267),P(328,269),P(321,273),P(318,282),P(327,292),P(339,296)),
            new AuthoredTrailNetwork.Trail(3.8f,P(339,266),P(346,266),P(352,270),P(355,282),P(349,291),P(339,296)),
            new AuthoredTrailNetwork.Trail(3,P(328,269),P(329,258),P(337,252))});
        EditorUtility.SetDirty(trails);
        var layers=data.terrainLayers.ToList();var trail=AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/_Project/Resources/RealmVisuals/TrailEarth.terrainlayer");
        if(!layers.Contains(trail))layers.Add(trail);data.terrainLayers=layers.ToArray();int layer=layers.IndexOf(trail);
        int xmin=Mathf.FloorToInt(295/data.size.x*data.alphamapWidth),zmin=Mathf.FloorToInt(235/data.size.z*data.alphamapHeight);
        int width=Mathf.CeilToInt(90/data.size.x*data.alphamapWidth),height=Mathf.CeilToInt(115/data.size.z*data.alphamapHeight);
        var original=AssetDatabase.LoadAssetAtPath<TerrainData>("Assets/New Terrain.asset");
        var baseline=original.GetAlphamaps(xmin,zmin,width,height);
        var alpha=new float[height,width,layers.Count];
        for(int z=0;z<height;z++)for(int x=0;x<width;x++)for(int i=0;i<original.terrainLayers.Length;i++)
        {
            int destination=layers.IndexOf(original.terrainLayers[i]);
            if(destination>=0)alpha[z,x,destination]=baseline[z,x,i];
        }
        for(int z=0;z<height;z++)for(int x=0;x<width;x++)
        {
            float wx=(xmin+x+.5f)/data.alphamapWidth*data.size.x,wz=(zmin+z+.5f)/data.alphamapHeight*data.size.z;
            float edge=trails.DistanceToEdge(new Vector2(wx,wz));
            float paint=1-Mathf.SmoothStep(0,1,(edge+.8f+Mathf.PerlinNoise(wx*.15f,wz*.15f)*.5f)/2.1f);
            if(paint<.001f)continue;
            for(int i=0;i<layers.Count;i++)alpha[z,x,i]=alpha[z,x,i]*(1-paint)+(i==layer?paint:0);
        }
        data.SetAlphamaps(xmin,zmin,alpha);
        // Broad hills frame the playable clearing. The existing factory and terrace remain level.
        int res=data.heightmapResolution;
        int hx=Mathf.FloorToInt(250/data.size.x*(res-1)),hz=Mathf.FloorToInt(310/data.size.z*(res-1));
        int hw=Mathf.CeilToInt(180/data.size.x*(res-1)),hh=Mathf.CeilToInt(155/data.size.z*(res-1));
        var heights=data.GetHeights(hx,hz,hw,hh);
        for(int z=0;z<hh;z++)for(int x=0;x<hw;x++)
        {
            float wx=(hx+x)/(float)(res-1)*data.size.x,wz=(hz+z)/(float)(res-1)*data.size.z;
            float clearX=Mathf.Max(310-wx,wx-372),clearZ=Mathf.Max(244-wz,wz-347);
            float clearance=Mathf.Max(0,Mathf.Max(clearX,clearZ));float fade=Mathf.SmoothStep(0,1,clearance/24);
            float Hill(float cx,float cz,float radius,float h)=>Mathf.Exp(-((wx-cx)*(wx-cx)+(wz-cz)*(wz-cz))/(radius*radius))*h;
            float h=(Hill(282,362,32,20)+Hill(397,365,33,26)+Hill(340,419,45,35))*fade;
            heights[z,x]=Mathf.Max(heights[z,x],h/data.size.y);
        }
        data.SetHeights(hx,hz,heights);
        var trees=data.treeInstances.Where(t=>{
            var p=Vector3.Scale(t.position,data.size)+terrain.transform.position;
            bool preserve=p.x<300||p.x>380||p.z<240||p.z>347;
            return preserve||trails.DistanceToEdge(new Vector2(p.x,p.z))>2.5f;
        }).ToArray();data.SetTreeInstances(trees,true);
        terrain.Flush();TerrainObstacleIndex.Invalidate();EditorUtility.SetDirty(data);
    }
    static float Ground(Vector3 p)=>terrain.SampleHeight(p)+terrain.transform.position.y;
    static GameObject Landscape(string asset,Vector3 p,Vector3 scale,float yaw,bool fitSize=false)
    {
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(asset);if(!prefab)throw new Exception(asset);
        var wrapper=new GameObject(prefab.name+" dressing");wrapper.transform.SetParent(root,false);
        var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,wrapper.transform);
        var renderers=instance.GetComponentsInChildren<Renderer>();
        var bounds=renderers[0].bounds;foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
        wrapper.transform.localScale=fitSize?new Vector3(scale.x/bounds.size.x,scale.y/bounds.size.y,scale.z/bounds.size.z):scale;
        wrapper.transform.SetPositionAndRotation(p,Quaternion.Euler(0,yaw,0));
        bounds=renderers[0].bounds;foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
        wrapper.transform.position+=Vector3.up*(p.y-bounds.min.y);
        foreach(var t in wrapper.GetComponentsInChildren<Transform>())t.gameObject.layer=terrainLayer;
        return wrapper;
    }
    static void DressLandscape()
    {
        int index=0;
        foreach(var p in new[]{P(307,303),P(308,318),P(310,338),P(320,350),P(330,355),P(346,355),P(361,350),P(375,339),P(375,318),P(376,298)})
        {
            float scale=7f+(index%3)*1.2f;
            Landscape(Root+"/Prefabs/Cliff"+(index%2)+".prefab",new Vector3(p.x,Ground(p)-.6f,p.z),new Vector3(scale,scale*1.5f,scale*.8f),index++*71,true);
        }
        foreach(var p in new[]{P(304,257),P(310,275),P(308,291),P(364,263),P(363,286),P(378,305),P(312,347),P(367,347)})
        {Landscape("Assets/_Project/Resources/RealmVisuals/ScholarTree"+(index%3)+".prefab",new Vector3(p.x,Ground(p),p.z),Vector3.one*(.8f+(index%3)*.12f),index++*83);}
        // Small shoulder rocks make the route boundaries legible without fencing the player in.
        foreach(var p in new[]{P(316,266),P(313,278),P(322,296),P(350,294),P(358,275),P(332,321),P(346,321)})
            Landscape("Assets/_Project/Resources/RealmVisuals/Outcrop"+(index%6)+".prefab",p+Vector3.up*(Ground(p)-.2f),new Vector3(2.2f,1.1f,1.6f),index++*57,true);
    }
    static void GroundEssences()
    {
        string path=Root+"/SpiritCrystal.asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(!mesh)
        {
            mesh=new Mesh{name="Spirit crystal"};var vertices=new List<Vector3>();var indices=new List<int>();
            var ring=new[]{Vector3.right,Vector3.forward,Vector3.left,Vector3.back};
            for(int i=0;i<4;i++)foreach(bool top in new[]{true,false})
            {
                int a=vertices.Count;vertices.Add(top?Vector3.up*.85f:Vector3.zero);vertices.Add(ring[i]*.24f+Vector3.up*.33f);vertices.Add(ring[(i+1)%4]*.24f+Vector3.up*.33f);
                if(top)indices.AddRange(new[]{a,a+2,a+1});else indices.AddRange(new[]{a,a+1,a+2});
            }
            mesh.SetVertices(vertices);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,path);
        }
        foreach(var essence in UnityEngine.Object.FindObjectsByType<SpiritEssence>(FindObjectsInactive.Include,FindObjectsSortMode.None))
        {
            Undo.RecordObject(essence.transform,"Ground collectible");var p=essence.transform.position;p.y=Ground(p)+.12f;essence.transform.position=p;essence.transform.localScale=Vector3.one*.75f;
            var filter=essence.GetComponent<MeshFilter>();if(filter){Undo.RecordObject(filter,"Crystal silhouette");filter.sharedMesh=mesh;}
        }
    }
    static void TuneLighting()
    {
        var sun=UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).First(l=>l.type==LightType.Directional);
        Undo.RecordObject(sun,"Warm outpost daylight");Undo.RecordObject(sun.transform,"Directional light composition");
        sun.transform.rotation=Quaternion.Euler(43,-32,0);sun.color=new Color(1,.91f,.77f);sun.intensity=1.55f;sun.shadowStrength=.78f;
        RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.52f,.66f,.76f);RenderSettings.ambientEquatorColor=new Color(.47f,.55f,.57f);RenderSettings.ambientGroundColor=new Color(.32f,.33f,.25f);
        RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogColor=new Color(.65f,.77f,.78f);RenderSettings.fogDensity=.0027f;
    }
}
