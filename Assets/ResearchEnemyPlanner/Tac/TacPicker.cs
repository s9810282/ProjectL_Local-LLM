using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat.EnemyAi;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyTactical
{
    /// <summary>
    /// 새 룰 위의 고르는 층(연구용, 설계 LLMTest/docs/2026-12-09-tac-llm-unity-design.md FU2 · FU3 · FU4).
    /// 시뮬레이터 <c>sim/tac_llm.py</c>의 <c>TacPickerPolicy.choose</c> · <c>_pick</c> · <c>_ask</c>와 <c>sim/llm_policy.py</c>의 <c>read_answer</c>를 옮겼다.
    /// 세 층: 바닥(룰의 조건과 이기는 수. 이기는 수는 묻지 않는다) → 허용 범위(최고점 − <see cref="Delta"/> 이상) → 고르기(화면의 묶음이 하나면 그것,
    /// 둘 이상이면 LLM에게 정해진 순서와 뒤집은 순서로 물어 두 답이 같으면 그 묶음, 다르면 룰의 선택).
    /// 묻는 길이 비어 있거나, 답을 못 읽거나, 답이 없거나, 늦으면 룰의 선택을 둔다. 이 층은 룰의 후보 · 점수 · 조건을 고치지 않는다.
    /// </summary>
    internal static class TacPicker
    {
        /// <summary>허용 범위의 폭 ‰(측정한 설정, RB-e 문서 §10.7).</summary>
        internal const int Delta = 100;
        /// <summary>오류(못 읽은 답 · 응답 없음 · 시간 초과)가 이만큼 이어지면 그 전투에서는 더 묻지 않는다(설계 FU3).</summary>
        internal const int ErrorLimit = 3;

        /// <summary>
        /// 화면 글자(정해진 순서)를 결정 기록에 싣나(설계 FU9). 결정 내보내기와 하네스가 시뮬레이터의 화면과 글자를 견줄 때만 켠다.
        /// 결정에는 쓰이지 않는다.
        /// </summary>
        internal static bool RecordScreen;

        private sealed class Flight
        {
            internal TacOracleTicket Ticket;
            internal Stopwatch Clock;
        }

        private static readonly object Gate = new object();
        // 같은 (지시문, 화면, 형식)은 한 번만 묻는다: 읽을 수 있었던 답 글자를 전투 동안 기억한다(시뮬레이터의 저장한 답과 같은 규칙).
        private static readonly Dictionary<string, string> Answers = new Dictionary<string, string>(StringComparer.Ordinal);
        // 걸려 있는 요청. 세션이 같은 판에서 다시 만들어지면 새로 묻지 않고 이 표를 이어 본다.
        private static readonly Dictionary<string, Flight> Flights = new Dictionary<string, Flight>(StringComparer.Ordinal);
        private static bool _answered;

        /// <summary>이 종류가 고르는 층을 쓰나(설계 FU1).</summary>
        internal static bool Handles(EnemyDecisionModel model) =>
            model == EnemyDecisionModel.TacticalLlmReckless || model == EnemyDecisionModel.TacticalLlmCautious;

        /// <summary>그 종류의 성격 이름(reckless · cautious). 고르는 층을 쓰지 않는 종류면 null.</summary>
        internal static string PersonaOf(EnemyDecisionModel model) =>
            model == EnemyDecisionModel.TacticalLlmReckless ? "reckless" : model == EnemyDecisionModel.TacticalLlmCautious ? "cautious" : null;

        /// <summary>그 성격의 지시문(v2). 모르는 이름이면 null.</summary>
        internal static string PromptOf(string persona) =>
            persona == "reckless" ? TacPrompts.Reckless : persona == "cautious" ? TacPrompts.Cautious : null;

        /// <summary>
        /// 기억해 둔 답과 걸려 있던 요청을 비운다(새 전투, 묻는 길이 바뀜, 시험 · 측정 도구가 판을 새로 시작할 때).
        /// oracleChanged = 묻는 길이 바뀌었다: "답을 받은 적이 있나"도 처음으로 돌린다(새 묻는 길의 첫 요청은 모델을 올리는 시간이 든다).
        /// 새 전투에서는 그대로 둔다(이미 올라온 모델을 다시 오래 기다리지 않는다).
        /// </summary>
        internal static void Forget(bool oracleChanged = false)
        {
            lock (Gate)
            {
                Answers.Clear();
                Flights.Clear();
                if (oracleChanged) _answered = false;
            }
        }

        /// <summary>
        /// 답 읽기(<c>read_answer</c>와 같은 판정). 형식을 강제해도 코드에서 다시 본다. 오류 종류 ""는 통과다.
        /// parse = JSON이 아니거나 객체가 아니다, scores = 점수가 목록이 아니거나 수가 맞지 않거나 0~10의 정수가 아니다,
        /// choice = 고른 별칭이 화면에 없다.
        /// </summary>
        internal static string ReadAnswer(string raw, IReadOnlyList<string> aliases, out long[] scores, out string choice, out string reason)
        {
            scores = null;
            choice = null;
            reason = null;
            if (!TacJsonReader.TryParse(raw, out var data) || data.Kind != TacJsonValue.Kinds.Map) return "parse";
            var list = data.Get("scores");
            if (list == null || list.Kind != TacJsonValue.Kinds.List || list.Items.Count != aliases.Count) return "scores";
            var found = new long[list.Items.Count];
            for (int i = 0; i < found.Length; i++)
            {
                var item = list.Items[i];
                if (item.Kind != TacJsonValue.Kinds.Integer || item.Integer < 0 || item.Integer > 10) return "scores";
                found[i] = item.Integer;
            }
            scores = found;
            var picked = data.Get("choice");
            if (picked == null || picked.Kind != TacJsonValue.Kinds.Text) return "choice";
            bool known = false;
            foreach (string alias in aliases) known |= alias == picked.Text;
            if (!known) return "choice";
            choice = picked.Text;
            var why = data.Get("reason");
            if (why != null && why.Kind == TacJsonValue.Kinds.Text) reason = why.Text;
            return "";
        }

        // ---------------------------------------------------------------- 요청 하나의 자리
        private static string KeyOf(string system, string user, string schema) => system + "\u0001" + user + "\u0001" + schema;

        /// <summary>기억해 둔 답. 없으면 null.</summary>
        internal static string Remembered(string system, string user, string schema)
        {
            lock (Gate) return Answers.TryGetValue(KeyOf(system, user, schema), out string content) ? content : null;
        }

        /// <summary>
        /// 요청 하나를 건다. 같은 요청이 걸려 있으면 그것을 이어 본다(새로 묻지 않는다). 묻는 길이 비었거나 표를 주지 않으면 null이다.
        /// asked = 이번에 새로 물었나.
        /// </summary>
        private static Flight Launch(string system, string user, string schema, out bool asked, out string failure)
        {
            asked = false;
            failure = null;
            string key = KeyOf(system, user, schema);
            lock (Gate)
                if (Flights.TryGetValue(key, out var flying)) return flying;
            var ask = TacOracle.Ask;
            if (ask == null)
            {
                failure = "묻는 길이 비어 있습니다.";
                return null;
            }
            TacOracleTicket ticket;
            try
            {
                ticket = ask(system, user, schema);
            }
            catch (Exception exception)
            {
                failure = exception.GetType().Name + ": " + exception.Message;
                return null;
            }
            if (ticket == null)
            {
                failure = "묻는 길이 표를 주지 않았습니다.";
                return null;
            }
            asked = true;
            var flight = new Flight { Ticket = ticket, Clock = Stopwatch.StartNew() };
            lock (Gate) Flights[key] = flight;
            return flight;
        }

        private static void Land(string system, string user, string schema, Flight flight, string keep)
        {
            string key = KeyOf(system, user, schema);
            lock (Gate)
            {
                if (Flights.TryGetValue(key, out var flying) && ReferenceEquals(flying, flight)) Flights.Remove(key);
                if (keep != null) Answers[key] = keep;
                if (flight.Ticket.IsDone && flight.Ticket.Ok) _answered = true;
            }
        }

        private static int TimeoutNow()
        {
            lock (Gate) return _answered ? TacOracle.TimeoutMilliseconds : Math.Max(TacOracle.TimeoutMilliseconds, TacOracle.FirstTimeoutMilliseconds);
        }

        // ---------------------------------------------------------------- 유닛 하나의 고르기
        /// <summary>
        /// 유닛 하나의 고르기 하나(<c>choose</c>). <see cref="Step"/>을 참이 나올 때까지 부른다. 거짓이면 LLM의 답을 기다리는 중이다
        /// (부르는 쪽이 프레임을 넘긴 뒤 다시 부른다). 끝나면 <see cref="Chosen"/>이 있다.
        /// </summary>
        internal sealed class Pick
        {
            private readonly string _system;
            private readonly TacTurn _turn;
            private readonly int _unitId;
            private readonly TacOption _rule;
            private TacScreen _screen;
            private int _listed;
            private int _ruleIndex;
            private int _picked;
            private string _how;
            private string _skip;
            private string _error;
            private string _detail;
            private string _reason;
            private long _milliseconds;
            private int _requests;
            private int _cached;
            private string _shown;
            // 지금 묻는 순서(0 = 정해진 순서, 1 = 뒤집은 순서)와 그 요청.
            private int _order;
            private readonly int[] _answers = new int[2];
            private Flight _flight;
            private string _user;
            private string _schema;
            private string[] _aliases;
            private int[] _indexes;
            private bool _done;

            /// <summary>둘 후보. 끝나기 전에는 null.</summary>
            internal TacOption Chosen { get; private set; }
            /// <summary>어떻게 정했나: single · adopted · disagree · error · skip.</summary>
            internal string How => _how;

            /// <summary>
            /// 고르기를 시작한다. pool = 조건을 지난 후보(이기는 수가 있으면 그것들만), rule = 룰의 선택, before = 지금 칸에서 공격 칸까지의 걸음.
            /// 여기서 끝나는 것: 이기는 수(묻지 않는다), 묶음 하나, 묻는 길이 빔, 오류가 이어져 그만 묻기로 한 전투.
            /// </summary>
            internal Pick(string system, TacBoard board, CharacterCombatFacts unit, IReadOnlyList<TacOption> pool, TacOption rule, int? before,
                TacTurn turn)
            {
                _system = system ?? throw new ArgumentNullException(nameof(system));
                _turn = turn;
                _unitId = unit.EntityId.Value;
                _rule = rule ?? throw new ArgumentNullException(nameof(rule));
                _ruleIndex = -1;
                try
                {
                    if (rule.Win)
                    {
                        // 이기는 수는 바닥이다. 묻지 않는다.
                        Finish(rule, 0, "skip", "win");
                        return;
                    }
                    var listed = new List<TacOption>();
                    foreach (var option in pool)
                        if (option.Total >= rule.Total - Delta) listed.Add(option);
                    _listed = listed.Count;
                    var screen = TacScreen.Build(board, unit, listed, before);
                    for (int i = 0; i < screen.Groups.Count && _ruleIndex < 0; i++)
                        foreach (var member in screen.Groups[i].Members)
                            if (ReferenceEquals(member, rule))
                            {
                                _ruleIndex = i;
                                break;
                            }
                    if (_ruleIndex < 0) throw new InvalidOperationException("룰의 선택이 화면의 묶음에 없습니다.");
                    _screen = screen;
                    if (RecordScreen) _shown = screen.Render(false, out _);
                    if (screen.Groups.Count == 1) Finish(screen.Groups[0].Best, 0, "single", null);
                    else if (TacOracle.Ask == null) Finish(rule, _ruleIndex, "skip", "no_oracle");
                    else if (TacBattles.Errors(turn) >= ErrorLimit) Finish(rule, _ruleIndex, "skip", "errors");
                }
                catch (Exception exception)
                {
                    // 화면을 만들다 난 예외도 고르는 층의 예외다: 룰의 선택을 둔다(설계 FU4).
                    Fail(exception);
                }
            }

            private void Finish(TacOption chosen, int picked, string how, string skip)
            {
                Chosen = chosen;
                _picked = picked;
                _how = how;
                _skip = skip;
                _done = true;
            }

            /// <summary>고르는 층이 예외를 냈다(설계 FU4): 룰의 선택을 두고 기록에 남긴다. 걸려 있던 요청은 그대로 둔다.</summary>
            internal void Fail(Exception exception)
            {
                _error = "exception";
                _detail = exception.GetType().Name + ": " + exception.Message;
                Finish(_rule, Math.Max(0, _ruleIndex), "error", null);
            }

            /// <summary>한 걸음. 참이면 끝났다. 거짓이면 답을 기다리는 중이다.</summary>
            internal bool Step()
            {
                while (!_done)
                {
                    if (_flight == null && !Begin()) continue;
                    if (_done) break;
                    var ticket = _flight.Ticket;
                    if (ticket.IsDone)
                    {
                        _milliseconds += ticket.Milliseconds;
                        if (!ticket.Ok)
                        {
                            Land(_system, _user, _schema, _flight, null);
                            Errored(ticket.ErrorKind ?? "request", ticket.ErrorDetail);
                        }
                        else
                        {
                            string kind = ReadAnswer(ticket.Content, _aliases, out _, out string choice, out string reason);
                            Land(_system, _user, _schema, _flight, kind.Length == 0 ? ticket.Content : null);
                            if (kind.Length == 0) Answered(choice, reason, true);
                            else Errored(kind, ticket.Content);
                        }
                        continue;
                    }
                    if (_flight.Clock.ElapsedMilliseconds > TimeoutNow())
                    {
                        _milliseconds += _flight.Clock.ElapsedMilliseconds;
                        ticket.Abandon();
                        Land(_system, _user, _schema, _flight, null);
                        Errored("timeout", "응답 없음");
                        continue;
                    }
                    return false;
                }
                return true;
            }

            /// <summary>지금 순서의 요청을 건다. 기억해 둔 답으로 바로 넘어갔거나 끝났으면 거짓이다(걸린 요청이 없다).</summary>
            private bool Begin()
            {
                _user = _screen.Render(_order == 1, out _indexes);
                _aliases = TacScreen.Aliases(_indexes.Length);
                // 이유 문장은 정해진 순서의 요청에만 받는다(설계 FU8). 기본은 끈다.
                _schema = TacScreen.Schema(_aliases, _order == 0 && TacOracle.WantReason);
                string saved = Remembered(_system, _user, _schema);
                if (saved != null && ReadAnswer(saved, _aliases, out _, out string choice, out string reason).Length == 0)
                {
                    _cached++;
                    Answered(choice, reason, false);
                    return false;
                }
                _flight = Launch(_system, _user, _schema, out bool asked, out string failure);
                if (asked) _requests++;
                if (_flight != null) return true;
                Errored("request", failure);
                return false;
            }

            private void Answered(string choice, string reason, bool counted)
            {
                if (counted) TacBattles.Answered(_turn, true);
                if (_order == 0) _reason = reason;
                _answers[_order] = _indexes[Array.IndexOf(_aliases, choice)];
                _flight = null;
                if (_order == 0)
                {
                    _order = 1;
                    return;
                }
                // 두 순서의 답이 같으면 그 묶음, 다르면 룰의 선택(순서에 따라 바뀌는 답은 두지 않는다).
                if (_answers[0] == _answers[1]) Finish(_screen.Groups[_answers[0]].Best, _answers[0], "adopted", null);
                else Finish(_rule, _ruleIndex, "disagree", null);
            }

            private void Errored(string kind, string detail)
            {
                _flight = null;
                _error = kind;
                _detail = detail;
                if (TacBattles.Answered(_turn, false) == ErrorLimit)
                    TacOracle.Notice?.Invoke("[새 룰 LLM] 오류가 " + TacJson.Number(ErrorLimit) +
                        "번 이어져 이 전투에서는 더 묻지 않습니다(마지막: " + kind + "). 룰의 선택으로 둡니다.");
                // 못 읽은 답 · 응답 없음 · 시간 초과는 룰의 선택.
                Finish(_rule, _ruleIndex, "error", null);
            }

            /// <summary>
            /// 결정 기록의 고르는 층 한 줄(설계 FU9): 유닛, 범위 안 후보 수, 묶음 수와 잘린 수, 룰의 묶음, 고른 묶음, 어떻게, 건너뛴 까닭,
            /// 오류 종류, 요청 시간(ms) · 새로 물은 수 · 기억해 둔 답을 쓴 수, 이유 문장. 화면 글자는 스위치가 켜졌을 때만 싣는다.
            /// </summary>
            internal void WriteJson(StringBuilder text)
            {
                text.Append("{\"unit\":").Append(TacJson.Number(_unitId));
                text.Append(",\"listed\":").Append(TacJson.Number(_listed));
                text.Append(",\"groups\":").Append(TacJson.Number(_screen?.Groups.Count ?? 0));
                text.Append(",\"cut\":").Append(TacJson.Number(_screen?.Cut ?? 0));
                text.Append(",\"rule\":").Append(TacJson.Number(Math.Max(0, _ruleIndex)));
                text.Append(",\"picked\":").Append(TacJson.Number(_picked));
                text.Append(",\"how\":\"").Append(_how).Append('"');
                text.Append(",\"skip\":");
                Optional(text, _skip);
                text.Append(",\"error\":");
                Optional(text, _error);
                text.Append(",\"detail\":");
                Optional(text, _error == null ? null : _detail);
                text.Append(",\"ms\":").Append(TacJson.Number(_milliseconds));
                text.Append(",\"requests\":").Append(TacJson.Number(_requests));
                text.Append(",\"cached\":").Append(TacJson.Number(_cached));
                text.Append(",\"reason\":");
                Optional(text, _how == "adopted" ? _reason : null);
                if (_shown != null)
                {
                    text.Append(",\"screen\":");
                    TacJsonReader.Quote(text, _shown);
                }
                text.Append('}');
            }

            private static void Optional(StringBuilder text, string value)
            {
                if (value == null) text.Append("null");
                else TacJsonReader.Quote(text, value);
            }
        }
    }
}
