using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyTactical;
using UnityEngine;
using UnityEngine.InputSystem;
using Debug = UnityEngine.Debug;

namespace ProjectL.Research.Llm
{
    /// <summary>
    /// 새 룰 위의 LLM 고르는 층을 게임에 잇는 본체(연구용, 설계 LLMTest/docs/2026-12-09-tac-llm-unity-design.md FU5 · §9.5).
    /// 게임이 시작할 때 Core의 묻는 길(<see cref="TacOracle.Ask"/>)을 채운다. Core는 적 AI 종류가 TacticalLlmReckless · TacticalLlmCautious일 때만,
    /// 허용 범위 안에 고를 것이 둘 이상일 때만 묻는다. 여기서는 요청을 줄에 세워 실행기(<see cref="IResearchLlmBackend"/>)에 하나씩 보내고,
    /// 답이 오면 Core가 들고 있는 표를 채운다. 그동안 게임은 프레임을 넘긴다(Core가 세션의 기다림 표시를 켠다).
    /// 모델은 첫 요청이 올 때 올린다(미리 올리기가 켜져 있으면 게임이 시작할 때). 씬과 프리팹은 고치지 않고 실행 때 게임 오브젝트 하나를 만든다.
    /// 패키지의 실행기로 모델을 올리는 때부터 재생이 끝날 때까지 프레임 상한을 건다(2026-12-11, 설계 §9.8 Q-G6: 그리기와 LLM의 계산이 GPU를 나눠 쓴다).
    /// 답을 기다리는 동안과 모델을 올리는 동안의 프레임 수 · 가장 긴 프레임을 기록에 남긴다(화면이 끊겼는지 본다).
    /// 묻는 길을 비워 두는 때(그러면 Core는 룰의 선택을 둔다): 꺼 둠(<c>-researchLlm off</c>), 패키지가 없음, 모델 파일이 없음,
    /// 실행기가 모델을 올리지 못함.
    /// 이 어셈블리는 LLM for Unity 패키지를 참조하지 않는다. 패키지를 부르는 실행기는 <c>LlmUnity/</c>의 어셈블리에 있고 패키지가 있을 때만 컴파일된다.
    /// </summary>
    public sealed class ResearchLlmHost : MonoBehaviour
    {
        private sealed class Pending
        {
            internal int Number;
            internal string System;
            internal string User;
            internal string Schema;
            internal TacOracleTicket Ticket;
            internal Stopwatch Clock;
            internal long SentAt;
        }

        // 아래 두 형의 칸은 JsonUtility가 채운다(코드에서 넣지 않는다는 경고를 끈다).
#pragma warning disable 0649
        [Serializable]
        private sealed class DecidedLine
        {
            public string name;
            public string llm;
            public string action;
            public bool picked;
            public PickLine pick;
        }

        [Serializable]
        private sealed class PickLine
        {
            public string how;
            public string skip;
            public string error;
            public long ms;
            public int requests;
            public int cached;
            public string reason;
        }
#pragma warning restore 0649

        /// <summary>무엇을 했는지 한 줄(콘솔과 자동 재생 도구가 읽는다).</summary>
        public static string Status { get; private set; } = "아직 시작하지 않음";

        private readonly object _gate = new object();
        private readonly Queue<Pending> _queue = new Queue<Pending>();
        private readonly List<string> _recent = new List<string>();
        private ResearchLlmConfig _config;
        private IResearchLlmBackend _backend;
        private ResearchLlmLog _log;
        private Pending _current;
        private ResearchLlmReply _arrived;
        private Stopwatch _loadClock;
        private long _loadMs = -1;
        private bool _dead;
        private int _asked, _answered, _failed, _abandoned;
        private int _adopted, _disagreed, _errors, _stopped, _unasked;
        private long _lastMs;
        private bool _logOpened;
        private bool _loadLogged;
        // 프레임 상한: 걸기 전의 값을 들고 있다가 재생이 끝나면 되돌린다.
        private bool _capped;
        private int _oldFrameRate;
        private int _oldVSync;
        // 화면이 끊겼는지: 답을 기다리는 동안과 모델을 올리는 동안의 프레임 수와 가장 긴 프레임(초).
        private int _waitFrames, _loadFrames;
        private float _waitLongest, _loadLongest;
        // 답을 기다리는 동안의 상한은 화면이 멈춰 있을 때만 건다: 카메라의 앞 프레임 값과 마지막으로 움직인 때.
        private const float StillSeconds = 0.5f;
        private bool _poseKnown;
        private Vector3 _lastPosition;
        private Quaternion _lastRotation;
        private float _lastLens;
        private float _lastActive = float.NegativeInfinity;
        // 모델을 올리는 동안 실행기를 부르는 데 메인 스레드가 쓴 시간: 합과 가장 긴 한 번.
        private readonly Stopwatch _callClock = new Stopwatch();
        private long _loadCallMs, _loadCallLongest;

        // ---------------------------------------------------------------- 시작과 끝
        /// <summary>도메인을 다시 올리지 않는 재생에서도 앞 재생의 묻는 길과 실행기 목록이 남지 않게 맨 먼저 비운다.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            TacOracle.Ask = null;
            TacOracle.Decided = null;
            TacOracle.Notice = null;
            TacOracle.WantReason = false;
            ResearchLlmBackends.Clear();
            Status = "아직 시작하지 않음";
        }

        /// <summary>패키지 쪽 어셈블리가 제 실행기를 올린 뒤(AfterAssembliesLoaded), 첫 씬이 뜨기 전에 묻는 길을 채운다.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Init()
        {
            try
            {
                var config = ResearchLlmConfig.Read();
                var backend = Choose(config, out string why);
                if (backend == null)
                {
                    Status = why;
                    return;
                }
                var holder = new GameObject("ResearchLlmHost");
                DontDestroyOnLoad(holder);
                var host = holder.AddComponent<ResearchLlmHost>();
                host._config = config;
                host._backend = backend;
                host._log = new ResearchLlmLog(config.LogFolder);
                if (config.Overlay) holder.AddComponent<ResearchLlmOverlay>().Host = host;
                TacOracle.WantReason = config.WantReason;
                TacOracle.Decided = host.OnDecided;
                TacOracle.Notice = host.OnNotice;
                TacOracle.Ask = host.Enqueue;
                Status = "묻는 길을 채움: " + backend.Describe() + " (" + config.ModeSource + ")";
            }
            catch (Exception exception)
            {
                // 연결을 만들지 못해도 게임은 그대로 돈다. 묻는 길이 비어 있으면 Core는 룰의 선택을 둔다.
                TacOracle.Ask = null;
                Status = "시작 실패: " + exception.GetType().Name + ": " + exception.Message;
            }
            finally
            {
                Debug.Log("[새 룰 LLM] " + Status);
            }
        }

        /// <summary>설정에 맞는 실행기를 고른다. 묻는 길을 비워 둘 때는 null과 그 까닭이다.</summary>
        private static IResearchLlmBackend Choose(ResearchLlmConfig config, out string why)
        {
            why = null;
            if (config.Mode == ResearchLlmConfig.ModeOff)
            {
                why = "꺼 둠(" + config.ModeSource + "): 묻는 길을 비워 둔다. LLM 종류는 룰의 선택을 둔다";
                return null;
            }
            if (config.IsFake)
            {
                var (rule, delay) = config.Fake();
                return new ResearchLlmFakeBackend(rule, delay);
            }
            if (config.Mode != ResearchLlmConfig.ModeAuto)
            {
                why = "모르는 값 '" + config.Mode + "'(" + config.ModeSource + "): 묻는 길을 비워 둔다";
                return null;
            }
            if (!ResearchLlmBackends.Has(ResearchLlmBackends.Package))
            {
                why = "LLM for Unity 패키지가 없다: 묻는 길을 비워 둔다. LLM 종류는 룰의 선택을 둔다";
                return null;
            }
            if (string.IsNullOrEmpty(config.ModelPath) || !File.Exists(config.ModelPath))
            {
                why = "모델 파일이 없다(" + (config.ModelPath ?? "경로를 받지 못함") + ", " + config.ModelSource + "): 묻는 길을 비워 둔다";
                return null;
            }
            return ResearchLlmBackends.Create(ResearchLlmBackends.Package);
        }

        private void OnDestroy()
        {
            if (TacOracle.Ask == (Func<string, string, string, TacOracleTicket>)Enqueue) TacOracle.Ask = null;
            if (TacOracle.Decided == (Action<string>)OnDecided) TacOracle.Decided = null;
            if (TacOracle.Notice == (Action<string>)OnNotice) TacOracle.Notice = null;
            Fail(_current, "runner", "게임이 끝났다");
            while (_queue.Count > 0) Fail(_queue.Dequeue(), "runner", "게임이 끝났다");
            _current = null;
            UncapFrames();
            try
            {
                _backend?.Dispose();
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[새 룰 LLM] 실행기를 닫다가 오류: " + exception.Message);
            }
            _log?.Dispose();
        }

        // ---------------------------------------------------------------- Core가 부르는 것
        /// <summary>Core의 묻는 길. 표를 만들어 바로 돌려주고 요청을 줄에 세운다. 게임의 메인 스레드에서 불린다.</summary>
        private TacOracleTicket Enqueue(string system, string user, string schema)
        {
            var ticket = new TacOracleTicket();
            if (_dead)
            {
                ticket.Fail("runner", "실행기가 모델을 올리지 못했다", 0);
                return ticket;
            }
            _asked++;
            _queue.Enqueue(new Pending
            {
                Number = _asked, System = system, User = user, Schema = schema, Ticket = ticket, Clock = Stopwatch.StartNew()
            });
            return ticket;
        }

        /// <summary>Core가 고르는 층을 지난 결정 하나를 알려 준다. 기록에 그대로 남기고 겹쳐 그리기의 줄을 만든다.</summary>
        private void OnDecided(string json)
        {
            _log?.Decision(json);
            var line = JsonUtility.FromJson<DecidedLine>(json);
            if (line == null || line.pick == null) return;
            string how = line.pick.how;
            string what;
            if (how == "adopted")
            {
                _adopted++;
                what = line.picked ? "채택(룰과 다른 수)" : "채택(룰과 같은 수)";
            }
            else if (how == "disagree")
            {
                _disagreed++;
                what = "두 순서의 답이 갈림 → 룰의 선택";
            }
            else if (how == "error")
            {
                _errors++;
                what = "오류(" + line.pick.error + ") → 룰의 선택";
            }
            else if (how == "skip" && line.pick.skip == "errors")
            {
                _stopped++;
                what = "오류가 이어져 묻지 않음 → 룰의 선택";
            }
            else
            {
                // 묶음 하나, 이기는 수: 물을 것이 없던 결정이다. 줄로 보이지 않고 수만 센다.
                _unasked++;
                return;
            }
            string text = "[" + line.llm + "] " + line.name + " → " + line.action + " · " + what;
            if (line.pick.requests > 0 || line.pick.cached > 0)
                text += " · " + Seconds(line.pick.ms) + (line.pick.cached > 0 ? "(기억해 둔 답 " + line.pick.cached + ")" : "");
            if (!string.IsNullOrEmpty(line.pick.reason)) text += "\n    " + line.pick.reason;
            _recent.Add(text);
            if (_recent.Count > 6) _recent.RemoveAt(0);
        }

        private void OnNotice(string line) => Debug.LogWarning(line);

        // ---------------------------------------------------------------- 프레임마다
        private void Update()
        {
            CountFrame();
            Finish();
            if (_dead) return;
            // 모델은 첫 요청이 올 때 올리기 시작한다. 미리 올리기가 켜져 있으면 첫 프레임에 시작한다(첫 적 턴이 그 시간을 기다리지 않게).
            // 올리는 동안 요청은 줄에서 기다린다(Core의 첫 요청 시간 제한은 120초다).
            if (_loadClock == null && (_config.Preload || _queue.Count > 0)) BeginLoad();
            // 기록 폴더는 첫 요청이 올 때 만든다(LLM에 묻지 않은 재생은 폴더를 남기지 않는다).
            if (!_logOpened && _queue.Count > 0)
            {
                _logOpened = true;
                _log.Open(_config, _backend);
                if (_log.Failure != null) Debug.LogWarning("[새 룰 LLM] 기록을 남기지 못한다: " + _log.Failure);
            }
            if (_loadClock == null) return;
            // 올리는 동안에는 실행기를 부른 시간도 센다(실행기는 올리는 일의 일부를 이 물음 안에서 메인 스레드로 한다).
            bool loading = _loadMs < 0;
            if (loading) _callClock.Restart();
            string failure = _backend.Failure;
            bool ready = failure == null && _backend.IsReady;
            if (loading) CountCall(_callClock.ElapsedMilliseconds);
            if (failure != null)
            {
                GiveUp(failure);
                return;
            }
            if (!ready) return;
            if (_loadMs < 0)
            {
                _loadMs = _loadClock.ElapsedMilliseconds;
                Debug.Log("[새 룰 LLM] 실행기 준비 " + Seconds(_loadMs) + (_config.Preload ? "(미리 올림)" : "") + ": " + _backend.Describe() +
                          " · 올리는 동안 프레임 " + _loadFrames + "장, 가장 긴 프레임 " + Milliseconds(_loadLongest) + "ms" +
                          " · 그동안 실행기가 메인 스레드를 잡은 시간 합 " + _loadCallMs + "ms, 가장 긴 한 번 " + _loadCallLongest + "ms");
            }
            if (_logOpened && !_loadLogged)
            {
                _loadLogged = true;
                _log.Load(_loadMs, _backend.Describe(), _config.Preload, _loadFrames, Milliseconds(_loadLongest), _capped ? _config.FrameCap : 0,
                    _loadCallMs, _loadCallLongest);
            }
            while (_current == null && _queue.Count > 0)
            {
                var next = _queue.Dequeue();
                if (next.Ticket.IsAbandoned)
                {
                    // Core가 기다리다 시간 초과로 버린 요청이다. 보내지 않는다.
                    _abandoned++;
                    _log.Request(next.Number, next.System, next.User, next.Schema,
                        ResearchLlmReply.Failure("abandoned", "보내기 전에 Core가 버렸다", 0), next.Clock.ElapsedMilliseconds,
                        next.Clock.ElapsedMilliseconds, true);
                    continue;
                }
                _current = next;
                _waitFrames = 0;
                _waitLongest = 0f;
                next.SentAt = next.Clock.ElapsedMilliseconds;
                var sent = next;
                if (!Guard(() => _backend.Ask(sent.System, sent.User, sent.Schema, _config, reply =>
                    {
                        lock (_gate)
                            if (ReferenceEquals(_current, sent) && _arrived == null) _arrived = reply;
                    })))
                {
                    lock (_gate) _arrived = _arrived ?? ResearchLlmReply.Failure("runner", "실행기가 요청을 받지 못했다", 0);
                }
            }
            PaceFrames();
        }

        /// <summary>실행기가 돌려준 답으로 Core의 표를 채운다(메인 스레드).</summary>
        private void Finish()
        {
            ResearchLlmReply reply;
            lock (_gate)
            {
                reply = _arrived;
                _arrived = null;
            }
            if (reply == null || _current == null) return;
            var done = _current;
            _current = null;
            bool abandoned = done.Ticket.IsAbandoned;
            if (reply.Ok) done.Ticket.Complete(reply.Content, reply.Milliseconds);
            else done.Ticket.Fail(reply.ErrorKind, reply.ErrorDetail, reply.Milliseconds);
            if (abandoned) _abandoned++;
            else if (reply.Ok) _answered++;
            else _failed++;
            _lastMs = reply.Milliseconds;
            _log.Request(done.Number, done.System, done.User, done.Schema, reply, done.SentAt, done.Clock.ElapsedMilliseconds, abandoned,
                _waitFrames, Milliseconds(_waitLongest));
        }

        /// <summary>
        /// 모델을 올리기 시작한다. 패키지의 실행기면 그 전에 프레임 상한을 건다.
        /// </summary>
        private void BeginLoad()
        {
            _loadClock = Stopwatch.StartNew();
            CapFrames();
            // 실행기를 부른 시간을 잰다: 올리는 일 가운데 메인 스레드에서 도는 몫이다(그만큼 화면이 멈춘다).
            // 12-11의 재생에서 올리기를 시작하는 호출 하나가 5.9초였다(패키지가 모델 파일의 머리를 읽고 네이티브 라이브러리를 올리는 시간).
            _callClock.Restart();
            Guard(() => _backend.Load(_config));
            CountCall(_callClock.ElapsedMilliseconds);
        }

        private void CountCall(long milliseconds)
        {
            _loadCallMs += milliseconds;
            if (milliseconds > _loadCallLongest) _loadCallLongest = milliseconds;
        }

        /// <summary>
        /// 방금 지난 프레임 하나를 센다: 답을 기다리는 중이면 그 요청에, 모델을 올리는 중이면 올리기에.
        /// 프레임마다 맨 먼저 부른다(지난 프레임의 길이는 이 프레임에서 알 수 있다).
        /// </summary>
        private void CountFrame()
        {
            float frame = Time.unscaledDeltaTime;
            if (_current != null)
            {
                _waitFrames++;
                if (frame > _waitLongest) _waitLongest = frame;
            }
            else if (_loadClock != null && _loadMs < 0)
            {
                _loadFrames++;
                if (frame > _loadLongest) _loadLongest = frame;
            }
        }

        /// <summary>
        /// 프레임 상한을 건다(설계 §9.8 Q-G6 가). 패키지의 실행기로 모델을 GPU에 올릴 때만 건다: 가짜 실행기는 GPU를 쓰지 않는다.
        /// 이 프로젝트는 수직 동기가 꺼져 있고 상한이 없어 게임이 프레임을 제한 없이 그리는데, 그리기와 LLM의 계산이 GPU 하나를 번갈아 쓴다.
        /// 이미 같거나 더 낮게 묶여 있으면(실행 인자 -researchFrameCap 등) 손대지 않는다. 건 값은 재생이 끝나면 되돌린다.
        /// </summary>
        private void CapFrames()
        {
            if (_capped || _config.FrameCap <= 0 || _backend.Name != ResearchLlmBackends.Package) return;
            int rate = Application.targetFrameRate;
            int sync = QualitySettings.vSyncCount;
            if (sync == 0 && rate > 0 && rate <= _config.FrameCap) return;
            _oldFrameRate = rate;
            _oldVSync = sync;
            _capped = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = _config.FrameCap;
            Debug.Log("[새 룰 LLM] 프레임 상한 " + _config.FrameCap.ToString(CultureInfo.InvariantCulture) + "장(" + _config.FrameCapSource +
                      "). 걸기 전: 수직 동기 " + sync.ToString(CultureInfo.InvariantCulture) + ", 상한 " +
                      rate.ToString(CultureInfo.InvariantCulture) + ". 재생이 끝나면 되돌린다.");
        }

        /// <summary>
        /// 답을 기다리는 동안에만, 그리고 화면이 멈춰 있을 때만 상한을 더 낮춘다(설정이 켜져 있고, 이 본체가 상한을 건 재생에서만. 설계 §9.11 · §9.14).
        /// 요청을 보낸 프레임에 낮추고, 답을 받아 더 보낼 것이 없거나 화면이 움직이면 되돌린다. 프레임마다 끝에서 부른다.
        /// </summary>
        private void PaceFrames()
        {
            if (!_capped || _config.WaitFrameCap <= 0 || _config.WaitFrameCap >= _config.FrameCap) return;
            // 화면이 움직이는 동안에는 낮추지 않는다(12-11 사용자: 30장이면 카메라 이동 같은 데서 티가 많이 난다).
            bool moving = Moving();
            int want = _current != null && !moving ? _config.WaitFrameCap : _config.FrameCap;
            if (Application.targetFrameRate != want) Application.targetFrameRate = want;
        }

        /// <summary>
        /// 화면이 움직이고 있나: 카메라가 움직였거나(자리 · 방향 · 줌), 마우스를 움직이거나 누르거나 굴렸거나, 키를 누르고 있으면 참이다.
        /// 마지막으로 움직인 뒤 <see cref="StillSeconds"/> 동안은 계속 움직이는 것으로 본다(낮췄다 올렸다를 되풀이하지 않게).
        /// 프레임마다 부른다(카메라의 앞 프레임 값을 들고 있어야 한다).
        /// </summary>
        private bool Moving()
        {
            bool active = false;
            Camera view = Camera.main;
            if (view != null)
            {
                Transform at = view.transform;
                Vector3 position = at.position;
                Quaternion rotation = at.rotation;
                float lens = view.orthographic ? view.orthographicSize : view.fieldOfView;
                if (_poseKnown && ((position - _lastPosition).sqrMagnitude > 1e-8f || Quaternion.Angle(rotation, _lastRotation) > 0.01f ||
                                   Mathf.Abs(lens - _lastLens) > 1e-4f)) active = true;
                _lastPosition = position;
                _lastRotation = rotation;
                _lastLens = lens;
                _poseKnown = true;
            }
            else _poseKnown = false;
            Mouse mouse = Mouse.current;
            if (mouse != null && (mouse.delta.ReadValue().sqrMagnitude > 0f || mouse.scroll.ReadValue().sqrMagnitude > 0f ||
                                  mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed)) active = true;
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.anyKey.isPressed) active = true;
            float now = Time.unscaledTime;
            if (active) _lastActive = now;
            return now - _lastActive < StillSeconds;
        }

        private void UncapFrames()
        {
            if (!_capped) return;
            _capped = false;
            QualitySettings.vSyncCount = _oldVSync;
            Application.targetFrameRate = _oldFrameRate;
        }

        /// <summary>실행기가 모델을 올리지 못했다: 기다리던 요청을 모두 오류로 채우고 묻는 길을 비운다(그 뒤로 Core는 묻지 않는다).</summary>
        private void GiveUp(string why)
        {
            _dead = true;
            Debug.LogWarning("[새 룰 LLM] 실행기가 모델을 올리지 못했다: " + why + ". 묻는 길을 비운다(룰의 선택으로 둔다).");
            Status = "실행기 실패: " + why;
            UncapFrames();
            while (_queue.Count > 0) Fail(_queue.Dequeue(), "runner", why);
            if (TacOracle.Ask == (Func<string, string, string, TacOracleTicket>)Enqueue) TacOracle.Ask = null;
        }

        private void Fail(Pending pending, string kind, string detail)
        {
            if (pending == null || pending.Ticket.IsDone) return;
            pending.Ticket.Fail(kind, detail, 0);
            _failed++;
            _log?.Request(pending.Number, pending.System, pending.User, pending.Schema, ResearchLlmReply.Failure(kind, detail, 0),
                pending.Clock.ElapsedMilliseconds, pending.Clock.ElapsedMilliseconds, false);
        }

        /// <summary>실행기를 부르다 난 예외가 게임의 프레임을 깨지 않게 한다. 예외가 났으면 거짓이다.</summary>
        private bool Guard(Action call)
        {
            try
            {
                call();
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[새 룰 LLM] 실행기 오류: " + exception.GetType().Name + ": " + exception.Message);
                return false;
            }
        }

        // ---------------------------------------------------------------- 겹쳐 그리기가 읽는 것
        /// <summary>한 번이라도 요청이나 알릴 결정이 있었나, 또는 모델을 올리기 시작했나(없으면 겹쳐 그리기는 아무것도 그리지 않는다).</summary>
        internal bool Seen => _asked > 0 || _recent.Count > 0 || _loadClock != null;

        /// <summary>지금 무엇을 하고 있나(한 줄).</summary>
        internal string StateLine()
        {
            string name = _backend == null ? "?" : _backend.Name;
            if (_dead) return name + " · 모델을 올리지 못함 → 룰의 선택";
            if (_loadClock != null && _loadMs < 0) return name + " · 모델 올리는 중 " + Seconds(_loadClock.ElapsedMilliseconds);
            if (_current != null)
                return name + " · 묻는 중 " + Seconds(_current.Clock.ElapsedMilliseconds - _current.SentAt) +
                    (_queue.Count > 0 ? " (기다리는 요청 " + _queue.Count + ")" : "");
            if (_queue.Count > 0) return name + " · 기다리는 요청 " + _queue.Count;
            return name + " · 쉬는 중" + (_answered > 0 ? " (마지막 답 " + Seconds(_lastMs) + ")" : "");
        }

        /// <summary>지금까지의 수(한 줄).</summary>
        internal string CountLine() =>
            "요청 " + _asked + " · 답 " + _answered + " · 실패 " + _failed + (_abandoned > 0 ? " · 버려짐 " + _abandoned : "") +
            "  |  채택 " + _adopted + " · 갈림 " + _disagreed + " · 오류 " + _errors + (_stopped > 0 ? " · 묻지 않음 " + _stopped : "") +
            " · 물을 것 없음 " + _unasked + (_loadMs >= 0 ? "  |  모델 " + Seconds(_loadMs) : "") +
            (_capped ? " · 상한 " + _config.FrameCap.ToString(CultureInfo.InvariantCulture) + "장" : "");

        /// <summary>최근 결정의 줄들(오래된 것부터).</summary>
        internal IReadOnlyList<string> Recent => _recent;

        private static string Seconds(long milliseconds) => (milliseconds / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) + "초";

        private static long Milliseconds(float seconds) => (long)Math.Round(seconds * 1000.0);
    }
}
