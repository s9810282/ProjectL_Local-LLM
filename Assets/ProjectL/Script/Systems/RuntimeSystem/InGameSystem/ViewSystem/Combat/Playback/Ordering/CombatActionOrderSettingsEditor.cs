#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.CombatPresentationSettings.Item;
using UnityEditor;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Ordering
{
    /// <summary>
    /// 전투 연출 설정 표 SO의 인스펙터입니다(행동 단위 연출 순서 설계 AO10, 계획 TP-18·Tc.6). 기존 칸을 그대로 그린 뒤 맨 아래에 읽기 전용 접이 칸 둘을 더합니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// "행동 연출 순서 표"는 순서 원본의 행동 종류 → 계획 표(<see cref="CombatPresentationOrder.Plans"/>)와 공격 계획의 박자 목록(<see cref="CombatAttackActionPlan.Beats"/>)을
    /// 그대로 그립니다. 실제로 도는 표를 읽기만 해서 사본이 없습니다(설계 AO9 — 보이는 표 = 도는 표). 재생하지 않아도 보입니다.
    /// </para>
    /// <para>
    /// "마지막 결과"는 재생 중에만 보입니다. 추적 기록(<see cref="CombatPresentationTrace"/>)의 최근 결과를 행동 구간·박자로 묶어 보여,
    /// 같은 박자 항목(예: ② 명중·밀림)이 실제로 같은 때 시작했는지 볼 수 있습니다. 칸이 열려 있을 때만 계속 다시 그립니다.
    /// </para>
    /// <para>그리는 코드는 View 재생 쪽에 둡니다. DB 쪽 편집기 폴더에 두면 DB가 View 재생 코드를 알게 되어 방향이 뒤집힙니다(설계 AO10). 값을 바꾸지 않습니다.</para>
    /// </remarks>
    [CustomEditor(typeof(CombatPresentationSettingsDataSO))]
    internal sealed class CombatActionOrderSettingsEditor : UnityEditor.Editor
    {
        private const string DefaultPlanLine = "기본 계획 — 지금 규칙(Core 순서 + 같은 근원 묶음, 특수 규칙)";

        private static bool _showTable;
        private static bool _showResults;
        private static readonly HashSet<int> _openResults = new();
        private static GUIStyle _wrapped;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space(12f);
            _wrapped ??= new GUIStyle(EditorStyles.label) { wordWrap = true, richText = false };

            _showTable = EditorGUILayout.Foldout(_showTable, "행동 연출 순서 표 (읽기 전용)", true);
            if (_showTable)
                using (new EditorGUI.IndentLevelScope())
                    DrawTable();

            _showResults = EditorGUILayout.Foldout(_showResults, "마지막 결과 (재생 중, 최근 " + CombatPresentationTrace.KeptResults + "개)", true);
            if (_showResults)
                using (new EditorGUI.IndentLevelScope())
                    DrawResults();
        }

        // 재생 중 결과 칸이 열려 있을 때만 계속 다시 그립니다(닫혀 있으면 비용 없음).
        public override bool RequiresConstantRepaint() => _showResults && EditorApplication.isPlaying;

        private static void DrawTable()
        {
            EditorGUILayout.LabelField("행동 종류 → 계획", EditorStyles.boldLabel);
            IReadOnlyList<CombatActionPlanRow> plans = CombatPresentationOrder.Plans;
            for (int i = 0; i < plans.Count; i++)
                EditorGUILayout.LabelField($"{plans[i].Action} ({plans[i].ActionStart.Name}) → {PlanName(plans[i].Plan)}", _wrapped);
            EditorGUILayout.LabelField("그 밖의 행동 → " + DefaultPlanLine, _wrapped);
            EditorGUILayout.LabelField("반사 숫자(②′)는 기본 계획 행동(보스 패턴 등)에서도 같은 줄로 냅니다.", _wrapped);

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("공격 계획 박자 목록", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("같은 박자 항목은 함께 시작하고 서로 기다리지 않습니다. 같은 유닛 사건 순서와 기본 규칙(④) 장벽은 늘 지킵니다.", _wrapped);
            IReadOnlyList<CombatActionBeat> beats = CombatAttackActionPlan.Beats;
            for (int b = 0; b < beats.Count; b++)
            {
                CombatActionBeat beat = beats[b];
                EditorGUILayout.LabelField($"{beat.Label} {TriggerName(beat.Trigger)} — {ItemsOf(beat)}", EditorStyles.boldLabel);
                if (!string.IsNullOrEmpty(beat.Description))
                    using (new EditorGUI.IndentLevelScope())
                        EditorGUILayout.LabelField(beat.Description, _wrapped);
            }
        }

        private static void DrawResults()
        {
            if (!EditorApplication.isPlaying)
            {
                EditorGUILayout.LabelField("재생 중에만 보입니다.", _wrapped);
                return;
            }
            IReadOnlyList<CombatPresentationTrace.ResultRecord> results = CombatPresentationTrace.Results;
            if (results.Count == 0)
            {
                EditorGUILayout.LabelField("아직 재생한 결과가 없습니다.", _wrapped);
                return;
            }
            // 최근 결과가 위에 오게 거꾸로 그립니다.
            for (int r = results.Count - 1; r >= 0; r--)
            {
                CombatPresentationTrace.ResultRecord result = results[r];
                int key = result.GetHashCode();
                string title = result.Label + (result.Ended ? $" — {result.Duration:0.00}초" : " — 재생 중") + (result.Cancelled ? " (취소)" : string.Empty);
                bool open = EditorGUILayout.Foldout(_openResults.Contains(key), title, true);
                if (open) _openResults.Add(key);
                else _openResults.Remove(key);
                if (!open) continue;
                using (new EditorGUI.IndentLevelScope())
                    DrawResult(result);
            }
        }

        // 결과 하나를 행동 구간마다, 공격 계획 구간은 박자 목록 순서로 묶어 그립니다. 박자가 없는 사건(기본 계획 구간)은 사건 순서대로입니다.
        private static void DrawResult(CombatPresentationTrace.ResultRecord result)
        {
            List<CombatPresentationTrace.EventRecord> events = result.Events;
            int i = 0;
            while (i < events.Count)
            {
                int segment = events[i].Segment;
                int end = i;
                while (end < events.Count && events[end].Segment == segment) end++;
                EditorGUILayout.LabelField($"구간 {segment} · {events[i].Plan}", EditorStyles.boldLabel);
                using (new EditorGUI.IndentLevelScope())
                {
                    IReadOnlyList<CombatActionBeat> beats = CombatAttackActionPlan.Beats;
                    bool anyBeat = false;
                    for (int b = 0; b < beats.Count; b++)
                    {
                        bool header = false;
                        for (int k = i; k < end; k++)
                        {
                            if (events[k].Beat != beats[b].Label) continue;
                            if (!header)
                            {
                                EditorGUILayout.LabelField($"{beats[b].Label} {TriggerName(beats[b].Trigger)}", EditorStyles.miniBoldLabel);
                                header = true;
                                anyBeat = true;
                            }
                            EditorGUILayout.LabelField(LineOf(events[k]), _wrapped);
                        }
                    }
                    for (int k = i; k < end; k++)
                    {
                        if (anyBeat && events[k].Beat != null) continue;
                        EditorGUILayout.LabelField(LineOf(events[k]), _wrapped);
                    }
                }
                i = end;
            }
        }

        private static string LineOf(CombatPresentationTrace.EventRecord e)
        {
            var text = new StringBuilder();
            text.Append('[').Append(e.Index).Append("] ").Append(e.Type);
            if (!string.IsNullOrEmpty(e.Subject)) text.Append(" 주체 ").Append(e.Subject);
            if (!string.IsNullOrEmpty(e.Role)) text.Append(" · ").Append(e.Role);
            if (e.EarlyPartAt >= 0f) text.Append(" | 앞 부분 ").Append(CombatPresentationTrace.EventRecord.Seconds(e.EarlyPartAt));
            text.Append(" | 시작 ").Append(CombatPresentationTrace.EventRecord.Seconds(e.StartedAt))
                .Append(" · 완료 ").Append(CombatPresentationTrace.EventRecord.Seconds(e.CompletedAt));
            if (e.StartedAt < 0f && !string.IsNullOrEmpty(e.LastWait)) text.Append(" | 기다림 ").Append(e.LastWait);
            return text.ToString();
        }

        private static string ItemsOf(CombatActionBeat beat)
        {
            var text = new StringBuilder();
            for (int i = 0; i < beat.Items.Count; i++)
            {
                if (i > 0) text.Append(" · ");
                text.Append(CombatEventRoleNames.Of(beat.Items[i].Role));
                if (beat.Items[i].Part != CombatEventPart.Whole) text.Append('(').Append(PartName(beat.Items[i].Part)).Append(')');
            }
            return text.ToString();
        }

        private static string PlanName(CombatActionPlanKind plan) => plan switch
        {
            CombatActionPlanKind.Attack => "공격 계획(박자 목록)",
            _ => "기본 계획",
        };

        private static string TriggerName(CombatBeatTrigger trigger) => trigger switch
        {
            CombatBeatTrigger.ActionStart => "행동 시작",
            CombatBeatTrigger.TargetContacted => "대상 첫 접촉",
            CombatBeatTrigger.TargetReleased => "대상 해제",
            CombatBeatTrigger.SourceEnded => "동작 끝",
            CombatBeatTrigger.DefaultRule => "기본 규칙",
            CombatBeatTrigger.SegmentEnd => "구간 끝",
            _ => trigger.ToString(),
        };

        private static string PartName(CombatEventPart part) => part switch
        {
            CombatEventPart.ReflectionPreview => "숫자·소리",
            _ => part.ToString(),
        };
    }
}
#endif
