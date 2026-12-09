using System;
using System.Collections.Generic;
using System.Text;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyTactical
{
    /// <summary>
    /// 가짜 묻는 길(연구용, 설계 LLMTest/docs/2026-12-09-tac-llm-unity-design.md FU9). LLM 없이 고르는 층의 흐름을 확인할 때 하네스와 결정 내보내기가 쓴다.
    /// 화면의 사실만으로 답한다. 같은 규칙의 가짜가 시뮬레이터 쪽 견줌 도구(<c>LLMTest/tools/core_tac_compare.py</c>)에 있어,
    /// 같은 판에서 게임 Core와 시뮬레이터가 같은 수를 두는지 본다(설계 U3). 게임은 이 파일을 부르지 않는다.
    /// 규칙
    ///   safest   덜 맞는 쪽: canDie가 거짓인 후보 먼저, 다음으로 expectedHpLoss가 가장 낮은 후보.
    ///   boldest  앞서는 쪽: 치는 후보(hits가 있는 것) 먼저, 다음으로 stepsToAttackCell.after가 가장 작은 후보(null은 맨 뒤).
    ///   first    늘 첫 별칭. 두 순서에서 다른 묶음을 가리키므로 일부러 갈린다.
    ///   garbage  못 읽을 답.
    ///   refuse   요청 오류.
    ///   silent   답이 없다(표를 채우지 않는다. 고르는 층이 시간 초과로 넘어간다).
    ///   mixed    화면 글자의 합으로 위의 넷(garbage · first · safest · boldest)을 고른다. 두 순서의 화면은 글자의 구성이 같아 같은 규칙이 걸린다.
    /// 동점은 후보의 사실 글자(id를 뺀, 화면에 적힌 빈칸 없는 JSON 조각)를 글자 순서로 견줘 가장 앞인 것으로 깬다.
    /// </summary>
    internal static class TacFakeOracle
    {
        internal static readonly string[] Names = { "safest", "boldest", "first", "garbage", "refuse", "silent", "mixed" };

        /// <summary>못 읽을 답의 글자(JSON이 아니다).</summary>
        internal const string Garbage = "c99";

        /// <summary>그 이름의 가짜 묻는 길. 모르는 이름이면 예외다.</summary>
        internal static Func<string, string, string, TacOracleTicket> Of(string name)
        {
            if (Array.IndexOf(Names, name) < 0) throw new ArgumentException("모르는 가짜 묻는 길: " + name);
            return (system, user, schema) =>
            {
                var ticket = new TacOracleTicket();
                if (name == "silent") return ticket;
                if (name == "refuse")
                {
                    ticket.Fail("request", "가짜 요청 오류", 1);
                    return ticket;
                }
                ticket.Complete(Answer(name, user, schema), 1);
                return ticket;
            };
        }

        /// <summary>mixed가 이 화면에서 쓰는 규칙. 화면의 모든 글자 값의 합을 7로 나눈 나머지로 정한다(0 garbage, 1 first, 2~4 safest, 5~6 boldest).</summary>
        internal static string MixedRule(string user)
        {
            long sum = 0;
            foreach (char ch in user) sum += ch;
            int slot = (int)(sum % 7);
            return slot == 0 ? "garbage" : slot == 1 ? "first" : slot <= 4 ? "safest" : "boldest";
        }

        /// <summary>
        /// 답 글자. 고른 별칭에 9점, 나머지에 1점을 준 JSON이다(빈칸 없음). 형식에 reason이 있으면 이유 문장도 적는다.
        /// </summary>
        internal static string Answer(string name, string user, string schema)
        {
            if (name == "mixed") name = MixedRule(user);
            if (name == "garbage") return Garbage;
            if (!TacJsonReader.TryParse(user, out var screen)) return Garbage;
            var candidates = screen.Get("candidates");
            if (candidates == null || candidates.Kind != TacJsonValue.Kinds.List || candidates.Items.Count == 0) return Garbage;
            var ids = new List<string>();
            foreach (var candidate in candidates.Items) ids.Add(candidate.Get("id")?.Text ?? "");
            int chosen = 0;
            if (name != "first")
                for (int i = 1; i < candidates.Items.Count; i++)
                    if (Compare(name, user, candidates.Items[i], candidates.Items[chosen]) < 0) chosen = i;
            var text = new StringBuilder(64);
            text.Append("{\"scores\":[");
            for (int i = 0; i < ids.Count; i++)
            {
                if (i > 0) text.Append(',');
                text.Append(i == chosen ? '9' : '1');
            }
            text.Append("],\"choice\":");
            TacJsonReader.Quote(text, ids[chosen]);
            if (schema != null && schema.Contains("\"reason\"")) text.Append(",\"reason\":\"가짜 답\"");
            text.Append('}');
            return text.ToString();
        }

        /// <summary>후보의 사실 글자: 화면에 적힌 그 후보에서 id를 뺀 조각(<c>{"action":…}</c>).</summary>
        internal static string Fragment(string user, TacJsonValue candidate)
        {
            string raw = user.Substring(candidate.Start, candidate.End - candidate.Start);
            int comma = raw.IndexOf(',');
            return comma < 0 ? "{}" : "{" + raw.Substring(comma + 1);
        }

        private static int Compare(string name, string user, TacJsonValue left, TacJsonValue right)
        {
            int order;
            if (name == "safest")
            {
                var mine = left.Get("nextPlayerTurn");
                var theirs = right.Get("nextPlayerTurn");
                order = Flag(mine?.Get("canDie")).CompareTo(Flag(theirs?.Get("canDie")));
                if (order != 0) return order;
                order = Number(mine?.Get("expectedHpLoss")).CompareTo(Number(theirs?.Get("expectedHpLoss")));
                if (order != 0) return order;
            }
            else
            {
                order = Idle(left).CompareTo(Idle(right));
                if (order != 0) return order;
                var mine = left.Get("stepsToAttackCell")?.Get("after");
                var theirs = right.Get("stepsToAttackCell")?.Get("after");
                order = Unknown(mine).CompareTo(Unknown(theirs));
                if (order != 0) return order;
                order = Number(mine).CompareTo(Number(theirs));
                if (order != 0) return order;
            }
            return Math.Sign(string.CompareOrdinal(Fragment(user, left), Fragment(user, right)));
        }

        private static bool Flag(TacJsonValue value) => value != null && value.Kind == TacJsonValue.Kinds.Bool && value.Flag;

        private static long Number(TacJsonValue value) => value != null && value.Kind == TacJsonValue.Kinds.Integer ? value.Integer : 0;

        private static bool Unknown(TacJsonValue value) => value == null || value.Kind != TacJsonValue.Kinds.Integer;

        /// <summary>치지 않는 후보인가(hits가 비었다).</summary>
        private static bool Idle(TacJsonValue candidate)
        {
            var hits = candidate.Get("hits");
            return hits == null || hits.Kind != TacJsonValue.Kinds.List || hits.Items.Count == 0;
        }
    }
}
