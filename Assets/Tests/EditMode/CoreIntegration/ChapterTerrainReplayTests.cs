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
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;

namespace ProjectL.Tests.CoreIntegration
{
    public sealed class ChapterTerrainReplayTests
    {
        private static readonly CellCoord Cowboy = new(0, 1);
        private static readonly CellCoord Hammer = new(2, 0);
        private static readonly CellCoord PreviewEnd = new(0, 2);
        private static readonly CellCoord Demon = new(0, 3);
        private static readonly Owner[] BothSides = { Owner.Player, Owner.Enemy };
        private static readonly FumaroleRoll[] ChapterTwoRolls = { new(10, 15), new(20, 30), new(30, 45) };

        [TestCase(1)]
        [TestCase(2)]
        public void RepeatedPreviewPreservesBothTurnEndsAndEveryPublishedResult(int chapter)
        {
            using var previewed = OpenChapter(chapter);
            using var direct = OpenChapter(chapter);
            Assert.That(previewed.Buffers.CurrentProgressReadSink.CurrentMapKey, Is.EqualTo(chapter));
            Assert.That(previewed.Buffers.CurrentProgressReadSink.CurrentStage.StageKey, Is.EqualTo(chapter == 1 ? 1101 : 2101));
            var buffers = previewed.Buffers;
            var combat = buffers.CombatStateReadSink;
            uint seed = combat.Current.CommandState.EnvironmentProgress.RandomState;

            // 같은 명령 번호를 먼저 발급해 미리보기·명령의 공용 카운터까지 포함한 게시 결과를 그대로 대조한다.
            int number = buffers.CombatViewWriteSink.Submit(previewed.EndPlayerTurn());
            Assert.That(direct.Buffers.CombatViewWriteSink.Submit(direct.EndPlayerTurn()), Is.EqualTo(number));
            var gameplay = previewed.CaptureGameplay();
            var history = buffers.CombatResultHistoryReadSink.Results.ToArray();
            var request = CombatViewPreviewData.Move(previewed.Actor.EntityId, new MovementPath(new[] { Cowboy, PreviewEnd }));
            for (int i = 0; i < 3; i++)
            {
                int previewNumber = buffers.CombatViewWriteSink.SetPreview(request);
                Assert.That(previewed.Core.CombatPreview.ProcessLatestPreview(), Is.True);
                Assert.That(combat.TryGetLatestPreview(out var response), Is.True);
                Assert.That(response.RequestNumber, Is.EqualTo(previewNumber));
                Assert.That(response.Move.Value.CanMove, Is.True);
                Assert.That(previewed.CaptureGameplay(), Is.EqualTo(gameplay));
                Assert.That(buffers.CombatResultHistoryReadSink.Results, Is.EqualTo(history));
            }

            Assert.That(previewed.Core.CombatCommands.ProcessNextCommand(), Is.True);
            Assert.That(direct.Core.CombatCommands.ProcessNextCommand(), Is.True);
            var playerEnd = Latest(previewed);
            Assert.That(playerEnd.Accepted, Is.True, playerEnd.Reason);
            Assert.That(playerEnd.Events.Select(e => e.Kind), Does.Contain(chapter == 1
                ? CombatEventKind.QuicksandResolved : CombatEventKind.FumaroleResolved));
            Assert.That(combat.Current.CommandState.EnvironmentProgress.RandomState, Is.Not.EqualTo(seed));
            AssertSamePublication(previewed, direct);

            for (int step = 0; combat.Current.CommandState.Turn.CompletedControllerTurnCount < 2; step++)
            {
                Assert.That(step, Is.LessThan(64));
                Assert.That(previewed.Core.CombatAdvance.AdvanceCombat(), Is.True);
                Assert.That(direct.Core.CombatAdvance.AdvanceCombat(), Is.True);
                AssertSamePublication(previewed, direct);
            }
            Assert.That(Latest(previewed).Events.Select(e => e.Kind), Does.Contain(CombatEventKind.EnemyPhaseEnded));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FumaroleSettlesBeforeQuicksandAndOnlySurvivorsTravel(bool lethal)
        {
            var roll = new FumaroleRoll(lethal ? 100 : 10, 15);
            var bossAnchor = new CellCoord(0, 3);
            var sniperAnchor = new CellCoord(4, 0);
            var vent = Vent(31, bossAnchor + new CellCoord(2, 2), roll, roll, roll);
            var database = SoundWaveBossEntryTests.Database(terrain: new[] { vent, Pit(41, bossAnchor), Pit(42, sniperAnchor) });
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config, database: database);
            var boss = battle.Character(EntityKey.Unit_Stage1Boss);
            var partner = battle.Character(EntityKey.Unit_Sniper);
            Assert.That(boss.OccupiedCells, Does.Contain(bossAnchor));
            Assert.That(boss.OccupiedCells, Does.Contain(vent.Cell));
            battle.Submit(battle.EndPlayerTurn());
            var result = Latest(battle);
            var events = result.Events.ToList();
            var activation = events.OfType<CombatFumaroleEvent>().Single();
            Assert.That(activation.RecipientId, Is.EqualTo(boss.EntityId));
            Assert.That(activation.FinalHealth.IsDead, Is.EqualTo(lethal));
            if (lethal)
            {
                Assert.That(result.Outcome.Value.Reason, Is.EqualTo(StageOutcomeReason.DesignatedBossDefeated));
                Assert.That(events.OfType<CombatQuicksandEvent>(), Is.Empty);
                Assert.That(battle.Character(EntityKey.Unit_Sniper).Anchor, Is.EqualTo(sniperAnchor));
            }
            else
            {
                var travel = events.OfType<CombatQuicksandEvent>().Single();
                Assert.That(events.IndexOf(activation), Is.LessThan(events.IndexOf(travel)));
                Assert.That(battle.Character(EntityKey.Unit_Stage1Boss).Anchor, Is.EqualTo(sniperAnchor));
                Assert.That(battle.Character(EntityKey.Unit_Sniper).Anchor, Is.EqualTo(bossAnchor));
                Assert.That(travel.Arrivals.Select(a => a.ParticipantId), Is.EquivalentTo(new[] { boss.EntityId, partner.EntityId }));
            }
        }

        [Test]
        public void NonterminalVentDeathStillLetsTheSurvivingPitOccupantTeleport()
        {
            var lethal = new FumaroleRoll(100, 0);
            var database = Encounter(1, Vent(31, Cowboy, lethal, lethal, lethal), Pit(41, Hammer), Pit(42, PreviewEnd));
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config, database: database);
            var victim = battle.Actor.EntityId;
            var survivor = battle.Character(EntityKey.Unit_DynamiteHammer).EntityId;
            battle.Submit(battle.EndPlayerTurn());
            var events = Latest(battle).Events.ToList();
            var vent = events.OfType<CombatFumaroleEvent>().Single();
            var travel = events.OfType<CombatQuicksandEvent>().Single();
            Assert.That((vent.RecipientId, vent.FinalHealth.IsDead), Is.EqualTo((victim, true)));
            Assert.That(events.IndexOf(vent), Is.LessThan(events.IndexOf(travel)));
            Assert.That(travel.PartnerMove, Is.Null);
            Assert.That(travel.Arrivals.Select(a => a.ParticipantId), Is.EqualTo(new[] { survivor }));
            Assert.That(battle.Character(EntityKey.Unit_DynamiteHammer).Anchor, Is.EqualTo(PreviewEnd));
        }

        [Test]
        public void SameImmuneUnitResistsOrdinaryKnockbackThenExchangesOnQuicksand()
        {
            var database = Encounter(1, Pit(41, Cowboy), Pit(42, Demon));
            database.SetTargetingMethod(new TargetingMethodData(2, TargetingShape.CardinalLine, TargetingChoiceMode.Single,
                TargetingSplash.None, 0));
            database.SetUnit(new UnitData(EntityKey.Unit_Cowboy, UnitRole.Regular, UnitOwnerEligibility.Both,
                1, 1, 10, 0, 3, CategoryKey.Rider, 5, 1, new UnitTraitData[] { new KnockbackTraitData(1) }, 2,
                killReward: UnitKillRewardSpec.Excluded));
            database.SetUnit(new UnitData(EntityKey.Unit_Demon, UnitRole.Regular, UnitOwnerEligibility.EnemyOnly,
                1, 1, 100, 0, 2, CategoryKey.Main, 5, 1, Array.Empty<UnitTraitData>(), 1,
                behavior: new UnitBehaviorSpec(true, true, true), killReward: UnitKillRewardSpec.Excluded));
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config, database: database);
            var target = battle.Character(EntityKey.Unit_Demon);
            battle.Submit(battle.Attack(battle.Actor, Demon));
            var knockback = Latest(battle).Attack.Value.Knockbacks.Single();
            Assert.That((knockback.TargetId, knockback.Stop), Is.EqualTo((target.EntityId, AttackKnockbackStop.Immune)));
            Assert.That(battle.Character(EntityKey.Unit_Demon).Anchor, Is.EqualTo(Demon));
            battle.Submit(battle.EndPlayerTurn());
            var exchange = Latest(battle).Events.OfType<CombatQuicksandEvent>().Single();
            Assert.That(exchange.Arrivals.Select(a => a.ParticipantId), Is.EquivalentTo(new[] { target.EntityId, battle.Actor.EntityId }));
            Assert.That(battle.Actor.Anchor, Is.EqualTo(Demon));
            Assert.That(battle.Character(EntityKey.Unit_Demon).Anchor, Is.EqualTo(Cowboy));
        }

        private static void AssertSamePublication(ConfiguredMovementBattle previewed, ConfiguredMovementBattle direct)
        {
            EnemyAdvancePreparationTests.AssertBattleValues(previewed.Buffers, direct.Buffers);
            EnemyAdvancePreparationTests.AssertValues(Latest(previewed), Latest(direct), "published result");
        }

        private static CombatResult Latest(ConfiguredMovementBattle battle)
        {
            Assert.That(battle.Buffers.CombatResultReadSink.TryGetLatest(out var result), Is.True);
            return result;
        }

        private static ConfiguredMovementBattle OpenChapter(int chapter)
        {
            var database = chapter == 1
                ? Encounter(1, Pit(41, Cowboy), Pit(42, Hammer), Pit(43, PreviewEnd))
                : Encounter(2, Vent(31, Cowboy, ChapterTwoRolls), Vent(32, PreviewEnd, ChapterTwoRolls));
            return new ConfiguredMovementBattle(ConfiguredMovementBattle.Config, database: database);
        }

        private static CoreIntegrationTestData Encounter(int chapter, params StaticTerrainPlacementData[] terrain)
        {
            var stage = new StageRootData(chapter == 1 ? 1101 : 2101, chapter, StageMapRole.Regular,
                new CombatStageDetail(42, "field", 1, 0, 1,
                    new[] { new EntityPlacement(EntityKey.Unit_Demon, Demon, Rotation4.R180) },
                    Array.Empty<EntityKey>(), Array.Empty<EntityPlacement>(), EntityKey.Structure_Headquarters,
                    new CellCoord(1, 0), Rotation4.R0, new CellCoord(3, 5), Rotation4.R180, null,
                    staticTerrainPlacements: terrain));
            return new CoreIntegrationTestData(ConfiguredMovementBattle.Config, stage: stage);
        }

        private static StaticTerrainPlacementData Pit(long id, CellCoord cell) =>
            new(id, cell, StaticTerrainKind.Quicksand, BothSides);

        private static StaticTerrainPlacementData Vent(long id, CellCoord cell, params FumaroleRoll[] rolls) =>
            new(id, cell, StaticTerrainKind.Fumarole, BothSides, endOccupancy: TurnEndTerrainDefinition.ForFumarole(rolls));
    }
}
