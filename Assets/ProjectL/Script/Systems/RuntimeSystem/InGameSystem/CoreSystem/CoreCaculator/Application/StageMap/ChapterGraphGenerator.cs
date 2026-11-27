using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.StageMap;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.StageMap
{
    /// <summary>
    /// 챕터 그래프 생성 알고리즘이다. 입력 묶음만 읽는 순수 계산이며 같은 입력이면 같은 그래프를 만든다.
    /// 층 구성: 시작 노드 하나(깊이 0) → 깊이 1~DepthCount-2 층마다 WidthMin~WidthMax개의 일반 노드 → 보스 노드 하나.
    /// SingleFirstLayer면 깊이 1은 노드 하나다.
    /// 연결: 앞 층의 모든 노드는 다음 층으로 하나 이상 이어지고, 다음 층의 모든 노드는 들어오는 연결이 하나 이상 있다.
    /// 줄 바꾸기: 한 갈래인 노드는 확률로 지금 대상의 바로 옆 노드에 한 갈래 더 이어진다(최대 두 갈래, 같은 층 사이 선과 교차 금지).
    /// 모든 층을 이은 뒤 갈래 노드가 맵당 최소 수보다 적으면 같은 규칙으로 더 잇는다.
    /// 갈래 노드는 노드가 둘 이상인 층에서 다음 노드 둘 이상과 이어진 노드다. 노드 하나뿐인 층은 모두 지나가므로 세지 않는다.
    /// 배정: 고정 노드(개발 진입 고정·첫 층 스테이지) → 종류별 최소 개수 → 남은 자리는 종류 가중치 추첨
    /// → 선택한 종류의 연속 완화 → 종류 안에서 스테이지 키 균등 추첨(첫 층 스테이지는 추첨 후보에서 뺀다).
    /// 종류는 출현 시작 깊이 이상의 노드에만 놓인다(고정 노드는 예외). 비전투 스테이지 키는 깊이마다 한 번만 놓인다.
    /// </summary>
    public static class ChapterGraphGenerator
    {
        // 난수는 쓰임마다 따로 둔다. 종류나 후보의 설정을 바꿔도 모양은 같다.
        private const int DistributionSeedMask = 0x5F3759DF;
        private const int StageKeySeedMask = 0x6C8E9CF5;

        public static IReadOnlyList<ChapterGraphNode> Generate(ChapterGraphSpec spec)
        {
            if (spec == null) throw new ArgumentNullException(nameof(spec));

            var topologyRandom = new Random(spec.Seed);
            int[] widths = spec.DrawWidths(topologyRandom);
            List<List<Node>> layers = BuildTopology(spec, widths, topologyRandom);
            var middle = new List<Node>();
            for (int depth = 1; depth < layers.Count - 1; depth++) middle.AddRange(layers[depth]);

            var fixedNodes = new List<Node>(2);
            Node pinned = PlacePin(spec, layers, middle);
            if (pinned != null) fixedNodes.Add(pinned);
            if (spec.PlacesFirstStage) fixedNodes.Add(PlaceFirstStage(spec, layers));
            var placement = new ChapterStagePlacement(spec, widths);
            foreach (Node node in fixedNodes) placement.Fix(node.Pool, node.Depth, node.StageKey);
            string conflict = placement.FindConflict();
            if (conflict != null) throw new ArgumentException(conflict, nameof(spec));
            AssignKinds(spec, middle, fixedNodes, placement, new Random(unchecked(spec.Seed ^ DistributionSeedMask)));
            ReduceConsecutiveKinds(middle, fixedNodes, placement);
            AssignStageKeys(middle, fixedNodes, placement, new Random(unchecked(spec.Seed ^ StageKeySeedMask)));
            EnsureMinimums(spec, middle);

            var result = new List<ChapterGraphNode>();
            foreach (List<Node> layer in layers)
                foreach (Node node in layer)
                    result.Add(new ChapterGraphNode(node.Id, node.StageKey, node.Depth, node.Width, node.Next));
            return result.AsReadOnly();
        }

        // 층 폭 → 층 사이 연결 → 맵당 최소 갈래 순서로 모양 전용 난수만 쓴다. 이 순서를 바꾸지 않는다.
        // 최소 갈래는 모든 연결 뒤에 돌므로 그 값을 바꿔도 앞의 폭·연결은 같다.
        private static List<List<Node>> BuildTopology(ChapterGraphSpec spec, int[] widths, Random random)
        {
            var layers = new List<List<Node>> { new() { new Node(1, 0, 0) } };
            int nextId = 2;
            for (int depth = 1; depth < widths.Length; depth++)
            {
                int count = widths[depth];
                var layer = new List<Node>(count);
                for (int width = 0; width < count; width++) layer.Add(new Node(nextId++, depth, width));
                layers.Add(layer);
            }
            layers.Add(new List<Node> { new Node(nextId, spec.DepthCount - 1, 0) { StageKey = spec.BossStageKey } });

            for (int depth = 0; depth < layers.Count - 1; depth++) Connect(layers[depth], layers[depth + 1], random, spec);
            EnsureForks(layers, random, spec.MinimumBranchCount);
            return layers;
        }

        private static Node PlacePin(ChapterGraphSpec spec, List<List<Node>> layers, List<Node> middle)
        {
            ChapterStagePin pin = spec.Pin;
            if (pin == null) return null;

            int nodeId = pin.NodeId.Value;
            Node node = middle.Find(n => n.Id == nodeId);
            if (node == null)
            {
                bool exists = layers[0][0].Id == nodeId || layers[layers.Count - 1][0].Id == nodeId;
                throw new ArgumentException(exists
                    ? $"고정 노드 {nodeId}는 시작·보스 노드입니다. 중간 깊이 1~{spec.DepthCount - 2}의 노드만 고정할 수 있습니다."
                    : $"고정 노드 {nodeId}가 생성된 그래프에 없습니다.", nameof(spec));
            }
            node.Pool = PoolOf(spec, pin.StageKey.Value);
            node.StageKey = pin.StageKey.Value;
            return node;
        }

        // 첫 층을 하나로 만들면 그 노드가 FirstLayerNodeId다. 모양 난수는 이미 다 썼으므로 그래프 모양은 고정이 없을 때와 같다.
        private static Node PlaceFirstStage(ChapterGraphSpec spec, List<List<Node>> layers)
        {
            Node node = layers[1][0];
            if (layers[1].Count != 1 || node.Id != ChapterGraphSpec.FirstLayerNodeId)
                throw new InvalidOperationException("첫 층 노드가 하나가 아닙니다. 입력 검사와 생성 결과가 어긋났습니다.");
            node.Pool = PoolOf(spec, spec.FirstStageKey);
            node.StageKey = spec.FirstStageKey;
            return node;
        }

        // 섞기와 남은 자리 추첨은 분포 전용 난수만 쓴다. 섞기는 최소 개수와 무관하게 고정 노드 밖 모든 자리를 섞는다.
        private static void AssignKinds(ChapterGraphSpec spec, List<Node> middle, List<Node> fixedNodes,
            ChapterStagePlacement placement, Random random)
        {
            var slots = new List<Node>(middle.Count);
            foreach (Node node in middle) if (!fixedNodes.Contains(node)) slots.Add(node);
            for (int i = slots.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (slots[i], slots[j]) = (slots[j], slots[i]);
            }

            // 기존 시드 순서를 따르되, 나머지 최소 예약과 가중치 추첨이 모두 가능한 첫 자리를 확정한다.
            var order = new List<ChapterStagePool>(spec.StagePools);
            order.Sort((a, b) => a.Rule.MinDepth != b.Rule.MinDepth
                ? b.Rule.MinDepth.CompareTo(a.Rule.MinDepth)
                : a.Rule.Kind.CompareTo(b.Rule.Kind));
            foreach (ChapterStagePool pool in order)
            {
                foreach (Node slot in slots)
                {
                    if (placement.Missing(pool) == 0) break;
                    if (slot.Pool != null || placement.Remaining(pool, slot.Depth) == 0) continue;
                    placement.ChangeReservation(pool, slot.Depth, 1);
                    if (placement.FindConflict() == null) slot.Pool = pool;
                    else placement.ChangeReservation(pool, slot.Depth, -1);
                }
                if (placement.Missing(pool) > 0)
                    throw new InvalidOperationException("최소 배치 자리가 부족합니다. 입력의 용량 검사와 생성 결과가 어긋났습니다.");
            }

            // 남은 자리는 노드 ID 순서로 자리마다 한 번씩, 그 깊이에 놓일 수 있는 종류의 가중치로 추첨한다.
            foreach (Node node in middle)
            {
                if (node.Pool != null) continue;
                int totalWeight = 0;
                foreach (ChapterStagePool pool in spec.StagePools)
                    if (placement.Remaining(pool, node.Depth) > 0) totalWeight += pool.Rule.Weight;
                if (totalWeight == 0)
                    throw new InvalidOperationException($"깊이 {node.Depth}에 놓일 종류가 없습니다. 입력 검사와 생성 결과가 어긋났습니다.");
                int roll = random.Next(totalWeight);
                foreach (ChapterStagePool pool in spec.StagePools)
                {
                    if (placement.Remaining(pool, node.Depth) == 0) continue;
                    if (roll < pool.Rule.Weight)
                    {
                        placement.ChangeReservation(pool, node.Depth, 1);
                        node.Pool = pool;
                        break;
                    }
                    roll -= pool.Rule.Weight;
                }
            }
        }

        // 생성 중 임시 배정만 교환한다. 종류별 개수와 모양은 그대로이고, 난수도 추가로 쓰지 않는다.
        private static void ReduceConsecutiveKinds(List<Node> middle, List<Node> fixedNodes, ChapterStagePlacement placement)
        {
            if (!middle.Exists(node => node.Pool.Rule.ReduceConsecutive)) return;

            var movable = new List<Node>();
            var indices = new Dictionary<int, int>(middle.Count);
            for (int i = 0; i < middle.Count; i++)
            {
                indices.Add(middle[i].Id, i);
                if (!fixedNodes.Contains(middle[i])) movable.Add(middle[i]);
            }
            if (movable.Count < 2) return;

            var edges = new List<(int From, int To)>();
            for (int i = 0; i < middle.Count; i++)
            {
                foreach (int nextId in middle[i].Next)
                {
                    if (indices.TryGetValue(nextId, out int target)) edges.Add((i, target));
                }
            }

            var incoming = new int[middle.Count];
            var outgoing = new int[middle.Count];
            long score = RepeatScore(middle, edges, incoming, outgoing);
            // middle은 생성 순서상 노드 ID 오름차순이다. 동점이면 먼저 본 쌍을 유지한다.
            // 개선 교환은 이동 가능한 노드 수까지만 수행하여 큰 맵에서도 탐색 횟수를 제한한다.
            for (int round = 0; round < movable.Count && score > 0; round++)
            {
                long bestScore = score;
                Node bestLeft = null;
                Node bestRight = null;
                for (int left = 0; left < movable.Count - 1; left++)
                {
                    for (int right = left + 1; right < movable.Count; right++)
                    {
                        Node a = movable[left];
                        Node b = movable[right];
                        if (a.Pool == b.Pool) continue;
                        // 같은 층 교환은 종류별 예약 수가 그대로다. 다른 층에서는 빠지는 종류와 들어오는 종류가
                        // 다르므로 도착 층의 들어오는 종류에 한 자리씩 남으면 교환 뒤 두 층이 모두 유효하다.
                        if (a.Depth != b.Depth && (placement.Remaining(b.Pool, a.Depth) == 0 ||
                            placement.Remaining(a.Pool, b.Depth) == 0)) continue;

                        (a.Pool, b.Pool) = (b.Pool, a.Pool);
                        long candidate = RepeatScore(middle, edges, incoming, outgoing);
                        (a.Pool, b.Pool) = (b.Pool, a.Pool);
                        if (candidate >= bestScore) continue;
                        bestScore = candidate;
                        bestLeft = a;
                        bestRight = b;
                    }
                }
                if (bestLeft == null) break;
                if (bestLeft.Depth != bestRight.Depth)
                {
                    placement.ChangeReservation(bestLeft.Pool, bestLeft.Depth, -1);
                    placement.ChangeReservation(bestRight.Pool, bestRight.Depth, -1);
                    placement.ChangeReservation(bestRight.Pool, bestLeft.Depth, 1);
                    placement.ChangeReservation(bestLeft.Pool, bestRight.Depth, 1);
                }
                (bestLeft.Pool, bestRight.Pool) = (bestRight.Pool, bestLeft.Pool);
                score = bestScore;
            }
        }

        // 같은 종류의 연결 하나와 세 노드 연속 경로 하나마다 1점이다. 고정 노드도 계산에 포함한다.
        // 각 노드의 같은 종류 진입 수 × 진출 수로 세 노드 경로를 세므로 전체 경로를 열거하지 않는다.
        private static long RepeatScore(List<Node> middle, List<(int From, int To)> edges, int[] incoming, int[] outgoing)
        {
            Array.Clear(incoming, 0, incoming.Length);
            Array.Clear(outgoing, 0, outgoing.Length);
            long score = 0;
            foreach (var edge in edges)
            {
                ChapterStagePool pool = middle[edge.From].Pool;
                if (!pool.Rule.ReduceConsecutive || pool != middle[edge.To].Pool) continue;
                outgoing[edge.From]++;
                incoming[edge.To]++;
                score++;
            }
            for (int i = 0; i < middle.Count; i++) score += (long)incoming[i] * outgoing[i];
            return score;
        }

        // 키 추첨은 키 전용 난수로 노드 ID 순서에 한 번씩 한다. 후보가 하나여도 건너뛰지 않는다.
        // 건너뛰면 한 종류에 후보를 추가할 때 뒤 노드들의 다른 종류 키까지 바뀐다.
        private static void AssignStageKeys(List<Node> middle, List<Node> fixedNodes, ChapterStagePlacement placement, Random random)
        {
            foreach (Node node in middle)
            {
                if (fixedNodes.Contains(node)) continue;
                node.StageKey = placement.DrawReservedKey(node.Pool, node.Depth, random);
            }
        }

        private static void EnsureMinimums(ChapterGraphSpec spec, List<Node> middle)
        {
            foreach (ChapterStagePool pool in spec.StagePools)
            {
                int count = 0;
                foreach (Node node in middle) if (node.Pool == pool) count++;
                if (count < pool.Rule.MinimumCount)
                    throw new InvalidOperationException($"{pool.Rule.Kind} 노드가 {count}개로 최소 {pool.Rule.MinimumCount}개보다 적습니다.");
            }
        }

        private static ChapterStagePool PoolOf(ChapterGraphSpec spec, int stageKey)
        {
            foreach (ChapterStagePool pool in spec.StagePools)
                foreach (int key in pool.StageKeys)
                    if (key == stageKey) return pool;
            // 입력 검사가 이미 거른다.
            throw new InvalidOperationException($"고정 스테이지 {stageKey}의 후보 묶음이 없습니다.");
        }

        private static void Connect(List<Node> from, List<Node> to, Random random, ChapterGraphSpec spec)
        {
            for (int source = 0; source < from.Count; source++) Add(from[source], to[Select(source, from.Count, to.Count, random, spec)].Id);
            for (int target = 0; target < to.Count; target++)
            {
                bool hasIncoming = false;
                foreach (Node node in from) if (node.Next.Contains(to[target].Id)) { hasIncoming = true; break; }
                if (!hasIncoming) Add(from[Math.Min(target * from.Count / to.Count, from.Count - 1)], to[target].Id);
            }
            // 다음 층이 둘 이상이면 노드마다 한 번 굴린다. 굴리는 횟수는 확률·결과와 무관하고,
            // 옆 노드 둘이 다 될 때만 고르는 난수를 하나 더 쓴다. 확률 0이면 줄 바꾸기가 없던 때와 같은 난수를 쓴다.
            for (int source = 0; source < from.Count; source++)
            {
                if (to.Count <= 1 || random.NextDouble() >= spec.AdditionalConnectionChance) continue;
                int count = LaneChangeTargets(from, to, source, out int first, out int second);
                if (count == 0) continue;
                Add(from[source], to[count == 2 && random.Next(2) == 1 ? second : first].Id);
            }
        }

        // 맵 전체의 갈래 노드가 최소 수보다 적으면 줄 바꾸기와 같은 규칙의 후보 중 하나를 고르게 뽑아 잇는다.
        // 후보는 노드가 둘 이상인 층의 노드만이라 하나 이을 때마다 갈래 노드가 하나 는다.
        // 맵 모양상 후보가 없으면 있는 만큼만 두고 끝낸다. 이미 충분하면 난수를 쓰지 않는다.
        private static void EnsureForks(List<List<Node>> layers, Random random, int minimum)
        {
            int forks = CountForks(layers);
            var candidates = new List<(int Depth, int Source, int Target)>();
            while (forks < minimum)
            {
                candidates.Clear();
                for (int depth = 0; depth < layers.Count - 1; depth++)
                {
                    List<Node> from = layers[depth];
                    if (from.Count < 2) continue;
                    for (int source = 0; source < from.Count; source++)
                    {
                        int count = LaneChangeTargets(from, layers[depth + 1], source, out int first, out int second);
                        if (count > 0) candidates.Add((depth, source, first));
                        if (count > 1) candidates.Add((depth, source, second));
                    }
                }
                if (candidates.Count == 0) return;
                var pick = candidates[random.Next(candidates.Count)];
                Add(layers[pick.Depth][pick.Source], layers[pick.Depth + 1][pick.Target].Id);
                forks++;
            }
        }

        private static int CountForks(List<List<Node>> layers)
        {
            int forks = 0;
            foreach (List<Node> layer in layers)
                if (layer.Count > 1)
                    foreach (Node node in layer)
                        if (node.Next.Count > 1) forks++;
            return forks;
        }

        // 줄 바꾸기로 이을 수 있는 다음 층 폭 번호를 작은 쪽부터 돌려준다(최대 둘).
        // 지금 한 갈래인 노드만, 그 대상의 바로 옆 노드로, 같은 층 사이의 다른 선과 교차하지 않을 때만 잇는다.
        private static int LaneChangeTargets(List<Node> from, List<Node> to, int source, out int first, out int second)
        {
            first = second = -1;
            if (from[source].Next.Count != 1) return 0;
            int current = WidthOf(to, from[source].Next[0]);
            int count = 0;
            for (int target = current - 1; target <= current + 1; target += 2)
            {
                if (target < 0 || target >= to.Count || Crosses(from, to, source, target)) continue;
                if (count++ == 0) first = target;
                else second = target;
            }
            return count;
        }

        // 선 (source→target)과 (c→d)는 source < c이면서 target > d이거나 그 반대일 때 교차한다. 끝점을 나누면 교차가 아니다.
        private static bool Crosses(List<Node> from, List<Node> to, int source, int target)
        {
            for (int other = 0; other < from.Count; other++)
            {
                if (other == source) continue;
                foreach (int nextId in from[other].Next)
                {
                    int width = WidthOf(to, nextId);
                    if ((source < other && target > width) || (source > other && target < width)) return true;
                }
            }
            return false;
        }

        private static int WidthOf(List<Node> layer, int nodeId)
        {
            for (int width = 0; width < layer.Count; width++)
                if (layer[width].Id == nodeId) return width;
            throw new InvalidOperationException($"노드 {nodeId}가 다음 층에 없습니다.");
        }

        private static int Select(int source, int sourceCount, int targetCount, Random random, ChapterGraphSpec spec)
        {
            int nearest = Math.Min(source * targetCount / sourceCount, targetCount - 1);
            if (spec.Connection == ChapterGraphConnection.Nearest) return nearest;
            if (spec.Connection == ChapterGraphConnection.Random) return random.Next(targetCount);
            double total = spec.NearestWeight + spec.OtherWeight * (targetCount - 1);
            if (random.NextDouble() * total < spec.NearestWeight) return nearest;
            int target; do target = random.Next(targetCount); while (target == nearest);
            return target;
        }

        private static void Add(Node node, int targetId) { if (!node.Next.Contains(targetId)) node.Next.Add(targetId); }

        private sealed class Node
        {
            internal readonly int Id, Depth, Width;
            internal readonly List<int> Next = new();
            /// <summary>배정된 종류의 후보 묶음. 시작·보스 노드는 null이다.</summary>
            internal ChapterStagePool Pool;
            internal int StageKey;
            internal Node(int id, int depth, int width) { Id = id; Depth = depth; Width = width; }
        }
    }
}
