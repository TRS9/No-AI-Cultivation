using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using CultivationGame.Data;
using CultivationGame.Core;
using CultivationGame.Systems;
using System.Collections.Generic;

public static class RealmArtSetup
{
    const string Root="Assets/_Project/Resources/RealmVisuals";
    static void Folder(string path)
    {
        if(AssetDatabase.IsValidFolder(path)) return;
        string parent=Path.GetDirectoryName(path).Replace('\\','/'); Folder(parent);
        AssetDatabase.CreateFolder(parent,Path.GetFileName(path));
    }
    static float TileNoise(float x,float y,float frequency,float offset)
    {
        float u=x*frequency,v=y*frequency;
        return Mathf.Lerp(Mathf.Lerp(Mathf.PerlinNoise(u+offset,v+offset),Mathf.PerlinNoise(u-frequency+offset,v+offset),x),
            Mathf.Lerp(Mathf.PerlinNoise(u+offset,v-frequency+offset),Mathf.PerlinNoise(u-frequency+offset,v-frequency+offset),x),y);
    }
    static TerrainLayer Layer(string name,Color color,float tileSize)
    {
        string texPath=Root+"/"+name+".asset";
        var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        bool newTex=tex==null;
        if(newTex) tex=new Texture2D(256,256,TextureFormat.RGBA32,true,false);
        var pixels=new Color[256*256];
        for(int z=0;z<256;z++)for(int x=0;x<256;x++)
        {
            float u=x/256f,v=z/256f;
            float large=TileNoise(u,v,4f,17f),medium=TileNoise(u,v,19f,39f),fine=TileNoise(u,v,83f,71f);
            float value=.76f+large*.3f+medium*.18f+fine*.11f;
            // URP terrain reads diffuse alpha as smoothness, overriding the layer slider.
            pixels[z*256+x]=new Color(color.r*value,color.g*value,color.b*value,.06f);
        }
        tex.name=name; tex.wrapMode=TextureWrapMode.Repeat; tex.filterMode=FilterMode.Trilinear; tex.anisoLevel=8;
        tex.SetPixels(pixels); tex.Apply();
        if(newTex) AssetDatabase.CreateAsset(tex,texPath); else EditorUtility.SetDirty(tex);
        string layerPath=Root+"/"+name+".terrainlayer";
        var layer=AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
        if(layer==null) {layer=new TerrainLayer();AssetDatabase.CreateAsset(layer,layerPath);}
        layer.diffuseTexture=tex;layer.tileSize=Vector2.one*(tileSize*.45f);layer.smoothness=.05f;layer.metallic=0;
        EditorUtility.SetDirty(layer); return layer;
    }
    static Material Material(string name,string shader)
    {
        var found=Shader.Find(shader); if(found==null || ShaderUtil.ShaderHasError(found)) throw new Exception("Shader unavailable: "+shader);
        string path=Root+"/"+name+".mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(mat==null) { mat=new Material(found); AssetDatabase.CreateAsset(mat,path); }
        mat.shader=found;EditorUtility.SetDirty(mat);return mat;
    }
    public static string Build()
    {
        if(Application.isPlaying) throw new Exception("Edit mode required");
        Folder(Root);
        var rock=Layer("WeatheredSlate",new Color(.39f,.43f,.43f),32);
        var trail=Layer("TrailEarth",new Color(.40f,.34f,.25f),22);
        var water=Material("JadeWater","Cultivation/Style/RealmWater");
        var sky=Material("RealmSky","Cultivation/Realm Sky");
        var stone=Material("Waystone","Universal Render Pipeline/Lit");
        stone.SetColor("_BaseColor",new Color(.23f,.30f,.29f));stone.SetFloat("_Smoothness",.12f);
        foreach(var guid in AssetDatabase.FindAssets("t:MinorRealmConfig"))
        {
            var c=AssetDatabase.LoadAssetAtPath<MinorRealmConfig>(AssetDatabase.GUIDToAssetPath(guid));
            Color baseColor=new Color(.30f,.39f,.20f);
            switch(c.biome)
            {
                case BiomeType.BarrenWastes:baseColor=new Color(.49f,.40f,.28f);break;
                case BiomeType.StoneMountain:baseColor=new Color(.43f,.47f,.43f);break;
                case BiomeType.SpiritForest:baseColor=new Color(.24f,.35f,.24f);break;
                case BiomeType.CelestialPeak:baseColor=new Color(.53f,.58f,.56f);break;
            }
            var ground=Layer(c.biome+"Ground",baseColor,38);
            if(c.terrainLayers==null || c.terrainLayers.Length==0) c.terrainLayers=new[]{ground};
            else c.terrainLayers[0]=ground;
            c.cliffTerrainLayer=rock;c.trailTerrainLayer=trail;c.waterMaterial=water;c.skyboxMaterial=sky;
            c.fogColor=new Color(.64f,.71f,.68f);
            c.fogDensity=.0018f;
            c.slopeTextureThreshold=25f;c.slopeBlendRange=18f;
            c.multiBiome.blendRadius=Mathf.Max(c.multiBiome.blendRadius,28);
            // Spread shoreline cuts over a hillside, rather than drilling tiny deep pits.
            c.water.lakeDepth=Mathf.Min(c.water.lakeDepth,.065f);
            c.water.lakeRadius=Mathf.Max(c.water.lakeRadius,.105f);
            EditorUtility.SetDirty(c);
        }
        AssetDatabase.SaveAssets();
        return "Created terrain palettes, water and sky materials; configured five realm biomes.";
    }
    public static string BuildGate()
    {
        if(Application.isPlaying) throw new Exception("Edit mode required");
        Folder(Root);
        var stone=Material("Waystone","Universal Render Pipeline/Lit");
        var gold=Material("GateBronze","Universal Render Pipeline/Lit");
        gold.SetColor("_BaseColor",new Color(.57f,.39f,.14f));gold.SetFloat("_Metallic",.5f);gold.SetFloat("_Smoothness",.3f);
        var glow=Material("GateMist","Cultivation/Style/RealmPortal");
        var root=new GameObject("Return Gate");
        GameObject Part(string name,Vector3 p,Vector3 scale,Material mat)
        {
            var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=name;o.transform.SetParent(root.transform);
            o.transform.localPosition=p;o.transform.localScale=scale;o.GetComponent<Renderer>().sharedMaterial=mat;return o;
        }
        try
        {
            for(int side=-1;side<=1;side+=2)
            {
                Part("Stone pillar",new Vector3(side*1.65f,1.5f,0),new Vector3(.65f,3f,.85f),stone);
                Part("Footing",new Vector3(side*1.65f,.2f,0),new Vector3(1f,.4f,1.1f),stone);
                Part("Bronze collar",new Vector3(side*1.65f,2.7f,0),new Vector3(.72f,.18f,.92f),gold);
            }
            for(int i=0;i<=12;i++)
            {
                float angle=i*Mathf.PI/12;
                var block=Part("Arch stone",new Vector3(Mathf.Cos(angle)*1.65f,3f+Mathf.Sin(angle)*1.65f,0),new Vector3(.51f,.62f,.85f),i==6?gold:stone);
                block.transform.localRotation=Quaternion.Euler(0,0,angle*Mathf.Rad2Deg+90f);
            }
            var mist=GameObject.CreatePrimitive(PrimitiveType.Quad);mist.name="Jade veil";mist.transform.SetParent(root.transform);
            mist.transform.localPosition=new Vector3(0,2.05f,0);mist.transform.localScale=new Vector3(2.9f,4.1f,1);
            UnityEngine.Object.DestroyImmediate(mist.GetComponent<Collider>());mist.GetComponent<Renderer>().sharedMaterial=glow;
            root.AddComponent<Portal>().SetAsExitPortal();
            var trigger=root.AddComponent<BoxCollider>();trigger.isTrigger=true;trigger.center=new Vector3(0,2,0);trigger.size=new Vector3(3,4,1.1f);
            int layer=LayerMask.NameToLayer("Interactable");foreach(var t in root.GetComponentsInChildren<Transform>())t.gameObject.layer=layer;
            PrefabUtility.SaveAsPrefabAsset(root,Root+"/ReturnGate.prefab");AssetDatabase.SaveAssets();
        }
        finally {UnityEngine.Object.DestroyImmediate(root);}
        return "Built a 4m wide stone arch with bronze trim and animated jade veil.";
    }
    public static string BuildOutcrops()
    {
        if(Application.isPlaying)throw new Exception("Edit mode required");
        Folder(Root);
        var stone=Material("OutcropSlate","Universal Render Pipeline/Lit");
        stone.SetColor("_BaseColor",new Color(.39f,.43f,.42f));stone.SetFloat("_Smoothness",.06f);
        var moss=Material("OutcropLichen","Universal Render Pipeline/Lit");
        moss.SetColor("_BaseColor",new Color(.37f,.42f,.28f));moss.SetFloat("_Smoothness",.03f);
        var prefabs=new GameObject[6];
        for(int variant=0;variant<6;variant++)
        {
            var vertices=new List<Vector3>();var rockTriangles=new List<int>();var mossTriangles=new List<int>();
            Vector3 Point(int ring,int side)
            {
                float phi=ring*Mathf.PI/6,angle=side*Mathf.PI*2/10;
                var unit=new Vector3(Mathf.Sin(phi)*Mathf.Cos(angle),Mathf.Cos(phi),Mathf.Sin(phi)*Mathf.Sin(angle));
                float noise=.78f+Mathf.PerlinNoise(unit.x*2+variant*19+11,unit.z*2+unit.y+19)*.4f;
                float width=1.2f+variant*.55f,height=1.05f+variant*.42f;
                return Vector3.Scale(unit*noise,new Vector3(width,height,width*.8f))+Vector3.up*(height*.72f);
            }
            void Triangle(Vector3 a,Vector3 b,Vector3 c)
            {
                var normal=Vector3.Cross(b-a,c-a);if(normal.sqrMagnitude<.000001f)return;
                int start=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);
                var list=normal.normalized.y>.65f?mossTriangles:rockTriangles;
                list.Add(start);list.Add(start+1);list.Add(start+2);
            }
            for(int ring=0;ring<6;ring++)for(int side=0;side<10;side++)
            {
                var a=Point(ring,side);var b=Point(ring,side+1);var c=Point(ring+1,side);var d=Point(ring+1,side+1);
                Triangle(a,b,c);Triangle(b,d,c);
            }
            string meshPath=Root+"/Outcrop"+variant+".asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if(mesh==null){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,meshPath);}else mesh.Clear();
            mesh.name="Weathered Outcrop "+variant;mesh.SetVertices(vertices);mesh.subMeshCount=2;
            mesh.SetTriangles(rockTriangles,0);mesh.SetTriangles(mossTriangles,1);mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
            var root=new GameObject(mesh.name);
            try
            {
                root.AddComponent<MeshFilter>().sharedMesh=mesh;
                root.AddComponent<MeshRenderer>().sharedMaterials=new[]{stone,moss};
                root.AddComponent<MeshCollider>().sharedMesh=mesh;
                prefabs[variant]=PrefabUtility.SaveAsPrefabAsset(root,Root+"/Outcrop"+variant+".prefab");
            }
            finally{UnityEngine.Object.DestroyImmediate(root);}
        }
        foreach(var guid in AssetDatabase.FindAssets("t:MinorRealmConfig"))
        {
            var c=AssetDatabase.LoadAssetAtPath<MinorRealmConfig>(AssetDatabase.GUIDToAssetPath(guid));
            if(c.biome!=BiomeType.StoneMountain)continue;
            c.decorationPrefabs=prefabs;c.decorationCount=170;c.minDecorSpacing=4;
            EditorUtility.SetDirty(c);
        }
        AssetDatabase.SaveAssets();return "Created six faceted slate and lichen outcrops and assigned them to Stone Mountain.";
    }
}
