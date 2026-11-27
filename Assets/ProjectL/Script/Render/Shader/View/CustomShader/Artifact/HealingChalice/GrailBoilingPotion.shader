Shader "ProjectL/Artifact/GrailBoilingPotion"
{
    Properties
    {

        [Header(Magic Potion)]
        _BoilSpeed ("끓는 속도", Range(0,3)) = 1
        _BubbleHeight ("기포 높이 (로컬 단위)", Range(0,0.09)) = 0.048
        _BubbleDensity ("기포 밀도", Range(2,6)) = 3.4
        [HDR] _PotionGlow ("기포 발광색", Color) = (0.19,1.4,0.055,1)
        _GlowStrength ("발광 강도", Range(0,4)) = 1.3

        _FoamToon ("기포 카툰 대비", Range(0,1)) = 0.78

        [Header(Surface)]
        [HideInInspector] _Surface ("표면 타입", Float) = 0
        [MainTexture] _BaseMap ("기본 텍스처", 2D) = "white" {}
        [MainColor] _BaseColor ("기본 색", Color) = (0.045,0.30,0.11,1)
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
        #define PROJECTL_EXTRA_MATERIAL_FIELDS float _BoilSpeed; float _BubbleHeight; float _BubbleDensity; float _GlowStrength; float4 _PotionGlow; float _FoamToon;
        #include "Assets/ProjectL/Script/Render/Shader/Core/Includes/Stylized/ProjectLStylizedInput.hlsl"
        #include "Assets/ProjectL/Script/Render/Shader/Core/Includes/Stylized/ProjectLStylizedCartoon.hlsl"
        // 공간을 작은 칸으로 나눠 기포마다 발생 위치, 주기와 크기를 달리한다.
        float3 PotionSurface(float2 uv)
        {
            float2 p = uv * _BubbleDensity;
            float2 cell = floor(p);
            float3 seed = frac(sin(dot(cell, float2(17.13, 41.71)) + float3(0, 2.1, 4.6)) * 4375.19);
            float clock = _Time.y * _BoilSpeed;
            float cycle = frac(clock * lerp(0.59, 1.07, seed.x) + seed.y);
            float2 delta = frac(p) - 0.5 - (seed.yz - 0.5) * 0.17;
            float distanceToCenter = length(delta);
            float rise = smoothstep(0.04, 0.67, cycle);
            float collapse = 1.0 - smoothstep(0.67, 0.76, cycle);
            float radius = lerp(0.09, 0.31, rise) * lerp(0.78, 1.1, seed.z);
            float dome = saturate(1.0 - dot(delta, delta) / (radius * radius));
            float bubble = rise * collapse * dome * dome;

            float afterPop = smoothstep(0.67, 0.75, cycle) * (1.0 - smoothstep(0.80, 1.0, cycle));
            float ringRadius = lerp(radius * 0.65, 0.41, saturate((cycle - 0.67) / 0.33));
            float ring = afterPop * (1.0 - smoothstep(0.012, 0.051, abs(distanceToCenter - ringRadius)));
            float2 rim = abs(uv - 0.5);
            float edge = min(min(0.4797 - rim.x, 0.4737 - rim.y), 0.81 - rim.x - rim.y);
            float inside = smoothstep(0.0, 0.075, edge);
            float swirl = sin(uv.y * 14.0 + clock * 1.8 + 1.7 * sin(uv.x * 9.0 - clock));
            float height = inside * (bubble + 0.16 * ring + 0.10 * swirl);
            float glint = rise * collapse * dome * exp2(-110.0 * dot(delta - radius * 0.32, delta - radius * 0.32));
            return float3(height, inside * (0.18 * bubble + 0.80 * glint + 0.95 * ring), 0.5 + 0.5 * swirl);
        }

        void BoilPotion(inout float4 positionOS, inout float3 normalOS, float4 tangentOS, float2 uv)
        {
            const float du = 0.003;
            float h = PotionSurface(uv).x;
            float2 slope = float2(PotionSurface(uv + float2(du, 0)).x - h,
                                  PotionSurface(uv + float2(0, du)).x - h) * (_BubbleHeight / (du * 0.765));
            float3 tangent = SafeNormalize(tangentOS.xyz);
            float3 bitangent = cross(normalOS, tangent) * tangentOS.w;
            positionOS.y += h * _BubbleHeight;
            normalOS = SafeNormalize(normalOS - tangent * slope.x - bitangent * slope.y);
        }

        half3 PotionEmission(float2 uv)
        {
            float3 surface = PotionSurface(uv);
            // 기포의 둥근 밝은 면과 터진 직후의 테두리를 두 단계로 읽히게 한다.
            float aa = clamp(fwidth(surface.y), 0.016, 0.12);
            float band = 0.42 * smoothstep(0.14 - aa, 0.14 + aa, surface.y)
                       + 0.55 * smoothstep(0.48 - aa, 0.48 + aa, surface.y);
            float foam = lerp(surface.y, band, _FoamToon);
            return _PotionGlow.rgb * _GlowStrength * (0.11 + 0.09 * surface.z + foam);
        }
        #define PROJECTL_STYLIZED_DEFORM_VERTEX(vertex) BoilPotion(vertex.positionOS, vertex.normalOS, vertex.tangentOS, vertex.uv)
        #define PROJECTL_STYLIZED_EXTRA_EMISSION(input) PotionEmission(input.uv)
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
