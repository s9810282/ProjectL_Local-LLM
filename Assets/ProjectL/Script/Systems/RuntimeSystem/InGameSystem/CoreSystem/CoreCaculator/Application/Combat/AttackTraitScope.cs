using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Combat;
using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Traits.Rules;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    /// <summary>반복 타격이 공유하는 가속 포착값입니다. 독립 추가 공격은 활성 부모의 몫을 다시 빌리지 않습니다.</summary>
    internal sealed class AttackTraitScope
    {
        internal EntityId ActorId { get; }
        internal int? CapturedEnemyCount { get; }
        private readonly AttackTraitScope _parent;
        private readonly int _capturedAcceleration;
        internal int CapturedAcceleration => _capturedAcceleration;
        private bool _finished;
        internal bool HasActiveAncestor
        {
            get
            {
                for (var ancestor = _parent; ancestor != null; ancestor = ancestor._parent)
                    if (!ancestor._finished) return true;
                return false;
            }
        }

        internal AttackTraitScope(CharacterCombatFacts actor, AttackTraitScope parent = null, int? capturedEnemyCount = null)
        {
            if (actor == null) throw new ArgumentNullException(nameof(actor));
            ActorId = actor.EntityId;
            _parent = parent;
            CapturedEnemyCount = capturedEnemyCount;
            int reserved = 0;
            for (var scope = parent; scope != null; scope = scope._parent)
                if (!scope._finished && scope.ActorId == ActorId) reserved = checked(reserved + scope._capturedAcceleration);
            _capturedAcceleration = Math.Max(0, AccelerationTraitRule.Held(actor.Stats) - reserved);
        }

        private AttackTraitScope(AttackTraitScope source, int capturedEnemyCount)
        {
            ActorId = source.ActorId;
            _parent = source._parent;
            _capturedAcceleration = source._capturedAcceleration;
            CapturedEnemyCount = capturedEnemyCount;
        }

        /// <summary>
        /// 추가 공격이나 투사체의 현재 타격용 사본입니다. 범위 안 적 수만 해당 경계의 대상으로 다시 세고,
        /// 가속 포착값은 원래 공격 것을 그대로 씁니다. 사본은 반납(<see cref="Finish"/>)하지 않습니다.
        /// </summary>
        internal AttackTraitScope WithCapturedEnemyCount(int capturedEnemyCount)
        {
            if (capturedEnemyCount < 0) throw new ArgumentOutOfRangeException(nameof(capturedEnemyCount));
            return new AttackTraitScope(this, capturedEnemyCount);
        }

        /// <summary>계산용 사본만 바꿉니다. 영속 원본과 다른 기여분은 그대로 둡니다.</summary>
        internal CharacterCombatFacts ForDamage(CharacterCombatFacts actor) => actor.With(stats: actor.Stats.With(
            traitAttackBonus: checked(actor.Stats.TraitAttackBonus - AccelerationTraitRule.Held(actor.Stats) + _capturedAcceleration)));

        internal static int CountEnemies(CharacterCombatFacts actor, ResolvedAttackSelection selection) => selection.Targets
            .Where(t => selection.EligibleCharacters.Any(c => c.EntityId == t.Key && !c.Health.IsDead &&
                new HostilityPolicy().AreHostile(actor.Owner, c.Owner))).Select(t => t.Key).Distinct().Count();

        /// <summary>최초 완료에서만 실제 차감량과 상태 변화를 기록합니다. 차감할 양이 없어도 최초 완료는 true입니다.</summary>
        internal bool Finish(IDictionary<EntityId, CharacterCombatFacts> characters, List<CombatEvent> events)
        {
            if (_finished) return false;
            _finished = true;
            var before = characters[ActorId];
            int held = AccelerationTraitRule.Held(before.Stats);
            int spent = Math.Min(held, _capturedAcceleration);
            if (spent > 0)
            {
                var after = before.With(stats: AccelerationTraitRule.WithHeld(before.Stats, held - spent));
                characters[ActorId] = after;
                var origin = CombatCommandEvents.FindOrigin(events, ActorId);
                CombatCommandEvents.Trait(events, ActorId, TraitKey.Acceleration, TraitActivationKind.StatusConsumed,
                    spent, new[] { ActorId }, after.OccupiedCells, origin);
                CombatCommandEvents.TraitState(events, before, after, origin);
            }
            return true;
        }
    }
}
