#ifndef CULTIVATION_ALCHEMIST_LIGHTING_INCLUDED
#define CULTIVATION_ALCHEMIST_LIGHTING_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
// The Unlit Graph keeps URP lighting variants, including main-light shadows.
// The graph itself controls the toon thresholds and face light mask.
void AtelierLighting_float(float3 PositionWS, float3 NormalWS,
    out float3 Direction, out float3 Color, out float Shadow, out float3 Ambient)
{
#ifdef SHADERGRAPH_PREVIEW
    Direction = normalize(float3(-0.35, 0.65, -0.55));
    Color = float3(1.0, 0.95, 0.88);
    Shadow = 1.0;
    Ambient = float3(0.28, 0.32, 0.38);
#else
    Light mainLight = GetMainLight(TransformWorldToShadowCoord(PositionWS));
    Direction = mainLight.direction;
    Color = mainLight.color * mainLight.distanceAttenuation;
    Shadow = mainLight.shadowAttenuation;
    Ambient = max(0.0, SampleSH(NormalWS));
#endif
}
void AtelierLighting_half(half3 PositionWS, half3 NormalWS,
    out half3 Direction, out half3 Color, out half Shadow, out half3 Ambient)
{
    float3 d, c, a; float s;
    AtelierLighting_float(PositionWS, NormalWS, d, c, s, a);
    Direction=d; Color=c; Shadow=s; Ambient=a;
}
#endif
