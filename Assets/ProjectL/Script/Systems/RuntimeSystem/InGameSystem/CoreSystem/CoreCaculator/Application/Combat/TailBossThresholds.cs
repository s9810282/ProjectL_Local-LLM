namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    /// <summary>
    /// 꼬리 보스 체력 임계값 규칙의 원본이다. 패턴 계산·근거 검증·표시 사실이 같은 식을 쓴다.
    /// 최대 체력은 전투 진입 때 고정한 보스 정의의 값이다.
    /// </summary>
    internal static class TailBossThresholds
    {
        /// <summary>이 임계값을 지난 것으로 보는 가장 높은 체력이다.</summary>
        internal static int HealthAt(int maximum, int percent) => (int)((long)maximum * percent / 100);

        /// <summary>임계값 위에서 임계값 이하로 내려간 체력 단계인지 판정한다.</summary>
        internal static bool IsCrossed(int before, int after, int maximum, int percent)
        {
            int threshold = HealthAt(maximum, percent);
            return before > threshold && after <= threshold;
        }
    }
}
