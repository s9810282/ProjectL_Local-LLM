#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.DataBaseSystem;
using ProjectL.Systems.RuntimeSystem.BufferSystems.CombatView;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CombatSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.Items;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Tests.CoreIntegration
{
    public sealed class DevelopmentVictoryPublicationTests
    {
        [TestCase(false, 0)]
        [TestCase(true, 40)]
        public void SettlesAccruedGoldAndOneReceiptThroughTheNumberedCommand(bool killEnemy, int bonus)
        {
            var source = new RewardSource();
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config, source, enterCombat: false);
            var buffers = battle.Buffers;
            var bag = ItemInventoryCalculator.Grant(buffers.ItemInventoryReadSink.Current,
                new[] { source.Bag }, source.Bag.Key, 1);
            buffers.ItemInventoryWriteSink.PublishGrant(bag.Change);
            battle.Submit(CombatViewCommandData.EquipItem(battle.Main.EntityId, source.Bag.Key));
            battle.Submit(CombatViewCommandData.EnterCombat());
            battle.AdvanceToPlayerOrDay();
            if (killEnemy)
                battle.Submit(battle.Attack(battle.Actor, battle.Character(EntityKey.Unit_Demon).Anchor.Value));

            var state = buffers.CombatStateReadSink;
            var current = state.Current.CommandState;
            var enemy = battle.Character(EntityKey.Unit_Demon);
            int gold = buffers.CurrencyReadSink.Amount;
            int fame = buffers.FameReadSink.Amount;
            int kills = buffers.RunProgressReadSink.EnemiesDefeated;
            int sequence = state.LatestResultSequence;
            long turn = current.Turn.ControllerTurnSequence;
            var request = CombatViewCommandData.DevelopmentVictory(state.BattleInstanceId, turn);
            battle.Submit(request);

            Assert.That(buffers.CombatResultReadSink.TryGetLatest(out var result), Is.True);
            Assert.That(result.CommandKind, Is.EqualTo(CombatCommandKind.DevelopmentVictory));
            Assert.That(result.Outcome.Value.Reason, Is.EqualTo(StageOutcomeReason.DevelopmentVictory));
            Assert.That(result.Attack, Is.Null);
            Assert.That(result.ActionUseSettlement, Is.Null);
            Assert.That(result.Sequence, Is.EqualTo(sequence + 1));
            Assert.That(state.Current.CommandState.Turn.ControllerTurnSequence, Is.EqualTo(turn));
            Assert.That(battle.Character(EntityKey.Unit_Demon).Health.IsDead, Is.EqualTo(enemy.Health.IsDead));
            Assert.That(buffers.RunProgressReadSink.EnemiesDefeated, Is.EqualTo(kills));
            Assert.That(buffers.CurrencyReadSink.Amount, Is.EqualTo(gold + 7 + bonus));
            Assert.That(buffers.FameReadSink.Amount, Is.EqualTo(fame + 8));
            var receipt = state.Completion.Rewards;
            Assert.That(receipt.KillGoldEarned, Is.EqualTo(killEnemy ? 40 : 0));
            Assert.That(receipt.ItemBonusGold, Is.EqualTo(bonus));
            Assert.That(receipt.Characters.Count, Is.EqualTo(current.Rewards.ClearParticipantIds.Count));
            Assert.That(result.Events.OfType<CombatItemEvent>().Count(e => e.Stage == ItemEventStage.VictorySettlement),
                Is.EqualTo(bonus > 0 ? 1 : 0));

            var completed = state.Completion;
            Assert.That(buffers.BattleWriteSink.CompleteBattle(completed), Is.False);
            buffers.CombatViewWriteSink.Submit(request);
            Assert.That(battle.Core.CombatCommands.ProcessNextCommand(), Is.True);
            Assert.That(buffers.CombatResultReadSink.TryGetLatest(out var repeated), Is.True);
            Assert.That(repeated.Accepted, Is.False);
            Assert.That(state.Completion, Is.SameAs(completed));
            Assert.That(buffers.CurrencyReadSink.Amount, Is.EqualTo(gold + 7 + bonus));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void StaleBattleOrLaterTurnIsAcknowledgedWithoutSettlement(bool laterTurn)
        {
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config,
                new ConfiguredMovementBattle.EncounterSource(new CellCoord(0, 4)));
            var buffers = battle.Buffers;
            var state = buffers.CombatStateReadSink;
            long battleId = state.BattleInstanceId;
            long turn = state.Current.CommandState.Turn.ControllerTurnSequence;
            if (laterTurn)
            {
                battle.Submit(battle.EndPlayerTurn());
                battle.AdvanceToPlayerOrDay();
                Assert.That(state.Current.CommandState.Turn.ControllerTurnSequence, Is.GreaterThan(turn));
            }
            int number = buffers.CombatViewWriteSink.Submit(
                CombatViewCommandData.DevelopmentVictory(laterTurn ? battleId : battleId + 1, turn));
            var before = state.Current.CommandState;
            long revision = state.QueryRevision;
            int gold = buffers.CurrencyReadSink.Amount;
            int fame = buffers.FameReadSink.Amount;
            var characters = buffers.CharacterReadSink.Characters.Select(c => c.ToFacts()).ToArray();
            Assert.That(battle.Core.CombatCommands.ProcessNextCommand(), Is.True);
            Assert.That(state.HandledCommandNumber, Is.EqualTo(number));
            Assert.That(buffers.CombatResultReadSink.TryGetLatest(out var result), Is.True);
            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reason, Is.EqualTo("StaleTurn"));
            Assert.That(result.Events, Is.Empty);
            Assert.That(state.Completion, Is.Null);
            Assert.That(state.QueryRevision, Is.EqualTo(revision));
            Assert.That(state.Current.CommandState.SameValues(before), Is.True);
            Assert.That(buffers.CurrencyReadSink.Amount, Is.EqualTo(gold));
            Assert.That(buffers.FameReadSink.Amount, Is.EqualTo(fame));
            Assert.That(buffers.CharacterReadSink.Characters.Select(c => c.ToFacts())
                .Zip(characters, (current, original) => current.SameValues(original)), Is.All.True);
            Assert.That(buffers.CharacterReadSink.Characters.Count, Is.EqualTo(characters.Length));
        }

        [Test]
        public void DesignatedBossVictoryCancelsAnActiveSoundWaveWithoutKillingBoss()
        {
            using var battle = SoundWaveBossEntryTests.Open();
            var state = battle.Buffers.CombatStateReadSink;
            var boss = battle.Character(EntityKey.Unit_Stage1Boss);
            Assert.That(state.Current.SoundWave.IsActive, Is.True);

            battle.Submit(CombatViewCommandData.DevelopmentVictory(state.BattleInstanceId,
                state.Current.CommandState.Turn.ControllerTurnSequence));

            Assert.That(state.Completion.Outcome.Reason, Is.EqualTo(StageOutcomeReason.DevelopmentVictory));
            Assert.That(state.Completion.Rewards, Is.Not.Null);
            Assert.That(state.Current.SoundWave.IsActive, Is.False);
            Assert.That(state.Current.Stage1Pattern.SameValues(Stage1PatternState.Empty), Is.True);
            Assert.That(battle.Character(EntityKey.Unit_Stage1Boss).Health, Is.EqualTo(boss.Health));
            Assert.That(battle.Buffers.CombatResultReadSink.TryGetLatest(out var result), Is.True);
            Assert.That(result.Events.OfType<CombatSoundWaveImpactEvent>(), Is.Empty);
        }

        [TestCase(false, StageOutcomeReason.EnemyHeadquartersDestroyed)]
        [TestCase(true, StageOutcomeReason.PlayerMainCharacterDied)]
        public void ExistingTerminalFactsKeepTheirNaturalReason(bool mainDead, StageOutcomeReason expected)
        {
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config,
                new ConfiguredMovementBattle.EncounterSource(terminalHeadquarters: true));
            var input = ReadDevelopmentInput(battle);
            var structures = input.State.Structures.Select(s => new StructureCombatFacts(s.EntityId, s.Definition,
                new HealthStateSnapshot(0, s.Health.MaxHealth), s.Anchor, s.Rotation, s.OccupiedCells, s.Owner)).ToArray();
            var characters = input.Characters.Select(c => mainDead && c.EntityId == battle.Main.EntityId
                ? c.WithHealth(new HealthStateSnapshot(0, c.Health.MaxHealth)) : c).ToArray();
            var terminal = input.WithWorld(input.State.With(structures: structures), characters, input.Main,
                input.SoulCounts, input.Souls, input.EnvironmentBindings);

            var result = CombatCommandCalculator.Calculate(terminal, Array.Empty<IMovementTileRule>());

            Assert.That(result.Accepted, Is.True, result.Reason);
            Assert.That(result.Outcome.Reason, Is.EqualTo(expected));
            Assert.That(result.RewardSettlement.KillCount, Is.Zero);
        }

        [Test]
        public void VictoryClearsAnArmedThornBombWithoutDetonatingIt()
        {
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config,
                new ConfiguredMovementBattle.EncounterSource(new CellCoord(0, 3)));
            var input = ReadDevelopmentInput(battle);
            var bomb = new ThornBombSnapshot(1, battle.Actor.EntityId, Owner.Player,
                battle.Character(EntityKey.Unit_Demon).EntityId, CellCoord.Zero, 10, 100,
                input.State.Turn.ControllerTurnSequence + 2);
            var armed = input.WithWorld(input.State.With(thornBombs: new ThornBombStateSet(2, new[] { bomb })),
                input.Characters, input.Main, input.SoulCounts, input.Souls, input.EnvironmentBindings);

            var result = CombatCommandCalculator.Calculate(armed, Array.Empty<IMovementTileRule>());

            Assert.That(result.Accepted, Is.True, result.Reason);
            Assert.That(result.FinalState.ThornBombs.Bombs, Is.Empty);
            Assert.That(result.FinalState.ThornBombs.NextBombId, Is.EqualTo(2));
            Assert.That(result.Events.OfType<CombatThornBombDetonatedEvent>(), Is.Empty);
        }

        [Test]
        public void OrdinaryCommandCannotPublishDevelopmentReasonWithoutMoneyBag()
        {
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config,
                new ConfiguredMovementBattle.EncounterSource(terminalHeadquarters: true));
            var publication = battle.Publication();
            var victory = CombatCommandCalculator.Calculate(publication.Attack(battle.Actor, new CellCoord(1, 3)),
                Array.Empty<IMovementTileRule>());
            Assert.That(victory.Outcome.Reason, Is.EqualTo(StageOutcomeReason.EnemyHeadquartersDestroyed));
            var before = battle.CaptureStores();
            Assert.Throws<ArgumentException>(() => new CombatCommandTransition(victory.Input, true, "",
                victory.Characters, victory.Field, victory.FinalState,
                new StageOutcomeSnapshot(StageOutcome.Victory, StageOutcomeReason.DevelopmentVictory)));
            Assert.Throws<ArgumentException>(() => new CombatCommandTransition(victory.Input, true, "",
                victory.Characters, victory.Field, victory.FinalState, victory.Outcome,
                events: new[] { new CombatOutcomeEvent(new StageOutcomeSnapshot(StageOutcome.Victory,
                    StageOutcomeReason.DevelopmentVictory)) }));
            Assert.That(battle.CaptureStores(), Is.EqualTo(before));
        }

        [Test]
        public void DirectCompletionCannotPublishDevelopmentVictoryWithoutNumberedResult()
        {
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config,
                new ConfiguredMovementBattle.EncounterSource(terminalHeadquarters: true));
            var buffers = battle.Buffers;
            var before = new CoreIntegrationSnapshot(buffers);
            var completion = new BattleCompletionChanges(
                new CharacterChanges(Array.Empty<CharacterStateChange>(), Array.Empty<SoulCountChange>()),
                new StageOutcomeSnapshot(StageOutcome.Victory, StageOutcomeReason.DevelopmentVictory),
                ChapterProgressionResult.FinishStage(1, new StageNodeId(2), new StageKey(1101), true));

            var error = Assert.Throws<InvalidOperationException>(() => buffers.BattleWriteSink.CompleteBattle(completion));
            Assert.That(error.Message, Does.Contain("개발 승리"));
            before.AssertUnchanged(buffers);
        }

        private static CombatCommandInput ReadDevelopmentInput(ConfiguredMovementBattle battle)
        {
            var state = battle.Buffers.CombatStateReadSink;
            long battleId = state.BattleInstanceId;
            long turn = state.Current.CommandState.Turn.ControllerTurnSequence;
            int number = battle.Buffers.CombatViewWriteSink.Submit(CombatViewCommandData.DevelopmentVictory(battleId, turn));
            return battle.Publication().Assembler.Assemble(new CombatActionRequest(number, CombatCommandKind.DevelopmentVictory,
                default, default, expectedBattleInstanceId: battleId, expectedControllerTurnSequence: turn));
        }

        private sealed class RewardSource : IBattleInitializationSource
        {
            internal ItemDefinition Bag { get; } = new(5, new MoneyBagItemSpec(2));

            public BattleInitialization Read(IDataBaseQueryContext database, int chapterKey, StageKey stageKey)
            {
                var source = new ConfiguredMovementBattle.EncounterSource(new CellCoord(0, 3), terminalHeadquarters: true)
                    .Read(database, chapterKey, stageKey);
                var enemy = source.Units.Single(u => u.Key == EntityKey.Unit_Demon);
                var target = new UnitSpec(enemy.Key, enemy.Role, enemy.FootprintWidth, enemy.FootprintHeight,
                    enemy.FootprintLocalCells.ToArray(), 1, enemy.MoveMethod, enemy.AttackRange, enemy.CategoryKey,
                    0, 0, enemy.Priority, enemy.Traits.ToArray(), enemy.OwnerEligibility, enemy.Occlusion,
                    new UnitBehaviorSpec(false, true, false), killReward: new UnitKillRewardSpec(40, 0));
                var units = source.Units.Select(u => u.Key == target.Key ? target : u).ToArray();
                var profiles = source.AttackProfiles.Select(p => p.Definition.Key == target.Key
                    ? new CombatAttackProfile(target, p.Method) : p).ToArray();
                return new BattleInitialization(source.Stage, source.MainAnchor, source.MainRotation, units, source.Structures,
                    source.Categories, profiles, itemDefinitions: new[] { Bag }, clearRewards: source.ClearRewards);
            }
        }
    }
}
#endif
