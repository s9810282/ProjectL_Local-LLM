using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Tests.Core
{
    public sealed class WhiteFlameGimmickTests
    {
        private static readonly StageGimmickId Id = new(1);
        private static readonly CellCoord East = new(1, 0);

        [TestCase(Owner.Player)]
        [TestCase(Owner.Enemy)]
        public void PickupExemptsOnlyItsOwnRecipientAndBurnsBothSweptCells(Owner ended)
        {
            var source = CombatCommandTestData.Input();
            var units = source.Characters.ToArray();
            var actor = units[0];
            units[0] = actor.WithPlacement(actor.Area, actor.ReserveSlotIndex, actor.Anchor, actor.Rotation,
                new[] { new CellCoord(1, 3), new CellCoord(1, 4) });
            var enemy = Array.FindIndex(units, c => c.EntityId == new EntityId(2));
            units[enemy] = CombatCommandTestData.With(units[enemy], position: new CellCoord(2, 3));
            var other = Array.FindIndex(units, c => c.EntityId == new EntityId(3));
            units[other] = CombatCommandTestData.With(units[other], position: new CellCoord(3, 3));
            var input = World(CombatCommandTestData.With(source, characters: units),
                new WhiteFlameMember(1, new CellCoord(1, 3), 0, East),
                new WhiteFlameMember(2, new CellCoord(0, 4), 2, East));
            var result = LavaEruptionGimmickTests.At(input, 1, StageGimmickBoundaryPhase.EndOccupancy, ended);
            var e = (CombatWhiteFlameEvent)result.Events[0];
            Assert.That(e.Contacts.Select(c => (c.FlameId, c.Cell, c.RecipientId.Value, c.IsPickup)), Is.EqualTo(new[]
            {
                (1, new CellCoord(1, 3), 1, true), (1, new CellCoord(2, 3), 2, false),
                (1, new CellCoord(3, 3), 3, false), (2, new CellCoord(1, 4), 1, false)
            }));
            Assert.That(e.Final.Flames.Select(f => f.RemainingCooldown), Is.EqualTo(new[] { 3, 1 }));
            var final = CombatCommandComposition.Project(result);
            foreach (var id in new[] { 1, 2, 3 })
            {
                var recipient = final.Characters.Single(c => c.EntityId == new EntityId(id));
                var fire = recipient.StatusEffects.Entries.OfType<FireStatus>().Single();
                Assert.That(fire.RemainingAffectedSideStarts, Is.EqualTo(3));
                Assert.That(fire.Origin, Is.EqualTo(WhiteFlameGimmickRule.Origin(Id, id == 1 ? 2 : 1)));
                Assert.That(recipient.StatusEffects.Entries.OfType<WhiteFlameStatus>().Any(), Is.EqualTo(id == 1));
            }
        }

        [Test]
        public void MultiCellPickupRecipientIsExemptAlongItsOwnFlamePath()
        {
            var source = CombatCommandTestData.Input();
            var unit = source.Characters.Single(c => c.EntityId == source.ActorId);
            var expanded = unit.WithPlacement(unit.Area, unit.ReserveSlotIndex, unit.Anchor, unit.Rotation,
                new[] { new CellCoord(1, 3), new CellCoord(2, 3) });
            source = CombatCommandTestData.With(source, characters: source.Characters.Select(c => c == unit ? expanded : c).ToArray());
            var resolved = LavaEruptionGimmickTests.At(World(source, new WhiteFlameMember(1, unit.Anchor.Value, 0, East)),
                1, StageGimmickBoundaryPhase.EndOccupancy);
            Assert.That(resolved.Events.OfType<CombatWhiteFlameEvent>().Single().Contacts.Single().IsPickup, Is.True);
            Assert.That(MovementTestData.Actor(resolved).StatusEffects.Entries.OfType<FireStatus>(), Is.Empty);
        }

        [Test]
        public void CrossingBlackPathsUseLastContactAsFireSourceWithoutStacking()
        {
            var input = World(CombatCommandTestData.Input(), new WhiteFlameMember(1, new CellCoord(3, 3), 2, East),
                new WhiteFlameMember(2, new CellCoord(4, 2), 1, CellCoord.Up));
            var result = LavaEruptionGimmickTests.At(input, 1, StageGimmickBoundaryPhase.EndOccupancy);
            var crossed = new EntityId(2);
            var contacts = result.Events.OfType<CombatWhiteFlameEvent>().Single().Contacts.Where(c => c.RecipientId == crossed);
            Assert.That(contacts.Select(c => c.FlameId), Is.EqualTo(new[] { 1, 2 }));
            var unit = CombatCommandComposition.Project(result).Characters.Single(c => c.EntityId == crossed);
            var fire = unit.StatusEffects.Entries.OfType<FireStatus>().Single();
            Assert.That(fire.Origin, Is.EqualTo(WhiteFlameGimmickRule.Origin(Id, 2)));
            Assert.That(fire.RemainingAffectedSideStarts, Is.EqualTo(3));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void EruptionLandingThenChainPushUsesOnlyFinalCellForPickupAndAppliesBlackEntry(bool blackLanding)
        {
            var center = new CellCoord(2, 3);
            var landing = new CellCoord(1, 2);
            var settled = new CellCoord(1, 1);
            var head = new CellCoord(0, 2);
            var source = MovementTestData.SafeRoute(center, center + East);
            var flames = new[] { new WhiteFlameMember(1, landing), new WhiteFlameMember(2, settled, blackLanding ? 2 : 0) };
            var input = World(source, new StageGimmickState[] {
                new WhiteFlameGimmickState(Id, 1, flames),
                new LavaChainGimmickState(new StageGimmickId(2), head, 1, true, East),
                new LavaEruptionGimmickState(new StageGimmickId(3), 1, new[] { center })
            }, new StageGimmickSpec[] { new WhiteFlameGimmickSpec(2), new LavaChainGimmickSpec(head, 3, 1, 1),
                new LavaEruptionGimmickSpec(3, 1, 1, 1, 1, 10, 200, 1) });
            input = LavaChainGimmickTests.Walls(input, new CellCoord(3, 2), new CellCoord(1, 4), new CellCoord(3, 4));
            var result = CombatTurnCalculator.EndPlayerTurn(input, Array.Empty<IMovementTileRule>());
            Assert.That(result.Events.OfType<CombatLavaEruptionLaunchEvent>().Single().LandingCell, Is.EqualTo(landing));
            Assert.That(result.Events.OfType<CombatLavaChainContactEvent>().Single().FinalCell, Is.EqualTo(settled));
            var e = result.Events.OfType<CombatWhiteFlameEvent>().First();
            Assert.That(e.Final.Flames[0].IsBlack, Is.False);
            var unit = MovementTestData.Actor(result);
            Assert.That(unit.Anchor, Is.EqualTo(settled));
            if (blackLanding)
            {
                Assert.That(e.Contacts, Is.Empty);
                Assert.That(unit.StatusEffects.Entries.OfType<FireStatus>().Single().Origin, Is.EqualTo(WhiteFlameGimmickRule.Origin(Id, 2)));
            }
            else
            {
                Assert.That(e.Contacts.Single().FlameId, Is.EqualTo(2));
                Assert.That(unit.StatusEffects.Entries.OfType<WhiteFlameStatus>().Single().Origin, Is.EqualTo(WhiteFlameGimmickRule.Origin(Id, 2)));
            }
        }

        [Test]
        public void LethalScheduledChainStopsWhitePickupAndWarning()
        {
            var source = CombatCommandTestData.Input(empty: true);
            var head = new CellCoord(0, 2);
            var sourceMain = source.Characters.Single(c => c.EntityId == new EntityId(10));
            source = CombatCommandTestData.With(source, characters: source.Characters.Select(c => c == sourceMain ?
                CombatCommandTestData.With(c, position: new CellCoord(1, 2)) : c).ToArray());
            var before = new WhiteFlameGimmickState(Id, 1, new[] { new WhiteFlameMember(1, new CellCoord(1, 3)) });
            var input = World(source, new StageGimmickState[] { before, new LavaChainGimmickState(new StageGimmickId(2), head, 1, true, East) },
                new StageGimmickSpec[] { new WhiteFlameGimmickSpec(1), new LavaChainGimmickSpec(head, 3, 1, 1) });
            input = LavaChainGimmickTests.Walls(input, new CellCoord(1, 1));
            var result = CombatTurnCalculator.EndPlayerTurn(input, Array.Empty<IMovementTileRule>());
            Assert.That(result.Outcome.IsStageEnded, Is.True);
            Assert.That(result.Events.OfType<CombatWhiteFlameEvent>(), Is.Empty);
            Assert.That(result.FinalState.Gimmicks.Get(Id).SameValues(before), Is.True);
        }

        [Test]
        public void StationaryBlackClockExpiresAfterThreeLaterEndsAndPickupResumesAtFour()
        {
            var cell = new CellCoord(1, 3);
            var input = LavaChainGimmickTests.Walls(World(CombatCommandTestData.Input(), new WhiteFlameMember(1, cell)),
                new CellCoord(0, 3), new CellCoord(2, 3), new CellCoord(1, 2), new CellCoord(1, 4));
            int[] remaining = { 3, 2, 1, 0, 3 };
            for (int i = 0; i < remaining.Length; i++)
            {
                var resolved = LavaEruptionGimmickTests.At(input, i + 1, StageGimmickBoundaryPhase.EndOccupancy);
                var e = resolved.Events.OfType<CombatWhiteFlameEvent>().Single();
                Assert.That(e.Contacts.Count, Is.EqualTo(i == 0 || i == 4 ? 1 : 0));
                Assert.That(e.Final.Flames[0].Cell, Is.EqualTo(cell));
                Assert.That(e.Final.Flames[0].RemainingCooldown, Is.EqualTo(remaining[i]));
                var warned = LavaEruptionGimmickTests.At(CombatCommandComposition.Project(resolved), i + 1, StageGimmickBoundaryPhase.Warning);
                input = CombatCommandComposition.Project(warned);
                Assert.That(warned.Events.OfType<CombatWhiteFlameEvent>().Single().Final.Flames[0].Heading, Is.Null);
                Assert.That(input.Characters.First(c => c.EntityId == input.ActorId).StatusEffects.Entries.OfType<FireStatus>(), Is.Empty);
            }
        }

        [Test]
        public void FinalBlackMoveBurnsAtDestinationBeforeTurningWhiteWithoutAnotherPickup()
        {
            var source = CombatCommandTestData.Input();
            var result = LavaEruptionGimmickTests.At(World(source, new WhiteFlameMember(1, new CellCoord(2, 3), 1, East)),
                1, StageGimmickBoundaryPhase.EndOccupancy);
            var e = result.Events.OfType<CombatWhiteFlameEvent>().Single();
            Assert.That(e.Final.Flames[0].Cell, Is.EqualTo(new CellCoord(4, 3)));
            Assert.That(e.Final.Flames[0].IsBlack, Is.False);
            Assert.That(e.Contacts.Single().IsPickup, Is.False);
            var enemy = CombatCommandComposition.Project(result).Characters.Single(c => c.EntityId == new EntityId(2));
            Assert.That(enemy.StatusEffects.Entries.OfType<FireStatus>().Count(), Is.EqualTo(1));
            Assert.That(enemy.StatusEffects.Entries.OfType<WhiteFlameStatus>(), Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NewOrRefreshedBlackFlameEntryCommitsMovement(bool hadFire)
        {
            var destination = new CellCoord(2, 1);
            var source = MovementTestData.SafeRoute(new CellCoord(1, 1), destination);
            var previous = new FireStatus(new EffectOriginKey(EffectOwnerKind.Trait, 3, 1, "fixture"), 2);
            if (hadFire)
                source = CombatCommandTestData.With(source, characters: source.Characters.Select(c => c.EntityId == source.ActorId
                    ? c.WithStatusEffects(new StatusEffectSet(new AppliedStatus[] { previous })) : c).ToArray());
            var moved = MovementUndoTestData.Run(World(source, new WhiteFlameMember(1, destination, 2)));
            Assert.That(moved.Accepted, Is.True, moved.Reason);
            var fire = MovementTestData.Actor(moved).StatusEffects.Entries.OfType<FireStatus>().Single();
            Assert.That(fire.Origin, Is.EqualTo(WhiteFlameGimmickRule.Origin(Id, 1)));
            Assert.That(fire.RemainingAffectedSideStarts, Is.EqualTo(3));
            Assert.That(moved.FinalState.MovementUndo.Checkpoints, Is.Empty);
            var undo = MovementUndoTestData.Run(MovementUndoTestData.Undo(moved));
            Assert.That(undo.Accepted, Is.False);
            Assert.That(undo.Events, Is.Empty);
        }

        [Test]
        public void BurningOnlyTheSwapPassengerCommitsTheWholeMove()
        {
            var source = PositionSwapMovementTests.Route();
            var move = MovementUndoTestData.Run(World(source, new WhiteFlameMember(1, source.Path.Origin, 2)));
            Assert.That(move.Accepted, Is.True, move.Reason);
            Assert.That(MovementTestData.Actor(move).StatusEffects.Entries.OfType<FireStatus>(), Is.Empty);
            var passenger = CombatCommandComposition.Project(move).Characters.Single(c => c.EntityId == new EntityId(20));
            Assert.That(passenger.StatusEffects.Entries.OfType<FireStatus>().Single().RemainingAffectedSideStarts, Is.EqualTo(3));
            Assert.That(move.FinalState.MovementUndo.Checkpoints, Is.Empty);
            Assert.That(MovementUndoTestData.Run(MovementUndoTestData.Undo(move)).Accepted, Is.False);
        }

        [Test]
        public void BlackEntryPreservesLongerExistingFireWithoutAnUndoReceipt()
        {
            var destination = new CellCoord(2, 1);
            var source = MovementTestData.SafeRoute(new CellCoord(1, 1), destination);
            var prior = new FireStatus(new EffectOriginKey(EffectOwnerKind.Trait, 7, 1, "existing-fire"), 4);
            source = CombatCommandTestData.With(source, characters: source.Characters.Select(c => c.EntityId == source.ActorId
                ? c.WithStatusEffects(new StatusEffectSet(new AppliedStatus[] { prior })) : c).ToArray());
            var moved = MovementUndoTestData.Run(World(source, new WhiteFlameMember(1, destination, 1)));
            Assert.That(moved.Accepted, Is.True, moved.Reason);
            Assert.That(MovementTestData.Actor(moved).StatusEffects.Entries.OfType<FireStatus>().Single().SameValues(prior), Is.True);
            Assert.That(moved.FinalState.MovementUndo.Checkpoints.Single().Effects.OfType<MovementFireReceipt>(), Is.Empty);
            var undo = MovementUndoTestData.Run(MovementUndoTestData.Undo(moved));
            Assert.That(undo.Accepted, Is.True, undo.Reason);
            Assert.That(MovementTestData.Actor(undo).StatusEffects.Entries.OfType<FireStatus>().Single().SameValues(prior), Is.True);
        }

        [Test]
        public void WarnedPathsDistinguishConditionalFireAndOnlyFutureWarningsAreUnknown()
        {
            var input = World(CombatCommandTestData.Input(), new WhiteFlameMember(1, CellCoord.Zero, 0, East),
                new WhiteFlameMember(2, new CellCoord(0, 1), 1, East));
            uint seed = input.State.EnvironmentProgress.RandomState;
            for (int read = 0; read < 2; read++)
            {
                var facts = StageGimmickComposition.Default.ForecastSteps(input, 2).Where(f => f.HasValue).Select(f => f.Value).ToArray();
                var routes = facts.Where(f => f.BoundaryCount == 1).ToArray();
                Assert.That(routes.Select(f => f.Cell), Is.EqualTo(new CellCoord?[]
                    { new CellCoord(1, 0), new CellCoord(2, 0), new CellCoord(1, 1), new CellCoord(2, 1) }));
                Assert.That(routes.Select(f => f.Gaps.HasFlag(CombatAssessmentGap.ActualOnlyReaction)),
                    Is.EqualTo(new[] { true, true, false, false }));
                Assert.That(facts.Single(f => f.BoundaryCount == 2).Gaps, Is.EqualTo(CombatAssessmentGap.FutureWarning));
                Assert.That(input.State.EnvironmentProgress.RandomState, Is.EqualTo(seed));
            }
        }

        internal static CombatCommandInput World(CombatCommandInput source, params WhiteFlameMember[] flames)
        {
            return World(source, new StageGimmickState[] { new WhiteFlameGimmickState(Id, 1, flames) },
                new StageGimmickSpec[] { new WhiteFlameGimmickSpec(flames.Length) });
        }

        private static CombatCommandInput World(CombatCommandInput source, StageGimmickState[] states, StageGimmickSpec[] definitions)
        {
            var battle = new CombatBattleFacts(8, 42, 2, 2, Array.Empty<CharacterInstanceId>(), 0, gimmicks: definitions);
            return new CombatCommandInput(source.Number, source.Kind, source.ActorId, source.Aim,
                source.State.With(gimmicks: new StageGimmickStateSet(states)), source.Characters,
                source.Profiles, source.Main, source.Owned, source.SoulCounts, source.Souls, source.Artifacts, source.TargetCell,
                source.Rotation, battle, source.ProcessingKind, source.Path, source.MovementContext, source.BattleInstanceId,
                environmentBindings: source.EnvironmentBindings, expectedBattleInstanceId: source.ExpectedBattleInstanceId,
                expectedControllerTurnSequence: source.ExpectedControllerTurnSequence);
        }
    }
}
