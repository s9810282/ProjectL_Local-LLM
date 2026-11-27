namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Assist
{
    /// <summary>머리와 경고 경로 설명에 표시할 발동까지의 진영 턴 종료 횟수와 밀림 거리입니다.</summary>
    internal sealed class CombatLavaChainHoverFact
    {
        internal CombatLavaChainHoverFact(long remainingTurns, int pushDistance)
        {
            RemainingTurns = remainingTurns;
            PushDistance = pushDistance;
        }

        internal long RemainingTurns { get; }
        internal int PushDistance { get; }
    }
}
