using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyPlanner;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyTactical
{
    /// <summary>
    /// 유닛 하나의 결정 동안 쓰는 계산(시뮬레이터 <c>_Context</c>). 세션의 판과 상대의 도달에서 이 유닛 몫을 뽑아 두고,
    /// 설 수 있는 칸 × 그 칸의 조준마다 항 일곱을 매긴다:
    /// 점수 = 얻는 것 + 공격 의지 + 다음 턴 − λ × 잃는 것 − μ × 함께 맞음 + 전진 + 병종 자리.
    /// 게임 쪽 판에는 여덟째 항 − 기믹(예보된 기믹으로 잃는 것)이 더 있다(설계 §12). 예보가 없으면 0이다.
    /// 식마다 나눗셈의 두 수가 음이 아닌지 확인했다(설계 FP11). 부호는 나눈 뒤에 붙인다.
    /// </summary>
    internal sealed class TacContext
    {
        private readonly TacBoard _board;
        private readonly TacTurn _turn;
        private readonly IReadOnlyList<TacReach> _reaches;
        // 세션의 기믹 경고 읽기. 예보가 없거나 꺼져 있으면 null(설계 §12). 시뮬레이터에는 없다.
        private readonly TacHazards _hazards;
        private readonly CombatCommandInput _input;
        private readonly CharacterCombatFacts _unit;
        private readonly CategoryKey _category;
        private readonly IReadOnlyList<CharacterCombatFacts> _opponents;
        private readonly List<CharacterCombatFacts> _others = new List<CharacterCombatFacts>();
        // 설 수 없는 칸을 가를 때 쓰는, 이 유닛 말고 살아 있는 모든 유닛의 칸(시뮬레이터 taken).
        private readonly HashSet<CellCoord> _taken = new HashSet<CellCoord>();
        private readonly int _move;
        private readonly int _lossRate;
        private readonly int _togetherRate;
        private readonly int _step;
        private readonly int _bias;
        private readonly int _will;
        private readonly HashSet<CellCoord> _hqCells = new HashSet<CellCoord>();
        private readonly StructureCombatFacts _hq;
        // 상대마다: 나 말고 그 상대가 칠 수 있는 것들의 값 합(몫의 분모), 포병이면 한 방마다 다른 우리 유닛이 잃는 값.
        private readonly Dictionary<int, int> _rest = new Dictionary<int, int>();
        private readonly Dictionary<int, Dictionary<CellCoord, int>> _blast = new Dictionary<int, Dictionary<CellCoord, int>>();
        private readonly Dictionary<int, Dictionary<CellCoord, int>> _blastCount = new Dictionary<int, Dictionary<CellCoord, int>>();
        private readonly Dictionary<int, int> _without = new Dictionary<int, int>();
        // 대상 값: 상대 유닛마다 대상 값 배수와, 내가 한 번 쳤을 때 깎는 값 × 배수.
        private readonly Dictionary<int, int> _rate = new Dictionary<int, int>();
        private readonly Dictionary<int, int> _strike = new Dictionary<int, int>();
        // 상대마다: 그 상대를 칠 수 있는 칸에서 퍼뜨린 걸음(상대 번호 순).
        private readonly List<KeyValuePair<int, Dictionary<CellCoord, int>>> _steps = new List<KeyValuePair<int, Dictionary<CellCoord, int>>>();
        // 칠 수 있는 칸이 판에 하나도 없을 때: 가장 가까운 기다리는 칸까지의 걸음. 아니면 null.
        private readonly Dictionary<CellCoord, int> _toward;
        // 병종 자리 항의 거리: 상대 칸에서 퍼뜨린 걸음(유닛은 지나간다). 포병 · 중장이 아니면 null.
        private readonly Dictionary<CellCoord, int> _near;

        internal CharacterCombatFacts Unit => _unit;

        internal TacContext(TacBoard board, TacTurn turn, TacPersona persona, CharacterCombatFacts unit, IReadOnlyList<TacReach> reaches,
            TacHazards hazards = null)
        {
            _board = board ?? throw new ArgumentNullException(nameof(board));
            _turn = turn ?? throw new ArgumentNullException(nameof(turn));
            _reaches = reaches ?? throw new ArgumentNullException(nameof(reaches));
            _hazards = hazards;
            _input = board.Input;
            _unit = unit ?? throw new ArgumentNullException(nameof(unit));
            _category = TacBoard.Category(unit);
            _opponents = board.Opponents;
            foreach (var other in board.Own)
                if (other.EntityId != unit.EntityId) _others.Add(other);
            foreach (var other in _opponents)
                foreach (var cell in other.OccupiedCells) _taken.Add(cell);
            foreach (var other in _others)
                foreach (var cell in other.OccupiedCells) _taken.Add(cell);
            _move = unit.Stats.MoveRange;
            // 기준 줄 × 병종 줄 × 성격 줄. 왼쪽부터 차례로 곱하고 나눈다(시뮬레이터와 같은 순서, 모두 음이 아닌 수).
            _lossRate = TacValues.Loss * TacValues.ClassLoss(_category) / 100 * persona.LossRow / 100;
            _togetherRate = TacValues.Together * TacValues.ClassTogether(_category) / 100;
            _step = TacValues.Step * persona.StepRow / 100;
            _bias = TacValues.TargetBias(_category);
            _will = TacValues.WillOf(turn.Stall);
            foreach (var structure in board.Structures)
            {
                if (TacBoard.SideOf(structure) != unit.Owner) continue;
                _hq ??= structure;
                foreach (var cell in structure.OccupiedCells) _hqCells.Add(cell);
            }

            foreach (var reach in reaches)
            {
                int id = reach.Unit.EntityId.Value;
                int rest = 0;
                var blast = new Dictionary<CellCoord, int>();
                var count = new Dictionary<CellCoord, int>();
                foreach (var other in _others)
                {
                    var at = other.Anchor.Value;
                    int percent = reach.Percent(at);
                    if (percent <= 0) continue;
                    int hp = other.Health.CurrentHealth, max = other.Health.MaxHealth;
                    rest += TacValues.ValueLoss(hp, max, board.Estimate(_input, reach.Unit, other, percent));
                    if (!reach.Cannon) continue;
                    int weight = Weight(other);
                    if (reach.Direct.Contains(at))
                    {
                        int value = TacValues.ValueLoss(hp, max, board.Estimate(_input, reach.Unit, other, 100));
                        Add(blast, at, value * weight / 100);
                        Add(count, at, 1);
                    }
                    int splash = TacValues.ValueLoss(hp, max, board.Estimate(_input, reach.Unit, other, reach.Splash));
                    foreach (var (dx, dy) in TacValues.Ring)
                    {
                        var aim = new CellCoord(at.X + dx, at.Y + dy);
                        if (!reach.Direct.Contains(aim)) continue;
                        Add(blast, aim, splash * weight / 100);
                        Add(count, aim, 1);
                    }
                }
                if (_hq != null && Covers(reach, _hqCells))
                    rest += TacValues.ValueLoss(_hq.Health.CurrentHealth, _hq.Health.MaxHealth, TacBoard.Common(reach.Unit));
                _rest[id] = rest;
                if (!reach.Cannon) continue;
                _blast[id] = blast;
                _blastCount[id] = count;
                _without[id] = blast.Count == 0 ? 0 : blast.Values.Max();
            }

            var reachOf = new Dictionary<int, TacReach>();
            foreach (var reach in reaches) reachOf[reach.Unit.EntityId.Value] = reach;
            foreach (var target in _opponents)
            {
                int id = target.EntityId.Value;
                int rate = 100;
                if (TacBoard.IsMain(target)) rate = TacValues.MainTarget;
                else if (reachOf.TryGetValue(id, out var theirs) && Covers(theirs, _hqCells)) rate = TacValues.HqThreat;
                if (_category == CategoryKey.Rider && TacBoard.Category(target) == CategoryKey.Cannon)
                    rate = rate * TacValues.RiderCannonTarget / 100;
                _rate[id] = rate;
                int damage = board.Estimate(_input, unit, target, 100);
                _strike[id] = TacValues.ValueLoss(target.Health.CurrentHealth, target.Health.MaxHealth, damage) * rate / 100;
            }

            // 내가 칠 수 있는 칸과 거기까지의 걸음. 걸음은 상대 유닛이 선 칸과 자리가 정해진 제 편이 선 칸을 못 지난다.
            // 아직 움직이지 않은 제 편은 지나간다.
            bool leap = TacBoard.HasLeap(unit);
            var blocked = new HashSet<CellCoord>();
            foreach (var other in _opponents)
                foreach (var cell in other.OccupiedCells) blocked.Add(cell);
            foreach (var other in _others)
                if (Weight(other) == 100)
                    foreach (var cell in other.OccupiedCells) blocked.Add(cell);
            bool any = false;
            foreach (var pair in AttackCells())
            {
                var steps = board.Walk(pair.Value, leap, blocked);
                _steps.Add(new KeyValuePair<int, Dictionary<CellCoord, int>>(pair.Key, steps));
                any |= steps.Count > 0;
            }
            // 칠 수 있는 칸이 판에 하나도 없는 유닛은 가장 가까운 기다리는 칸까지의 걸음으로 전진을 센다(고침 5).
            if (UnitBehaviorRules.CanBasicAttack(_input, unit) && _opponents.Count > 0 && !any)
                _toward = board.Walk(WaitingCells(), leap, blocked);
            if ((_category == CategoryKey.Cannon || _category == CategoryKey.Heavy) && _opponents.Count > 0)
                _near = board.Walk(_opponents.Select(u => u.Anchor.Value), false, null);
        }

        private static void Add(Dictionary<CellCoord, int> map, CellCoord cell, int amount) =>
            map[cell] = map.TryGetValue(cell, out int value) ? value + amount : amount;

        private static int Get(Dictionary<CellCoord, int> map, CellCoord cell) => map.TryGetValue(cell, out int value) ? value : 0;

        private static bool Covers(TacReach reach, HashSet<CellCoord> cells)
        {
            foreach (var cell in cells)
                if (reach.Percent(cell) > 0) return true;
            return false;
        }

        /// <summary>
        /// 함께 맞음에서 우리 다른 유닛의 무게(시뮬레이터 <c>weight_of</c>): 아직 움직일 수 있으면 절반, 자리가 정해졌으면 그대로.
        /// </summary>
        private int Weight(CharacterCombatFacts other) =>
            _turn.Done.Contains(other.EntityId.Value) || _board.IsSettled(other) ? 100 : TacValues.UnmovedWeight;

        /// <summary>설 수 있는 칸인가: 다른 유닛 · 구조물 · 판 밖 · 못 들어가는 지형 · 무너질 약한 지반이 아니다.</summary>
        private bool Standable(CellCoord cell) =>
            !_taken.Contains(cell) && !_board.IsStructure(cell) && _board.Inside(cell) && !_board.BlocksEntry(cell) &&
            !_board.Collapses(cell);

        // ---------------------------------------------------------------- 내가 칠 수 있는 칸
        /// <summary>
        /// 상대마다 그 상대를 칠 수 있는 칸(시뮬레이터 <c>_attack_cells</c>). 상대 둘레의 네모(사거리, 번짐이 있으면 +1) 안에서
        /// 설 수 있는 칸마다 게임 규칙에 "여기 서면 그 상대를 맞히는 조준이 있나"를 묻는다. 칸 하나의 답은 상대 모두가 함께 쓴다.
        /// </summary>
        private List<KeyValuePair<int, List<CellCoord>>> AttackCells()
        {
            var found = new List<KeyValuePair<int, List<CellCoord>>>();
            if (!UnitBehaviorRules.CanBasicAttack(_input, _unit)) return found;
            var profile = CombatCommandCalculator.RequiredProfile(_input, _unit);
            int span = _unit.Stats.AppointRange + (profile.Method.SplashPercent != 0 ? 1 : 0);
            var struck = new Dictionary<CellCoord, HashSet<int>>();
            foreach (var target in _opponents)
            {
                var cells = new List<CellCoord>();
                var at = target.Anchor.Value;
                for (int dx = -span; dx <= span; dx++)
                    for (int dy = -span; dy <= span; dy++)
                    {
                        var cell = new CellCoord(at.X + dx, at.Y + dy);
                        if (!Standable(cell)) continue;
                        if (!struck.TryGetValue(cell, out var ids)) struck.Add(cell, ids = _board.Struck(_unit, profile, cell));
                        if (ids.Contains(target.EntityId.Value)) cells.Add(cell);
                    }
                found.Add(new KeyValuePair<int, List<CellCoord>>(target.EntityId.Value, cells));
            }
            return found;
        }

        /// <summary>
        /// 기다리는 칸(시뮬레이터 <c>_waiting_cells</c>): 가장 가까운 상대 유닛과 정확히 두 칸(가로 · 세로 차이 가운데 큰 쪽) 떨어진, 설 수 있는 칸.
        /// 어느 상대의 3×3에도 들지 않아 우리 포병이 그 상대를 쏘아도 번지지 않는다.
        /// </summary>
        private List<CellCoord> WaitingCells()
        {
            var cells = new List<CellCoord>();
            var seen = new HashSet<CellCoord>();
            foreach (var target in _opponents)
            {
                var at = target.Anchor.Value;
                for (int dx = -TacValues.WaitDistance; dx <= TacValues.WaitDistance; dx++)
                    for (int dy = -TacValues.WaitDistance; dy <= TacValues.WaitDistance; dy++)
                    {
                        var cell = new CellCoord(at.X + dx, at.Y + dy);
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != TacValues.WaitDistance || !seen.Add(cell)) continue;
                        if (!Standable(cell)) continue;
                        if (NearestOpponent(cell) == TacValues.WaitDistance) cells.Add(cell);
                    }
            }
            return cells;
        }

        /// <summary>가장 가까운 상대까지의 거리(가로 · 세로 차이 가운데 큰 쪽). 상대가 있을 때만 부른다.</summary>
        private int NearestOpponent(CellCoord cell)
        {
            int best = int.MaxValue;
            foreach (var other in _opponents) best = Math.Min(best, TacBoard.Chebyshev(cell, other.Anchor.Value));
            return best;
        }

        /// <summary>
        /// 그 칸에서 가장 가까운 공격 칸까지의 걸음(시뮬레이터 <c>nearest</c>). 공격 칸이 판에 없으면 가장 가까운 기다리는 칸까지의 걸음.
        /// 길이 없으면 null.
        /// </summary>
        internal int? Nearest(CellCoord cell)
        {
            if (_toward != null) return _toward.TryGetValue(cell, out int toward) ? toward : (int?)null;
            int? best = null;
            foreach (var pair in _steps)
                if (pair.Value.TryGetValue(cell, out int steps) && (!best.HasValue || steps < best.Value)) best = steps;
            return best;
        }

        // ---------------------------------------------------------------- 칸의 항
        /// <summary>
        /// 그 칸에서 다음 우리 턴에 칠 수 있는 가장 값진 대상의 값 × γ, 그리고 그런 대상이 있나(시뮬레이터 <c>next_turn</c>).
        /// takenOut = 이번 공격으로 잡는 대상.
        /// </summary>
        private (int value, bool strikes) NextTurn(CellCoord cell, HashSet<int> takenOut)
        {
            int best = 0;
            foreach (var pair in _steps)
            {
                if (takenOut.Contains(pair.Key)) continue;
                if (!pair.Value.TryGetValue(cell, out int steps) || steps > _move) continue;
                best = Math.Max(best, _strike[pair.Key]);
            }
            return (Math.Min(best, TacValues.NextTurnCap) * TacValues.NextTurn / 100, best > 0);
        }

        /// <summary>
        /// 잃는 것 ‰(λ를 곱하기 전)과 사실(시뮬레이터 <c>loss</c>). world = 나를 그 칸에 놓은 판, me = 그 판의 나.
        /// </summary>
        private (int value, int reach, int lost, bool lethal) Loss(CombatCommandInput world, CharacterCombatFacts me, CellCoord cell)
        {
            int hp = me.Health.CurrentHealth, max = me.Health.MaxHealth;
            int expected = 0, total = 0, reachers = 0;
            foreach (var reach in _reaches)
            {
                int percent = reach.Percent(cell);
                if (percent <= 0) continue;
                int damage = _board.Estimate(world, reach.Unit, me, percent);
                if (damage <= 0) continue;
                reachers++;
                total += damage;
                int mine = TacValues.ValueLoss(hp, max, damage);
                int share = mine + _rest[reach.Unit.EntityId.Value];
                // 시뮬레이터는 share가 0이면 0으로 나누다 멈춘다(최대 체력이 500을 넘는 유닛이 아주 작은 피해를 받을 때만 생긴다).
                // 그때는 내 몫(mine)도 0이라 더할 것이 없으므로 여기서는 건너뛴다.
                if (share > 0) expected += mine * (1000 * Math.Min(damage, hp) / max) / share;
            }
            expected = Math.Min(1000 * hp / max, expected * _bias / 100);
            bool lethal = reachers > 0 && total >= hp;
            int chance = reachers == 0 ? 0 : lethal ? TacValues.KillChance : TacValues.KillChanceLow;
            int value = TacValues.HealthShare * expected / 1000 + TacValues.AliveShare * chance / 100;
            return (value, reachers, expected, lethal);
        }

        /// <summary>
        /// 함께 맞음 ‰(μ를 곱하기 전)과, 상대 포병의 한 방에 나와 함께 덮이는 다른 우리 유닛 수(시뮬레이터 <c>together</c>).
        /// </summary>
        private (int value, int shared) Together(CombatCommandInput world, CharacterCombatFacts me, CellCoord cell)
        {
            int hp = me.Health.CurrentHealth, max = me.Health.MaxHealth;
            int extra = 0, shared = 0;
            foreach (var reach in _reaches)
            {
                if (!reach.Cannon || !reach.Cells.ContainsKey(cell)) continue;
                int id = reach.Unit.EntityId.Value;
                var blast = _blast[id];
                var count = _blastCount[id];
                int whole = TacValues.ValueLoss(hp, max, _board.Estimate(world, reach.Unit, me, 100));
                int part = TacValues.ValueLoss(hp, max, _board.Estimate(world, reach.Unit, me, reach.Splash));
                bool direct = reach.Direct.Contains(cell);
                int best = 0;
                if (direct)
                {
                    best = Get(blast, cell) + whole;
                    shared = Math.Max(shared, Get(count, cell));
                }
                foreach (var (dx, dy) in TacValues.Ring)
                {
                    var aim = new CellCoord(cell.X + dx, cell.Y + dy);
                    if (!reach.Direct.Contains(aim)) continue;
                    best = Math.Max(best, Get(blast, aim) + part);
                    shared = Math.Max(shared, Get(count, aim));
                }
                int alone = direct ? whole : part;
                extra += Math.Max(0, best - Math.Max(_without[id], alone));
            }
            return (Math.Min(TacValues.TogetherCap, extra * TacValues.TogetherChance / 100), shared);
        }

        /// <summary>
        /// 전진 항(시뮬레이터 <c>advance</c>): 공격 칸 쪽으로 줄어든 걸음 × s. 이번이나 다음 턴에 칠 수 있는 칸이면 더 주지 않는다.
        /// 물러나면 음수다. 공격 칸이 판에 없는 유닛은 가장 가까운 기다리는 칸까지 줄어든 걸음을 그대로 센다.
        /// </summary>
        private int Advance(CellCoord cell)
        {
            int? here = Nearest(_unit.Anchor.Value), there = Nearest(cell);
            if (!here.HasValue || !there.HasValue) return 0;
            int gained = _toward != null
                ? here.Value - there.Value
                : Math.Max(0, here.Value - _move) - Math.Max(0, there.Value - _move);
            int limit = _step * _move;
            return Math.Max(-limit, Math.Min(limit, _step * gained));
        }

        /// <summary>
        /// 병종 자리 항(시뮬레이터 <c>place</c>). 포병: 상대와 세 칸 이상 떨어진 칸, 우리 중장 · 메인 직군보다 뒤인 칸.
        /// 중장: 우리 포병보다 앞이거나 같은 줄인 칸. 앞뒤는 상대 칸에서 퍼뜨린 걸음으로 잰다.
        /// </summary>
        private int Place(CellCoord cell)
        {
            if (_near == null) return 0;
            bool known = _near.TryGetValue(cell, out int mine);
            int value = 0;
            if (_category == CategoryKey.Cannon)
            {
                if (NearestOpponent(cell) >= 3) value += TacValues.PlaceValue;
                int? front = NearestOf(CategoryKey.Heavy, CategoryKey.Main);
                if (front.HasValue && known && mine > front.Value) value += TacValues.PlaceValue;
            }
            else if (_category == CategoryKey.Heavy)
            {
                int? cannons = NearestOf(CategoryKey.Cannon, CategoryKey.Cannon);
                if (cannons.HasValue && known && mine <= cannons.Value) value += TacValues.PlaceValue;
            }
            return value;
        }

        /// <summary>그 병종인 다른 우리 유닛 가운데 상대에 가장 가까운 유닛의 걸음. 없으면 null.</summary>
        private int? NearestOf(CategoryKey first, CategoryKey second)
        {
            int? best = null;
            foreach (var other in _others)
            {
                var category = TacBoard.Category(other);
                if (category != first && category != second) continue;
                if (_near.TryGetValue(other.Anchor.Value, out int steps) && (!best.HasValue || steps < best.Value)) best = steps;
            }
            return best;
        }

        // ---------------------------------------------------------------- 후보
        /// <summary>
        /// 후보 전부에 점수를 매긴다(시뮬레이터 <c>TacPolicy.options</c>). 제자리 · 공격 안 함이 늘 들어 있다.
        /// 갈 수 있는 칸은 게임의 이동 범위 탐색(계획 AI의 <see cref="PlannerCandidates.Paths"/>)이 답하고, 다음 진입에 무너지는 약한 지반은 뺀다(F2).
        /// 이동한 칸의 조준과 피해는 자리만 옮긴 판에서 묻는다(설계 FP5).
        /// </summary>
        internal List<TacOption> Options()
        {
            var cells = new List<(CellCoord cell, MovementPath path)>();
            foreach (var path in PlannerCandidates.Paths(_input, _unit))
                if (!_board.Collapses(path.Endpoint)) cells.Add((path.Endpoint, path));
            // 시뮬레이터는 갈 칸을 (x, y) 순서로 돈다. 고르기는 후보의 순서에 기대지 않지만 같은 순서로 둔다.
            cells.Sort((left, right) => left.cell.X != right.cell.X
                ? left.cell.X.CompareTo(right.cell.X) : left.cell.Y.CompareTo(right.cell.Y));
            cells.Insert(0, (_unit.Anchor.Value, null));

            bool cannon = _category == CategoryKey.Cannon;
            int id = _unit.EntityId.Value;
            var nobody = new HashSet<int>();
            var found = new List<TacOption>();
            foreach (var (cell, path) in cells)
            {
                var world = _input;
                var me = _unit;
                if (path != null) world = _board.Relocated(_unit, cell, out me);
                var loss = Loss(world, me, cell);
                var together = Together(world, me, cell);
                int advance = Advance(cell), place = Place(cell);
                int steps = Nearest(cell) ?? TacValues.Far;
                // F3: 포병은 상대 바로 옆 칸으로 들어가지 않는다(제자리는 걸리지 않는다).
                bool barred = cannon && path != null && _opponents.Count > 0 && NearestOpponent(cell) <= 1;
                // 부호는 나눈 뒤에 붙인다.
                int lossTerm = -(loss.value * _lossRate / 100);
                int togetherTerm = -(together.value * _togetherRate / 100);
                // 기믹(설계 §12): 그 칸으로 가면 예보된 기믹으로 잃는 것. 시뮬레이터에는 없다. 예보가 없으면 0이고 F4도 걸리지 않는다.
                bool reads = _hazards != null;
                var gimmick = reads ? _hazards.At(_unit, path, cell) : default;
                int hazardTerm = -(gimmick.value * TacValues.Hazard / 100);

                // 공격 안 함
                var idle = NextTurn(cell, nobody);
                found.Add(new TacOption(id, cell, path, null, default, 0, 0, idle.value, lossTerm, togetherTerm, advance, place,
                    new List<(int target, int damage, bool falls)>(), loss.reach, loss.lost, loss.lethal, together.shared, idle.strikes,
                    !barred, false, false, steps, hazardTerm, gimmick.lost, gimmick.doomed, reads));

                var shots = path == null ? _board.StandingShots(_unit) : _board.Shots(world, me);
                foreach (var shot in shots)
                {
                    int gain = 0;
                    bool allowed = !barred, win = false, friendly = false;
                    var hits = new List<(int target, int damage, bool falls)>();
                    var takenOut = new HashSet<int>();
                    foreach (var hit in shot.Hits)
                    {
                        if (TacBoard.IsOwnSide(_unit, hit))
                        {
                            // F1: 제 편을 맞히는 조준
                            allowed = false;
                            friendly = true;
                            continue;
                        }
                        int damage = _board.HitDamage(world, me, hit);
                        var health = hit.IsUnit ? hit.Unit.Health : hit.Structure.Health;
                        int rate = hit.IsUnit && _rate.TryGetValue(hit.Id, out int known) ? known : 100;
                        gain += TacValues.ValueLoss(health.CurrentHealth, health.MaxHealth, damage) * rate / 100;
                        bool falls = damage >= health.CurrentHealth;
                        hits.Add((hit.Id, damage, falls));
                        if (!hit.IsUnit || !falls) continue;
                        takenOut.Add(hit.Id);
                        win = win || TacBoard.IsMain(hit.Unit);
                    }
                    if (hits.Count == 0) continue;      // 상대를 맞히지 못하는 조준은 후보가 아니다
                    var upcoming = NextTurn(cell, takenOut);
                    found.Add(new TacOption(id, cell, path, shot.Aim, shot.TauntSource, gain, _will, upcoming.value, lossTerm,
                        togetherTerm, advance, place, hits, loss.reach, loss.lost, loss.lethal, together.shared, upcoming.strikes,
                        allowed, win, friendly, steps, hazardTerm, gimmick.lost, gimmick.doomed, reads));
                }
            }
            return found;
        }
    }
}
