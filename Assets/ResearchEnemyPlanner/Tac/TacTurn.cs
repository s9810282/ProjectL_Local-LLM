using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyTactical
{
    /// <summary>이동 뒤에 남겨 둔 공격(시뮬레이터 <c>_pending</c>의 값).</summary>
    internal readonly struct TacPending
    {
        internal AttackAim Aim { get; }
        /// <summary>도발당한 유닛의 공격이면 맞히는 도발 유닛(이동 결정에 함께 적는다).</summary>
        internal EntityId TauntSource { get; }

        internal TacPending(AttackAim aim, EntityId tauntSource)
        {
            Aim = aim;
            TauntSource = tauntSource;
        }
    }

    /// <summary>
    /// 새 룰 tac의 적 진영 턴 하나 동안 이어지는 상태(설계 FP6, 시뮬레이터 <c>TacPolicy</c>의 턴 상태).
    /// 게임은 결정마다 세션을 새로 만들므로 이 상태를 <see cref="EnemyDecisionSideCache"/>의 칸에 둔다. 보관 칸은 적 진영 턴마다 새로 생기거나
    /// 범위가 바뀌면 비워지므로, 이 상태가 없으면 새 적 턴이다.
    /// 마지막 세션의 결정 기록(설계 FP13)도 여기 남긴다. 결정 내보내기 시험이 읽는다.
    /// </summary>
    internal sealed class TacTurn
    {
        private readonly List<int> _waitingOrder = new List<int>();
        private readonly Dictionary<int, int> _waiting = new Dictionary<int, int>();

        internal long BattleInstanceId { get; }
        internal long Sequence { get; }
        /// <summary>이미 둔 유닛(<c>_done</c>).</summary>
        internal HashSet<int> Done { get; } = new HashSet<int>();
        /// <summary>이동 뒤에 남겨 둔 공격, 유닛 번호 순(<c>_pending</c>).</summary>
        internal SortedDictionary<int, TacPending> Pending { get; } = new SortedDictionary<int, TacPending>();
        /// <summary>이번 턴에 한 번 더 물은 유닛(<c>_asked</c>).</summary>
        internal HashSet<int> Asked { get; } = new HashSet<int>();
        /// <summary>가만히 있기로 한 유닛과 그 까닭(<c>_holds</c>). 화면용이고 판단에는 쓰지 않는다.</summary>
        internal Dictionary<int, string> Holds { get; } = new Dictionary<int, string>();
        /// <summary>이번 턴에 우리가 둔 수의 수(<c>_moves</c>).</summary>
        internal int Moves { get; set; }
        /// <summary>이번 턴에 칠 수 있는 후보가 있었나(<c>_could</c>).</summary>
        internal bool Could { get; set; }
        /// <summary>이번 턴에 누가 쳤나(<c>_struck</c>).</summary>
        internal bool Struck { get; set; }
        /// <summary>칠 수 있었는데 아무도 치지 않은 우리 턴이 이어진 수(<c>_stall</c>). 턴 동안 그대로다.</summary>
        internal int Stall { get; }

        /// <summary>마지막 세션의 결정 기록(JSON 한 줄, 설계 FP13). 아직 없으면 null.</summary>
        internal string Record { get; set; }
        /// <summary>마지막 세션이 결정을 낸 방식(rule · continued · picked · end · fallback).</summary>
        internal string How { get; set; }
        /// <summary>마지막으로 지금 게임 AI에 넘긴 까닭(예외 문구나 거절). 없으면 null.</summary>
        internal string Failure { get; set; }

        internal TacTurn(long battleInstanceId, long sequence, int stall, bool could, bool struck)
        {
            BattleInstanceId = battleInstanceId;
            Sequence = sequence;
            Stall = stall;
            Could = could;
            Struck = struck;
        }

        /// <summary>가만히 있기로 한 유닛 → 그때까지 둔 수의 수(<c>_waiting</c>), 처음 넣은 순서.</summary>
        internal IEnumerable<KeyValuePair<int, int>> Waiting => _waitingOrder.Select(id => new KeyValuePair<int, int>(id, _waiting[id]));

        internal void SetWaiting(int unitId, int moves)
        {
            if (!_waiting.ContainsKey(unitId)) _waitingOrder.Add(unitId);
            _waiting[unitId] = moves;
        }

        // 마지막 세션이 시작할 때의 판 서명과 턴 상태. 같은 판에서 세션이 다시 열리면 그때로 되돌린다.
        private string _signature;
        private Saved _saved;

        private sealed class Saved
        {
            internal int[] Done;
            internal KeyValuePair<int, TacPending>[] Pending;
            internal KeyValuePair<int, int>[] Waiting;
            internal int[] Asked;
            internal KeyValuePair<int, string>[] Holds;
            internal int Moves;
            internal bool Could;
            internal bool Struck;
        }

        /// <summary>
        /// 세션이 시작할 때 부른다(설계 §7의 4: 턴 상태와 판이 어긋나지 않게). 턴 상태는 결정을 낼 때 미리 고치므로, 게임이 그 결정을 정산하지 않고
        /// 세션을 버린 뒤 같은 판에서 새 세션을 열면(준비 취소) 상태만 앞서 있게 된다. 판 서명이 지난 세션이 시작할 때와 같으면
        /// 그 결정은 정산되지 않은 것이므로 그때의 상태로 되돌린다(같은 판 · 같은 상태라 같은 결정이 다시 나온다). 되돌렸으면 참이다.
        /// 정산된 결정은 유닛의 칸이나 행동 사용을 바꾸므로 서명이 달라진다.
        /// </summary>
        internal bool BeginSession(string signature)
        {
            if (_saved != null && signature == _signature)
            {
                Done.Clear();
                Done.UnionWith(_saved.Done);
                Pending.Clear();
                foreach (var pair in _saved.Pending) Pending[pair.Key] = pair.Value;
                _waitingOrder.Clear();
                _waiting.Clear();
                foreach (var pair in _saved.Waiting) SetWaiting(pair.Key, pair.Value);
                Asked.Clear();
                Asked.UnionWith(_saved.Asked);
                Holds.Clear();
                foreach (var pair in _saved.Holds) Holds[pair.Key] = pair.Value;
                Moves = _saved.Moves;
                Could = _saved.Could;
                Struck = _saved.Struck;
                return true;
            }
            _signature = signature;
            _saved = new Saved
            {
                Done = Done.ToArray(), Pending = Pending.ToArray(), Waiting = Waiting.ToArray(), Asked = Asked.ToArray(),
                Holds = Holds.ToArray(), Moves = Moves, Could = Could, Struck = Struck
            };
            return false;
        }

        /// <summary>
        /// 이 결정을 내기 전의 턴 상태를 JSON으로 적는다(설계 FP13의 <c>state</c>). 맞대 보기 도구가 줄마다 시뮬레이터 정책의 턴 상태를
        /// 이 값으로 맞춘다.
        /// </summary>
        internal string StateJson()
        {
            var text = new StringBuilder(160);
            text.Append("{\"done\":");
            TacJson.Numbers(text, Done.OrderBy(id => id));
            text.Append(",\"pending\":[");
            bool first = true;
            foreach (var pair in Pending)
            {
                if (!first) text.Append(',');
                first = false;
                text.Append("{\"uid\":").Append(TacJson.Number(pair.Key)).Append(",\"aim\":");
                TacJson.Aim(text, pair.Value.Aim);
                text.Append('}');
            }
            text.Append("],\"waiting\":[");
            first = true;
            foreach (var pair in Waiting)
            {
                if (!first) text.Append(',');
                first = false;
                text.Append("{\"uid\":").Append(TacJson.Number(pair.Key)).Append(",\"moves\":").Append(TacJson.Number(pair.Value)).Append('}');
            }
            text.Append("],\"asked\":");
            TacJson.Numbers(text, Asked.OrderBy(id => id));
            text.Append(",\"moves\":").Append(TacJson.Number(Moves));
            text.Append(",\"could\":").Append(TacJson.Bool(Could));
            text.Append(",\"struck\":").Append(TacJson.Bool(Struck));
            text.Append(",\"stall\":").Append(TacJson.Number(Stall));
            text.Append('}');
            return text.ToString();
        }
    }

    /// <summary>
    /// 전투 동안 이어지는 것: 대치 깨기의 수와 지난 적 턴의 두 표시(설계 FP7). 적 턴 사이에 이어져야 해서 턴마다 새로 생기는 보관 칸에는
    /// 둘 수 없다. 전투 ID로 찾고, 다른 전투가 오면 앞 전투의 것은 버린다.
    /// 세션은 게임의 메인 스레드에서 돌지만 시험 · 측정 도구가 여러 스레드에서 부를 수 있어 잠근다.
    /// </summary>
    internal static class TacBattles
    {
        private sealed class Memory
        {
            internal long Sequence;
            internal int Stall;
            internal bool Could;
            internal bool Struck;
            internal WeakReference<EnemyDecisionSideCache> Cache;
            // 고르는 층(LLM)의 오류가 이어진 수. 전투 동안 이어진다(설계 2026-12-09 FU3).
            internal int Errors;
        }

        private static readonly object Gate = new object();
        private static readonly Dictionary<long, Memory> Battles = new Dictionary<long, Memory>();

        /// <summary>
        /// 턴 상태가 없는 세션에서 부른다: 새 적 턴의 상태를 만든다(시뮬레이터 <c>act</c>의 턴 바뀜).
        /// 처음 보는 전투이거나 진영 턴 순번이 뒤로 갔으면 새 전투로 보고 대치 수 0에서 시작한다(시뮬레이터의 첫 턴과 같다).
        /// 순번이 앞으로 갔으면 지난 적 턴이 대치였는지 본다: 칠 수 있었는데 아무도 치지 않았으면 +1, 아니면 0.
        /// 순번이 같으면 같은 적 턴이 이어지는 것이다(보관 칸 없이 부른 세션): 대치 수와 두 표시를 그대로 잇는다.
        /// 다만 순번이 같아도 보관 칸이 지난번과 다른 것이면 전투 ID를 다시 쓰는 다른 전투다(시험 · 측정 도구가 그렇게 돈다). 새 전투로 본다.
        /// </summary>
        internal static TacTurn Begin(CombatCommandInput input, EnemyDecisionSideCache sideCache)
        {
            long battle = input.BattleInstanceId;
            long sequence = input.State.Turn.ControllerTurnSequence;
            lock (Gate)
            {
                bool known = Battles.TryGetValue(battle, out var memory);
                bool sameTurn = known && sequence == memory.Sequence;
                if (sameTurn && sideCache != null && memory.Cache != null &&
                    (!memory.Cache.TryGetTarget(out var last) || !ReferenceEquals(last, sideCache)))
                    sameTurn = false;
                if (!known || sequence < memory.Sequence || (sequence == memory.Sequence && !sameTurn))
                {
                    // 새 전투. 다른 전투의 기억은 버린다(설계 FP7).
                    Battles.Clear();
                    memory = new Memory();
                    Battles.Add(battle, memory);
                    // 고르는 층이 기억해 둔 LLM의 답도 전투 동안만 둔다(설계 2026-12-09 FU3). 룰만 쓰는 종류에서는 비어 있다.
                    TacPicker.Forget();
                }
                else if (!sameTurn)
                {
                    memory.Stall = memory.Could && !memory.Struck ? memory.Stall + 1 : 0;
                    memory.Could = false;
                    memory.Struck = false;
                }
                memory.Sequence = sequence;
                if (sideCache != null) memory.Cache = new WeakReference<EnemyDecisionSideCache>(sideCache);
                return new TacTurn(battle, sequence, memory.Stall, memory.Could, memory.Struck);
            }
        }

        /// <summary>턴 상태의 두 표시가 바뀌면 전투별 기억에도 적는다. 다음 적 턴이 대치 수를 고칠 때 읽는다.</summary>
        internal static void Remember(TacTurn turn)
        {
            lock (Gate)
            {
                if (!Battles.TryGetValue(turn.BattleInstanceId, out var memory) || memory.Sequence != turn.Sequence) return;
                memory.Could = turn.Could;
                memory.Struck = turn.Struck;
            }
        }

        /// <summary>
        /// 고르는 층(LLM)의 오류가 이어진 수(설계 2026-12-09 FU3). 전투 동안 이어지고, 읽을 수 있는 답이 오면 0으로 돌아간다.
        /// 턴 상태와 달리 준비가 취소된 세션에서도 되돌리지 않는다(답이 없는 LLM을 같은 판에서 다시 기다리지 않게).
        /// </summary>
        internal static int Errors(TacTurn turn)
        {
            lock (Gate) return Battles.TryGetValue(turn.BattleInstanceId, out var memory) ? memory.Errors : 0;
        }

        /// <summary>요청 하나의 결과를 센다: 읽을 수 있는 답이면 0으로, 오류면 하나 더한다. 고친 뒤의 수를 돌려준다.</summary>
        internal static int Answered(TacTurn turn, bool ok)
        {
            lock (Gate)
            {
                if (!Battles.TryGetValue(turn.BattleInstanceId, out var memory)) return 0;
                memory.Errors = ok ? 0 : memory.Errors + 1;
                return memory.Errors;
            }
        }

        /// <summary>전투별 기억을 모두 버린다(시험 · 측정 도구가 판을 새로 시작할 때). 고르는 층이 기억해 둔 답도 함께 버린다.</summary>
        internal static void Forget()
        {
            lock (Gate) Battles.Clear();
            TacPicker.Forget();
        }
    }
}
