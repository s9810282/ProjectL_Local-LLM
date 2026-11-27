using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Attack;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Ordering
{
    /// <summary>
    /// 공격 행동 구간의 사건마다 역할(<see cref="CombatEventRole"/>)을 붙이는 분류기입니다(행동 단위 연출 순서 설계 AO2, 계획 TP-7·Tb.1). 분류의 원본은 이것 하나입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 공격 구간 = 행동 시작이 공격 사건(<see cref="CombatAttackEvent"/>)·플레이어 스킬 공격 사건(<see cref="CombatPlayerSkillAttackEvent"/>)인 구간입니다(계획 TP-3).
    /// 다른 구간의 사건은 <see cref="CombatEventRole.None"/>입니다(그 행동은 기본 계획만 씀).
    /// </para>
    /// <para>
    /// 근거는 지금 쓰는 원본을 그대로 읽습니다. 출처 후속 = <see cref="CombatHitFollowUps"/>(동시 묶음이 결과마다 한 번 만든 것), 반사 = <see cref="CombatReflectionChains"/>,
    /// 추가 공격 시작 = 사건 형식 표 <see cref="CombatEventTypeTable.OpensAttackSource"/>입니다. 새 판정을 만들지 않습니다.
    /// </para>
    /// <para>
    /// 공격 계획(<see cref="CombatAttackActionPlan"/>)이 이 역할로 그 사건의 박자를 찾고, 박자 계기를 물을 출처·대상도 여기서 읽습니다(계획 TP-9).
    /// 출처 = 출처 후속이면 그 출처 사건, 반사면 반사를 일으킨 출처(못 찾으면 그 구간의 행동 시작), 대상 = 출처 후속의 대상(반사면 맞은 아군)입니다.
    /// </para>
    /// </remarks>
    internal sealed class CombatActionRoles
    {
        private readonly List<CombatEventRole> _roles = new();
        // 반사 연쇄에 든 사건인지입니다. 결과마다 다시 채웁니다.
        private readonly List<bool> _reflection = new();
        // 사건마다 박자 계기를 물을 출처 사건 색인(-1 = 없음)·대상, 반사 연쇄의 주체 없는 사건이면 그 공격자입니다. 결과마다 다시 채웁니다.
        private readonly List<int> _sources = new();
        private readonly List<EntityId> _targets = new();
        private readonly List<EntityId> _reflectionSubjects = new();

        /// <summary>그 사건의 역할입니다. 범위 밖이면 <see cref="CombatEventRole.None"/>입니다.</summary>
        internal CombatEventRole RoleOf(int index) => index >= 0 && index < _roles.Count ? _roles[index] : CombatEventRole.None;

        /// <summary>그 사건의 박자 계기를 물을 출처 사건 색인입니다. 없으면 -1입니다.</summary>
        internal int SourceIndexOf(int index) => index >= 0 && index < _sources.Count ? _sources[index] : -1;

        /// <summary>그 사건의 박자 계기를 물을 대상입니다(출처 후속의 대상, 반사면 맞은 아군). 없으면 비어 있습니다.</summary>
        internal EntityId TargetOf(int index) => index >= 0 && index < _targets.Count ? _targets[index] : EntityId.Empty;

        /// <summary>
        /// 반사 연쇄에서 사건 형식 표 주체가 없는 사건(반사 발동)이면 반사를 받는 공격자입니다. 아니면 비어 있습니다(공격 계획의 묶음 주체 — 계획 TP-10).
        /// </summary>
        internal EntityId ReflectionSubjectOf(int index) =>
            index >= 0 && index < _reflectionSubjects.Count ? _reflectionSubjects[index] : EntityId.Empty;

        /// <summary>그 행동 시작 사건이 공격 구간을 여는지입니다(계획 TP-3). 판단 원본은 순서 원본의 행동 종류 → 계획 표(<see cref="CombatPresentationOrder.Plans"/>) 하나입니다.</summary>
        internal static bool IsAttackAction(CombatEvent actionStart) =>
            CombatPresentationOrder.PlanKindOf(actionStart) == CombatActionPlanKind.Attack;

        /// <summary>
        /// 결과 하나를 분류합니다. <paramref name="segmentOf"/>는 사건마다 구간 번호, <paramref name="segmentStarts"/>는 구간마다 첫 사건 색인입니다(순서 원본이 만든 것).
        /// </summary>
        internal void Begin(IReadOnlyList<CombatEvent> events, IReadOnlyList<int> segmentOf, IReadOnlyList<int> segmentStarts,
            CombatHitFollowUps followUps, CombatReflectionChains reflections)
        {
            if (events == null) throw new ArgumentNullException(nameof(events));
            if (segmentOf == null) throw new ArgumentNullException(nameof(segmentOf));
            if (segmentStarts == null) throw new ArgumentNullException(nameof(segmentStarts));
            if (followUps == null) throw new ArgumentNullException(nameof(followUps));
            if (reflections == null) throw new ArgumentNullException(nameof(reflections));
            Clear();
            for (int i = 0; i < events.Count; i++)
            {
                _roles.Add(CombatEventRole.None);
                _reflection.Add(false);
                _sources.Add(-1);
                _targets.Add(EntityId.Empty);
                _reflectionSubjects.Add(EntityId.Empty);
            }
            IReadOnlyList<int> members = reflections.Members;
            IReadOnlyList<CombatReflectionChain> chains = reflections.Chains;
            for (int c = 0; c < chains.Count; c++)
            {
                CombatReflectionChain chain = chains[c];
                int source = chain.SourceIndex >= 0 ? chain.SourceIndex : segmentStarts[segmentOf[chain.ArtifactIndex]];
                for (int m = chain.MemberStart; m < chain.MemberStart + chain.MemberCount; m++)
                {
                    int member = members[m];
                    _reflection[member] = true;
                    _sources[member] = source;
                    _targets[member] = chain.Reflection.StruckAllyId;
                    if (!CombatEventTypeTable.TryGetSubject(events[member], out _))
                        _reflectionSubjects[member] = chain.Attacker;
                }
            }
            for (int i = 0; i < events.Count; i++)
            {
                int start = segmentStarts[segmentOf[i]];
                if (!CombatEventTypeTable.IsActionStart(events[start]) || !IsAttackAction(events[start]))
                    continue;
                _roles[i] = Classify(events[i], i == start, _reflection[i], followUps);
                if (_reflection[i] || !followUps.TryGet(events[i], out CombatHitFollowUps.FollowUp followUp))
                    continue;
                _sources[i] = IndexOf(events, followUp.Source, start, i);
                _targets[i] = followUp.Target;
            }
        }

        internal void Clear()
        {
            _roles.Clear();
            _reflection.Clear();
            _sources.Clear();
            _targets.Clear();
            _reflectionSubjects.Clear();
        }

        // 그 구간에서 출처 사건(참조)의 색인입니다. 후속 대응은 행동 시작에서 끊기므로 같은 구간 앞에 있습니다. 못 찾으면 구간 시작(행동 시작)입니다.
        private static int IndexOf(IReadOnlyList<CombatEvent> events, CombatEvent source, int segmentStart, int before)
        {
            for (int k = before - 1; k >= segmentStart; k--)
                if (ReferenceEquals(events[k], source))
                    return k;
            return segmentStart;
        }

        // 공격 구간 안 사건 하나의 역할입니다. 판정 순서가 곧 우선순위입니다(행동 시작 > 반사 > 출처 후속 > 추가 공격 시작 > 정산 > 모름).
        private static CombatEventRole Classify(CombatEvent item, bool isStart, bool inReflection, CombatHitFollowUps followUps)
        {
            if (isStart) return CombatEventRole.Action;
            if (inReflection) return CombatEventRole.Reflection;
            // 후속 대응은 행동 시작에서 끊기므로(CombatHitFollowUps), 공격 구간의 후속은 이 구간의 출처(공격 사건 또는 추가 공격 시작)의 것입니다.
            if (followUps.TryGet(item, out CombatHitFollowUps.FollowUp followUp) &&
                CombatEventTypeTable.TryGetAttackSource(followUp.Source, out CombatAttackSource source))
            {
                if (followUp.Target == source.AttackerId) return CombatEventRole.AttackerSide;
                if (CombatEventTypeTable.IsMovement(item)) return CombatEventRole.Push;
                if (item is CombatCharacterEvent character && (character.Kind == CombatEventKind.HealthChanged ||
                        character.Kind == CombatEventKind.Died || character.Kind == CombatEventKind.Reconstructed))
                    return CombatEventRole.Hit;
                return CombatEventRole.HitSide;
            }
            if (CombatEventTypeTable.OpensAttackSource(item)) return CombatEventRole.Chain;
            if (item is CombatSoulEvent || item is CombatOutcomeEvent) return CombatEventRole.Settle;
            return CombatEventRole.Unknown;
        }
    }
}
