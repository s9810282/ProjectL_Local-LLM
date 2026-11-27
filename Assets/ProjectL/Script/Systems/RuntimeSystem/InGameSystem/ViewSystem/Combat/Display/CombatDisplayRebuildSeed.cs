using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Cameras;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display
{
    /// <summary>
    /// 재시도나 에디터의 DB 실시간 반영으로 같은 씬에 전투 표시를 다시 세울 때 넘기는 값입니다.
    /// 진입 연출은 끝난 상태로 시작합니다. 에디터 다시 반영에서는 이전 카메라 시점을 복구할 수 있습니다.
    /// </summary>
    internal sealed class CombatDisplayRebuildSeed
    {
        internal CombatDisplayRebuildSeed(CombatCameraViewState? cameraView)
        {
            CameraView = cameraView;
        }

        /// <summary>이어 받을 카메라 시점입니다. null이면 해당 스테이지의 기본 시점을 씁니다.</summary>
        internal CombatCameraViewState? CameraView { get; }
    }
}
