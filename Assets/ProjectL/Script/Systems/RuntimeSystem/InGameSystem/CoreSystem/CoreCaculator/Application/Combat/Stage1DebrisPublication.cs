using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    public static class Stage1DebrisPublication
    {
        public static void Validate(CombatCommandTransition transition, IReadOnlyList<CellCoord> railCells)
        {
            var input = transition.Input;
            var before = input.State.Structures;
            var final = transition.FinalState.Structures;
            if (!before.Any(s => s.IsStage1Debris) && !final.Any(s => s.IsStage1Debris) &&
                !transition.Events.Any(e => e is CombatStage1StompEvent or CombatStage1DebrisRemovedEvent)) return;

            var world = new GimmickEvidenceWorld(input);
            var seen = new HashSet<CombatEvent>();
            foreach (var occurrence in transition.Events)
            {
                switch (occurrence)
                {
                    case CombatStage1StompEvent stomp:
                        var board = world.CreateInput(input.State.With(environmentProgress: transition.FinalState.EnvironmentProgress));
                        var expectedRoar = Stage1Roar.SelectForNextPlayerTurn(board);
                        var cells = Stage1Debris.Select(board, expectedRoar.Cells, railCells);
                        Require(expectedRoar.SameValues(stomp.LockedRoar) &&
                            stomp.Created.Select(s => s.Anchor).SequenceEqual(cells), "발구르기의 대상과 착지 칸");
                        foreach (var piece in stomp.Created)
                            Require(piece.SameValues(Stage1Debris.Create(piece.EntityId, piece.Anchor)) &&
                                !world.Structures.ContainsKey(piece.EntityId) && !world.Characters.ContainsKey(piece.EntityId),
                                "잔해 식별자와 초기 내구도");
                        break;
                    case CombatStage1DebrisRemovedEvent broken:
                        Require(seen.Contains(broken.Cause) && broken.Removed.Count > 0 &&
                            broken.Removed.Select(s => s.EntityId).Distinct().Count() == broken.Removed.Count,
                            "제거 사건의 순서와 잔해 목록");
                        foreach (var piece in broken.Removed)
                            Require(piece.IsStage1Debris && world.Structures.TryGetValue(piece.EntityId, out var row) &&
                                row.SameValues(piece), "제거 직전 잔해의 원본");
                        if (broken.Cause is CombatStructureEvent death)
                            Require(death.Final.IsStage1Debris && death.Final.IsDestroyed && broken.Removed.Count == 1 &&
                                broken.Removed[0].EntityId == death.Final.EntityId, "공격으로 파괴된 잔해");
                        else if (broken.Cause is CombatSoundWaveImpactEvent or CombatStage1RoarImpactEvent)
                            Require(broken.FollowsSettlement(transition.Events), "패턴 정산 직후의 잔해 제거");
                        else
                            throw new InvalidOperationException("잔해 제거의 원인 사건이 잘못되었습니다.");
                        break;
                    case CombatStructureEvent change when change.Expected.IsStage1Debris || change.Final.IsStage1Debris:
                        Require(world.Structures.TryGetValue(change.Expected.EntityId, out var current) &&
                            current.SameValues(change.Expected) && !current.IsDestroyed && change.Final.IsDestroyed &&
                            change.Final.IsStage1Debris && current.Anchor == change.Final.Anchor &&
                            current.Definition == change.Final.Definition && current.Owner == change.Final.Owner, "잔해 파괴의 원본과 최종값");
                        break;
                }
                world.Apply(occurrence);
                seen.Add(occurrence);
            }
            var expected = world.Structures.Values.Where(s => s.IsStage1Debris).ToDictionary(s => s.EntityId);
            var actual = final.Where(s => s.IsStage1Debris).ToArray();
            Require(actual.Length == expected.Count && actual.All(s => !s.IsDestroyed &&
                expected.TryGetValue(s.EntityId, out var row) && row.SameValues(s)), "잔해 사건과 최종 보드");
        }

        private static void Require(bool valid, string fact)
        {
            if (!valid) throw new InvalidOperationException("잔해 게시 근거가 일치하지 않습니다. " + fact);
        }
    }
}
