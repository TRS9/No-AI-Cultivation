Shader "Cultivation/Lake Water"
{
    Properties
    {
        _ShallowColor("Shallow jade", Color) = (.12,.47,.40,1)
        _DeepColor("Deep teal", Color) = (.035,.16,.20,1)
        _FoamColor("Shore foam", Color) = (.75,.86,.73,1)
        _RealmHeightmap("Terrain height", 2D) = "black" {}
        _TerrainOrigin("Terrain origin", Vector) = (0,0,0,0)
        _TerrainSize("Terrain size", Vector) = (1000,1000,0,0)
        _WaterHeight("Water elevation", Float) = 3
        _LakeBounds("Lake centre and radii", Vector) = (0,0,40,30)
        _WaveStrength("Wave height", Range(0,.2)) = .045
        _Ripple("Interaction ring", Vector) = (0,0,-1000,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_RealmHeightmap); SAMPLER(sampler_RealmHeightmap);
            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor, _DeepColor, _FoamColor;
                float4 _TerrainOrigin, _TerrainSize, _Ripple, _LakeBounds;
                float _WaterHeight, _WaveStrength;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; float fog:TEXCOORD1; };
            float Ground(float2 p) { return SAMPLE_TEXTURE2D_LOD(_RealmHeightmap,sampler_RealmHeightmap,(p-_TerrainOrigin.xz)/_TerrainSize.xy,0).r; }
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS=TransformObjectToWorld(v.positionOS.xyz);
                float2 p=o.positionWS.xz;
                float depth=max(0,_WaterHeight-Ground(p));
                o.positionWS.y+=sin(p.x*.53+p.y*.36+_Time.y*.9)*cos(p.y*.47-_Time.y*.6)*_WaveStrength*saturate(depth);
                o.positionCS=TransformWorldToHClip(o.positionWS);
                o.fog=ComputeFogFactor(o.positionCS.z);return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float2 p=i.positionWS.xz;
                float2 lake=(p-_LakeBounds.xy)/_LakeBounds.zw;
                float angle=atan2(lake.y,lake.x);
                float radius=length(lake)*(1+.075*sin(angle*3)+.025*sin(angle*7+.6));
                clip(1.06-radius);
                float depth=_WaterHeight-Ground(p);clip(depth-.015);
                float a=p.x*.53+p.y*.36+_Time.y*.9,b=p.y*.47-_Time.y*.6;
                float3 n=normalize(float3(-cos(a)*cos(b)*.17+sin(p.y*1.8+_Time.y)*.025,1,-cos(a)*cos(b)*.11+sin(a)*sin(b)*.13));
                float3 view=GetWorldSpaceNormalizeViewDir(i.positionWS);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 color=lerp(_ShallowColor.rgb,_DeepColor.rgb,1-exp(-depth*.7));
                color+=sin(p.x*2+p.y*1.2+_Time.y)*sin(p.y*1.7-_Time.y*.6)*.012*saturate(1-depth*.25);
                float fresnel=pow(1-saturate(dot(view,n)),4);
                color=lerp(color,half3(.46,.66,.68),fresnel*.35);
                float foam=(1-smoothstep(.04,.46,depth))*(.35+.25*sin(depth*22-sin(a)*.6+_Time.y));
                color=lerp(color,_FoamColor.rgb,foam);
                float age=_Time.y-_Ripple.z;
                float ring=1-smoothstep(.035,.12,abs(length(p-_Ripple.xy)-age*1.7));
                ring*=saturate(1-age/2.5)*step(0,age)*_Ripple.w;
                color=lerp(color,_FoamColor.rgb,ring*.35);
                color*=.72+.28*sun.shadowAttenuation;
                color+=sun.color*pow(saturate(dot(n,normalize(view+sun.direction))),260)*.24*sun.shadowAttenuation;
                return half4(MixFog(color,i.fog),1);
            }
            ENDHLSL
        }
    }
}
