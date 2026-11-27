using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Movement;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    /// <summary>휩쓸기의 예약, 피격, 칸별 근거와 실제 게시 배치를 확인한다.</summary>
    public static class TailSweepEvidenceValidator
    {
        public static void Validate(CombatCommandTransition transition)
        {
            var events = transition.Events;
            var retraction = events.OfType<CombatTailBossPatternStateEvent>().SingleOrDefault(IsRetraction);
            var sweep = events.OfType<CombatTailSweepEvent>().SingleOrDefault();
            var hits = events.OfType<CombatTailSweepHitEvent>().ToArray();
            var pushes = events.OfType<CombatTailSweepPushEvent>().ToArray();
            var moves = events.OfType<CombatCharacterEvent>().Where(move => move.MovementCause?.TailSweep != null).ToArray();
            if (retraction != null) ValidateRetraction(transition, retraction);
            Require((sweep != null) == (retraction?.Expected.PendingSweep == true) &&
                (sweep != null || hits.Length + pushes.Length + moves.Length == 0), "회수 시점의 예약과 실행");
            if (sweep == null) return;

            var order = events.Select((item, index) => (item, index)).ToDictionary(pair => pair.item, pair => pair.index);
            Require(ReferenceEquals(sweep.Retraction, retraction) && order[retraction] < order[sweep], "실행 전 회수");
            Require(moves.All(move => ReferenceEquals(move.MovementCause.TailSweep, sweep)) &&
                moves.SequenceEqual(pushes.SelectMany(push => push.Steps)), "넉백 경로와 칸별 사건");

            var targetIds = sweep.Targets.Select(target => target.RecipientId).ToArray();
            Require(IsOrderedSubset(targetIds, hits.Select(hit => hit.RecipientId)) &&
                IsOrderedSubset(targetIds, pushes.Select(push => push.Push.TargetId)), "피격과 생존자 순서");
            int start = order[sweep];
            int firstPush = pushes.Length == 0 ? events.Count :
                pushes.Select(push => FirstPushIndex(push, order)).Min();
            Require(firstPush > start && hits.All(hit => ReferenceEquals(hit.Sweep, sweep) &&
                order[hit] > start && order[hit] < firstPush), "피해 정산 이후의 넉백");
            ValidateDamage(transition, sweep, hits, order, firstPush);
            ValidateWorld(transition, sweep, pushes, order);
        }

        private static bool IsRetraction(CombatTailBossPatternStateEvent change) =>
            change.Cause is CombatTurnEvent { Kind: CombatEventKind.ControllerTurnStarted, Controller: Owner.Enemy } &&
            change.Expected.Phase == TailBossPatternPhase.Exposed && change.Final.Phase == TailBossPatternPhase.AwaitWarning;

        private static void ValidateRetraction(CombatCommandTransition transition, CombatTailBossPatternStateEvent retraction)
        {
            var input = transition.Input;
            var before = input.State.TailBossPattern;
            Require(before != null && before.Phase == TailBossPatternPhase.Exposed, "회수할 시작 상태");
            var boss = input.Characters.Single(c => c.EntityId == before.BossId);
            int maximum = input.RequiredProfile(boss).Definition.MaxHealth;
            var prefix = transition.Events.TakeWhile(fact => !ReferenceEquals(fact, retraction)).ToHashSet();
            uint mask = transition.HealthExecutions.SelectMany(execution => execution.Steps)
                .Where(step => step.RecipientId == boss.EntityId && prefix.Contains(step.EvidenceEvent))
                .Aggregate(before.ConsumedThresholdMask, (current, step) =>
                    TailBossPatternCalculator.CrossedThresholds(input.Battle.TailBossPatternSpec, maximum, current, step));
            Require(retraction.Expected.ConsumedThresholdMask == mask &&
                retraction.Expected.PendingSweep == (before.PendingSweep || mask != before.ConsumedThresholdMask),
                "회수 전에 정산된 임계값과 이번 예약");
            // 회수는 시작 정산의 마지막 사건이다. 예약이 있으면 바로 이어지는 휩쓸기부터 그 반응을 허용한다.
            var next = transition.Events.Skip(prefix.Count + 1).FirstOrDefault();
            Require(next == null || next is CombatTailSweepEvent sweep && ReferenceEquals(sweep.Retraction, retraction),
                "회수 전에 정산된 진영 시작 사건과 휩쓸기 경계");
        }

        private static bool IsOrderedSubset(IReadOnlyList<EntityId> all, IEnumerable<EntityId> values)
        {
            var ids = values.ToArray();
            return ids.Length == ids.Distinct().Count() && all.Where(ids.Contains).SequenceEqual(ids);
        }

        private static int FirstPushIndex(CombatTailSweepPushEvent push, Dictionary<CombatEvent, int> order) =>
            push.Steps.Count == 0 ? order[push] : order[push.Steps[0]];

        private static void ValidateDamage(CombatCommandTransition transition, CombatTailSweepEvent sweep,
            IReadOnlyList<CombatTailSweepHitEvent> hits, Dictionary<CombatEvent, int> order, int firstPush)
        {
            int start = order[sweep];
            var occurrences = transition.Events.Skip(start + 1).Take(firstPush - start - 1).ToArray();
            CombatDamageApplication.ValidateHitAttempts(transition, sweep, hits.Select(hit =>
                (hit.RecipientId, hit.Origin, transition.Input.Battle.TailBossPatternSpec.SweepDamage)));
            var evidence = transition.HealthExecutions.SelectMany(execution => execution.Steps).Where(step =>
                ReferenceEquals(step.Source.ContextEvent, sweep) ||
                (order[step.EvidenceEvent] > start && order[step.EvidenceEvent] < firstPush &&
                 step.Source.DamageOrigins.Any(origin => origin.CreditedCharacterId == sweep.BossId &&
                    origin.AttackGroup == sweep.AttackGroup))).ToArray();
            int previous = start;
            var matched = new HashSet<CombatHealthStep>();
            foreach (var hit in hits)
            {
                var claim = transition.HealthClaims.Single(fact => ReferenceEquals(fact.Event, hit));
                Require(claim.Steps.Count <= 1 && claim.Steps.All(step => matched.Add(step) &&
                    previous < order[step.EvidenceEvent] && order[step.EvidenceEvent] < order[hit]), "피격의 실행 순서");
                previous = order[hit];
            }
            Require(matched.SetEquals(evidence), "선언 없는 피해");

            var attempted = hits.Select(hit => hit.RecipientId).ToHashSet();
            var outcome = occurrences.OfType<CombatOutcomeEvent>().FirstOrDefault();
            int lastHit = hits.Count == 0 ? -1 : sweep.Targets.TakeWhile(target => target.RecipientId != hits.Last().RecipientId).Count();
            for (int i = 0; i < sweep.Targets.Count; i++)
            {
                var id = sweep.Targets[i].RecipientId;
                if (attempted.Contains(id)) continue;
                Require(occurrences.OfType<CombatCharacterEvent>().Any(change =>
                    change.Final.EntityId == id && change.Final.Health.IsDead) || (outcome != null && i > lastHit),
                    "생존 대상의 피격 누락");
            }

            var reflections = transition.Events.OfType<CombatArtifactEvent>().Where(fact =>
                fact.Reflection?.TriggeringAttackGroup == sweep.AttackGroup).ToArray();
            Require(reflections.Length <= 1, "휩쓸기당 가시 심장 한 번");
            foreach (var reflection in reflections)
            {
                int index = order[reflection];
                var hit = hits.LastOrDefault(fact => order[fact] < index);
                Require(hit != null && hit.RecipientId == reflection.Reflection.StruckAllyId && index < firstPush &&
                    (outcome == null || index < order[outcome]) &&
                    reflection.Activations.Count == 1 && reflection.Activations[0].TargetId == sweep.BossId,
                    "휩쓸기 피격과 반사 연결");
            }
        }

        private static void ValidateWorld(CombatCommandTransition transition, CombatTailSweepEvent sweep,
            IReadOnlyList<CombatTailSweepPushEvent> pushes, Dictionary<CombatEvent, int> order)
        {
            var original = transition.Input;
            var spec = original.Battle.TailBossPatternSpec;
            var world = new GimmickEvidenceWorld(original);
            var turn = (CombatTurnEvent)sweep.Retraction.Cause;
            var state = original.State.With(turn: turn.Final, tailBossPattern: sweep.Retraction.Final);
            var byStep = pushes.SelectMany(push => push.Steps.Select(step => (step, push)))
                .ToDictionary(pair => pair.step, pair => pair.push);
            var begins = pushes.ToDictionary(push => FirstPushIndex(push, order));
            var skipped = new Queue<TailSweepTarget>(sweep.Targets);
            int lastPush = order[sweep];

            foreach (var occurrence in transition.Events)
            {
                if (ReferenceEquals(occurrence, sweep))
                {
                    var snapshot = world.CreateInput(state);
                    var boss = world.Characters[sweep.BossId];
                    Require(TailSweepCalculator.IsLivingField(boss), "살아 있는 보스의 실행");
                    var geometry = new TailSweepGeometry(boss, spec.SweepRadius);
                    Require(geometry.Center == sweep.Center && geometry.ReadArea(snapshot.State).SequenceEqual(sweep.Area) &&
                        geometry.Capture(snapshot, boss, spec.FriendlyFire)
                        .SequenceEqual(sweep.Targets), "본체 기준 원형 영역, 대상, 방향");
                }
                if (begins.TryGetValue(order[occurrence], out var begun))
                {
                    var push = begun.Push;
                    Require(ReferenceEquals(begun.Sweep, sweep) && order[occurrence] > lastPush &&
                        !HasEnded(world, state) && push.TargetKind == AttackKnockbackTargetKind.Character &&
                        push.Collision == null && push.RequestedDistance == spec.SweepPushDistance, "실행 가능한 넉백 경계");
                    while (skipped.Count != 0 && skipped.Peek().RecipientId != push.TargetId)
                        Require(!TailSweepCalculator.IsLivingField(world.Characters[skipped.Dequeue().RecipientId]),
                            "먼저 움직여야 할 생존 대상 누락");
                    Require(skipped.Count != 0 && skipped.Dequeue().Step == push.Step, "최초에 잡은 넉백 방향");
                    var target = world.Characters[push.TargetId];
                    bool immune = KnockbackImmunityCheck.IsImmune(original, target, out _);
                    Require(TailSweepCalculator.IsLivingField(target) && target.Anchor == push.StartAnchor &&
                        immune == (push.Stop == AttackKnockbackStop.Immune) && begun.Steps.Count == push.Path.Count,
                        "현재 시작 칸, 면역, 실제 이동 길이");
                }
                if (occurrence is CombatCharacterEvent move && byStep.TryGetValue(move, out var declared))
                    ValidateStep(transition, world, state, move, declared, order);
                if (occurrence is CombatTailSweepPushEvent complete)
                {
                    var push = complete.Push;
                    var target = world.Characters[push.TargetId];
                    Require(complete.Steps.All(step => order[step] < order[complete]), "넉백 결과 앞의 실제 이동");
                    if (push.Stop == AttackKnockbackStop.Blocked)
                        Require(target.Anchor == push.FinalAnchor && !CanEnter(world, state, target, push.FinalAnchor + push.Step),
                            "막힌 다음 칸");
                    if (push.Stop == AttackKnockbackStop.Interrupted)
                        Require(!TailSweepCalculator.IsLivingField(target) || target.Anchor != push.FinalAnchor || HasEnded(world, state),
                            "중단시킨 실제 칸 효과 또는 종료");
                    lastPush = order[complete];
                }
                world.Apply(occurrence);
            }

            Require(transition.Outcome.IsStageEnded || skipped.All(target =>
                !TailSweepCalculator.IsLivingField(world.Characters[target.RecipientId])), "생존 대상의 넉백 결과 누락");
            if (transition.Outcome.IsStageEnded)
                Require(transition.FinalState.TailBossPattern.Phase == TailBossPatternPhase.Finished,
                    "종료 뒤 꼬리와 예약 정리");
            var final = CombatCommandComposition.Project(transition).Characters.ToDictionary(c => c.EntityId);
            foreach (var target in sweep.Targets)
            {
                var actual = world.Characters[target.RecipientId];
                var published = final[target.RecipientId];
                Require(actual.Area == published.Area && actual.Anchor == published.Anchor && actual.Rotation == published.Rotation &&
                    actual.OccupiedCells.SequenceEqual(published.OccupiedCells), "정산한 위치와 게시 배치");
            }
        }

        private static void ValidateStep(CombatCommandTransition transition, GimmickEvidenceWorld world, CombatCommandState state,
            CombatCharacterEvent move, CombatTailSweepPushEvent declared, Dictionary<CombatEvent, int> order)
        {
            var push = declared.Push;
            int index = declared.Steps.TakeWhile(step => !ReferenceEquals(step, move)).Count();
            var destination = push.Path[index];
            var target = world.Characters[push.TargetId];
            Require(move.Kind == CombatEventKind.Moved && move.Expected.EntityId == push.TargetId &&
                TailSweepCalculator.IsLivingField(target) && !HasEnded(world, state) && target.Anchor == destination - push.Step &&
                target.Anchor == move.Expected.Anchor && move.Final.Anchor == destination &&
                CanEnter(world, state, target, destination) &&
                CombatCommandCalculator.Copy(move.Expected, move.Expected.Health, move.Expected.Stats, destination).SameValues(move.Final),
                "현재 점유에서 허용된 한 칸 강제 이동");
            var cliff = BoardSurfaceRules.UnsupportedCliffAt(world.Environment, world.Bindings, destination);
            if (cliff == null) return;

            Require(index == push.Path.Count - 1 && push.Stop == AttackKnockbackStop.Interrupted,
                "지지 없는 낭떠러지에서 넉백 중단");
            var fall = transition.Events.OfType<CombatFallEvent>().SingleOrDefault(fact => fact.EntityId == push.TargetId &&
                fact.TerrainSourceId == cliff.Id && fact.Cell == destination && order[move] < order[fact] && order[fact] < order[declared]);
            Require(fall != null && transition.HealthExecutions.SelectMany(execution => execution.Steps).Any(step =>
                step.RecipientId == push.TargetId && step.After.IsDead && ReferenceEquals(step.Source.ContextEvent, fall) &&
                step.Source.DamageCause == CombatDamageCause.InstantDefeat && order[fall] < order[step.EvidenceEvent] &&
                order[step.EvidenceEvent] < order[declared]), "낭떠러지 추락의 체력 정산");
        }

        private static bool CanEnter(GimmickEvidenceWorld world, CombatCommandState state, CharacterCombatFacts target, CellCoord to)
        {
            var current = world.CreateInput(state);
            return AttackForcedMovement.CanEnterUnit(current, current.State.Environment, current.EnvironmentBindings,
                current.Characters, current.State.Structures, target.EntityId, target.Anchor.Value, to);
        }

        private static bool HasEnded(GimmickEvidenceWorld world, CombatCommandState state) =>
            BattleOutcomeCalculator.Resolve(world.Characters.Values.ToArray(), world.Structures.Values.ToArray(), state.Objective).IsStageEnded;

        private static void Require(bool condition, string detail)
        {
            if (!condition) throw new InvalidOperationException($"꼬리 휩쓸기 근거 불일치: {detail}.");
        }
    }
}
