using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat.EnemyAi;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyPlanner
{
    /// <summary>
    /// 연구용(LLMTest/docs/2026-12-03-planner-out-of-process-design.md C-1a): 계획 프로그램의 본체. 게임 밖 .NET 프로그램
    /// (LLMTest/core_port/planner_host)이 표준 입력·출력을 넘겨 이것을 부른다. 게임은 부르지 않는다.
    /// 뜨면 인사(소스 지문·일꾼 수·실행기 이름)를 보내고, 들어오는 계획 요청마다 판을 되살려 계획을 세운 뒤 계획 바이트를 돌려준다.
    /// 요청을 읽는 스레드(이 함수를 부른 스레드)와 계획을 도는 스레드를 따로 둔다. 계획 도중에 취소가 오면 그 계획을 멈춘다.
    /// 계획은 한 번에 하나만 돌고, 겹쳐 온 요청은 줄을 선다. 들어오는 줄이 닫히면(게임이 끝나면) 돌던 계획을 멈추고 돌아간다.
    /// 데울 판을 받으면(설계 §14 C-2a) 인사 뒤 요청이 없는 동안 그 판들로 계획을 한 번씩 돌려 둔다. .NET은 메서드를 처음에는 대충
    /// 컴파일하고 자주 불리면 다시 컴파일하므로, 막 뜬 프로세스의 첫 계획이 몇 배 느리다. 미리 돌려 두면 진짜 첫 계획이 빠르다.
    /// 형식을 공개로 둔 까닭은 계획 프로그램(다른 어셈블리)이 부르기 때문이다.
    /// </summary>
    public static class PlannerRemoteHost
    {
        /// <summary>계획 프로그램의 일꾼 수 위쪽 끝(설계 OP5). 게임 안 기본값의 위쪽 끝(2)과는 따로다.</summary>
        public const int MaxWorkers = 6;

        /// <summary>논리 코어 수에서 계획 프로그램의 일꾼 수를 정한다: 논리 코어 ÷ 2 − 1, 최소 1, 최대 <see cref="MaxWorkers"/>.</summary>
        public static int DefaultWorkers(int logicalCores) => Math.Max(1, Math.Min(MaxWorkers, logicalCores / 2 - 1));

        /// <summary>
        /// 데우는 판 하나를 이 프로그램이 읽을 수 있는지 본다(빌드 스크립트의 확인용, 설계 §14.10). 읽을 수 있으면 null, 아니면 까닭이다.
        /// 판 바이트는 Core 형식의 필드 이름에 묶여 있어서, 소스가 바뀌어 꼴이 달라지면 읽지 못한다. 그러면 데우기가 조용히 빠진다.
        /// </summary>
        public static string WarmBoardProblem(byte[] board)
        {
            try
            {
                var root = PlannerBoardCodec.Read(board) as object[];
                if (root == null || root.Length != 3 || !(root[0] is CombatCommandInput) || !(root[1] is IReadOnlyList<IMovementTileRule>) ||
                    !(root[2] is EnemyTurnPlannerStyle))
                    return "판·규칙·성향 셋이 아닙니다.";
                return null;
            }
            catch (Exception exception)
            {
                return exception.GetType().Name + ": " + exception.Message;
            }
        }

        /// <summary>
        /// 이쪽의 소스 지문(게임과 같은 소스인지 견주는 값). 네이티브 DLL(LLMTest/core_port/planner_native)이 게임에 알려 주려고 부른다.
        /// </summary>
        public static string SourceFingerprint() => PlannerRemoteProtocol.Fingerprint();

        /// <summary>
        /// 판 바이트 하나를 계획 바이트로: 판을 되살려 계획을 세우고 그 계획을 바이트로 바꾼다. 계획 프로그램의 요청 처리와
        /// 네이티브 DLL(LLMTest/docs/2026-12-05-planner-il2cpp-deploy-design.md §13 PN2)이 같은 것을 부른다.
        /// workers가 0 이하면 이 PC의 논리 코어 수로 정한다. 취소되면 취소 예외를 던지고, 판을 읽지 못하면 그 예외가 그대로 나간다.
        /// 시간은 밀리초다(판 되살리기, 계획, 계획을 바이트로).
        /// </summary>
        public static byte[] PlanBytes(byte[] board, int workers, CancellationToken cancel, out double readMs, out double planMs, out double writeMs)
        {
            if (workers <= 0) workers = DefaultWorkers(Environment.ProcessorCount);
            var watch = Stopwatch.StartNew();
            var root = (object[])PlannerBoardCodec.Read(board);
            readMs = watch.Elapsed.TotalMilliseconds;
            watch.Restart();
            EnemyTurnPlan plan = null;
            foreach (var _ in EnemyTurnPlanner.Plan((CombatCommandInput)root[0], (IReadOnlyList<IMovementTileRule>)root[1], null,
                         value => plan = value, (EnemyTurnPlannerStyle)root[2], workers, cancel))
                cancel.ThrowIfCancellationRequested();
            planMs = watch.Elapsed.TotalMilliseconds;
            watch.Restart();
            byte[] bytes = PlannerBoardCodec.Write(plan);
            writeMs = watch.Elapsed.TotalMilliseconds;
            return bytes;
        }

        /// <summary>
        /// 들어오는 줄이 닫힐 때까지 요청을 받는다. workers가 0 이하면 이 PC의 논리 코어 수로 정한다.
        /// log에는 진단 글만 쓴다(나가는 줄에는 틀만 쓴다). 돌려주는 값은 프로세스 종료 값이다(늘 0).
        /// warmBoards가 null이 아니면 데운다: 판마다 계획을 한 번 돌리고 결과는 버린다. 끝나면(또는 그만두면) "데움" 틀을 보낸다.
        /// 데우는 도중에 진짜 요청이 오면 데우던 계획을 멈추고 남은 판을 버린 뒤 그 요청을 바로 계획한다. 판을 읽지 못하면(소스가 바뀌어
        /// 꼴이 달라졌으면) 데우기만 그만둔다. null이면 데우지 않고 "데움" 틀도 보내지 않는다(전과 같다).
        /// </summary>
        public static int Run(Stream input, Stream output, TextWriter log, int workers, IReadOnlyList<byte[]> warmBoards = null)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (output == null) throw new ArgumentNullException(nameof(output));
            if (workers <= 0) workers = DefaultWorkers(Environment.ProcessorCount);
            var culture = CultureInfo.InvariantCulture;
            var sending = new object();
            var state = new object();
            var cancelled = new HashSet<int>();
            var queue = new BlockingCollection<KeyValuePair<int, byte[]>>();
            int running = -1;
            CancellationTokenSource runningCancel = null;
            CancellationTokenSource warmCancel = null;

            void Send(PlannerRemoteKind kind, int id, byte[] body)
            {
                lock (sending) PlannerRemoteProtocol.Write(output, kind, id, body);
            }

            void Warm()
            {
                var watch = Stopwatch.StartNew();
                int planned = 0;
                bool interrupted = false;
                string problem = warmBoards.Count == 0 ? "no warm boards" : "";
                foreach (byte[] board in warmBoards)
                {
                    var cancel = new CancellationTokenSource();
                    lock (state) warmCancel = cancel;
                    try
                    {
                        // 취소 신호를 걸어 둔 뒤에 확인한다. 읽는 스레드는 요청을 줄에 넣은 다음 이 신호를 누르므로,
                        // 이 순서라야 그 사이에 온 요청을 놓치지 않는다(이미 줄에 있거나, 신호가 눌린다).
                        if (queue.Count > 0 || queue.IsAddingCompleted)
                        {
                            interrupted = true;
                            break;
                        }
                        var root = (object[])PlannerBoardCodec.Read(board);
                        foreach (var _ in EnemyTurnPlanner.Plan((CombatCommandInput)root[0], (IReadOnlyList<IMovementTileRule>)root[1], null,
                                     value => { }, (EnemyTurnPlannerStyle)root[2], workers, cancel.Token))
                            cancel.Token.ThrowIfCancellationRequested();
                        planned++;
                    }
                    catch (OperationCanceledException)
                    {
                        interrupted = true;
                        break;
                    }
                    catch (Exception exception)
                    {
                        // 판을 읽지 못했거나 계획이 실패했다. 데우기만 그만둔다. 요청은 그대로 받는다.
                        problem = exception.GetType().Name + ": " + exception.Message;
                        break;
                    }
                    finally
                    {
                        lock (state) warmCancel = null;
                        cancel.Dispose();
                    }
                }
                double milliseconds = watch.Elapsed.TotalMilliseconds;
                log?.WriteLine("warmed " + planned.ToString(culture) + " of " + warmBoards.Count.ToString(culture) + " in " +
                               milliseconds.ToString("F0", culture) + " ms" + (interrupted ? ", interrupted" : "") +
                               (problem.Length > 0 ? ", problem: " + problem : ""));
                try
                {
                    Send(PlannerRemoteKind.Warmed, PlannerRemoteProtocol.WarmedId,
                        PlannerRemoteProtocol.WarmedBody(planned, warmBoards.Count, interrupted, milliseconds, problem));
                }
                catch (Exception)
                {
                    // 나가는 줄이 닫혔으면(게임이 끝났으면) 알릴 곳이 없다.
                }
            }

            void Work()
            {
                if (warmBoards != null) Warm();
                foreach (var request in queue.GetConsumingEnumerable())
                {
                    int id = request.Key;
                    var cancel = new CancellationTokenSource();
                    lock (state)
                    {
                        if (cancelled.Remove(id))
                        {
                            cancel.Dispose();
                            continue;
                        }
                        running = id;
                        runningCancel = cancel;
                    }
                    try
                    {
                        byte[] bytes = PlanBytes(request.Value, workers, cancel.Token, out double readMs, out double planMs, out double writeMs);
                        Send(PlannerRemoteKind.PlanReply, id, PlannerRemoteProtocol.ReplyBody(readMs, planMs, writeMs, bytes));
                        log?.WriteLine("plan " + id.ToString(culture) + " read " + readMs.ToString("F1", culture) + " plan " + planMs.ToString("F0", culture) +
                                       " write " + writeMs.ToString("F1", culture) + " bytes " + bytes.Length.ToString(culture));
                    }
                    catch (OperationCanceledException)
                    {
                        log?.WriteLine("cancelled " + id.ToString(culture));
                    }
                    catch (Exception exception)
                    {
                        log?.WriteLine("error " + id.ToString(culture) + " " + exception);
                        try
                        {
                            Send(PlannerRemoteKind.Error, id, PlannerRemoteProtocol.ErrorBody(exception.GetType().Name + ": " + exception.Message));
                        }
                        catch (Exception)
                        {
                            // 나가는 줄이 닫혔으면(게임이 끝났으면) 알릴 곳이 없다. 읽는 쪽이 곧 줄이 닫힌 것을 보고 끝낸다.
                        }
                    }
                    finally
                    {
                        lock (state)
                        {
                            running = -1;
                            runningCancel = null;
                            cancelled.Remove(id);
                        }
                        cancel.Dispose();
                    }
                }
            }

            Send(PlannerRemoteKind.Hello, 0,
                PlannerRemoteProtocol.HelloBody(PlannerRemoteProtocol.Fingerprint(), workers, RuntimeInformation.FrameworkDescription));
            log?.WriteLine("hello workers " + workers.ToString(culture) + " fingerprint " + PlannerRemoteProtocol.Fingerprint());
            var worker = new Thread(Work) { IsBackground = true, Name = "planner-host" };
            worker.Start();
            try
            {
                while (PlannerRemoteProtocol.Read(input, out PlannerRemoteKind kind, out int id, out byte[] body))
                {
                    if (kind == PlannerRemoteKind.Plan)
                    {
                        queue.Add(new KeyValuePair<int, byte[]>(id, body));
                        // 데우는 중이면 멈춘다. 진짜 요청이 먼저다.
                        lock (state) warmCancel?.Cancel();
                    }
                    else if (kind == PlannerRemoteKind.Cancel)
                    {
                        lock (state)
                        {
                            if (running == id) runningCancel?.Cancel();
                            else cancelled.Add(id);
                        }
                    }
                }
            }
            catch (Exception exception)
            {
                log?.WriteLine("reader stopped: " + exception.Message);
            }
            finally
            {
                queue.CompleteAdding();
                lock (state)
                {
                    runningCancel?.Cancel();
                    warmCancel?.Cancel();
                }
            }
            worker.Join(3000);
            return 0;
        }
    }
}
