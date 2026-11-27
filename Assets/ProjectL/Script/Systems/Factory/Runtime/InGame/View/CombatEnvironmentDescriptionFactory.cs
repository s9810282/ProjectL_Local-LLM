using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Object.Enum;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Terrain.Enum;
using ProjectL.Systems.RuntimeSystem.Common.Descriptions;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Assist;
using TerrainShatterPatternFacts = ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.TerrainShatterPatternFacts;
using TailBossPresentation = ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.TailBossPresentation;

namespace ProjectL.Systems.Factory.Runtime.InGame.View
{
    /// <summary>환경 호버 연결 한 번의 설명 틀을 준비합니다. 등록된 외형과 기능별 토큰 계약을 여기서 연결합니다.</summary>
    internal static class CombatEnvironmentDescriptionFactory
    {
        internal static CombatEnvironmentDescriptions Create(CombatDisplayTables tables)
        {
            if (tables == null) throw new ArgumentNullException(nameof(tables));
            var objects = new Dictionary<ObjectContentKind, DescriptionTemplate<ObjectSourceFact>>();
            foreach (ObjectContentKind kind in Enum.GetValues(typeof(ObjectContentKind)))
            {
                if (kind == ObjectContentKind.None || !tables.Objects.TryGetObjectVisual(kind, out var visual)) continue;
                objects.Add(kind, new DescriptionTemplate<ObjectSourceFact>($"ObjectVisual.{kind}.Description",
                    visual.Description, CombatEnvironmentTokenBindings.Object(kind)));
            }

            var terrains = new Dictionary<TerrainContentKind, DescriptionTemplate<MovementTileFact>>();
            foreach (TerrainContentKind kind in Enum.GetValues(typeof(TerrainContentKind)))
            {
                if (kind == TerrainContentKind.None || kind == TerrainContentKind.Tornado ||
                    !tables.Terrains.TryGetTerrainVisual(kind, out var visual)) continue;
                terrains.Add(kind, new DescriptionTemplate<MovementTileFact>($"TerrainVisual.{kind}.Description",
                    visual.Description, CombatEnvironmentTokenBindings.Terrain(kind)));
            }

            var obstacles = new Dictionary<ObstacleContentKind, DescriptionTemplate<ObstacleContentProfile>>();
            foreach (ObstacleContentKind kind in Enum.GetValues(typeof(ObstacleContentKind)))
            {
                var key = ObstacleContentProfile.KeyFor(kind);
                if (!tables.Units.TryGetUnitVisual(key, out var visual)) continue;
                obstacles.Add(kind, new DescriptionTemplate<ObstacleContentProfile>($"UnitVisual.{key}.Description",
                    visual.Description, CombatEnvironmentTokenBindings.Obstacle(kind)));
            }

            // 이 기능을 사용하지 않는 DB 구성에서는 외형 누락을 허용합니다. 실제 사용 시 기존 Get 경로가 필수 외형을 요구합니다.
            var dustScreen = tables.Traits.TryGetTraitVisual(TraitKey.DustScreen, out var trail)
                ? new DescriptionTemplate<TraitTrailFact>("TraitVisual.DustScreen.TrailDescription",
                    trail.TrailDescription, CombatEnvironmentTokenBindings.DustScreen()) : null;
            var tornado = tables.Terrains.TryGetTerrainVisual(TerrainContentKind.Tornado, out var tornadoVisual)
                ? new DescriptionTemplate<TornadoMemberSpec>("TerrainVisual.Tornado.Description",
                    tornadoVisual.Description, CombatEnvironmentTokenBindings.Tornado()) : null;
            return new CombatEnvironmentDescriptions(objects, terrains, obstacles, dustScreen, tornado,
                new DescriptionTemplate<RockfallGimmickSpec>("RockfallVisual.Description", tables.Rockfall.Description,
                    CombatEnvironmentTokenBindings.Rockfall()),
                new DescriptionTemplate<HaboobGimmickState>("HaboobVisual.Description", tables.Haboob.Description),
                new DescriptionTemplate<CombatMeteorHoverFact>("MeteorVisual.WarningDescription", tables.Meteor.WarningDescription,
                    CombatEnvironmentTokenBindings.MeteorWarning()),
                new DescriptionTemplate<CombatMeteorHoverFact>("MeteorVisual.FlameDescription", tables.Meteor.FlameDescription,
                    CombatEnvironmentTokenBindings.MeteorFlame()),
                new DescriptionTemplate<CombatLavaEruptionHoverFact>("LavaEruptionVisual.WarningDescription", tables.LavaEruption.WarningDescription,
                    CombatEnvironmentTokenBindings.LavaEruption()),
                new DescriptionTemplate<CombatLavaChainHoverFact>("LavaChainVisual.HeadDescription", tables.LavaChain.HeadDescription,
                    CombatEnvironmentTokenBindings.LavaChain()),
                new DescriptionTemplate<CombatLavaChainHoverFact>("LavaChainVisual.WarningDescription", tables.LavaChain.WarningDescription,
                    CombatEnvironmentTokenBindings.LavaChain()),
                // 백염 흰·검 틀입니다(백염 View 계획 TP-17). 같은 토큰을 쓰고, 틀이 잘못되면 백염이 나오기 전 전투 입력 조립 때 멈춥니다.
                new DescriptionTemplate<CombatWhiteFlameHoverFact>("WhiteFlameVisual.WhiteDescription", tables.WhiteFlame.WhiteDescription,
                    CombatEnvironmentTokenBindings.WhiteFlame()),
                new DescriptionTemplate<CombatWhiteFlameHoverFact>("WhiteFlameVisual.BlackDescription", tables.WhiteFlame.BlackDescription,
                    CombatEnvironmentTokenBindings.WhiteFlame()),
                // 1장 보스 음파·포효 경고 칸 틀입니다(1장 보스 설계 SW7). 틀이 잘못되면 전투 입력 조립 때 멈춥니다.
                new DescriptionTemplate<CombatStage1BossHoverFact>("Stage1BossVisual.WaveWarningDescription", tables.Stage1Boss.WaveWarningDescription,
                    CombatEnvironmentTokenBindings.Stage1Wave()),
                new DescriptionTemplate<CombatStage1BossHoverFact>("Stage1BossVisual.RoarWarningDescription", tables.Stage1Boss.RoarWarningDescription,
                    CombatEnvironmentTokenBindings.Stage1Roar()),
                // 2장 꼬리 보스 지형 분쇄 경고 칸·드러난 꼬리 칸 틀입니다(꼬리 보스 View 계획 Te.1). 틀이 잘못되면 전투 입력 조립 때 멈춥니다.
                new DescriptionTemplate<TerrainShatterPatternFacts>("TailBossVisual.WarningDescription", tables.TailBoss.WarningDescription,
                    CombatEnvironmentTokenBindings.TailShatterWarning()),
                new DescriptionTemplate<TailBossPresentation>("TailBossVisual.TailDescription", tables.TailBoss.TailDescription),
                // 소울 드랍 영혼 칸 틀입니다. 틀이 잘못되면(등록 안 된 토큰 등) 영혼이 나오기 전 전투 입력 조립 때 멈춥니다.
                new DescriptionTemplate<SoulFieldFacts>("SoulFieldVisual.Description", tables.SoulField.Description,
                    CombatEnvironmentTokenBindings.Soul()));
        }
    }
}
