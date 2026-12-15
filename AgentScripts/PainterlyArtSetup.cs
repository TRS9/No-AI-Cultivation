using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using CultivationGame.Data;
using CultivationGame.Core;

public static class PainterlyArtSetup
{
 const string Root="Assets/_Project/Resources/RealmVisuals/";
 static Material Mat(string name,Color color,float wrap=.35f)
 {
  var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Shaders/Style/LandscapeSurface.shadergraph");
  if(!shader || ShaderUtil.ShaderHasError(shader))throw new Exception("Painterly shader failed");
  var m=AssetDatabase.LoadAssetAtPath<Material>(Root+name+".mat");
  if(!m){m=new Material(shader);AssetDatabase.CreateAsset(m,Root+name+".mat");}
  m.shader=shader;m.SetColor("_BaseColor",color);EditorUtility.SetDirty(m);return m;
 }
 static Mesh SaveMesh(string name,List<Vector3> v,List<int> tris,List<Color> colors=null,List<Vector3> normals=null)
 {
  string path=Root+name+".asset";
  var m=AssetDatabase.LoadAssetAtPath<Mesh>(path);
  if(!m){m=new Mesh();AssetDatabase.CreateAsset(m,path);}else m.Clear();
  m.name=name;m.SetVertices(v);m.SetTriangles(tris,0);if(colors!=null)m.SetColors(colors);
  if(normals!=null)m.SetNormals(normals);else m.RecalculateNormals();
  m.RecalculateBounds();EditorUtility.SetDirty(m);return m;
 }
 public static string Build()
 {
  if(Application.isPlaying)throw new Exception("Edit mode required");
  var meadow=AssetDatabase.LoadAssetAtPath<Material>(Root+"Meadow.mat");
  if(!meadow){meadow=new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Shaders/Style/MeadowWind.shadergraph"));AssetDatabase.CreateAsset(meadow,Root+"Meadow.mat");}
  if(ShaderUtil.ShaderHasError(meadow.shader))throw new Exception("Meadow shader failed");
  var sky=AssetDatabase.LoadAssetAtPath<Material>(Root+"RealmSky.mat");
  sky.SetColor("_Zenith",new Color(.15f,.46f,.78f));sky.SetColor("_Horizon",new Color(.72f,.85f,.90f));EditorUtility.SetDirty(sky);
  foreach(var guid in AssetDatabase.FindAssets("t:MinorRealmConfig"))
  {
   var c=AssetDatabase.LoadAssetAtPath<MinorRealmConfig>(AssetDatabase.GUIDToAssetPath(guid));
   c.fogColor=new Color(.68f,.81f,.88f);c.fogDensity=.0015f;EditorUtility.SetDirty(c);
  }
  // Update only project-owned generated textures, preserving TerrainLayer references.
  foreach(string name in new[]{"PlainsGround","SpiritForestGround","StoneMountainGround","CelestialPeakGround","BarrenWastesGround","TrailEarth","WeatheredSlate"})
  {
   var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(Root+name+".asset");if(!tex)continue;
   Color low=new Color(.23f,.39f,.10f),high=new Color(.43f,.54f,.20f);
   if(name=="SpiritForestGround"){low=new Color(.16f,.32f,.14f);high=new Color(.32f,.47f,.18f);}
   if(name=="StoneMountainGround"){low=new Color(.27f,.40f,.18f);high=new Color(.45f,.53f,.29f);}
   if(name=="CelestialPeakGround"){low=new Color(.42f,.52f,.36f);high=new Color(.62f,.69f,.49f);}
   if(name=="BarrenWastesGround" || name=="TrailEarth"){low=new Color(.43f,.35f,.22f);high=new Color(.64f,.55f,.36f);}
   if(name=="WeatheredSlate"){low=new Color(.32f,.40f,.43f);high=new Color(.56f,.62f,.62f);}
   var pixels=new Color[tex.width*tex.height];
   float Noise(float x,float y,float f,float offset) => Mathf.Lerp(Mathf.Lerp(Mathf.PerlinNoise(x*f+offset,y*f+offset),Mathf.PerlinNoise((x-1)*f+offset,y*f+offset),x),Mathf.Lerp(Mathf.PerlinNoise(x*f+offset,(y-1)*f+offset),Mathf.PerlinNoise((x-1)*f+offset,(y-1)*f+offset),x),y);
   for(int z=0;z<tex.height;z++)for(int x=0;x<tex.width;x++)
   {
    float u=x/(float)tex.width,v=z/(float)tex.height;
    float n=Noise(u,v,5,11)*.7f+Noise(u,v,23,47)*.3f;
    var col=Color.Lerp(low,high,Mathf.SmoothStep(0,1,n));col.a=.025f;pixels[z*tex.width+x]=col;
   }
   tex.SetPixels(pixels);tex.Apply();EditorUtility.SetDirty(tex);
  }
  var palette=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Characters/PrisonAlchemist/Materials/AlchemistPalette.mat");
  if(palette){var map=palette.GetTexture("_BaseMap");palette.shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Shaders/Style/CharacterSurface.shadergraph");palette.SetTexture("_BaseMap",map);palette.SetColor("_BaseColor",Color.white);EditorUtility.SetDirty(palette);}
  foreach(string name in new[]{"Waystone","OutcropSlate","OutcropLichen"})
  {var m=Mat(name,new Color(.48f,.57f,.60f));m.SetFloat("_Moss",.8f);}
  AssetDatabase.SaveAssets();return "Painterly materials, sky, ground palettes and character shading ready.";
 }
 public static string Rocks()
 {
  if(Application.isPlaying)throw new Exception("Edit mode required");
  var mat=Mat("OutcropSlate",new Color(.48f,.57f,.60f));mat.SetFloat("_Moss",.85f);
  for(int variant=0;variant<6;variant++)
  {
   var verts=new List<Vector3>();var triangles=new List<int>();
   const int rings=20,sides=32;
   float width=1.2f+variant*.55f,height=1.05f+variant*.42f;
   for(int ring=0;ring<=rings;ring++)for(int side=0;side<=sides;side++)
   {
    float phi=ring*Mathf.PI/rings,a=side*Mathf.PI*2/sides;
    var u=new Vector3(Mathf.Sin(phi)*Mathf.Cos(a),Mathf.Cos(phi),Mathf.Sin(phi)*Mathf.Sin(a));
    float n=.83f+Mathf.PerlinNoise(u.x*1.7f+variant*19+11,u.z*1.7f+u.y*.6f+19)*.34f;
    float ledge=Mathf.Sin(u.y*5+variant)*.065f;
    var p=Vector3.Scale(u*n,new Vector3(width,height,width*.8f));
    p.x+=ledge*width;p.y+=height*.70f;verts.Add(p);
    if(ring==rings || side==sides)continue;
    int k=ring*(sides+1)+side;
    triangles.AddRange(new[]{k,k+1,k+sides+1,k+1,k+sides+2,k+sides+1});
   }
   var mesh=SaveMesh("Outcrop"+variant,verts,triangles);
   // Seam normals agree at longitude wrap, removing the lighting seam.
   var normals=mesh.normals;
   for(int ring=0;ring<=rings;ring++){int a=ring*(sides+1),b=a+sides;var n=(normals[a]+normals[b]).normalized;normals[a]=normals[b]=n;}
   mesh.normals=normals;
   var path=Root+"Outcrop"+variant+".prefab";var go=PrefabUtility.LoadPrefabContents(path);
   try {go.GetComponent<MeshFilter>().sharedMesh=mesh;go.GetComponent<MeshRenderer>().sharedMaterials=new[]{mat};go.GetComponent<MeshCollider>().sharedMesh=mesh;PrefabUtility.SaveAsPrefabAsset(go,path);}
   finally{PrefabUtility.UnloadPrefabContents(go);}
  }
  AssetDatabase.SaveAssets();return "Six smooth weathered outcrops rebuilt with continuous moss shading.";
 }
 static void Tube(List<Vector3> v,List<int> t,Vector3 from,Vector3 to,float radius)
 {
  int start=v.Count;var axis=(to-from).normalized;var cross=Vector3.Cross(axis,Vector3.forward).normalized;
  if(cross.sqrMagnitude<.1f)cross=Vector3.right;var other=Vector3.Cross(axis,cross);
  const int rings=7,sides=9;
  for(int r=0;r<=rings;r++)
  {
   float q=r/(float)rings;var center=Vector3.Lerp(from,to,q)+cross*Mathf.Sin(q*Mathf.PI)*radius*.8f;
   for(int j=0;j<sides;j++)
   {float a=j*Mathf.PI*2/sides;v.Add(center+(cross*Mathf.Cos(a)+other*Mathf.Sin(a))*radius*Mathf.Lerp(1,.18f,q));
    if(r==rings)continue;int k=start+r*sides+j,b=start+r*sides+(j+1)%sides;t.AddRange(new[]{k,b,k+sides,b,b+sides,k+sides});}
  }
 }
 static Mesh Leaves(int variant,bool far)
 {
  var rng=new System.Random(2201+variant);float R()=>(float)rng.NextDouble();
  var v=new List<Vector3>();var t=new List<int>();var colors=new List<Color>();var normals=new List<Vector3>();
  for(int clump=0;clump<14;clump++)
  {
   float a=clump*2.39996f+variant;float radius=clump<10?2.1f:1f;
   var center=new Vector3(Mathf.Cos(a)*radius,4.3f+clump*.20f,Mathf.Sin(a)*radius);
   for(int leaf=0;leaf<(far?40:110);leaf++)
   {
    float angle=R()*Mathf.PI*2,y=R()*2-1,r=Mathf.Sqrt(1-y*y);
    var normal=new Vector3(Mathf.Cos(angle)*r,y,Mathf.Sin(angle)*r);
    var p=center+Vector3.Scale(normal,new Vector3(1.50f,.92f,1.35f))*Mathf.Pow(R(),.28f);
    var axis=new Vector3(Mathf.Cos(a+angle),.12f+R()*.45f,Mathf.Sin(a+angle)).normalized*(far?.55f:.38f)*(1+R()*.6f);
    var side=Vector3.Cross(axis.normalized,Vector3.up)*axis.magnitude*.52f;
    var col=Color.Lerp(new Color(.065f,.19f,.025f),new Color(.21f,.39f,.06f),Mathf.Clamp01((p.y-3)/5+R()*.22f));
    col.a=.4f+R()*.6f;
    int k=v.Count;
    foreach(var point in new[]{p-axis,p-axis*.25f-side,p+axis*.45f-side*.7f,p+axis,p+axis*.45f+side*.7f,p-axis*.25f+side})
    {v.Add(point);colors.Add(col);normals.Add((normal*.35f+Vector3.up).normalized);}
    t.AddRange(new[]{k,k+2,k+1,k,k+3,k+2,k,k+4,k+3,k,k+5,k+4});
   }
  }
  return SaveMesh("ScholarTree"+variant+(far?"CanopyFar":"Canopy"),v,t,colors,normals);
 }
 public static string Trees()
 {
  if(Application.isPlaying)throw new Exception("Edit mode required");
  var bark=Mat("ScholarBark",new Color(.40f,.30f,.21f));
  var leaves=Mat("ScholarLeaves",Color.white,.75f);leaves.SetFloat("_VertexColor",1);leaves.SetFloat("_Wind",.16f);
  var trees=new GameObject[3];
  for(int variant=0;variant<3;variant++)
  {
   var v=new List<Vector3>();var t=new List<int>();
   Tube(v,t,Vector3.zero,new Vector3(.25f,6.5f,.12f),.38f);
   for(int j=0;j<11;j++){float a=j*2.39996f+variant;Tube(v,t,new Vector3(0,2+j*.25f,0),new Vector3(Mathf.Cos(a)*2.1f,4.3f+j*.2f,Mathf.Sin(a)*2.1f),.15f-j*.007f);}
   var wood=SaveMesh("ScholarTree"+variant+"Trunk",v,t);
   var root=new GameObject("Scholar Tree "+variant);
   try
   {
    Renderer Part(string name,Mesh mesh,Material material){var g=new GameObject(name);g.transform.SetParent(root.transform,false);g.AddComponent<MeshFilter>().sharedMesh=mesh;var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=material;return r;}
    var trunk=Part("Curved trunk",wood,bark);var canopy=Part("Wind canopy",Leaves(variant,false),leaves);var far=Part("Distant canopy",Leaves(variant,true),leaves);
    var lod=root.AddComponent<LODGroup>();lod.SetLODs(new[]{new LOD(.13f,new[]{trunk,canopy}),new LOD(.012f,new[]{trunk,far})});lod.RecalculateBounds();
    var col=root.AddComponent<CapsuleCollider>();col.radius=.4f;col.height=5.5f;col.center=Vector3.up*2.65f;
    trees[variant]=PrefabUtility.SaveAsPrefabAsset(root,Root+"ScholarTree"+variant+".prefab");
   }
   finally{UnityEngine.Object.DestroyImmediate(root);}
  }
  foreach(var guid in AssetDatabase.FindAssets("t:MinorRealmConfig"))
  {
   var c=AssetDatabase.LoadAssetAtPath<MinorRealmConfig>(AssetDatabase.GUIDToAssetPath(guid));
   if(c.biome!=BiomeType.Plains && c.biome!=BiomeType.SpiritForest)continue;
   c.decorationPrefabs=trees;c.decorationGroups=Array.Empty<DecorationGroup>();
   c.decorationCount=c.biome==BiomeType.SpiritForest?270:130;c.minDecorSpacing=6.5f;EditorUtility.SetDirty(c);
  }
  AssetDatabase.SaveAssets();return "Three branching broadleaf trees with layered wind foliage and two LODs.";
 }
 public static string Hub()
 {
  if(Application.isPlaying)throw new Exception("Edit mode required");
  var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
  if(scene.name!="Universe")throw new Exception("Open Universe first");
  var terrain=UnityEngine.Object.FindFirstObjectByType<Terrain>();
  // Keep authored terrain geometry, splats, buildings and all gameplay objects intact.
  terrain.terrainData.terrainLayers=new[]{AssetDatabase.LoadAssetAtPath<TerrainLayer>(Root+"PlainsGround.terrainlayer")};
  terrain.detailObjectDensity=0;EditorUtility.SetDirty(terrain.terrainData);
  RenderSettings.skybox=AssetDatabase.LoadAssetAtPath<Material>(Root+"RealmSky.mat");
  RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogColor=new Color(.68f,.81f,.88f);RenderSettings.fogDensity=.0015f;
  RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.56f,.70f,.87f);RenderSettings.ambientEquatorColor=new Color(.46f,.57f,.61f);RenderSettings.ambientGroundColor=new Color(.29f,.34f,.29f);
  foreach(var light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))if(light.type==LightType.Directional){light.color=new Color(1,.94f,.82f);light.intensity=1.35f;light.transform.rotation=Quaternion.Euler(48,-32,0);light.shadows=LightShadows.Soft;RenderSettings.sun=light;}
  // Project-owned stone/wood props share the same soft lighting as the landscape.
  foreach(var guid in AssetDatabase.FindAssets("t:Material",new[]{"Assets/_Project/Materials/Slice"}))
  {
   var m=AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
   if(!m.name.Contains("Stone") && !m.name.Contains("Wood"))continue;
   var color=m.GetColor("_BaseColor");m.shader=Shader.Find("Universal Render Pipeline/Lit");m.SetColor("_BaseColor",color);EditorUtility.SetDirty(m);
  }
  EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
  return "Universe lighting, sky, terrain and authored stone/wood materials updated.";
 }
}
