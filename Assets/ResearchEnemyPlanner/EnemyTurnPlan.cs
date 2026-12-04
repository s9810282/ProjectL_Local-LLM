using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat.EnemyAi;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyPlanner
{
    /// <summary>
    /// 한 적 진영 턴 동안 보관하는 계획: 행동마다 "행동 전 판 서명"을 붙인 목록과 마지막 판의 서명.
    /// 세션은 행동마다 새로 생기므로 옆 캐시(<see cref="EnemyAi.EnemyDecisionSideCache"/>)가 이것을 들고 있다(설계 CP4).
    /// </summary>
    internal sealed class EnemyTurnPlan
    {
        private readonly IReadOnlyList<(EnemyDecision decision, string before)> _steps;
        private readonly string _final;

        internal EnemyTurnPlan(IReadOnlyList<(EnemyDecision decision, string before)> steps, string final, EnemyTurnPlanStats stats)
        {
            _steps = steps ?? throw new ArgumentNullException(nameof(steps));
            _final = final ?? throw new ArgumentNullException(nameof(final));
            Stats = stats;
        }

        internal int Count => _steps.Count;
        /// <summary>이 계획을 만들 때의 수치(측정용, 결정에는 쓰지 않는다).</summary>
        internal EnemyTurnPlanStats Stats { get; }
        internal IReadOnlyList<EnemyDecision> Decisions => _steps.Select(step => step.decision).ToArray();
        /// <summary>
        /// 행동마다의 "행동 전 판 서명"과, 끝에 마지막 판의 서명(측정용, 결정에는 쓰지 않는다).
        /// 다른 실행기에서 세운 계획이 같은지 견줄 때 쓴다(LLMTest/docs/2026-12-03-planner-out-of-process-check-design.md).
        /// </summary>
        internal IReadOnlyList<string> Signatures => _steps.Select(step => step.before).Append(_final).ToArray();

        /// <summary>
        /// 지금 판 서명에 맞는 다음 행동. 마지막 판이면 적 턴 끝. 맞는 것이 없으면(예측과 다른 판) false.
        /// 행동마다 판이 바뀌므로(이동은 칸, 공격은 행동 단계) 같은 서명이 두 번 나오지 않는다.
        /// </summary>
        internal bool TryNext(string signature, out EnemyDecision decision)
        {
            for (int index = 0; index < _steps.Count; index++)
            {
                if (_steps[index].before != signature) continue;
                decision = _steps[index].decision;
                return true;
            }
            if (signature == _final)
            {
                decision = EnemyDecision.EndEnemyPhase();
                return true;
            }
            decision = null;
            return false;
        }
    }

    /// <summary>
    /// 계획 하나의 수치: 빔에서 돌린 행동 수, 2단 평가에서 돌린 행동 수, 빠른 V로 매긴 판 수, 빔 단계 수,
    /// 예외로 거절로 본 행동 수와 마지막 문구, 다시 매겼는지, 다시 매김이 빠른 V 1등과 다른 계획을 골랐는지, 계획에 걸린 시간,
    /// 한 턴 더 보기가 둬 본 플레이어 응수 수(다시 매긴 판 전부의 합).
    /// </summary>
    internal readonly struct EnemyTurnPlanStats
    {
        internal int Simulations { get; }
        internal int ReplySimulations { get; }
        internal int Evaluations { get; }
        internal int BeamSteps { get; }
        internal int Failures { get; }
        internal string LastFailure { get; }
        internal bool Reranked { get; }
        internal bool Flipped { get; }
        /// <summary>계획 계산에 걸린 시간(밀리초, 측정용).</summary>
        internal double ElapsedMilliseconds { get; }
        /// <summary>한 턴 더 보기가 둬 본 플레이어 응수 수(진단). 옛 깊은 V면 0.</summary>
        internal int LookaheadReplies { get; }
        /// <summary>예상 피해를 물은 수(진단, 기억 설계 DM-a).</summary>
        internal long DamageCalls { get; }
        /// <summary>그중 기억한 답을 쓴 수.</summary>
        internal long DamageHits { get; }
        /// <summary>그중 DM2로 막혀 기억하지 않은 수.</summary>
        internal long DamageBlocked { get; }
        /// <summary>확인 모드에서 기억한 답과 다시 계산한 답이 달랐던 수(확인 모드가 아니면 0).</summary>
        internal long DamageMismatches { get; }
        internal string LastDamageMismatch { get; }
        /// <summary>기믹 예보의 사실 수(진단, 기믹 경고 읽기 계획 TP-9). 예보를 만들지 않았으면 0.</summary>
        internal int HazardFacts { get; }
        /// <summary>예보에 물은 수.</summary>
        internal int HazardQueries { get; }
        /// <summary>그중 기억한 답을 쓴 수.</summary>
        internal int HazardMemoHits { get; }
        /// <summary>예보를 만들고 묻는 데 쓴 시간(밀리초).</summary>
        internal double HazardMilliseconds { get; }
        /// <summary>도달 표를 새로 만든 수(진단, 평가식 맞추기 계획 TP-12).</summary>
        internal int ReachComputations { get; }
        /// <summary>선 칸 하나의 덮는 칸을 새로 계산한 수.</summary>
        internal int CoverComputations { get; }
        /// <summary>도달 표를 새로 만드는 데 쓴 시간(밀리초).</summary>
        internal double ReachMilliseconds { get; }
        /// <summary>이 계획에 쓰라고 준 일꾼 수(여러 코어 설계 MC5). 1이면 나누지 않았다.</summary>
        internal int Workers { get; }
        /// <summary>실제로 만든 일꾼 묶음 수(일꾼 수 이하). 일이 적으면 덜 만든다.</summary>
        internal int Bundles { get; }

        /// <param name="bundles">
        /// 이 계획이 쓴 일꾼 묶음들(여러 코어 설계 MC7). 기억·예보의 진단 수는 묶음마다 센 것의 합이다. 일꾼이 여럿이면 기억을 묶음마다
        /// 따로 채우므로 적중 수·도달 표 만든 수·기믹 물음 수는 일꾼 수에 따라 달라지고(결정에는 닿지 않는다), 시간 칸은 묶음마다 쓴
        /// 시간의 합이라 계획 시간보다 클 수 있다. 예상 피해를 물은 수·막힌 수는 일꾼 수와 상관없이 같다.
        /// </param>
        internal EnemyTurnPlanStats(int simulations, int replySimulations, int evaluations, int beamSteps,
            int failures, string lastFailure, bool reranked, bool flipped, double elapsedMilliseconds, int lookaheadReplies = 0,
            int workers = 1, IReadOnlyList<PlannerWorker> bundles = null)
        {
            Workers = workers;
            Bundles = bundles?.Count ?? 0;
            int reach = 0, cover = 0, hazardFacts = 0, hazardQueries = 0, hazardHits = 0;
            double reachMs = 0.0, hazardMs = 0.0;
            long calls = 0, hits = 0, blocked = 0, mismatches = 0;
            string lastMismatch = null;
            if (bundles != null)
                foreach (var bundle in bundles)
                {
                    var evaluator = bundle.Evaluator;
                    reach += evaluator.ReachComputations;
                    cover += evaluator.CoverComputations;
                    reachMs += evaluator.ReachMilliseconds;
                    var hazards = evaluator.Hazards;
                    if (hazards != null)
                    {
                        hazardFacts = hazards.FactCount;
                        hazardQueries += hazards.Queries;
                        hazardHits += hazards.MemoHits;
                        hazardMs += hazards.Milliseconds;
                    }
                    var damage = evaluator.DamageMemo;
                    calls += damage.Calls;
                    hits += damage.Hits;
                    blocked += damage.Blocked;
                    mismatches += damage.Mismatches;
                    lastMismatch ??= damage.LastMismatch;
                }
            ReachComputations = reach;
            CoverComputations = cover;
            ReachMilliseconds = reachMs;
            HazardFacts = hazardFacts;
            HazardQueries = hazardQueries;
            HazardMemoHits = hazardHits;
            HazardMilliseconds = hazardMs;
            DamageCalls = calls;
            DamageHits = hits;
            DamageBlocked = blocked;
            DamageMismatches = mismatches;
            LastDamageMismatch = lastMismatch;
            Simulations = simulations;
            ReplySimulations = replySimulations;
            Evaluations = evaluations;
            BeamSteps = beamSteps;
            Failures = failures;
            LastFailure = lastFailure;
            Reranked = reranked;
            Flipped = flipped;
            ElapsedMilliseconds = elapsedMilliseconds;
            LookaheadReplies = lookaheadReplies;
        }
    }
}
