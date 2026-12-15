Shader "Cultivation/Meadow"
{
 Properties { _Wind("Wind",Float)=.16 }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
  Pass
  {
   Tags { "LightMode"="UniversalForwardOnly" }
   Cull Off
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
   #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
   #pragma multi_compile_fog
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float _Wind;
   CBUFFER_END
   struct A { float4 p:POSITION; half4 c:COLOR; float2 uv:TEXCOORD0; };
   struct V { float4 p:SV_POSITION; half4 c:COLOR; float3 world:TEXCOORD0; half fog:TEXCOORD1; };
   V Vert(A i)
   {
    V o; float3 p=TransformObjectToWorld(i.p.xyz);
    float dist=distance(p.xz,_WorldSpaceCameraPos.xz);
    float fade=1-smoothstep(65,95,dist);
    p.y-=i.uv.x*(1-fade);
    float wave=sin(p.x*.48+p.z*.27+_Time.y*1.7)+.4*sin(p.z*1.4-_Time.y*2.3);
    p.xz+=float2(.8,.4)*wave*_Wind*i.uv.y*i.uv.y*fade;
    o.p=TransformWorldToHClip(p);o.world=p;o.c=i.c;o.fog=ComputeFogFactor(o.p.z);return o;
   }
   half4 Frag(V i):SV_Target
   {
    Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
    half3 col=i.c.rgb*lerp(half3(.46,.64,.69),half3(1.04,1.04,.87),sun.shadowAttenuation);
    return half4(MixFog(col,i.fog),1);
   }
   ENDHLSL
  }
 }
}
