// 챕터 2 로딩의 말·마차. JourneyAtlasUI.shader 위에 그을린 느낌을 덧입힌다.
// 위젯이 시간을 넣지 않으므로 시간에 따라 변하지 않는다. 그을음은 아틀라스 좌표 기준이라
// 걸음 변형에도 그림에 붙어 있다.
// 설계: docs/superpowers/specs/2026-11-24-chapter2-loading-ash-design.md LA3
Shader "ProjectL/UI/JourneyAtlasScorched"
{
    Properties
    {
        [PerRendererData] _MainTex ("Atlas", 2D) = "white" {}
        _NoiseTex ("Soot Noise", 2D) = "gray" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Darken ("Darken", Range(0,1)) = 0.8
        _SootColor ("Soot Color", Color) = (0.18,0.13,0.12,1)
        _SootAmount ("Soot Amount", Range(0,1)) = 0.45
        _SootScale ("Soot Scale", Float) = 6
        _EmberTint ("Ember Tint", Color) = (1.0,0.55,0.30,1)
        _EmberTintStrength ("Ember Tint Strength", Range(0,1)) = 0.25
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            struct Attributes { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float4 localPosition : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            sampler2D _MainTex;
            sampler2D _NoiseTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _SootColor, _EmberTint;
            float _Darken, _SootAmount, _SootScale, _EmberTintStrength;

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.localPosition = input.vertex;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                output.color = input.color * _Color;
                return output;
            }

            // 부드러운 값 노이즈. p의 1 = 노이즈 텍스처(64×64) 한 칸. 칸 사이를 부드럽게 이어
            // 낱낱의 점 대신 얼룩이 된다. 원본은 SandstormUI.shader의 Noise.
            float Noise(float2 p)
            {
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return tex2Dlod(_NoiseTex, float4((floor(p) + f + 0.5) / 64.0, 0, 0)).r;
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                fixed4 value = (tex2D(_MainTex, input.uv) + _TextureSampleAdd) * input.color;
                float3 rgb = value.rgb;
                float luminance = dot(rgb, float3(0.299, 0.587, 0.114));

                // 재를 뒤집어쓴 듯 전체를 어둡게.
                rgb *= _Darken;

                // 그을음 얼룩: 노이즈 두 겹, 아틀라스 좌표 기준. _SootScale = 아틀라스 한 변에 들어가는 얼룩 칸 수.
                float2 sootUv = input.uv * _SootScale;
                float soot = Noise(sootUv) * 0.65 + Noise(sootUv * 2.3 + 7.1) * 0.35;
                float threshold = 1.0 - _SootAmount;
                float sootMask = smoothstep(threshold, threshold + 0.25, soot) * step(0.001, _SootAmount);
                rgb = lerp(rgb, _SootColor.rgb * (0.5 + luminance * 0.5), sootMask);

                // 밝은 면에 불빛 물들임. 선형 색 공간 밝기라 sRGB 중간 회색(약 0.21)부터 물든다.
                rgb += _EmberTint.rgb * smoothstep(0.12, 0.6, luminance) * _EmberTintStrength;

                value.rgb = saturate(rgb);
                #ifdef UNITY_UI_CLIP_RECT
                    value.a *= UnityGet2DClipping(input.localPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                    clip(value.a - 0.001);
                #endif
                return value;
            }
            ENDCG
        }
    }
}
