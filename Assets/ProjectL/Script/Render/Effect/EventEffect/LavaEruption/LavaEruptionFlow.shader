Shader "ProjectL/Effects/LavaEruptionFlow"
{
    Properties
    {
        [HDR] _HotColor ("뜨거운 용암 면", Color) = (1.35,0.68,0.055,1)
        _EdgeColor ("짙은 용암 면", Color) = (0.68,0.045,0.004,1)
        _Core ("중심 밝기", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _HotColor;
                half4 _EdgeColor;
                float _Core;
            CBUFFER_END
            struct A {float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; half4 color:COLOR;};
            struct V {float4 positionCS:SV_POSITION; half3 normalWS:TEXCOORD0; float2 uv:TEXCOORD1; half4 color:COLOR; half fog:TEXCOORD2;};
            V Vert(A i)
            {
                V o;
                float3 pos=i.positionOS.xyz;
                float height=saturate(i.uv.y);
                // 면의 형태를 지키는 작은 파동이 위로 흘러간다.
                pos.x+=sin(height*13-_Time.y*23+pos.z*3)*.035*height;
                pos.z+=sin(height*17-_Time.y*26+pos.x*2)*.025*height;
                o.positionCS=TransformObjectToHClip(pos);
                o.normalWS=TransformObjectToWorldNormal(i.normalOS);
                o.uv=i.uv;o.color=i.color;o.fog=ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                clip(i.color.a - 0.035h);
                half3 n=normalize(i.normalWS);
                Light sun=GetMainLight();
                half direct=saturate(dot(n,sun.direction));
                // 고정된 시선 방향이 아니라 실제 면 방향의 차이를 보존한다.
                half facet=saturate(dot(n,normalize(float3(-.45,.65,-.55))));
                half heat=saturate(i.uv.x*.5+facet*.38+_Core*.15);
                half3 baseColor=lerp(_EdgeColor.rgb,_HotColor.rgb,heat);
                half3 illumination=.32+SampleSH(n)*.22+sun.color*direct*.55;
                half3 rgb=baseColor*(illumination+.40);
                // 희게 포화시키는 가산 겹침 대신 표면 색과 음영을 유지한다.
                return half4(MixFog(rgb,i.fog),i.color.a*_HotColor.a);
            }
            ENDHLSL
        }
    }
}
