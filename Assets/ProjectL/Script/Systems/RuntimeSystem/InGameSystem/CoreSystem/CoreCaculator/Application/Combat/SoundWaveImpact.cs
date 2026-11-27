using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Movement;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    internal static class SoundWaveImpact
    {
        internal static CombatCommandTransition Resolve(CombatCommandInput input, IReadOnlyList<IMovementTileRule> rules)
        {
            var reservation = input.State.SoundWave;
            var targets = Capture(input, reservation, out var intercepted, out var reach);
            // 시작 줄·멈춘 칸은 표시용 사실이다. 대상을 고른 바로 그 닿는 범위라 판정과 어긋나지 않는다.
            var impact = new CombatSoundWaveImpactEvent(reservation, reach.StopCells, reach.StartRow);
            var boss = input.Characters.Single(c => c.EntityId == impact.Reservation.BossId);
            var spec = Definition(input.RequiredProfile(boss));
            var projection = MovementProjection.ForArrival(input, input.Characters.ToDictionary(c => c.EntityId),
                new List<CombatEvent> { impact }, state: input.State.With(soundWave: SoundWaveReservation.Empty), rules: rules);
            var damage = new BossPatternDamage(projection, boss.EntityId);
            var hits = new List<(EntityId Recipient, CombatDamageOrigin Origin)>();
            foreach (var target in targets)
            {
                var victim = projection.Character(target.Id);
                if (victim.Health.IsDead) continue;
                damage.Apply(victim, boss.Anchor.Value, target.Contact, spec.Damage, impact, out var origin);
                hits.Add((target.Id, origin));
                damage.Reflect(victim);
                projection.ResolveDeathBoundary();
                if (projection.Terminal) break;
            }

            foreach (var _ in projection.ResolveDeathEffects()) { }
            // 포착한 엄폐는 유지하되, 이동 경로는 앞선 사망과 이동이 반영된 점유로 검사한다.
            foreach (var id in PushOrder(targets, projection.Damage.Characters))
            {
                if (projection.Terminal) break;
                var victim = projection.Character(id);
                if (!victim.Health.IsDead && victim.Area == CharacterRuntimeArea.Field)
                    BossPatternDisplacement.PushDown(projection, victim, spec.DistanceCells,
                        new CombatMovementCause(CombatMovementAgency.Forced, TraitKey.SoundWave), rules);
            }
            projection.Events.Add(new CombatSoundWaveSettledEvent(input, impact, projection.Events.Skip(1), hits));
            return Stage1Debris.Remove(projection.Complete(), impact, intercepted);
        }

        internal static SoundWaveTraitSpec Definition(CombatAttackProfile profile) =>
            profile.Definition.Traits.ToArray().OfType<SoundWaveTraitSpec>().Single();

        private static EntityId[] PushOrder((EntityId Id, CellCoord Contact, bool Holds)[] targets,
            IReadOnlyDictionary<EntityId, CharacterCombatFacts> characters) =>
            targets.Where(t => !t.Holds).Select(t => characters[t.Id])
                .Where(c => !c.Health.IsDead && c.Area == CharacterRuntimeArea.Field)
                .OrderBy(c => c.Anchor.Value.Y).ThenBy(c => c.EntityId).Select(c => c.EntityId).ToArray();

        // 경고 열을 시작 줄(보스 맨 아랫줄 바로 아래)부터 아래로 훑는다. 같은 개체가 여러 칸에 걸쳐도 한 번만 맞는다.
        // 닿는 범위(시작 줄·열마다 멈춘 칸)와 막은 잔해는 예고·예보와 같은 입구 하나(Stage1PatternShadow.WaveReach)가 정하고,
        // 대상은 그 범위 안 칸(Reaches)에서만 모은다(음파 예고 끊기 설계 WB1·WB8, 묶음 끝 검토 L1 — 열마다 훑는 짜임도 하나).
        private static (EntityId Id, CellCoord Contact, bool Holds)[] Capture(CombatCommandInput input, SoundWaveReservation reservation,
            out List<EntityId> intercepted, out Stage1PatternReach reach)
        {
            var occupied = input.Characters.Where(c => c.EntityId != reservation.BossId &&
                c.Area == CharacterRuntimeArea.Field && !c.Health.IsDead)
                .SelectMany(c => c.OccupiedCells.Select(cell => (cell, unit: c))).ToDictionary(p => p.cell, p => p.unit);
            var targets = new Dictionary<EntityId, (EntityId Id, CellCoord Contact, bool Holds)>();
            intercepted = new List<EntityId>();
            reach = Stage1PatternShadow.WaveReach(input.State, input.EnvironmentBindings, input.Characters, reservation, intercepted);
            int startRow = reach.StartRow ?? -1;
            foreach (int column in reservation.Columns)
            {
                bool behindHeavy = false;
                for (int y = startRow; y >= 0; y--)
                {
                    var cell = new CellCoord(column, y);
                    if (!reach.Reaches(cell)) break;
                    if (!occupied.TryGetValue(cell, out var unit)) continue;
                    bool heavy = unit.Stats.Category.Key == CategoryKey.Heavy;
                    bool holds = heavy || behindHeavy && unit.Owner == Owner.Player;
                    if (!targets.TryGetValue(unit.EntityId, out var previous))
                        targets.Add(unit.EntityId, (unit.EntityId, cell, holds));
                    else if (holds)
                        targets[unit.EntityId] = (unit.EntityId, previous.Contact, true);
                    behindHeavy |= heavy;
                }
            }
            return targets.Values.OrderBy(t => t.Contact.Y).ThenBy(t => t.Id).ToArray();
        }

        internal static void ValidateEvidence(CombatCommandTransition transition, CombatSoundWaveImpactEvent impact)
        {
            var input = transition.Input;
            var boss = input.Characters.Single(c => c.EntityId == impact.Reservation.BossId);
            var spec = Definition(input.RequiredProfile(boss));
            var targets = Capture(input, impact.Reservation, out var intercepted, out var reach);
            if (!impact.Reach.SameValues(reach))
                throw new InvalidOperationException("음파 충격의 시작 줄·멈춘 칸이 충격 시점의 보스·벽·잔해와 맞지 않습니다.");
            Stage1Debris.ValidateRemoved(transition, impact, intercepted);
            var settled = transition.Events.OfType<CombatSoundWaveSettledEvent>().Single();
            if (!settled.MatchesInput(input) || !ReferenceEquals(settled.Impact, impact) || transition.Events.Count < settled.Effects.Count + 2 ||
                !ReferenceEquals(transition.Events[0], impact) ||
                !ReferenceEquals(transition.Events[settled.Effects.Count + 1], settled) ||
                !transition.Events.Skip(1).Take(settled.Effects.Count).SequenceEqual(settled.Effects))
                throw new InvalidOperationException("음파의 충격과 정산 사이에 실행한 사건이 누락되거나 바뀌었습니다.");

            // 보스 반사사 또는 메인 사망으로 끝났을 때만 남은 대상의 피격을 생략할 수 있다.
            bool interrupted = settled.Effects.OfType<CombatCharacterEvent>().Any(e =>
                e.Kind == CombatEventKind.Died && (e.Final.EntityId == boss.EntityId || e.Final.OwnedId == input.MainId));
            if ((!interrupted && settled.Hits.Count != targets.Length) ||
                !settled.Hits.Select(h => h.Recipient).SequenceEqual(targets.Take(settled.Hits.Count).Select(t => t.Id)) ||
                settled.Hits.Any(h => h.Origin.CreditedCharacterId != boss.EntityId || h.Origin.PhysicalCell != boss.Anchor))
                throw new InvalidOperationException("음파 충격 시점의 피격 대상이나 가해자가 맞지 않습니다.");
            CombatDamageApplication.ValidateHitAttempts(transition, impact,
                settled.Hits.Select(h => (h.Recipient, h.Origin, spec.Damage)));
            ValidatePlacements(transition, settled, targets, spec.DistanceCells);
        }

        private static void ValidatePlacements(CombatCommandTransition transition, CombatSoundWaveSettledEvent settled,
            (EntityId Id, CellCoord Contact, bool Holds)[] targets, int distance)
        {
            var input = transition.Input;
            var world = new GimmickEvidenceWorld(input);
            int lastIndex = -1, steps = 0;
            bool closed = false;
            EntityId[] order = null;
            foreach (var occurrence in transition.Events)
            {
                if (ReferenceEquals(occurrence, settled)) closed = true;
                if (occurrence is CombatStructureEvent structure && structure.MovementCause?.TraitKey == TraitKey.SoundWave)
                    throw new InvalidOperationException("음파는 구조물을 밀 수 없습니다.");
                if (occurrence is CombatCharacterEvent move && move.MovementCause?.TraitKey == TraitKey.SoundWave)
                {
                    order ??= PushOrder(targets, world.Characters);
                    int index = Array.IndexOf(order, move.Final.EntityId);
                    var target = world.Characters[move.Final.EntityId];
                    steps = index == lastIndex ? steps + 1 : 1;
                    if (closed || index < 0 || index < lastIndex || steps > distance ||
                        move.Kind != CombatEventKind.Moved || move.MovementCause.Agency != CombatMovementAgency.Forced ||
                        target.Health.IsDead || target.Area != CharacterRuntimeArea.Field || target.Anchor != move.Expected.Anchor ||
                        move.Final.Anchor != target.Anchor + CellCoord.Down || KnockbackImmunityCheck.IsImmune(input, target, out _) ||
                        !AttackForcedMovement.CanEnterUnit(input, world.Environment, world.Bindings, world.Characters.Values,
                            world.Structures.Values, target.EntityId, target.Anchor.Value, move.Final.Anchor.Value))
                        throw new InvalidOperationException("음파로 이동할 대상, 순서, 거리 또는 도착 칸이 맞지 않습니다.");
                    lastIndex = index;
                }
                world.Apply(occurrence);
            }
            // 뒤이은 턴 종료 기믹까지 반영한 실제 위치를 게시할 캐릭터 변경과 대조한다.
            var final = CombatCommandComposition.Project(transition).Characters.ToDictionary(c => c.EntityId);
            foreach (var target in targets)
            {
                var actual = world.Characters[target.Id];
                var published = final[target.Id];
                if (actual.Area != published.Area || actual.Anchor != published.Anchor || actual.Rotation != published.Rotation ||
                    !actual.OccupiedCells.SequenceEqual(published.OccupiedCells))
                    throw new InvalidOperationException("음파와 후속 정산을 거친 위치가 게시 배치와 다릅니다.");
            }
        }
    }
}
