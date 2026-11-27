using System;
using System.Linq;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;

namespace ProjectL.Tests.Core
{
    public sealed class TailBossBodyAdmissionTests
    {
        private static readonly CellCoord Anchor = new(3, 5);
        private static readonly EntityId BossId = new(12);
        private static readonly UnitBehaviorSpec Fixed = new(false, false, true, true);
        private static readonly TailBossPatternSpec Pattern = new(10, 5, 8, 6, 2, new[] { 80 },
            Array.Empty<int>(), false, 4, 1);

        private static CellCoord[] Square(CellCoord origin) =>
            (from y in Enumerable.Range(0, 3) from x in Enumerable.Range(0, 3)
             select origin + new CellCoord(x, y)).ToArray();

        private static UnitSpec Body(UnitBehaviorSpec behavior, CellCoord[] cells) =>
            new(EntityKey.Unit_CactusCannon, UnitRole.Regular, 3, 3, cells, 1000, MoveMethod.LiftAndPlace,
                0, CategoryKey.Boss, 0, 0, 1, Array.Empty<TraitSpec>(), UnitOwnerEligibility.EnemyOnly, behavior: behavior);

        [TestCase(true, false, true, true)]
        [TestCase(false, true, true, true)]
        [TestCase(false, false, false, true)]
        [TestCase(false, false, true, false)]
        public void ProfileRejectsIncompleteFixedCapabilities(bool move, bool attack, bool forced, bool debuff)
        {
            Assert.Catch<ArgumentException>(() => new CombatAttackProfile(
                Body(new UnitBehaviorSpec(move, attack, forced, debuff), Square(CellCoord.Zero)), UnitSpecTestFactory.DefaultMethod()));
        }

        [Test]
        public void ProfileRequiresAllNineDistinctLocalCells()
        {
            var cells = Square(CellCoord.Zero);
            cells[8] = cells[0];
            Assert.Catch<ArgumentException>(() => new CombatAttackProfile(Body(Fixed, cells), UnitSpecTestFactory.DefaultMethod()));
        }

        private static CombatCommandInput Battle(bool bound, StageGimmickSpec[] gimmicks = null)
        {
            var input = CombatCommandTestData.Input();
            var character = CombatCommandTestData.Character(BossId.Value, EntityKey.Unit_CactusCannon, Anchor, Owner.Enemy);
            var boss = CombatCommandTestData.With(character, category: CategorySnapshot.CreateStateless(CategoryKey.Boss))
                .WithPlacement(CharacterRuntimeArea.Field, null, Anchor, Rotation4.R90, Square(Anchor));
            var unit = Body(Fixed, Square(CellCoord.Zero));
            var profiles = input.Profiles.Append(new CombatAttackProfile(unit, UnitSpecTestFactory.DefaultMethod())).ToArray();
            var characters = input.Characters.Append(boss).ToArray();
            var battle = new CombatBattleFacts(8, 42, 2, 2, Array.Empty<CharacterInstanceId>(), 0,
                gimmicks: gimmicks, tailBossPatternSpec: bound ? Pattern : null);
            var state = new CombatCommandState(8, 8, input.State.Phase, input.State.Structures, input.State.Turn,
                objective: BattleObjective.DesignatedBoss(BossId), tailBossPattern: bound ? new TailBossPatternState(BossId) : null);
            return new CombatCommandInput(input.Number, input.Kind, input.ActorId, input.Aim, state, characters, profiles,
                input.Main, input.Owned, input.SoulCounts, input.Souls, input.Artifacts, battle: battle,
                battleInstanceId: 1, expectedBattleInstanceId: 1, expectedControllerTurnSequence: 1);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void OrdinaryAttackAdmitsOnlyBoundBody(bool bound)
        {
            var result = CombatCommandCalculator.Calculate(Battle(bound), Array.Empty<IMovementTileRule>());
            Assert.That(result.Accepted, Is.EqualTo(bound), result.Reason);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void OrdinaryEnemyActsWhileBodyStaysStationary(bool utility)
        {
            var input = EnemyControllerPhaseTests.Input(Battle(true), CombatControllerPhase.Enemy);
            var rules = Array.Empty<IMovementTileRule>();
            var result = utility ? CombatCommandCalculator.AdvanceUtility(input, rules) : CombatCommandCalculator.Advance(input, rules);
            Assert.That(result.Accepted, Is.True, result.Reason);
            var characters = CombatCommandComposition.Project(result).Characters;
            Assert.That(characters.Any(c => c.Owner == Owner.Enemy && c.EntityId != BossId &&
                c.ActionUse != UnitActionUse.Available), Is.True);
            var boss = characters.Single(c => c.EntityId == BossId);
            Assert.That(boss.ActionUse, Is.EqualTo(UnitActionUse.Available));
            Assert.That(boss.OccupiedCells, Is.EquivalentTo(Square(Anchor)));
        }

        [TestCase("outside")]
        [TestCase("overlap")]
        [TestCase("terrain")]
        public void InitialPlacementChecksEveryBodyCell(string invalid)
        {
            var input = Battle(true);
            var characters = input.Characters.ToArray();
            var corner = Anchor + new CellCoord(2, 2);
            if (invalid == "overlap")
                characters[0] = characters[0].WithPlacement(CharacterRuntimeArea.Field, null, corner,
                    Rotation4.R0, new[] { corner });
            var environment = invalid == "terrain" ? new MovementEnvironmentFacts(new MovementTileFact[] {
                new DestinationTileModifierFact(1, corner, true, new[] { Owner.Enemy }, 1, 0)
            }) : MovementEnvironmentFacts.Empty;
            var settings = new BattleTraitSettings(new Dictionary<EntityKey, TraitSettingsSet>(),
                new Dictionary<CharacterInstanceId, (EntityKey, TraitSettingsSet)>());
            var combat = new CombatPreparation(8, invalid == "outside" ? 7 : 8, 8, 42, CombatFlowPhase.PlayerInput,
                Array.Empty<CharacterInstanceId>(), settings, environment: environment, tailBossPatternSpec: Pattern);
            Assert.Throws<ArgumentException>(() => new BattlePreparation(characters, combat,
                objective: BattleObjective.DesignatedBoss(BossId)));
        }

        [Test]
        public void EndPlayerTurnRockfallOnBodyCornerPreservesNineCellsAndReservesSweep()
        {
            var input = Battle(true, new StageGimmickSpec[] { new RockfallGimmickSpec() });
            var body = input.Characters.Single(c => c.EntityId == BossId);
            var corner = Anchor + new CellCoord(2, 2);
            var warned = new RockfallGimmickState(new StageGimmickId(1), RockfallGimmickPhase.Warning,
                input.State.Turn.CompletedControllerTurnCount + 1, new[] { corner });
            input = CombatCommandTestData.With(input,
                state: input.State.With(gimmicks: new StageGimmickStateSet(new StageGimmickState[] { warned })),
                characters: input.Characters.Select(c => c == body ? c.WithHealth(new HealthStateSnapshot(1000, 1000)) : c).ToArray());

            var end = CombatCommandTestData.FreshCommand(input, CombatCommandKind.EndPlayerTurn);
            var result = CombatCommandCalculator.Calculate(end, Array.Empty<IMovementTileRule>());
            Assert.That(result.Accepted, Is.True, result.Reason);
            var after = CombatCommandComposition.Project(result).Characters.Single(c => c.EntityId == BossId);
            Assert.That(after.Health.CurrentHealth, Is.EqualTo(800));
            Assert.That(after.Anchor, Is.EqualTo(body.Anchor));
            Assert.That(after.Rotation, Is.EqualTo(body.Rotation));
            Assert.That(after.OccupiedCells, Is.EqualTo(Square(Anchor)));
            Assert.That(result.FinalState.TailBossPattern.ConsumedThresholdMask, Is.EqualTo(1u));
            Assert.That(result.FinalState.TailBossPattern.PendingSweep, Is.True);
        }

        [Test]
        public void StationaryPresencePreservesBodyAndRejectsModifierOnFarCorner()
        {
            var input = Battle(true);
            var corner = Anchor + new CellCoord(2, 2);
            var cells = new[] { corner };
            var changes = EnvironmentPresenceReconciler.Calculate(input.Characters, MovementEnvironmentFacts.Empty, cells, input.Main);
            Assert.That(changes.Characters, Is.Empty);
            var tile = new DestinationTileModifierFact(1, corner, true, new[] { Owner.Enemy }, 1, 0);
            var environment = new MovementEnvironmentFacts(new MovementTileFact[] { tile });
            Assert.Throws<NotSupportedException>(() =>
                EnvironmentPresenceReconciler.Calculate(input.Characters, environment, cells, input.Main));
        }
    }
}
