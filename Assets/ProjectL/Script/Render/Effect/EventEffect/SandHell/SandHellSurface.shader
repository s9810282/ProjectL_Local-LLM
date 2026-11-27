Shader "ProjectL/Effects/SandHellSurface"
{
    Properties
    {
        [MainTexture] _BaseMap ("모래 질감", 2D) = "white" {}
        _VortexMap ("모래지옥 표면", 2D) = "white" {}
        _VortexCenter ("구멍의 질감 중심", Vector) = (0.5, 0.5, 0, 0)
        [MainColor] _BaseColor ("모래색", Color) = (1, 0.94, 0.8, 1)
        _DepthColor ("중심 구멍 색", Color) = (0.075, 0.032, 0.01, 1)
        _Ribbon ("모래 띠 레이어", Float) = 0
        _FlowSpeed ("안쪽 흐름 속도", Float) = 0.28
        _Opacity ("표면 불투명도", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Name "SandHellSurface"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_VortexMap);
            SAMPLER(sampler_VortexMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _VortexCenter;
                half4 _BaseColor;
                half4 _DepthColor;
                float _Ribbon;
                float _FlowSpeed;
                float _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                // 완성된 작은 모형을 키우지 않고, 같은 바닥 범위에서 높이만 서서히 생긴다.
                float formation = saturate(input.color.a / 0.9);
                float3 position = input.positionOS.xyz;
                position.y = 0.012 + max(0.0, position.y - 0.012) * smoothstep(0.12, 0.8, formation);
                output.positionCS = TransformObjectToHClip(position);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            float FacetNoise(float2 uv)
            {
                float2 cell = floor(uv * 19.0);
                float facetSide = step(frac(uv.x * 19.0), frac(uv.y * 19.0));
                return frac(sin(dot(cell, float2(127.1, 311.7)) + facetSide * 73.17) * 43758.5453);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = (input.uv - 0.5) * 2.0;
                float radius = length(p);
                float angle = atan2(p.y, p.x);
                float formation = saturate(input.color.a / 0.9);

                // 반경 좌표를 증가시키며 질감을 읽으면 무늬가 바깥에서 중심으로 흐른다.
                float2 flowUV = float2(angle * 0.47746483 + radius * 0.52, radius * 2.8 + _Time.y * _FlowSpeed);
                half3 textureColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, TRANSFORM_TEX(flowUV, _BaseMap)).rgb;
                half faceLight = 0.82h + 0.25h * saturate(dot(normalize(input.normalWS), normalize(float3(-0.4, 0.85, -0.3))));
                half3 sand = textureColor * _BaseColor.rgb * faceLight;

                // 중심이 늦게 드러나도록 하여 외곽의 모래 흐름이 먼저 보인다.
                float noise = FacetNoise(input.uv);
                float threshold = 0.11 + noise * 0.34 + (1.0 - saturate(radius)) * 0.28;
                float reveal = smoothstep(threshold - 0.14, threshold + 0.14, formation);
                float edge = 1.0 - smoothstep(0.79, 0.91, radius);
                float alpha = reveal * edge * smoothstep(0.0, 0.2, formation) * _BaseColor.a * _Opacity;

                float surfaceAngle = angle - _Time.y * _FlowSpeed * 0.7;
                float2 surfaceUV = float2(cos(surfaceAngle), sin(surfaceAngle)) * radius * 0.48 + _VortexCenter.xy;
                half4 paintedVortex = SAMPLE_TEXTURE2D(_VortexMap, sampler_VortexMap, surfaceUV);
                half3 basin = paintedVortex.rgb * _BaseColor.rgb;
                float core = (1.0 - smoothstep(0.07, 0.32, radius)) * smoothstep(0.37, 0.88, formation);
                basin = lerp(basin, _DepthColor.rgb, core * 0.78);
                half3 color = lerp(basin, sand * 1.12h, saturate(_Ribbon));
                alpha *= lerp(paintedVortex.a, 1.0h, saturate(_Ribbon));
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
