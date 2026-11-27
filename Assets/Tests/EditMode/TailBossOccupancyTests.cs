using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.Summoning;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Movement;

namespace ProjectL.Tests.Core
{
    public sealed class TailBossOccupancyTests
    {
        private static readonly CellCoord Tail = new CellCoord(2, 1);

        [TestCase(TailBossPatternPhase.Warning, true)]
        [TestCase(TailBossPatternPhase.Exposed, false)]
        [TestCase(TailBossPatternPhase.AwaitWarning, true)]
        public void StandingCandidatesAndForcedEntryFollowExposure(TailBossPatternPhase phase, bool open)
        {
            var input = Pattern(MovementTestData.SafeRoute(new CellCoord(1, 1), Tail), Tail, phase);
            Assert.That(MovementRouteValidator.CanLand(input, Tail), Is.EqualTo(open));
            Assert.That(CombatSummonCalculator.Candidates(input, new CellCoord(1, 1)).Contains(Tail), Is.EqualTo(open));
            Assert.That(TornadoCalculator.GroupedLandingCandidates(input, input.ActorId).Contains(Tail), Is.EqualTo(open));
            Assert.That(AttackForcedMovement.CanEnterUnit(input, input.State.Environment, input.EnvironmentBindings,
                input.Characters, input.State.Structures, input.ActorId, new CellCoord(1, 1), Tail), Is.EqualTo(open));
            var snapshot = CellEnvironmentQuery.Read(input.State, input.Characters, input.EnvironmentBindings, Tail);
            Assert.That(snapshot.IsTailOccupied, Is.EqualTo(!open));
            Assert.That(snapshot.CharacterIds, Is.Empty);
        }

        [Test]
        public void LeapCanCrossAnExposedTailAndPublishTheLegalLanding()
        {
            var end = new CellCoord(3, 1);
            var seed = MovementTestData.SafeRoute(new CellCoord(1, 1), Tail, end);
            var input = Pattern(TraitCombatFixtures.Equip(seed, EntityKey.Unit_Akimbo, new LeapTraitSpec()),
                Tail, TailBossPatternPhase.Exposed);
            var result = CombatCommandCalculator.Calculate(input, Array.Empty<IMovementTileRule>());
            Assert.That(result.Accepted, Is.True, result.Reason);
            var projected = CombatCommandComposition.Project(result);
            Assert.That(projected.Characters.Single(c => c.EntityId == input.ActorId).Anchor, Is.EqualTo(end));
            Assert.DoesNotThrow(() => CellEnvironmentQuery.ValidateTailOccupancy(result, projected.Characters));
        }

        [Test]
        public void PillarFillsCliffWhileTailStillBlocksLandingUntilRetraction()
        {
            var cell = new CellCoord(6, 3);
            var cliff = PlatformTestData.Terrain(71, cell);
            var input = Pattern(PillarTestData.Input(cliff), cell, TailBossPatternPhase.Exposed);
            var result = PillarTestData.Attack(input);
            Assert.That(result.Accepted, Is.True);
            var projected = CombatCommandComposition.Project(result);
            Assert.That(((StaticTerrainFact)projected.State.Environment.Tiles.Single(t => t.Id == cliff.Id)).Kind,
                Is.EqualTo(StaticTerrainKind.FilledCliff));
            Assert.DoesNotThrow(() => CellEnvironmentQuery.ValidateTailOccupancy(result, projected.Characters));
            Assert.That(MovementRouteValidator.CanEnter(projected, cell), Is.False);
            var retracted = projected.State.With(tailBossPattern: new TailBossPatternState(projected.State.TailBossPattern.BossId));
            Assert.That(MovementRouteValidator.CanEnter(CombatCommandTestData.With(projected, state: retracted), cell), Is.True);
        }

        [Test]
        public void PlatformCannotTranslateIntoAnExposedTail()
        {
            var platform = new MovingPlatformFact(new MovingPlatformSpec(100, 1, PlatformAxis.Horizontal,
                new CellCoord(1, 1), new CellCoord(3, 1), new CellCoord(1, 1), 1));
            var input = Pattern(PlatformMotionTests.Input(platform), Tail, TailBossPatternPhase.Exposed);
            var result = CombatCommandCalculator.Advance(input, Array.Empty<IMovementTileRule>());
            var motion = result.Events.OfType<CombatPlatformMotionEvent>().Single();
            Assert.That(motion.Final.Cell, Is.EqualTo(platform.Cell));
            Assert.That(motion.Steps, Is.Empty);
        }

        [Test]
        public void DeploymentPreviewAndReinforcementCandidatesReleaseTheRetractedCell()
        {
            var seed = CombatCommandTestData.Input(empty: true);
            var deployment = seed.State.With(turn: new CombatTurnFacts(StagePhase.Deployment));
            seed = CombatCommandTestData.With(seed, state: deployment).WithIntent(CombatCommandKind.PlaceUnit, default, Tail, null, null);
            var wave = NexusReinforcementTestData.Input(NexusReinforcementTestData.Pool());
            var retracted = Pattern(wave, Tail, TailBossPatternPhase.AwaitWarning);
            var spawnCell = NexusReinforcementCalculator.Candidates(retracted).First();
            foreach (var phase in new[] { TailBossPatternPhase.Exposed, TailBossPatternPhase.AwaitWarning })
            {
                bool open = phase == TailBossPatternPhase.AwaitWarning;
                Assert.That(CombatPlacementCalculator.Preview(Pattern(seed, Tail, phase)).CanPlace, Is.EqualTo(open));
                Assert.That(NexusReinforcementCalculator.Candidates(Pattern(wave, spawnCell, phase)).Contains(spawnCell), Is.EqualTo(open));
            }
        }

        [Test]
        public void PublicationRejectsAForcedEntryEvenWhenTheUnitLeavesBeforeTheFinalSnapshot()
        {
            var input = Pattern(MovementTestData.SafeRoute(new CellCoord(1, 1), Tail), Tail, TailBossPatternPhase.Exposed);
            var actor = input.Characters.Single(c => c.EntityId == input.ActorId);
            var moved = CombatMovementCalculator.MoveTo(actor, Tail);
            var entering = new CombatCharacterEvent(CombatEventKind.Moved, actor, moved, null, null,
                CombatDamageCause.NumericDamage, new CombatMovementCause(CombatMovementAgency.Forced));
            var leaving = new CombatCharacterEvent(CombatEventKind.Moved, moved, actor);
            var baseline = CombatCommandCalculator.Reject(input, "fixture");
            var forged = new CombatCommandTransition(input, true, "", baseline.Characters, baseline.Field, input.State,
                baseline.Outcome, events: new CombatEvent[] { entering, leaving });
            Assert.Throws<InvalidOperationException>(() => CellEnvironmentQuery.ValidateTailOccupancy(forged, input.Characters));
        }

        [Test]
        public void ForcedAdmissionReadsOwnerSurvivalFromTheCurrentProjection()
        {
            var input = Pattern(MovementTestData.SafeRoute(new CellCoord(1, 1), Tail), Tail, TailBossPatternPhase.Exposed);
            var boss = input.Characters.Single(c => c.EntityId == input.State.TailBossPattern.BossId);
            var dead = CombatCommandCalculator.Hurt(boss, boss.Health.CurrentHealth);
            var projected = input.Characters.Select(c => c.EntityId == boss.EntityId ? dead : c).ToArray();
            Assert.That(AttackForcedMovement.CanEnterUnit(input, input.State.Environment, input.EnvironmentBindings,
                projected, input.State.Structures, input.ActorId, new CellCoord(1, 1), Tail), Is.True);
        }

        [Test]
        public void RetractionInvalidatesThePreviousMovementPreview()
        {
            var seed = MovementTestData.SafeRoute(new CellCoord(3, 1), new CellCoord(4, 1));
            var input = Pattern(seed, Tail, TailBossPatternPhase.Exposed);
            var rules = Array.Empty<IMovementTileRule>();
            var context = MovementContextCalculator.Capture(input, Owner.Player, rules);
            Assert.That(context, Is.Not.Null);
            var retracted = input.State.With(tailBossPattern: new TailBossPatternState(input.State.TailBossPattern.BossId));
            Assert.That(MovementContextCalculator.Matches(context, CombatCommandTestData.With(input, state: retracted),
                Owner.Player, rules), Is.False);
        }

        private static CombatCommandInput Pattern(CombatCommandInput input, CellCoord cell, TailBossPatternPhase phase)
        {
            var anchor = new CellCoord(0, 5);
            var local = (from y in Enumerable.Range(0, 3) from x in Enumerable.Range(0, 3) select new CellCoord(x, y)).ToArray();
            var boss = CombatCommandTestData.Character(99, EntityKey.Unit_Stage1Boss, anchor, Owner.Enemy)
                .WithPlacement(CharacterRuntimeArea.Field, null, anchor, Rotation4.R0, local.Select(c => anchor + c).ToArray());
            var definition = new UnitSpec(boss.CharacterKey, UnitRole.Regular, 3, 3, local, 100, MoveMethod.LiftAndPlace,
                1, CategoryKey.Boss, 0, 0, 0, Array.Empty<TraitSpec>(), UnitOwnerEligibility.EnemyOnly,
                behavior: new UnitBehaviorSpec(false, false, true, true), killReward: UnitKillRewardSpec.Excluded);
            var profiles = input.Profiles.Append(new CombatAttackProfile(definition, UnitSpecTestFactory.DefaultMethod())).ToArray();
            var state = input.State;
            var reinforcements = state.Reinforcements;
            if (reinforcements.IsEnabled)
                reinforcements = new NexusReinforcementState(boss.EntityId, reinforcements.RandomState,
                    reinforcements.Records, reinforcements.LastSpawnEnemyTurn);
            var pattern = new TailBossPatternState(boss.EntityId, phase,
                phase == TailBossPatternPhase.AwaitWarning ? (CellCoord?)null : cell);
            var withPattern = new CombatCommandState(state.BoardWidth, state.BoardHeight, state.Phase, state.Structures,
                state.Turn, state.Environment, state.EnvironmentProgress, state.WallBlocking, BattleObjective.DesignatedBoss(boss.EntityId),
                state.Allocation, state.ItemRandomState, state.Rewards, state.TraitTurn, state.MovementUndo, state.Gimmicks,
                reinforcements, state.PlayerSkill, state.LastPlatformBoundaryCount, state.ThornBombs, pattern);
            var spec = new TailBossPatternSpec(10, 5, 8, 6, 2, new[] { 80 }, Array.Empty<int>(), false, 4, 1);
            var battle = new CombatBattleFacts(8, 42, PlayerDeploymentZone.Rows(2), Array.Empty<CharacterInstanceId>(), 0,
                railCells: input.Battle?.RailCells, nexusReinforcements: input.Battle?.NexusReinforcements, tailBossPatternSpec: spec);
            return new CombatCommandInput(input.Number, input.Kind, input.ActorId, input.Aim, withPattern,
                input.Characters.Append(boss).ToArray(), profiles, input.Main, input.Owned, input.SoulCounts, input.Souls,
                input.Artifacts, input.TargetCell, input.Rotation, battle, input.ProcessingKind, input.Path,
                battleInstanceId: input.BattleInstanceId, environmentBindings: input.EnvironmentBindings,
                obstacleContents: input.ObstacleContents, expectedBattleInstanceId: input.ExpectedBattleInstanceId,
                expectedControllerTurnSequence: input.ExpectedControllerTurnSequence);
        }
    }
}
