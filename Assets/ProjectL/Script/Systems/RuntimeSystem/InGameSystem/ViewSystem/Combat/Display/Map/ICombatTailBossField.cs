using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.TailBoss.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Movement;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>
    /// 사건 재생이 꼬리 보스 표시에 닿는 입구입니다(꼬리 보스 View 설계 TB2·TB3, 계획 Tb.3). 어느 칸인지는 늘 Core 사건·표시 사실이 정하고,
    /// 표시 수명과 결과 끝 다시 맞추기(<c>FieldTailBossPresenter.Render</c>)는 표시 쪽이 맡습니다.
    /// </summary>
    internal interface ICombatTailBossField
    {
        /// <summary>꼬리 보스 표현 설정입니다.</summary>
        TailBossVisualData Settings { get; }

        /// <summary>경고를 그 값으로 바꿉니다(중심 층·불길 층·중심 표지). 중심이 없으면 경고를 끈 것과 같습니다(후보 없는 경고).</summary>
        void ShowWarning(CellCoord? center, IReadOnlyList<CellCoord> fireCells, FieldGridMapper mapper);

        /// <summary>경고를 끕니다(분쇄 맞는 순간·분쇄 취소·패턴 끝).</summary>
        void ClearWarning();

        /// <summary>
        /// 꼬리를 그 칸에 둡니다. <paramref name="raise"/>는 솟아 뚫기 클립(<see cref="TailBossVisualData.TailEmergeClip"/>)의 정규 시각입니다
        /// (0 = 첫 프레임, 1 = 다 솟음 → Idle 반복, 설계 TB18·계획 TP-35). 솟기 조각이 0으로 두고 시작합니다.
        /// 같은 칸에 다 솟은 꼬리가 이미 보이는데 1로 다시 부르면 그대로 둡니다(계획 TP-43).
        /// </summary>
        void ShowTail(CellCoord cell, float raise, FieldGridMapper mapper);

        /// <summary>보이는 꼬리의 솟은 정도만 바꿉니다(0 ~ 1, 솟아 뚫기 클립의 정규 시각). 꼬리가 없으면 아무것도 하지 않습니다.</summary>
        void SetTailRaise(float raise);

        /// <summary>
        /// 보이는 꼬리를 칸 바탕에서 필드 아래쪽으로 내린 거리(월드 단위, 0 이상)를 바꿉니다(회수 때 더 내려가기, 설계 TB20·계획 TP-56). 꼬리를 새로 두거나 거두면 0입니다.
        /// 꼬리가 없으면 아무것도 하지 않습니다.
        /// </summary>
        void SetTailLower(float distance);

        /// <summary>꼬리가 맞았습니다. 다 솟은 동안이면 꼬리 Hit 클립을 한 번 재생합니다(설계 TB18, 계획 TP-44). 꼬리가 없거나 솟는 중이면 아무것도 하지 않습니다.</summary>
        void PlayTailHit();

        /// <summary>꼬리를 거둡니다(회수 끝·패턴 끝).</summary>
        void HideTail();

        /// <summary>보이는 꼬리의 칸입니다. 없으면 false입니다.</summary>
        bool TryGetTailCell(out CellCoord cell);

        /// <summary>
        /// 보이는 꼬리의 접촉 몸(칸 크기 사각형, 필드 로컬)입니다. 꼬리를 맞히는 투사체의 접촉 시각이 씁니다(계획 Td.3). 없으면 false입니다.
        /// </summary>
        bool TryGetTailBody(out CombatBody body);

        /// <summary>
        /// 휩쓸기 예약 여부를 바꿉니다(국면 변경 사건의 <see cref="TailBossPatternState.PendingSweep"/>). 예약이 있으면 마지막으로 받은 범위를 평소에도 보입니다(설계 Q-TB4 A).
        /// </summary>
        void SetPendingSweep(bool pending);

        /// <summary>휩쓸기 사건 동안 그 사건의 범위를 보입니다(예약·호버와 상관없이).</summary>
        void BeginSweep(IReadOnlyList<TailSweepCell> area, FieldGridMapper mapper);

        /// <summary>휩쓸기 사건의 범위 보이기를 끝냅니다. 예약·호버로 보이는 범위는 그 조건대로 남습니다.</summary>
        void EndSweep();

        /// <summary>꼬리 보스 표시를 모두 끕니다(패턴 끝·전투 끝).</summary>
        void ClearAll();

        /// <summary>칸 하나의 자리입니다(칸 표면). 경고·분쇄·휩쓸기·꼬리 피격 큐가 이 자리에 납니다.</summary>
        Pose CellPose(CellCoord cell, FieldGridMapper mapper);
    }
}
