using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;

namespace ProjectL.Tests.Core
{
    public sealed class Stage1RoarTests
    {
        private static readonly EntityId BossId = new(2);
        private static readonly CellCoord BossAnchor = new(6, 11);

        [TestCase(7)]
        [TestCase(4)]
        public void StraightFanUsesBoardRowsFromTheLowerEdge(int range)
        {
            var target = Unit(3, 7, 11 - range);
            var outside = Unit(4, 7, 10 - range);
            var input = Input(new[] { target, outside }, range: range);
            var warning = Stage1Roar.Select(input, warningTurn: 1);
            Assert.That(warning.Direction, Is.EqualTo(Stage1RoarDirection.Straight));
            Assert.That(warning.Cells, Does.Contain(target.Anchor.Value));
            Assert.That(warning.Cells.Contains(outside.Anchor.Value), Is.False);
            Assert.That(warning.Cells.Count(c => c.Y == 10), Is.EqualTo(3));
            Assert.That(warning.Cells.All(input.State.IsInside), Is.True);
            var result = Resolve(input, warning);
            Assert.That(Final(result, 3).Health.CurrentHealth, Is.EqualTo(90));
            Assert.That(Final(result, 4).Health.CurrentHealth, Is.EqualTo(100));
        }

        [Test]
        public void DiagonalTieAboveStraightPrefersLeftAndThreeWayTiePrefersStraight()
        {
            var left = Unit(3, 1, 8);
            var right = Unit(4, 13, 8);
            Assert.That(Stage1Roar.Select(Input(new[] { left, right }), warningTurn: 1).Direction, Is.EqualTo(Stage1RoarDirection.DiagonalLeft));
            Assert.That(Stage1Roar.Select(Input(new[] { right }), warningTurn: 1).Direction, Is.EqualTo(Stage1RoarDirection.DiagonalRight));
            Assert.That(Stage1Roar.Select(Input(Array.Empty<CharacterCombatFacts>()), warningTurn: 1).Direction, Is.EqualTo(Stage1RoarDirection.Straight));
            Assert.That(Stage1Roar.Select(Input(new[] { Unit(3, 7, 8) }), warningTurn: 1).Direction, Is.EqualTo(Stage1RoarDirection.Straight));
        }

        [Test]
        public void AimScoresEachAlliedUnitOnceEvenWhenSeveralCellsOverlap()
        {
            var anchor = new CellCoord(8, 8);
            var wide = Unit(3, 8, 8).WithPlacement(CharacterRuntimeArea.Field, null, anchor, Rotation4.R0,
                new[] { anchor, new CellCoord(9, 8), new CellCoord(10, 8) });
            var input = Input(new[] { wide, Unit(4, 1, 8), Unit(5, 2, 8) });
            Assert.That(Stage1Roar.Select(input, warningTurn: 1).Direction, Is.EqualTo(Stage1RoarDirection.DiagonalLeft));
        }

        [TestCase(10, 4)]
        [TestCase(12, 2)]
        public void LockedFanUsesImpactOccupantsUnitPowerAndKnockbackDistance(int power, int push)
        {
            var original = Input(new[] { Unit(3, 0, 7), Unit(4, 14, 7) }, power: power, push: push);
            var warning = Stage1Roar.Select(original, warningTurn: 1);
            Assert.That(warning.Direction, Is.EqualTo(Stage1RoarDirection.DiagonalLeft));
            var moved = original.Characters.Select(c => c.EntityId.Value == 3 ? Unit(3, 14, 7) :
                c.EntityId.Value == 4 ? Unit(4, 1, 7) : c).ToArray();
            var changed = original.WithWorld(original.State, moved, original.Main, original.SoulCounts,
                original.Souls, original.EnvironmentBindings);
            var result = Resolve(changed, warning);
            Assert.That(Final(result, 3).Health.CurrentHealth, Is.EqualTo(100));
            Assert.That((Final(result, 4).Health.CurrentHealth, Final(result, 4).Anchor.Value),
                Is.EqualTo((100 - power, new CellCoord(1, 7 - push))));
        }

        [Test]
        public void HeavyOnlyProtectsItselfAndShieldedAllyStillMoves()
        {
            var heavy = Unit(3, 7, 8, heavy: true);
            var ally = WeaknessExposureDamageTests.Shield(Unit(4, 7, 6).With(stats: Unit(4, 7, 6).Stats.With(physicalDefense: 40)), 2);
            var input = Input(new[] { heavy, ally });
            var result = Resolve(input, Stage1Roar.Select(input, warningTurn: 1));
            Assert.That((Final(result, 3).Anchor, Final(result, 3).Health.CurrentHealth), Is.EqualTo(((CellCoord?)heavy.Anchor.Value, 90)));
            Assert.That((Final(result, 4).Anchor.Value.Y, Final(result, 4).Health.CurrentHealth), Is.EqualTo((2, 96)));
        }

        [Test]
        public void DebrisHoldsAllPushesAndOnlyInFanOrUsedPiecesAreCleared()
        {
            var source = Input(new[] { Unit(3, 7, 4), Unit(4, 7, 5) });
            var brace = Stage1Debris.Create(new EntityId(30), new CellCoord(7, 3));
            var inFan = Stage1Debris.Create(new EntityId(31), new CellCoord(3, 5));
            var unused = Stage1Debris.Create(new EntityId(32), new CellCoord(14, 0));
            var input = source.WithWorld(source.State.With(structures: new[] { brace, inFan, unused }), source.Characters,
                source.Main, source.SoulCounts, source.Souls, source.EnvironmentBindings);
            var warning = Stage1Roar.Select(input, warningTurn: 1);
            Assert.That(warning.Cells.Contains(brace.Anchor), Is.False);
            var result = Resolve(input, warning);
            Assert.That((Final(result, 3).Health.CurrentHealth, Final(result, 3).Anchor.Value.Y), Is.EqualTo((90, 4)));
            Assert.That((Final(result, 4).Health.CurrentHealth, Final(result, 4).Anchor.Value.Y), Is.EqualTo((90, 5)));
            var events = result.Events.ToList();
            var settled = events.OfType<CombatStage1RoarSettledEvent>().Single();
            var cleared = events.OfType<CombatStage1DebrisRemovedEvent>().Single();
            Assert.That(settled.BracingDebrisIds, Is.EqualTo(new[] { brace.EntityId }));
            Assert.That(events.IndexOf(cleared), Is.GreaterThan(events.IndexOf(settled)));
            Assert.That(cleared.Removed.Select(s => s.EntityId), Is.EquivalentTo(new[] { brace.EntityId, inFan.EntityId }));
            Assert.That(result.FinalState.Structures.Single().EntityId, Is.EqualTo(unused.EntityId));
        }

        [Test]
        public void PublishedImpactRejectsAnExtraRoarMoveAfterSettlement()
        {
            var result = Example();
            var move = result.Events.OfType<CombatCharacterEvent>().First(e => e.Kind == CombatEventKind.Moved);
            var forged = CombatCommandComposition.WithEvents(result, result.Events.Append(move).ToArray());
            Assert.Throws<InvalidOperationException>(() => Stage1Roar.ValidateImpact(forged));
        }

        internal static CombatCommandTransition Example()
        {
            var input = Input(new[] { Unit(3, 7, 6) });
            return Resolve(input, Stage1Roar.Select(input, warningTurn: 1));
        }

        private static CharacterCombatFacts Final(CombatCommandTransition result, int id) =>
            CombatCommandComposition.Project(result).Characters.Single(c => c.EntityId.Value == id);

        internal static CombatCommandTransition Resolve(CombatCommandInput source, Stage1RoarReservation warning)
        {
            var pattern = Stage1PatternState.Empty.ObserveCrossings(1).AfterStomp(warning).Advertise();
            var state = source.State.With(stage1Pattern: pattern, phase: CombatFlowPhase.Automatic,
                turn: new CombatTurnFacts(StagePhase.Combat, CombatControllerPhase.Enemy, 2, completedControllerTurnCount: 1));
            var input = source.WithWorld(state, source.Characters, source.Main, source.SoulCounts, source.Souls, source.EnvironmentBindings);
            var result = Stage1Roar.Resolve(input, Array.Empty<IMovementTileRule>());
            CombatHealthEvidenceValidator.Validate(result);
            Stage1Roar.ValidateImpact(result);
            return result;
        }

        private static CharacterCombatFacts Unit(int id, int x, int y, bool heavy = false)
        {
            var unit = CombatCommandTestData.Character(id, heavy ? EntityKey.Unit_ShotGun : EntityKey.Unit_Akimbo, new CellCoord(x, y), Owner.Player);
            return heavy ? unit.With(stats: unit.Stats.With(category: CategorySnapshot.CreateStateless(CategoryKey.Heavy))) : unit;
        }

        internal static CombatCommandInput Input(CharacterCombatFacts[] units, int power = 10, int range = 7, int push = 4)
        {
            var seed = CombatCommandTestData.Input(empty: true);
            var body = (from y in Enumerable.Range(0, 3) from x in Enumerable.Range(0, 3) select new CellCoord(x, y)).ToArray();
            var boss = CombatCommandTestData.Character(BossId.Value, EntityKey.Unit_Stage1Boss, BossAnchor, Owner.Enemy, power);
            boss = boss.With(stats: boss.Stats.With(appointRange: range, category: CategorySnapshot.CreateStateless(CategoryKey.Boss),
                    traitStatuses: new TraitStatusSnapshot[] { new SoundWaveTraitStatusSnapshot(), new KnockbackTraitStatusSnapshot(push) }))
                .WithPlacement(CharacterRuntimeArea.Field, null, BossAnchor, Rotation4.R0, body.Select(c => BossAnchor + c).ToArray());
            var main = CombatCommandTestData.With(seed.Characters.Single(c => c.OwnershipRole == CharacterOwnershipRole.Main), position: new CellCoord(14, 14));
            var characters = units.Append(boss).Append(main).ToArray();
            var owned = characters.Where(c => c.OwnedId.HasValue).Select(c => new OwnedCharacterRecord(c.OwnedId.Value, c.CharacterKey, c.OwnershipRole.Value)).ToArray();
            var spec = new UnitSpec(boss.CharacterKey, UnitRole.Regular, 3, 3, body, 100, MoveMethod.LiftAndPlace, range,
                CategoryKey.Boss, power, 0, 1, new TraitSpec[] { new SoundWaveTraitSpec(5, 2), new KnockbackTraitSpec(push) },
                UnitOwnerEligibility.EnemyOnly, behavior: new UnitBehaviorSpec(false, false, true));
            var profiles = seed.Profiles.Concat(new[] { new CombatAttackProfile(spec, UnitSpecTestFactory.DefaultMethod()),
                new CombatAttackProfile(CombatCommandTestData.Spec(EntityKey.Unit_ShotGun, 1, CategoryKey.Heavy), UnitSpecTestFactory.DefaultMethod()) }).ToArray();
            var state = new CombatCommandState(15, 15, CombatFlowPhase.PlayerInput, Array.Empty<StructureCombatFacts>(),
                new CombatTurnFacts(StagePhase.Combat, CombatControllerPhase.Player, 1), objective: BattleObjective.DesignatedBoss(BossId));
            return new CombatCommandInput(0, CombatCommandKind.CompleteEnemyTurn, default, seed.Aim, state, characters, profiles,
                seed.Main, owned, owned.ToDictionary(c => c.Id, c => 0), seed.Souls, seed.Artifacts, battleInstanceId: 1,
                processingKind: CombatProcessingKind.Advance, expectedBattleInstanceId: 1, expectedControllerTurnSequence: 2);
        }
    }
}
