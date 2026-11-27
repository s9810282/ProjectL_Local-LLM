using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Ordering
{
    /// <summary>
    /// 가시 심장 반사 하나가 결과에 남긴 사건들(반사 연쇄)입니다(행동 단위 연출 순서 설계 AO2 "반사", 계획 TP-7·TP-11).
    /// 반사 발동 사건과, 같은 행동 구간에서 피해 근원의 공격 그룹이 모두 반사 공격 그룹(<see cref="ThornHeartReflectionContext.ReflectionAttackGroup"/>)인 사건들입니다.
    /// </summary>
    internal readonly struct CombatReflectionChain
    {
        internal CombatReflectionChain(int artifactIndex, ThornHeartReflectionContext reflection, EntityId attacker, int sourceIndex,
            int memberStart, int memberCount, bool endsAttacker)
        {
            ArtifactIndex = artifactIndex;
            Reflection = reflection;
            Attacker = attacker;
            SourceIndex = sourceIndex;
            MemberStart = memberStart;
            MemberCount = memberCount;
            EndsAttacker = endsAttacker;
        }

        /// <summary>반사 발동 사건(<see cref="CombatArtifactEvent"/>)의 색인입니다. 연쇄의 첫 사건입니다.</summary>
        internal int ArtifactIndex { get; }

        /// <summary>반사 문맥(맞은 아군·원 공격 그룹·반사 공격 그룹)입니다.</summary>
        internal ThornHeartReflectionContext Reflection { get; }

        /// <summary>반사 피해를 받는 공격자입니다.</summary>
        internal EntityId Attacker { get; }

        /// <summary>
        /// 반사를 일으킨 출처 사건(공격 사건·꼬리 휩쓸기·분쇄 등 사건 형식 표가 출처로 답하는 사건, 원 공격 그룹·공격자가 같음)의 색인입니다.
        /// 공격 그룹이 없는 패턴 충격(1장 보스 음파·포효 80·85)은 행위자가 공격자이고 반사가 그 충격 구간 안이면 출처입니다. 찾지 못하면 -1입니다.
        /// </summary>
        internal int SourceIndex { get; }

        /// <summary>연쇄 사건 색인 목록(<see cref="CombatReflectionChains.Members"/>)에서 이 연쇄의 시작 위치입니다. 반사 발동 사건도 들어 있습니다.</summary>
        internal int MemberStart { get; }

        /// <summary>이 연쇄의 사건 수입니다(반사 발동 포함).</summary>
        internal int MemberCount { get; }

        /// <summary>
        /// 연쇄에 공격자의 사망·재구성 사건이 있는지입니다. 이때는 원래 정산 순서를 지킵니다
        /// (천명님 11-25 반사 예외의 제외 그대로 — 치명 반사면 Core가 넉백도 내지 않고, 재구성은 모습이 바뀌는 연출이라 순서를 바꾸지 않음).
        /// </summary>
        internal bool EndsAttacker { get; }
    }

    /// <summary>
    /// 결과에서 반사 연쇄를 찾는 규칙의 원본입니다(행동 단위 연출 순서 계획 TP-11). 반사 숫자 앞당김(<c>CombatThornHeartHits</c>)·동시 묶음의 반사 대기
    /// (<see cref="CombatConcurrentGroups"/>)·역할 분류기(<see cref="CombatActionRoles"/>)가 이것 하나를 씁니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Core는 반사를 원 공격의 피해 단계 안에서 한 번에 정산합니다(<c>ThornHeartAttackScope.TryReflect</c>). 그 정산이 남기는 사건(공격자의 피해 경감 증거·보호막 흡수·
    /// 걸린 상태·아이템·체력·피해 뒤 존재 정산)은 모두 반사 근원(맞은 아군 칸, 가해자 없음, 반사 공격 그룹)을 가집니다. 반사 공격 그룹은 반사마다 새로 받는 번호라
    /// 다른 일과 겹치지 않습니다. 그래서 "바로 다음 사건"이 아니라 근원의 공격 그룹으로 연쇄를 모읍니다(설계 §1.3 a~c).
    /// </para>
    /// <para>근원이 없는 사건은 연쇄로 세지 않습니다(이동·물 양동이 버림 등 — 넣으면 원 공격의 밀림 걸음까지 연쇄로 셀 수 있음).</para>
    /// <para>연쇄에서 무엇을 먼저 보일지(체력이 처음 준 사건 등)는 쓰는 쪽이 정합니다. 잃은 체력 규칙의 원본(<c>CombatCharacterHits</c>)이 재생 지원 쪽에 있어서입니다.</para>
    /// </remarks>
    internal sealed class CombatReflectionChains
    {
        private readonly List<CombatReflectionChain> _chains = new();
        private readonly List<int> _members = new();

        /// <summary>찾은 연쇄입니다(반사 발동 순서).</summary>
        internal IReadOnlyList<CombatReflectionChain> Chains => _chains;

        /// <summary>모든 연쇄의 사건 색인입니다. 연쇄마다 <see cref="CombatReflectionChain.MemberStart"/>부터 <see cref="CombatReflectionChain.MemberCount"/>개입니다.</summary>
        internal IReadOnlyList<int> Members => _members;

        /// <summary>결과 하나에서 연쇄를 새로 찾습니다.</summary>
        internal void Find(IReadOnlyList<CombatEvent> events)
        {
            if (events == null) throw new ArgumentNullException(nameof(events));
            Clear();
            int segmentStart = 0;
            for (int i = 0; i < events.Count; i++)
            {
                if (CombatEventTypeTable.IsActionStart(events[i]))
                    segmentStart = i;
                if (!CombatEventSubjects.TryGetThornHeartReflection(events[i], out ThornHeartReflectionContext reflection, out EntityId attacker))
                    continue;
                int memberStart = _members.Count;
                _members.Add(i);
                bool endsAttacker = false;
                for (int next = i + 1; next < events.Count && !CombatEventTypeTable.IsActionStart(events[next]); next++)
                {
                    if (!IsReflectionMember(events[next], reflection))
                        continue;
                    _members.Add(next);
                    if (events[next] is CombatCharacterEvent character && character.Final.EntityId == attacker &&
                        (character.Kind == CombatEventKind.Died || character.Kind == CombatEventKind.Reconstructed))
                        endsAttacker = true;
                }
                _chains.Add(new CombatReflectionChain(i, reflection, attacker, SourceOf(events, segmentStart, i, reflection, attacker),
                    memberStart, _members.Count - memberStart, endsAttacker));
            }
        }

        internal void Clear()
        {
            _chains.Clear();
            _members.Clear();
        }

        // 근원이 있고 그 근원의 공격 그룹이 모두 반사 공격 그룹이면 연쇄입니다.
        private static bool IsReflectionMember(CombatEvent item, ThornHeartReflectionContext reflection)
        {
            if (!CombatEventTypeTable.TryGetOrigins(item, out IReadOnlyList<CombatDamageOrigin> origins))
                return false;
            for (int i = 0; i < origins.Count; i++)
                if (origins[i] == null || origins[i].AttackGroup != reflection.ReflectionAttackGroup)
                    return false;
            return true;
        }

        // 같은 행동 구간에서 반사 발동 앞의 가장 가까운 출처 사건 중 원 공격 그룹·공격자가 같은 것입니다. 없으면 -1입니다.
        // 출처를 여는 사건(행동 시작·추가 공격 시작)만 봅니다 — 출처 후속 대응(CombatHitFollowUps)이 출처를 여는 조건과 같습니다.
        // 출처인지와 그 열쇠는 사건 형식 표(TryGetAttackSource) 하나가 답합니다(공격 사건이면 공격 그룹·공격자 그대로).
        // 패턴 충격(OpensPatternSource)은 공격 그룹이 없어 열쇠로 대조할 수 없습니다. 후속 대응이 그 충격 구간의 캐릭터 사건을 그 충격의 후속으로 맺는 것과 같은
        // 구간(CombatConcurrentGroups.PatternWindowEnd)으로, 행위자가 공격자이고 반사 발동이 그 구간 안이면 출처로 봅니다. 그러면 반사 앞 부분(숫자·소리·체력)이
        // 2장 꼬리 보스 패턴처럼 그 아군이 맞는 순간(충격의 해제 신호)에 나옵니다(2026-11-27 사용자 "B로 지금 맞춰").
        private static int SourceOf(IReadOnlyList<CombatEvent> events, int segmentStart, int artifactIndex,
            ThornHeartReflectionContext reflection, EntityId attacker)
        {
            for (int k = artifactIndex - 1; k >= segmentStart; k--)
            {
                if (CombatEventTypeTable.OpensPatternSource(events[k]))
                {
                    if (CombatEventTypeTable.ActorOf(events[k]) == attacker &&
                        artifactIndex < CombatConcurrentGroups.PatternWindowEnd(events, k))
                        return k;
                    continue;
                }
                if (!CombatEventTypeTable.IsActionStart(events[k]) && !CombatEventTypeTable.OpensAttackSource(events[k]))
                    continue;
                if (CombatEventTypeTable.TryGetAttackSource(events[k], out CombatAttackSource source) &&
                    source.AttackGroup == reflection.TriggeringAttackGroup && source.AttackerId == attacker)
                    return k;
            }
            return -1;
        }
    }
}
