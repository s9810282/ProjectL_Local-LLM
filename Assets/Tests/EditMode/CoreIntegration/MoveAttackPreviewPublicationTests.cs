using System;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.BufferSystems.CombatView;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Tests.CoreIntegration
{
    /// <summary>
    /// 이동 뒤 공격 미리보기(고스트 공격 설계 GA1)를 운영 DB 어댑터 → 미리보기 서비스 → Buffer 게시 검사까지 지나게 하고,
    /// 그 답이 실제 이동 명령 → 공격 명령 결과와 같은지 확인한다.
    /// </summary>
    public sealed class MoveAttackPreviewPublicationTests
    {
        // 카우보이(0,1), 메인(0,0), 망치(2,0), 저격(4,0), 적 악마(0,3), 적 본부(3,5).
        private static readonly CellCoord DemonCell = new(0, 3);

        [Test]
        public void MoveAttackRange_PublishesMoveAndRange_ThatMatchRealMove()
        {
            using var battle = Create();
            var b = battle.Buffers;
            var actor = battle.Actor;
            var path = new MovementPath(new[] { actor.Anchor.Value, new CellCoord(1, 1) });
            var before = battle.CaptureGameplay();
            int sequence = b.CombatStateReadSink.LatestResultSequence;

            var ghost = Answer(battle, CombatViewPreviewData.MoveAttackRange(actor.EntityId, path));
            Assert.That(ghost.IsAfterMoveAttack, Is.True);
            Assert.That(ghost.Move.Value.CanMove, Is.True, ghost.Move.Value.FailureReason.ToString());
            Assert.That(ghost.Move.Value.PathMovement.FinalStop, Is.EqualTo(new CellCoord(1, 1)));
            Assert.That(ghost.Range.HasValue, Is.True);
            Assert.That(ghost.Attack.HasValue, Is.False);
            Assert.That(battle.CaptureGameplay(), Is.EqualTo(before));
            Assert.That(b.CombatStateReadSink.LatestResultSequence, Is.EqualTo(sequence));

            // 승인 문맥은 일반 이동 견적과 같아야 View가 같은 검사로 승인할 수 있다.
            var plain = Answer(battle, CombatViewPreviewData.Move(actor.EntityId, path));
            AssertSameContext(plain.MovementContext, ghost.MovementContext);

            // 이동 뒤 공격 답의 승인 문맥으로 실제 이동 명령이 수락된다.
            battle.Submit(CombatViewCommandData.Move(actor.EntityId, path, ghost.MovementContext));
            var moved = battle.Actor;
            Assert.That(moved.Anchor, Is.EqualTo(new CellCoord(1, 1)));
            Assert.That(moved.ActionUse, Is.EqualTo(UnitActionUse.Moved));

            var real = Answer(battle, CombatViewPreviewData.AttackRange(moved.EntityId)).Range.Value;
            var predicted = ghost.Range.Value;
            Assert.That(predicted.Succeeded, Is.EqualTo(real.Succeeded));
            Assert.That(predicted.FailureReason, Is.EqualTo(real.FailureReason));
            CollectionAssert.AreEquivalent(real.RangeCells.ToArray(), predicted.RangeCells.ToArray());
            CollectionAssert.AreEquivalent(real.AttackAims.ToArray(), predicted.AttackAims.ToArray());

            // 같은 행위자·같은 경로라도 결과 게시로 조회 판이 바뀌었으면 이동을 다시 계산한다(이동 투영 캐시 무효화).
            // 캐시를 잘못 다시 쓰면 이미 떠난 출발 칸에서 이동 가능으로 답할 것이다.
            var samePath = Answer(battle, CombatViewPreviewData.MoveAttackRange(moved.EntityId, path));
            Assert.That(samePath.Move.Value.CanMove, Is.False);
            Assert.That(samePath.Range.HasValue, Is.False);

            // 이미 이동한 유닛이 다시 물으면 이동 실패만 게시된다(Buffer 게시 검사 통과).
            var again = Answer(battle, CombatViewPreviewData.MoveAttackRange(moved.EntityId,
                new MovementPath(new[] { moved.Anchor.Value, new CellCoord(2, 1) })));
            Assert.That(again.Move.Value.CanMove, Is.False);
            Assert.That(again.Range.HasValue, Is.False);
            Assert.That(again.IsAfterMoveAttack, Is.False);
            Assert.That(again.MovementContext, Is.Null);
        }

        [Test]
        public void MoveAttack_PredictsHealthOfRealMoveThenAttack()
        {
            using var battle = Create();
            var b = battle.Buffers;
            var actor = battle.Actor;
            var demon = battle.Character(EntityKey.Unit_Demon);
            Assert.That(demon.Anchor, Is.EqualTo(DemonCell));
            var path = new MovementPath(new[] { actor.Anchor.Value, new CellCoord(0, 2) });
            var aim = AttackAim.ForCell(DemonCell);
            var before = battle.CaptureGameplay();

            // 범위를 먼저 물어 이동 투영을 캐시에 넣고, 같은 경로의 공격 예상은 그 캐시 위에서 계산되게 한다.
            var ghostRange = Answer(battle, CombatViewPreviewData.MoveAttackRange(actor.EntityId, path));
            Assert.That(ghostRange.Range.Value.Succeeded, Is.True, ghostRange.Range.Value.FailureReason.ToString());
            var ghost = Answer(battle, CombatViewPreviewData.MoveAttack(actor.EntityId, path, aim));
            Assert.That(ghost.MovementContext, Is.SameAs(ghostRange.MovementContext), "같은 경로면 이동 부분을 다시 계산하지 않는다.");
            Assert.That(ghost.IsAfterMoveAttack, Is.True);
            Assert.That(ghost.Range.HasValue, Is.False);
            var predicted = ghost.Attack.Value;
            Assert.That(predicted.CanAttack, Is.True, predicted.FailureReason.ToString());
            int expectedHealth = predicted.Targets.ToArray().Single(t => t.TargetId == demon.EntityId).TargetHealthAfter;
            Assert.That(battle.CaptureGameplay(), Is.EqualTo(before));

            battle.Submit(CombatViewCommandData.Move(actor.EntityId, path, ghost.MovementContext));
            var moved = battle.Actor;
            Assert.That(moved.Anchor, Is.EqualTo(new CellCoord(0, 2)));
            var real = Answer(battle, CombatViewPreviewData.Attack(moved.EntityId, aim)).Attack.Value;
            Assert.That(real.CanAttack, Is.True);
            Assert.That(real.Targets.ToArray().Single(t => t.TargetId == demon.EntityId).TargetHealthAfter,
                Is.EqualTo(expectedHealth));

            battle.Submit(battle.Attack(moved, DemonCell));
            Assert.That(battle.Actor.ActionUse, Is.EqualTo(UnitActionUse.Attacked));
            var hit = b.CharacterReadSink.Characters.Single(c => c.EntityId == demon.EntityId).ToFacts();
            Assert.That(hit.Health.CurrentHealth, Is.EqualTo(expectedHealth));
        }

        [Test]
        public void OutOfBoundsRoute_PublishesMoveFailureOnly()
        {
            using var battle = Create();
            var actor = battle.Actor;
            var path = new MovementPath(new[] { actor.Anchor.Value, new CellCoord(-1, 1) });
            var range = Answer(battle, CombatViewPreviewData.MoveAttackRange(actor.EntityId, path));
            var attack = Answer(battle, CombatViewPreviewData.MoveAttack(actor.EntityId, path, AttackAim.ForCell(DemonCell)));
            foreach (var answer in new[] { range, attack })
            {
                Assert.That(answer.Move.Value.CanMove, Is.False);
                Assert.That(answer.Range.HasValue || answer.Attack.HasValue, Is.False);
                // 이동이 실패하면 승인 문맥은 없다(일반 이동 견적과 같다).
                Assert.That(answer.MovementContext, Is.Null);
            }
        }

        /// <summary>
        /// 호버마다 부를 이동 뒤 공격 미리보기 비용을 일반 이동·공격 미리보기와 견준다(판정 없음, 수치는 로그). 이름으로 골라 돌린다.
        /// </summary>
        [Test, Explicit("성능 측정"), Category("Benchmark")]
        public void Benchmark_MoveAttackPreviewCost()
        {
            using var battle = Create();
            var actor = battle.Actor;
            var path = new MovementPath(new[] { actor.Anchor.Value, new CellCoord(0, 2) });
            var aim = AttackAim.ForCell(DemonCell);
            const int warmup = 20;
            const int count = 300;
            string Measure(string name, Func<CombatViewPreviewData> request)
            {
                for (int i = 0; i < warmup; i++) Answer(battle, request());
                GC.Collect();
                long bytes = GC.GetAllocatedBytesForCurrentThread();
                var watch = Stopwatch.StartNew();
                for (int i = 0; i < count; i++) Answer(battle, request());
                watch.Stop();
                long allocated = GC.GetAllocatedBytesForCurrentThread() - bytes;
                return $"{name}: {watch.Elapsed.TotalMilliseconds / count:F3} ms, {allocated / count / 1024.0:F1} KB per preview";
            }
            string report = string.Join("\n", new[]
            {
                Measure("Move", () => CombatViewPreviewData.Move(actor.EntityId, path)),
                Measure("Attack(origin)", () => CombatViewPreviewData.Attack(actor.EntityId, aim)),
                Measure("AttackRange(origin)", () => CombatViewPreviewData.AttackRange(actor.EntityId)),
                Measure("MoveAttack", () => CombatViewPreviewData.MoveAttack(actor.EntityId, path, aim)),
                Measure("MoveAttackRange", () => CombatViewPreviewData.MoveAttackRange(actor.EntityId, path)),
            });
            UnityEngine.Debug.Log("[MoveAttackBenchmark]\n" + report);
            TestContext.WriteLine(report);
        }

        private static ConfiguredMovementBattle Create() => new(ConfiguredMovementBattle.Config,
            new ConfiguredMovementBattle.EncounterSource(DemonCell));

        private static CombatPreviewResult Answer(ConfiguredMovementBattle battle, CombatViewPreviewData request)
        {
            battle.Buffers.CombatViewWriteSink.SetPreview(request);
            Assert.That(battle.Core.CombatPreview.ProcessLatestPreview(), Is.True);
            Assert.That(battle.Buffers.CombatStateReadSink.TryGetLatestPreview(out var preview), Is.True);
            return preview;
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
            Assert.That(actual.HasExpectedFacts, Is.EqualTo(expected.HasExpectedFacts));
            CollectionAssert.AreEqual(expected.Path.Cells.ToArray(), actual.Path.Cells.ToArray());
        }
    }
}
