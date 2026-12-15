using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEditor;

// Editable native graphs. A small URP lighting bridge exposes shadow and ambient inputs.
public static class AlchemistGraphs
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
  if(unlit)Set(Get(target,"activeSubTarget"),"keepLightingVariants",true);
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
 static Pin Vec(float x,float y,float z=0)=>Combine(C(x),C(y),C(z));
 static Pin RGB(Pin x)=>Combine(Split(x,0),Split(x,1),Split(x,2));
 static Pin Normal(string space)
 {var n=N("NormalVector");T(NS+"GeometryNode").GetField("m_Space",F).SetValue(n.node,Enum.Parse(Get(n.node,"space").GetType(),space));return n;}
 static Pin NormalTransform(Pin normal)
 {var p=Transform(normal,"Tangent","World");EnumSet(p.node,"conversionType","Normal");return p;}
 static Pin Light(Pin normal)
 {
  var n=N("CustomFunction");EnumSet(n.node,"sourceType","File");Set(n.node,"functionName","AtelierLighting");
  Set(n.node,"functionSource",AssetDatabase.AssetPathToGUID(Folder+"AlchemistLighting.hlsl"));
  void Slot(int id,string name,bool output,bool scalar=false)
  {
   var slotType=Enum.Parse(T("UnityEditor.Graphing.SlotType"),output?"Output":"Input");var stage=Enum.Parse(T(NS+"ShaderStageCapability"),"Fragment");
   object slot=scalar?Activator.CreateInstance(T(NS+"Vector1MaterialSlot"),new object[]{id,name,name,slotType,0f,stage,null,false,false}):Activator.CreateInstance(T(NS+"Vector3MaterialSlot"),new object[]{id,name,name,slotType,Vector3.zero,stage,null,null,null,false});
   Call(n.node,"AddSlot",slot,true);
  }
  Slot(0,"PositionWS",false);Slot(1,"NormalWS",false);Slot(2,"Direction",true);Slot(3,"Color",true);Slot(4,"Shadow",true,true);Slot(5,"Ambient",true);
  Link(Position("World"),n.node,0);Link(normal,n.node,1);return n;
 }
 static Pin SoftStep(Pin edge,Pin value,float width=.018f)=>Op("Smoothstep",3,Sub(edge,C(width)),Add(edge,C(width)),value);
 static void Character()
 {
  Begin(unlit:true,twoSided:true);
  var tint=Prop("Tint","_BaseColor",Color.white);var albedo=Mul(Mul(RGB(Sample(Prop("Painted 4K atlas","_BaseMap",null,"Texture2D"))),RGB(tint)),RGB(N("VertexColor")));
  var faceForward=Prop("Animated face forward","_FaceForward",new Vector4(0,0,-1,0),"Vector3");var faceRight=Prop("Animated face right","_FaceRight",new Vector4(1,0,0,0),"Vector3");
  var faceAmount=Mul(Split(N("VertexColor"),3),Prop("Use painted face mask","_FaceMaskEnabled",0f));
  var inkUV=N("UV");EnumSet(inkUV.node,"uvChannel","UV2");
  var inkRegion=Sub(C(1),Op("Step",2,C(.04f),Op("Distance",2,Combine(Split(inkUV,0),Split(inkUV,1),C(0)),Vec(.625f,.625f))));
  albedo=Lerp(albedo,Mul(Prop("Facial ink","_FacialInkColor",new Color(.008f,.019f,.026f)),RGB(tint)),Mul(faceAmount,inkRegion));
  var detail=Sample(Prop("High to low tangent normals","_NormalMap",null,"Texture2D"));EnumSet(detail.node,"textureType","Normal");
  var normal=NormalTransform(Op("NormalStrength",2,detail,Prop("Surface detail strength","_NormalStrength",.45f)));
  normal=Op("Normalize",1,Lerp(normal,faceForward,faceAmount));
  var light=Light(normal);var direction=new Pin(light.node,2);var lightColor=new Pin(light.node,3);var shadow=new Pin(light.node,4);var ambient=new Pin(light.node,5);
  var ndl=Op("DotProduct",2,normal,direction);var band=Smooth(.065f,.105f,ndl);
  var faceUV=N("UV");EnumSet(faceUV.node,"uvChannel","UV1");
  var u=Split(faceUV,0);var mirror=Op("Step",2,C(0),Op("DotProduct",2,faceRight,direction));
  var faceMask=Split(Sample(Prop("Cheek contour light mask","_FaceLightMap",null,"Texture2D"),Combine(Lerp(u,Sub(C(1),u),mirror),Split(faceUV,1),C(0))),0);
  var threshold=Sub(C(.5f),Mul(Op("DotProduct",2,faceForward,Op("Normalize",1,Combine(Split(direction,0),C(0),Split(direction,2)))),C(.5f)));
  var faceBand=SoftStep(threshold,faceMask);
  band=Lerp(band,faceBand,faceAmount);
  var visibility=Lerp(C(1),Smooth(.18f,.5f,shadow),Prop("Cast shadow strength","_ShadowStrength",.78f));visibility=Lerp(visibility,Add(C(.78f),Mul(visibility,C(.22f))),faceAmount);band=Mul(band,visibility);
  var environment=Op("Minimum",2,Add(Add(Mul(lightColor,C(.64f)),Mul(ambient,C(.55f))),C(.20f)),C(1.35f));
  var shade=Mul(Prop("Coloured shadow","_ShadowTone",new Color(.52f,.61f,.74f)),Add(C(.85f),Mul(ambient,C(.25f))));
  var surface=Sample(Prop("Skin metal AO polish","_SurfaceMap",null,"Texture2D"));
  var skinShade=Prop("Warm coral skin shadow","_SkinShadowTone",new Color(.91f,.612f,.510f));
  // Face islands include dark lashes and brows. Keep graphic ink separate from
  // the skin shadow, and avoid seams from the surface atlas's skin channel.
  var regions=N("UV");EnumSet(regions.node,"uvChannel","UV2");
  var skinRegion=Sub(C(1),Op("Step",2,C(.04f),Op("Distance",2,Combine(Split(regions,0),Split(regions,1),C(0)),Vec(.625f,.125f))));
  var skinMask=Lerp(Split(surface,0),skinRegion,faceAmount);
  var lit=Mul(Mul(albedo,Lerp(shade,environment,band)),Lerp(Split(surface,2),C(1),faceAmount));
  lit=Lerp(lit,Mul(skinShade,Add(C(.85f),Mul(ambient,C(.25f)))),Mul(skinMask,Sub(C(1),band)));
  // A small skin fill keeps the face legible while retaining the graphic shadow edge.
  lit=Add(lit,Mul(albedo,Mul(skinMask,Prop("Skin fill","_SkinFill",.075f))));
  var view=N("ViewDirection");var half=Op("Normalize",1,Add(view,direction));
  var spec=Op("Power",2,Sat(Op("DotProduct",2,normal,half)),Lerp(C(18),C(96),Mul(Split(surface,3),Prop("Surface polish","_Smoothness",1f))));
  var specBand=Smooth(.55f,.67f,spec);var specAmount=Lerp(Mul(C(.015f),Op("Power",2,Split(surface,3),C(3))),C(.32f),Split(surface,1));
  var highlight=Mul(Mul(Mul(specBand,specAmount),band),lightColor);
  var rim=Mul(Mul(Fresnel(4),Prop("Fine sky rim","_RimStrength",.018f)),Prop("Rim tint","_RimColor",new Color(.29f,.43f,.51f)));
  Output("BaseColor",Add(Add(Add(lit,highlight),rim),Prop("Combat emission","_EmissionColor",Color.black)));Output("Alpha",C(1));Save("AnimeCharacter");
 }
 static void Outline()
 {
  Begin(unlit:true);var targets=(IEnumerable)Get(graph,"activeTargets");var target=targets.Cast<object>().First();EnumSet(target,"renderFace","Back");Set(target,"castShadows",false);
  var uv=N("UV");EnumSet(uv.node,"uvChannel","UV2");
  var facialHair=Mul(Split(N("VertexColor"),3),Sub(C(1),Op("Step",2,C(.04f),Op("Distance",2,Combine(Split(uv,0),Split(uv,1),C(0)),Vec(.625f,.625f)))));
  // Tiny facial ink meshes already have authored strokes. Inflating their hull
  // produces a second detached line with skin showing through it.
  var width=Mul(Prop("Fine contour width in metres","_OutlineWidth",.0019f),Sub(C(1),facialHair));
  Output("Position",Add(Position("Object"),Mul(Normal("Object"),width)));
  Output("BaseColor",Add(Mul(Prop("Contour ink","_OutlineColor",new Color(.009f,.018f,.020f)),RGB(Prop("Combat tint","_BaseColor",Color.white))),Prop("Combat emission","_EmissionColor",Color.black)));Output("Alpha",C(1));Save("AlchemistOutline");
 }
 static void EyeLens()
 {
  Begin(unlit:true,transparent:true);var target=((IEnumerable)Get(graph,"activeTargets")).Cast<object>().First();Set(target,"castShadows",false);
  var normal=Normal("World");var light=Light(normal);var half=Op("Normalize",1,Add(N("ViewDirection"),new Pin(light.node,2)));
  var gloss=Smooth(.46f,.7f,Op("Power",2,Sat(Op("DotProduct",2,normal,half)),C(120)));
  Output("BaseColor",Add(Mul(Prop("Moisture tint","_BaseColor",new Color(.83f,.94f,1)),new Pin(light.node,3)),Prop("Combat emission","_EmissionColor",Color.black)));
  Output("Alpha",Add(C(.015f),Add(Mul(gloss,C(.52f)),Mul(Fresnel(5),C(.035f)))));Save("AlchemistEyeLens");
 }
 public static string Create()
 {
  AssetDatabase.ImportAsset(Folder+"AlchemistLighting.hlsl",ImportAssetOptions.ForceSynchronousImport);Character();Outline();EyeLens();AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
  ShaderUtil.allowAsyncCompilation=false;
  foreach(var name in new[]{"AnimeCharacter","AlchemistOutline","AlchemistEyeLens"})
  {var s=AssetDatabase.LoadAssetAtPath<Shader>(Folder+name+".shadergraph");if(!s||ShaderUtil.ShaderHasError(s))throw new Exception(name+": "+string.Join("; ",ShaderUtil.GetShaderMessages(s).Select(m=>m.message)));}
  return "Three editable graphs compiled: shadow-aware anime surface, fine contour and transparent eye moisture.";
 }
}






