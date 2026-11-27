using System;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Object.Enum;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Terrain.Enum;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>Buffer 원본에서 View DB 종류 키로 변환하는 단일 매핑입니다.</summary>
    internal static class EnvironmentVisualKinds
    {
        internal static ObjectContentKind ObjectKind(ObjectSourceFact source) => source switch
        {
            MineSourceFact => ObjectContentKind.Mine,
            FlagSourceFact => ObjectContentKind.Flag,
            SheriffBadgeSourceFact => ObjectContentKind.SheriffBadge,
            _ => throw new InvalidOperationException($"지원하지 않는 Object 원본입니다: {source?.GetType().Name}.")
        };

        internal static TerrainContentKind TerrainKind(MovementTileFact source) => source switch
        {
            // 정적 지형은 종류 하나로 정해집니다. 종류 → View 종류 대응은 아래 입구 한 곳입니다(분기공 View 계획 TP-12).
            StaticTerrainFact terrain => TerrainKind(terrain.Kind),
            DestinationTileModifierFact => TerrainContentKind.PresenceModifier,
            // 플랫폼은 Core가 지형 원본으로 분류합니다(TerrainSourceIds). 지형 표시는 그리지 않고 플랫폼 표시가 맡습니다(기둥·플랫폼 View 설계 PP1).
            MovingPlatformFact => TerrainContentKind.MovingPlatform,
            _ => throw new InvalidOperationException($"지원하지 않는 Terrain 원본입니다: {source?.GetType().Name}.")
        };

        /// <summary>
        /// 정적 지형 종류 → View 지형 외형 종류의 단일 대응입니다(분기공 View 계획 TP-12). 지형 사실 입구(<see cref="TerrainKind(MovementTileFact)"/>)와
        /// 상태 설명의 지형 출처 이름(<c>CombatStatusDescriptionFormatter</c> — 출처 키가 정적 지형 종류 값)이 함께 부릅니다.
        /// </summary>
        internal static TerrainContentKind TerrainKind(StaticTerrainKind kind) => kind switch
        {
            StaticTerrainKind.HighGround => TerrainContentKind.HighGround,
            StaticTerrainKind.Sandstorm => TerrainContentKind.Sandstorm,
            StaticTerrainKind.Wall => TerrainContentKind.Wall,
            StaticTerrainKind.WeakGround => TerrainContentKind.WeakGround,
            StaticTerrainKind.Cliff => TerrainContentKind.Cliff,
            StaticTerrainKind.FilledCliff => TerrainContentKind.FilledCliff,
            // 2장 분기공입니다(분기공 View 설계 FM1). 턴 끝 정산은 사건 88이 보입니다.
            StaticTerrainKind.Fumarole => TerrainContentKind.Fumarole,
            // 1장 모래지옥입니다(모래지옥 View 설계 QS1). 턴 끝 정산은 사건 89·90이 보입니다.
            StaticTerrainKind.Quicksand => TerrainContentKind.Quicksand,
            _ => throw new InvalidOperationException($"지원하지 않는 정적 지형 종류입니다: {kind}.")
        };
    }
}
