Shader "Cultivation/Realm Sky"
{
    Properties
    {
        _Zenith("Zenith",Color)=(.15,.46,.78,1)
        _Horizon("Horizon",Color)=(.72,.85,.90,1)
        _Night("Night",Range(0,1))=0
        _Twilight("Twilight",Range(0,1))=0
        _SunTint("Sun",Color)=(1,.85,.58,1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith, _Horizon, _SunTint;
                float _Twilight, _Night;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 direction:TEXCOORD0; };
            Varyings Vert(Attributes v) { Varyings o; o.positionCS=TransformObjectToHClip(v.positionOS.xyz); o.direction=v.positionOS.xyz; return o; }
            float Hash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
            float Noise(float2 p) {
                float2 cell=floor(p),f=frac(p);f=f*f*(3-2*f);
                return lerp(lerp(Hash(cell),Hash(cell+float2(1,0)),f.x),lerp(Hash(cell+float2(0,1)),Hash(cell+1),f.x),f.y);
            }
            float Clouds(float2 p) { return Noise(p)*.57+Noise(p*2.07)*.28+Noise(p*4.19)*.15; }
            // Circular projection keeps both banks of peaks continuous across the horizon seam.
            float Ridge(float2 bearing, float scale, float seed)
            {
                float2 p = bearing * scale + seed;
                float crest = 1 - abs(Noise(p) * 2 - 1);
                return crest * crest * .56 + Noise(p * 2.67) * .32 + Noise(p * 8.53) * .12;
            }

            half4 Frag(Varyings i):SV_Target
            {
                float3 d=normalize(i.direction);
                float elevation=saturate(d.y);
                half3 sky=lerp(_Horizon.rgb,_Zenith.rgb,pow(elevation,.55));
                half3 dusk=lerp(half3(1,.41,.19),half3(.115,.12,.32),pow(elevation,.52));
                half3 dark=lerp(half3(.022,.058,.132),half3(.003,.009,.043),pow(elevation,.56));
                sky=lerp(lerp(sky,dusk,_Twilight),dark,_Night);
                float2 stars=d.xz/max(.06,d.y+.28)*142;
                float spark=Hash(floor(stars));
                float glow=1-smoothstep(.02,.19,length(frac(stars)-.5));
                sky+=half3(.72,.86,1)*glow*step(.977,spark)*_Night*smoothstep(.06,.38,d.y)
                    *(.8+.2*sin(_Time.y*1.6+spark*1250));
                float2 cloudUV=d.xz/max(.005,d.y)*1.4+float2(_Time.y*.004,0);
                float cloud=smoothstep(.51,.74,Clouds(cloudUV))*smoothstep(.08,.25,d.y);
                half3 cloudColor=lerp(half3(.64,.76,.86),half3(1,.97,.88),smoothstep(.49,.73,Clouds(cloudUV+float2(.06,.1))));
                cloudColor=lerp(cloudColor,lerp(half3(.38,.16,.22),half3(1,.63,.36),cloud),_Twilight);
                cloudColor=lerp(cloudColor,half3(.044,.075,.16),_Night);
                sky=lerp(sky,cloudColor,cloud*.92);
                Light sun=GetMainLight();
                float facing=saturate(dot(d,sun.direction));
                half3 disc=lerp(_SunTint.rgb,half3(.62,.85,1),_Night);
                sky+=disc*(pow(facing,18)*(.13+.32*_Twilight)+pow(facing,200)*.27+
                    smoothstep(.9988,.9991,facing)*1.85)*(1-.68*cloud);
                if (d.y < .38)
                {
                    float2 bearing = d.xz / max(.001, length(d.xz));
                    float farPeak = .06 + .29 * Ridge(bearing, 5.2, 31.7);
                    float nearPeak = .025 + .19 * Ridge(bearing, 7.8, 8.1);
                    half3 stone = lerp(half3(.13,.25,.32), half3(.28,.15,.23), _Twilight);
                    stone = lerp(stone,half3(.009,.021,.054),_Night);
                    half3 mist = lerp(_Horizon.rgb,half3(.93,.49,.29),_Twilight);
                    mist = lerp(mist,half3(.036,.077,.135),_Night);
                    half3 distant = lerp(mist,stone,.27 + .44*smoothstep(.04,.31,d.y));
                    float snow = smoothstep(.232,.28,d.y + .024*Noise(bearing * 105));
                    distant = lerp(distant, mist * 1.18, snow * .85);
                    sky = lerp(sky,distant,1-smoothstep(farPeak-.0015, farPeak+.0015,d.y));
                    half3 close = lerp(mist,stone,.58+.37*smoothstep(.02,.19,d.y));
                    sky = lerp(sky,close,1-smoothstep(nearPeak-.0015,nearPeak+.0015,d.y));
                }
                return half4(sky,1);
            }
            ENDHLSL
        }
    }
}
