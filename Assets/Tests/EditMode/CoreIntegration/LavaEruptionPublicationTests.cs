using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using ProjectL.Systems.DataBaseSystem;
using ProjectL.Systems.DataBaseSystem.Data.Common;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Combat;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CombatSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Tests.CoreIntegration
{
    public sealed class LavaEruptionPublicationTests
    {
        [Test]
        public void AuthoringIsDisabledByDefaultAndMapsEveryTuningValue()
        {
            using var fixture = new CoreAuthoringFixture();
            var stage = fixture.Create<CombatStageData>();
            Assert.That(((CombatStageDetail)stage.GetData()).LavaEruption, Is.Null);
            var settings = new LavaEruptionGimmickAuthoring();
            CoreAuthoringFixture.Set(settings, "enabled", true);
            var fields = new[] { "cycleControllerTurns", "warningLeadControllerTurns", "minimumCrossCount", "maximumCrossCount",
                "landingRadius", "maximumHealthLossPercent", "attackMultiplierPercent", "attackWindowOwnTurns" };
            var values = new[] { 4, 1, 2, 2, 2, 20, 150, 2 };
            for (int i = 0; i < fields.Length; i++) CoreAuthoringFixture.Set(settings, fields[i], values[i]);
            CoreAuthoringFixture.Set(stage, "lavaEruption", settings);
            var data = ((CombatStageDetail)stage.GetData()).LavaEruption;
            Assert.That(data, Is.Not.SameAs(((CombatStageDetail)stage.GetData()).LavaEruption));
            var database = new CoreIntegrationTestData(ConfiguredMovementBattle.Config);
            database.SetStage(new StageRootData(1101, 1, StageMapRole.Regular,
                new CombatStageDetail(42, "field", 1, 0, 1, Array.Empty<EntityPlacement>(), Array.Empty<EntityKey>(),
                    Array.Empty<EntityPlacement>(), EntityKey.Structure_Headquarters, new CellCoord(1, 0), Rotation4.R0,
                    new CellCoord(3, 5), Rotation4.R180, null, lavaEruption: data)));
            using var baseline = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config);
            var definition = CoreIntegrationTestData.DatabaseSource(baseline.Buffers).Read(database, 1, new StageKey(1101));
            var spec = definition.Stage.StageGimmicks.ToArray().OfType<LavaEruptionGimmickSpec>().Single();
            Assert.That(new[] { spec.CycleControllerTurns, spec.WarningLeadControllerTurns, spec.MinimumCrossCount, spec.MaximumCrossCount,
                spec.LandingRadius, spec.MaximumHealthLossPercent, spec.AttackMultiplierPercent, spec.AttackWindowOwnTurns }, Is.EqualTo(values));
        }

        [TestCase("cycleControllerTurns", 0)]
        [TestCase("warningLeadControllerTurns", 0)]
        [TestCase("warningLeadControllerTurns", 3)]
        [TestCase("minimumCrossCount", 0)]
        [TestCase("maximumCrossCount", 0)]
        [TestCase("landingRadius", 0)]
        [TestCase("maximumHealthLossPercent", 0)]
        [TestCase("maximumHealthLossPercent", 101)]
        [TestCase("attackMultiplierPercent", 100)]
        [TestCase("attackWindowOwnTurns", 0)]
        public void InvalidEnabledAuthoringCannotProduceStageData(string field, int value)
        {
            using var fixture = new CoreAuthoringFixture();
            var stage = fixture.Create<CombatStageData>();
            var settings = new LavaEruptionGimmickAuthoring();
            CoreAuthoringFixture.Set(settings, "enabled", true);
            CoreAuthoringFixture.Set(settings, field, value);
            CoreAuthoringFixture.Set(stage, "lavaEruption", settings);
            Assert.Throws<ArgumentOutOfRangeException>(() => stage.GetData());
        }

        [TestCase(false)]
        [TestCase(true)]
        public void WarningAndLaunchOrStationarySettlementPublishAtomically(bool stationary)
        {
            using var battle = Open(stationary);
            var warning = Reach(battle, 1).Events.OfType<CombatLavaEruptionEvent>().Single();
            Assert.That(warning.Final.WarnedCenters, Is.EqualTo(new[] { new CellCoord(1, 1) }));
            Reach(battle, 2);
            var before = battle.Actor;
            int attack = CombatEffectiveStatsCalculator.AttackPower(before);
            var result = Reach(battle, 3);
            var launch = result.Events.OfType<CombatLavaEruptionLaunchEvent>().Single();
            Assert.That(launch.RecipientId, Is.EqualTo(before.EntityId));
            Assert.That(launch.LandingCell, Is.EqualTo(stationary ? (CellCoord?)null : new CellCoord(1, 3)));
            Assert.That(battle.Actor.Anchor, Is.EqualTo(stationary ? new CellCoord(0, 1) : new CellCoord(1, 3)));
            Assert.That(battle.Actor.Health.CurrentHealth, Is.EqualTo(before.Health.CurrentHealth - before.Health.MaxHealth * 10 / 100));
            Assert.That(CombatEffectiveStatsCalculator.AttackPower(battle.Actor), Is.EqualTo(attack));
            battle.AdvanceToPlayerOrDay();
            Assert.That(CombatEffectiveStatsCalculator.AttackPower(battle.Actor), Is.EqualTo(attack * 2));
            Reach(battle, 5);
            Assert.That(CombatEffectiveStatsCalculator.AttackPower(battle.Actor), Is.EqualTo(attack));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void InvalidWarningScheduleOrRandomStateCannotPublish(bool random)
        {
            using var battle = Open();
            var valid = CombatCommandCalculator.Calculate(HaboobPublicationTests.EndInput(battle), Array.Empty<IMovementTileRule>());
            var warning = valid.Events.OfType<CombatLavaEruptionEvent>().Single();
            var after = new LavaEruptionGimmickState(warning.Final.Id, 4, warning.Final.WarnedCenters);
            var changed = new CombatLavaEruptionEvent(warning.Step, warning.Boundary, warning.Expected, after,
                warning.CancelledCenters, warning.ExpectedRandomState, warning.FinalRandomState);
            var progress = valid.FinalState.EnvironmentProgress;
            var forged = random ? valid.WithFinalState(valid.FinalState.With(environmentProgress:
                new EnvironmentProgressFacts(progress.NextObjectEntryOrdinal, progress.NextSourceId, progress.RandomState ^ 1))) :
                CombatCommandComposition.WithEvents(valid, valid.Events.Select(e => ReferenceEquals(e, warning) ? changed : e).ToArray())
                    .WithFinalState(valid.FinalState.With(gimmicks: valid.FinalState.Gimmicks.Replace(after)));
            RejectWithoutChanges(battle, forged);
            battle.Buffers.BattleWriteSink.Apply(valid);
        }

        [TestCase("missing")]
        [TestCase("landing")]
        [TestCase("health")]
        [TestCase("rng")]
        public void MissingOrForgedLaunchEvidenceCannotPublish(string corruption)
        {
            using var battle = Open(multipleLandings: true);
            Reach(battle, 2);
            battle.AdvanceToPlayerOrDay();
            var valid = CombatCommandCalculator.Calculate(HaboobPublicationTests.EndInput(battle), Array.Empty<IMovementTileRule>());
            var launch = valid.Events.OfType<CombatLavaEruptionLaunchEvent>().Single();
            var changed = new CombatLavaEruptionLaunchEvent(launch.GimmickId, launch.SourceCenter, launch.RecipientId, launch.From,
                corruption == "landing" ? new CellCoord(1, 1) : launch.LandingCell, launch.FinalCell, launch.BeforeLoss, launch.FinalHealth,
                corruption == "health" ? 0 : launch.HealthLoss, launch.AttackStatus, launch.LandingChoiceCount, launch.LandingChoiceIndex,
                launch.ExpectedRandomState, corruption == "rng" ? launch.FinalRandomState ^ 1u : launch.FinalRandomState);
            var events = corruption == "missing" ? valid.Events.Where(e => !ReferenceEquals(e, launch)).ToArray() :
                valid.Events.Select(e => ReferenceEquals(e, launch) ? changed : e).ToArray();
            var context = corruption == "missing" ? (CombatEvent)valid.Events.OfType<CombatLavaEruptionActivationEvent>().Single() : changed;
            var executions = valid.HealthExecutions.Select(execution => Construct<CombatHealthExecution>(execution.Steps.Select(step =>
                ReferenceEquals(step.Source.ContextEvent, launch) ? Construct<CombatHealthStep>(step.RecipientId, step.Before, step.After,
                    step.ActualLoss, step.ActualRecovery, step.NormalizationLoss,
                    Construct<CombatHealthSource>(CombatHealthOperationKind.Environment, null, null, context, CombatDamageCause.NumericDamage, null, null),
                    step.EvidenceEvent, step.EvidenceOrdinal) : step).ToArray(), execution.Evidence, execution.MovementUses)).ToArray();
            var forged = new CombatCommandTransition(valid.Input, valid.Accepted, valid.Reason, valid.Characters, valid.Field,
                valid.FinalState, valid.Outcome, events: events, healthExecutions: executions, healthClaims: valid.HealthClaims,
                environmentBindings: valid.EnvironmentBindings);
            RejectWithoutChanges(battle, forged);
            battle.Buffers.BattleWriteSink.Apply(valid);
            var settled = battle.CaptureStores();
            battle.Buffers.BattleWriteSink.Apply(valid);
            Assert.That(battle.CaptureStores(), Is.EqualTo(settled));
        }

        [Test]
        public void RepeatedPreviewDoesNotChangeWarningsOrRandom()
        {
            using var battle = Open();
            Reach(battle, 2);
            battle.AdvanceToPlayerOrDay();
            var before = Current(battle);
            battle.PreviewMove(battle.Actor, battle.Actor.Anchor.Value, new CellCoord(1, 1));
            battle.PreviewMove(battle.Actor, battle.Actor.Anchor.Value, new CellCoord(1, 1));
            Assert.That(Current(battle).SameValues(before), Is.True);
        }

        private static void RejectWithoutChanges(ConfiguredMovementBattle battle, CombatCommandTransition forged)
        {
            var stores = battle.CaptureStores();
            Assert.Throws<InvalidOperationException>(() => battle.Buffers.BattleWriteSink.Apply(forged));
            Assert.That(battle.CaptureStores(), Is.EqualTo(stores));
        }

        // 의도적으로 위조한 제안만 만든다. 운영 체력 근거의 생성 접근성은 넓히지 않는다.
        private static T Construct<T>(params object[] arguments) => (T)Activator.CreateInstance(typeof(T),
            BindingFlags.Instance | BindingFlags.NonPublic, null, arguments, null);

        private static ConfiguredMovementBattle Open(bool stationary = false, bool multipleLandings = false) =>
            new(ConfiguredMovementBattle.Config, new Source(stationary, multipleLandings));
        private static CombatCommandState Current(ConfiguredMovementBattle battle) => battle.Buffers.CombatStateReadSink.Current.CommandState;
        private static CombatResult Reach(ConfiguredMovementBattle battle, long count)
        {
            for (int step = 0; Current(battle).Turn.CompletedControllerTurnCount < count; step++)
            {
                Assert.That(step, Is.LessThan(128));
                if (Current(battle).Turn.ControllerPhase == CombatControllerPhase.Player) battle.Submit(battle.EndPlayerTurn());
                else Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
            }
            Assert.That(battle.Buffers.CombatResultReadSink.TryGetLatest(out var result), Is.True);
            return result;
        }

        private sealed class Source : IBattleInitializationSource
        {
            private readonly bool _stationary;
            private readonly bool _multipleLandings;
            internal Source(bool stationary, bool multipleLandings)
            {
                _stationary = stationary;
                _multipleLandings = multipleLandings;
            }
            public BattleInitialization Read(IDataBaseQueryContext database, int chapterKey, StageKey stageKey)
            {
                var definition = new HaboobPublicationTests.Source(new StageGimmickSpec[] { new LavaEruptionGimmickSpec(3, 2, 1, 1, 3, 10, 200, 1) })
                    .Read(database, chapterKey, stageKey);
                var allowed = new[] { new CellCoord(0, 0), new CellCoord(1, 0), new CellCoord(2, 0), new CellCoord(4, 0),
                    new CellCoord(0, 1), new CellCoord(1, 1), new CellCoord(2, 1), new CellCoord(1, 2), new CellCoord(3, 5) }.ToList();
                if (!_stationary) allowed.Add(new CellCoord(1, 3));
                if (_multipleLandings) allowed.Add(new CellCoord(3, 1));
                var walls = Enumerable.Range(0, 6).SelectMany(y => Enumerable.Range(0, 8).Select(x => new CellCoord(x, y))).Except(allowed)
                    .Select((cell, i) => new StaticTerrainFact(i + 1, cell, StaticTerrainKind.Wall, true, new[] { Owner.Player, Owner.Enemy })).ToArray();
                return new BattleInitialization(definition.Stage, definition.MainAnchor, definition.MainRotation, definition.Units, definition.Structures,
                    definition.Categories, definition.AttackProfiles, new MovementEnvironmentFacts(walls),
                    new EnvironmentSemanticBindings(walls.Select(w => w.Id).ToArray(), Array.Empty<long>(), Array.Empty<EntityId>()),
                    clearRewards: definition.ClearRewards);
            }
        }
    }
}
