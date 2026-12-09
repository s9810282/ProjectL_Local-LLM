using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;

namespace ProjectL.Research.Llm
{
    /// <summary>요청 하나의 답. 실행기가 만들어 돌려준다.</summary>
    public sealed class ResearchLlmReply
    {
        /// <summary>답이 왔나.</summary>
        public bool Ok { get; }
        /// <summary>답 글자(LLM이 쓴 JSON). 실패면 빈 글자.</summary>
        public string Content { get; }
        /// <summary>실패의 종류(request · runner 등 짧은 이름). 답이 왔으면 null.</summary>
        public string ErrorKind { get; }
        /// <summary>실패의 설명. 기록에만 쓴다.</summary>
        public string ErrorDetail { get; }
        /// <summary>실행기가 잰 요청 시간(ms).</summary>
        public long Milliseconds { get; }
        /// <summary>실행기가 돌려준 것 전체(토큰 수 · 시간 내역이 든 JSON 글자). 없으면 null. 기록에만 쓴다.</summary>
        public string Raw { get; }

        private ResearchLlmReply(bool ok, string content, string errorKind, string errorDetail, long milliseconds, string raw)
        {
            Ok = ok;
            Content = content ?? string.Empty;
            ErrorKind = errorKind;
            ErrorDetail = errorDetail;
            Milliseconds = Math.Max(0, milliseconds);
            Raw = raw;
        }

        public static ResearchLlmReply Answer(string content, long milliseconds, string raw = null) =>
            new ResearchLlmReply(true, content, null, null, milliseconds, raw);

        public static ResearchLlmReply Failure(string kind, string detail, long milliseconds) =>
            new ResearchLlmReply(false, null, string.IsNullOrEmpty(kind) ? "request" : kind, detail ?? string.Empty, milliseconds, null);
    }

    /// <summary>
    /// LLM을 실제로 부르는 쪽(실행기)의 자리. 본체(<see cref="ResearchLlmHost"/>)는 이 자리만 알고, LLM for Unity 패키지를 참조하는 구현은
    /// 패키지가 있을 때만 컴파일되는 어셈블리(<c>LlmUnity/</c>)에 따로 있다(설계 LLMTest/docs/2026-12-09-tac-llm-unity-design.md FU5 · §9.5).
    /// 요청은 한 번에 하나만 온다. 모든 함수는 게임의 메인 스레드에서 불리고 바로 돌아와야 한다.
    /// </summary>
    public interface IResearchLlmBackend : IDisposable
    {
        /// <summary>기록에 적는 이름(llmunity · fake:same 등).</summary>
        string Name { get; }
        /// <summary>기록에 적는 한 줄(판, 모델 파일 등 아는 것).</summary>
        string Describe();
        /// <summary>모델을 올리기 시작한다. 끝나면 <see cref="IsReady"/>가 참이 되거나 <see cref="Failure"/>가 채워진다.</summary>
        void Load(ResearchLlmConfig config);
        bool IsReady { get; }
        /// <summary>올리지 못했으면 그 까닭. 아니면 null.</summary>
        string Failure { get; }
        /// <summary>요청 하나를 시작한다. 끝나면 <paramref name="done"/>을 한 번 부른다(다른 스레드에서 불러도 된다).</summary>
        void Ask(string system, string user, string schema, ResearchLlmConfig config, Action<ResearchLlmReply> done);
    }

    /// <summary>실행기를 이름으로 찾는 곳. 패키지 쪽 어셈블리가 게임이 시작할 때 제 실행기를 여기에 올린다.</summary>
    public static class ResearchLlmBackends
    {
        private static readonly Dictionary<string, Func<IResearchLlmBackend>> Makers =
            new Dictionary<string, Func<IResearchLlmBackend>>(StringComparer.Ordinal);

        /// <summary>패키지로 LLM을 부르는 실행기의 이름.</summary>
        public const string Package = "llmunity";

        public static void Register(string name, Func<IResearchLlmBackend> maker)
        {
            lock (Makers) Makers[name] = maker ?? throw new ArgumentNullException(nameof(maker));
        }

        public static bool Has(string name)
        {
            lock (Makers) return Makers.ContainsKey(name);
        }

        /// <summary>그 이름의 실행기를 만든다. 없으면 null.</summary>
        public static IResearchLlmBackend Create(string name)
        {
            Func<IResearchLlmBackend> maker;
            lock (Makers)
                if (!Makers.TryGetValue(name, out maker)) return null;
            return maker();
        }

        /// <summary>올려 둔 실행기를 모두 내린다(도메인을 다시 올리지 않는 재생에서 앞 재생의 것이 남지 않게).</summary>
        internal static void Clear()
        {
            lock (Makers) Makers.Clear();
        }
    }

    /// <summary>
    /// 가짜 실행기(LLM 없이 게임의 기다림 · 겹쳐 그리기 · 기록의 흐름을 본다. 패키지 설치 전의 에디터 확인용).
    /// 규칙: same = 화면에 적힌 후보의 사실 글자가 글자 순서로 가장 앞인 후보(두 순서에서 같은 후보라 늘 채택된다),
    /// first = 늘 첫 별칭(두 순서에서 갈린다), garbage = 못 읽을 답. 답은 delay ms 뒤에 다른 스레드에서 온다.
    /// 견줌용 가짜(Core의 TacFakeOracle)와는 다른 것이다: 그쪽은 게임이 부르지 않고 하네스 · 결정 내보내기가 쓴다.
    /// </summary>
    public sealed class ResearchLlmFakeBackend : IResearchLlmBackend
    {
        private readonly string _rule;
        private readonly int _delay;
        private readonly List<Timer> _timers = new List<Timer>();

        public ResearchLlmFakeBackend(string rule, int delayMilliseconds)
        {
            if (rule != "same" && rule != "first" && rule != "garbage") throw new ArgumentException("모르는 가짜 규칙: " + rule);
            _rule = rule;
            _delay = Math.Max(0, delayMilliseconds);
        }

        public string Name => "fake:" + _rule;
        public string Describe() => "가짜 실행기(" + _rule + ", " + _delay.ToString(CultureInfo.InvariantCulture) + "ms 뒤에 답)";
        public bool IsReady { get; private set; }
        public string Failure => null;

        public void Load(ResearchLlmConfig config) => IsReady = true;

        public void Ask(string system, string user, string schema, ResearchLlmConfig config, Action<ResearchLlmReply> done)
        {
            string content = Answer(_rule, user, schema);
            var reply = ResearchLlmReply.Answer(content, _delay);
            if (_delay == 0)
            {
                done(reply);
                return;
            }
            Timer timer = null;
            timer = new Timer(_ =>
            {
                done(reply);
                lock (_timers) _timers.Remove(timer);
                timer.Dispose();
            }, null, Timeout.Infinite, Timeout.Infinite);
            lock (_timers) _timers.Add(timer);
            timer.Change(_delay, Timeout.Infinite);
        }

        public void Dispose()
        {
            lock (_timers)
            {
                foreach (var timer in _timers) timer.Dispose();
                _timers.Clear();
            }
        }

        /// <summary>
        /// 답 글자: 고른 별칭에 9점, 나머지에 1점. 형식에 reason이 있으면 이유 문장도 적는다. 화면을 읽지 못하면 못 읽을 답을 낸다.
        /// </summary>
        internal static string Answer(string rule, string user, string schema)
        {
            if (rule == "garbage") return "c99";
            var fragments = Candidates(user);
            if (fragments.Count == 0) return "c99";
            int chosen = 0;
            if (rule == "same")
                for (int i = 1; i < fragments.Count; i++)
                    if (string.CompareOrdinal(fragments[i].facts, fragments[chosen].facts) < 0) chosen = i;
            var text = new StringBuilder(64);
            text.Append("{\"scores\":[");
            for (int i = 0; i < fragments.Count; i++) text.Append(i > 0 ? "," : "").Append(i == chosen ? '9' : '1');
            text.Append("],\"choice\":\"").Append(fragments[chosen].id).Append('"');
            if (schema != null && schema.Contains("\"reason\"")) text.Append(",\"reason\":\"가짜 답\"");
            return text.Append('}').ToString();
        }

        /// <summary>
        /// 화면 글자에서 후보들을 가른다: (별칭, id를 뺀 사실 글자). 화면은 Core가 만든 빈칸 없는 JSON이고 후보는
        /// <c>{"id":"cN",…}</c>로 시작한다. 중괄호의 깊이와 글자(따옴표 안)를 세어 후보 하나의 끝을 찾는다.
        /// </summary>
        internal static List<(string id, string facts)> Candidates(string user)
        {
            var found = new List<(string id, string facts)>();
            const string head = "\"candidates\":[";
            int at = user == null ? -1 : user.IndexOf(head, StringComparison.Ordinal);
            if (at < 0) return found;
            at += head.Length;
            while (at < user.Length && user[at] == '{')
            {
                int depth = 0, end = -1;
                bool quoted = false;
                for (int i = at; i < user.Length; i++)
                {
                    char ch = user[i];
                    if (quoted)
                    {
                        if (ch == '\\') i++;
                        else if (ch == '"') quoted = false;
                        continue;
                    }
                    if (ch == '"') quoted = true;
                    else if (ch == '{') depth++;
                    else if (ch == '}' && --depth == 0)
                    {
                        end = i;
                        break;
                    }
                }
                if (end < 0) break;
                string one = user.Substring(at, end - at + 1);
                const string mark = "{\"id\":\"";
                int close = one.StartsWith(mark, StringComparison.Ordinal) ? one.IndexOf('"', mark.Length) : -1;
                if (close < 0) break;
                int comma = one.IndexOf(',', close);
                found.Add((one.Substring(mark.Length, close - mark.Length), comma < 0 ? "{}" : "{" + one.Substring(comma + 1)));
                at = end + 1;
                if (at < user.Length && user[at] == ',') at++;
            }
            return found;
        }
    }
}
