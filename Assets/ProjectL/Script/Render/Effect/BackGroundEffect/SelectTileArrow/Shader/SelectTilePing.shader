Shader "ProjectL/Effects/Select Tile Ping"
{
    Properties
    {
        [Enum(Ground,0,Arrow,1)] _Shape ("Shape", Float) = 0
        _Tint ("Tint", Color) = (0.23, 0.91, 0.89, 1)
        _Edge ("Outline", Color) = (0.025, 0.22, 0.27, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+10" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Shape;
                half4 _Tint;
                half4 _Edge;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float age : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                // 프리팹의 수명 알파(1 → 0.5)로 착지 시점을 계산한다.
                float age = saturate((1.0 - input.color.a) * 2.0);
                float fall = saturate(1.0 - age / 0.22);
                float rebound = sin(PI * saturate((age - 0.22) / 0.19));
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                positionWS.y += lerp(0.018, 0.32 * fall * fall + 0.065 * rebound, _Shape);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = input.uv;
                output.age = age;
                return output;
            }

            half Coverage(float distanceToEdge)
            {
                float width = max(fwidth(distanceToEdge), 0.001);
                return 1.0 - smoothstep(-width, width, distanceToEdge);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv - 0.5;
                float age = input.age;
                if (_Shape > 0.5)
                {
                    // 양 날개가 아래 꼭짓점으로 모이는 화살촉과 위쪽의 짧은 보조선.
                    float height = p.y + 0.40 - abs(p.x) * 1.08;
                    float head = max(abs(p.x) - 0.29, max(-height, height - 0.22));
                    float crest = max(abs(p.x) - 0.18, abs(height - 0.32) - 0.027);
                    float shape = min(head, crest);
                    half inner = Coverage(shape + 0.012);
                    half3 fill = lerp(_Tint.rgb, half3(0.85, 1, 0.98), smoothstep(0.10, 0.23, height));
                    half opacity = Coverage(shape - 0.018);
                    return half4(lerp(_Edge.rgb, fill, inner), opacity * _Tint.a);
                }

                float radius = length(p);
                float phase = saturate((age - 0.22) / 0.78);
                float expansion = 1.0 - (1.0 - phase) * (1.0 - phase);
                float ring = abs(radius - lerp(0.08, 0.46, expansion)) - lerp(0.029, 0.012, phase);
                half ringOpacity = smoothstep(0.20, 0.24, age) * lerp(1.0, 0.65, smoothstep(0.52, 1.0, phase));
                half wave = Coverage(ring);
                half waveEdge = Coverage(ring - 0.013) * ringOpacity;
                float diamond = abs(p.x) + abs(p.y);
                half center = Coverage(abs(diamond - 0.08) - 0.022);
                return half4(lerp(_Edge.rgb, _Tint.rgb, max(wave, center)), max(waveEdge, center) * _Tint.a);
            }
            ENDHLSL
        }
    }
}
