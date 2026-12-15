using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.AI;
using Unity.AI.Navigation;
using CultivationGame.Core;
using CultivationGame.Data;
using CultivationGame.Systems;

public static class WorldExpansion
{
    const string Root="Assets/_Project/World/Exploration";
    const string Props="Assets/_Project/Models/WorldExpansion/";
    const string Outpost="Assets/_Project/World/JadeOutpost/";
    static Terrain terrain;
    static Transform root;
    static AuthoredTrailNetwork paths;
    static int groundLayer;
    static System.Random random;
    static readonly Vector3[] Lakes={new Vector3(435,3,205),new Vector3(238,4,407)};
    static readonly Vector2[] Radii={new Vector2(43,29),new Vector2(30,24)};
    static float R()=> (float)random.NextDouble();
    static Vector3 P(float x,float z)=>new Vector3(x,0,z);
    static void Folder(string p)
    {
        if(AssetDatabase.IsValidFolder(p))return;
        var parent=Path.GetDirectoryName(p).Replace('\\','/');Folder(parent);AssetDatabase.CreateFolder(parent,Path.GetFileName(p));
    }
    static float Ground(Vector3 p)=>terrain.SampleHeight(p)+terrain.transform.position.y;
    static Vector3 OnGround(Vector3 p,float lift=0){p.y=Ground(p)+lift;return p;}
    static float Smooth(float a,float b,float p)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,p));
    static float HubDistance(float x,float z)=>Mathf.Max(Mathf.Max(295-x,x-386),Mathf.Max(235-z,z-370));
    static float LakeRadius(Vector3 p,int i)
    {
        Vector2 d=new Vector2((p.x-Lakes[i].x)/Radii[i].x,(p.z-Lakes[i].z)/Radii[i].y);
        float angle=Mathf.Atan2(d.y,d.x);
        return d.magnitude*(1+.075f*Mathf.Sin(angle*3)+.025f*Mathf.Sin(angle*7+.6f));
    }
    static bool Wet(Vector3 p,float margin=0)
    { for(int i=0;i<2;i++)if(LakeRadius(p,i)<1+margin)return true;return false; }

    public static string Apply()
    {
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if(Application.isPlaying||scene.name!="Universe")throw new Exception("Universe edit mode required");
        Directory.CreateDirectory("ArtSource/WorldExpansion/QA");
        string backup="ArtSource/WorldExpansion/Universe-before.unity";if(!File.Exists(backup))File.Copy(scene.path,backup);
        Folder(Root);Folder(Root+"/Materials");Folder(Root+"/Meshes");
        terrain=UnityEngine.Object.FindFirstObjectByType<Terrain>();groundLayer=LayerMask.NameToLayer("Terrain");random=new System.Random(101026);
        var old=GameObject.Find("ExplorationWorld");if(old)Undo.DestroyObjectImmediate(old);
        root=new GameObject("ExplorationWorld").transform;Undo.RegisterCreatedObjectUndo(root.gameObject,"Expand playable world");
        Paths();TerrainShape();ImportProps();CreateLakes();Dress();Landmarks();Resources();
        RegroundExisting();Bake();
        EditorUtility.SetDirty(terrain.terrainData);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        return "Exploration world saved: two connected trail loops, two physical lakes, shoreline props, resource sites and navigation.";
    }
    static void Paths()
    {
        paths=terrain.GetComponent<AuthoredTrailNetwork>();
        if(!paths)paths=Undo.AddComponent<AuthoredTrailNetwork>(terrain.gameObject);
        // Keep the original courtyard trails; expansion routes meet its southern and side approaches.
        var hub=new[]{
            new AuthoredTrailNetwork.Trail(4.8f,P(339,250),P(338,267),P(341,281),P(339,293),P(339,310),P(339,326)),
            new AuthoredTrailNetwork.Trail(3.8f,P(338,267),P(328,269),P(321,273),P(318,282),P(327,292),P(339,296)),
            new AuthoredTrailNetwork.Trail(3.8f,P(339,266),P(346,266),P(352,270),P(355,282),P(349,291),P(339,296)),
            new AuthoredTrailNetwork.Trail(3,P(328,269),P(329,258),P(337,252))};
        var expansion=new[]{
            new AuthoredTrailNetwork.Trail(4.6f,P(339,250),P(345,239),P(365,229),P(390,243),P(416,248),P(451,251),P(477,230),P(482,201),P(468,176),P(434,164),P(400,169),P(379,190),P(378,214),P(365,229)),
            new AuthoredTrailNetwork.Trail(4.2f,P(477,230),P(501,253),P(519,285),P(521,320),P(500,344),P(466,355),P(432,342),P(410,311),P(402,279),P(390,243)),
            new AuthoredTrailNetwork.Trail(4.6f,P(329,258),P(309,247),P(282,255),P(257,279),P(238,313),P(220,346),P(201,373),P(199,407),P(215,434),P(243,439),P(268,431),P(278,407),P(272,378),P(251,355),P(238,313)),
            new AuthoredTrailNetwork.Trail(3.8f,P(268,431),P(291,449),P(318,459),P(353,459),P(382,446),P(415,421),P(444,389),P(466,355)),
            new AuthoredTrailNetwork.Trail(3.2f,P(416,248),P(422,239)),
            new AuthoredTrailNetwork.Trail(3.2f,P(243,439),P(244,431)),
            new AuthoredTrailNetwork.Trail(3.6f,P(519,285),P(537,282),P(547,291))};
        Undo.RecordObject(paths,"Connected exploration trails");paths.SetTrails(hub.Concat(expansion).ToArray());EditorUtility.SetDirty(paths);
    }
    static void TerrainShape()
    {
        var source=AssetDatabase.LoadAssetAtPath<TerrainData>(Outpost+"OutpostTerrain.asset");
        var data=AssetDatabase.LoadAssetAtPath<TerrainData>(Root+"/ExplorationTerrain.asset");
        if(!data){data=UnityEngine.Object.Instantiate(source);AssetDatabase.CreateAsset(data,Root+"/ExplorationTerrain.asset");}
        Undo.RecordObject(terrain,"Exploration terrain");terrain.terrainData=data;terrain.GetComponent<TerrainCollider>().terrainData=data;
        int res=data.heightmapResolution;var h=source.GetHeights(0,0,res,res);
        for(int z=0;z<res;z++)for(int x=0;x<res;x++)
        {
            float wx=x/(float)(res-1)*data.size.x,wz=z/(float)(res-1)*data.size.z;
            float region=Smooth(140,185,wx)*(1-Smooth(575,650,wx))*Smooth(90,130,wz)*(1-Smooth(505,575,wz));
            float hubDistance=HubDistance(wx,wz);
            float preserve=Smooth(5,32,hubDistance);
            // Complete the lake banks outside the courtyard; feathering into the old
            // lowland must not leave submerged shelves beside the authored basin.
            for(int i=0;i<2;i++)preserve=Mathf.Max(preserve,(1-Smooth(1.22f,1.8f,LakeRadius(P(wx,wz),i)))*Smooth(5,12,hubDistance));
            if(region*preserve<.001f)continue;
            float shape=1.3f+Mathf.PerlinNoise(wx*.012f+17,wz*.012f+7)*5.5f;
            // Low, rounded ridge landmarks; routes remain broad and walkable.
            shape+=18*Mathf.Exp(-((wx-540)*(wx-540)+(wz-375)*(wz-375))/2800);
            shape+=16*Mathf.Exp(-((wx-183)*(wx-183)+(wz-285)*(wz-285))/3300);
            shape+=20*Mathf.Exp(-((wx-351)*(wx-351)+(wz-505)*(wz-505))/4700);
            for(int i=0;i<2;i++)
            {
                float r=LakeRadius(P(wx,wz),i);if(r>1.8f)continue;
                float bed=Mathf.Lerp(.25f,Lakes[i].y+1.5f,Smooth(.56f,1.18f,r));
                shape=Mathf.Lerp(shape,bed,1-Smooth(1.22f,1.8f,r));
            }
            h[z,x]=Mathf.Lerp(h[z,x],shape/data.size.y,region*preserve);
        }
        data.SetHeights(0,0,h);
        // Remove the old terrain-tree instances only where the new landscape is authored.
        data.treeInstances=source.treeInstances.Where(t=>{
            float x=t.position.x*data.size.x,z=t.position.z*data.size.z;
            return !Wet(P(x,z),.22f)&&(x<175||x>585||z<120||z>505||HubDistance(x,z)<20);
        }).ToArray();
        var layers=source.terrainLayers.ToList();var trail=AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/_Project/Resources/RealmVisuals/TrailEarth.terrainlayer");
        if(!layers.Contains(trail))layers.Add(trail);data.terrainLayers=layers.ToArray();int earth=layers.IndexOf(trail);
        int aw=data.alphamapWidth,ah=data.alphamapHeight;var orig=source.GetAlphamaps(0,0,aw,ah);var alpha=new float[ah,aw,layers.Count];
        for(int z=0;z<ah;z++)for(int x=0;x<aw;x++)
        {
            float wx=(x+.5f)/aw*data.size.x,wz=(z+.5f)/ah*data.size.z;
            float edge=paths.DistanceToEdge(new Vector2(wx,wz));
            float paint=1-Smooth(-.2f,1.2f,edge+Mathf.PerlinNoise(wx*.16f,wz*.16f)*.35f);
            for(int i=0;i<2;i++){float r=LakeRadius(P(wx,wz),i);paint=Mathf.Max(paint,(1-Smooth(1,1.16f,r))*.82f);}
            for(int k=0;k<layers.Count;k++)alpha[z,x,k]=(k<orig.GetLength(2)?orig[z,x,k]:0)*(1-paint)+(k==earth?paint:0);
        }
        data.SetAlphamaps(0,0,alpha);
        terrain.Flush();Physics.SyncTransforms();
    }
    static readonly Dictionary<string,Material> materials=new Dictionary<string,Material>();
    static void ImportProps()
    {
        materials.Clear();
        foreach(var name in new[]{"Cedar","Bronze","Limestone","JadeDark"})materials[name]=AssetDatabase.LoadAssetAtPath<Material>(Outpost+"Materials/"+name+".mat");
        foreach(var pair in new[]{("Reed",new Color(.31f,.39f,.14f)),("ReedHead",new Color(.3f,.19f,.09f))})
        {
            var path=Root+"/Materials/"+pair.Item1+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,path);}
            mat.SetColor("_BaseColor",pair.Item2);mat.enableInstancing=true;materials[pair.Item1]=mat;
        }
        foreach(var name in new[]{"LakeJetty","ShoreReeds","TrailMarker","FloatingLog"})
        {
            AssetDatabase.ImportAsset(Props+name+".fbx",ImportAssetOptions.ForceSynchronousImport);
            var importer=(ModelImporter)AssetImporter.GetAtPath(Props+name+".fbx");
            if(importer.globalScale!=1){importer.globalScale=1;importer.SaveAndReimport();}
        }
    }
    static GameObject Prop(string name,Vector3 p,float yaw=0,float scale=1)
    {
        var model=AssetDatabase.LoadAssetAtPath<GameObject>(Props+name+".fbx");if(!model)throw new Exception("Missing Blender prop "+name);
        // Keep FBX's centimetre conversion and Z-up correction on the imported root.
        // Gameplay coordinates/colliders belong on an unscaled, Y-up wrapper.
        var obj=new GameObject(name);obj.transform.SetParent(root,false);
        PrefabUtility.InstantiatePrefab(model,obj.transform);
        obj.transform.SetPositionAndRotation(p,Quaternion.Euler(0,yaw,0));obj.transform.localScale=Vector3.one*scale;
        foreach(var renderer in obj.GetComponentsInChildren<Renderer>())renderer.sharedMaterials=renderer.sharedMaterials.Select(m=>materials.TryGetValue(m.name,out var mapped)?mapped:materials["Cedar"]).ToArray();
        foreach(var t in obj.GetComponentsInChildren<Transform>())t.gameObject.layer=groundLayer;
        return obj;
    }
    static void CreateLakes()
    {
        var data=terrain.terrainData;int n=data.heightmapResolution;var h=data.GetHeights(0,0,n,n);
        string texturePath=Root+"/TerrainHeights.asset";var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        if(!tex){tex=new Texture2D(n,n,TextureFormat.RFloat,false,true);AssetDatabase.CreateAsset(tex,texturePath);}
        var pixels=new Color[n*n];for(int z=0;z<n;z++)for(int x=0;x<n;x++)pixels[z*n+x]=new Color(h[z,x]*data.size.y+terrain.transform.position.y,0,0,1);
        tex.SetPixels(pixels);tex.wrapMode=TextureWrapMode.Clamp;tex.filterMode=FilterMode.Bilinear;tex.Apply();EditorUtility.SetDirty(tex);
        for(int i=0;i<2;i++)
        {
            string label=i==0?"Jade Mirror Lake":"Willow Spring";
            var matPath=Root+"/Materials/Lake"+i+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if(!material){material=new Material(Shader.Find("Cultivation/Lake Water"));AssetDatabase.CreateAsset(material,matPath);}
            material.SetTexture("_RealmHeightmap",tex);material.SetVector("_TerrainOrigin",terrain.transform.position);
            material.SetVector("_LakeBounds",new Vector4(Lakes[i].x,Lakes[i].z,Radii[i].x,Radii[i].y));
            material.SetVector("_TerrainSize",new Vector4(data.size.x,data.size.z,0,0));material.SetFloat("_WaterHeight",Lakes[i].y);EditorUtility.SetDirty(material);
            var obj=new GameObject(label);obj.transform.SetParent(root);obj.transform.position=Lakes[i];obj.layer=4;
            var volume=obj.AddComponent<WaterVolume>();volume.size=Radii[i]*2.12f;volume.shorelineVariation=.075f;volume.depth=6;
            var filter=obj.AddComponent<MeshFilter>();string meshPath=Root+"/Meshes/Lake"+i+".asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if(!mesh){mesh=new Mesh{name=label+" water grid"};AssetDatabase.CreateAsset(mesh,meshPath);}else mesh.Clear();
            var verts=new List<Vector3>();var triangles=new List<int>();const int gx=80,gz=60;
            for(int z=0;z<=gz;z++)for(int x=0;x<=gx;x++)verts.Add(new Vector3((x/(float)gx-.5f)*Radii[i].x*2.5f,0,(z/(float)gz-.5f)*Radii[i].y*2.5f));
            for(int z=0;z<gz;z++)for(int x=0;x<gx;x++){int a=z*(gx+1)+x;triangles.AddRange(new[]{a,a+gx+1,a+1,a+1,a+gx+1,a+gx+2});}
            mesh.SetVertices(verts);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);filter.sharedMesh=mesh;
            var renderer=obj.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;obj.AddComponent<LakeSurface>();
            var audio=obj.AddComponent<AudioSource>();audio.clip=WaterAudio();audio.loop=true;audio.playOnAwake=true;audio.spatialBlend=1;audio.minDistance=12;audio.maxDistance=100;audio.rolloffMode=AudioRolloffMode.Linear;
            obj.AddComponent<WaterAmbience>();
            var modifier=obj.AddComponent<NavMeshModifierVolume>();modifier.center=new Vector3(0,-3,0);modifier.size=new Vector3(Radii[i].x*2.1f,5.1f,Radii[i].y*2.1f);modifier.area=1;
            // Jetty starts on the bank and ends over the water. Only the deck collides.
            var pos=new Vector3(i==0?422:244,Lakes[i].y+.3f,i==0?235.5f:430.5f);
            pos.y=Ground(pos+Vector3.forward*4.8f)+.10f;
            var jetty=Prop("LakeJetty",pos,i==0?-8:0);var deck=jetty.AddComponent<BoxCollider>();deck.center=new Vector3(0,-.07f,0);deck.size=new Vector3(2.8f,.14f,9.6f);
            jetty.AddComponent<GroundCoverClearance>().size=new Vector2(3.5f,10.4f);
            var log=Prop("FloatingLog",new Vector3(pos.x+3,Lakes[i].y-.05f,pos.z-5),40);log.layer=4;
            foreach(var t in log.GetComponentsInChildren<Transform>())t.gameObject.layer=4;
            var col=log.AddComponent<BoxCollider>();col.size=new Vector3(2.2f,.44f,.44f);var body=log.AddComponent<Rigidbody>();body.mass=8;body.constraints=RigidbodyConstraints.FreezeRotationX|RigidbodyConstraints.FreezeRotationZ;log.AddComponent<WaterBuoyancy>();
            for(int j=0;j<75;j++)
            {
                float a=R()*Mathf.PI*2;float band=.90f+R()*.16f;
                if(Mathf.Sin(a*3)>.45f)continue;
                var p=P(Lakes[i].x+Mathf.Cos(a)*Radii[i].x*band,Lakes[i].z+Mathf.Sin(a)*Radii[i].y*band);
                if(paths.DistanceToEdge(new Vector2(p.x,p.z))<1)continue;
                Prop("ShoreReeds",OnGround(p),R()*360,.7f+R()*.65f);
            }
            Discover(label,new Vector3(pos.x,Lakes[i].y+1,pos.z+5),"Discovered "+label+". Wade in the shallows; hold Jump to rise while swimming.");
        }
    }
    static GameObject Model(string asset,Vector3 p,float yaw=0,float scale=1)
    {
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(asset);if(!prefab)throw new Exception(asset);
        var obj=(GameObject)PrefabUtility.InstantiatePrefab(prefab,root);obj.transform.SetPositionAndRotation(p,Quaternion.Euler(0,yaw,0));obj.transform.localScale*=scale;
        foreach(var t in obj.GetComponentsInChildren<Transform>())t.gameObject.layer=groundLayer;return obj;
    }
    static void Dress()
    {
        int count=0;
        for(int j=0;j<1700&&count<310;j++)
        {
            var p=P(175+R()*410,125+R()*375);if(HubDistance(p.x,p.z)<24||Wet(p,.22f)||paths.DistanceToEdge(new Vector2(p.x,p.z))<3.4f)continue;
            if(terrain.terrainData.GetSteepness(p.x/terrain.terrainData.size.x,p.z/terrain.terrainData.size.z)>32)continue;
            // Leave open meadows between small tree clusters rather than a uniform grid.
            if(Mathf.PerlinNoise(p.x*.029f,p.z*.029f)<.48f)continue;
            var obj=Model("Assets/_Project/Resources/RealmVisuals/ScholarTree"+(count%3)+".prefab",OnGround(p),R()*360,.65f+R()*.60f);
            if(obj.GetComponentsInChildren<Collider>().Length==0){var trunk=obj.AddComponent<CapsuleCollider>();trunk.center=Vector3.up*1.8f;trunk.height=3.6f;trunk.radius=.22f;}
            count++;
        }
        for(int j=0;j<70;j++)
        {
            var p=P(185+R()*380,135+R()*350);if(HubDistance(p.x,p.z)<24||Wet(p,.12f)||paths.DistanceToEdge(new Vector2(p.x,p.z))<2.5f)continue;
            var obj=Model("Assets/_Project/Resources/RealmVisuals/Outcrop"+(j%6)+".prefab",OnGround(p,-.1f),R()*360,.6f+R()*.9f);
        }
        // Marker/lantern pairs at regular intervals make both loops legible at ground level.
        foreach(var trail in paths.Trails.Skip(4).Take(4))
            for(int j=1;j<trail.points.Length;j+=2)
            {
                var p=trail.points[j];var direction=(p-trail.points[j-1]).normalized;
                p+=new Vector3(-direction.z,0,direction.x)*(trail.halfWidth+1.5f);
                Prop("TrailMarker",OnGround(p),Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg);
                Model(Outpost+"Prefabs/WayLantern.prefab",OnGround(p+new Vector3(-direction.z,0,direction.x)*1.7f),0,.85f);
            }
    }
    static void Discover(string name,Vector3 pos,string message)
    {
        var go=new GameObject(name+" discovery");go.transform.SetParent(root);go.transform.position=pos;
        var col=go.AddComponent<BoxCollider>();col.isTrigger=true;col.size=new Vector3(14,6,14);
        go.AddComponent<WorldTrigger>().Initialize("explore-"+name.ToLowerInvariant().Replace(' ','-'),message);
    }
    static void Landmarks()
    {
        foreach(var p in new[]{P(521,320),P(213,352),P(353,459)})
        {
            var shelter=Model(Outpost+"Prefabs/ScholarShelter.prefab",OnGround(p+Vector3.right*7),90,.85f);
            shelter.AddComponent<GroundCoverClearance>().size=new Vector2(8,6);
            Model(Outpost+"Prefabs/WayLantern.prefab",OnGround(p+Vector3.right*2));
        }
        foreach(var site in new[]{P(547,291),P(503,345),P(201,373)})
            for(int j=0;j<3;j++)
            {
                var p=site+new Vector3((j-1)*5,0,7+j%2*3);
                Model(Outpost+"Prefabs/Cliff"+(j%2)+".prefab",OnGround(p,-.15f),j*57,.9f+j*.25f);
            }
        Discover("Copper Ridge",OnGround(P(521,320),2),"Copper Ridge: copper and spirit stone deposits lie beyond the shelter.");
        Discover("Herbalist Grove",OnGround(P(213,352),2),"Herbalist Grove: gather spirit herbs along the willow trail.");
        Discover("Cloud Rest",OnGround(P(353,459),2),"Cloud Rest: the northern trail connects both lakes. Follow the lanterns home.");
        // Text panels use the same world-space type as the existing signs, positioned at trail junctions.
        Sign(P(345,239),"JADE MIRROR LAKE  /  COPPER RIDGE",35);
        Sign(P(304,247),"WILLOW SPRING  /  HERBALIST GROVE",-60);
        Sign(P(268,431),"CLOUD REST  /  COPPER RIDGE",45);
        Sign(P(466,355),"OUTPOST  /  CLOUD REST",-45);
    }
    static void Sign(Vector3 p,string text,float yaw)
    {
        var marker=Prop("TrailMarker",OnGround(p+Vector3.right*4),yaw);
        var go=new GameObject("Trail destination");go.transform.SetParent(marker.transform,false);go.transform.localPosition=new Vector3(0,1.65f,0);go.transform.localRotation=Quaternion.Euler(0,180,0);
        var label=go.AddComponent<TMPro.TextMeshPro>();label.text=text;label.fontSize=2;label.alignment=TMPro.TextAlignmentOptions.Center;label.color=new Color(.88f,.86f,.64f);label.rectTransform.sizeDelta=new Vector2(5,1);label.textWrappingMode=TMPro.TextWrappingModes.Normal;
    }
    static void Resources()
    {
        var hub=GameObject.Find("VerticalSliceHub").transform;var herb=hub.GetComponentsInChildren<ItemPickup>().First(p=>p.Item&&p.Item.name=="SpiritHerb");
        var herbData=herb.Item;
        var sites=new[]{P(213,352),P(393,250),P(483,196),P(278,407),P(353,459)};
        int index=0;
        foreach(var site in sites)for(int j=0;j<5;j++)
        {
            var p=site+new Vector3(-5+j*2.5f,0,j%2==0?5:-5);
            if(Wet(p,.03f))continue;
            var node=UnityEngine.Object.Instantiate(herb.gameObject,root);node.name="Exploration Spirit Herb "+index;node.transform.position=OnGround(p,.35f);
            node.GetComponent<ItemPickup>().Initialize(herbData,3,90,"universe-expansion-herb-"+index++);
        }
        int v=0;
        foreach(var spec in new[]{("DeepIronNode",P(246,305)),("DeepIronNode",P(203,363)),("DeepCopperNode",P(535,292)),("DeepCopperNode",P(507,333)),("DeepSpiritStoneNode",P(361,468)),("DeepSpiritStoneNode",P(489,345))})
        {
            var config=AssetDatabase.LoadAssetAtPath<OreVeinData>("Assets/_Project/Data/Items/OreVeins/"+spec.Item1+".asset");
            var exemplar=hub.GetComponentsInChildren<OreVein>().First(n=>n.veinData==config);
            for(int j=0;j<2;j++)
            {
                var node=UnityEngine.Object.Instantiate(exemplar.gameObject,root);node.name="Exploration "+config.veinName+" "+v;
                node.transform.position=OnGround(spec.Item2+new Vector3(j*4.5f,0,j*2),.18f);node.GetComponent<OreVein>().Initialize(config,"universe-expansion-vein-"+v++);
            }
        }
        // Encounters sit off the route so gathering has a deliberate optional risk.
        var existing=hub.GetComponentsInChildren<EnemySpawner>().First();
        foreach(var p in new[]{P(540,306),P(495,334)})
        {var spawn=UnityEngine.Object.Instantiate(existing.gameObject,root);spawn.name="Ridge patrol";spawn.transform.position=OnGround(p);}
    }
    static void RegroundExisting()
    {
        foreach(var essence in UnityEngine.Object.FindObjectsByType<SpiritEssence>(FindObjectsInactive.Include,FindObjectsSortMode.None))
        {var p=essence.transform.position;if(HubDistance(p.x,p.z)<10)continue;Undo.RecordObject(essence.transform,"Ground essence on expanded terrain");essence.transform.position=OnGround(p,.12f);}
    }
    static void Bake()
    {
        var surface=GameObject.Find("NavMeshSurface").GetComponent<NavMeshSurface>();Undo.RecordObject(surface,"Expand exploration navigation");
        surface.collectObjects=CollectObjects.Volume;surface.center=new Vector3(380,25,315)-surface.transform.position;surface.size=new Vector3(475,90,440);
        surface.layerMask=(1<<groundLayer)|1|(1<<LayerMask.NameToLayer("Interactable"));surface.useGeometry=NavMeshCollectGeometry.PhysicsColliders;
        surface.overrideVoxelSize=true;surface.voxelSize=.3f;Physics.SyncTransforms();surface.BuildNavMesh();EditorUtility.SetDirty(surface);
    }
    static AudioClip WaterAudio()
    {
        Folder(Root+"/Audio");string path=Root+"/Audio/LakeLapping.wav";
        if(!File.Exists(path))
        {
            const int rate=22050,count=rate*8;var rng=new System.Random(107);var samples=new float[count];float low=0;
            for(int j=0;j<count;j++)
            {
                float t=j/(float)rate;low=Mathf.Lerp(low,(float)rng.NextDouble()*2-1,.16f);
                float lap=.36f+.24f*Mathf.Sin(t*Mathf.PI*.75f)+.1f*Mathf.Sin(t*Mathf.PI*1.5f+.7f);
                samples[j]=low*lap*.35f;
            }
            // Crossfade loop ends to avoid a seam click in the shoreline ambience.
            for(int j=0;j<rate/4;j++)samples[j]=Mathf.Lerp(samples[count-rate/4+j],samples[j],j/(float)(rate/4));
            using(var stream=new MemoryStream())using(var writer=new BinaryWriter(stream))
            {
                writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));writer.Write(36+count*2);writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                writer.Write(16);writer.Write((short)1);writer.Write((short)1);writer.Write(rate);writer.Write(rate*2);writer.Write((short)2);writer.Write((short)16);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));writer.Write(count*2);
                foreach(var sample in samples)writer.Write((short)Mathf.Clamp(sample*32767,-32768,32767));
                File.WriteAllBytes(path,stream.ToArray());
            }
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        }
        return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }
}
