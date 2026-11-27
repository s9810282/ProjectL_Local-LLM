using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Ordering;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support
{
    /// <summary>
    /// 꼬리 보스 지형 분쇄가 만든 낭떠러지(사건 72)를 보이는 한 곳입니다(꼬리 보스 View 설계 TB24, 계획 TP-59·TP-60). 결과 시작에 분쇄 하나 ↔ 그 72를 짝지어 두고,
    /// 분쇄 조립의 타일 사라짐 순간(<see cref="ShowFor"/>)이나 72의 사실 시점(<see cref="Show"/>) 가운데 먼저 오는 쪽에서 한 번만 보입니다.
    /// </summary>
    /// <remarks>
    /// 이전 원본이 없으면 새로 더하고, 약한 지반·메운 낭떠러지였으면 종류 바뀜과 같은 길입니다(옛 사실 처리기 갈래를 옮김). 결과 끝 갱신이 최종 사실로 다시 맞춥니다.
    /// 사건 Presenter가 결과 시작에 채우고 취소·결과 끝에 비웁니다(기둥 낙하 → 지형 사건 짝 <see cref="CombatPillarCollapseModels"/>와 같은 꼴).
    /// </remarks>
    internal sealed class CombatShatterCliffs
    {
        private readonly Dictionary<CombatTerrainShatterEvent, CombatTerrainShatterCliffEvent> _cliffs = new();
        private readonly HashSet<CombatTerrainShatterCliffEvent> _shown = new();
        private readonly Action<StaticTerrainFact> _showAdded;
        private readonly Action<StaticTerrainFact, StaticTerrainFact> _showChange;

        /// <param name="showAdded">이전 원본 없이 새로 생긴 정적 지형을 지금 보입니다(필드 창구 <c>ShowTerrainAdded</c>).</param>
        /// <param name="showChange">지형의 전후 사실로 종류 바뀜을 지금 보입니다(필드 창구 <c>ShowTerrainChange</c>).</param>
        internal CombatShatterCliffs(Action<StaticTerrainFact> showAdded, Action<StaticTerrainFact, StaticTerrainFact> showChange)
        {
            _showAdded = showAdded ?? throw new ArgumentNullException(nameof(showAdded));
            _showChange = showChange ?? throw new ArgumentNullException(nameof(showChange));
        }

        /// <summary>결과 하나의 분쇄 ↔ 낭떠러지 짝을 새로 모읍니다.</summary>
        internal void Begin(CombatResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            Clear();
            IReadOnlyList<CombatEvent> events = result.Events;
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i] is CombatTerrainShatterCliffEvent cliff)
                    _cliffs[cliff.Shatter] = cliff;
            }
        }

        /// <summary>짝과 보인 기록을 비웁니다(재생 취소·결과 끝).</summary>
        internal void Clear()
        {
            _cliffs.Clear();
            _shown.Clear();
        }

        /// <summary>
        /// 그 분쇄의 낭떠러지를 지금 보입니다(분쇄 조립의 타일 사라짐 순간, 계획 TP-60). 짝이 없거나 이미 보였으면 아무것도 하지 않습니다.
        /// </summary>
        internal void ShowFor(CombatTerrainShatterEvent shatter)
        {
            if (shatter != null && _cliffs.TryGetValue(shatter, out CombatTerrainShatterCliffEvent cliff))
                Show(cliff);
        }

        /// <summary>낭떠러지 사건 하나를 보입니다(72의 사실 시점). 이미 보였으면 다시 바꾸지 않습니다(설계 TB24).</summary>
        internal void Show(CombatTerrainShatterCliffEvent cliff)
        {
            if (cliff == null || !_shown.Add(cliff)) return;
            if (!CombatTerrainChanges.TryGetShatterCliff(cliff, out StaticTerrainFact before, out StaticTerrainFact after)) return;
            if (before == null)
                _showAdded(after);
            else
                _showChange(before, after);
        }
    }
}
