using System;
using System.Collections.Generic;
namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Items
{
    public static class ItemTargetRandom
    {
        public static int NextIndex(uint state, int exclusiveMaximum, out uint finalState)
        {
            if (exclusiveMaximum < 1) throw new ArgumentOutOfRangeException(nameof(exclusiveMaximum));
            finalState = state;
            if (exclusiveMaximum == 1) return 0;
            uint bound = (uint)exclusiveMaximum;
            uint threshold = unchecked(0u - bound) % bound;
            // 0을 포함한 전 상태를 순회하며, 불완전한 나머지 구간은 버려 선택 편향을 없앤다.
            do
            {
                finalState = Advance(finalState);
            }
            while (finalState < threshold);
            return (int)(finalState % bound);
        }

        internal static int DrawWeightedIndex(uint state, IReadOnlyList<int> weights, ulong totalWeight, out uint finalState)
        {
            finalState = state;
            ulong sample;
            if (totalWeight <= uint.MaxValue)
            {
                uint bound = (uint)totalWeight;
                uint threshold = unchecked(0u - bound) % bound;
                do finalState = Advance(finalState);
                while (finalState < threshold);
                sample = finalState % bound;
            }
            else
            {
                // 가중치 합이 32비트를 넘으면 같은 전투 난수 열에서 두 값을 사용한다.
                ulong threshold = unchecked(0UL - totalWeight) % totalWeight;
                do
                {
                    ulong high = finalState = Advance(finalState);
                    sample = (high << 32) | (finalState = Advance(finalState));
                }
                while (sample < threshold);
                sample %= totalWeight;
            }
            for (int index = 0; index < weights.Count; index++)
            {
                ulong weight = (ulong)weights[index];
                if (sample < weight) return index;
                sample -= weight;
            }
            throw new InvalidOperationException("난수 결과가 가중치 범위를 벗어났습니다.");
        }

        private static uint Advance(uint state) => unchecked(state * 1664525u + 1013904223u);
    }
}
