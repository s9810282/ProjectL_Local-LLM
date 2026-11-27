using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Cameras;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support
{
    /// <summary>
    /// 보스 범위 공격 조립에 카메라 항목을 덧붙이는 규칙 한 곳입니다(1장 보스 패턴 View 계획 TP-8). 옛 포효(<c>CombatRoarEventHandler</c>)와
    /// 1장 보스 음파·포효(<c>CombatStage1BossEventHandler</c>)가 같이 부릅니다. 값은 <see cref="CombatCameraMotionSettings"/>의 포효 값입니다.
    /// </summary>
    /// <remarks>
    /// 줌을 쓰면 실행 시작에 줌인, 공격 클립 끝에 줌 복귀를 넣고(각각 포효 줌 시간), 흔들림은 맞는 순간(<see cref="CombatPieceSignal.Hit"/>)에 넣습니다.
    /// 카메라 항목은 기다리지 않습니다(완료는 Gate가 정함). 줌·흔들림을 낼 수 없으면(빌린 줌이 있음·수신기 없음) 그 항목을 넣지 않습니다(카메라 결정 Q-K6 A·Q-K3 B).
    /// </remarks>
    internal static class CombatBossCameraPieces
    {
        /// <param name="zoom">줌인·복귀를 넣을지입니다. 음파는 false(흔들림만), 포효는 true입니다.</param>
        internal static void Add(CombatComposition composition, CombatClipPoints points, CombatCameraWindow camera,
            CombatCameraMotionSettings motion, bool zoom)
        {
            if (composition == null) throw new ArgumentNullException(nameof(composition));
            if (camera == null) throw new ArgumentNullException(nameof(camera));
            if (motion == null) throw new ArgumentNullException(nameof(motion));
            bool zooms = zoom && motion.HasRoarZoom && camera.CanZoom;
            bool shakes = motion.HasRoarShake && camera.CanShake;
            if (zooms)
            {
                composition.LeaseCameraZoom();
                composition.Add(new CombatCameraZoomPiece(motion.RoarZoomRatio, motion.RoarZoomSeconds), CombatPieceStart.AtStart());
            }
            if (shakes)
                composition.Add(new CombatCameraShakePiece(camera, motion.RoarShake), CombatPieceStart.After(points.Hit, CombatPieceSignal.Hit));
            if (zooms)
                composition.Add(new CombatCameraZoomPiece(1f, motion.RoarZoomSeconds), CombatPieceStart.After(points.Played));
        }
    }
}
