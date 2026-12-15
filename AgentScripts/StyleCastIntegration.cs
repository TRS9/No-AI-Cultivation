using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using CultivationGame.Systems;
using CultivationGame.Data;
using CultivationGame.Player;
public static class StyleCastIntegration
{
 const string Folder="Assets/_Project/Characters/StyleCast/";
 const string Prefabs="Assets/_Project/Resources/StyleCast/";
 const string Original="Assets/_Project/Characters/PrisonAlchemist/PrisonAlchemist.fbx";
 static T Asset<T>(string path)where T:UnityEngine.Object=>AssetDatabase.LoadAssetAtPath<T>(path);
 static Material Lens,Outline;
 static Texture2D FaceMap()
 {
  string path=Folder+"FaceLightMask.png";var pixels=new Color[512*512];
  for(int y=0;y<512;y++)for(int x=0;x<512;x++)
  {
   float u=(x+.5f)/512,v=(y+.5f)/512;
   // A painted cheek contour. The shader mirrors it with the light direction;
   // this avoids noisy triangle shadows on the small anime nose.
   float cheek=.055f*Mathf.Exp(-Mathf.Pow((v-.40f)/.20f,2));
   float jaw=.11f*Mathf.Clamp01((.35f-v)/.35f);
   float value=Mathf.Clamp01(.09f+.82f*u+cheek-jaw);
   pixels[y*512+x]=new Color(value,value,value,1);
  }
  var image=new Texture2D(512,512,TextureFormat.RGBA32,false,true);image.SetPixels(pixels);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);
  AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);var ti=(TextureImporter)AssetImporter.GetAtPath(path);ti.sRGBTexture=false;ti.mipmapEnabled=false;ti.wrapMode=TextureWrapMode.Clamp;ti.textureCompression=TextureImporterCompression.Uncompressed;ti.SaveAndReimport();return Asset<Texture2D>(path);
 }
 static Material GraphMaterial(string file,string name)
 {
  var shader=Asset<Shader>("Assets/_Project/Shaders/Beauty/"+file+".shadergraph");if(!shader||ShaderUtil.ShaderHasError(shader))throw new Exception("Invalid graph "+file);
  var material=Asset<Material>(Folder+name+".mat");if(!material){material=new Material(shader);AssetDatabase.CreateAsset(material,Folder+name+".mat");}material.shader=shader;EditorUtility.SetDirty(material);return material;
 }
 static Mesh ContourMesh(Mesh source,string role,string name)
 {
  var copy=UnityEngine.Object.Instantiate(source);var semantic=source.uv3.Length==source.vertexCount?source.uv3:source.uv2;
  if(semantic.Length!=source.vertexCount)throw new Exception("Missing material region UVs");
  var indices=source.GetTriangles(0);var outline=new System.Collections.Generic.List<int>();
  for(int i=0;i<indices.Length;i+=3)
  {
   var uv=semantic[indices[i]];int region=Mathf.Clamp((int)(uv.x*4)+4*(int)(uv.y*4),0,15);
   if(new[]{5,6,9,11,12,13,14,15}.Contains(region))continue;
   outline.Add(indices[i]);outline.Add(indices[i+1]);outline.Add(indices[i+2]);
  }
  copy.subMeshCount=source.subMeshCount+1;copy.SetTriangles(outline,source.subMeshCount,false);copy.name=role+name+" Contours";
  string path=Folder+role+name+"Contours.asset";var existing=Asset<Mesh>(path);
  if(existing){EditorUtility.CopySerialized(copy,existing);UnityEngine.Object.DestroyImmediate(copy);EditorUtility.SetDirty(existing);return existing;}
  AssetDatabase.CreateAsset(copy,path);return copy;
 }
 static void Dress(SkinnedMeshRenderer target,SkinnedMeshRenderer source,string role)
 {
  string suffix=source.name.EndsWith("_Medium")?"Medium":source.name.EndsWith("_Far")?"Far":"Body";
  int submeshes=source.sharedMesh.subMeshCount;target.sharedMesh=ContourMesh(source.sharedMesh,role,suffix);
  target.sharedMaterials=submeshes==2?new[]{Asset<Material>(Folder+role+".mat"),Lens,Outline}:new[]{Asset<Material>(Folder+role+".mat"),Outline};
 }
 public static string Prepare()
 {
  AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
  foreach(var role in new[]{"Player","Guard","Caster","Elder"})
  {
   string path=Folder+role+".fbx";var importer=(ModelImporter)AssetImporter.GetAtPath(path);
   importer.animationType=ModelImporterAnimationType.Generic;importer.importAnimation=false;importer.SaveAndReimport();
  }
  return "Current rest hierarchies imported before Humanoid avatar construction.";
 }
 public static string Import()
 {
  Directory.CreateDirectory(Prefabs);AssetDatabase.Refresh();
  Lens=GraphMaterial("AlchemistEyeLens","EyeMoisture");Outline=GraphMaterial("AlchemistOutline","CharacterContour");
  Lens.SetColor("_BaseColor",new Color(.83f,.94f,1));Lens.SetColor("_EmissionColor",Color.black);Outline.SetColor("_BaseColor",Color.white);Outline.SetColor("_EmissionColor",Color.black);Outline.SetFloat("_OutlineWidth",.0019f);
  var faceMap=FaceMap();
  var shader=Asset<Shader>("Assets/_Project/Shaders/Beauty/AnimeCharacter.shadergraph");if(!shader||ShaderUtil.ShaderHasError(shader))throw new Exception("Character graph failed");
  foreach(string role in new[]{"Player","Guard","Caster","Elder"})
  {
   string path=Folder+role+".fbx";var imp=(ModelImporter)AssetImporter.GetAtPath(path);
   imp.animationType=ModelImporterAnimationType.Generic;imp.importAnimation=false;imp.importNormals=ModelImporterNormals.Import;imp.importTangents=ModelImporterTangents.CalculateMikk;imp.importBlendShapes=true;imp.isReadable=true;imp.optimizeGameObjects=false;imp.SaveAndReimport();
   var model=Asset<GameObject>(path);var transforms=model.GetComponentsInChildren<Transform>(true);
   var description=imp.humanDescription;description.human=HumanTrait.BoneName.Where(n=>!string.IsNullOrEmpty(n)&&transforms.Any(t=>t.name==n.Replace(" ",""))).Select(n=>new HumanBone{humanName=n,boneName=n.Replace(" ",""),limit=new HumanLimit{useDefaultValues=true}}).ToArray();
   description.skeleton=transforms.Select(t=>new SkeletonBone{name=t.name,position=t.localPosition,rotation=t.localRotation,scale=t.localScale}).ToArray();
   var mat=Asset<Material>(Folder+role+".mat");if(!mat){mat=new Material(shader);AssetDatabase.CreateAsset(mat,Folder+role+".mat");}
   foreach(string suffix in new[]{"Albedo","Normal","Surface"})
   {
    string texturePath=Folder+role+suffix+".png";var ti=AssetImporter.GetAtPath(texturePath) as TextureImporter;
    if(ti==null)throw new Exception("Missing unwrapped character map "+texturePath);
    ti.textureType=suffix=="Normal"?TextureImporterType.NormalMap:TextureImporterType.Default;
    ti.sRGBTexture=suffix=="Albedo";ti.maxTextureSize=role=="Player"?4096:2048;ti.mipmapEnabled=true;ti.filterMode=FilterMode.Trilinear;
    ti.wrapMode=TextureWrapMode.Clamp;ti.anisoLevel=4;ti.textureCompression=TextureImporterCompression.CompressedHQ;ti.SaveAndReimport();
   }
   mat.shader=shader;mat.SetTexture("_BaseMap",Asset<Texture2D>(Folder+role+"Albedo.png"));mat.SetTexture("_NormalMap",Asset<Texture2D>(Folder+role+"Normal.png"));mat.SetTexture("_SurfaceMap",Asset<Texture2D>(Folder+role+"Surface.png"));
   mat.SetColor("_BaseColor",Color.white);mat.SetFloat("_Smoothness",1);mat.SetFloat("_NormalStrength",.38f);mat.SetFloat("_SkinFill",.075f);mat.SetFloat("_RimStrength",.018f);mat.SetFloat("_FaceMaskEnabled",role=="Player"?1:0);mat.SetTexture("_FaceLightMap",faceMap);mat.SetColor("_EmissionColor",Color.black);EditorUtility.SetDirty(mat);
   // Texture reimports can recreate the model importer and discard unsaved rig
   // settings. Apply the avatar description after all texture imports finish.
   imp=(ModelImporter)AssetImporter.GetAtPath(path);imp.animationType=ModelImporterAnimationType.Human;imp.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;imp.humanDescription=description;
   foreach(var embedded in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),embedded.name),embedded.name.Contains("eye moisture")?Lens:mat);
   imp.SaveAndReimport();var avatar=AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().Single();if(!avatar.isValid||!avatar.isHuman)throw new Exception("Invalid avatar "+role);
  }
  AssetDatabase.SaveAssets();return "Four characters imported with valid Humanoid avatars, three mesh LODs and unwrapped surface Shader Graph materials.";
 }
 static AnimatorController Controller()
 {
  string path=Folder+"CastLocomotion.controller";var existing=Asset<AnimatorController>(path);
  var controller=existing?existing:AnimatorController.CreateAnimatorControllerAtPath(path);if(!existing)controller.AddParameter("MoveSpeed",AnimatorControllerParameterType.Float);
  var clips=AssetDatabase.LoadAllAssetsAtPath(Original).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview")).ToDictionary(c=>c.name);
  // Enemy damage is timed by EnemyAI, and player-only footsteps must not fire on NPCs.
  foreach(string name in new[]{"Idle","Walk","Run","Attack","Hurt","Death"})
  {
   string clipPath=Folder+"Cast"+name+".anim";var copy=Asset<AnimationClip>(clipPath);
   if(!copy){copy=UnityEngine.Object.Instantiate(clips[name]);AssetDatabase.CreateAsset(copy,clipPath);}else EditorUtility.CopySerialized(clips[name],copy);
   copy.name="Cast"+name;AnimationUtility.SetAnimationEvents(copy,Array.Empty<AnimationEvent>());clips[name]=copy;EditorUtility.SetDirty(copy);
  }
  if(existing)
  {
   foreach(var child in existing.layers[0].stateMachine.states)
   {if(child.state.motion is BlendTree blend){var children=blend.children;for(int i=0;i<children.Length;i++)children[i].motion=clips[new[]{"Idle","Walk","Run"}[i]];blend.children=children;EditorUtility.SetDirty(blend);}else if(clips.ContainsKey(child.state.name))child.state.motion=clips[child.state.name];}
   foreach(var child in existing.layers[0].stateMachine.states)
    if(child.state.motion is BlendTree existingTree){var motions=existingTree.children;motions[1].timeScale=1.6f/1.313364f;motions[2].timeScale=3.6f/2.987013f;existingTree.children=motions;EditorUtility.SetDirty(existingTree);}
   return existing;
  }
  var sm=controller.layers[0].stateMachine;var state=sm.AddState("Locomotion");sm.defaultState=state;
  var tree=new BlendTree{name="Measured movement",blendParameter="MoveSpeed",useAutomaticThresholds=false};AssetDatabase.AddObjectToAsset(tree,controller);
  tree.children=new[]{new ChildMotion{motion=clips["Idle"],threshold=0,timeScale=1},new ChildMotion{motion=clips["Walk"],threshold=1.6f,timeScale=1.6f/1.313364f},new ChildMotion{motion=clips["Run"],threshold=3.6f,timeScale=3.6f/2.987013f}};state.motion=tree;
  foreach(string name in new[]{"Attack","Hurt","Death"})sm.AddState(name).motion=clips[name];EditorUtility.SetDirty(controller);return controller;
 }
 static GameObject Visual(string role,AnimatorController controller)
 {
  string path=Folder+role+".fbx";var root=(GameObject)PrefabUtility.InstantiatePrefab(Asset<GameObject>(path));root.name=role+"Visual";
  // This cast shares the original rest skeleton. Its calibrated avatar preserves
  // the existing clips' arm reference pose when reused on the new outfits.
  var animator=root.GetComponent<Animator>();if(!animator)animator=root.AddComponent<Animator>();animator.avatar=AssetDatabase.LoadAllAssetsAtPath(Original).OfType<Avatar>().Single();animator.runtimeAnimatorController=controller;animator.applyRootMotion=false;
  var skins=root.GetComponentsInChildren<SkinnedMeshRenderer>(true);var lod=root.GetComponent<LODGroup>();if(!lod)lod=root.AddComponent<LODGroup>();
  lod.SetLODs(new[]{new LOD(.20f,skins.Where(r=>r.name.EndsWith("_Body")).Cast<Renderer>().ToArray()),new LOD(.065f,skins.Where(r=>r.name.EndsWith("_Medium")).Cast<Renderer>().ToArray()),new LOD(.014f,skins.Where(r=>r.name.EndsWith("_Far")).Cast<Renderer>().ToArray())});lod.RecalculateBounds();
  foreach(var r in skins){Dress(r,r,role);r.updateWhenOffscreen=false;for(int i=0;i<r.sharedMesh.blendShapeCount;i++)r.SetBlendShapeWeight(i,0);}
  root.AddComponent<CharacterSecondaryMotion>();root.AddComponent<CharacterPosePolish>();root.AddComponent<CharacterFaceLighting>();
  var prefab=PrefabUtility.SaveAsPrefabAsset(root,Prefabs+role+"Visual.prefab");UnityEngine.Object.DestroyImmediate(root);return prefab;
 }
 public static string Install()
 {
  if(Application.isPlaying)throw new Exception("Edit Mode required");var controller=Controller();
  Lens=Asset<Material>(Folder+"EyeMoisture.mat");Outline=Asset<Material>(Folder+"CharacterContour.mat");
  var guard=Visual("Guard",controller);var caster=Visual("Caster",controller);var elder=Visual("Elder",controller);
  var source=Asset<GameObject>(Folder+"Player.fbx");var sourceSkins=source.GetComponentsInChildren<SkinnedMeshRenderer>(true);
  void ReplacePlayer(GameObject root)
  {
   foreach(var target in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
   {
    string suffix=target.name.Contains("Medium")?"_Medium":target.name.Contains("Far")?"_Far":target.name=="PrisonAlchemist_Body"?"_Body":null;if(suffix==null)continue;
    // Inactive legacy models also contain Hips/Head/limb names. Bind only within
    // this renderer's Animator hierarchy, never the entire player hierarchy.
    var animator=target.GetComponentInParent<Animator>();var byName=animator.GetComponentsInChildren<Transform>(true).ToDictionary(t=>t.name);
    Transform EnsureBone(Transform srcBone)
    {
     if(byName.TryGetValue(srcBone.name,out var found))
     {
      if(srcBone.name.StartsWith("Spring_")){found.localPosition=srcBone.localPosition;found.localRotation=srcBone.localRotation;found.localScale=srcBone.localScale;EditorUtility.SetDirty(found);PrefabUtility.RecordPrefabInstancePropertyModifications(found);}
      return found;
     }
     if(!srcBone.name.StartsWith("Spring_"))throw new Exception("Missing calibrated bone "+srcBone.name);
     var parent=EnsureBone(srcBone.parent);var bone=new GameObject(srcBone.name).transform;bone.SetParent(parent,false);
     bone.localPosition=srcBone.localPosition;bone.localRotation=srcBone.localRotation;bone.localScale=srcBone.localScale;byName.Add(bone.name,bone);return bone;
    }
    var src=sourceSkins.First(r=>r.name.EndsWith(suffix));Dress(target,src,"Player");target.bones=src.bones.Select(EnsureBone).ToArray();target.localBounds=src.localBounds;for(int i=0;i<target.sharedMesh.blendShapeCount;i++)target.SetBlendShapeWeight(i,0);EditorUtility.SetDirty(target);PrefabUtility.RecordPrefabInstancePropertyModifications(target);
    if(!animator.GetComponent<CharacterSecondaryMotion>())animator.gameObject.AddComponent<CharacterSecondaryMotion>();
    if(!animator.GetComponent<CharacterPosePolish>())animator.gameObject.AddComponent<CharacterPosePolish>();
    if(!animator.GetComponent<CharacterFaceLighting>())animator.gameObject.AddComponent<CharacterFaceLighting>();
   }
  }
  string playerPath="Assets/_Project/Characters/PrisonAlchemist/PrisonAlchemistVisual.prefab";var player=PrefabUtility.LoadPrefabContents(playerPath);
  try{ReplacePlayer(player);PrefabUtility.SaveAsPrefabAsset(player,playerPath);}finally{PrefabUtility.UnloadPrefabContents(player);}
  foreach(var p in UnityEngine.Object.FindObjectsByType<PlayerMovement>(FindObjectsInactive.Include,FindObjectsSortMode.None))ReplacePlayer(p.gameObject);
  string enemyPath="Assets/_Project/Prefab/World/PrisonGuard.prefab";var enemy=PrefabUtility.LoadPrefabContents(enemyPath);
  try
  {
   var body=enemy.transform.Find("Body");foreach(var r in body.GetComponentsInChildren<Renderer>(true))r.enabled=false;
   foreach(var collider in body.GetComponentsInChildren<Collider>(true))collider.enabled=false;
   var cast=enemy.GetComponent<EnemyCastVisual>();if(!cast)cast=enemy.AddComponent<EnemyCastVisual>();cast.guardVisual=guard;cast.casterVisual=caster;
   var so=new SerializedObject(enemy.GetComponent<EnemyVisual>());so.FindProperty("weapon").objectReferenceValue=null;so.ApplyModifiedPropertiesWithoutUndo();PrefabUtility.SaveAsPrefabAsset(enemy,enemyPath);
  }finally{PrefabUtility.UnloadPrefabContents(enemy);}
  // No authored NPC existed in the hub. Add one beside the alchemy table, using
  // the existing dialogue system instead of introducing a separate interaction UI.
  var station=UnityEngine.Object.FindFirstObjectByType<CraftingStation>();
  if(station&&GameObject.Find("Elder Shen")==null)
  {
   Directory.CreateDirectory("Assets/_Project/Data/NPCs");AssetDatabase.Refresh();
   var node=ScriptableObject.CreateInstance<DialogueNode>();node.dialogueText="A steady breath is the beginning. Refine your Qi, then let your workshop carry part of the burden. Leave room between your machines, and follow the realm paths when you are ready to explore.";node.choices=Array.Empty<DialogueChoice>();AssetDatabase.CreateAsset(node,"Assets/_Project/Data/NPCs/ElderShenWelcome.asset");
   var data=ScriptableObject.CreateInstance<NPCData>();data.npcName="Elder Shen";data.startNode=node;AssetDatabase.CreateAsset(data,"Assets/_Project/Data/NPCs/ElderShen.asset");
   var npc=new GameObject("Elder Shen");npc.transform.SetParent(station.transform.parent);Vector3 p=station.transform.position+new Vector3(-3.5f,0,1.5f);
   var terrain=UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None).FirstOrDefault(t=>p.x>=t.transform.position.x&&p.z>=t.transform.position.z&&p.x<=t.transform.position.x+t.terrainData.size.x&&p.z<=t.transform.position.z+t.terrainData.size.z);if(terrain)p.y=terrain.SampleHeight(p)+terrain.transform.position.y;
   npc.transform.position=p;npc.layer=LayerMask.NameToLayer("Interactable");var col=npc.AddComponent<CapsuleCollider>();col.center=new Vector3(0,1,0);col.height=2;col.radius=.3f;
   var interactor=npc.AddComponent<NPCInteractor>();var so=new SerializedObject(interactor);so.FindProperty("npcData").objectReferenceValue=data;so.ApplyModifiedPropertiesWithoutUndo();PrefabUtility.InstantiatePrefab(elder,npc.transform);
  }
  var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
  return "Updated player LOD meshes while retaining its controller/avatar; guard and caster rigged variants installed; Elder Shen added through the existing NPC dialogue system.";
 }
}

