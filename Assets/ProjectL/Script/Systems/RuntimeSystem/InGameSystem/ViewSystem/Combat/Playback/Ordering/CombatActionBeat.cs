using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Attack;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Ordering
{
    /// <summary>
    /// 박자가 열리는 순간(계기)입니다(행동 단위 연출 순서 설계 AO3 2판, 계획 TP-17). 같은 박자의 항목은 그 계기가 오면 함께 시작하고 서로 기다리지 않습니다.
    /// </summary>
    internal enum CombatBeatTrigger : byte
    {
        /// <summary>행동 시작: 행동 시작 사건이 시작 후보가 됨(앞 행동이 끝남 — 지금 규칙).</summary>
        ActionStart,

        /// <summary>대상 첫 접촉: 출처가 그 대상에 처음 닿음(연발 첫 탄·관통 그 대상). 접촉 기록이 없는 출처(단타 근접·클립 없는 공격·보스 패턴)면 그 대상 해제와 같습니다.</summary>
        TargetContacted,

        /// <summary>대상 해제: 출처가 그 대상을 해제함(맞는 순간, 대상마다). 해제로 풀리지 않는 후속이면 출처 전체 종료입니다.</summary>
        TargetReleased,

        /// <summary>동작 끝: 출처 전체 종료(공격 클립 끝). 공격자 상태 표시는 표시가 허락하면 대상 접촉 뒤입니다(Gate 공격자 갈래).</summary>
        SourceEnded,

        /// <summary>기본 규칙: 계기 대신 지금 규칙(Core 순서 + 같은 근원 묶음)을 따릅니다. 이 박자 항목은 Core 순서 장벽입니다.</summary>
        DefaultRule,

        /// <summary>구간 끝: 이 행동 구간의 앞 사건이 모두 끝남.</summary>
        SegmentEnd,
    }

    /// <summary>
    /// 연출 항목이 사건의 어느 부분인지입니다(설계 AO3 2판·AO6, 계획 TP-17·P8). 1단계에 쪼개는 사건은 반사 하나입니다.
    /// </summary>
    internal enum CombatEventPart : byte
    {
        /// <summary>사건 전체(지금처럼 표시).</summary>
        Whole,

        /// <summary>반사의 앞 부분: 공격자에게 반사 피해 숫자·피격 소리·체력 붙잡기(사실은 뒤 박자에서 반영).</summary>
        ReflectionPreview,
    }

    /// <summary>연출 항목 하나입니다: 사건 역할 + 그 사건의 부분(설계 AO3 2판).</summary>
    internal readonly struct CombatBeatItem
    {
        internal CombatBeatItem(CombatEventRole role, CombatEventPart part = CombatEventPart.Whole)
        {
            Role = role;
            Part = part;
        }

        internal CombatEventRole Role { get; }
        internal CombatEventPart Part { get; }
    }

    /// <summary>
    /// 박자 하나입니다: 계기 + 그 계기에 함께 시작하는 항목 목록(설계 AO3 2판, 계획 TP-17). 행동 계획의 정적 박자 목록이 이것을 늘어놓습니다.
    /// </summary>
    internal readonly struct CombatActionBeat
    {
        internal CombatActionBeat(int number, string label, CombatBeatTrigger trigger, string description, params CombatBeatItem[] items)
        {
            if (number <= 0) throw new ArgumentOutOfRangeException(nameof(number));
            if (string.IsNullOrEmpty(label)) throw new ArgumentException("박자 표시 이름이 비었습니다.", nameof(label));
            if (items == null || items.Length == 0) throw new ArgumentException("박자에 항목이 없습니다.", nameof(items));
            Number = number;
            Label = label;
            Trigger = trigger;
            Description = description ?? string.Empty;
            Items = items;
        }

        /// <summary>박자 차례 번호입니다(앞 부분 항목은 그 사건 전체 항목보다 번호가 작아야 함). ②·②′처럼 같은 번호가 있을 수 있습니다.</summary>
        internal int Number { get; }

        /// <summary>화면용 이름입니다(①·②′ 등).</summary>
        internal string Label { get; }

        internal CombatBeatTrigger Trigger { get; }

        /// <summary>인스펙터·추적 기록용 설명 한 줄입니다.</summary>
        internal string Description { get; }

        internal IReadOnlyList<CombatBeatItem> Items { get; }
    }

    /// <summary>
    /// 박자 계기가 왔는지 묻는 규칙 하나입니다(설계 AO3 계기 표, 계획 TP-9 2판). 공격 계획의 시작 판단과 순서 원본의 앞 부분 항목(반사 숫자)이 같은 함수를 씁니다.
    /// 시간 신호(접촉·해제·전체 종료)의 원본은 표시 쪽 공격 Gate이고(<see cref="ICombatSourceSignals"/>), 여기서는 묻기만 합니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 출처 사건이 완료돼야(순차 진행을 넘김 — 보통 첫 해제) 그 출처 신호를 믿습니다. 출처 사건이 간격·조기 동작으로 늦게 연출되는 동안에는
    /// Gate가 아직 그 출처를 열지 않아, 신호가 "열려 있지 않음"으로 보이기 때문입니다.
    /// 출처가 Gate를 열지 못하고 끝났으면(유닛 표시 없음 등) 열려 있지 않음 = 끝남으로 봅니다(지금 Gate가 출처 없을 때 모두 허락하는 것과 같음).
    /// </para>
    /// <para>1단계는 Gate의 순서 규칙을 그대로 둡니다(2026-11-26 사용자 "1단계는 Gate 유지"). 여기 계기는 순차 재생기 쪽 조건이고, 표시의 Gate가 그 위에 같은 규칙을 한 번 더 봅니다.</para>
    /// </remarks>
    internal static class CombatBeatTriggerRules
    {
        /// <summary>
        /// 출처 <paramref name="sourceIndex"/>에 대해 계기 <paramref name="trigger"/>가 왔는지입니다. <paramref name="target"/>은 대상마다 열리는 계기의 대상,
        /// <paramref name="item"/>은 그 계기로 시작할 사건입니다(동작 끝의 공격자 상태 표시 판단에 씀). 행동 시작·기본 규칙·구간 끝은 여기서 답하지 않습니다(예외).
        /// </summary>
        internal static bool IsReached(CombatBeatTrigger trigger, int sourceIndex, EntityId target, CombatEvent item, ICombatPlanProgress progress)
        {
            if (progress == null) throw new ArgumentNullException(nameof(progress));
            if (sourceIndex < 0) throw new ArgumentOutOfRangeException(nameof(sourceIndex));
            CombatEvent source = progress.EventAt(sourceIndex);
            ICombatSourceSignals signals = progress.Playback.Signals;
            bool sourceCompleted = progress.IsCompleted(sourceIndex);
            switch (trigger)
            {
                case CombatBeatTrigger.TargetContacted:
                    // 접촉은 출처 사건 완료(첫 해제)보다 먼저 올 수 있습니다(연발 첫 탄). 접촉 신호가 있으면 그것으로 엽니다.
                    if (signals.IsContacted(source, target) || signals.IsReleased(source, target)) return true;
                    return sourceCompleted && !signals.IsOpen(source);
                case CombatBeatTrigger.TargetReleased:
                    return sourceCompleted && (signals.IsReleased(source, target) || !signals.IsOpen(source));
                case CombatBeatTrigger.SourceEnded:
                    return sourceCompleted && (!signals.IsOpen(source) || item != null && progress.Playback.CanShowAttackerStatus(item));
                default:
                    throw new ArgumentOutOfRangeException(nameof(trigger), trigger, "[CombatBeatTriggerRules] 출처 신호로 답하지 않는 계기입니다.");
            }
        }
    }
}
