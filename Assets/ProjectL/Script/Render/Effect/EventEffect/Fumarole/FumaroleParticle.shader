Shader "ProjectL/Effects/FumaroleParticle"
{
    Properties
    {
        [MainTexture] _BaseMap ("균열 마스크", 2D) = "white" {}
        [MainColor] _BaseColor ("표현 색", Color) = (1, 1, 1, 1)
        _CrackMode ("바닥 균열", Float) = 0
        _SlabMode ("들리는 돌판", Float) = 0
        _LiftHeight ("돌판 들림 높이", Float) = 0.22
        _JetMode ("중앙 압력 분출", Float) = 0
        [Toggle] _ReceiveLighting ("씬 조명 받기", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Name "FumaroleParticle"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog
            #define _SURFACE_TYPE_TRANSPARENT 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _CrackMode;
                float _SlabMode;
                float _LiftHeight;
                float _JetMode;
                float _ReceiveLighting;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : COLOR;
                float3 positionWS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                half3 vertexLighting : TEXCOORD4;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 position = input.positionOS.xyz;
                float3 normal = input.normalOS;
                if (_SlabMode > 0.5)
                {
                    // UV에는 돌판마다 고정된 경첩 거리와 방사 방향을 저장한다.
                    // 판 전체의 크기를 키우지 않고 안쪽 모서리부터 들어 올린다.
                    float pressure = smoothstep(0.0, 1.0, input.color.a);
                    float angle = input.uv.y * 6.2831853;
                    float2 direction = float2(cos(angle), sin(angle));
                    position.y += pressure * (input.uv.x * _LiftHeight + 0.025);
                    position.xz += direction * pressure * 0.06;
                    if (abs(normal.y) > 0.5)
                    {
                        normal.xz += direction * pressure * (_LiftHeight / 0.58) * sign(normal.y);
                    }
                }
                output.positionCS = TransformObjectToHClip(position);
                output.normalWS = TransformObjectToWorldNormal(normal);
                output.positionWS = TransformObjectToWorld(position);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                output.vertexLighting = VertexLighting(output.positionWS, normalize(output.normalWS));
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.color = input.color;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                if (_CrackMode > 0.5)
                {
                    // 알파의 증가에 따라 중심에서 바깥으로 금이 퍼지고 폭도 조금씩 넓어진다.
                    half mask = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a;
                    float radius = length((input.uv - 0.5) * 2.0);
                    float progress = saturate(input.color.a);
                    float spread = smoothstep(radius - 0.09, radius + 0.09, progress * 1.5);
                    float width = smoothstep(lerp(0.66, 0.12, progress), lerp(0.80, 0.30, progress), mask);
                    return half4(_BaseColor.rgb, spread * width * _BaseColor.a * smoothstep(0.0, 0.08, progress));
                }
                // 평면 연기 그림 대신 기존 저폴리 메시의 면 방향으로 수증기를 음영 처리한다.
                half light = 0.70h + 0.30h * saturate(dot(normalize(input.normalWS), normalize(float3(-0.3, 0.85, -0.4))));
                half alpha = _SlabMode > 0.5 ? smoothstep(0.0, 0.10, input.color.a) : input.color.a;
                if (_JetMode > 0.5)
                {
                    alpha *= smoothstep(0.0, 0.08, input.uv.y) * (1.0 - smoothstep(0.55, 1.0, input.uv.y));
                }
                half3 albedo = _BaseColor.rgb * input.color.rgb;
                if (_ReceiveLighting > 0.5)
                {
                    // 면 법선을 유지하고 실제 주광원·추가 광원·환경광으로 음영을 만든다.
                    InputData lightingInput = (InputData)0;
                    lightingInput.positionWS = input.positionWS;
                    lightingInput.normalWS = NormalizeNormalPerPixel(input.normalWS);
                    lightingInput.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                    lightingInput.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                    lightingInput.bakedGI = SampleSH(lightingInput.normalWS);
                    lightingInput.vertexLighting = input.vertexLighting;
                    lightingInput.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    lightingInput.shadowMask = half4(1, 1, 1, 1);
                    SurfaceData surface = (SurfaceData)0;
                    surface.albedo = albedo;
                    surface.alpha = _BaseColor.a * alpha;
                    surface.normalTS = half3(0, 0, 1);
                    surface.occlusion = 1;
                    half4 color = UniversalFragmentBlinnPhong(lightingInput, surface);
                    color.rgb = MixFog(color.rgb, input.fogFactor);
                    return color;
                }
                return half4(albedo * light, _BaseColor.a * alpha);
            }
            ENDHLSL
        }
    }
}
