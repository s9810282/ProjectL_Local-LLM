using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Artifact;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.CombatEffects;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    /// <summary>보스 패턴의 한 피해 묶음에서 공통 피해 경계와 반사 기회를 공유한다.</summary>
    internal sealed class BossPatternDamage
    {
        private readonly MovementProjection _projection;
        private readonly EntityId _bossId;
        private readonly CombatEffectEngine _engine = new();
        private readonly TargetDamagePipeline _pipeline = new(new CategoryMatchupResolver(CategoryMatchupSpec.CreateDefault()));
        private readonly ThornHeartAttackScope _thorn;
        private readonly CombatHitCause _hitCause;

        internal long AttackGroup { get; }

        internal BossPatternDamage(MovementProjection projection, EntityId bossId)
        {
            _projection = projection;
            _bossId = bossId;
            AttackGroup = projection.NextAttackGroup();
            _hitCause = projection.NextHitCause();
            _thorn = new ThornHeartAttackScope(projection.Souls.CompiledLoadout, true, projection.Input.State.InCombat, AttackGroup);
        }

        internal CombatDamageOutcome Apply(CharacterCombatFacts victim, CellCoord center, CellCoord contact, int baseDamage,
            CombatEvent occurrence, out CombatDamageOrigin origin)
        {
            origin = new CombatDamageOrigin(center, _bossId, AttackGroup);
            _projection.ThornBombs.RecordAttackHit(AttackGroup, victim.EntityId, victim.EntityId);
            if (RoarHitCounter.Record(_projection.Damage.Characters, victim.EntityId, _hitCause, _projection.Input.State.InCombat))
                victim = _projection.Character(victim.EntityId);
            var current = _projection.CurrentInput();
            var source = _projection.Character(_bossId);
            const CombatDamageKind kind = CombatDamageKind.ReactionAttack;
            var cells = new[] { contact };
            var numeric = CombatDamageCalculator.Attack(current, _engine, _pipeline, source, victim, baseDamage,
                AttackTargetRole.Designated, 100, center, null, current.State.Environment,
                currentCharacters: current.Characters, damageKind: kind, receiverCells: cells);
            CombatCommandEvents.DamageTraits(_projection.Events, numeric.TraitContributions, victim.EntityId, cells, origin);
            CombatDamageOutcome applied = default;
            foreach (var _ in _projection.Damage.ApplySteps(victim.EntityId, kind, origin, numeric.FinalDamage,
                outcome => applied = outcome, usedDustSources: numeric.UsedDustSources,
                heldDefenseGroups: _projection.AttackGroups, contextEvent: occurrence, attemptedBaseDamage: baseDamage)) { }
            return applied;
        }

        internal void Reflect(CharacterCombatFacts victim)
        {
            if (victim.Owner == Owner.Player)
                _thorn.TryReflect(_projection.Character(_bossId), victim, _projection.NextAttackGroup(), _projection.Damage, out _);
        }
    }
}
