using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Cameras
{
    /// <summary>
    /// 플레이어가 움직인 전투 시점의 값(이동·줌·방위각)입니다. 표시를 같은 전투 위에서 다시 세울 때 이어 받습니다(DB SO 실시간 반영 계획 TP-9).
    /// 진행 중이던 줌·회전 보간은 담지 않습니다. 새 설정 범위로 맞추는 일은 <see cref="CombatCameraView"/>가 합니다.
    /// </summary>
    internal readonly struct CombatCameraViewState
    {
        internal CombatCameraViewState(Vector2 offset, float size, float yaw, bool fullyZoomedOut)
        {
            Offset = offset;
            Size = size;
            Yaw = yaw;
            FullyZoomedOut = fullyZoomedOut;
        }

        /// <summary>처음 카메라 화면 축 기준의 이동 오프셋입니다.</summary>
        internal Vector2 Offset { get; }

        /// <summary>보기 크기입니다.</summary>
        internal float Size { get; }

        /// <summary>위 축 방위각(도)입니다. 0 = 처음 방향입니다.</summary>
        internal float Yaw { get; }

        /// <summary>줌아웃 끝이었는지입니다. 참이면 새 설정의 줌아웃 끝을 따라갑니다(설정 다시 적용과 같은 규칙).</summary>
        internal bool FullyZoomedOut { get; }
    }
}
