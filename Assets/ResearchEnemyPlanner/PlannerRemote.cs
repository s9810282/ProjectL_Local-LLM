using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat.EnemyAi;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyPlanner
{
    /// <summary>
    /// 연구용(LLMTest/docs/2026-12-03-planner-out-of-process-design.md C-1b): 게임 쪽에서 계획 계산을 게임 밖 계획 프로그램에 맡긴다.
    /// 실행 인자 <c>-researchPlannerHost 프로그램경로</c>가 있을 때만 켜진다. 인자가 없으면 이 형식의 코드는 돌지 않는다.
    /// 계획을 도는 일 스레드(<c>EnemyTurnPlanner.Run</c>)가 <see cref="TryPlan"/>을 먼저 부르고, null이 오면 그 자리에서 지금처럼 계산한다.
    /// - 계획이 처음 필요할 때 프로그램을 자식 프로세스로 띄우고, 표준 입력·출력으로 틀(<see cref="PlannerRemoteProtocol"/>)을 주고받는다.
    /// - 프로그램의 인사에 든 소스 지문이 이쪽과 다르면 끈다(두 쪽의 Core 소스나 컴파일 조건이 어긋난 것).
    /// - 파일이 없음, 띄우지 못함, 오류 답, 통로 끊김, 시간 넘김 가운데 하나라도 일어나면 이 실행 동안 끄고 null을 돌려준다(설계 OP6).
    /// - 세션이 버려지면(취소 신호) 취소 틀을 보내고 취소 예외를 던진다. 프로그램은 살려 둔다.
    /// 게임이 끝나면 통로가 닫히고 프로그램은 스스로 끝난다. 프로그램은 이 프로세스의 번호도 받아, 통로가 닫히지 않아도 이 프로세스가
    /// 끝난 것을 보면 스스로 끝난다.
    /// 추가 인자: <c>-researchPlannerHostLog 파일</c>(요청마다 시간을 적는다), <c>-researchPlannerHostTimeout 밀리초</c>(시간 상한, 기본 30초).
    /// 미리 띄우기(설계 §14 C-2b): 게임이 시작할 때 연구 런타임 코드가 <see cref="Prestart"/>를 부르면 프로그램을 그때 띄우고,
    /// 프로그램은 제 옆 <c>warm</c> 폴더의 판으로 스스로 계획을 돌려 데운다. 막 뜬 프로그램의 첫 계획이 몇 배 느린 것을 첫 적 턴 전에 치른다.
    /// <c>-researchPlannerPrestart off</c>로 끄면(또는 <see cref="Prestart"/>가 불리지 않으면) 전처럼 첫 계획 요청 때 띄우고 데우지 않는다.
    /// <c>-researchPlannerWarm 폴더</c>로 데우는 판 폴더를 바꿀 수 있다.
    /// </summary>
    internal static class PlannerRemote
    {
        internal const string HostArgument = "-researchPlannerHost";
        internal const string LogArgument = "-researchPlannerHostLog";
        internal const string TimeoutArgument = "-researchPlannerHostTimeout";
        internal const string PrestartArgument = "-researchPlannerPrestart";
        internal const string WarmArgument = "-researchPlannerWarm";

        /// <summary>계획 하나의 시간 상한(설계 Q-OP6 A). 넘으면 프로그램을 끝내고 게임 안에서 계산한다.</summary>
        internal const int DefaultTimeoutMilliseconds = 30000;
        /// <summary>프로그램을 띄운 뒤 인사를 기다리는 시간.</summary>
        private const int HelloTimeoutMilliseconds = 10000;

        private static readonly string HostPath = Argument(HostArgument);
        private static readonly string LogPath = Argument(LogArgument);
        private static readonly int TimeoutMilliseconds = ReadTimeout();
        private static readonly bool PrestartOff = string.Equals(Argument(PrestartArgument), "off", StringComparison.OrdinalIgnoreCase);
        private static readonly string WarmFolder = ResolveWarmFolder();
        private static readonly object Gate = new object();

        private static volatile bool _disabled;
        private static int _prestartRequested;
        private static volatile string _warmed;
        private static string _reason;
        private static Process _process;
        private static Stream _toHost;
        private static BlockingCollection<Frame> _frames;
        private static bool _ready;
        private static int _nextId;
        private static int _hostWorkers;
        private static int _remotePlans;

        private readonly struct Frame
        {
            internal readonly PlannerRemoteKind Kind;
            internal readonly int Id;
            internal readonly byte[] Body;
            /// <summary>null이 아니면 틀이 아니라 "더 받을 수 없다"는 알림이다(통로가 닫힘, 시간 넘김).</summary>
            internal readonly string Problem;

            internal Frame(PlannerRemoteKind kind, int id, byte[] body)
            {
                Kind = kind;
                Id = id;
                Body = body;
                Problem = null;
            }

            internal Frame(string problem)
            {
                Kind = 0;
                Id = 0;
                Body = null;
                Problem = problem;
            }
        }

        /// <summary>실행 인자가 있고 아직 꺼지지 않았는지. 인자가 없으면 늘 false다.</summary>
        internal static bool Enabled => HostPath != null && !_disabled;

        /// <summary>바깥에서 세운 계획 수(측정용).</summary>
        internal static int RemotePlans => _remotePlans;

        /// <summary>지금 상태를 한 줄로(측정용).</summary>
        internal static string Status =>
            HostPath == null ? "off (no argument)"
            : _disabled ? "disabled: " + _reason
            : !_ready ? "on (not started)"
            : "on (host workers " + _hostWorkers.ToString(CultureInfo.InvariantCulture) + ", plans " + _remotePlans.ToString(CultureInfo.InvariantCulture) +
              (_warmed == null ? "" : ", " + _warmed) + ")";

        /// <summary>
        /// 계획 프로그램을 미리 띄운다(설계 §14 PW2). 게임이 시작할 때 연구 런타임 코드(<c>ResearchPlannerPrestart</c>)가 리플렉션으로 부른다.
        /// 바로 돌아간다. 일 스레드가 프로그램을 띄워 인사와 소스 지문 확인까지 하고, 데우는 판 폴더가 있으면 프로그램이 그 판으로 스스로 데운다.
        /// 실행 인자가 없거나, <c>-researchPlannerPrestart off</c>이거나, 이미 불렸으면 아무 일도 하지 않는다(그때는 전처럼 첫 계획 요청 때 띄운다).
        /// 띄우지 못하면 이 실행 동안 바깥 계획을 끈다(첫 요청 때 실패한 것과 같다). 첫 계획 요청이 띄우는 도중에 오면 끝나기를 기다린다.
        /// </summary>
        internal static void Prestart()
        {
            if (!Enabled || PrestartOff) return;
            if (Interlocked.Exchange(ref _prestartRequested, 1) != 0) return;
            new Thread(() =>
            {
                lock (Gate)
                {
                    if (!Enabled || _ready) return;
                    try
                    {
                        var watch = Stopwatch.StartNew();
                        if (Start(CancellationToken.None, true))
                            Log("prestart startMs " + watch.Elapsed.TotalMilliseconds.ToString("F0", CultureInfo.InvariantCulture));
                    }
                    catch (Exception exception)
                    {
                        Disable(exception.GetType().Name + ": " + exception.Message);
                    }
                }
            }) { IsBackground = true, Name = "planner-remote-prestart" }.Start();
        }

        /// <summary>
        /// 계획 하나를 바깥 프로그램에 맡긴다. 안 되면 null이다(부르는 쪽이 그 자리에서 계산한다). 취소되면 취소 예외를 던진다.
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
                    if (!_ready && !Start(cancel, false)) return null;
                    double startMs = watch.Elapsed.TotalMilliseconds;

                    watch.Restart();
                    byte[] board = PlannerBoardCodec.Write(new object[] { input, rules, style ?? EnemyTurnPlannerStyle.Default });
                    double writeMs = watch.Elapsed.TotalMilliseconds;

                    int id = ++_nextId;
                    watch.Restart();
                    PlannerRemoteProtocol.Write(_toHost, PlannerRemoteKind.Plan, id, board);
                    Frame answer = Wait(id, cancel, TimeoutMilliseconds);
                    double waitMs = watch.Elapsed.TotalMilliseconds;
                    if (answer.Problem != null)
                    {
                        Disable(answer.Problem);
                        return null;
                    }
                    if (answer.Kind != PlannerRemoteKind.PlanReply)
                    {
                        Disable(answer.Kind == PlannerRemoteKind.Error
                            ? "host error: " + PlannerRemoteProtocol.ParseError(answer.Body)
                            : "unexpected frame " + answer.Kind);
                        return null;
                    }
                    PlannerRemoteProtocol.ParseReply(answer.Body, out double hostRead, out double hostPlan, out double hostWrite, out byte[] bytes);
                    watch.Restart();
                    var plan = (EnemyTurnPlan)PlannerBoardCodec.Read(bytes);
                    double readMs = watch.Elapsed.TotalMilliseconds;
                    _remotePlans++;
                    Log("plan " + id.ToString(culture) + " boardBytes " + board.Length.ToString(culture) + " startMs " + startMs.ToString("F0", culture) +
                        " writeMs " + writeMs.ToString("F1", culture) + " waitMs " + waitMs.ToString("F0", culture) +
                        " hostReadMs " + hostRead.ToString("F1", culture) + " hostPlanMs " + hostPlan.ToString("F0", culture) +
                        " hostWriteMs " + hostWrite.ToString("F1", culture) + " planBytes " + bytes.Length.ToString(culture) +
                        " readMs " + readMs.ToString("F1", culture) + " hostWorkers " + _hostWorkers.ToString(culture));
                    return plan;
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    Disable(exception.GetType().Name + ": " + exception.Message);
                    return null;
                }
            }
        }

        /// <summary>
        /// 프로그램을 띄우고(아직 안 띄웠으면) 인사를 받아 소스 지문을 견준다. 안 되면 끄고 false다.
        /// warm이 true이면(미리 띄울 때만) 데우는 판 폴더를 넘긴다. 첫 계획 요청 때 띄우는 길은 넘기지 않는다(전과 같다:
        /// 요청이 바로 뒤따르므로 데워도 곧 멈춘다).
        /// </summary>
        private static bool Start(CancellationToken cancel, bool warm)
        {
            if (_process == null)
            {
                if (!File.Exists(HostPath))
                {
                    Disable("host file not found: " + HostPath);
                    return false;
                }
                // 계획 프로그램이 이 프로세스가 끝났는지 직접 지켜보게 프로세스 번호를 넘긴다(통로가 닫히는 것만 믿지 않게, 설계 §12.2).
                string arguments = "--parent " + Process.GetCurrentProcess().Id.ToString(CultureInfo.InvariantCulture);
                if (warm)
                {
                    bool found = WarmFolder != null && Directory.Exists(WarmFolder);
                    if (found) arguments += " --warm \"" + WarmFolder.TrimEnd('\\', '/') + "\"";
                    Log("warm folder " + (found ? WarmFolder : "not found: " + (WarmFolder ?? "(none)")));
                }
                var info = new ProcessStartInfo(HostPath, arguments)
                {
                    UseShellExecute = false,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    // 표준 오류는 잡지 않는다. 잡아 놓고 읽지 않으면 프로그램이 진단 글을 쓰다 막힌다.
                    RedirectStandardError = false,
                    CreateNoWindow = true
                };
                _process = Process.Start(info);
                if (_process == null)
                {
                    Disable("could not start the host");
                    return false;
                }
                _toHost = _process.StandardInput.BaseStream;
                Stream fromHost = _process.StandardOutput.BaseStream;
                var frames = new BlockingCollection<Frame>();
                _frames = frames;
                new Thread(() => ReadLoop(fromHost, frames)) { IsBackground = true, Name = "planner-remote-reader" }.Start();
            }
            Frame hello = Wait(0, cancel, HelloTimeoutMilliseconds);
            if (hello.Problem != null)
            {
                Disable("no hello: " + hello.Problem);
                return false;
            }
            if (hello.Kind != PlannerRemoteKind.Hello)
            {
                Disable("unexpected first frame " + hello.Kind);
                return false;
            }
            PlannerRemoteProtocol.ParseHello(hello.Body, out string fingerprint, out int workers, out string runtime);
            string mine = PlannerRemoteProtocol.Fingerprint();
            if (fingerprint != mine)
            {
                Disable("source fingerprint differs: game " + mine + ", host " + fingerprint);
                return false;
            }
            _hostWorkers = workers;
            _ready = true;
            Log("hello host " + HostPath + " runtime " + runtime + " workers " + workers.ToString(CultureInfo.InvariantCulture) + " fingerprint " + fingerprint);
            return true;
        }

        /// <summary>
        /// 번호가 id인 틀을 기다린다. 다른 번호의 틀(버려진 요청의 늦은 답)은 버린다. 통로가 닫히거나 시간을 넘기면 알림 틀을 돌려준다.
        /// 취소되면 취소 틀을 보내고 취소 예외를 던진다.
        /// </summary>
        private static Frame Wait(int id, CancellationToken cancel, int timeoutMilliseconds)
        {
            var watch = Stopwatch.StartNew();
            while (true)
            {
                if (cancel.IsCancellationRequested)
                {
                    try
                    {
                        if (id != 0) PlannerRemoteProtocol.Write(_toHost, PlannerRemoteKind.Cancel, id, null);
                    }
                    catch (Exception)
                    {
                        // 통로가 이미 끊겼으면 다음 요청이 그것을 본다.
                    }
                    throw new OperationCanceledException(cancel);
                }
                if (watch.ElapsedMilliseconds > timeoutMilliseconds)
                    return new Frame("timeout after " + timeoutMilliseconds.ToString(CultureInfo.InvariantCulture) + " ms");
                if (!_frames.TryTake(out Frame frame, 20)) continue;
                if (frame.Problem != null) return frame;
                if (frame.Id != id) continue;
                return frame;
            }
        }

        private static void ReadLoop(Stream fromHost, BlockingCollection<Frame> frames)
        {
            try
            {
                while (PlannerRemoteProtocol.Read(fromHost, out PlannerRemoteKind kind, out int id, out byte[] body))
                {
                    if (kind == PlannerRemoteKind.Warmed)
                    {
                        // 요청의 답이 아니다. 기다리는 쪽에 넘기지 않고 로그에만 적는다(설계 §14 PW4).
                        NoteWarmed(body);
                        continue;
                    }
                    frames.Add(new Frame(kind, id, body));
                }
                frames.Add(new Frame("pipe closed"));
            }
            catch (Exception exception)
            {
                frames.Add(new Frame("pipe closed: " + exception.Message));
            }
        }

        /// <summary>프로그램이 알려 온 데우기 결과를 적어 둔다(상태 줄과 로그). 본문을 못 읽어도 계획에는 지장이 없다.</summary>
        private static void NoteWarmed(byte[] body)
        {
            try
            {
                var culture = CultureInfo.InvariantCulture;
                PlannerRemoteProtocol.ParseWarmed(body, out int planned, out int total, out bool interrupted, out double milliseconds, out string problem);
                _warmed = "warmed " + planned.ToString(culture) + "/" + total.ToString(culture) + (interrupted ? " interrupted" : "");
                Log("warmed " + planned.ToString(culture) + " of " + total.ToString(culture) + " ms " + milliseconds.ToString("F0", culture) +
                    (interrupted ? " interrupted" : "") + (problem.Length > 0 ? " problem " + problem : ""));
            }
            catch (Exception exception)
            {
                Log("warmed frame not read: " + exception.Message);
            }
        }

        /// <summary>데우는 판 폴더: 실행 인자로 준 폴더, 없으면 계획 프로그램 실행 파일 옆의 <c>warm</c>. 있는지는 띄울 때 본다.</summary>
        private static string ResolveWarmFolder()
        {
            try
            {
                string given = Argument(WarmArgument);
                if (given != null) return given;
                if (HostPath == null) return null;
                string folder = Path.GetDirectoryName(Path.GetFullPath(HostPath));
                return folder == null ? null : Path.Combine(folder, "warm");
            }
            catch (Exception)
            {
                // 경로가 이상하면 데우지 않는다.
                return null;
            }
        }

        /// <summary>이 실행 동안 바깥 계획을 끈다. 프로그램이 살아 있으면 끝낸다.</summary>
        private static void Disable(string reason)
        {
            _reason = reason;
            _disabled = true;
            try
            {
                if (_process != null && !_process.HasExited) _process.Kill();
            }
            catch (Exception)
            {
                // 이미 끝났거나 끝낼 수 없으면 둔다. 통로가 닫히면 프로그램이 스스로 끝난다.
            }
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

        private static int ReadTimeout() =>
            int.TryParse(Argument(TimeoutArgument), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) && value > 0
                ? value
                : DefaultTimeoutMilliseconds;
    }
}
