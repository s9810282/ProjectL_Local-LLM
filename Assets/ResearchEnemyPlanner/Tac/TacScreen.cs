using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyTactical
{
    /// <summary>화면에서 후보 하나로 보이는 묶음(시뮬레이터 <c>sim/tac_llm.py</c>의 <c>Group</c>).</summary>
    internal sealed class TacScreenGroup
    {
        /// <summary>화면에 적는 사실(id 빼고)의 안쪽 글자: <c>"action":…,"canStrikeNextTurn":…</c>. 바깥 중괄호는 없다.</summary>
        internal string Facts { get; }
        /// <summary>이 사실로 보이는 후보들, 정해진 순서대로.</summary>
        internal List<TacOption> Members { get; } = new List<TacOption>();

        internal TacScreenGroup(string facts)
        {
            Facts = facts;
        }

        /// <summary>묶음 안에서 둘 후보: 룰의 순서가 가장 앞인 것(<c>Group.best</c>).</summary>
        internal TacOption Best
        {
            get
            {
                var best = Members[0];
                foreach (var member in Members)
                    if (TacOption.Compare(member, best) < 0) best = member;
                return best;
            }
        }
    }

    /// <summary>
    /// 유닛 하나의 화면(연구용, 설계 LLMTest/docs/2026-12-09-tac-llm-unity-design.md FU2). LLM에게 주는 글이다.
    /// 시뮬레이터 <c>sim/tac_llm.py</c>의 <c>build_view</c> · <c>screen_facts</c> · <c>View.render</c>와 <c>sim/llm_policy.py</c>의 <c>answer_schema</c>를 옮겼다.
    /// **글자까지 같아야 한다**: 키의 순서, 빈칸 없는 JSON, <c>true/false/null</c>, 정수 나눗셈. 잰 AI와 넣는 AI가 같은지를 이 글자로 견준다(설계 U2).
    /// 룰이 점수에 쓰는 사실만 날것으로 적는다. 점수 · 항 · 룰의 선택 · 좌표 · 이동한 칸 수는 적지 않는다.
    /// </summary>
    internal sealed class TacScreen
    {
        /// <summary>화면에 보이는 묶음의 상한(<c>MAX_GROUPS</c>). 넘으면 룰의 순서로 위쪽만 보인다.</summary>
        internal const int MaxGroups = 8;

        /// <summary>머리의 안쪽 글자: <c>"self":{…},"players":[…],"allies":[…]</c>.</summary>
        internal string Header { get; }
        /// <summary>정해진 순서의 묶음: 제자리 → 제자리 공격 → 이동(도착 칸 y, x 순. 같은 칸이면 공격 없는 것 · 조준 글자 순).</summary>
        internal IReadOnlyList<TacScreenGroup> Groups { get; }
        /// <summary>상한을 넘어 보이지 않게 된 묶음 수.</summary>
        internal int Cut { get; }

        private TacScreen(string header, List<TacScreenGroup> groups, int cut)
        {
            Header = header;
            Groups = groups;
            Cut = cut;
        }

        /// <summary>후보의 행동 이름(<c>action_of</c>).</summary>
        internal static string ActionOf(TacOption option)
        {
            if (option.Path == null) return option.HasAttack ? "attack" : "wait";
            return option.HasAttack ? "move_attack" : "move";
        }

        /// <summary>
        /// 정해진 순서(<c>_screen_order</c>, 점수와 무관하다): 제자리 0 · 제자리 공격 1 · 이동 2 → 칸 y → 칸 x → 공격이 있나 → 조준 글자.
        /// </summary>
        private static int CompareOrder(TacOption left, TacOption right)
        {
            int leftRank = left.Path != null ? 2 : left.HasAttack ? 1 : 0;
            int rightRank = right.Path != null ? 2 : right.HasAttack ? 1 : 0;
            if (leftRank != rightRank) return leftRank.CompareTo(rightRank);
            if (left.Cell.Y != right.Cell.Y) return left.Cell.Y.CompareTo(right.Cell.Y);
            if (left.Cell.X != right.Cell.X) return left.Cell.X.CompareTo(right.Cell.X);
            if (left.HasAttack != right.HasAttack) return left.HasAttack ? 1 : -1;
            return Math.Sign(string.CompareOrdinal(left.AimText, right.AimText));
        }

        /// <summary>
        /// 화면에 적는 유닛 이름. 시뮬레이터는 유닛 에셋의 파일 이름을 적는다(<c>unit.name</c>). 게임 Core는 유닛 키만 알고, 키의 열거 이름은
        /// 대부분 그 파일 이름과 같다. **다른 유닛만 여기서 시뮬레이터의 이름으로 바꾼다**(2026-12-09, 설계 문서 §9.3 · §9.4:
        /// 운영 스테이지에서 화면이 이 이름 하나 때문에 시뮬레이터와 갈렸다. LLM이 측정에서 본 글자는 시뮬레이터의 것이다).
        /// 같은 표가 견줌 도구(<c>tools/core_tac_compare.py</c>의 <c>SCREEN_NAMES</c>)에 있고, 시험이 유닛 에셋과 견준다.
        /// 한계: 키 13은 에셋이 둘(<c>Unit_Demon</c> · <c>Unit_Demon_SelfDestruct</c>)인데 Core는 키만 알아 가를 수 없다. 열거 이름
        /// <c>Unit_Demon</c>을 적는다(측정에 쓴 15판은 그 에셋만 쓴다).
        /// </summary>
        internal static string NameOf(EntityKey key)
        {
            switch (key)
            {
                case EntityKey.Unit_UndeadCannonCart: return "Unit_UndeadCannon";
                default: return key.ToString();
            }
        }

        /// <summary>병종 이름(<c>_kind</c>): 병종 열거 이름의 소문자(main · rider · heavy · cannon · boss).</summary>
        private static string Kind(CharacterCombatFacts unit) => TacBoard.Category(unit).ToString().ToLowerInvariant();

        /// <summary>
        /// 유닛 하나의 화면을 만든다(<c>build_view</c>). listed = 허용 범위 안의 후보, before = 지금 칸에서 공격 칸까지의 걸음(모르면 null).
        /// 번호(<c>_labels</c>): 플레이어 유닛 P1…, 우리 다른 유닛 A1…(둘 다 유닛 번호 순), 구조물 HQ1…(우리) · PS1…(상대).
        /// </summary>
        internal static TacScreen Build(TacBoard board, CharacterCombatFacts actor, IReadOnlyList<TacOption> listed, int? before,
            int limit = MaxGroups)
        {
            var names = new Dictionary<int, string>();
            var players = board.Opponents;
            var allies = board.Own.Where(unit => unit.EntityId != actor.EntityId).ToList();
            for (int i = 0; i < players.Count; i++) names[players[i].EntityId.Value] = "P" + TacJson.Number(i + 1);
            for (int i = 0; i < allies.Count; i++) names[allies[i].EntityId.Value] = "A" + TacJson.Number(i + 1);
            names[actor.EntityId.Value] = "self";
            int own = 0, other = 0;
            foreach (var structure in board.Structures)
                names[structure.EntityId.Value] = TacBoard.SideOf(structure) == actor.Owner
                    ? "HQ" + TacJson.Number(++own) : "PS" + TacJson.Number(++other);

            var header = new StringBuilder(256);
            header.Append("\"self\":{\"unit\":");
            TacJsonReader.Quote(header, NameOf(actor.CharacterKey));
            header.Append(",\"kind\":");
            TacJsonReader.Quote(header, Kind(actor));
            Health(header, actor);
            header.Append("},\"players\":[");
            for (int i = 0; i < players.Count; i++)
            {
                if (i > 0) header.Append(',');
                header.Append("{\"n\":");
                TacJsonReader.Quote(header, names[players[i].EntityId.Value]);
                header.Append(",\"unit\":");
                TacJsonReader.Quote(header, NameOf(players[i].CharacterKey));
                header.Append(",\"kind\":");
                TacJsonReader.Quote(header, Kind(players[i]));
                header.Append(",\"main\":").Append(TacJson.Bool(TacBoard.IsMain(players[i])));
                Health(header, players[i]);
                header.Append('}');
            }
            header.Append("],\"allies\":[");
            for (int i = 0; i < allies.Count; i++)
            {
                if (i > 0) header.Append(',');
                header.Append("{\"n\":");
                TacJsonReader.Quote(header, names[allies[i].EntityId.Value]);
                header.Append(",\"unit\":");
                TacJsonReader.Quote(header, NameOf(allies[i].CharacterKey));
                header.Append(",\"kind\":");
                TacJsonReader.Quote(header, Kind(allies[i]));
                Health(header, allies[i]);
                header.Append('}');
            }
            header.Append(']');

            // 정해진 순서로 늘어놓고, 화면의 글자가 같은 후보를 하나로 묶는다. 묶음의 자리는 그 사실이 처음 나온 자리다.
            var ordered = listed.Select((option, index) => (option, index)).ToList();
            ordered.Sort((left, right) =>
            {
                int order = CompareOrder(left.option, right.option);
                return order != 0 ? order : left.index.CompareTo(right.index);
            });
            var groups = new List<TacScreenGroup>();
            var seen = new Dictionary<string, TacScreenGroup>(StringComparer.Ordinal);
            foreach (var (option, _) in ordered)
            {
                string facts = Facts(board, actor, option, names, before);
                if (!seen.TryGetValue(facts, out var group))
                {
                    group = new TacScreenGroup(facts);
                    seen.Add(facts, group);
                    groups.Add(group);
                }
                group.Members.Add(option);
            }
            int cut = 0;
            if (groups.Count > limit)
            {
                // 묶음이 많으면 룰의 순서로 위쪽만 보인다. 보이는 순서는 정해진 순서 그대로다(점수 순으로 바꾸지 않는다).
                var ranked = new List<TacScreenGroup>(groups);
                var best = ranked.ToDictionary(group => group, group => group.Best);
                ranked.Sort((left, right) => TacOption.Compare(best[left], best[right]));
                var kept = new HashSet<TacScreenGroup>(ranked.Take(limit));
                cut = groups.Count - limit;
                groups = groups.Where(kept.Contains).ToList();
            }
            return new TacScreen(header.ToString(), groups, cut);
        }

        private static void Health(StringBuilder text, CharacterCombatFacts unit) =>
            text.Append(",\"hp\":").Append(TacJson.Number(unit.Health.CurrentHealth)).Append(",\"maxHp\":")
                .Append(TacJson.Number(unit.Health.MaxHealth));

        /// <summary>
        /// 후보 하나의 화면 사실(<c>screen_facts</c>). 재료는 룰의 후보가 들고 있는 것뿐이다.
        /// 잃는 체력은 정수 나눗셈이다: 잃는 몫(‰) × 최대 체력 ÷ 1000(두 수 모두 음이 아니다). 걸음을 모르면 null이다.
        /// </summary>
        private static string Facts(TacBoard board, CharacterCombatFacts actor, TacOption option, Dictionary<int, string> names, int? before)
        {
            var text = new StringBuilder(256);
            text.Append("\"action\":\"").Append(ActionOf(option)).Append("\",\"hits\":[");
            for (int i = 0; i < option.Hits.Count; i++)
            {
                var (target, damage, falls) = option.Hits[i];
                var unit = board.Find(target);
                int hp = unit != null ? unit.Health.CurrentHealth : board.FindStructure(target).Health.CurrentHealth;
                if (i > 0) text.Append(',');
                text.Append("{\"target\":");
                TacJsonReader.Quote(text, names[target]);
                text.Append(",\"hpBefore\":").Append(TacJson.Number(hp));
                text.Append(",\"hpAfter\":").Append(TacJson.Number(Math.Max(0, hp - damage)));
                text.Append(",\"falls\":").Append(TacJson.Bool(falls)).Append('}');
            }
            text.Append("],\"stepsToAttackCell\":{\"before\":").Append(before.HasValue ? TacJson.Number(before.Value) : "null");
            text.Append(",\"after\":").Append(option.Steps >= TacValues.Far ? "null" : TacJson.Number(option.Steps));
            text.Append("},\"nextPlayerTurn\":{\"attackers\":").Append(TacJson.Number(option.Reach));
            text.Append(",\"expectedHpLoss\":").Append(TacJson.Number((long)option.Lost * actor.Health.MaxHealth / 1000));
            text.Append(",\"canDie\":").Append(TacJson.Bool(option.Lethal));
            text.Append("},\"alliesInSameBlast\":").Append(TacJson.Number(option.Shared));
            text.Append(",\"canStrikeNextTurn\":").Append(TacJson.Bool(option.StrikeNext));
            return text.ToString();
        }

        /// <summary>별칭 c1, c2…(보이는 순서대로 붙는다).</summary>
        internal static string[] Aliases(int count)
        {
            var aliases = new string[count];
            for (int i = 0; i < count; i++) aliases[i] = "c" + TacJson.Number(i + 1);
            return aliases;
        }

        /// <summary>
        /// 화면 글자와, 보이는 순서대로의 묶음 번호(<c>View.render</c>). reversed면 정해진 순서를 뒤집는다. 별칭은 보이는 순서대로 다시 붙는다.
        /// </summary>
        internal string Render(bool reversed, out int[] indexes)
        {
            indexes = new int[Groups.Count];
            for (int i = 0; i < indexes.Length; i++) indexes[i] = reversed ? indexes.Length - 1 - i : i;
            var text = new StringBuilder(Header.Length + 64 + Groups.Sum(group => group.Facts.Length + 16));
            text.Append('{').Append(Header).Append(",\"candidates\":[");
            for (int place = 0; place < indexes.Length; place++)
            {
                if (place > 0) text.Append(',');
                text.Append("{\"id\":\"c").Append(TacJson.Number(place + 1)).Append("\",").Append(Groups[indexes[place]].Facts).Append('}');
            }
            text.Append("]}");
            return text.ToString();
        }

        /// <summary>
        /// 답의 형식(JSON 스키마 글자, <c>answer_schema</c>). 측정에서는 점수와 선택만 받는다. reason이면 이유 문장(80자까지)도 받는다.
        /// 글자는 시뮬레이터의 실행기가 LLM에 건 것과 같다(키 순서 그대로, 빈칸 없음).
        /// </summary>
        internal static string Schema(IReadOnlyList<string> aliases, bool reason)
        {
            var text = new StringBuilder(256);
            string count = TacJson.Number(aliases.Count);
            text.Append("{\"type\":\"object\",\"properties\":{\"scores\":{\"type\":\"array\",\"items\":{\"type\":\"integer\",\"minimum\":0,\"maximum\":10},");
            text.Append("\"minItems\":").Append(count).Append(",\"maxItems\":").Append(count).Append("},\"choice\":{\"type\":\"string\",\"enum\":[");
            for (int i = 0; i < aliases.Count; i++)
            {
                if (i > 0) text.Append(',');
                TacJsonReader.Quote(text, aliases[i]);
            }
            text.Append("]}");
            if (reason) text.Append(",\"reason\":{\"type\":\"string\",\"maxLength\":80}");
            text.Append("},\"required\":[\"scores\",\"choice\"");
            if (reason) text.Append(",\"reason\"");
            text.Append("]}");
            return text.ToString();
        }
    }
}
