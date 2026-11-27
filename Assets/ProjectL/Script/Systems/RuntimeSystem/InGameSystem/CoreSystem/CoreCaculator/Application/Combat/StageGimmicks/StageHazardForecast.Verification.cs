using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks
{
    internal sealed partial class StageHazardForecast
    {
        // 읽기 집합과 독립적으로 결과를 검사한다. 양쪽 예보에 같은 최신 행위자를 질의한다.
        internal IEnumerable<int> VerifySteps(StageHazardForecast fresh)
        {
            Check("bounds", (_width, _height, _firstBoundary, LastBoundaryCount, _objectiveKind),
                (fresh._width, fresh._height, fresh._firstBoundary, fresh.LastBoundaryCount, fresh._objectiveKind));
            CheckUnit("main", _main, fresh._main);
            CheckUnit("objective", _objectiveTarget, fresh._objectiveTarget);
            Check("facts.Count", Facts.Count, fresh.Facts.Count);
            Check("designationUnknownAt", _designationUnknownAt, fresh._designationUnknownAt);
            if (!ReferenceEquals(_designation, fresh._designation))
            {
                foreach (var from in BoardCells())
                {
                    foreach (var to in BoardCells())
                    {
                        bool a = _designation?.CanDesignate(from, to) ?? true;
                        bool b = fresh._designation?.CanDesignate(from, to) ?? true;
                        if (a != b) Check($"designation[{from},{to}]", a, b);
                    }
                    yield return 0;
                }
            }
            for (int i = 0; i < Facts.Count; i++)
            {
                var a = Facts[i];
                var b = fresh.Facts[i];
                string field = $"facts[{i}]";
                Check(field, (a.Id, a.Key, a.Site, a.Cell, a.BoundaryCount, a.Gaps, a.Impact?.AppliesWhenPositionUnknown),
                    (b.Id, b.Key, b.Site, b.Cell, b.BoundaryCount, b.Gaps, b.Impact?.AppliesWhenPositionUnknown));
                if (a.Impact != null)
                {
                    Check(field + ".impact.type", a.Impact.GetType(), b.Impact.GetType());
                    Check(field + ".impact.parameters", a.Impact.VerificationParameters, b.Impact.VerificationParameters);
                    var before = new HazardImpactContext(_input, EndedSideAt(a.BoundaryCount));
                    var after = new HazardImpactContext(fresh._input, fresh.EndedSideAt(b.BoundaryCount));
                    foreach (var actor in fresh._input.Characters.Where(TurnEndTerrainOccupancy.IsEligible))
                    {
                        var left = a.Impact.Evaluate(before, actor);
                        var right = b.Impact.Evaluate(after, actor);
                        Check(field + ".impact", (left.Applies, left.Displaces, left.Relocates, left.Loss.Kind, left.Loss.Amount,
                                left.LossCanBeKnown, left.PermitsReconstruction, left.SurvivorBind?.Origin, left.SurvivorBind?.RemainingAffectedSideTurnEnds, left.SurvivorBind?.Key),
                            (right.Applies, right.Displaces, right.Relocates, right.Loss.Kind, right.Loss.Amount,
                                right.LossCanBeKnown, right.PermitsReconstruction, right.SurvivorBind?.Origin, right.SurvivorBind?.RemainingAffectedSideTurnEnds, right.SurvivorBind?.Key));
                    }
                }
                yield return 0;
            }

            Check("terrain", _visibleTerrain != null, fresh._visibleTerrain != null);
            if (_visibleTerrain == null && Facts.Count == 0) yield break;
            // 두 예보가 같은 결정 입력의 착지 칸을 쓰도록 기억 하나를 나눠 쓴다(토네이도 착지 예보 설계 TL8). 열쇠에 예보가 들어 있어 결과는 섞이지 않는다.
            var landings = HasRelocation || fresh.HasRelocation ? new HazardLandingMemo(fresh._input, counting: false) : null;
            foreach (var actor in fresh._input.Characters.Where(TurnEndTerrainOccupancy.IsEligible))
            {
                bool blast = EnemySelfDestructPosition.IsHolder(actor);
                foreach (var cell in BoardCells())
                {
                    var delta = cell - actor.Anchor.Value;
                    if (actor.OccupiedCells.Any(c => !fresh._input.State.IsInside(c + delta))) continue;
                    string field = $"exposure[{actor.EntityId},{cell}]";
                    Check(field + ".entry", EntryGaps(actor, cell), fresh.EntryGaps(actor, cell));
                    var path = new[] { cell };
                    CheckExposure(field, Evaluate(actor, path, cell, landings: landings), fresh.Evaluate(actor, path, cell, landings: landings));
                    if (blast && _visibleTerrain != null)
                    {
                        CheckExposure(field + ".projected", Evaluate(actor, path, cell, projectedWorld: fresh._input, captureOccupants: true, landings: landings),
                            fresh.Evaluate(actor, path, cell, projectedWorld: fresh._input, captureOccupants: true, landings: landings));
                    }
                    yield return 0;
                }
            }
        }

        private static void CheckExposure(string field, HazardExposure left, HazardExposure right)
        {
            Check(field, (left.KnownHpLoss, left.PossibleHpLoss, left.BindEndCount, left.PossibleBindEndCount,
                    left.Gaps, left.NextStrikeUnavailable, left.SurvivesLethalLoss, left.AdditionalBindAtNextOpportunity),
                (right.KnownHpLoss, right.PossibleHpLoss, right.BindEndCount, right.PossibleBindEndCount,
                    right.Gaps, right.NextStrikeUnavailable, right.SurvivesLethalLoss, right.AdditionalBindAtNextOpportunity));
            Check(field + ".scored", left.ScoredHpLoss, right.ScoredHpLoss);
            CheckUnit(field, left.Survivor, right.Survivor);
            Check(field + ".evidence.Count", left.Evidence.Count, right.Evidence.Count);
            for (int i = 0; i < left.Evidence.Count; i++)
            {
                var a = left.Evidence[i];
                var b = right.Evidence[i];
                Check(field + ".evidence", (a.Id, a.Key, a.BoundaryCount, a.Cell, a.Site, a.Gaps),
                    (b.Id, b.Key, b.BoundaryCount, b.Cell, b.Site, b.Gaps));
            }
            CheckPlacements(field + ".firstPlacement", left.FirstPlacement, right.FirstPlacement);
            CheckPlacements(field + ".blast", left.BlastOccupancy, right.BlastOccupancy);
        }

        private IEnumerable<CellCoord> BoardCells()
        {
            for (int y = 0; y < _height; y++)
            for (int x = 0; x < _width; x++)
                yield return new CellCoord(x, y);
        }

        private static void CheckPlacements(string field, FirstPlacementForecast a, FirstPlacementForecast b)
        {
            Check(field, (a.Complete, a.CanRelocate, a.CanExchange, a.PositionUncertain, a.HasRandomChoice,
                    a.HasHiddenGeometry, a.VisibleLanding, a.Placements?.Count),
                (b.Complete, b.CanRelocate, b.CanExchange, b.PositionUncertain, b.HasRandomChoice,
                    b.HasHiddenGeometry, b.VisibleLanding, b.Placements?.Count));
            // 착지 묶음(토네이도 착지 예보 설계 TL6): 무게·칸 수·유닛·칸 집합을 비교한다.
            Check(field + ".groups", a.Groups?.Count, b.Groups?.Count);
            for (int i = 0; a.Groups != null && i < a.Groups.Count; i++)
            {
                var left = a.Groups[i];
                var right = b.Groups[i];
                string item = $"{field}.groups[{i}]";
                CheckUnit(item, left.Unit, right.Unit);
                Check(item, (left.Count, left.Numerator, left.Denominator, left.Standing, left.Origin),
                    (right.Count, right.Numerator, right.Denominator, right.Standing, right.Origin));
                if (!left.Cells().SequenceEqual(right.Cells())) Check(item + ".cells", "differs", "");
            }
            if (a.Placements == null) return;
            for (int i = 0; i < a.Placements.Count; i++)
            {
                var left = a.Placements[i];
                var right = b.Placements[i];
                string item = $"{field}[{i}]";
                CheckUnit(item, left.Actor, right.Actor);
                Check(item, (left.Numerator, left.Denominator, left.World != null),
                    (right.Numerator, right.Denominator, right.World != null));
                if (left.World == null) continue;
                Check(item + ".characters", left.World.Characters.Count, right.World.Characters.Count);
                for (int j = 0; j < left.World.Characters.Count; j++)
                    CheckUnit(item, left.World.Characters[j], right.World.Characters[j]);
                if (!left.World.State.SameGameplayValues(right.World.State))
                    FailDifference(item + ".state", left.World.State, right.World.State);
            }
        }

        private static void CheckUnit(string field, CharacterCombatFacts a, CharacterCombatFacts b)
        {
            if (EnemyReadSetValues.SameCharacter(a, b)) return;
            FailDifference(field + ".unit", a, b);
        }

        // 값 동등성 계약이 실패한 경우에만 불변 스냅샷에서 차이가 난 필드와 양쪽 값을 찾는다.
        private static void FailDifference(string field, object cached, object fresh)
        {
            var visited = new HashSet<(object, object)>();
            string difference = FindDifference(field, cached, fresh, visited);
            throw new InvalidOperationException($"StageHazardForecast.{difference ?? field}");
        }

        private static string FindDifference(string field, object a, object b, HashSet<(object, object)> visited)
        {
            if (Equals(a, b)) return null;
            if (a == null || b == null || a.GetType() != b.GetType() || a is string ||
                a.GetType().IsPrimitive || a.GetType().IsEnum)
                return $"{field}: {a ?? "<missing>"} != {b ?? "<missing>"}";
            if (!a.GetType().IsValueType && !visited.Add((a, b))) return null;
            if (a is Array left && b is Array right)
            {
                if (left.Length != right.Length) return $"{field}.Length: {left.Length} != {right.Length}";
                for (int i = 0; i < left.Length; i++)
                {
                    var diff = FindDifference($"{field}[{i}]", left.GetValue(i), right.GetValue(i), visited);
                    if (diff != null) return diff;
                }
                return null;
            }
            for (var type = a.GetType(); type != null; type = type.BaseType)
            {
                foreach (var member in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    var diff = FindDifference($"{field}.{member.Name}", member.GetValue(a), member.GetValue(b), visited);
                    if (diff != null) return diff;
                }
            }
            return null;
        }

        private static void Check<T>(string field, T cached, T fresh)
        {
            if (EqualityComparer<T>.Default.Equals(cached, fresh)) return;
            if ($"{cached}" == $"{fresh}") FailDifference(field, cached, fresh);
            throw new InvalidOperationException($"StageHazardForecast.{field}: {cached} != {fresh}");
        }
    }
}
