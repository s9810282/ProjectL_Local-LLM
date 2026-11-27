using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Movement;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    /// <summary>기존 사건을 따라 공간 원본을 읽고 분쇄 선언과 실제 정산의 연결을 검증한다.</summary>
    public static class TerrainShatterEvidenceValidator
    {
        internal static bool SupportsPatternChange(CombatCommandTransition transition, CombatTailBossPatternStateEvent change)
        {
            var before = change.Expected;
            var after = change.Final;
            if (before.Phase == TailBossPatternPhase.Finished) return false;
            if (after.ExposureSequence.HasValue && after.ExposureSequence !=
                (before.ExposureSequence ?? after.LastProcessedControllerTurnSequence)) return false;
            if (change.Cause is CombatOutcomeEvent outcome)
                return outcome.Outcome.Equals(transition.Outcome) && transition.FinalState.Phase == CombatFlowPhase.Finished &&
                    transition.Events.Count(fact => fact is CombatOutcomeEvent) == 1 &&
                    after.Phase == TailBossPatternPhase.Finished && SameProgress(before, after);

            var spec = transition.Input.Battle.TailBossPatternSpec;
            if (change.Cause is CombatTurnEvent turn)
            {
                if (turn.Kind != CombatEventKind.ControllerTurnStarted || !turn.Final.SameTurnProgress(transition.FinalState.Turn) ||
                    turn.ControllerTurnSequence <= before.LastProcessedControllerTurnSequence ||
                    after.LastProcessedControllerTurnSequence != turn.ControllerTurnSequence ||
                    before.ConsumedThresholdMask != after.ConsumedThresholdMask)
                    return false;

                var shatter = transition.Events.OfType<CombatTerrainShatterEvent>().SingleOrDefault();
                var board = CombatCommandComposition.Project(transition);
                switch (before.Phase, turn.Controller)
                {
                    case (TailBossPatternPhase.AwaitWarning, Owner.Player):
                        var warning = transition.Events.OfType<CombatTerrainShatterWarningEvent>().SingleOrDefault();
                        return warning != null && ReferenceEquals(warning.TurnStart, turn) && warning.Center == after.LockedCenter &&
                            warning.FireCells.SequenceEqual(warning.Center is CellCoord cell ?
                                TerrainShatterGeometry.FireCells(board.State, cell) : Array.Empty<CellCoord>()) &&
                            after.Phase == TailBossPatternPhase.Warning && after.PendingSweep == before.PendingSweep &&
                            after.LockedCenter == TerrainShatterGeometry.SelectCenter(board.State, board.Characters,
                                board.EnvironmentBindings, spec);
                    case (TailBossPatternPhase.Warning, Owner.Enemy):
                        if (before.PendingSweep != after.PendingSweep) return false;
                        if (shatter != null)
                            return after.Phase == TailBossPatternPhase.Warning && after.LockedCenter == before.LockedCenter &&
                                shatter.Center == before.LockedCenter;
                        return after.Phase == TailBossPatternPhase.Exposed && after.LockedCenter == null &&
                            (before.LockedCenter is not CellCoord center || !TerrainShatterGeometry.IsCenterEligible(
                                board.State, board.Characters, board.EnvironmentBindings, spec, center));
                    case (TailBossPatternPhase.Exposed, Owner.Player):
                        return after.Phase == before.Phase && after.LockedCenter == before.LockedCenter &&
                            after.PendingSweep == before.PendingSweep;
                    case (TailBossPatternPhase.Exposed, Owner.Enemy):
                        return after.Phase == TailBossPatternPhase.AwaitWarning && after.LockedCenter == null &&
                            !after.PendingSweep;
                    default:
                        return false;
                }
            }

            if (change.Cause is CombatTerrainShatterCliffEvent cliff)
                return before.Phase == TailBossPatternPhase.Warning && after.Phase == TailBossPatternPhase.Exposed &&
                    before.LockedCenter == cliff.Final.Cell && after.LockedCenter == before.LockedCenter &&
                    before.PendingSweep == after.PendingSweep && SameProgress(before, after);

            var input = transition.Input;
            var boss = input.Characters.Single(c => c.EntityId == before.BossId);
            int maximum = input.RequiredProfile(boss).Definition.MaxHealth;
            return before.Phase == after.Phase && before.LockedCenter == after.LockedCenter && after.PendingSweep &&
                before.LastProcessedControllerTurnSequence == after.LastProcessedControllerTurnSequence &&
                before.ConsumedThresholdMask != after.ConsumedThresholdMask &&
                transition.HealthExecutions.SelectMany(execution => execution.Steps).Any(step =>
                    step.RecipientId == before.BossId && ReferenceEquals(step.EvidenceEvent, change.Cause) &&
                    TailBossPatternCalculator.CrossedThresholds(spec, maximum, before.ConsumedThresholdMask, step) ==
                        after.ConsumedThresholdMask);
        }

        private static bool SameProgress(TailBossPatternState before, TailBossPatternState after) =>
            before.ConsumedThresholdMask == after.ConsumedThresholdMask &&
            before.LastProcessedControllerTurnSequence == after.LastProcessedControllerTurnSequence;

        public static void Validate(CombatCommandTransition transition)
        {
            var events = transition.Events;
            var states = events.OfType<CombatTailBossPatternStateEvent>().ToArray();
            foreach (var state in states)
                Require(SupportsPatternChange(transition, state), "현재 상태에서 허용한 패턴 변경");
            var warning = events.OfType<CombatTerrainShatterWarningEvent>().SingleOrDefault();
            if (warning != null)
                Require(states.Any(change => ReferenceEquals(change.Cause, warning.TurnStart) &&
                    change.Expected.Phase == TailBossPatternPhase.AwaitWarning), "패턴 변경 없는 전조");
            var shatter = events.OfType<CombatTerrainShatterEvent>().SingleOrDefault();
            var hits = events.OfType<CombatTerrainShatterHitEvent>().ToArray();
            if (transition.Accepted && transition.Input.State.TailBossPattern is { } start)
            {
                var input = transition.Input;
                var boss = input.Characters.Single(c => c.EntityId == start.BossId);
                int maximum = input.RequiredProfile(boss).Definition.MaxHealth;
                uint mask = transition.HealthExecutions.SelectMany(execution => execution.Steps)
                    .Where(step => step.RecipientId == start.BossId)
                    .Aggregate(start.ConsumedThresholdMask, (current, step) =>
                        TailBossPatternCalculator.CrossedThresholds(input.Battle.TailBossPatternSpec, maximum, current, step));
                Require(mask == transition.FinalState.TailBossPattern.ConsumedThresholdMask, "정산한 체력 임계값 누락");
                var turn = events.OfType<CombatTurnEvent>().SingleOrDefault(fact =>
                    fact.Kind == CombatEventKind.ControllerTurnStarted);
                bool advanced = transition.FinalState.Turn.ControllerTurnSequence != input.State.Turn.ControllerTurnSequence;
                Require(advanced == (turn != null) && (!advanced || turn.Expected.SameValues(input.State.Turn) &&
                    turn.Final.SameTurnProgress(transition.FinalState.Turn) &&
                    turn.Final.EnemyOrigins.SequenceEqual(turn.Expected.EnemyOrigins) &&
                    turn.Final.Summons.SequenceEqual(turn.Expected.Summons)), "실제 진영 시작과 패턴 근거");
                if (advanced && shatter == null)
                    Require(TraceRandom(transition).Matches(transition.FinalState.EnvironmentProgress.RandomState),
                        "진영 시작의 환경 난수");
                if (transition.Outcome.IsStageEnded)
                    Require(transition.FinalState.TailBossPattern.Phase == TailBossPatternPhase.Finished,
                        "전투 종료 시 꼬리와 예약 정리");
                else if (turn != null &&
                    turn.ControllerTurnSequence > start.LastProcessedControllerTurnSequence &&
                    (start.Phase == TailBossPatternPhase.Exposed ||
                     start.Phase == TailBossPatternPhase.AwaitWarning && turn.Controller == Owner.Player ||
                     start.Phase == TailBossPatternPhase.Warning && turn.Controller == Owner.Enemy))
                    Require(states.Any(change => ReferenceEquals(change.Cause, turn)), "수락한 진영 시작의 패턴 진행 누락");
            }
            var landing = events.OfType<CombatTerrainShatterLandingEvent>().SingleOrDefault();
            var cliff = events.OfType<CombatTerrainShatterCliffEvent>().SingleOrDefault();
            if (shatter == null)
            {
                Require(hits.Length == 0 && landing == null && cliff == null, "실행 없는 피격·착지·지형");
                return;
            }

            var begin = states.SingleOrDefault(change => change.Cause is CombatTurnEvent &&
                change.Expected.Phase == TailBossPatternPhase.Warning && change.Final.Phase == TailBossPatternPhase.Warning);
            var order = events.Select((occurrence, index) => (occurrence, index)).ToDictionary(pair => pair.occurrence, pair => pair.index);
            Require(begin != null && order[begin.Cause] < order[shatter] && begin.Expected.BossId == shatter.BossId,
                "고정 중심의 적 진영 시작");
            bool terminal = transition.Outcome.IsStageEnded;
            Require(terminal ? cliff == null && states.Any(change =>
                change.Final.Phase == TailBossPatternPhase.Finished && change.Cause is CombatOutcomeEvent) : cliff != null &&
                states.Any(change => ReferenceEquals(change.Cause, cliff)), "지형과 꼬리의 노출 또는 종료");
            if (landing != null)
                Require(ReferenceEquals(landing.Shatter, shatter) && order[shatter] < order[landing], "착지의 실행 순서");
            if (cliff != null)
                Require(ReferenceEquals(cliff.Shatter, shatter) && order[landing ?? (CombatEvent)shatter] < order[cliff],
                    "지형의 실행 순서");

            var board = new GimmickEvidenceWorld(transition.Input);
            var random = new EnvironmentRandomTrace(transition.Input.State.EnvironmentProgress.RandomState, declaredDrawsOnly: true);
            CharacterCombatFacts occupant = null;
            bool awaitingLanding = false;
            foreach (var occurrence in events)
            {
                if (ReferenceEquals(occurrence, shatter))
                {
                    awaitingLanding = true;
                    var spec = transition.Input.Battle.TailBossPatternSpec;
                    var snapshot = board.CreateInput(transition.Input.State);
                    var state = snapshot.State;
                    var characters = snapshot.Characters;
                    occupant = TerrainShatterGeometry.CenterOccupant(characters, shatter.Center);
                    var fire = TerrainShatterGeometry.FireCells(state, shatter.Center);
                    Require(TerrainShatterGeometry.IsCenterEligible(state, characters, board.Bindings, spec, shatter.Center) &&
                        fire.SequenceEqual(shatter.FireCells) && shatter.CenterOccupant == occupant?.EntityId &&
                        TerrainShatterGeometry.DamageRecipients(characters, shatter.BossId, occupant, fire, spec.FriendlyFire)
                            .Select(c => c.EntityId).SequenceEqual(shatter.DamageRecipients), "공격 범위와 피격 대상");
                }
                else if (landing != null && ReferenceEquals(occurrence, landing))
                {
                    awaitingLanding = false;
                    var snapshot = board.CreateInput(transition.Input.State);
                    var center = TerrainShatterGeometry.CenterOccupant(snapshot.Characters, shatter.Center);
                    Require(center?.EntityId == landing.RecipientId &&
                        TerrainShatterGeometry.LandingCells(snapshot.State, snapshot.Characters, snapshot.EnvironmentBindings, shatter.Center, center)
                            .SequenceEqual(landing.Candidates), "피해 정산 뒤 현재 착지 후보");
                    Require(landing.ExpectedRandomState is not uint expected || random.Matches(expected), "착지 전 환경 난수");
                    ValidateLanding(transition, order, landing, cliff, center, board);
                }
                else if (cliff != null && ReferenceEquals(occurrence, cliff))
                {
                    awaitingLanding = false;
                    Require(TerrainShatterGeometry.CenterOccupant(board.Characters.Values.ToArray(), shatter.Center) == null,
                        "낭떠러지 설치 전 중심 점유");
                    var expectedGround = ShatterableGround(board, shatter.Center);
                    Require((expectedGround?.SameValues(cliff.Expected) ?? cliff.Expected == null) &&
                        cliff.Final.Id == (expectedGround?.Id ?? board.NextSourceId), "낭떠러지의 기존 지형 또는 새 원본 ID");
                }
                else if (awaitingLanding)
                    Require(!RequiresLandingDeclaration(occurrence, shatter.Center, board), "중심 생존자의 착지·추락 선언 누락");
                random.Observe(occurrence);
                board.Apply(occurrence);
            }

            Require(random.Matches(transition.FinalState.EnvironmentProgress.RandomState), "실행 뒤 환경 난수");
            if (landing != null)
            {
                var actual = board.Characters[landing.RecipientId];
                var published = CombatCommandComposition.Project(transition).Characters.Single(c => c.EntityId == landing.RecipientId);
                Require(actual.Area == published.Area && actual.Anchor == published.Anchor &&
                    actual.Rotation == published.Rotation && actual.OccupiedCells.SequenceEqual(published.OccupiedCells),
                    "착지 반응 뒤 최종 배치");
            }
            ValidateDamage(transition, shatter, hits, landing ?? (CombatEvent)cliff, order, occupant);
        }

        private static bool RequiresLandingDeclaration(CombatEvent occurrence, CellCoord center, GimmickEvidenceWorld board)
        {
            // 반응 넉백은 한 칸씩, 토네이도는 별도 재배치 사건으로 기록된다. 분쇄는 중심에서 두 칸을 한 번에 옮긴다.
            if (occurrence is CombatCharacterEvent { Kind: CombatEventKind.Moved } move &&
                board.Characters.TryGetValue(move.Final.EntityId, out var current) && !current.Health.IsDead &&
                current.OccupiedCells.Contains(center) && current.Anchor is CellCoord from && move.Final.Anchor is CellCoord to)
            {
                var offset = to - from;
                return Math.Abs(offset.X) > 1 || Math.Abs(offset.Y) > 1;
            }

            // 이미 생긴 낭떠러지로 떨어진 반응과 분쇄가 설치할 지형에서의 추락을 구분한다.
            return occurrence is CombatFallEvent fall && fall.Cell == center &&
                BoardSurfaceRules.UnsupportedCliffAt(board.Environment, board.Bindings, center)?.Id != fall.TerrainSourceId;
        }

        private static EnvironmentRandomTrace TraceRandom(CombatCommandTransition transition)
        {
            var trace = new EnvironmentRandomTrace(transition.Input.State.EnvironmentProgress.RandomState, declaredDrawsOnly: true);
            foreach (var occurrence in transition.Events) trace.Observe(occurrence);
            return trace;
        }

        private static void ValidateLanding(CombatCommandTransition transition, Dictionary<CombatEvent, int> order,
            CombatTerrainShatterLandingEvent landing, CombatTerrainShatterCliffEvent cliff, CharacterCombatFacts center,
            GimmickEvidenceWorld board)
        {
            int start = order[landing] + 1;
            var events = transition.Events;
            int end = cliff == null ? events.Count : order[cliff];
            var aftermath = events.Skip(start).Take(end - start).ToArray();
            if (landing.Destination is CellCoord destination)
            {
                var move = aftermath.OfType<CombatCharacterEvent>().FirstOrDefault(e =>
                    e.Kind is CombatEventKind.Moved or CombatEventKind.Relocated && e.Final.EntityId == center.EntityId);
                var delta = destination - landing.Shatter.Center;
                Require(move?.MovementCause?.Agency == CombatMovementAgency.Forced &&
                    move.Expected.SameIdentity(center) && move.Expected.Area == center.Area &&
                    move.Expected.Anchor == center.Anchor && move.Expected.Rotation == center.Rotation &&
                    move.Expected.OccupiedCells.SequenceEqual(center.OccupiedCells), "강제 착지 직전 배치");
                var departed = move.Expected;
                var moved = departed.WithPlacement(departed.Area, departed.ReserveSlotIndex, departed.Anchor.Value + delta,
                    departed.Rotation, departed.OccupiedCells.Select(cell => cell + delta).ToArray());
                Require(moved.SameValues(move.Final), "실제 강제 착지");
            }
            else
            {
                long source = cliff?.Final.Id ?? ShatterableGround(board, landing.Shatter.Center)?.Id ?? board.NextSourceId;
                var fall = aftermath.OfType<CombatFallEvent>().SingleOrDefault(e => e.EntityId == center.EntityId &&
                    e.TerrainSourceId == source && e.Cell == landing.Shatter.Center);
                Require(fall != null && transition.HealthExecutions.SelectMany(execution => execution.Steps).Any(step =>
                    ReferenceEquals(step.Source.ContextEvent, fall) && step.RecipientId == center.EntityId &&
                    step.After.IsDead && step.Source.DamageCause == CombatDamageCause.InstantDefeat &&
                    order[fall] < order[step.EvidenceEvent]), "착지 후보가 없는 중심 추락");
            }
        }

        private static StaticTerrainFact ShatterableGround(GimmickEvidenceWorld board, CellCoord cell) =>
            CommandEnvironmentState.ShatterableGround(board.Environment.Tiles, board.Bindings, cell);

        private static void ValidateDamage(CombatCommandTransition transition, CombatTerrainShatterEvent shatter,
            IReadOnlyList<CombatTerrainShatterHitEvent> hits, CombatEvent boundary, Dictionary<CombatEvent, int> order,
            CharacterCombatFacts center)
        {
            int start = order[shatter], end = boundary == null ? transition.Events.Count : order[boundary];
            var events = transition.Events.Skip(start + 1).Take(end - start - 1).ToArray();
            var recipients = hits.Select(h => h.RecipientId).ToArray();
            var spec = transition.Input.Battle.TailBossPatternSpec;
            CombatDamageApplication.ValidateHitAttempts(transition, shatter, hits.Select(hit =>
                (hit.RecipientId, hit.Origin, hit.RecipientId == shatter.CenterOccupant ? spec.CenterDamage : spec.SurroundingFireDamage)));
            Require(recipients.Distinct().Count() == hits.Count &&
                shatter.DamageRecipients.Where(recipients.Contains).SequenceEqual(recipients) &&
                hits.All(hit => order[hit] > start && order[hit] < end && ReferenceEquals(hit.Shatter, shatter)),
                "피격 정산 대상과 순서");

            var remaining = shatter.DamageRecipients.Except(recipients).ToArray();
            int lastHit = hits.Count == 0 ? -1 : shatter.DamageRecipients.TakeWhile(id => id != hits.Last().RecipientId).Count();
            bool terminalBeforeLanding = boundary == null && transition.Outcome.IsStageEnded;
            foreach (var id in remaining)
                Require(events.OfType<CombatCharacterEvent>().Any(change => change.Final.EntityId == id &&
                    change.Final.Health.IsDead) || terminalBeforeLanding &&
                    shatter.DamageRecipients.Skip(lastHit + 1).Contains(id), "생존 대상의 피격 정산 누락");

            var direct = transition.HealthExecutions.SelectMany(execution => execution.Steps).Where(step =>
                ReferenceEquals(step.Source.ContextEvent, shatter) || order[step.EvidenceEvent] > start &&
                order[step.EvidenceEvent] < end && step.Source.DamageOrigins.Any(origin =>
                    origin.CreditedCharacterId == shatter.BossId && origin.AttackGroup == shatter.AttackGroup)).ToArray();
            int counted = 0;
            int previous = start;
            foreach (var hit in hits)
            {
                var losses = direct.Where(step => step.RecipientId == hit.RecipientId).ToArray();
                Require(losses.Length <= 1 && losses.Sum(step => step.ActualLoss) == hit.ActualHealthLoss &&
                    losses.All(step => ReferenceEquals(step.Source.ContextEvent, shatter) &&
                        step.Source.Kind == CombatHealthOperationKind.Damage && step.Source.DamageKind == CombatDamageKind.ReactionAttack &&
                        step.Source.DamageOrigins.Count == 1 && ReferenceEquals(step.Source.DamageOrigins[0], hit.Origin) &&
                        previous < order[step.EvidenceEvent] && order[step.EvidenceEvent] < order[hit]),
                    "피격의 체력 손실·실행 출처·정산 순서");
                counted += losses.Length;
                previous = order[hit];
            }
            Require(counted == direct.Length, "피격 선언 없는 체력 실행");
            var reflections = events.OfType<CombatArtifactEvent>().Where(e =>
                e.Reflection?.TriggeringAttackGroup == shatter.AttackGroup).ToArray();
            Require(reflections.Length <= 1 && reflections.All(e => center?.Owner == Owner.Player && hits.Count > 0 &&
                hits[0].RecipientId == center.EntityId && e.Reflection.StruckAllyId == center.EntityId &&
                e.Reflection.TriggeringAttackGroup == hits[0].Origin.AttackGroup && e.Activations.Single().TargetId == shatter.BossId &&
                order[hits[0]] < order[e] && (hits.Count == 1 || order[e] < order[hits[1]])),
                "중심 피격만 가시 심장 반사 가능");
        }

        private static void Require(bool condition, string detail)
        {
            if (!condition) throw new InvalidOperationException($"지형 분쇄 근거 불일치: {detail}.");
        }

    }
}
