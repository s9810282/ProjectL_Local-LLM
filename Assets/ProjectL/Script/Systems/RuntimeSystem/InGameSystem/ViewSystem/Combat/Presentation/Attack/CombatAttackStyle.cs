using System;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Attack
{
    /// <summary>
    /// 공격 연출 종류 하나의 지식입니다(View 3라운드 W8, 설계 §6.2). 목표점·궤적·출처 발사가 종류마다 다른 곳을 이 한 클래스가 답합니다
    /// (코드 모션은 걷음 — 공격 동작은 클립 하나, 포효 설계 RA8).
    /// 종류별 구현은 <see cref="CombatAttackStyles.Of"/>로 찾습니다. 해제 규칙은 종류마다 다르지 않습니다(해제 규칙 <see cref="CombatContactRelease"/> 하나 — 원거리는 대상마다 마지막 접촉,
    /// 근접·곡사는 한 번에 모두, 관통·죽음의 손 View 설계 D6).
    /// </summary>
    /// <remarks>
    /// 수명(Gate·투사체 진행·Tick·취소)은 공격 재생에 남고, 전략은 좁은 맥락(<see cref="ICombatAttackStyleContext"/>)으로만 씁니다(출처 발사).
    /// DB 쪽 종류 검사(공격 표시 SO·클립 규칙)는 DataBaseSystem이 View를 참조하지 않아 열거 기준으로 따로 있습니다(설계 P26).
    /// </remarks>
    internal abstract class CombatAttackStyle
    {
        /// <summary>이 전략의 공격 연출 종류입니다.</summary>
        internal abstract CombatAttackPresentationKind Kind { get; }

        /// <summary>
        /// 발사 목표점(월드, 필드 바닥 높이)입니다. 실제 공격(결과)과 궤적 미리보기(응답)·공격 방향이 같은 값을 넘겨 부릅니다(구현 평가 P-V1).
        /// 발사 높이는 이 점에 더하지 않습니다(직선은 부르는 쪽이 <see cref="CombatShotPath.Raise"/>).
        /// </summary>
        /// <param name="aimCells">주 대상이 차지한 칸입니다. 모르면 비어 있습니다. 대상을 겨누는 종류(<see cref="AimsAtWideTarget"/>)는 칸이 둘 이상이고
        /// 주 칸이 그 칸 중 하나면 주 칸 대신 그 대상 가운데를 겨눕니다(규칙 원본 <see cref="CombatAttackTarget.TryWideTarget"/>).</param>
        /// <param name="origin">방향 해석의 출발점입니다(직선은 유닛 위치).</param>
        internal bool TryTarget(CellCoord? primaryCell, Rotation4 direction, ReadOnlySpan<CellCoord> affectedCells,
            ReadOnlySpan<CellCoord> aimCells, FieldGridMapper mapper, Vector3 origin, out Vector3 target)
        {
            if (mapper == null)
                throw new ArgumentNullException(nameof(mapper));
            if (AimsAtWideTarget && CombatAttackTarget.TryWideTarget(primaryCell, aimCells, mapper, out target))
                return true;
            return ResolveTarget(primaryCell, direction, affectedCells, mapper, origin, out target);
        }

        /// <summary>
        /// 실제 탄의 목표점(월드, 필드 바닥 높이)입니다. 관통이면 탄이 사라지는 점(<see cref="CombatProjectileContacts.VanishPoint"/>, 관통·죽음의 손 View 설계 D1)이고,
        /// 아니면 <see cref="TryTarget"/>과 같습니다. 실제 공격(출처 발사)과 궤적 미리보기가 같은 값을 넘겨 부릅니다.
        /// </summary>
        /// <param name="piercingShot">Core 관통 기록입니다. 없으면 null입니다.</param>
        internal bool TryShotTarget(CellCoord? primaryCell, Rotation4 direction, ReadOnlySpan<CellCoord> affectedCells,
            ReadOnlySpan<CellCoord> aimCells, PiercingShotDelivery piercingShot, FieldGridMapper mapper, Vector3 origin, out Vector3 target)
        {
            if (piercingShot == null)
                return TryTarget(primaryCell, direction, affectedCells, aimCells, mapper, origin, out target);
            if (mapper == null)
                throw new ArgumentNullException(nameof(mapper));
            target = CombatProjectileContacts.VanishPoint(piercingShot, mapper, origin);
            return true;
        }

        /// <summary>
        /// 여러 칸을 차지한 주 대상이면 주 칸 대신 그 대상 가운데를 겨누는지입니다(<see cref="TryTarget"/>). 직선만 참입니다 — 탄이 대상 몸으로 날아가야 해서입니다.
        /// 근접은 주 칸을 보고, 곡사는 실제 착탄·스플래시 중심이 주 칸이라 주 칸입니다.
        /// </summary>
        protected virtual bool AimsAtWideTarget => false;

        /// <summary>종류마다의 목표점 해석입니다. Mapper는 <see cref="TryTarget"/>이 검사했습니다.</summary>
        protected abstract bool ResolveTarget(CellCoord? primaryCell, Rotation4 direction, ReadOnlySpan<CellCoord> affectedCells,
            FieldGridMapper mapper, Vector3 origin, out Vector3 target);

        /// <summary>궤적 미리보기가 곡선인지입니다(곡사).</summary>
        internal virtual bool DrawsArc => false;

        /// <summary>
        /// 가능 응답의 궤적을 대상마다 한 줄씩 긋는지입니다(직선). 어느 대상에 긋는지는 궤적 구성이 정합니다(궤적 대상별 선 설계 PT1).
        /// </summary>
        internal virtual bool DrawsPerTarget => false;

        /// <summary>
        /// 궤적의 출발 기준점(월드)과 곡사 높이입니다. 궤적이 없는 종류(근접)와 표시 없는 공격자는 false입니다(공격 궤적 설계 TJ4).
        /// 출발 기준점은 유닛 위치입니다. 실제 발사는 클립의 발사 지점에서 나가 조금 다를 수 있습니다(공격 동작은 클립 하나, 포효 설계 RA8).
        /// </summary>
        internal virtual bool TryResolveTrajectoryOrigin(EntityId attackerId, CombatAttackPresentationData settings,
            ICombatUnitPlacementReader placements, FieldGridMapper mapper, out Vector3 origin, out float arcHeight)
        {
            origin = default;
            arcHeight = 0f;
            return false;
        }

        /// <summary>
        /// 궤적의 출발·끝(월드)입니다. 출발 기준점을 답한 종류(<see cref="TryResolveTrajectoryOrigin"/>)만 부르며, 궤적이 없는 종류는 예외입니다.
        /// 실제 연출과 같은 기하 함수(<see cref="CombatShotPath"/>)만 씁니다.
        /// </summary>
        internal virtual void Segment(Vector3 origin, Vector3 target, Vector3 up, float projectileHeight, out Vector3 from, out Vector3 to) =>
            throw new InvalidOperationException($"[CombatAttackStyle] 궤적이 없는 공격 연출 종류입니다: {Kind}");

        /// <summary>
        /// 출처 발사(클립 공격의 발사 조각)입니다. 투사체를 쏘지 않는 종류(근접)는 예외입니다.
        /// </summary>
        /// <param name="up">정규화한 필드 위쪽입니다.</param>
        /// <param name="attackFacing">접촉 자리가 수평 길이 없이 정해질 때의 회전(공격 방향)입니다.</param>
        /// <param name="hit">접촉마다 (닿은 대상, 이 탄의 마지막 접촉인지)를 받는 입구입니다. 대상 없는 접촉은 빈 대상입니다(관통·죽음의 손 View 설계 §3.1).</param>
        internal virtual ICombatShot FireShot(ICombatAttackStyleContext context, CombatAttackShape shape, CombatAttackPresentationData settings,
            Vector3 from, FieldGridMapper mapper, Vector3 up, Quaternion attackFacing, Action<EntityId, bool> hit, Action arrived, int version) =>
            throw new InvalidOperationException($"[CombatAttackStyle] 출처 발사는 직선·곡사만 쏩니다: {Kind}");

        /// <summary>
        /// 범위 공격 부채꼴의 한 발입니다(특수 공격 동작 설계 SA4, 계획 TP-13). 대상 하나의 목표점으로 쏘고, 그 대상에 닿는 순간 <paramref name="hit"/>을 부릅니다.
        /// 직선 = 발사 높이로 올린 목표점·그 대상 몸 접촉, 곡사 = 목표점 착탄입니다. 투사체를 쏘지 않는 종류(근접)는 예외입니다.
        /// </summary>
        /// <param name="floor">목표점(월드, 필드 바닥 높이)입니다.</param>
        /// <param name="target">그 탄이 맞히는 대상입니다.</param>
        /// <param name="cell">그 대상의 기준 칸입니다(직선의 몸 미교차 대체 시각).</param>
        internal virtual ICombatShot FireAt(ICombatAttackStyleContext context, CombatAttackShape shape, CombatAttackPresentationData settings,
            Vector3 from, Vector3 floor, EntityId target, CellCoord cell, FieldGridMapper mapper, Vector3 up, Quaternion attackFacing,
            Action hit, Action arrived, int version) =>
            throw new InvalidOperationException($"[CombatAttackStyle] 범위 부채꼴은 직선·곡사만 쏩니다: {Kind}");
    }

    /// <summary>
    /// 근접·직선의 공통 목표점 해석입니다. 주 칸, 없으면 방향 앞 가장 먼 영향 칸입니다(<see cref="CombatAttackTarget"/>). 늘 답합니다.
    /// </summary>
    internal abstract class CombatDirectAttackStyle : CombatAttackStyle
    {
        protected override bool ResolveTarget(CellCoord? primaryCell, Rotation4 direction, ReadOnlySpan<CellCoord> affectedCells,
            FieldGridMapper mapper, Vector3 origin, out Vector3 target)
        {
            target = CombatAttackTarget.Resolve(primaryCell, direction, affectedCells, mapper, origin);
            return true;
        }
    }
}
