Shader "ProjectL/Artifact/LavaHeatedMetal"
{
    Properties
    {

        [Header(Heated Metal)]
        _Heat ("금속 온도", Range(0,1)) = 0.86
        _HeatOrigin ("열원 중심 (로컬 좌표)", Vector) = (0,0.18,0,0)
        _HeatRadius ("가열 반경", Range(0.05,3)) = 0.52
        _FlameHeight ("불빛이 올라가는 높이", Range(0.1,3)) = 1.25
        _FlameSpeed ("불길 상승 속도", Range(0,3)) = 0.7
        _Incandescence ("백열 강도", Range(0,5)) = 1.7

        [Header(Surface)]
        [HideInInspector] _Surface ("표면 타입", Float) = 0
        [MainTexture] _BaseMap ("기본 텍스처", 2D) = "white" {}
        [MainColor] _BaseColor ("기본 색", Color) = (1,1,1,1)
        [Normal] _BumpMap ("노멀맵", 2D) = "bump" {}
        _BumpScale ("노멀 강도", Range(0,2)) = 1
        _OcclusionMap ("AO 텍스처 G", 2D) = "white" {}
        _OcclusionStrength ("AO 강도", Range(0,1)) = 1
        _EmissionMap ("발광 텍스처", 2D) = "white" {}
        [HDR] _EmissionColor ("발광 색", Color) = (0,0,0,1)
        _EmissionStrength ("발광 강도", Range(0,10)) = 1
        [Toggle] _AlphaClip ("알파 컷아웃", Float) = 0
        _Cutoff ("알파 기준", Range(0,1)) = 0.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("렌더링 면", Float) = 2

        [Header(Lighting)]
        _ShadeColor ("그늘 색 배율", Color) = (0.25,0.28,0.38,1)
        _AmbientStrength ("환경광 강도", Range(0,2)) = 1
        _DirectStrength ("직접광 강도", Range(0,3)) = 1
        [Toggle] _ReceiveShadows ("실시간 그림자 받기", Float) = 1

        [Header(Cartoon)]
        _ShadingSteps ("명암 단계", Range(2,20)) = 3
        _ShadeThreshold ("명암 경계 위치", Range(0,1)) = 0.5
        _ShadeSoftness ("명암 경계 부드러움", Range(0,0.2)) = 0
        [HideInInspector] _HalfLambertPower ("Unused Half Lambert Power", Float) = 2

        [Header(Specular)]
        _SpecularMap ("스펙큘러 마스크 RGB", 2D) = "white" {}
        [HDR] _SpecularColor ("스펙큘러 색", Color) = (1,1,1,1)
        _SpecularIntensity ("스펙큘러 강도", Range(0,5)) = 0.3
        _SpecularPower ("스펙큘러 집중도", Range(1,256)) = 48
        _SpecularThreshold ("스펙큘러 단계 기준", Range(0,1)) = 0.5
        _SpecularSoftness ("스펙큘러 경계", Range(0,0.5)) = 0.02

        [Header(Light Facing Rim)]
        [HDR] _RimColor ("림 색", Color) = (1,0.85,0.65,1)
        _RimIntensity ("림 강도", Range(0,5)) = 0.7
        _RimWidth ("림 폭", Range(0,1)) = 0.35
        _RimSoftness ("림 경계 부드러움", Range(0,0.5)) = 0.05
        _RimPower ("림 시선 곡선", Range(0.1,8)) = 1
        _RimLightThreshold ("림 광원 방향 시작점", Range(0,0.95)) = 0.1
        _RimLightSoftness ("림 광원 방향 경계", Range(0,0.5)) = 0.05
        _RimLightPower ("림 광원 방향 곡선", Range(0.1,8)) = 1

        [Header(Outline)]
        _OutlineColor ("외곽선 색", Color) = (0.035,0.025,0.05,1)
        _OutlineWidth ("외곽선 폭 월드 단위", Range(0,0.1)) = 0
        [HideInInspector] _SrcBlend ("Source Blend", Float) = 1
        [HideInInspector] _DstBlend ("Destination Blend", Float) = 0
        [HideInInspector] _SrcBlendAlpha ("Source Alpha Blend", Float) = 1
        [HideInInspector] _DstBlendAlpha ("Destination Alpha Blend", Float) = 0
        [HideInInspector] _ZWrite ("Depth Write", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" "DisableBatching" = "True" }
        HLSLINCLUDE
        #define PROJECTL_STYLIZED_SURFACE_ALPHA 1
        #define PROJECTL_EXTRA_MATERIAL_FIELDS float4 _HeatOrigin; float _Heat; float _HeatRadius; float _FlameHeight; float _FlameSpeed; float _Incandescence;
        #include "Assets/ProjectL/Script/Render/Shader/Core/Includes/Stylized/ProjectLStylizedInput.hlsl"
        #include "Assets/ProjectL/Script/Render/Shader/Core/Includes/Stylized/ProjectLStylizedCartoon.hlsl"
        float MetalHash(float2 cell)
        {
            float3 h = frac(cell.xyx * float3(0.1031, 0.1030, 0.0973));
            h += dot(h, h.yzx + 33.33);
            return frac((h.x + h.y) * h.z);
        }

        float MetalNoise(float2 p)
        {
            float2 cell = floor(p);
            float2 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(MetalHash(cell), MetalHash(cell + float2(1,0)), f.x),
                        lerp(MetalHash(cell + float2(0,1)), MetalHash(cell + 1.0), f.x), f.y);
        }

        half3 HeatedMetalEmission(float3 positionWS)
        {
            float3 local = TransformWorldToObject(positionWS) - _HeatOrigin.xyz;
            float2 xz = local.xz / max(_HeatRadius, 0.001);
            float radial = length(xz);
            float h = local.y / max(_FlameHeight, 0.001);
            float t = _Time.y * _FlameSpeed;
            // 서로 다른 방향으로 접은 두 좌표를 사용해 원통의 UV 이음새 없이 불빛이 상승한다.
            float2 flow = float2(dot(xz, float2(2.6, 1.8)), h * 2.6 - t);
            float bend = MetalNoise(float2(dot(xz, float2(-1.5, 2.2)), h * 1.7 - t * 0.63));
            float tongue = MetalNoise(flow + float2(1.5 * bend, bend * 0.3));
            float detail = MetalNoise(flow * 2.13 + float2(bend * 2.0, -t * 0.32));

            // 축열된 금속은 천천히 식고, 그 위의 밝은 불끝만 가늘게 갈라진다.
            float heatedArea = 1.0 - smoothstep(0.72, 1.02, radial);
            float baseHeat = 1.0 - smoothstep(-0.12, 0.88, abs(h) + radial * 0.14);
            float front = 0.20 + 0.65 * tongue + 0.22 * detail - max(h, 0.0);
            float flame = smoothstep(-0.08, 0.32, front);
            float temp = saturate(_Heat * heatedArea * (0.75 * baseHeat + 0.45 * flame + 0.13 * detail * flame));
            half3 ember = half3(0.75, 0.022, 0.003) * smoothstep(0.08, 0.62, temp);
            half3 orange = half3(1.35, 0.30, 0.012) * smoothstep(0.51, 0.84, temp);
            half3 gold = half3(1.1, 0.86, 0.26) * smoothstep(0.83, 1.0, temp);
            return (ember + orange + gold) * _Incandescence;
        }
        #define PROJECTL_STYLIZED_EXTRA_EMISSION(input) HeatedMetalEmission(input.positionWS)
        #include "Assets/ProjectL/Script/Render/Shader/Core/Includes/Stylized/ProjectLStylizedPasses.hlsl"
        ENDHLSL

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "ProjectLCartoonOutline" }
            Cull Front ZWrite Off ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma vertex ProjectLStylizedOutlineVert
            #pragma fragment ProjectLStylizedOutlineFrag
            #pragma multi_compile_local_fragment _ PROJECTL_COMBAT_BOARD_CUTOUT
            #pragma multi_compile_fog
            ENDHLSL
        }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull [_Cull] ZWrite [_ZWrite] ZTest LEqual
            Blend [_SrcBlend] [_DstBlend], [_SrcBlendAlpha] [_DstBlendAlpha]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma vertex ProjectLStylizedVert
            #pragma fragment ProjectLStylizedForwardFrag
            #pragma multi_compile_local_fragment _ PROJECTL_COMBAT_BOARD_CUTOUT
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ DYNAMICLIGHTMAP_ON
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ USE_LEGACY_LIGHTMAPS
            #pragma multi_compile_fog
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            Cull [_Cull] ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma vertex ProjectLStylizedShadowVert
            #pragma fragment ProjectLStylizedShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull [_Cull] ZWrite On ZTest LEqual ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma vertex ProjectLStylizedVert
            #pragma fragment ProjectLStylizedDepthFrag
            #pragma multi_compile_local_fragment _ PROJECTL_COMBAT_BOARD_CUTOUT
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormalsOnly" }
            Cull [_Cull] ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma vertex ProjectLStylizedVert
            #pragma fragment ProjectLStylizedDepthNormalsFrag
            #pragma multi_compile_local_fragment _ PROJECTL_COMBAT_BOARD_CUTOUT
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "NormalOnly"
            Tags { "LightMode" = "NormalOnly" }
            Cull [_Cull] ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma vertex ProjectLStylizedVert
            #pragma fragment ProjectLStylizedNormalFrag
            #pragma multi_compile_local_fragment _ PROJECTL_COMBAT_BOARD_CUTOUT
            ENDHLSL
        }
        Pass
        {
            Name "EffectOcclusionMask"
            Tags { "LightMode" = "ProjectLEffectOcclusion" }
            Cull [_Cull] ZWrite Off ZTest Always
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma vertex ProjectLStylizedVert
            #pragma fragment ProjectLCartoonEffectOcclusionFrag
            #pragma multi_compile_local_fragment _ PROJECTL_COMBAT_BOARD_CUTOUT
            #include "Assets/ProjectL/Script/Render/RendererFeatures/Systems/EffectOcclusionOutline/CartoonEffectOcclusion.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }
            Cull Off ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma vertex ProjectLStylizedMetaVert
            #pragma fragment ProjectLStylizedMetaFrag
            #pragma shader_feature EDITOR_VISUALIZATION
            ENDHLSL
        }
    }
    Fallback Off
}
