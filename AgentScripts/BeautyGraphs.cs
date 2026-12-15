using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEditor;

// Native Shader Graph nodes only: no opaque Custom Function/HLSL blocks.
public static class BeautyGraphs
{
 const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
 const string NS="UnityEditor.ShaderGraph.";
 public const string Folder="Assets/_Project/Shaders/Beauty/";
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
 static void Begin(bool unlit=false,bool transparent=false,bool twoSided=false,bool clip=false)
 {
  graph=New(NS+"GraphData");sequence=0;Call(graph,"AddContexts");
  var target=New("UnityEditor.Rendering.Universal.ShaderGraph.UniversalTarget");
  Call(target,"TrySetActiveSubTarget",T("UnityEditor.Rendering.Universal.ShaderGraph.Universal"+(unlit?"Unlit":"Lit")+"SubTarget"));
  if(transparent)EnumSet(target,"surfaceType","Transparent");if(twoSided)EnumSet(target,"renderFace","Both");
  if(clip)Set(target,"alphaClip",true);
  var ts=Array.CreateInstance(T(NS+"Target"),1);ts.SetValue(target,0);
  string[] names=unlit?new[]{"VertexDescription.Position","VertexDescription.Normal","VertexDescription.Tangent","SurfaceDescription.BaseColor","SurfaceDescription.Alpha"}:new[]{"VertexDescription.Position","VertexDescription.Normal","VertexDescription.Tangent","SurfaceDescription.BaseColor","SurfaceDescription.NormalTS","SurfaceDescription.Metallic","SurfaceDescription.Smoothness","SurfaceDescription.Emission","SurfaceDescription.Occlusion"};
  if(clip)names=names.Concat(new[]{"SurfaceDescription.Alpha","SurfaceDescription.AlphaClipThreshold"}).ToArray();
  var descriptors=names.Select(n=>{var a=n.Split('.');return T(NS+"BlockFields").GetNestedType(a[0],F).GetField(a[1],F).GetValue(null);}).ToArray();
  var bs=Array.CreateInstance(descriptors[0].GetType(),descriptors.Length);for(int i=0;i<descriptors.Length;i++)bs.SetValue(descriptors[i],i);
  Call(graph,"InitializeOutputs",ts,bs);Call(graph,"AddCategory",T(NS+"CategoryData").GetMethod("DefaultCategory",F).Invoke(null,new object[]{null}));Set(graph,"path","Cultivation/Beauty");
 }
 static void Save(string name,string folder=null)
 {
  float x=(sequence/10+1)*310-1400;Set(Get(graph,"vertexContext"),"position",new Vector2(x,-100));Set(Get(graph,"fragmentContext"),"position",new Vector2(x,400));Call(graph,"ValidateGraph");
  var json=(string)T(NS+"Serialization.MultiJson").GetMethod("Serialize",F).Invoke(null,new[]{graph});File.WriteAllText((folder??Folder)+name+".shadergraph",json);
 }
 static Pin Div(Pin a,Pin b)=>Op("Divide",2,a,b);
 static Pin Sin(Pin x)=>Op("Sine",1,x);
 static Pin Min(Pin a,Pin b)=>Op("Minimum",2,a,b);
 static Pin Vec(float x,float y,float z=0)=>Combine(C(x),C(y),C(z));
 static Pin XZ(Pin p)=>Combine(Split(p,0),Split(p,2),C(0));
 static Pin Bump(Pin height,Pin strength)
 {var n=N("NormalFromHeight");Link(height,n.node,0);Link(strength,n.node,2);return new Pin(n.node,1);}
 static void Water()
 {
  Begin(twoSided:true,clip:true);
  var pos=Position("World");var xz=XZ(pos);var time=N("Time");
  var origin=Prop("Terrain origin","_TerrainOrigin",Vector4.zero,"Vector4");
  var size=Prop("Terrain width / length","_TerrainSize",new Vector4(1000,1000,0,0),"Vector4");
  var uv=Div(Sub(xz,XZ(origin)),Combine(Split(size,0),Split(size,1),C(1)));
  var height=Split(Sample(Prop("Terrain height","_RealmHeightmap",null,"Texture2D"),uv),0);
  var depth=Sub(Prop("Water elevation","_WaterHeight",3f),height);
  var bounds=Prop("Lake centre and radii","_LakeBounds",new Vector4(435,205,43,29),"Vector4");
  var local=Div(Sub(xz,Combine(Split(bounds,0),Split(bounds,1),C(0))),Combine(Split(bounds,2),Split(bounds,3),C(1)));
  var angle=Op("Arctangent2",2,Split(local,1),Split(local,0));
  var radius=Mul(Op("Length",1,local),Add(C(1),Add(Mul(Sin(Mul(angle,C(3))),C(.075f)),Mul(Sin(Add(Mul(angle,C(7)),C(.6f))),C(.025f)))));
  Output("Alpha",Min(Sub(depth,C(.015f)),Sub(C(1.06f),radius)));Output("AlphaClipThreshold",C(0));
  // Two crossing flow scales remove parallel stripe patterns and give small broken highlights.
  var flow1=Noise(Add(xz,Mul(time,Vec(.13f,-.09f))),.48f);
  var flow2=Noise(Add(xz,Mul(time,Vec(-.16f,.18f))),1.25f);
  var ripple=Prop("Interaction ring","_Ripple",new Vector4(0,0,-1000,0),"Vector4");
  var age=Sub(time,Split(ripple,2));
  var ringRadius=Sub(Op("Distance",2,xz,Combine(Split(ripple,0),Split(ripple,1),C(0))),Mul(age,C(1.7f)));
  var ring=Mul(Sub(C(1),Smooth(.035f,.12f,Op("Absolute",1,ringRadius))),Mul(Sat(Sub(C(1),Div(age,C(2.5f)))),Mul(Op("Step",2,C(0),age),Split(ripple,3))));
  var wave=Add(Mul(Sub(flow1,C(.5f)),C(.08f)),Mul(Sub(flow2,C(.5f)),C(.026f)));
  Output("NormalTS",Bump(Add(wave,Mul(ring,C(.008f))),Prop("Ripple normal strength","_NormalStrength",1.4f)));
  // Vertex waves are low and vanish at the bank to keep the physical surface close to its visual level.
  var sway=Mul(Sin(Add(Mul(Split(pos,0),C(.5f)),Add(Mul(Split(pos,2),C(.36f)),Mul(time,C(.7f))))),Prop("Wave height","_WaveStrength",.025f));
  Output("Position",Transform(Add(pos,Combine(C(0),sway,C(0))),"World","Object"));
  var shallow=Prop("Shallow turquoise","_ShallowColor",new Color(.18f,.49f,.40f));
  var deep=Prop("Deep jade","_DeepColor",new Color(.035f,.20f,.22f));
  var water=Lerp(shallow,deep,Sub(C(1),Op("Exponential",1,Mul(depth,C(-.64f)))));
  var foam=Mul(Sub(C(1),Smooth(.045f,.48f,depth)),Lerp(C(.25f),C(.55f),flow2));
  water=Lerp(water,Prop("Foam tint","_FoamColor",new Color(.72f,.85f,.72f)),Sat(Add(foam,Mul(ring,C(.3f)))));
  Output("BaseColor",water);Output("Metallic",C(.06f));Output("Smoothness",Prop("Reflection polish","_Smoothness",.86f));
  Output("Emission",Mul(Fresnel(4),Prop("Sky rim tint","_SkyTint",new Color(.055f,.095f,.11f))));
  Save("JadeLake");
 }
 static void Nature(bool stone)
 {
  Begin(twoSided:true);var pos=Position("World");var xz=XZ(pos);var tint=Prop("Surface colour","_BaseColor",new Color(.3f,.5f,.25f));
  var patch=Noise(xz,stone?2.6f:3.2f);var broad=Noise(xz,.42f);
  var albedo=Mul(tint,Lerp(C(.82f),C(1.12f),patch));
  if(stone)
  {
   var normal=N("NormalVector");
   var moss=Mul(Smooth(.32f,.84f,Add(Split(normal,1),Mul(Sub(broad,C(.5f)),C(.25f)))),Prop("Moss coverage","_Moss",.65f));
   albedo=Lerp(albedo,Prop("Moss colour","_MossColor",new Color(.27f,.39f,.18f)),moss);
   Output("NormalTS",Bump(patch,Prop("Stone grain","_Grain",.035f)));
  }
  else
  {
   var time=N("Time");var vertex=N("VertexColor");var tip=Split(vertex,3);
   var wind=Mul(Mul(Sin(Add(Mul(Split(pos,0),C(.67f)),Add(Mul(Split(pos,2),C(.43f)),Mul(time,C(1.25f))))),Prop("Wind","_Wind",.07f)),tip);
   Output("Position",Transform(Add(pos,Combine(wind,Mul(wind,C(.13f)),Mul(wind,C(.4f)))),"World","Object"));
   Output("Emission",Mul(tint,Prop("Soft leaf transmission","_Transmission",.08f)));
  }
  Output("BaseColor",albedo);Output("Smoothness",C(stone?.18f:.23f));Output("Metallic",C(0));
  Save(stone?"WeatheredStone":"LivingFoliage");
 }
 static void Character()
 {
  Begin(twoSided:true);var map=Prop("Unwrapped painted surface","_BaseMap",null,"Texture2D");var tint=Prop("Tint","_BaseColor",Color.white);
  var albedo=Mul(Mul(Sample(map),tint),N("VertexColor"));
  var normal=N("NormalVector");var light=N("MainLightDirection");
  var band=Smooth(-.12f,.42f,Op("DotProduct",2,normal,light));
  var shadow=Prop("Cool shadow tone","_ShadowTone",new Color(.82f,.85f,.94f));
  Output("BaseColor",Mul(albedo,Lerp(shadow,C(1),band)));
  var surface=Sample(Prop("Skin / metal / occlusion / polish","_SurfaceMap",null,"Texture2D"));
  var skin=Split(surface,0);
  var fill=Mul(albedo,Lerp(Prop("Soft cloth fill","_ClothFill",.12f),Prop("Soft skin fill","_SkinFill",.26f),skin));
  var rim=Mul(Mul(Fresnel(3.5f),Prop("Rim strength","_RimStrength",.035f)),Prop("Rim colour","_RimColor",new Color(.42f,.55f,.68f)));
  Output("Emission",Add(Add(fill,rim),Prop("Combat / Qi emission","_EmissionColor",Color.black)));
  var detail=Sample(Prop("Tangent surface detail","_NormalMap",null,"Texture2D"));EnumSet(detail.node,"textureType","Normal");
  Output("NormalTS",Op("NormalStrength",2,detail,Prop("Detail strength","_NormalStrength",.65f)));
  Output("Occlusion",Split(surface,2));Output("Metallic",Split(surface,1));
  Output("Smoothness",Mul(Split(surface,3),Prop("Surface polish","_Smoothness",1f)));Save("AnimeCharacter");
 }
 public static string CharacterOnly()
 {
  Character();AssetDatabase.ImportAsset(Folder+"AnimeCharacter.shadergraph",ImportAssetOptions.ForceSynchronousImport);
  var shader=AssetDatabase.LoadAssetAtPath<Shader>(Folder+"AnimeCharacter.shadergraph");
  if(!shader||ShaderUtil.ShaderHasError(shader))throw new Exception("Character surface graph failed");
  return "Native character Shader Graph: painted albedo, tangent normals, skin fill, metal, occlusion and surface polish.";
 }
 static void Ore()
 {
  Begin();var tint=Prop("Ore tint","_BaseColor",new Color(.4f,.6f,.8f));var pos=Position("World");var grain=Noise(XZ(pos),12);
  Output("BaseColor",Mul(tint,Lerp(C(.72f),C(1.08f),grain)));
  Output("Metallic",Prop("Metal content","_Metallic",.5f));Output("Smoothness",Prop("Facet polish","_Smoothness",.42f));
  Output("Emission",Add(Prop("Depletion-aware glow","_EmissionColor",Color.black),Mul(Mul(tint,Fresnel(5)),Prop("Crystal rim","_CrystalRim",.06f))));Save("OreCrystal");
 }
 public static string Create()
 {
  Directory.CreateDirectory(Folder);Water();Nature(false);Nature(true);Character();Ore();AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
  ShaderUtil.allowAsyncCompilation=false;
  foreach(var name in new[]{"JadeLake","LivingFoliage","WeatheredStone","AnimeCharacter","OreCrystal"})
  {var shader=AssetDatabase.LoadAssetAtPath<Shader>(Folder+name+".shadergraph");if(!shader||!shader.isSupported||ShaderUtil.ShaderHasError(shader))throw new Exception("Shader Graph failed: "+name);}
  return "Five native-node Shader Graphs compiled: lake, living foliage, weathered stone, anime character and ore facets.";
 }
}
