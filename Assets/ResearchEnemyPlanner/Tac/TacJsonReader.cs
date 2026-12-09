using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyTactical
{
    /// <summary>
    /// JSON 값 하나(연구용, 설계 LLMTest/docs/2026-12-09-tac-llm-unity-design.md FU2). LLM의 답과 가짜 묻는 길이 화면을 읽을 때만 쓴다.
    /// 정수와 실수를 따로 둔다: 시뮬레이터의 답 읽기(<c>read_answer</c>)가 점수를 "정수인가"로 가른다.
    /// </summary>
    internal sealed class TacJsonValue
    {
        internal enum Kinds
        {
            Null,
            Bool,
            Integer,
            Real,
            Text,
            List,
            Map
        }

        internal Kinds Kind { get; }
        internal bool Flag { get; }
        /// <summary>정수 값. long에 담기지 않는 수는 부호에 맞춰 가장 큰 값 · 가장 작은 값으로 둔다(범위 검사에서 걸린다).</summary>
        internal long Integer { get; }
        internal string Text { get; }
        internal List<TacJsonValue> Items { get; }
        internal Dictionary<string, TacJsonValue> Fields { get; }
        /// <summary>원문에서 이 값이 시작하는 자리.</summary>
        internal int Start { get; }
        /// <summary>원문에서 이 값이 끝난 바로 다음 자리.</summary>
        internal int End { get; }

        internal TacJsonValue(Kinds kind, int start, int end, bool flag = false, long integer = 0, string text = null,
            List<TacJsonValue> items = null, Dictionary<string, TacJsonValue> fields = null)
        {
            Kind = kind;
            Start = start;
            End = end;
            Flag = flag;
            Integer = integer;
            Text = text;
            Items = items;
            Fields = fields;
        }

        /// <summary>객체의 그 이름의 값. 객체가 아니거나 없으면 null.</summary>
        internal TacJsonValue Get(string name) => Fields != null && Fields.TryGetValue(name, out var value) ? value : null;
    }

    /// <summary>
    /// 작은 JSON 읽기(JSON 라이브러리를 쓰지 않는다. Core는 Unity도 외부 패키지도 참조하지 않는다).
    /// 받아들이는 글자는 파이썬 <c>json.loads</c>와 같게 맞췄다: 빈칸은 공백 · 탭 · 줄바꿈, 수는 <c>-?(0|[1-9]\d*)(\.\d+)?([eE][-+]?\d+)?</c>,
    /// <c>NaN</c> · <c>Infinity</c> · <c>-Infinity</c>는 실수, 글자 안의 제어 문자와 값 뒤의 남는 글자는 오류, 같은 이름이 둘이면 뒤의 것.
    /// </summary>
    internal static class TacJsonReader
    {
        private const int MaxDepth = 64;

        /// <summary>읽지 못하면 거짓이다.</summary>
        internal static bool TryParse(string text, out TacJsonValue value)
        {
            value = null;
            if (text == null) return false;
            int at = 0;
            Skip(text, ref at);
            if (!Value(text, ref at, 0, out var found)) return false;
            Skip(text, ref at);
            if (at != text.Length) return false;
            value = found;
            return true;
        }

        /// <summary>
        /// JSON 글자 하나(따옴표 포함). 파이썬 <c>json.dumps(…, ensure_ascii=False)</c>와 같은 꼴이다: 따옴표 · 역슬래시 · 제어 문자만 바꾼다.
        /// </summary>
        internal static void Quote(StringBuilder text, string value)
        {
            text.Append('"');
            foreach (char ch in value)
            {
                switch (ch)
                {
                    case '"': text.Append("\\\""); break;
                    case '\\': text.Append("\\\\"); break;
                    case '\n': text.Append("\\n"); break;
                    case '\r': text.Append("\\r"); break;
                    case '\t': text.Append("\\t"); break;
                    case '\b': text.Append("\\b"); break;
                    case '\f': text.Append("\\f"); break;
                    default:
                        if (ch < ' ') text.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                        else text.Append(ch);
                        break;
                }
            }
            text.Append('"');
        }

        private static void Skip(string text, ref int at)
        {
            while (at < text.Length && (text[at] == ' ' || text[at] == '\t' || text[at] == '\n' || text[at] == '\r')) at++;
        }

        private static bool Word(string text, int at, string word) =>
            string.CompareOrdinal(text, at, word, 0, word.Length) == 0;

        private static bool Value(string text, ref int at, int depth, out TacJsonValue value)
        {
            value = null;
            if (at >= text.Length || depth > MaxDepth) return false;
            int start = at;
            char ch = text[at];
            if (ch == '{') return Map(text, ref at, depth, out value);
            if (ch == '[') return List(text, ref at, depth, out value);
            if (ch == '"')
            {
                if (!String(text, ref at, out string found)) return false;
                value = new TacJsonValue(TacJsonValue.Kinds.Text, start, at, text: found);
                return true;
            }
            if (Word(text, at, "true"))
            {
                at += 4;
                value = new TacJsonValue(TacJsonValue.Kinds.Bool, start, at, flag: true);
                return true;
            }
            if (Word(text, at, "false"))
            {
                at += 5;
                value = new TacJsonValue(TacJsonValue.Kinds.Bool, start, at);
                return true;
            }
            if (Word(text, at, "null"))
            {
                at += 4;
                value = new TacJsonValue(TacJsonValue.Kinds.Null, start, at);
                return true;
            }
            foreach (string word in new[] { "NaN", "Infinity", "-Infinity" })
                if (Word(text, at, word))
                {
                    at += word.Length;
                    value = new TacJsonValue(TacJsonValue.Kinds.Real, start, at);
                    return true;
                }
            return Number(text, ref at, out value);
        }

        private static bool Number(string text, ref int at, out TacJsonValue value)
        {
            value = null;
            int start = at;
            if (at < text.Length && text[at] == '-') at++;
            if (at >= text.Length || text[at] < '0' || text[at] > '9') return false;
            if (text[at] == '0') at++;
            else
                while (at < text.Length && text[at] >= '0' && text[at] <= '9') at++;
            bool real = false;
            if (at + 1 < text.Length && text[at] == '.' && text[at + 1] >= '0' && text[at + 1] <= '9')
            {
                real = true;
                at++;
                while (at < text.Length && text[at] >= '0' && text[at] <= '9') at++;
            }
            if (at < text.Length && (text[at] == 'e' || text[at] == 'E'))
            {
                int mark = at + 1;
                if (mark < text.Length && (text[mark] == '+' || text[mark] == '-')) mark++;
                if (mark < text.Length && text[mark] >= '0' && text[mark] <= '9')
                {
                    real = true;
                    at = mark;
                    while (at < text.Length && text[at] >= '0' && text[at] <= '9') at++;
                }
            }
            if (real)
            {
                value = new TacJsonValue(TacJsonValue.Kinds.Real, start, at);
                return true;
            }
            string digits = text.Substring(start, at - start);
            if (!long.TryParse(digits, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long number))
                number = digits[0] == '-' ? long.MinValue : long.MaxValue;
            value = new TacJsonValue(TacJsonValue.Kinds.Integer, start, at, integer: number);
            return true;
        }

        private static bool String(string text, ref int at, out string value)
        {
            value = null;
            var found = new StringBuilder();
            at++;
            while (true)
            {
                if (at >= text.Length) return false;
                char ch = text[at++];
                if (ch == '"') break;
                if (ch < ' ') return false;
                if (ch != '\\')
                {
                    found.Append(ch);
                    continue;
                }
                if (at >= text.Length) return false;
                char escape = text[at++];
                switch (escape)
                {
                    case '"': found.Append('"'); break;
                    case '\\': found.Append('\\'); break;
                    case '/': found.Append('/'); break;
                    case 'b': found.Append('\b'); break;
                    case 'f': found.Append('\f'); break;
                    case 'n': found.Append('\n'); break;
                    case 'r': found.Append('\r'); break;
                    case 't': found.Append('\t'); break;
                    case 'u':
                        if (at + 4 > text.Length) return false;
                        int code = 0;
                        for (int i = 0; i < 4; i++)
                        {
                            int digit = Hex(text[at + i]);
                            if (digit < 0) return false;
                            code = code * 16 + digit;
                        }
                        at += 4;
                        found.Append((char)code);
                        break;
                    default: return false;
                }
            }
            value = found.ToString();
            return true;
        }

        private static int Hex(char ch) =>
            ch >= '0' && ch <= '9' ? ch - '0' : ch >= 'a' && ch <= 'f' ? ch - 'a' + 10 : ch >= 'A' && ch <= 'F' ? ch - 'A' + 10 : -1;

        private static bool List(string text, ref int at, int depth, out TacJsonValue value)
        {
            value = null;
            int start = at++;
            var items = new List<TacJsonValue>();
            Skip(text, ref at);
            if (at < text.Length && text[at] == ']') at++;
            else
                while (true)
                {
                    Skip(text, ref at);
                    if (!Value(text, ref at, depth + 1, out var item)) return false;
                    items.Add(item);
                    Skip(text, ref at);
                    if (at >= text.Length) return false;
                    char ch = text[at++];
                    if (ch == ']') break;
                    if (ch != ',') return false;
                }
            value = new TacJsonValue(TacJsonValue.Kinds.List, start, at, items: items);
            return true;
        }

        private static bool Map(string text, ref int at, int depth, out TacJsonValue value)
        {
            value = null;
            int start = at++;
            var fields = new Dictionary<string, TacJsonValue>(StringComparer.Ordinal);
            Skip(text, ref at);
            if (at < text.Length && text[at] == '}') at++;
            else
                while (true)
                {
                    Skip(text, ref at);
                    if (at >= text.Length || text[at] != '"' || !String(text, ref at, out string name)) return false;
                    Skip(text, ref at);
                    if (at >= text.Length || text[at++] != ':') return false;
                    Skip(text, ref at);
                    if (!Value(text, ref at, depth + 1, out var item)) return false;
                    fields[name] = item;
                    Skip(text, ref at);
                    if (at >= text.Length) return false;
                    char ch = text[at++];
                    if (ch == '}') break;
                    if (ch != ',') return false;
                }
            value = new TacJsonValue(TacJsonValue.Kinds.Map, start, at, fields: fields);
            return true;
        }
    }
}
