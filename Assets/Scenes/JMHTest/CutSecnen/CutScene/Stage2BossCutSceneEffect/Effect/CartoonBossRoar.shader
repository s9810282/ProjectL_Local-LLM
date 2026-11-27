Shader "ProjectL/Effects/CartoonBossRoar"
{
    Properties
    {
        _Ink ("Outline", Color) = (0.084, 0.041, 0.078, 1)
        _Paper ("Highlight", Color) = (1, 0.93, 0.77, 1)
        _Amber ("Accent", Color) = (1, 0.49, 0.21, 1)
        _RoarWhite ("Roar Highlight", Color) = (1, 0.98, 0.91, 1)
        _RoarRed ("Roar Accent", Color) = (1, 0.13, 0.19, 1)
        [PerRendererData] _Phase ("Phase", Range(0, 1)) = 1
        [PerRendererData] _EffectMode ("Effect Mode", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+18" }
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
                half4 _Ink;
                half4 _Paper;
                half4 _Amber;
                half4 _RoarWhite;
                half4 _RoarRed;
                float _Phase;
                float _EffectMode;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                return output;
            }

            float Stroke(float distance, float thickness, float edge)
            {
                return 1.0 - smoothstep(thickness - edge, thickness + edge, distance);
            }

            half4 Over(half4 underneath, half3 color, half opacity)
            {
                return half4(color * opacity, opacity) + underneath * (1.0h - opacity);
            }

            half4 DrawRing(half4 color, float radius, float angle, float edge, float age, float turns, half3 tint)
            {
                float phase = saturate(age);
                float impulse = 1.0 - pow(1.0 - phase, 3.0);
                float tooth = 1.0 - abs(2.0 * frac(angle * turns + phase * 0.35) - 1.0);
                float center = lerp(0.15, 0.83, impulse) + tooth * lerp(0.045, 0.095, impulse);
                float brokenArc = smoothstep(-0.99, -0.88, cos(angle * TWO_PI * 3.0 + turns + phase));
                float fade = step(0.0, age) * (1.0 - smoothstep(0.62, 1.0, phase)) * brokenArc;
                float thickness = lerp(0.074, 0.016, phase);
                float distance = abs(radius - center);
                color = Over(color, _Ink.rgb, Stroke(distance, thickness + 0.026, edge) * fade);
                return Over(color, tint, Stroke(distance, thickness, edge) * fade);
            }

            half4 DrawGroundImpact(float2 uv, float phase)
            {
                float2 p = uv * 2.0 - 1.0;
                float radius = length(p);
                float angle = atan2(p.y, p.x + 0.00001) / TWO_PI;
                float edge = clamp(fwidth(radius), 0.002, 0.02);
                float sector = angle * 9.0 + 0.17;
                float stroke = abs(frac(sector) - 0.5 + sin(radius * 28.0 + floor(sector) * 2.1) * 0.19);
                float stretch = lerp(0.57, 0.91, frac(sin(floor(sector) * 44.87) * 231.9));
                float reach = stretch * (1.0 - pow(1.0 - saturate(phase * 5.0), 3.0));
                float split = 1.0 - smoothstep(reach + 0.004, reach + 0.018, radius);
                float fade = split * (1.0 - smoothstep(0.67, 1.0, phase));
                float width = lerp(0.18, 0.037, saturate(radius / stretch));
                half4 color = Over(0, _Ink.rgb, Stroke(stroke, width + 0.049, edge) * fade);
                color = Over(color, _Amber.rgb, Stroke(stroke, width * 0.5, edge) * fade * (1.0 - smoothstep(0.23, 0.72, phase)));
                color = DrawRing(color, radius, angle, edge, phase * 1.5, 12.0, _Paper.rgb);
                return DrawRing(color, radius, angle, edge, phase * 1.85 - 0.22, 15.0, _Amber.rgb);
            }

            half4 DrawAirborneDebris(float2 uv, float phase)
            {
                float2 p = float2(uv.x * 2.0 - 1.0, uv.y - 0.10);
                float2 flashSpace = float2(p.x, p.y * 1.45);
                float radius = length(flashSpace);
                float angle = atan2(flashSpace.y, flashSpace.x + 0.00001) / TWO_PI;
                float edge = clamp(fwidth(radius), 0.002, 0.02);
                float spike = pow(1.0 - abs(frac(angle * 9.0 + 0.18) * 2.0 - 1.0), 2.8);
                float size = lerp(0.16, 0.57, spike) * lerp(0.70, 1.35, saturate(phase * 4.0));
                float flash = 1.0 - smoothstep(0.06, 0.26, phase);
                half4 color = Over(0, _Ink.rgb, Stroke(radius, size + 0.033, edge) * flash);
                color = Over(color, _Amber.rgb, Stroke(radius, size, edge) * flash);
                color = Over(color, _Paper.rgb, Stroke(radius, size * 0.68, edge) * flash);

                // 각진 파편을 서로 다른 높이로 튀기고 포물선으로 내려보냅니다.
                [unroll]
                for (int i = 0; i < 10; i++)
                {
                    float seed = frac(sin((i + 1.0) * 57.37) * 438.23);
                    float lane = (i + 0.5) / 5.0 - 1.0;
                    float t = saturate(phase * lerp(1.03, 1.36, seed));
                    float2 center = float2(lane * lerp(0.14, 0.92, t), 4.0 * t * (1.0 - t) * lerp(0.26, 0.73, seed));
                    float roll = seed * TWO_PI + t * (lane < 0.0 ? -5.5 : 5.5);
                    float2 delta = p - center;
                    float2 chip = float2(dot(delta, float2(cos(roll), sin(roll))), dot(delta, float2(-sin(roll), cos(roll))));
                    float shape = max(abs(chip.y) * 1.8 + chip.x * 0.38, abs(chip.x) + chip.y * 0.36);
                    float chipSize = lerp(0.048, 0.115, seed) * (1.0 - smoothstep(0.60, 1.0, t));
                    float opacity = smoothstep(0.015, 0.09, t) * (1.0 - smoothstep(0.78, 1.0, t));
                    color = Over(color, _Ink.rgb, Stroke(shape, chipSize + 0.012, edge) * opacity);
                    half3 debrisColor = lerp(_Amber.rgb * 0.43h, _Amber.rgb, step(0.0, chip.y + chip.x * 0.33));
                    color = Over(color, debrisColor, Stroke(shape, chipSize, edge) * opacity);
                }
                return color;
            }

            float SharpTooth(float coordinate, float peak)
            {
                float tooth = frac(coordinate);
                return min(tooth / peak, (1.0 - tooth) / (1.0 - peak));
            }

            half4 DrawRoarCrest(half4 color, float radius, float angle, float edge, float age, float teeth, float offset, half3 fill)
            {
                float progress = saturate(age);
                float launch = 1.0 - pow(1.0 - progress, 2.5);
                float tooth = SharpTooth(angle * teeth + offset, 0.24);
                float cut = pow(tooth, 2.6) * lerp(0.024, 0.11, launch);
                float contour = lerp(0.13, 0.82, launch) + cut;
                float fade = smoothstep(0.0, 0.045, age) * (1.0 - smoothstep(0.56, 1.0, progress));
                float width = lerp(0.052, 0.012, progress);
                float distance = abs(radius - contour);
                color = Over(color, _Ink.rgb, Stroke(distance, width + 0.021, edge) * fade);
                color = Over(color, _RoarRed.rgb, Stroke(distance, width + 0.009, edge) * fade);
                return Over(color, fill, Stroke(distance, width, edge) * fade);
            }

            half4 DrawRoar(float2 uv, float phase)
            {
                float2 p = uv * 2.0 - 1.0;
                float radius = length(p);
                float angle = atan2(p.y, p.x + 0.00001) / TWO_PI;
                float edge = clamp(fwidth(radius) * 0.8, 0.002, 0.016);

                // 입에서 시작한 섬광과 세 겹의 날카로운 원형 파형입니다.
                float tooth = pow(SharpTooth(angle * 13.0 + 0.18, 0.25), 3.4);
                float flashReach = lerp(0.074, 0.39, tooth);
                float flash = 1.0 - smoothstep(0.030, 0.165, phase);
                half4 color = Over(0, _Ink.rgb, Stroke(radius, flashReach + 0.031, edge) * flash);
                color = Over(color, _RoarRed.rgb, Stroke(radius, flashReach + 0.016, edge) * flash);
                color = Over(color, _RoarWhite.rgb, Stroke(radius, flashReach, edge) * flash);

                color = DrawRoarCrest(color, radius, angle, edge, phase * 1.46 - 0.39, 21.0, 0.31, _RoarWhite.rgb);
                color = DrawRoarCrest(color, radius, angle, edge, phase * 1.57 - 0.20, 17.0, 0.69, _RoarRed.rgb);
                color = DrawRoarCrest(color, radius, angle, edge, phase * 1.64 + 0.031, 15.0, 0.12, _RoarWhite.rgb);

                // 서로 길이가 다른 속도선이 파형 앞쪽을 찢고 나갑니다.
                float raySector = frac(angle + 0.52) * 26.0;
                float variation = frac(sin(floor(raySector) * 47.13) * 143.737);
                float rayTime = saturate(phase * 1.7);
                float rayStart = lerp(0.16, 0.63, 1.0 - pow(1.0 - rayTime, 2.8)) + variation * 0.085;
                float along = (radius - rayStart) / lerp(0.45, 0.19, variation);
                float width = lerp(0.105, 0.008, saturate(along));
                float ray = abs(frac(raySector) - 0.5 + (SharpTooth(along * 1.35, 0.25) - 0.5) * 0.085);
                float taper = smoothstep(-0.07, 0.12, along) * (1.0 - smoothstep(0.88, 1.0, along));
                float opacity = taper * (1.0 - smoothstep(0.21, 0.57, phase));
                color = Over(color, _Ink.rgb, Stroke(ray, width + 0.037, 0.019) * opacity);
                half3 rayColor = lerp(_RoarRed.rgb, _RoarWhite.rgb, step(0.36, variation));
                color = Over(color, rayColor, Stroke(ray, width, 0.019) * opacity);
                float2 margin = min(uv, 1.0 - uv);
                return color * smoothstep(0.0, 0.06, min(margin.x, margin.y));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float phase = saturate(_Phase);
                if (_EffectMode > 1.5) return DrawAirborneDebris(input.uv, phase);
                if (_EffectMode > 0.5) return DrawGroundImpact(input.uv, phase);
                return DrawRoar(input.uv, phase);
            }
            ENDHLSL
        }
    }
}
