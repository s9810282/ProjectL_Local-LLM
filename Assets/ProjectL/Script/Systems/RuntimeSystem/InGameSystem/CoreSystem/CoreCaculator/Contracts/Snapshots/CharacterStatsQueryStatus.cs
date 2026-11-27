namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots
{
    /// <summary>보유 능력치 조회의 정상 상태다. 오류는 상태가 아니라 예외로 보고한다.</summary>
    /// <remarks>
    /// 전투 중에도 보유(배치 전) 능력치를 돌려준다. 필드에 나온 유닛의 전투 수치는 전투 사실이 원본이므로
    /// 화면은 전투 사실을 먼저 쓰고, 전투 개체가 없는 카드(손패·보상)만 이 값을 쓴다.
    /// 값 2는 폐지된 전투 중 막기(BattleActive)가 쓰던 자리라 다시 쓰지 않는다.
    /// </remarks>
    public enum CharacterStatsQueryStatus
    {
        /// <summary>보유 유닛이 있다. 항목이 하나 이상이다.</summary>
        Ready = 0,
        /// <summary>보유 유닛이 없다. 조회를 위해 Run이나 기본 로스터를 만들지 않는다.</summary>
        EmptyRoster = 1,
        /// <summary>Core의 최초 게시 또는 원본 변경 후 재게시를 기다린다.</summary>
        Pending = 3,
    }
}
