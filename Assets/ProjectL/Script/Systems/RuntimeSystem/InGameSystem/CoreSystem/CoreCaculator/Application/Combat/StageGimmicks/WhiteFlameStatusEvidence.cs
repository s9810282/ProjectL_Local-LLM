using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.CombatEffects.Rules;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks
{
    /// <summary>검증한 점유 정산 외에서 생긴 백염 상태 변화는 실제 도착·수명·정리·되돌림 근거를 요구한다.</summary>
    internal sealed class WhiteFlameStatusEvidence
    {
        private readonly CombatCommandTransition _transition;
        private readonly HashSet<EntityId> _affected;
        private readonly HashSet<EntityId> _arrived = new();
        private readonly HashSet<EntityId> _consumedFire = new();
        private Owner? _started;
        private Owner? _ended;

        internal WhiteFlameStatusEvidence(CombatCommandTransition transition, HashSet<EntityId> affected)
        {
            _transition = transition;
            _affected = affected;
        }

        internal static bool HasChanges(CombatCommandTransition transition) =>
            transition.Characters.Characters.Any(c => Changed(c.Expected, c.Final)) ||
            transition.Characters.Created.Any(HasFlameEffect) || transition.Events.Any(e => e switch
            {
                CombatTraitStateEvent t => Changed(t.Expected, t.Final),
                CombatCharacterEvent c => Changed(c.Expected, c.Final),
                _ => false
            });

        internal static bool HasFlameEffect(CharacterCombatFacts character) =>
            Effect<WhiteFlameStatus>(character) != null || WhiteFire(character) != null;

        internal static bool Changed(CharacterCombatFacts before, CharacterCombatFacts after) =>
            !ReferenceEquals(before.StatusEffects, after.StatusEffects) &&
            (!Same(Effect<WhiteFlameStatus>(before), Effect<WhiteFlameStatus>(after)) || !Same(WhiteFire(before), WhiteFire(after)));

        internal void Observe(CombatEvent occurrence, GimmickEvidenceWorld world, bool verifiedContact, StageGimmickBoundaryPhase? phase)
        {
            CharacterCombatFacts after;
            switch (occurrence)
            {
                case CombatTurnEvent turn:
                    _arrived.Clear();
                    _consumedFire.Clear();
                    _started = turn.Kind == CombatEventKind.ControllerTurnStarted ? turn.Controller : null;
                    _ended = turn.Kind is CombatEventKind.PlayerTurnEnded or CombatEventKind.EnemyPhaseEnded ? turn.Controller : null;
                    return;
                case CombatWhiteFlameEvent:
                    _arrived.Clear();
                    return;
                case CombatTraitStateEvent status:
                    after = status.Final;
                    break;
                case CombatCharacterEvent character:
                    after = character.Final;
                    if (character.Kind is CombatEventKind.Moved or CombatEventKind.Relocated or CombatEventKind.Placed)
                        _arrived.Add(after.EntityId);
                    break;
                case CombatSummonEvent summon:
                    CheckCreation(summon.Created);
                    return;
                case CombatReinforcementEvent reinforcement:
                    CheckCreation(reinforcement.Created);
                    return;
                default:
                    return;
            }
            var before = world.Characters[after.EntityId];
            if (!Changed(before, after)) return;
            _affected.Add(after.EntityId);
            if (verifiedContact) return;
            bool cleanup = _transition.Outcome.IsStageEnded || after.Health.IsDead || after.Area != CharacterRuntimeArea.Field;
            var oldProtection = Effect<WhiteFlameStatus>(before);
            var protection = Effect<WhiteFlameStatus>(after);
            if (!Same(oldProtection, protection))
            {
                bool valid = oldProtection != null && (cleanup && protection == null ||
                    _started == after.Owner && Same(oldProtection.BeginOwnTurn(), protection) ||
                    _ended == after.Owner && phase == StageGimmickBoundaryPhase.EndOccupancy && Same(oldProtection.EndOwnTurn(), protection));
                if (!valid) throw new InvalidOperationException("획득 또는 수명 근거가 없는 백염 보호 변화입니다.");
            }
            if (Same(WhiteFire(before), WhiteFire(after))) return;
            if (_transition.UndoMovement != null && occurrence.Kind == CombatEventKind.Returned) return;
            var oldFire = Effect<FireStatus>(before);
            var fire = Effect<FireStatus>(after);
            if (cleanup && fire == null || fire != null && WhiteFire(after) == null) return;
            if (_started == after.Owner && oldFire != null)
            {
                var tick = PeriodicStatusRules.ConsumeStartTick(before.StatusEffects, StatusEffectKey.Fire);
                if (Same(tick.Entries.OfType<FireStatus>().SingleOrDefault(), fire))
                {
                    if (!_consumedFire.Add(after.EntityId)) throw new InvalidOperationException("같은 진영 시작에서 백염 화상을 두 번 소비했습니다.");
                    return;
                }
            }
            var flames = world.Gimmicks.Entries.OfType<WhiteFlameGimmickState>().Single();
            if (_arrived.Contains(after.EntityId) && fire?.RemainingAffectedSideStarts == WhiteFlameGimmickRule.FireDuration &&
                fire.CanReplace(oldFire) && PeriodicStatusApplication.CanReceiveFire(_transition.Input, after) &&
                WhiteFlameGimmickRule.EntryFireOrigins(flames, after.OccupiedCells).Contains(fire.Origin.Value)) return;
            throw new InvalidOperationException("도착 또는 경로 접촉 근거가 없는 백염 화상 변화입니다.");
        }

        private void CheckCreation(CharacterCombatFacts character)
        {
            if (HasFlameEffect(character)) throw new InvalidOperationException("등장 시 백염 상태를 미리 부여할 수 없습니다.");
            _arrived.Add(character.EntityId);
        }

        private static FireStatus WhiteFire(CharacterCombatFacts character)
        {
            var fire = Effect<FireStatus>(character);
            return fire?.Origin is EffectOriginKey origin && origin.Kind == EffectOwnerKind.StageGimmick &&
                origin.DefinitionKey == (int)StageGimmickKey.WhiteFlame ? fire : null;
        }

        private static T Effect<T>(CharacterCombatFacts character) where T : AppliedStatus
        {
            var entries = character.StatusEffects.Entries;
            for (int i = 0; i < entries.Count; i++)
                if (entries[i] is T result) return result;
            return null;
        }

        private static bool Same(AppliedStatus left, AppliedStatus right) =>
            ReferenceEquals(left, right) || left != null && left.SameValues(right);
    }
}
