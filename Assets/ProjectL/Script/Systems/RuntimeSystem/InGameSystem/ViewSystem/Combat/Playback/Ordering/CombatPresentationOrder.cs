using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Ordering
{
    /// <summary>행동 구간이 쓰는 계획 종류입니다(행동 단위 연출 순서 설계 AO5·AO7).</summary>
    internal enum CombatActionPlanKind : byte
    {
        /// <summary>지금 규칙(Core 순서 + 같은 근원 묶음)입니다.</summary>
        Default,

        /// <summary>공격 박자 목록(<see cref="CombatAttackActionPlan"/>)입니다.</summary>
        Attack,
    }

    /// <summary>행동 종류 → 계획 대응 한 줄입니다(설계 AO9 "행동 종류 → 계획 대응", 계획 TP-18). 행동 시작 사건 형식으로 고릅니다.</summary>
    internal readonly struct CombatActionPlanRow
    {
        internal CombatActionPlanRow(string action, Type actionStart, CombatActionPlanKind plan)
        {
            Action = action ?? throw new ArgumentNullException(nameof(action));
            ActionStart = actionStart ?? throw new ArgumentNullException(nameof(actionStart));
            Plan = plan;
        }

        /// <summary>화면용 행동 이름입니다.</summary>
        internal string Action { get; }

        /// <summary>이 행동을 여는 사건 형식입니다(파생 형식 포함).</summary>
        internal Type ActionStart { get; }

        internal CombatActionPlanKind Plan { get; }
    }

    /// <summary>
    /// 결과 하나의 연출 순서 원본입니다(행동 단위 연출 순서 설계 AO5, 계획 TP-1·Ta.3·Tc.4).
    /// 순차 재생기(<see cref="OrderedCombatPresentation"/>)의 순서 질문(시작 후보·훑기 멈춤·묶음 주체·출처 후속)을 모두 받아,
    /// 사건이 속한 행동 구간의 계획(<see cref="ICombatActionPlan"/>)에 넘깁니다. 사건의 앞 부분 항목(반사 숫자)을 낼 때도 여기서 정합니다(계획 TP-20).
    /// </summary>
    /// <remarks>
    /// <para>
    /// 행동 구간 = 사건 형식 표의 행동 시작(<see cref="CombatEventTypeTable.IsActionStart"/>) 사이입니다(설계 P1). 결과 맨 앞의 행동 시작 전 사건은 0번 구간입니다.
    /// 구간의 계획은 행동 종류 → 계획 표(<see cref="Plans"/>) 하나로 고르고, 인스펙터 칸도 같은 표를 읽습니다(설계 AO9).
    /// </para>
    /// <para>
    /// "같은 순간" 묶음 해석(<see cref="CombatConcurrentGroups"/>)은 결과 전체를 한 번 보고(특수 규칙이 구간 밖을 보는 것이 있어서), 두 계획이 그 답을 읽습니다.
    /// 공격이 아닌 행동은 2단계까지 기본 계획입니다(설계 AO7).
    /// </para>
    /// <para>
    /// 같은 유닛 규칙(계획 TP-8)은 기본 계획에서는 묶음 규칙(<see cref="CombatConcurrentGroups.CanOverlap"/> — 주체가 같으면 겹치지 않음)과
    /// 피격 중 상태 앞지르기(<see cref="ICombatEventPlayback.CanOvertake"/>)가 이미 정합니다. 공격 계획은 자기 해석기 안에서 같은 예외와 함께 지킵니다.
    /// </para>
    /// <para>
    /// 반사의 앞 부분(공격자 피해 숫자·소리)은 구간의 계획과 무관하게 같은 규칙으로 냅니다(계획 TP-20). 반사 연쇄는 행동 종류와 무관한 규칙이라,
    /// 보스 패턴(꼬리 휩쓸기·분쇄 등)처럼 아직 기본 계획인 행동도 공격 표의 ②′ 줄 계기로 냅니다.
    /// </para>
    /// </remarks>
    internal sealed class CombatPresentationOrder
    {
        private static readonly CombatActionPlanRow[] PlanRows =
        {
            new("공격", typeof(CombatAttackEvent), CombatActionPlanKind.Attack),
            new("플레이어 스킬 공격", typeof(CombatPlayerSkillAttackEvent), CombatActionPlanKind.Attack),
        };

        private readonly CombatConcurrentGroups _groups = new();
        private readonly CombatDefaultActionPlan _defaultPlan;
        private readonly CombatAttackActionPlan _attackPlan;
        // 사건마다 속한 행동 구간 번호와, 구간마다 첫 사건 색인(행동 시작, 0번 구간은 0)입니다. 결과마다 다시 채웁니다.
        private readonly List<int> _segmentOf = new();
        private readonly List<int> _segmentStarts = new();
        // 구간마다 고른 계획입니다.
        private readonly List<ICombatActionPlan> _plans = new();
        // 공격 구간 사건의 역할과 박자 계기의 출처·대상입니다(설계 AO2, 계획 Tb.1).
        private readonly CombatActionRoles _roles = new();
        // 아직 내지 않은 앞 부분 항목입니다(반사 연쇄마다 하나 — 계획 TP-20). 결과마다 다시 채웁니다.
        private readonly List<EarlyPart> _earlyParts = new();

        internal CombatPresentationOrder()
        {
            _defaultPlan = new CombatDefaultActionPlan(_groups);
            _attackPlan = new CombatAttackActionPlan(_defaultPlan, _groups, _roles, SegmentStartOf);
        }

        /// <summary>행동 종류 → 계획 대응 표입니다. 여기에 없는 행동은 기본 계획입니다. 인스펙터 칸이 이 표를 그대로 그립니다.</summary>
        internal static IReadOnlyList<CombatActionPlanRow> Plans => PlanRows;

        /// <summary>행동 시작 사건이 여는 구간의 계획 종류입니다. 행동 시작 전 구간(null)·표에 없는 행동은 기본 계획입니다.</summary>
        internal static CombatActionPlanKind PlanKindOf(CombatEvent actionStart)
        {
            if (actionStart == null) return CombatActionPlanKind.Default;
            for (int i = 0; i < PlanRows.Length; i++)
                if (PlanRows[i].ActionStart.IsInstanceOfType(actionStart))
                    return PlanRows[i].Plan;
            return CombatActionPlanKind.Default;
        }

        /// <summary>해석한 사건 수입니다.</summary>
        internal int Count => _segmentOf.Count;

        /// <summary>결과 하나를 해석하고 구간마다 계획을 고릅니다.</summary>
        internal void Begin(CombatResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            Clear();
            _groups.Begin(result);
            IReadOnlyList<CombatEvent> events = result.Events;
            int segment = 0;
            _segmentStarts.Add(0);
            _plans.Add(PlanFor(null));
            for (int i = 0; i < events.Count; i++)
            {
                CombatEvent item = events[i];
                if (CombatEventTypeTable.IsActionStart(item))
                {
                    // 결과 맨 앞이 행동 시작이면 0번 구간을 비워 두지 않고 그 행동이 0번 구간입니다.
                    if (i > 0)
                    {
                        segment++;
                        _segmentStarts.Add(i);
                        _plans.Add(PlanFor(item));
                    }
                    else
                    {
                        _plans[0] = PlanFor(item);
                    }
                }
                _segmentOf.Add(segment);
            }
            _roles.Begin(events, _segmentOf, _segmentStarts, _groups.FollowUps, _groups.Reflections);
            FindEarlyParts();
        }

        internal void Clear()
        {
            _groups.Clear();
            _segmentOf.Clear();
            _segmentStarts.Clear();
            _plans.Clear();
            _roles.Clear();
            _earlyParts.Clear();
        }

        /// <summary>사건 <paramref name="index"/>를 지금 시작 후보로 볼지입니다(그 구간의 계획이 답함).</summary>
        internal bool CanStart(int index, ICombatPlanProgress progress) => PlanAt(index).CanStart(index, progress);

        /// <summary>그 사건이 출처가 끝나기 전에 시작할 수 있는지입니다(그 구간의 계획이 답함, 출처 후속 정리용 — 묶음 끝 검토 M2).</summary>
        internal bool CanStartBeforeSourceEnds(int index, ICombatPlanProgress progress) => PlanAt(index).CanStartBeforeSourceEnds(index, progress);

        /// <summary>아직 끝나지 않은 사건에서 뒤 사건 훑기를 멈출지입니다(그 구간의 계획이 답함).</summary>
        internal bool StopsScan(int index, ICombatPlanProgress progress) => PlanAt(index).StopsScan(index, progress);

        /// <summary>그 사건의 묶음 주체입니다(그 구간의 계획이 답함). 없으면 거짓입니다.</summary>
        internal bool TryGetScheduledSubject(int index, out EntityId subject) => PlanAt(index).TryGetScheduledSubject(index, out subject);

        /// <summary>
        /// 계기가 온 앞 부분 항목 하나를 꺼냅니다(계획 TP-20). 꺼낸 항목은 다시 나오지 않습니다. 없으면 -1입니다.
        /// 순차 재생기가 Tick마다 부르고, 꺼낸 사건·부분을 재생 계약의 앞 부분 입구(<see cref="ICombatEventPlayback.ShowEarlyPart"/>)로 냅니다.
        /// </summary>
        internal int TakeDueEarlyPart(ICombatPlanProgress progress, out CombatEventPart part)
        {
            if (progress == null) throw new ArgumentNullException(nameof(progress));
            for (int k = 0; k < _earlyParts.Count; k++)
            {
                EarlyPart early = _earlyParts[k];
                if (!CombatBeatTriggerRules.IsReached(early.Trigger, early.SourceIndex, early.Target, null, progress)) continue;
                _earlyParts.RemoveAt(k);
                part = early.Part;
                return early.EventIndex;
            }
            part = CombatEventPart.Whole;
            return -1;
        }

        /// <summary>
        /// 그 사건이 <paramref name="source"/>의 맞는 순간 후속이고 주체가 <paramref name="unit"/>인지입니다(유닛 행동 계획 TP-13). 출처 후속 대응의 원본을 그대로 묻습니다.
        /// </summary>
        internal bool IsHitFollowUpOf(CombatEvent item, CombatEvent source, EntityId unit) => _groups.IsHitFollowUpOf(item, source, unit);

        /// <summary>그 사건이 속한 구간의 계획 이름입니다(추적 기록용).</summary>
        internal string PlanNameAt(int index) => PlanAt(index).Name;

        /// <summary>그 사건이 속한 행동 구간 번호입니다.</summary>
        internal int SegmentOf(int index) => _segmentOf[index];

        /// <summary>그 사건의 이 행동 안 역할입니다(공격 구간만 분류, 다른 구간은 <see cref="CombatEventRole.None"/>).</summary>
        internal CombatEventRole RoleAt(int index) => _roles.RoleOf(index);

        /// <summary>그 사건의 이 행동 안 역할 이름입니다(추적 기록용). 역할을 분류하지 않는 구간이면 null입니다.</summary>
        internal string RoleNameAt(int index) => CombatEventRoleNames.Of(_roles.RoleOf(index));

        /// <summary>그 사건 전체 항목이 든 박자의 화면 이름입니다(추적 기록용, ①·② 등). 박자 목록을 쓰지 않는 구간이면 null입니다.</summary>
        internal string BeatLabelAt(int index) =>
            ReferenceEquals(PlanAt(index), _attackPlan) && CombatAttackActionPlan.TryGetWholeBeat(_roles.RoleOf(index), out CombatActionBeat beat)
                ? beat.Label
                : null;

        // 행동 시작 사건으로 그 구간의 계획을 고릅니다(행동 종류 → 계획 표).
        private ICombatActionPlan PlanFor(CombatEvent actionStart) =>
            PlanKindOf(actionStart) == CombatActionPlanKind.Attack ? _attackPlan : _defaultPlan;

        private ICombatActionPlan PlanAt(int index)
        {
            if (index < 0 || index >= _segmentOf.Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            return _plans[_segmentOf[index]];
        }

        private int SegmentStartOf(int index) => _segmentStarts[_segmentOf[index]];

        // 반사 연쇄마다 앞 부분 항목(반사 숫자)을 하나 둡니다. 출처를 찾지 못한 반사는 지금처럼 사건 차례에 보입니다(앞 부분 없음).
        // 계기는 공격 표의 (반사, 앞 부분) 줄에서 읽습니다(박자 목록이 원본).
        private void FindEarlyParts()
        {
            if (!CombatAttackActionPlan.TryGetBeat(CombatEventRole.Reflection, CombatEventPart.ReflectionPreview, out CombatActionBeat beat))
                return;
            IReadOnlyList<CombatReflectionChain> chains = _groups.Reflections.Chains;
            for (int c = 0; c < chains.Count; c++)
            {
                CombatReflectionChain chain = chains[c];
                if (chain.SourceIndex < 0) continue;
                _earlyParts.Add(new EarlyPart(chain.ArtifactIndex, CombatEventPart.ReflectionPreview, beat.Trigger, chain.SourceIndex,
                    chain.Reflection.StruckAllyId));
            }
        }

        private readonly struct EarlyPart
        {
            internal EarlyPart(int eventIndex, CombatEventPart part, CombatBeatTrigger trigger, int sourceIndex, EntityId target)
            {
                EventIndex = eventIndex;
                Part = part;
                Trigger = trigger;
                SourceIndex = sourceIndex;
                Target = target;
            }

            internal int EventIndex { get; }
            internal CombatEventPart Part { get; }
            internal CombatBeatTrigger Trigger { get; }
            internal int SourceIndex { get; }
            internal EntityId Target { get; }
        }
    }
}
