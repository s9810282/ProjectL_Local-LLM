using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Movement;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    /// <summary>지형 분쇄의 중심, 화염, 착지 기하를 현재 보드 사실에서 읽는다.</summary>
    internal static class TerrainShatterGeometry
    {
        internal static CellCoord? SelectCenter(CombatCommandState state, IReadOnlyList<CharacterCombatFacts> characters,
            EnvironmentSemanticBindings bindings, TailBossPatternSpec spec)
        {
            var playerCells = characters.Where(c => c.Owner == Owner.Player && IsLivingField(c))
                .SelectMany(c => c.OccupiedCells).ToHashSet();
            var landingCells = new HashSet<CellCoord>();
            for (int y = 0; y < state.BoardHeight; y++)
                for (int x = 0; x < state.BoardWidth; x++)
                {
                    var cell = new CellCoord(x, y);
                    if (IsLanding(CellEnvironmentQuery.Read(state, characters, bindings, cell)))
                        landingCells.Add(cell);
                }

            CellCoord? best = null;
            long bestScore = -1;
            for (int y = state.BoardHeight - 1; y >= 0; y--)
                for (int x = 0; x < state.BoardWidth; x++)
                {
                    var cell = new CellCoord(x, y);
                    if (!IsCenterEligible(state, characters, bindings, spec, cell) ||
                        !Ring(state, cell, 2).Any(landingCells.Contains))
                        continue;

                    long score = (playerCells.Contains(cell) ? spec.CenterScore : 0L) +
                        (long)spec.SurroundingScore * FireCells(state, cell).Count(playerCells.Contains);
                    if (score > bestScore)
                    {
                        best = cell;
                        bestScore = score;
                    }
                }
            return best;
        }

        internal static bool IsCenterEligible(CombatCommandState state, IReadOnlyList<CharacterCombatFacts> characters,
            EnvironmentSemanticBindings bindings, TailBossPatternSpec spec, CellCoord center)
        {
            if (!state.IsInside(center) || spec.ForbiddenCenterRows.Contains(center.Y))
                return false;

            var cell = CellEnvironmentQuery.Read(state, characters, bindings, center);
            return !IsSolid(cell) && !cell.CharacterIds.Contains(state.TailBossPattern.BossId) &&
                !EnvironmentTerrainRules.HasTerrain(state.Environment, bindings, center, StaticTerrainKind.Cliff) &&
                !state.Environment.Tiles.OfType<MovingPlatformFact>().Any(p => p.Active && p.Occupies(center));
        }

        internal static IReadOnlyList<CellCoord> FireCells(CombatCommandState state, CellCoord center) =>
            Ring(state, center, 1).ToArray();

        internal static CharacterCombatFacts CenterOccupant(IReadOnlyList<CharacterCombatFacts> characters, CellCoord center) =>
            characters.SingleOrDefault(c => IsLivingField(c) && c.OccupiedCells.Contains(center));

        internal static IReadOnlyList<CharacterCombatFacts> DamageRecipients(IReadOnlyList<CharacterCombatFacts> characters,
            EntityId bossId, CharacterCombatFacts center, IReadOnlyList<CellCoord> fire, bool friendlyFire) =>
            characters.Where(c => c.EntityId != bossId && IsLivingField(c) && (friendlyFire || c.Owner == Owner.Player) &&
                (c == center || c.OccupiedCells.Any(fire.Contains))).OrderByDescending(c => c == center)
                .ThenBy(c => c.EntityId).ToArray();

        internal static IReadOnlyList<CellCoord> LandingCells(CombatCommandState state,
            IReadOnlyList<CharacterCombatFacts> characters, EnvironmentSemanticBindings bindings, CellCoord center,
            CharacterCombatFacts occupant = null)
        {
            var footprint = occupant?.OccupiedCells ?? new[] { center };
            return Ring(state, center, 2).Where(cell => footprint.All(origin =>
            {
                var destination = origin + (cell - center);
                return state.IsInside(destination) && destination != center &&
                    IsLanding(CellEnvironmentQuery.Read(state, characters, bindings, destination));
            })).ToArray();
        }

        private static bool IsLivingField(CharacterCombatFacts character) =>
            character.Area == CharacterRuntimeArea.Field && !character.Health.IsDead;

        private static bool IsSolid(CellEnvironmentSnapshot cell) =>
            cell.IsWallOccupied || cell.IsGimmickBlocked || cell.IsTailOccupied || cell.BlockingStructureIds.Count != 0;

        private static bool IsLanding(CellEnvironmentSnapshot cell) =>
            !IsSolid(cell) && cell.TerrainSourceIds.Count == 0 && cell.CharacterIds.Count == 0;

        private static IEnumerable<CellCoord> Ring(CombatCommandState state, CellCoord center, int radius)
        {
            for (int y = -radius; y <= radius; y++)
                for (int x = -radius; x <= radius; x++)
                {
                    var cell = center + new CellCoord(x, y);
                    if (Math.Max(Math.Abs(x), Math.Abs(y)) == radius && state.IsInside(cell))
                        yield return cell;
                }
        }
    }
}
