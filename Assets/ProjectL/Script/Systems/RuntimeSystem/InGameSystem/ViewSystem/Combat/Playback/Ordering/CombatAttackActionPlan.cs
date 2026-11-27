using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Ordering
{
    /// <summary>
    /// 공격 행동(공격 사건·플레이어 스킬 공격 사건이 여는 행동 구간)의 연출 순서 계획입니다(행동 단위 연출 순서 설계 AO3 2판·AO5·AO9, 계획 TP-9·TP-17·Tc.1).
    /// 순서 표는 정적 박자 목록 <see cref="Beats"/> 하나이고, 시작 판단은 사건 역할의 박자를 찾아 그 계기만 보는 해석기 하나입니다(역할마다 if 갈래가 없음).
    /// </summary>
    /// <remarks>
    /// <para>
    /// 박자 사이에는 계기만 있습니다. 항목은 자기 박자의 계기가 오면 시작하고, 앞 박자 항목의 완료는 기다리지 않습니다(설계 P7).
    /// 늘 지키는 것은 둘입니다(설계 AO4): 같은 유닛의 앞 미완료 사건(피격 중 같은 명중의 상태 표시 앞지르기는 지금처럼 통과), 그리고 Core 순서 장벽인 기본 규칙 박자 항목(연쇄·모름).
    /// 앞 구간에서 아직 끝나지 않은 사건(선행 구간 걸음 등)은 지금 규칙(같은 묶음이면 겹침)대로 봅니다.
    /// </para>
    /// <para>
    /// 기본 규칙 박자(④)는 지금 규칙의 답을 따르되, 이 계획이 Core 순서보다 늦게 미룬 항목(③ 동작 끝 — 반사·공격자 부속)은 기다리지 않습니다
    /// (2026-11-26 사용자 "기다리지 않음" — 넉백 경로 위 지뢰가 유닛이 도착할 때 터짐). 같은 유닛 사건은 Core 순서 그대로입니다.
    /// </para>
    /// <para>
    /// 1단계는 공격 Gate의 순서 규칙을 그대로 둡니다(2026-11-26 사용자 "1단계는 Gate 유지"). 박자 계기는 순차 재생기 쪽 조건이고, 표시의 Gate가 같은 규칙을 한 번 더 봅니다.
    /// 계기 조건은 Gate 규칙과 같거나 더 엄격해 겹쳐 봐도 결과가 같습니다. Gate 순서 규칙을 이 계획으로 옮기는 일(설계 Q-AO3 A)은 2단계에서 합니다.
    /// </para>
    /// <para>표는 처음 계획을 만들 때 한 번 검사합니다(전투 연결 때 드러남, 계획 TP-17). 인스펙터 칸이 같은 목록을 그대로 그립니다(설계 AO10).</para>
    /// </remarks>
    internal sealed class CombatAttackActionPlan : ICombatActionPlan
    {
        private static readonly CombatActionBeat[] BeatRows =
        {
            new(1, "①", CombatBeatTrigger.ActionStart, "행동 시작",
                new CombatBeatItem(CombatEventRole.Action)),
            new(2, "②", CombatBeatTrigger.TargetReleased, "대상이 맞는 순간(대상마다)",
                new CombatBeatItem(CombatEventRole.Hit), new CombatBeatItem(CombatEventRole.HitSide), new CombatBeatItem(CombatEventRole.Push)),
            new(2, "②′", CombatBeatTrigger.TargetContacted, "대상에 처음 닿는 순간(대상마다, 연발은 첫 탄)",
                new CombatBeatItem(CombatEventRole.Reflection, CombatEventPart.ReflectionPreview)),
            new(3, "③", CombatBeatTrigger.SourceEnded, "동작 끝(공격자 상태 표시는 대상 접촉 뒤)",
                new CombatBeatItem(CombatEventRole.AttackerSide), new CombatBeatItem(CombatEventRole.Reflection)),
            new(4, "④", CombatBeatTrigger.DefaultRule, "기본 규칙(Core 순서, ③은 기다리지 않음)",
                new CombatBeatItem(CombatEventRole.Chain), new CombatBeatItem(CombatEventRole.Unknown)),
            new(5, "⑤", CombatBeatTrigger.SegmentEnd, "행동 끝",
                new CombatBeatItem(CombatEventRole.Settle)),
        };

        // (부분, 역할) → 박자 색인(-1 = 없음)입니다. 처음 계획을 만들 때 검사하며 채웁니다.
        private static int[,] _beatOf;

        private readonly CombatDefaultActionPlan _default;
        private readonly CombatConcurrentGroups _groups;
        private readonly CombatActionRoles _roles;
        private readonly Func<int, int> _segmentStartOf;

        /// <param name="defaultPlan">행동 시작·기본 규칙 박자가 묻는 지금 규칙입니다.</param>
        /// <param name="groups">"같은 순간" 묶음 해석입니다(겹침·장벽·묶음 주체).</param>
        /// <param name="roles">사건 역할과 박자 계기의 출처·대상입니다.</param>
        /// <param name="segmentStartOf">사건 색인 → 그 행동 구간 첫 사건 색인입니다.</param>
        internal CombatAttackActionPlan(CombatDefaultActionPlan defaultPlan, CombatConcurrentGroups groups, CombatActionRoles roles,
            Func<int, int> segmentStartOf)
        {
            EnsureTable();
            _default = defaultPlan ?? throw new ArgumentNullException(nameof(defaultPlan));
            _groups = groups ?? throw new ArgumentNullException(nameof(groups));
            _roles = roles ?? throw new ArgumentNullException(nameof(roles));
            _segmentStartOf = segmentStartOf ?? throw new ArgumentNullException(nameof(segmentStartOf));
        }

        /// <summary>공격 행동의 박자 목록입니다(설계 AO3 공격 표 2판의 원본). 인스펙터가 이 목록을 그대로 그립니다.</summary>
        internal static IReadOnlyList<CombatActionBeat> Beats => BeatRows;

        public string Name => "공격 계획";

        /// <summary>그 역할의 사건 전체 항목이 든 박자입니다. 표에 없으면(역할 없음) 거짓입니다.</summary>
        internal static bool TryGetWholeBeat(CombatEventRole role, out CombatActionBeat beat) => TryGetBeat(role, CombatEventPart.Whole, out beat);

        /// <summary>그 역할·부분 항목이 든 박자입니다. 표에 없으면 거짓입니다.</summary>
        internal static bool TryGetBeat(CombatEventRole role, CombatEventPart part, out CombatActionBeat beat)
        {
            EnsureTable();
            int index = _beatOf[(int)part, (int)role];
            beat = index >= 0 ? BeatRows[index] : default;
            return index >= 0;
        }

        public bool CanStart(int index, ICombatPlanProgress progress)
        {
            if (progress == null) throw new ArgumentNullException(nameof(progress));
            if (!TryGetWholeBeat(_roles.RoleOf(index), out CombatActionBeat beat))
                return _default.CanStart(index, progress);
            switch (beat.Trigger)
            {
                case CombatBeatTrigger.ActionStart:
                    return _default.CanStart(index, progress);
                case CombatBeatTrigger.DefaultRule:
                    return CanStartByDefaultRule(index, progress);
                case CombatBeatTrigger.SegmentEnd:
                    return AllBeforeCompleted(index, progress);
                default:
                    return !WaitsAlways(index, progress) &&
                        CombatBeatTriggerRules.IsReached(beat.Trigger, SourceOf(index), _roles.TargetOf(index), progress.EventAt(index), progress);
            }
        }

        /// <summary>
        /// 대상 접촉·해제 계기 박자(②·②′) 항목은 늘 지키는 순서(<see cref="WaitsAlways"/>)만 보고, 계기는 기다리는 것으로 셉니다(묶음 끝 검토 M2).
        /// 대상 해제는 같은 출처 실행 안에서 오므로 세어도 서로 기다리지 않고, 희생 수호자가 맞기 전에 돌아가지 않습니다(옛 기본 규칙에서 같은 묶음 겹침으로 세던 것과 같음).
        /// 동작 끝 박자(③)는 출처 전체 종료를 기다리므로 그대로 <see cref="CanStart"/>입니다(세면 출처 실행과 서로 기다림 — 유닛 행동 계획 TP-13).
        /// </summary>
        public bool CanStartBeforeSourceEnds(int index, ICombatPlanProgress progress)
        {
            if (progress == null) throw new ArgumentNullException(nameof(progress));
            if (TryGetWholeBeat(_roles.RoleOf(index), out CombatActionBeat beat) &&
                (beat.Trigger == CombatBeatTrigger.TargetContacted || beat.Trigger == CombatBeatTrigger.TargetReleased))
                return !WaitsAlways(index, progress);
            return CanStart(index, progress);
        }

        /// <summary>
        /// 훑기를 멈추는 곳입니다. 시작 전 행동 시작(그 뒤 사건은 모두 그 행동을 기다림)·구간 끝 박자 항목·기본 규칙 박자의 장벽(지금 규칙)에서 멈춥니다.
        /// 계기로 시작하는 박자 항목(②·③)은 멈추지 않아, 반사가 남아 있어도 뒤의 밀림·연쇄를 봅니다.
        /// </summary>
        public bool StopsScan(int index, ICombatPlanProgress progress)
        {
            if (progress == null) throw new ArgumentNullException(nameof(progress));
            if (!TryGetWholeBeat(_roles.RoleOf(index), out CombatActionBeat beat))
                return _default.StopsScan(index, progress);
            switch (beat.Trigger)
            {
                case CombatBeatTrigger.ActionStart:
                    return !progress.IsStarted(index);
                case CombatBeatTrigger.DefaultRule:
                    return _default.StopsScan(index, progress);
                case CombatBeatTrigger.SegmentEnd:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// 반사 연쇄의 주체 없는 사건(반사 발동)은 공격자의 일입니다(계획 TP-10). 표시의 시작 검사가 모든 유닛 연출이 아니라 공격자 연출만 기다립니다.
        /// 그 밖은 지금 규칙의 묶음 주체입니다.
        /// </summary>
        public bool TryGetScheduledSubject(int index, out EntityId subject)
        {
            subject = _roles.ReflectionSubjectOf(index);
            if (!subject.IsEmpty) return true;
            return _default.TryGetScheduledSubject(index, out subject);
        }

        // 박자 계기를 물을 출처입니다. 분류기가 못 정했으면 그 구간의 행동 시작입니다.
        private int SourceOf(int index)
        {
            int source = _roles.SourceIndexOf(index);
            return source >= 0 ? source : _segmentStartOf(index);
        }

        // 박자와 무관하게 늘 기다리는 앞 사건이 있는지입니다(설계 AO4 — 같은 유닛 순서, Core 순서 장벽, 앞 구간).
        private bool WaitsAlways(int index, ICombatPlanProgress progress)
        {
            int segmentStart = _segmentStartOf(index);
            EntityId subject = SubjectOf(index, progress);
            CombatEvent item = progress.EventAt(index);
            for (int j = progress.First; j < index; j++)
            {
                if (progress.IsCompleted(j)) continue;
                bool overtakes = progress.IsStarted(j) && progress.Playback.CanOvertake(progress.EventAt(j), item);
                if (j < segmentStart)
                {
                    if (_groups.CanOverlap(j, index) || overtakes) continue;
                    return true;
                }
                if (!subject.IsEmpty && SubjectOf(j, progress) == subject)
                {
                    if (overtakes) continue;
                    return true;
                }
                if (IsCoreOrdered(j) && !_groups.CanOverlap(j, index) && !overtakes)
                    return true;
            }
            return false;
        }

        // 기본 규칙 박자: 지금 규칙(같은 묶음·다른 주체면 겹침, 피격 중 상태 앞지르기)이되, ③ 동작 끝 항목 중 다른 유닛 것은 기다리지 않습니다(클래스 설명).
        private bool CanStartByDefaultRule(int index, ICombatPlanProgress progress)
        {
            int segmentStart = _segmentStartOf(index);
            EntityId subject = SubjectOf(index, progress);
            CombatEvent item = progress.EventAt(index);
            for (int j = progress.First; j < index; j++)
            {
                if (progress.IsCompleted(j) || _groups.CanOverlap(j, index)) continue;
                if (progress.IsStarted(j) && progress.Playback.CanOvertake(progress.EventAt(j), item)) continue;
                if (j >= segmentStart && IsDeferred(j) && (subject.IsEmpty || SubjectOf(j, progress) != subject)) continue;
                return false;
            }
            return true;
        }

        private static bool AllBeforeCompleted(int index, ICombatPlanProgress progress)
        {
            for (int j = progress.First; j < index; j++)
                if (!progress.IsCompleted(j))
                    return false;
            return true;
        }

        // Core 순서 장벽인 항목(기본 규칙 박자, 역할 없음)인지입니다.
        private bool IsCoreOrdered(int index) =>
            !TryGetWholeBeat(_roles.RoleOf(index), out CombatActionBeat beat) || beat.Trigger == CombatBeatTrigger.DefaultRule;

        // 이 계획이 Core 순서보다 늦게 미룬 항목(동작 끝 박자)인지입니다.
        private bool IsDeferred(int index) =>
            TryGetWholeBeat(_roles.RoleOf(index), out CombatActionBeat beat) && beat.Trigger == CombatBeatTrigger.SourceEnded;

        // 같은 유닛 규칙에 쓰는 주체입니다. 묶음 주체가 있으면 그것, 없으면 사건 형식 표의 주체입니다(표시의 시작 검사와 같은 규칙).
        private EntityId SubjectOf(int index, ICombatPlanProgress progress)
        {
            if (TryGetScheduledSubject(index, out EntityId scheduled)) return scheduled;
            return CombatEventTypeTable.TryGetSubject(progress.EventAt(index), out EntityId subject) ? subject : EntityId.Empty;
        }

        // 표를 검사하고 (부분, 역할) → 박자 색인을 채웁니다(계획 TP-17). 어기면 전투 연결 때 예외입니다.
        private static void EnsureTable()
        {
            if (_beatOf != null) return;
            int parts = global::System.Enum.GetValues(typeof(CombatEventPart)).Length;
            int roles = global::System.Enum.GetValues(typeof(CombatEventRole)).Length;
            var beatOf = new int[parts, roles];
            for (int p = 0; p < parts; p++)
                for (int r = 0; r < roles; r++)
                    beatOf[p, r] = -1;
            for (int b = 0; b < BeatRows.Length; b++)
            {
                CombatActionBeat beat = BeatRows[b];
                for (int i = 0; i < beat.Items.Count; i++)
                {
                    CombatBeatItem item = beat.Items[i];
                    if (item.Role == CombatEventRole.None)
                        throw new InvalidOperationException($"[CombatAttackActionPlan] 박자 {beat.Label}에 역할 없는 항목이 있습니다.");
                    if (beatOf[(int)item.Part, (int)item.Role] >= 0)
                        throw new InvalidOperationException($"[CombatAttackActionPlan] 같은 항목({item.Role}·{item.Part})이 두 박자에 있습니다: {beat.Label}");
                    if (item.Part != CombatEventPart.Whole && !IsSignalTrigger(beat.Trigger))
                        throw new InvalidOperationException($"[CombatAttackActionPlan] 앞 부분 항목은 출처 신호 계기 박자에만 둡니다: {beat.Label}");
                    beatOf[(int)item.Part, (int)item.Role] = b;
                }
            }
            for (int r = 0; r < roles; r++)
            {
                if (r == (int)CombatEventRole.None) continue;
                int whole = beatOf[(int)CombatEventPart.Whole, r];
                if (whole < 0)
                    throw new InvalidOperationException($"[CombatAttackActionPlan] 역할 {(CombatEventRole)r}의 사건 전체 항목이 박자 목록에 없습니다.");
                for (int p = 0; p < parts; p++)
                {
                    int partBeat = beatOf[p, r];
                    if (p == (int)CombatEventPart.Whole || partBeat < 0) continue;
                    if (BeatRows[partBeat].Number >= BeatRows[whole].Number)
                        throw new InvalidOperationException(
                            $"[CombatAttackActionPlan] 앞 부분 항목({(CombatEventRole)r}·{(CombatEventPart)p})은 사건 전체 박자보다 앞이어야 합니다.");
                }
            }
            _beatOf = beatOf;
        }

        private static bool IsSignalTrigger(CombatBeatTrigger trigger) =>
            trigger == CombatBeatTrigger.TargetContacted || trigger == CombatBeatTrigger.TargetReleased || trigger == CombatBeatTrigger.SourceEnded;
    }
}
