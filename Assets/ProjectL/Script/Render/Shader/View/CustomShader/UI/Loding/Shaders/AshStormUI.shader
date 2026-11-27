// 챕터 2 로딩 배경(화산재·불씨). 위젯 SandstormTransitionVisual이 넣는 속성 넷
// (_Phase·_Progress·_PresentationTime·_Aspect)과 UI 스텐실 속성은 SandstormUI.shader와 이름이 같다.
// 설계: docs/superpowers/specs/2026-11-24-chapter2-loading-ash-design.md LA2
Shader "ProjectL/UI/AshStorm"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
        _NoiseTex ("Smoke Noise", 2D) = "gray" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _AshColor ("Ash Color", Vector) = (0.10,0.075,0.07,1)
        _SmokeColor ("Smoke Color", Vector) = (0.30,0.22,0.20,1)
        _Turbulence ("Turbulence", Range(0,2)) = 1
        _WindSpeed ("Wind Speed", Range(0.1,3)) = 1
        _GlowColor ("Glow Color", Vector) = (0.85,0.22,0.05,1)
        _GlowHeight ("Glow Height", Range(0,1)) = 0.45
        _GlowStrength ("Glow Strength", Range(0,2)) = 0.6
        _FlakeColor ("Flake Color", Vector) = (0.55,0.52,0.50,1)
        _FlakeStrength ("Flake Strength", Range(0,1)) = 0.35
        _EmberColor ("Ember Color", Vector) = (1.0,0.62,0.18,1)
        _EmberStrength ("Ember Strength", Range(0,2)) = 0.9
        _EmberSpeed ("Ember Speed", Range(0.1,3)) = 1
        _EmberDensity ("Ember Density", Range(0,1)) = 0.3
        _Phase ("Phase", Float) = 0
        _Progress ("Progress", Range(0,1)) = 0
        _PresentationTime ("Unscaled Presentation Time", Float) = 0
        _Aspect ("Aspect", Float) = 1.77778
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
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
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
            sampler2D _NoiseTex;
            fixed4 _Color;
            float4 _AshColor, _SmokeColor, _GlowColor, _FlakeColor, _EmberColor, _ClipRect;
            float _Phase, _Progress, _PresentationTime, _Aspect, _Turbulence, _WindSpeed;
            float _GlowHeight, _GlowStrength, _FlakeStrength, _EmberStrength, _EmberSpeed, _EmberDensity;

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.localPosition = input.vertex;
                output.vertex = UnityObjectToClipPos(input.vertex);
                // SandstormUI와 같이 위가 0, 아래가 1이다.
                output.uv = float2(input.uv.x, 1.0 - input.uv.y);
                output.color = input.color * _Color;
                return output;
            }

            float Noise(float2 p)
            {
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return tex2Dlod(_NoiseTex, float4((floor(p) + f + 0.5) / 64.0, 0, 0)).r;
            }

            float2 Eddy(int index, float time)
            {
                return float2(frac(0.08 + time * 0.145 + index * 0.37) * 1.5 - 0.25,
                    0.18 + index * 0.3 + 0.075 * sin(time * 1.4 + index * 2.0));
            }

            float2 Curl(float2 uv, float time)
            {
                float2 field = 0;
                [unroll] for (int i = 0; i < 3; i++)
                {
                    float2 d = uv - Eddy(i, time);
                    d.y *= 0.72;
                    float falloff = exp(-dot(d, d) / 0.027) * (i == 1 ? -1.8 : 1.8);
                    field += float2(-d.y, d.x) * falloff;
                }
                return field * _Turbulence;
            }

            // 사본: 원본은 SandstormUI.shader의 Coverage. 시간·단계의 뜻이 1장과 같아야
            // 로딩 시스템이 보는 "다 덮였다"가 같은 순간이 되므로 두 곳을 함께 고친다.
            float Coverage(float2 uv, float turbulence, float time)
            {
                if (_Phase < 0.5) return 0;
                // 대기와 완료 페이드는 전체 CanvasGroup의 농도를 사용한다.
                if (_Phase > 1.5) return 1;
                float front = -0.4 + 1.8 * saturate(_Progress) + (uv.y - 0.5) * 0.18 +
                    0.055 * sin(uv.y * 12.0 - time * 2.0) + 0.03 * sin(uv.y * 25.0 + time * 3.0);
                float density = smoothstep(-0.16, 0.16, front - uv.x + turbulence * 0.13);
                return density;
            }

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1,311.7))) * 43758.5453);
            }

            float3 Hash3(float2 cell)
            {
                return float3(Hash(cell), Hash(cell + 19.27), Hash(cell + 47.13));
            }

            // 화면 픽셀마다 다른 아주 작은 값. 어두운 색 띠(계단)를 흩어 없앤다.
            float Dither(float2 pixel)
            {
                return frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715)))) - 0.5;
            }

            // 재 조각 한 겹. 칸 하나에 조각 하나(절반만 보임). velocity는 칸 좌표가 흐르는 속도라
            // 조각은 화면에서 그 반대쪽으로 움직인다(x 양수 = 왼쪽으로, y 양수 = 위로).
            float Flakes(float2 uv, float2 curl, float time, float scaleY, float2 velocity, float seed)
            {
                float2 scale = float2(max(_Aspect, 0.1) * scaleY, scaleY);
                float2 p = (uv + curl * 0.45) * scale + velocity * time;
                float2 cell = floor(p);
                float3 random = Hash3(cell + seed);
                float2 center = 0.25 + random.xy * 0.5;
                center.x += sin(time * 1.7 + random.x * 6.2831) * 0.1;
                float2 d = frac(p) - center;
                float s, c;
                sincos(time * (1.0 + random.y * 2.0) + random.z * 6.2831, s, c);
                d = float2(c * d.x - s * d.y, s * d.x + c * d.y);
                float size = 0.04 + random.y * 0.05;
                float width = max(fwidth(p.y), 0.01);
                float shape = length(d * float2(1.0, 2.4));
                return (1.0 - smoothstep(size, size + width, shape)) * step(0.5, random.z) * (0.6 + 0.4 * random.x);
            }

            // 불씨 한 겹. 겹마다 흐르는 방향(velocity, 뜻은 Flakes와 같다)이 다르고, 돌풍(gust)이 그 방향을
            // 시간에 따라 흔든다. 불씨 하나하나는 제 방향으로 조금 튀었다가 꺼지고 다시 피어난다.
            // 모양은 그 순간 움직이는 반대쪽으로 꼬리를 늘인 가는 캡슐이고, 밝은 심(반환값)과 번짐(halo)을 함께 그린다.
            // 머리 자리(0.26~0.74)·꼬리(최대 0.14)·번짐이 칸 안에 들어가야 칸 경계에서 잘리지 않는다.
            float Embers(float2 uv, float2 curl, float time, float scaleY, float2 velocity, float gust,
                float density, float seed, out float halo)
            {
                float2 scale = float2(max(_Aspect, 0.1) * scaleY, scaleY);
                float gustRate = 1.1 + frac(seed * 0.37) * 0.6;
                float a = time * gustRate + seed;
                float b = time * gustRate * 0.83 + seed * 1.7;
                // 칸 좌표가 흐르는 순간 속도. 겹 전체의 꼬리 방향이 된다.
                float2 flow = velocity + gust * gustRate * float2(cos(a), -0.83 * sin(b));
                float2 p = (uv + curl * 0.35) * scale + velocity * time + gust * float2(sin(a), cos(b));
                float2 cell = floor(p);
                float3 random = Hash3(cell + seed);

                float angle = random.x * 6.2831;
                float2 dash = float2(cos(angle), sin(angle));
                float rate = 0.5 + random.y * 0.7;
                float life = frac(time * rate + random.z * 7.0);
                float2 center = 0.36 + random.xy * 0.28 + dash * (life - 0.5) * 0.2;

                float2 trail = normalize(flow - dash * (0.2 * rate));
                float tailLength = 0.07 + random.y * 0.07;
                float2 d = frac(p) - center;
                float along = clamp(dot(d, trail), 0.0, tailLength);
                float dist = length(d - trail * along);
                float head = 1.0 - along / tailLength;
                float width = max(fwidth(p.y), 0.004);
                float radius = 0.010 + random.x * 0.012;
                float alive = step(1.0 - density, random.z) *
                    smoothstep(0.0, 0.12, life) * (1.0 - smoothstep(0.72, 1.0, life));
                float flicker = (0.7 + 0.3 * sin(time * (7.0 + random.y * 8.0) + random.x * 6.2831)) * alive;
                halo = exp(-dist * dist / 0.003) * flicker * (0.4 + 0.6 * head);
                return (1.0 - smoothstep(radius, radius + width, dist)) * flicker * (0.35 + 0.65 * head);
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                float time = _PresentationTime * _WindSpeed;
                float emberTime = _PresentationTime * _EmberSpeed;
                float2 uv = input.uv;
                float2 curl = Curl(uv, time);

                // 재 구름: 1장 모래바람처럼 화면을 채우며 흐르는 부드러운 연기 얼룩 세 겹.
                float2 warped = uv + curl;
                float n1 = Noise(warped * float2(2.6,3.8) + float2(-time * 0.45, time * 0.22));
                float n2 = Noise(warped * float2(6.5,9) + float2(-time * 1.1 + n1 * 0.9, time * 0.4));
                float n3 = Noise(warped * float2(15,22) + float2(-time * 2.2, time * 0.7));
                float turbulence = (n1 - 0.5) * 1.2 + (n2 - 0.5) * 0.55;
                float alpha = Coverage(uv, turbulence, time) * input.color.a;
                float smoke = smoothstep(0.3, 0.75, n1 * 0.65 + n2 * 0.27 + n3 * 0.08);
                float3 rgb = lerp(_AshColor.rgb, _SmokeColor.rgb, smoke);

                // 아래쪽 불빛: 화면 아래에서 올라오고 연기 얼룩에 따라 일렁인다.
                float glow = smoothstep(1.0 - _GlowHeight, 1.0, uv.y + (n2 - 0.5) * 0.22) *
                    (0.8 + 0.2 * sin(time * 2.1 + n1 * 6.2831));
                rgb += _GlowColor.rgb * glow * _GlowStrength * (1.0 - smoke * 0.45);

                // 재 조각 세 겹: 왼쪽 아래로, 오른쪽 아래로, 열기에 떠밀려 위로.
                float flakes = saturate(
                    Flakes(uv, curl, time, 8.0, float2(0.9, -1.0), 0.0) +
                    Flakes(uv, curl, time, 14.0, float2(-0.6, -0.55), 31.7) * 0.7 +
                    Flakes(uv, curl, time, 22.0, float2(0.25, 0.5), 67.9) * 0.5);
                rgb = lerp(rgb, _FlakeColor.rgb, flakes * _FlakeStrength);

                // 불씨 다섯 겹: 겹마다 다른 쪽으로 날린다. 뜨거운 겹(주황)과 식은 겹(붉은색)을 나눠 칠한다.
                float amount = saturate(_EmberDensity);
                float halo1, halo2, halo3, halo4, halo5;
                float core1 = Embers(uv, curl, emberTime, 5.5, float2(0.9, 2.2), 0.30, 0.55 * amount, 7.3, halo1);     // 가까이: 왼쪽 위로
                float core2 = Embers(uv, curl, emberTime, 8.5, float2(-1.6, 1.3), 0.28, 0.45 * amount, 53.1, halo2);   // 오른쪽 위로
                float core3 = Embers(uv, curl, emberTime, 11.0, float2(-2.0, -0.6), 0.25, 0.35 * amount, 91.7, halo3); // 오른쪽 아래로 가로지름
                float core4 = Embers(uv, curl, emberTime, 7.0, float2(1.4, -1.0), 0.30, 0.35 * amount, 23.9, halo4);   // 왼쪽 아래로 떨어짐
                float core5 = Embers(uv, curl, emberTime, 15.0, float2(0.3, 1.5), 0.22, 0.40 * amount, 137.3, halo5);  // 멀리: 위로
                float rising = lerp(0.6, 1.0, uv.y);
                float core = saturate(core1 + (core2 + core4) * 0.85 + (core3 + core5) * 0.7) * rising;
                float haloHot = saturate(halo1 + (halo2 + halo4) * 0.8) * rising;
                float haloCool = saturate(halo3 * 0.8 + halo5 * 0.7) * rising;
                rgb += _EmberColor.rgb * haloHot * 1.1 * _EmberStrength;
                rgb += _EmberColor.rgb * float3(1.0, 0.5, 0.4) * haloCool * 1.2 * _EmberStrength;
                rgb = lerp(rgb, lerp(_EmberColor.rgb, float3(1.0,0.95,0.8), 0.6), saturate(core * _EmberStrength * 1.3));

                rgb = saturate(rgb + Dither(input.vertex.xy) * (1.5 / 255.0));
                #ifndef UNITY_COLORSPACE_GAMMA
                    rgb = GammaToLinearSpace(rgb);
                #endif
                fixed4 value = fixed4(rgb * input.color.rgb, alpha);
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
