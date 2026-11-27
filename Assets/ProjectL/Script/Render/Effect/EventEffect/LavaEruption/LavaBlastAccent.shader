Shader "ProjectL/Effects/LavaBlastAccent"
{
    Properties
    {
        [HDR] _Color ("폭발 색", Color) = (4,1.4,0.08,1)
        _Ring ("지면 충격파", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+10" }
        Pass
        {
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Ring;
            CBUFFER_END
            struct A {float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;half4 color:COLOR;};
            struct V {float4 positionCS:SV_POSITION;half3 normalWS:TEXCOORD0;float2 uv:TEXCOORD1;half4 color:COLOR;};
            V Vert(A i)
            {
                V o;o.positionCS=TransformObjectToHClip(i.positionOS.xyz);o.normalWS=TransformObjectToWorldNormal(i.normalOS);o.uv=i.uv;o.color=i.color;return o;
            }
            half4 Frag(V i):SV_Target
            {
                half alpha=i.color.a*_Color.a;
                half3 rgb=_Color.rgb;
                if (_Ring>.5)
                {
                    float r=length((i.uv-.5)*2);
                    alpha*=smoothstep(.70,.84,r)*(1-smoothstep(.90,1,r));
                }
                else
                {
                    half face=saturate(dot(normalize(i.normalWS),normalize(float3(-.3,.8,-.4))));
                    rgb*=.6+face*.4;
                }
                return half4(rgb,alpha);
            }
            ENDHLSL
        }
    }
}
