using System;
using System.Collections.Generic;
using System.Text;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.BossPattern.Item;
using ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase.ViewTable;
using ProjectL.Systems.RuntimeSystem.Common.Descriptions;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Global;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Descriptions.BossPatterns;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Selection
{
    /// <summary>
    /// 특성이 아닌 보스 패턴(2장 꼬리 보스·1장 음파 보스)을 정보창 능력 줄로 만듭니다(보스 패턴 정보창 설계 BI4·BI5).
    /// 고른 유닛이 보스인지 판단하는 곳은 <see cref="Append"/> 하나이고, 체력 경계·예약·단계 줄의 문구와 형식도 이 클래스 한 곳입니다.
    /// </summary>
    /// <remarks>
    /// <para>전투 표시 표 묶음(<see cref="CombatDisplayTables"/>)을 만들 때 한 번 만들고, 그때 토큰 표의 키마다 외형 줄과 설명 틀을 확인합니다(설계 BI6, 계획 TP-3). 숨긴 줄(외형 줄의 숨김 칸)도 검사하고 정보창에만 붙이지 않습니다.
    /// 운영에서는 부트의 View 초기화이고, 줄이나 토큰이 틀리면 그 자리에서 멈춥니다.</para>
    /// <para>값은 Core 패턴 사실에서만 읽습니다. 경계 체력·소모 여부·국면은 Core가 정한 값 그대로이고, 여기서는 다시 계산하지 않습니다.</para>
    /// <para>표 묶음은 부트에 한 번 만들어 연결마다 같이 쓰므로, 줄 만들기 버퍼는 필드로 두지 않고 <see cref="Append"/>마다 지역으로 씁니다(검토 L5).
    /// 보스를 고른 정보창 갱신 때만 할당합니다. 남는 바뀌는 상태는 모르는 키 경고를 한 번만 내는 기록뿐입니다.</para>
    /// </remarks>
    internal sealed class CombatBossPatternTexts
    {
        // 지난 체력 경계를 흐린 취소선으로 씁니다(설계 BI4, 계획 TP-7).
        private const string ConsumedOpen = "<color=#8C8C8C><s>";
        private const string ConsumedClose = "</s></color>";

        private readonly Dictionary<BossPatternKey, Entry> _entries = new();
        // 토큰 표에 없는 Core 키는 붙이지 않고 키마다 한 번만 알립니다(설계 P4).
        private readonly HashSet<BossPatternKey> _warnedKeys = new();

        internal CombatBossPatternTexts(IBossPatternVisualTableQuery visuals)
        {
            if (visuals == null)
                throw new ArgumentNullException(nameof(visuals));

            foreach (BossPatternKey key in BossPatternDescriptionBindings.Keys)
            {
                if (!visuals.TryGet(key, out BossPatternVisualData look))
                    throw new InvalidOperationException(
                        $"[CombatBossPatternTexts] 보스 패턴 외형 줄이 없습니다: {key}. BossPatternVisual 표에 줄을 더하세요.");
                BossPatternDescriptionBindings.TryGet(key, out BossPatternDescriptionBindings.Row row);
                DescriptionTemplate<IBossPatternFacts> template = row.Prepare($"BossPatternVisual {key} description", Normalize(look.Description));
                _entries.Add(key, new Entry(look, row, template, Normalize(look.FriendlyFireDescription)));
            }
        }

        /// <summary>
        /// 고른 유닛이 이 표시 사실의 보스면 그 패턴 줄을 능력 줄 뒤에 붙인 새 배열을 돌려줍니다. 보스가 아니면 받은 배열을 그대로 돌려줍니다.
        /// 패턴 줄이 대신하는 특성(음파 → 음파 특성)은 뺍니다(설계 BI3·BI5, 계획 TP-10).
        /// </summary>
        /// <param name="abilities">특성 줄입니다. 바꾸지 않습니다.</param>
        /// <param name="id">정보창이 고른 유닛입니다.</param>
        /// <param name="tailBoss">2장 꼬리 보스 표시 사실입니다. 일반 전투면 null입니다.</param>
        /// <param name="stage1Boss">고른 유닛의 범위 답에 실린 1장 음파 보스 표시 사실입니다. 답이 없거나 음파 보스가 아니면 null입니다.</param>
        internal UnitCardTraitContent[] Append(UnitCardTraitContent[] abilities, EntityId id,
            TailBossPresentation tailBoss, Stage1BossPresentation stage1Boss)
        {
            if (abilities == null)
                throw new ArgumentNullException(nameof(abilities));
            if (id.IsEmpty)
                return abilities;
            if (tailBoss != null && tailBoss.BossId == id)
                return AppendPatterns(abilities, tailBoss.Patterns, tailBoss, null);
            if (stage1Boss != null && stage1Boss.BossId == id)
                return AppendPatterns(abilities, stage1Boss.Patterns, null, stage1Boss);
            return abilities;
        }

        private UnitCardTraitContent[] AppendPatterns(UnitCardTraitContent[] abilities, IReadOnlyList<IBossPatternFacts> patterns,
            TailBossPresentation tailBoss, Stage1BossPresentation stage1Boss)
        {
            var patternRows = new List<UnitCardTraitContent>(patterns.Count);
            var text = new StringBuilder();
            for (int i = 0; i < patterns.Count; i++)
            {
                IBossPatternFacts facts = patterns[i];
                if (facts == null || !_entries.TryGetValue(facts.Key, out Entry entry))
                {
                    WarnUnknown(facts);
                    continue;
                }
                // 외형 줄에서 숨긴 패턴(지금은 발구르기, 설계 Q-BI11)은 조용히 건너뜁니다.
                if (entry.Look.HideInUnitInfo)
                    continue;
                patternRows.Add(new UnitCardTraitContent(TraitKey.None, TraitOrigin.Unit, entry.Look.Icon, entry.Look.DisplayName,
                    Describe(text, entry, facts, tailBoss, stage1Boss), level: null));
            }
            if (patternRows.Count == 0)
                return abilities;

            var result = new List<UnitCardTraitContent>(abilities.Length + patternRows.Count);
            for (int i = 0; i < abilities.Length; i++)
            {
                if (!IsReplaced(abilities[i], patterns))
                    result.Add(abilities[i]);
            }
            result.AddRange(patternRows);
            return result.ToArray();
        }

        // 특성 줄이 보여 줄 패턴 중 하나가 대신하는 특성인지입니다. 숨긴 패턴은 대신하지 않습니다(그 특성 칸이 남음). 플레이어 스킬 줄은 특성이 아니라 빼지 않습니다.
        private bool IsReplaced(UnitCardTraitContent ability, IReadOnlyList<IBossPatternFacts> patterns)
        {
            if (ability.IsPlayerSkill || ability.Key == TraitKey.None)
                return false;
            for (int i = 0; i < patterns.Count; i++)
            {
                if (patterns[i] != null && _entries.TryGetValue(patterns[i].Key, out Entry entry)
                    && !entry.Look.HideInUnitInfo && entry.Row.ReplacedTrait == ability.Key)
                    return true;
            }
            return false;
        }

        // 설명 = 틀 결과 + (아군 피해면 그 줄) + 상태 줄(체력 경계·휩쓸기 예약·1장 단계)입니다(설계 BI4).
        private static string Describe(StringBuilder text, Entry entry, IBossPatternFacts facts, TailBossPresentation tailBoss,
            Stage1BossPresentation stage1Boss)
        {
            text.Clear();
            text.Append(entry.Template.Format(facts));
            if (entry.FriendlyFireLine.Length > 0 && entry.Row.IsFriendlyFire(facts))
                AppendLine(text, entry.FriendlyFireLine);

            switch (facts)
            {
                case TailSweepPatternFacts sweep:
                    for (int i = 0; i < sweep.Thresholds.Count; i++)
                        AppendThreshold(text, i, sweep.Thresholds[i].Percent, sweep.Thresholds[i].Health, sweep.Thresholds[i].Consumed);
                    if (tailBoss != null && tailBoss.PendingSweep)
                        AppendLine(text, "꼬리 휩쓸기 예약됨");
                    break;
                case Stage1StompPatternFacts stomp:
                    for (int i = 0; i < stomp.Thresholds.Count; i++)
                        AppendThreshold(text, i, stomp.Thresholds[i].Percent, stomp.Thresholds[i].Health, stomp.Thresholds[i].Consumed);
                    break;
            }

            if (stage1Boss != null && TryGetPhaseLine(stage1Boss.Phase, out BossPatternKey phaseKey, out string phaseLine)
                && phaseKey == facts.Key)
                AppendLine(text, phaseLine);
            return text.ToString();
        }

        // 체력 경계 줄은 2장 휩쓸기와 1장 발구르기가 같은 형식을 씁니다(설계 P2): "체력 경계: 80%(800) · 50%(500)".
        // 첫 경계(index 0)가 줄을 열고, 경계가 없으면 줄도 없습니다.
        private static void AppendThreshold(StringBuilder text, int index, int percent, int health, bool consumed)
        {
            if (index == 0)
                AppendLine(text, "체력 경계: ");
            else
                text.Append(" · ");
            if (consumed)
                text.Append(ConsumedOpen);
            text.Append(percent).Append("%(").Append(health).Append(')');
            if (consumed)
                text.Append(ConsumedClose);
        }

        // 1장 국면마다 단계 줄을 붙일 패턴과 문구입니다(설계 BI4 표, 문구는 기획 확인 대상).
        private static bool TryGetPhaseLine(Stage1RoarPhase phase, out BossPatternKey key, out string line)
        {
            switch (phase)
            {
                case Stage1RoarPhase.Wave:
                    key = BossPatternKey.SoundWave;
                    line = "지금 단계: 음파";
                    return true;
                // 발구르기 외형 줄이 숨김이면(설계 Q-BI11) 이 줄은 붙을 칸이 없어 보이지 않습니다. 숨김을 끄면 같이 돌아옵니다.
                case Stage1RoarPhase.StompPending:
                    key = BossPatternKey.Stage1Stomp;
                    line = "음파 뒤 발구르기 예정";
                    return true;
                case Stage1RoarPhase.AwaitingWarning:
                    key = BossPatternKey.Stage1Roar;
                    line = "다음 플레이어 턴에 포효 경고";
                    return true;
                case Stage1RoarPhase.Warned:
                    key = BossPatternKey.Stage1Roar;
                    line = "포효 경고됨 · 이번 적 턴 끝에 발동";
                    return true;
                default:
                    key = BossPatternKey.None;
                    line = null;
                    return false;
            }
        }

        // 앞에 글이 있으면 줄을 바꾼 뒤 붙입니다.
        private static void AppendLine(StringBuilder text, string line)
        {
            if (text.Length > 0)
                text.Append('\n');
            text.Append(line);
        }

        private void WarnUnknown(IBossPatternFacts facts)
        {
            BossPatternKey key = facts?.Key ?? BossPatternKey.None;
            if (_warnedKeys.Add(key))
                Debug.LogWarning($"[CombatBossPatternTexts] 정보창이 보여 주지 않는 보스 패턴입니다: {key}. BossPatternDescriptionBindings와 BossPatternVisual 표에 줄을 더하세요.");
        }

        // 설명 틀의 \n 글자(백슬래시 n)는 줄바꿈입니다(특성 설명과 같은 규칙, 계획 TP-8).
        private static string Normalize(string text) => (text ?? string.Empty).Replace("\\n", "\n");

        private sealed class Entry
        {
            internal Entry(BossPatternVisualData look, BossPatternDescriptionBindings.Row row,
                DescriptionTemplate<IBossPatternFacts> template, string friendlyFireLine)
            {
                Look = look;
                Row = row;
                Template = template;
                FriendlyFireLine = friendlyFireLine;
            }

            internal BossPatternVisualData Look { get; }
            internal BossPatternDescriptionBindings.Row Row { get; }
            internal DescriptionTemplate<IBossPatternFacts> Template { get; }
            internal string FriendlyFireLine { get; }
        }
    }
}
