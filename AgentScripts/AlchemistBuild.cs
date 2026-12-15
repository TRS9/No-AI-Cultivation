using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.Build.Reporting;
public static class AlchemistBuild
{
 public static string Build()
 {
  if(EditorApplication.isPlaying)throw new Exception("Stop the preview before building");
  AssetDatabase.SaveAssets();
  var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
   scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray(),
   locationPathName="Builds/AlchemistAtelier/PrisonRealm.exe",target=BuildTarget.StandaloneWindows64,
   options=BuildOptions.None});
  var s=report.summary;var text=JsonUtility.ToJson(new Summary{result=s.result.ToString(),errors=s.totalErrors,warnings=s.totalWarnings,bytes=s.totalSize,seconds=s.totalTime.TotalSeconds},true);
  File.WriteAllText("ArtSource/AlchemistAtelier/QA/build-report.json",text);
  if(s.result!=BuildResult.Succeeded)throw new Exception(text);
  return text;
 }
 [Serializable]class Summary{public string result;public int errors,warnings;public ulong bytes;public double seconds;}
}
