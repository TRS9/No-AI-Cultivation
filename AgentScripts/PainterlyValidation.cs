using System.Linq;
using UnityEditor;
using UnityEngine;
public static class PainterlyValidation
{
 public static string Shaders()
 {
  return string.Join("\n",new[]{"Cultivation/Style/CharacterSurface","Cultivation/Style/LandscapeSurface","Cultivation/Style/MeadowWind","Cultivation/Realm Sky","Cultivation/Style/RealmWater","Cultivation/Style/RealmPortal"}.Select(name=>{
   var s=Shader.Find(name);return name+" supported="+(s && s.isSupported)+" errors="+(s?ShaderUtil.ShaderHasError(s):true)+" "+(s?string.Join(";",ShaderUtil.GetShaderMessages(s).Select(m=>m.severity+":"+m.message)):"missing");
  }));
 }
}
