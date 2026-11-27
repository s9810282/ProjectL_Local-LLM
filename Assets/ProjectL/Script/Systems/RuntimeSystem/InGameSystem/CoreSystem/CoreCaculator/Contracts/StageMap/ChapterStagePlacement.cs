using System;
using System.Collections.Generic;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.StageMap
{
    // 한 번의 검증 또는 생성에서만 쓰는 배치 상태다. 깊이 0은 시작 표시라 계산에서 제외한다.
    internal sealed class ChapterStagePlacement
    {
        private readonly IReadOnlyList<ChapterStagePool> _pools;
        private readonly Dictionary<ChapterStagePool, int> _indices = new();
        private readonly int[] _free;
        private readonly int[] _placed;
        private readonly int[,] _reserved;
        private readonly List<int>[,] _keys;

        internal ChapterStagePlacement(ChapterGraphSpec spec, int[] widths)
        {
            _pools = spec.StagePools;
            _free = (int[])widths.Clone();
            _placed = new int[_pools.Count];
            _reserved = new int[widths.Length, _pools.Count];
            _keys = new List<int>[widths.Length, _pools.Count];
            for (int i = 0; i < _pools.Count; i++)
            {
                _indices.Add(_pools[i], i);
                for (int depth = 1; depth < widths.Length; depth++)
                {
                    var keys = new List<int>(_pools[i].StageKeys);
                    keys.Remove(spec.FirstStageKey);
                    _keys[depth, i] = keys;
                }
            }
        }

        internal void Fix(ChapterStagePool pool, int depth, int key)
        {
            int i = _indices[pool];
            _free[depth]--;
            _placed[i]++;
            if (pool.Rule.Kind != ChapterStageKind.Combat)
                _keys[depth, i].Remove(key);
        }

        internal int Missing(ChapterStagePool pool) => Math.Max(0, pool.Rule.MinimumCount - _placed[_indices[pool]]);

        internal int Remaining(ChapterStagePool pool, int depth) => Remaining(_indices[pool], depth);

        private int Remaining(int i, int depth)
        {
            ChapterStageDistributionRule rule = _pools[i].Rule;
            int keys = _keys[depth, i].Count;
            if (depth < rule.MinDepth || keys == 0) return 0;
            return rule.Kind == ChapterStageKind.Combat ? int.MaxValue : keys - _reserved[depth, i];
        }

        internal void ChangeReservation(ChapterStagePool pool, int depth, int change)
        {
            int i = _indices[pool];
            _free[depth] -= change;
            _placed[i] += change;
            _reserved[depth, i] += change;
        }

        internal int DrawReservedKey(ChapterStagePool pool, int depth, Random random)
        {
            int i = _indices[pool];
            List<int> keys = _keys[depth, i];
            int index = random.Next(keys.Count);
            int key = keys[index];
            if (pool.Rule.Kind != ChapterStageKind.Combat) keys.RemoveAt(index);
            _reserved[depth, i]--;
            return key;
        }

        // 종류와 깊이 간 배정의 용량 조건이다. 네 종류의 모든 부분집합(최대 16개)에 대해
        // ① 그 집합의 최소 요구량을 놓을 자리가 있고 ② 나머지 종류가 못 채우는 자리를 이 집합이 채울 수 있어야 한다.
        // 이 둘은 최소·최대 배정량이 있는 이분 매칭의 컷 조건이라 노드 순열을 탐색할 필요가 없다.
        internal string FindConflict()
        {
            for (int subset = 0; subset < (1 << _pools.Count); subset++)
            {
                long minimum = 0;
                bool canDrawExtra = false;
                for (int i = 0; i < _pools.Count; i++)
                {
                    if ((subset & (1 << i)) == 0) continue;
                    minimum += Missing(_pools[i]);
                    canDrawExtra |= _pools[i].Rule.Weight > 0;
                }

                long available = 0;
                long forced = 0;
                int firstShortDepth = 0;
                for (int depth = 1; depth < _free.Length; depth++)
                {
                    long inside = 0;
                    long outside = 0;
                    for (int i = 0; i < _pools.Count; i++)
                    {
                        int capacity = Remaining(i, depth);
                        if ((subset & (1 << i)) != 0) inside += capacity;
                        else outside += capacity;
                    }
                    available += Math.Min(_free[depth], inside);
                    if (_free[depth] <= outside) continue;
                    if (firstShortDepth == 0) firstShortDepth = depth;
                    forced += _free[depth] - outside;
                }
                if (minimum > available)
                    return $"{KindNames(subset)} 최소 배치 {minimum}개에 사용할 수 있는 자리는 {available}개입니다.";
                if (!canDrawExtra && forced > minimum)
                    return $"깊이 {firstShortDepth}부터 후보 키가 부족합니다. 가중치 추첨 밖에서 {forced}자리를 채워야 하지만 " +
                        $"해당 종류의 남은 최소 예약은 {minimum}개입니다.";
            }
            return null;
        }

        private string KindNames(int subset)
        {
            var names = new List<ChapterStageKind>();
            for (int i = 0; i < _pools.Count; i++)
                if ((subset & (1 << i)) != 0) names.Add(_pools[i].Rule.Kind);
            return string.Join(", ", names);
        }
    }
}
