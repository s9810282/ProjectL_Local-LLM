using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results
{
    /// <summary>
    /// 필드 유닛 하나의 공격 범위 칸과 이동 칸 조회 결과다. 차례·국면과 무관한 조회라 조준 목록·AP 판정 같은 행동 답은 담지 않는다
    /// (행동 질문의 답은 <see cref="AttackRangeResult"/>·<see cref="MovementRangeResult"/>).
    /// 성공·실패는 공격 범위 기준이고, 이동 칸은 공격 가능 여부와 따로 계산해 실패 결과에도 담는다(겹친 강조·호버 이동 범위 설계 EM1·P8).
    /// </summary>
    public readonly struct UnitAttackRangeResult
    {
        public bool Succeeded { get; }
        public AttackFailureReason FailureReason { get; }
        public EntityId UnitId { get; }
        public ReadOnlyMemory<CellCoord> RangeCells { get; }
        /// <summary>그 유닛이 지금 자리에서 스스로 걸어 닿을 수 있는 칸(자기 칸 제외, Y·X 순서)이다. 스스로 움직일 수 없으면 비어 있다.</summary>
        public ReadOnlyMemory<CellCoord> MoveCells { get; }
        /// <summary>지정된 1장 음파 보스의 표시 사실이다. 기본 공격을 할 수 없어도 제공한다.</summary>
        public Stage1BossPresentation Stage1Boss { get; }
        /// <summary>공격 정의가 있을 때 제공하는 기본 공격 방식이다. 일시적 공격 불가와는 별개다.</summary>
        public UnitAttackMethodFacts AttackMethod { get; }
        /// <summary>계산 원본의 조회 리비전이다. 게시하기 전의 계산 결과는 0이다.</summary>
        public long SourceRevision { get; }

        private UnitAttackRangeResult(bool succeeded, AttackFailureReason failureReason, EntityId unitId,
            ReadOnlyMemory<CellCoord> rangeCells, ReadOnlyMemory<CellCoord> moveCells, Stage1BossPresentation stage1Boss,
            UnitAttackMethodFacts attackMethod, long sourceRevision)
        {
            Succeeded = succeeded;
            FailureReason = failureReason;
            UnitId = unitId;
            RangeCells = rangeCells;
            MoveCells = moveCells;
            Stage1Boss = stage1Boss;
            AttackMethod = attackMethod;
            SourceRevision = sourceRevision;
        }

        public static UnitAttackRangeResult Success(EntityId unitId, CellCoord[] rangeCells, CellCoord[] moveCells = null) =>
            Success(unitId, rangeCells, moveCells, null, null);

        internal static UnitAttackRangeResult Success(EntityId unitId, CellCoord[] rangeCells, CellCoord[] moveCells,
            Stage1BossPresentation stage1Boss, UnitAttackMethodFacts attackMethod)
        {
            if (rangeCells == null) throw new ArgumentNullException(nameof(rangeCells));
            return new UnitAttackRangeResult(true, AttackFailureReason.None, unitId,
                Copy(rangeCells), Copy(moveCells), stage1Boss, attackMethod, 0);
        }

        public static UnitAttackRangeResult Failure(AttackFailureReason failureReason, EntityId unitId, CellCoord[] moveCells = null) =>
            Failure(failureReason, unitId, moveCells, null, null);

        internal static UnitAttackRangeResult Failure(AttackFailureReason failureReason, EntityId unitId, CellCoord[] moveCells,
            Stage1BossPresentation stage1Boss, UnitAttackMethodFacts attackMethod)
        {
            if (failureReason == AttackFailureReason.None)
                throw new ArgumentException("실패 결과에는 실패 이유가 필요합니다.", nameof(failureReason));

            return new UnitAttackRangeResult(false, failureReason, unitId,
                Array.Empty<CellCoord>(), Copy(moveCells), stage1Boss, attackMethod, 0);
        }

        public UnitAttackRangeResult WithSourceRevision(long revision)
        {
            if (revision <= 0) throw new ArgumentOutOfRangeException(nameof(revision));
            if (!Succeeded && FailureReason == AttackFailureReason.None)
                throw new InvalidOperationException("초기화되지 않은 유닛 범위에 계산 출처를 붙일 수 없습니다.");
            return new UnitAttackRangeResult(Succeeded, FailureReason, UnitId, RangeCells, MoveCells, Stage1Boss, AttackMethod, revision);
        }

        private static CellCoord[] Copy(CellCoord[] cells) =>
            cells == null || cells.Length == 0 ? Array.Empty<CellCoord>() : (CellCoord[])cells.Clone();
    }
}
