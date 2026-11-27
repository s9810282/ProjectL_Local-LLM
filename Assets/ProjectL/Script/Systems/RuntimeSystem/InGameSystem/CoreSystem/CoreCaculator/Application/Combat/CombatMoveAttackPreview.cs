using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    /// <summary>
    /// 이동 뒤 공격 미리보기입니다(고스트 공격 설계 GA1). 경로로 이동했다고 공개 시점으로 투영한 뒤, 그 자리에서의 공격 범위 또는
    /// 공격 예상을 계산합니다. 이동 견적·승인 문맥은 일반 이동 견적(<see cref="CombatMovementCalculator.Preview"/>·
    /// <see cref="MovementContextCalculator.Capture"/>)과 같은 계산입니다. 상태를 바꾸지 않습니다.
    /// </summary>
    public static class CombatMoveAttackPreview
    {
        /// <summary>
        /// 입력은 이동 의도·경로로 조립한 값입니다. 이동이 실패하면 이동 견적만 싣고, 성공하면 이동 뒤 자리의 공격 범위를 함께 싣습니다.
        /// </summary>
        public static CombatPreviewResult Range(int number, CombatCommandInput input, IReadOnlyList<IMovementTileRule> rules) =>
            Range(number, ProjectMove(input, rules));

        /// <summary>
        /// 입력은 이동 의도·경로에 공격 조준·쓸기 쪽을 실은 값입니다. 이동이 실패하면 이동 견적만 싣고,
        /// 성공하면 이동 뒤 자리에서 그 조준으로 공격한 공개 예상을 함께 싣습니다.
        /// </summary>
        public static CombatPreviewResult Attack(int number, CombatCommandInput input, IReadOnlyList<IMovementTileRule> rules)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            return Attack(number, ProjectMove(input, rules), input.Aim, input.SweepSide, rules);
        }

        /// <summary>
        /// 이동 부분만 계산해 둡니다. 같은 사실·행위자·경로라면 결과가 같으므로, 호출자는 이것을 보관해 조준만 바뀌는
        /// 호버마다 이동을 다시 계산하지 않을 수 있습니다(성능 — 이동 견적·문맥 계산이 공격 미리보기만큼 든다).
        /// </summary>
        public static CombatMoveProjection ProjectMove(CombatCommandInput input, IReadOnlyList<IMovementTileRule> rules)
        {
            var move = Project(input, rules, out var context, out var projected);
            return new CombatMoveProjection(move, context, projected);
        }

        /// <summary>미리 계산한 이동 위에서 공격 범위 응답을 만듭니다.</summary>
        public static CombatPreviewResult Range(int number, CombatMoveProjection move)
        {
            if (move == null) throw new ArgumentNullException(nameof(move));
            if (!move.Move.CanMove)
                return CombatPreviewResult.ForMoveAttackRange(number, move.Move, move.Context, null);
            var rangeInput = move.Projected.WithIntent(CombatCommandKind.Attack, default, default, null, null, sweepSide: null);
            return CombatPreviewResult.ForMoveAttackRange(number, move.Move, move.Context, CombatCommandCalculator.GetAttackRange(rangeInput));
        }

        /// <summary>미리 계산한 이동 위에서 그 조준·쓸기 쪽의 공격 예상 응답을 만듭니다.</summary>
        public static CombatPreviewResult Attack(int number, CombatMoveProjection move, AttackAim aim, AttackSweepSide? sweepSide,
            IReadOnlyList<IMovementTileRule> rules)
        {
            if (move == null) throw new ArgumentNullException(nameof(move));
            if (!move.Move.CanMove)
                return CombatPreviewResult.ForMoveAttack(number, move.Move, move.Context, null);
            var attackInput = move.Projected.WithIntent(CombatCommandKind.Attack, aim, default, null, null, sweepSide);
            return CombatPreviewResult.ForMoveAttack(number, move.Move, move.Context, CombatCommandCalculator.Preview(attackInput, rules));
        }

        // 이동 부분은 조준·쓸기 쪽을 지운 이동 의도로 계산합니다. 투영 입력의 행위자는 이동한 상태(행동 사용·남은 예산 포함)라
        // 그 위의 공격 자격·비용은 실제 명령과 같은 규칙으로 봅니다. 투영 환경은 플레이어에게 보이는 지형만 남기되, 양쪽에 공개된 지형은 공개 그대로입니다.
        private static MovePreview Project(CombatCommandInput input, IReadOnlyList<IMovementTileRule> rules,
            out MovementPreviewContext context, out CombatCommandInput projected)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (input.Kind != CombatCommandKind.Move || input.Path == null)
                throw new ArgumentException("이동 뒤 공격 미리보기는 이동 의도와 경로가 필요합니다.", nameof(input));
            var moveInput = input.WithIntent(CombatCommandKind.Move, default, input.TargetCell, input.Path,
                input.MovementContext, sweepSide: null);
            // 공격 계산은 벽이 양측에 공개된 원본 환경을 요구한다. 공개 지형은 공개 그대로 둔 투영을 쓴다(리뷰 지적 — 벽 있는 맵에서 예외).
            var move = CombatMovementCalculator.PreviewProjected(moveInput, rules, out projected, preservePublic: true);
            context = MovementContextCalculator.Capture(moveInput, Owner.Player, rules);
            return move;
        }
    }

    /// <summary>
    /// 이동 뒤 공격 미리보기의 이동 부분 결과입니다(공개 시점 견적·승인 문맥·이동 뒤 입력). 불변이라 같은 사실·행위자·경로의 여러 미리보기가 함께 씁니다.
    /// 이동이 실패하면 이동 뒤 입력과 (Core가 만들지 않은) 문맥은 null입니다.
    /// </summary>
    public sealed class CombatMoveProjection
    {
        public MovePreview Move { get; }
        public MovementPreviewContext Context { get; }
        internal CombatCommandInput Projected { get; }

        internal CombatMoveProjection(MovePreview move, MovementPreviewContext context, CombatCommandInput projected)
        {
            if (move.CanMove && projected == null)
                throw new ArgumentNullException(nameof(projected), "성공한 이동에는 이동 뒤 입력이 필요합니다.");
            Move = move;
            Context = context;
            Projected = projected;
        }
    }
}
