using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Movement;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    internal static class TurnEndTerrainOccupancy
    {
        internal static bool IsEligible(CharacterCombatFacts unit) =>
            unit.Area == CharacterRuntimeArea.Field && !unit.Health.IsDead;

        /// <summary>경계에 처음 닿은 몸체와 종류별 진입 지형을 개체 ID 순으로 한 번만 포착한다.</summary>
        internal static (CharacterCombatFacts Unit, (StaticTerrainFact Fumarole, StaticTerrainFact Quicksand) Terrain)[] Capture(
            CombatCommandInput input) =>
            input.Characters.Where(IsEligible).OrderBy(unit => unit.EntityId)
                .Select(unit => (unit, Find(input.State.Environment, input.EnvironmentBindings, unit.OccupiedCells))).ToArray();

        internal static bool HasTerrain(CombatCommandInput input, Owner? observer = null) =>
            input.State.Environment.Tiles.Any(tile => tile is StaticTerrainFact terrain &&
                (!observer.HasValue || terrain.KnownTo.Contains(observer.Value)) && IsEndTerrain(terrain, input.EnvironmentBindings));

        internal static bool IsEndTerrain(StaticTerrainFact terrain, EnvironmentSemanticBindings bindings) =>
            terrain.IsTurnEndPlacement() &&
            EnvironmentTerrainRules.IsTerrain(terrain, bindings, terrain.Kind);

        internal static bool IsTurnEnd(CombatEvent occurrence) =>
            occurrence is CombatTurnEvent { Kind: CombatEventKind.PlayerTurnEnded or CombatEventKind.EnemyPhaseEnded };

        internal static bool MatchesEndCommand(CombatCommandTransition transition, CombatTurnEvent end)
        {
            var input = transition.Input;
            bool matches = end.Kind == CombatEventKind.PlayerTurnEnded
                ? input.Kind == CombatCommandKind.EndPlayerTurn && input.ProcessingKind == CombatProcessingKind.Command
                : end.Kind == CombatEventKind.EnemyPhaseEnded &&
                    input.Kind == CombatCommandKind.CompleteEnemyTurn && input.ProcessingKind == CombatProcessingKind.Advance;
            return transition.Accepted && matches && end.Expected.SameValues(input.State.Turn) &&
                end.Final.CompletedControllerTurnCount == transition.FinalState.Turn.CompletedControllerTurnCount;
        }

        /// <summary>주어진 환경의 점유 셀에서 종류별로 ID가 가장 작은 활성 지형을 선택합니다.</summary>
        internal static (StaticTerrainFact Fumarole, StaticTerrainFact Quicksand) Find(
            MovementEnvironmentFacts environment, EnvironmentSemanticBindings bindings, IReadOnlyList<CellCoord> occupiedCells)
        {
            StaticTerrainFact fumarole = null;
            StaticTerrainFact quicksand = null;
            foreach (var tile in environment.Tiles)
            {
                if (tile is not StaticTerrainFact terrain || !IsEndTerrain(terrain, bindings) || !occupiedCells.Contains(terrain.Cell))
                    continue;

                switch (terrain.Kind)
                {
                    case StaticTerrainKind.Fumarole when fumarole == null || terrain.Id < fumarole.Id:
                        fumarole = terrain;
                        break;
                    case StaticTerrainKind.Quicksand when quicksand == null || terrain.Id < quicksand.Id:
                        quicksand = terrain;
                        break;
                }
            }
            return (fumarole, quicksand);
        }
    }
}
