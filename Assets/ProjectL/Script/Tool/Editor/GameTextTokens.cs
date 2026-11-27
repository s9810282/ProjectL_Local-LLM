using System;
using System.Collections.Generic;
using System.Linq;

namespace ProjectL.Tool.Editor
{
    /// <summary>설명 칸에 이미 등록된 이름·숫자 토큰을 글을 고치는 동안 보존합니다.</summary>
    internal static class GameTextTokens
    {
        internal static string Validate(string original, string draft)
        {
            string error = Read(original, out var before);
            if (error != null) return "저장된 원문의 토큰을 먼저 확인하세요. " + error;
            error = Read(draft, out var after);
            if (error != null) return error;
            if (before.SetEquals(after)) return null;

            var messages = new List<string>(2);
            string missing = Format(before.Except(after, StringComparer.Ordinal));
            string added = Format(after.Except(before, StringComparer.Ordinal));
            if (missing.Length != 0) messages.Add("빠진 토큰을 복원하세요. " + missing);
            if (added.Length != 0) messages.Add("원문에 없는 토큰을 확인하세요. " + added);
            return string.Join("\n", messages);
        }

        /// <summary>고치기 칸에 표시할 원문 토큰을 중복 없이 돌려줍니다.</summary>
        internal static string Describe(string original)
        {
            string error = Read(original, out var tokens);
            return error ?? Format(tokens);
        }

        private static string Read(string text, out SortedSet<string> tokens)
        {
            tokens = new SortedSet<string>(StringComparer.Ordinal);
            text ??= string.Empty;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c != '{' && c != '}') continue;
                if (i + 1 < text.Length && text[i + 1] == c)
                {
                    i++;
                    continue;
                }
                if (c == '}') return $"{i + 1}번째 글자의 닫는 중괄호에 짝이 없습니다.";

                int end = text.IndexOf('}', i + 1);
                if (end < 0) return $"{i + 1}번째 글자에서 연 중괄호를 닫아 주세요.";
                string name = text.Substring(i + 1, end - i - 1);
                if (!IsToken(name))
                    return $"{i + 1}번째 글자의 토큰 '{{{name}}}'을 확인하세요. 일반 중괄호는 두 번씩 입력합니다.";
                tokens.Add(name);
                i = end;
            }
            return null;
        }

        private static bool IsToken(string name)
        {
            if (name.Length == 0 || name.Contains('{')) return false;
            if (name[0] >= '0' && name[0] <= '9')
            {
                // string.Format 계열의 숫자 자리입니다. 기존 정렬·서식이 있으면 그 표기 전체를 보존합니다.
                int i = 1;
                while (i < name.Length && name[i] >= '0' && name[i] <= '9') i++;
                while (i < name.Length && name[i] == ' ') i++;
                return i == name.Length || name[i] == ',' || name[i] == ':';
            }
            // 게임 DescriptionToken의 이름 규칙이며 별칭도 원문 그대로 구분합니다.
            if (!(char.IsLetter(name[0]) || name[0] == '_')) return false;
            for (int i = 1; i < name.Length; i++)
                if (!(char.IsLetterOrDigit(name[i]) || name[i] == '_')) return false;
            return true;
        }

        private static string Format(IEnumerable<string> tokens) =>
            string.Join(", ", tokens.Select(token => "{" + token + "}"));
    }
}
