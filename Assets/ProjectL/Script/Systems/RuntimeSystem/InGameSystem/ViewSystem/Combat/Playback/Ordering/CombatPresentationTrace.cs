#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Ordering
{
    /// <summary>
    /// 결과 재생의 에디터 전용 추적 기록입니다(행동 단위 연출 순서 설계 AO8, 계획 TP-12·TP-19).
    /// 결과마다 사건별로 형식·주체·구간·계획·역할·시작/완료 시각·마지막으로 기다린 이유를 남깁니다. 시각은 그 결과 재생 시계(초, 배속 반영)입니다.
    /// </summary>
    /// <remarks>
    /// <para>최근 <see cref="KeptResults"/>개 결과만 남기고 오래된 것부터 버립니다. 재생을 끝내거나 도메인을 다시 읽으면 비웁니다.</para>
    /// <para>
    /// 순차 재생기(<see cref="OrderedCombatPresentation"/>)의 에디터 전용 부분 파일이 쓰고, 설정 표 SO 인스펙터 칸(계획 Tc.6)이 읽습니다.
    /// 콘솔 출력은 메뉴 <see cref="ConsoleMenu"/>로 켜고 끕니다(이 PC만, 기본 꺼짐). 켜면 결과가 끝날 때(취소 포함) 그 결과를 한 번에 남깁니다.
    /// </para>
    /// </remarks>
    internal static class CombatPresentationTrace
    {
        internal const int KeptResults = 5;
        private const string ConsoleMenu = "ProjectL/Combat/연출 순서 콘솔 출력";
        private const string ConsolePrefsKey = "ProjectL.Combat.PresentationTrace.Console";

        private static readonly List<ResultRecord> _results = new();

        /// <summary>최근 결과 기록입니다(오래된 것부터). 읽기만 합니다.</summary>
        internal static IReadOnlyList<ResultRecord> Results => _results;

        /// <summary>기록이 바뀔 때마다 오릅니다. 인스펙터가 다시 그릴지 볼 때 씁니다.</summary>
        internal static int Version { get; private set; }

        /// <summary>결과가 끝날 때 콘솔에 남길지입니다(EditorPrefs, 이 PC만).</summary>
        internal static bool ConsoleOutput
        {
            get => EditorPrefs.GetBool(ConsolePrefsKey, false);
            set => EditorPrefs.SetBool(ConsolePrefsKey, value);
        }

        /// <summary>결과 하나의 기록을 새로 엽니다. 남길 수를 넘으면 가장 오래된 기록을 버립니다.</summary>
        internal static ResultRecord Begin(string label)
        {
            var record = new ResultRecord(label);
            if (_results.Count >= KeptResults)
                _results.RemoveAt(0);
            _results.Add(record);
            Version++;
            return record;
        }

        /// <summary>결과 하나의 기록을 닫습니다. 콘솔 출력이 켜져 있으면 그 결과를 한 번에 남깁니다.</summary>
        internal static void End(ResultRecord record, bool cancelled, float clock)
        {
            if (record == null || record.Ended) return;
            record.Ended = true;
            record.Cancelled = cancelled;
            record.Duration = clock;
            Version++;
            if (ConsoleOutput)
                Debug.Log(Describe(record));
        }

        /// <summary>기록 하나가 바뀌었음을 알립니다(시작·완료·기다린 이유).</summary>
        internal static void Touch() => Version++;

        /// <summary>결과 하나를 여러 줄 글로 씁니다(콘솔 출력·복사용).</summary>
        internal static string Describe(ResultRecord record)
        {
            var text = new StringBuilder();
            text.Append("[연출 순서] ").Append(record.Label);
            if (record.Cancelled) text.Append(" (취소)");
            text.Append(" — ").Append(record.Duration.ToString("0.00")).Append("초").AppendLine();
            foreach (EventRecord e in record.Events)
                text.AppendLine(e.Describe());
            return text.ToString();
        }

        internal static void Clear()
        {
            if (_results.Count == 0) return;
            _results.Clear();
            Version++;
        }

        [MenuItem(ConsoleMenu)]
        private static void ToggleConsole() => ConsoleOutput = !ConsoleOutput;

        [MenuItem(ConsoleMenu, true)]
        private static bool ValidateConsole()
        {
            Menu.SetChecked(ConsoleMenu, ConsoleOutput);
            return true;
        }

        // 도메인 리로드를 끈 채 재생을 시작해도 이전 재생의 기록이 남지 않게 합니다(DB SO 실시간 반영과 같은 방식).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => Clear();

        [InitializeOnLoadMethod]
        private static void HookPlayMode()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode) Clear();
        }

        /// <summary>결과 하나의 기록입니다.</summary>
        internal sealed class ResultRecord
        {
            internal ResultRecord(string label)
            {
                Label = label;
            }

            internal string Label { get; }
            internal List<EventRecord> Events { get; } = new();
            internal bool Ended { get; set; }
            internal bool Cancelled { get; set; }
            internal float Duration { get; set; }
        }

        /// <summary>사건 하나의 기록입니다. 시각이 음수면 아직 그 일이 없었습니다.</summary>
        internal sealed class EventRecord
        {
            internal EventRecord(int index, string type, string subject, int segment, string plan, string role, string beat)
            {
                Index = index;
                Type = type;
                Subject = subject;
                Segment = segment;
                Plan = plan;
                Role = role;
                Beat = beat;
            }

            internal int Index { get; }
            internal string Type { get; }
            internal string Subject { get; }
            internal int Segment { get; }
            internal string Plan { get; }
            internal string Role { get; }
            /// <summary>사건 전체 항목이 든 박자의 화면 이름입니다(①·② 등). 박자 목록을 쓰지 않는 구간이면 null입니다.</summary>
            internal string Beat { get; }
            internal float StartedAt { get; set; } = -1f;
            /// <summary>앞 부분 항목(반사 숫자)을 낸 시각입니다. 없으면 음수입니다.</summary>
            internal float EarlyPartAt { get; set; } = -1f;
            internal float CompletedAt { get; set; } = -1f;
            /// <summary>시작 전 마지막으로 기다린 이유입니다. "순서"는 계획이, 그 밖은 표시의 막는 이유(<c>CombatStartBlock</c>)입니다.</summary>
            internal string LastWait { get; set; }

            internal string Describe()
            {
                var text = new StringBuilder();
                text.Append('[').Append(Index).Append("] ").Append(Type);
                if (!string.IsNullOrEmpty(Subject)) text.Append(" 주체 ").Append(Subject);
                text.Append(" | 구간 ").Append(Segment).Append(' ').Append(Plan);
                if (!string.IsNullOrEmpty(Role)) text.Append(" · ").Append(Role);
                if (!string.IsNullOrEmpty(Beat)) text.Append(" · 박자 ").Append(Beat);
                if (EarlyPartAt >= 0f) text.Append(" | 앞 부분 ").Append(Seconds(EarlyPartAt));
                text.Append(" | 시작 ").Append(Seconds(StartedAt)).Append(" · 완료 ").Append(Seconds(CompletedAt));
                if (!string.IsNullOrEmpty(LastWait)) text.Append(" | 기다림 ").Append(LastWait);
                return text.ToString();
            }

            internal static string Seconds(float value) => value < 0f ? "-" : value.ToString("0.00");
        }
    }
}
#endif
