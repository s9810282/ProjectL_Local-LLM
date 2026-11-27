using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;

namespace ProjectL.Tests.Core
{
    public sealed class LavaEruptionGimmickTests
    {
        internal static readonly StageGimmickId Id = new(1);
        internal static LavaEruptionGimmickSpec Spec() => new(3, 2, 1, 3, 3, 10, 200, 1);

        [Test]
        public void WarningAtOneLocksNonOverlappingCrossesUntilActivationAtThree()
        {
            var input = World();
            Assert.That(Read(input).NextBoundaryCount, Is.EqualTo(1));
            var warning = At(input, 1, StageGimmickBoundaryPhase.Warning);
            var current = CombatCommandComposition.Project(warning);
            var state = Read(current);
            Assert.That(state.WarnedCenters.Count, Is.InRange(1, 3));
            Assert.That(state.WarningCells.Count, Is.EqualTo(state.WarnedCenters.Count * 5));
            Assert.That(state.WarningCells.Distinct().Count(), Is.EqualTo(state.WarningCells.Count));
            Assert.That(state.BlockingCells, Is.Empty);
            Assert.That(state.NextBoundaryCount, Is.EqualTo(3));
            Assert.That(At(current, 2, StageGimmickBoundaryPhase.Scheduled), Is.Null);
            var result = At(current, 3, StageGimmickBoundaryPhase.Scheduled);
            var advanced = result.Events.OfType<CombatLavaEruptionEvent>().Single();
            Assert.That(advanced.Expected.SameValues(state), Is.True);
            Assert.That(advanced.Final.WarnedCenters, Is.Empty);
            Assert.That(advanced.Final.NextBoundaryCount, Is.EqualTo(4));
        }

        [TestCase(0, 0)]
        [TestCase(1, 0)]
        [TestCase(-1, 0)]
        [TestCase(0, 1)]
        [TestCase(0, -1)]
        public void CenterAndEachCardinalCellLaunchesOnceAndLosesTenHealth(int dx, int dy)
        {
            var center = new CellCoord(3, 3);
            var input = Warned(center + new CellCoord(dx, dy), center);
            var result = At(input, 3, StageGimmickBoundaryPhase.Scheduled);
            var recipient = result.Events.OfType<CombatLavaEruptionLaunchEvent>().Single(e => e.RecipientId == input.ActorId);
            Assert.That(recipient.SourceCenter, Is.EqualTo(center));
            Assert.That(recipient.LandingCell.HasValue, Is.True);
            Assert.That(Math.Abs(recipient.LandingCell.Value.X - 3), Is.LessThanOrEqualTo(3));
            Assert.That(Math.Abs(recipient.LandingCell.Value.Y - 3), Is.LessThanOrEqualTo(3));
            Assert.That(Cross(center), Has.No.Member(recipient.LandingCell.Value));
            var final = Actor(result);
            Assert.That(final.Health.CurrentHealth, Is.EqualTo(90));
            Assert.That(final.StatusEffects.Entries.OfType<LavaEruptionAttackStatus>().Single().IsActive, Is.False);
            Assert.That(CombatEffectiveStatsCalculator.AttackPower(final), Is.EqualTo(CombatEffectiveStatsCalculator.AttackPower(input.Characters.Single(c => c.EntityId == input.ActorId))));
        }

        [Test]
        public void BlockedWarningCancelsAtItsOriginalSiteWithoutAReplacement()
        {
            var center = new CellCoord(3, 3);
            var input = LavaChainGimmickTests.Walls(Warned(center, center), new CellCoord(3, 4));
            var result = At(input, 3, StageGimmickBoundaryPhase.Scheduled);
            var advanced = result.Events.OfType<CombatLavaEruptionEvent>().Single();
            Assert.That(advanced.CancelledCenters, Is.EqualTo(new[] { center }));
            Assert.That(result.Events.OfType<CombatLavaEruptionLaunchEvent>(), Is.Empty);
            Assert.That(Actor(result).Health.CurrentHealth, Is.EqualTo(100));
            Assert.That(result.FinalState.EnvironmentProgress.RandomState, Is.EqualTo(input.State.EnvironmentProgress.RandomState));
        }

        [Test]
        public void NoLandingKeepsPositionButStillLosesHealthAndGrantsTheWindow()
        {
            var center = new CellCoord(3, 3);
            var input = RestrictTo(Warned(center, center), Cross(center));
            var result = At(input, 3, StageGimmickBoundaryPhase.Scheduled);
            var launch = result.Events.OfType<CombatLavaEruptionLaunchEvent>().Single();
            Assert.That(launch.LandingCell, Is.Null);
            Assert.That(Actor(result).Anchor, Is.EqualTo(center));
            Assert.That(Actor(result).Health.CurrentHealth, Is.EqualTo(90));
            Assert.That(Actor(result).StatusEffects.Entries.OfType<LavaEruptionAttackStatus>().Single().MultiplierPercent, Is.EqualTo(200));
            Assert.That(result.FinalState.EnvironmentProgress.RandomState, Is.EqualTo(input.State.EnvironmentProgress.RandomState));
        }

        [Test]
        public void LandingOnAnotherCrossDoesNotCreateASecondTarget()
        {
            var first = new CellCoord(2, 2);
            var second = new CellCoord(5, 2);
            var input = RestrictTo(Warned(first, first, second), Cross(first).Concat(Cross(second)).ToArray());
            var result = At(input, 3, StageGimmickBoundaryPhase.Scheduled);
            Assert.That(result.Events.OfType<CombatLavaEruptionLaunchEvent>().Count(e => e.RecipientId == input.ActorId), Is.EqualTo(1));
            Assert.That(Cross(second), Does.Contain(Actor(result).Anchor.Value));
            Assert.That(Actor(result).Health.CurrentHealth, Is.EqualTo(90));
        }

        [Test]
        public void FullFootprintLandingCannotOverlapSourceCrossWallsOrAnotherCharacter()
        {
            var center = new CellCoord(3, 3);
            var input = Warned(center, center);
            var actor = input.Characters.Single(c => c.EntityId == input.ActorId);
            actor = actor.WithPlacement(actor.Area, actor.ReserveSlotIndex, actor.Anchor, actor.Rotation,
                new[] { center, new CellCoord(4, 3) });
            input = CombatCommandTestData.With(input, characters: input.Characters.Select(c => c.EntityId == actor.EntityId ? actor : c).ToArray());
            var candidates = LavaEruptionGimmickRule.LandingCandidates(input, actor, center, 3, Array.Empty<CellCoord>());
            Assert.That(candidates, Is.Not.Empty);
            foreach (var cell in candidates)
            {
                var footprint = new[] { cell, cell + new CellCoord(1, 0) };
                Assert.That(footprint.All(c => c.X >= 0 && c.X < 8 && c.Y >= 0 && c.Y < 8), Is.True);
                Assert.That(footprint.Intersect(Cross(center)), Is.Empty);
                Assert.That(footprint.Intersect(input.Characters.Where(c => c.EntityId != actor.EntityId).SelectMany(c => c.OccupiedCells)), Is.Empty);
            }
            var result = At(input, 3, StageGimmickBoundaryPhase.Scheduled);
            Assert.That(Actor(result).OccupiedCells.Count, Is.EqualTo(2));
            Assert.That(Actor(result).OccupiedCells.Intersect(Cross(center)), Is.Empty);
        }

        [Test]
        public void FewerSitesThanMinimumSkipsCycleAndOneAvailableSiteReducesTheDraw()
        {
            var center = new CellCoord(3, 3);
            var input = RestrictTo(World(), Cross(center));
            var warning = At(input, 1, StageGimmickBoundaryPhase.Warning);
            Assert.That(((LavaEruptionGimmickState)warning.FinalState.Gimmicks.Get(Id)).WarnedCenters, Is.EqualTo(new[] { center }));
            var impossible = RestrictTo(World(spec: new LavaEruptionGimmickSpec(3, 2, 2, 3, 3, 10, 200, 1)), Cross(center));
            var skipped = At(impossible, 1, StageGimmickBoundaryPhase.Warning);
            Assert.That(skipped.Events.OfType<CombatLavaEruptionEvent>().Single().Step, Is.EqualTo(LavaEruptionGimmickStep.CycleSkipped));
            Assert.That(((LavaEruptionGimmickState)skipped.FinalState.Gimmicks.Get(Id)).NextBoundaryCount, Is.EqualTo(4));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DirectLossIgnoresShieldsAndDamageAmplification(bool lethal)
        {
            var center = new CellCoord(3, 3);
            var input = Warned(center, center);
            var actor = input.Characters.Single(c => c.EntityId == input.ActorId);
            var origin = new EffectOriginKey(EffectOwnerKind.StageGimmick, 99, 30, "test-shield");
            actor = actor.With(health: new HealthStateSnapshot(lethal ? 5 : 100, 100)).WithStatusEffects(new StatusEffectSet(new AppliedStatus[]
            {
                new ShieldStatus(origin, 100, true, 0), new WeaknessExposureStatus(origin, 100, 4)
            }));
            input = CombatCommandTestData.With(input, characters: input.Characters.Select(c => c.EntityId == actor.EntityId ? actor : c).ToArray());
            var result = At(input, 3, StageGimmickBoundaryPhase.Scheduled);
            Assert.That(Actor(result).Health.CurrentHealth, Is.EqualTo(lethal ? 0 : 90));
            if (!lethal) Assert.That(Actor(result).StatusEffects.Entries.OfType<ShieldStatus>().Single().RemainingBudget, Is.EqualTo(100));
            Assert.DoesNotThrow(() => CombatHealthEvidenceValidator.Validate(result));
        }

        [Test]
        public void LethalLossReconstructsOnceAndGrantsSurvivorStatus()
        {
            var center = new CellCoord(3, 3);
            var input = Warned(center, center);
            var actor = input.Characters.Single(c => c.EntityId == input.ActorId);
            actor = CombatCommandTestData.With(actor, traits: new TraitStatusSnapshot[] { new ReconstructionTraitStatusSnapshot(1, false) });
            actor = actor.With(health: new HealthStateSnapshot(5, 100));
            input = CombatCommandTestData.With(input, characters: input.Characters.Select(c => c.EntityId == actor.EntityId ? actor : c).ToArray());
            var result = At(input, 3, StageGimmickBoundaryPhase.Scheduled);
            Assert.That(Actor(result).Health.CurrentHealth, Is.EqualTo(100));
            Assert.That(result.Events.Count(e => e.Kind == CombatEventKind.Reconstructed), Is.EqualTo(1));
            Assert.That(Actor(result).StatusEffects.Entries.OfType<LavaEruptionAttackStatus>().Count(), Is.EqualTo(1));
            Assert.DoesNotThrow(() => CombatHealthEvidenceValidator.Validate(result));
        }

        [Test]
        public void PlatformRejectsWarningAndCancelsAnAlreadyWarnedCross()
        {
            var center = new CellCoord(3, 3);
            var platform = new MovingPlatformFact(new MovingPlatformSpec(501, 1, PlatformAxis.Horizontal,
                center, new CellCoord(6, 3), center, 1));
            var input = RestrictTo(World(), Cross(center));
            var environment = new MovementEnvironmentFacts(input.State.Environment.Tiles.Concat(new[] { platform }).ToArray());
            input = input.WithWorld(input.State.With(environment: environment,
                environmentProgress: EnvironmentProgressFacts.Initial(environment, 123)), input.Characters, input.Main, input.SoulCounts, input.Souls, input.EnvironmentBindings);
            Assert.That(At(input, 1, StageGimmickBoundaryPhase.Warning).Events.OfType<CombatLavaEruptionEvent>().Single().Step, Is.EqualTo(LavaEruptionGimmickStep.CycleSkipped));
            input = CombatCommandTestData.With(input, state: input.State.With(gimmicks: input.State.Gimmicks.Replace(new LavaEruptionGimmickState(Id, 3, new[] { center }))));
            Assert.That(At(input, 3, StageGimmickBoundaryPhase.Scheduled).Events.OfType<CombatLavaEruptionEvent>().Single().CancelledCenters, Is.EqualTo(new[] { center }));
        }

        [Test]
        public void NonDefaultTuningChangesScheduleCountRadiusLossAndWindow()
        {
            var spec = new LavaEruptionGimmickSpec(4, 1, 2, 2, 2, 20, 150, 2);
            var input = World(spec: spec);
            Assert.That(At(input, 2, StageGimmickBoundaryPhase.Warning), Is.Null);
            var warning = At(input, 3, StageGimmickBoundaryPhase.Warning);
            var warned = (LavaEruptionGimmickState)warning.FinalState.Gimmicks.Get(Id);
            Assert.That(warned.WarnedCenters.Count, Is.EqualTo(2));
            Assert.That(warned.NextBoundaryCount, Is.EqualTo(4));
            var center = warned.WarnedCenters[0];
            var source = MovementTestData.SafeRoute(center, center + new CellCoord(0, 1));
            input = World(source, spec, warned);
            var result = At(input, 4, StageGimmickBoundaryPhase.Scheduled);
            var launch = result.Events.OfType<CombatLavaEruptionLaunchEvent>().Single(e => e.RecipientId == input.ActorId);
            Assert.That(Math.Abs(launch.LandingCell.Value.X - center.X), Is.LessThanOrEqualTo(2));
            Assert.That(Math.Abs(launch.LandingCell.Value.Y - center.Y), Is.LessThanOrEqualTo(2));
            Assert.That(Actor(result).Health.CurrentHealth, Is.EqualTo(80));
            Assert.That(launch.AttackStatus.MultiplierPercent, Is.EqualTo(150));
            Assert.That(launch.AttackStatus.WindowOwnTurns, Is.EqualTo(2));
            Assert.That(((LavaEruptionGimmickState)result.FinalState.Gimmicks.Get(Id)).NextBoundaryCount, Is.EqualTo(7));
        }

        [Test]
        public void MeteorArrivalPrecedesLossAndChainContactsTheResultingPosition()
        {
            var source = World();
            source = CombatCommandTestData.With(source, state: source.State.With(environmentProgress: new EnvironmentProgressFacts(1, 1, 1)));
            var definitions = new StageGimmickSpec[] {
                new MeteorGimmickSpec(3, 2, 1, 1, 1, 0, 4, 5),
                new LavaEruptionGimmickSpec(3, 2, 1, 1, 1, 10, 200, 1),
                new LavaChainGimmickSpec(new CellCoord(0, 2), 3, 1, 1) };
            var states = new StageGimmickStateSet(new StageGimmickState[] {
                new MeteorGimmickState(new StageGimmickId(1), 3, new[] { new MeteorFootprint(3, 1, new[] { new CellCoord(2, 2) }) }, Array.Empty<MeteorFlameArea>()),
                new LavaEruptionGimmickState(new StageGimmickId(2), 3, new[] { new CellCoord(3, 3) }),
                new LavaChainGimmickState(new StageGimmickId(3), new CellCoord(0, 2), 3, true, new CellCoord(1, 0)) });
            var input = WithGimmicks(source, definitions, states);
            var result = At(input, 3, StageGimmickBoundaryPhase.Scheduled);
            var events = result.Events.ToList();
            var launch = events.OfType<CombatLavaEruptionLaunchEvent>().Single();
            Assert.That(launch.LandingCell, Is.EqualTo(new CellCoord(2, 2)));
            var contact = events.OfType<CombatLavaChainContactEvent>().Single(e => e.RecipientId == input.ActorId);
            Assert.That(contact.From, Is.EqualTo(new CellCoord(2, 2)));
            Assert.That(contact.LandingCell, Is.EqualTo(new CellCoord(2, 1)));
            Assert.That(events.OfType<CombatLavaChainEvent>().Single().HeadPath, Does.Contain(new CellCoord(3, 2)));
            int meteor = events.FindIndex(e => e is CombatMeteorImpactEvent);
            int eruption = events.FindIndex(e => e is CombatLavaEruptionActivationEvent);
            int fire = events.FindIndex(e => e is CombatTraitStateEvent s && s.Final.EntityId == input.ActorId && s.Final.StatusEffects.Entries.OfType<FireStatus>().Any());
            int loss = events.FindIndex(e => e is CombatCharacterEvent c && c.Final.EntityId == input.ActorId && c.Kind == CombatEventKind.HealthChanged);
            Assert.That(meteor, Is.LessThan(eruption));
            Assert.That(fire, Is.GreaterThan(eruption));
            Assert.That(fire, Is.LessThan(loss));
            Assert.That(loss, Is.LessThan(events.IndexOf(contact)));
            Assert.That(Actor(result).Health.CurrentHealth, Is.EqualTo(90));
            Assert.That(Actor(result).StatusEffects.Entries.OfType<FireStatus>().Single().RemainingAffectedSideStarts, Is.EqualTo(4));
            Assert.DoesNotThrow(() => CombatHealthEvidenceValidator.Validate(result));
            var end = new CombatTurnEvent(CombatEventKind.PlayerTurnEnded, EntityId.Empty, result.Input.State.Turn, result.FinalState.Turn);
            var published = CombatCommandComposition.WithEvents(result, new CombatEvent[] { end }.Concat(result.Events).ToArray());
            Assert.DoesNotThrow(() => LavaEruptionGimmickEvidenceValidator.Validate(published));
            Assert.DoesNotThrow(() => LavaChainGimmickEvidenceValidator.Validate(published));
            Assert.DoesNotThrow(() => MeteorGimmickEvidenceValidator.Validate(published));
        }

        [Test]
        public void ForecastMarksLandingUncertaintyAndDoesNotConsumeRandom()
        {
            var input = Warned(new CellCoord(3, 3), new CellCoord(3, 3));
            var before = input.State.EnvironmentProgress.RandomState;
            var facts = StageGimmickComposition.Default.ForecastSteps(input, 3).Where(f => f.HasValue).Select(f => f.Value).ToArray();
            Assert.That(facts.Length, Is.EqualTo(5));
            Assert.That(facts.Select(f => f.Cell.Value), Is.EquivalentTo(Cross(new CellCoord(3, 3))));
            var impact = facts[0].Impact.Evaluate(new HazardImpactContext(input, Owner.Player), input.Characters.Single(c => c.EntityId == input.ActorId));
            Assert.That(impact.Displaces, Is.True);
            Assert.That(impact.Loss.Amount, Is.EqualTo(10));
            Assert.That(impact.LossCanBeKnown, Is.False);
            Assert.That(input.State.EnvironmentProgress.RandomState, Is.EqualTo(before));
            var after = At(input, 3, StageGimmickBoundaryPhase.Scheduled);
            var next = CombatCommandComposition.Project(after);
            Assert.That(StageGimmickComposition.Default.ForecastSteps(next, 4).Where(f => f.HasValue).Select(f => f.Value).All(f => !f.Cell.HasValue), Is.True);
        }

        [Test]
        public void MultipleOriginalTargetsReserveLandingsAndResolveInEntityOrder()
        {
            var center = new CellCoord(3, 3);
            var input = Warned(center, center);
            var enemy = CombatCommandTestData.Character(2, EntityKey.Unit_Demon, new CellCoord(4, 3), Owner.Enemy);
            input = CombatCommandTestData.With(input, characters: input.Characters.Concat(new[] { enemy }).ToArray());
            input = RestrictTo(input, Cross(center).Concat(new[] { new CellCoord(4, 4) }).ToArray());
            var result = At(input, 3, StageGimmickBoundaryPhase.Scheduled);
            var launches = result.Events.OfType<CombatLavaEruptionLaunchEvent>().ToArray();
            Assert.That(launches.Select(e => e.RecipientId.Value), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(launches[0].LandingCell, Is.EqualTo(new CellCoord(4, 4)));
            Assert.That(launches[1].LandingCell, Is.Null);
            Assert.That(launches[1].FinalCell, Is.EqualTo(new CellCoord(4, 3)));
            Assert.That(launches.All(e => e.HealthLoss == 10 && e.AttackStatus != null), Is.True);
        }

        [Test]
        public void FourSeedsChooseEachLegalCornerAndReplayWithoutMutatingTheInput()
        {
            var expected = new[] { new CellCoord(2, 2), new CellCoord(4, 2), new CellCoord(2, 4), new CellCoord(4, 4) };
            for (uint seed = 1; seed <= 4; seed++)
            {
                var input = World(spec: new LavaEruptionGimmickSpec(3, 2, 1, 1, 1, 10, 200, 1),
                    prepared: new LavaEruptionGimmickState(Id, 3, new[] { new CellCoord(3, 3) }));
                input = CombatCommandTestData.With(input, state: input.State.With(environmentProgress: new EnvironmentProgressFacts(1, 1, seed)));
                var first = At(input, 3, StageGimmickBoundaryPhase.Scheduled);
                var second = At(input, 3, StageGimmickBoundaryPhase.Scheduled);
                Assert.That(first.Events.OfType<CombatLavaEruptionLaunchEvent>().Single().LandingCell, Is.EqualTo(expected[seed - 1]));
                Assert.That(second.FinalState.SameValues(first.FinalState), Is.True);
                Assert.That(Actor(second).SameValues(Actor(first)), Is.True);
                Assert.That(input.State.EnvironmentProgress.RandomState, Is.EqualTo(seed));
            }
        }

        [Test]
        public void ASecondLaunchMayReconcileTheFirstRecipientsOtherTraits()
        {
            int changedPresence = 0;
            for (uint seed = 1; seed <= 16; seed++)
            {
                var center = new CellCoord(3, 3);
                var input = Warned(center, center);
                var actor = input.Characters.Single(c => c.EntityId == input.ActorId);
                actor = CombatCommandTestData.With(actor, traits: new TraitStatusSnapshot[] { new CohesionTraitStatusSnapshot() });
                var profile = input.Profiles.Single(p => p.Definition.Key == actor.CharacterKey);
                var cohesion = new CombatAttackProfile(CombatCommandTestData.Spec(actor.CharacterKey, 20, CategoryKey.Main,
                    new CohesionTraitSpec(1, 0, 1, 2)), profile.Method);
                input = CombatCommandTestData.With(input, characters: input.Characters.Select(c => c.EntityId == actor.EntityId ? actor :
                    CombatCommandTestData.With(c, position: new CellCoord(4, 3))).ToArray(),
                    profiles: input.Profiles.Select(p => p.Definition.Key == actor.CharacterKey ? cohesion : p).ToArray(),
                    state: input.State.With(environmentProgress: new EnvironmentProgressFacts(1, 1, seed)));
                var result = At(input, 3, StageGimmickBoundaryPhase.Scheduled);
                var events = result.Events.ToList();
                int second = events.FindLastIndex(e => e is CombatLavaEruptionLaunchEvent);
                changedPresence += events.Skip(second + 1).OfType<CombatTraitStateEvent>().Count(e =>
                    e.Final.EntityId == actor.EntityId && e.Expected.TraitEffects.CohesionDefenseBonus != e.Final.TraitEffects.CohesionDefenseBonus);
                var turn = new CombatTurnEvent(CombatEventKind.PlayerTurnEnded, EntityId.Empty, result.Input.State.Turn, result.FinalState.Turn);
                var proposal = CombatCommandComposition.WithEvents(result, new CombatEvent[] { turn }.Concat(events).ToArray());
                Assert.DoesNotThrow(() => LavaEruptionGimmickEvidenceValidator.Validate(proposal), "seed " + seed);
            }
            Assert.That(changedPresence, Is.GreaterThan(0));
        }

        internal static CombatCommandInput WithGimmicks(CombatCommandInput source, StageGimmickSpec[] definitions, StageGimmickStateSet states) =>
            new CombatCommandInput(source.Number, source.Kind, source.ActorId, source.Aim, source.State.With(gimmicks: states), source.Characters,
                source.Profiles, source.Main, source.Owned, source.SoulCounts, source.Souls, source.Artifacts, source.TargetCell, source.Rotation,
                new CombatBattleFacts(8, 42, 2, 2, Array.Empty<CharacterInstanceId>(), 0, gimmicks: definitions), source.ProcessingKind, source.Path,
                source.MovementContext, source.BattleInstanceId, environmentBindings: source.EnvironmentBindings,
                expectedBattleInstanceId: source.ExpectedBattleInstanceId, expectedControllerTurnSequence: source.ExpectedControllerTurnSequence);

        internal static CellCoord[] Cross(CellCoord c) => new[] { c, c + new CellCoord(0, 1), c + new CellCoord(1, 0), c + new CellCoord(0, -1), c + new CellCoord(-1, 0) };
        internal static LavaEruptionGimmickState Read(CombatCommandInput input) => (LavaEruptionGimmickState)input.State.Gimmicks.Get(Id);
        internal static CharacterCombatFacts Actor(CombatCommandTransition result) => CombatCommandComposition.Project(result).Characters.Single(c => c.EntityId == result.Input.ActorId);
        internal static CombatCommandInput Warned(CellCoord actor, params CellCoord[] centers) => World(
            MovementTestData.SafeRoute(actor, actor + new CellCoord(0, 1)), prepared: new LavaEruptionGimmickState(Id, 3, centers));
        internal static CombatCommandInput RestrictTo(CombatCommandInput input, params CellCoord[] allowed) => LavaChainGimmickTests.Walls(input,
            Enumerable.Range(0, input.State.BoardHeight).SelectMany(y => Enumerable.Range(0, input.State.BoardWidth)
                .Select(x => new CellCoord(x, y))).Except(allowed).ToArray());

        internal static CombatCommandTransition At(CombatCommandInput input, long count, StageGimmickBoundaryPhase phase, Owner side = Owner.Player)
        {
            var turn = new CombatTurnFacts(StagePhase.Combat, controllerPhase: side == Owner.Player ? CombatControllerPhase.StartingEnemy : CombatControllerPhase.StartingPlayer,
                controllerTurnSequence: 1, completedPlayerTurnCount: count / 2, completedControllerTurnCount: count);
            return CombatGimmickCalculator.TryAdvance(CombatCommandTestData.With(input, state: input.State.With(turn: turn, phase: CombatFlowPhase.Automatic)),
                new StageGimmickBoundary(side, count, phase), Array.Empty<IMovementTileRule>());
        }

        internal static CombatCommandInput World(CombatCommandInput source = null, LavaEruptionGimmickSpec spec = null, LavaEruptionGimmickState prepared = null)
        {
            source ??= MovementTestData.SafeRoute(new CellCoord(3, 3), new CellCoord(3, 4));
            var definitions = new StageGimmickSpec[] { spec ?? Spec() };
            var state = source.State.With(environmentProgress: new EnvironmentProgressFacts(1, 1, 123));
            state = prepared == null ? StageGimmickComposition.Initialize(state, definitions) : state.With(gimmicks: new StageGimmickStateSet(new StageGimmickState[] { prepared }));
            var battle = new CombatBattleFacts(8, 42, 2, 2, Array.Empty<CharacterInstanceId>(), 0, gimmicks: definitions);
            return new CombatCommandInput(source.Number, source.Kind, source.ActorId, source.Aim, state, source.Characters, source.Profiles,
                source.Main, source.Owned, source.SoulCounts, source.Souls, source.Artifacts, source.TargetCell, source.Rotation,
                battle, source.ProcessingKind, source.Path, source.MovementContext, source.BattleInstanceId,
                environmentBindings: source.EnvironmentBindings, expectedBattleInstanceId: source.ExpectedBattleInstanceId,
                expectedControllerTurnSequence: source.ExpectedControllerTurnSequence);
        }
    }
}
