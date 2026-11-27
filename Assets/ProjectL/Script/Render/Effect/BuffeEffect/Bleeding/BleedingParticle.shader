Shader "ProjectL/Effects/BleedingParticle"
{
    Properties
    {
        [MainColor] _BaseColor ("피 색", Color) = (0.62,0.012,0.025,1)
        _SpecColor ("젖은 표면 반사", Color) = (0.16,0.035,0.025,1)
        _Smoothness ("표면 매끄러움", Range(0,1)) = 0.65
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog
            #define _SURFACE_TYPE_TRANSPARENT 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _SpecColor;
                half _Smoothness;
            CBUFFER_END
            struct A {float4 positionOS:POSITION;float3 normalOS:NORMAL;half4 color:COLOR;};
            struct V {float4 positionCS:SV_POSITION;float3 positionWS:TEXCOORD0;half3 normalWS:TEXCOORD1;half4 color:COLOR;half fog:TEXCOORD2;half3 vertexLighting:TEXCOORD3;};
            V Vert(A i)
            {
                V o;o.positionWS=TransformObjectToWorld(i.positionOS.xyz);o.positionCS=TransformWorldToHClip(o.positionWS);
                o.normalWS=TransformObjectToWorldNormal(i.normalOS);o.color=i.color;o.fog=ComputeFogFactor(o.positionCS.z);
                o.vertexLighting=VertexLighting(o.positionWS,normalize(o.normalWS));return o;
            }
            half4 Frag(V i):SV_Target
            {
                InputData lightInput=(InputData)0;
                lightInput.positionWS=i.positionWS;lightInput.normalWS=NormalizeNormalPerPixel(i.normalWS);
                lightInput.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.positionWS);
                lightInput.shadowCoord=TransformWorldToShadowCoord(i.positionWS);
                lightInput.bakedGI=SampleSH(lightInput.normalWS);lightInput.vertexLighting=i.vertexLighting;
                lightInput.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.positionCS);lightInput.shadowMask=half4(1,1,1,1);
                SurfaceData surface=(SurfaceData)0;
                surface.albedo=_BaseColor.rgb*i.color.rgb;surface.specular=_SpecColor.rgb;surface.smoothness=_Smoothness;
                surface.occlusion=1;surface.normalTS=half3(0,0,1);surface.alpha=_BaseColor.a*i.color.a;
                // 어두운 전장에서도 핏방울의 붉은 실루엣이 남게 한다.
                surface.emission=surface.albedo*.07h;
                half4 color=UniversalFragmentBlinnPhong(lightInput,surface);color.rgb=MixFog(color.rgb,i.fog);return color;
            }
            ENDHLSL
        }
    }
}
