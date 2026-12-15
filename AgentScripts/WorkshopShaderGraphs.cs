using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEditor;

// Uses the installed Shader Graph editor API, including its serializer, to author editable graphs.
public static class WorkshopShaderGraphs
{
    const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    static Type T(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).First(t => t != null);
    static object New(string name) => Activator.CreateInstance(T(name), true);
    static object Get(object o, string n) => o.GetType().GetProperty(n, Flags)?.GetValue(o) ?? o.GetType().GetField(n, Flags)?.GetValue(o);
    static void Set(object o, string n, object v) { var p = o.GetType().GetProperty(n, Flags); if(p != null) p.SetValue(o,v); else o.GetType().GetField(n,Flags).SetValue(o,v); }
    static object Call(object o, string n, params object[] args)
    {
        var methods = o.GetType().GetMethods(Flags).Where(m => m.Name == n && !m.IsGenericMethod && m.GetParameters().Length == args.Length);
        var method = methods.First(m => m.GetParameters().Select((p,i) => args[i] == null || p.ParameterType.IsInstanceOfType(args[i])).All(b => b));
        return method.Invoke(o,args);
    }
    static object graph;
    static int row;
    static object Node(string name, float x = -500, float y = float.NaN)
    {
        var node = New("UnityEditor.ShaderGraph." + name);
        Call(graph,"AddNode",node);
        var draw = Get(node,"drawState");
        Set(draw,"position",new Rect(x,float.IsNaN(y)?row++*135:y,220,120));
        Set(node,"drawState",draw);
        return node;
    }
    static object Property(string name, string reference, object value)
    {
        var p = New("UnityEditor.ShaderGraph.Internal." + (value is Color ? "ColorShaderProperty" : "Vector1ShaderProperty"));
        Set(p,"displayName",name); Set(p,"overrideReferenceName",reference); Set(p,"value",value);
        if(value is Color && reference == "_EmissionColor") Set(p,"colorMode",Enum.Parse(p.GetType().GetProperty("colorMode").PropertyType,"HDR"));
        Call(graph,"AddGraphInput",p,-1);
        var node = Node("PropertyNode",-1150);
        Set(node,"property",p);
        return node;
    }
    static void Link(object from,int output,object to,int input) => Call(graph,"Connect",Call(from,"GetSlotReference",output),Call(to,"GetSlotReference",input));
    static object Block(string name)
    {
        var method=graph.GetType().GetMethods().First(m=>m.Name=="GetNodes"&&m.IsGenericMethod).MakeGenericMethod(T("UnityEditor.ShaderGraph.BlockNode"));
        return ((IEnumerable)method.Invoke(graph,null)).Cast<object>().First(b=>((string)Get(b,"name")).EndsWith("."+name));
    }
    static void Build(string name, bool qi)
    {
        graph=New("UnityEditor.ShaderGraph.GraphData"); row=0;
        Call(graph,"AddContexts");
        var target=New("UnityEditor.Rendering.Universal.ShaderGraph.UniversalTarget");
        Call(target,"TrySetActiveSubTarget",T("UnityEditor.Rendering.Universal.ShaderGraph.UniversalLitSubTarget"));
        var targets=Array.CreateInstance(T("UnityEditor.ShaderGraph.Target"),1); targets.SetValue(target,0);
        string[] fields={"VertexDescription.Position","VertexDescription.Normal","VertexDescription.Tangent","SurfaceDescription.BaseColor","SurfaceDescription.NormalTS","SurfaceDescription.Metallic","SurfaceDescription.Smoothness","SurfaceDescription.Emission","SurfaceDescription.Occlusion"};
        var descriptors=fields.Select(f=> { var s=f.Split('.'); return T("UnityEditor.ShaderGraph.BlockFields").GetNestedType(s[0],Flags).GetField(s[1],Flags).GetValue(null); }).ToArray();
        var blocks=Array.CreateInstance(descriptors[0].GetType(),descriptors.Length); for(int i=0;i<descriptors.Length;i++)blocks.SetValue(descriptors[i],i);
        Call(graph,"InitializeOutputs",targets,blocks);
        Set(Get(graph,"vertexContext"),"position",new Vector2(900,-300));
        Set(Get(graph,"fragmentContext"),"position",new Vector2(900,180));
        var category=T("UnityEditor.ShaderGraph.CategoryData").GetMethod("DefaultCategory",Flags).Invoke(null,new object[]{null}); Call(graph,"AddCategory",category);
        Set(graph,"path","Cultivation/Workshop");
        var baseColor=Property("Glaze colour","_BaseColor",new Color(.12f,.39f,.31f));
        var accent=Property("Pigment variation","_AccentColor",new Color(.17f,.45f,.35f));
        var scale=Property("Pigment scale","_NoiseScale",12f);
        var metal=Property("Metallic","_Metallic",.25f);
        var smooth=Property("Glaze polish","_Smoothness",.48f);
        var emission=Property("Qi light colour","_EmissionColor",qi?new Color(.12f,1.4f,.8f):Color.black);
        var activity=Property("Production activity","_Activity",0f);
        var idle=Property("Dormant glow","_DormantGlow",qi?.16f:0f);
        var noise=Node("NoiseNode",-750,0); Link(scale,0,noise,1);
        var lerp=Node("LerpNode",-430,0); Link(baseColor,0,lerp,0);Link(accent,0,lerp,1);Link(noise,2,lerp,2);Link(lerp,3,Block("BaseColor"),0);
        Link(metal,0,Block("Metallic"),0);Link(smooth,0,Block("Smoothness"),0);
        var strength=Node("AddNode",-420,520);Link(activity,0,strength,0);Link(idle,0,strength,1);
        object energy=strength;
        if(qi)
        {
            var time=Node("TimeNode",-740,800);
            var amplitude=Property("Pulse depth","_PulseDepth",.2f);
            var baseline=Property("Pulse baseline","_PulseBase",.8f);
            var pulse=Node("MultiplyNode",-420,800);Link(time,1,pulse,0);Link(amplitude,0,pulse,1);
            var bias=Node("AddNode",-130,800);Link(pulse,2,bias,0);Link(baseline,0,bias,1);
            var workingPulse=Node("MultiplyNode",150,720);Link(activity,0,workingPulse,0);Link(bias,2,workingPulse,1);
            energy=Node("AddNode",420,720);Link(workingPulse,2,energy,0);Link(idle,0,energy,1);
        }
        var glow=Node("MultiplyNode",420,400);Link(emission,0,glow,0);Link(energy,2,glow,1);Link(glow,2,Block("Emission"),0);
        Call(graph,"ValidateGraph");
        var json=(string)T("UnityEditor.ShaderGraph.Serialization.MultiJson").GetMethod("Serialize",Flags).Invoke(null,new[]{graph});
        File.WriteAllText("Assets/_Project/Shaders/Workshop/"+name+".shadergraph",json);
    }
    public static string Create()
    {
        Directory.CreateDirectory("Assets/_Project/Shaders/Workshop");
        Build("WorkshopSurface",false);Build("WorkshopQi",true);AssetDatabase.Refresh();
        return "Authored two editable URP Lit Shader Graphs.";
    }
    public static string Materials()
    {
        var names=new[]{"Porcelain","Bronze","Iron","Stone","Wood","Qi","Ember","Ivory"};
        var colors=new[]{new Color(.12f,.39f,.31f),new Color(.57f,.32f,.12f),new Color(.075f,.115f,.14f),new Color(.30f,.36f,.34f),new Color(.22f,.095f,.041f),new Color(.10f,.65f,.48f),new Color(.95f,.20f,.035f),new Color(.68f,.62f,.45f)};
        string dir="Assets/_Project/Resources/JadeWorkshop";Directory.CreateDirectory(dir);AssetDatabase.Refresh();
        for(int i=0;i<names.Length;i++)
        {
            bool glow=i==5||i==6;
            var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Shaders/Workshop/Workshop"+(glow?"Qi":"Surface")+".shadergraph");
            if(shader==null||ShaderUtil.ShaderHasError(shader)) throw new Exception("Shader import failed: "+names[i]);
            string path=dir+"/"+names[i]+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(mat==null){mat=new Material(shader);AssetDatabase.CreateAsset(mat,path);}else mat.shader=shader;
            mat.SetColor("_BaseColor",colors[i]);mat.SetColor("_AccentColor",Color.Lerp(colors[i],Color.white,i==3?.12f:.045f));
            mat.SetFloat("_NoiseScale",i==1?85:18);mat.SetFloat("_Metallic",i==1?.72f:i==2?.6f:0);
            mat.SetFloat("_Smoothness",i==3||i==4?.25f:i==1?.58f:.42f);
            mat.SetColor("_EmissionColor",glow?colors[i]*2.2f:Color.black);mat.SetFloat("_Activity",0);mat.SetFloat("_DormantGlow",glow?.22f:0);
            mat.enableInstancing=true;EditorUtility.SetDirty(mat);
        }
        AssetDatabase.SaveAssets();return "Eight shared workshop materials saved; both graphs import without shader errors.";
    }
}
