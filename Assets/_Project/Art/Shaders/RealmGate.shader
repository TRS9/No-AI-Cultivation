Shader "Cultivation/Realm Gate"
{
    Properties { _Color("Jade light",Color)=(.16,.8,.64,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float fog:TEXCOORD1; };
            Varyings Vert(Attributes v) { Varyings o;o.positionCS=TransformObjectToHClip(v.positionOS.xyz);o.uv=v.uv;o.fog=ComputeFogFactor(o.positionCS.z);return o; }
            half4 Frag(Varyings i):SV_Target
            {
                float2 p=i.uv*2-1;
                float edge=1-smoothstep(.72,1,length(p));
                float filaments=pow(.5+.5*sin(length(p)*24-atan2(p.y,p.x)*3+_Time.y*1.5),6);
                float rim=exp(-abs(length(p)-.83)*35);
                half3 color=_Color.rgb*(.45+filaments*.8+rim*1.5);
                return half4(MixFog(color,i.fog),edge*(.22+filaments*.3)+rim*.7);
            }
            ENDHLSL
        }
    }
}
