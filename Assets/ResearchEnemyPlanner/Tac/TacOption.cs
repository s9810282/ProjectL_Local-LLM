using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyTactical
{
    /// <summary>
    /// 유닛 하나의 후보: (갈 칸) + (조준). 경로가 없으면 제자리, 조준이 없으면 공격 안 함(시뮬레이터 <c>Option</c>).
    /// 항 일곱은 점수에 더하는 부호 그대로 든다(잃는 것과 함께 맞음은 음수).
    /// 게임 쪽 판에는 여덟째 항 "기믹"이 더 있다(설계 §12). 예보가 없는 판에서는 0이고 기록에도 적지 않는다.
    /// </summary>
    internal sealed class TacOption
    {
        internal int UnitId { get; }
        internal CellCoord Cell { get; }
        /// <summary>그 칸까지의 경로. 제자리면 null.</summary>
        internal MovementPath Path { get; }
        internal bool HasAttack { get; }
        /// <summary>조준. <see cref="HasAttack"/>이 거짓이면 쓰지 않는다.</summary>
        internal AttackAim Aim { get; }
        /// <summary>도발당한 유닛의 공격이면 맞히는 도발 유닛.</summary>
        internal EntityId TauntSource { get; }

        // 항(시뮬레이터 terms)
        internal int Gain { get; }
        internal int Will { get; }
        internal int Next { get; }
        internal int Loss { get; }
        internal int Together { get; }
        internal int Advance { get; }
        internal int Place { get; }
        /// <summary>
        /// 여덟째 항 "기믹"(0 이하). 시뮬레이터에는 없고 게임 쪽 판에만 있다(설계 §12 GH4). 예보가 없으면 0이다.
        /// </summary>
        internal int Hazard { get; }
        /// <summary>항의 합(시뮬레이터의 일곱 + 기믹).</summary>
        internal int Total { get; }

        // 사실(시뮬레이터 facts)
        /// <summary>맞는 상대: (대상 번호, 피해, 쓰러지나). 시뮬레이터 <c>sorted(hits)</c>와 같은 순서다.</summary>
        internal IReadOnlyList<(int target, int damage, bool falls)> Hits { get; }
        /// <summary>그 칸에 닿는 상대 수.</summary>
        internal int Reach { get; }
        /// <summary>그 칸에서 잃을 것으로 어림한 체력 ‰.</summary>
        internal int Lost { get; }
        /// <summary>닿는 상대의 피해 합이 체력 이상인가.</summary>
        internal bool Lethal { get; }
        /// <summary>상대 포병의 한 방에 함께 덮이는 다른 우리 유닛 수.</summary>
        internal int Shared { get; }
        /// <summary>그 칸에서 다음 우리 턴에 칠 수 있는 상대가 있나.</summary>
        internal bool StrikeNext { get; }
        /// <summary>그 칸으로 가면 기믹으로 잃는 체력(최대 체력의 ‰, 점수용 손실). 예보가 없으면 0.</summary>
        internal int Gimmick { get; }
        /// <summary>조건 F4: 그 칸으로 가면 기믹으로 확실히 죽는다(설계 §12 GH3). <see cref="Allowed"/>와 따로 둔다(F4만 풀 때가 있다).</summary>
        internal bool Doomed { get; }
        /// <summary>이 세션에 예보가 있었나. 있을 때만 기록에 기믹 칸을 적는다(설계 §12 GH7).</summary>
        internal bool ReadsHazards { get; }

        /// <summary>조건 F1 · F3을 지났나.</summary>
        internal bool Allowed { get; }
        /// <summary>상대 메인을 잡는 수인가.</summary>
        internal bool Win { get; }
        /// <summary>제 편(우리 유닛 · 우리 본진)을 맞히는 조준인가.</summary>
        internal bool Friendly { get; }
        /// <summary>그 칸에서 가장 가까운 공격 칸까지의 걸음. 없으면 <see cref="TacValues.Far"/>.</summary>
        internal int Steps { get; }
        /// <summary>동점 열쇠의 마지막 칸: 시뮬레이터가 글자로 견주는 조준(<c>str(aim)</c>).</summary>
        internal string AimText { get; }

        internal TacOption(int unitId, CellCoord cell, MovementPath path, AttackAim? aim, EntityId tauntSource, int gain, int will, int next,
            int loss, int together, int advance, int place, List<(int target, int damage, bool falls)> hits, int reach, int lost,
            bool lethal, int shared, bool strikeNext, bool allowed, bool win, bool friendly, int steps,
            int hazard = 0, int gimmick = 0, bool doomed = false, bool readsHazards = false)
        {
            UnitId = unitId;
            Cell = cell;
            Path = path;
            HasAttack = aim.HasValue;
            Aim = aim ?? default;
            TauntSource = tauntSource;
            Gain = gain;
            Will = will;
            Next = next;
            Loss = loss;
            Together = together;
            Advance = advance;
            Place = place;
            Hazard = hazard;
            Gimmick = gimmick;
            Doomed = doomed;
            ReadsHazards = readsHazards;
            Total = gain + will + next + loss + together + advance + place + hazard;
            hits.Sort(CompareHits);
            Hits = hits.AsReadOnly();
            Reach = reach;
            Lost = lost;
            Lethal = lethal;
            Shared = shared;
            StrikeNext = strikeNext;
            Allowed = allowed;
            Win = win;
            Friendly = friendly;
            Steps = steps;
            AimText = HasAttack ? TextOf(Aim) : "None";
        }

        /// <summary>
        /// 조준의 글자(파이썬 <c>str(aim)</c>): 칸은 "(x, y)"(쉼표 뒤 빈칸), 방향은 방향 이름, 전체는 "None".
        /// 방향 이름은 시뮬레이터 · 결정 내보내기와 같은 열거 이름이다(Up, UpRight, …).
        /// </summary>
        internal static string TextOf(AttackAim aim)
        {
            if (aim.Kind == AttackAimKind.Cell && aim.Cell.HasValue)
                return "(" + aim.Cell.Value.X.ToString(CultureInfo.InvariantCulture) + ", " +
                    aim.Cell.Value.Y.ToString(CultureInfo.InvariantCulture) + ")";
            return aim.Kind == AttackAimKind.Direction ? aim.Direction.ToString() : "None";
        }

        /// <summary>두 조준이 같은가(시뮬레이터 <c>Attack</c>의 같음: 유닛은 부르는 쪽이 같게 둔다).</summary>
        internal static bool SameAim(AttackAim left, AttackAim right) =>
            left.Kind == right.Kind && left.Cell == right.Cell && left.Direction == right.Direction;

        /// <summary>
        /// 순서(시뮬레이터 <c>Option.order</c>): 점수 높은 것 → 공격이 있는 것 → 함께 덮이는 제 편이 적은 칸 →
        /// 공격 칸까지의 걸음이 적은 칸 → 이동이 없는 것 → 칸 (y, x) → 조준(글자 순서, 부호 값으로 견준다).
        /// 앞에 오는 것이 음수다. 한 유닛의 후보끼리는 (칸, 조준)이 달라 같은 값이 나오지 않는다.
        /// </summary>
        internal static int Compare(TacOption left, TacOption right)
        {
            if (left.Total != right.Total) return left.Total > right.Total ? -1 : 1;
            if (left.HasAttack != right.HasAttack) return left.HasAttack ? -1 : 1;
            if (left.Shared != right.Shared) return left.Shared < right.Shared ? -1 : 1;
            if (left.Steps != right.Steps) return left.Steps < right.Steps ? -1 : 1;
            bool leftMoves = left.Path != null, rightMoves = right.Path != null;
            if (leftMoves != rightMoves) return leftMoves ? 1 : -1;
            if (left.Cell.Y != right.Cell.Y) return left.Cell.Y < right.Cell.Y ? -1 : 1;
            if (left.Cell.X != right.Cell.X) return left.Cell.X < right.Cell.X ? -1 : 1;
            return Math.Sign(string.CompareOrdinal(left.AimText, right.AimText));
        }

        /// <summary>맞는 상대의 순서: 번호 → 피해 → 쓰러지나(거짓 먼저). 파이썬의 목록 견주기와 같다.</summary>
        private static int CompareHits((int target, int damage, bool falls) left, (int target, int damage, bool falls) right)
        {
            if (left.target != right.target) return left.target.CompareTo(right.target);
            if (left.damage != right.damage) return left.damage.CompareTo(right.damage);
            return left.falls.CompareTo(right.falls);
        }

        /// <summary>결정 기록의 후보 하나(설계 FP13, 시뮬레이터 <c>Option.summary</c>와 같은 이름).</summary>
        internal void WriteJson(StringBuilder text)
        {
            text.Append("{\"cell\":");
            TacJson.Cell(text, Cell);
            text.Append(",\"move\":").Append(TacJson.Bool(Path != null));
            text.Append(",\"aim\":");
            if (HasAttack) TacJson.Aim(text, Aim);
            else text.Append("null");
            text.Append(",\"attack\":").Append(TacJson.Bool(HasAttack));
            text.Append(",\"total\":").Append(TacJson.Number(Total));
            text.Append(",\"terms\":{\"gain\":").Append(TacJson.Number(Gain));
            text.Append(",\"will\":").Append(TacJson.Number(Will));
            text.Append(",\"next\":").Append(TacJson.Number(Next));
            text.Append(",\"loss\":").Append(TacJson.Number(Loss));
            text.Append(",\"together\":").Append(TacJson.Number(Together));
            text.Append(",\"advance\":").Append(TacJson.Number(Advance));
            text.Append(",\"place\":").Append(TacJson.Number(Place));
            if (ReadsHazards) text.Append(",\"hazard\":").Append(TacJson.Number(Hazard));
            text.Append("},\"facts\":{\"hits\":[");
            for (int i = 0; i < Hits.Count; i++)
            {
                if (i > 0) text.Append(',');
                text.Append('[').Append(TacJson.Number(Hits[i].target)).Append(',').Append(TacJson.Number(Hits[i].damage)).Append(',')
                    .Append(TacJson.Bool(Hits[i].falls)).Append(']');
            }
            text.Append("],\"reach\":").Append(TacJson.Number(Reach));
            text.Append(",\"lost\":").Append(TacJson.Number(Lost));
            text.Append(",\"lethal\":").Append(TacJson.Bool(Lethal));
            text.Append(",\"shared\":").Append(TacJson.Number(Shared));
            text.Append(",\"strikeNext\":").Append(TacJson.Bool(StrikeNext));
            if (ReadsHazards)
                text.Append(",\"gimmick\":").Append(TacJson.Number(Gimmick)).Append(",\"doomed\":").Append(TacJson.Bool(Doomed));
            text.Append("}}");
        }
    }

    /// <summary>결정 기록을 JSON 글자로 적는 작은 도우미(JSON 라이브러리를 쓰지 않는다).</summary>
    internal static class TacJson
    {
        internal static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);

        internal static string Bool(bool value) => value ? "true" : "false";

        internal static void Cell(StringBuilder text, CellCoord cell) =>
            text.Append('[').Append(Number(cell.X)).Append(',').Append(Number(cell.Y)).Append(']');

        /// <summary>조준: 칸이면 [x, y], 방향이면 방향 이름, 전체면 null(결정 내보내기가 쓰는 꼴).</summary>
        internal static void Aim(StringBuilder text, AttackAim aim)
        {
            if (aim.Kind == AttackAimKind.Cell && aim.Cell.HasValue) Cell(text, aim.Cell.Value);
            else if (aim.Kind == AttackAimKind.Direction) text.Append('"').Append(aim.Direction.ToString()).Append('"');
            else text.Append("null");
        }

        internal static void Numbers(StringBuilder text, IEnumerable<int> values)
        {
            text.Append('[');
            bool first = true;
            foreach (int value in values)
            {
                if (!first) text.Append(',');
                first = false;
                text.Append(Number(value));
            }
            text.Append(']');
        }
    }
}
