using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyTactical
{
    /// <summary>
    /// 상대 유닛 하나가 다음 자기 턴에 닿는 칸(시뮬레이터 <c>Reach</c>·<c>class_reach</c>, 설계 §2). 병종 수준이다:
    /// 유닛마다의 공격 모양과 특성은 보지 않고 이동력 · 사거리 · 포병의 둘레 번짐 · 바로 옆 못 쏨 · 벽 넘김만 본다.
    /// </summary>
    internal sealed class TacReach
    {
        internal CharacterCombatFacts Unit { get; }
        /// <summary>닿는 칸 → 적용 비율(100 또는 번짐 비율).</summary>
        internal Dictionary<CellCoord, int> Cells { get; }
        /// <summary>100%로 닿는 칸. 포병이면 그 칸마다 "한 방"(그 칸 + 둘레 한 칸)이 있다.</summary>
        internal HashSet<CellCoord> Direct { get; }
        internal bool Cannon { get; }
        /// <summary>포병의 번짐 비율 %. 포병이 아니면 0.</summary>
        internal int Splash { get; }

        private TacReach(CharacterCombatFacts unit, Dictionary<CellCoord, int> cells, HashSet<CellCoord> direct, bool cannon, int splash)
        {
            Unit = unit;
            Cells = cells;
            Direct = direct;
            Cannon = cannon;
            Splash = splash;
        }

        /// <summary>그 칸에 닿는 비율. 닿지 않으면 0(시뮬레이터 <c>reach.cells.get(cell, 0)</c>).</summary>
        internal int Percent(CellCoord cell) => Cells.TryGetValue(cell, out int percent) ? percent : 0;

        /// <summary>
        /// side 편 유닛마다의 도달, 번호 순(시뮬레이터 <c>class_reach</c>). 기본 공격을 못 하는 유닛과 공격 제한(무장 해제 등)에 걸린 유닛은 뺀다.
        /// 설 수 있는 칸은 지금 칸 + 그 유닛이 자기 턴에 걸어 갈 수 있는 칸이다(<see cref="CombatMovementCalculator.UnitMoveCells"/>:
        /// 차례 · 행동 사용은 보지 않고 스스로 움직일 수 있는지와 진입 규칙만 본다. 계획 AI의 도달 표가 쓰는 것과 같다).
        /// 이동 제한(속박 등)에 걸린 유닛은 지금 칸뿐이다: 시뮬레이터 <c>standing_cells</c>가 부르는 <c>reachable</c>이 속박을 본다.
        /// <c>UnitMoveCells</c>는 이동 제한을 보지 않아 여기서 먼저 가른다.
        /// 설 칸마다 사거리 네모(가로 · 세로 차이 가운데 큰 쪽) 안의 칸을 모은다: 제 칸은 빼고, 포병은 바로 옆 칸도 뺀다.
        /// 판 밖 칸과 벽 칸은 빼고, 포병이 아니면 설 칸과 그 칸 사이를 벽이 가리는 칸도 뺀다(<see cref="TacBoard.Blocks"/>).
        /// 포병은 닿는 칸마다 둘레 여덟 칸에 번짐 비율로 닿는다.
        /// </summary>
        internal static List<TacReach> Of(TacBoard board, Owner side)
        {
            var input = board.Input;
            var walls = board.Walls;
            var found = new List<TacReach>();
            foreach (var unit in side == board.Side ? board.Own : board.Opponents)
            {
                if (!UnitBehaviorRules.CanBasicAttack(input, unit) || CombatActionAdmission.IsAttackRestricted(unit)) continue;
                int reach = unit.Stats.AppointRange;
                bool cannon = TacBoard.Category(unit) == CategoryKey.Cannon;
                var direct = new HashSet<CellCoord>();
                var standing = new List<CellCoord> { unit.Anchor.Value };
                if (!CombatActionAdmission.IsMovementRestricted(unit))
                    standing.AddRange(CombatMovementCalculator.UnitMoveCells(input, unit, board.Environment));
                foreach (var spot in standing)
                    for (int dx = -reach; dx <= reach; dx++)
                        for (int dy = -reach; dy <= reach; dy++)
                        {
                            int distance = System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dy));
                            if (distance == 0 || (cannon && distance <= 1)) continue;
                            var cell = new CellCoord(spot.X + dx, spot.Y + dy);
                            if (direct.Contains(cell) || !board.Inside(cell) || walls.Occupies(cell)) continue;
                            if (!cannon && board.Blocks(spot, cell)) continue;
                            direct.Add(cell);
                        }
                var cells = new Dictionary<CellCoord, int>(direct.Count);
                foreach (var cell in direct) cells[cell] = 100;
                int splash = cannon ? CombatCommandCalculator.RequiredProfile(input, unit).Method.SplashPercent : 0;
                if (cannon && splash > 0)
                    foreach (var cell in direct)
                        foreach (var (dx, dy) in TacValues.Ring)
                        {
                            var near = new CellCoord(cell.X + dx, cell.Y + dy);
                            if (!cells.ContainsKey(near) && board.Inside(near) && !walls.Occupies(near)) cells[near] = splash;
                        }
                found.Add(new TacReach(unit, cells, direct, cannon, splash));
            }
            return found;
        }
    }
}
