using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    /// <summary>한 이동 중 수신자에게 실제로 적용된 회복·수집 및 회복 전 폭주 이력이다.</summary>
    public sealed class MovementRecoveryReceipt : MovementEffectReceipt
    {
        public CharacterInstanceId? OwnedId { get; }
        public bool IsStructure { get; }
        public HealthStateSnapshot BeforeHealth { get; }
        public HealthStateSnapshot AfterHealth { get; }
        public int ActualRecovery => AfterHealth.CurrentHealth - BeforeHealth.CurrentHealth;
        public IReadOnlyList<SoulFieldFacts> Souls { get; }
        internal int ExpectedCount { get; }
        private int ExpectedSoulAttack { get; }
        private int ExpectedSoulMaxHealth { get; }
        internal int PreviousRampage { get; }
        internal int ExpectedRampage { get; }

        internal MovementRecoveryReceipt(MovementEffectId movement, EntityId recipient, CharacterInstanceId? ownedId,
            bool isStructure, HealthStateSnapshot before, HealthStateSnapshot after, IReadOnlyList<SoulFieldFacts> souls,
            int expectedCount, int expectedSoulAttack, int expectedSoulMaxHealth, int previousRampage, int expectedRampage)
            : base(movement, new EffectOriginKey(EffectOwnerKind.Movement, movement.ActorId.Value, 0, "recovery"),
                recipient, EffectOwnerKind.Movement)
        {
            if (before.IsDead || after.IsDead || before.CurrentHealth > after.CurrentHealth ||
                expectedCount < souls.Count || souls.Count > 0 && !ownedId.HasValue ||
                souls.Count == 0 && before.Equals(after)) throw new ArgumentException("회복·수집 기록의 수신자 또는 변화량이 잘못되었습니다.");
            OwnedId = ownedId;
            IsStructure = isStructure;
            BeforeHealth = before;
            AfterHealth = after;
            Souls = Array.AsReadOnly(souls.ToArray());
            ExpectedCount = expectedCount;
            ExpectedSoulAttack = expectedSoulAttack;
            ExpectedSoulMaxHealth = expectedSoulMaxHealth;
            PreviousRampage = previousRampage;
            ExpectedRampage = expectedRampage;
        }

        internal bool MatchesCharacter(CharacterCombatFacts current) => current != null && !IsStructure &&
            current.EntityId == RecipientId && current.OwnedId == OwnedId && current.Health.Equals(AfterHealth) &&
            (Souls.Count == 0 || current.Stats.SoulAttackBonus == ExpectedSoulAttack && current.Stats.SoulMaxHealthBonus == ExpectedSoulMaxHealth) &&
            (!OwnedId.HasValue || current.StageRecord.MovementRecoveryReceived >= ActualRecovery) &&
            RampageHistory(current) == ExpectedRampage;

        internal static int RampageHistory(CharacterCombatFacts facts) =>
            facts?.Stats.TraitStatuses.ToArray().OfType<RampageTraitStatusSnapshot>().SingleOrDefault()?.KillAttackBonus ?? 0;

        public override bool SameValues(MovementEffectReceipt other) => other is MovementRecoveryReceipt r &&
            SameContribution(r) && r.OwnedId == OwnedId && IsStructure == r.IsStructure &&
            BeforeHealth.Equals(r.BeforeHealth) && AfterHealth.Equals(r.AfterHealth) && r.ExpectedCount == ExpectedCount &&
            ExpectedSoulAttack == r.ExpectedSoulAttack && ExpectedSoulMaxHealth == r.ExpectedSoulMaxHealth &&
            PreviousRampage == r.PreviousRampage && ExpectedRampage == r.ExpectedRampage &&
            Souls.Count == r.Souls.Count && Souls.Zip(r.Souls, (a, b) => a.SameValues(b)).All(equal => equal);
    }
}
