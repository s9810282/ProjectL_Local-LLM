using System;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyTactical
{
    /// <summary>
    /// 요청 하나의 표(연구용, 설계 LLMTest/docs/2026-12-09-tac-llm-unity-design.md FU2). 묻는 길이 만들어 돌려주고 답이 오면 채운다.
    /// Core는 프레임마다 <see cref="IsDone"/>만 본다. 채우는 쪽은 다른 스레드여도 된다(먼저 채운 것만 남는다).
    /// </summary>
    public sealed class TacOracleTicket
    {
        private readonly object _gate = new object();
        private volatile bool _done;
        private volatile bool _abandoned;
        private bool _ok;
        private string _content;
        private string _errorKind;
        private string _errorDetail;
        private long _milliseconds;

        /// <summary>답이나 오류가 채워졌나.</summary>
        public bool IsDone => _done;
        /// <summary>답이 왔나. <see cref="IsDone"/>이 참일 때만 뜻이 있다.</summary>
        public bool Ok => _ok;
        /// <summary>답 글자(LLM이 쓴 JSON 그대로).</summary>
        public string Content => _content;
        /// <summary>오류 종류(request · runner 등 짧은 이름). 답이 왔으면 null.</summary>
        public string ErrorKind => _errorKind;
        /// <summary>오류 설명. 기록에만 쓴다.</summary>
        public string ErrorDetail => _errorDetail;
        /// <summary>채우는 쪽이 잰 요청 시간(ms).</summary>
        public long Milliseconds => _milliseconds;
        /// <summary>Core가 기다리다 시간 초과로 버렸다. 채우는 쪽은 이 요청을 그만둬도 된다.</summary>
        public bool IsAbandoned => _abandoned;

        /// <summary>답을 채운다.</summary>
        public void Complete(string content, long milliseconds)
        {
            lock (_gate)
            {
                if (_done) return;
                _content = content ?? string.Empty;
                _milliseconds = Math.Max(0, milliseconds);
                _ok = true;
                _done = true;
            }
        }

        /// <summary>오류를 채운다(요청 실패, 모델 없음 등).</summary>
        public void Fail(string kind, string detail, long milliseconds)
        {
            lock (_gate)
            {
                if (_done) return;
                _errorKind = string.IsNullOrEmpty(kind) ? "request" : kind;
                _errorDetail = detail ?? string.Empty;
                _milliseconds = Math.Max(0, milliseconds);
                _done = true;
            }
        }

        /// <summary>Core가 이 표를 더 보지 않는다(시간 초과).</summary>
        internal void Abandon() => _abandoned = true;
    }

    /// <summary>
    /// 묻는 길의 자리(연구용, 설계 FU2 · FU3). 새 룰의 LLM 종류(TacticalLlmReckless · TacticalLlmCautious)가 허용 범위 안에서 고를 때
    /// 여기에 든 함수에 묻는다. 문자열만 주고받는다: (지시문, 화면, 답의 형식) → 표.
    /// Unity 쪽 어셈블리(LLM for Unity 패키지를 참조하는 연구용 폴더)가 게임이 시작할 때 채운다. 그 어셈블리는 Core의 internal 형을 볼 수 없어서
    /// 이 자리와 표만 공개다. 나머지 새 룰의 형은 internal이다.
    /// 비어 있으면(패키지 없음 · 꺼 둠 · 하네스 · 내보내기) 고르는 층은 묻지 않고 룰의 선택을 둔다.
    /// </summary>
    public static class TacOracle
    {
        private static Func<string, string, string, TacOracleTicket> _ask;

        /// <summary>
        /// 묻는 길. 인자는 지시문(시스템 글) · 화면(사용자 글, JSON) · 답의 형식(JSON 스키마 글자)이다. 요청은 한 번에 하나만 온다.
        /// 바꾸면 기억해 둔 답과 걸려 있던 요청을 비운다(다른 묻는 길의 답을 다시 쓰지 않는다).
        /// </summary>
        public static Func<string, string, string, TacOracleTicket> Ask
        {
            get => _ask;
            set
            {
                _ask = value;
                TacPicker.Forget(oracleChanged: true);
            }
        }

        /// <summary>요청 하나를 기다리는 시간(ms, 설계 FU3). 넘으면 룰의 선택을 둔다.</summary>
        public static int TimeoutMilliseconds = 20000;

        /// <summary>답을 한 번도 받지 못한 동안의 기다리는 시간(ms): 첫 요청은 모델을 올리는 시간이 든다(설계 FU3).</summary>
        public static int FirstTimeoutMilliseconds = 120000;

        /// <summary>
        /// 이유 문장(설계 FU8)을 받나. 켜면 정해진 순서의 요청 형식에만 <c>reason</c>(80자까지)을 더한다. 뒤집은 순서는 점수와 선택만 받는다.
        /// 기본은 끈다(측정한 설정과 같은 형식).
        /// </summary>
        public static bool WantReason;

        /// <summary>
        /// 알림 한 줄을 받는 자리(없어도 된다). 오류가 이어져 그 전투에서 더 묻지 않게 될 때 한 번 부른다(설계 FU3의 콘솔 한 줄).
        /// Core는 Unity를 참조하지 않으므로 콘솔에 적는 일은 받는 쪽이 한다.
        /// </summary>
        public static Action<string> Notice;

        /// <summary>
        /// 고르는 층을 지난 결정 하나를 받는 자리(없어도 된다. 2026-12-09 설계 문서 §9.5). LLM 종류에서 유닛 하나의 고르기가 끝날 때마다
        /// JSON 글자 하나로 부른다: <c>{"name":화면의 유닛 이름,"llm":성격,"action":둔 후보의 행동,"picked":고른 후보가 룰의 선택과 다른가,"pick":{…}}</c>.
        /// <c>pick</c>은 결정 기록의 <c>picks</c> 한 줄과 같다(<c>how</c>가 single · adopted · disagree · error · skip). 겹쳐 그리기와 기록 파일이
        /// "LLM의 답이 채택됐나 · 갈렸나 · 룰로 돌아갔나"를 보이는 데 쓴다. 결정에는 쓰이지 않는다. 받는 쪽의 예외는 삼킨다.
        /// </summary>
        public static Action<string> Decided;
    }
}
