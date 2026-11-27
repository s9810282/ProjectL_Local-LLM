using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input
{
    /// <summary>안내 표시가 읽는 현재 전투·국면·입력 가능 여부입니다. 입력 허가나 상태를 소유하지 않습니다.</summary>
    internal readonly struct CombatInputWindow
    {
        internal CombatInputWindow(long battleInstanceId, StagePhase stagePhase, bool canShowGuidance,
            bool isGhostReady = false, bool isAttackModeActive = false, int rightClickAttackCancels = 0,
            int skillActorSwitches = 0)
        {
            BattleInstanceId = battleInstanceId;
            StagePhase = stagePhase;
            CanShowGuidance = canShowGuidance;
            IsGhostReady = isGhostReady;
            IsAttackModeActive = isAttackModeActive;
            RightClickAttackCancels = rightClickAttackCancels;
            SkillActorSwitches = skillActorSwitches;
        }

        internal long BattleInstanceId { get; }
        internal StagePhase StagePhase { get; }
        internal bool CanShowGuidance { get; }
        internal bool IsGhostReady { get; }
        internal bool IsAttackModeActive { get; }
        internal int RightClickAttackCancels { get; }
        internal int SkillActorSwitches { get; }
    }
}
