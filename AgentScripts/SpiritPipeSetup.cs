using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using CultivationGame.Data;
using CultivationGame.Systems;

public static class SpiritPipeSetup
{
 // Socket centers from build_workshop.py, converted by the FBX (-Z forward / Y up) import.
 static Vector3[] Ports(string model)=>model switch
 {
  "Crusher"=>new[]{new Vector3(-1.62f,.95f,0),new Vector3(1.62f,.95f,0)},
  "Furnace" or "Condenser" or "ResourceExtractor"=>new[]{new Vector3(-1.62f,.95f,0)},
  "Mixer"=>new[]{new Vector3(-1.62f,.95f,-.5f)},
  "Distiller"=>new[]{new Vector3(-1.62f,.95f,-1.35f)},
  "PillPress"=>new[]{new Vector3(-2.54f,.95f,-.55f)},
  "Storage"=>new[]{new Vector3(0,1.31f,1.49f)},
  "ItemBarrel"=>new[]{new Vector3(0,1.04f,.74f)},
  "Splitter" or "Merger"=>new[]{new Vector3(-.79f,.93f,0),new Vector3(.38f,.93f,-.69f),new Vector3(.40f,.93f,.68f)},
  _=>Array.Empty<Vector3>()
 };
 static void Piece(Transform parent,string name,Vector3 point,Vector3 scale,Quaternion rotation,string material)
 {
  var go=GameObject.CreatePrimitive(PrimitiveType.Cylinder);go.name=name;go.transform.SetParent(parent,false);
  go.transform.localPosition=point;go.transform.localScale=scale;go.transform.localRotation=rotation;
  go.layer=parent.gameObject.layer;UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
  go.GetComponent<Renderer>().sharedMaterial=Resources.Load<Material>("JadeWorkshop/"+material);
 }
 static void Housing(Transform port)
 {
  var turn=Quaternion.Euler(90,0,0);
  Piece(port,"Bronze flange",new Vector3(0,0,-.11f),new Vector3(.53f,.045f,.53f),turn,"Bronze");
  Piece(port,"Iron socket",new Vector3(0,0,-.035f),new Vector3(.39f,.065f,.39f),turn,"Iron");
  Piece(port,"Jade throat",new Vector3(0,0,.025f),new Vector3(.27f,.02f,.27f),turn,"Qi");
  // The authored workshop sockets rise from the machine's base; match that support.
  Piece(port,"Socket feed",new Vector3(0,-.3f,-.12f),new Vector3(.11f,.3f,.11f),Quaternion.identity,"Bronze");
  for(int i=0;i<4;i++)
  {
   float a=i*Mathf.PI*.5f+Mathf.PI*.25f;
   Piece(port,"Flange fastener",new Vector3(Mathf.Cos(a)*.215f,Mathf.Sin(a)*.215f,-.052f),new Vector3(.055f,.02f,.055f),turn,"Iron");
  }
 }
 static void Arrow(Transform port,bool output)
 {
  // Raised chevron on top of the collar, pointing along actual item travel.
  float sign=output?1:-1;
  for(int side=-1;side<=1;side+=2)
  {
   var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=output?"Output chevron":"Input chevron";
   go.transform.SetParent(port,false);go.layer=port.gameObject.layer;
   go.transform.localPosition=new Vector3(side*.047f,.27f,-.06f);
   go.transform.localRotation=Quaternion.Euler(0,-side*sign*45,0);go.transform.localScale=new Vector3(.026f,.027f,.135f);
   UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());go.GetComponent<Renderer>().sharedMaterial=Resources.Load<Material>("JadeWorkshop/"+(output?"Qi":"Bronze"));
  }
 }
 static void AddPort(Transform model,Vector3 point,Vector3 outward,bool output,bool newHousing)
 {
  var port=new GameObject(output?"SpiritPipe Output":"SpiritPipe Input");port.transform.SetParent(model,false);port.transform.localPosition=point;
  port.transform.localRotation=Quaternion.LookRotation(outward,Vector3.up);port.layer=model.gameObject.layer;
  var socket=port.AddComponent<MachinePipeSocket>();socket.acceptsInput=!output;socket.providesOutput=output;
  if(newHousing)Housing(port.transform);Arrow(port.transform,output);
  // Authored socket discs stand outside the housing on vertical base supports.
  // Bridge that space with a real neck, embedded into the vessel/saddle/manifold.
  float depth=model.name switch
  {
   "Furnace"=>.52f,"Crusher"=>.38f,"Mixer"=>.66f,"Distiller"=>1.08f,
   "Condenser"=>.82f,"PillPress"=>1.98f,"ResourceExtractor"=>.66f,
   "Storage"=>.26f,"ItemBarrel"=>.18f,_=>.30f
  };
  var turn=Quaternion.Euler(90,0,0);
  Piece(port.transform,"Housing neck",new Vector3(0,0,-(depth+.06f)*.5f),new Vector3(.32f,(depth-.06f)*.5f,.32f),turn,"Bronze");
  Piece(port.transform,"Housing seat",new Vector3(0,0,-depth+.05f),new Vector3(.46f,.05f,.46f),turn,"Iron");
  CombineHardware(port.transform,model.name+(newHousing?"OutputHousing":output?"OutputMarker":"InputMarker"));
 }
 static readonly Dictionary<string,Mesh> builtMeshes=new();
 static void CombineHardware(Transform port,string name)
 {
  const string folder="Assets/_Project/Models/JadeWorkshop/PortHardware";
  if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder("Assets/_Project/Models/JadeWorkshop","PortHardware");
  var filters=port.GetComponentsInChildren<MeshFilter>();
  var materials=filters.Select(f=>f.GetComponent<MeshRenderer>().sharedMaterial).Distinct().ToArray();
  if(!builtMeshes.TryGetValue(name,out var mesh))
  {
   var parts=new List<Mesh>();
   foreach(var mat in materials)
   {
    var part=new Mesh();part.CombineMeshes(filters.Where(f=>f.GetComponent<MeshRenderer>().sharedMaterial==mat).Select(f=>
     new CombineInstance{mesh=f.sharedMesh,transform=port.worldToLocalMatrix*f.transform.localToWorldMatrix}).ToArray(),true,true);
    parts.Add(part);
   }
   var combined=new Mesh{name=name};combined.CombineMeshes(parts.Select(p=>new CombineInstance{mesh=p,transform=Matrix4x4.identity}).ToArray(),false,false);
   string path=folder+"/"+name+".asset";mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
   if(mesh){EditorUtility.CopySerialized(combined,mesh);UnityEngine.Object.DestroyImmediate(combined);EditorUtility.SetDirty(mesh);}
   else{mesh=combined;AssetDatabase.CreateAsset(mesh,path);}
   foreach(var part in parts)UnityEngine.Object.DestroyImmediate(part);
   builtMeshes[name]=mesh;
  }
  foreach(var filter in filters)UnityEngine.Object.DestroyImmediate(filter.gameObject);
  port.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
  port.gameObject.AddComponent<MeshRenderer>().sharedMaterials=materials;
 }
 public static string Apply()=>ApplyInternal(true);
 public static string ApplyPorts()=>ApplyInternal(false);
 static string ApplyInternal(bool updateFlowMaterial)
 {
  if(Application.isPlaying)throw new Exception("Edit Mode required");
  builtMeshes.Clear();
  int count=0;var done=new HashSet<string>();
  foreach(var guid in AssetDatabase.FindAssets("t:MachineData",new[]{"Assets/_Project/Data/Machines"}))
  {
   var data=AssetDatabase.LoadAssetAtPath<MachineData>(AssetDatabase.GUIDToAssetPath(guid));
   if(!data.prefab)continue;string path=AssetDatabase.GetAssetPath(data.prefab);if(!done.Add(path))continue;
   var root=PrefabUtility.LoadPrefabContents(path);
   try
   {
    var visual=root.GetComponentInChildren<WorkshopMachineVisual>(true);if(!visual||visual.transform.childCount==0)continue;
    var model=visual.transform.GetChild(0);var positions=Ports(model.name);if(positions.Length==0)continue;
    foreach(var old in root.GetComponentsInChildren<MachinePipeSocket>(true))UnityEngine.Object.DestroyImmediate(old.gameObject);
    bool container=model.name=="Storage"||model.name=="ItemBarrel";
    var input=positions[0];var normal=container?Vector3.forward:Vector3.left;
    if(model.name=="Splitter"||model.name=="Merger")
    {
     for(int i=0;i<positions.Length;i++)
     {
      var point=positions[i];var outward=new Vector3(point.x,0,point.z).normalized;
      AddPort(model,point,outward,model.name=="Splitter"?i>0:i==0,false);
     }
    }
    else if(model.name=="ResourceExtractor")AddPort(model,input,normal,true,false);
    else
    {
     AddPort(model,input,normal,false,false);
     var output=container?new Vector3(input.x,input.y,-input.z):new Vector3(-input.x,input.y,input.z);
     AddPort(model,output,-normal,true,positions.Length<2);
    }
    PrefabUtility.SaveAsPrefabAsset(root,path);count++;
   }
   finally{PrefabUtility.UnloadPrefabContents(root);}
  }
  if(!updateFlowMaterial){AssetDatabase.SaveAssets();return count+" machine prefabs fitted with separate directional ports.";}
  const string shaderPath="Assets/_Project/Shaders/Workshop/QiFlow.shadergraph";
  AssetDatabase.ImportAsset(shaderPath,ImportAssetOptions.ForceUpdate);
  var shader=AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
  if(!shader||ShaderUtil.ShaderHasError(shader))throw new Exception("QiFlow graph failed to compile");
  var material=Resources.Load<Material>("JadeWorkshop/QiFlow");material.shader=shader;
  material.SetColor("_BaseColor",new Color(.055f,.24f,.17f));material.SetColor("_EmissionColor",new Color(.008f,.025f,.016f));
  material.SetColor("_FlowColor",new Color(.12f,.85f,.48f));material.SetFloat("_BandsPerUnit",.65f);
  material.SetFloat("_BandSharpness",.7f);material.SetFloat("_FlowSpeed",1.1f);material.SetFloat("_FlowAmount",0);
  material.SetFloat("_Smoothness",.68f);material.SetFloat("_Metallic",.22f);EditorUtility.SetDirty(material);AssetDatabase.SaveAssets();
  return count+" machine prefabs fitted to authored sockets; curved-flow Shader Graph compiled.";
 }
}
