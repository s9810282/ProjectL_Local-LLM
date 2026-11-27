namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.StageViewProp.Item
{
    /// <summary>
    /// 전투 맵 배경의 구멍을 채우는 바닥 타일 종류입니다.
    /// 종류별 외형(프리팹·윗면 높이)은 타일 세트(<see cref="CombatMapTileSetSO"/>)가 정합니다.
    /// 값은 에셋에 숫자로 저장되므로 새 종류는 맨 끝에 더합니다.
    /// </summary>
    internal enum CombatMapTileKind
    {
        Tile1,
        Tile2,
        Tile3,
        Tile4,
        BrokenTile,
        Boundary,
        BoundaryConer,
        RandomTile,
        /// <summary>
        /// 배경 구멍보다 필드가 작을 때 남는 칸을 바깥 배경 바닥과 같은 색으로 덮는 타일입니다(예: 15×15 구멍에 13×13 필드).
        /// 필드 칸이 놓이지 않는 자리에만 씁니다.
        /// </summary>
        Background,
    }
}
