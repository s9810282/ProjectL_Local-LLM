using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;

namespace ProjectL.Tests.Core
{
    /// <summary>
    /// 이동 뒤 공격 미리보기(고스트 공격 설계 GA1)가 "실제로 이동을 계산해 투영한 뒤 공격을 미리 본 것"과 같은지 확인한다.
    /// 숨은 환경이 없는 입력이라 공개 투영과 실제 투영이 같아야 한다.
    /// </summary>
    public sealed class CombatMoveAttackPreviewTests
    {
        private static readonly IMovementTileRule[] Rules = Array.Empty<IMovementTileRule>();
        private static readonly CellCoord Origin = new(1, 3);
        private static readonly CellCoord Ghost = new(3, 3);
        private static readonly CellCoord Enemy = new(4, 3);

        [Test]
        public void Range_MatchesRangeOnActuallyMovedWorld_AndDiffersFromOrigin()
        {
            var route = Route();
            var preview = CombatMoveAttackPreview.Range(1, route, Rules);

            Assert.That(preview.IsAfterMoveAttack, Is.True);
            Assert.That(preview.Move.Value.CanMove, Is.True);
            Assert.That(preview.Move.Value.PathMovement.FinalStop, Is.EqualTo(Ghost));
            Assert.That(preview.Attack.HasValue, Is.False);
            Assert.That(preview.MovementContext, Is.Not.Null);

            var expected = CombatCommandCalculator.GetAttackRange(MovedWorld(route)
                .WithIntent(CombatCommandKind.Attack, default, default, null, null, sweepSide: null));
            var ghost = preview.Range.Value;
            Assert.That(ghost.Succeeded, Is.EqualTo(expected.Succeeded));
            Assert.That(ghost.FailureReason, Is.EqualTo(expected.FailureReason));
            CollectionAssert.AreEquivalent(expected.RangeCells.ToArray(), ghost.RangeCells.ToArray());
            CollectionAssert.AreEquivalent(expected.BasicAttackCells.ToArray(), ghost.BasicAttackCells.ToArray());
            CollectionAssert.AreEquivalent(expected.AttackAims.ToArray(), ghost.AttackAims.ToArray());

            var origin = CombatCommandCalculator.GetAttackRange(CombatCommandTestData.Input(empty: true));
            Assert.That(ghost.RangeCells.ToArray().ToHashSet().SetEquals(origin.RangeCells.ToArray()), Is.False,
                "고스트 자리 범위가 출발 자리 범위와 같다면 투영 위치를 쓰지 않은 것이다.");
        }

        [Test]
        public void Attack_MatchesAttackPreviewOnActuallyMovedWorld()
        {
            var aim = AttackAim.ForCell(Enemy);
            var route = Route(withEnemies: true).WithIntent(CombatCommandKind.Move, aim, Ghost, new MovementPath(Path), null);
            var preview = CombatMoveAttackPreview.Attack(1, route, Rules);

            Assert.That(preview.IsAfterMoveAttack, Is.True);
            Assert.That(preview.Range.HasValue, Is.False);
            var expected = CombatCommandCalculator.Preview(MovedWorld(route)
                .WithIntent(CombatCommandKind.Attack, aim, default, null, null, sweepSide: null), Rules);
            var ghost = preview.Attack.Value;
            Assert.That(ghost.CanAttack, Is.True, ghost.FailureReason.ToString());
            Assert.That(ghost.CanAttack, Is.EqualTo(expected.CanAttack));
            Assert.That(ghost.PrimaryTargetId, Is.EqualTo(expected.PrimaryTargetId));
            CollectionAssert.AreEquivalent(expected.AffectedCells.ToArray(), ghost.AffectedCells.ToArray());
            CollectionAssert.AreEquivalent(
                expected.Targets.ToArray().Select(t => (t.TargetId, t.TargetHealthAfter)),
                ghost.Targets.ToArray().Select(t => (t.TargetId, t.TargetHealthAfter)));
            // 이동한 뒤 공격이므로 행동 정산은 Moved → Attacked다.
            Assert.That(ghost.ActionUseSettlement.BeforeActionUse, Is.EqualTo(UnitActionUse.Moved));
            Assert.That(ghost.ActionUseSettlement.FinalActionUse, Is.EqualTo(UnitActionUse.Attacked));
        }

        [Test]
        public void WallOnMap_RangeAndAttackMatchMovedWorld()
        {
            // 벽은 양측 공개여야 벽 기하가 만들어진다. 공개 투영이 공개 지형을 한쪽 공개로 바꾸면 공격 계산이 예외로 멈춘다(리뷰 지적).
            var wall = ConnectedWallGeometryTests.Wall(500, new CellCoord(6, 6));
            var aim = AttackAim.ForCell(Enemy);
            var route = WallMovementTests.WithWalls(Route(withEnemies: true), wall)
                .WithIntent(CombatCommandKind.Move, aim, Ghost, new MovementPath(Path), null);

            var range = CombatMoveAttackPreview.Range(1, route, Rules);
            var attack = CombatMoveAttackPreview.Attack(2, route, Rules);

            var moved = MovedWorld(route);
            var expectedRange = CombatCommandCalculator.GetAttackRange(
                moved.WithIntent(CombatCommandKind.Attack, default, default, null, null, sweepSide: null));
            var expectedAttack = CombatCommandCalculator.Preview(
                moved.WithIntent(CombatCommandKind.Attack, aim, default, null, null, sweepSide: null), Rules);
            Assert.That(range.Range.Value.Succeeded, Is.EqualTo(expectedRange.Succeeded));
            CollectionAssert.AreEquivalent(expectedRange.RangeCells.ToArray(), range.Range.Value.RangeCells.ToArray());
            Assert.That(attack.Attack.Value.CanAttack, Is.EqualTo(expectedAttack.CanAttack));
            CollectionAssert.AreEquivalent(
                expectedAttack.Targets.ToArray().Select(t => (t.TargetId, t.TargetHealthAfter)),
                attack.Attack.Value.Targets.ToArray().Select(t => (t.TargetId, t.TargetHealthAfter)));
        }

        [Test]
        public void MovePart_MatchesPlainMovePreview_AndInputStaysUnchanged()
        {
            var route = Route(withEnemies: true).WithIntent(CombatCommandKind.Move, AttackAim.ForCell(Enemy), Ghost,
                new MovementPath(Path), null);
            var plain = CombatMovementCalculator.Preview(route, Rules);
            var plainContext = MovementContextCalculator.Capture(route, Owner.Player, Rules);
            var range = CombatMoveAttackPreview.Range(1, route, Rules);
            var attack = CombatMoveAttackPreview.Attack(2, route, Rules);

            foreach (var preview in new[] { range, attack })
            {
                Assert.That(preview.Move.Value.CanMove, Is.EqualTo(plain.CanMove));
                Assert.That(preview.Move.Value.ValidStepCount, Is.EqualTo(plain.ValidStepCount));
                Assert.That(preview.Move.Value.PathMovement.FinalStop, Is.EqualTo(plain.PathMovement.FinalStop));
                Assert.That(preview.Move.Value.PathMovement.DistanceSpent, Is.EqualTo(plain.PathMovement.DistanceSpent));
                AssertSameContext(plainContext, preview.MovementContext);
            }
            var actor = route.Characters.Single(c => c.EntityId == route.ActorId);
            Assert.That(actor.Anchor, Is.EqualTo(Origin));
            Assert.That(actor.ActionUse, Is.EqualTo(UnitActionUse.Available));
        }

        [Test]
        public void AlreadyMovedActor_ReturnsMoveFailureOnly()
        {
            var source = Route(withEnemies: true);
            var moved = source.Characters.Select(c => c.EntityId == source.ActorId
                ? CombatCommandTestData.With(c, actionUse: UnitActionUse.Moved) : c).ToArray();
            var route = MovementTestData.Route(CombatCommandTestData.With(source, characters: moved), Path);

            foreach (var preview in new[] { CombatMoveAttackPreview.Range(1, route, Rules), CombatMoveAttackPreview.Attack(2,
                route.WithIntent(CombatCommandKind.Move, AttackAim.ForCell(Enemy), Ghost, route.Path, null), Rules) })
            {
                Assert.That(preview.Move.Value.CanMove, Is.False);
                Assert.That(preview.Range.HasValue, Is.False);
                Assert.That(preview.Attack.HasValue, Is.False);
                Assert.That(preview.IsAfterMoveAttack, Is.False);
                // 이동이 실패하면 Core가 승인 문맥을 만들지 않는다(일반 이동 견적과 같다).
                Assert.That(preview.MovementContext, Is.Null);
            }
        }

        [Test]
        public void OutOfBoundsRoute_ReturnsMoveFailureOnly()
        {
            var route = MovementTestData.Route(CombatCommandTestData.Input(empty: true), Origin, new CellCoord(0, 3), new CellCoord(-1, 3));
            var preview = CombatMoveAttackPreview.Range(1, route, Rules);
            Assert.That(preview.Move.Value.CanMove, Is.False);
            Assert.That(preview.Range.HasValue, Is.False);
            Assert.That(preview.MovementContext, Is.Null);
        }

        [Test]
        public void NonMoveIntent_IsRejected()
        {
            var attackInput = CombatCommandTestData.Input();
            Assert.Throws<ArgumentException>(() => CombatMoveAttackPreview.Range(1, attackInput, Rules));
            Assert.Throws<ArgumentException>(() => CombatMoveAttackPreview.Attack(1, attackInput, Rules));
            Assert.Throws<ArgumentNullException>(() => CombatMoveAttackPreview.Range(1, null, Rules));
        }

        [Test]
        public void ResultFactories_RejectMismatchedShapes()
        {
            var route = Route();
            var context = MovementContextCalculator.Capture(route, Owner.Player, Rules);
            var failure = MovePreview.Failure(MovementFailureReason.OutOfBounds);
            var success = CombatMovementCalculator.Preview(route, Rules);
            var range = CombatCommandCalculator.GetAttackRange(CombatCommandTestData.Input(empty: true));

            Assert.Throws<ArgumentException>(() => CombatPreviewResult.ForMoveAttackRange(1, failure, context, range));
            Assert.Throws<ArgumentException>(() => CombatPreviewResult.ForMoveAttackRange(1, success, context, null));
            // 성공한 이동은 문맥이 있어야 하고, 실패한 이동은 문맥 없이도 받는다.
            Assert.Throws<ArgumentNullException>(() => CombatPreviewResult.ForMoveAttackRange(1, success, null, range));
            Assert.Throws<ArgumentNullException>(() => CombatPreviewResult.ForMoveAttack(1, success, null,
                CombatCommandCalculator.Preview(CombatCommandTestData.Input(), Rules)));
            Assert.That(CombatPreviewResult.ForMoveAttackRange(1, failure, null, null).MovementContext, Is.Null);
            Assert.Throws<ArgumentException>(() => CombatPreviewResult.ForMoveAttack(1, success, context, null));
            Assert.That(CombatPreviewResult.ForMoveAttackRange(1, failure, context, null).IsAfterMoveAttack, Is.False);
            Assert.That(CombatPreviewResult.ForMoveAttackRange(1, success, context, range).IsAfterMoveAttack, Is.True);
            // 일반 응답은 여전히 내용 하나다.
            Assert.That(CombatPreviewResult.ForMove(1, success, context).IsAfterMoveAttack, Is.False);
            Assert.That(CombatPreviewResult.ForAttackRange(1, range).IsAfterMoveAttack, Is.False);
        }

        private static readonly CellCoord[] Path = { Origin, new CellCoord(2, 3), Ghost };

        private static CombatCommandInput Route(bool withEnemies = false) =>
            MovementTestData.Route(CombatCommandTestData.Input(empty: !withEnemies), Path);

        // 같은 경로를 실제 명령으로 계산해 투영한 세계다. 숨은 환경이 없으므로 공개 투영과 같아야 한다.
        private static CombatCommandInput MovedWorld(CombatCommandInput route)
        {
            var move = route.WithIntent(CombatCommandKind.Move, default, route.TargetCell, route.Path, null, sweepSide: null);
            var result = CombatCommandCalculator.Calculate(move, Rules);
            Assert.That(result.Accepted, Is.True, result.Reason);
            return CombatCommandComposition.Project(result);
        }

        private static void AssertSameContext(MovementPreviewContext expected, MovementPreviewContext actual)
        {
            Assert.That(actual, Is.Not.Null);
            Assert.That(actual.BattleInstanceId, Is.EqualTo(expected.BattleInstanceId));
            Assert.That(actual.ActorId, Is.EqualTo(expected.ActorId));
            Assert.That(actual.Observer, Is.EqualTo(expected.Observer));
            Assert.That(actual.IntentKind, Is.EqualTo(expected.IntentKind));
            Assert.That(actual.ActionUse, Is.EqualTo(expected.ActionUse));
            Assert.That(actual.ControllerTurnSequence, Is.EqualTo(expected.ControllerTurnSequence));
            Assert.That(actual.Anchor, Is.EqualTo(expected.Anchor));
            Assert.That(actual.MoveRange, Is.EqualTo(expected.MoveRange));
            Assert.That(actual.HasExpectedFacts, Is.EqualTo(expected.HasExpectedFacts));
            CollectionAssert.AreEqual(expected.Path.Cells.ToArray(), actual.Path.Cells.ToArray());
        }
    }
}
