using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine.Playables;
using UnityEngine.Animations;
public static class AlchemistAnimation
{
 const string Folder="Assets/_Project/Characters/StyleCast/";
 const string Original="Assets/_Project/Characters/PrisonAlchemist/PrisonAlchemist.fbx";
 static float Measure(AnimationClip clip,float stance)
 {
  var root=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Characters/PrisonAlchemist/PrisonAlchemistVisual.prefab"));var animator=root.GetComponent<Animator>();animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
  var graph=PlayableGraph.Create();graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);var p=AnimationClipPlayable.Create(graph,clip);var output=AnimationPlayableOutput.Create(graph,"Contact measurement",animator);output.SetSourcePlayable(p);graph.Play();
  try
  {
   p.SetTime(clip.length*.02);graph.Evaluate(0);var foot=animator.GetBoneTransform(HumanBodyBones.LeftFoot);var before=foot.position;
   p.SetTime(clip.length*(stance-.02));graph.Evaluate(0);var after=foot.position;var skin=root.GetComponentsInChildren<SkinnedMeshRenderer>().First(s=>s.name.EndsWith("_Body"));var forward=-skin.transform.up;forward.y=0;forward.Normalize();
   float speed=Mathf.Abs(Vector3.Dot(after-before,forward))/(clip.length*(stance-.04f));if(speed<.5f||speed>5)throw new Exception("Invalid contact speed "+speed);return speed;
  }
  finally{graph.Destroy();UnityEngine.Object.DestroyImmediate(root);}
 }
 static void ReplaceTree(BlendTree tree,AnimationClip walk,AnimationClip run,float walkSpeed,float runSpeed)
 {
  var children=tree.children;
  for(int i=0;i<children.Length;i++)
  {
   if(children[i].motion is BlendTree nested)ReplaceTree(nested,walk,run,walkSpeed,runSpeed);
   if(!(children[i].motion is AnimationClip old))continue;
   if(old.name.Contains("Walk")){children[i].motion=walk;children[i].timeScale=(children[i].threshold>0?children[i].threshold:1.6f)/walkSpeed;}
   else if(old.name.Contains("Run")){children[i].motion=run;children[i].timeScale=(children[i].threshold>0?children[i].threshold:3.6f)/runSpeed;}
  }
  tree.children=children;EditorUtility.SetDirty(tree);
 }
 public static string Install()
 {
  string path=Folder+"AtelierMotion.fbx";AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);var importer=(ModelImporter)AssetImporter.GetAtPath(path);
  importer.animationType=ModelImporterAnimationType.Human;importer.avatarSetup=ModelImporterAvatarSetup.CopyFromOther;importer.sourceAvatar=AssetDatabase.LoadAllAssetsAtPath(Original).OfType<Avatar>().Single();importer.importAnimation=true;
  var takes=importer.defaultClipAnimations;foreach(var take in takes){take.loopTime=true;take.loopPose=true;take.keepOriginalPositionY=true;}importer.clipAnimations=takes;importer.SaveAndReimport();
  var imported=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview")).ToArray();var original=AssetDatabase.LoadAllAssetsAtPath(Original).OfType<AnimationClip>().ToArray();
  AnimationClip Copy(string name)
  {
   var source=imported.Single(c=>c.name.Contains("Atelier"+name));string assetPath=Folder+"Atelier"+name+".anim";var target=AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
   if(target)EditorUtility.CopySerialized(source,target);else{target=UnityEngine.Object.Instantiate(source);AssetDatabase.CreateAsset(target,assetPath);}target.name="Atelier"+name;
   var previous=original.Single(c=>c.name==name);var events=AnimationUtility.GetAnimationEvents(previous);foreach(var e in events)e.time=e.time/previous.length*target.length;AnimationUtility.SetAnimationEvents(target,events);EditorUtility.SetDirty(target);return target;
  }
  var walk=Copy("Walk");var run=Copy("Run");float ws=Measure(walk,.6f),rs=Measure(run,.4f);
  foreach(string controllerPath in new[]{"Assets/_Project/Animations/PlayerAnimator.controller",Folder+"CastLocomotion.controller"})
  {
   var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
   AnimationClip cw=walk,cr=run;
   if(controllerPath.Contains("Cast"))
   {
    AnimationClip Silent(AnimationClip source,string name)
    {var target=AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder+"Cast"+name+".anim");EditorUtility.CopySerialized(source,target);target.name="Cast"+name;AnimationUtility.SetAnimationEvents(target,Array.Empty<AnimationEvent>());EditorUtility.SetDirty(target);return target;}
    cw=Silent(walk,"Walk");cr=Silent(run,"Run");
   }
   void Visit(AnimatorStateMachine sm){foreach(var state in sm.states)if(state.state.motion is BlendTree tree)ReplaceTree(tree,cw,cr,ws,rs);foreach(var nested in sm.stateMachines)Visit(nested.stateMachine);}
   foreach(var layer in controller.layers)Visit(layer.stateMachine);EditorUtility.SetDirty(controller);
  }
  AssetDatabase.SaveAssets();Directory.CreateDirectory("ArtSource/AlchemistAtelier/QA");File.WriteAllText("ArtSource/AlchemistAtelier/QA/gait-audit.json",Unity.Plastic.Newtonsoft.Json.JsonConvert.SerializeObject(new{walkSpeed=ws,runSpeed=rs,walkRate=1.6f/ws,runRate=3.6f/rs,walkDuration=walk.length,runDuration=run.length,clips=imported.Select(c=>c.name).ToArray()},Unity.Plastic.Newtonsoft.Json.Formatting.Indented));
  return "Blender walk/run clips installed with measured contact speeds "+ws.ToString("F2")+" / "+rs.ToString("F2")+" m/s, calibrated playback and retained player footstep events.";
 }
 public static string RefineInstall()
 {
  string path=Folder+"RefinedMotion.fbx";AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);var importer=(ModelImporter)AssetImporter.GetAtPath(path);
  importer.animationType=ModelImporterAnimationType.Human;importer.avatarSetup=ModelImporterAvatarSetup.CopyFromOther;importer.sourceAvatar=AssetDatabase.LoadAllAssetsAtPath(Original).OfType<Avatar>().Single();importer.importAnimation=true;
  var loopNames=new[]{"Idle","Walk","Run","Fall","HeavyCharge","Meditate","Craft"};var takes=importer.defaultClipAnimations;
  foreach(var take in takes){take.loopTime=loopNames.Any(n=>take.name.EndsWith("_"+n));take.loopPose=take.loopTime;take.keepOriginalPositionY=true;}importer.clipAnimations=takes;importer.SaveAndReimport();
  var imported=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview")).ToArray();var originals=AssetDatabase.LoadAllAssetsAtPath(Original).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview")).ToDictionary(c=>c.name);
  var clips=new System.Collections.Generic.Dictionary<string,AnimationClip>();
  foreach(var source in imported)
  {
   string name=source.name.Substring(source.name.LastIndexOf("Refined_",StringComparison.Ordinal)+8);string targetPath=Folder+"Refined"+name+".anim";var target=AssetDatabase.LoadAssetAtPath<AnimationClip>(targetPath);
   if(target)EditorUtility.CopySerialized(source,target);else{target=UnityEngine.Object.Instantiate(source);AssetDatabase.CreateAsset(target,targetPath);}target.name=name;
   if(originals.TryGetValue(name,out var old)){var events=AnimationUtility.GetAnimationEvents(old);foreach(var e in events)e.time=e.time/old.length*target.length;AnimationUtility.SetAnimationEvents(target,events);}
   // FBX finger axes can retarget to out-of-range lateral spread. Keep the
   // authored bend, with a relaxed curl on locomotion and resting poses.
   bool relaxed=new[]{"Idle","Walk","Run","IdleFidget","IdleLook","IdleStretch","Jump","Fall","Land","TurnLeft","TurnRight"}.Contains(name);
   foreach(var binding in AnimationUtility.GetCurveBindings(target).Where(b=>b.type==typeof(Animator)&&b.propertyName.Contains("Hand.")))
   {
    bool spread=binding.propertyName.EndsWith(".Spread",StringComparison.Ordinal);bool stretch=binding.propertyName.EndsWith(" Stretched",StringComparison.Ordinal);
    if(!spread&&!stretch)continue;var curve=AnimationUtility.GetEditorCurve(target,binding);var keys=curve.keys;
    for(int i=0;i<keys.Length;i++){keys[i].value=spread?Mathf.Clamp(keys[i].value,-.25f,.25f):Mathf.Clamp(keys[i].value-(relaxed?.35f:0),-1,1);}
    curve.keys=keys;AnimationUtility.SetEditorCurve(target,binding,curve);
   }
   EditorUtility.SetDirty(target);clips[name]=target;
  }
  float ws=Measure(clips["Walk"],.60f),rs=Measure(clips["Run"],.46f);
  foreach(string controllerPath in new[]{"Assets/_Project/Animations/PlayerAnimator.controller",Folder+"CastLocomotion.controller"})
  {
   var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);bool npc=controllerPath.Contains("Cast");
   var motions=clips.ToDictionary(p=>p.Key,p=>p.Value);
   if(npc)foreach(var item in clips)
   {string np=Folder+"Cast"+item.Key+".anim";var copy=AssetDatabase.LoadAssetAtPath<AnimationClip>(np);if(copy)EditorUtility.CopySerialized(item.Value,copy);else{copy=UnityEngine.Object.Instantiate(item.Value);AssetDatabase.CreateAsset(copy,np);}copy.name="Cast"+item.Key;AnimationUtility.SetAnimationEvents(copy,Array.Empty<AnimationEvent>());EditorUtility.SetDirty(copy);motions[item.Key]=copy;}
   string Key(Motion m){string name=m.name;foreach(string prefix in new[]{"Atelier","Refined","Cast"})if(name.StartsWith(prefix,StringComparison.Ordinal))name=name.Substring(prefix.Length);return name;}
   void Tree(BlendTree tree)
   {var children=tree.children;for(int i=0;i<children.Length;i++){if(children[i].motion is BlendTree nested)Tree(nested);else if(children[i].motion&&motions.TryGetValue(Key(children[i].motion),out var clip)){children[i].motion=clip;if(clip.name.EndsWith("Walk"))children[i].timeScale=1.12f;else if(clip.name.EndsWith("Run"))children[i].timeScale=1.05f;}}tree.children=children;EditorUtility.SetDirty(tree);}
   void Visit(AnimatorStateMachine sm)
   {foreach(var child in sm.states){var state=child.state;if(state.motion is BlendTree tree)Tree(tree);else if(state.motion&&motions.TryGetValue(Key(state.motion),out var clip)){state.motion=clip;if(originals.TryGetValue(state.name,out var original)&&!loopNames.Contains(state.name))state.speed=clip.length/original.length;EditorUtility.SetDirty(state);}}foreach(var nested in sm.stateMachines)Visit(nested.stateMachine);}
   foreach(var layer in controller.layers)Visit(layer.stateMachine);var layers=controller.layers;layers[0].iKPass=true;controller.layers=layers;EditorUtility.SetDirty(controller);
   if(!npc)
   {
    if(!controller.parameters.Any(p=>p.name=="FidgetVariant"))controller.AddParameter("FidgetVariant",AnimatorControllerParameterType.Float);
    var state=controller.layers[0].stateMachine.states.First(s=>s.state.name=="IdleFidget").state;
    var variants=state.motion as BlendTree;
    if(!variants){variants=new BlendTree{name="Idle variations",blendParameter="FidgetVariant",useAutomaticThresholds=false};AssetDatabase.AddObjectToAsset(variants,controller);}
    variants.name="IdleFidget";
    variants.children=new[]{new ChildMotion{motion=clips["IdleFidget"],threshold=0,timeScale=1},new ChildMotion{motion=clips["IdleLook"],threshold=1,timeScale=1},new ChildMotion{motion=clips["IdleStretch"],threshold=2,timeScale=1}};
    state.motion=variants;state.speed=1;EditorUtility.SetDirty(state);EditorUtility.SetDirty(variants);
   }
  }
  AssetDatabase.SaveAssets();File.WriteAllText("ArtSource/AlchemistAtelier/QA/refined-gait-audit.json",Unity.Plastic.Newtonsoft.Json.JsonConvert.SerializeObject(new{clips=clips.Keys.ToArray(),walkContactSpeed=ws,runContactSpeed=rs,walkPlaybackRate=1.12f,runPlaybackRate=1.05f,preservedContactEvents=true},Unity.Plastic.Newtonsoft.Json.Formatting.Indented));return clips.Count+" new Blender clips installed, original action timings/events retained; measured foot speeds "+ws.ToString("F2")+" / "+rs.ToString("F2");
 }
}
