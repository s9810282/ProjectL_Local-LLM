namespace ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Terrain.Enum
{
    /// <summary>SO에서 선택하는 지형 종류 키입니다. 현재 전투 상태는 보관하지 않습니다.</summary>
    public enum TerrainContentKind
    {
        None = 0,
        HighGround = 1,
        Sandstorm = 2,
        Wall = 3,
        WeakGround = 4,
        Cliff = 5,
        Tornado = 6,
        PresenceModifier = 7,
        /// <summary>이동 플랫폼입니다. 스테이지 환경의 플랫폼 입력으로만 생기고 지형 정의로는 만들 수 없습니다(기둥·플랫폼 View 설계 PP1).</summary>
        MovingPlatform = 8,
        /// <summary>기둥이 메운 낭떠러지입니다. 전투 중 Core가 만들고 지형 정의로는 만들 수 없습니다(기둥·플랫폼 View 설계 PP1).</summary>
        FilledCliff = 9,
        Fumarole = 10,
        // 11은 폐기한 굳은 용암의 직렬화 값입니다.
        Quicksand = 12
    }
}
