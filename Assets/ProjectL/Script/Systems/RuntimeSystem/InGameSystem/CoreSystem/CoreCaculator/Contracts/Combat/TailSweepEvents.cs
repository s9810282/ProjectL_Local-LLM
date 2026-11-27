using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    /// <summary>휩쓸기 영역의 칸과 보스 본체 기준으로 정한 한 칸 넉백 방향이다.</summary>
    public readonly struct TailSweepCell
    {
        public CellCoord Cell { get; }
        public CellCoord Step { get; }

        public TailSweepCell(CellCoord cell, CellCoord step)
        {
            Cell = cell;
            Step = step;
        }
    }

    /// <summary>휩쓸기 직전에 확정한 대상, 피격 칸, 한 칸 이동 방향이다.</summary>
    public readonly struct TailSweepTarget
    {
        public EntityId RecipientId { get; }
        public CellCoord ContactCell { get; }
        public CellCoord Step { get; }

        public TailSweepTarget(EntityId recipientId, CellCoord contactCell, CellCoord step)
        {
            RecipientId = recipientId;
            ContactCell = contactCell;
            Step = step;
        }
    }

    /// <summary>휩쓸기 예약을 소비한 상태 변경과 피해 전 대상 순서다.</summary>
    public sealed class CombatTailSweepEvent : CombatEvent
    {
        public CombatTailBossPatternStateEvent Retraction { get; }
        public EntityId BossId => Retraction.Final.BossId;
        public CellCoord Center { get; }
        public long AttackGroup { get; }
        public IReadOnlyList<TailSweepCell> Area { get; }
        public IReadOnlyList<TailSweepTarget> Targets { get; }

        public CombatTailSweepEvent(CombatTailBossPatternStateEvent retraction, CellCoord center, long attackGroup,
            IReadOnlyList<TailSweepTarget> targets, IReadOnlyList<TailSweepCell> area) : base(CombatEventKind.TailSweep)
        {
            Retraction = retraction ?? throw new ArgumentNullException(nameof(retraction));
            if (attackGroup < 1) throw new ArgumentOutOfRangeException(nameof(attackGroup));
            Center = center;
            AttackGroup = attackGroup;
            Targets = Array.AsReadOnly((targets ?? throw new ArgumentNullException(nameof(targets))).ToArray());
            Area = Array.AsReadOnly((area ?? throw new ArgumentNullException(nameof(area))).ToArray());
        }
    }

    /// <summary>보호막이 전부 막은 경우를 포함해 휩쓸기 피격 하나의 실제 손실을 기록한다.</summary>
    public sealed class CombatTailSweepHitEvent : CombatEvent
    {
        public CombatTailSweepEvent Sweep { get; }
        public EntityId RecipientId { get; }
        public CombatDamageOrigin Origin { get; }
        public int ActualHealthLoss { get; }

        public CombatTailSweepHitEvent(CombatTailSweepEvent sweep, EntityId recipientId,
            CombatDamageOrigin origin, int actualHealthLoss) : base(CombatEventKind.TailSweepHit)
        {
            Sweep = sweep ?? throw new ArgumentNullException(nameof(sweep));
            if (origin == null || origin.CreditedCharacterId != sweep.BossId || origin.AttackGroup != sweep.AttackGroup ||
                origin.PhysicalCell != sweep.Center || actualHealthLoss < 0)
                throw new ArgumentException("휩쓸기 피격과 피해 출처가 맞지 않습니다.");
            RecipientId = recipientId;
            Origin = origin;
            ActualHealthLoss = actualHealthLoss;
        }
    }

    /// <summary>한 대상의 넉백 결과와 휩쓸기가 직접 만든 칸별 이동 사건이다.</summary>
    public sealed class CombatTailSweepPushEvent : CombatEvent
    {
        public CombatTailSweepEvent Sweep { get; }
        public AttackKnockbackSnapshot Push { get; }
        public IReadOnlyList<CombatCharacterEvent> Steps { get; }

        public CombatTailSweepPushEvent(CombatTailSweepEvent sweep, AttackKnockbackSnapshot push,
            IReadOnlyList<CombatCharacterEvent> steps) : base(CombatEventKind.TailSweepPush)
        {
            Sweep = sweep ?? throw new ArgumentNullException(nameof(sweep));
            Push = push ?? throw new ArgumentNullException(nameof(push));
            Steps = Array.AsReadOnly((steps ?? throw new ArgumentNullException(nameof(steps))).ToArray());
        }
    }
}
