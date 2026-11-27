using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.Items;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.CombatEffects.Rules;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Movement;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Traits.Rules;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks
{
    internal sealed class LavaEruptionGimmickRule : IStageGimmickRule, IStageGimmickPublicationRule
    {
        private readonly IReadOnlyList<IMovementTileRule> _rules;
        internal LavaEruptionGimmickRule(IReadOnlyList<IMovementTileRule> rules)
        {
            _rules = rules;
        }

        public void ValidatePublication(CombatCommandTransition transition, IReadOnlyList<CharacterCombatFacts> preparedCharacters) =>
            LavaEruptionGimmickEvidenceValidator.Validate(transition);
        public StageGimmickKey Key => StageGimmickKey.LavaEruption;
        public bool RunsAt(StageGimmickBoundaryPhase phase) =>
            phase is StageGimmickBoundaryPhase.Scheduled or StageGimmickBoundaryPhase.Warning;
        public object CaptureForecastReads(CombatCommandInput input, StageGimmickSpec definition, StageGimmickId id) => null;

        public StageGimmickState Initialize(CombatCommandState initialState, StageGimmickSpec definition, StageGimmickId id, ref uint randomState)
        {
            var spec = (LavaEruptionGimmickSpec)definition;
            return new LavaEruptionGimmickState(id, checked(initialState.Turn.CompletedControllerTurnCount +
                spec.CycleControllerTurns - spec.WarningLeadControllerTurns), Array.Empty<CellCoord>());
        }

        public CombatCommandTransition TryAdvance(CombatCommandInput input, StageGimmickSpec definition, StageGimmickId id, StageGimmickBoundary? boundary)
        {
            var end = boundary ?? throw new InvalidOperationException("분출에는 진영 종료 경계가 필요합니다.");
            var before = (LavaEruptionGimmickState)input.State.Gimmicks.Get(id);
            if (end.CompletedControllerTurnCount < before.NextBoundaryCount) return null;
            if (end.CompletedControllerTurnCount > before.NextBoundaryCount) throw new InvalidOperationException("분출 예정 경계를 건너뛸 수 없습니다.");
            var spec = (LavaEruptionGimmickSpec)definition;
            if (end.Phase == StageGimmickBoundaryPhase.Warning && before.WarnedCenters.Count == 0) return Warn(input, spec, before, end);
            if (end.Phase != StageGimmickBoundaryPhase.Scheduled || before.WarnedCenters.Count == 0) return null;
            if (_rules == null) throw new InvalidOperationException("분출에는 이동 규칙 목록이 필요합니다.");
            return Erupt(input, spec, before, end);
        }

        internal static int HealthLoss(int maxHealth, LavaEruptionGimmickSpec spec) =>
            checked((int)((long)maxHealth * spec.MaximumHealthLossPercent / 100));

        internal static EffectOriginKey AttackOrigin(StageGimmickId id) =>
            new EffectOriginKey(EffectOwnerKind.StageGimmick, id.Value, (int)StageGimmickKey.LavaEruption, "lava-eruption");

        /// <summary>분출 십자가 걸칠 수 없는 칸의 조합이다. 운석과 달리 플랫폼 칸도 뺀다.</summary>
        internal const HazardCellBlockers Blockers = HazardCellBlockers.LivingStructures |
            HazardCellBlockers.VoluntaryBlockedTerrain | HazardCellBlockers.GimmickOccupancy | HazardCellBlockers.MovingPlatforms;

        internal static HashSet<CellCoord> BlockedCells(CombatCommandInput input) =>
            HazardCellRules.BlockedCells(Blockers, input.State.Structures, input.State.Environment,
                input.EnvironmentBindings, input.State.Gimmicks);

        internal static IReadOnlyList<CellCoord> Plan(int width, int height, HashSet<CellCoord> blocked, LavaEruptionGimmickSpec spec, ref uint random)
        {
            int wanted = checked(spec.MinimumCrossCount + EnvironmentRandom.Choose(ref random, checked(spec.MaximumCrossCount - spec.MinimumCrossCount + 1)));
            var candidates = new List<(CellCoord Center, IReadOnlyList<CellCoord> Cells)>();
            for (int y = 1; y < height - 1; y++)
            for (int x = 1; x < width - 1; x++)
            {
                var center = new CellCoord(x, y);
                var cells = LavaEruptionGimmickState.Cross(center);
                if (!Intersects(cells, blocked)) candidates.Add((center, cells));
            }
            if (candidates.Count < spec.MinimumCrossCount || (long)width * height / 5 < spec.MinimumCrossCount) return Array.Empty<CellCoord>();
            var selected = new List<(CellCoord Center, IReadOnlyList<CellCoord> Cells)>();
            var remaining = candidates.ToList();
            while (selected.Count < wanted && remaining.Count > 0)
            {
                var site = remaining[EnvironmentRandom.Choose(ref random, remaining.Count)];
                selected.Add(site);
                var cells = site.Cells.ToHashSet();
                // 같은 후보 모양을 선택·제거·최소 배치 탐색에서 다시 만들지 않는다.
                remaining.RemoveAll(c => Intersects(c.Cells, cells));
            }
            if (selected.Count < spec.MinimumCrossCount)
            {
                // 무작위 첫 선택만 잘못되어 가능한 최소 배치를 놓치지 않도록 유한 후보에서 찾는다.
                selected.Clear();
                if (!Fit(0, new HashSet<CellCoord>())) return Array.Empty<CellCoord>();
            }
            return selected.Select(c => c.Center).OrderBy(c => c.Y).ThenBy(c => c.X).ToArray();

            static bool Intersects(IReadOnlyList<CellCoord> cells, HashSet<CellCoord> occupied)
            {
                for (int i = 0; i < cells.Count; i++)
                    if (occupied.Contains(cells[i])) return true;
                return false;
            }

            bool Fit(int start, HashSet<CellCoord> occupied)
            {
                int needed = spec.MinimumCrossCount - selected.Count;
                if (needed == 0) return true;
                for (int i = start; i <= candidates.Count - needed; i++)
                {
                    var cells = candidates[i].Cells;
                    if (Intersects(cells, occupied)) continue;
                    selected.Add(candidates[i]);
                    occupied.UnionWith(cells);
                    if (Fit(i + 1, occupied)) return true;
                    occupied.ExceptWith(cells);
                    selected.RemoveAt(selected.Count - 1);
                }
                return false;
            }
        }

        private static CombatCommandTransition Warn(CombatCommandInput input, LavaEruptionGimmickSpec spec,
            LavaEruptionGimmickState before, StageGimmickBoundary end)
        {
            var progress = input.State.EnvironmentProgress;
            uint random = progress.RandomState;
            var centers = Plan(input.State.BoardWidth, input.State.BoardHeight, BlockedCells(input), spec, ref random);
            var final = new LavaEruptionGimmickState(before.Id, checked(end.CompletedControllerTurnCount +
                (centers.Count == 0 ? spec.CycleControllerTurns : spec.WarningLeadControllerTurns)), centers);
            var change = new CombatLavaEruptionEvent(centers.Count == 0 ? LavaEruptionGimmickStep.CycleSkipped : LavaEruptionGimmickStep.Warning,
                end, before, final, Array.Empty<CellCoord>(), progress.RandomState, random);
            return CombatTurnCalculator.Changed(input, input.Characters.ToDictionary(c => c.EntityId), input.State.With(
                gimmicks: input.State.Gimmicks.Replace(final), environmentProgress: new EnvironmentProgressFacts(progress.NextObjectEntryOrdinal,
                    progress.NextSourceId, random)), new CombatEvent[] { change });
        }

        internal static LavaEruptionTarget[] CaptureTargets(CombatCommandInput input, LavaEruptionGimmickState state, IReadOnlyCollection<CellCoord> cancelled)
        {
            var sites = state.WarnedCenters.Where(c => !cancelled.Contains(c)).Select(c => (Center: c, Cells: LavaEruptionGimmickState.Cross(c))).ToArray();
            var targets = new List<LavaEruptionTarget>();
            foreach (var character in input.Characters.Where(c => c.Area == CharacterRuntimeArea.Field && !c.Health.IsDead).OrderBy(c => c.EntityId))
            {
                foreach (var site in sites)
                {
                    bool touches = false;
                    for (int i = 0; i < character.OccupiedCells.Count; i++)
                        if (site.Cells.Contains(character.OccupiedCells[i])) { touches = true; break; }
                    if (!touches) continue;
                    targets.Add(new LavaEruptionTarget(character.EntityId, site.Center));
                    break;
                }
            }
            return targets.ToArray();
        }

        internal static IReadOnlyList<CellCoord> LandingCandidates(CombatCommandInput input, CharacterCombatFacts unit,
            CellCoord sourceCenter, int radius, IReadOnlyCollection<CellCoord> reservations)
        {
            if (UnitBehaviorRules.IsForcedMovementImmune(input, unit)) return Array.Empty<CellCoord>();
            var forbidden = LavaEruptionGimmickState.Cross(sourceCenter).ToHashSet();
            var ignored = new[] { unit.EntityId };
            var candidates = new List<CellCoord>();
            int minX = (int)Math.Max(0L, (long)sourceCenter.X - radius);
            int maxX = (int)Math.Min(input.State.BoardWidth - 1L, (long)sourceCenter.X + radius);
            int minY = (int)Math.Max(0L, (long)sourceCenter.Y - radius);
            int maxY = (int)Math.Min(input.State.BoardHeight - 1L, (long)sourceCenter.Y + radius);
            for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                var anchor = new CellCoord(x, y);
                var delta = anchor - unit.Anchor.Value;
                // 기존 단일 칸 진입 계약을 전체 점유 칸마다 확인한다. 다른 분출 십자는 금지하지 않는다.
                bool allowed = true;
                for (int i = 0; i < unit.OccupiedCells.Count; i++)
                {
                    var cell = unit.OccupiedCells[i] + delta;
                    if (Math.Abs((long)cell.X - sourceCenter.X) > radius || Math.Abs((long)cell.Y - sourceCenter.Y) > radius ||
                        forbidden.Contains(cell) || reservations.Contains(cell) || !MovementRouteValidator.CanOccupy(input, cell, ignored))
                    {
                        allowed = false;
                        break;
                    }
                }
                if (allowed) candidates.Add(anchor);
            }
            return candidates;
        }

        private CombatCommandTransition Erupt(CombatCommandInput input, LavaEruptionGimmickSpec spec, LavaEruptionGimmickState before, StageGimmickBoundary end)
        {
            var blocked = BlockedCells(input);
            var cancelled = before.WarnedCenters.Where(c => LavaEruptionGimmickState.Cross(c).Any(blocked.Contains)).ToArray();
            var targets = CaptureTargets(input, before, cancelled);
            var projection = MovementProjection.ForArrival(input.WithActor(EntityId.Empty), input.Characters.ToDictionary(c => c.EntityId),
                new List<CombatEvent>(), rules: _rules);
            projection.Events.Add(new CombatLavaEruptionActivationEvent(before.Id, end, cancelled, targets));
            var reserved = projection.GimmickReservations = new HashSet<CellCoord>();
            foreach (var target in targets)
            {
                var currentInput = projection.CurrentInput();
                var original = projection.Character(target.RecipientId);
                if (original.Health.IsDead || original.Area != CharacterRuntimeArea.Field) continue;
                var candidates = LandingCandidates(currentInput, original, target.SourceCenter, spec.LandingRadius, reserved);
                CellCoord? landing = null;
                uint randomBefore = currentInput.State.EnvironmentProgress.RandomState;
                uint random = randomBefore;
                int index = -1;
                if (candidates.Count > 0)
                {
                    index = EnvironmentRandom.Choose(ref random, candidates.Count);
                    projection.SetEnvironmentRandom(randomBefore, random);
                    landing = candidates[index];
                    var delta = landing.Value - original.Anchor.Value;
                    reserved.UnionWith(original.OccupiedCells.Select(c => c + delta));
                }
                ResolveTarget(projection, spec, before.Id, target, original, landing, candidates.Count, index,
                    candidates.Count > 1 ? randomBefore : null, candidates.Count > 1 ? random : null);
            }
            reserved.Clear();
            var final = new LavaEruptionGimmickState(before.Id, checked(end.CompletedControllerTurnCount +
                spec.CycleControllerTurns - spec.WarningLeadControllerTurns), Array.Empty<CellCoord>());
            projection.ReplaceGimmick(before, final);
            projection.Events.Add(new CombatLavaEruptionEvent(LavaEruptionGimmickStep.Resolved, end, before, final, cancelled));
            return CombatCommandComposition.Merge(input, new[] { projection.Complete() });
        }

        private void ResolveTarget(MovementProjection projection, LavaEruptionGimmickSpec spec, StageGimmickId id,
            LavaEruptionTarget target, CharacterCombatFacts original, CellCoord? landing, int choiceCount, int choiceIndex, uint? randomBefore, uint? randomAfter)
        {
            int eventIndex = projection.Events.Count;
            if (landing is CellCoord destination)
            {
                var departed = PositionTileModifierCalculator.Replace(original, PositionTileModifier.None);
                PositionTileModifierCalculator.RecordNormalization(projection.Events, original, departed, projection.Damage.HealthExecutions);
                projection.MergeCharacter(new CharacterStateChange(original, departed));
                var delta = destination - original.Anchor.Value;
                var moved = departed.WithPlacement(departed.Area, departed.ReserveSlotIndex, destination, departed.Rotation,
                    departed.OccupiedCells.Select(c => c + delta).ToArray());
                projection.RecordForcedMove(departed, moved);
                projection.ArrivalCells.Remove(original.EntityId);
                if (!projection.ResolveForcedTerrainEntry(original.EntityId, destination))
                {
                    projection.ReconcilePresence(new[] { original.Anchor.Value, destination });
                    foreach (var _ in MovementEnvironmentCalculator.ResolveEntrySteps(projection, destination, _rules, original.EntityId)) { }
                    var actual = projection.Character(original.EntityId);
                    if (!actual.Health.IsDead && actual.Anchor == destination &&
                        (!projection.ArrivalCells.TryGetValue(original.EntityId, out var settled) || settled != destination))
                        projection.ResolveForcedArrival(original.EntityId);
                }
            }
            var beforeLoss = projection.Character(original.EntityId);
            EnvironmentalHealthLoss loss = default;
            var final = beforeLoss;
            if (!beforeLoss.Health.IsDead && beforeLoss.Area == CharacterRuntimeArea.Field)
            {
                loss = EnvironmentalHealthLoss.Apply(beforeLoss, HealthLoss(beforeLoss.Health.MaxHealth, spec), projection.Events);
                final = loss.Final;
                if (!final.Health.IsDead)
                {
                    var granted = final.WithStatusEffects(AppliedStatusRules.Apply(final.StatusEffects,
                        new LavaEruptionAttackStatus(AttackOrigin(id), spec.AttackMultiplierPercent, spec.AttackWindowOwnTurns)));
                    // 동일한 값으로 갱신해도 이번 분출의 부여 근거는 남긴다.
                    projection.Events.Add(new CombatTraitStateEvent(final, granted, expectedStats: CombatEffectiveStatsCalculator.Snapshot(final),
                        finalStats: CombatEffectiveStatsCalculator.Snapshot(granted)));
                    final = granted;
                }
                final = WaterBucketApplication.DiscardAfterHealthLoss(projection.Input.ItemDefinitions, final, loss.ActualLoss, projection.Events);
                projection.MergeCharacter(new CharacterStateChange(beforeLoss, final));
            }
            var launch = new CombatLavaEruptionLaunchEvent(id, target.SourceCenter, original.EntityId, original.Anchor.Value, landing,
                final.Health.IsDead ? null : final.Anchor, beforeLoss.Health, final.Health, loss.ActualLoss,
                final.StatusEffects.Entries.OfType<LavaEruptionAttackStatus>().SingleOrDefault(), choiceCount, choiceIndex, randomBefore, randomAfter);
            projection.Events.Insert(eventIndex, launch);
            loss.Record(projection.Damage.HealthExecutions, launch);
        }

        public IEnumerator<HazardCellFact?> EnumerateForecast(CombatCommandInput input, StageGimmickSpec definition, StageGimmickId id, long lastBoundaryCount)
        {
            var state = (LavaEruptionGimmickState)input.State.Gimmicks.Get(id);
            var spec = (LavaEruptionGimmickSpec)definition;
            if (state.NextBoundaryCount <= input.State.Turn.CompletedControllerTurnCount)
                throw new InvalidOperationException("분출 예정 경계는 현재 종료 누계보다 뒤여야 합니다.");
            long next = state.NextBoundaryCount;
            if (state.WarnedCenters.Count != 0)
            {
                if (next > lastBoundaryCount) yield break;
                var impact = new EruptionImpact(spec);
                for (int i = 0; i < state.WarnedCenters.Count; i++)
                    foreach (var cell in LavaEruptionGimmickState.Cross(state.WarnedCenters[i]))
                        yield return new HazardCellFact(id, Key, next, cell,
                            CombatAssessmentGap.UnknownPosition | CombatAssessmentGap.UnsupportedEffect, site: i + 1, impact: impact);
                next = checked(next + spec.CycleControllerTurns - spec.WarningLeadControllerTurns);
            }
            for (; next <= lastBoundaryCount; next = checked(next + spec.CycleControllerTurns))
                yield return new HazardCellFact(id, Key, next, null, gaps: CombatAssessmentGap.FutureWarning);
        }

        private sealed class EruptionImpact : IHazardImpact
        {
            public object VerificationParameters => _spec.MaximumHealthLossPercent;

            private readonly LavaEruptionGimmickSpec _spec;
            internal EruptionImpact(LavaEruptionGimmickSpec spec)
            {
                _spec = spec;
            }
            public bool AppliesWhenPositionUnknown => true;
            // 착지·도착 효과로 최대 체력도 달라질 수 있으므로 손실과 이동 모두 불확실하다.
            public HazardImpactOutcome Evaluate(in HazardImpactContext context, CharacterCombatFacts actor) =>
                HazardImpactOutcome.Damage(HazardHealthLoss.Of(HealthLoss(actor.Health.MaxHealth, _spec)), false,
                    displaces: !UnitBehaviorRules.IsForcedMovementImmune(context.Input, actor));
        }
    }
}
