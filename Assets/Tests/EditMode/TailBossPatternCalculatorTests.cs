using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Tests.Core
{
    public sealed class TailBossPatternCalculatorTests
    {
        private static readonly EntityId Boss = new(2);
        private static readonly CellCoord Center = new(3, 4);

        [Test]
        public void WarningShatterExposureRetractionAndNextWarningFollowTheControllerStarts()
        {
            var firstPlayer = Settle(Input(TailBossPatternPhase.AwaitWarning, 0), Owner.Player);
            var warning = new TailBossPatternCalculator(firstPlayer.Input);
            Assert.That(warning.BeginTurn(firstPlayer, Center), Is.EqualTo(TailBossPatternAction.Warn));
            Assert.That(warning.BeginTurn(firstPlayer, CellCoord.Zero), Is.EqualTo(TailBossPatternAction.None));
            Assert.That(warning.State.LockedCenter, Is.EqualTo(Center));
            var warningProposal = warning.WithPatternFacts(firstPlayer);
            Assert.Throws<InvalidOperationException>(() => CombatChangeEvidenceReader.ReadAll(warningProposal));

            var firstEnemy = Next(warningProposal, Owner.Enemy);
            var shatter = new TailBossPatternCalculator(firstEnemy.Input);
            Assert.That(shatter.BeginTurn(firstEnemy), Is.EqualTo(TailBossPatternAction.TerrainShatter));
            Assert.That(shatter.State.Phase, Is.EqualTo(TailBossPatternPhase.Warning));
            Assert.That(shatter.BeginTurn(firstEnemy), Is.EqualTo(TailBossPatternAction.None));

            var shatterStart = firstEnemy.Events.OfType<CombatTurnEvent>().Single();
            Assert.Throws<InvalidOperationException>(() => shatter.CompleteTerrainShatter(firstEnemy, shatterStart));
            var begun = shatter.WithPatternFacts(firstEnemy);
            var resolved = ResolveCliff(CombatCommandComposition.Project(begun));
            var combined = CombatCommandComposition.Merge(firstEnemy.Input, new[] { begun, resolved });
            Assert.Throws<InvalidOperationException>(() => shatter.CompleteTerrainShatter(combined, shatterStart));
            shatter.CompleteTerrainShatter(resolved, resolved.Events.Single());
            var exposure = shatter.WithPatternFacts(combined);
            Assert.That(shatter.State.Phase, Is.EqualTo(TailBossPatternPhase.Exposed));
            Assert.That(exposure.Events.OfType<CombatTailBossPatternStateEvent>().Count(), Is.EqualTo(2));

            var secondPlayer = Next(exposure, Owner.Player);
            var preserve = new TailBossPatternCalculator(secondPlayer.Input);
            Assert.That(preserve.BeginTurn(secondPlayer), Is.EqualTo(TailBossPatternAction.None));
            Assert.That(preserve.State.LockedCenter, Is.EqualTo(Center));
            Assert.That(preserve.State.LastProcessedControllerTurnSequence, Is.EqualTo(3));
            Assert.That(preserve.State.ExposureSequence, Is.EqualTo(2));

            var secondEnemy = Next(preserve.WithPatternFacts(secondPlayer), Owner.Enemy);
            var retract = new TailBossPatternCalculator(secondEnemy.Input);
            Assert.That(retract.BeginTurn(secondEnemy), Is.EqualTo(TailBossPatternAction.Retract));
            Assert.That(retract.State.LockedCenter, Is.Null);

            var nextPlayer = Next(retract.WithPatternFacts(secondEnemy), Owner.Player);
            var next = new TailBossPatternCalculator(nextPlayer.Input);
            Assert.That(next.BeginTurn(nextPlayer, Center), Is.EqualTo(TailBossPatternAction.Warn));
            Assert.That(next.State.LastProcessedControllerTurnSequence, Is.EqualTo(5));
        }

        [TestCase(null, false)]
        [TestCase(4, true)]
        public void MissingOrBlockedCenterKeepsTheSecondEnemySweepBoundary(int? centerRow, bool blocked)
        {
            var center = centerRow.HasValue ? new CellCoord(3, centerRow.Value) : (CellCoord?)null;
            var firstEnemy = Settle(Input(TailBossPatternPhase.Warning, 1, center, mask: 1, pending: true), Owner.Enemy);
            var cancel = new TailBossPatternCalculator(firstEnemy.Input);
            Assert.That(cancel.BeginTurn(firstEnemy, lockedCenterBlocked: blocked), Is.EqualTo(TailBossPatternAction.None));
            Assert.That(cancel.State.Phase, Is.EqualTo(TailBossPatternPhase.Exposed));
            Assert.That(cancel.State.LockedCenter, Is.Null);
            Assert.That(cancel.State.PendingSweep, Is.True);

            var secondPlayer = Next(cancel.WithPatternFacts(firstEnemy), Owner.Player);
            var preserve = new TailBossPatternCalculator(secondPlayer.Input);
            Assert.That(preserve.BeginTurn(secondPlayer), Is.EqualTo(TailBossPatternAction.None));
            var secondEnemy = Next(preserve.WithPatternFacts(secondPlayer), Owner.Enemy);
            var sweep = new TailBossPatternCalculator(secondEnemy.Input);
            Assert.That(sweep.BeginTurn(secondEnemy), Is.EqualTo(TailBossPatternAction.Sweep));
            Assert.That(sweep.State.PendingSweep, Is.False);
        }

        [Test]
        public void PublishingThresholdCannotChangeTheExposureSequence()
        {
            var seed = Input(TailBossPatternPhase.Exposed, 3, Center, health: 85);
            var pattern = new TailBossPatternState(Boss, TailBossPatternPhase.Exposed, Center, 0, false, 3, 2);
            var input = CombatCommandTestData.With(seed, state: seed.State.With(tailBossPattern: pattern));
            var proposal = new TailBossPatternCalculator(input).WithPatternFacts(Settle(input, health: new[] { 45 }));
            var change = proposal.Events.OfType<CombatTailBossPatternStateEvent>().Single();
            Assert.That(change.Final.ExposureSequence, Is.EqualTo(2));
            TerrainShatterEvidenceValidator.Validate(proposal);
            var swapped = new TailBossPatternState(Boss, pattern.Phase, Center, change.Final.ConsumedThresholdMask, true, 3, 3);
            var forged = CombatCommandComposition.WithEvents(proposal, proposal.Events.Select(e => ReferenceEquals(e, change)
                ? new CombatTailBossPatternStateEvent(pattern, swapped, change.Cause) : e).ToArray())
                .WithFinalState(proposal.FinalState.With(tailBossPattern: swapped));
            Assert.Throws<InvalidOperationException>(() => TerrainShatterEvidenceValidator.Validate(forged));
        }

        [Test]
        public void UsesConfiguredMaximumAndRecordsCrossingsEvenWhenTheBossRecovers()
        {
            var input = Input(TailBossPatternPhase.AwaitWarning, 0, health: 85, maximumWithModifiers: 120);
            var settled = Settle(input, health: new[] { 45, 90, 29 }, reverseExecutions: true);
            var pattern = new TailBossPatternCalculator(input);
            var proposal = pattern.WithPatternFacts(settled);
            var changes = proposal.Events.OfType<CombatTailBossPatternStateEvent>().ToArray();

            Assert.That(changes.Select(c => c.Final.ConsumedThresholdMask), Is.EqualTo(new uint[] { 3, 7 }));
            Assert.That(pattern.State.PendingSweep, Is.True);
            Assert.That(pattern.State.ConsumedThresholdMask, Is.EqualTo(7));
            Assert.That(input.State.TailBossPattern.ConsumedThresholdMask, Is.Zero);
            Assert.That(proposal.FinalState.TailBossPattern, Is.SameAs(pattern.State));
        }

        [Test]
        public void StartSettlementReservesThisSweepAndMergedEvidenceCannotReserveItTwice()
        {
            var input = Input(TailBossPatternPhase.Exposed, 3, Center, health: 85);
            var beforeSweep = Settle(input, Owner.Enemy, new[] { 45 });
            var pattern = new TailBossPatternCalculator(input);
            Assert.That(pattern.BeginTurn(beforeSweep), Is.EqualTo(TailBossPatternAction.Sweep));
            Assert.That(pattern.State.ConsumedThresholdMask, Is.EqualTo(3));
            Assert.That(pattern.State.PendingSweep, Is.False);

            var step = pattern.WithPatternFacts(beforeSweep);
            var reaction = Settle(CombatCommandComposition.Project(step), health: new[] { 25 });
            var merged = CombatCommandComposition.Merge(input, new[] { step, reaction });
            var proposal = pattern.WithPatternFacts(merged);
            Assert.That(pattern.State.ConsumedThresholdMask, Is.EqualTo(7));
            Assert.That(pattern.State.PendingSweep, Is.True);
            Assert.That(proposal.Events.OfType<CombatTailBossPatternStateEvent>().Count(), Is.EqualTo(3));
            Assert.That(pattern.WithPatternFacts(proposal).Events, Is.EqualTo(proposal.Events));
        }

        [Test]
        public void RejectedCompositionLeavesThePendingSweepAndThresholdsRetryable()
        {
            var input = Input(TailBossPatternPhase.Exposed, 3, Center, health: 85);
            var beforeSweep = Settle(input, Owner.Enemy, new[] { 45 });
            var pattern = new TailBossPatternCalculator(input);
            Assert.That(pattern.BeginTurn(beforeSweep), Is.EqualTo(TailBossPatternAction.Sweep));
            var prefix = pattern.WithPatternFacts(beforeSweep);
            var continuationInput = CombatCommandComposition.Project(prefix);

            var foreignEvents = prefix.Events.Select(fact => fact is CombatTailBossPatternStateEvent change
                ? new CombatTailBossPatternStateEvent(change.Expected, change.Final, change.Cause) : fact).ToArray();
            var foreignPrefix = CombatCommandComposition.WithEvents(prefix, foreignEvents);
            var foreignReaction = Settle(continuationInput, health: new[] { 25 });
            var invalid = CombatCommandComposition.Merge(input, new[] { foreignPrefix, foreignReaction });
            Assert.Throws<InvalidOperationException>(() => pattern.WithPatternFacts(invalid));
            Assert.That(pattern.State.ConsumedThresholdMask, Is.EqualTo(3));
            Assert.That(pattern.State.PendingSweep, Is.False);

            var accepted = CombatCommandComposition.Merge(input, new[] { prefix, Settle(continuationInput, health: new[] { 35 }) });
            var proposal = pattern.WithPatternFacts(accepted);
            Assert.That(proposal.FinalState.TailBossPattern.ConsumedThresholdMask, Is.EqualTo(3));
            Assert.That(proposal.FinalState.TailBossPattern.PendingSweep, Is.False);
        }

        [Test]
        public void TerminalReactionCancelsExposureAndPreemptsTheTurnDecision()
        {
            var input = Input(TailBossPatternPhase.Exposed, 3, Center, mask: 1, pending: true, health: 50);
            var start = Settle(input, Owner.Enemy, new[] { 0 });
            var pattern = new TailBossPatternCalculator(input);
            Assert.That(pattern.BeginTurn(start), Is.EqualTo(TailBossPatternAction.None));
            Assert.That(pattern.State.Phase, Is.EqualTo(TailBossPatternPhase.Finished));
            Assert.That(pattern.State.PendingSweep, Is.False);
            Assert.That(pattern.State.LockedCenter, Is.Null);
            Assert.That(pattern.WithPatternFacts(start).Events.OfType<CombatTailBossPatternStateEvent>().Last().Cause,
                Is.SameAs(start.Events.OfType<CombatOutcomeEvent>().Single()));
        }

        [Test]
        public void RejectedInputAndPreviewCannotProducePatternChanges()
        {
            var input = Input(TailBossPatternPhase.Exposed, 3, Center, health: 85);
            var pattern = new TailBossPatternCalculator(input);
            var rejected = CombatCommandCalculator.Reject(input, "fixture rejection");
            Assert.That(pattern.BeginTurn(rejected), Is.EqualTo(TailBossPatternAction.None));
            Assert.That(pattern.WithPatternFacts(rejected), Is.SameAs(rejected));

            var previewMethod = typeof(CombatCommandInput).GetMethod("ForSkillForecast", BindingFlags.Instance | BindingFlags.NonPublic);
            var previewInput = (CombatCommandInput)previewMethod.Invoke(input,
                new object[] { new PlayerSkillRequest(Array.Empty<CellCoord>()) });
            var forecast = Settle(previewInput, Owner.Enemy, new[] { 45 });
            Assert.That(pattern.BeginTurn(forecast), Is.EqualTo(TailBossPatternAction.None));
            Assert.That(pattern.WithPatternFacts(forecast), Is.SameAs(forecast));
            Assert.That(pattern.State, Is.SameAs(input.State.TailBossPattern));
        }

        internal static CombatCommandInput Input(TailBossPatternPhase phase, long sequence, CellCoord? center = null,
            uint mask = 0, bool pending = false, int health = 100, int maximumWithModifiers = 100)
        {
            var seed = CombatCommandTestData.Input(empty: true);
            var boss = CombatCommandTestData.Character(2, EntityKey.Unit_Demon, new CellCoord(4, 3), Owner.Enemy)
                .WithHealth(new HealthStateSnapshot(health, maximumWithModifiers));
            var configured = new TailBossPatternSpec(10, 5, 8, 6, 2, new[] { 80, 50, 30, 10 },
                Array.Empty<int>(), false, 4, 1);
            var battle = new CombatBattleFacts(8, 42, 2, 0, Array.Empty<CharacterInstanceId>(), 0, tailBossPatternSpec: configured);
            var state = new CombatCommandState(8, 8, CombatFlowPhase.Automatic, seed.State.Structures,
                new CombatTurnFacts(StagePhase.Combat, CombatControllerPhase.StartingPlayer, sequence),
                environmentProgress: EnvironmentProgressFacts.Initial(MovementEnvironmentFacts.Empty, 42),
                objective: BattleObjective.DesignatedBoss(Boss),
                tailBossPattern: new TailBossPatternState(Boss, phase, center, mask, pending, sequence));
            return new CombatCommandInput(1, seed.Kind, seed.ActorId, seed.Aim, state, seed.Characters.Append(boss).ToArray(),
                seed.Profiles, seed.Main, seed.Owned, seed.SoulCounts, seed.Souls, seed.Artifacts, battle: battle, battleInstanceId: 1);
        }

        private static CombatCommandTransition Next(CombatCommandTransition previous, Owner side) =>
            Settle(CombatCommandComposition.Project(previous), side);

        private static CombatCommandTransition Settle(CombatCommandInput input, Owner? start = null, int[] health = null,
            bool reverseExecutions = false)
        {
            var events = new List<CombatEvent>();
            var executions = new List<CombatHealthExecution>();
            var before = input.Characters.Single(c => c.EntityId == Boss);
            var current = before;
            var state = input.State;
            if (start.HasValue)
            {
                bool player = start == Owner.Player;
                var turn = new CombatTurnFacts(StagePhase.Combat,
                    player ? CombatControllerPhase.Player : CombatControllerPhase.Enemy, state.Turn.ControllerTurnSequence + 1);
                events.Add(new CombatTurnEvent(CombatEventKind.ControllerTurnStarted, EntityId.Empty, state.Turn, turn));
                state = state.With(turn: turn, phase: player ? CombatFlowPhase.PlayerInput : CombatFlowPhase.Automatic);
            }
            foreach (int value in health ?? Array.Empty<int>())
            {
                var after = current.WithHealth(new HealthStateSnapshot(value, current.Health.MaxHealth));
                var occurrence = new CombatCharacterEvent(value == 0 ? CombatEventKind.Died : CombatEventKind.HealthChanged,
                    current, after);
                events.Add(occurrence);
                int difference = current.Health.CurrentHealth - value;
                var source = (CombatHealthSource)Activator.CreateInstance(typeof(CombatHealthSource),
                    BindingFlags.Instance | BindingFlags.NonPublic, null,
                    new object[] { CombatHealthOperationKind.Lifecycle, null, null, occurrence, null, null, null }, null);
                CombatHealthRecording.Add(executions, Boss, current.Health, after.Health, source, occurrence,
                    loss: Math.Max(difference, 0), recovery: Math.Max(-difference, 0));
                current = after;
            }
            if (reverseExecutions) executions.Reverse();
            var outcome = new StageOutcomeSnapshot(StageOutcome.InProgress, StageOutcomeReason.None);
            if (current.Health.IsDead)
            {
                outcome = new StageOutcomeSnapshot(StageOutcome.Victory, StageOutcomeReason.DesignatedBossDefeated);
                events.Add(new CombatOutcomeEvent(outcome));
                state = state.With(phase: CombatFlowPhase.Finished);
            }
            var changes = new CharacterChanges(ReferenceEquals(before, current) ? Array.Empty<CharacterStateChange>() :
                new[] { new CharacterStateChange(before, current) }, Array.Empty<SoulCountChange>());
            return new CombatCommandTransition(input, true, "", changes, new SoulFieldChange(input.Souls, input.Souls),
                state, outcome, events: events, healthExecutions: executions);
        }

        private static CombatCommandTransition ResolveCliff(CombatCommandInput before)
        {
            var cliff = new StaticTerrainFact(1, Center, StaticTerrainKind.Cliff, true, new[] { Owner.Player, Owner.Enemy });
            var landingChoice = new CombatEnvironmentRandomEvent(42, 1083814273, 2, 1);
            var environment = new MovementEnvironmentFacts(new[] { cliff });
            var bindings = new EnvironmentSemanticBindings(new[] { cliff.Id }, Array.Empty<long>(), Array.Empty<EntityId>());
            var state = before.State.With(environment: environment,
                environmentProgress: EnvironmentProgressFacts.Initial(environment, landingChoice.FinalState));
            return new CombatCommandTransition(before, true, "",
                new CharacterChanges(Array.Empty<CharacterStateChange>(), Array.Empty<SoulCountChange>()),
                new SoulFieldChange(before.Souls, before.Souls), state, new StageOutcomeSnapshot(StageOutcome.InProgress, StageOutcomeReason.None),
                events: new[] { landingChoice }, environmentBindings: new EnvironmentBindingsChange(before.EnvironmentBindings, bindings));
        }
    }
}
