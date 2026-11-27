using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.DataBaseSystem.Data.Common;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Combat;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Item;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Unit.Item;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Unit.Trait;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Tests.CoreIntegration
{
    public sealed class TailBossImmunityPublicationTests
    {
        [Test]
        public void NonimmuneProfilesCannotPublishDebuffOnPreparedBoss()
        {
            var config = ConfiguredMovementBattle.Config;
            var db = new CoreIntegrationTestData(config);
            var cell = new CellCoord(0, 3);
            var pattern = new TailBossPatternSpec(10, 5, 8, 6, 2, new[] { 80 }, Array.Empty<int>(), false, 4, 1);
            db.SetUnit(new UnitData(EntityKey.Unit_Demon, UnitRole.Regular, UnitOwnerEligibility.EnemyOnly,
                3, 3, 1000, 0, 0, CategoryKey.Boss, 0, 2, Array.Empty<UnitTraitData>(), targetingMethodKey: 0,
                behavior: new UnitBehaviorSpec(false, false, true, true), killReward: UnitKillRewardSpec.Excluded));
            db.SetStage(new StageRootData(1101, 1, StageMapRole.Boss,
                new CombatStageDetail(42, "field", 1, 0, 1,
                    new[] { new EntityPlacement(EntityKey.Unit_Demon, cell, Rotation4.R180, isVictoryTarget: true) },
                    Array.Empty<EntityKey>(), Array.Empty<EntityPlacement>(), EntityKey.None, CellCoord.Zero,
                    Rotation4.R0, CellCoord.Zero, Rotation4.R0, null, objectiveKind: BattleObjectiveKind.DesignatedBossDefeated,
                    tailBossPatternSpec: pattern)));
            using var battle = new ConfiguredMovementBattle(config, database: db);
            var definition = CoreIntegrationTestData.DatabaseSource(battle.Buffers).Read(db, 1, new StageKey(1101));
            var parts = new ConfiguredMovementBattle.PublicationServices(battle, definition, battle.Core.ChapterProgression);
            var input = parts.Attack(battle.Actor, cell);
            var valid = CombatCommandCalculator.Calculate(input, Array.Empty<IMovementTileRule>());
            Assert.That(valid.Accepted, Is.True, valid.Reason);

            // 실제 타격 뒤의 보스에게 속박을 추가해 사건과 설치 제안 양쪽에 같은 값을 넣는다.
            var world = CombatCommandComposition.Project(valid);
            var boss = world.Characters.Single(c => c.EntityId == input.State.TailBossPattern.BossId);
            var bind = new ActionRestrictionStatus(StatusEffectKey.Bind,
                new EffectOriginKey(EffectOwnerKind.Trait, input.ActorId.Value, (int)TraitKey.AnkleBreaker, "main"), 1);
            var altered = boss.WithStatusEffects(new StatusEffectSet(boss.StatusEffects.Entries.Append(bind).ToArray()));
            var projected = world.Characters.ToDictionary(c => c.EntityId);
            projected[boss.EntityId] = altered;
            var grant = CombatTurnCalculator.Changed(world, projected, world.State, new[] { new CombatTraitStateEvent(boss, altered) });

            // 일반 전투의 단일 칸 프로필 전체로 바꿔도 설치된 패턴 정의와 본체 식별자는 그대로다.
            var ordinaryDb = new CoreIntegrationTestData(config);
            var profiles = CoreIntegrationTestData.DatabaseSource(battle.Buffers).Read(ordinaryDb, 1, new StageKey(1101)).AttackProfiles;
            var forged = new CombatCommandInput(input.Number, input.Kind, input.ActorId, input.Aim, input.State, input.Characters,
                profiles, input.Main, input.Owned, input.SoulCounts, input.Souls, input.Artifacts, input.TargetCell, input.Rotation,
                input.Battle, input.ProcessingKind, input.Path, input.MovementContext, input.BattleInstanceId, input.ArtifactItems,
                input.EnvironmentBindings, input.ObstacleContents, input.ItemKey, input.ItemInventory, input.ItemDefinitions,
                input.GoldBalance, input.FameBalance, input.Membership, input.ExpectedBattleInstanceId, input.ExpectedControllerTurnSequence);
            Assert.That(forged.Profiles.Any(p => p.Definition.Behavior.IsDebuffImmune), Is.False);
            Assert.That(forged.Profiles.Any(p => p.Definition.Key == boss.CharacterKey), Is.True);
            Assert.That(forged.State.TailBossPattern, Is.SameAs(battle.Buffers.CombatStateReadSink.Current.TailBossPattern));
            Assert.That(forged.Battle.TailBossPatternSpec, Is.SameAs(pattern));

            var proposal = CombatCommandComposition.Merge(forged, new[] { valid, grant });
            var before = new CoreIntegrationSnapshot(battle.Buffers);
            var error = Assert.Throws<InvalidOperationException>(() => parts.Publisher.Publish(proposal));
            Assert.That(error.Message, Does.Contain("디버프를 받은 개체의 수신 자격"));
            before.AssertUnchanged(battle.Buffers);
            Assert.That(parts.Publisher.Publish(valid), Is.True);
        }
    }
}
