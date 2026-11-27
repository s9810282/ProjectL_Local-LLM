using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.DataBaseSystem.Data.Common;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Combat;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Item;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Targeting.Item;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Unit.Item;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Unit.Trait;
using ProjectL.Systems.RuntimeSystem.BufferSystems.CombatView;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Tests.CoreIntegration
{
    public sealed class SoundWaveCycleTests
    {
        internal static ConfiguredMovementBattle Open(int actorPower = 5, bool enemyArea = false)
        {
            var db = SoundWaveBossEntryTests.Database();
            if (enemyArea)
                db.SetTargetingMethod(new TargetingMethodData(3, TargetingShape.RadialSquare, TargetingChoiceMode.All, TargetingSplash.None, 0));
            db.SetUnit(new UnitData(EntityKey.Unit_Gravekeeper, UnitRole.Regular, UnitOwnerEligibility.EnemyOnly,
                1, 1, 40, 0, 7, CategoryKey.Main, 1, 1, Array.Empty<UnitTraitData>(), targetingMethodKey: enemyArea ? 3 : 1,
                behavior: new UnitBehaviorSpec(false, true, false), killReward: UnitKillRewardSpec.Excluded));
            db.SetUnit(new UnitData(EntityKey.Unit_Cowboy, UnitRole.Regular, UnitOwnerEligibility.Both,
                1, 1, 20, 0, 7, CategoryKey.Rider, actorPower, 1, Array.Empty<UnitTraitData>(), targetingMethodKey: 1,
                killReward: UnitKillRewardSpec.Excluded));
            db.SetStage(new StageRootData(1101, 1, StageMapRole.Boss, new CombatStageDetail(42, "field", 1, 0, 1,
                new[] {
                    new EntityPlacement(EntityKey.Unit_Stage1Boss, new CellCoord(0, 3), Rotation4.R0, isVictoryTarget: true),
                    new EntityPlacement(EntityKey.Unit_Gravekeeper, new CellCoord(6, 4), Rotation4.R0)
                }, Array.Empty<EntityKey>(), Array.Empty<EntityPlacement>(), EntityKey.None, CellCoord.Zero,
                Rotation4.R0, CellCoord.Zero, Rotation4.R0, null, objectiveKind: BattleObjectiveKind.DesignatedBossDefeated)));
            return new ConfiguredMovementBattle(ConfiguredMovementBattle.Config, database: db);
        }

        [Test]
        public void MovementAndEnemyActionsResolveTheAnnouncedColumnsBeforeNextWarning()
        {
            using var battle = Open();
            var buffers = battle.Buffers;
            var state = buffers.CombatStateReadSink;
            var first = state.Current.SoundWave;
            var firstEvent = buffers.CombatResultHistoryReadSink.Results.SelectMany(r => r.Events)
                .OfType<CombatSoundWaveWarningEvent>().Single();
            Assert.That(firstEvent.Reservation.SameValues(first), Is.True);
            Assert.That(first.Columns.Count, Is.EqualTo(2));
            Assert.That(first.ControllerTurnSequence, Is.EqualTo(state.Current.CommandState.Turn.ControllerTurnSequence));
            var random = state.Current.CommandState.EnvironmentProgress.RandomState;

            // 공개된 열 경계를 실제 이동으로 넘는다. 경로 조회와 실행 모두 같은 예고를 본다.
            int start = battle.Actor.Anchor.Value.X;
            int target = Enumerable.Range(1, 5).First(x => first.ContainsColumn(x) != first.ContainsColumn(start));
            var path = Enumerable.Range(start, target - start + 1).Select(x => new CellCoord(x, 1)).ToArray();
            var move = battle.PreviewMove(battle.Actor, path);
            Assert.That(state.Current.SoundWave.SameValues(first), Is.True);
            Assert.That(state.Current.CommandState.EnvironmentProgress.RandomState, Is.EqualTo(random));
            battle.Submit(move);
            Assert.That(battle.Actor.Anchor, Is.EqualTo(path.Last()));
            Assert.That(state.Current.SoundWave.SameValues(first), Is.True);
            Assert.That(state.Current.CommandState.EnvironmentProgress.RandomState, Is.EqualTo(random));

            var hammer = battle.Character(EntityKey.Unit_DynamiteHammer);
            var entrance = new CellCoord(3, 0);
            Assert.That(first.ContainsColumn(hammer.Anchor.Value.X), Is.False);
            Assert.That(first.ContainsColumn(entrance.X), Is.True);
            battle.Move(hammer, entrance);

            var endCommand = battle.EndPlayerTurn();
            battle.Submit(endCommand);
            var ordinaryId = battle.Character(EntityKey.Unit_Gravekeeper).EntityId;
            bool ordinaryActed = false;
            bool impacted = false;
            for (int i = 0; i < 32 && !impacted; i++)
            {
                int hp = battle.Actor.Health.CurrentHealth;
                int hammerHp = battle.Character(EntityKey.Unit_DynamiteHammer).Health.CurrentHealth;
                Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
                Assert.That(buffers.CombatResultReadSink.TryGetLatest(out var result), Is.True);
                if (result.Attack?.AttackerId == ordinaryId) ordinaryActed = true;
                var impact = result.Events.OfType<CombatSoundWaveImpactEvent>().SingleOrDefault();
                if (impact == null)
                {
                    Assert.That(state.Current.SoundWave.SameValues(first), Is.True);
                    continue;
                }
                Assert.That(ordinaryActed, Is.True);
                Assert.That(impact.Reservation.SameValues(first), Is.True);
                var events = result.Events.ToList();
                Assert.That(events.IndexOf(impact), Is.LessThan(events.FindIndex(e => e.Kind == CombatEventKind.EnemyPhaseEnded)));
                Assert.That(battle.Actor.Health.CurrentHealth, Is.EqualTo(hp - (first.ContainsColumn(target) ? 5 : 0)));
                Assert.That(battle.Character(EntityKey.Unit_DynamiteHammer).Health.CurrentHealth, Is.EqualTo(hammerHp - 5));
                Assert.That(state.Current.SoundWave.IsActive, Is.False);
                impacted = true;
            }
            Assert.That(impacted, Is.True);
            battle.AdvanceToPlayerOrDay();
            var second = state.Current.SoundWave;
            Assert.That(second.IsActive, Is.True);
            Assert.That(second.ControllerTurnSequence, Is.GreaterThan(first.ControllerTurnSequence));
            Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.False);
            buffers.CombatViewWriteSink.Submit(endCommand);
            Assert.That(battle.Core.CombatCommands.ProcessNextCommand(), Is.True);
            Assert.That(buffers.CombatResultReadSink.TryGetLatest(out var rejected), Is.True);
            Assert.That(rejected.Accepted, Is.False);
            Assert.That(state.Current.SoundWave.SameValues(second), Is.True);
            Assert.That(buffers.CombatResultHistoryReadSink.Results.SelectMany(r => r.Events)
                .OfType<CombatSoundWaveImpactEvent>().Count(), Is.EqualTo(1));
        }

        [Test]
        public void CrossingHalfHealthAffectsOnlyTheFollowingWarning()
        {
            using var battle = Open(actorPower: 50);
            var state = battle.Buffers.CombatStateReadSink;
            var first = state.Current.SoundWave;
            battle.Submit(battle.Attack(battle.Actor, new CellCoord(0, 3)));
            Assert.That(battle.Character(EntityKey.Unit_Stage1Boss).Health.CurrentHealth, Is.EqualTo(50));
            Assert.That(state.Current.SoundWave.SameValues(first), Is.True);
            battle.Submit(battle.EndPlayerTurn());
            battle.AdvanceToPlayerOrDay();
            var impact = battle.Buffers.CombatResultHistoryReadSink.Results.SelectMany(r => r.Events)
                .OfType<CombatSoundWaveImpactEvent>().Single();
            Assert.That(impact.Reservation.SameValues(first), Is.True);
            Assert.That(state.Current.Stage1Pattern.Roar.IsActive, Is.True);
            // 포효 뒤에도 가장자리 이웃을 합쳐 세 열 이상의 후보가 남도록 라이더를 엄폐 칸으로 이동한다.
            battle.Move(battle.Actor, new CellCoord(1, 1));
            battle.Submit(battle.EndPlayerTurn());
            battle.AdvanceToPlayerOrDay();
            Assert.That(state.Current.SoundWave.Columns.Count, Is.EqualTo(3));
        }

        [Test]
        public void BossDeathClearsTheWarningBeforeAnyEnemyImpact()
        {
            using var battle = Open(actorPower: 100);
            var state = battle.Buffers.CombatStateReadSink;
            Assert.That(state.Current.SoundWave.IsActive, Is.True);
            battle.Submit(battle.Attack(battle.Actor, new CellCoord(0, 3)));
            Assert.That(state.Current.Phase, Is.EqualTo(CombatFlowPhase.Finished));
            Assert.That(state.Current.SoundWave.IsActive, Is.False);
            Assert.That(battle.Buffers.CombatResultHistoryReadSink.Results.SelectMany(r => r.Events)
                .OfType<CombatSoundWaveImpactEvent>(), Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void EnteringAWarnedColumnPublishesTwoCellPushOrPitDeath(bool pit)
        {
            var cliff = new StaticTerrainPlacementData(71, new CellCoord(3, 1), StaticTerrainKind.Cliff,
                new[] { Owner.Player, Owner.Enemy });
            var db = SoundWaveBossEntryTests.Database(terrain: pit ? new[] { cliff } : null);
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config, database: db);
            var state = battle.Buffers.CombatStateReadSink;
            Assert.That(state.Current.SoundWave.ContainsColumn(3), Is.True);
            var id = battle.Actor.EntityId;
            battle.Submit(battle.PreviewMove(battle.Actor, new CellCoord(0, 1), new CellCoord(1, 1),
                new CellCoord(2, 1), new CellCoord(2, 2), new CellCoord(3, 2)));
            battle.Submit(battle.EndPlayerTurn());
            battle.AdvanceToPlayerOrDay();
            var impact = battle.Buffers.CombatResultHistoryReadSink.Results.Single(r =>
                r.Events.OfType<CombatSoundWaveImpactEvent>().Any());
            Assert.That(battle.Actor.Health.IsDead, Is.EqualTo(pit));
            if (pit)
                Assert.That(impact.Events.OfType<CombatFallEvent>().Single(e => e.EntityId == id).Cell, Is.EqualTo(new CellCoord(3, 1)));
            else
                Assert.That(battle.Actor.Anchor, Is.EqualTo(new CellCoord(3, 0)));
        }

        [Test]
        public void LethalImpactEndsBattleAndConsumesTheWarning()
        {
            var database = SoundWaveBossEntryTests.Database();
            database.SetUnit(new UnitData(EntityKey.Unit_Akimbo, UnitRole.MainCharacter, UnitOwnerEligibility.PlayerOnly,
                1, 1, 1, 0, 7, CategoryKey.Main, 5, 1, Array.Empty<UnitTraitData>(), targetingMethodKey: 1,
                killReward: UnitKillRewardSpec.Excluded));
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config, database: database);
            var state = battle.Buffers.CombatStateReadSink;
            Assert.That(state.Current.SoundWave.ContainsColumn(battle.Main.Anchor.Value.X), Is.True);
            battle.Submit(battle.EndPlayerTurn());
            battle.AdvanceToPlayerOrDay();
            Assert.That(state.Current.Phase, Is.EqualTo(CombatFlowPhase.Finished));
            Assert.That(state.Current.SoundWave.IsActive, Is.False);
            var events = battle.Buffers.CombatResultHistoryReadSink.Results.SelectMany(r => r.Events).ToArray();
            Assert.That(events.OfType<CombatSoundWaveWarningEvent>().Count(), Is.EqualTo(1));
            Assert.That(events.OfType<CombatSoundWaveImpactEvent>().Count(), Is.EqualTo(1));
            Assert.That(battle.Main.Health.IsDead, Is.True);
        }

        [Test]
        public void OrdinaryStageCompletesTheSameTurnCycleWithoutAWave()
        {
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config);
            Assert.That(battle.Buffers.CombatStateReadSink.Current.SoundWave.IsActive, Is.False);
            battle.Submit(battle.EndPlayerTurn());
            battle.AdvanceToPlayerOrDay();
            Assert.That(battle.Buffers.CombatStateReadSink.Current.SoundWave.IsActive, Is.False);
            Assert.That(battle.Buffers.CombatResultHistoryReadSink.Results.SelectMany(r => r.Events)
                .Any(e => e is CombatSoundWaveWarningEvent or CombatSoundWaveImpactEvent), Is.False);
        }
    }
}
