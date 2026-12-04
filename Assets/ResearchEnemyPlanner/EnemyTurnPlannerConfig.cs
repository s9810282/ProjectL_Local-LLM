using System;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyPlanner
{
    /// <summary>
    /// 턴 계획 AI의 고정 값. 성향·계산 크기 값(겁·기회·메인 배수·G1·걸음 벌점·증원 할인·한 턴 더 보기·빔·후보 수·다시 매김)은
    /// 조정 에셋의 프리셋(<c>EnemyTurnPlannerStyle</c>, LLMTest/docs/2026-11-18-core-turn-planner-port-design.md §11)으로 옮겼다.
    /// 원본 식: LLMTest/sim/evaluate.py·planner.py·reply.py.
    /// 형식을 공개로 둔 까닭은 일꾼 수(<see cref="Workers"/>) 하나를 전투 진행 서비스의 콘솔 줄이 읽기 때문이다.
    /// </summary>
    public static class EnemyTurnPlannerConfig
    {
        /// <summary>계획 안에서 전투가 끝난 판의 값.</summary>
        internal const double Win = 1e9;

        /// <summary>
        /// 우선순위 실험(LLMTest/docs/2026-11-18-planner-background-parallel-design.md §14): 계획 계산을 도는 일 스레드의 우선순위.
        /// 그 계산 동안만 바꾸고 끝나면 되돌린다. Normal이면 바꾸지 않는다.
        /// </summary>
        internal const System.Threading.ThreadPriority WorkerPriority = System.Threading.ThreadPriority.Lowest;

        /// <summary>
        /// 일꾼 수의 위쪽 끝(식이 고르는 값). 2026-12-03에 6에서 2로 낮췄다
        /// (LLMTest/docs/2026-12-02-planner-allocation-design.md §10·§11): 빌드에서 일꾼 3명은 2명보다 1~2%만 빨랐고
        /// (P30·P57), 6명은 2명보다 느렸다(P22).
        /// </summary>
        internal const int MaxAutoWorkers = 2;

        /// <summary>
        /// 일꾼 수 기본값(LLMTest/docs/2026-12-02-planner-allocation-design.md Q-AR4 A, 2026-12-03): 이 PC의 논리 코어 수에
        /// 식(<see cref="AutoWorkers"/>)을 적용한 값이다. 논리 코어가 6개 이상이면 2명, 그보다 적으면 1명(나누지 않는다).
        /// 빌드(Mono)에서 일꾼 2명이 1명보다 1.29~1.40배 빨랐다(P22·P30·P57, 그 문서 §11). 에디터에서는 2명이 1.13배다
        /// (LLMTest/docs/2026-12-02-planner-multicore-design.md §12.3). 코어가 적은 PC는 재지 못해서 1명에 둔다.
        /// 2026-12-02~03에는 어느 PC에서나 1명이었다(여러 코어 설계 Q-MC7 A, 에디터에서 잰 값만 보고 정한 것).
        /// </summary>
        internal static readonly int DefaultWorkers = AutoWorkers(Environment.ProcessorCount);

        /// <summary>실행 인자 이름. 뒤에 일꾼 수를 붙인다(빌드 측정에서 일꾼 수를 바꿔 보려는 것).</summary>
        internal const string WorkersArgument = "-researchPlannerWorkers";

        /// <summary>
        /// 측정 전용: 0보다 크면 일꾼 수를 이 값으로 한다(측정 도구가 일꾼 수를 바꿔 가며 잴 때). 게임은 바꾸지 않는다.
        /// </summary>
        internal static int WorkersOverride;

        private static readonly int ArgumentWorkers = ReadWorkersArgument();

        /// <summary>
        /// 계획 하나를 나눠 도는 일꾼 수(LLMTest/docs/2026-12-02-planner-multicore-design.md MC5).
        /// 측정 전용 값 → 실행 인자(<c>-researchPlannerWorkers N</c>) → 기본값(<see cref="DefaultWorkers"/>) 순서로 정한다.
        /// 일꾼 수는 속도만 바꾼다. 고르는 계획은 일꾼 수와 상관없이 같다.
        /// </summary>
        public static int Workers =>
            WorkersOverride > 0 ? WorkersOverride : ArgumentWorkers > 0 ? ArgumentWorkers : DefaultWorkers;

        /// <summary>
        /// 논리 코어 수에서 일꾼 수를 정하는 식: 논리 코어 ÷ 2 − 1, 최소 1, 최대 <see cref="MaxAutoWorkers"/>.
        /// 절반으로 보는 까닭: 물리 코어 수는 알 수 없어 하이퍼스레딩을 가정하고, 메인·렌더 스레드 몫으로 하나를 남긴다.
        /// 논리 코어가 5개 이하면 1이다(나누지 않는다). 6개 이상이면 위쪽 끝인 2다.
        /// 게임의 기본값(<see cref="DefaultWorkers"/>)과 측정 도구의 <c>--workers auto</c>가 이 식을 쓴다.
        /// </summary>
        internal static int AutoWorkers(int logicalCores) => Math.Max(1, Math.Min(MaxAutoWorkers, logicalCores / 2 - 1));

        private static int ReadWorkersArgument()
        {
            try
            {
                var arguments = Environment.GetCommandLineArgs();
                for (int index = 0; index + 1 < arguments.Length; index++)
                    if (string.Equals(arguments[index], WorkersArgument, StringComparison.OrdinalIgnoreCase) &&
                        int.TryParse(arguments[index + 1], out int count) && count > 0)
                        return Math.Min(count, 32);
            }
            catch (NotSupportedException)
            {
                // 실행 인자를 읽을 수 없는 실행기에서는 기본값(식)대로 한다.
            }
            return 0;
        }
    }
}
