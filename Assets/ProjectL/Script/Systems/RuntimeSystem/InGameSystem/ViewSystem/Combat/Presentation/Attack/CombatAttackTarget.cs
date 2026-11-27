using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Attack
{
    /// <summary>받은 주 셀·방향·영향 셀을 표시 종점으로 바꿉니다. 사거리·피격·차단을 판정하지 않습니다.</summary>
    /// <remarks>실제 공격(결과)과 궤적 미리보기(응답)가 같은 해석을 씁니다(공격 궤적 설계 TJ3).</remarks>
    internal static class CombatAttackTarget
    {
        /// <summary>원래 선택 칸과 실제 타격 칸을 구분합니다. 끌어오기는 Core가 제공한 도착 칸을 씁니다.</summary>
        internal static CellCoord? DeliveryCell(in AttackResult attack) => attack.Pull?.FinalAnchor ?? attack.PrimaryCell;
        internal static CellCoord? DeliveryCell(in AttackPreview preview) => preview.Pull?.FinalAnchor ?? preview.PrimaryCell;
        internal static bool IsMovementOnly(in AttackResult attack) => attack.Pull != null && attack.Hits.Length == 0;
        internal static bool IsMovementOnly(in AttackPreview preview)
        {
            if (preview.Pull == null) return false;
            foreach (var target in preview.Targets.Span)
                if (target.IsDirectHit) return false;
            return true;
        }

        internal static Vector3 Resolve(in AttackResult attack, FieldGridMapper mapper, Vector3 origin) =>
            Resolve(DeliveryCell(attack), attack.AttackDirection, attack.AffectedCells.Span, mapper, origin);

        /// <summary>
        /// 여러 칸을 차지한 주 대상의 목표점 규칙 원본입니다(2026-11-23 사용자 "넓은 범위의 대상은 공격 경로가 공격 대상에게 이어지게" → "실제 탄도 맞춰줘").
        /// 주 대상이 칸 둘 이상을 차지하고 주 칸이 그 칸 중 하나면 그 칸 중심들의 평균(필드 바닥, 주 칸과 같은 높이 규칙)이고 true, 아니면 false입니다.
        /// 넓은 대상의 주 칸은 사거리 안 가장자리 한 칸이라 대상 몸과 떨어져 보이므로, 대상을 겨누는 종류(<see cref="CombatAttackStyle"/>의 직선)가
        /// 실제 탄·궤적 미리보기·공격자 방향에서 이 점을 봅니다. 주 칸이 점유 칸이 아니면(꼬리 보스의 드러난 꼬리, 끌어오기 도착 칸) 주 칸 그대로입니다.
        /// 칸은 실제 공격이 <see cref="CombatAttackShape.WithAimCells"/>로, 미리보기가 <see cref="AimCells"/>로 같은 주 대상에서 읽습니다.
        /// </summary>
        internal static bool TryWideTarget(CellCoord? primaryCell, ReadOnlySpan<CellCoord> targetCells, FieldGridMapper mapper, out Vector3 target)
        {
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
            target = default;
            if (!primaryCell.HasValue || targetCells.Length < 2 || targetCells.IndexOf(primaryCell.Value) < 0)
                return false;
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < targetCells.Length; i++)
                sum += mapper.CellCenterToWorld(targetCells[i]);
            target = sum / targetCells.Length;
            return true;
        }

        /// <summary>
        /// 공격 미리보기의 주 대상(<c>PrimaryTargetId</c>)이 차지한 칸입니다(<see cref="TryWideTarget"/>). 주 대상이 없거나 대상 목록에 없으면 비어 있습니다.
        /// 공격 결과 쪽은 공격 조립이 보인 사실에서 같은 주 대상의 칸을 읽습니다(<see cref="CombatAttackShape.WithAimCells"/>).
        /// </summary>
        internal static ReadOnlyMemory<CellCoord> AimCells(in AttackPreview preview)
        {
            if (preview.PrimaryTargetId.IsEmpty)
                return ReadOnlyMemory<CellCoord>.Empty;
            ReadOnlySpan<AttackTargetPreview> targets = preview.Targets.Span;
            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i].TargetId == preview.PrimaryTargetId)
                    return targets[i].TargetOccupiedCells;
            }
            return ReadOnlyMemory<CellCoord>.Empty;
        }

        /// <summary>
        /// 주 셀이 있으면 그 셀 중심, 없으면 공격 방향 앞으로 가장 먼 영향 셀 중심(같으면 축에 가까운 쪽)입니다.
        /// 영향 셀이 없으면 출발점입니다.
        /// </summary>
        internal static Vector3 Resolve(CellCoord? primaryCell, Rotation4 direction, ReadOnlySpan<CellCoord> affectedCells,
            FieldGridMapper mapper, Vector3 origin)
        {
            if (primaryCell.HasValue)
                return mapper.CellCenterToWorld(primaryCell.Value);
            Vector3 forward = mapper.RotationToWorld(direction) * Vector3.forward;
            Vector3 best = origin;
            float farthest = 0f;
            float closestToAxis = float.MaxValue;
            foreach (var cell in affectedCells)
            {
                Vector3 candidate = mapper.CellCenterToWorld(cell);
                Vector3 offset = Vector3.ProjectOnPlane(candidate - origin, mapper.WorldUp);
                float along = Vector3.Dot(offset, forward);
                float lateral = (offset - forward * along).sqrMagnitude;
                if (along > farthest + .00001f ||
                    (Mathf.Abs(along - farthest) <= .00001f && along > 0f && lateral < closestToAxis))
                {
                    best = candidate;
                    farthest = along;
                    closestToAxis = lateral;
                }
            }
            // 빈 방향 결과는 사거리나 가짜 셀을 만들지 않고 출발점에서 유한하게 완료합니다.
            return best;
        }
    }
}
