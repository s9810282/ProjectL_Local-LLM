using System;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Effects
{
    /// <summary>
    /// 이펙트 셰이더의 색 값(<c>_Tint</c>·<c>_Edge</c>)을 덧칠 색 쪽으로 섞는 색 덮어쓰기입니다(이동 고스트 설계 D7 — 이동 선택 화살표가 이동 불가 칸을 가리킬 때).
    /// 손잡이의 <see cref="CombatEffectHandle.SetOverride"/>에 <see cref="Fill"/>을 넘깁니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 대상 셰이더는 민형님 <c>ProjectL/Effects/Select Tile Ping</c>(SelectTileArrow 프리팹)입니다. 색 이름은 그 셰이더의 값 이름이고, <c>_Tint</c>가 없는 재질은 건너뜁니다.
    /// 그 셰이더는 파티클 정점 색의 알파만 쓰고(착지 시점 계산) 색은 쓰지 않아, 파티클 시작 색이 아니라 재질 값을 덮어씁니다(이미 낸 링 버퍼 입자에도 바로 반영).
    /// </para>
    /// <para>
    /// 섞는 규칙: 덧칠 색의 알파가 세기입니다(0 = 원래 색, 1 = 덧칠 색). <c>_Tint</c>는 덧칠 색 쪽으로, <c>_Edge</c>(테두리)는 덧칠 색에 원래 테두리/본색 밝기 비율을 곱한 색 쪽으로 섞어
    /// 테두리가 본색보다 어두운 관계를 지킵니다. 원래 알파는 둘 다 그대로입니다.
    /// </para>
    /// </remarks>
    internal sealed class CombatEffectColorOverlay
    {
        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private static readonly int EdgeId = Shader.PropertyToID("_Edge");
        private readonly Color _overlay;

        /// <param name="overlay">덧칠 색입니다. 알파가 덧칠 세기이며 [0, 1]입니다(값 조건의 원본은 필드 설정 SO 검사).</param>
        internal CombatEffectColorOverlay(Color overlay)
        {
            _overlay = overlay;
            // 손잡이에 넘길 대리자를 한 번 만들어 둡니다(상태가 바뀔 때마다 새로 만들지 않게).
            Fill = FillBlock;
        }

        /// <summary>재질 하나의 덮어쓸 값을 블록에 채웁니다. <c>_Tint</c>가 없는 재질이면 거짓입니다.</summary>
        internal Func<Material, MaterialPropertyBlock, bool> Fill { get; }

        private bool FillBlock(Material material, MaterialPropertyBlock block)
        {
            if (material == null || !material.HasProperty(TintId))
                return false;
            Color tint = material.GetColor(TintId);
            block.SetColor(TintId, Blend(tint, _overlay));
            if (material.HasProperty(EdgeId))
            {
                Color edge = material.GetColor(EdgeId);
                float tintLuminance = Luminance(tint);
                float ratio = tintLuminance > 0.0001f ? Mathf.Clamp01(Luminance(edge) / tintLuminance) : 1f;
                var edgeTarget = new Color(_overlay.r * ratio, _overlay.g * ratio, _overlay.b * ratio, _overlay.a);
                block.SetColor(EdgeId, Blend(edge, edgeTarget));
            }
            return true;
        }

        // 원래 색을 덧칠 색 쪽으로 덧칠 세기(덧칠 색 알파)만큼 섞습니다. 알파는 원래 값입니다.
        private static Color Blend(Color source, Color overlay) => new(
            Mathf.Lerp(source.r, overlay.r, overlay.a),
            Mathf.Lerp(source.g, overlay.g, overlay.a),
            Mathf.Lerp(source.b, overlay.b, overlay.a),
            source.a);

        private static float Luminance(Color color) => 0.2126f * color.r + 0.7152f * color.g + 0.0722f * color.b;
    }
}
