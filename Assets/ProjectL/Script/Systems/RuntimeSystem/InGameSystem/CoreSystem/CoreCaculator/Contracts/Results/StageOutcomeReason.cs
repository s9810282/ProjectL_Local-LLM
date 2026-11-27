namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results
{
    public enum StageOutcomeReason
    {
        None = 0,
        EnemyHeadquartersDestroyed = 1, // 적 패배 이유
        PlayerHeadquartersDestroyed = 2, // 유저 패배 이유
        NoPlayerUnitsRemaining = 3, // 유저 패배 이유
        PlayerMainCharacterDied = 4,
        VoluntaryAbandonment = 5,
        DesignatedBossDefeated = 6, // 지정 보스 처치 승리 이유
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        DevelopmentVictory = 7,
#endif
    }
}
