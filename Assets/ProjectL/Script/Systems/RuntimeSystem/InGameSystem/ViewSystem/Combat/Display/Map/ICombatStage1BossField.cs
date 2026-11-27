using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Stage1Boss.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>
    /// 사건 재생이 1장 보스 경고 표시에 닿는 입구입니다(1장 보스 패턴 View 계획 Tb.3). 어느 열·칸인지는 늘 Core 예약
    /// (<see cref="SoundWaveReservation"/>·<see cref="Stage1RoarReservation"/>)이 정하고, 표시 수명과 결과 끝 다시 맞추기는 표시 쪽이 맡습니다.
    /// </summary>
    internal interface ICombatStage1BossField
    {
        /// <summary>1장 보스 패턴 표현 설정입니다.</summary>
        Stage1BossVisualData Settings { get; }

        /// <summary>
        /// 음파 경고를 그 예약과 닿는 범위로 바꿉니다(열마다 시작 줄부터 멈춘 칸 바로 위까지, 보스 칸은 뺌). 예약이 활성이 아니면 음파 경고를 끈 것과 같습니다.
        /// 확성기도 예고 열에 맞춥니다(설계 §7.8 SW17). 닿는 범위는 표시가 기억해 결과 끝 다시 맞추기·호버가 같은 값을 씁니다(음파 예고 끊기 설계 WB5).
        /// </summary>
        /// <param name="reach">예고 사건이 실은 그 순간의 닿는 범위입니다(설계 WB3). 없으면 <see cref="Stage1PatternReach.None"/>입니다.</param>
        /// <param name="moveSpeakers">맡은 열이 바뀐 확성기를 걸어가게 할지입니다(음파 예고 사건이면 true, 진입·결과 끝 다시 맞추기는 false = 바로 세움).</param>
        void ShowWave(SoundWaveReservation reservation, Stage1PatternReach reach, IReadOnlyList<CellCoord> bossCells, FieldGridMapper mapper,
            bool moveSpeakers);

        /// <summary>음파 경고를 끕니다(정산 순간, 설계 Q-SW3 A).</summary>
        void ClearWave();

        /// <summary>
        /// 포효 경고를 그 예약과 닿는 범위로 바꿉니다(부채꼴 칸 중 닿는 칸 + 방향 표지). 예약이 활성이 아니면 포효 경고를 끈 것과 같습니다.
        /// 닿는 범위는 표시가 기억합니다(음파 예고 끊기 설계 WR5).
        /// </summary>
        /// <param name="reach">예고 사건이 실은 그 순간의 닿는 범위입니다. 없으면 <see cref="Stage1PatternReach.None"/>(부채꼴 전체)입니다.</param>
        void ShowRoar(Stage1RoarReservation reservation, Stage1PatternReach reach, FieldGridMapper mapper);

        /// <summary>포효 경고를 끕니다(정산 순간).</summary>
        void ClearRoar();

        /// <summary>음파 열마다 맡을 확성기를 고릅니다(x 순 짝, 1장 보스 설계 §7 SW13). 짝이 된 확성기와 열을 <paramref name="into"/>에 더합니다.</summary>
        void PairSpeakers(IReadOnlyList<int> columns, List<Stage1BossSpeakerAssignment> into);

        /// <summary>그 열에 선 확성기의 자리입니다(보스 바로 앞 줄, 음파 방향을 봄, 설계 SW10). 확성기 이동의 도착 자리·음파 충격 큐 자리입니다.</summary>
        Pose SpeakerPoseAt(int column, IReadOnlyList<CellCoord> bossCells, FieldGridMapper mapper);

        /// <summary>칸 하나의 자리입니다(칸 표면). 예고·발구르기·잔해 큐가 이 자리에 납니다.</summary>
        Pose CellPose(CellCoord cell, FieldGridMapper mapper);
    }
}
