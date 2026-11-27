using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Attack;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Movement;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Ordering
{
    /// <summary>
    /// 결과의 사건을 "같은 순간" 묶음으로 나눕니다(동시 처리 설계 C1, 사용자 결정 Q-C1 A). 근거는 Core 사실뿐입니다.
    /// 같은 행동 구간(<see cref="CombatEventTypeTable.IsActionStart"/> 사이)에서 피해 근원 열쇠(<see cref="CombatEventSubjects.OriginKey"/>)가 같은 사건과,
    /// 그 출처의 이동 후속(넉백 등, <see cref="CombatHitFollowUps"/>)이 한 묶음입니다. 근원이 없어도 함께 움직이는 사건(죽음의 손 휩쓸기 걸음·낙석 수신자)은
    /// 규칙마다 새 묶음을 붙입니다(<see cref="AttachSweepMoves"/>·<see cref="AttachRockfallRecipients"/>, 번호는 열쇠 묶음 뒤).
    /// </summary>
    /// <remarks>
    /// <para>
    /// 근원이 없거나 섞인 사건, 주체가 없는 사건(영혼·효과·원본 변경·턴·기믹 등), 행동 사건은 묶음 밖(-1)입니다.
    /// 기차 직후의 직접 사망은 근원이 없어 묶음 밖이며 기차 전용 재생이 맡습니다(설계 C7, Q-C3 A).
    /// </para>
    /// <para>
    /// 한 대상의 넉백 경로(그 묶음의 첫 이동 ~ 마지막 이동) 안에 다른 사건(넉백 경로의 지형 피해·중간 칸 발동 등 묶음 밖이나 다른 묶음)이 끼면
    /// 그 대상의 이동은 묶음 밖으로 둡니다(C-4 검토, 사용자 결정 (a)). 함께 출발했다가 낀 사건이 앞 대상 경로 끝을 기다리느라 경로 중간에 멈추지 않고,
    /// 그 대상은 옛 순서대로 앞 사건이 모두 끝난 뒤 걷습니다. 경로가 끊기지 않은 대상은 계속 함께 걷습니다.
    /// 약한 지반 진입 기록은 바로 앞 이동의 묶음에 붙으므로 경로를 끊지 않습니다(<see cref="AttachEntryRecords"/>).
    /// 여러 대상 밀림에서 한 대상이 일으킨 일(추락·지나간 칸 오브젝트 발동 등)도 대상 차례 규칙(<see cref="AttachTargetTurns"/>)이 그 묶음에 넣으므로
    /// 경로를 끊지 않고 뒤 대상을 막지 않습니다(동시 밀림 대상 차례 설계 PL1~PL3). 그 규칙이 넣지 못한 사건이 낄 때만 이 규칙이 남습니다.
    /// </para>
    /// <para>색인 기준이라 같은 사건 인스턴스가 결과에 두 번 있어도 예외가 나지 않습니다. 결과 시작 때 한 번 해석합니다.</para>
    /// </remarks>
    internal sealed class CombatConcurrentGroups
    {
        private readonly CombatHitFollowUps _followUps = new();
        private readonly List<int> _groups = new();
        private readonly List<EntityId> _subjects = new();
        // 사건마다 속한 행동 구간 번호입니다. 아이템 사건을 같은 구간의 소지자 묶음에 붙일 때 씁니다.
        private readonly List<int> _segments = new();
        private readonly Dictionary<(int Segment, CombatEventSubjects.OriginKey Key), int> _keys = new();
        private readonly Dictionary<(int Group, EntityId Subject), (int First, int Last)> _paths = new();
        private readonly List<(int Group, EntityId Subject)> _interrupted = new();
        // 근원 열쇠가 아닌 규칙(휩쓸기·낙석)이 만드는 묶음의 다음 번호입니다. 열쇠 묶음 번호 뒤부터 씁니다.
        private int _nextGroup;
        // 분기공 규칙이 만든 묶음 번호입니다. 아이템 규칙이 이 묶음을 소지자 묶음으로 보지 않게 합니다(분기공 View 계획 §4.3 M1).
        private readonly HashSet<int> _fumaroleGroups = new();
        // 반사 연쇄의 사건마다, 그 연쇄보다 먼저 진행해도 되는 원 공격의 피격·밀림 묶음과 반사를 받는 공격자입니다.
        private readonly Dictionary<int, (int Group, EntityId Attacker)> _reflectionWaits = new();
        // 반사 연쇄 찾기(규칙 원본 하나, 행동 단위 연출 순서 계획 TP-11)입니다. 결과마다 다시 찾고, 역할 분류기도 이 답을 읽습니다.
        private readonly CombatReflectionChains _reflections = new();
        // 사건마다 사건 형식 표의 주체가 없는지입니다. 묶음에 든 주체 없는 사건의 묶음 주체를 시작 검사에 넘길 때 봅니다(<see cref="TryGetScheduledSubject"/>).
        private readonly List<bool> _subjectless = new();
        // 대상 차례 규칙이 옮긴 사건마다 그 대상 구간 번호(-1 = 옮기지 않음)와, 묶음째 옮긴 원래 묶음 번호(-1 = 낱개로 옮김)입니다.
        // 옮긴 사건은 그 대상 구간 안에서만 장벽입니다(<see cref="IsTurnBarrierBetween"/>, 계획 §5.2 권장안).
        private readonly List<int> _turnOf = new();
        private readonly List<int> _partOf = new();
        // 대상 구간마다 색인 범위입니다(시작 포함, 끝 제외). 구간 번호가 색인입니다.
        private readonly List<(int Start, int End)> _turnRanges = new();
        // 대상 차례 규칙의 작업 표입니다. 결과마다 비웁니다.
        private readonly List<int> _turnGroups = new();
        private readonly List<int> _turnStarts = new();
        private readonly List<EntityId> _turnSubjects = new();
        private readonly HashSet<EntityId> _turnSeen = new();
        private readonly HashSet<int> _turnCheckedGroups = new();

        /// <summary>해석한 사건 수입니다.</summary>
        internal int Count => _groups.Count;

        /// <summary>이 결과의 출처 후속 대응입니다(읽기 전용으로 씀). 역할 분류기(<see cref="CombatActionRoles"/>)가 같은 해석을 다시 하지 않고 읽습니다.</summary>
        internal CombatHitFollowUps FollowUps => _followUps;

        /// <summary>이 결과의 반사 연쇄입니다(읽기 전용으로 씀). 역할 분류기가 읽습니다.</summary>
        internal CombatReflectionChains Reflections => _reflections;

        internal void Begin(CombatResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            Clear();
            _followUps.Begin(result);
            int segment = 0;
            for (int i = 0; i < result.Events.Count; i++)
            {
                CombatEvent item = result.Events[i];
                bool hasSubject = CombatEventTypeTable.TryGetSubject(item, out EntityId subject);
                if (CombatEventTypeTable.IsActionStart(item))
                {
                    segment++;
                    Add(-1, EntityId.Empty, segment, !hasSubject);
                    continue;
                }
                if (!hasSubject || !TryGetKey(item, out CombatEventSubjects.OriginKey key))
                {
                    Add(-1, EntityId.Empty, segment, !hasSubject);
                    continue;
                }
                if (!_keys.TryGetValue((segment, key), out int group))
                {
                    group = _keys.Count;
                    _keys.Add((segment, key), group);
                }
                Add(group, subject, segment, subjectless: false);
            }
            _nextGroup = _keys.Count;
            // 분기공 묶음은 대상의 물 양동이 버림 사건까지 스스로 넣으므로 아이템 규칙보다 먼저 돕니다(분기공 View 계획 TP-8).
            AttachFumaroleRecipients(result);
            AttachItemEvents(result);
            AttachSweepMoves(result);
            AttachPatternPushes(result);
            // 분출 대상의 착지 걸음이 먼저 묶음에 들어가야 그 뒤의 약한 지반 진입 기록이 같은 묶음에 붙습니다(용암 분출 View 계획 TP-11).
            AttachLavaEruptionTargets(result);
            // 꼬리 보스 휩쓸기 밀림 요약은 그 휩쓸기 묶음에 붙여 대상들이 함께 밀리게 합니다(꼬리 보스 View 계획 TP-11).
            AttachTailSweepPushes(result);
            // 분쇄 착지(71)도 그 분쇄 묶음에 붙여, 앞에 낀 반사가 날아가는 걸음을 늦추지 않게 합니다(2026-11-26 사용자 "분쇄에서는 피격 → 반사딜 → 넉백").
            AttachShatterLandings(result);
            AttachWhiteFlameRecipients(result);
            AttachEntryRecords(result);
            AttachRockfallRecipients(result);
            // 기존 붙임 규칙이 넣은 사건은 그대로 두고 남은 사건만 봅니다. 끊긴 경로 판정보다 먼저 돌아, 옮긴 사건은 끊김으로 세지 않습니다(동시 밀림 대상 차례 계획 TP-7).
            AttachTargetTurns(result);
            SplitInterruptedPaths(result);
            FindReflectionWaits(result);
        }

        /// <summary>
        /// 가시 심장 반사 연쇄(<see cref="CombatReflectionChains"/>)가 원 공격의 피격·밀림을 막지 않게 합니다(천명님 11-25 반사 예외를 연쇄 전체로 넓힘,
        /// 행동 단위 연출 순서 계획 TP-11·TP-15). Core는 반사를 피격과 밀림 사이에 기록하고(직접 피해 단계 안), 반사는 공격자 사건이라 공격이 끝날 때까지 기다립니다.
        /// 그대로면 반사 발동(주체 없음)이 장벽이 되어 밀림이 공격 끝 + 반사 뒤로 밀립니다.
        /// </summary>
        /// <remarks>
        /// 원 공격 묶음에서 반사 뒤에 밀림 걸음이 있거나, 다른 대상(공격자도 반사를 일으킨 아군도 아닌 유닛)의 사건이 있는 연쇄만 표시합니다.
        /// 뒤쪽은 여러 대상을 차례로 정산하는 보스 패턴(음파·포효·꼬리 휩쓸기·분쇄)과 여러 대상 공격에서, 밀리는 대상이 없을 때(헤비·잔해·벽에 버팀, 모두 사망)
        /// 한 대상의 반사가 다음 대상의 피격을 반사 뒤로 미루던 것을 막습니다(2026-11-27 사용자 "포효 → 피격 → 반사 → 피격"). 대상이 하나이고 밀림이 없으면 지금처럼 피격 → 반사입니다.
        /// 연쇄 사건은 장벽이 아니고, 원 공격 묶음의 다른 유닛 사건이 앞지를 수 있습니다(<see cref="CanOverlap"/>).
        /// 옛 판정(바로 다음이 반사 체력 사건일 때만)은 공격자의 방어 효과·보호막 흡수·피해 뒤 존재 정산이 끼면 꺼졌습니다(설계 §1.3 a~c).
        /// 공격자의 사망·재구성이 있는 연쇄는 지금처럼 원래 정산 순서를 지킵니다(<see cref="CombatReflectionChain.EndsAttacker"/>).
        /// 밀림 경로가 끊겨 밀림이 묶음 밖으로 빠진 경우(설계 §1.3 d)는 여기서 풀리지 않고, 공격 계획(AO-c)이 공격 구간에서 풉니다.
        /// </remarks>
        private void FindReflectionWaits(CombatResult result)
        {
            IReadOnlyList<CombatEvent> events = result.Events;
            _reflections.Find(events);
            IReadOnlyList<CombatReflectionChain> chains = _reflections.Chains;
            IReadOnlyList<int> members = _reflections.Members;
            for (int c = 0; c < chains.Count; c++)
            {
                CombatReflectionChain chain = chains[c];
                int artifact = chain.ArtifactIndex;
                var attackKey = new CombatEventSubjects.OriginKey(chain.Reflection.TriggeringAttackGroup, chain.Attacker);
                if (chain.EndsAttacker || !_keys.TryGetValue((_segments[artifact], attackKey), out int group))
                    continue;
                bool passed = false;
                for (int next = artifact + 1; next < events.Count && _segments[next] == _segments[artifact]; next++)
                {
                    if (_groups[next] != group) continue;
                    if (!IsForcedMove(events[next]) && !IsOtherTarget(_subjects[next], chain)) continue;
                    passed = true;
                    break;
                }
                if (!passed) continue;
                for (int m = chain.MemberStart; m < chain.MemberStart + chain.MemberCount; m++)
                    _reflectionWaits[members[m]] = (group, chain.Attacker);
            }
        }

        // 반사를 일으킨 아군도, 반사 피해를 받는 공격자도 아닌 원 공격 묶음의 대상입니다(FindReflectionWaits — 여러 대상 정산).
        private static bool IsOtherTarget(EntityId subject, in CombatReflectionChain chain) =>
            !subject.IsEmpty && subject != chain.Attacker && subject != chain.Reflection.StruckAllyId;

        /// <summary>
        /// 죽음의 손 휩쓸기(관통·죽음의 손 View 설계 §3.4, 계획 Tb.1)의 이동은 공격 사건보다 앞에 오고 피해 근원이 없어 그대로 두면 한 명씩 차례로 걷습니다.
        /// 휩쓸기 머리 사건(<see cref="CombatSweepEvent"/>, 형식 표에는 없음 — 계획 TP-1) 뒤 같은 행동 구간에서 다음 행동 시작(그 공격 사건)까지 오는
        /// 포착 대상의 죽음의 손 밀림 걸음을 머리마다 새 묶음으로 묶어 함께 밀리게 합니다(넉백·충격 볼트와 같은 동시 재생).
        /// 경로 중간에 다른 사건이 낀 대상은 <see cref="SplitInterruptedPaths"/>가 묶음 밖으로 돌립니다(규칙 (a)). 같은 유닛의 순서는 <see cref="CanOverlap"/>이 지킵니다.
        /// </summary>
        private void AttachSweepMoves(CombatResult result)
        {
            for (int i = 0; i < result.Events.Count; i++)
            {
                if (result.Events[i] is not CombatSweepEvent sweep)
                    continue;
                int group = -1;
                for (int next = i + 1; next < result.Events.Count; next++)
                {
                    CombatEvent item = result.Events[next];
                    if (_segments[next] != _segments[i] || CombatEventTypeTable.IsActionStart(item))
                        break;
                    if (_groups[next] >= 0 || !IsSweepStep(item, sweep, out EntityId subject))
                        continue;
                    if (group < 0)
                        group = _nextGroup++;
                    _groups[next] = group;
                    _subjects[next] = subject;
                }
            }
        }

        /// <summary>
        /// 그 휩쓸기가 포착한 대상의 죽음의 손 밀림 걸음인지입니다(Core 이동 원인 = Forced + DeadHand, 인계 문서). 이 판정의 원본은 여기 한 곳이고,
        /// 동시 묶음과 공격 동작 싱크(<c>CombatPreAttackPresentationStarts</c>)가 같이 씁니다.
        /// </summary>
        internal static bool IsSweepStep(CombatEvent item, CombatSweepEvent sweep, out EntityId subject)
        {
            subject = EntityId.Empty;
            if (item is not CombatCharacterEvent step || !CombatEventTypeTable.IsMovement(step)
                || step.MovementCause?.Agency != CombatMovementAgency.Forced || step.MovementCause.TraitKey != TraitKey.DeadHand
                || !CombatEventTypeTable.TryGetSubject(step, out subject))
                return false;
            return sweep.Sweep.CapturedTargetIds.Contains(subject);
        }

        /// <summary>
        /// 패턴 충격(<see cref="CombatEventTypeTable.OpensPatternSource"/> — 1장 보스 음파·포효 80·85)이 미는 유닛들을 맞는 순간 함께 밀리게 합니다
        /// (1장 보스 패턴 View 설계 Q-SW4 A, 계획 TP-9·§5.3). 그 충격의 구간(<see cref="PatternWindowEnd"/>)의 강제 걸음(<see cref="IsPatternPushStep"/>)을
        /// <b>그 충격의 피해 묶음</b>(근원 하나)에 넣습니다 — 넉백·충격 볼트의 밀림이 공격 출처의 이동 후속으로 공격 피해 묶음에 드는 것(<see cref="TryGetKey"/>)과 같은 모양입니다.
        /// 같은 묶음이면 대상마다 자기 피격만 기다리고(<see cref="CanOverlap"/>), 피격은 밀림 앞 피격(<c>CombatKnockbackLeadIns</c>)이라 바로 완료돼 맞는 순간 밀립니다.
        /// 피해 묶음 뒤의 새 묶음으로 두면 밀리지 않는 대상(Heavy 등)의 보통 피격까지 끝나야 밀림이 시작해, 피격과 밀림이 따로 놉니다(2026-11-21 사용자 보고로 고침).
        /// 피해 사건이 없는 충격(모두 막힘 등)의 밀림만 새 묶음 하나입니다. 구간 안의 사건은 모두 그 패턴의 효과라(Core 계약), 다른 규칙이 붙인 묶음이 있어도 옮깁니다.
        /// Core는 아래쪽 유닛부터 한 명씩 끝까지 밀어 대상마다 경로가 이어지므로, 함께 걸어도 겹치지 않고 경로 끊김 규칙(<see cref="SplitInterruptedPaths"/>)도 지킵니다.
        /// </summary>
        private void AttachPatternPushes(CombatResult result)
        {
            IReadOnlyList<CombatEvent> events = result.Events;
            for (int i = 0; i < events.Count; i++)
            {
                if (!CombatEventTypeTable.OpensPatternSource(events[i]))
                    continue;
                int end = PatternWindowEnd(events, i);
                int group = -1;
                for (int next = i + 1; next < end && group < 0; next++)
                {
                    if (_groups[next] >= 0 && TryGetKey(events[next], out _))
                        group = _groups[next];
                }
                for (int next = i + 1; next < end; next++)
                {
                    if (!IsPatternPushStep(events[next], out EntityId subject))
                        continue;
                    if (group < 0)
                        group = _nextGroup++;
                    _groups[next] = group;
                    _subjects[next] = subject;
                }
            }
        }

        /// <summary>
        /// 패턴 충격(<see cref="CombatEventTypeTable.OpensPatternSource"/>)의 구간 끝입니다(그 칸은 구간 밖). 충격 바로 뒤부터 그 충격의 정산
        /// (<see cref="CombatEventTypeTable.ClosesPatternSource"/>)·다음 패턴 충격·다음 새 행동 시작·결과 끝 중 먼저 오는 곳 앞까지입니다
        /// (Core는 정산을 늘 내지만, 빠져도 앞 충격 구간이 다음 충격의 사건을 삼키지 않게 — 묶음 끝 검토 ⑥).
        /// 구간 판정의 원본은 여기 한 곳이고, 밀림 묶음(<see cref="AttachPatternPushes"/>)·밀림 지연(<c>CombatStage1PushHolds</c>)·후속 대응(<c>CombatHitFollowUps</c>)이 함께 부릅니다
        /// (묶음 끝 검토 M2 — 셋이 다르면 밀림이 다시 충격 연출 끝까지 밀림, 계획 §5.13).
        /// </summary>
        /// <param name="impactIndex">패턴 충격 사건의 자리입니다.</param>
        internal static int PatternWindowEnd(IReadOnlyList<CombatEvent> events, int impactIndex)
        {
            if (events == null) throw new ArgumentNullException(nameof(events));
            if (impactIndex < 0 || impactIndex >= events.Count) throw new ArgumentOutOfRangeException(nameof(impactIndex));
            CombatEvent impact = events[impactIndex];
            for (int next = impactIndex + 1; next < events.Count; next++)
            {
                CombatEvent item = events[next];
                if (CombatEventTypeTable.ClosesPatternSource(item, impact) || CombatEventTypeTable.OpensPatternSource(item) ||
                    CombatEventTypeTable.IsActionStart(item))
                    return next;
            }
            return events.Count;
        }

        /// <summary>
        /// 패턴 충격 구간의 밀림 걸음인지입니다: 강제 원인의 캐릭터 이동 사건입니다. 포효 밀림의 Core 표지(<c>MovementCause.Stage1Roar</c>)는 공개되지 않아
        /// 충격 ~ 정산 사이라는 차례로만 알아봅니다(설계 §1.3, Core 확인 §5-1). 이 판정의 원본은 여기 한 곳입니다.
        /// </summary>
        internal static bool IsPatternPushStep(CombatEvent item, out EntityId subject)
        {
            subject = EntityId.Empty;
            return item is CombatCharacterEvent step && CombatEventTypeTable.IsMovement(step)
                && step.MovementCause?.Agency == CombatMovementAgency.Forced
                && CombatEventTypeTable.TryGetSubject(step, out subject);
        }

        /// <summary>
        /// 낙석에 맞은 유닛의 체력·속박 사건은 피해 근원이 없어 그대로 두면 한 명씩 차례로 나옵니다. 충돌 바로 뒤에 이어지는 근원 없는 캐릭터·상태 사건 중
        /// 주체가 수신자인 것을 충돌마다 새 묶음으로 묶어 함께 반응하게 합니다(낙석 View 계획 RP-8). 다른 사건을 만나면 멈춥니다. 같은 유닛의 순서는 <see cref="CanOverlap"/>이 지킵니다.
        /// </summary>
        private void AttachRockfallRecipients(CombatResult result)
        {
            for (int i = 0; i < result.Events.Count; i++)
            {
                if (result.Events[i] is not CombatRockfallEvent { Step: RockfallGimmickStep.Impact } rockfall)
                    continue;
                // 근원 열쇠 묶음·휩쓸기 묶음과 번호가 겹치지 않게 다음 번호를 씁니다.
                int group = _nextGroup++;
                for (int next = i + 1; next < result.Events.Count; next++)
                {
                    CombatEvent item = result.Events[next];
                    if (_groups[next] >= 0 || item is not (CombatCharacterEvent or CombatTraitStateEvent)
                        || !CombatEventTypeTable.TryGetSubject(item, out EntityId subject) || !rockfall.RecipientIds.Contains(subject)
                        || CombatEventTypeTable.TryGetOrigins(item, out _))
                        break;
                    _groups[next] = group;
                    _subjects[next] = subject;
                }
            }
        }

        /// <summary>
        /// 용암 분출(사건 68)이 날리는 대상들을 함께 날리고 함께 착지시킵니다(용암 분출 View 설계 LE9, 결정 Q-LE1 B). 분출마다 새 묶음 하나이고,
        /// 그 분출 뒤부터 그 분출의 정산(사건 66 Resolved) 전까지 근원이 없고 주체가 그 분출 대상인 사건(발사 67·이동·체력·상태 사건)을 넣습니다.
        /// 대상이 아니거나 근원이 있는 사건(지뢰 발동·추락 기록·다른 근원의 피해 등)은 건너뛰고 계속 봅니다 — 낙석 규칙(<see cref="AttachRockfallRecipients"/>)은
        /// 그런 사건에서 멈추는 것이 다릅니다. 건너뛴 사건은 지금처럼 묶음 밖 장벽이나 다른 묶음이라 그 지점만 차례로 재생되고, 끝나면 뒤 대상 사건이 다시 함께 갑니다.
        /// 같은 유닛의 순서는 <see cref="CanOverlap"/>이 지키므로, 앞 대상의 도착 효과에 맞은 뒤 대상은 원래 자리에서 맞고 나서 날아갑니다(Core 순서와 같음).
        /// </summary>
        private void AttachLavaEruptionTargets(CombatResult result)
        {
            for (int i = 0; i < result.Events.Count; i++)
            {
                if (result.Events[i] is not CombatLavaEruptionActivationEvent activation || activation.Targets.Count == 0)
                    continue;
                // 근원 열쇠 묶음·휩쓸기 묶음과 번호가 겹치지 않게 다음 번호를 씁니다.
                int group = _nextGroup++;
                for (int next = i + 1; next < result.Events.Count; next++)
                {
                    CombatEvent item = result.Events[next];
                    if (item is CombatLavaEruptionEvent { Step: LavaEruptionGimmickStep.Resolved })
                        break;
                    if (_groups[next] >= 0 || !CombatEventTypeTable.TryGetSubject(item, out EntityId subject)
                        || !IsTarget(activation, subject) || CombatEventTypeTable.TryGetOrigins(item, out _))
                        continue;
                    _groups[next] = group;
                    _subjects[next] = subject;
                }
            }
        }

        /// <summary>
        /// 백염 진영 끝(사건 78 <see cref="StageGimmickBoundaryPhase.EndOccupancy"/>)의 획득·화상 상태 사건을 함께 가게 합니다(백염 View 계획 TP-12).
        /// 사건마다 새 묶음 하나이고, 그 바로 뒤부터 이어지는 근원 없는 상태 사건 중 주체가 그 사건의 접촉 대상인 것을 넣습니다. 다른 사건을 만나면 멈춥니다 —
        /// Core가 획득·화상 상태 사건을 사건 78 바로 뒤에 이어서 내고, 뒤의 정리 단계 상태 사건(만료 등)은 끼지 않게 낙석 규칙(<see cref="AttachRockfallRecipients"/>)처럼 멈춥니다.
        /// 쓸린 대상은 처리기가 연 기다림 실행만큼 늦게 시작하고(주체 막기), 묶음이라 서로 기다리지 않습니다.
        /// </summary>
        private void AttachWhiteFlameRecipients(CombatResult result)
        {
            for (int i = 0; i < result.Events.Count; i++)
            {
                if (result.Events[i] is not CombatWhiteFlameEvent { Boundary: { Phase: StageGimmickBoundaryPhase.EndOccupancy } } flame
                    || flame.Contacts.Count == 0)
                    continue;
                // 근원 열쇠 묶음·다른 규칙 묶음과 번호가 겹치지 않게 다음 번호를 씁니다.
                int group = _nextGroup++;
                for (int next = i + 1; next < result.Events.Count; next++)
                {
                    CombatEvent item = result.Events[next];
                    if (_groups[next] >= 0 || item is not CombatTraitStateEvent || !CombatEventTypeTable.TryGetSubject(item, out EntityId subject)
                        || !IsContact(flame, subject) || CombatEventTypeTable.TryGetOrigins(item, out _))
                        break;
                    _groups[next] = group;
                    _subjects[next] = subject;
                }
            }
        }

        /// <summary>
        /// 같은 턴 끝의 분기공 발동(사건 88)을 함께 가게 합니다(분기공 View 설계 FM6, 결정 Q-FM2 A, 계획 TP-8). 88이 이어지는 구간 하나가 묶음 하나이고,
        /// 88마다 그 대상의 바로 뒤 사건을 88 값으로 정해진 것만 Core 차례대로 넣습니다:
        /// 체력 사건(잃은 체력이 있을 때 — 재구성이면 재구성 사건과 바로 뒤 재구성 발동) → 보호막 상태 사건(받았을 때) → 피해 버림 아이템 사건(물 양동이, 있으면).
        /// 그 뒤가 88이면 같은 묶음에서 계속하고, 아니면 닫습니다. 예상과 다른 사건(사망 연쇄 등)을 만나면 그 자리에서 닫고, 뒤에 88이 또 오면 새 묶음입니다.
        /// 정해진 것만 넣으므로 뒤따르는 턴 정리 단계의 상태 사건(만료 등)은 마지막 대상의 묶음에 끼지 않습니다. 진영 끝 아이템 사건은 아이템 규칙(<see cref="AttachItemEvents"/>)이
        /// 소지자 묶음을 찾는데, 이 규칙의 묶음은 건너뛰게 해 두었습니다(<see cref="ScanHolderGroup"/>, 계획 §4.3 M1).
        /// 88의 주체가 대상이라 그 대상의 체력 사건은 88 완료(분출 → 피격까지 시간)를 기다리고, 다른 대상은 기다리지 않습니다(<see cref="CanOverlap"/>).
        /// </summary>
        private void AttachFumaroleRecipients(CombatResult result)
        {
            int count = result.Events.Count;
            for (int i = 0; i < count; i++)
            {
                if (result.Events[i] is not CombatFumaroleEvent || _groups[i] >= 0)
                    continue;
                // 근원 열쇠 묶음·다른 규칙 묶음과 번호가 겹치지 않게 다음 번호를 씁니다.
                int group = _nextGroup++;
                _fumaroleGroups.Add(group);
                int next = i;
                while (next < count && result.Events[next] is CombatFumaroleEvent vent && _groups[next] < 0)
                {
                    _groups[next] = group;
                    _subjects[next] = vent.RecipientId;
                    next = AttachFumaroleChain(result, next + 1, vent, group);
                }
                i = next - 1;
            }
        }

        // 88 하나의 뒤 사건을 정해진 차례로 넣고, 넣지 않은 첫 사건의 색인을 돌려줍니다. 차례의 원본은 Core FumaroleSettlement.Resolve입니다.
        private int AttachFumaroleChain(CombatResult result, int index, CombatFumaroleEvent vent, int group)
        {
            EntityId recipient = vent.RecipientId;
            // 체력 사건은 잃은 체력이 있을 때만 납니다(비용 0인 추첨이면 없음).
            if (vent.ActualHealthLoss > 0 && TryJoinFumarole(result, index, recipient, group, e => e is CombatCharacterEvent character
                && character.Kind is CombatEventKind.HealthChanged or CombatEventKind.Died or CombatEventKind.Reconstructed))
            {
                bool reconstructed = ((CombatCharacterEvent)result.Events[index]).Kind == CombatEventKind.Reconstructed;
                index++;
                if (reconstructed && TryJoinFumarole(result, index, recipient, group, e => e is CombatEffectsEvent))
                    index++;
            }
            if (vent.ShieldGranted > 0 && TryJoinFumarole(result, index, recipient, group, e => e is CombatTraitStateEvent))
                index++;
            // 물 양동이는 체력을 잃었을 때만 버려집니다(Core WaterBucketApplication.DiscardAfterHealthLoss, 계획 §4.3 L2).
            if (vent.ActualHealthLoss > 0
                && TryJoinFumarole(result, index, recipient, group, e => e is CombatItemEvent { Reason: ItemEventReason.DamageTaken }))
                index++;
            return index;
        }

        // 그 자리 사건이 아직 묶음 밖이고, 주체가 대상이고, 근원이 없고, 모양이 맞으면 묶음에 넣습니다.
        private bool TryJoinFumarole(CombatResult result, int index, EntityId recipient, int group, Func<CombatEvent, bool> shape)
        {
            if (index >= result.Events.Count || _groups[index] >= 0)
                return false;
            CombatEvent item = result.Events[index];
            if (!shape(item) || !CombatEventTypeTable.TryGetSubject(item, out EntityId subject) || subject != recipient
                || CombatEventTypeTable.TryGetOrigins(item, out _))
                return false;
            _groups[index] = group;
            _subjects[index] = recipient;
            return true;
        }

        private static bool IsContact(CombatWhiteFlameEvent flame, EntityId subject)
        {
            for (int i = 0; i < flame.Contacts.Count; i++)
            {
                if (flame.Contacts[i].RecipientId == subject)
                    return true;
            }
            return false;
        }

        private static bool IsTarget(CombatLavaEruptionActivationEvent activation, EntityId subject)
        {
            for (int i = 0; i < activation.Targets.Count; i++)
            {
                if (activation.Targets[i].RecipientId == subject)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// 꼬리 보스 휩쓸기 밀림 요약(사건 77)을 그 휩쓸기의 피격·밀림 묶음에 붙입니다(꼬리 보스 View 계획 TP-11·§4.1 바로잡음, 설계 TB11).
        /// 밀림 걸음은 휩쓸기(75, 행동 시작·출처)의 이동 후속이라 이미 출처 열쇠 묶음에 들고(<see cref="TryGetKey"/>), 피격은 근원이 같아 같은 묶음입니다.
        /// 대상마다 걸음 뒤에 오는 요약은 근원이 없어 그대로면 묶음 밖 장벽이 되어 다음 대상의 밀림이 앞 대상 밀림 끝을 기다립니다.
        /// 그래서 요약을 그 대상의 마지막 걸음과 같은 묶음·그 대상 주체에 둡니다. 걸음이 없으면(면역) 휩쓸기 출처 열쇠의 묶음입니다.
        /// 걸음은 77의 <see cref="CombatTailSweepPushEvent.Steps"/>(같은 사건 인스턴스)로만 찾습니다 — 이동 원인의 휩쓸기 연결은 Core 안쪽이라 읽지 않습니다(설계 §1.2).
        /// </summary>
        private void AttachTailSweepPushes(CombatResult result)
        {
            IReadOnlyList<CombatEvent> events = result.Events;
            for (int i = 0; i < events.Count; i++)
            {
                if (_groups[i] >= 0 || events[i] is not CombatTailSweepPushEvent push)
                    continue;
                int group = -1;
                IReadOnlyList<CombatCharacterEvent> steps = push.Steps;
                if (steps.Count > 0)
                {
                    CombatCharacterEvent last = steps[steps.Count - 1];
                    for (int k = i - 1; k >= 0; k--)
                    {
                        if (!ReferenceEquals(events[k], last)) continue;
                        group = _groups[k];
                        break;
                    }
                }
                else
                {
                    var source = new CombatAttackSource(push.Sweep.BossId, push.Sweep.AttackGroup, null);
                    if (!_keys.TryGetValue((_segments[i], source.Key), out group))
                        group = -1;
                }
                if (group < 0)
                    continue;
                _groups[i] = group;
                _subjects[i] = push.Push.TargetId;
            }
        }

        /// <summary>
        /// 꼬리 보스 분쇄의 착지 사건(71)을 그 분쇄의 피격 묶음에, 그 대상을 주체로 붙입니다(휩쓸기 밀림 요약 77의 <see cref="AttachTailSweepPushes"/>와 같은 꼴).
        /// 착지는 근원이 없어 그대로면 묶음 밖 장벽입니다. 그러면 앞에 낀 가시 심장 반사(보스가 분쇄를 끝낼 때까지 기다림)를 착지가 기다리고,
        /// 그 뒤 날아가는 걸음까지 반사 뒤로 밀렸습니다(2026-11-26 사용자 "분쇄에서는 피격 → 반사딜 → 넉백"). 묶음에 들면 반사 대기(<see cref="FindReflectionWaits"/>)가
        /// 걸려 착지·걸음이 반사를 앞지릅니다.
        /// </summary>
        /// <remarks>
        /// 착지와 그 대상의 첫 이동 사이에 낀 그 대상의 묶음 밖 사건(위치 보정 체력 정규화)도 같은 묶음·같은 주체로 붙입니다. 주체가 같아 그 대상의 사건 순서는 그대로입니다.
        /// 반사가 없어도 바뀌는 것: 착지가 장벽이 아니므로, 같은 분쇄의 불길에 맞은 다른 유닛의 피격 반응이 끝나기를 기다리지 않고 날아갑니다(같은 순간 묶음의 뜻대로).
        /// 착지 칸이 없어 떨어지는 경우(이동 사건 없음)도 착지 사건만 붙고, 추락·사망 사건은 지금처럼 묶음 밖입니다.
        /// </remarks>
        private void AttachShatterLandings(CombatResult result)
        {
            IReadOnlyList<CombatEvent> events = result.Events;
            for (int i = 0; i < events.Count; i++)
            {
                if (_groups[i] >= 0 || events[i] is not CombatTerrainShatterLandingEvent landing)
                    continue;
                var source = new CombatAttackSource(landing.Shatter.BossId, landing.Shatter.AttackGroup, null);
                if (!_keys.TryGetValue((_segments[i], source.Key), out int group))
                    continue;
                _groups[i] = group;
                _subjects[i] = landing.RecipientId;
                for (int next = i + 1; next < events.Count && _segments[next] == _segments[i]; next++)
                {
                    if (CombatEventTypeTable.IsMovement(events[next]))
                        break;
                    if (_groups[next] >= 0 || !CombatEventTypeTable.TryGetSubject(events[next], out EntityId owner) || owner != landing.RecipientId)
                        continue;
                    _groups[next] = group;
                    _subjects[next] = owner;
                }
            }
        }

        /// <summary>
        /// 약한 지반 진입 기록(종류가 그대로인 원본 변경)은 주체가 없지만, Core가 강제 이동 바로 뒤에 그 칸 진입으로 기록합니다(약한 지반 설계 WG1).
        /// 그대로 두면 묶음 밖 장벽이 되어 여러 대상 동시 넉백이 차례 재생으로 바뀌므로, 바로 앞 이동 사건과 같은 묶음·주체에 둡니다(약한 지반 검토 R2).
        /// 바로 앞이 묶음 안의 이동이 아니면(자발적 이동 등) 지금처럼 묶음 밖입니다. 종류가 바뀐 붕괴 기록은 명령 끝의 장벽으로 남습니다.
        /// </summary>
        private void AttachEntryRecords(CombatResult result)
        {
            for (int i = 1; i < result.Events.Count; i++)
            {
                if (_groups[i] >= 0 || !CombatTerrainChanges.IsSameKindEntry(result.Events[i]))
                    continue;
                int previous = i - 1;
                if (_groups[previous] < 0 || _segments[previous] != _segments[i] || !CombatEventTypeTable.IsMovement(result.Events[previous]))
                    continue;
                _groups[i] = _groups[previous];
                _subjects[i] = _subjects[previous];
            }
        }

        /// <summary>
        /// 아이템 사건은 피해 근원이 없지만 Core가 소지자의 피해 처리 안에서 기록합니다(가방 설계 P7). 그대로 두면 묶음 밖 장벽이 되어
        /// 여러 대상 피격 사이의 발동이 다른 대상의 피격을 막으므로, 같은 행동 구간에서 가장 가까운 같은 소지자의 묶음 사건과 같은 묶음에 둡니다.
        /// 피해 앞 단계(로켓)는 뒤 사건을 먼저, 그 밖은 앞 사건을 먼저 봅니다. 찾지 못하면 지금처럼 묶음 밖입니다.
        /// 발동 바로 뒤에 오는 같은 소지자의 근원 없는 캐릭터 사건(위스키 회복 체력, <c>CombatDamageApplication.Apply</c>)도 같은 묶음에 둡니다.
        /// </summary>
        private void AttachItemEvents(CombatResult result)
        {
            for (int i = 0; i < result.Events.Count; i++)
            {
                if (_groups[i] >= 0 || result.Events[i] is not CombatItemEvent item || item.HolderId.IsEmpty)
                    continue;
                int group = item.Stage == ItemEventStage.BeforeDamage
                    ? FindHolderGroup(i, item.HolderId, forwardFirst: true)
                    : FindHolderGroup(i, item.HolderId, forwardFirst: false);
                if (group < 0)
                    continue;
                _groups[i] = group;
                _subjects[i] = item.HolderId;

                int next = i + 1;
                if (item.Activated && next < result.Events.Count && _groups[next] < 0 && _segments[next] == _segments[i]
                    && result.Events[next] is CombatCharacterEvent recovery
                    && CombatEventTypeTable.TryGetSubject(recovery, out EntityId recovered) && recovered == item.HolderId
                    && !CombatEventTypeTable.TryGetOrigins(recovery, out _))
                {
                    _groups[next] = group;
                    _subjects[next] = item.HolderId;
                }
            }
        }

        private int FindHolderGroup(int index, EntityId holder, bool forwardFirst)
        {
            int first = ScanHolderGroup(index, holder, forwardFirst ? +1 : -1);
            return first >= 0 ? first : ScanHolderGroup(index, holder, forwardFirst ? -1 : +1);
        }

        private int ScanHolderGroup(int index, EntityId holder, int step)
        {
            int segment = _segments[index];
            for (int j = index + step; j >= 0 && j < _groups.Count && _segments[j] == segment; j += step)
            {
                // 분기공 묶음은 건너뜁니다. 턴 끝 아이템이 그 묶음에 붙으면 다른 대상의 분출·피격과 함께 재생되기 때문입니다(분기공 View 계획 §4.3 M1).
                // 그 대상의 물 양동이 버림은 분기공 규칙이 먼저 넣습니다.
                if (_groups[j] >= 0 && _subjects[j] == holder && !_fumaroleGroups.Contains(_groups[j]))
                    return _groups[j];
            }
            return -1;
        }

        /// <summary>그 사건의 묶음 번호입니다. 묶음 밖·범위 밖이면 -1입니다.</summary>
        internal int GroupOf(int index) => index >= 0 && index < _groups.Count ? _groups[index] : -1;

        /// <summary>그 사건의 주체입니다. 묶음 밖이면 비어 있습니다.</summary>
        internal EntityId SubjectOf(int index) => index >= 0 && index < _subjects.Count ? _subjects[index] : EntityId.Empty;

        /// <summary>
        /// 앞 사건(<paramref name="earlier"/>)이 끝나기 전에 뒤 사건(<paramref name="later"/>)을 시작해도 되는지입니다(설계 C2 규칙 2).
        /// 같은 묶음이고 주체가 다를 때만 true입니다. 같은 유닛의 사건 순서와 묶음 밖 사건 순서는 지금과 같습니다.
        /// 대상 차례 규칙이 옮긴 사건은 그 대상 구간 안의 앞뒤 사건과는 겹치지 않습니다(<see cref="IsTurnBarrierBetween"/>).
        /// </summary>
        internal bool CanOverlap(int earlier, int later)
        {
            // 반사 연쇄의 사건은 원 공격 묶음의 다른 유닛 사건이 앞지를 수 있습니다(FindReflectionWaits). 공격자 자신의 사건과,
            // 연쇄 사건과 주체가 같은 사건(연쇄에 든 그 유닛의 존재 정산 등)은 지금처럼 기다립니다(같은 유닛 순서).
            if (_reflectionWaits.TryGetValue(earlier, out var wait) && GroupOf(later) == wait.Group &&
                SubjectOf(later) != wait.Attacker && _turnOf[later] < 0 &&
                (SubjectOf(earlier).IsEmpty || SubjectOf(earlier) != SubjectOf(later)))
                return true;
            int group = GroupOf(earlier);
            if (group < 0 || group != GroupOf(later) || SubjectOf(earlier) == SubjectOf(later))
                return false;
            // 대상 차례 규칙이 옮긴 사건은 그 대상 구간 안에서만 장벽입니다 — 그 구간의 앞 사건이 끝난 뒤 시작하고 구간의 뒤 사건을 막습니다.
            return !IsTurnBarrierBetween(earlier, later);
        }

        /// <summary>
        /// 대상 차례 규칙이 옮긴 사건(<see cref="AttachTargetTurns"/>)이 두 사건 사이를 막는지입니다(동시 밀림 대상 차례 계획 §5.2 권장안 "구간 안에서만 장벽").
        /// 옮긴 사건은 원래 묶음 밖 장벽이거나 다른 묶음이라 앞 사건이 모두 끝나야 시작했습니다. 그 순서를 그 대상 구간 안에서만 지켜,
        /// 그 대상이 일으킨 일(작렬에 부딪힌 유닛의 피격·토네이도에 휩쓸린 유닛의 걸음 등)은 그 대상의 앞 걸음 뒤에 나고, 다른 대상의 구간은 기다리지 않습니다.
        /// 묶음째 옮긴 같은 원래 묶음(지뢰 폭발 피해 등)끼리는 막지 않아 지금처럼 함께 갑니다.
        /// </summary>
        private bool IsTurnBarrierBetween(int earlier, int later)
        {
            int part = _partOf[later];
            if (part >= 0 && part == _partOf[earlier])
                return false;
            int laterTurn = _turnOf[later];
            if (laterTurn >= 0 && InTurn(earlier, laterTurn))
                return true;
            int earlierTurn = _turnOf[earlier];
            return earlierTurn >= 0 && InTurn(later, earlierTurn);
        }

        private bool InTurn(int index, int turn)
        {
            (int start, int end) = _turnRanges[turn];
            return index >= start && index < end;
        }

        /// <summary>
        /// 그 사건이 묶음 밖인지입니다. 묶음 밖의 미완료 사건은 뒤 사건 누구도 지나갈 수 없습니다.
        /// 여러 대상 밀림 중 한 대상이 일으킨 일(추락·지나간 칸 오브젝트 발동 등)은 대상 차례 규칙(<see cref="AttachTargetTurns"/>)이 그 밀림 묶음에 넣어 장벽이 아닙니다.
        /// </summary>
        internal bool IsBarrier(int index) => GroupOf(index) < 0 && !_reflectionWaits.ContainsKey(index);

        /// <summary>
        /// 묶음에 든 주체 없는 사건이면 그 묶음 주체입니다(동시 밀림 대상 차례 계획 TP-1·TP-8, 묶음 끝 검토 M3 — 규칙 하나).
        /// 대상 차례 규칙(<see cref="AttachTargetTurns"/>)이 옮긴 일(그 일을 일으킨 대상)과 약한 지반 진입 기록(<see cref="AttachEntryRecords"/>, 그 칸에 들어간 유닛)이 그렇습니다.
        /// 순차 재생기가 표시의 시작 질의·단정에 넘겨, 그 사건이 모든 유닛 연출이 아니라 그 유닛의 연출만 기다리게 합니다.
        /// 주체가 있는 사건·묶음 밖 사건은 거짓입니다(사건 형식 표의 주체를 그대로 씀).
        /// </summary>
        internal bool TryGetScheduledSubject(int index, out EntityId subject)
        {
            subject = EntityId.Empty;
            if (GroupOf(index) < 0 || !_subjectless[index])
                return false;
            subject = _subjects[index];
            return !subject.IsEmpty;
        }

        /// <summary>
        /// 그 사건이 <paramref name="source"/>의 맞는 순간 후속이고 주체가 <paramref name="unit"/>인지입니다(유닛 행동 계획 TP-13). 출처 전체 종료 때 풀리는 후속은 아닙니다.
        /// 출처는 같은 사건 인스턴스(참조)로 가립니다.
        /// </summary>
        internal bool IsHitFollowUpOf(CombatEvent item, CombatEvent source, EntityId unit) =>
            item != null && _followUps.TryGet(item, out CombatHitFollowUps.FollowUp followUp) && followUp.ReleasedByHit &&
            ReferenceEquals(followUp.Source, source) && followUp.Target == unit;

        internal void Clear()
        {
            _followUps.Clear();
            _groups.Clear();
            _subjects.Clear();
            _segments.Clear();
            _keys.Clear();
            _paths.Clear();
            _interrupted.Clear();
            _fumaroleGroups.Clear();
            _reflectionWaits.Clear();
            _reflections.Clear();
            _subjectless.Clear();
            _turnOf.Clear();
            _partOf.Clear();
            _turnRanges.Clear();
            _turnGroups.Clear();
            _turnStarts.Clear();
            _turnSubjects.Clear();
            _turnSeen.Clear();
            _turnCheckedGroups.Clear();
            _nextGroup = 0;
        }

        /// <summary>
        /// 여러 대상 밀림 묶음에서 한 대상이 일으킨 일을 그 대상의 차례로 그 묶음에 넣습니다(동시 밀림 대상 차례 설계 PL1·PL2, 결정 Q-PL1~Q-PL5 A).
        /// Core는 여러 대상 밀림(넉백·충격 볼트·작렬·죽음의 손·꼬리 보스 휩쓸기·패턴 밀림·가시 폭탄·용암 분출)을 대상마다 차례로 처리해서,
        /// 대상 X의 첫 이동부터 다음 다른 대상의 첫 이동 바로 앞까지(대상 구간)의 사건은 X의 밀림이 낸 것입니다(추락·지나간 칸 오브젝트 발동·토네이도·작렬 부딪힘·도착 기믹 진입 등).
        /// 그대로면 그 사건이 묶음 밖 장벽이거나 다른 묶음이라, 뒤 대상의 밀림·피격이 X의 일이 끝날 때까지 멈췄습니다(2026-11-23 사용자 "충격 화살 같은 거에서도").
        /// 묶음 주체는 사건의 주체가 있으면 그 주체(지뢰 폭발에 맞은 이웃 등), 없으면 X입니다. 그러면 다른 대상과는 겹치고 같은 유닛은 Core 순서대로 갑니다(<see cref="CanOverlap"/>).
        /// 주체 없는 사건은 표시의 시작 검사도 그 대상의 연출만 기다리게 묶음 주체를 남깁니다(<see cref="TryGetScheduledSubject"/>).
        /// </summary>
        /// <remarks>
        /// <para>
        /// 밀림 묶음 = 강제 이동(<see cref="IsForcedMove"/>)의 주체가 둘 이상인 묶음입니다(계획 TP-2). 규칙 이름은 보지 않습니다.
        /// 한 대상의 이동이 다른 대상 이동 사이로 다시 나오거나 행동 구간이 갈리면 Core 전제 밖이라 그 묶음은 건드리지 않습니다(TP-3).
        /// 마지막 대상의 구간은 자기 경로 안(첫 이동 ~ 마지막 이동)까지이고, 그 뒤는 끝을 정할 수 없어(넉백은 모든 대상 뒤에 도착 정산을 몰아서 함) 그대로입니다
        /// (Q-PL3 A, 계획 §5.2 권장안).
        /// </para>
        /// <para>
        /// 옮기는 것: 구간 안의 묶음 밖 사건, 그리고 이동이 없고 사건이 모두 같은 구간 안인 다른 묶음(지뢰 폭발 피해처럼 한 일이 낸 동시 피격 — 쪼개지 않고 묶음째)입니다(TP-4).
        /// 옮기지 않는 것은 <see cref="CanJoinTurn"/>과 다른 밀림 묶음입니다(지금처럼 막음).
        /// </para>
        /// <para>
        /// 옮긴 사건은 그 대상 구간 안에서만 장벽입니다(<see cref="IsTurnBarrierBetween"/>, 계획 §5.2 권장안). 주체가 그 대상이 아닌 일(작렬에 부딪힌 유닛의 피격,
        /// 토네이도에 휩쓸린 유닛의 걸음)도 그 대상의 앞 걸음 뒤에 나고, 다른 대상의 구간은 기다리지 않습니다.
        /// </para>
        /// </remarks>
        private void AttachTargetTurns(CombatResult result)
        {
            IReadOnlyList<CombatEvent> events = result.Events;
            _turnGroups.Clear();
            for (int i = 0; i < events.Count; i++)
            {
                int group = _groups[i];
                if (group >= 0 && IsForcedMove(events[i]) && !_turnGroups.Contains(group))
                    _turnGroups.Add(group);
            }
            for (int g = 0; g < _turnGroups.Count; g++)
                AttachTurnsOf(events, _turnGroups[g]);
        }

        // 묶음 하나의 대상 구간을 정하고 구간 안 사건을 옮깁니다(AttachTargetTurns 설명).
        private void AttachTurnsOf(IReadOnlyList<CombatEvent> events, int group)
        {
            _turnStarts.Clear();
            _turnSubjects.Clear();
            _turnSeen.Clear();
            int segment = -1;
            // 지금 대상의 마지막 이동 색인입니다. 다 훑으면 마지막 대상의 마지막 이동입니다.
            int lastMove = -1;
            for (int i = 0; i < events.Count; i++)
            {
                if (_groups[i] != group || !IsForcedMove(events[i]))
                    continue;
                if (segment < 0)
                    segment = _segments[i];
                else if (_segments[i] != segment)
                    return;
                EntityId subject = _subjects[i];
                if (_turnSubjects.Count > 0 && _turnSubjects[_turnSubjects.Count - 1] == subject)
                {
                    lastMove = i;
                    continue;
                }
                // 앞에서 끝난 대상의 이동이 다시 나오면 대상마다 차례로 처리한다는 전제가 깨진 것입니다. 아무것도 바꾸지 않습니다.
                if (!_turnSeen.Add(subject))
                    return;
                _turnStarts.Add(i);
                _turnSubjects.Add(subject);
                lastMove = i;
            }
            if (_turnSubjects.Count < 2)
                return;
            // 둘째 대상부터 구간 시작을 첫 이동 바로 앞에 이어진 "주체가 그 대상인 사건"(위치 보정 체력 정규화·용암 분출 발사 등)의 처음으로 당깁니다.
            // Core는 대상마다 첫 걸음 바로 앞에 그 대상의 사건을 냅니다. 당기지 않으면 그 사건이 앞 대상 구간에 들어 앞 대상의 일을 기다립니다(묶음 끝 검토 M1).
            // 묶음 밖이거나 이 묶음인 사건만 당깁니다 — 다른 묶음(앞 대상의 지뢰가 이 대상에 준 피해 등)은 앞 대상이 일으킨 일이라 앞 구간에 둡니다.
            for (int t = 1; t < _turnStarts.Count; t++)
            {
                int start = _turnStarts[t];
                while (start - 1 > _turnStarts[t - 1] && (_groups[start - 1] < 0 || _groups[start - 1] == group) &&
                       CombatEventTypeTable.TryGetSubject(events[start - 1], out EntityId owner) && owner == _turnSubjects[t])
                    start--;
                _turnStarts[t] = start;
            }
            for (int t = 0; t < _turnStarts.Count; t++)
            {
                int start = _turnStarts[t];
                // 마지막 대상은 자기 경로 안(첫 이동 ~ 마지막 이동)까지입니다. 그 뒤는 끝을 Core 순서로 정할 수 없어 그대로입니다
                // (Q-PL3 A, 계획 §5.2 권장안 — 계획 TP-3 "마지막 대상은 구간 없음"을 바꿈). 넣지 않으면 경로 중간 지뢰 하나로 그 대상만 다른 대상이 다 끝난 뒤 출발합니다.
                int end = t + 1 < _turnStarts.Count ? _turnStarts[t + 1] : lastMove + 1;
                int turn = _turnRanges.Count;
                _turnRanges.Add((start, end));
                // 구간 시작도 봅니다. 당긴 구간의 시작은 이동이 아닌 그 대상의 사건일 수 있습니다(첫 이동이면 이 묶음이라 건너뜀).
                for (int k = start; k < end; k++)
                {
                    int other = _groups[k];
                    if (other == group || !CanJoinTurn(events[k]))
                        continue;
                    if (other < 0)
                        JoinTurn(k, group, turn, _turnSubjects[t], events[k]);
                    else
                        TryJoinTurnGroup(events, other, group, turn, start, end);
                }
            }
        }

        // 묶음 밖 사건 하나를 그 대상 차례로 넣습니다. 주체가 없으면 그 대상이 묶음 주체입니다(시작 검사도 이 값을 씀, TryGetScheduledSubject).
        private void JoinTurn(int index, int group, int turn, EntityId turnSubject, CombatEvent item)
        {
            _groups[index] = group;
            _turnOf[index] = turn;
            _subjects[index] = CombatEventTypeTable.TryGetSubject(item, out EntityId subject) ? subject : turnSubject;
        }

        // 다른 묶음이 이동이 없고 사건이 모두 이 구간 안이면 묶음째 옮깁니다. 묶음 안 주체는 그대로입니다(근원 열쇠 묶음은 모두 주체가 있음).
        // 원래 묶음 번호를 남겨 그 묶음 안 다른 주체끼리는 지금처럼 함께 갑니다(IsTurnBarrierBetween).
        // 한 묶음은 결과마다 한 번만 봅니다 — 이 구간에 다 들지 않으면 다른 구간에도 다 들 수 없습니다.
        private void TryJoinTurnGroup(IReadOnlyList<CombatEvent> events, int other, int group, int turn, int start, int end)
        {
            if (!_turnCheckedGroups.Add(other))
                return;
            for (int m = 0; m < events.Count; m++)
            {
                if (_groups[m] != other)
                    continue;
                if (m < start || m >= end || CombatEventTypeTable.IsMovement(events[m]) || !CanJoinTurn(events[m]))
                    return;
            }
            for (int m = start; m < end; m++)
            {
                if (_groups[m] != other)
                    continue;
                _groups[m] = group;
                _turnOf[m] = turn;
                _partOf[m] = other;
            }
        }

        // 대상 차례 규칙이 보는 강제 이동입니다. 스스로 하는 이동(자발적 걸음)은 밀림이 아닙니다.
        private static bool IsForcedMove(CombatEvent item) =>
            item is CombatCharacterEvent move && CombatEventTypeTable.IsMovement(move) &&
            !CombatMovementKinds.IsSelfDriven(CombatMovementKinds.Of(move));

        // 대상 차례로 옮기지 않는 사건입니다(계획 TP-4·TP-6). 행동 시작·출처를 여는 사건(추가 공격 시작)·패턴 충격과 그 정산은 새 연출의 시작·끝이라 지금처럼 막고
        // (공격 Gate 규칙 1이 정산을 장벽으로 봄, 묶음 끝 검토 L3), 휩쓸기 머리는 다음 공격의 앞 이동 표지입니다. 기차 사건은 전용 재생이고,
        // 사건 앞 간격이 있는 사건은 대기 칸이 모든 걸음 레인을 멈춰 옮기지 않습니다.
        // 위치가 바뀐 구조물 사건(장애물 밀림 — 사건 순간에 옮겨짐)도 옮기지 않습니다. 넉백 후보는 ID 순이라 장애물이 두 캐릭터 대상 사이에 올 수 있고,
        // 옮기면 뒤 대상이 아직 옛 자리에 보이는 장애물을 통과해 걸어 보입니다(묶음 끝 검토 M2). 지금처럼 장벽이라 뒤 대상은 장애물이 옮겨진 뒤 출발합니다.
        private static bool CanJoinTurn(CombatEvent item) =>
            !CombatEventTypeTable.IsActionStart(item) && !CombatEventTypeTable.OpensAttackSource(item) &&
            !CombatEventTypeTable.OpensPatternSource(item) && !CombatEventTypeTable.IsPatternSettlement(item) && item is not CombatSweepEvent &&
            !CombatEventTypeTable.IsRailway(item) && CombatEventTypeTable.PacingOf(item) == CombatEventPacing.None && !IsStructureRelocation(item);

        private static bool IsStructureRelocation(CombatEvent item) =>
            item is CombatStructureEvent structure && structure.Expected != null && structure.Final != null &&
            structure.Expected.Anchor != structure.Final.Anchor;

        // 넉백 경로 안에 다른 사건이 낀 대상의 이동을 묶음 밖으로 둡니다(클래스 설명). 판정을 모두 마친 뒤 바꿔 경로끼리 서로의 판정에 닿지 않게 합니다.
        private void SplitInterruptedPaths(CombatResult result)
        {
            _paths.Clear();
            _interrupted.Clear();
            for (int i = 0; i < _groups.Count; i++)
            {
                if (_groups[i] < 0 || !CombatEventTypeTable.IsMovement(result.Events[i])) continue;
                var path = (_groups[i], _subjects[i]);
                _paths[path] = _paths.TryGetValue(path, out var span) ? (span.First, i) : (i, i);
            }
            foreach (KeyValuePair<(int Group, EntityId Subject), (int First, int Last)> path in _paths)
            {
                for (int i = path.Value.First + 1; i < path.Value.Last; i++)
                {
                    if (_groups[i] == path.Key.Group) continue;
                    _interrupted.Add(path.Key);
                    break;
                }
            }
            foreach ((int group, EntityId subject) in _interrupted)
            {
                (int first, int last) = _paths[(group, subject)];
                for (int i = first; i <= last; i++)
                {
                    if (_groups[i] != group || _subjects[i] != subject || !CombatEventTypeTable.IsMovement(result.Events[i])) continue;
                    _groups[i] = -1;
                    _subjects[i] = EntityId.Empty;
                }
            }
        }

        // 피해 근원이 있으면 그 열쇠, 출처의 이동 후속이면 출처의 열쇠(공격 그룹, 공격자)입니다. 출처는 추가 공격 시작일 수도 있습니다(특성 시스템 View 계획 TP-2).
        private bool TryGetKey(CombatEvent item, out CombatEventSubjects.OriginKey key)
        {
            if (CombatEventTypeTable.IsMovement(item))
            {
                key = default;
                if (!_followUps.TryGet(item, out CombatHitFollowUps.FollowUp followUp) ||
                    !CombatEventTypeTable.TryGetAttackSource(followUp.Source, out CombatAttackSource source) ||
                    source.AttackGroup == 0)
                    return false;
                key = source.Key;
                return true;
            }
            return CombatEventSubjects.TryGetOriginKey(item, out key);
        }

        private void Add(int group, EntityId subject, int segment, bool subjectless)
        {
            _groups.Add(group);
            _subjects.Add(subject);
            _segments.Add(segment);
            _subjectless.Add(subjectless);
            _turnOf.Add(-1);
            _partOf.Add(-1);
        }
    }
}
