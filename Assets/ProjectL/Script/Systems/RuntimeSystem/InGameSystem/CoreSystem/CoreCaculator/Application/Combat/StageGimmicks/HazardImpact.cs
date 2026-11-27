using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks
{
    /// <summary>기믹 예보 사실이 점유 유닛에 주는 영향을 계산한다.</summary>
    internal interface IHazardImpact
    {
        /// <summary>적중 검증에서 비교할 불변 계산 인자다. 상태 없는 규칙은 null이다.</summary>
        object VerificationParameters { get; }

        /// <summary>위치를 모르는 유닛에게도 같은 기믹·경계·지점마다 한 번씩 고려하는지 나타낸다.</summary>
        bool AppliesWhenPositionUnknown { get; }

        /// <summary>예보 입력과 대상 유닛의 사실을 읽어 영향을 반환한다.</summary>
        HazardImpactOutcome Evaluate(in HazardImpactContext context, CharacterCombatFacts actor);
    }

    /// <summary>
    /// 적용되면 <see cref="HazardImpactOutcome.Relocation"/>을 돌려주는 영향이다(토네이도 날림). 예보는 이 표지로 날림 사실을 미리 색인한다
    /// (토네이도 착지 예보 설계 TL8의 값싼 문). 적용 여부는 여전히 <see cref="IHazardImpact.Evaluate"/>가 정한다.
    /// </summary>
    internal interface IRelocatingHazardImpact : IHazardImpact
    {
    }

    /// <summary>영향 계산에 사용하는 예보 입력과 종료 경계의 진영이다.</summary>
    internal readonly struct HazardImpactContext
    {
        /// <summary>예보가 보관한 전투 입력이다.</summary>
        internal CombatCommandInput Input { get; }

        /// <summary>이 사실의 경계에서 턴을 마치는 진영이다.</summary>
        internal Owner EndedSide { get; }

        internal HazardImpactContext(CombatCommandInput input, Owner endedSide)
        {
            Input = input ?? throw new ArgumentNullException(nameof(input));
            EndedSide = endedSide;
        }
    }

    /// <summary>영향이 생명력에 적용하는 손실의 종류다.</summary>
    internal enum HazardHealthLossKind
    {
        /// <summary>생명력 손실 처리를 하지 않는다.</summary>
        None = 0,
        /// <summary>남은 생명력을 모두 잃는다.</summary>
        Remaining = 1,
        /// <summary>지정한 양만큼 생명력을 잃는다.</summary>
        Amount = 2
    }

    /// <summary>손실 방식과 수치를 전달한다. 수치 0도 손실 처리를 거칠 수 있다.</summary>
    internal readonly struct HazardHealthLoss
    {
        /// <summary>손실을 적용하는 방식이다.</summary>
        internal HazardHealthLossKind Kind { get; }

        /// <summary>수치 손실일 때 적용할 0 이상의 값이다.</summary>
        internal int Amount { get; }

        private HazardHealthLoss(HazardHealthLossKind kind, int amount)
        {
            Kind = kind;
            Amount = amount;
        }

        /// <summary>손실 처리를 건너뛴다.</summary>
        internal static HazardHealthLoss None => default;

        /// <summary>확정 손실을 제외하고 남은 생명력을 모두 잃는다.</summary>
        internal static HazardHealthLoss Remaining => new HazardHealthLoss(HazardHealthLossKind.Remaining, 0);

        /// <summary>0을 포함하는 수치 손실이다.</summary>
        internal static HazardHealthLoss Of(int amount) => amount >= 0
            ? new HazardHealthLoss(HazardHealthLossKind.Amount, amount) : throw new ArgumentOutOfRangeException(nameof(amount));
    }

    /// <summary>유닛 한 개체에 적용할 예보 사실의 영향이다.</summary>
    internal readonly struct HazardImpactOutcome
    {
        /// <summary>이 유닛의 근거와 불확실성에 이 사실을 포함할지 나타낸다.</summary>
        internal bool Applies { get; }

        /// <summary>이 영향을 받은 뒤 유닛의 위치를 알 수 없는지 나타낸다.</summary>
        internal bool Displaces { get; }

        /// <summary>
        /// 이 영향을 받은 유닛이 런타임 착지 규칙의 칸 중 하나로 옮겨진다(토네이도 날림). 손실은 없고 <see cref="Displaces"/>와 함께 쓰지 않는다.
        /// 예보는 착지 칸마다 같은 평가를 이어서 결과를 합친다(토네이도 착지 예보 설계 TL2).
        /// </summary>
        internal bool Relocates { get; }

        /// <summary>유닛에 적용할 생명력 손실이다.</summary>
        internal HazardHealthLoss Loss { get; }

        /// <summary>공통 평가 조건을 충족하면 손실을 확정할 수 있는지 나타낸다.</summary>
        internal bool LossCanBeKnown { get; }

        /// <summary>피격 후 살아남으면 적용할 속박의 출처와 수명이다.</summary>
        internal ActionRestrictionStatus SurvivorBind { get; }
        internal bool PermitsReconstruction { get; }

        private HazardImpactOutcome(bool applies, bool displaces, HazardHealthLoss loss, bool known,
            ActionRestrictionStatus bind = null, bool permitsReconstruction = false, bool relocates = false)
        {
            Applies = applies;
            Displaces = displaces;
            Relocates = relocates;
            Loss = loss;
            LossCanBeKnown = known;
            SurvivorBind = bind;
            PermitsReconstruction = permitsReconstruction;
        }

        /// <summary>이 유닛에는 사실이 적용되지 않는다.</summary>
        internal static HazardImpactOutcome Ignored => default;

        /// <summary>사실의 근거와 불확실성만 반영한다.</summary>
        internal static HazardImpactOutcome Observed => new HazardImpactOutcome(true, false, HazardHealthLoss.None, false);

        /// <summary>영향을 받은 유닛의 위치가 불확실해진다.</summary>
        internal static HazardImpactOutcome Displacement => new HazardImpactOutcome(true, true, HazardHealthLoss.None, false);

        /// <summary>영향을 받은 유닛이 런타임 착지 규칙의 칸 중 하나로 옮겨진다. 손실은 없다.</summary>
        internal static HazardImpactOutcome Relocation => new HazardImpactOutcome(true, false, HazardHealthLoss.None, false, relocates: true);

        /// <summary>손실과 생존 시 속박에 미치는 영향을 반환한다.</summary>
        internal static HazardImpactOutcome Damage(HazardHealthLoss loss, bool lossCanBeKnown,
            ActionRestrictionStatus survivorBind = null, bool displaces = false, bool permitsReconstruction = false) =>
            loss.Kind == HazardHealthLossKind.None ? throw new ArgumentException(nameof(loss))
                : new HazardImpactOutcome(true, displaces, loss, lossCanBeKnown, survivorBind, permitsReconstruction);
    }

    /// <summary>기믹 예보가 제공하는 공격 지정 제약이다.</summary>
    internal abstract class HazardDesignation
    {
        /// <summary>해당 경계부터 지정 가능 여부를 확정할 수 없음을 표시한다.</summary>
        internal static HazardDesignation Unknown { get; } = new UnknownDesignation();

        /// <summary>주어진 공격자 칸에서 주 대상 칸을 지정할 수 있는지 판정한다.</summary>
        internal abstract bool CanDesignate(CellCoord attacker, CellCoord primary);

        private sealed class UnknownDesignation : HazardDesignation
        {
            internal override bool CanDesignate(CellCoord attacker, CellCoord primary) =>
                throw new InvalidOperationException("알 수 없는 지정 제약은 판정하지 않습니다.");
        }
    }
}
