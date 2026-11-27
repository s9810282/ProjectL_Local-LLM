using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Movement;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks
{
    /// <summary>
    /// 토네이도 날림을 런타임 착지 규칙의 균등 분포로 평가한다(토네이도 착지 예보 설계 TL1~TL4, TL7, TL8).
    /// 착지 칸은 <see cref="TornadoCalculator.OccupiableCellSteps"/> 한 규칙에서 나온다(<see cref="HazardLandingMemo"/>의 기본 집합).
    /// 착지 뒤 손실은 같은 평가(<see cref="EvaluateFixed"/>)를 날림 무리 뒤 순서부터 착지 칸에서 이어 계산한다.
    /// 위험 칸만 하나씩 계산하고, 나머지 칸은 대표 칸 하나의 결과를 그 수만큼 센다.
    /// </summary>
    internal sealed partial class StageHazardForecast
    {
        private List<int> _relocationGroupEnds;
        private HashSet<CellCoord> _relocationCells;
        private bool _celllessRelocation;
        private HashSet<CellCoord> _landingTerrainCells;
        private HashSet<CellCoord> _landingPitCells;
        private Dictionary<int, CellCoord[]> _riskCellsAfter;

        /// <summary>이 예보에 날림 사실(칸이 공개된 접촉 또는 방향 미공개 접촉)이 있다. 없으면 착지 계산을 하지 않는다.</summary>
        internal bool HasRelocation => _relocationGroupEnds.Count > 0;

        // 생성자 끝에서 한 번 부른다. 날림 사실이 없으면 목록 하나만 만든다.
        private void IndexRelocations()
        {
            _relocationGroupEnds = new List<int>();
            _relocationCells = new HashSet<CellCoord>();
            for (int i = 0; i < Facts.Count; i++)
            {
                var fact = Facts[i];
                if (!(fact.Impact is IRelocatingHazardImpact)) continue;
                if (fact.Cell.HasValue) _relocationCells.Add(fact.Cell.Value);
                else _celllessRelocation = true;
                int end = _groupEnds[(fact.Id, fact.BoundaryCount)];
                if (!_relocationGroupEnds.Contains(end)) _relocationGroupEnds.Add(end);
            }
            if (_relocationGroupEnds.Count == 0) return;
            _relocationGroupEnds.Sort();
            _riskCellsAfter = new Dictionary<int, CellCoord[]>();
            _landingTerrainCells = new HashSet<CellCoord>();
            _landingPitCells = new HashSet<CellCoord>();
            if (_visibleTerrain != null)
                foreach (var tile in _visibleTerrain.State.Environment.Tiles)
                {
                    if (tile is not StaticTerrainFact terrain || !TurnEndTerrainOccupancy.IsEndTerrain(terrain, _visibleTerrain.EnvironmentBindings))
                        continue;
                    if (terrain.Kind == StaticTerrainKind.Quicksand)
                    {
                        _landingTerrainCells.Add(terrain.Cell);
                        _landingPitCells.Add(terrain.Cell);
                    }
                    else if (terrain.Kind == StaticTerrainKind.Fumarole) _landingTerrainCells.Add(terrain.Cell);
                }
            // 착지 칸의 도착 규칙·붕괴 칸은 결정마다 기억(HazardLandingMemo.ArrivalCells·CollapseCells)에서 읽는다.
            // 진영 캐시의 읽기 집합이 그 타일들을 비교하지 않아, 다시 쓰는 이 예보에 두면 낡을 수 있다.
        }

        private static bool IsTileLanding(CellCoord cell, HazardLandingMemo landings) =>
            landings.CollapseCells.Contains(cell) || landings.ArrivalCells.Contains(cell);

        // 착지 위험 칸 전부다: 예보 몫(판 순서) 다음에 이 결정의 도착 규칙·붕괴 칸 중 아직 없는 칸(판 순서).
        private static IEnumerable<CellCoord> LandingRiskCells(CellCoord[] risk, HazardLandingMemo landings)
        {
            foreach (var cell in risk) yield return cell;
            foreach (var cell in landings.TileLandingCells)
                if (Array.BinarySearch(risk, cell, CellRowMajor.Instance) < 0) yield return cell;
        }

        /// <summary>
        /// 이 평가가 날림을 만날 수 있는지 값싸게 본다(설계 TL8의 문): 방향 미공개 날림이 있거나, 경로의 첫 진입이 날림이거나, 종점 몸이 날림 칸에 닿는다.
        /// 거짓이면 이 평가에는 착지 계산이 없다.
        /// </summary>
        internal bool MayRelocate(CharacterCombatFacts unit, IReadOnlyList<CellCoord> path, CellCoord endpoint)
        {
            if (unit == null) throw new ArgumentNullException(nameof(unit));
            if (!HasRelocation || unit.Health.IsDead || unit.Area != CharacterRuntimeArea.Field || !unit.Anchor.HasValue) return false;
            if (_celllessRelocation) return true;
            if (path != null)
                for (int i = path.Count > 0 && path[0] == unit.Anchor ? 1 : 0; i < path.Count; i++)
                    if (TryGetEntry(unit, path[i], out int index)) return Facts[index].Impact is IRelocatingHazardImpact;
            return StandsOnRelocation(unit, endpoint);
        }

        /// <summary>이 칸 진입이 토네이도 날림이고 착지 분포로 평가할 수 있다(한 칸 유닛). 아니면 지금 규칙(위치 모름)이다.</summary>
        internal bool EntryRelocates(CharacterCombatFacts unit, CellCoord reachedCell)
        {
            if (unit == null) throw new ArgumentNullException(nameof(unit));
            if (unit.OccupiedCells.Count != 1 || !TryGetEntry(unit, reachedCell, out int index) ||
                !(Facts[index].Impact is IRelocatingHazardImpact)) return false;
            return Facts[index].Impact.Evaluate(new HazardImpactContext(_input, EndedSideAt(Facts[index].BoundaryCount)), unit).Relocates;
        }

        private bool StandsOnRelocation(CharacterCombatFacts unit, CellCoord standing)
        {
            var offset = standing - unit.Anchor.Value;
            foreach (var occupied in unit.OccupiedCells)
                if (_relocationCells.Contains(occupied + offset)) return true;
            return false;
        }

        private bool RelocationAfter(int startAfter)
        {
            foreach (int end in _relocationGroupEnds)
                if (end > startAfter) return true;
            return false;
        }

        // 이 시작 위치 뒤에 칸에 따라 손실이 달라질 수 있는 칸(예보 몫)이다: 뒤 사실이 있는 칸, 아직 정산 전인 첫 경계의 분기공·모래지옥.
        // 도착 규칙·붕괴 칸은 결정마다 기억에서 더한다(IsTileLanding).
        private CellCoord[] RiskCellsAfter(int startAfter)
        {
            if (_riskCellsAfter.TryGetValue(startAfter, out var cached)) return cached;
            var cells = new HashSet<CellCoord>();
            foreach (var pair in _cells)
                foreach (int index in pair.Value)
                    if (index > startAfter) { cells.Add(pair.Key); break; }
            if (startAfter < _nextSideFact) cells.UnionWith(_landingTerrainCells);
            var result = cells.OrderBy(c => c.Y).ThenBy(c => c.X).ToArray();
            _riskCellsAfter.Add(startAfter, result);
            return result;
        }

        /// <summary>
        /// 결정 하나의 기본 착지 집합을 한 칸씩 만든다(계획 TP-1). 결정마다 행위자 순서 앞에서 한 번 부른다.
        /// 날림 사실이 없거나 이미 만들었으면 아무것도 하지 않는다. 착지 칸의 이어 평가는 읽을 때 만든다(계획 TP-16, HazardLandingMemo.ProbeSteps).
        /// </summary>
        internal IEnumerable<int> PrepareBaseSteps(HazardLandingMemo landings)
        {
            if (landings == null) throw new ArgumentNullException(nameof(landings));
            if (!HasRelocation || landings.HasDecisionBase) yield break;
            landings.BeginPreparation();
            try
            {
                foreach (int step in landings.PrepareDecisionBaseSteps()) yield return step;
            }
            finally
            {
                landings.EndPreparation();
            }
        }

        private LandingKey OutcomeKey(CharacterCombatFacts unit, CombatCommandInput landingWorld, int startAfter, CellCoord cell,
            long cutoff, long possibleCutoff, bool worldUnresolved) =>
            new LandingKey(this, unit, landingWorld, startAfter, cell, cutoff, possibleCutoff,
                worldUnresolved && (_landingPitCells.Contains(cell) || RelocationAfter(startAfter)));

        // 착지 칸 하나에서 날림 무리 뒤부터 이어 평가한다. 기억에 있으면 그 값을 쓴다.
        // 평가를 돌려 보는 중이면 계산하지 않고 알린다: 그 결과는 따로 한 단계에서 만든다(계획 TP-16).
        private LandingOutcome Outcome(CharacterCombatFacts unit, CombatCommandInput landingWorld, int startAfter, CellCoord cell,
            long cutoff, long possibleCutoff, bool worldUnresolved, CombatCommandInput terrainWorld, HazardLandingMemo landings)
        {
            var key = OutcomeKey(unit, landingWorld, startAfter, cell, cutoff, possibleCutoff, worldUnresolved);
            if (landings.TryGetOutcome(key, out var found)) return found;
            // 날림 하나가 읽을 결과는 Relocate가 미리 한꺼번에 알린다. 여기는 그 목록에 없던 결과의 안전망이다.
            if (landings.IsProbing) landings.Miss(ComputeLater(key, unit, landingWorld, startAfter, cell, cutoff, possibleCutoff, terrainWorld, landings));
            landings.NoteComputed();
            return ComputeOutcome(key, unit, landingWorld, startAfter, cell, cutoff, possibleCutoff, terrainWorld, landings);
        }

        // 기억에 없는 착지 결과면 그것을 만드는 일을 목록에 더한다(목록은 처음 더할 때 만든다).
        private List<Action> AddMissing(List<Action> missing, CharacterCombatFacts unit, CombatCommandInput landingWorld, int startAfter,
            CellCoord cell, long cutoff, long possibleCutoff, bool worldUnresolved, CombatCommandInput terrainWorld, HazardLandingMemo landings)
        {
            var key = OutcomeKey(unit, landingWorld, startAfter, cell, cutoff, possibleCutoff, worldUnresolved);
            if (landings.TryGetOutcome(key, out _)) return missing;
            (missing ??= new List<Action>()).Add(ComputeLater(key, unit, landingWorld, startAfter, cell, cutoff, possibleCutoff, terrainWorld, landings));
            return missing;
        }

        // 돌려 보기가 따로 한 단계에서 부를 계산이다. 그사이 다른 계산이 같은 결과를 만들었으면 아무것도 하지 않는다.
        private Action ComputeLater(LandingKey key, CharacterCombatFacts unit, CombatCommandInput landingWorld, int startAfter, CellCoord cell,
            long cutoff, long possibleCutoff, CombatCommandInput terrainWorld, HazardLandingMemo landings) => () =>
        {
            if (!landings.TryGetOutcome(key, out _))
                ComputeOutcome(key, unit, landingWorld, startAfter, cell, cutoff, possibleCutoff, terrainWorld, landings);
        };

        // 날림 하나에서 칸마다 따로 보는 착지 칸이다(판 순서, 도착 규칙·붕괴 칸 포함). 선 칸은 착지 칸이 아니고, 원래 칸은 비어 있을 때만 착지 칸이다.
        private static List<CellCoord> RiskLandings(CellCoord[] risk, HazardLandingMemo landings, LandingBase landingBase, CellCoord standing,
            CellCoord origin, bool originFree)
        {
            var cells = new List<CellCoord>();
            foreach (var cell in LandingRiskCells(risk, landings))
                if (cell != standing && (landingBase.Contains(cell) || originFree && cell == origin)) cells.Add(cell);
            return cells;
        }

        private LandingOutcome ComputeOutcome(LandingKey key, CharacterCombatFacts unit, CombatCommandInput landingWorld, int startAfter,
            CellCoord cell, long cutoff, long possibleCutoff, CombatCommandInput terrainWorld, HazardLandingMemo landings)
        {
            CombatCommandInput candidate = null;
            CombatCommandInput QuicksandWorld() => candidate ??= TurnEndTerrainForecast.PlaceCandidate(terrainWorld, unit, cell);
            var exposure = EvaluateFixed(unit, cell, cutoff, possibleCutoff, CombatAssessmentGap.None, null, terrainWorld,
                QuicksandWorld, unitMovedByAction: false, key.WorldUnresolved, out long death, out long possibleDeath,
                captureOccupants: false, landings, landingWorld, startAfter);
            var outcome = new LandingOutcome(exposure, death, possibleDeath);
            landings.AddOutcome(key, outcome);
            return outcome;
        }

        // 착지 칸 중 위험 칸이 아닌 첫 칸이다(판 순서). 그런 칸들은 같은 결과라 이 한 칸으로 센다.
        private bool TryRepresentative(LandingBase landingBase, int startAfter, CellCoord standing, CellCoord origin, bool originFree,
            HazardLandingMemo landings, out CellCoord cell)
        {
            var risk = RiskCellsAfter(startAfter);
            bool Safe(CellCoord candidate) => candidate != standing && Array.BinarySearch(risk, candidate, CellRowMajor.Instance) < 0 &&
                !IsTileLanding(candidate, landings);
            if (landingBase.TryFindFirst(Safe, out cell)) return true;
            cell = origin;
            return originFree && Safe(origin);
        }

        /// <summary>
        /// 날림 하나의 결과다. 날림 전 분기마다 착지 분포를 합친다: 확정 = 최소, 가능 = 최대, 점수 = 날림 전 분기의 최악 위에 착지 기대값(설계 TL4).
        /// 방향 미공개 날림은 날리지 않는 갈래도 함께 본다(날림 여부를 모른다). 착지할 칸이 없으면 런타임처럼 날리지 않는다.
        /// </summary>
        private HazardExposure Relocate(CharacterCombatFacts actor, CellCoord standing, int throwIndex, List<ImpactBranch> branches,
            List<ImpactBranch> endedAtCutoff, int health, CombatAssessmentGap gaps, List<HazardCellFact> evidence,
            long cutoff, long possibleCutoff, long possibleDeath, bool laterOpportunity, bool additionalBindBefore,
            FirstPlacementForecast firstPlacementBefore, FirstPlacementForecast blastOccupancyBefore,
            CombatCommandInput terrainWorld, bool worldUnresolved, HazardLandingMemo landings, CombatCommandInput landingWorld,
            out long deathEnd, out long possibleDeathEnd)
        {
            var fact = Facts[throwIndex];
            int startAfter = _groupEnds[(fact.Id, fact.BoundaryCount)];
            bool conditional = !fact.Cell.HasValue;
            var landingBase = landings.BaseOf(landingWorld);
            var world = landingWorld ?? landings.DecisionInput;
            var origin = actor.Anchor.Value;
            bool originFree = origin != standing && !landingBase.Contains(origin) &&
                MovementRouteValidator.CanOccupy(world, origin, new[] { actor.EntityId });
            int count = landingBase.Count - (landingBase.Contains(standing) ? 1 : 0) + (originFree ? 1 : 0);
            var risk = RiskCellsAfter(startAfter);
            bool hasRepresentative = TryRepresentative(landingBase, startAfter, standing, origin, originFree, landings, out var representative);
            // 날리지 않는 갈래(착지할 칸이 없거나 방향 미공개), 칸마다 보는 착지 칸, 나머지 칸을 대표하는 한 칸이다. 날리기 전 갈래와 상관없다.
            bool stays = count == 0 || conditional;
            var riskLandings = count > 0 ? RiskLandings(risk, landings, landingBase, standing, origin, originFree) : new List<CellCoord>();
            int safe = count - riskLandings.Count;
            bool groupsSafe = count > 0 && safe > 0 && hasRepresentative;

            // 돌려 보는 중이면(계획 TP-16) 이 날림이 읽을 착지 결과 중 빠진 것을 한꺼번에 알린다. 첫 빠진 칸에서 멈추면 칸마다 다시 돌려야 한다.
            if (landings.IsProbing)
            {
                List<Action> missing = null;
                foreach (var branch in branches)
                {
                    if (branch.Unit.Health.IsDead) continue;
                    if (stays)
                        missing = AddMissing(missing, branch.Unit, landingWorld, startAfter, standing, cutoff, possibleCutoff, worldUnresolved, terrainWorld, landings);
                    foreach (var cell in riskLandings)
                        if (!IsTileLanding(cell, landings))
                            missing = AddMissing(missing, branch.Unit, landingWorld, startAfter, cell, cutoff, possibleCutoff, worldUnresolved, terrainWorld, landings);
                    if (groupsSafe)
                        missing = AddMissing(missing, branch.Unit, landingWorld, startAfter, representative, cutoff, possibleCutoff, worldUnresolved, terrainWorld, landings);
                }
                if (missing != null) landings.Miss(missing);
            }

            var total = new LandingTotal(health);
            total.PossibleDeathEnd = possibleDeath;
            total.AdditionalBind = additionalBindBefore;
            total.Gaps = gaps | CombatAssessmentGap.RandomOutcome;
            var seen = new HashSet<(StageGimmickId, long, CellCoord?, int)>();
            foreach (var known in evidence) seen.Add((known.Id, known.BoundaryCount, known.Cell, known.Site));

            // 플레이어의 첫 기회 전에 날리면 그때의 자리는 착지 분포다(설계 TL5·TL6). 그 뒤에 날리면 첫 배치는 날리기 전 그대로다.
            bool beforeFirstPlacement = throwIndex < _nextSideFact;
            var placements = beforeFirstPlacement ? new PlacementBuilder() : null;
            // 분포를 정확히 아는 것은 날리기 전 갈래가 하나이고 날림이 확정일 때뿐이다. 아니면 모든 결과를 담되 불완전으로 둔다(점수는 최악).
            if (placements != null && (endedAtCutoff != null || conditional || branches.Count != 1)) placements.Complete = false;

            if (endedAtCutoff != null)
                foreach (var ended in endedAtCutoff)
                    total.AddFixed(ended.Loss, ended.Bind, ended.Unit.Health.IsDead, long.MinValue, lostStrike: true);
            foreach (var branch in branches)
            {
                if (branch.Unit.Health.IsDead)
                {
                    total.AddFixed(branch.Loss, 0, true, long.MinValue, lostStrike: true);
                    placements?.Placements.Add(new FirstPlacementForecast.Placement(null, 1, 1));
                    continue;
                }
                var sum = new LandingTotal(branch.Unit.Health.CurrentHealth);
                sum.PossibleDeathEnd = long.MaxValue;
                HazardLoss scoredSum = default;
                if (stays)
                {
                    // 날리지 않는 갈래: 선 칸에서 날림 무리 뒤부터 이어 평가한다.
                    var stay = Outcome(branch.Unit, landingWorld, startAfter, standing, cutoff, possibleCutoff, worldUnresolved, terrainWorld, landings);
                    sum.AddOutcome(stay, branch.Bind, evidence, seen);
                    placements?.AddOutcome(stay, branch.Unit, standing, 1, 1);
                }
                HazardLoss stayScored = sum.Scored;
                if (count > 0)
                {
                    var landing = new LandingTotal(branch.Unit.Health.CurrentHealth);
                    landing.PossibleDeathEnd = long.MaxValue;
                    // 착지 묶음이 정렬해 가져가므로 갈래마다 따로 만든다(riskLandings 순서를 지킨다).
                    var excluded = placements == null ? null : new List<CellCoord>(riskLandings.Count);
                    foreach (var cell in riskLandings)
                    {
                        excluded?.Add(cell);
                        int hp = branch.Unit.Health.CurrentHealth;
                        if (landings.CollapseCells.Contains(cell))
                        {
                            // 무너질 약한 지반에 떨어지면 명령 끝에 추락한다.
                            landing.AddFixed(hp, 0, true, GimmickOrder(startAfter), lostStrike: true);
                            scoredSum = scoredSum.Plus(HazardLoss.Of(hp));
                            landing.PossibleDeathEnd = Math.Min(landing.PossibleDeathEnd, GimmickOrder(startAfter));
                            placements?.Placements.Add(new FirstPlacementForecast.Placement(null, 1, count));
                            continue;
                        }
                        if (landings.ArrivalCells.Contains(cell))
                        {
                            // 도착 규칙은 평가하지 않는다: 현재 체력이 상한이고 확정 손실은 없다.
                            landing.AddBounded(hp, branch.Bind);
                            scoredSum = scoredSum.Plus(HazardLoss.Of(hp));
                            landing.Gaps |= CombatAssessmentGap.UnsupportedEffect;
                            landing.PossibleDeathEnd = Math.Min(landing.PossibleDeathEnd, GimmickOrder(startAfter));
                            placements?.AddUnknown(branch.Unit, cell, 1, count);
                            continue;
                        }
                        var outcome = Outcome(branch.Unit, landingWorld, startAfter, cell, cutoff, possibleCutoff, worldUnresolved, terrainWorld, landings);
                        landing.AddOutcome(outcome, branch.Bind, evidence, seen);
                        scoredSum = scoredSum.Plus(outcome.Exposure.ScoredHpLoss);
                        placements?.AddOutcome(outcome, branch.Unit, cell, 1, count);
                    }
                    if (groupsSafe)
                    {
                        var outcome = Outcome(branch.Unit, landingWorld, startAfter, representative, cutoff, possibleCutoff, worldUnresolved,
                            terrainWorld, landings);
                        landing.AddOutcome(outcome, branch.Bind, evidence, seen);
                        scoredSum = scoredSum.Plus(outcome.Exposure.ScoredHpLoss.Times(safe));
                        placements?.AddGroup(outcome, branch.Unit, landingBase, standing, originFree ? origin : (CellCoord?)null,
                            excluded, safe, count, landings);
                    }
                    var expected = scoredSum.DividedBy(count);
                    landing.Scored = expected;
                    sum.Merge(landing);
                    sum.Scored = conditional ? HazardLoss.Max(stayScored, expected) : expected;
                }
                total.AddBranch(branch.Loss, sum);
            }

            deathEnd = total.DeathEnd;
            possibleDeathEnd = total.PossibleDeathEnd;
            int knownLoss = Math.Min(total.Known, health);
            int possibleLoss = Math.Min(Math.Max(total.Possible, knownLoss), health);
            var scoredLoss = HazardLoss.Max(total.Scored.AtMost(health), HazardLoss.Of(knownLoss));
            if (scoredLoss.CompareTo(HazardLoss.Of(possibleLoss)) > 0) scoredLoss = HazardLoss.Of(possibleLoss);
            var firstPlacement = placements?.Build() ?? firstPlacementBefore;
            // 날린 유닛의 다음 자기 차례 자리는 모른다: 첫 기회 전에 날리면 착지 분포가(위치가 바뀜), 그 뒤에 날리면 이 값이 다음 턴 공격을 막는다(TL5).
            bool lostStrike = !laterOpportunity || total.LostStrike || !beforeFirstPlacement;
            return new HazardExposure(knownLoss, possibleLoss, total.BindLow, total.BindHigh, total.Gaps, evidence.AsReadOnly(),
                laterOpportunity && total.AdditionalBind, firstPlacement, knownLoss == health && deathEnd == long.MaxValue, null,
                lostStrike, beforeFirstPlacement ? default : blastOccupancyBefore, scoredLoss);
        }

        // 날림 하나의 첫 배치 분포를 모은다: 명시 배치(위험 칸·사망·모래지옥 출구)와 착지 묶음(나머지 칸).
        private sealed class PlacementBuilder
        {
            internal readonly List<FirstPlacementForecast.Placement> Placements = new List<FirstPlacementForecast.Placement>();
            internal readonly List<LandingGroup> Groups = new List<LandingGroup>();
            internal bool Complete = true;

            // 칸 하나의 이어 평가 결과를 무게 numerator/denominator로 더한다. 그 결과에 첫 배치 분포가 있으면(모래지옥·다시 날림) 그 분포를 줄여 넣는다.
            internal void AddOutcome(LandingOutcome outcome, CharacterCombatFacts before, CellCoord cell, BigInteger numerator, BigInteger denominator)
            {
                var exposure = outcome.Exposure;
                var nested = exposure.FirstPlacement;
                if (nested.Placements != null || nested.Groups != null)
                {
                    if (nested.Placements != null)
                        foreach (var placement in nested.Placements)
                            Placements.Add(new FirstPlacementForecast.Placement(placement.Actor, placement.Numerator * numerator,
                                placement.Denominator * denominator, placement.World));
                    if (nested.Groups != null)
                        foreach (var group in nested.Groups) Groups.Add(group.Scaled(numerator, denominator));
                    Complete &= nested.Complete;
                    return;
                }
                if (outcome.DeathEnd != long.MaxValue)
                {
                    Placements.Add(new FirstPlacementForecast.Placement(null, numerator, denominator));
                    return;
                }
                if (exposure.Survivor != null)
                {
                    Placements.Add(new FirstPlacementForecast.Placement(CombatMovementCalculator.MoveTo(exposure.Survivor, cell), numerator, denominator));
                    return;
                }
                AddUnknown(before, cell, numerator, denominator);
            }

            // 결과가 하나로 정해지지 않은 칸이다: 날리기 전 사실로 그 칸에 세우고 분포를 불완전으로 둔다.
            internal void AddUnknown(CharacterCombatFacts before, CellCoord cell, BigInteger numerator, BigInteger denominator)
            {
                Complete = false;
                Placements.Add(new FirstPlacementForecast.Placement(CombatMovementCalculator.MoveTo(before, cell), numerator, denominator));
            }

            // 위험 없는 칸 묶음이다. 대표 칸의 결과가 생존 하나면 그 사실로, 사망이면 사망 배치로, 아니면 날리기 전 사실로 불완전하게 둔다.
            internal void AddGroup(LandingOutcome representative, CharacterCombatFacts before, LandingBase landingBase, CellCoord standing,
                CellCoord? origin, List<CellCoord> excluded, int safe, int count, HazardLandingMemo landings)
            {
                var exposure = representative.Exposure;
                var nested = exposure.FirstPlacement;
                bool plain = nested.Placements == null && nested.Groups == null;
                if (plain && representative.DeathEnd != long.MaxValue)
                {
                    Placements.Add(new FirstPlacementForecast.Placement(null, safe, count));
                    return;
                }
                if (!plain || exposure.Survivor == null) Complete = false;
                excluded.Sort(CellRowMajor.Instance);
                Groups.Add(new LandingGroup(plain && exposure.Survivor != null ? exposure.Survivor : before, landingBase, standing, origin,
                    excluded.ToArray(), safe, 1, count, landings));
            }

            internal FirstPlacementForecast Build() => new FirstPlacementForecast(true, false, !Complete, true, false, null,
                Placements.AsReadOnly(), Complete, Groups.Count == 0 ? null : Groups.AsReadOnly());
        }

        // 날림 하나에서 여러 결과를 합치는 누적이다. 확정은 최소, 가능은 최대, 점수는 갈래 사이 최대다.
        private sealed class LandingTotal
        {
            private readonly int _health;
            private bool _any;
            private bool _allDead = true;
            private long _latestDeath = long.MinValue;
            private bool _lostAll = true;
            internal int Known = int.MaxValue;
            internal int Possible;
            internal HazardLoss Scored;
            internal int BindLowValue = int.MaxValue;
            internal int BindHigh;
            internal long PossibleDeathEnd = long.MaxValue;
            internal CombatAssessmentGap Gaps;
            internal bool AdditionalBind;

            internal LandingTotal(int health) => _health = health;

            internal int BindLow => BindLowValue == int.MaxValue ? 0 : BindLowValue;
            internal long DeathEnd => _any && _allDead && _latestDeath != long.MinValue ? _latestDeath : long.MaxValue;
            internal bool LostStrike => _any && _lostAll;

            internal void AddFixed(int loss, int bind, bool dead, long deathOrder, bool lostStrike)
            {
                _any = true;
                Known = Math.Min(Known, loss);
                Possible = Math.Max(Possible, loss);
                Scored = HazardLoss.Max(Scored, HazardLoss.Of(loss));
                BindLowValue = Math.Min(BindLowValue, dead ? 0 : bind);
                BindHigh = Math.Max(BindHigh, dead ? 0 : bind);
                if (dead) _latestDeath = Math.Max(_latestDeath, deathOrder);
                else _allDead = false;
                _lostAll &= lostStrike;
            }

            internal void AddBounded(int bound, int bind)
            {
                _any = true;
                Known = 0;
                Possible = Math.Max(Possible, bound);
                Scored = HazardLoss.Max(Scored, HazardLoss.Of(bound));
                BindLowValue = Math.Min(BindLowValue, bind);
                BindHigh = Math.Max(BindHigh, bind);
                _allDead = false;
                _lostAll = false;
            }

            internal void AddOutcome(LandingOutcome outcome, int bindBefore, List<HazardCellFact> evidence,
                HashSet<(StageGimmickId, long, CellCoord?, int)> seen)
            {
                var e = outcome.Exposure;
                bool dead = outcome.DeathEnd != long.MaxValue;
                _any = true;
                Known = Math.Min(Known, e.KnownHpLoss);
                Possible = Math.Max(Possible, e.PossibleHpLoss);
                Scored = HazardLoss.Max(Scored, e.ScoredHpLoss);
                BindLowValue = Math.Min(BindLowValue, dead ? 0 : Math.Max(bindBefore, e.BindEndCount));
                BindHigh = Math.Max(BindHigh, Math.Max(bindBefore, e.PossibleBindEndCount));
                if (dead) _latestDeath = Math.Max(_latestDeath, outcome.DeathEnd);
                else _allDead = false;
                _lostAll &= e.NextStrikeUnavailable;
                PossibleDeathEnd = Math.Min(PossibleDeathEnd, outcome.PossibleDeathEnd);
                Gaps |= e.Gaps;
                AdditionalBind |= e.AdditionalBindAtNextOpportunity;
                foreach (var fact in e.Evidence)
                    if (seen.Add((fact.Id, fact.BoundaryCount, fact.Cell, fact.Site))) evidence.Add(fact);
            }

            // 같은 분기 안의 다른 결과 묶음을 합친다(날리지 않는 갈래 + 착지 분포). 점수는 부르는 쪽이 정한다.
            internal void Merge(LandingTotal other)
            {
                if (!other._any) return;
                _any = true;
                Known = Math.Min(Known, other.Known);
                Possible = Math.Max(Possible, other.Possible);
                BindLowValue = Math.Min(BindLowValue, other.BindLowValue);
                BindHigh = Math.Max(BindHigh, other.BindHigh);
                _allDead &= other._allDead;
                _latestDeath = Math.Max(_latestDeath, other._latestDeath);
                _lostAll &= other._lostAll;
                PossibleDeathEnd = Math.Min(PossibleDeathEnd, other.PossibleDeathEnd);
                Gaps |= other.Gaps;
                AdditionalBind |= other.AdditionalBind;
            }

            // 날림 전 분기 하나(그 분기의 날림 전 손실 + 그 뒤 결과)를 더한다.
            internal void AddBranch(int lossBefore, LandingTotal after)
            {
                if (!after._any) return;
                _any = true;
                Known = Math.Min(Known, Math.Min(_health, lossBefore + after.Known));
                Possible = Math.Max(Possible, Math.Min(_health, lossBefore + after.Possible));
                Scored = HazardLoss.Max(Scored, HazardLoss.Of(lossBefore).Plus(after.Scored));
                BindLowValue = Math.Min(BindLowValue, after.BindLowValue);
                BindHigh = Math.Max(BindHigh, after.BindHigh);
                _allDead &= after._allDead;
                _latestDeath = Math.Max(_latestDeath, after._latestDeath);
                _lostAll &= after._lostAll;
                PossibleDeathEnd = Math.Min(PossibleDeathEnd, after.PossibleDeathEnd);
                Gaps |= after.Gaps;
                AdditionalBind |= after.AdditionalBind;
            }
        }

    }
}
