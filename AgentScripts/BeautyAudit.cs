using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
public static class BeautyAudit
{
 public static string Ores()
 {
  return string.Join("\n",UnityEngine.Object.FindObjectsByType<CultivationGame.Systems.OreVein>(FindObjectsSortMode.None).Take(12).Select(v=>v.name+" position="+v.transform.position+" scale="+v.transform.lossyScale+" mesh="+v.GetComponent<MeshFilter>().sharedMesh.name+" bounds="+v.GetComponent<Renderer>().bounds+" collider="+v.GetComponent<Collider>().GetType().Name));
 }
 public static string State()
 {
  var report=new System.Text.StringBuilder();
  report.AppendLine("Scene="+UnityEngine.SceneManagement.SceneManager.GetActiveScene().path);
  report.AppendLine("Pipeline="+GraphicsSettings.currentRenderPipeline+" quality="+QualitySettings.GetQualityLevel()+" colorSpace="+QualitySettings.activeColorSpace);
  var rp=(UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
  report.AppendLine("URP shadows="+rp.shadowDistance+" cascades="+rp.shadowCascadeCount+" msaa="+rp.msaaSampleCount+" HDR="+rp.supportsHDR+" depth="+rp.supportsCameraDepthTexture+" opaque="+rp.supportsCameraOpaqueTexture);
  report.AppendLine("Ambient="+RenderSettings.ambientMode+" "+RenderSettings.ambientSkyColor+" fog="+RenderSettings.fogDensity+" sky="+RenderSettings.skybox);
  foreach(var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))if(l.type==LightType.Directional)report.AppendLine("Sun="+l.color+" strength="+l.intensity+" rotation="+l.transform.eulerAngles+" shadows="+l.shadows);
  foreach(var c in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)){var d=c.GetUniversalAdditionalCameraData();report.AppendLine("Camera="+c.name+" HDR="+c.allowHDR+" post="+d.renderPostProcessing+" volumeMask="+d.volumeLayerMask+" AA="+d.antialiasing);}
  foreach(var v in UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))report.AppendLine("Volume="+v.name+" layer="+v.gameObject.layer+" global="+v.isGlobal+" profile="+v.sharedProfile+" components="+string.Join(",",v.sharedProfile?v.sharedProfile.components.Select(c=>c.GetType().Name):new string[0]));
  foreach(var p in UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None))report.AppendLine("Probe="+p.name+" mode="+p.mode+" texture="+p.texture);
  Directory.CreateDirectory("ArtSource/GraphicsBeauty/QA");File.WriteAllText("ArtSource/GraphicsBeauty/QA/before-settings.txt",report.ToString());return report.ToString();
 }
}
