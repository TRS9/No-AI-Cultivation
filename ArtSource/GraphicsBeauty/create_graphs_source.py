"""Reuse the project's proven native Shader Graph API helpers."""
from pathlib import Path
root=Path(__file__).resolve().parents[2]
helpers=(root/'AgentScripts/StyleGraphs.cs').read_text(encoding='utf-8').split(' // Derivative-filtered')[0]
helpers=helpers.replace('public static class StyleGraphs','public static class BeautyGraphs').replace('Assets/_Project/Art/Shaders/Style/','Assets/_Project/Art/Shaders/Beauty/').replace('Cultivation/Style','Cultivation/Beauty')
helpers=helpers.replace('bool twoSided=false)','bool twoSided=false,bool clip=false)')
helpers=helpers.replace('var ts=Array.CreateInstance', 'if(clip)Set(target,"alphaClip",true);\n  var ts=Array.CreateInstance')
helpers=helpers.replace('var descriptors=names.Select', 'if(clip)names=names.Concat(new[]{"SurfaceDescription.Alpha","SurfaceDescription.AlphaClipThreshold"}).ToArray();\n  var descriptors=names.Select')
suffix=(root/'ArtSource/GraphicsBeauty/graph_functions.txt').read_text(encoding='utf-8')
(root/'AgentScripts/BeautyGraphs.cs').write_text(helpers+suffix,encoding='utf-8')
