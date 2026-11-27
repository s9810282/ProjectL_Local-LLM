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
    /// 곡사(포탄) 공격입니다(View 3라운드 W8). 목표점은 주 칸 중심이고(없으면 답하지 않음), 곡선으로 날아 착탄 때 맞습니다.
    /// 공격 클립의 발사 지점에서 쏩니다(코드 모션의 곡사 무기 총구 길은 걷음, 포효 설계 RA8).
    /// </summary>
    internal sealed class CombatMortarStyle : CombatAttackStyle
    {
        internal override CombatAttackPresentationKind Kind => CombatAttackPresentationKind.Mortar;

        internal override bool DrawsArc => true;

        protected override bool ResolveTarget(CellCoord? primaryCell, Rotation4 direction, ReadOnlySpan<CellCoord> affectedCells,
            FieldGridMapper mapper, Vector3 origin, out Vector3 target)
        {
            target = primaryCell.HasValue ? mapper.CellCenterToWorld(primaryCell.Value) : default;
            return primaryCell.HasValue;
        }

        /// <summary>곡사 궤적의 출발 접선 위에 있는 조준점입니다.</summary>
        internal Vector3 LaunchAimPoint(CombatAttackShape shape, CombatAttackPresentationData settings, FieldGridMapper mapper)
        {
            Vector3 landing = ResolveLanding(shape, mapper);
            return CombatShotPath.ArcLaunchAimPoint(landing, mapper.WorldUp, CombatShotPath.ArcHeight(mapper, settings));
        }

        /// <summary>
        /// 출발 기준점은 유닛 위치입니다. 실제 발사는 클립 발사 지점에서 나가 출발점이 조금 다를 수 있습니다(직선 궤적과 같은 관례).
        /// 곡사 높이는 셀 폭 × 외형의 곡사 높이입니다.
        /// </summary>
        internal override bool TryResolveTrajectoryOrigin(EntityId attackerId, CombatAttackPresentationData settings,
            ICombatUnitPlacementReader placements, FieldGridMapper mapper, out Vector3 origin, out float arcHeight)
        {
            arcHeight = 0f;
            if (!placements.TryGetPlacedPosition(attackerId, out origin))
                return false;
            arcHeight = CombatShotPath.ArcHeight(mapper, settings);
            return true;
        }

        /// <summary>출발 기준점 → 바닥 목표입니다(발사 높이를 쓰지 않음).</summary>
        internal override void Segment(Vector3 origin, Vector3 target, Vector3 up, float projectileHeight, out Vector3 from, out Vector3 to)
        {
            from = origin;
            to = target;
        }

        /// <summary>
        /// 주 칸 중심에 착탄합니다. 착탄 순간이 맞음이고 같은 순간 도착입니다(맞음 먼저). 착탄은 대상 없는 마지막 접촉 하나입니다(관통·죽음의 손 View 설계 §3.1).
        /// </summary>
        internal override ICombatShot FireShot(ICombatAttackStyleContext context, CombatAttackShape shape, CombatAttackPresentationData settings,
            Vector3 from, FieldGridMapper mapper, Vector3 up, Quaternion attackFacing, Action<EntityId, bool> hit, Action arrived, int version)
        {
            if (hit == null) throw new ArgumentNullException(nameof(hit));
            Vector3 landing = ResolveLanding(shape, mapper);
            return context.FireArc(settings.ProjectilePrefab, from, landing, settings.FlightDuration,
                CombatShotPath.ArcHeight(mapper, settings), mapper.WorldUp, settings.SpinDegreesPerSecond, settings.ProjectileEasing,
                context.ImpactThen(settings, () => hit(EntityId.Empty, true), CombatProjectileContact.Along(from, landing, 1f, up, attackFacing)),
                arrived, version, settings.ArcRotationMode);
        }

        /// <summary>범위 부채꼴의 한 발입니다: 대상 칸에 착탄하고 그 순간 맞습니다(같은 순간 도착, 맞음 먼저, 특수 공격 동작 계획 TP-13).</summary>
        internal override ICombatShot FireAt(ICombatAttackStyleContext context, CombatAttackShape shape, CombatAttackPresentationData settings,
            Vector3 from, Vector3 floor, EntityId target, CellCoord cell, FieldGridMapper mapper, Vector3 up, Quaternion attackFacing,
            Action hit, Action arrived, int version)
        {
            if (hit == null) throw new ArgumentNullException(nameof(hit));
            return context.FireArc(settings.ProjectilePrefab, from, floor, settings.FlightDuration,
                CombatShotPath.ArcHeight(mapper, settings), mapper.WorldUp, settings.SpinDegreesPerSecond, settings.ProjectileEasing,
                context.ImpactThen(settings, hit, CombatProjectileContact.Along(from, floor, 1f, up, attackFacing)),
                arrived, version, settings.ArcRotationMode);
        }

        private Vector3 ResolveLanding(CombatAttackShape shape, FieldGridMapper mapper)
        {
            if (!TryTarget(shape.DeliveryCell, shape.Direction, shape.AffectedCells.Span, shape.AimCells.Span, mapper, default, out Vector3 landing))
                throw new InvalidOperationException("[CombatMortarStyle] 곡사 공격의 주 셀 사실이 없습니다.");
            return landing;
        }
    }
}
