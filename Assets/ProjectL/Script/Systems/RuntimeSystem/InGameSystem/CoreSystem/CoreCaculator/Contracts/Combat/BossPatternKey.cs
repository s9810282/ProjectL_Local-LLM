namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    /// <summary>
    /// 보스 패턴의 표시 식별자다. View 표가 이 값으로 아이콘·문구를 찾는다.
    /// 직렬화 번호는 재사용하지 않는다.
    /// </summary>
    public enum BossPatternKey
    {
        None = 0,
        TerrainShatter = 10, // 꼬리 보스 지형 분쇄.
        TailSweep = 20, // 꼬리 보스 꼬리 휩쓸기.
        SoundWave = 30,
        Stage1Stomp = 40,
        Stage1Roar = 50,
    }
}
