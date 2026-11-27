Shader "ProjectL/Effects/SoundWindPressure"
{
    Properties
    {
        [HDR] _VolumeColor ("Air Tint", Color) = (0.52, 0.43, 0.24, 1)
        [HDR] _CrestColor ("Pressure Crest", Color) = (1.48, 1.34, 0.94, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.94
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+9" }
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _VolumeColor;
                half4 _CrestColor;
                half _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                // UV.xy, AgePercent, StableRandomX, Center 순서의 파티클 스트림을 읽는다.
                float4 ribbon : TEXCOORD0;
                float3 centerWS : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 ribbon : TEXCOORD0;
                float3 pulse : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float layer = floor(input.ribbon.y * 0.5);
                float age = saturate(input.ribbon.z);
                float variation = frac(input.ribbon.w * 0.71 + layer * 0.618034);
                float eddy = step(1.5, layer);
                float delay = lerp(0.055 * layer, 0.22 + variation * 0.16, eddy);
                float phase = saturate((age - delay) / (1.0 - delay));
                float rest = 1.0 - phase;
                float impulse = 1.0 - rest * rest * rest;
                float roll = smoothstep(0.0, 0.82, phase);

                // 압력파는 빠르게 터지고, 뒤따르는 와류는 더 늦고 길게 벌어진다.
                float radius = lerp(lerp(0.28, 1.48, impulse), lerp(0.52, lerp(1.16, 1.58, variation), roll), eddy);
                float flutter = sin(input.ribbon.x * 9.4 + phase * 12.0 + variation * 6.28);
                radius *= 1.0 + flutter * eddy * 0.06 * roll;
                float3 offset = TransformObjectToWorld(input.positionOS) - input.centerWS;
                output.positionCS = TransformWorldToHClip(input.centerWS + offset * radius);
                output.ribbon = input.ribbon;
                output.pulse = float3(phase, eddy, variation);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float layer = floor(input.ribbon.y * 0.5);
                float along = input.ribbon.x;
                float across = input.ribbon.y - 2.0 * layer;
                float phase = input.pulse.x;
                half eddy = input.pulse.y;
                float variation = input.pulse.z;

                half taper = smoothstep(0.0, 0.14, along) * (1.0h - smoothstep(0.84, 1.0, along));
                half band = smoothstep(0.03, 0.21, across) * (1.0h - smoothstep(0.82, 0.99, across));
                half crest = smoothstep(0.48, 0.64, across) * (1.0h - smoothstep(0.76, 0.93, across));
                half inner = smoothstep(0.18, 0.25, across) * (1.0h - smoothstep(0.29, 0.39, across));
                float flowCoord = frac(along * lerp(1.6, 2.8, variation) - phase * lerp(0.7, 1.4, variation));
                half flow = smoothstep(0.02, 0.20, flowCoord) * (1.0h - smoothstep(0.43, 0.79, flowCoord));

                half strike = smoothstep(0.0, 0.095, phase) * (1.0h - smoothstep(0.40, 0.81, phase));
                strike *= lerp(1.0h, 0.52h, step(0.5h, layer));
                half rolled = smoothstep(0.015, 0.24, phase) * (1.0h - smoothstep(0.59, 1.0, phase)) * 0.81h;
                half density = lerp(strike, rolled, eddy);
                half alpha = saturate((band * 0.35h + crest * 0.71h + inner * flow * 0.27h) * taper * density * _Opacity);
                half lit = saturate(crest * (0.77h + flow * 0.23h) + inner * flow * 0.46h);
                half3 color = lerp(_VolumeColor.rgb, _CrestColor.rgb, lit);
                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
