using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEditor;

// Native Shader Graph nodes only: no opaque Custom Function/HLSL blocks.
public static class StyleGraphs
{
 const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
 const string NS="UnityEditor.ShaderGraph.";
 public const string Folder="Assets/_Project/Shaders/Style/";
 static object graph; static int sequence;
 struct Pin {public object node;public int slot;public Pin(object n,int s=0){node=n;slot=s;}}
 static Type T(string n)=>AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType(n)).First(t=>t!=null);
 static object New(string n)=>Activator.CreateInstance(T(n),true);
 static object Get(object o,string n)=>o.GetType().GetProperty(n,F)?.GetValue(o)??o.GetType().GetField(n,F)?.GetValue(o);
 static void Set(object o,string n,object v){var p=o.GetType().GetProperty(n,F);if(p!=null)p.SetValue(o,v);else o.GetType().GetField(n,F).SetValue(o,v);}
 static void EnumSet(object o,string n,string v){var t=o.GetType().GetProperty(n,F)?.PropertyType??o.GetType().GetField(n,F).FieldType;Set(o,n,Enum.Parse(t,v));}
 static object Call(object o,string n,params object[] a)=>o.GetType().GetMethods(F).First(m=>m.Name==n&&!m.IsGenericMethod&&m.GetParameters().Length==a.Length&&m.GetParameters().Select((p,i)=>a[i]==null||p.ParameterType.IsInstanceOfType(a[i])).All(b=>b)).Invoke(o,a);
 static Pin N(string name){var n=New(NS+name+"Node");Call(graph,"AddNode",n);var d=Get(n,"drawState");Set(d,"position",new Rect((sequence/10)*310-1500,(sequence%10)*180,230,150));Set(n,"drawState",d);sequence++;return new Pin(n);}
 static void Link(Pin p,object n,int slot)=>Call(graph,"Connect",Call(p.node,"GetSlotReference",p.slot),Call(n,"GetSlotReference",slot));
 static Pin Prop(string label,string reference,object value,string kind=null)
 {
  var p=New(NS+"Internal."+(kind??(value is Color?"Color":"Vector1"))+"ShaderProperty");Set(p,"displayName",label);Set(p,"overrideReferenceName",reference);
  if(value!=null)Set(p,"value",value);if(kind=="Texture2D")EnumSet(p,"defaultType","White");
  if(value is Color&&reference.Contains("Emission"))EnumSet(p,"colorMode","HDR");
  Call(graph,"AddGraphInput",p,-1);var n=N("Property");Set(n.node,"property",p);return n;
 }
 static Pin C(float v){var n=N("Vector1");Set(n.node,"m_Value",v);var find=n.node.GetType().GetMethods(F).First(m=>m.Name=="FindSlot"&&m.IsGenericMethod&&m.GetParameters().Length==1);var slot=find.MakeGenericMethod(T(NS+"MaterialSlot")).Invoke(n.node,new object[]{1});Set(slot,"value",v);return n;}
 static Pin Op(string name,int output,params Pin[] inputs){var n=N(name);for(int i=0;i<inputs.Length;i++)Link(inputs[i],n.node,i);return new Pin(n.node,output);}
 static Pin Mul(Pin a,Pin b)=>Op("Multiply",2,a,b);
 static Pin Add(Pin a,Pin b)=>Op("Add",2,a,b);
 static Pin Sub(Pin a,Pin b)=>Op("Subtract",2,a,b);
 static Pin Lerp(Pin a,Pin b,Pin t)=>Op("Lerp",3,a,b,t);
 static Pin Sat(Pin x)=>Op("Saturate",1,x);
 static Pin Smooth(float a,float b,Pin x)=>Op("Smoothstep",3,C(a),C(b),x);
 static Pin Split(Pin p,int component){var n=N("Split");Link(p,n.node,0);return new Pin(n.node,component+1);}
 static Pin Combine(Pin x,Pin y,Pin z){var n=N("Combine");Link(x,n.node,0);Link(y,n.node,1);Link(z,n.node,2);return new Pin(n.node,5);}
 static Pin Position(string space){var n=N("Position");T(NS+"GeometryNode").GetField("m_Space",F).SetValue(n.node,Enum.Parse(Get(n.node,"space").GetType(),space));return n;}
 static Pin Transform(Pin p,string from,string to){var n=N("Transform");var c=Get(n.node,"conversion");EnumSet(c,"from",from);EnumSet(c,"to",to);Set(n.node,"conversion",c);EnumSet(n.node,"conversionType","Position");Link(p,n.node,0);return new Pin(n.node,1);}
 static Pin Sample(Pin texture,Pin? uv=null){var n=N("SampleTexture2D");Link(texture,n.node,1);if(uv.HasValue)Link(uv.Value,n.node,2);return n;}
 static Pin Noise(Pin uv,float scale){var n=N("Noise");Link(uv,n.node,0);Link(C(scale),n.node,1);return new Pin(n.node,2);}
 static Pin Fresnel(float power){var n=N("Fresnel");Link(C(power),n.node,2);return new Pin(n.node,3);}
 static void Output(string name,Pin p)
 {
  var m=graph.GetType().GetMethods().First(x=>x.Name=="GetNodes"&&x.IsGenericMethod).MakeGenericMethod(T(NS+"BlockNode"));
  var b=((IEnumerable)m.Invoke(graph,null)).Cast<object>().First(x=>((string)Get(x,"name")).EndsWith("."+name));Link(p,b,0);
 }
 static void Begin(bool unlit=false,bool transparent=false,bool twoSided=false)
 {
  graph=New(NS+"GraphData");sequence=0;Call(graph,"AddContexts");
  var target=New("UnityEditor.Rendering.Universal.ShaderGraph.UniversalTarget");
  Call(target,"TrySetActiveSubTarget",T("UnityEditor.Rendering.Universal.ShaderGraph.Universal"+(unlit?"Unlit":"Lit")+"SubTarget"));
  if(transparent)EnumSet(target,"surfaceType","Transparent");if(twoSided)EnumSet(target,"renderFace","Both");
  var ts=Array.CreateInstance(T(NS+"Target"),1);ts.SetValue(target,0);
  string[] names=unlit?new[]{"VertexDescription.Position","VertexDescription.Normal","VertexDescription.Tangent","SurfaceDescription.BaseColor","SurfaceDescription.Alpha"}:new[]{"VertexDescription.Position","VertexDescription.Normal","VertexDescription.Tangent","SurfaceDescription.BaseColor","SurfaceDescription.NormalTS","SurfaceDescription.Metallic","SurfaceDescription.Smoothness","SurfaceDescription.Emission","SurfaceDescription.Occlusion"};
  var descriptors=names.Select(n=>{var a=n.Split('.');return T(NS+"BlockFields").GetNestedType(a[0],F).GetField(a[1],F).GetValue(null);}).ToArray();
  var bs=Array.CreateInstance(descriptors[0].GetType(),descriptors.Length);for(int i=0;i<descriptors.Length;i++)bs.SetValue(descriptors[i],i);
  Call(graph,"InitializeOutputs",ts,bs);Call(graph,"AddCategory",T(NS+"CategoryData").GetMethod("DefaultCategory",F).Invoke(null,new object[]{null}));Set(graph,"path","Cultivation/Style");
 }
 static void Save(string name,string folder=null)
 {
  float x=(sequence/10+1)*310-1400;Set(Get(graph,"vertexContext"),"position",new Vector2(x,-100));Set(Get(graph,"fragmentContext"),"position",new Vector2(x,400));Call(graph,"ValidateGraph");
  var json=(string)T(NS+"Serialization.MultiJson").GetMethod("Serialize",F).Invoke(null,new[]{graph});File.WriteAllText((folder??Folder)+name+".shadergraph",json);
 }
 // Derivative-filtered strokes keep the thin sigil stable at game-camera distances.
 static Pin Stroke(Pin distance,float width)
 {
  var aa=Op("Maximum",2,Add(Op("Absolute",1,Op("DDX",1,distance)),Op("Absolute",1,Op("DDY",1,distance))),C(.002f));
  return Sub(C(1),Op("Smoothstep",3,C(width),Add(C(width),aa),Op("Absolute",1,distance)));
 }
 public static string CreateRune()
 {
  Begin(true,true,true);
  // Native target, nodes and blackboard properties; no Custom Function source.
  var target=((IEnumerable)Get(graph,"activeTargets")).Cast<object>().First();
  EnumSet(target,"alphaMode","Additive");Set(target,"castShadows",false);Set(graph,"path","Cultivation/Effects");
  var uv=N("UV");var x=Sub(Mul(Split(uv,0),C(2)),C(1));var y=Sub(Mul(Split(uv,1),C(2)),C(1));
  var r=Op("Length",1,Combine(x,y,C(0)));var angle=Op("Arctangent2",2,y,x);
  var phase=Prop("Local effect time","_Phase",0f);var speed=Prop("Ripple speed","_RingSpeed",.25f);
  var tint=Prop("Jade emission","_BaseColor",new Color(.25f,1.3f,.78f));EnumSet(Get(tint.node,"property"),"colorMode","HDR");
  var gold=Prop("Gold emission","_GoldColor",new Color(1.2f,.72f,.24f));EnumSet(Get(gold.node,"property"),"colorMode","HDR");
  var ring=Add(Stroke(Sub(r,C(.89f)),.004f),Mul(Stroke(Sub(r,C(.79f)),.0025f),C(.5f)));
  var rotating=Add(angle,Mul(phase,C(.11f)));
  var petals=Add(C(.56f),Mul(Op("Cosine",1,Mul(rotating,C(4))),C(.105f)));
  var flower=Mul(Stroke(Sub(r,petals),.004f),C(.7f));
  var marks=Mul(Stroke(Op("Sine",1,Mul(angle,C(8))),.065f),Mul(Smooth(.81f,.825f,r),Sub(C(1),Smooth(.858f,.87f,r))));
  var orbitRadius=Add(C(.12f),Mul(Op("Fraction",1,Mul(phase,speed)),C(.57f)));
  var ripple=Mul(Stroke(Sub(r,orbitRadius),.008f),Mul(Sub(C(1),Smooth(.48f,.7f,r)),C(.28f)));
  var main=Add(Add(ring,flower),ripple);var intensity=Prop("Visibility","_Intensity",1f);
  var mask=Sat(Mul(Add(main,marks),intensity));
  // Visibility multiplies alpha only; the previous graph squared its fade by
  // multiplying both colour and alpha, making most of the fade invisible.
  Output("BaseColor",Lerp(tint,gold,Sat(marks)));Output("Alpha",mask);
  Save("QiRune","Assets/_Project/Shaders/Effects/");AssetDatabase.Refresh();
  var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Shaders/Effects/QiRune.shadergraph");
  if(!shader||ShaderUtil.ShaderHasError(shader))throw new Exception("Rune graph failed to compile");
  var material=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Resources/Effects/QiRune.mat");
  material.shader=shader;material.SetFloat("_Intensity",1);material.SetFloat("_RingSpeed",.25f);material.SetColor("_GoldColor",new Color(1.2f,.72f,.24f));EditorUtility.SetDirty(material);AssetDatabase.SaveAssets();
  return "Native jade-and-gold sigil: filtered strokes, slow petals, local ripple phase, linear fade.";
 }
 static void Surface(bool character)
 {
  Begin(twoSided:true);
  var map=Prop("Albedo or palette","_BaseMap",null,"Texture2D");var tint=Prop("Tint","_BaseColor",Color.white);
  var albedo=Mul(Sample(map),tint);
  if(!character)
  {
   var vertex=N("VertexColor");albedo=Mul(albedo,Lerp(C(1),vertex,Prop("Vertex colour blend","_VertexColor",0f)));
   var normal=N("NormalVector");var pos=Position("World");
   var patches=Noise(Combine(Split(pos,0),Split(pos,2),C(0)),.7f);
   var moss=Mul(Smooth(.35f,.83f,Add(Split(normal,1),Mul(Sub(patches,C(.5f)),C(.24f)))),Prop("Upward moss","_Moss",0f));
   albedo=Lerp(albedo,Mul(albedo,Prop("Moss tint","_MossTint",new Color(.69f,1.12f,.59f))),moss);
   var wind=Prop("Wind sway","_Wind",0f);var time=N("Time");
   var wave=Op("Sine",1,Add(Add(Mul(Split(pos,0),C(.65f)),Mul(Split(pos,2),C(.38f))),Mul(time,C(1.3f))));
   var displacement=Mul(Mul(wave,wind),Split(vertex,3));
   Output("Position",Transform(Add(pos,Combine(Mul(displacement,C(.75f)),C(0),Mul(displacement,C(.35f)))),"World","Object"));
  }
  else
  {
   // Gentle rim and controlled surface polish support the silhouette without flat ambient shading.
   var rim=Mul(Fresnel(3),Prop("Rim strength","_RimStrength",.045f));
   Output("Emission",Add(Prop("Combat / Qi emission","_EmissionColor",Color.black),Mul(rim,Prop("Rim tint","_RimColor",new Color(.4f,.55f,.65f)))));
  }
  Output("BaseColor",albedo);Output("Metallic",Prop("Metallic","_Metallic",0f));Output("Smoothness",Prop("Surface polish","_Smoothness",character?.24f:.2f));
  Save(character?"CharacterSurface":"LandscapeSurface");
 }
 static void Meadow()
 {
  Begin(twoSided:true);var pos=Position("World");var uv=N("UV");var vertex=N("VertexColor");var time=N("Time");
  var camera=N("Camera");var distance=Op("Distance",2,pos,camera);var fade=Sub(C(1),Smooth(65,95,distance));
  var wave=Op("Sine",1,Add(Add(Mul(Split(pos,0),C(.48f)),Mul(Split(pos,2),C(.27f))),Mul(time,C(1.7f))));
  var tip=Split(uv,1);var bend=Mul(Mul(Mul(wave,Prop("Wind strength","_Wind",.16f)),Mul(tip,tip)),fade);
  var lower=Mul(Mul(Split(uv,0),Sub(C(1),fade)),C(-1));
  Output("Position",Transform(Add(pos,Combine(Mul(bend,C(.8f)),lower,Mul(bend,C(.4f)))),"World","Object"));
  // Generated grass has no baked normal array; an upward normal gives stable soft lighting.
  Output("Normal",TransformNormalUp());
  Output("BaseColor",vertex);Output("Smoothness",C(.05f));Output("Emission",Mul(vertex,Prop("Leaf translucency","_Translucency",.2f)));Save("MeadowWind");
 }
 static Pin TransformNormalUp(){return Combine(C(0),C(1),C(0));}
 static void Gate()
 {
  Begin(true,true,true);var uv=N("UV");var time=N("Time");var p=Sub(Mul(uv,C(2)),C(1));var xy=Combine(Split(p,0),Split(p,1),C(0));var radius=Op("Length",1,xy);
  var phase=Add(Mul(radius,C(24)),Mul(time,Prop("Flow speed","_FlowSpeed",1.5f)));
  var waves=Op("Power",2,Add(C(.5f),Mul(Op("Sine",1,phase),C(.5f))),C(6));
  var rim=Sub(C(1),Smooth(.01f,.07f,Op("Absolute",1,Sub(radius,C(.83f)))));
  var edge=Sub(C(1),Smooth(.72f,1,radius));
  Output("BaseColor",Mul(Prop("Qi colour","_Color",new Color(.16f,.8f,.64f)),Add(C(.45f),Add(Mul(waves,C(.8f)),Mul(rim,C(1.5f))))));
  Output("Alpha",Sat(Add(Mul(edge,Add(C(.22f),Mul(waves,C(.3f)))),Mul(rim,C(.7f)))));Save("RealmPortal");
 }
 static void Water()
 {
  Begin(twoSided:true);var pos=Position("World");var xz=Combine(Split(pos,0),Split(pos,2),C(0));
  var uv=Add(Op("Divide",2,xz,Prop("Realm width","_RealmSize",400f)),C(.5f));
  var height=Split(Sample(Prop("Terrain height data","_RealmHeightmap",null,"Texture2D"),uv),0);
  var depth=Op("Maximum",2,Sub(Prop("Water elevation","_WaterHeight",4f),height),C(0));
  var shallow=Prop("Shallow jade","_ShallowColor",new Color(.16f,.43f,.39f));var deep=Prop("Deep water","_DeepColor",new Color(.035f,.13f,.18f));
  var blend=Sub(C(1),Op("Exponential",1,Mul(depth,C(-.36f))));
  var time=N("Time");var phase=Add(Mul(Split(pos,0),C(1.3f)),Add(Mul(Split(pos,2),C(.8f)),Mul(time,C(.65f))));
  var wave=Op("Sine",1,phase);var foam=Mul(Sub(C(1),Smooth(.08f,.65f,depth)),Add(C(.5f),Mul(wave,C(.2f))));
  var water=Lerp(shallow,deep,blend);water=Lerp(water,Prop("Shore foam","_FoamColor",new Color(.65f,.79f,.68f)),foam);
  Output("BaseColor",water);Output("Smoothness",C(.86f));Output("Metallic",C(.08f));
  var ripple=N("NormalFromHeight");Link(Mul(wave,C(.06f)),ripple.node,0);Link(C(.2f),ripple.node,2);Output("NormalTS",new Pin(ripple.node,1));
  Output("Emission",Mul(Fresnel(4),Prop("Sky reflection tint","_EmissionColor",new Color(.08f,.12f,.14f))));Save("RealmWater");
 }
 public static string Create()
 {
  Directory.CreateDirectory(Folder);Surface(true);Surface(false);Meadow();Gate();Water();AssetDatabase.Refresh();return "Five native-node Shader Graphs authored.";
 }
 public static string CreateHover()
 {
  Directory.CreateDirectory(Folder);Begin(true,true);
  var pos=Position("World");var normal=N("NormalVector");
  Output("Position",Transform(Add(pos,Mul(normal,Prop("Surface offset","_Offset",.004f))),"World","Object"));
  var rim=Fresnel(2.4f);var time=N("Time");var pulse=Add(C(.92f),Mul(Op("Sine",1,Mul(time,C(2.2f))),C(.08f)));
  Output("BaseColor",Prop("Jade highlight","_HoverColor",new Color(.25f,1f,.72f)));
  Output("Alpha",Mul(Add(Prop("Surface wash","_Wash",.055f),Mul(rim,Prop("Edge strength","_Edge",.85f))),pulse));
  Save("MachineHover");AssetDatabase.Refresh();
  var shader=AssetDatabase.LoadAssetAtPath<Shader>(Folder+"MachineHover.shadergraph");if(!shader||ShaderUtil.ShaderHasError(shader))throw new Exception("Hover graph failed");
  const string path="Assets/_Project/Resources/JadeWorkshop/BuildHover.mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);if(!mat){mat=new Material(shader);AssetDatabase.CreateAsset(mat,path);}else mat.shader=shader;
  mat.SetColor("_HoverColor",new Color(.25f,1f,.72f));mat.SetFloat("_Offset",.004f);mat.SetFloat("_Wash",.055f);mat.SetFloat("_Edge",.85f);EditorUtility.SetDirty(mat);AssetDatabase.SaveAssets();return "Native-node MachineHover Shader Graph and shared build-hover material created.";
 }
 public static string Migrate()
 {
  var result=new System.Text.StringBuilder();
  foreach(var guid in AssetDatabase.FindAssets("t:Material",new[]{"Assets/_Project"}))
  {
   string path=AssetDatabase.GUIDToAssetPath(guid);if(!path.EndsWith(".mat"))continue;
   var mat=AssetDatabase.LoadAssetAtPath<Material>(path);string old=mat.shader.name,newGraph=null;
   if(old=="Cultivation/Painterly Surface")newGraph=path.Contains("PrisonAlchemist")?"CharacterSurface":path.Contains("/RealmVisuals/")?"LandscapeSurface":"BUILTIN";
   else if(old=="Cultivation/Meadow")newGraph="MeadowWind";
   else if(old=="Cultivation/Realm Water")newGraph="RealmWater";
   else if(old=="Cultivation/Realm Gate")newGraph="RealmPortal";
   if(newGraph==null)continue;
   var shader=newGraph=="BUILTIN"?Shader.Find("Universal Render Pipeline/Lit"):AssetDatabase.LoadAssetAtPath<Shader>(Folder+newGraph+".shadergraph");
   if(!shader||ShaderUtil.ShaderHasError(shader))throw new Exception("Graph import error: "+newGraph);
   var color=mat.HasProperty("_BaseColor")?mat.GetColor("_BaseColor"):Color.white;
   var map=mat.HasProperty("_BaseMap")?mat.GetTexture("_BaseMap"):null;
   mat.shader=shader;if(mat.HasProperty("_BaseColor"))mat.SetColor("_BaseColor",color);if(map&&mat.HasProperty("_BaseMap"))mat.SetTexture("_BaseMap",map);
   if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",newGraph=="RealmWater"?.86f:.23f);
   if(mat.HasProperty("_RimStrength"))mat.SetFloat("_RimStrength",.045f);
   EditorUtility.SetDirty(mat);result.AppendLine(path+" -> "+newGraph);
  }
  AssetDatabase.SaveAssets();File.WriteAllText("ArtSource/shader-migration.txt",result.ToString());return result.ToString();
 }
}
