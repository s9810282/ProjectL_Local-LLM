using ProjectL.Systems.DataBaseSystem.Data.View.Table.WhiteFlame.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>
    /// 사건 재생이 백염 표시에 닿는 입구입니다(백염 View 계획 Tb.4). 불꽃이 어디 있고 어느 색·방향인지는 늘 Core 백염 상태(<see cref="WhiteFlameGimmickState"/>)가 정하고,
    /// 표시 수명과 결과 끝 다시 맞추기는 표시 쪽이 맡습니다. 몸이 프리팹인지 이펙트인지는 표시 안의 몸 부품만 압니다(설계 WF10).
    /// </summary>
    internal interface ICombatWhiteFlameField
    {
        /// <summary>백염 표현 설정입니다.</summary>
        WhiteFlameVisualData Settings { get; }

        /// <summary>방향 화살표와 경로 칸을 모두 끕니다(진영 끝 순간, 설계 WF4). 미뤄 둔 예고도 버립니다.</summary>
        void HideHeadings();

        /// <summary>
        /// 그 상태의 방향으로 화살표·경로 칸을 맞춥니다(예고 사건). 불꽃이 미끄러지는 중이면 도착한 뒤(<see cref="EndMove"/>)에 켭니다 —
        /// Core는 같은 진영 끝에서 이동 바로 뒤에 예고를 내서, 그대로 켜면 불꽃보다 화살표가 먼저 도착 칸에 보입니다.
        /// </summary>
        void ShowHeadings(WhiteFlameGimmickState state, FieldGridMapper mapper);

        /// <summary>그 불꽃의 몸을 흰(<paramref name="black"/> 거짓)·검은 모습으로 바꿉니다. 자리는 지금 보이는 칸 그대로입니다. 없는 불꽃이면 아무것도 하지 않습니다.</summary>
        void SetLook(int flameId, bool black, FieldGridMapper mapper);

        /// <summary>
        /// 불꽃들을 <paramref name="expected"/> 칸에서 <paramref name="final"/> 칸으로 옮기기 시작합니다. 표시 칸은 이 순간 새 칸이고 몸만 옛 자리에 남아
        /// <see cref="TickMove"/>로 미끄러집니다. 옮길 불꽃이 없으면 false입니다(그때도 <see cref="EndMove"/>로 끝 모습을 맞춥니다).
        /// 앞 이동이 아직 진행 중이면 그 끝으로 먼저 맞춥니다.
        /// </summary>
        /// <param name="move">이 이동의 번호입니다. 진행·끝을 부를 때 넘기며, 지난 이동의 번호는 무시됩니다(묶음 끝 검토 L4).</param>
        bool BeginMove(WhiteFlameGimmickState expected, WhiteFlameGimmickState final, FieldGridMapper mapper, out int move);

        /// <summary>그 이동의 몸을 진행률([0, 1])의 자리에 둡니다.</summary>
        void TickMove(int move, float progress);

        /// <summary>
        /// 그 이동을 끝냅니다: 몸을 도착 칸에 두고, 쿨다운이 끝난 불꽃을 흰 모습으로 바꾸고(설계 WF4), 미뤄 둔 예고가 있으면 켭니다.
        /// 결과 끝 그리기·취소·다음 이동이 먼저 왔으면 아무것도 하지 않습니다(계획 TP-9).
        /// </summary>
        void EndMove(int move);

        /// <summary>칸 하나의 큐 자리입니다(칸 표면).</summary>
        Pose CellPose(CellCoord cell, FieldGridMapper mapper);
    }
}
