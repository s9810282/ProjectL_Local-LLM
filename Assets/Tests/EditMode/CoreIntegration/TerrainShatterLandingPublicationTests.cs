using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.DataBaseSystem.Data.Common;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Combat;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Item;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Unit.Item;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Unit.Trait;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CombatSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Tests.CoreIntegration
{
    public sealed class TerrainShatterLandingPublicationTests
    {
        [Test]
        public void SingleCandidateRequiresLandingDeclarationBeforeAnyStoreIsInstalled()
        {
            var config = ConfiguredMovementBattle.Config;
            var database = new CoreIntegrationTestData(config);
            var spec = new TailBossPatternSpec(1, 1, 8, 6, 2, new[] { 80 }, Array.Empty<int>(), false, 4, 1);
            database.SetUnit(new UnitData(EntityKey.Unit_Demon, UnitRole.Regular, UnitOwnerEligibility.EnemyOnly,
                3, 3, 1000, 0, 0, CategoryKey.Boss, 0, 2, Array.Empty<UnitTraitData>(), targetingMethodKey: 0,
                behavior: new UnitBehaviorSpec(false, false, true, true), killReward: UnitKillRewardSpec.Excluded));
            // (0,1)의 착지 둘레에서 보스와 배치된 아군, 이 벽을 제외하면 (2,1)만 남는다.
            var wall = new StaticTerrainPlacementData(1, new CellCoord(2, 2), StaticTerrainKind.Wall,
                new[] { Owner.Player, Owner.Enemy });
            database.SetStage(new StageRootData(1101, 1, StageMapRole.Boss,
                new CombatStageDetail(42, "field", 1, 0, 1,
                    new[] { new EntityPlacement(EntityKey.Unit_Demon, new CellCoord(0, 3), Rotation4.R180, isVictoryTarget: true) },
                    Array.Empty<EntityKey>(), Array.Empty<EntityPlacement>(), EntityKey.None, CellCoord.Zero,
                    Rotation4.R0, CellCoord.Zero, Rotation4.R0, null, objectiveKind: BattleObjectiveKind.DesignatedBossDefeated,
                    staticTerrainPlacements: new[] { wall }, tailBossPatternSpec: spec)));
            using var battle = new ConfiguredMovementBattle(config, database: database);
            var state = battle.Buffers.CombatStateReadSink;
            Assert.That(state.Current.TailBossPattern.LockedCenter, Is.EqualTo(battle.Actor.Anchor));
            battle.Submit(battle.EndPlayerTurn());
            var definition = CoreIntegrationTestData.DatabaseSource(battle.Buffers).Read(database, 1, new StageKey(1101));
            var parts = new ConfiguredMovementBattle.PublicationServices(battle, definition, battle.Core.ChapterProgression);
            var input = parts.Assembler.Assemble(new CombatActionRequest(0, CombatCommandKind.StartControllerTurn,
                default, default, processingKind: CombatProcessingKind.Advance, expectedBattleInstanceId: state.BattleInstanceId,
                expectedControllerTurnSequence: state.Current.CommandState.Turn.ControllerTurnSequence));
            var result = CombatCommandCalculator.Advance(input, Array.Empty<IMovementTileRule>());
            var landing = result.Events.OfType<CombatTerrainShatterLandingEvent>().Single();
            Assert.That(landing.Candidates, Is.EqualTo(new[] { new CellCoord(2, 1) }));
            var stripped = CombatCommandComposition.WithEvents(result, result.Events.Where(e => e != landing).ToArray());
            var before = new CoreIntegrationSnapshot(battle.Buffers);

            var error = Assert.Throws<InvalidOperationException>(() => parts.Publisher.Publish(stripped));
            Assert.That(error.Message, Does.Contain("중심 생존자의 착지·추락 선언 누락"));
            before.AssertUnchanged(battle.Buffers);
            Assert.That(parts.Publisher.Publish(result), Is.True);
            Assert.That(battle.Actor.Anchor, Is.EqualTo(landing.Destination));
            Assert.That(state.Current.TailBossPattern.Phase, Is.EqualTo(TailBossPatternPhase.Exposed));
        }
    }
}
