Shader "ProjectL/UI/ScrollPaper"
{
    Properties
    {
        [PerRendererData] _MainTex ("Paper", 2D) = "white" {}
        [NoScaleOffset] _RollTex ("Rolled Ends", 2D) = "white" {}
        _RollUVRect ("Rolled Ends UV Rect (XY Offset, ZW Size)", Vector) = (0,0,1,1)
        _Color ("Tint", Color) = (1,1,1,1)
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
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="False" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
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

            struct Input
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float4 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varying
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float4 uv : TEXCOORD0;
                float2 local : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            sampler2D _MainTex;
            sampler2D _RollTex;
            float4 _RollUVRect;
            fixed4 _Color;
            float4 _ClipRect;

            Varying Vert(Input v)
            {
                Varying o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.local = v.vertex.xy;
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 Frag(Varying i) : SV_Target
            {
                // ScrollPaperGraphic의 UV 계약: 본체 0~0.75, 양끝 0.75~1.
                // 좌우 반전과 말림 위치는 기존 메시를 따르고 그림만 교체합니다.
                fixed4 paper;
                if (i.uv.x > 0.75)
                {
                    float2 rollUV = float2((i.uv.x - 0.75) * 4.0, i.uv.y);
                    paper = tex2D(_RollTex, _RollUVRect.xy + rollUV * _RollUVRect.zw);
                }
                else
                {
                    paper = tex2D(_MainTex, i.uv.xy);
                }
                clip(paper.a - 0.43);
                paper *= i.color;
                #ifdef UNITY_UI_CLIP_RECT
                    paper.a *= UnityGet2DClipping(i.local, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                    clip(paper.a - 0.001);
                #endif
                return paper;
            }
            ENDCG
        }
    }
}
