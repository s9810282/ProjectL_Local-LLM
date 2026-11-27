using System;
using System.Collections.Generic;
using System.Linq;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    /// <summary>분기공 추첨에서 함께 선택하는 최대 체력 기준 백분율입니다.</summary>
    public readonly struct FumaroleRoll
    {
        public int HpCostPercent { get; }
        public int ShieldGainPercent { get; }

        public long HpCost(int maxHealth) => (long)maxHealth * HpCostPercent / 100;
        public long ShieldGain(int maxHealth) => (long)maxHealth * ShieldGainPercent / 100;

        public FumaroleRoll(int hpCostPercent, int shieldGainPercent)
        {
            if (hpCostPercent < 0) throw new ArgumentOutOfRangeException(nameof(hpCostPercent));
            if (shieldGainPercent < 0) throw new ArgumentOutOfRangeException(nameof(shieldGainPercent));
            HpCostPercent = hpCostPercent;
            ShieldGainPercent = shieldGainPercent;
        }
    }

    /// <summary>좌표나 공개 범위 없이 턴 종료 지형의 종류별 설정을 보관합니다.</summary>
    public sealed class TurnEndTerrainDefinition
    {
        public StaticTerrainKind Kind => StaticTerrainKind.Fumarole;
        public IReadOnlyList<FumaroleRoll> FumaroleRolls { get; }

        private TurnEndTerrainDefinition(IReadOnlyList<FumaroleRoll> rolls)
        {
            FumaroleRolls = rolls;
        }

        public static TurnEndTerrainDefinition ForFumarole(IReadOnlyList<FumaroleRoll> rolls)
        {
            if (rolls == null) throw new ArgumentNullException(nameof(rolls));
            var copy = rolls.ToArray();
            if (copy.Length != 3)
                throw new ArgumentException("분기공은 추첨 결과를 세 쌍 지정해야 합니다.", nameof(rolls));
            return new TurnEndTerrainDefinition(Array.AsReadOnly(copy));
        }

        public static void ValidateFor(StaticTerrainKind? kind, TurnEndTerrainDefinition definition)
        {
            if (kind == StaticTerrainKind.Fumarole && definition == null)
                throw new ArgumentException("분기공에는 추첨 설정이 필요합니다.", nameof(definition));
            if (definition != null && definition.Kind != kind)
                throw new ArgumentException("분기공에만 추첨 설정을 지정할 수 있습니다.", nameof(definition));
        }

        internal bool SameValues(TurnEndTerrainDefinition other) =>
            ReferenceEquals(this, other) || other != null && FumaroleRolls.SequenceEqual(other.FumaroleRolls);
    }
}
