using System;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Rockfall.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support
{
    /// <summary>
    /// 낙석 돌 하나를 칸에 떨어뜨리는 조립 한 곳입니다(낙석 View 설계 RF1·RG5): 낙하 조각(출발 자리 = 맵 능선 또는 칸 위, <see cref="CombatRockfallDrops.For"/>)과
    /// 닿는 순간의 충돌 큐·충돌 소리입니다. 값은 모두 낙석 표현 설정 하나입니다.
    /// 낙석 충돌과 1장 보스 발구르기(발구르기 = 낙석 발동, 2026-11-21 사용자)가 같이 부르므로, 낙석 떨어짐을 바꾸면 발구르기 잔해도 같이 바뀝니다.
    /// </summary>
    internal static class CombatRockfallDropComposer
    {
        /// <summary>조립에 돌 하나의 항목들을 붙이고, 낙하 조각 번호를 돌려줍니다. 부르는 쪽은 이 번호의 끝 신호(<see cref="CombatPieceSignal.End"/>)에 착지 뒤 일을 이을 수 있습니다.</summary>
        /// <param name="landing">돌이 닿을 칸 표면 자리입니다(<see cref="CombatCuePoints.CellPose"/>).</param>
        /// <param name="start">이 돌이 떨어지기 시작하는 때입니다(낙석 = 조립 시작 + 간격, 발구르기 = 발이 땅에 닿는 순간 + 간격).</param>
        internal static int Add(CombatComposition composition, ICombatRockfallField field, CombatCueSinks sinks, CombatEventAudio sound,
            Pose landing, CombatPieceStart start)
        {
            if (composition == null) throw new ArgumentNullException(nameof(composition));
            if (field == null) throw new ArgumentNullException(nameof(field));
            if (sinks == null) throw new ArgumentNullException(nameof(sinks));
            if (sound == null) throw new ArgumentNullException(nameof(sound));

            RockfallVisualData settings = field.Settings;
            Vector3 up = landing.rotation * Vector3.up;
            // 돌의 출발 자리·크기·회전은 규칙 한 곳에서 정합니다(설계 RG5). 터널은 폭발 자리일 뿐 돌은 읽지 않습니다(RG6).
            CombatRockfallDrop look = CombatRockfallDrops.For(field, landing.position, up);
            int drop = composition.Add(new CombatRockfallDropPiece(field, look, settings.DropSeconds), start, waits: true);
            CombatCueComposer.Add(composition, new CombatCueAnchors().Set(CombatCueAnchor.End, drop, CombatPieceSignal.End),
                settings.ImpactCues, CombatCuePoints.ForCell(landing), sinks);
            // 돌마다 착지 종료 신호에 소리를 연결합니다. 전체 낙석 완료 시에는 중복 재생하지 않습니다.
            composition.Add(new CombatEventSoundPiece(sound, CombatEventSounds.RockfallImpact), CombatPieceStart.After(drop, CombatPieceSignal.End));
            return drop;
        }
    }
}
