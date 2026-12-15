Shader "Cultivation/Painterly Surface"
{
 Properties
 {
  _BaseMap("Palette / Albedo",2D)="white"{}
  _BaseColor("Color",Color)=(1,1,1,1)
  _ShadowColor("Cool shadows",Color)=(.48,.60,.73,1)
  _RimColor("Soft rim",Color)=(.78,.88,.72,1)
  _Wrap("Light wrap",Range(0,1))=.35
  _Wind("Wind strength",Range(0,1))=0
  _VertexColor("Vertex color",Range(0,1))=0
  _Moss("Moss on upward faces",Range(0,1))=0
 }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
  Pass
  {
   Name "ForwardLit"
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
   TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
   CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST; half4 _BaseColor,_ShadowColor,_RimColor;
    float _Wrap,_Wind,_VertexColor,_Moss;
   CBUFFER_END
   float4 _ValleyWind;
   struct A { float4 p:POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0; half4 color:COLOR; };
   struct V { float4 p:SV_POSITION; float3 world:TEXCOORD0; half3 n:TEXCOORD1; float2 uv:TEXCOORD2; half4 color:COLOR; half fog:TEXCOORD3; };
   V Vert(A i)
   {
    V o; float3 p=TransformObjectToWorld(i.p.xyz);
    float wave=sin(p.x*.65+p.z*.38+_Time.y*1.3)+.4*sin(p.z*1.6-_Time.y*2.1);
    p.xz+=lerp(float2(.75,.35),_ValleyWind.xy,_ValleyWind.w)*wave*_Wind*i.color.a;
    o.p=TransformWorldToHClip(p);o.world=p;o.n=TransformObjectToWorldNormal(i.n);
    o.uv=TRANSFORM_TEX(i.uv,_BaseMap);o.color=i.color;o.fog=ComputeFogFactor(o.p.z);return o;
   }
   half4 Frag(V i):SV_Target
   {
    half3 n=normalize(i.n); Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
    half wrapped=saturate((dot(n,sun.direction)+_Wrap)/(1+_Wrap));
    half ramp=smoothstep(.15,.78,wrapped);
    half shade=lerp(.40,1,sun.shadowAttenuation)*ramp;
    half3 base=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_BaseColor.rgb*lerp(1,i.color.rgb,_VertexColor);
    float patches=sin(i.world.x*.57+sin(i.world.z*.41))*sin(i.world.z*.35+i.world.y*.63);
    half moss=smoothstep(.38,.84,n.y+patches*.18)*_Moss;
    base=lerp(base,base*half3(.69,1.12,.59),moss);
    float strata=sin(i.world.y*4.1+sin(i.world.x*.7+i.world.z*.4)*1.6);
    base*=lerp(1,.96+strata*.055+patches*.07,_Moss);
    half3 col=base*lerp(_ShadowColor.rgb,half3(1.10,1.06,.94)*sun.color,shade);
    half rim=pow(1-saturate(dot(n,normalize(GetWorldSpaceViewDir(i.world)))),3)*saturate(n.y+.2);
    col+=_RimColor.rgb*rim*.10;
    return half4(MixFog(col,i.fog),1);
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
  UsePass "Universal Render Pipeline/Lit/DepthOnly"
  UsePass "Universal Render Pipeline/Lit/DepthNormals"
 }
}
