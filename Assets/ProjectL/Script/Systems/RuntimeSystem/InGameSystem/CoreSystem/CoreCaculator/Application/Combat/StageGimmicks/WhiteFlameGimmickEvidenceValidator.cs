using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks
{
    /// <summary>게시할 접촉·상태·예고를 해당 단계 직전의 판에서 대조한다.</summary>
    public static class WhiteFlameGimmickEvidenceValidator
    {
        public static void Validate(CombatCommandTransition transition, IReadOnlyList<CharacterCombatFacts> preparedCharacters)
        {
            bool hasBoundary = transition.Events.Any(e => e is CombatWhiteFlameEvent);
            if (!hasBoundary && !WhiteFlameStatusEvidence.HasChanges(transition)) return;
            var input = transition.Input;
            var initial = input.State.Gimmicks.Entries.OfType<WhiteFlameGimmickState>().SingleOrDefault();
            var definitions = input.Battle?.GimmickDefinitions;
            Require(initial != null && definitions != null && initial.Id.Value <= definitions.Count &&
                definitions[initial.Id.Value - 1] is WhiteFlameGimmickSpec, "등록된 정의와 상태");
            var world = new GimmickEvidenceWorld(input);
            var random = new EnvironmentRandomTrace(input.State.EnvironmentProgress.RandomState);
            var state = input.State;
            var affected = new HashSet<EntityId>();
            CombatTurnEvent ended = null;
            CombatWhiteFlameEvent last = null;
            bool terminal = false;
            var statuses = new WhiteFlameStatusEvidence(transition, affected);
            int verifiedThrough = -1;
            for (int index = 0; index < transition.Events.Count; index++)
            {
                var occurrence = transition.Events[index];
                if (occurrence is CombatTurnEvent turn)
                {
                    state = state.With(turn: turn.Final, phase: turn.Final.ControllerPhase == CombatControllerPhase.Player
                        ? CombatFlowPhase.PlayerInput : CombatFlowPhase.Automatic);
                    if (turn.Kind is CombatEventKind.PlayerTurnEnded or CombatEventKind.EnemyPhaseEnded) ended = turn;
                }
                if (occurrence is CombatTailBossPatternStateEvent pattern)
                    state = state.With(tailBossPattern: pattern.Final);
                if (occurrence.Kind == CombatEventKind.StageEnded) terminal = true;
                if (occurrence is CombatWhiteFlameEvent change)
                {
                    var boundary = change.Boundary;
                    Require(!terminal && ended != null && change.Expected.Id == initial.Id &&
                        boundary.EndedSide == (ended.Kind == CombatEventKind.PlayerTurnEnded ? Owner.Player : Owner.Enemy) &&
                        boundary.CompletedControllerTurnCount == ended.Final.CompletedControllerTurnCount &&
                        boundary.CompletedControllerTurnCount == initial.NextBoundaryCount, "실제 종료 경계");
                    bool resolving = boundary.Phase == StageGimmickBoundaryPhase.EndOccupancy;
                    Require(resolving ? last == null : last?.Boundary.Phase == StageGimmickBoundaryPhase.EndOccupancy,
                        "점유 정산 뒤 다음 방향 예고");
                    uint seed = change.ExpectedRandomState.Value;
                    Require(random.Matches(seed), "직전 난수");
                    var current = world.CreateInput(state);
                    WhiteFlameGimmickState expected;
                    if (resolving)
                    {
                        var effects = new List<CombatEvent>();
                        var contacts = new List<WhiteFlameContact>();
                        expected = WhiteFlameGimmickRule.Resolve(current, change.Expected,
                            current.Characters.ToDictionary(c => c.EntityId), effects, contacts);
                        Require(contacts.SequenceEqual(change.Contacts), "획득 및 경로 접촉의 순서와 대상");
                        for (int i = 0; i < effects.Count; i++)
                        {
                            int following = index + 1 + i;
                            var effect = (CombatTraitStateEvent)effects[i];
                            Require(following < transition.Events.Count && transition.Events[following] is CombatTraitStateEvent actual &&
                                effect.Final.EntityId == actual.Final.EntityId &&
                                effect.Expected.StatusEffects.SameValues(actual.Expected.StatusEffects) &&
                                effect.Final.StatusEffects.SameValues(actual.Final.StatusEffects), "접촉 직후의 상태 부여");
                        }
                        verifiedThrough = index + effects.Count;
                        foreach (var contact in contacts) affected.Add(contact.RecipientId);
                    }
                    else
                    {
                        expected = WhiteFlameMovement.PrepareWarnings(current, change.Expected, ref seed);
                    }
                    Require(expected.SameValues(change.Final) && change.FinalRandomState == seed, "예고·이동·색·최종 난수");
                    last = change;
                }
                statuses.Observe(occurrence, world, index <= verifiedThrough, last?.Boundary.Phase);
                world.Apply(occurrence);
                random.Observe(occurrence);
            }
            if (last != null)
            {
                Require(transition.Outcome.IsStageEnded || last.Boundary.Phase == StageGimmickBoundaryPhase.Warning, "다음 예고 누락");
                Require(random.EndsWith(last, transition.FinalState.EnvironmentProgress.RandomState), "게시 난수");
            }
            foreach (var change in transition.Characters.Characters)
                if (WhiteFlameStatusEvidence.Changed(change.Expected, change.Final)) affected.Add(change.Final.EntityId);
            foreach (var created in transition.Characters.Created)
                if (WhiteFlameStatusEvidence.HasFlameEffect(created)) affected.Add(created.EntityId);
            foreach (var id in affected)
            {
                var installed = preparedCharacters.Single(c => c.EntityId == id);
                Require(world.Characters.ContainsKey(id), "상태 수신자 생성 근거");
                var observed = world.Characters[id].StatusEffects;
                Require(SameEffect<WhiteFlameStatus>(observed, installed.StatusEffects) &&
                    SameEffect<FireStatus>(observed, installed.StatusEffects), "접촉 이후 게시된 상태");
            }
        }

        private static bool SameEffect<T>(StatusEffectSet left, StatusEffectSet right) where T : AppliedStatus
        {
            var a = left.Entries.OfType<T>().SingleOrDefault();
            var b = right.Entries.OfType<T>().SingleOrDefault();
            return a == null ? b == null : a.SameValues(b);
        }

        private static void Require(bool valid, string fact)
        {
            if (!valid) throw new InvalidOperationException("백색 불꽃 게시 근거가 잘못되었습니다. " + fact);
        }
    }
}
