using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Framework.Composition;
using ProjectL.Systems.DataBaseSystem.Data.Common;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Item;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Targeting.Item;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Unit.Item;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Unit.Trait;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Combat;
using ProjectL.Systems.RuntimeSystem.BufferSystems.CombatView;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Core;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CombatSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Tests.CoreIntegration
{
    public sealed class UnitInspectionPublicationTests
    {
        [Test]
        public void DeckAndStampedCombatInspectionPublishTheSameOwnedCannonMethod()
        {
            var database = new CoreIntegrationTestData(ConfiguredMovementBattle.Config);
            database.SetTargetingMethod(new TargetingMethodData(2, TargetingShape.RadialSquare, TargetingChoiceMode.Single,
                TargetingSplash.Radial, 70));
            database.SetTargetingMethod(new TargetingMethodData(3, TargetingShape.RadialSquare, TargetingChoiceMode.Single,
                TargetingSplash.Radial, 50));
            database.SetUnit(new UnitData(EntityKey.Unit_Sniper, UnitRole.Regular, UnitOwnerEligibility.PlayerOnly,
                1, 1, 10, 0, 3, CategoryKey.Cannon, 5, 1, Array.Empty<UnitTraitData>(), 2,
                new AttackOcclusionSpec(AttackWallDelivery.IgnoreWalls, AttackWallPropagation.FromImpact),
                killReward: UnitKillRewardSpec.Excluded));
            database.SetUnit(new UnitData(EntityKey.Unit_Demon, UnitRole.Regular, UnitOwnerEligibility.EnemyOnly,
                1, 1, 10, 0, 3, CategoryKey.Cannon, 5, 1, Array.Empty<UnitTraitData>(), 3,
                new AttackOcclusionSpec(AttackWallDelivery.IgnoreWalls, AttackWallPropagation.FromImpact),
                killReward: UnitKillRewardSpec.Excluded));
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config, database: database);
            var cannon = battle.Character(EntityKey.Unit_Sniper);
            var deck = battle.Core.CharacterStats.ReadOwned().Items.Single(c => c.OwnedId == cannon.OwnedId).AttackPattern;
            var ally = Inspect(battle, cannon.EntityId);
            var enemy = Inspect(battle, battle.Character(EntityKey.Unit_Demon).EntityId);
            var regular = Inspect(battle, battle.Actor.EntityId);

            Assert.That(deck.RangeCells, Has.Member(CellCoord.Up));
            Assert.That(ally.RangeCells.ToArray(), Has.No.Member(cannon.Anchor.Value + CellCoord.Up));
            Assert.That(ally.RangeCells.ToArray(), Has.Member(cannon.Anchor.Value + new CellCoord(0, 2)));
            Assert.That(ally.Succeeded && enemy.Succeeded && regular.Succeeded, Is.True);
            Assert.That(ReadDetails(deck.AttackMethod), Is.EqualTo(ReadDetails(ally.AttackMethod)));
            Assert.That(ReadDetails(ally.AttackMethod), Is.EqualTo((BasicAttackKind.Lobbed, TargetingShape.RadialSquare,
                TargetingChoiceMode.Single, TargetingChoiceAngle.Unrestricted, 0, TargetingSplash.Radial, 70,
                AttackWallDelivery.IgnoreWalls, AttackWallPropagation.FromImpact)));
            Assert.That((enemy.AttackMethod.Kind, enemy.AttackMethod.Method.SplashPercent), Is.EqualTo((BasicAttackKind.Lobbed, 50)));
            Assert.That((enemy.AttackMethod.Occlusion.Delivery, enemy.AttackMethod.Occlusion.Propagation),
                Is.EqualTo((AttackWallDelivery.IgnoreWalls, AttackWallPropagation.FromImpact)));
            Assert.That(regular.AttackMethod.Kind, Is.EqualTo(BasicAttackKind.Regular));
        }

        private static (BasicAttackKind, TargetingShape, TargetingChoiceMode, TargetingChoiceAngle, int,
            TargetingSplash, int, AttackWallDelivery, AttackWallPropagation) ReadDetails(UnitAttackMethodFacts facts)
        {
            Assert.That(facts, Is.Not.Null);
            return (facts.Kind, facts.Method.Shape, facts.Method.ChoiceMode, facts.Method.ChoiceAngle, facts.Method.Width,
                facts.Method.Splash, facts.Method.SplashPercent, facts.Occlusion.Delivery, facts.Occlusion.Propagation);
        }

        [Test]
        public void FirstInspectionOfFixedBossPublishesPatternsAlongsideFailedRange()
        {
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config,
                database: SoundWaveBossEntryTests.Database(), enterCombat: false);
            var boss = battle.Character(EntityKey.Unit_Stage1Boss);
            var range = Inspect(battle, boss.EntityId);
            Assert.That(range.Succeeded, Is.False);
            Assert.That(range.FailureReason, Is.EqualTo(AttackFailureReason.BasicAttackDisabled));
            Assert.That(range.AttackMethod, Is.Null);
            Assert.That(range.MoveCells.IsEmpty && range.RangeCells.IsEmpty, Is.True);
            Assert.That(range.Stage1Boss.BossId, Is.EqualTo(boss.EntityId));
            Assert.That(range.Stage1Boss.Phase, Is.EqualTo(Stage1RoarPhase.Wave));
            Assert.That(range.Stage1Boss.Patterns.Select(p => p.Key), Is.EqualTo(new[]
                { BossPatternKey.SoundWave, BossPatternKey.Stage1Stomp, BossPatternKey.Stage1Roar }));
            Assert.That(battle.Buffers.CombatStateReadSink.Current.SoundWave.IsActive, Is.False);
            var ally = Inspect(battle, battle.Actor.EntityId);
            Assert.That(ally.Succeeded, Is.True);
            Assert.That(ally.RangeCells.IsEmpty, Is.False);
            Assert.That(ally.Stage1Boss, Is.Null);
            var missing = Inspect(battle, new EntityId(int.MaxValue));
            Assert.That(missing.FailureReason, Is.EqualTo(AttackFailureReason.EntityNotFound));
            Assert.That(missing.Stage1Boss, Is.Null);
        }

        [Test]
        public void InspectionsFollowCommittedWaveStompAndRoarAcrossRevisions()
        {
            using var battle = SoundWaveCycleTests.Open(actorPower: 75, enemyArea: true);
            var combat = battle.Buffers.CombatStateReadSink;
            var boss = combat.Current.CommandState.Objective.TargetEntityId;
            var first = Inspect(battle, boss);
            var wave = (SoundWavePatternFacts)first.Stage1Boss.Patterns[0];
            var locked = combat.Current.SoundWave;
            Assert.That(locked.Columns.Count, Is.EqualTo(wave.NormalColumnLimit));
            battle.Submit(battle.Attack(battle.Actor, new CellCoord(0, 3)));
            var pending = Inspect(battle, boss);
            Assert.That(pending.SourceRevision, Is.GreaterThan(first.SourceRevision));
            Assert.That(pending.Stage1Boss.Phase, Is.EqualTo(Stage1RoarPhase.StompPending));
            var stomp = (Stage1StompPatternFacts)pending.Stage1Boss.Patterns[1];
            Assert.That(stomp.Thresholds.Select(t => (t.Health, t.Consumed)), Is.EqualTo(new[] { (70, true), (30, true) }));
            Assert.That(((Stage1StompPatternFacts)first.Stage1Boss.Patterns[1]).Thresholds.All(t => !t.Consumed), Is.True);
            battle.Submit(battle.EndPlayerTurn());
            for (int i = 0; i < 32 && combat.Current.Stage1Pattern.Phase == Stage1RoarPhase.StompPending; i++)
                Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
            Assert.That(Inspect(battle, boss).Stage1Boss.Phase, Is.EqualTo(Stage1RoarPhase.AwaitingWarning));
            var events = battle.Buffers.CombatResultHistoryReadSink.Results.Last().Events;
            Assert.That(events.OfType<CombatSoundWaveImpactEvent>().Single().Reservation.SameValues(locked), Is.True);
            Assert.That(Losses(events), Does.Contain(wave.Damage));
            var debris = events.OfType<CombatStage1StompEvent>().Single().Created;
            Assert.That(debris.Count, Is.EqualTo(stomp.MaxDebrisCount));
            Assert.That(debris.All(piece => piece.Health.CurrentHealth == stomp.DebrisHitPoints), Is.True);
            battle.AdvanceToPlayerOrDay();
            var warned = Inspect(battle, boss).Stage1Boss;
            Assert.That(warned.Phase, Is.EqualTo(Stage1RoarPhase.Warned));
            var roar = (Stage1RoarPatternFacts)warned.Patterns[2];
            var fan = combat.Current.Stage1Pattern.Roar;
            Assert.That(fan.Cells.Count, Is.GreaterThan(0));
            Assert.That((roar.CurrentRange, roar.PushDistance), Is.EqualTo((7, 4)));
            battle.Submit(battle.EndPlayerTurn());
            battle.AdvanceToPlayerOrDay();
            var strike = battle.Buffers.CombatResultHistoryReadSink.Results.Single(r => r.Events.Any(e => e is CombatStage1RoarImpactEvent));
            Assert.That(strike.Events.OfType<CombatStage1RoarImpactEvent>().Single().Reservation.SameValues(fan), Is.True);
            Assert.That(Losses(strike.Events), Does.Contain(roar.CurrentBaseDamage));
            var resumed = Inspect(battle, boss).Stage1Boss;
            Assert.That(resumed.Phase, Is.EqualTo(Stage1RoarPhase.Wave));
            Assert.That(((Stage1StompPatternFacts)resumed.Patterns[1]).Thresholds.All(t => t.Consumed), Is.True);
            Assert.That(wave.LowHealthColumnLimit, Is.EqualTo(3));
            var nextWarning = battle.Buffers.CombatResultHistoryReadSink.Results.SelectMany(r => r.Events)
                .OfType<CombatSoundWaveWarningEvent>().Last().Reservation;
            Assert.That(combat.Current.SoundWave.SameValues(nextWarning), Is.True);
            Assert.That(nextWarning.Columns.Count, Is.EqualTo(2));
        }

        private static int[] Losses(System.Collections.Generic.IEnumerable<CombatEvent> events) =>
            events.OfType<CombatCharacterEvent>().Where(e => e.Kind == CombatEventKind.HealthChanged)
                .Select(e => e.Expected.Health.CurrentHealth - e.Final.Health.CurrentHealth).ToArray();

        [Test]
        public void FinishedEncounterPublishesStampedStageEndedWithoutPatterns()
        {
            using var battle = SoundWaveCycleTests.Open(actorPower: 100);
            var boss = battle.Character(EntityKey.Unit_Stage1Boss);
            battle.Submit(battle.Attack(battle.Actor, boss.Anchor.Value));
            var range = Inspect(battle, boss.EntityId);
            Assert.That(range.Succeeded, Is.False);
            Assert.That(range.FailureReason, Is.EqualTo(AttackFailureReason.StageEnded));
            Assert.That(range.Stage1Boss, Is.Null);
            Assert.That(range.MoveCells.IsEmpty && range.RangeCells.IsEmpty, Is.True);
        }

        [Test]
        public void LegacyRoarAndChapterTwoKeepTheirOwnPresentation()
        {
            var database = SoundWaveBossEntryTests.Database();
            database.SetUnit(new UnitData(EntityKey.Unit_Stage1Boss, UnitRole.Regular, UnitOwnerEligibility.EnemyOnly,
                1, 1, 60, 5, 4, CategoryKey.Boss, 10, 1, new UnitTraitData[] { new RoarTraitData(5) },
                targetingMethodKey: 1, behavior: new UnitBehaviorSpec(false, false, true), killReward: UnitKillRewardSpec.Excluded));
            using (var legacy = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config, database: database))
            {
                var id = legacy.Buffers.CombatStateReadSink.Current.CommandState.Objective.TargetEntityId;
                Assert.That(Inspect(legacy, id).Stage1Boss, Is.Null);
            }
            using var tail = TailBossPatternPublicationTests.Open(TailBossPatternPublicationTests.Definition());
            var state = tail.Buffers.CombatStateReadSink.Current;
            Assert.That(Inspect(tail, state.CommandState.Objective.TargetEntityId).Stage1Boss, Is.Null);
            Assert.That(state.ReadTailBossPresentation(tail.Buffers.CharacterReadSink).Patterns.Select(p => p.Key),
                Is.EqualTo(new[] { BossPatternKey.TerrainShatter, BossPatternKey.TailSweep }));
        }

        [TestCase("revision")]
        [TestCase("turn")]
        [TestCase("replacement")]
        public void SourceChangeDuringAssemblyDiscardsAnswerAndAllowsRetry(string change)
        {
            using var source = new EnemyDecisionSourceStampTests.SourceFixture();
            var battle = source.Battle;
            var buffers = battle.Buffers;
            var combat = buffers.CombatStateReadSink;
            var service = new CombatPreviewService(source.Assembler, Array.Empty<IMovementTileRule>());
            service.PostBindService(source.Reader);
            Inspect(battle, battle.Main.EntityId);
            Assert.That(combat.TryGetLatestPreview(out var previous), Is.True);
            var selected = battle.Actor.EntityId;
            int pending = buffers.CombatViewWriteSink.SetPreview(CombatViewPreviewData.UnitAttackRange(selected));
            long revision = combat.QueryRevision;
            long sequence = combat.Current.CommandState.Turn.ControllerTurnSequence;
            source.Definitions.OnRead = () =>
            {
                source.Definitions.OnRead = null;
                if (change == "replacement")
                {
                    selected = battle.Main.EntityId;
                    pending = buffers.CombatViewWriteSink.SetPreview(CombatViewPreviewData.UnitAttackRange(selected));
                }
                else if (change == "revision")
                {
                    var actor = battle.Actor;
                    buffers.BattleWriteSink.Apply(new CharacterChanges(new[] { new CharacterStateChange(actor,
                        HeldEnvironmentEffects.AcquireBadge(actor, 91)) }, Array.Empty<SoulCountChange>()));
                    Assert.That(combat.QueryRevision, Is.GreaterThan(revision));
                    Assert.That(combat.Current.CommandState.Turn.ControllerTurnSequence, Is.EqualTo(sequence));
                }
                else
                {
                    // 리비전을 고정해 턴 검사가 독립적으로 오래된 응답을 막는지 확인한다.
                    var state = combat.Current.CommandState;
                    var turn = state.Turn;
                    var next = new CombatTurnFacts(turn.StagePhase, turn.ControllerPhase, sequence + 1,
                        turn.CompletedPlayerTurnCount, turn.EnemyOrigins, turn.Summons, turn.CompletedControllerTurnCount);
                    ((ICombatStateBufferStore)combat).InstallMovementUndoState((
                        new CombatStateData(combat.Current, state.With(turn: next)), revision, revision));
                }
            };
            Assert.That(service.ProcessLatestPreview(), Is.False);
            Assert.That(combat.AnsweredPreviewNumber, Is.EqualTo(previous.RequestNumber));
            Assert.That(combat.TryGetLatestPreview(out var retained), Is.True);
            Assert.That(retained, Is.SameAs(previous));
            Assert.That(service.ProcessLatestPreview(), Is.True);
            Assert.That(combat.TryGetLatestPreview(out var fresh), Is.True);
            Assert.That(fresh.RequestNumber, Is.EqualTo(pending));
            Assert.That(fresh.UnitRange.Value.UnitId, Is.EqualTo(selected));
            Assert.That(fresh.UnitRange.Value.SourceRevision, Is.EqualTo(combat.QueryRevision));
        }

        [Test]
        public void InvalidDefinitionDuringInspectionOfCurrentBattleStillThrows()
        {
            using var source = new EnemyDecisionSourceStampTests.SourceFixture();
            var preview = new CombatPreviewService(source.Assembler, Array.Empty<IMovementTileRule>());
            preview.PostBindService(source.Reader);
            var buffers = source.Battle.Buffers;
            int answered = buffers.CombatStateReadSink.AnsweredPreviewNumber;
            buffers.CombatViewWriteSink.SetPreview(CombatViewPreviewData.UnitAttackRange(source.Battle.Actor.EntityId));
            var failure = new InvalidOperationException("Invalid test definition");
            source.Definitions.OnRead = () => throw failure;
            Assert.That(Assert.Throws<InvalidOperationException>(() => preview.ProcessLatestPreview()), Is.SameAs(failure));
            Assert.That(buffers.CombatStateReadSink.AnsweredPreviewNumber, Is.EqualTo(answered));
        }

        [Test]
        public void ExitDuringAssemblyDiscardsInspectionWithoutReadingTheClearedRoster()
        {
            using var source = new EnemyDecisionSourceStampTests.SourceFixture();
            var battle = source.Battle;
            var buffers = battle.Buffers;
            var combat = buffers.CombatStateReadSink;
            var preview = new CombatPreviewService(source.Assembler, Array.Empty<IMovementTileRule>());
            preview.PostBindService(source.Reader);
            Inspect(battle, battle.Main.EntityId);
            var answered = combat.AnsweredPreviewNumber;
            buffers.CombatViewWriteSink.SetPreview(CombatViewPreviewData.UnitAttackRange(battle.Actor.EntityId));
            source.Definitions.OnRead = buffers.BattleWriteSink.EndBattle;
            Assert.That(preview.ProcessLatestPreview(), Is.False);
            Assert.That(combat.HasBattle, Is.False);
            Assert.That(combat.TryGetLatestPreview(out _), Is.False);
            Assert.That(combat.AnsweredPreviewNumber, Is.EqualTo(answered));
        }

        [Test]
        public void ExitAndReentryDiscardInFlightInspectionEvenWithMatchingRequestRevisionAndTurn()
        {
            var database = SoundWaveBossEntryTests.Database();
            // 두 노드를 연달아 방문하므로 같은 보스 전투 정의를 일반 맵 노드에 배치한다.
            var stage = database.Stage;
            database.SetStage(new StageRootData(stage.StageKey, stage.MapKey, StageMapRole.Regular, stage.StageData));
            using var game = new PlayerSkillRuntimeFixture(database);
            game.Enter(2);
            var buffers = game.Buffers;
            var combat = buffers.CombatStateReadSink;
            var boss = combat.Current.CommandState.Objective.TargetEntityId;
            int request = buffers.CombatViewWriteSink.SetPreview(CombatViewPreviewData.UnitAttackRange(boss));
            int answered = combat.AnsweredPreviewNumber;
            long oldBattle = combat.BattleInstanceId;
            long initialRevision = combat.QueryRevision;
            long initialTurn = combat.Current.CommandState.Turn.ControllerTurnSequence;
            var builder = new SystemBuilderHelper();
            builder.AddService<IBufferQuery>(buffers);
            var reader = builder.BuildSystemReader().ServiceStoreReader;
            var artifacts = new ArtifactLoadoutReader();
            artifacts.InitData(database);
            artifacts.PostBindService(reader);
            var definitions = new EnemyDecisionSourceStampTests.MutableDefinitions
            {
                Value = CoreIntegrationTestData.DatabaseSource(buffers).Read(database, 1, new StageKey(1101))
            };
            var assembler = new CombatInputAssembler(definitions, artifacts);
            assembler.PostBindService(reader);
            var preview = new CombatPreviewService(assembler, Array.Empty<IMovementTileRule>());
            preview.PostBindService(reader);
            definitions.OnRead = () =>
            {
                game.DeployMain(CellCoord.Zero);
                var target = buffers.CharacterReadSink.Characters.Single(c => c.EntityId == boss).ToFacts();
                buffers.BattleWriteSink.Apply(new CharacterChanges(new[] { new CharacterStateChange(target,
                    target.WithHealth(new HealthStateSnapshot(1, target.Health.MaxHealth))) }, Array.Empty<SoulCountChange>()));
                var main = buffers.CharacterReadSink.Characters.Single(c => c.CharacterKey == EntityKey.Unit_Akimbo);
                game.Submit(CombatViewCommandData.Attack(main.EntityId, AttackAim.ForCell(target.Anchor.Value),
                    oldBattle, combat.Current.CommandState.Turn.ControllerTurnSequence));
                Assert.That(combat.Phase, Is.EqualTo(CombatFlowPhase.Finished));
                game.Core.BattleCompletion.EndBattle();
                Assert.That(game.Core.CombatPreview.ProcessLatestPreview(), Is.False);
                game.Enter(3);
            };
            Assert.That(preview.ProcessLatestPreview(), Is.False);
            Assert.That(combat.BattleInstanceId, Is.GreaterThan(oldBattle));
            Assert.That((combat.QueryRevision, combat.Current.CommandState.Turn.ControllerTurnSequence),
                Is.EqualTo((initialRevision, initialTurn)));
            Assert.That(buffers.CombatViewReadSink.Preview.Number, Is.EqualTo(request));
            Assert.That(combat.AnsweredPreviewNumber, Is.EqualTo(answered));
            Assert.That(combat.TryGetLatestPreview(out _), Is.False);
            var newBoss = combat.Current.CommandState.Objective.TargetEntityId;
            int next = buffers.CombatViewWriteSink.SetPreview(CombatViewPreviewData.UnitAttackRange(newBoss));
            Assert.That(game.Core.CombatPreview.ProcessLatestPreview(), Is.True);
            Assert.That(combat.TryGetLatestPreview(out var newAnswer), Is.True);
            Assert.That(newAnswer.RequestNumber, Is.EqualTo(next));
            Assert.That(newAnswer.UnitRange.Value.Stage1Boss.BossId, Is.EqualTo(newBoss));
            Assert.That(newAnswer.UnitRange.Value.SourceRevision, Is.EqualTo(combat.QueryRevision));
        }

        [Test]
        public void SourceStampRetainsOwnedCellsAndRejectsInvalidRevisions()
        {
            var id = new EntityId(17);
            var range = new[] { CellCoord.Up };
            var move = new[] { CellCoord.Zero };
            var success = UnitAttackRangeResult.Success(id, range, move);
            var failure = UnitAttackRangeResult.Failure(AttackFailureReason.BasicAttackDisabled, id, move);
            range[0] = move[0] = new CellCoord(9, 9);
            Assert.That(success.RangeCells.Span[0], Is.EqualTo(CellCoord.Up));
            foreach (var original in new[] { success, failure })
            {
                Assert.That(original.SourceRevision, Is.Zero);
                var stamped = original.WithSourceRevision(5);
                Assert.That(stamped.SourceRevision, Is.EqualTo(5));
                Assert.That(stamped.MoveCells.Span[0], Is.EqualTo(CellCoord.Zero));
                Assert.That(stamped.MoveCells.Equals(original.MoveCells) && stamped.RangeCells.Equals(original.RangeCells), Is.True);
                Assert.That((stamped.UnitId, stamped.Succeeded, stamped.FailureReason),
                    Is.EqualTo((id, original.Succeeded, original.FailureReason)));
                Assert.Throws<ArgumentOutOfRangeException>(() => original.WithSourceRevision(0));
            }
            Assert.Throws<InvalidOperationException>(() => default(UnitAttackRangeResult).WithSourceRevision(1));
        }

        private static UnitAttackRangeResult Inspect(ConfiguredMovementBattle battle, EntityId id)
        {
            var gameplay = battle.CaptureGameplay();
            var buffers = battle.Buffers;
            int request = buffers.CombatViewWriteSink.SetPreview(CombatViewPreviewData.UnitAttackRange(id));
            Assert.That(battle.Core.CombatPreview.ProcessLatestPreview(), Is.True);
            Assert.That(buffers.CombatStateReadSink.TryGetLatestPreview(out var answer), Is.True);
            Assert.That(answer.RequestNumber, Is.EqualTo(request));
            Assert.That(answer.UnitRange.Value.UnitId, Is.EqualTo(id));
            Assert.That(answer.UnitRange.Value.SourceRevision, Is.EqualTo(buffers.CombatStateReadSink.QueryRevision));
            Assert.That(answer.UnitRange.Value.SourceRevision, Is.Positive);
            Assert.That(battle.CaptureGameplay(), Is.EqualTo(gameplay));
            return answer.UnitRange.Value;
        }
    }
}
