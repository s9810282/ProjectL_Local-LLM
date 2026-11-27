using System;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Object.Enum;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Terrain.Enum;
using ProjectL.Systems.RuntimeSystem.Common.Descriptions;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using TerrainShatterPatternFacts = ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.TerrainShatterPatternFacts;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Assist
{
    /// <summary>환경 설명의 허용 토큰과 공개값 연결 원본입니다. 같은 이름도 설명 종류 안에서만 의미를 가집니다.</summary>
    internal static class CombatEnvironmentTokenBindings
    {
        internal static DescriptionToken<ObjectSourceFact>[] Object(ObjectContentKind kind) => kind switch
        {
            ObjectContentKind.Mine => new[]
            {
                DescriptionToken<ObjectSourceFact>.From<MineSourceFact>("피해량", source => source.Damage, "n")
            },
            ObjectContentKind.Flag => new[]
            {
                DescriptionToken<ObjectSourceFact>.From<FlagSourceFact>("우선도증가량", source => source.PriorityBonus, "n")
            },
            // 배지는 현재 공개 수치가 없는 고정 설명입니다. 임의 토큰을 허용하지 않습니다.
            ObjectContentKind.SheriffBadge => Array.Empty<DescriptionToken<ObjectSourceFact>>(),
            _ => throw new InvalidOperationException($"[CombatEnvironmentTokenBindings] Object 설명 등록이 없습니다: {kind}.")
        };

        internal static DescriptionToken<MovementTileFact>[] Terrain(TerrainContentKind kind) => kind switch
        {
            TerrainContentKind.WeakGround => new[]
            {
                DescriptionToken<MovementTileFact>.From<StaticTerrainFact>("붕괴횟수", source => source.EntryThreshold, "n"),
                DescriptionToken<MovementTileFact>.From<StaticTerrainFact>("남은횟수", source => source.RemainingEntries)
            },
            TerrainContentKind.PresenceModifier => new[]
            {
                DescriptionToken<MovementTileFact>.From<DestinationTileModifierFact>("공격력증가량", source => source.AttackBonus),
                DescriptionToken<MovementTileFact>.From<DestinationTileModifierFact>("최대체력증가량", source => source.MaxHealthBonus)
            },
            // 분기공은 세 쌍의 체력 비용·보호막 비율(%)을 Core 사실에서 그대로 보입니다(분기공 View 설계 FM7, 계획 TP-13).
            // 쌍은 Core 계약상 늘 셋입니다(TurnEndTerrainDefinition.ForFumarole). 외형을 등록하면 이 줄이 있어야 합니다(모래지옥 줄과 같은 이유).
            TerrainContentKind.Fumarole => new[]
            {
                FumaroleCost("체력1", 0), FumaroleCost("체력2", 1), FumaroleCost("체력3", 2),
                FumaroleShield("보호막1", 0), FumaroleShield("보호막2", 1), FumaroleShield("보호막3", 2)
            },
            // 고지대·모래폭풍 수치 공개는 후속 요청입니다. 기존 고정 문구만 보존합니다.
            // 모래지옥은 공개 수치가 없는 고정 설명입니다(모래지옥 View 설계 QS7). 전투 진입 때 등록된 외형마다 이 표를 묻으므로 외형을 등록하면 이 줄이 있어야 합니다.
            TerrainContentKind.HighGround or TerrainContentKind.Sandstorm or TerrainContentKind.Wall or TerrainContentKind.Cliff
                or TerrainContentKind.Quicksand =>
                Array.Empty<DescriptionToken<MovementTileFact>>(),
            _ => throw new InvalidOperationException($"[CombatEnvironmentTokenBindings] 정적 지형 설명 등록이 없습니다: {kind}.")
        };

        private static DescriptionToken<MovementTileFact> FumaroleCost(string name, int index) =>
            DescriptionToken<MovementTileFact>.From<StaticTerrainFact>(name, source => source.EndOccupancy.FumaroleRolls[index].HpCostPercent);

        private static DescriptionToken<MovementTileFact> FumaroleShield(string name, int index) =>
            DescriptionToken<MovementTileFact>.From<StaticTerrainFact>(name, source => source.EndOccupancy.FumaroleRolls[index].ShieldGainPercent);

        internal static DescriptionToken<ObstacleContentProfile>[] Obstacle(ObstacleContentKind kind) => kind switch
        {
            ObstacleContentKind.PowderBarrel => new[]
            {
                new DescriptionToken<ObstacleContentProfile>("피해량", source => source.ExplosionDamage, "n")
            },
            // 피격/파괴 보상은 독립된 공개값이므로 하나의 토큰으로 합치지 않습니다.
            ObstacleContentKind.Supplies => new[]
            {
                new DescriptionToken<ObstacleContentProfile>("피격공격력증가량", source => source.HitAttackBonus),
                new DescriptionToken<ObstacleContentProfile>("파괴공격력증가량", source => source.DestructionAttackBonus)
            },
            // 기둥은 부서지면 맞은 반대쪽으로 쓰러집니다(기둥·플랫폼 View 설계 PP3). 공개값은 쓰러지는 길이 하나입니다. 지금 문구는 토큰 없이 고정입니다.
            ObstacleContentKind.Pillar => new[]
            {
                new DescriptionToken<ObstacleContentProfile>("쓰러짐길이", source => source.FallLength, "n")
            },
            _ => throw new InvalidOperationException($"[CombatEnvironmentTokenBindings] 장애물 설명 등록이 없습니다: {kind}.")
        };

        internal static DescriptionToken<TraitTrailFact>[] DustScreen() => new[]
        {
            new DescriptionToken<TraitTrailFact>("사거리감소량", source => source.AttackRangeReduction),
            new DescriptionToken<TraitTrailFact>("피해감소율", source => source.AttackDamageReductionPercent)
        };

        internal static DescriptionToken<TornadoMemberSpec>[] Tornado() => new[]
        {
            new DescriptionToken<TornadoMemberSpec>("이동주기", source => source.RepeatIntervalControllerTurns, "n")
        };

        internal static DescriptionToken<RockfallGimmickSpec>[] Rockfall() => new[]
        {
            new DescriptionToken<RockfallGimmickSpec>("최대체력손실률", source => source.MaximumHealthLossPercent, "n")
        };

        /// <summary>메테오 경고 칸 설명 토큰입니다(메테오 View 설계 MT5). 충돌까지는 남은 진영 턴 종료 수입니다.</summary>
        internal static DescriptionToken<CombatMeteorHoverFact>[] MeteorWarning() => new[]
        {
            new DescriptionToken<CombatMeteorHoverFact>("피해율", source => source.Spec.MaximumHealthDamagePercent),
            new DescriptionToken<CombatMeteorHoverFact>("충돌까지", source => source.RemainingTurns),
            new DescriptionToken<CombatMeteorHoverFact>("화상", source => source.Spec.FireAffectedSideStarts)
        };

        internal static DescriptionToken<CombatLavaChainHoverFact>[] LavaChain() => new[]
        {
            new DescriptionToken<CombatLavaChainHoverFact>("발동까지", source => source.RemainingTurns),
            new DescriptionToken<CombatLavaChainHoverFact>("밀림", source => source.PushDistance)
        };

        internal static DescriptionToken<CombatLavaEruptionHoverFact>[] LavaEruption() => new[]
        {
            new DescriptionToken<CombatLavaEruptionHoverFact>("분출까지", source => source.RemainingTurns),
            new DescriptionToken<CombatLavaEruptionHoverFact>("피해율", source => source.Spec.MaximumHealthLossPercent),
            new DescriptionToken<CombatLavaEruptionHoverFact>("반경", source => source.Spec.LandingRadius),
            new DescriptionToken<CombatLavaEruptionHoverFact>("배율", source => source.Spec.AttackMultiplierPercent),
            new DescriptionToken<CombatLavaEruptionHoverFact>("유지", source => source.Spec.AttackWindowOwnTurns)
        };

        /// <summary>메테오 불길 칸 설명 토큰입니다. 불길남은은 불길이 사라질 때까지 남은 진영 턴 종료 수입니다.</summary>
        internal static DescriptionToken<CombatMeteorHoverFact>[] MeteorFlame() => new[]
        {
            new DescriptionToken<CombatMeteorHoverFact>("불길남은", source => source.RemainingTurns),
            new DescriptionToken<CombatMeteorHoverFact>("화상", source => source.Spec.FireAffectedSideStarts)
        };

        /// <summary>
        /// 백염 불꽃 칸 설명 토큰입니다(백염 View 계획 TP-17). 흰·검 틀이 같은 토큰을 씁니다. 쿨다운은 다시 희게 될 때까지 남은 진영 턴 종료 수,
        /// 이동칸은 다음 진영 끝에 움직일 칸 수(예고 방향이 있으면 2, 막혔으면 0)입니다.
        /// </summary>
        internal static DescriptionToken<CombatWhiteFlameHoverFact>[] WhiteFlame() => new[]
        {
            new DescriptionToken<CombatWhiteFlameHoverFact>("쿨다운", source => source.Cooldown),
            new DescriptionToken<CombatWhiteFlameHoverFact>("이동칸", source => source.MoveCells)
        };

        /// <summary>1장 보스 음파 경고 칸 설명 토큰입니다(1장 보스 설계 SW7). 음파 특성 외형(TraitVisual_SoundWave)과 같은 이름입니다.</summary>
        internal static DescriptionToken<CombatStage1BossHoverFact>[] Stage1Wave() => new[]
        {
            new DescriptionToken<CombatStage1BossHoverFact>("피해", source => source.WaveDamage),
            new DescriptionToken<CombatStage1BossHoverFact>("밀치기거리", source => source.WaveDistanceCells)
        };

        /// <summary>1장 보스 포효 경고 칸 설명 토큰입니다(1장 보스 설계 SW7). 밀치기거리는 보스의 넉백 특성 거리(없으면 0)입니다.</summary>
        internal static DescriptionToken<CombatStage1BossHoverFact>[] Stage1Roar() => new[]
        {
            new DescriptionToken<CombatStage1BossHoverFact>("밀치기거리", source => source.RoarDistanceCells)
        };

        /// <summary>
        /// 소울 드랍 영혼 칸 설명 토큰입니다. 값은 Buffer의 영혼 사실 그대로이고 View가 수치를 베끼지 않습니다.
        /// 회복량 = 흡수할 때 회복하는 체력, 남은턴 = 사라질 때까지 남은 진영 턴 종료 수(아군·적군 합산)입니다.
        /// </summary>
        internal static DescriptionToken<SoulFieldFacts>[] Soul() => new[]
        {
            new DescriptionToken<SoulFieldFacts>("회복량", source => source.HealAmount),
            new DescriptionToken<SoulFieldFacts>("남은턴", source => source.RemainingFactionTurns)
        };

        /// <summary>
        /// 2장 꼬리 보스 지형 분쇄 경고 칸 설명 토큰입니다(꼬리 보스 View 계획 Te.1). 값은 Core 표시 사실(<see cref="TerrainShatterPatternFacts"/> — 스테이지 꼬리 보스 설정)이고
        /// View가 수치를 베끼지 않습니다. 분쇄피해 = 가운데 칸, 불길피해 = 둘레 칸입니다.
        /// </summary>
        internal static DescriptionToken<TerrainShatterPatternFacts>[] TailShatterWarning() => new[]
        {
            new DescriptionToken<TerrainShatterPatternFacts>("분쇄피해", source => source.CenterDamage),
            new DescriptionToken<TerrainShatterPatternFacts>("불길피해", source => source.SurroundingFireDamage)
        };
    }
}
