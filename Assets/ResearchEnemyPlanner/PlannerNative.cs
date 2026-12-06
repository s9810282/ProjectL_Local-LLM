using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat.EnemyAi;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyPlanner
{
    /// <summary>
    /// 연구용(LLMTest/docs/2026-12-05-planner-il2cpp-deploy-design.md §13 PN4): 게임 쪽에서 계획 계산을 네이티브 DLL에 맡긴다.
    /// DLL은 같은 계획 AI 소스를 .NET의 NativeAOT로 미리 기계어로 만든 것이다(LLMTest/core_port/planner_native). 프로세스를 띄우지 않고
    /// 함수처럼 부르므로 IL2CPP 빌드에서도 같은 길을 쓸 수 있다(게임 밖 계획 <see cref="PlannerRemote"/>는 프로세스를 띄워야 해서 IL2CPP에서 안 된다).
    /// 실행 인자 <c>-researchPlannerNative DLL경로</c>가 있을 때만 켜진다. 인자가 없으면 이 형식의 코드는 돌지 않는다.
    /// 계획을 도는 일 스레드(<c>EnemyTurnPlanner.Run</c>)가 <see cref="TryPlan"/>을 먼저 부르고, null이 오면 그 자리에서 지금처럼 계산한다.
    /// - 계획이 처음 필요할 때 DLL을 올리고 소스 지문을 묻는다. 이쪽과 다르면 끈다(두 쪽의 Core 소스나 컴파일 조건이 어긋난 것).
    /// - 파일이 없음, 올리지 못함, 오류 값, 시간 넘김 가운데 하나라도 일어나면 이 실행 동안 끄고 null을 돌려준다(게임 밖 계획과 같은 규칙).
    /// - 세션이 버려지면(취소 신호) DLL의 취소 함수를 부르고 취소 예외를 던진다.
    /// 인자 값이 <c>on</c>이면 파일을 따로 올리지 않고 실행기가 이름으로 찾게 둔다(Unity 빌드의 Plugins 폴더에 넣었을 때).
    /// 추가 인자: <c>-researchPlannerNativeLog 파일</c>(요청마다 시간을 적는다), <c>-researchPlannerNativeWorkers N</c>(DLL의 일꾼 수.
    /// 없으면 이 PC의 논리 코어 수로 정한다).
    /// Windows 전용이다(DLL을 경로로 올릴 때 kernel32를 쓴다). <c>unsafe</c> 코드는 쓰지 않는다.
    /// </summary>
    internal static class PlannerNative
    {
        internal const string LibraryArgument = "-researchPlannerNative";
        internal const string LogArgument = "-researchPlannerNativeLog";
        internal const string WorkersArgument = "-researchPlannerNativeWorkers";

        /// <summary>계획 하나의 시간 상한. 넘으면 DLL의 계획을 취소하고 게임 안에서 계산한다(게임 밖 계획의 기본값과 같다).</summary>
        internal const int TimeoutMilliseconds = 30000;

        /// <summary>DLL 이름. 점을 넣지 않는다(점이 있으면 실행기가 이름으로 찾을 때 .dll이 붙지 않을 수 있다).</summary>
        private const string LibraryName = "ProjectLPlannerNative";
        /// <summary>계획 바이트를 받을 버퍼 크기. 계획은 3KB쯤이다.</summary>
        private const int OutputCapacity = 1 << 20;
        private const int CodeCancelled = -2;

        [DllImport(LibraryName)]
        private static extern int planner_fingerprint([In, Out] byte[] buffer, int capacity);

        [DllImport(LibraryName)]
        private static extern int planner_plan([In] byte[] board, int boardLength, int workers, int requestId, [In, Out] byte[] output, int outputCapacity,
            [In, Out] double[] timesMs);

        [DllImport(LibraryName)]
        private static extern int planner_cancel(int requestId);

        [DllImport(LibraryName)]
        private static extern int planner_last_error([In, Out] byte[] buffer, int capacity);

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryW(string path);

        private static readonly string LibraryPath = Argument(LibraryArgument);
        private static readonly string LogPath = Argument(LogArgument);
        private static readonly object Gate = new object();

        private static volatile bool _disabled;
        private static string _reason;
        private static bool _ready;
        private static int _nextId;
        private static int _workers;
        private static int _nativePlans;

        /// <summary>실행 인자가 있고 아직 꺼지지 않았는지. 인자가 없으면 늘 false다.</summary>
        internal static bool Enabled => LibraryPath != null && !_disabled;

        /// <summary>DLL이 세운 계획 수(측정용).</summary>
        internal static int NativePlans => _nativePlans;

        /// <summary>지금 상태를 한 줄로(측정용).</summary>
        internal static string Status =>
            LibraryPath == null ? "off (no argument)"
            : _disabled ? "disabled: " + _reason
            : !_ready ? "on (not started)"
            : "on (library workers " + _workers.ToString(CultureInfo.InvariantCulture) + ", plans " + _nativePlans.ToString(CultureInfo.InvariantCulture) + ")";

        /// <summary>
        /// 계획 하나를 DLL에 맡긴다. 안 되면 null이다(부르는 쪽이 그 자리에서 계산한다). 취소되면 취소 예외를 던진다.
        /// 한 번에 하나만 돈다. 일 스레드에서 부른다(메인 스레드가 아니다).
        /// </summary>
        internal static EnemyTurnPlan TryPlan(CombatCommandInput input, IReadOnlyList<IMovementTileRule> rules, EnemyTurnPlannerStyle style,
            CancellationToken cancel)
        {
            if (!Enabled) return null;
            lock (Gate)
            {
                if (!Enabled) return null;
                try
                {
                    var culture = CultureInfo.InvariantCulture;
                    var watch = Stopwatch.StartNew();
                    if (!_ready && !Start()) return null;
                    double startMs = watch.Elapsed.TotalMilliseconds;

                    watch.Restart();
                    byte[] board = PlannerBoardCodec.Write(new object[] { input, rules, style ?? EnemyTurnPlannerStyle.Default });
                    double writeMs = watch.Elapsed.TotalMilliseconds;

                    watch.Restart();
                    byte[] bytes = PlanBytes(board, cancel, out double[] times, out string problem);
                    double callMs = watch.Elapsed.TotalMilliseconds;
                    if (bytes == null)
                    {
                        Disable(problem);
                        return null;
                    }
                    watch.Restart();
                    var plan = (EnemyTurnPlan)PlannerBoardCodec.Read(bytes);
                    double readMs = watch.Elapsed.TotalMilliseconds;
                    _nativePlans++;
                    Log("plan " + _nextId.ToString(culture) + " boardBytes " + board.Length.ToString(culture) + " startMs " + startMs.ToString("F0", culture) +
                        " writeMs " + writeMs.ToString("F1", culture) + " callMs " + callMs.ToString("F0", culture) +
                        " libReadMs " + times[0].ToString("F1", culture) + " libPlanMs " + times[1].ToString("F0", culture) +
                        " libWriteMs " + times[2].ToString("F1", culture) + " planBytes " + bytes.Length.ToString(culture) +
                        " readMs " + readMs.ToString("F1", culture) + " libWorkers " + _workers.ToString(culture));
                    return plan;
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    // 어디서 났는지 로그에 남긴다(IL2CPP 빌드에서는 걷어내기 때문에 게임 쪽 판 옮기기가 실패할 수 있다).
                    Log("exception: " + exception);
                    Disable(exception.GetType().Name + ": " + exception.Message);
                    return null;
                }
            }
        }

        /// <summary>
        /// 판 바이트 하나를 DLL에 넘겨 계획 바이트를 받는다. DLL이 올라와 있어야 한다(<see cref="TryPlan"/>이 올린다. 측정 도구는
        /// <see cref="EnsureStarted"/>를 먼저 부른다). 되면 계획 바이트, 취소 신호로 멈췄으면 취소 예외, 그 밖에는 null이고 problem에 까닭이 든다.
        /// timesMs는 DLL이 잰 시간 셋(판 되살리기, 계획, 계획을 바이트로)이다. 이 함수는 연결을 끄지 않는다(끄는 일은 부르는 쪽이 정한다).
        /// </summary>
        internal static byte[] PlanBytes(byte[] board, CancellationToken cancel, out double[] timesMs, out string problem)
        {
            timesMs = new double[3];
            problem = null;
            cancel.ThrowIfCancellationRequested();
            int id = Interlocked.Increment(ref _nextId);
            var output = new byte[OutputCapacity];
            bool timedOut = false;
            int code;
            // 취소 신호나 시간 상한이 오면 DLL의 취소 함수를 부른다. DLL은 그 번호의 계획을 멈추고 취소 값을 돌려준다.
            using (cancel.Register(() => CancelQuietly(id)))
            using (new Timer(_ =>
                   {
                       timedOut = true;
                       CancelQuietly(id);
                   }, null, TimeoutMilliseconds, Timeout.Infinite))
            {
                code = planner_plan(board, board.Length, _workers, id, output, output.Length, timesMs);
            }
            if (code >= 0)
            {
                var plan = new byte[code];
                Buffer.BlockCopy(output, 0, plan, 0, code);
                return plan;
            }
            if (code == CodeCancelled && cancel.IsCancellationRequested && !timedOut) throw new OperationCanceledException(cancel);
            problem = timedOut ? "timed out after " + TimeoutMilliseconds.ToString(CultureInfo.InvariantCulture) + " ms"
                : "library error " + code.ToString(CultureInfo.InvariantCulture) + ": " + LastError();
            return null;
        }

        /// <summary>DLL을 올리고 소스 지문을 견준다(아직 안 했으면). 안 되면 끄고 false다. 측정 도구가 <see cref="PlanBytes"/>를 바로 부르기 전에 쓴다.</summary>
        internal static bool EnsureStarted()
        {
            if (!Enabled) return false;
            lock (Gate)
            {
                if (!Enabled) return false;
                try
                {
                    return _ready || Start();
                }
                catch (Exception exception)
                {
                    Disable(exception.GetType().Name + ": " + exception.Message);
                    return false;
                }
            }
        }

        /// <summary>
        /// 연구용 자체 점검(LLMTest/docs/2026-12-05-planner-il2cpp-deploy-design.md §19 DP2). 저장된 판(<c>board_NN.bin</c>)과 그때의 계획 기록
        /// (같은 이름의 <c>.txt</c>)으로, 게임이 전투에서 하는 걸음(판을 바이트로 → DLL → 계획 되살리기)을 그대로 밟아 계획이 기록과 같은지 본다.
        /// 출시 조건 빌드에는 전투로 바로 들어가는 개발 진입이 없어 자동 재생으로 전투를 돌릴 수 없다. 그래서 게임이 시작할 때 이 함수를 불러
        /// DLL이 올라가는지, 소스 지문이 맞는지, 걷어내기를 거친 이 실행기의 판 옮기기가 되는지, 계획이 같은지를 본다.
        /// folder와 그 바로 아래 폴더들에서 판을 찾는다. 결과는 resultPath에 글로 적는다(첫 줄이 <c>status=</c>). 예외를 밖으로 내보내지 않는다.
        /// 일 스레드에서 부른다(Runtime/ResearchPlannerSelfCheck.cs). 이 함수는 람다·LINQ를 쓰지 않는다(컴파일러가 만드는 형식이 늘면 소스 지문이 바뀐다).
        /// </summary>
        internal static void SelfCheck(string folder, string resultPath)
        {
            var culture = CultureInfo.InvariantCulture;
            var lines = new List<string>();
            int boards = 0, same = 0, problems = 0;
            double planSum = 0, tripSum = 0;
            string status;
            try
            {
                lines.Add("runtime " + RuntimeInformation.FrameworkDescription);
                lines.Add("fingerprint of the game side " + PlannerRemoteProtocol.Fingerprint());
                var watch = Stopwatch.StartNew();
                bool started = EnsureStarted();
                lines.Add("library " + (started ? "ready" : "NOT ready") + " after " + watch.Elapsed.TotalMilliseconds.ToString("F0", culture) + " ms: " + Status);
                if (!started)
                {
                    status = "not-started";
                }
                else
                {
                    var files = new List<string>(Directory.GetFiles(folder, "board_*.bin"));
                    foreach (string sub in Directory.GetDirectories(folder)) files.AddRange(Directory.GetFiles(sub, "board_*.bin"));
                    files.Sort(StringComparer.Ordinal);
                    foreach (string file in files)
                    {
                        boards++;
                        string label = Path.GetFileName(Path.GetDirectoryName(file)) + "/" + Path.GetFileNameWithoutExtension(file);
                        try
                        {
                            byte[] stored = File.ReadAllBytes(file);
                            var expected = new List<string>();
                            foreach (string line in File.ReadAllLines(Path.ChangeExtension(file, ".txt")))
                                if (line.Length > 0 && !line.StartsWith("# ", StringComparison.Ordinal)) expected.Add(line);

                            watch.Restart();
                            var root = (object[])PlannerBoardCodec.Read(stored);
                            double loadMs = watch.Elapsed.TotalMilliseconds;
                            watch.Restart();
                            byte[] board = PlannerBoardCodec.Write(new object[] { root[0], root[1], root[2] });
                            double writeMs = watch.Elapsed.TotalMilliseconds;
                            bool rewrite = stored.Length == board.Length;
                            for (int index = 0; rewrite && index < stored.Length; index++)
                                if (stored[index] != board[index]) rewrite = false;

                            watch.Restart();
                            byte[] bytes = PlanBytes(board, CancellationToken.None, out double[] times, out string problem);
                            double callMs = watch.Elapsed.TotalMilliseconds;
                            if (bytes == null)
                            {
                                problems++;
                                lines.Add("board " + label + " NO PLAN: " + problem);
                                continue;
                            }
                            watch.Restart();
                            var plan = (EnemyTurnPlan)PlannerBoardCodec.Read(bytes);
                            double readMs = watch.Elapsed.TotalMilliseconds;
                            _nativePlans++;

                            List<string> got = PlannerBoardDump.PlanLines(plan);
                            bool counts = got.Count > 0 && expected.Count > 0 && got[0] == expected[0];
                            bool decisions = got.Count == expected.Count && got.Count > 1;
                            for (int index = 1; decisions && index < got.Count; index++)
                                if (got[index] != expected[index]) decisions = false;
                            if (decisions) same++;
                            else problems++;
                            planSum += times[1];
                            tripSum += writeMs + callMs + readMs;
                            lines.Add("board " + label + " bytes " + board.Length.ToString(culture) + " rewrite " + (rewrite ? "same" : "DIFF") +
                                      " loadMs " + loadMs.ToString("F1", culture) + " writeMs " + writeMs.ToString("F1", culture) +
                                      " callMs " + callMs.ToString("F0", culture) + " libPlanMs " + times[1].ToString("F0", culture) +
                                      " readMs " + readMs.ToString("F1", culture) + " decisions " + (decisions ? "same" : "DIFF") +
                                      " counts " + (counts ? "same" : "DIFF"));
                        }
                        catch (Exception exception)
                        {
                            problems++;
                            lines.Add("board " + label + " ERROR " + exception.GetType().Name + ": " + exception.Message);
                            Log("selfcheck exception at " + label + ": " + exception);
                        }
                    }
                    if (boards == 0) problems++;
                    status = problems == 0 ? "ok" : "problems";
                }
            }
            catch (Exception exception)
            {
                status = "failed";
                lines.Add("ERROR " + exception);
            }
            lines.Insert(0, "status=" + status + " boards=" + boards.ToString(culture) + " same=" + same.ToString(culture) +
                            " problems=" + problems.ToString(culture));
            lines.Add("library plan ms sum " + planSum.ToString("F0", culture) + ", round trip ms sum " + tripSum.ToString("F0", culture) +
                      ", status at end: " + Status);
            Log("selfcheck " + lines[0]);
            try
            {
                string temporary = resultPath + ".tmp";
                File.WriteAllText(temporary, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
                if (File.Exists(resultPath)) File.Delete(resultPath);
                File.Move(temporary, resultPath);
            }
            catch (Exception)
            {
                // 적지 못하면 기다리는 쪽이 시간 초과로 안다.
            }
        }

        /// <summary>DLL을 올리고 소스 지문을 견준다. 안 되면 끄고 false다. 잠금 안에서 부른다.</summary>
        private static bool Start()
        {
            var culture = CultureInfo.InvariantCulture;
            // 경로를 받았으면 그 파일을 먼저 올린다. 같은 이름의 모듈이 올라와 있으면 아래 함수들이 그것에 묶인다.
            // "on"이면 실행기가 이름으로 찾는다(Unity 빌드의 Plugins 폴더).
            if (!string.Equals(LibraryPath, "on", StringComparison.OrdinalIgnoreCase))
            {
                string full = Path.GetFullPath(LibraryPath);
                if (!File.Exists(full))
                {
                    Disable("library file not found: " + LibraryPath);
                    return false;
                }
                if (LoadLibraryW(full) == IntPtr.Zero)
                {
                    Disable("the library could not be loaded (error " + Marshal.GetLastWin32Error().ToString(culture) + "): " + LibraryPath);
                    return false;
                }
            }
            var buffer = new byte[256];
            int length = planner_fingerprint(buffer, buffer.Length);
            if (length <= 0 || length > buffer.Length)
            {
                Disable("the library did not give its source fingerprint (code " + length.ToString(culture) + "): " + LastError());
                return false;
            }
            string fingerprint = Encoding.UTF8.GetString(buffer, 0, length);
            if (fingerprint != PlannerRemoteProtocol.Fingerprint())
            {
                Disable("source fingerprint differs: game " + PlannerRemoteProtocol.Fingerprint() + ", library " + fingerprint);
                return false;
            }
            _workers = int.TryParse(Argument(WorkersArgument), NumberStyles.Integer, culture, out int given) && given > 0
                ? given
                : PlannerRemoteHost.DefaultWorkers(Environment.ProcessorCount);
            _ready = true;
            Log("hello library " + LibraryPath + " workers " + _workers.ToString(culture) + " fingerprint " + fingerprint);
            return true;
        }

        private static void CancelQuietly(int id)
        {
            try
            {
                planner_cancel(id);
            }
            catch (Exception)
            {
                // 취소를 전하지 못하면 계획이 끝까지 돈다. 부른 쪽은 돌아온 값을 버린다.
            }
        }

        private static string LastError()
        {
            try
            {
                var buffer = new byte[2048];
                int length = planner_last_error(buffer, buffer.Length);
                return length <= 0 ? "(no message)" : Encoding.UTF8.GetString(buffer, 0, Math.Min(length, buffer.Length));
            }
            catch (Exception exception)
            {
                return "(message not read: " + exception.GetType().Name + ")";
            }
        }

        /// <summary>이 실행 동안 DLL 계획을 끈다.</summary>
        private static void Disable(string reason)
        {
            _reason = reason;
            _disabled = true;
            Log("disabled: " + reason);
        }

        private static void Log(string line)
        {
            if (LogPath == null) return;
            try
            {
                File.AppendAllText(LogPath, DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " " + line + "\n", new UTF8Encoding(false));
            }
            catch (Exception)
            {
                // 적지 못해도 게임은 계속 돈다.
            }
        }

        private static string Argument(string name)
        {
            try
            {
                var arguments = Environment.GetCommandLineArgs();
                for (int index = 0; index + 1 < arguments.Length; index++)
                    if (string.Equals(arguments[index], name, StringComparison.OrdinalIgnoreCase))
                        return arguments[index + 1];
            }
            catch (NotSupportedException)
            {
                // 실행 인자를 읽을 수 없는 실행기에서는 켜지 않는다.
            }
            return null;
        }
    }
}
