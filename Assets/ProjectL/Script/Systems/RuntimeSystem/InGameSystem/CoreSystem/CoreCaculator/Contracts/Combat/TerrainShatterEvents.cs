using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    /// <summary>진영 시작에서 고정한 중심과 주변 화염 셀이다. 유효한 중심이 없으면 범위도 비어 있다.</summary>
    public sealed class CombatTerrainShatterWarningEvent : CombatEvent
    {
        public CombatTurnEvent TurnStart { get; }
        public CellCoord? Center { get; }
        public IReadOnlyList<CellCoord> FireCells { get; }

        public CombatTerrainShatterWarningEvent(CombatTurnEvent turnStart, CellCoord? center, IEnumerable<CellCoord> fireCells)
            : base(CombatEventKind.TerrainShatterWarning)
        {
            TurnStart = turnStart ?? throw new ArgumentNullException(nameof(turnStart));
            Center = center;
            FireCells = Array.AsReadOnly(fireCells.ToArray());
        }
    }

    /// <summary>피해 정산 직전 고정한 지형 분쇄 범위와 피격 대상이다.</summary>
    public sealed class CombatTerrainShatterEvent : CombatEvent
    {
        public EntityId BossId { get; }
        public CellCoord Center { get; }
        public IReadOnlyList<CellCoord> FireCells { get; }
        public EntityId? CenterOccupant { get; }
        public IReadOnlyList<EntityId> DamageRecipients { get; }
        public long AttackGroup { get; }

        public CombatTerrainShatterEvent(EntityId bossId, CellCoord center, IEnumerable<CellCoord> fireCells,
            EntityId? centerOccupant, IEnumerable<EntityId> damageRecipients, long attackGroup)
            : base(CombatEventKind.TerrainShatter)
        {
            if (bossId.IsEmpty || attackGroup < 1) throw new ArgumentException("지형 분쇄의 보스와 공격 그룹이 필요합니다.");
            BossId = bossId;
            Center = center;
            FireCells = Array.AsReadOnly(fireCells.ToArray());
            CenterOccupant = centerOccupant;
            DamageRecipients = Array.AsReadOnly(damageRecipients.ToArray());
            AttackGroup = attackGroup;
        }
    }

    /// <summary>방어와 피해 반응을 거친 한 피격의 실제 체력 손실이다. 전부 흡수된 피격도 기록한다.</summary>
    public sealed class CombatTerrainShatterHitEvent : CombatEvent
    {
        public CombatTerrainShatterEvent Shatter { get; }
        public EntityId RecipientId { get; }
        public CombatDamageOrigin Origin { get; }
        public int ActualHealthLoss { get; }

        public CombatTerrainShatterHitEvent(CombatTerrainShatterEvent shatter, EntityId recipientId,
            CombatDamageOrigin origin, int actualHealthLoss) : base(CombatEventKind.TerrainShatterHit)
        {
            Shatter = shatter ?? throw new ArgumentNullException(nameof(shatter));
            if (!shatter.DamageRecipients.Contains(recipientId) || origin == null ||
                origin.CreditedCharacterId != shatter.BossId || origin.AttackGroup != shatter.AttackGroup ||
                origin.PhysicalCell != shatter.Center || actualHealthLoss < 0)
                throw new ArgumentException("지형 분쇄 피격과 피해 출처가 맞지 않습니다.");
            RecipientId = recipientId;
            Origin = origin;
            ActualHealthLoss = actualHealthLoss;
        }
    }

    /// <summary>피해 정산이 끝난 뒤 살아 있는 중심 점유자의 실제 착지 선택 또는 추락 근거다.</summary>
    public sealed class CombatTerrainShatterLandingEvent : CombatEvent, IEnvironmentRandomEvidence
    {
        public CombatTerrainShatterEvent Shatter { get; }
        public EntityId RecipientId { get; }
        public IReadOnlyList<CellCoord> Candidates { get; }
        public int ChoiceIndex { get; }
        public CellCoord? Destination => ChoiceIndex < 0 ? null : Candidates[ChoiceIndex];
        public uint? ExpectedRandomState { get; }
        public uint? FinalRandomState { get; }

        public CombatTerrainShatterLandingEvent(CombatTerrainShatterEvent shatter, EntityId recipientId, IEnumerable<CellCoord> candidates,
            int choiceIndex, uint? expectedRandomState, uint? finalRandomState)
            : base(CombatEventKind.TerrainShatterLanding)
        {
            Shatter = shatter ?? throw new ArgumentNullException(nameof(shatter));
            Candidates = Array.AsReadOnly(candidates.ToArray());
            if (recipientId.IsEmpty || (Candidates.Count == 0 ? choiceIndex != -1 :
                choiceIndex < 0 || choiceIndex >= Candidates.Count))
                throw new ArgumentException("살아 있는 중심 점유자의 착지 후보와 선택이 필요합니다.");
            uint expected = expectedRandomState.GetValueOrDefault();
            if (Candidates.Count > 1
                ? !expectedRandomState.HasValue || EnvironmentRandomSequence.NextIndex(ref expected, Candidates.Count) != choiceIndex ||
                    expected != finalRandomState
                : expectedRandomState.HasValue || finalRandomState.HasValue)
                throw new ArgumentException("지형 분쇄 착지 난수 근거가 올바르지 않습니다.");
            ChoiceIndex = choiceIndex;
            RecipientId = recipientId;
            ExpectedRandomState = expectedRandomState;
            FinalRandomState = finalRandomState;
        }
    }

    /// <summary>분쇄의 정산 이후 중심에 만든 일반 낭떠러지다.</summary>
    public sealed class CombatTerrainShatterCliffEvent : CombatEvent
    {
        public CombatTerrainShatterEvent Shatter { get; }
        public StaticTerrainFact Expected { get; }
        public StaticTerrainFact Final { get; }

        public CombatTerrainShatterCliffEvent(CombatTerrainShatterEvent shatter, StaticTerrainFact expected, StaticTerrainFact final)
            : base(CombatEventKind.TerrainShatterCliff)
        {
            Shatter = shatter ?? throw new ArgumentNullException(nameof(shatter));
            if (final == null || !final.Active || final.Kind != StaticTerrainKind.Cliff || final.Cell != shatter.Center ||
                !final.KnownTo.SequenceEqual(new[] { Owner.Player, Owner.Enemy }) ||
                expected != null && (expected.Id != final.Id || expected.Cell != final.Cell || !expected.Active ||
                    expected.Kind is not (StaticTerrainKind.WeakGround or StaticTerrainKind.FilledCliff)))
                throw new ArgumentException("지형 분쇄가 만든 일반 낭떠러지와 기대 지형이 다릅니다.");
            Expected = expected;
            Final = final;
        }
    }
}
