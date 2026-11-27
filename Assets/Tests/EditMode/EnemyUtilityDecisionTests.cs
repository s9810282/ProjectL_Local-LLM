using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Tests.Core
{
    public sealed class EnemyUtilityDecisionTests
    {
        internal static readonly IMovementTileRule[] Rules = EnemyAiBenchmarkFixtures.Rules;

        [TestCase(2, 200)]
        [TestCase(1, 100)]
        [TestCase(0, 0)]
        public void FirstPlacementRiskAgreesInShortlistAndFinalHold(int lethalExits, int expected)
        {
            var origin = lethalExits == 0 ? new CellCoord(4, 3) : CellCoord.Zero;
            var input = EnemyExchangeModelTests.Arena(width: 8, height: 8, actor: origin, target: new CellCoord(4, 4), actorHealth: 5);
            var exits = new[] { lethalExits >= 1 ? new CellCoord(3, 2) : CellCoord.Zero,
                lethalExits == 2 ? new CellCoord(4, 3) : new CellCoord(0, 7) };
            input = TurnEndTerrainForecastTests.PitBoard(input, exits.Append(origin).ToArray());
            var actor = input.Characters.Single(c => c.EntityId == input.ActorId);
            var settings = EnemyDecisionReuseParityTests.Tuning(true);
            var hazard = EnemyActionCandidateTests.MakeForecast(input);
            var context = new EnemyDecisionContext(input, settings);
            using var shortlist = new EnemyActionCandidates(context, actor, hazard);
            while (!shortlist.IsComplete) shortlist.Step();
            var cache = new EnemyDecisionSideCache();
            EnemyDecision chosen = null;
            foreach (int slice in new[] { 1, 2, 31 })
            {
                var cursor = EnvironmentProgressFacts.Initial(input.State.Environment, (uint)slice);
                var varied = CombatCommandTestData.With(input, state: input.State.With(environmentProgress: cursor));
                using var session = new EnemyDecisionSession(varied, Rules, settings,
                    new EnemyDecisionDiagnostics(captureAlternatives: true), slice == 1 ? null : cache);
                Drain(session, slice);
                var record = session.Diagnostics.GetActorRecord(0);
                Assert.That(record.HoldLethal, Is.False);
                Assert.That((shortlist.HoldCheapScore, record.HoldTerms.PlayerRisk), Is.EqualTo((-(long)expected, -(long)expected)));
                TestContext.WriteLine($"partition={slice} moves={session.Diagnostics.GeneratedMoves} previews={session.Diagnostics.PreviewCalls} work={session.Diagnostics.WorkUnits}");
                chosen ??= session.Decision;
                Assert.That(session.Decision, Is.EqualTo(chosen));
            }
            Assert.That(cache.ForecastHits, Is.Positive);
        }

        [TestCase(false, EnemyDecisionKind.EndEnemyPhase)]
        [TestCase(true, EnemyDecisionKind.Move)]
        public void OnlyMoveOutOfTheCornerBeatsHoldWhenItsExitsAreLethal(bool dangerous, EnemyDecisionKind expected)
        {
            var origin = CellCoord.Up;
            var world = EnemyExchangeModelTests.Arena(width: 8, height: 8, actor: origin, target: new CellCoord(3, 2),
                actorHealth: 5, moveRange: 1);
            world = TurnEndTerrainForecastTests.PitBoard(world, origin,
                dangerous ? new CellCoord(3, 3) : new CellCoord(0, 7), dangerous ? new CellCoord(4, 3) : new CellCoord(7, 0));
            var environment = new MovementEnvironmentFacts(world.State.Environment.Tiles.Select(t =>
                t.Cell == new CellCoord(1, 1) || t.Cell == new CellCoord(0, 2)
                    ? new StaticTerrainFact(t.Id, t.Cell, StaticTerrainKind.Cliff, true, new[] { Owner.Player, Owner.Enemy }) : t).ToArray());
            world = world.WithWorld(world.State.With(environment: environment), world.Characters, world.Main, world.SoulCounts,
                world.Souls, world.EnvironmentBindings);
            var diagnostics = new EnemyDecisionDiagnostics(captureAlternatives: true);
            using var session = new EnemyDecisionSession(world, Rules, EnemyDecisionReuseParityTests.Tuning(true), diagnostics);
            Drain(session);
            var record = diagnostics.GetActorRecord(0);
            Assert.That(session.Decision.Kind, Is.EqualTo(expected), $"Hold {record.HoldTerms}; " +
                string.Join(", ", record.Candidates.Select(c => $"{c.Action.Path?.Endpoint} {c.Terms}")));
            if (dangerous) Assert.That(session.Decision.Path.Endpoint, Is.EqualTo(CellCoord.Zero));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void HiddenExitCannotChangeWorstSupportedRisk(bool addHiddenExit)
        {
            var entry = CellCoord.Zero;
            var hidden = new CellCoord(7, 0);
            var world = EnemyExchangeModelTests.Arena(width: 8, height: 8, actor: entry, target: new CellCoord(4, 4), actorHealth: 5);
            world = TurnEndTerrainForecastTests.PitBoard(world, entry, new CellCoord(4, 3), new CellCoord(0, 7));
            var visible = world.State.Environment.Tiles.Where(t => t.Cell != hidden);
            var tiles = addHiddenExit ? visible.Append(new StaticTerrainFact(201, hidden, StaticTerrainKind.Quicksand, true,
                new[] { Owner.Player })).ToArray() : visible.ToArray();
            var environment = new MovementEnvironmentFacts(tiles);
            world = world.WithWorld(world.State.With(environment: environment, environmentProgress: EnvironmentProgressFacts.Initial(environment)),
                world.Characters, world.Main, world.SoulCounts, world.Souls,
                new EnvironmentSemanticBindings(tiles.Select(t => t.Id).ToArray(), Array.Empty<long>(), Array.Empty<EntityId>()));
            var diagnostics = new EnemyDecisionDiagnostics(captureAlternatives: true);
            using var session = new EnemyDecisionSession(world, Rules, EnemyDecisionReuseParityTests.Tuning(true), diagnostics);
            Drain(session);
            Assert.That(diagnostics.GetActorRecord(0).HoldTerms.PlayerRisk, Is.EqualTo(-200));
        }

        [TestCase(false, 0)]
        [TestCase(true, 200)]
        public void StayAndUniqueExitUseOnlyTheSupportedSquare(bool hasExit, int penalty)
        {
            var input = EnemyExchangeModelTests.Arena(width: 8, height: 8, actor: CellCoord.Zero, target: new CellCoord(4, 4), actorHealth: 5);
            input = TurnEndTerrainForecastTests.PitBoard(input, hasExit ? new[] { CellCoord.Zero, new CellCoord(4, 3) } : new[] { CellCoord.Zero });
            var diagnostics = new EnemyDecisionDiagnostics(captureAlternatives: true);
            using var session = new EnemyDecisionSession(input, Rules, EnemyDecisionReuseParityTests.Tuning(true), diagnostics);
            Drain(session);
            Assert.That(diagnostics.GetActorRecord(0).HoldTerms.PlayerRisk, Is.EqualTo(-penalty));
        }

        [Test]
        public void UnobservedExitsWithoutASupportedPlacementLeaveRiskUnestimated()
        {
            var entry = new CellCoord(4, 3);
            var world = EnemyExchangeModelTests.Arena(width: 8, height: 8, actor: entry, target: new CellCoord(4, 4), actorHealth: 5);
            var pit = new StaticTerrainFact(51, entry, StaticTerrainKind.Quicksand, true, new[] { Owner.Enemy });
            world = HighGroundMovementTests.TerrainInput(world, pit);
            var actor = world.Characters.Single(c => c.EntityId == world.ActorId);
            var context = new EnemyDecisionContext(world, EnemyDecisionReuseParityTests.Tuning(true));
            EnemyThreatField threat = null;
            foreach (var _ in context.ThreatSteps(value => threat = value)) { }
            var forecast = EnemyActionCandidateTests.MakeForecast(world).Evaluate(actor, Array.Empty<CellCoord>(), entry).FirstPlacement;
            var view = threat.AtFirstPlacement(actor, entry, forecast, out var exits);
            Assert.That(threat.Evaluate(actor, entry).IsLethal, Is.True);
            Assert.That(exits.Outcomes, Is.Empty);
            Assert.That(view.Gaps.HasFlag(CombatAssessmentGap.UnknownPosition), Is.True);
            var facts = new EnemyScoreFacts(view.Gaps, placementThreats: exits);
            Assert.That(EnemyUtilityScorer.PlayerRisk(facts, EnemyScoreWeights.From(context.Settings)), Is.Zero);
        }

        [Test]
        public void TwoTerminalVentRollsLeaveOneThirdOfThePlayerRisk()
        {
            var main = new CellCoord(4, 4);
            var world = EnemyExchangeModelTests.Arena(width: 8, height: 8, actor: CellCoord.Zero, target: main, actorHealth: 5);
            world = TurnEndTerrainForecastTests.PitBoard(world, CellCoord.Zero, new CellCoord(4, 3));
            var rolls = new[] { new FumaroleRoll(1, 0), new FumaroleRoll(100, 0), new FumaroleRoll(100, 0) };
            var environment = new MovementEnvironmentFacts(world.State.Environment.Tiles.Select(t => t.Cell == main
                ? new StaticTerrainFact(t.Id, main, StaticTerrainKind.Fumarole, true, new[] { Owner.Player, Owner.Enemy },
                    endOccupancy: TurnEndTerrainDefinition.ForFumarole(rolls)) : t).ToArray());
            world = world.WithWorld(world.State.With(environment: environment), world.Characters, world.Main, world.SoulCounts,
                world.Souls, world.EnvironmentBindings);
            var diagnostics = new EnemyDecisionDiagnostics(captureAlternatives: true);
            using var session = new EnemyDecisionSession(world, Rules, EnemyDecisionReuseParityTests.Tuning(true), diagnostics);
            Drain(session);
            Assert.That(diagnostics.GetActorRecord(0).HoldTerms.PlayerRisk, Is.EqualTo(-66));
        }

        // 추정 평가 공격(처치 연쇄 보유 플레이어가 있으면 늘 추정)도 멀리 있는 분기공 값을 치르지 않는다.
        // 적 AI 행동 배치 불확실 설계(2챕터 적 무공격 원인): 옛 판정은 이 공격에 −1200을 매겨 진영을 끝냈다.
        [TestCase(false)]
        [TestCase(true)]
        public void EstimatedAttackIsNotChargedForDistantVents(bool killChainHolder)
        {
            var world = WithVent(EnemyExchangeModelTests.Arena(actor: new CellCoord(3, 2), target: new CellCoord(4, 2)), new CellCoord(8, 4));
            if (killChainHolder) world = TraitCombatFixtures.Equip(world, EntityKey.Unit_MainCharacter, new KillChainAttackTraitSpec());
            var diagnostics = new EnemyDecisionDiagnostics(captureAlternatives: true);
            using var session = new EnemyDecisionSession(world, Rules, EnemyDecisionSettings.Default, diagnostics);
            Drain(session);
            Assert.That(session.Decision.Kind, Is.EqualTo(EnemyDecisionKind.Attack));
            var record = diagnostics.GetActorRecord(0);
            var attack = record.Candidates.First(c => c.Action.Kind == EnemyDecisionKind.Attack);
            Assert.That(attack.Terms.Hazard, Is.EqualTo(record.HoldTerms.Hazard));
            var actual = CombatCommandCalculator.AdvancePrepared(world, session.Decision, Rules);
            Assert.That(actual.Accepted, Is.True, actual.Reason);
        }

        private static CombatCommandInput WithVent(CombatCommandInput world, CellCoord cell)
        {
            var tiles = new[]
            {
                new StaticTerrainFact(61, cell, StaticTerrainKind.Fumarole, true, new[] { Owner.Player, Owner.Enemy },
                    endOccupancy: TurnEndTerrainDefinition.ForFumarole(new[] { new FumaroleRoll(10, 0), new FumaroleRoll(20, 0), new FumaroleRoll(30, 0) }))
            };
            var environment = new MovementEnvironmentFacts(tiles);
            return world.WithWorld(world.State.With(environment: environment, environmentProgress: EnvironmentProgressFacts.Initial(environment, 37)),
                world.Characters, world.Main, world.SoulCounts, world.Souls,
                new EnvironmentSemanticBindings(tiles.Select(t => t.Id).ToArray(), Array.Empty<long>(), Array.Empty<EntityId>()));
        }

        [Test]
        public void WarnedRockfallPricesTheRecoveredActorAtTheExit()
        {
            var cell = new CellCoord(4, 3);
            var input = EnemyHazardForecastTests.WithFragileHolder(EnemyCombinedHazardAssessmentTests.Input(
                new RockfallGimmickSpec(maximumHealthLossPercent: 20)));
            input = CombatCommandTestData.With(input, characters: input.Characters
                .Where(c => c.Owner == Owner.Player || c.EntityId == input.ActorId)
                .Select(c => c.EntityId.Value == 1 ? c.With(stats: c.Stats.With(attackPower: 10)) : c).ToArray());
            input = TurnEndTerrainForecastTests.PitBoard(input, cell, new CellCoord(2, 3));
            var actor = input.Characters.Single(c => c.EntityId == input.ActorId);
            var forecast = EnemyActionCandidateTests.MakeForecast(input).Evaluate(actor, Array.Empty<CellCoord>(), cell);
            Assert.That(forecast.FirstPlacement.Complete, Is.True);
            Assert.That(forecast.FirstPlacement.Placements.Single().Actor.Health.CurrentHealth, Is.EqualTo(100));
            var diagnostics = new EnemyDecisionDiagnostics(captureAlternatives: true);
            using var session = new EnemyDecisionSession(input, Rules, EnemyDecisionReuseParityTests.Tuning(true), diagnostics);
            Drain(session);
            var terms = diagnostics.GetActorRecord(0).HoldTerms;
            Assert.That((terms.PlayerRisk, terms.NextTurn), Is.EqualTo((-20L, 0L)));
        }

        [Test]
        public void MixedExitsReduceMoveUtilityInBothPassesWithoutFilteringTheMove()
        {
            var landing = CellCoord.Zero;
            var input = EnemyExchangeModelTests.Arena(width: 8, height: 8, actor: CellCoord.Up,
                target: new CellCoord(4, 4), actorHealth: 5, moveRange: 1);
            var settings = EnemyDecisionReuseParityTests.Tuning(true);
            (long Cheap, long Final) Scores(CellCoord exit)
            {
                var world = TurnEndTerrainForecastTests.PitBoard(input, landing, new CellCoord(0, 7), exit);
                var actor = world.Characters.Single(c => c.EntityId == world.ActorId);
                var hazard = EnemyActionCandidateTests.MakeForecast(world);
                using var candidates = new EnemyActionCandidates(new EnemyDecisionContext(world, settings), actor, hazard);
                while (!candidates.IsComplete) candidates.Step();
                var diagnostics = new EnemyDecisionDiagnostics(captureAlternatives: true);
                using var session = new EnemyDecisionSession(world, Rules, settings, diagnostics);
                Drain(session);
                var move = diagnostics.GetActorRecord(0).Candidates.Single(c => c.Action.Path?.Endpoint == landing);
                Assert.That(move.Lethal, Is.False);
                return (candidates.CheapScores.Single(s => s.cell == landing).score, move.Terms.PlayerRisk);
            }
            var safe = Scores(new CellCoord(7, 0));
            var mixed = Scores(new CellCoord(4, 3));
            Assert.That((mixed.Cheap - safe.Cheap, mixed.Final - safe.Final), Is.EqualTo((-100L, -100L)));
        }

        [TestCase("N5", "Attack/")]
        [TestCase("N8", "UtilityFollowup/Attack/")]
        public void RepeatedWorkPhaseReusesDiagnosticLabel(string fixture, string prefix)
        {
            using var session = new EnemyDecisionSession(EnemyAiBenchmarkFixtures.Build(fixture, 1), Rules, EnemyDecisionSettings.Default);
            string previous = session.WorkPhase;
            while (!session.IsReady && session.WorkVersion < 100000)
            {
                session.Step();
                string current = session.WorkPhase;
                if (current.StartsWith(prefix, StringComparison.Ordinal) && current == previous)
                {
                    Assert.That(current, Is.SameAs(previous));
                    return;
                }
                previous = current;
            }
            Assert.Fail("No consecutive observations of the same phase.");
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(31)]
        public void DueRailEscapeBeatsAvailableAttackAcrossSlices(int slice)
        {
            var input = RailInput();
            var actor = input.Characters[0];
            var forecast = EnemyActionCandidateTests.MakeForecast(input);
            Assert.That(forecast.Evaluate(actor, Array.Empty<CellCoord>(), actor.Anchor.Value).KnownHpLoss,
                Is.EqualTo(actor.Health.CurrentHealth));
            using var session = new EnemyDecisionSession(input, Rules, EnemyDecisionSettings.Default);
            Drain(session, slice);
            Assert.That(session.Decision.Kind, Is.EqualTo(EnemyDecisionKind.Move));
            Assert.That(session.Decision.Path.Endpoint.X, Is.Not.EqualTo(1));
            var actual = CombatCommandCalculator.AdvancePrepared(input, session.Decision, Rules);
            Assert.That(actual.Accepted, Is.True, actual.Reason);
        }

        [Test]
        public void GuaranteedWinIsNotFilteredByDueRailExposure()
        {
            // 레일 위에 서 있어도 이번 공격으로 메인을 처치해 이기면 피하지 않고 공격한다(적 AI 근간 개편 계획 규칙 4-2).
            // 숨은 환경 공백은 늘 붙으므로 승리 확정을 막지 않는다(사용자 결정 2026-11-22, EnemyScoreFacts.IsObservablyComplete).
            // 옛 시험(IncompleteTerminalProjectionKeepsDueRailExposure)은 반대로 피하기를 기대했다.
            var input = RailInput(targetIsMain: true);
            using var session = new EnemyDecisionSession(input, Rules, EnemyDecisionSettings.Default);
            Drain(session);
            Assert.That(session.Decision.Kind, Is.EqualTo(EnemyDecisionKind.Attack));
            var actual = CombatCommandCalculator.AdvancePrepared(input, session.Decision, Rules);
            Assert.That(actual.Accepted, Is.True, actual.Reason);
            Assert.That(actual.Outcome.Outcome, Is.EqualTo(StageOutcome.Defeat));
        }

        [Test]
        public void ActualAcceptedMainKillSettlesBeforeLaterGimmick()
        {
            var input = RailInput(targetIsMain: true, dueRail: false);
            using var session = new EnemyDecisionSession(input, Rules, EnemyDecisionSettings.Default);
            Drain(session);
            Assert.That(session.Decision.Kind, Is.EqualTo(EnemyDecisionKind.Attack));
            var actual = CombatCommandCalculator.AdvancePrepared(input, session.Decision, Rules);
            Assert.That(actual.Accepted, Is.True, actual.Reason);
            Assert.That(actual.Outcome.Outcome, Is.EqualTo(StageOutcome.Defeat));
        }

        [Test]
        public void MandatoryTauntBeatsSaferEscapeAndHold()
        {
            var input = TraitCombatFixtures.Equip(RailInput(), EntityKey.Unit_Akimbo, new TauntTraitSpec(8, 10));
            using var session = new EnemyDecisionSession(input, Rules, EnemyDecisionSettings.Default);
            Drain(session);
            Assert.That(session.Decision.Kind, Is.EqualTo(EnemyDecisionKind.Attack));
            Assert.That(session.Decision.TauntSourceId, Is.EqualTo(input.Characters[1].EntityId));
        }

        [Test]
        public void MovedActorWithNoUsefulAttackHoldsAndEndsExactlyOnce()
        {
            var input = EnemyMovementPathTests.Input(targetCell: new CellCoord(4, 1));
            var actor = input.Characters[0].With(actionUse: UnitActionUse.Moved);
            input = CombatCommandTestData.With(input, characters: new[] { actor, input.Characters[1], input.Characters[2] });
            using var session = new EnemyDecisionSession(input, Rules, EnemyDecisionSettings.Default);
            Drain(session);
            Assert.That(session.Decision.Kind, Is.EqualTo(EnemyDecisionKind.EndEnemyPhase));
            var result = CombatCommandCalculator.AdvanceUtility(input, Rules);
            Assert.That(result.Accepted, Is.True, result.Reason);
            Assert.That(result.Events.Count(e => e.Kind == CombatEventKind.EnemyPhaseEnded), Is.EqualTo(1));
            Assert.That(result.Events.Any(e => e.Kind == CombatEventKind.Moved), Is.False);
            Assert.That(input.Characters[0].ActionUse, Is.EqualTo(UnitActionUse.Moved));
        }

        [Test]
        public void SafeApproachUsesActualNewFactsAndThenAttacks()
        {
            var input = Approach();
            var move = CombatCommandCalculator.AdvanceUtility(input, Rules);
            Assert.That(move.Accepted, Is.True, move.Reason);
            Assert.That(move.Events.Any(e => e.Kind == CombatEventKind.Moved), Is.True);
            var next = CombatCommandComposition.Project(move);
            Assert.That(next.Characters.Single(c => c.EntityId == input.ActorId).ActionUse, Is.EqualTo(UnitActionUse.Moved));
            using var session = new EnemyDecisionSession(next, Rules, EnemyDecisionSettings.Default);
            Drain(session);
            Assert.That(session.Decision.Kind, Is.EqualTo(EnemyDecisionKind.Attack));
            Assert.That(session.Decision.ActorId, Is.EqualTo(input.ActorId));
        }

        [Test]
        public void LowerEntityIdActsBeforeAnotherPreferableActor()
        {
            var input = EnemyMovementPathTests.Input(targetCell: new CellCoord(2, 1));
            var second = CombatCommandTestData.Character(3, EntityKey.Unit_Demon, new CellCoord(3, 4), Owner.Enemy, 10);
            input = CombatCommandTestData.With(input, characters: new[] { second }.Concat(input.Characters).ToArray());
            using var session = new EnemyDecisionSession(input, Rules, EnemyDecisionSettings.Default);
            Drain(session);
            Assert.That(session.Decision.ActorId, Is.EqualTo(input.ActorId));
        }

        [TestCase("N5")]
        [TestCase("X8")]
        [TestCase("H8")]
        public void UnobservedRngCursorsDoNotChangeChoice(string fixture)
        {
            var source = EnemyAiBenchmarkFixtures.Build(fixture, 1);
            var progress = source.State.EnvironmentProgress;
            var changed = CombatCommandTestData.With(source, state: source.State.With(itemRandomState: 9751,
                environmentProgress: new EnvironmentProgressFacts(progress.NextObjectEntryOrdinal, progress.NextSourceId, 9187)));
            string before = EnemyAiBenchmarkFixtures.Describe(changed, true);
            using var a = new EnemyDecisionSession(source, Rules, EnemyDecisionSettings.Default);
            using var b = new EnemyDecisionSession(changed, Rules, EnemyDecisionSettings.Default);
            Drain(a, 2);
            Drain(b, 31);
            Assert.That(b.Decision, Is.EqualTo(a.Decision));
            Assert.That(b.Diagnostics.PreviewCalls, Is.EqualTo(a.Diagnostics.PreviewCalls));
            Assert.That(EnemyAiBenchmarkFixtures.Describe(changed, true), Is.EqualTo(before));
        }

        internal static CombatCommandInput Approach()
        {
            var input = EnemyMovementPathTests.Input(actorCell: new CellCoord(0, 0), targetCell: new CellCoord(3, 0));
            var actor = input.Characters[0];
            return CombatCommandTestData.With(input, characters: new[] { actor.With(stats: actor.Stats.With(moveRange: 2)),
                input.Characters[1], input.Characters[2] });
        }

        internal static CombatCommandInput RailInput(bool targetIsMain = false, bool dueRail = true)
        {
            var targetCell = new CellCoord(2, 1);
            var source = EnemyMovementPathTests.Input(targetCell: targetCell);
            var characters = targetIsMain
                ? new[] { source.Characters[0], CombatCommandTestData.With(source.Characters[2], position: targetCell)
                    .With(health: new ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.HealthStateSnapshot(1, 100)) }
                : source.Characters;
            var specs = new StageGimmickSpec[] { new RailwayGimmickSpec(dueRail ? 1 : 4, 5) };
            var rails = Enumerable.Range(0, 5).Select(y => new CellCoord(1, y)).ToArray();
            var battle = new CombatBattleFacts(10, 1, 0, 0, Array.Empty<CharacterInstanceId>(), 0, rails, specs);
            return new CombatCommandInput(source.Number, source.Kind, source.ActorId, source.Aim,
                StageGimmickComposition.Initialize(source.State, specs), characters, source.Profiles, source.Main,
                source.Owned, source.SoulCounts, source.Souls, source.Artifacts, battle: battle, processingKind: CombatProcessingKind.Advance);
        }

        internal static void Drain(EnemyDecisionSession session, int slice = 31)
        {
            for (int i = 0; !session.IsReady && i < 500_000; i += slice)
                for (int step = 0; step < slice && !session.IsReady; step++) session.Step();
            Assert.That(session.IsReady, Is.True);
        }
    }
}
