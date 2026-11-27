using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.DataBaseSystem.Data.Common;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Combat;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Item;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Targeting.Item;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Unit.Item;
using ProjectL.Systems.RuntimeSystem.BufferSystems.CombatView;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CharacterSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CombatSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Unit.Trait;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills;

namespace ProjectL.Tests.CoreIntegration
{
    public sealed class SoundWaveBossEntryTests
    {
        private static readonly CellCoord Anchor = new(0, 3);

        internal static CoreIntegrationTestData Database(bool area = false, bool repeatBurst = false,
            StaticTerrainPlacementData[] terrain = null, int mainHealth = 20, NexusReinforcementSpec reinforcements = null,
            CellCoord? bossAnchor = null)
        {
            var wave = new SoundWaveTraitAuthoring();
            var push = new KnockbackTraitAuthoring();
            CoreAuthoringFixture.Set(push, "distanceCells", 4);
            var database = new CoreIntegrationTestData(ConfiguredMovementBattle.Config);
            var splash = area ? TargetingSplash.Radial : TargetingSplash.None;
            database.SetTargetingMethod(new TargetingMethodData(2, TargetingShape.RadialSquare,
                TargetingChoiceMode.Single, splash, area ? 100 : 0));
            database.SetUnit(new UnitData(EntityKey.Unit_Cowboy, UnitRole.Regular, UnitOwnerEligibility.Both,
                1, 1, 20, 0, 7, CategoryKey.Rider, 5, 1, Array.Empty<UnitTraitData>(), targetingMethodKey: 2,
                killReward: UnitKillRewardSpec.Excluded));
            database.SetUnit(new UnitData(EntityKey.Unit_Akimbo, UnitRole.MainCharacter, UnitOwnerEligibility.PlayerOnly,
                1, 1, mainHealth, 0, 7, CategoryKey.Main, 5, 1, Array.Empty<UnitTraitData>(), targetingMethodKey: 2,
                killReward: UnitKillRewardSpec.Excluded));
            database.SetUnit(new UnitData(EntityKey.Unit_Stage1Boss, UnitRole.Regular, UnitOwnerEligibility.EnemyOnly,
                3, 3, 100, 0, 7, CategoryKey.Boss, 10, 2, new[] { wave.ToData(), push.ToData() },
                targetingMethodKey: 1, behavior: new UnitBehaviorSpec(false, false, true),
                killReward: UnitKillRewardSpec.Excluded));
            var bossPlacement = new EntityPlacement(EntityKey.Unit_Stage1Boss, bossAnchor ?? Anchor, Rotation4.R0, isVictoryTarget: true);
            var placements = new[] { bossPlacement };
            var mainCell = CellCoord.Zero;
            if (repeatBurst)
            {
                database.PlayerActiveSkills = new PlayerSkillEndToEndTests.SkillTable(PlayerSkillKey.PowderBlossom);
                mainCell = new CellCoord(3, 2);
                database.SetUnit(new UnitData(EntityKey.Unit_Demon, UnitRole.Regular, UnitOwnerEligibility.EnemyOnly,
                    1, 1, 1, 0, 1, CategoryKey.Main, 1, 1, Array.Empty<UnitTraitData>(), targetingMethodKey: 1,
                    killReward: UnitKillRewardSpec.Excluded));
                placements = new[] { bossPlacement, new EntityPlacement(EntityKey.Unit_Demon, new CellCoord(4, 3), Rotation4.R0) };
            }
            database.SetStage(new StageRootData(1101, 1, StageMapRole.Boss,
                new CombatStageDetail(42, "field", 1, 0, 1,
                    placements,
                    Array.Empty<EntityKey>(), Array.Empty<EntityPlacement>(), EntityKey.None,
                    mainCell, Rotation4.R0, CellCoord.Zero, Rotation4.R0, null,
                    objectiveKind: BattleObjectiveKind.DesignatedBossDefeated, staticTerrainPlacements: terrain,
                    playerDeploymentCells: repeatBurst ? new[] { mainCell } : null, nexusReinforcements: reinforcements)));

            return database;
        }

        internal static ConfiguredMovementBattle Open(bool area = false) =>
            new(ConfiguredMovementBattle.Config, database: Database(area));

        [TestCase(0, 3)]
        [TestCase(3, 3)]
        public void ReinforcementsUseThePlacedSoundWaveBossFootprint(int x, int y)
        {
            var pool = new NexusReinforcementSpec(new[] { new NexusReinforcementEntry(EntityKey.Unit_Demon, 2) },
                1, rangePadding: 1);
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config,
                database: Database(reinforcements: pool, bossAnchor: new CellCoord(x, y)));
            var boss = battle.Character(EntityKey.Unit_Stage1Boss);
            Assert.That(boss.OccupiedCells.Count, Is.EqualTo(9));
            battle.Submit(battle.EndPlayerTurn());
            Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
            Assert.That(battle.Buffers.CombatResultReadSink.TryGetLatest(out var result), Is.True);
            var spawned = result.Events.OfType<CombatReinforcementEvent>().ToArray();
            Assert.That(spawned.Length, Is.EqualTo(2));
            foreach (var spawn in spawned)
            {
                var cell = spawn.Created.Anchor.Value;
                Assert.That(spawn.NexusId, Is.EqualTo(boss.EntityId));
                Assert.That(boss.OccupiedCells.Min(body => Math.Max(Math.Abs(body.X - cell.X), Math.Abs(body.Y - cell.Y))),
                    Is.EqualTo(1));
            }
        }

        [Test]
        public void AuthoringKeepsIndependentWaveSettings()
        {
            var authored = new SoundWaveTraitAuthoring();
            CoreAuthoringFixture.Set(authored, "damage", 8);
            CoreAuthoringFixture.Set(authored, "distanceCells", 3);
            var wave = (SoundWaveTraitSpec)TraitSpecAdapter.Read(authored.ToData());
            Assert.That((wave.Damage, wave.DistanceCells), Is.EqualTo((8, 3)));
        }

        [TestCase(StaticTerrainKind.Wall)]
        [TestCase(StaticTerrainKind.Cliff)]
        public void EntryRejectsBlockedTerrainAtTheFarCorner(StaticTerrainKind kind)
        {
            var corner = Anchor + new CellCoord(2, 2);
            var terrain = new StaticTerrainPlacementData(71, corner, kind, new[] { Owner.Player, Owner.Enemy });
            var database = Database(terrain: new[] { terrain });
            using var game = new PlayerSkillRuntimeFixture(database);
            Assert.Throws<InvalidOperationException>(() => game.Enter(2));
        }

        [Test]
        public void TwoBurstsFromOneCommandEachHitTheSurvivingBoss()
        {
            using var game = new PlayerSkillRuntimeFixture(Database(repeatBurst: true));
            game.Enter(2);
            game.DeployMain(new CellCoord(3, 2));
            var bossId = game.Buffers.CombatStateReadSink.Current.CommandState.Objective.TargetEntityId;
            var result = game.Submit(CombatViewCommandData.ForPlayerSkill(game.Skill.ActorId,
                Array.Empty<CellCoord>(), game.Forecast().Source));
            var bursts = result.Events.OfType<CombatPlayerSkillAttackEvent>().Select(e => e.Attack).ToArray();
            Assert.That(bursts.Length, Is.EqualTo(2));
            var hits = bursts.Select(burst => burst.Hits.Single(hit => hit.TargetId == bossId)).ToArray();
            Assert.That(hits.All(hit => hit.Contacts.Count == 1 && hit.TargetHealthAfter < hit.TargetHealthBefore), Is.True);
            Assert.That(hits[1].TargetHealthBefore, Is.EqualTo(hits[0].TargetHealthAfter));
        }

        [Test]
        public void EntryPublishesTheAuthoredDefinitionWithoutARoarCounter()
        {
            using var battle = Open();
            var boss = battle.Character(EntityKey.Unit_Stage1Boss);
            var state = battle.Buffers.CombatStateReadSink.Current;
            Assert.That(state.CommandState.Objective.TargetEntityId, Is.EqualTo(boss.EntityId));
            Assert.That(state.TailBossPattern, Is.Null);
            Assert.That((boss.Stats.AttackPower, boss.Stats.AttackRange), Is.EqualTo((10, 7)));
            var settings = state.TraitSettings.For(boss);
            Assert.That(settings.Traits.Select(t => t.TraitKey), Is.EquivalentTo(new[] { TraitKey.SoundWave, TraitKey.Knockback }));
            var wave = settings.Traits.OfType<SoundWaveTraitSpec>().Single();
            Assert.That((wave.Damage, wave.DistanceCells), Is.EqualTo((5, 2)));
            Assert.That(settings.Traits.OfType<KnockbackTraitSpec>().Single().DistanceCells, Is.EqualTo(4));
        }

        [TestCase(0, 0), TestCase(1, 0), TestCase(2, 0)]
        [TestCase(0, 1), TestCase(1, 1), TestCase(2, 1)]
        [TestCase(0, 2), TestCase(1, 2), TestCase(2, 2)]
        [TestCase(3, 1)]
        public void BodyCellsBlockLandingAndAgreeWithSingleCellPreviewAndImpact(int x, int y)
        {
            using var battle = Open();
            var boss = battle.Character(EntityKey.Unit_Stage1Boss);
            var target = Anchor + new CellCoord(x, y);
            bool inside = x < 3;
            var definition = CoreIntegrationTestData.DatabaseSource(battle.Buffers).Read(battle.Database, 1, new StageKey(1101));
            var parts = new ConfiguredMovementBattle.PublicationServices(battle, definition, battle.Core.ChapterProgression);
            var input = parts.Assembler.Assemble(new CombatActionRequest(1, CombatCommandKind.Attack,
                battle.Actor.EntityId, AttackAim.ForCell(target)));
            Assert.That(AttackForcedMovement.CanEnterUnit(input, input.State.Environment, input.EnvironmentBindings,
                input.Characters, input.State.Structures, battle.Actor.EntityId, target - CellCoord.Up, target),
                Is.EqualTo(!inside));
            Assert.That(boss.OccupiedCells.Contains(target), Is.EqualTo(inside));
            var buffers = battle.Buffers;
            buffers.CombatViewWriteSink.SetPreview(CombatViewPreviewData.Attack(battle.Actor.EntityId, AttackAim.ForCell(target)));
            Assert.That(battle.Core.CombatPreview.ProcessLatestPreview(), Is.True);
            Assert.That(buffers.CombatStateReadSink.TryGetLatestPreview(out var preview), Is.True);
            Assert.That(preview.Attack.Value.Targets.ToArray().Any(t => t.TargetId == boss.EntityId), Is.EqualTo(inside));

            buffers.CombatViewWriteSink.Submit(battle.Attack(battle.Actor, target));
            Assert.That(battle.Core.CombatCommands.ProcessNextCommand(), Is.True);
            Assert.That(buffers.CombatResultReadSink.TryGetLatest(out var result), Is.True);
            Assert.That(battle.Character(EntityKey.Unit_Stage1Boss).Health.CurrentHealth,
                Is.EqualTo(boss.Health.CurrentHealth - (inside ? 5 : 0)));
            if (inside)
            {
                Assert.That(result.Accepted, Is.True, result.Reason);
                Assert.That(result.Attack.Value.Hits.ToArray().Single().TargetId, Is.EqualTo(boss.EntityId));
            }
        }

        [Test]
        public void EachAreaStrikeCoveringTheFootprintDamagesTheOwnerOnce()
        {
            using var battle = Open(area: true);
            var center = Anchor + new CellCoord(1, 1);
            foreach (var actor in new[] { battle.Actor, battle.Main })
            {
                var before = battle.Character(EntityKey.Unit_Stage1Boss);
                battle.Submit(battle.Attack(actor, center));
                Assert.That(battle.Buffers.CombatResultReadSink.TryGetLatest(out var result), Is.True);
                var attack = result.Attack.Value;
                Assert.That(attack.AffectedCells.ToArray(), Is.EquivalentTo(before.OccupiedCells));
                var hit = attack.Hits.ToArray().Single();
                Assert.That(hit.TargetId, Is.EqualTo(before.EntityId));
                Assert.That(battle.Character(EntityKey.Unit_Stage1Boss).Health.CurrentHealth, Is.EqualTo(before.Health.CurrentHealth - 5));
            }
        }
    }
}
