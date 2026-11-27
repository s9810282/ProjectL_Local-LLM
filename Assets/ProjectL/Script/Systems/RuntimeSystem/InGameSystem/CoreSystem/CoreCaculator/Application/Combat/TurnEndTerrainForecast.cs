using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Movement;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Traits.Rules;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    internal readonly struct FirstPlacementForecast
    {
        // 같은 칸에서도 회복 체력이나 교환 상대가 다를 수 있어 경로별 첫 배치를 보존한다.
        internal readonly struct Placement
        {
            internal readonly CharacterCombatFacts Actor;
            internal readonly BigInteger Numerator;
            internal readonly BigInteger Denominator;
            internal readonly CombatCommandInput World;
            internal Placement(CharacterCombatFacts actor, BigInteger numerator, BigInteger denominator, CombatCommandInput world = null)
            {
                Actor = actor;
                Numerator = numerator;
                Denominator = denominator;
                World = world;
            }
        }

        internal IReadOnlyList<Placement> Placements { get; }
        internal bool Complete { get; }
        internal static FirstPlacementForecast Terminal { get; } = new(false, false, false, false, false, null,
            Array.AsReadOnly(new[] { new Placement(null, 1, 1) }), true);
        internal bool CanRelocate { get; }
        internal bool CanExchange { get; }
        internal bool PositionUncertain { get; }
        internal bool HasRandomChoice { get; }
        internal bool HasHiddenGeometry { get; }
        internal bool AffectsPosition => PositionUncertain || CanRelocate || CanExchange;
        /// <summary>평가한 몸체에서 모래지옥이 발동할 때의 첫 배치다. 착지 반응 뒤의 위치는 별도로 정산한다.</summary>
        internal CellCoord? VisibleLanding { get; }

        /// <summary>
        /// 토네이도 착지 묶음이다(토네이도 착지 예보 설계 TL6): 같은 유닛 사실이 칸마다 같은 무게로 서는 칸 집합. 없으면 null이다.
        /// 무게는 <see cref="Placements"/>와 합쳐 1이 된다(<see cref="Complete"/>일 때).
        /// </summary>
        internal IReadOnlyList<StageGimmicks.LandingGroup> Groups { get; }

        internal FirstPlacementForecast(bool canRelocate, bool canExchange, bool uncertain, bool hasRandomChoice,
            bool hasHiddenGeometry, CellCoord? landing, IReadOnlyList<Placement> placements = null, bool complete = false,
            IReadOnlyList<StageGimmicks.LandingGroup> groups = null)
        {
            CanRelocate = canRelocate;
            CanExchange = canExchange;
            PositionUncertain = uncertain;
            HasRandomChoice = hasRandomChoice;
            HasHiddenGeometry = hasHiddenGeometry;
            VisibleLanding = landing;
            Placements = placements;
            Complete = complete;
            Groups = groups;
        }
    }

    internal static class TurnEndTerrainForecast
    {
        internal static bool CanStillAct(CharacterCombatFacts unit) =>
            unit.Owner == Owner.Enemy && UnitActionUseRules.CanStartAttack(unit.ActionUse);

        // 자폭 판정은 적 AI 자폭 위치 평가와 같은 규칙이다(쓸 수 없는 자폭은 Core 사망 특성 평가도 터뜨리지 않는다).
        internal static bool MayExplodeOnDeath(CombatCommandState state, CharacterCombatFacts unit)
        {
            if (SelfDestructTraitRule.IsArmed(unit)) return true;
            return state.ThornBombs.Bombs.Any(b => b.TargetId == unit.EntityId);
        }

        internal static MovementEnvironmentFacts ObserveEnvironment(CombatCommandInput input)
        {
            if (input.State.Phase == CombatFlowPhase.Finished || !TurnEndTerrainOccupancy.HasTerrain(input, Owner.Enemy))
                return null;
            return input.State.Environment.VisibleTo(Owner.Enemy);
        }

        internal static CombatCommandInput Observe(CombatCommandInput input)
        {
            var visible = ObserveEnvironment(input);
            return visible == null ? null : input.WithWorld(input.State.With(environment: visible), input.Characters, input.Main,
                input.SoulCounts, input.Souls, input.EnvironmentBindings);
        }

        internal static CombatCommandInput PlaceCandidate(CombatCommandInput world, CharacterCombatFacts actor, CellCoord endpoint)
        {
            if (world == null || !TurnEndTerrainOccupancy.IsEligible(actor)) return world;
            var positioned = actor.Anchor == endpoint ? actor : QuicksandSettlement.Translate(actor, endpoint - actor.Anchor.Value);
            if (world.Characters.Any(c => ReferenceEquals(c, positioned))) return world;
            var characters = world.Characters.Select(c => c.EntityId == actor.EntityId ? positioned : c).ToArray();
            return world.WithWorld(world.State, characters, world.Main, world.SoulCounts, world.Souls, world.EnvironmentBindings);
        }

        internal static (int Min, int Max, CombatAssessmentGap Gaps) Fumarole(CombatCommandInput world, CharacterCombatFacts actor,
            IReadOnlyList<CellCoord> cells, StaticTerrainFact selected, bool placementUnknown, ISet<int> possibleCosts = null)
        {
            var tiles = world.State.Environment.Tiles.OfType<StaticTerrainFact>();
            var vents = placementUnknown
                ? tiles.Where(t => EnvironmentTerrainRules.IsTerrain(t, world.EnvironmentBindings, StaticTerrainKind.Fumarole))
                : selected == null ? Array.Empty<StaticTerrainFact>() : new[] { selected };
            int min = int.MaxValue, max = 0;
            var gaps = CombatAssessmentGap.None;
            foreach (var vent in vents)
            {
                // 이번 경계에서 한 번만 뽑는다. 다음 진영의 행동 뒤에 같은 분기공을 다시 밟는지는 미정이다.
                gaps |= CombatAssessmentGap.FuturePlayerChoice;
                var rolls = vent.EndOccupancy.FumaroleRolls;
                int low = int.MaxValue, high = 0;
                foreach (var roll in rolls)
                {
                    int cost = (int)Math.Min(actor.Health.CurrentHealth, roll.HpCost(actor.Health.MaxHealth));
                    possibleCosts?.Add(cost);
                    low = Math.Min(low, cost);
                    high = Math.Max(high, cost);
                }
                if (low != high) gaps |= CombatAssessmentGap.RandomOutcome;
                min = Math.Min(min, low);
                max = Math.Max(max, high);
            }
            if (gaps == CombatAssessmentGap.None) return default;
            if (placementUnknown)
            {
                gaps |= CombatAssessmentGap.UnknownPosition;
                possibleCosts?.Add(0);
            }
            // 다른 몸체 칸의 더 낮은 원본 ID를 배제할 수 없으면 비용도 아직 모른다.
            if (cells.Count > 1 && selected?.Id > 1 && cells.Any(cell => !tiles.Any(t => t.Cell == cell)))
            {
                possibleCosts?.Add(0);
                possibleCosts?.Add(actor.Health.CurrentHealth);
                return (0, actor.Health.CurrentHealth, gaps | CombatAssessmentGap.HiddenEnvironment);
            }
            return (placementUnknown ? 0 : min, max, gaps);
        }

        internal static FirstPlacementForecast Quicksand(CombatCommandInput world, EntityId actorId, CellCoord endpoint,
            IReadOnlyList<CharacterCombatFacts> beforeVents, bool unresolved, bool unknownStart, bool captureOccupants,
            bool stationaryActor = false)
        {
            // 모래지옥에 서 있지 않은 보유자의 첫 위치는 분기공 정산 직후 이미 정해져 있다.
            bool topologyKnown = stationaryActor || HasKnownExitTopology(world);
            bool hidden = !topologyKnown;
            bool hasOtherPit = !stationaryActor && (hidden || world.State.Environment.Tiles.OfType<StaticTerrainFact>().Count(t =>
                EnvironmentTerrainRules.IsTerrain(t, world.EnvironmentBindings, StaticTerrainKind.Quicksand)) > 1);
            bool complete = !unresolved && !hidden && beforeVents.Count == 1;
            bool uncertain = unresolved || hidden;
            bool relocate = false, exchange = false, random = false;
            CellCoord? first = null;
            var placements = new List<FirstPlacementForecast.Placement>();
            int remainingBranches = 16;
            int remainingBlastBranches = 16;
            List<(CharacterCombatFacts Unit, StaticTerrainFact Vent)> survivingVictims = null;

            foreach (var initial in beforeVents)
            {
                if (beforeVents.Count > 1 && !Explore()) break;
                if (initial.Health.IsDead)
                {
                    Record(null, 1, 1);
                    continue;
                }
                var board = PlaceCandidate(world, initial, endpoint);
                var entries = TurnEndTerrainOccupancy.Capture(board);
                // 점유를 바꾸지 않는 분기공 추첨은 출구 탐색 예산을 쓰지 않는다. 자폭 수신자 HP만 첫 배치에서 펼친다.
                survivingVictims = captureOccupants ? entries.Where(e => e.Unit.EntityId != actorId && e.Terrain.Fumarole != null &&
                    (ReconstructionTraitRule.CanTrigger(e.Unit) || e.Terrain.Fumarole.EndOccupancy.FumaroleRolls.All(r =>
                        r.HpCost(e.Unit.Health.MaxHealth) < e.Unit.Health.CurrentHealth)))
                    .Select(e => (e.Unit, e.Terrain.Fumarole)).ToList() : null;
                // 고정된 위치에서 밟고 있는 분기공도 없으면 다른 유닛의 행동 가능 여부는 첫 배치의 추첨을 바꾸지 않는다.
                bool otherAction = (!stationaryActor || entries.Any(e => e.Terrain.Fumarole != null)) &&
                    entries.Any(e => e.Unit.EntityId != actorId && CanStillAct(e.Unit));
                var body = board.Characters.First(c => c.EntityId == actorId).OccupiedCells;
                bool overlap = entries.Any(e => e.Unit.EntityId != actorId && e.Unit.OccupiedCells.Intersect(body).Any());
                complete &= !otherAction && !overlap;
                uncertain |= otherAction || overlap || CanStillAct(initial);
                SettleVents(board, entries, 0, 1, 1);
            }
            return new FirstPlacementForecast(relocate, exchange, hasOtherPit && (uncertain || hidden), random, hidden,
                uncertain || hidden || !(relocate || exchange) ? null : first, placements.AsReadOnly(), complete);

            void SettleVents(CombatCommandInput board,
                (CharacterCombatFacts Unit, (StaticTerrainFact Fumarole, StaticTerrainFact Quicksand) Terrain)[] entries,
                int start, BigInteger numerator, BigInteger denominator)
            {
                for (int i = start; i < entries.Length; i++)
                {
                    var (unit, contact) = entries[i];
                    var vent = contact.Fumarole;
                    if (vent == null) continue;
                    var rolls = vent.EndOccupancy.FumaroleRolls;
                    var costs = rolls.GroupBy(r => (Cost: (int)Math.Min(unit.Health.CurrentHealth, r.HpCost(unit.Health.MaxHealth)),
                        Shield: unit.EntityId == actorId ? r.ShieldGain(unit.Health.MaxHealth) : 0)).ToArray();
                    // 다른 유닛의 체력이 출구의 점유를 바꾸지 않으면 추첨을 펼칠 필요가 없다.
                    if (unit.EntityId != actorId && (costs.All(c => c.Key.Cost < unit.Health.CurrentHealth) ||
                        ReconstructionTraitRule.CanTrigger(unit))) continue;
                    random |= costs.Length > 1;
                    foreach (var group in costs)
                    {
                        if (costs.Length > 1 && !Explore()) break;
                        var after = EnvironmentalHealthLoss.Project(unit, group.Key.Cost, out _, out _);
                        if (!after.Health.IsDead && group.Key.Shield > 0)
                            after = FumaroleSettlement.GrantShield(after, checked((int)group.Key.Shield));
                        var n = costs.Length == 1 ? numerator : numerator * group.Count();
                        var d = costs.Length == 1 ? denominator : denominator * rolls.Count;
                        var objective = board.State.Objective;
                        if (after.Health.IsDead && (unit.EntityId == actorId || BattleOutcomeCalculator.Resolve(
                            unit.OwnershipRole == CharacterOwnershipRole.Main, objective.TargetEntityId == unit.EntityId,
                            objective.Kind).IsStageEnded))
                            Record(null, n, d);
                        else if (after.Health.IsDead && MayExplodeOnDeath(board.State, unit))
                        {
                            // 분기공 사망 폭발은 다음 정산 전에 다른 몸체나 목표를 없앨 수 있다.
                            complete = false;
                            uncertain = true;
                        }
                        else
                        {
                            var units = board.Characters.Select(c => c.EntityId == unit.EntityId ? after : c).ToArray();
                            SettleVents(board.WithWorld(board.State, units, board.Main, board.SoulCounts, board.Souls,
                                board.EnvironmentBindings), entries, i + 1, n, d);
                        }
                    }
                    return;
                }
                if (stationaryActor)
                {
                    if (!unknownStart) Record(board.Characters.First(c => c.EntityId == actorId), numerator, denominator, board);
                    return;
                }
                SettlePits(board, entries, 0, new HashSet<EntityId>(), numerator, denominator);
            }

            void SettlePits(CombatCommandInput board,
                (CharacterCombatFacts Unit, (StaticTerrainFact Fumarole, StaticTerrainFact Quicksand) Terrain)[] entries,
                int start, HashSet<EntityId> transported, BigInteger numerator, BigInteger denominator)
            {
                for (int i = start; i < entries.Length; i++)
                {
                    var (original, contact) = entries[i];
                    if (contact.Quicksand == null || transported.Contains(original.EntityId)) continue;
                    var unit = board.Characters.First(c => c.EntityId == original.EntityId);
                    var exits = QuicksandSettlement.LegalExits(board, unit, contact.Quicksand, transported);
                    if (exits.Count == 0) continue;
                    random |= exits.Count > 1;
                    foreach (var (exit, partner) in exits)
                    {
                        if (exits.Count > 1 && !Explore()) break;
                        var delta = exit.Cell - contact.Quicksand.Cell;
                        var mover = FirstPlacement(unit, delta);
                        var other = partner == null ? null : FirstPlacement(partner, CellCoord.Zero - delta);
                        // 정적 지형이 모두 보여도 숨은 위치 보정은 다칸 몸체의 배치를 막을 수 있다.
                        if (mover.OccupiedCells.Count > 1 || other?.OccupiedCells.Count > 1)
                        {
                            complete = false;
                            hidden = true;
                        }
                        var d = denominator * exits.Count;
                        if (unit.EntityId == actorId || partner?.EntityId == actorId)
                        {
                            relocate |= partner == null;
                            exchange |= partner != null;
                            var occupied = captureOccupants ? PlaceCandidate(board, mover, mover.Anchor.Value) : null;
                            if (occupied != null && other != null)
                                occupied = PlaceCandidate(occupied, other, other.Anchor.Value);
                            Record(unit.EntityId == actorId ? mover : other, numerator, d, occupied);
                            continue;
                        }
                        uncertain = true;
                        if (UnresolvedArrival(board, mover) || other != null && UnresolvedArrival(board, other))
                        {
                            complete = false;
                            continue;
                        }
                        var moved = PlaceAfterArrival(board, mover);
                        var used = new HashSet<EntityId>(transported) { unit.EntityId };
                        if (other != null)
                        {
                            moved = PlaceAfterArrival(moved, other);
                            used.Add(other.EntityId);
                        }
                        SettlePits(moved, entries, i + 1, used, numerator, d);
                    }
                    return;
                }
                // 출구를 모르는 것만으로 출발지에 남는다고 단정하지 않는다.
                if (!unknownStart && topologyKnown) Record(board.Characters.First(c => c.EntityId == actorId), numerator, denominator,
                    captureOccupants ? board : null);
            }

            CombatCommandInput PlaceAfterArrival(CombatCommandInput board, CharacterCombatFacts unit)
            {
                // 행위자의 첫 배치보다 먼저 착지를 끝낸 수신자에게는 목적지의 위치 보정도 적용된다.
                if (captureOccupants && unit.OccupiedCells.Count == 1)
                    unit = PositionTileModifierCalculator.Replace(unit,
                        PositionTileModifierCalculator.ResolveAt(unit.OccupiedCells[0], board.State.Environment));
                return PlaceCandidate(board, unit, unit.Anchor.Value);
            }

            void Record(CharacterCombatFacts placed, BigInteger n, BigInteger d, CombatCommandInput occupied = null)
            {
                if (occupied != null && survivingVictims.Count > 0)
                {
                    var area = new List<CellCoord>(8);
                    CombatHazardAreas.SurroundingCells(placed.Anchor.Value, occupied.State.BoardWidth, occupied.State.BoardHeight, area);
                    RecordVictimHealth(placed, occupied, area, 0, n, d);
                }
                else placements.Add(new FirstPlacementForecast.Placement(placed, n, d, occupied));
                if (placed == null) { uncertain = true; return; }
                if (first.HasValue && first != placed.Anchor) uncertain = true;
                first ??= placed.Anchor;
            }

            void RecordVictimHealth(CharacterCombatFacts placed, CombatCommandInput board, List<CellCoord> area, int start, BigInteger n, BigInteger d)
            {
                for (int i = start; i < survivingVictims.Count; i++)
                {
                    var (before, vent) = survivingVictims[i];
                    var victim = board.Characters.First(c => c.EntityId == before.EntityId);
                    if (!victim.OccupiedCells.Any(area.Contains)) continue;
                    var rolls = vent.EndOccupancy.FumaroleRolls;
                    var hp = rolls.GroupBy(r =>
                    {
                        int cost = (int)Math.Min(before.Health.CurrentHealth, r.HpCost(before.Health.MaxHealth));
                        var final = EnvironmentalHealthLoss.Project(before, cost, out _, out _);
                        return Math.Min(final.Health.CurrentHealth, victim.Health.MaxHealth);
                    }).ToArray();
                    if (hp.Length > 1 && remainingBlastBranches < hp.Length)
                    {
                        placements.Add(new FirstPlacementForecast.Placement(placed, n, d));
                        return;
                    }
                    if (hp.Length > 1) remainingBlastBranches -= hp.Length;
                    foreach (var group in hp)
                    {
                        var after = victim.WithHealth(new Contracts.Snapshots.HealthStateSnapshot(group.Key, victim.Health.MaxHealth));
                        var units = board.Characters.Select(c => c.EntityId == victim.EntityId ? after : c).ToArray();
                        var next = board.WithWorld(board.State, units, board.Main, board.SoulCounts, board.Souls, board.EnvironmentBindings);
                        if (hp.Length == 1) board = next;
                        else RecordVictimHealth(placed, next, area, i + 1, n * group.Count(), d * rolls.Count);
                    }
                    if (hp.Length > 1) return;
                }
                placements.Add(new FirstPlacementForecast.Placement(placed, n, d, board));
            }

            bool Explore()
            {
                if (remainingBranches > 0) { remainingBranches--; return true; }
                complete = false;
                uncertain = true;
                return false;
            }
        }

        private static CharacterCombatFacts FirstPlacement(CharacterCombatFacts unit, CellCoord delta) =>
            QuicksandSettlement.Translate(PositionTileModifierCalculator.Replace(unit, PositionTileModifier.None), delta);

        private static bool UnresolvedArrival(CombatCommandInput board, CharacterCombatFacts unit) =>
            StageGimmicks.StageGimmickComposition.HasEntryRules(board.Battle) ||
            board.State.Environment.Tiles.Any(t => t.Active && unit.OccupiedCells.Contains(t.Cell) &&
                (t.TriggersArrivalRule || t.IsMine || t is TornadoSourceFact || t is StaticTerrainFact { Kind: StaticTerrainKind.WeakGround }));

        private static bool HasKnownExitTopology(CombatCommandInput world)
        {
            var known = new HashSet<CellCoord>(world.State.Environment.Tiles.OfType<StaticTerrainFact>().Select(t => t.Cell));
            if (known.Count == (long)world.State.BoardWidth * world.State.BoardHeight) return true;
            // 지형은 드러나지 않아도 살아 있는 구조물이나 확정 기믹에 막힌 칸은 출구가 될 수 없다.
            // 다른 유닛이 점유한 칸은 교환 출구일 수 있으므로 유닛의 점유만 제외해서 검사한다.
            var unitIds = world.Characters.Select(c => c.EntityId).ToArray();
            for (int y = 0; y < world.State.BoardHeight; y++)
                for (int x = 0; x < world.State.BoardWidth; x++)
                {
                    var cell = new CellCoord(x, y);
                    if (!known.Contains(cell) && MovementRouteValidator.CanOccupy(world, cell, unitIds)) return false;
                }
            return true;
        }
    }
}
