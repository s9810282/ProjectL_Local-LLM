using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    internal static class Stage1Roar
    {
        private static readonly Stage1RoarDirection[] AimOrder =
            { Stage1RoarDirection.Straight, Stage1RoarDirection.DiagonalLeft, Stage1RoarDirection.DiagonalRight };

        internal static int BaseDamage(CombatCommandInput input, CharacterCombatFacts boss, CombatAttackProfile profile,
            List<CombatEvent> events = null) =>
            CombatAttackCalculator.CommonAttackDamage(input, boss, profile, CombatDamageKind.ReactionAttack, events);

        internal static int PushDistance(CombatAttackProfile profile) =>
            profile.Definition.Traits.ToArray().OfType<KnockbackTraitSpec>().SingleOrDefault()?.DistanceCells ?? 0;

        internal static CombatCommandTransition Reserve(CombatCommandTransition started)
        {
            var state = started.FinalState;
            if (!started.Accepted || started.Outcome.IsStageEnded || state.Stage1Pattern.Phase != Stage1RoarPhase.AwaitingWarning ||
                started.Input.State.Turn.ControllerPhase != CombatControllerPhase.StartingPlayer ||
                state.Turn.ControllerPhase != CombatControllerPhase.Player)
                return started;

            var pattern = state.Stage1Pattern.Advertise();
            var final = state.With(stage1Pattern: pattern);
            // 예고 순간 닿는 범위(열 그림자)를 함께 싣습니다(음파 예고 끊기 설계 WR4, 계획 TP-W7). 턴 시작 정산을 마친 상태·투영 캐릭터로 훑고,
            // 예고 검증도 같은 상태·게시 캐릭터로 다시 훑습니다.
            var reach = Stage1PatternShadow.RoarReach(final, started.Input.EnvironmentBindings,
                CombatCommandComposition.Project(started).Characters, pattern.Roar);
            return CombatCommandComposition.WithEvents(started.WithFinalState(final),
                started.Events.Append(new CombatStage1RoarWarningEvent(pattern.Roar, reach)).ToArray());
        }

        internal static Stage1RoarReservation SelectForNextPlayerTurn(CombatCommandInput input) =>
            Select(input, checked(input.State.Turn.ControllerTurnSequence + 1));

        internal static Stage1RoarReservation Select(CombatCommandInput input, long warningTurn)
        {
            var state = input.State;
            var boss = input.Characters.Single(c => c.EntityId == state.Objective.TargetEntityId);
            int centerX = boss.OccupiedCells.Min(c => c.X) + 1;
            int bottom = boss.OccupiedCells.Min(c => c.Y);
            int depth = Math.Min(bottom, CombatAttackQueries.BasicRange(input, boss));
            var allies = input.Characters.Where(IsLivingAlly).ToArray();
            int best = -1;
            Stage1RoarDirection direction = default;
            HashSet<CellCoord> chosen = null;
            foreach (var aim in AimOrder)
            {
                var area = new HashSet<CellCoord>();
                for (int row = 1; row <= depth; row++)
                {
                    // 아래 모서리 중앙에서 한 행 내려갈 때마다 중심은 방향만큼, 좌우 반폭은 한 칸씩 늘어난다.
                    long center = centerX + (long)(int)aim * row;
                    int last = (int)Math.Min(state.BoardWidth - 1L, center + row);
                    for (int x = (int)Math.Max(0L, center - row); x <= last; x++)
                        area.Add(new CellCoord(x, bottom - row));
                }
                int score = allies.Count(ally => ally.OccupiedCells.Any(area.Contains));
                if (score <= best) continue;
                best = score;
                direction = aim;
                chosen = area;
            }
            return new Stage1RoarReservation(boss.EntityId, warningTurn, direction, chosen);
        }

        internal static CombatCommandTransition Resolve(CombatCommandInput input, IReadOnlyList<IMovementTileRule> rules)
        {
            var pattern = input.State.Stage1Pattern;
            var reservation = pattern.Roar;
            // 열 그림자(음파 예고 끊기 설계 WR1·WR2): 벽·잔해 칸과 그 아래 부채꼴 칸에는 닿지 않고, 열을 막은 잔해는 지워진다.
            var blocking = new List<EntityId>();
            var reach = Stage1PatternShadow.RoarReach(input.State, input.EnvironmentBindings, input.Characters, reservation, blocking);
            var impact = new CombatStage1RoarImpactEvent(reservation, reach);
            var boss = input.Characters.Single(c => c.EntityId == reservation.BossId);
            var profile = CombatCommandCalculator.RequiredProfile(input, boss);
            var events = new List<CombatEvent> { impact };
            var shape = Stage1PatternShadow.ReachedRoarCells(reservation, reach);
            var targets = input.Characters.Where(c => IsLivingAlly(c) && c.OccupiedCells.Any(shape.Contains))
                .OrderBy(c => c.EntityId).ToArray();
            var projection = MovementProjection.ForArrival(input, input.Characters.ToDictionary(c => c.EntityId),
                events, state: input.State.With(stage1Pattern: pattern.FinishRoar()), rules: rules);
            var damage = new BossPatternDamage(projection, boss.EntityId);
            int power = BaseDamage(input, boss, profile, events);
            var hits = new List<(EntityId, CombatDamageOrigin)>();
            foreach (var target in targets)
            {
                if (projection.Terminal) break;
                var current = projection.Character(target.EntityId);
                if (!IsLivingAlly(current)) continue;
                damage.Apply(current, boss.Anchor.Value, target.OccupiedCells.First(shape.Contains), power, impact, out var origin);
                hits.Add((target.EntityId, origin));
                damage.Reflect(current);
                projection.ResolveDeathBoundary();
            }

            foreach (var _ in projection.ResolveDeathEffects()) { }
            int push = PushDistance(profile);
            var survivors = targets.Select(c => projection.Character(c.EntityId)).Where(IsLivingAlly)
                .OrderBy(c => c.Anchor.Value.Y).ThenBy(c => c.EntityId).Select(c => c.EntityId).ToArray();
            var braces = new HashSet<EntityId>();
            var cause = new CombatMovementCause(impact);
            foreach (var id in survivors)
            {
                if (projection.Terminal) break;
                var victim = projection.Character(id);
                // 포효에서 헤비는 자신만 버틴다. 뒤에 선 아군은 독립적으로 밀린다.
                if (IsLivingAlly(victim) && victim.Stats.CombatCategoryKey != CategoryKey.Heavy &&
                    BossPatternDisplacement.PushDown(projection, victim, push, cause, rules) is EntityId brace)
                    braces.Add(brace);
            }

            events.Add(new CombatStage1RoarSettledEvent(input, impact, events.Skip(1), hits, power, braces));
            var result = projection.Complete();
            return Stage1Debris.Remove(result, impact, CleanupIds(blocking, braces));
        }

        private static bool IsLivingAlly(CharacterCombatFacts c) =>
            c.Owner == Owner.Player && c.Area == CharacterRuntimeArea.Field && !c.Health.IsDead;

        // 포효가 지우는 잔해: 열을 막은 잔해 + 밀림을 버틴 잔해(음파 예고 끊기 설계 WR2·Q-WR2 A — 그림자 속 부채꼴 잔해는 남는다).
        private static IEnumerable<EntityId> CleanupIds(IEnumerable<EntityId> blocking, IEnumerable<EntityId> braces) =>
            blocking.Concat(braces).Distinct();

        internal static void ValidateWarning(CombatCommandTransition transition)
        {
            var final = transition.FinalState;
            var warning = transition.Events.OfType<CombatStage1RoarWarningEvent>().Single();
            var start = transition.Events.OfType<CombatTurnEvent>().Single(e => e.Kind == CombatEventKind.ControllerTurnStarted);
            if (!transition.Accepted || transition.Outcome.IsStageEnded ||
                transition.Input.State.Turn.ControllerPhase != CombatControllerPhase.StartingPlayer ||
                final.Turn.ControllerPhase != CombatControllerPhase.Player || !ReferenceEquals(transition.Events.Last(), warning) ||
                !start.Expected.SameValues(transition.Input.State.Turn) ||
                !SoundWavePublicationPolicy.SameTurnBoundary(start.Final, final.Turn))
                throw new InvalidOperationException("플레이어 턴 시작 효과를 정산한 뒤 포효를 예고해야 합니다.");
            var expected = transition.Input.State.Stage1Pattern.LockedRoar;
            if (expected.ControllerTurnSequence != final.Turn.ControllerTurnSequence ||
                !expected.SameValues(final.Stage1Pattern.Roar) || !expected.SameValues(warning.Reservation))
                throw new InvalidOperationException("포효 예고가 발구르기 때 확정한 범위 또는 예고 턴과 다릅니다.");
            // 닿는 범위 대조는 기존 검사 뒤에 둡니다(음파 예고 끊기 계획 TP-W7). 같은 상태·게시 캐릭터·같은 훑기로 다시 만듭니다.
            var reach = Stage1PatternShadow.RoarReach(final, transition.Input.EnvironmentBindings,
                CombatCommandComposition.Project(transition).Characters, warning.Reservation);
            if (!warning.Reach.SameValues(reach))
                throw new InvalidOperationException("포효 예고의 시작 줄·멈춘 칸이 예고 시점의 보스·벽·잔해와 맞지 않습니다.");
        }

        internal static void ValidateImpact(CombatCommandTransition transition)
        {
            var input = transition.Input;
            var impact = transition.Events.OfType<CombatStage1RoarImpactEvent>().Single();
            var settled = transition.Events.OfType<CombatStage1RoarSettledEvent>().Single();
            if (!settled.MatchesInput(input) || !ReferenceEquals(impact, settled.Impact) ||
                !input.State.Stage1Pattern.Roar.SameValues(impact.Reservation) ||
                !ReferenceEquals(transition.Events.First(), impact) ||
                transition.Events.Count < settled.Effects.Count + 2 ||
                !ReferenceEquals(transition.Events[settled.Effects.Count + 1], settled) ||
                !transition.Events.Skip(1).Take(settled.Effects.Count).SequenceEqual(settled.Effects))
                throw new InvalidOperationException("포효 예약, 충격 원본 또는 정산 사건 순서가 일치하지 않습니다.");

            var boss = input.Characters.Single(c => c.EntityId == impact.Reservation.BossId);
            int expectedDamage = BaseDamage(input, boss, input.RequiredProfile(boss));
            if (settled.BaseDamage != expectedDamage)
                throw new InvalidOperationException("포효의 피해 원본이 보스의 반응 공격력과 다릅니다.");
            CombatDamageApplication.ValidateHitAttempts(transition, impact,
                settled.Hits.Select(h => (h.Recipient, h.Origin, expectedDamage)));
            // 닿는 범위는 충격 입력 상태·캐릭터로 다시 훑어 대조하고, 대상·잔해·이동 대조도 닿는 칸 기준이다(음파 예고 끊기 계획 TP-W8).
            var blocking = new List<EntityId>();
            var reach = Stage1PatternShadow.RoarReach(input.State, input.EnvironmentBindings, input.Characters, impact.Reservation, blocking);
            if (!impact.Reach.SameValues(reach))
                throw new InvalidOperationException("포효 충격의 시작 줄·멈춘 칸이 충격 시점의 보스·벽·잔해와 맞지 않습니다.");
            var cells = Stage1PatternShadow.ReachedRoarCells(impact.Reservation, reach);
            Stage1Debris.ValidateRemoved(transition, impact, CleanupIds(blocking, settled.BracingDebrisIds));

            // 충격 범위 안의 이동은 실행 근거로 고정된다. 나중에 다른 기믹이 만든 이동도 최종 위치에 반영한다.
            var world = new GimmickEvidenceWorld(input);
            bool closed = false;
            foreach (var occurrence in transition.Events)
            {
                if (ReferenceEquals(occurrence, settled)) closed = true;
                if (occurrence is CombatCharacterEvent move && move.MovementCause?.Stage1Roar is { } cause &&
                    (closed || !ReferenceEquals(cause, impact)) ||
                    occurrence is CombatStructureEvent structure && structure.MovementCause?.Stage1Roar != null)
                    throw new InvalidOperationException("포효 이동이 충격 범위 밖에 있거나 구조물을 이동시켰습니다.");
                world.Apply(occurrence);
            }
            var final = CombatCommandComposition.Project(transition).Characters.ToDictionary(c => c.EntityId);
            foreach (var target in input.Characters.Where(c => IsLivingAlly(c) && c.OccupiedCells.Any(cells.Contains)))
            {
                var actual = world.Characters[target.EntityId];
                var published = final[target.EntityId];
                if (actual.Area != published.Area || actual.Anchor != published.Anchor || actual.Rotation != published.Rotation ||
                    !actual.OccupiedCells.SequenceEqual(published.OccupiedCells))
                    throw new InvalidOperationException("포효 후 게시 위치가 실제 이동과 다릅니다.");
            }
        }
    }
}
