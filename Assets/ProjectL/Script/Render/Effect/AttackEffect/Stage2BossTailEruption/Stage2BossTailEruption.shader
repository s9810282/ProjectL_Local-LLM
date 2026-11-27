Shader "ProjectL/Effects/Stage2BossTailEruption"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [HDR] _GroundGlow ("Ground Glow", Color) = (1.6, 0.23, 0.018, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }

        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Assets/ProjectL/Script/Render/Shader/Core/Includes/Shadow/ShadowUtility.hlsl"
            #include "Assets/ProjectL/Script/Render/Shader/Core/Includes/Lightng/ToonLighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _GroundGlow;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                // UV.xy, SizeX, AgePercent, Center 순서로 파티클 버텍스 스트림을 읽는다.
                float4 uvSizeAndAge : TEXCOORD0;
                float3 centerWS : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float surfaceHeight : TEXCOORD2;
                half heat : TEXCOORD3;
                half fog : TEXCOORD4;
                float2 uv : TEXCOORD5;
            };

            float TailPulse(float age, float4 timing)
            {
                return smoothstep(timing.x, timing.y, age) * (1.0 - smoothstep(timing.z, timing.w, age));
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float size = input.uvSizeAndAge.z;
                float age = saturate(input.uvSizeAndAge.w);
                float3 centerWS = input.centerWS;
                float3 tail = TransformObjectToWorld(input.positionOS) - centerWS;

                const float meshTipHeight = 7.576;
                const float buried = -meshTipHeight - 0.07;
                float remainder = 1.0 - saturate(age / 0.14);
                float rise = 1.0 - remainder * remainder * remainder;
                float spring = TailPulse(age, float4(0.025, 0.13, 0.14, 0.236));
                float recoil = TailPulse(age, float4(0.13, 0.22, 0.236, 0.306));
                float rebound = TailPulse(age, float4(0.22, 0.30, 0.32, 0.43));

                // 꼬리 끝을 먼저 감았다가 지면으로 들어갈수록 당기는 속도를 높인다.
                float coil = TailPulse(age, float4(0.46, 0.58, 0.60, 0.69));
                float retract = TailPulse(age, float4(0.58, 0.74, 0.79, 0.87));
                float drop = saturate((age - 0.57) / 0.30);
                float pull = drop * drop * (0.45 + 0.55 * drop);

                float height = lerp(buried, -0.89, rise) - 0.66 * recoil + 0.19 * rebound + 0.54 * coil;
                height = lerp(height, buried, pull);
                float stretch = 0.10 * spring - 0.085 * recoil + 0.04 * rebound - 0.06 * coil + 0.09 * retract;
                float whip = 0.85 * spring - 0.57 * recoil + 0.27 * rebound - 0.84 * coil + 1.05 * retract;
                float tip = saturate(tail.y / max(size * meshTipHeight, 0.001));
                tail.xz = tail.xz * (1.0 - stretch * 0.58) + float2(0.85, -0.53) * (whip * tip * tip * size);
                tail.y = tail.y * (1.0 + stretch) + height * size;
                float3 positionWS = centerWS + tail;

                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionWS = positionWS;
                output.surfaceHeight = tail.y;
                output.heat = 1.0 - smoothstep(0.15, 0.65, age);
                output.fog = ComputeFogFactor(output.positionCS.z);
                output.uv = TRANSFORM_TEX(input.uvSizeAndAge.xy, _BaseMap);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                clip(input.surfaceHeight);

                half3 normal = normalize(input.normalWS);
                float3 positionWS = input.positionWS;
                float4 shadowCoord = ProjectLReceiverShadowCoord(positionWS);
                Light mainLight = GetMainLight(shadowCoord, positionWS, half4(1.0h, 1.0h, 1.0h, 1.0h));
                half face = ProjectLToonDiffuse(dot(normal, mainLight.direction) + 0.10h, 3.0, 0.0, 0.018);
                half lit = smoothstep(0.42h, 0.58h, mainLight.shadowAttenuation);
                half rim = 1.0h - saturate(dot(normal, GetWorldSpaceNormalizeViewDir(positionWS)));
                half3 baseColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half3 litTint = (0.60h + 0.50h * face + 0.14h * rim * rim).xxx;
                half3 shadeTint = half3(0.31h, 0.29h, 0.39h);
                half3 shell = baseColor * lerp(shadeTint, litTint, lit);
                half ground = 1.0h - smoothstep(0.04h, 1.10h, input.surfaceHeight);
                shell += _GroundGlow.rgb * ground * input.heat * (0.31h + 0.34h * (1.0h - face));
                return half4(MixFog(shell, input.fog), 1.0h);
            }
            ENDHLSL
        }
    }
}
