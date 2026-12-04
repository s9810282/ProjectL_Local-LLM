using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat.EnemyAi;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyPlanner
{
    /// <summary>
    /// 일꾼 묶음 하나(LLMTest/docs/2026-12-02-planner-multicore-design.md MC1): 평가기(예상 피해 기억·기믹 예보를 든다)와 시뮬레이터 한 벌.
    /// 한 번에 한 스레드만 쓴다. 묶음끼리 함께 쓰는 것은 바뀌지 않는 것뿐이다(계획 시작 판, 성향 값, 이동 칸 규칙).
    /// </summary>
    internal sealed class PlannerWorker
    {
        internal PlannerEvaluator Evaluator { get; }
        internal PlannerSimulator Simulator { get; }

        internal PlannerWorker(PlannerEvaluator evaluator, PlannerSimulator simulator)
        {
            Evaluator = evaluator ?? throw new ArgumentNullException(nameof(evaluator));
            Simulator = simulator ?? throw new ArgumentNullException(nameof(simulator));
        }
    }

    /// <summary>
    /// 계획 하나가 쓰는 일꾼 묶음들과, 일을 나눠 도는 곳(여러 코어 설계 MC1·MC6).
    /// <para>
    /// 일의 결과는 일 번호 자리에 담고, 부른 쪽이 번호 순서로 합친다. 평가기의 기억 값은 열쇠만으로 정해지므로(MC2)
    /// 어느 묶음이 어느 일을 맡았는지는 결과에 닿지 않는다. 그래서 고르는 계획은 일꾼 수와 상관없이 같다.
    /// </para>
    /// <para>
    /// 일꾼이 하나면 나누지 않는다: 부른 스레드에서 첫 묶음(<see cref="Main"/>)으로 일을 번호 순서로 돈다(2026-12-02 전과 같은 길).
    /// 둘 이상이면 스레드 풀에서 일꾼 수만큼 돌고(<see cref="Parallel"/>), 스레드마다 묶음 하나를 빌려 일을 하나씩 꺼내 간다.
    /// 묶음은 계획 하나 동안 다시 쓴다(기억을 이어 쓰게).
    /// </para>
    /// </summary>
    internal sealed class PlannerWorkers
    {
        private readonly Func<PlannerWorker> _create;
        private readonly CancellationToken _cancel;
        private readonly object _gate = new object();
        // 만든 순서대로의 묶음 전부와, 지금 아무도 쓰지 않는 묶음.
        private readonly List<PlannerWorker> _all = new List<PlannerWorker>();
        private readonly Stack<PlannerWorker> _free = new Stack<PlannerWorker>();
        private int _runs;
        private long _failureOrder = -1;
        private string _lastFailure;

        /// <summary>일꾼 수(1 이상).</summary>
        internal int Count { get; }
        /// <summary>계획을 시작한 스레드가 만든 첫 묶음. 시작 판의 값과, 일꾼이 하나일 때의 모든 일이 이것을 쓴다.</summary>
        internal PlannerWorker Main { get; }
        internal EnemyTurnPlannerStyle Style => Main.Evaluator.Style;

        /// <param name="fair">계획 시작 판(공정 입력). 묶음마다 이 판으로 평가기와 기믹 예보를 만든다.</param>
        /// <param name="count">일꾼 수. 1 이하면 1이다.</param>
        /// <param name="cancel">일마다 멈춤 자리(행동 정산 한 번 단위)에서 확인하는 취소 신호.</param>
        internal PlannerWorkers(CombatCommandInput fair, IReadOnlyList<IMovementTileRule> rules, EnemyTurnPlannerStyle style, int count,
            CancellationToken cancel = default)
        {
            if (fair == null) throw new ArgumentNullException(nameof(fair));
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            style ??= EnemyTurnPlannerStyle.Default;
            Count = Math.Max(1, count);
            _cancel = cancel;
            // 기믹 예보(예보 객체·착지 기억)는 안에 바뀌는 상태가 있어 묶음마다 따로 만든다. 같은 판에서 만들므로 답은 같다.
            _create = () => new PlannerWorker(new PlannerEvaluator(fair, style, PlannerHazards.Create(fair, style.HazardWeight)),
                new PlannerSimulator(rules));
            Main = _create();
            _all.Add(Main);
            _free.Push(Main);
        }

        /// <summary>측정 도구용: 이미 만든 평가기·시뮬레이터 한 벌로 일꾼 하나짜리를 만든다(나누지 않는다).</summary>
        internal PlannerWorkers(PlannerEvaluator evaluator, PlannerSimulator simulator)
        {
            Count = 1;
            _create = () => throw new InvalidOperationException("일꾼 하나짜리 묶음에는 묶음을 더 만들 수 없습니다.");
            Main = new PlannerWorker(evaluator, simulator);
            _all.Add(Main);
            _free.Push(Main);
        }

        // ---------------------------------------------------------------- 셈 칸(MC7)
        /// <summary>지금까지 만든 묶음(만든 순서). 일이 도는 동안에는 부르지 않는다.</summary>
        internal IReadOnlyList<PlannerWorker> Bundles
        {
            get { lock (_gate) return _all.ToArray(); }
        }

        /// <summary>돌린 행동 수의 합. 일꾼 수와 상관없이 같다(일마다 돌리는 행동이 정해져 있다).</summary>
        internal int Simulations => Sum(worker => worker.Simulator.Simulations);
        /// <summary>빠른 V로 매긴 판 수의 합. 일꾼 수와 상관없이 같다.</summary>
        internal int Evaluations => Sum(worker => worker.Evaluator.Evaluations);
        /// <summary>예외로 거절로 본 행동 수의 합.</summary>
        internal int Failures => Sum(worker => worker.Simulator.Failures);

        /// <summary>
        /// 일 순서로 마지막인 예외 문구(진단). 일꾼이 하나일 때의 "마지막 예외"와 같은 것이 나오게, 일을 마칠 때마다
        /// (몇 번째 나눠 돌기, 일 번호)가 가장 뒤인 것을 남긴다.
        /// </summary>
        internal string LastFailure
        {
            get { lock (_gate) return _lastFailure; }
        }

        private int Sum(Func<PlannerWorker, int> read)
        {
            lock (_gate)
            {
                int total = 0;
                foreach (var worker in _all) total += read(worker);
                return total;
            }
        }

        private void NoteFailure(int run, int index, string message)
        {
            long order = ((long)run << 32) | (uint)index;
            lock (_gate)
            {
                if (order < _failureOrder) return;
                _failureOrder = order;
                _lastFailure = message;
            }
        }

        // ---------------------------------------------------------------- 일 나눠 돌기
        /// <summary>
        /// 일 jobs개를 돈다. job(묶음, 일 번호)은 그 일의 단계 반복기다(멈춤 자리마다 한 번 돌려준다). 결과는 job이 일 번호 자리에 담는다.
        /// 일꾼이 하나(또는 일이 하나)면 부른 스레드에서 번호 순서로 돌며 멈춤 자리마다 돌려준다. 아니면 모두 끝날 때까지
        /// 부른 스레드를 붙잡고(부른 스레드도 일꾼 하나로 돈다) 한 번 돌려준다. 일 하나가 예외로 끝나면 남은 일을 멈추고 그 예외를 올린다.
        /// </summary>
        internal IEnumerable<int> Run(int jobs, Func<PlannerWorker, int, IEnumerable<int>> job)
        {
            if (job == null) throw new ArgumentNullException(nameof(job));
            int run = _runs++;
            int threads = Math.Min(Count, jobs);
            if (threads <= 1)
            {
                for (int index = 0; index < jobs; index++)
                {
                    int failures = Main.Simulator.Failures;
                    foreach (var _ in job(Main, index)) yield return 0;
                    if (Main.Simulator.Failures != failures) NoteFailure(run, index, Main.Simulator.LastFailure);
                }
                yield break;
            }
            RunParallel(run, jobs, threads, job);
            yield return 0;
        }

        private void RunParallel(int run, int jobs, int threads, Func<PlannerWorker, int, IEnumerable<int>> job)
        {
            int next = -1;
            int stop = 0;

            // 스레드 하나의 몫: 묶음 하나를 빌려, 남은 일을 하나씩 꺼내 돈다. 일을 미리 나눠 주지 않는 까닭은 일 크기가 고르지 않아서다
            // (빔 첫 단계에서 가장 큰 일 하나가 그 단계의 25~45%, 설계 §12.1).
            void Loop(int slot)
            {
                bool lowered = LowerPriority(out var previous);
                PlannerWorker worker = null;
                try
                {
                    worker = Rent();
                    while (Volatile.Read(ref stop) == 0)
                    {
                        int index = Interlocked.Increment(ref next);
                        if (index >= jobs) break;
                        int failures = worker.Simulator.Failures;
                        foreach (var _ in job(worker, index))
                        {
                            if (Volatile.Read(ref stop) != 0) return;
                            _cancel.ThrowIfCancellationRequested();
                        }
                        if (worker.Simulator.Failures != failures) NoteFailure(run, index, worker.Simulator.LastFailure);
                    }
                }
                catch
                {
                    Volatile.Write(ref stop, 1);
                    throw;
                }
                finally
                {
                    if (worker != null) Return(worker);
                    // 스레드 풀 스레드라 되돌리지 않으면 다른 작업이 낮은 우선순위를 물려받는다.
                    if (lowered) Thread.CurrentThread.Priority = previous;
                }
            }

            try
            {
                Parallel.For(0, threads, new ParallelOptions { MaxDegreeOfParallelism = threads }, Loop);
            }
            catch (AggregateException exception)
            {
                // 일꾼이 하나일 때와 같은 예외가 올라가게 안의 예외 하나를 그대로 올린다. 취소가 섞여 있으면 취소를 올린다.
                var inner = exception.Flatten().InnerExceptions;
                foreach (var one in inner)
                    if (one is OperationCanceledException) ExceptionDispatchInfo.Capture(one).Throw();
                ExceptionDispatchInfo.Capture(inner[0]).Throw();
                throw;
            }
        }

        private PlannerWorker Rent()
        {
            lock (_gate)
            {
                if (_free.Count > 0) return _free.Pop();
            }
            // 잠금 밖에서 만든다(기믹 예보 만들기가 길 수 있다). 함께 도는 스레드가 일꾼 수 이하라 묶음도 일꾼 수를 넘지 않는다.
            var made = _create();
            lock (_gate) _all.Add(made);
            return made;
        }

        private void Return(PlannerWorker worker)
        {
            lock (_gate) _free.Push(worker);
        }

        /// <summary>
        /// 이 스레드의 우선순위를 계획 계산용(<see cref="EnemyTurnPlannerConfig.WorkerPriority"/>)으로 바꾼다. 바꿨으면 true이고,
        /// 부른 쪽이 일을 마친 뒤 previous로 되돌린다. 실행기가 우선순위 바꾸기를 받지 않으면 그대로 둔다(계산을 막지 않게).
        /// </summary>
        internal static bool LowerPriority(out ThreadPriority previous)
        {
            var thread = Thread.CurrentThread;
            previous = thread.Priority;
            if (EnemyTurnPlannerConfig.WorkerPriority == previous) return false;
            try
            {
                thread.Priority = EnemyTurnPlannerConfig.WorkerPriority;
                return true;
            }
            catch (Exception exception) when (exception is ThreadStateException || exception is NotSupportedException ||
                                              exception is PlatformNotSupportedException)
            {
                return false;
            }
        }
    }
}
