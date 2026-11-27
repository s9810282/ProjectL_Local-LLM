using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Movement;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks
{
    /// <summary>
    /// 결정 하나 동안 토네이도 착지 예보의 작업을 나눠 쓰는 기억이다(토네이도 착지 예보 설계 TL8). 결정 문맥이 하나를 가진다.
    /// 기본 착지 집합(모든 유닛이 선 채 비어 있는 칸)은 결정 입력에서 한 번 만들고, 투영 세계는 바뀐 칸만 보정한다.
    /// 착지 칸에서 이어 평가한 결과와 날림 하나의 합친 결과는 열쇠마다 한 번 만든다.
    /// 진영 캐시가 다시 쓰는 예보의 보관 입력은 유닛 위치가 낡았을 수 있어 기본 집합에 쓰지 않는다.
    /// 착지 결과는 평가가 실제로 읽을 때만 만든다(계획 TP-16): <see cref="ProbeSteps"/>가 평가를 돌려 보고, 빠진 결과를 한 단계에 하나씩 만든다.
    /// 준비 단계 밖에서(돌려 보지 않은 평가가) 새로 계산한 횟수는 <see cref="Unprepared"/>로 센다.
    /// </summary>
    internal sealed class HazardLandingMemo
    {
        private readonly Dictionary<CombatCommandInput, LandingBase> _bases =
            new Dictionary<CombatCommandInput, LandingBase>(ReferenceComparer<CombatCommandInput>.Instance);
        private readonly Dictionary<LandingKey, LandingOutcome> _outcomes = new Dictionary<LandingKey, LandingOutcome>();
        private readonly Dictionary<RelocationKey, LandingOutcome> _relocations = new Dictionary<RelocationKey, LandingOutcome>();
        private LandingBase _decisionBase;
        private HashSet<CellCoord> _arrivalCells;
        private HashSet<CellCoord> _collapseCells;
        private int _preparing;

        /// <param name="decisionInput">이 결정의 입력이다. 투영 세계가 없는 평가의 기본 착지 집합을 여기서 만든다.</param>
        /// <param name="counting">참이면 준비 밖 계산을 <see cref="Unprepared"/>에 센다. 시험·검증용 임시 기억은 세지 않는다.</param>
        internal HazardLandingMemo(CombatCommandInput decisionInput, bool counting = true)
        {
            DecisionInput = decisionInput ?? throw new ArgumentNullException(nameof(decisionInput));
            Counting = counting;
        }

        internal CombatCommandInput DecisionInput { get; }
        internal bool Counting { get; }
        /// <summary>판 전체를 보며 기본 착지 집합을 만든 횟수다(결정마다 한 번이어야 한다).</summary>
        internal int BasePasses { get; private set; }
        /// <summary>착지 칸에서 이어 평가한 결과 수다.</summary>
        internal int Outcomes => _outcomes.Count;
        /// <summary>날림 하나의 합친 결과 수다.</summary>
        internal int Relocations => _relocations.Count;
        /// <summary>준비 단계 밖에서 기본 집합이나 이어 평가를 새로 계산한 횟수다.</summary>
        internal int Unprepared { get; private set; }
        internal bool IsPreparing => _preparing > 0;
        internal bool HasDecisionBase => _decisionBase != null;

        /// <summary>
        /// 착지하면 도착 규칙이 도는 칸(지뢰·보안관 배지·깃발 등)이다. 예보는 이것을 평가하지 않아 현재 체력을 상한으로 본다(설계 TL3).
        /// 이 결정의 입력에서 읽는다: 진영 캐시의 읽기 집합은 이 타일들을 비교하지 않아, 다시 쓴 예보에 두면 낡을 수 있다.
        /// </summary>
        internal HashSet<CellCoord> ArrivalCells
        {
            get
            {
                ReadTiles();
                return _arrivalCells;
            }
        }

        /// <summary>착지하면 명령 끝에 무너져 추락하는 약한 지반 칸이다(치명, 설계 TL3). 이 결정의 입력에서 읽는다.</summary>
        internal HashSet<CellCoord> CollapseCells
        {
            get
            {
                ReadTiles();
                return _collapseCells;
            }
        }

        /// <summary>도착 규칙·붕괴 칸을 판 순서(y, x)로 한 줄에 둔 것이다.</summary>
        internal CellCoord[] TileLandingCells
        {
            get
            {
                ReadTiles();
                return _tileLandingCells;
            }
        }

        private CellCoord[] _tileLandingCells;

        private void ReadTiles()
        {
            if (_arrivalCells != null) return;
            var arrival = new HashSet<CellCoord>();
            var collapse = new HashSet<CellCoord>();
            foreach (var tile in DecisionInput.State.Environment.VisibleTo(Owner.Enemy).Tiles)
            {
                if (!tile.Active) continue;
                if (WeakGroundCalculator.CollapsesOnNextEntry(tile, DecisionInput.EnvironmentBindings)) collapse.Add(tile.Cell);
                else if (tile.IsMine || tile.TriggersArrivalRule) arrival.Add(tile.Cell);
            }
            var all = new List<CellCoord>(collapse);
            all.AddRange(arrival);
            all.Sort((x, y) => x.Y != y.Y ? x.Y.CompareTo(y.Y) : x.X.CompareTo(y.X));
            _tileLandingCells = all.ToArray();
            _collapseCells = collapse;
            _arrivalCells = arrival;
        }

        /// <summary>결정 입력의 기본 착지 집합을 판의 칸마다 한 단계씩 만든다. 이미 있으면 아무것도 하지 않는다.</summary>
        internal IEnumerable<int> PrepareDecisionBaseSteps()
        {
            if (_decisionBase != null) yield break;
            var cells = new List<CellCoord>();
            foreach (var _ in TornadoCalculator.OccupiableCellSteps(DecisionInput, Array.Empty<EntityId>(), cells)) yield return 0;
            if (_decisionBase != null) yield break;
            _decisionBase = LandingBase.Shared(cells);
            _bases.Add(DecisionInput, _decisionBase);
            BasePasses++;
        }

        /// <summary>
        /// 그 세계의 기본 착지 집합이다. 결정 입력이면 공유 집합, 투영 세계면 공유 집합에서 유닛·구조물 점유가 바뀐 칸만 보정한다.
        /// 아직 공유 집합이 없으면 지금 만든다(준비 밖이면 <see cref="Unprepared"/>에 센다).
        /// </summary>
        internal LandingBase BaseOf(CombatCommandInput projectedWorld)
        {
            var world = projectedWorld ?? DecisionInput;
            if (_bases.TryGetValue(world, out var found)) return found;
            if (_decisionBase == null)
            {
                NoteComputed();
                foreach (var _ in PrepareDecisionBaseSteps()) { }
                if (ReferenceEquals(world, DecisionInput)) return _decisionBase;
            }
            var adjusted = _decisionBase.Adjusted(DecisionInput, world);
            _bases.Add(world, adjusted);
            return adjusted;
        }

        internal bool TryGetOutcome(in LandingKey key, out LandingOutcome outcome) => _outcomes.TryGetValue(key, out outcome);

        internal void AddOutcome(in LandingKey key, LandingOutcome outcome) => _outcomes[key] = outcome;

        internal bool TryGetRelocation(in RelocationKey key, out LandingOutcome outcome) => _relocations.TryGetValue(key, out outcome);

        internal void AddRelocation(in RelocationKey key, LandingOutcome outcome) => _relocations[key] = outcome;

        /// <summary>
        /// 결정 동안 한 번만 만들 값이다. 열쇠는 세 객체의 참조다(예: 위협 필드·유닛 사실·기본 집합 → 위협 분포, 계획 TP-3).
        /// </summary>
        internal T Cached<T>(object first, object second, object third, Func<T> create) where T : class
        {
            if (create == null) throw new ArgumentNullException(nameof(create));
            var key = new CacheKey(first, second, third);
            _cached ??= new Dictionary<CacheKey, object>();
            if (_cached.TryGetValue(key, out var found)) return (T)found;
            var value = create();
            _cached.Add(key, value);
            return value;
        }

        private Dictionary<CacheKey, object> _cached;

        private readonly struct CacheKey : IEquatable<CacheKey>
        {
            private readonly object _first, _second, _third;
            internal CacheKey(object first, object second, object third) { _first = first; _second = second; _third = third; }
            public bool Equals(CacheKey other) => ReferenceEquals(_first, other._first) && ReferenceEquals(_second, other._second) &&
                ReferenceEquals(_third, other._third);
            public override bool Equals(object obj) => obj is CacheKey other && Equals(other);
            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = _first == null ? 0 : RuntimeHelpers.GetHashCode(_first);
                    hash = hash * 31 + (_second == null ? 0 : RuntimeHelpers.GetHashCode(_second));
                    return hash * 31 + (_third == null ? 0 : RuntimeHelpers.GetHashCode(_third));
                }
            }
        }

        internal void BeginPreparation() => _preparing++;

        internal void EndPreparation()
        {
            if (_preparing == 0) throw new InvalidOperationException("준비 단계가 시작되지 않았습니다.");
            _preparing--;
        }

        /// <summary>읽는 쪽이 기억에 없는 값을 새로 계산할 때 부른다.</summary>
        internal void NoteComputed()
        {
            if (Counting && _preparing == 0) Unprepared++;
        }

        private int _probing;
        private IReadOnlyList<Action> _misses;

        /// <summary>지금 평가를 돌려 보는 중이다. 빠진 착지 결과는 계산하지 않고 <see cref="Miss(IReadOnlyList{Action})"/>로 알린다.</summary>
        internal bool IsProbing => _probing > 0;

        /// <summary>
        /// 평가 하나를 기억에 있는 착지 결과만으로 돌려 본다(계획 TP-16). 빠진 결과를 만나면 그 실행은 버리고, 알린 빠진 결과들을 한 단계에 하나씩 만든 뒤
        /// 다시 돌린다. 날림 하나는 읽을 결과 중 빠진 것을 한꺼번에 알린다(다시 돌리는 횟수를 줄인다). 결과를 만들다 다른 빠진 결과를 만나면 그것을 먼저 만든다.
        /// 빠진 것 없이 끝까지 돈 실행이 평가 결과다(단계 없이 끝날 수 있다). 기억이 없으면 바로 한 번 돌린다.
        /// <paramref name="evaluate"/>는 같은 입력에 같은 값을 내고, 결과를 지역 변수에만 남겨야 한다: 버린 실행은 흔적을 남기지 않아야 한다.
        /// </summary>
        internal static IEnumerable<int> ProbeSteps(HazardLandingMemo landings, Action evaluate)
        {
            if (evaluate == null) throw new ArgumentNullException(nameof(evaluate));
            if (landings == null)
            {
                evaluate();
                yield break;
            }
            List<Action> waiting = null;
            while (true)
            {
                IReadOnlyList<Action> misses;
                if (waiting == null || waiting.Count == 0)
                {
                    if (landings.TryProbe(evaluate, out misses)) yield break;
                }
                else if (landings.TryCompute(waiting[waiting.Count - 1], out misses))
                {
                    waiting.RemoveAt(waiting.Count - 1);
                    yield return 0;
                    continue;
                }
                waiting ??= new List<Action>();
                // 이어 평가는 뒤 사실로만 나아가 같은 결과를 계속 기다리지 않는다. 끝없이 쌓이면 규칙이 바뀐 것이다.
                if (waiting.Count + misses.Count > 4096) throw new InvalidOperationException("착지 결과가 서로를 기다립니다.");
                // 알린 순서대로 만든다(목록 끝에서 꺼낸다).
                for (int i = misses.Count - 1; i >= 0; i--) waiting.Add(misses[i]);
                yield return 0;
            }
        }

        /// <summary>돌려 보는 중에 빠진 착지 결과를 만나면 부른다: 그 결과를 만드는 일을 남기고 지금 실행을 멈춘다.</summary>
        internal void Miss(Action compute) => Miss(new[] { compute ?? throw new ArgumentNullException(nameof(compute)) });

        /// <summary>돌려 보는 중에 빠진 착지 결과들을 한꺼번에 알리고 지금 실행을 멈춘다(날림 하나가 읽을 결과).</summary>
        internal void Miss(IReadOnlyList<Action> computes)
        {
            if (!IsProbing) throw new InvalidOperationException("돌려 보는 중이 아닙니다.");
            if (computes == null) throw new ArgumentNullException(nameof(computes));
            if (computes.Count == 0) throw new ArgumentException("알릴 결과가 없습니다.", nameof(computes));
            _misses = computes;
            throw ProbeMiss.Instance;
        }

        private bool TryProbe(Action run, out IReadOnlyList<Action> misses)
        {
            _probing++;
            try
            {
                run();
                misses = null;
                return true;
            }
            catch (ProbeMiss)
            {
                misses = _misses;
                return false;
            }
            finally
            {
                _misses = null;
                _probing--;
            }
        }

        // 빠진 결과 하나를 만든다. 준비 단계로 세고, 그 안에서 또 빠진 결과를 만나면 그것을 알린다.
        private bool TryCompute(Action compute, out IReadOnlyList<Action> misses)
        {
            BeginPreparation();
            try
            {
                return TryProbe(compute, out misses);
            }
            finally
            {
                EndPreparation();
            }
        }

        // 돌려 보던 실행을 멈추는 데만 쓴다. ProbeSteps 밖으로 나가지 않는다.
        private sealed class ProbeMiss : Exception
        {
            internal static readonly ProbeMiss Instance = new ProbeMiss();
        }

        private sealed class ReferenceComparer<T> : IEqualityComparer<T> where T : class
        {
            internal static readonly ReferenceComparer<T> Instance = new ReferenceComparer<T>();
            public bool Equals(T x, T y) => ReferenceEquals(x, y);
            public int GetHashCode(T value) => RuntimeHelpers.GetHashCode(value);
        }
    }

    /// <summary>
    /// 한 세계에서 모든 유닛이 선 채 설 수 있는 칸이다(토네이도 착지 예보 설계 TL8의 B).
    /// 날린 유닛 u가 e에 서 있었으면 착지 칸은 B − {e} ∪ {u의 원래 칸}이다(원래 칸은 u를 빼고 설 수 있을 때만).
    /// </summary>
    internal sealed class LandingBase
    {
        private static readonly HashSet<CellCoord> None = new HashSet<CellCoord>();
        private readonly HashSet<CellCoord> _shared;
        private readonly List<CellCoord> _order;
        private readonly HashSet<CellCoord> _added;
        private readonly HashSet<CellCoord> _removed;

        private LandingBase(HashSet<CellCoord> shared, List<CellCoord> order, HashSet<CellCoord> added, HashSet<CellCoord> removed, int count)
        {
            _shared = shared;
            _order = order;
            _added = added;
            _removed = removed;
            Count = count;
        }

        internal int Count { get; }

        internal bool Contains(CellCoord cell) => _added.Contains(cell) || _shared.Contains(cell) && !_removed.Contains(cell);

        /// <summary>집합의 칸이다: 공유 칸은 판 순서, 보정으로 더해진 칸은 그 뒤.</summary>
        internal IEnumerable<CellCoord> Cells()
        {
            foreach (var cell in _order)
                if (!_removed.Contains(cell)) yield return cell;
            foreach (var cell in _added) yield return cell;
        }

        /// <summary>판 순서(y, x)로 첫 칸부터, 조건을 만족하는 첫 칸을 찾는다. 보정으로 더해진 칸은 마지막에 본다.</summary>
        internal bool TryFindFirst(Func<CellCoord, bool> accept, out CellCoord cell)
        {
            foreach (var candidate in _order)
                if (!_removed.Contains(candidate) && accept(candidate)) { cell = candidate; return true; }
            CellCoord? best = null;
            foreach (var candidate in _added)
                if (accept(candidate) && (!best.HasValue || candidate.Y < best.Value.Y || candidate.Y == best.Value.Y && candidate.X < best.Value.X))
                    best = candidate;
            cell = best ?? default;
            return best.HasValue;
        }

        internal static LandingBase Shared(List<CellCoord> cells) =>
            new LandingBase(new HashSet<CellCoord>(cells), cells, None, None, cells.Count);

        /// <summary>
        /// 투영 세계의 기본 집합이다. 유닛·구조물 점유가 비워진 칸은 그 세계에서 설 수 있을 때 더하고, 새로 차지된 칸은 뺀다.
        /// 투영 중 바뀐 지형(부서진 벽 등)은 보지 않는다(설계 TL2의 근사).
        /// </summary>
        internal LandingBase Adjusted(CombatCommandInput decision, CombatCommandInput world)
        {
            var before = Occupied(decision);
            var after = Occupied(world);
            HashSet<CellCoord> added = null, removed = null;
            foreach (var cell in before)
                if (!after.Contains(cell) && !_shared.Contains(cell) &&
                    MovementRouteValidator.CanOccupy(world, cell, Array.Empty<EntityId>()))
                    (added ??= new HashSet<CellCoord>()).Add(cell);
            foreach (var cell in after)
                if (!before.Contains(cell) && _shared.Contains(cell)) (removed ??= new HashSet<CellCoord>()).Add(cell);
            if (added == null && removed == null) return this;
            return new LandingBase(_shared, _order, added ?? None, removed ?? None,
                _shared.Count - (removed?.Count ?? 0) + (added?.Count ?? 0));
        }

        private static HashSet<CellCoord> Occupied(CombatCommandInput input)
        {
            var cells = new HashSet<CellCoord>();
            foreach (var unit in input.Characters)
                if (!unit.Health.IsDead && unit.Area == CharacterRuntimeArea.Field)
                    foreach (var cell in unit.OccupiedCells) cells.Add(cell);
            foreach (var structure in input.State.Structures)
                if (!structure.Health.IsDead)
                    foreach (var cell in structure.OccupiedCells) cells.Add(cell);
            return cells;
        }
    }

    /// <summary>
    /// 착지 칸에서 이어 평가한 결과의 열쇠다. 같은 예보·유닛 사실·세계·시작 위치·칸·승패 경계면 결과가 같다.
    /// 다른 유닛 배치 미투영(<see cref="WorldUnresolved"/>)은 모래지옥 출구 경쟁과 그 뒤 날림에만 쓰여, 둘 다 없으면 거짓으로 맞춘다.
    /// </summary>
    internal readonly struct LandingKey : IEquatable<LandingKey>
    {
        internal readonly StageHazardForecast Forecast;
        internal readonly CharacterCombatFacts Unit;
        internal readonly CombatCommandInput World;
        internal readonly int StartAfter;
        internal readonly CellCoord Cell;
        internal readonly long Cutoff;
        internal readonly long PossibleCutoff;
        internal readonly bool WorldUnresolved;

        internal LandingKey(StageHazardForecast forecast, CharacterCombatFacts unit, CombatCommandInput world, int startAfter,
            CellCoord cell, long cutoff, long possibleCutoff, bool worldUnresolved)
        {
            Forecast = forecast;
            Unit = unit;
            World = world;
            StartAfter = startAfter;
            Cell = cell;
            Cutoff = cutoff;
            PossibleCutoff = possibleCutoff;
            WorldUnresolved = worldUnresolved;
        }

        public bool Equals(LandingKey other) => ReferenceEquals(Forecast, other.Forecast) && ReferenceEquals(Unit, other.Unit) &&
            ReferenceEquals(World, other.World) && StartAfter == other.StartAfter && Cell == other.Cell &&
            Cutoff == other.Cutoff && PossibleCutoff == other.PossibleCutoff && WorldUnresolved == other.WorldUnresolved;

        public override bool Equals(object obj) => obj is LandingKey other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = RuntimeHelpers.GetHashCode(Forecast);
                hash = hash * 31 + RuntimeHelpers.GetHashCode(Unit);
                hash = hash * 31 + (World == null ? 0 : RuntimeHelpers.GetHashCode(World));
                hash = hash * 31 + StartAfter;
                hash = hash * 31 + Cell.GetHashCode();
                hash = hash * 31 + Cutoff.GetHashCode();
                hash = hash * 31 + PossibleCutoff.GetHashCode();
                return hash * 31 + (WorldUnresolved ? 1 : 0);
            }
        }
    }

    /// <summary>
    /// 날림 하나를 합친 결과의 열쇠다. 날림 전에 손실·분기가 없을 때만 쓰며, 그때 결과는 평가 인자만으로 정해진다.
    /// <see cref="LandingKey.Cell"/>은 날릴 때 서 있던 칸(종점 또는 진입 칸)이다.
    /// </summary>
    internal readonly struct RelocationKey : IEquatable<RelocationKey>
    {
        internal readonly LandingKey Base;
        internal readonly CombatAssessmentGap EntryGaps;
        internal readonly int Entry;
        internal readonly bool UnitMovedByAction;
        internal readonly bool CaptureOccupants;

        internal RelocationKey(in LandingKey key, CombatAssessmentGap entryGaps, int entry, bool unitMovedByAction, bool captureOccupants)
        {
            Base = key;
            EntryGaps = entryGaps;
            Entry = entry;
            UnitMovedByAction = unitMovedByAction;
            CaptureOccupants = captureOccupants;
        }

        public bool Equals(RelocationKey other) => Base.Equals(other.Base) && EntryGaps == other.EntryGaps && Entry == other.Entry &&
            UnitMovedByAction == other.UnitMovedByAction && CaptureOccupants == other.CaptureOccupants;

        public override bool Equals(object obj) => obj is RelocationKey other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = Base.GetHashCode();
                hash = hash * 31 + (int)EntryGaps;
                hash = hash * 31 + Entry;
                return hash * 4 + (UnitMovedByAction ? 2 : 0) + (CaptureOccupants ? 1 : 0);
            }
        }
    }

    /// <summary>
    /// 첫 배치의 착지 묶음이다(토네이도 착지 예보 설계 TL6): 같은 유닛 사실이 칸마다 같은 무게로 서는 칸 집합.
    /// 칸 = 기본 집합 − 서 있던 칸 − <see cref="Excluded"/> ∪ 원래 칸(비어 있을 때). 칸마다 무게는 <see cref="Numerator"/>/<see cref="Denominator"/>다.
    /// 위험 칸(손실·사망·모래지옥 출구)은 따로 둔 명시 배치이고 여기서 뺀다. 칸마다 배치 객체를 만들지 않는다.
    /// </summary>
    internal sealed class LandingGroup
    {
        internal LandingGroup(CharacterCombatFacts unit, LandingBase landingBase, CellCoord standing, CellCoord? origin,
            CellCoord[] excluded, int count, BigInteger numerator, BigInteger denominator, HazardLandingMemo memo)
        {
            Unit = unit ?? throw new ArgumentNullException(nameof(unit));
            Base = landingBase ?? throw new ArgumentNullException(nameof(landingBase));
            Standing = standing;
            Origin = origin;
            Excluded = excluded ?? throw new ArgumentNullException(nameof(excluded));
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (numerator.Sign < 0 || denominator.Sign <= 0) throw new ArgumentOutOfRangeException(nameof(denominator));
            Count = count;
            Numerator = numerator;
            Denominator = denominator;
            Memo = memo ?? throw new ArgumentNullException(nameof(memo));
        }

        /// <summary>착지 칸에 선 유닛의 사실이다. 위치(<see cref="CharacterCombatFacts.Anchor"/>)는 원래 칸 그대로이고, 칸은 <see cref="Cells"/>가 준다.</summary>
        internal CharacterCombatFacts Unit { get; }
        internal LandingBase Base { get; }
        internal CellCoord Standing { get; }
        internal CellCoord? Origin { get; }
        /// <summary>명시 배치로 따로 센 칸이다(판 순서로 정렬).</summary>
        internal CellCoord[] Excluded { get; }
        internal int Count { get; }
        internal BigInteger Numerator { get; }
        internal BigInteger Denominator { get; }
        /// <summary>이 결정의 착지 기억이다. 위협 분포처럼 칸마다 같은 계산을 결정 동안 한 번만 하려고 들고 간다(계획 TP-3).</summary>
        internal HazardLandingMemo Memo { get; }

        internal bool IsExcluded(CellCoord cell) => cell == Standing || Array.BinarySearch(Excluded, cell, CellRowMajor.Instance) >= 0;

        internal IEnumerable<CellCoord> Cells()
        {
            foreach (var cell in Base.Cells())
                if (!IsExcluded(cell)) yield return cell;
            if (Origin is CellCoord origin && !Base.Contains(origin) && !IsExcluded(origin)) yield return origin;
        }

        internal LandingGroup Scaled(BigInteger numerator, BigInteger denominator) =>
            new LandingGroup(Unit, Base, Standing, Origin, Excluded, Count, Numerator * numerator, Denominator * denominator, Memo);
    }

    /// <summary>칸의 판 순서(y, 그다음 x)다.</summary>
    internal sealed class CellRowMajor : IComparer<CellCoord>
    {
        internal static readonly CellRowMajor Instance = new CellRowMajor();
        public int Compare(CellCoord x, CellCoord y) => x.Y != y.Y ? x.Y.CompareTo(y.Y) : x.X.CompareTo(y.X);
    }

    /// <summary>착지 칸 하나(또는 날림 하나)에서 이어 평가한 노출과 승패 경계다.</summary>
    internal sealed class LandingOutcome
    {
        internal HazardExposure Exposure { get; }
        internal long DeathEnd { get; }
        internal long PossibleDeathEnd { get; }

        internal LandingOutcome(HazardExposure exposure, long deathEnd, long possibleDeathEnd)
        {
            Exposure = exposure;
            DeathEnd = deathEnd;
            PossibleDeathEnd = possibleDeathEnd;
        }
    }
}
