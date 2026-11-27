using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.DataBaseSystem;
using ProjectL.Systems.DataBaseSystem.Data.Common;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Category.Item;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Combat;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Item;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Unit.Item;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Unit.Trait;
using ProjectL.Systems.RuntimeSystem.BufferSystems.CombatView;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CombatSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Categories;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using UnityEditor;

namespace ProjectL.Tests.CoreIntegration
{
    public sealed class TailBossPatternPublicationTests
    {
        private static readonly CellCoord BossCell = new(0, 3);

        [Test]
        public void ReinforcementsPublishOnBothShatterAndRetractionTurns()
        {
            var pool = new NexusReinforcementSpec(new[] { new NexusReinforcementEntry(EntityKey.Unit_Demon, 4) }, 1);
            var pattern = new TailBossPatternSpec(1, 1, 8, 6, 2, new[] { 80, 50, 30, 10 },
                Array.Empty<int>(), false, 4, 1);
            using var battle = OpenWithReinforcements(pattern, pool);
            var boss = battle.Character(EntityKey.Unit_Chapter2TailBoss);
            foreach (var phase in new[] { TailBossPatternPhase.Exposed, TailBossPatternPhase.AwaitWarning })
            {
                battle.Submit(battle.EndPlayerTurn());
                Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
                Assert.That(battle.Buffers.CombatResultReadSink.TryGetLatest(out var result), Is.True);
                var state = battle.Buffers.CombatStateReadSink.Current.CommandState;
                var spawned = result.Events.OfType<CombatReinforcementEvent>().ToArray();
                Assert.That(spawned.Length, Is.EqualTo(2));
                foreach (var spawn in spawned)
                {
                    Assert.That(spawn.NexusId, Is.EqualTo(boss.EntityId));
                    Assert.That(boss.OccupiedCells, Has.No.Member(spawn.Created.Anchor.Value));
                    Assert.That(state.Turn.EnemyOrigins.Single(o => o.EntityId == spawn.Created.EntityId).Anchor,
                        Is.EqualTo(spawn.Created.Anchor));
                }
                Assert.That(state.TailBossPattern.Phase, Is.EqualTo(phase));
                if (phase == TailBossPatternPhase.Exposed)
                {
                    Assert.That(result.Events.OfType<CombatTerrainShatterEvent>().Count(), Is.EqualTo(1));
                    battle.AdvanceToPlayerOrDay();
                }
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ReinforcementAtWarningCenterIsDisplacedBeforeTailEmerges(bool friendlyFire)
        {
            // 보스와 같은 행에 경고를 고정하고 증원 범위를 모두 채워 난수와 무관하게 중심에 적을 만든다.
            var pattern = new TailBossPatternSpec(2, 1, 8, 6, 2, new[] { 80 },
                new[] { 0, 1, 2, 4, 5 }, friendlyFire, 4, 1);
            var pool = new NexusReinforcementSpec(new[] { new NexusReinforcementEntry(EntityKey.Unit_Demon, 8) },
                1, spawnCountPerTurn: 8, rangePadding: 1, fieldEnemyLimit: 8);
            using var battle = OpenWithReinforcements(pattern, pool);
            var buffers = battle.Buffers;
            var center = buffers.CombatStateReadSink.Current.TailBossPattern.LockedCenter.Value;
            battle.Submit(battle.EndPlayerTurn());
            Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
            Assert.That(buffers.CombatResultReadSink.TryGetLatest(out var result), Is.True);
            var spawned = result.Events.OfType<CombatReinforcementEvent>().Single(e => e.Created.Anchor == center).Created;
            var shatter = result.Events.OfType<CombatTerrainShatterEvent>().Single();
            var landing = result.Events.OfType<CombatTerrainShatterLandingEvent>().Single();
            Assert.That(shatter.CenterOccupant, Is.EqualTo(spawned.EntityId));
            Assert.That(shatter.DamageRecipients.Contains(spawned.EntityId), Is.EqualTo(friendlyFire));
            Assert.That(landing.RecipientId, Is.EqualTo(spawned.EntityId));
            Assert.That(landing.Destination, Is.Not.Null);
            Assert.That(landing.Destination, Is.Not.EqualTo(center));
            var survivor = buffers.CharacterReadSink.Characters.Single(c => c.EntityId == spawned.EntityId).ToFacts();
            Assert.That(survivor.Anchor, Is.EqualTo(landing.Destination));
            Assert.That(survivor.Health.CurrentHealth, Is.EqualTo(spawned.Health.CurrentHealth - (friendlyFire ? 2 : 0)));
            Assert.That(buffers.CombatStateReadSink.Current.ReadTailBossPresentation(buffers.CharacterReadSink).TailCell,
                Is.EqualTo(center));
        }

        private static ConfiguredMovementBattle OpenWithReinforcements(TailBossPatternSpec pattern, NexusReinforcementSpec pool)
        {
            var database = new CoreIntegrationTestData(ConfiguredMovementBattle.Config);
            const EntityKey bossKey = EntityKey.Unit_Chapter2TailBoss;
            database.SetUnit(Boss(1000, bossKey));
            database.SetStage(new StageRootData(1101, 1, StageMapRole.Boss,
                Stage(pattern, reinforcements: pool, bossKey: bossKey)));
            return new ConfiguredMovementBattle(ConfiguredMovementBattle.Config, database: database);
        }

        [Test]
        public void ReplayingTheSameCommandsWithExtraTailPreviewsPreservesThePublishedCycle()
        {
            var withoutPreview = Play(previewTail: false);
            var withPreview = Play(previewTail: true);
            Assert.That(withPreview, Is.EqualTo(withoutPreview));

            object[] Play(bool previewTail)
            {
                var spec = new TailBossPatternSpec(10, 5, 8, 6, 2, new[] { 80, 50, 30, 10 },
                    Array.Empty<int>(), false, 4, 1);
                using var battle = Open(spec, startPlayerTurn: false, durableActor: true, bossHealth: 20,
                    ordinaryEnemy: true);
                var buffers = battle.Buffers;
                var combat = buffers.CombatStateReadSink;
                Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
                battle.Submit(battle.EndPlayerTurn());
                Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
                var tail = combat.Current.ReadTailBossPresentation(buffers.CharacterReadSink).TailCell.Value;
                battle.AdvanceToPlayerOrDay();
                if (previewTail)
                {
                    var before = battle.CaptureGameplay();
                    buffers.CombatViewWriteSink.SetPreview(CombatViewPreviewData.Attack(battle.Main.EntityId, AttackAim.ForCell(tail)));
                    Assert.That(battle.Core.CombatPreview.ProcessLatestPreview(), Is.True);
                    Assert.That(battle.CaptureGameplay(), Is.EqualTo(before));
                }
                battle.Submit(battle.Attack(battle.Main, tail));
                battle.Submit(battle.EndPlayerTurn());
                Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
                battle.AdvanceToPlayerOrDay();

                var results = buffers.CombatResultHistoryReadSink.Results;
                var events = results.SelectMany(r => r.Events).ToArray();
                var landing = events.OfType<CombatTerrainShatterLandingEvent>().Single();
                Assert.That(events.OfType<CombatTailSweepEvent>().Count(), Is.EqualTo(1));
                Assert.That(events.OfType<CombatTerrainShatterWarningEvent>().Count(), Is.EqualTo(2));
                return new object[] {
                    results.Select(r => r.Events.Select(e => e.Kind).ToArray()).ToArray(),
                    events.OfType<CombatTerrainShatterWarningEvent>().Select(e => e.Center).ToArray(),
                    landing.Destination, landing.ChoiceIndex, landing.FinalRandomState,
                    events.OfType<CombatTailSweepHitEvent>().Select(e => (e.RecipientId, e.ActualHealthLoss)).ToArray(),
                    events.OfType<CombatTailSweepPushEvent>().Select(e => e.Push.Path.ToArray()).ToArray(),
                    combat.Current.CommandState.EnvironmentProgress.RandomState,
                    combat.Current.TailBossPattern.ConsumedThresholdMask, combat.Current.TailBossPattern.PendingSweep,
                    buffers.CharacterReadSink.Characters.Select(c => c.ToFacts()).OrderBy(c => c.EntityId)
                        .Select(c => (c.EntityId, c.Anchor, c.Health.CurrentHealth)).ToArray()
                };
            }
        }

        [Test]
        public void AutomaticRuntimeExecutesReservedSweepAfterSkippedShatterAndWarnsAgain()
        {
            var spec = new TailBossPatternSpec(10, 5, 8, 6, 2, new[] { 80, 50, 30, 10 },
                Enumerable.Range(0, 6).ToArray(), false, 4, 1);
            using var battle = Open(spec, startPlayerTurn: false, durableActor: true, bossHealth: 20);
            var buffer = battle.Buffers.CombatStateReadSink;

            Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
            Assert.That(battle.Buffers.CombatResultReadSink.TryGetLatest(out var first), Is.True);
            Assert.That(first.Events.OfType<CombatTerrainShatterWarningEvent>().Single().Center, Is.Null);
            battle.Submit(battle.EndPlayerTurn());
            Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
            Assert.That(buffer.Current.TailBossPattern.Phase, Is.EqualTo(TailBossPatternPhase.Exposed));
            Assert.That(buffer.Current.TailBossPattern.LockedCenter, Is.Null);
            battle.AdvanceToPlayerOrDay();

            battle.Submit(battle.Attack(battle.Actor, BossCell));
            Assert.That(buffer.Current.TailBossPattern.PendingSweep, Is.True);
            battle.Submit(battle.EndPlayerTurn());
            Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
            Assert.That(battle.Buffers.CombatResultReadSink.TryGetLatest(out var sweep), Is.True);
            Assert.That(sweep.Events.OfType<CombatTailSweepEvent>().Count(), Is.EqualTo(1));
            Assert.That(buffer.Current.TailBossPattern.PendingSweep, Is.False);
            battle.AdvanceToPlayerOrDay();
            Assert.That(battle.Buffers.CombatResultReadSink.TryGetLatest(out var next), Is.True);
            Assert.That(next.Events.OfType<CombatTerrainShatterWarningEvent>().Count(), Is.EqualTo(1));
            Assert.That(buffer.Current.TailBossPattern.LastProcessedControllerTurnSequence, Is.EqualTo(5));
        }

        [Test]
        public void AutomaticRuntimeWithAnOrdinaryEnemyPublishesSameWarningTailAndSweepGeometryAsTheReadModel()
        {
            var spec = new TailBossPatternSpec(10, 5, 8, 6, 2, new[] { 80, 50, 30, 10 },
                Array.Empty<int>(), false, 4, 1);
            using var battle = Open(spec, startPlayerTurn: false, durableActor: true, bossHealth: 20, ordinaryEnemy: true);
            var buffers = battle.Buffers;
            var combat = buffers.CombatStateReadSink;
            TailBossPresentation Read() => combat.Current.ReadTailBossPresentation(buffers.CharacterReadSink);
            var untouched = battle.CaptureGameplay();
            Assert.That(Read().BodyCells.Count, Is.EqualTo(9));
            Assert.That(Read().TailCell, Is.Null);
            Assert.That(battle.CaptureGameplay(), Is.EqualTo(untouched));

            Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
            Assert.That(buffers.CombatResultReadSink.TryGetLatest(out var warned), Is.True);
            var warning = warned.Events.OfType<CombatTerrainShatterWarningEvent>().Single();
            Assert.That(Read().WarningCenter, Is.EqualTo(warning.Center));
            Assert.That(Read().WarningFireCells, Is.EqualTo(warning.FireCells));
            Assert.That(warning.Center, Is.EqualTo(battle.Actor.Anchor));

            battle.Submit(battle.EndPlayerTurn());
            Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
            Assert.That(buffers.CombatResultReadSink.TryGetLatest(out var shatter), Is.True);
            Assert.That(shatter.Events.OfType<CombatTerrainShatterCliffEvent>().Single().Final.Cell, Is.EqualTo(warning.Center));
            Assert.That(Read().TailCell, Is.EqualTo(warning.Center));
            Assert.That(Read().WarningFireCells, Is.Empty);
            battle.AdvanceToPlayerOrDay();

            var ordinary = battle.Character(EntityKey.Unit_Gravekeeper);
            Assert.That(buffers.CombatResultHistoryReadSink.Results.SkipWhile(result => result.Sequence <= shatter.Sequence)
                .SelectMany(result => result.Events).Any(e => e is CombatAttackEvent attack && attack.Attack.AttackerId == ordinary.EntityId ||
                    e is CombatCharacterEvent move && move.Kind == CombatEventKind.Moved && move.Final.EntityId == ordinary.EntityId), Is.True);
            var beforePreview = battle.CaptureGameplay();
            var sequence = combat.LatestResultSequence;
            var tail = Read().TailCell.Value;
            buffers.CombatViewWriteSink.SetPreview(CombatViewPreviewData.Attack(battle.Main.EntityId, AttackAim.ForCell(tail)));
            Assert.That(battle.Core.CombatPreview.ProcessLatestPreview(), Is.True);
            Assert.That(combat.TryGetLatestPreview(out var preview), Is.True);
            Assert.That(preview.Attack.Value.CanAttack, Is.True);
            Assert.That(battle.CaptureGameplay(), Is.EqualTo(beforePreview));
            Assert.That(combat.LatestResultSequence, Is.EqualTo(sequence));

            battle.Submit(battle.Attack(battle.Main, tail));
            var armed = Read();
            Assert.That(armed.PendingSweep, Is.True);
            Assert.That(armed.Patterns.OfType<TailSweepPatternFacts>().Single().Thresholds.Single(t => t.Percent == 80).Consumed, Is.True);
            battle.Submit(battle.EndPlayerTurn());
            Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
            Assert.That(buffers.CombatResultReadSink.TryGetLatest(out var swept), Is.True);
            var sweep = swept.Events.OfType<CombatTailSweepEvent>().Single();
            Assert.That(sweep.Area, Is.EqualTo(armed.SweepArea));
            Assert.That(Read().TailCell, Is.Null);
            Assert.That(Read().Phase, Is.EqualTo(TailBossPatternPhase.AwaitWarning));
        }

        [Test]
        public void PresentationPublishesPatternFactsFromThePinnedSpecAndDefinitionMaximum()
        {
            var spec = new TailBossPatternSpec(10, 5, 8, 6, 2, new[] { 80, 50, 30, 10 }, Array.Empty<int>(), false, 4, 1);
            using var battle = Open(spec, durableActor: true, bossHealth: 15);
            var presentation = battle.Buffers.CombatStateReadSink.Current.ReadTailBossPresentation(battle.Buffers.CharacterReadSink);

            Assert.That(presentation.Patterns.Select(pattern => pattern.Key),
                Is.EqualTo(new[] { BossPatternKey.TerrainShatter, BossPatternKey.TailSweep }));
            var shatter = (TerrainShatterPatternFacts)presentation.Patterns[0];
            Assert.That((shatter.CenterDamage, shatter.SurroundingFireDamage, shatter.FriendlyFire), Is.EqualTo((10, 5, false)));
            var sweep = (TailSweepPatternFacts)presentation.Patterns[1];
            Assert.That((sweep.Damage, sweep.Radius, sweep.PushDistance, sweep.FriendlyFire), Is.EqualTo((8, 6, 2, false)));
            // 15의 50%·30%·10%는 정수가 아니므로 임계값 판정과 같은 내림 값이어야 한다.
            Assert.That(sweep.Thresholds.Select(threshold => (threshold.Percent, threshold.Health, threshold.Consumed)),
                Is.EqualTo(new[] { (80, 12, false), (50, 7, false), (30, 4, false), (10, 1, false) }));
        }

        [Test]
        public void PlatformPreludeFinishesBeforeResolutionOfTheLockedShatter()
        {
            var spec = new TailBossPatternSpec(10, 5, 8, 6, 2, new[] { 80, 50, 30, 10 }, Array.Empty<int>(), false, 4, 1);
            var locked = new CellCoord(0, 1);
            var platform = new MovingPlatformSpec(51, 1, PlatformAxis.Horizontal,
                new CellCoord(1, 1), new CellCoord(2, 1), new CellCoord(2, 1), -1);
            using var battle = Open(spec, startPlayerTurn: false, durableActor: true, platform: platform);
            var buffers = battle.Buffers;
            var state = buffers.CombatStateReadSink;
            Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
            Assert.That(state.Current.TailBossPattern.LockedCenter, Is.EqualTo(locked));
            battle.Move(battle.Actor, new CellCoord(0, 2));
            battle.Submit(battle.EndPlayerTurn());

            Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
            Assert.That(buffers.CombatResultReadSink.TryGetLatest(out var prelude), Is.True);
            Assert.That(prelude.Events.OfType<CombatPlatformBoundaryEvent>().Count(), Is.EqualTo(1));
            Assert.That(state.Current.ReadPlatforms().Single().Occupies(platform.RouteStart), Is.True);
            Assert.That(state.Current.TailBossPattern.LockedCenter, Is.EqualTo(locked));

            Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
            Assert.That(buffers.CombatResultReadSink.TryGetLatest(out var shatter), Is.True);
            Assert.That(shatter.Sequence, Is.GreaterThan(prelude.Sequence));
            Assert.That(shatter.Events.OfType<CombatTerrainShatterEvent>().Single().Center, Is.EqualTo(locked));
            Assert.That(shatter.Events.OfType<CombatTerrainShatterCliffEvent>().Count(), Is.EqualTo(1));
            Assert.That(state.Current.TailBossPattern.Phase, Is.EqualTo(TailBossPatternPhase.Exposed));
            Assert.That(state.Current.ReadTailBossPresentation(buffers.CharacterReadSink).TailCell, Is.EqualTo(locked));
        }

        [Test]
        public void AbandonmentClearsExposedTailInTheExistingCompletionTransaction()
        {
            var spec = new TailBossPatternSpec(10, 5, 8, 6, 2, new[] { 80, 50, 30, 10 }, Array.Empty<int>(), false, 4, 1);
            using var battle = Open(spec, durableActor: true);
            var buffers = battle.Buffers;
            var state = buffers.CombatStateReadSink;
            battle.Submit(battle.EndPlayerTurn());
            Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
            Assert.That(state.Current.ReadTailBossPresentation(buffers.CharacterReadSink).TailCell, Is.Not.Null);
            Assert.That(battle.Core.BattleCompletion.AbandonBattle(), Is.EqualTo(BattleAbandonResult.Abandoned));
            var presentation = state.Current.ReadTailBossPresentation(buffers.CharacterReadSink);
            Assert.That(presentation.Phase, Is.EqualTo(TailBossPatternPhase.Finished));
            Assert.That(presentation.TailCell, Is.Null);
            Assert.That(presentation.SweepArea, Is.Empty);
            Assert.That(state.Completion, Is.Not.Null);
            Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.False);
        }

        [TestCase("reservation")]
        [TestCase("hit")]
        [TestCase("push")]
        [TestCase("zero-claim")]
        [TestCase("reused-threshold")]
        public void SweepAfterCancelledShatterPublishesAtomically(string corruption)
        {
            bool zeroDamage = corruption == "zero-claim";
            var spec = new TailBossPatternSpec(10, 5, zeroDamage ? 0 : 8, 6, 2,
                new[] { 80, 50, 30, 10 }, Enumerable.Range(0, 6).ToArray(), false, 4, 1);
            using var battle = Open(spec, startPlayerTurn: false, durableActor: true, bossHealth: 20);
            var parts = battle.Publication();
            var sweep = PrepareSweepAfterCancellation(battle);
            var occurrence = sweep.Events.OfType<CombatTailSweepEvent>().Single();
            Assert.That(occurrence.Retraction.Expected.LockedCenter, Is.Null);
            Assert.That(occurrence.Retraction.Expected.PendingSweep, Is.True);
            var before = new CoreIntegrationSnapshot(battle.Buffers);
            CombatCommandTransition malformed;
            if (corruption == "reused-threshold")
            {
                var spent = sweep.FinalState.TailBossPattern;
                var reservedAgain = new TailBossPatternState(spent.BossId, spent.Phase, spent.LockedCenter,
                    spent.ConsumedThresholdMask, true, spent.LastProcessedControllerTurnSequence);
                var previous = battle.Buffers.CombatResultHistoryReadSink.Results.SelectMany(r => r.Events)
                    .OfType<CombatTailBossPatternStateEvent>().Last(e => e.Final.PendingSweep && !e.Expected.PendingSweep);
                var reused = new CombatTailBossPatternStateEvent(spent, reservedAgain, previous.Cause);
                malformed = CombatCommandComposition.WithEvents(sweep, sweep.Events.Append(reused).ToArray())
                    .WithFinalState(sweep.FinalState.With(tailBossPattern: reservedAgain));
            }
            else
            {
                var removed = corruption switch
                {
                    "reservation" => (CombatEvent)occurrence.Retraction,
                    "hit" or "zero-claim" => sweep.Events.OfType<CombatTailSweepHitEvent>().First(),
                    _ => sweep.Events.OfType<CombatTailSweepPushEvent>().First()
                };
                malformed = new CombatCommandTransition(sweep.Input, true, string.Empty, sweep.Characters, sweep.Field,
                    sweep.FinalState, sweep.Outcome, events: zeroDamage ? sweep.Events : sweep.Events.Where(e => !ReferenceEquals(e, removed)).ToArray(),
                    healthExecutions: sweep.HealthExecutions, healthClaims: sweep.HealthClaims.Where(claim => !ReferenceEquals(claim.Event, removed)).ToArray());
            }
            Assert.Throws<InvalidOperationException>(() => parts.Publisher.Publish(malformed));
            before.AssertUnchanged(battle.Buffers);

            var actor = battle.Actor;
            Assert.That(parts.Publisher.Publish(sweep), Is.True);
            var pattern = battle.Buffers.CombatStateReadSink.Current.TailBossPattern;
            Assert.That(pattern.Phase, Is.EqualTo(TailBossPatternPhase.AwaitWarning));
            Assert.That(pattern.PendingSweep, Is.False);
            Assert.That(pattern.LastProcessedControllerTurnSequence, Is.EqualTo(4));
            if (zeroDamage)
                Assert.That(battle.Actor.Health.CurrentHealth, Is.EqualTo(actor.Health.CurrentHealth));
            else
                Assert.That(battle.Actor.Health.CurrentHealth, Is.LessThan(actor.Health.CurrentHealth));
        }

        [Test]
        public void TerminalSweepPublishesOneCompletionAndNoSweepMovement()
        {
            var spec = new TailBossPatternSpec(10, 5, 100, 6, 2, new[] { 80, 50, 30, 10 }, Enumerable.Range(0, 6).ToArray(), false, 4, 1);
            using var battle = Open(spec, startPlayerTurn: false, durableActor: true, bossHealth: 20);
            var result = PrepareSweepAfterCancellation(battle);
            Assert.That(result.Outcome.IsStageEnded, Is.True);
            Assert.That(result.Events.OfType<CombatOutcomeEvent>().Count(), Is.EqualTo(1));
            Assert.That(result.Events.OfType<CombatTailSweepPushEvent>(), Is.Empty);
            Assert.That(battle.Publication().Publisher.Publish(result), Is.True);
            var state = battle.Buffers.CombatStateReadSink;
            var completion = state.Completion;
            Assert.That(completion, Is.Not.Null);
            Assert.That(state.Current.TailBossPattern.Phase, Is.EqualTo(TailBossPatternPhase.Finished));
            Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.False);
            Assert.That(state.Completion, Is.SameAs(completion));
        }

        private static CombatCommandTransition PrepareSweepAfterCancellation(ConfiguredMovementBattle battle)
        {
            var parts = battle.Publication();
            var rules = Array.Empty<IMovementTileRule>();
            Assert.That(parts.Publisher.Publish(StartPatternTurn(battle)), Is.True);
            battle.Submit(battle.EndPlayerTurn());
            var cancelled = StartPatternTurn(battle);
            Assert.That(cancelled.FinalState.TailBossPattern.Phase, Is.EqualTo(TailBossPatternPhase.Exposed));
            Assert.That(cancelled.FinalState.TailBossPattern.LockedCenter, Is.Null);
            Assert.That(parts.Publisher.Publish(cancelled), Is.True);
            battle.AdvanceToPlayerOrDay();

            var attack = parts.Attack(battle.Actor, BossCell);
            var applied = CombatCommandCalculator.Calculate(attack, rules);
            Assert.That(applied.Accepted, Is.True, applied.Reason);
            Assert.That(applied.FinalState.TailBossPattern.PendingSweep, Is.True);
            Assert.That(parts.Publisher.Publish(applied), Is.True);
            battle.Submit(battle.EndPlayerTurn());
            return StartPatternTurn(battle);
        }

        private static CombatCommandTransition StartPatternTurn(ConfiguredMovementBattle battle)
        {
            var rules = Array.Empty<IMovementTileRule>();
            return CombatCommandCalculator.Advance(StartInput(battle), rules);
        }

        [TestCase("missing-start")]
        [TestCase("warning-rng")]
        [TestCase("sweep-rng")]
        public void PatternBoundaryRejectsMissingStartOrUnexplainedRandomProgress(string corruption)
        {
            var spec = new TailBossPatternSpec(10, 5, 8, 6, 2, new[] { 80, 50, 30, 10 },
                Enumerable.Range(0, 6).ToArray(), false, 4, 1);
            using var battle = Open(spec, startPlayerTurn: false, durableActor: true, bossHealth: 20);
            var valid = corruption == "sweep-rng" ? PrepareSweepAfterCancellation(battle) : StartPatternTurn(battle);
            var final = valid.FinalState;
            CombatCommandTransition forged;
            if (corruption == "missing-start")
            {
                var remaining = valid.Events.Where(e => e.Kind != CombatEventKind.ControllerTurnStarted &&
                    e is not CombatTailBossPatternStateEvent && e is not CombatTerrainShatterWarningEvent);
                forged = CombatCommandComposition.WithEvents(valid, remaining.ToArray())
                    .WithFinalState(final.With(tailBossPattern: valid.Input.State.TailBossPattern));
            }
            else
            {
                var progress = final.EnvironmentProgress;
                forged = valid.WithFinalState(final.With(environmentProgress: new EnvironmentProgressFacts(
                    progress.NextObjectEntryOrdinal, progress.NextSourceId, progress.RandomState ^ 1u)));
            }
            var before = new CoreIntegrationSnapshot(battle.Buffers);
            var publisher = battle.Publication().Publisher;
            Assert.Throws<InvalidOperationException>(() => publisher.Publish(forged));
            before.AssertUnchanged(battle.Buffers);
            Assert.That(publisher.Publish(valid), Is.True);
        }

        [TestCase("cliff")]
        [TestCase("rng")]
        [TestCase("health")]
        [TestCase("missing-hit")]
        [TestCase("landing")]
        [TestCase("switched-exposure")]
        [TestCase("unrecorded-ground-entry")]
        public void TerrainShatterPublishesOnceAndRejectsCorruptedEvidence(string corruption)
        {
            var spec = new TailBossPatternSpec(10, 5, 8, 6, 2, new[] { 80, 50, 30, 10 }, Array.Empty<int>(), false, 4, 1);
            var distantGround = new StaticTerrainPlacementData(71, new CellCoord(7, 5), StaticTerrainKind.WeakGround,
                new[] { Owner.Player, Owner.Enemy }, entryThreshold: 3);
            using var battle = Open(spec, startPlayerTurn: false, durableActor: true,
                terrain: corruption == "unrecorded-ground-entry" ? new[] { distantGround } : null);
            var rules = Array.Empty<IMovementTileRule>();
            var parts = battle.Publication();
            var warning = TailBossPatternCalculator.AfterTurnStart(
                CombatTurnCalculator.BeginControllerTurn(StartInput(battle), rules), rules);
            var warned = warning.Events.OfType<CombatTerrainShatterWarningEvent>().Single();
            Assert.That(warned.Center, Is.EqualTo(battle.Actor.Anchor));
            Assert.That(parts.Publisher.Publish(warning), Is.True);
            battle.Submit(battle.EndPlayerTurn());
            var actor = battle.Actor;
            var main = battle.Main;

            var input = StartInput(battle);
            var turnStart = CombatTurnCalculator.BeginControllerTurn(input, rules);
            var shatter = TailBossPatternCalculator.AfterTurnStart(turnStart, rules);
            Assert.That(shatter.Accepted, Is.True, shatter.Reason);
            var landing = shatter.Events.OfType<CombatTerrainShatterLandingEvent>().Single();
            var cliff = shatter.Events.OfType<CombatTerrainShatterCliffEvent>().Single();
            var progress = shatter.FinalState.EnvironmentProgress;
            var forged = corruption switch
            {
                "switched-exposure" => WithForgedExposure(shatter),
                "cliff" => CombatCommandComposition.WithEvents(shatter, shatter.Events.Where(e =>
                    !ReferenceEquals(e, cliff)).ToArray()),
                "rng" => shatter.WithFinalState(shatter.FinalState.With(environmentProgress:
                    new EnvironmentProgressFacts(progress.NextObjectEntryOrdinal, progress.NextSourceId, progress.RandomState ^ 1))),
                "missing-hit" => CombatCommandComposition.WithEvents(shatter, shatter.Events
                    .Where(e => e is not CombatTerrainShatterHitEvent hit || hit.RecipientId != actor.EntityId).ToArray()),
                "landing" => WithForgedLanding(shatter, landing),
                "unrecorded-ground-entry" => shatter.WithFinalState(shatter.FinalState.With(environment:
                    new MovementEnvironmentFacts(shatter.FinalState.Environment.Tiles.Select(tile =>
                        tile.Id == distantGround.SourceId ? ((StaticTerrainFact)tile).RegisterEntry() : tile).ToArray()))),
                _ => new CombatCommandTransition(shatter.Input, true, string.Empty, shatter.Characters, shatter.Field,
                    shatter.FinalState, shatter.Outcome, events: shatter.Events, environmentBindings: shatter.EnvironmentBindings,
                    healthExecutions: shatter.HealthExecutions.Where(execution =>
                        execution.Steps.All(step => step.RecipientId != actor.EntityId || step.ActualLoss == 0)).ToArray())
            };
            var stores = new CoreIntegrationSnapshot(battle.Buffers);
            Assert.Throws<InvalidOperationException>(() => parts.Publisher.Publish(forged));
            stores.AssertUnchanged(battle.Buffers);

            Assert.That(parts.Publisher.Publish(shatter), Is.True);
            var state = battle.Buffers.CombatStateReadSink.Current;
            Assert.That(state.TailBossPattern.Phase, Is.EqualTo(TailBossPatternPhase.Exposed));
            Assert.That(state.TailBossPattern.LockedCenter, Is.EqualTo(warned.Center));
            Assert.That(state.CommandState.Environment.Tiles.Any(cliff.Final.SameValues), Is.True);
            Assert.That(battle.Actor.Anchor, Is.EqualTo(landing.Destination));
            Assert.That(battle.Actor.Health.CurrentHealth, Is.LessThan(actor.Health.CurrentHealth));
            Assert.That(battle.Main.Health.CurrentHealth, Is.LessThan(main.Health.CurrentHealth));
        }

        private static CombatCommandTransition WithForgedExposure(CombatCommandTransition shatter)
        {
            var change = shatter.Events.OfType<CombatTailBossPatternStateEvent>().Last();
            var final = change.Final;
            var swapped = new TailBossPatternState(final.BossId, final.Phase, final.LockedCenter,
                final.ConsumedThresholdMask, final.PendingSweep, final.LastProcessedControllerTurnSequence,
                final.ExposureSequence.Value - 1);
            var forged = new CombatTailBossPatternStateEvent(change.Expected, swapped, change.Cause);
            return CombatCommandComposition.WithEvents(shatter, shatter.Events.Select(e => ReferenceEquals(e, change) ? forged : e).ToArray())
                .WithFinalState(shatter.FinalState.With(tailBossPattern: swapped));
        }

        private static CombatCommandTransition WithForgedLanding(CombatCommandTransition shatter, CombatTerrainShatterLandingEvent landing)
        {
            var other = landing.Candidates.First(c => c != landing.Destination);
            var facts = shatter.Characters;
            var changes = facts.Characters.Select(change => change.Final.EntityId == landing.RecipientId
                ? new CharacterStateChange(change.Expected, change.Final.WithPlacement(change.Final.Area,
                    change.Final.ReserveSlotIndex, other, change.Final.Rotation, new[] { other }))
                : change).ToArray();
            return new CombatCommandTransition(shatter.Input, true, string.Empty,
                new CharacterChanges(changes, facts.Souls, facts.Main, facts.Created, facts.Owned), shatter.Field,
                shatter.FinalState, shatter.Outcome, events: shatter.Events, environmentBindings: shatter.EnvironmentBindings,
                healthExecutions: shatter.HealthExecutions, healthClaims: shatter.HealthClaims);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void StageDefinitionAndCurrentPatternSurviveAssemblyAndComposition(bool configured)
        {
            var spec = configured ? Definition() : null;
            using var battle = Open(spec);
            var read = battle.Buffers.CombatStateReadSink;
            var initial = read.Current.TailBossPattern;
            Assert.That(read.Current.TailBossPatternSpec, Is.SameAs(spec));
            if (configured)
            {
                Assert.That(initial.BossId, Is.EqualTo(battle.Character(EntityKey.Unit_Demon).EntityId));
                Assert.That(initial.Phase, Is.EqualTo(TailBossPatternPhase.Warning));
                Assert.That(initial.LastProcessedControllerTurnSequence, Is.EqualTo(1));
            }
            else
                Assert.That(initial, Is.Null);

            var parts = battle.Publication();
            var input = parts.Attack(battle.Actor, BossCell);
            Assert.That(input.Battle.TailBossPatternSpec, Is.SameAs(spec));
            Assert.That(input.State.TailBossPattern, Is.SameAs(initial));

            var transition = CombatCommandCalculator.Calculate(input, Array.Empty<IMovementTileRule>());
            Assert.That(transition.Accepted, Is.True, transition.Reason);
            Assert.That(CombatCommandComposition.Project(transition).State.TailBossPattern, Is.SameAs(initial));
            var composed = CombatCommandComposition.Merge(input, new[] { transition });
            Assert.That(composed.FinalState.TailBossPattern, Is.SameAs(initial));
            Assert.That(parts.Publisher.Publish(composed), Is.True);
            Assert.That(read.Current.TailBossPattern, Is.SameAs(initial));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void StaleAndUnexplainedPatternStateCannotInstallAnyStore(bool stale)
        {
            using var battle = Open(Definition());
            var parts = battle.Publication();
            var input = parts.Attack(battle.Actor, BossCell);
            var original = input.State.TailBossPattern;
            var changed = input.State.With(tailBossPattern: new TailBossPatternState(original.BossId,
                consumedThresholdMask: 1, pendingSweep: true));

            var calculationInput = stale
                ? input.WithWorld(changed, input.Characters, input.Main, input.SoulCounts, input.Souls, input.EnvironmentBindings)
                : input;
            var transition = CombatCommandCalculator.Calculate(calculationInput, Array.Empty<IMovementTileRule>());
            Assert.That(transition.Accepted, Is.True, transition.Reason);
            if (!stale)
                transition = transition.WithFinalState(transition.FinalState.With(tailBossPattern: changed.TailBossPattern));
            var before = new CoreIntegrationSnapshot(battle.Buffers);

            Assert.Throws<InvalidOperationException>(() => parts.Publisher.Publish(transition));

            before.AssertUnchanged(battle.Buffers);
            Assert.That(battle.Buffers.CombatStateReadSink.Current.TailBossPattern, Is.SameAs(original));
        }

        [Test]
        public void DefinitionRequiresADesignatedObjective()
        {
            var stage = Stage(Definition(), designated: false);
            Assert.Throws<InvalidOperationException>(() => stage.Validate());
        }

        [Test]
        public void StageAssetDefaultsToAbsentAndCopiesConfiguredValues()
        {
            using var fixtures = new CoreAuthoringFixture();
            var asset = fixtures.Create<CombatStageData>();
            Assert.That(((CombatStageDetail)asset.GetData()).TailBossPatternSpec, Is.Null);
            using var serialized = new SerializedObject(asset);
            serialized.FindProperty("tailBossPattern.configured").boolValue = true;
            serialized.FindProperty("tailBossPattern.centerDamage").intValue = 17;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var configured = ((CombatStageDetail)asset.GetData()).TailBossPatternSpec;
            Assert.That(configured.CenterDamage, Is.EqualTo(17));
            Assert.That(configured.ForbiddenCenterRows, Is.EqualTo(new[] { 0, 1, 2, 7 }));
            Assert.That(((CombatStageDetail)asset.GetData()).TailBossPatternSpec, Is.Not.SameAs(configured));
        }

        [TestCase("valid")]
        [TestCase("foreign")]
        [TestCase("before-cause")]
        [TestCase("wrong-expected")]
        [TestCase("duplicate-outcome")]
        public void PatternEvidenceMustMatchTheExistingOutcomeAndItsOrder(string evidenceCase)
        {
            using var battle = Open(Definition(), terminal: true);
            var parts = battle.Publication();
            var input = parts.Attack(battle.Actor, BossCell);
            var transition = CombatCommandCalculator.Calculate(input, Array.Empty<IMovementTileRule>());
            Assert.That(transition.Outcome.IsStageEnded, Is.True, transition.Reason);

            var cause = transition.Events.OfType<CombatOutcomeEvent>().Single();
            var actual = transition.Events.OfType<CombatTailBossPatternStateEvent>().Last();
            var original = actual.Expected;
            var finished = actual.Final;
            var expected = evidenceCase == "wrong-expected"
                ? new TailBossPatternState(original.BossId, consumedThresholdMask: 1) : original;
            var referencedCause = evidenceCase is "foreign" or "duplicate-outcome"
                ? new CombatOutcomeEvent(cause.Outcome) : cause;
            var change = new CombatTailBossPatternStateEvent(expected, finished, referencedCause);
            var baseEvents = transition.Events.Where(fact => !ReferenceEquals(fact, actual));
            var events = evidenceCase switch
            {
                "before-cause" => baseEvents.Prepend(change),
                "duplicate-outcome" => baseEvents.SelectMany(fact => ReferenceEquals(fact, cause)
                    ? new CombatEvent[] { referencedCause, change, cause }
                    : new[] { fact }),
                _ => baseEvents.Append(change)
            };
            transition = CombatCommandComposition.WithEvents(transition, events.ToArray())
                .WithFinalState(transition.FinalState.With(tailBossPattern: finished));

            var before = new CoreIntegrationSnapshot(battle.Buffers);
            if (evidenceCase == "valid")
            {
                Assert.That(parts.Publisher.Publish(transition), Is.True);
                var read = battle.Buffers.CombatStateReadSink;
                Assert.That(read.Current.TailBossPattern, Is.SameAs(finished));
                Assert.That(read.Completion, Is.Not.Null);
            }
            else
            {
                Assert.Throws<InvalidOperationException>(() => parts.Publisher.Publish(transition));
                before.AssertUnchanged(battle.Buffers);
            }
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void EmptyZeroCannotReplaceAppliedPatternDamage(bool sweep, bool keepZeroExecutions)
        {
            CombatCommandTransition Prepare(ConfiguredMovementBattle battle)
            {
                if (sweep) return PrepareSweepAfterCancellation(battle);
                Assert.That(battle.Publication().Publisher.Publish(StartPatternTurn(battle)), Is.True);
                battle.Submit(battle.EndPlayerTurn());
                return StartPatternTurn(battle);
            }

            var rows = sweep ? Enumerable.Range(0, 6).ToArray() : Array.Empty<int>();
            var zeroSpec = new TailBossPatternSpec(0, 0, 0, 6, 2, new[] { 80, 50, 30, 10 }, rows, false, 4, 1);
            var spec = new TailBossPatternSpec(10, 5, 8, 6, 2, zeroSpec.HealthThresholdPercents, rows, false, 4, 1);
            using var battle = Open(spec, startPlayerTurn: false, durableActor: true, bossHealth: 20);
            var valid = Prepare(battle);
            var input = valid.Input;
            var original = input.Battle;
            var zeroBattle = new CombatBattleFacts(original.ReserveCapacity, original.TimelineSeed, original.PlayerZone,
                original.DrawOrder, original.DrawCursor, original.RailCells, original.GimmickDefinitions,
                original.Categories, original.Progression, original.ClearRewards, original.NexusReinforcements, zeroSpec);
            var zeroInput = new CombatCommandInput(input.Number, input.Kind, input.ActorId, input.Aim, input.State,
                input.Characters, input.Profiles, input.Main, input.Owned, input.SoulCounts, input.Souls, input.Artifacts,
                battle: zeroBattle, processingKind: input.ProcessingKind, battleInstanceId: input.BattleInstanceId,
                artifactItems: input.ArtifactItems, environmentBindings: input.EnvironmentBindings, obstacleContents: input.ObstacleContents,
                itemInventory: input.ItemInventory, itemDefinitions: input.ItemDefinitions, membership: input.Membership,
                expectedBattleInstanceId: input.ExpectedBattleInstanceId, expectedControllerTurnSequence: input.ExpectedControllerTurnSequence);
            var zero = CombatCommandCalculator.Advance(zeroInput, Array.Empty<IMovementTileRule>());
            TerrainShatterEvidenceValidator.Validate(zero);
            TailSweepEvidenceValidator.Validate(zero);
            var losses = sweep ? valid.Events.OfType<CombatTailSweepHitEvent>().Select(hit => hit.ActualHealthLoss)
                : valid.Events.OfType<CombatTerrainShatterHitEvent>().Select(hit => hit.ActualHealthLoss);
            Assert.That(losses.Any(loss => loss > 0), Is.True);
            Assert.That(zero.HealthExecutions.SelectMany(execution => execution.Steps), Is.Empty);
            var forged = new CombatCommandTransition(valid.Input, true, string.Empty, zero.Characters, valid.Field,
                zero.FinalState, zero.Outcome, events: zero.Events, environmentBindings: zero.EnvironmentBindings,
                healthExecutions: keepZeroExecutions ? zero.HealthExecutions : Array.Empty<CombatHealthExecution>(),
                healthClaims: zero.HealthClaims);
            var before = new CoreIntegrationSnapshot(battle.Buffers);
            var publisher = battle.Publication().Publisher;
            var error = Assert.Throws<InvalidOperationException>(() => publisher.Publish(forged));
            Assert.That(error.Message, Does.Contain("피격 시도"));
            before.AssertUnchanged(battle.Buffers);
            Assert.That(publisher.Publish(valid), Is.True);
        }

        private static CombatCommandInput StartInput(ConfiguredMovementBattle battle)
        {
            var store = battle.Buffers.CombatStateReadSink;
            return battle.Publication().Assembler.Assemble(new CombatActionRequest(0, CombatCommandKind.StartControllerTurn,
                default, default, processingKind: CombatProcessingKind.Advance,
                expectedBattleInstanceId: store.BattleInstanceId,
                expectedControllerTurnSequence: store.Current.CommandState.Turn.ControllerTurnSequence));
        }

        internal static ConfiguredMovementBattle Open(TailBossPatternSpec spec, bool terminal = false, bool startPlayerTurn = true,
            bool durableActor = false, int bossHealth = 1000, bool ordinaryEnemy = false, MovingPlatformSpec platform = null,
            StaticTerrainPlacementData[] terrain = null)
        {
            var database = new CoreIntegrationTestData(ConfiguredMovementBattle.Config);
            if (durableActor)
                database.SetUnit(new UnitData(EntityKey.Unit_Cowboy, UnitRole.Regular, UnitOwnerEligibility.Both,
                    1, 1, 100, 0, 2, CategoryKey.Rider, 5, 1, Array.Empty<UnitTraitData>(),
                    targetingMethodKey: 1, killReward: UnitKillRewardSpec.Excluded));
            if (spec != null)
                database.SetUnit(Boss(terminal ? 1 : bossHealth));
            if (ordinaryEnemy)
            {
                database.SetUnit(new UnitData(EntityKey.Unit_Akimbo, UnitRole.MainCharacter, UnitOwnerEligibility.PlayerOnly,
                    1, 1, 100, 0, 1, CategoryKey.Main, 5, 1, Array.Empty<UnitTraitData>(),
                    targetingMethodKey: 1, killReward: UnitKillRewardSpec.Excluded));
                database.SetUnit(new UnitData(EntityKey.Unit_Gravekeeper, UnitRole.Regular, UnitOwnerEligibility.EnemyOnly,
                    1, 1, 100, 0, 2, CategoryKey.Main, 1, 1, Array.Empty<UnitTraitData>(),
                    targetingMethodKey: 1, killReward: UnitKillRewardSpec.Excluded));
            }
            database.SetStage(new StageRootData(1101, 1, StageMapRole.Boss,
                Stage(spec, ordinaryEnemy: ordinaryEnemy, platform: platform, terrain: terrain)));
            var source = new TestSource();
            return new ConfiguredMovementBattle(ConfiguredMovementBattle.Config, source, startPlayerTurn: startPlayerTurn, database: database,
                configureOwned: buffers => source.Inner = CoreIntegrationTestData.DatabaseSource(buffers));
        }

        [TestCase(1000, 1053, true)]
        [TestCase(20, 10, false)]
        public void SubstitutedMaximumCannotChangeThresholdReservation(int configured, int substituted, bool forgedReservation)
        {
            var spec = new TailBossPatternSpec(10, 5, 8, 6, 2, new[] { 95 }, Array.Empty<int>(), false, 4, 1);
            var config = new CategoryConfigData(
                3, 5, 3, 2, 0, bossLevelGrowth: new CategoryLevelGrowth(1, 0));
            var db = new CoreIntegrationTestData(config);
            db.SetUnit(Boss(configured));
            db.SetStage(new StageRootData(1101, 1, StageMapRole.Boss, Stage(spec, enemyLevel: 2)));
            using var battle = new ConfiguredMovementBattle(config, database: db);
            var boss = battle.Character(EntityKey.Unit_Demon);
            Assert.That(boss.Health.MaxHealth, Is.EqualTo(configured + 1));

            // 진입한 전투는 그대로 두고, 최대 체력만 바꾼 정의로 같은 본체의 공격 정산을 조립한다.
            db.SetUnit(Boss(substituted));
            var definition = CoreIntegrationTestData.DatabaseSource(battle.Buffers).Read(db, 1, new StageKey(1101));
            var parts = new ConfiguredMovementBattle.PublicationServices(battle, definition, battle.Core.ChapterProgression);
            var input = parts.Attack(battle.Actor, BossCell);
            Assert.That(input.Battle.TailBossPatternSpec, Is.SameAs(spec));
            var bossProfile = input.Profiles.Single(profile => !profile.OwnedId.HasValue && profile.Definition.Key == boss.CharacterKey);
            Assert.That(bossProfile.Definition.MaxHealth, Is.EqualTo(substituted));
            var proposal = CombatCommandCalculator.Calculate(input, Array.Empty<IMovementTileRule>());
            Assert.That(proposal.Accepted, Is.True, proposal.Reason);
            Assert.That(proposal.FinalState.TailBossPattern.ConsumedThresholdMask, Is.EqualTo(forgedReservation ? 1u : 0u));
            Assert.That(proposal.FinalState.TailBossPattern.PendingSweep, Is.EqualTo(forgedReservation));
            var before = new CoreIntegrationSnapshot(battle.Buffers);
            var error = Assert.Throws<InvalidOperationException>(() => parts.Publisher.Publish(proposal));
            Assert.That(error.Message, Does.Contain("꼬리 보스의 설정 최대 체력"));
            before.AssertUnchanged(battle.Buffers);

            // 원래 진입 정의로 같은 공격을 처리하면 레벨 보정이 있어도 설정값 기준으로 게시된다.
            Assert.That(battle.Core.CombatCommands.ProcessNextCommand(), Is.True);
            Assert.That(battle.Buffers.CombatResultReadSink.TryGetLatest(out var result), Is.True);
            Assert.That(result.CommandNumber, Is.EqualTo(input.Number));
            Assert.That(result.Accepted, Is.True, result.Reason);
            var pattern = battle.Buffers.CombatStateReadSink.Current.TailBossPattern;
            Assert.That(pattern.ConsumedThresholdMask, Is.EqualTo(forgedReservation ? 0u : 1u));
            Assert.That(pattern.PendingSweep, Is.EqualTo(!forgedReservation));
        }

        private static UnitData Boss(int maximum, EntityKey bossKey = EntityKey.Unit_Demon) =>
            new(bossKey, UnitRole.Regular, UnitOwnerEligibility.EnemyOnly,
                3, 3, maximum, 0, 0, CategoryKey.Boss, 0, 2, Array.Empty<UnitTraitData>(),
                targetingMethodKey: 0, behavior: new UnitBehaviorSpec(false, false, true, true),
                killReward: UnitKillRewardSpec.Excluded);

        private static CombatStageDetail Stage(TailBossPatternSpec spec, bool designated = true, bool ordinaryEnemy = false,
            MovingPlatformSpec platform = null, int enemyLevel = 1, StaticTerrainPlacementData[] terrain = null,
            NexusReinforcementSpec reinforcements = null, EntityKey bossKey = EntityKey.Unit_Demon) =>
            new(42, "field", 1, 0, 1,
                new[] { new EntityPlacement(bossKey, BossCell, Rotation4.R180, isVictoryTarget: designated) }
                    .Concat(ordinaryEnemy ? new[] { new EntityPlacement(EntityKey.Unit_Gravekeeper, new CellCoord(6, 3), Rotation4.R180) }
                        : Array.Empty<EntityPlacement>()).ToArray(),
                Array.Empty<EntityKey>(), Array.Empty<EntityPlacement>(), EntityKey.None,
                CellCoord.Zero, Rotation4.R0, CellCoord.Zero, Rotation4.R0, null,
                objectiveKind: designated ? BattleObjectiveKind.DesignatedBossDefeated : BattleObjectiveKind.EnemyHeadquartersDestroyed,
                staticTerrainPlacements: platform == null ? terrain : new[] { platform.RouteStart, platform.RouteEnd }
                    .Select((cell, index) => new StaticTerrainPlacementData(index + 1, cell, StaticTerrainKind.Cliff,
                        new[] { Owner.Player, Owner.Enemy })).ToArray(),
                movingPlatforms: platform == null ? null : new[] { platform }, tailBossPatternSpec: spec, enemyLevel: enemyLevel,
                nexusReinforcements: reinforcements);

        internal static TailBossPatternSpec Definition() =>
            new(10, 5, 8, 6, 2, new[] { 80, 50, 30, 10 }, new[] { 0, 1, 2 }, false, 4, 1);

        private sealed class TestSource : IBattleInitializationSource
        {
            internal IBattleInitializationSource Inner { get; set; }

            public BattleInitialization Read(IDataBaseQueryContext database, int chapterKey, StageKey stageKey) =>
                Inner.Read(database, chapterKey, stageKey);
        }
    }
}
