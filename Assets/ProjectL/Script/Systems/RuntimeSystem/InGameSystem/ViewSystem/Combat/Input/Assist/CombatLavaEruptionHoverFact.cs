using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Assist
{
    /// <summary>경고 십자의 분출 설정과 발동까지 남은 진영 턴 수입니다.</summary>
    internal sealed class CombatLavaEruptionHoverFact
    {
        internal CombatLavaEruptionHoverFact(LavaEruptionGimmickSpec spec, long remainingTurns)
        {
            Spec = spec ?? throw new ArgumentNullException(nameof(spec));
            RemainingTurns = remainingTurns;
        }

        internal LavaEruptionGimmickSpec Spec { get; }
        internal long RemainingTurns { get; }
    }
}
