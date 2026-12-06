using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyPlanner;

namespace ProjectL.Research.PlannerNative
{
    /// <summary>
    /// 연구용 계획 DLL이 내보내는 C 꼴 함수들(LLMTest/docs/2026-12-05-planner-il2cpp-deploy-design.md §13 PN3).
    /// 게임(Unity의 Mono나 IL2CPP)이 P/Invoke로 부른다. 본체는 계획 AI 폴더의 <see cref="PlannerRemoteHost.PlanBytes"/>다.
    /// <para>
    /// 약속: 어느 함수도 예외를 밖으로 내보내지 않는다. NativeAOT에서 잡지 못한 예외는 프로세스(게임)를 Windows 시스템 오류 창과 함께
    /// 끝낸다(같은 문서 §11). 그래서 모든 함수가 예외를 잡아 음수 값으로 돌려주고, 까닭은 <c>planner_last_error</c>로 읽게 한다.
    /// </para>
    /// 돌려주는 값: 0 이상은 성공(바이트 수 등), -1 오류, -2 취소됨, -3 받는 버퍼가 작음.
    /// </summary>
    internal static unsafe class Exports
    {
        private const int CodeError = -1;
        private const int CodeCancelled = -2;
        private const int CodeTooSmall = -3;

        /// <summary>도는 계획의 취소 신호(요청 번호별).</summary>
        private static readonly ConcurrentDictionary<int, CancellationTokenSource> Running = new ConcurrentDictionary<int, CancellationTokenSource>();
        /// <summary>계획이 시작되기 전에 취소가 먼저 온 요청 번호. 그 번호의 계획은 시작하자마자 멈춘다.</summary>
        private static readonly ConcurrentDictionary<int, byte> CancelledEarly = new ConcurrentDictionary<int, byte>();

        /// <summary>이 스레드에서 마지막으로 실패한 까닭.</summary>
        [ThreadStatic] private static string _lastError;

        /// <summary>소스 지문을 UTF-8로 buffer에 쓴다. 돌려주는 값은 전체 바이트 수다(capacity보다 크면 잘린 것이다).</summary>
        [UnmanagedCallersOnly(EntryPoint = "planner_fingerprint")]
        public static int Fingerprint(byte* buffer, int capacity)
        {
            try
            {
                return Put(PlannerRemoteHost.SourceFingerprint(), buffer, capacity);
            }
            catch (Exception exception)
            {
                return Fail(exception);
            }
        }

        /// <summary>
        /// 판 바이트를 받아 계획을 세우고 계획 바이트를 output에 쓴다. 돌려주는 값은 쓴 바이트 수다.
        /// workers가 0 이하면 이 PC의 논리 코어 수로 정한다. timesMs가 null이 아니면 시간 셋(판 되살리기, 계획, 계획을 바이트로)을 적는다.
        /// 다른 스레드에서 같은 requestId로 <c>planner_cancel</c>을 부르면 멈추고 -2를 돌려준다.
        /// </summary>
        [UnmanagedCallersOnly(EntryPoint = "planner_plan")]
        public static int Plan(byte* board, int boardLength, int workers, int requestId, byte* output, int outputCapacity, double* timesMs)
        {
            CancellationTokenSource cancel = null;
            bool registered = false;
            try
            {
                if (board == null || boardLength <= 0 || output == null || outputCapacity <= 0)
                {
                    _lastError = "bad arguments";
                    return CodeError;
                }
                var bytes = new byte[boardLength];
                Marshal.Copy((IntPtr)board, bytes, 0, boardLength);
                cancel = new CancellationTokenSource();
                registered = Running.TryAdd(requestId, cancel);
                if (!registered)
                {
                    _lastError = "the request id is already running: " + requestId;
                    return CodeError;
                }
                // 번호를 올려 둔 뒤에 "먼저 온 취소"를 본다. 취소하는 쪽은 그 목록에 먼저 적고 도는 계획을 찾으므로 어느 순서로 와도 놓치지 않는다.
                if (CancelledEarly.TryRemove(requestId, out _)) cancel.Cancel();
                byte[] plan = PlannerRemoteHost.PlanBytes(bytes, workers, cancel.Token, out double readMs, out double planMs, out double writeMs);
                if (timesMs != null)
                {
                    timesMs[0] = readMs;
                    timesMs[1] = planMs;
                    timesMs[2] = writeMs;
                }
                if (plan.Length > outputCapacity)
                {
                    _lastError = "the output buffer is too small: the plan needs " + plan.Length + " bytes";
                    return CodeTooSmall;
                }
                Marshal.Copy(plan, 0, (IntPtr)output, plan.Length);
                return plan.Length;
            }
            catch (Exception exception)
            {
                // 취소 신호가 눌린 뒤의 예외는 취소로 본다(일꾼들이 던진 취소 예외가 묶여 올 수 있다).
                if (cancel != null && IsCancelled(cancel))
                {
                    _lastError = "cancelled";
                    return CodeCancelled;
                }
                return Fail(exception);
            }
            finally
            {
                if (registered) Running.TryRemove(requestId, out _);
                try
                {
                    cancel?.Dispose();
                }
                catch (Exception)
                {
                    // 정리하다 난 예외는 버린다.
                }
            }
        }

        /// <summary>그 번호의 계획을 멈춘다. 아직 시작하지 않았으면 시작하자마자 멈추게 적어 둔다. 늘 0을 돌려준다(실패하면 -1).</summary>
        [UnmanagedCallersOnly(EntryPoint = "planner_cancel")]
        public static int Cancel(int requestId)
        {
            try
            {
                CancelledEarly[requestId] = 0;
                if (Running.TryGetValue(requestId, out CancellationTokenSource cancel))
                {
                    try
                    {
                        cancel.Cancel();
                    }
                    catch (ObjectDisposedException)
                    {
                        // 계획이 막 끝났다.
                    }
                    CancelledEarly.TryRemove(requestId, out _);
                }
                return 0;
            }
            catch (Exception exception)
            {
                return Fail(exception);
            }
        }

        /// <summary>이 스레드에서 마지막으로 실패한 까닭을 UTF-8로 buffer에 쓴다. 돌려주는 값은 전체 바이트 수다.</summary>
        [UnmanagedCallersOnly(EntryPoint = "planner_last_error")]
        public static int LastError(byte* buffer, int capacity)
        {
            try
            {
                return Put(_lastError ?? "", buffer, capacity);
            }
            catch (Exception)
            {
                return CodeError;
            }
        }

        private static bool IsCancelled(CancellationTokenSource cancel)
        {
            try
            {
                return cancel.IsCancellationRequested;
            }
            catch (ObjectDisposedException)
            {
                return false;
            }
        }

        private static int Fail(Exception exception)
        {
            try
            {
                _lastError = exception.GetType().Name + ": " + exception.Message;
            }
            catch (Exception)
            {
                _lastError = "error";
            }
            return CodeError;
        }

        private static int Put(string text, byte* buffer, int capacity)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text ?? "");
            if (buffer != null && capacity > 0) Marshal.Copy(bytes, 0, (IntPtr)buffer, Math.Min(bytes.Length, capacity));
            return bytes.Length;
        }
    }
}
