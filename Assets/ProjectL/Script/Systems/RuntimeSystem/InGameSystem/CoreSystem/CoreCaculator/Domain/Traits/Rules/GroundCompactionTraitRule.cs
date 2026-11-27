using System.Linq;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Traits.Definitions;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Traits.Rules
{
    internal sealed class GroundCompactionTraitRule : ICombatTraitRule
    {
        public TraitKey Key => TraitKey.GroundCompaction;
        internal static IReadOnlyList<TraitTrailFact> SourcesAt(CellCoord cell, MovementEnvironmentFacts environment)
            => environment.Tiles.OfType<TraitTrailFact>().Where(t => t.Active && t.Key == TraitKey.GroundCompaction &&
                t.Cell == cell && t.MovementRangeBonus > 0).OrderBy(t => t.Id).ToArray();

        internal static int MovementBonus(IEnumerable<int> bonuses) => bonuses.DefaultIfEmpty(0).Max();

        internal static int MovementBonusAt(CellCoord cell, MovementEnvironmentFacts environment) =>
            MovementBonus(SourcesAt(cell, environment).Select(t => t.MovementRangeBonus));

        internal TraitTrailFact Create(GroundCompactionTraitDefinition definition, EffectOriginKey origin, Owner side, CellCoord cell,
            long id, long turnSequence) => new(id, cell, origin, side, definition.MovementRangeBonus, 0, 0,
                definition.OpposingTurnEndsToExpire, true, new[] { Owner.Player, Owner.Enemy }, turnSequence);
    }
}
