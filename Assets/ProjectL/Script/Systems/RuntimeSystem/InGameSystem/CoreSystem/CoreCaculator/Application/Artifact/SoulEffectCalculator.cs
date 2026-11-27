using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Artifact;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Artifact;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Artifact.Rules;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.CombatEffects;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Artifact
{
    /// <summary>Calculates from Buffer facts. Retains only immutable compiled rules, never gameplay state.</summary>
    public sealed class SoulEffectCalculator
    {
        private readonly CompiledArtifactLoadout _loadout;
        private readonly CombatEffectEngine _engine = new CombatEffectEngine();

        internal CompiledArtifactLoadout CompiledLoadout => _loadout;

        public SoulEffectCalculator(ArtifactLoadoutSnapshot loadout)
        {
            _loadout = ArtifactEffectCompiler.Compile(loadout);
        }

        /// <summary>
        /// 경로 투영의 최종 생존 도착, 정산된 자발적 도착, 강제 도착, 그리고 스스로 걸어간 경로의 중간 칸을 지날 때 호출한다
        /// (지나가기는 2026-11-26 추가, <see cref="SoulArrivalKind.PassedPath"/>). 수집자가 그때 서 있는 칸의 영혼만 먹는다.
        /// </summary>
        public SoulActionChanges Collect(SoulCollectorInput input, SoulFieldSnapshot field, bool movementSucceeded) =>
            Collect(input, field, movementSucceeded, null);

        internal SoulActionChanges Collect(SoulCollectorInput input, SoulFieldSnapshot field, bool movementSucceeded,
            List<HealthStateSnapshot> healthAfterEachSoul)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (field == null) throw new ArgumentNullException(nameof(field));
            CharacterCombatFacts character = input.Character;
            if (!movementSucceeded || character.Health.IsDead || character.Area != CharacterRuntimeArea.Field)
                return ArtifactActionProjection.ProjectCollection(input, character, input.SoulCount,
                    new SoulFieldChange(field, field), Array.Empty<long>());
            if (character.Stats.SoulAttackBonus != checked(input.SoulCount * SoulGrowthRules.AttackBonusPerSoul) ||
                character.Stats.SoulMaxHealthBonus != checked(input.SoulCount * SoulGrowthRules.MaxHealthBonusPerSoul))
                throw new InvalidOperationException("Soul bonuses must be derived from the owned count.");

            var occupied = new HashSet<CellCoord>(character.OccupiedCells);
            var remaining = new List<SoulFieldFacts>();
            var consumed = new List<long>();
            HealthStateSnapshot health = character.Health;
            int count = input.SoulCount;
            // Snapshot entries are ID ordered; growth and capped healing preserve that order.
            foreach (SoulFieldFacts soul in field.Entries)
            {
                if (!occupied.Contains(soul.Cell)) { remaining.Add(soul); continue; }
                (health, count) = SoulGrowthMath.Collect(health, count, input.BaseMaxHealth,
                    character.TemporaryMaxHealthBonus, soul.HealAmount, character.PositionModifier.MaxHealthBonus);
                consumed.Add(soul.Id);
                healthAfterEachSoul?.Add(health);
            }
            if (consumed.Count == 0)
                return ArtifactActionProjection.ProjectCollection(input, character, count,
                    new SoulFieldChange(field, field), consumed);

            var final = WithCount(character, input.SoulCount, count).WithHealth(health);
            return ArtifactActionProjection.ProjectCollection(input, final, count,
                new SoulFieldChange(field, new SoulFieldSnapshot(field.NextSoulId, remaining)), consumed);
        }

        internal static CharacterCombatFacts WithCount(CharacterCombatFacts character, int previousCount, int count)
        {
            UnitStatsSnapshot stats = character.Stats;
            int otherBonus = checked(stats.ArtifactAttackBonus - previousCount * SoulGrowthRules.AttackBonusPerSoul);
            if (otherBonus < character.TemporaryAttackBonus)
                throw new InvalidOperationException("Temporary attack bonus is missing from the source stats.");
            int bonus = checked(count * SoulGrowthRules.AttackBonusPerSoul + otherBonus);
            var finalStats = stats.With(artifactAttackBonus: bonus,
                effectiveAttackPower: checked(stats.AttackPower + bonus + stats.PositionAttackBonus + stats.TraitAttackBonus),
                soulAttackBonus: count * SoulGrowthRules.AttackBonusPerSoul,
                soulMaxHealthBonus: count * SoulGrowthRules.MaxHealthBonusPerSoul);
            return character.With(stats: finalStats);
        }

        /// <summary>사망한 적의 위치에 장착한 소울 드랍마다 영혼 하나를 생성한다. 사망자와 장착 출처 순으로 ID를 발급한다.</summary>
        public SoulFieldChange PlanDeaths(SoulFieldSnapshot field,
            IReadOnlyList<SoulDeathFacts> deaths, bool inCombat)
        {
            if (field == null) throw new ArgumentNullException(nameof(field));
            if (deaths == null) throw new ArgumentNullException(nameof(deaths));
            if (!inCombat || deaths.Count == 0 || _loadout.Rules.IsEmpty)
                return new SoulFieldChange(field, field);

            var seen = new HashSet<EntityId>();
            foreach (var death in deaths)
                if (death == null || !seen.Add(death.Transition.Expected.EntityId))
                    throw new ArgumentException("사망 사실이 비어 있거나 같은 유닛이 중복됐습니다.", nameof(deaths));

            List<SoulFieldFacts> entries = null;
            long nextId = field.NextSoulId;
            foreach (var death in deaths.OrderBy(d => d.Transition.Expected.EntityId))
            {
                foreach (var binding in _loadout.Rules.Span)
                {
                    if (binding.Rule is not SoulAltarRule rule ||
                        !rule.CanSpawn(inCombat, death.Transition.Expected.Owner == Owner.Enemy)) continue;

                    entries ??= new List<SoulFieldFacts>(field.Entries);
                    entries.Add(new SoulFieldFacts(nextId, binding.Origin, death.Anchor,
                        rule.DurationFactionTurns, rule.Amounts.HealAmount));
                    nextId = checked(nextId + 1);
                }
            }
            return new SoulFieldChange(field, entries == null ? field : new SoulFieldSnapshot(nextId, entries));
        }

        public SoulFieldChange PlanCountdown(SoulFieldSnapshot field) => SoulFieldState.PlanCountdown(field);

        public int EvaluateAttackPower(CharacterCombatFacts attacker, int soulCount,
            IReadOnlyList<CharacterCombatFacts> characters, List<CombatEvent> events = null) => ArtifactAttackPowerEvaluator.Evaluate(
                attacker, soulCount, ArtifactCombatFacts.Capture(characters), _loadout, _engine, events);
    }
}
