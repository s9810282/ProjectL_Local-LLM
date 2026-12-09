using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyPlanner;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyTactical
{
    /// <summary>고르는 자리에 넘기는 것: 판, 유닛, 조건을 지난 후보(이기는 수가 있으면 그것들만), 룰의 선택(최고점).</summary>
    internal sealed class TacChoice
    {
        internal CombatCommandInput Input { get; }
        internal CharacterCombatFacts Unit { get; }
        internal IReadOnlyList<TacOption> Options { get; }
        internal TacOption Rule { get; }

        internal TacChoice(CombatCommandInput input, CharacterCombatFacts unit, IReadOnlyList<TacOption> options, TacOption rule)
        {
            Input = input;
            Unit = unit;
            Options = options;
            Rule = rule;
        }
    }

    /// <summary>
    /// 새 룰 tac의 입구(연구용, 설계 LLMTest/docs/2026-12-08-tac-core-port-design.md). 시뮬레이터 <c>sim/tac_ai.py</c>의 <c>TacPolicy</c>를 옮긴 것이다:
    /// 유닛 하나씩, 설 수 있는 모든 칸 × 그 칸에서의 모든 조준을 정수 ‰로 매겨 고른다. 판을 미리 돌려 보지 않는다.
    /// 결정 세션(<see cref="EnemyDecisionSession"/>)이 조정 에셋의 <c>DecisionModel</c>이 Tactical · TacticalReckless · TacticalCautious일 때
    /// 지금 AI 대신 이 단계를 돈다. 세션 하나가 결정 하나(이동 · 공격 · 진영 종료)를 낸다(FP6).
    /// 2026-12-09(설계 LLMTest/docs/2026-12-09-tac-llm-unity-design.md FU1 · FU3): TacticalLlmReckless · TacticalLlmCautious도 이 단계를 돈다.
    /// 바닥 룰은 기준 줄(Tactical과 같다)이고, 허용 범위 안에서 고르는 층(<see cref="TacPicker"/>)이 LLM에게 묻는다. 묻고 기다리는 동안
    /// 세션의 기다림 표시를 켠다.
    /// </summary>
    internal static class EnemyTactical
    {
        /// <summary>이 종류를 새 룰이 맡나(설계 FP3, 2026-12-09 FU1).</summary>
        internal static bool Handles(EnemyDecisionModel model) =>
            model == EnemyDecisionModel.Tactical || model == EnemyDecisionModel.TacticalReckless ||
            model == EnemyDecisionModel.TacticalCautious || TacPicker.Handles(model);

        /// <summary>
        /// 고르는 자리(시뮬레이터 <c>TacPolicy.choose</c>, 설계 FP8). null이면 룰의 선택을 그대로 낸다.
        /// 넣은 함수가 후보 가운데 하나를 돌려주면 그것을 낸다(기록의 <c>how</c>는 picked). 후보에 없는 것이나 null을 돌려주면 룰의 선택을 쓴다.
        /// 답을 바로 돌려주는 함수만 받는다. LLM 종류(TacticalLlm…)는 이 자리를 쓰지 않고 기다릴 수 있는 고르는 층(<see cref="TacPicker"/>)을 지난다.
        /// </summary>
        internal static Func<TacChoice, TacOption> Choose;

        internal static TacOption Pick(TacChoice choice)
        {
            var hook = Choose;
            if (hook == null) return choice.Rule;
            var picked = hook(choice);
            return picked != null && choice.Options.Contains(picked) ? picked : choice.Rule;
        }

        /// <summary>
        /// 세션 단계. <paramref name="select"/>로 결정을 넣고 멈춘다. 유닛 하나를 매길 때마다 한 번 멈춘다(프레임 나눔).
        /// 새 룰이 예외를 내면 그 결정은 지금 AI(<paramref name="utility"/>)로 고르고 진단 <see cref="EnemyDecisionDiagnostics.CapHits"/>를 센다
        /// (계획 AI와 같은 방식, 설계 FP9). 세션이 결정을 거절하고 다시 부르면 그 유닛을 이미 둔 유닛으로 치고 지금 AI로 고른다.
        /// 다른 스레드를 쓰지 않는다.
        /// LLM 종류는 고르는 층이 LLM의 답을 기다리는 동안 <paramref name="waiting"/>(true)를 알리고, 단계는 답이 왔는지만 보고 바로 돌아간다
        /// (계획 AI가 일 스레드를 기다릴 때와 같은 표시, 설계 2026-12-09 FU3). LLM이 아닌 종류는 이 표시를 건드리지 않는다.
        /// </summary>
        internal static IEnumerable<int> Steps(CombatCommandInput input, IReadOnlyList<IMovementTileRule> rules, EnemyDecisionModel model,
            EnemyDecisionSideCache sideCache, EnemyDecisionDiagnostics diagnostics, Action<EnemyDecision> select,
            Func<IEnumerable<int>> utility, Action<bool> waiting = null)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            if (diagnostics == null) throw new ArgumentNullException(nameof(diagnostics));
            if (select == null) throw new ArgumentNullException(nameof(select));
            if (utility == null) throw new ArgumentNullException(nameof(utility));
            sideCache?.EnterScope(input);

            TacTurn turn = null;
            TacSession session = null;
            IEnumerator<int> work = null;
            string failure = null;
            try
            {
                // 턴 보관 칸에 상태가 없으면 새 적 턴이다(설계 §3의 1).
                turn = sideCache?.TacTurn;
                if (turn == null)
                {
                    turn = TacBattles.Begin(input, sideCache);
                    if (sideCache != null) sideCache.TacTurn = turn;
                }
                // 지난 세션의 결정이 정산되지 않은 채 같은 판에서 다시 불렸으면 턴 상태를 그 세션 전으로 되돌린다(판 서명은 계획 AI의 것을 쓴다).
                if (turn.BeginSession(PlannerBoard.Signature(input))) TacBattles.Remember(turn);
                // LLM 종류의 바닥 룰은 기준 줄이다(성격은 지시문이 준다. 룰의 계수 성격과 섞지 않는다).
                session = new TacSession(input, turn, TacPersona.Of(model), TacPicker.PersonaOf(model), waiting);
                work = session.Act().GetEnumerator();
            }
            catch (Exception exception)
            {
                failure = Describe(exception);
            }

            try
            {
                while (failure == null)
                {
                    bool more;
                    try
                    {
                        more = work.MoveNext();
                    }
                    catch (Exception exception)
                    {
                        failure = Describe(exception);
                        break;
                    }
                    if (!more) break;
                    yield return 0;
                }
            }
            finally
            {
                work?.Dispose();
            }

            if (failure != null || session.Decision == null)
            {
                diagnostics.CapHits++;
                session?.HandOver(failure ?? "낸 결정이 없습니다.", countsMove: true);
                foreach (var step in utility()) yield return step;
                yield break;
            }

            select(session.Decision);
            yield return 0;

            // 여기로 다시 오면 게임이 그 결정을 거절했다. 같은 판에서 다시 매겨도 같은 결정이 나오므로(계산이 결정적이다) 지금 AI로 고른다.
            session.Rejected();
            foreach (var step in utility()) yield return step;
        }

        private static string Describe(Exception exception) => exception.GetType().Name + ": " + exception.Message;
    }

    /// <summary>유닛 하나의 결정이 지나는 것: 후보와 룰의 선택 → 고르는 층 → 기록(설계 2026-12-09 FU3).</summary>
    internal sealed class TacDeciding
    {
        internal CharacterCombatFacts Unit { get; }
        /// <summary>이 유닛의 계산. 고르는 층이 "지금 칸의 걸음"을 여기서 읽는다.</summary>
        internal TacContext Context { get; }
        /// <summary>조건을 지난 후보(이기는 수가 있으면 그것들만).</summary>
        internal List<TacOption> Pool { get; }
        /// <summary>룰의 선택(최고점).</summary>
        internal TacOption Rule { get; }
        /// <summary>이기는 수가 있었나.</summary>
        internal bool Win { get; }
        /// <summary>남겨 둔 공격을 잇는 결정인가. 고르는 층을 지나지 않는다.</summary>
        internal bool Continued { get; }
        /// <summary>둘 후보. 고르는 층을 지나기 전에는 null(남겨 둔 공격을 이으면 처음부터 있다).</summary>
        internal TacOption Chosen { get; set; }

        internal TacDeciding(CharacterCombatFacts unit, TacContext context, List<TacOption> pool, TacOption rule, bool win, TacOption kept)
        {
            Unit = unit;
            Context = context;
            Pool = pool;
            Rule = rule;
            Win = win;
            Continued = kept != null;
            Chosen = kept;
        }
    }

    /// <summary>
    /// 세션 하나의 일(시뮬레이터 <c>TacPolicy.act</c> · <c>_act</c> · <c>_decide</c>). 턴 상태를 읽고 고쳐 가며 결정 하나를 정하고,
    /// 결정 기록(설계 FP13)을 턴 상태에 남긴다.
    /// </summary>
    internal sealed class TacSession
    {
        private readonly CombatCommandInput _input;
        private readonly TacTurn _turn;
        private readonly TacPersona _persona;
        // 고르는 층(설계 2026-12-09): LLM 종류의 성격 이름(reckless · cautious)과 그 지시문. LLM이 아닌 종류면 null.
        private readonly string _llm;
        private readonly string _prompt;
        // 세션의 기다림 표시를 켜고 끄는 자리. LLM의 답을 기다리는 동안만 켠다.
        private readonly Action<bool> _waiting;
        // 이 세션에서 고르는 층을 지난 결정들의 기록, 순서대로(기록의 picks). LLM 종류에서만 쌓인다.
        private readonly List<string> _picks = new List<string>();
        // 이 결정을 내기 전의 턴 상태(기록의 state).
        private readonly string _stateBefore;
        // 이 세션에서 가만히 있기로 한 유닛, 순서대로(기록의 held).
        private readonly List<int> _held = new List<int>();
        private TacBoard _board;
        private List<TacReach> _reaches;
        // 이 세션의 기믹 경고 읽기. 예보가 없거나 꺼져 있으면 null(설계 §12).
        private TacHazards _hazards;
        // 마지막으로 매긴 유닛의 결정(시뮬레이터 _record가 남기는 것).
        private int _decidedUnit;
        private List<TacOption> _decidedPool;
        private TacOption _decidedRule;
        private TacOption _decidedChosen;
        private string _decidedHow;
        private bool _decidedWin;
        private bool _struckBefore;

        /// <summary>이 세션이 낸 결정. 아직 없으면 null.</summary>
        internal EnemyDecision Decision { get; private set; }

        /// <param name="llm">고르는 층의 성격 이름(reckless · cautious). null이면 고르는 층 없이 지금까지처럼 돈다.</param>
        /// <param name="waiting">LLM의 답을 기다리는 동안 true, 끝나면 false를 받는 자리. null이어도 된다.</param>
        internal TacSession(CombatCommandInput input, TacTurn turn, TacPersona persona, string llm = null, Action<bool> waiting = null)
        {
            _input = input ?? throw new ArgumentNullException(nameof(input));
            _turn = turn ?? throw new ArgumentNullException(nameof(turn));
            _persona = persona ?? throw new ArgumentNullException(nameof(persona));
            _llm = llm;
            _prompt = llm == null ? null : TacPicker.PromptOf(llm) ?? throw new ArgumentException("모르는 고르는 층의 성격: " + llm);
            _waiting = waiting;
            _stateBefore = turn.StateJson();
        }

        /// <summary>
        /// 결정 하나를 정한다(시뮬레이터 <c>_act</c>). 끝나면 <see cref="Decision"/>이 있다.
        /// 1. 이동 뒤에 남겨 둔 공격이 있는 유닛부터, 판이 그대로면 다시 매겨 남겨 둔 공격을 잇는다.
        /// 2. 순서대로 다음 유닛을 매긴다. 이동이 있으면 이동을 내고(공격이 딸려 있으면 남겨 둔다), 이동 없이 공격이면 공격을 내고,
        ///    둘 다 없으면 그 유닛은 가만히 있기로 하고 다음 유닛으로 간다.
        /// 3. 둘 유닛이 없으면, 가만히 있기로 한 뒤에 우리 유닛이 수를 둔 유닛을 유닛마다 한 번 더 묻는다. 그래도 없으면 진영 종료다.
        /// </summary>
        internal IEnumerable<int> Act()
        {
            var side = _input.State.Turn.Controller ?? Owner.Enemy;
            _board = new TacBoard(_input, side);
            _reaches = TacReach.Of(_board, TacBoard.Other(side));
            _hazards = TacHazards.Create(_input);
            yield return 0;

            foreach (int id in _turn.Pending.Keys.ToArray())
            {
                var keep = _turn.Pending[id];
                _turn.Pending.Remove(id);
                var unit = _board.Find(id);
                if (unit == null || unit.Owner != side || !TacBoard.OnField(unit) || unit.ActionUse != UnitActionUse.Moved ||
                    !TacBoard.CanAttack(_input, unit))
                {
                    _turn.Done.Add(id);
                    continue;
                }
                var deciding = Weigh(unit, keep);
                foreach (int step in Layer(deciding)) yield return step;
                var chosen = Settle(deciding);
                _turn.Done.Add(id);
                if (chosen.HasAttack)
                {
                    EmitAttack(chosen);
                    yield break;
                }
                yield return 0;
            }

            while (true)
            {
                foreach (var unit in Ordered())
                {
                    int id = unit.EntityId.Value;
                    var deciding = Weigh(unit, null);
                    foreach (int step in Layer(deciding)) yield return step;
                    var chosen = Settle(deciding);
                    if (chosen.Path != null)
                    {
                        if (chosen.HasAttack) _turn.Pending[id] = new TacPending(chosen.Aim, chosen.TauntSource);
                        else _turn.Done.Add(id);
                        Emit(EnemyDecision.Move(unit.EntityId, chosen.Path, chosen.HasAttack ? chosen.TauntSource : default), false);
                        yield break;
                    }
                    _turn.Done.Add(id);
                    if (chosen.HasAttack)
                    {
                        EmitAttack(chosen);
                        yield break;
                    }
                    _turn.Holds[id] = "hold_best";
                    _turn.SetWaiting(id, _turn.Moves);
                    _held.Add(id);
                    yield return 0;
                }
                // 가만히 있기로 한 유닛을 한 번 더 묻는다: 그 결정 뒤에 우리 유닛이 수를 두었을 때만, 유닛마다 한 번.
                var again = _turn.Waiting.Where(pair => pair.Value < _turn.Moves && !_turn.Asked.Contains(pair.Key))
                    .Select(pair => pair.Key).ToArray();
                if (again.Length == 0) break;
                foreach (int id in again)
                {
                    _turn.Asked.Add(id);
                    _turn.Done.Remove(id);
                    _turn.Holds.Remove(id);
                }
                // 시뮬레이터는 여기서 _act를 다시 부른다. 같은 판이라 도달은 같고 남겨 둔 공격은 이미 비어 있어, 순서대로 매기는 것만 되풀이한다.
            }

            Decision = EnemyDecision.EndEnemyPhase();
            Publish("end", null);
        }

        /// <summary>
        /// 유닛 순서(시뮬레이터 <c>_ordered</c>): 쏠 수 있는 포병 → 중장 → 메인 직군 → 기병 → 나머지 포병.
        /// 같은 차례는 상대에 가까운 유닛(가로 + 세로 걸음), 번호 순. 이미 둔 유닛과 행동 사용이 남지 않은 유닛은 뺀다.
        /// </summary>
        private List<CharacterCombatFacts> Ordered()
        {
            var units = new List<(int tier, int gap, int id, CharacterCombatFacts unit)>();
            foreach (var unit in _board.Own)
            {
                int id = unit.EntityId.Value;
                if (_turn.Done.Contains(id)) continue;
                if (unit.ActionUse != UnitActionUse.Available &&
                    !(unit.ActionUse == UnitActionUse.Moved && TacBoard.CanAttack(_input, unit))) continue;
                var category = TacBoard.Category(unit);
                int tier = TacValues.OrderTier(category);
                if (category == CategoryKey.Cannon && unit.ActionUse == UnitActionUse.Available && CanStrikeNow(unit)) tier = 1;
                int gap = 0;
                if (_board.Opponents.Count > 0)
                {
                    gap = int.MaxValue;
                    foreach (var opponent in _board.Opponents)
                        gap = Math.Min(gap, TacBoard.Manhattan(unit.Anchor.Value, opponent.Anchor.Value));
                }
                units.Add((tier, gap, id, unit));
            }
            units.Sort((left, right) => left.tier != right.tier ? left.tier.CompareTo(right.tier)
                : left.gap != right.gap ? left.gap.CompareTo(right.gap) : left.id.CompareTo(right.id));
            return units.Select(entry => entry.unit).ToList();
        }

        /// <summary>지금 제 편을 맞히지 않고 상대를 맞히는 조준이 있나(시뮬레이터 <c>_can_strike_now</c>).</summary>
        private bool CanStrikeNow(CharacterCombatFacts unit)
        {
            foreach (var shot in _board.StandingShots(unit))
            {
                bool clean = shot.Hits.Count > 0;
                foreach (var hit in shot.Hits)
                    if (TacBoard.IsOwnSide(unit, hit))
                    {
                        clean = false;
                        break;
                    }
                if (clean) return true;
            }
            return false;
        }

        /// <summary>
        /// 유닛 하나의 결정의 첫 부분(시뮬레이터 <c>_decide</c>의 앞): 후보를 매기고, 이기는 수(제 편을 맞히지 않는 것 먼저) → 조건을 지난 후보 가운데
        /// 순서가 가장 앞인 것을 룰의 선택으로 한다. 남겨 둔 공격(keep)이 그 후보에 있으면 그것을 잇는다(고르는 층을 지나지 않는다).
        /// 2026-12-09에 결정 하나를 셋으로 나눴다(설계 FU3): 이 함수(후보와 룰의 선택) → <see cref="Layer"/>(고르는 층, 기다릴 수 있다) →
        /// <see cref="Settle"/>(기록). 셋을 이어 부르면 나누기 전의 <c>Decide</c>와 같다.
        /// </summary>
        private TacDeciding Weigh(CharacterCombatFacts unit, TacPending? keep)
        {
            var context = new TacContext(_board, _turn, _persona, unit, _reaches, _hazards);
            var options = context.Options();
            var wins = options.Where(option => option.Win).ToList();
            var clean = wins.Where(option => !option.Friendly).ToList();
            if (!_turn.Could && options.Any(option => option.HasAttack && option.Allowed))
            {
                _turn.Could = true;
                TacBattles.Remember(_turn);
            }
            // 조건 F4(설계 §12 GH3): 기믹으로 확실히 죽는 칸은 뺀다. F1~F4를 지난 후보가 하나도 없으면 F4만 푼다
            // (어디에 서도 죽는 유닛은 점수로 고른다). 예보가 없으면 safe와 allowed가 같다.
            var allowed = options.Where(option => option.Allowed).ToList();
            var safe = allowed.Where(option => !option.Doomed).ToList();
            var pool = clean.Count > 0 ? clean : wins.Count > 0 ? wins : safe.Count > 0 ? safe : allowed;
            var rule = pool[0];
            foreach (var option in pool)
                if (TacOption.Compare(option, rule) < 0) rule = option;
            TacOption kept = null;
            if (keep.HasValue)
                foreach (var option in pool)
                    if (option.HasAttack && TacOption.SameAim(option.Aim, keep.Value.Aim))
                    {
                        kept = option;
                        break;
                    }
            return new TacDeciding(unit, context, pool, rule, wins.Count > 0, kept);
        }

        /// <summary>
        /// 유닛 하나의 결정의 둘째 부분: 고르는 자리(시뮬레이터 <c>choose</c>). 끝나면 <see cref="TacDeciding.Chosen"/>이 있다.
        /// LLM이 아닌 종류는 지금까지처럼 답을 바로 주는 자리(<see cref="EnemyTactical.Pick"/>)를 지나고 한 번도 멈추지 않는다.
        /// LLM 종류는 고르는 층(<see cref="TacPicker.Pick"/>)을 지난다. 답을 기다리는 동안 기다림 표시를 켜고 프레임마다 한 번씩 표를 본다.
        /// 고르는 층이 예외를 내면 룰의 선택을 둔다(새 룰의 결정은 그대로 살린다, 설계 FU4). 세션이 기다리는 도중 버려지면 표시를 끈다.
        /// </summary>
        private IEnumerable<int> Layer(TacDeciding deciding)
        {
            if (deciding.Continued) yield break;
            if (_prompt == null)
            {
                deciding.Chosen = EnemyTactical.Pick(new TacChoice(_input, deciding.Unit, deciding.Pool, deciding.Rule));
                yield break;
            }
            var pick = new TacPicker.Pick(_prompt, _board, deciding.Unit, deciding.Pool, deciding.Rule,
                deciding.Context.Nearest(deciding.Unit.Anchor.Value), _turn);
            bool waited = false;
            try
            {
                while (true)
                {
                    bool finished;
                    try
                    {
                        finished = pick.Step();
                    }
                    catch (Exception exception)
                    {
                        pick.Fail(exception);
                        finished = true;
                    }
                    if (finished) break;
                    if (!waited)
                    {
                        waited = true;
                        _waiting?.Invoke(true);
                    }
                    yield return 0;
                }
            }
            finally
            {
                if (waited) _waiting?.Invoke(false);
            }
            var text = new StringBuilder(256);
            pick.WriteJson(text);
            _picks.Add(text.ToString());
            deciding.Chosen = pick.Chosen;
            Announce(deciding, pick, text.ToString());
        }

        /// <summary>
        /// 고르는 층을 지난 결정 하나를 받는 자리(<see cref="TacOracle.Decided"/>)에 알린다. 받는 쪽(Unity의 겹쳐 그리기 · 기록)이 없으면 아무 일도 없다.
        /// 결정은 이미 정해진 뒤이고, 받는 쪽의 예외는 삼킨다(알림이 결정을 바꾸거나 세션을 멈추지 않는다).
        /// </summary>
        private void Announce(TacDeciding deciding, TacPicker.Pick pick, string pickJson)
        {
            var listener = TacOracle.Decided;
            if (listener == null) return;
            try
            {
                var chosen = pick.Chosen ?? deciding.Rule;
                var text = new StringBuilder(pickJson.Length + 128);
                text.Append("{\"name\":");
                TacJsonReader.Quote(text, TacScreen.NameOf(deciding.Unit.CharacterKey));
                text.Append(",\"llm\":\"").Append(_llm).Append("\",\"action\":\"").Append(TacScreen.ActionOf(chosen));
                text.Append("\",\"picked\":").Append(TacJson.Bool(!ReferenceEquals(chosen, deciding.Rule)));
                text.Append(",\"pick\":").Append(pickJson).Append('}');
                listener(text.ToString());
            }
            catch (Exception)
            {
                // 알림을 받는 쪽의 문제다. 결정은 그대로 둔다.
            }
        }

        /// <summary>유닛 하나의 결정의 셋째 부분: 무엇을 어떻게 정했는지 남긴다(시뮬레이터 <c>_record</c>가 남기는 것). 둘 후보를 돌려준다.</summary>
        private TacOption Settle(TacDeciding deciding)
        {
            var chosen = deciding.Chosen ?? deciding.Rule;
            _decidedUnit = deciding.Unit.EntityId.Value;
            _decidedPool = deciding.Pool;
            _decidedRule = deciding.Rule;
            _decidedChosen = chosen;
            _decidedHow = deciding.Continued ? "continued" : ReferenceEquals(chosen, deciding.Rule) ? "rule" : "picked";
            _decidedWin = deciding.Win;
            return chosen;
        }

        private void EmitAttack(TacOption chosen) =>
            Emit(EnemyDecision.Attack(new EntityId(chosen.UnitId), chosen.Aim, chosen.TauntSource), true);

        /// <summary>결정을 내고 턴 상태를 고친다(시뮬레이터 <c>act</c>의 끝: 둔 수의 수, 누가 쳤나).</summary>
        private void Emit(EnemyDecision decision, bool attack)
        {
            _struckBefore = _turn.Struck;
            _turn.Moves++;
            if (attack) _turn.Struck = true;
            TacBattles.Remember(_turn);
            Decision = decision;
            Publish(_decidedHow, null);
        }

        /// <summary>
        /// 게임이 낸 결정을 거절했다(설계 FP9): 그 유닛을 이미 둔 유닛으로 치고 남겨 둔 공격을 지운다. 그 결정으로 고친 "누가 쳤나"는 되돌린다.
        /// 둔 수의 수는 그대로 둔다(거절된 수 대신 지금 AI가 두는 수를 센다).
        /// </summary>
        internal void Rejected()
        {
            if (Decision == null || Decision.Kind == EnemyDecisionKind.EndEnemyPhase) return;
            int id = Decision.ActorId.Value;
            _turn.Pending.Remove(id);
            _turn.Done.Add(id);
            _turn.Struck = _struckBefore;
            TacBattles.Remember(_turn);
            HandOver("게임이 결정을 거절했습니다(유닛 " + id + ", " + Decision.Kind + ").", countsMove: false);
        }

        /// <summary>
        /// 이 세션의 결정을 지금 게임 AI에 넘긴다. 기록의 <c>how</c>는 fallback이고 후보 칸은 비운다.
        /// 넘긴 뒤 지금 AI가 수를 둔다고 보고 둔 수의 수를 하나 센다(무슨 수인지는 여기서 알 수 없다. 공격이었어도 "누가 쳤나"는 고치지 못한다).
        /// </summary>
        internal void HandOver(string reason, bool countsMove)
        {
            if (countsMove) _turn.Moves++;
            Publish("fallback", reason);
        }

        /// <summary>결정 기록을 턴 상태에 남긴다(설계 FP13).</summary>
        private void Publish(string how, string failure)
        {
            bool decided = how != "end" && how != "fallback" && _decidedChosen != null;
            var text = new StringBuilder(2048);
            text.Append("{\"persona\":\"").Append(_persona.Name).Append("\",\"state\":").Append(_stateBefore);
            text.Append(",\"held\":");
            TacJson.Numbers(text, _held);
            text.Append(",\"how\":\"").Append(how).Append('"');
            // 기믹(설계 §12 GH7): 예보가 있는 세션에서만 적는다. 이 세션에서 매긴 후보 칸 가운데 기믹 손실이 있는 칸 수와 확실히 죽는 칸 수.
            if (_hazards != null)
                text.Append(",\"gimmick\":{\"cells\":").Append(TacJson.Number(_hazards.Cells)).Append(",\"doomed\":")
                    .Append(TacJson.Number(_hazards.Doomed)).Append('}');
            if (!decided) text.Append(",\"unit\":null,\"options\":0,\"win\":false,\"chosen\":null,\"rule\":null,\"top\":[]");
            else
            {
                text.Append(",\"unit\":").Append(TacJson.Number(_decidedUnit));
                text.Append(",\"options\":").Append(TacJson.Number(_decidedPool.Count));
                text.Append(",\"win\":").Append(TacJson.Bool(_decidedWin));
                text.Append(",\"chosen\":");
                _decidedChosen.WriteJson(text);
                text.Append(",\"rule\":");
                _decidedRule.WriteJson(text);
                text.Append(",\"top\":[");
                var ranked = new List<TacOption>(_decidedPool);
                ranked.Sort(TacOption.Compare);
                for (int i = 0; i < ranked.Count && i < TacValues.RecordTop; i++)
                {
                    if (i > 0) text.Append(',');
                    ranked[i].WriteJson(text);
                }
                text.Append(']');
            }
            // 고르는 층(설계 2026-12-09 FU9): LLM 종류에서만 적는다. 이 세션에서 고르는 층을 지난 결정마다 한 줄, 순서대로
            // (가만히 있기로 한 유닛의 것도 들어 있다. 마지막 줄이 낸 결정의 것이다). 그 밖의 종류의 기록은 전과 같다.
            if (_llm != null)
            {
                text.Append(",\"llm\":\"").Append(_llm).Append("\",\"picks\":[");
                for (int i = 0; i < _picks.Count; i++)
                {
                    if (i > 0) text.Append(',');
                    text.Append(_picks[i]);
                }
                text.Append(']');
            }
            text.Append('}');
            _turn.Record = text.ToString();
            _turn.How = how;
            _turn.Failure = failure;
        }
    }
}
