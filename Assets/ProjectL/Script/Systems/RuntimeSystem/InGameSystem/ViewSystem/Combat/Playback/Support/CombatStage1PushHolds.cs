using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Stage1Boss.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Ordering;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support
{
    /// <summary>
    /// 1장 보스 음파·포효로 밀리는 대상의 "맞은 뒤 밀리기 시작할 때까지" 기다림입니다(2026-11-21 사용자 "피격, 넉백 타이밍 조절 창구", 1장 보스 패턴 View 계획 §5.6).
    /// 결과 시작에 충격(80·85) 뒤 짝 정산(81·86) 전까지의 캐릭터 사건마다 그 패턴의 밀림 지연(값 표 <see cref="Stage1BossVisualData.WavePushDelay"/>·
    /// <see cref="Stage1BossVisualData.RoarPushDelay"/>)을 적어 둡니다. 밀림과 함께 가는 피격(<see cref="CombatHitStart"/>)이 그 사건을 그만큼 뒤에 완료해,
    /// 같은 대상의 밀림 걸음이 그만큼 늦게 시작합니다(같은 유닛 사건은 차례 — 다른 대상은 자기 피격만 기다림, 동시 묶음 규칙).
    /// 사건 Presenter가 결과 시작에 채우고 취소 때 비웁니다. 결과의 사건 참조(위치 보정 전 원본)로 묻습니다.
    /// </summary>
    internal sealed class CombatStage1PushHolds
    {
        private readonly ICombatStage1BossField _field;
        private readonly Dictionary<CombatEvent, float> _holds = new();

        internal CombatStage1PushHolds(ICombatStage1BossField field)
        {
            _field = field ?? throw new ArgumentNullException(nameof(field));
        }

        /// <summary>결과 하나의 기다림을 새로 채웁니다. 지연이 0인 패턴은 적지 않습니다.</summary>
        internal void Begin(CombatResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            _holds.Clear();
            Stage1BossVisualData settings = _field.Settings;
            IReadOnlyList<CombatEvent> events = result.Events;
            for (int i = 0; i < events.Count; i++)
            {
                CombatEvent impact = events[i];
                // 지연 값은 패턴마다 그 값 표에 있어 형식으로 고릅니다. 지연이 있는 새 패턴은 여기 한 줄을 더합니다(구간은 형식 표 칸이 정함).
                float hold = impact switch
                {
                    CombatSoundWaveImpactEvent _ => settings.WavePushDelay,
                    CombatStage1RoarImpactEvent _ => settings.RoarPushDelay,
                    _ => 0f,
                };
                if (hold <= 0f)
                    continue;
                // 구간은 밀림 묶음·후속 대응과 같은 판정 하나입니다(묶음 끝 검토 M2).
                int end = CombatConcurrentGroups.PatternWindowEnd(events, i);
                for (int next = i + 1; next < end; next++)
                {
                    if (events[next] is CombatCharacterEvent item)
                        _holds[item] = hold;
                }
            }
        }

        /// <summary>그 사건(결과의 원본)이 밀림 앞 피격일 때 사건 완료를 늦출 초입니다. 없으면 0입니다.</summary>
        internal float HoldOf(CombatEvent e) => e != null && _holds.TryGetValue(e, out float seconds) ? seconds : 0f;

        /// <summary>기다림을 비웁니다(재생 취소).</summary>
        internal void Clear() => _holds.Clear();
    }
}
