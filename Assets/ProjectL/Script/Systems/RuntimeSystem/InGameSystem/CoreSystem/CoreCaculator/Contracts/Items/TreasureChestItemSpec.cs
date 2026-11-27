using System;
using System.Collections.Generic;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items
{
    public sealed class TreasureChestItemSpec : ItemEffectSpec
    {
        private const int OutcomeCount = 5;

        public int HealPercent { get; }
        public int DefenseBonus { get; }
        public int BarrierCharges { get; }
        public int SelfDamagePercent { get; }
        public int DefenseOverride { get; }

        /// <summary>회복, 방어력 증가, 방벽, 자해, 방어력 고정 순서의 가중치입니다.</summary>
        public IReadOnlyList<int> Weights { get; }
        public ulong TotalWeight { get; }

        public TreasureChestItemSpec(int healPercent, int defenseBonus, int barrierCharges,
            int selfDamagePercent, int defenseOverride, IReadOnlyList<int> weights)
        {
            if (healPercent < 1 || healPercent > 100)
                throw new ArgumentOutOfRangeException(nameof(healPercent));
            if (defenseBonus < 1)
                throw new ArgumentOutOfRangeException(nameof(defenseBonus));
            if (barrierCharges < 1)
                throw new ArgumentOutOfRangeException(nameof(barrierCharges));
            if (selfDamagePercent < 1 || selfDamagePercent > 100)
                throw new ArgumentOutOfRangeException(nameof(selfDamagePercent));
            if (defenseOverride < 0)
                throw new ArgumentOutOfRangeException(nameof(defenseOverride));
            if (weights == null)
                throw new ArgumentNullException(nameof(weights));
            if (weights.Count != OutcomeCount)
                throw new ArgumentException("보물 상자 효과의 가중치는 다섯 개여야 합니다.", nameof(weights));

            var copy = new int[OutcomeCount];
            ulong totalWeight = 0;
            for (int i = 0; i < copy.Length; i++)
            {
                int weight = weights[i];
                if (weight < 0)
                    throw new ArgumentOutOfRangeException(nameof(weights), "가중치는 음수일 수 없습니다.");
                copy[i] = weight;
                totalWeight += (ulong)weight;
            }

            if (totalWeight == 0)
                throw new ArgumentException("하나 이상의 보물 상자 효과 가중치가 양수여야 합니다.", nameof(weights));

            HealPercent = healPercent;
            DefenseBonus = defenseBonus;
            BarrierCharges = barrierCharges;
            SelfDamagePercent = selfDamagePercent;
            DefenseOverride = defenseOverride;
            Weights = Array.AsReadOnly(copy);
            TotalWeight = totalWeight;
        }
    }
}
