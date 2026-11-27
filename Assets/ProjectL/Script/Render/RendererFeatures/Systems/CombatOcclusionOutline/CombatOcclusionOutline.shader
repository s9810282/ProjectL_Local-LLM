Shader "Hidden/ProjectL/CombatOcclusionOutline"
{
    Properties
    {
        [HideInInspector] _EnemyOutlineColor ("Enemy Outline Color", Color) = (0, 0, 0, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "CombatOcclusionOutline"
            Cull Off
            ZTest Always
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha, Zero One

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D_X_FLOAT(_CombatOutlineSceneDepth);
            TEXTURE2D_X_FLOAT(_CombatOutlineChainMask);
            TEXTURE2D_X_FLOAT(_CombatOutlineEnemyDepth);
            TEXTURE2D_X_FLOAT(_CombatOutlinePillarDepth);

            CBUFFER_START(UnityPerMaterial)
                half4 _EnemyOutlineColor;
            CBUFFER_END

            static const int2 OutlineOffsets[12] =
            {
                int2(-1, 0), int2(1, 0), int2(0, -1), int2(0, 1),
                int2(-1, -1), int2(1, -1), int2(-1, 1), int2(1, 1),
                int2(-2, 0), int2(2, 0), int2(0, -2), int2(0, 2)
            };
            static const float DepthBias = 0.02;
            static const float PillarDepthTolerance = 0.03;
            static const half4 ChainOutlineColor = half4(1.0, 0.06, 0.04, 0.95);

            struct Attributes
            {
                uint vertexID : SV_VertexID;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                return output;
            }

            bool HasDepth(float rawDepth)
            {
                #if UNITY_REVERSED_Z
                    return rawDepth > 0.0;
                #else
                    return rawDepth < 1.0;
                #endif
            }

            float EyeDepth(float rawDepth)
            {
                return unity_OrthoParams.w > 0.5
                    ? LinearDepthToEyeDepth(rawDepth)
                    : LinearEyeDepth(rawDepth, _ZBufferParams);
            }

            bool IsEnemyHidden(int2 pixel)
            {
                float rawSubject = LOAD_TEXTURE2D_X(_CombatOutlineEnemyDepth, pixel).r;
                if (!HasDepth(rawSubject))
                    return false;

                float rawScene = LOAD_TEXTURE2D_X(_CombatOutlineSceneDepth, pixel).r;
                if (!HasDepth(rawScene))
                    return false;

                float scene = EyeDepth(rawScene);
                if (EyeDepth(rawSubject) <= scene + DepthBias)
                    return false;
                // 적은 화면에서 바로 앞을 가린 표면이 기둥일 때 강조한다.
                float rawPillar = LOAD_TEXTURE2D_X(_CombatOutlinePillarDepth, pixel).r;
                return HasDepth(rawPillar) && abs(EyeDepth(rawPillar) - scene) <= PillarDepthTolerance;
            }

            bool IsEnemyOutline(int2 pixel, int2 lastPixel)
            {
                if (!IsEnemyHidden(pixel))
                    return false;

                [loop]
                for (int index = 0; index < 12; index++)
                {
                    int2 neighbor = clamp(pixel + OutlineOffsets[index], int2(0, 0), lastPixel);
                    if (!IsEnemyHidden(neighbor))
                        return true;
                }
                return false;
            }

            bool IsChainOutline(int2 pixel, int2 lastPixel)
            {
                if (LOAD_TEXTURE2D_X(_CombatOutlineChainMask, pixel).r <= -0.999)
                    return false;

                [loop]
                for (int index = 0; index < 12; index++)
                {
                    int2 neighbor = clamp(pixel + OutlineOffsets[index], int2(0, 0), lastPixel);
                    if (LOAD_TEXTURE2D_X(_CombatOutlineChainMask, neighbor).r <= -0.999)
                        return true;
                }
                return false;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                int2 pixel = int2(input.positionCS.xy);
                int2 lastPixel = int2(_ScaledScreenParams.xy) - 1;
                if (IsChainOutline(pixel, lastPixel))
                    return ChainOutlineColor;

                return IsEnemyOutline(pixel, lastPixel) ? _EnemyOutlineColor : 0;
            }
            ENDHLSL
        }
    }
}
