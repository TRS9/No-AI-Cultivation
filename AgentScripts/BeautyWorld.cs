using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Unity.AI.Navigation;
using CultivationGame.Core;
using CultivationGame.Systems;

public static class BeautyWorld
{
 const string Root="Assets/_Project/World/Beauty";
 const string Models="Assets/_Project/Models/GraphicsBeauty/";
 const string Graphs="Assets/_Project/Shaders/Beauty/";
 static Terrain terrain;static Transform root;static AuthoredTrailNetwork trails;
 static System.Random random;static float R()=>(float)random.NextDouble();
 static readonly Dictionary<string,Material> materials=new Dictionary<string,Material>();
 static void Folder(string p){if(AssetDatabase.IsValidFolder(p))return;Folder(Path.GetDirectoryName(p).Replace('\\','/'));AssetDatabase.CreateFolder(Path.GetDirectoryName(p).Replace('\\','/'),Path.GetFileName(p));}
 static Material Mat(string name,string graph,Color color)
 {
  var path=Root+"/Materials/"+name+".mat";var shader=AssetDatabase.LoadAssetAtPath<Shader>(Graphs+graph+".shadergraph");if(!shader||ShaderUtil.ShaderHasError(shader))throw new Exception("Shader unavailable: "+graph);
  var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(!m){m=new Material(shader);AssetDatabase.CreateAsset(m,path);}else m.shader=shader;
  m.SetColor("_BaseColor",color);m.enableInstancing=true;EditorUtility.SetDirty(m);materials[name]=m;return m;
 }
 static Vector3 Ground(float x,float z)=>new Vector3(x,terrain.SampleHeight(new Vector3(x,0,z))+terrain.transform.position.y,z);
 static GameObject Prop(string name,Vector3 p,float yaw,float scale=1)
 {
  var wrapper=new GameObject(name);wrapper.transform.SetParent(root,false);wrapper.transform.SetPositionAndRotation(p,Quaternion.Euler(0,yaw,0));wrapper.transform.localScale=Vector3.one*scale;
  var asset=AssetDatabase.LoadAssetAtPath<GameObject>(Models+name+".fbx");if(!asset)throw new Exception("Missing Blender asset "+name);
  PrefabUtility.InstantiatePrefab(asset,wrapper.transform);
  Remap(wrapper);
  foreach(var t in wrapper.GetComponentsInChildren<Transform>())t.gameObject.layer=LayerMask.NameToLayer("Terrain");
  var renderers=wrapper.GetComponentsInChildren<Renderer>();
  if(name=="HeroWillow")
  {
   var far=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Models+"HeroWillow_LOD1.fbx"),wrapper.transform);Remap(far);
   var lod=wrapper.AddComponent<LODGroup>();lod.SetLODs(new[]{new LOD(.075f,renderers),new LOD(.008f,far.GetComponentsInChildren<Renderer>())});lod.RecalculateBounds();
   var trunk=wrapper.AddComponent<CapsuleCollider>();trunk.center=new Vector3(.1f,2.2f,0);trunk.height=4.5f;trunk.radius=.27f;
  }
  else if(name=="FernCluster"||name=="Wildflowers")
  {var lod=wrapper.AddComponent<LODGroup>();lod.SetLODs(new[]{new LOD(.012f,renderers)});lod.RecalculateBounds();foreach(var r in renderers)r.shadowCastingMode=ShadowCastingMode.Off;}
  return wrapper;
 }
 static void Remap(GameObject obj)
 {
  foreach(var renderer in obj.GetComponentsInChildren<Renderer>())renderer.sharedMaterials=renderer.sharedMaterials.Select(m=>{
   string key=m.name.Replace("Beauty_","").Split('.')[0];return materials.TryGetValue(key,out var mapped)?mapped:materials["WeatheredStone"];
  }).ToArray();
 }
 static void Materials()
 {
  materials.Clear();
  var colors=new Dictionary<string,Color>{
   {"WillowBark",new Color(.24f,.17f,.12f)},{"WillowLeaves",new Color(.26f,.46f,.22f)},{"LeafTips",new Color(.40f,.56f,.27f)},
   {"FernJade",new Color(.20f,.40f,.28f)},{"FlowerStem",new Color(.20f,.36f,.20f)},{"PetalIvory",new Color(.93f,.85f,.61f)},
   {"PetalLilac",new Color(.61f,.43f,.70f)},{"PollenGold",new Color(.86f,.59f,.16f)},{"PadJade",new Color(.18f,.40f,.27f)},{"LotusPink",new Color(.91f,.60f,.65f)}
  };
  foreach(var pair in colors)
  {var m=Mat(pair.Key,"LivingFoliage",pair.Value);m.SetFloat("_Wind",pair.Key=="WillowBark"?0:pair.Key=="PadJade"||pair.Key=="LotusPink"?.015f:.06f);m.SetFloat("_Transmission",pair.Key.Contains("Petal")?.09f:.045f);}
  Mat("WeatheredStone","WeatheredStone",new Color(.42f,.46f,.45f)).SetFloat("_Moss",.28f);
  Mat("StoneMoss","WeatheredStone",new Color(.38f,.43f,.27f)).SetFloat("_Moss",.60f);
  foreach(var name in new[]{"Cedar","Limestone","JadeDark"})
  {
   var m=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/World/JadeOutpost/Materials/"+name+".mat");if(!m)continue;
   var color=m.GetColor("_BaseColor");m.shader=AssetDatabase.LoadAssetAtPath<Shader>(Graphs+"WeatheredStone.shadergraph");m.SetColor("_BaseColor",color);m.SetFloat("_Moss",0);m.SetFloat("_Grain",name=="Cedar"?.012f:.025f);EditorUtility.SetDirty(m);
  }
  var leaves=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Resources/RealmVisuals/ScholarLeaves.mat");
  // Preserve the generated tree vertex tint; avoid imposing one flat green on every canopy.
  if(leaves){leaves.SetFloat("_Wind",.045f);leaves.SetFloat("_Smoothness",.18f);EditorUtility.SetDirty(leaves);}
  var meadow=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Resources/RealmVisuals/Meadow.mat");if(meadow){meadow.SetFloat("_Translucency",.11f);meadow.SetFloat("_Wind",.18f);EditorUtility.SetDirty(meadow);}
  Characters();
  foreach(var lake in UnityEngine.Object.FindObjectsByType<LakeSurface>(FindObjectsSortMode.None))
  {
   var m=lake.GetComponent<Renderer>().sharedMaterial;m.shader=AssetDatabase.LoadAssetAtPath<Shader>(Graphs+"JadeLake.shadergraph");m.SetFloat("_NormalStrength",1.4f);m.SetFloat("_WaveStrength",.025f);m.SetFloat("_Smoothness",.86f);
   m.SetColor("_ShallowColor",new Color(.17f,.43f,.36f));m.SetColor("_DeepColor",new Color(.035f,.17f,.20f));m.SetColor("_SkyTint",new Color(.035f,.055f,.075f));EditorUtility.SetDirty(m);
   var mesh=lake.GetComponent<MeshFilter>().sharedMesh;var verts=mesh.vertices;var uv=verts.Select(v=>new Vector2(v.x*.02f+.5f,v.z*.02f+.5f)).ToArray();mesh.uv=uv;mesh.RecalculateTangents();EditorUtility.SetDirty(mesh);
  }
 }
 public static string Characters()
 {
  foreach(var name in new[]{"Player","Guard","Caster","Elder"})
  {
   var mat=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Characters/StyleCast/"+name+".mat");var texture=mat.GetTexture("_BaseMap");mat.shader=AssetDatabase.LoadAssetAtPath<Shader>(Graphs+"AnimeCharacter.shadergraph");mat.SetTexture("_BaseMap",texture);mat.SetColor("_BaseColor",Color.white);mat.SetFloat("_RimStrength",.028f);mat.SetFloat("_SkinFill",.32f);mat.SetFloat("_ClothFill",.14f);mat.SetFloat("_Smoothness",mat.GetTexture("_SurfaceMap")?1:.20f);mat.SetColor("_EmissionColor",Color.black);EditorUtility.SetDirty(mat);
  }
  AssetDatabase.SaveAssets();return "Anime character materials refreshed.";
 }
 static T Override<T>(VolumeProfile profile)where T:VolumeComponent=>profile.TryGet<T>(out var component)?component:profile.Add<T>(true);
 static void Lighting()
 {
  foreach(var sun in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))if(sun.type==LightType.Directional)
  {Undo.RecordObject(sun,"Anime daylight");Undo.RecordObject(sun.transform,"Daylight composition");sun.transform.rotation=Quaternion.Euler(38,-32,0);sun.color=new Color(1,.96f,.88f);sun.intensity=1.42f;sun.shadowStrength=.83f;sun.shadows=LightShadows.Soft;RenderSettings.sun=sun;}
  RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.50f,.63f,.76f);RenderSettings.ambientEquatorColor=new Color(.43f,.51f,.50f);RenderSettings.ambientGroundColor=new Color(.25f,.29f,.24f);
  RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogColor=new Color(.66f,.77f,.80f);RenderSettings.fogDensity=.0021f;
  var sky=RenderSettings.skybox;sky.SetColor("_Zenith",new Color(.18f,.43f,.68f));sky.SetColor("_Horizon",new Color(.76f,.85f,.87f));EditorUtility.SetDirty(sky);
  var volume=UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsSortMode.None).First(v=>v.isGlobal);
  var profile=AssetDatabase.LoadAssetAtPath<VolumeProfile>(Root+"/AnimeDaylight.asset");
  if(!profile){profile=UnityEngine.Object.Instantiate(volume.sharedProfile);profile.name="Anime daylight";profile.components=new List<VolumeComponent>();AssetDatabase.CreateAsset(profile,Root+"/AnimeDaylight.asset");}
  Undo.RecordObject(volume,"Anime daylight profile");volume.sharedProfile=profile;
  Override<Tonemapping>(profile).mode.Override(TonemappingMode.ACES);
  var colors=Override<ColorAdjustments>(profile);colors.postExposure.Override(.05f);colors.contrast.Override(8);colors.saturation.Override(3);
  var white=Override<WhiteBalance>(profile);white.temperature.Override(3);white.tint.Override(-2);
  var bloom=Override<Bloom>(profile);bloom.intensity.Override(.14f);bloom.threshold.Override(1.25f);bloom.scatter.Override(.58f);bloom.highQualityFiltering.Override(true);
  Override<MotionBlur>(profile).intensity.Override(0);var vignette=Override<Vignette>(profile);vignette.intensity.Override(.09f);vignette.smoothness.Override(.32f);
  foreach(var component in profile.components){if(!AssetDatabase.Contains(component))AssetDatabase.AddObjectToAsset(component,profile);EditorUtility.SetDirty(component);}EditorUtility.SetDirty(profile);
  foreach(var camera in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)){var data=camera.GetUniversalAdditionalCameraData();data.renderPostProcessing=true;data.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;data.antialiasingQuality=AntialiasingQuality.High;EditorUtility.SetDirty(data);}
  var rp=(UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;rp.shadowDistance=170;rp.shadowCascadeCount=4;rp.msaaSampleCount=4;rp.supportsHDR=true;rp.supportsCameraDepthTexture=true;rp.supportsCameraOpaqueTexture=true;EditorUtility.SetDirty(rp);
 }
 static void Dressing()
 {
  // New trees frame destination views, with the original route clearances respected.
  foreach(var p in new[]{new Vector2(406,228),new Vector2(458,237),new Vector2(477,184),new Vector2(416,172),new Vector2(221,430),new Vector2(270,421),new Vector2(263,386),new Vector2(208,391),new Vector2(207,357),new Vector2(227,350),new Vector2(361,451),new Vector2(336,455),new Vector2(539,307),new Vector2(497,340)})
  {var ground=Ground(p.x,p.y);if(!WaterVolume.TryGetSurface(ground,out _)&&trails.DistanceToEdge(p)>3)Prop("HeroWillow",ground,R()*360,.95f+R()*.35f);}
  // Ground details cluster by habitat; broad open paths remain easy to read.
  for(int i=0;i<1150;i++)
  {
   float x=190+R()*350,z=160+R()*305;var p=Ground(x,z);var edge=trails.DistanceToEdge(new Vector2(x,z));
   if(edge<1.25f||edge>14||WaterVolume.TryGetSurface(p,out _)||terrain.terrainData.GetSteepness(x/terrain.terrainData.size.x,z/terrain.terrainData.size.z)>28)continue;
   if(x>295&&x<386&&z>235&&z<370)continue;
   if(Mathf.PerlinNoise(x*.1f,z*.1f)<.52f)continue;
   Prop(i%3==0?"FernCluster":"Wildflowers",p,R()*360,.65f+R()*.5f);
  }
  foreach(var lake in UnityEngine.Object.FindObjectsByType<WaterVolume>(FindObjectsSortMode.None))
  {
   for(int i=0;i<22;i++)
   {
    float a=R()*Mathf.PI*2;var d=new Vector3(Mathf.Cos(a)*lake.size.x*.37f,0,Mathf.Sin(a)*lake.size.y*.37f);var p=lake.transform.position+d;
    var bed=p;bed.y=terrain.SampleHeight(p);if(!lake.Contains(bed)||p.y-bed.y<.35f||p.y-bed.y>2.8f)continue;
    if(i%2==0)Prop("LotusPads",p+Vector3.up*.028f,R()*360,.8f+R()*.35f);
   }
  }
  var expansion=GameObject.Find("ExplorationWorld");int count=0;
  foreach(var old in expansion.transform.Cast<Transform>().Where(t=>t.name.StartsWith("Outcrop")).ToArray())
  {
   var oldRenderer=old.GetComponentInChildren<Renderer>();float width=oldRenderer.bounds.size.x;var p=old.position;
   old.gameObject.SetActive(false);var rock=Prop("MossyStone"+count%3,p,old.eulerAngles.y,Mathf.Clamp(width/(3.15f+count%3*.80f),.45f,1.25f));
   foreach(var filter in rock.GetComponentsInChildren<MeshFilter>()){var collider=filter.gameObject.AddComponent<MeshCollider>();collider.sharedMesh=filter.sharedMesh;}
   count++;
  }
 }
 static Mesh UnitMesh(string name)
 {
  var obj=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Models+name+".fbx"));
  try
  {
   var combine=obj.GetComponentsInChildren<MeshFilter>().Select(f=>new CombineInstance{mesh=f.sharedMesh,transform=f.transform.localToWorldMatrix}).ToArray();
   var result=AssetDatabase.LoadAssetAtPath<Mesh>(Root+"/Meshes/"+name+".asset");if(!result){result=new Mesh{name=name};AssetDatabase.CreateAsset(result,Root+"/Meshes/"+name+".asset");}else result.Clear();
   result.CombineMeshes(combine,true,true);result.RecalculateBounds();result.RecalculateNormals();result.uv=result.vertices.Select(v=>new Vector2(v.x,v.z)).ToArray();result.RecalculateTangents();EditorUtility.SetDirty(result);return result;
  }finally{UnityEngine.Object.DestroyImmediate(obj);}
 }
 static void Configure(OreVein vein,Dictionary<string,Mesh> ore,Mesh host)
 {
  string kind=vein.veinData&&vein.veinData.resource?vein.veinData.resource.name:"Iron";
  kind=kind.Contains("Copper")?"Copper":kind.Contains("Spirit")?"Spirit":"Iron";
  var visual=vein.GetComponent<OreDepositVisual>();if(!visual)visual=vein.gameObject.AddComponent<OreDepositVisual>();
  visual.crownMesh=ore[kind];visual.hostMesh=host;visual.crownMaterial=materials[kind+"Ore"];visual.hostMaterial=materials["WeatheredStone"];
  visual.Build();var color=vein.veinData?vein.veinData.veinColor:Color.gray;if(vein.IsUnlimited)color=Color.Lerp(color,Color.white,.35f)*1.25f;
  visual.SetTint(color,vein.IsUnlimited?vein.veinData.veinColor*.45f:Color.black);EditorUtility.SetDirty(visual);
 }
 static void Ores()
 {
  var ore=new Dictionary<string,Mesh>();foreach(var kind in new[]{"Iron","Copper","Spirit"})
  {ore[kind]=UnitMesh(kind+"OreCrown");var mat=Mat(kind+"Ore","OreCrystal",Color.white);mat.SetFloat("_Metallic",kind=="Copper"?.72f:kind=="Iron"?.55f:.12f);mat.SetFloat("_Smoothness",kind=="Spirit"?.65f:.38f);mat.SetFloat("_CrystalRim",kind=="Spirit"?.12f:.025f);}
  var host=UnitMesh("OreHostRock");
  foreach(var vein in UnityEngine.Object.FindObjectsByType<OreVein>(FindObjectsSortMode.None))Configure(vein,ore,host);
  foreach(var guid in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/_Project"}))
  {
   string path=AssetDatabase.GUIDToAssetPath(guid);var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(!asset.GetComponentInChildren<OreVein>())continue;
   var contents=PrefabUtility.LoadPrefabContents(path);try{foreach(var v in contents.GetComponentsInChildren<OreVein>())Configure(v,ore,host);PrefabUtility.SaveAsPrefabAsset(contents,path);}finally{PrefabUtility.UnloadPrefabContents(contents);}
  }
 }
 public static string Apply()
 {
  var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(Application.isPlaying||scene.name!="Universe")throw new Exception("Universe edit mode required");
  Directory.CreateDirectory("ArtSource/GraphicsBeauty/QA");if(!File.Exists("ArtSource/GraphicsBeauty/Universe-before.unity"))File.Copy(scene.path,"ArtSource/GraphicsBeauty/Universe-before.unity");
  Folder(Root);Folder(Root+"/Materials");Folder(Root+"/Meshes");
  AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);ShaderUtil.allowAsyncCompilation=false;
  terrain=UnityEngine.Object.FindFirstObjectByType<Terrain>();trails=terrain.GetComponent<AuthoredTrailNetwork>();random=new System.Random(41026);
  var old=GameObject.Find("BeautyWorld");if(old)Undo.DestroyObjectImmediate(old);root=new GameObject("BeautyWorld").transform;Undo.RegisterCreatedObjectUndo(root.gameObject,"Anime environment pass");
  Materials();Lighting();Dressing();Ores();
  var surface=terrain.GetComponent<NavMeshSurface>();if(surface)surface.BuildNavMesh();
  EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
  return "Anime daylight, five native Shader Graphs, Blender foliage/stone/lotus assets, dimensional ore deposits and navigation saved.";
 }
 public static string BakeReflections()
 {
  if(Application.isPlaying)throw new Exception("Bake in edit mode");root=GameObject.Find("BeautyWorld").transform;
  foreach(var lake in UnityEngine.Object.FindObjectsByType<LakeSurface>(FindObjectsSortMode.None))
  {
   string name=lake.name+" reflection";var existing=root.Find(name);var obj=existing?existing.gameObject:new GameObject(name);obj.transform.SetParent(root);obj.transform.position=lake.transform.position+Vector3.up*1.4f;
   var probe=obj.GetComponent<ReflectionProbe>();if(!probe)probe=obj.AddComponent<ReflectionProbe>();probe.mode=ReflectionProbeMode.Baked;probe.resolution=256;probe.hdr=true;probe.size=new Vector3(130,55,105);probe.center=Vector3.up*8;probe.blendDistance=12;probe.boxProjection=false;probe.cullingMask=~((1<<4)|(1<<5));probe.nearClipPlane=.25f;probe.farClipPlane=450;
   string path=Root+"/"+lake.name.Replace(" ","")+"Reflection.exr";
   if(!Lightmapping.BakeReflectionProbe(probe,path))throw new Exception("Reflection bake failed: "+name);
   AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
   probe.customBakedTexture=AssetDatabase.LoadAssetAtPath<Cubemap>(path);probe.mode=ReflectionProbeMode.Custom;
   if(!probe.customBakedTexture)throw new Exception("Reflection cubemap was not imported: "+path);
   EditorUtility.SetDirty(probe);
  }
  AssetDatabase.SaveAssets();var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);return "Two HDR shoreline reflection probes baked.";
 }
}
