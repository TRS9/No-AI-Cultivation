Shader "Cultivation/Realm Water"
{
    Properties
    {
        _ShallowColor("Shallow jade", Color) = (.16,.43,.39,1)
        _DeepColor("Deep water", Color) = (.035,.13,.18,1)
        _FoamColor("Shore foam", Color) = (.65,.79,.68,1)
        _RealmHeightmap("Terrain heights", 2D) = "black" {}
        _RealmSize("Realm size", Float) = 400
        _WaterHeight("Water elevation", Float) = 4
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10" }
        Pass
        {
            Name "Water"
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
                float _RealmSize, _WaterHeight;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; float fog:TEXCOORD1; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS=TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS=TransformWorldToHClip(o.positionWS);
                o.fog=ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float2 p=i.positionWS.xz;
                float ground=SAMPLE_TEXTURE2D(_RealmHeightmap,sampler_RealmHeightmap,p/_RealmSize+.5).r;
                float depth=max(0,_WaterHeight-ground);
                float wave=sin(p.x*1.3+p.y*.8+_Time.y*.65);
                float crossWave=cos(p.x*.6-p.y*1.1+_Time.y*.48);
                float3 normal=normalize(float3(wave*.055,1,crossWave*.055));
                float3 view=GetWorldSpaceNormalizeViewDir(i.positionWS);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 color=lerp(_ShallowColor.rgb,_DeepColor.rgb,1-exp(-depth*.36));
                float fresnel=pow(1-saturate(dot(view,normal)),4);
                color=lerp(color,half3(.42,.57,.59),fresnel*.55);
                float ripple=.5+.5*sin(depth*9-wave*.45+_Time.y*.8);
                float foam=(1-smoothstep(.08,.65,depth))*(.3+.4*ripple);
                color=lerp(color,_FoamColor.rgb,foam);
                color*=.65+.35*sun.shadowAttenuation;
                float glint=pow(saturate(dot(normal,normalize(view+sun.direction))),160);
                color+=sun.color*glint*.6*sun.shadowAttenuation;
                return half4(MixFog(color,i.fog),1);
            }
            ENDHLSL
        }
    }
}
