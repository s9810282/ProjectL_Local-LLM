using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.CombatEffects.Rules;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Movement;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Traits.Rules;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks
{
    internal readonly struct HazardCellFact
    {
        public StageGimmickId Id { get; }
        public StageGimmickKey Key { get; }
        public long BoundaryCount { get; }
        public CellCoord? Cell { get; }
        public CombatAssessmentGap Gaps { get; }
        public int Site { get; }
        public IHazardImpact Impact { get; }
        public HazardDesignation Designation { get; }

        internal HazardCellFact(StageGimmickId id, StageGimmickKey key, long boundaryCount, CellCoord? cell,
            CombatAssessmentGap gaps = CombatAssessmentGap.None, int site = 0, IHazardImpact impact = null,
            HazardDesignation designation = null)
        {
            if (site < 0) throw new ArgumentOutOfRangeException(nameof(site));
            Id = id;
            Key = key;
            BoundaryCount = boundaryCount;
            Cell = cell;
            Gaps = gaps;
            Site = site;
            Impact = impact;
            Designation = designation;
        }
    }

    /// <summary>
    /// 점수용 체력 손실이다: 분수 그대로 들고 ‰로 바꿀 때 한 번 내린다(토네이도 착지 예보 설계 TL4).
    /// 착지 분포가 없으면 분모 1이고 <see cref="HazardExposure.PossibleHpLoss"/>와 같다.
    /// </summary>
    internal readonly struct HazardLoss : IEquatable<HazardLoss>
    {
        // 기본값이 0/1이 되도록 분모에서 1을 뺀 값을 둔다(default(HazardExposure)도 손실 0으로 읽힌다).
        private readonly long _denominatorMinusOne;
        public long Numerator { get; }
        public long Denominator => _denominatorMinusOne + 1;

        internal HazardLoss(long numerator, long denominator)
        {
            if (denominator <= 0) throw new ArgumentOutOfRangeException(nameof(denominator));
            if (numerator < 0) throw new ArgumentOutOfRangeException(nameof(numerator));
            long divisor = Gcd(numerator, denominator);
            Numerator = numerator / divisor;
            _denominatorMinusOne = denominator / divisor - 1;
        }

        internal static HazardLoss Of(int loss) => new HazardLoss(loss, 1);

        /// <summary>정수 부분이다(내림).</summary>
        internal int Floor => checked((int)(Numerator / Denominator));

        internal HazardLoss Plus(HazardLoss other)
        {
            long divisor = Gcd(Denominator, other.Denominator);
            long denominator = checked(Denominator / divisor * other.Denominator);
            return new HazardLoss(checked(Numerator * (denominator / Denominator) + other.Numerator * (denominator / other.Denominator)),
                denominator);
        }

        internal HazardLoss DividedBy(long count) => new HazardLoss(Numerator, checked(Denominator * count));

        internal HazardLoss Times(long count) => new HazardLoss(checked(Numerator * count), Denominator);

        internal HazardLoss AtMost(int cap) => CompareTo(Of(cap)) > 0 ? Of(cap) : this;

        internal int CompareTo(HazardLoss other) =>
            checked(Numerator * other.Denominator).CompareTo(checked(other.Numerator * Denominator));

        internal static HazardLoss Max(HazardLoss left, HazardLoss right) => left.CompareTo(right) >= 0 ? left : right;

        public bool Equals(HazardLoss other) => Numerator == other.Numerator && Denominator == other.Denominator;
        public override bool Equals(object obj) => obj is HazardLoss other && Equals(other);
        public override int GetHashCode() => unchecked((int)(Numerator * 397) ^ (int)Denominator);
        public override string ToString() => Denominator == 1 ? Numerator.ToString() : $"{Numerator}/{Denominator}";

        private static long Gcd(long a, long b)
        {
            while (b != 0) (a, b) = (b, a % b);
            return a == 0 ? 1 : a;
        }
    }

    internal readonly struct HazardExposure
    {
        public int KnownHpLoss { get; }
        public int PossibleHpLoss { get; }
        /// <summary>점수용 손실이다. 날림 전 갈래는 최악, 날림 뒤는 착지 칸 기대값이다(설계 TL4). 날림이 없으면 <see cref="PossibleHpLoss"/>와 같다.</summary>
        public HazardLoss ScoredHpLoss { get; }
        public int BindEndCount { get; }
        public int PossibleBindEndCount { get; }
        public bool AdditionalBindAtNextOpportunity { get; }
        public FirstPlacementForecast FirstPlacement { get; }
        /// <summary>모래지옥 밖의 자폭 보유자 주변에서 턴 종료 지형이 바꾼 수신자 배치다.</summary>
        internal FirstPlacementForecast BlastOccupancy { get; }
        public bool SurvivesLethalLoss { get; }
        /// <summary>공개된 충돌 결과가 하나일 때의 체력·특성·상태다. 이동 위치는 별도 착지 예보가 소유한다.</summary>
        public CharacterCombatFacts Survivor { get; }
        public bool NextStrikeUnavailable { get; }
        internal bool AllowsNextStrikeEstimate => !NextStrikeUnavailable && !FirstPlacement.AffectsPosition;
        public CombatAssessmentGap Gaps { get; }
        public IReadOnlyList<HazardCellFact> Evidence { get; }
        internal HazardExposure(int known, int possible, int bind, int possibleBind, CombatAssessmentGap gaps,
            IReadOnlyList<HazardCellFact> evidence, bool additionalBindAtNextOpportunity = false,
            FirstPlacementForecast firstPlacement = default, bool survivesLethalLoss = false,
            CharacterCombatFacts survivor = null, bool nextStrikeUnavailable = false, FirstPlacementForecast blastOccupancy = default,
            HazardLoss? scored = null)
        {
            KnownHpLoss = known; PossibleHpLoss = possible; BindEndCount = bind; PossibleBindEndCount = possibleBind;
            ScoredHpLoss = scored ?? HazardLoss.Of(possible);
            Gaps = gaps; Evidence = evidence;
            AdditionalBindAtNextOpportunity = additionalBindAtNextOpportunity;
            FirstPlacement = firstPlacement;
            BlastOccupancy = blastOccupancy;
            SurvivesLethalLoss = survivesLethalLoss;
            Survivor = survivor;
            NextStrikeUnavailable = nextStrikeUnavailable;
        }
    }

    internal sealed partial class StageHazardForecast
    {
        internal const CombatAssessmentGap TornadoThrowGaps = CombatAssessmentGap.UnknownPosition | CombatAssessmentGap.RandomOutcome;
        private readonly CombatCommandInput _input;
        private readonly CombatCommandInput _visibleTerrain;
        private readonly int _nextSideFact;
        private readonly Dictionary<CellCoord, List<int>> _cells;
        private readonly Dictionary<CellCoord, int> _entries;
        private readonly List<int> _unknown;
        private readonly List<int> _damageGroups;
        private readonly Dictionary<(StageGimmickId Id, long Boundary), int> _groupEnds;
        private readonly HazardDesignation _designation;
        private readonly long? _designationUnknownAt;
        private readonly CharacterCombatFacts _main;
        private readonly CharacterCombatFacts _objectiveTarget;
        private readonly BattleObjectiveKind _objectiveKind;
        private readonly long _firstBoundary;
        private readonly int _width;
        private readonly int _height;
        internal IReadOnlyList<HazardCellFact> Facts { get; }
        internal long LastBoundaryCount { get; }

        internal CharacterCombatFacts ProjectedTerrainOccupant(CombatCommandInput projectedWorld, EntityId id) =>
            _visibleTerrain == null || projectedWorld == null ? null : projectedWorld.Characters.FirstOrDefault(c => c.EntityId == id);

        private StageHazardForecast(CombatCommandInput input, long lastBoundary, List<HazardCellFact> facts,
            Dictionary<CellCoord, List<int>> cells, Dictionary<CellCoord, int> entries, List<int> unknown, List<int> damageGroups,
            Dictionary<(StageGimmickId Id, long Boundary), int> groupEnds,
            CharacterCombatFacts main, CharacterCombatFacts objectiveTarget,
            HazardDesignation designation, long? designationUnknownAt)
        {
            _input = input;
            _firstBoundary = checked(input.State.Turn.CompletedControllerTurnCount + 1);
            _width = input.State.BoardWidth;
            _height = input.State.BoardHeight;
            LastBoundaryCount = lastBoundary;
            Facts = facts.AsReadOnly();
            _visibleTerrain = TurnEndTerrainForecast.Observe(input);
            int nextSide = facts.FindIndex(f => f.BoundaryCount > _firstBoundary);
            _nextSideFact = nextSide < 0 ? facts.Count : nextSide;
            _cells = cells;
            _entries = entries;
            _unknown = unknown;
            _damageGroups = damageGroups;
            _groupEnds = groupEnds;
            _designation = designation;
            _designationUnknownAt = designationUnknownAt;
            _main = main;
            _objectiveTarget = objectiveTarget;
            _objectiveKind = input.State.Objective.Kind;
            IndexRelocations();
        }

        /// <summary>현재 영향이 있는 칸에 실제 진입했을 때 그 유닛의 예보 공백을 조회한다.</summary>
        internal CombatAssessmentGap EntryGaps(CharacterCombatFacts actor, CellCoord reachedCell) =>
            TryGetEntry(actor, reachedCell, out int index) && Facts[index].Impact
                .Evaluate(new HazardImpactContext(_input, EndedSideAt(Facts[index].BoundaryCount)), actor).Applies
                ? Facts[index].Gaps : CombatAssessmentGap.None;

        internal bool? CanDesignateAt(CellCoord attacker, CellCoord primary, long boundaryCount)
        {
            if (boundaryCount < _firstBoundary - 1 || boundaryCount > LastBoundaryCount)
                throw new ArgumentOutOfRangeException(nameof(boundaryCount));
            if (_designationUnknownAt.HasValue && boundaryCount >= _designationUnknownAt.Value) return null;
            return _designation == null || _designation.CanDesignate(attacker, primary);
        }

        private bool TryGetEntry(CharacterCombatFacts actor, CellCoord reachedCell, out int index)
        {
            index = default;
            if (_entries.Count == 0 || actor.Health.IsDead || actor.Area != CharacterRuntimeArea.Field) return false;
            if (!actor.Anchor.HasValue) throw new InvalidOperationException("필드 개체의 위치가 없습니다.");
            var offset = reachedCell - actor.Anchor.Value;
            foreach (var occupied in actor.OccupiedCells)
                if (_entries.TryGetValue(occupied + offset, out index)) return true;
            return false;
        }

        /// <summary>경로 진입과 종료 경계의 점유를 순서대로 평가한다. 경로 없는 후보는 누적 진입 위험을 넘길 수 있다.</summary>
        /// <param name="worldUnresolved">
        /// 행동 뒤 다른 유닛의 배치·체력이 투영되지 않았다(추정 평가 행동). 행위자 자신은 이 값과 상관없이 <paramref name="endpoint"/>에 서고,
        /// 진짜 위치 변화(도착 효과·토네이도 진입 등)는 <paramref name="entryGaps"/>의 위치 모름으로만 받는다(적 AI 행동 배치 불확실 설계 AU2).
        /// 이 값은 승패 대상(메인·목표)의 배치와 모래지옥 출구 경쟁에만 쓴다(AU3·AU4).
        /// </param>
        /// <param name="landings">
        /// 결정 하나의 토네이도 착지 기억(설계 TL8). 비우면 이 호출 안에서만 쓰는 기억을 만들고, 준비 밖 계산으로 세지 않는다(시험).
        /// </param>
        internal HazardExposure Evaluate(CharacterCombatFacts actor, IReadOnlyList<CellCoord> path, CellCoord endpoint,
            CombatAssessmentGap entryGaps = CombatAssessmentGap.None, CombatCommandInput projectedWorld = null, bool worldUnresolved = false,
            bool captureOccupants = false, HazardLandingMemo landings = null)
        {
            if (actor == null) throw new ArgumentNullException(nameof(actor));
            if (path == null) throw new ArgumentNullException(nameof(path));
            if (endpoint.X < 0 || endpoint.Y < 0 || endpoint.X >= _width || endpoint.Y >= _height)
                throw new ArgumentOutOfRangeException(nameof(endpoint));
            if (landings == null && HasRelocation) landings = new HazardLandingMemo(_input, counting: false);
            var terrain = projectedWorld == null || _visibleTerrain == null ? _visibleTerrain : TurnEndTerrainForecast.Observe(projectedWorld);
            CombatCommandInput candidateTerrain = null;
            CombatCommandInput QuicksandWorld() => candidateTerrain ??= TurnEndTerrainForecast.PlaceCandidate(terrain, actor, endpoint);
            // 같은 기믹의 모든 직접 피해가 끝난 뒤 승패를 확인한다. 다른 칸의 메인·목표 사망도 같은 경계를 쓴다.
            TerminalCutoffs(actor, projectedWorld, terrain, QuicksandWorld, worldUnresolved, landings, out long cutoff, out long possibleCutoff);
            int? entry = null;
            CellCoord? entryThrow = null;
            for (int i = path.Count > 0 && path[0] == actor.Anchor ? 1 : 0; i < path.Count; i++)
            {
                if (!TryGetEntry(actor, path[i], out int index)) continue;
                var outcome = Facts[index].Impact.Evaluate(new HazardImpactContext(_input, EndedSideAt(Facts[index].BoundaryCount)), actor);
                if (outcome.Applies)
                {
                    // 진입 날림은 그 칸에서 착지 분포로 평가한다(설계 TL2·TL3). 이미 위치를 모르는 평가와 여러 칸 유닛은 지금 규칙(위치 모름)이다.
                    if (outcome.Relocates && actor.OccupiedCells.Count == 1 && (entryGaps & CombatAssessmentGap.UnknownPosition) == 0)
                        entryThrow = path[i];
                    else entryGaps |= Facts[index].Gaps;
                    entry = index;
                }
                break;
            }
            return EvaluateFixed(actor, endpoint, cutoff, possibleCutoff, entryGaps, entry, terrain, QuicksandWorld,
                unitMovedByAction: false, worldUnresolved, out _, out _, captureOccupants, landings, projectedWorld, entryThrow: entryThrow);
        }

        // 다른 칸의 메인·목표가 이 평가 안에서 죽어 전투가 끝나는 가장 이른 순서(확정·가능)다. 행동하는 유닛 자신이면 보지 않는다.
        private void TerminalCutoffs(CharacterCombatFacts actor, CombatCommandInput projectedWorld, CombatCommandInput terrain,
            Func<CombatCommandInput> quicksandWorld, bool worldUnresolved, HazardLandingMemo landings, out long cutoff, out long possibleCutoff)
        {
            long certain = long.MaxValue, possible = long.MaxValue;
            Consider(Current(_main), true);
            Consider(Current(_objectiveTarget), false);
            cutoff = certain;
            possibleCutoff = possible;

            CharacterCombatFacts Current(CharacterCombatFacts original) =>
                original == null || projectedWorld == null ? original :
                    projectedWorld.Characters.FirstOrDefault(unit => unit.EntityId == original.EntityId);

            void Consider(CharacterCombatFacts unit, bool isMain)
            {
                if (unit == null || unit.EntityId == actor.EntityId ||
                    !BattleOutcomeCalculator.Resolve(isMain, !isMain, _objectiveKind).IsStageEnded) return;
                long end = long.MinValue, possibleEnd = long.MinValue;
                // 추정 행동은 승패 대상을 밀었을 수 있다(넉백·당기기). 투영이 없으면 그 유닛의 배치를 모른다(AU3).
                if (!unit.Health.IsDead)
                    EvaluateFixed(unit, unit.Anchor ?? CellCoord.Zero, long.MaxValue, long.MaxValue, CombatAssessmentGap.None,
                        null, terrain, quicksandWorld, unitMovedByAction: worldUnresolved, worldUnresolved, out end, out possibleEnd,
                        landings: landings, landingWorld: projectedWorld);
                certain = Math.Min(certain, end);
                possible = Math.Min(possible, possibleEnd);
            }
        }

        // 상위 32비트는 기믹 사실의 순번이다. 두 경계 사이의 하위 32비트에 분기공을 개체 ID 순으로 넣고 모래지옥을 마지막에 둔다.
        private static long GimmickOrder(int index) => (long)index << 32;

        // 피해 전후의 실제 체력과 점수용 누적 손실은 재구성 때부터 서로 달라진다.
        private readonly struct ImpactBranch
        {
            internal readonly CharacterCombatFacts Unit;
            internal readonly int Loss;
            internal readonly int Bind;

            internal ImpactBranch(CharacterCombatFacts unit, int loss = 0, int bind = 0)
            {
                Unit = unit;
                Loss = loss;
                Bind = bind;
            }

            internal ImpactBranch Hit(int amount, bool permitsReconstruction, ActionRestrictionStatus bind, int lossCap)
            {
                if (Unit.Health.IsDead) return this;
                int paid = Math.Min(Unit.Health.CurrentHealth, amount);
                var after = Unit;
                if (paid == Unit.Health.CurrentHealth && permitsReconstruction && ReconstructionTraitRule.CanTrigger(Unit))
                    after = ReconstructionTraitRule.Trigger(Unit);
                else if (paid > 0)
                    after = CombatCommandCalculator.Hurt(Unit, paid);
                if (!after.Health.IsDead && bind != null)
                    after = after.WithStatusEffects(AppliedStatusRules.Apply(after.StatusEffects, bind));
                return new ImpactBranch(after, Loss + Math.Min(lossCap - Loss, paid),
                    after.Health.IsDead ? 0 : Math.Max(Bind, bind?.RemainingAffectedSideTurnEnds ?? 0));
            }
        }

        private static bool LockedAtNextStart(CharacterCombatFacts unit) =>
            ReconstructionTraitRule.Current(unit)?.RemainingOwnTurnStarts > 1;

        /// <param name="unitMovedByAction">평가하는 유닛 자신의 착지 칸이 이번 행동 때문에 <paramref name="endpoint"/>와 다를 수 있다.</param>
        /// <param name="worldUnresolved">이번 행동 뒤 다른 유닛의 배치·체력이 투영되지 않았다.</param>
        /// <param name="landings">토네이도 착지 기억이다. 날림을 만났는데 비어 있으면 이 호출 안에서만 쓰는 기억을 만든다.</param>
        /// <param name="landingWorld">착지 칸을 정할 투영 세계다. 비우면 결정 입력이다.</param>
        /// <param name="startAfter">이 순번까지의 사실은 이미 지나갔다(날림 뒤 착지 칸에서 이어 평가할 때, 설계 TL3). -1이면 처음부터다.</param>
        /// <param name="entryThrow">경로 진입 날림을 만난 칸이다(<paramref name="entry"/>의 사실). 있으면 그 칸에서 착지 분포로 평가한다.</param>
        private HazardExposure EvaluateFixed(CharacterCombatFacts actor, CellCoord endpoint, long cutoff, long possibleCutoff,
            CombatAssessmentGap entryGaps, int? entry, CombatCommandInput terrainWorld, Func<CombatCommandInput> quicksandWorld,
            bool unitMovedByAction, bool worldUnresolved, out long deathEnd, out long possibleDeathEnd, bool captureOccupants = false,
            HazardLandingMemo landings = null, CombatCommandInput landingWorld = null, int startAfter = -1, CellCoord? entryThrow = null)
        {
            long death = long.MaxValue;
            long possibleDeath = long.MaxValue;
            deathEnd = death;
            possibleDeathEnd = possibleDeath;
            var evidence = new List<HazardCellFact>();
            if (actor.Health.IsDead || actor.Area != CharacterRuntimeArea.Field)
                return new HazardExposure(0, 0, 0, 0, CombatAssessmentGap.None, evidence.AsReadOnly(), nextStrikeUnavailable: true);
            if (!actor.Anchor.HasValue) throw new InvalidOperationException("필드 개체의 위치가 없습니다.");
            if (entry.HasValue && GimmickOrder(entry.Value) <= cutoff) evidence.Add(Facts[entry.Value]);
            var entryGapsIn = entryGaps;
            // 날림 전에 손실·분기가 없으면 합친 결과는 이 인자들만으로 정해진다: 같은 열쇠는 결정 동안 한 번만 합친다.
            RelocationKey RelocationKeyAt(CellCoord standing) => new RelocationKey(
                new LandingKey(this, actor, landingWorld, startAfter, standing, cutoff, possibleCutoff, worldUnresolved),
                entryGapsIn, entry ?? -1, unitMovedByAction, captureOccupants);
            if (entryThrow.HasValue)
            {
                landings ??= new HazardLandingMemo(_input, counting: false);
                var key = RelocationKeyAt(entryThrow.Value);
                if (landings.TryGetRelocation(key, out var cached))
                {
                    deathEnd = cached.DeathEnd;
                    possibleDeathEnd = cached.PossibleDeathEnd;
                    return cached.Exposure;
                }
                bool earlyLater = cutoff == long.MaxValue && LastBoundaryCount > _firstBoundary;
                var thrown = Relocate(actor, entryThrow.Value, entry.Value, new List<ImpactBranch> { new ImpactBranch(actor) }, null,
                    actor.Health.CurrentHealth, entryGaps | Facts[entry.Value].Gaps, evidence, cutoff, possibleCutoff, possibleDeath,
                    earlyLater, false, default, default, terrainWorld, worldUnresolved, landings, landingWorld,
                    out deathEnd, out possibleDeathEnd);
                landings.AddRelocation(key, new LandingOutcome(thrown, deathEnd, possibleDeathEnd));
                return thrown;
            }
            // 위치를 잃은 뒤에는 원래 칸의 색인에서 빠진 영향도 대표 사실을 통해 고려한다.
            var selected = new SortedDictionary<int, bool>();
            foreach (int index in _damageGroups) if (index > startAfter) selected.Add(index, false);
            foreach (int index in _unknown) if (index > startAfter) selected[index] = true;
            var offset = endpoint - actor.Anchor.Value;
            foreach (var occupied in actor.OccupiedCells)
                if (_cells.TryGetValue(occupied + offset, out var indices))
                    foreach (int index in indices) if (index > startAfter) selected[index] = true;
            int health = actor.Health.CurrentHealth;
            bool uncertainPosition = (entryGaps & CombatAssessmentGap.UnknownPosition) != 0;
            var branches = new List<ImpactBranch> { new ImpactBranch(actor) };
            List<ImpactBranch> endedAtCutoff = null;
            bool unboundedPositionLoss = uncertainPosition;
            var gaps = entryGaps;
            bool laterOpportunity = cutoff == long.MaxValue && LastBoundaryCount > _firstBoundary;
            // 이어 평가가 첫 경계의 분기공·모래지옥 뒤에서 시작하면 그 정산은 이미 지났다.
            bool terrainPending = terrainWorld != null && startAfter < _nextSideFact;
            FirstPlacementForecast quicksand = default;
            FirstPlacementForecast blastOccupancy = default;
            if (laterOpportunity && CombatActionAdmission.IsAttackRestricted(actor) && CombatActionAdmission.IsMovementRestricted(actor))
                gaps |= CombatAssessmentGap.UnsupportedEffect | CombatAssessmentGap.FutureWarning;
            var impacts = new HashSet<(StageGimmickId Id, long Boundary, int Site)>();
            foreach (var (index, direct) in selected)
            {
                if (terrainPending && index >= _nextSideFact) AssessTerrain();
                if (GimmickOrder(index) > Math.Min(cutoff, death)) break;
                if (!direct && !uncertainPosition) continue;
                var fact = Facts[index];
                var context = new HazardImpactContext(_input, EndedSideAt(fact.BoundaryCount));
                var representative = branches.Count == 1 ? branches[0].Unit : branches.First(b => !b.Unit.Health.IsDead).Unit;
                var outcome = fact.Impact?.Evaluate(context, representative) ?? HazardImpactOutcome.Observed;
                if (!outcome.Applies) continue;
                gaps |= fact.Gaps;
                evidence.Add(fact);
                if (outcome.Relocates)
                {
                    // 토네이도 날림: 착지 칸마다 이 평가를 이어서 합친다(설계 TL2~TL4). 이미 위치를 모르면 지금 규칙(위치 모름)이다.
                    // 런타임은 여러 칸 유닛을 날리지 않으므로 그 유닛도 지금 규칙을 둔다.
                    if (!uncertainPosition && actor.OccupiedCells.Count == 1)
                    {
                        landings ??= new HazardLandingMemo(_input, counting: false);
                        bool clean = branches.Count == 1 && ReferenceEquals(branches[0].Unit, actor) && endedAtCutoff == null;
                        if (clean && landings.TryGetRelocation(RelocationKeyAt(endpoint), out var cached))
                        {
                            deathEnd = cached.DeathEnd;
                            possibleDeathEnd = cached.PossibleDeathEnd;
                            return cached.Exposure;
                        }
                        bool laterBind = branches.Any(b => b.Bind > 0 && !LockedAtNextStart(b.Unit)) && !KeepsBindAtNextOpportunity(actor);
                        var relocated = Relocate(actor, endpoint, index, branches, endedAtCutoff, health, gaps, evidence, cutoff,
                            possibleCutoff, possibleDeath, laterOpportunity, laterBind, quicksand, blastOccupancy, terrainWorld,
                            worldUnresolved, landings, landingWorld, out deathEnd, out possibleDeathEnd);
                        if (clean) landings.AddRelocation(RelocationKeyAt(endpoint), new LandingOutcome(relocated, deathEnd, possibleDeathEnd));
                        return relocated;
                    }
                    uncertainPosition = true;
                    unboundedPositionLoss = true;
                    possibleDeath = Math.Min(possibleDeath, GimmickOrder(_groupEnds[(fact.Id, fact.BoundaryCount)]));
                }
                if (outcome.Displaces)
                {
                    uncertainPosition = true;
                    unboundedPositionLoss = true;
                    possibleDeath = Math.Min(possibleDeath, GimmickOrder(_groupEnds[(fact.Id, fact.BoundaryCount)]));
                }
                if (outcome.Loss.Kind == HazardHealthLossKind.None) continue;
                if (!impacts.Add((fact.Id, fact.BoundaryCount, fact.Site))) continue;
                CaptureEarlierEnd(GimmickOrder(index));
                bool conditional = !outcome.LossCanBeKnown || uncertainPosition ||
                    fact.Cell == null || (fact.Gaps & CombatAssessmentGap.RandomOutcome) != 0;
                int count = branches.Count;
                for (int i = 0; i < count; i++)
                {
                    var before = branches[i];
                    if (before.Unit.Health.IsDead) continue;
                    var hit = ReferenceEquals(before.Unit, representative) ? outcome : fact.Impact.Evaluate(context, before.Unit);
                    int amount = hit.Loss.Kind == HazardHealthLossKind.Remaining ? before.Unit.Health.CurrentHealth : hit.Loss.Amount;
                    var after = before.Hit(amount, hit.PermitsReconstruction, hit.SurvivorBind, health);
                    if (conditional) branches.Add(after);
                    else branches[i] = after;
                }
                FinishImpact(GimmickOrder(_groupEnds[(fact.Id, fact.BoundaryCount)]));
                if (death != long.MaxValue) break;
            }
            if (terrainPending) AssessTerrain();
            // 먼저 끝난 전투에는 이후 충돌도 다음 공격 기회도 없다. 실제로 지불한 손실 범위에는 그 분기를 포함한다.
            bool additionalBind = laterOpportunity && branches.Any(b => b.Bind > 0 && !LockedAtNextStart(b.Unit)) &&
                !KeepsBindAtNextOpportunity(actor);
            // 일반 치명 착지는 기존 입장·위험 순위에서 처리한다. 사거리 점수는 재구성이 다음 행동을 막을 때만 더 줄인다.
            bool lostStrike = !laterOpportunity || branches.Any(b => LockedAtNextStart(b.Unit)) &&
                branches.All(b => b.Unit.Health.IsDead || LockedAtNextStart(b.Unit));
            if (endedAtCutoff != null) branches.AddRange(endedAtCutoff);
            deathEnd = endedAtCutoff != null && endedAtCutoff.Any(b => !b.Unit.Health.IsDead) ? long.MaxValue : death;
            possibleDeathEnd = possibleDeath;
            int known = branches.Min(b => b.Loss);
            int possible = unboundedPositionLoss ? health : branches.Max(b => b.Loss);
            int bind = branches.Min(b => b.Bind);
            int possibleBind = branches.Max(b => b.Bind);
            if (laterOpportunity && possibleBind > 0 &&
                CombatActionAdmission.IsAttackRestricted(actor))
                gaps |= CombatAssessmentGap.UnsupportedEffect | CombatAssessmentGap.FutureWarning;
            var survivor = branches.Count == 1 && !branches[0].Unit.Health.IsDead ? branches[0].Unit : null;
            return new HazardExposure(known, possible, bind, possibleBind, gaps, evidence.AsReadOnly(), additionalBind, quicksand,
                known == health && deathEnd == long.MaxValue, survivor, lostStrike, blastOccupancy);

            void CaptureEarlierEnd(long order)
            {
                if (order <= possibleCutoff || endedAtCutoff != null) return;
                endedAtCutoff = new List<ImpactBranch>(branches);
                gaps |= CombatAssessmentGap.RandomOutcome;
            }

            void FinishImpact(long order)
            {
                if (branches.Count > 1)
                {
                    // 같은 체력·상태로 합류한 명중/빗나감 경로를 다시 계산하지 않는다.
                    var seen = new HashSet<(int Hp, int Loss, int Bind, bool Locked)>();
                    branches.RemoveAll(b => !seen.Add((b.Unit.Health.CurrentHealth, b.Loss, b.Bind,
                        ReconstructionTraitRule.IsReconstructing(b.Unit))));
                }
                if (branches.Any(b => b.Unit.Health.IsDead)) possibleDeath = Math.Min(possibleDeath, order);
                if (branches.All(b => b.Unit.Health.IsDead)) death = Math.Min(death, order);
            }

            void AssessTerrain()
            {
                terrainPending = false;
                long ventOrder = GimmickOrder(_nextSideFact - 1) + 1 + actor.EntityId.Value;
                var cells = offset == CellCoord.Zero ? actor.OccupiedCells : actor.OccupiedCells.Select(c => c + offset).ToArray();
                var (vent, pit) = TurnEndTerrainOccupancy.Find(terrainWorld.State.Environment,
                    terrainWorld.EnvironmentBindings, cells);
                if (ventOrder > Math.Min(cutoff, death))
                {
                    if (pit != null) quicksand = FirstPlacementForecast.Terminal;
                    return;
                }
                var beforeVents = pit != null || captureOccupants ? branches.Select(b => b.Unit).ToArray() : null;
                // 평가하는 유닛 자신의 착지 칸을 모르는 경우만이다: 진짜 위치 변화, 이번 행동에 밀렸을 수 있음, 적 진영 끝 충격.
                // 다른 유닛의 배치를 모르는 것(worldUnresolved)은 이 유닛의 분기공·모래지옥 진입을 바꾸지 않고 출구 경쟁에만 쓴다(설계 AU4).
                bool placementUnknown = uncertainPosition || unitMovedByAction || CombatTurnCalculator.HasEnemyEndImpact(terrainWorld.State);
                int branchCount = branches.Count;
                bool assessedVent = false;
                if (vent == null && !placementUnknown) branchCount = 0;
                for (int i = 0; i < branchCount; i++)
                {
                    var before = branches[i];
                    if (before.Unit.Health.IsDead) continue;
                    var costs = new HashSet<int>();
                    var (_, _, ventGap) = TurnEndTerrainForecast.Fumarole(terrainWorld, before.Unit, cells, vent, placementUnknown, costs);
                    if (ventGap == CombatAssessmentGap.None) continue;
                    assessedVent = true;
                    gaps |= ventGap;
                    CaptureEarlierEnd(ventOrder);
                    bool first = true;
                    foreach (int cost in costs)
                    {
                        var after = before.Hit(cost, true, null, health);
                        if (first) branches[i] = after;
                        else branches.Add(after);
                        first = false;
                    }
                }
                if (assessedVent) FinishImpact(ventOrder);
                long pitOrder = GimmickOrder(_nextSideFact) - 1;
                if (pitOrder > Math.Min(cutoff, death))
                {
                    if (pit != null) quicksand = FirstPlacementForecast.Terminal;
                    return;
                }
                if (pit == null)
                {
                    if (placementUnknown && terrainWorld.State.Environment.Tiles.OfType<StaticTerrainFact>().Any(t =>
                        Domain.Movement.EnvironmentTerrainRules.IsTerrain(t, terrainWorld.EnvironmentBindings, StaticTerrainKind.Quicksand)))
                    {
                        quicksand = new FirstPlacementForecast(false, false, true, false, false, null, Array.Empty<FirstPlacementForecast.Placement>());
                        gaps |= CombatAssessmentGap.UnknownPosition | CombatAssessmentGap.FuturePlayerChoice;
                        uncertainPosition = true;
                        return;
                    }
                    if (!captureOccupants) return;
                }
                var world = quicksandWorld();
                bool priorImpact = !TryProjectOtherImpactsBeforeTerrain(ref world, actor.EntityId);
                var firstPlacements = TurnEndTerrainForecast.Quicksand(world, actor.EntityId, endpoint, beforeVents,
                    placementUnknown || worldUnresolved || priorImpact || possibleCutoff <= GimmickOrder(_nextSideFact - 1), placementUnknown, captureOccupants,
                    stationaryActor: pit == null);
                if (pit == null)
                {
                    blastOccupancy = firstPlacements;
                    return;
                }
                quicksand = firstPlacements;
                if (!quicksand.AffectsPosition) return;
                gaps |= CombatAssessmentGap.FuturePlayerChoice;
                if (quicksand.HasRandomChoice) gaps |= CombatAssessmentGap.RandomOutcome;
                if (quicksand.PositionUncertain) gaps |= CombatAssessmentGap.UnknownPosition;
                if (quicksand.HasHiddenGeometry) gaps |= CombatAssessmentGap.HiddenEnvironment;
                // 착지 후 반응과 다음 진영의 행동을 확정할 수 없으므로 이후 기믹은 종전 칸의 확정 손실로 더하지 않는다.
                uncertainPosition = true;
            }
        }

        private bool TryProjectOtherImpactsBeforeTerrain(ref CombatCommandInput world, EntityId actor)
        {
            CharacterCombatFacts[] updated = null;
            var context = new HazardImpactContext(world, Owner.Enemy);
            for (int i = 0; i < _nextSideFact; i++)
            {
                var fact = Facts[i];
                if (fact.BoundaryCount != _firstBoundary || fact.Impact == null) continue;
                for (int j = 0; j < world.Characters.Count; j++)
                {
                    var unit = world.Characters[j];
                    if (unit.EntityId == actor || !TurnEndTerrainOccupancy.IsEligible(unit) ||
                        fact.Cell.HasValue && !unit.OccupiedCells.Contains(fact.Cell.Value)) continue;
                    if (fact.Key != StageGimmickKey.Rockfall || !fact.Cell.HasValue || fact.Gaps != CombatAssessmentGap.None)
                        return false;
                    // 낙석은 한 경계에 한 번만 충돌한다. 다칸 몸체라도 같은 경고에서 두 번 맞지 않는다.
                    if (updated != null && !ReferenceEquals(updated[j], unit)) continue;
                    var hit = fact.Impact.Evaluate(context, unit);
                    var after = new ImpactBranch(unit).Hit(hit.Loss.Amount, hit.PermitsReconstruction, hit.SurvivorBind,
                        unit.Health.CurrentHealth).Unit;
                    if (after.Health.IsDead) return false;
                    (updated ??= world.Characters.ToArray())[j] = after;
                }
            }
            if (updated != null)
                world = world.WithWorld(world.State, updated, world.Main, world.SoulCounts, world.Souls, world.EnvironmentBindings);
            return true;
        }

        private Owner EndedSideAt(long boundaryCount) =>
            (boundaryCount - _firstBoundary) % 2 == 0 ? Owner.Enemy : Owner.Player;

        private bool KeepsBindAtNextOpportunity(CharacterCombatFacts actor)
        {
            // 재구성 중이면 다음 자기 턴 시작에 1이 줄고, 그때 0이 되면 그 턴에 행동한다. 2 이상 남았으면 다음 기회에도 움직이지 못한다.
            if (LockedAtNextStart(actor)) return true;
            var baseline = actor.StatusEffects;
            if (!AppliedStatusRules.IsRestricted(baseline, StatusEffectKey.Bind)) return false;
            // 기존 속박만 같은 종료 경계로 소비한다. 예측한 새 속박은 실제 상태에 적용하지 않는다.
            for (long offset = 0; offset <= LastBoundaryCount - _firstBoundary; offset++)
                baseline = AppliedStatusRules.EndControllerTurn(baseline, actor.Owner, EndedSideAt(_firstBoundary + offset));
            return AppliedStatusRules.IsRestricted(baseline, StatusEffectKey.Bind);
        }

        /// <summary>
        /// 예보 준비(<see cref="Builder"/>)와 그 결과가 평가 때 읽는 사실의 사본이다(적 AI 근간 개편 설계 6.8 읽기 집합).
        /// 이 목록 밖의 사실이 바뀌어도 예보와 평가 결과는 같다. 같은 진영 안에서 이 값이 모두 같으면 이전 예보를 다시 쓴다.
        /// 준비: 국면, 턴 사실(완료 누계·밤 종료 판정·제어자 단계), 목표(종류·대상), 판 크기, 기믹 상태,
        /// 전투 정의의 기믹 설정과 레일 칸, 메인(하나뿐인지 포함)과 목표 대상의 사실.
        /// 평가: 보관한 입력의 프로필 목록과 보유 기록.
        /// 턴 종료 지형이 보이는 판에서는 가시 지형과 분류, 생존 유닛의 배치, 구조물과 꼬리의 점유도 비교한다.
        /// 기믹 규칙은 공통 집합 밖에서 읽는 사실을 <see cref="IStageGimmickRule.CaptureForecastReads"/>로 선언한다.
        /// </summary>
        internal sealed class ReadSet
        {
            private readonly CombatFlowPhase _phase;
            private readonly CombatTurnFacts _turn;
            private readonly BattleObjective _objective;
            private readonly int _width;
            private readonly int _height;
            private readonly StageGimmickStateSet _gimmicks;
            private readonly (StageGimmickKey Key, object Reads)[] _ruleReads;
            private readonly bool _hasBattle;
            private readonly StageGimmickSpec[] _definitions;
            private readonly CellCoord[] _rails;
            private readonly int _mainCount;
            private readonly CharacterCombatFacts _main;
            private readonly CharacterCombatFacts _objectiveTarget;
            private readonly IReadOnlyList<CombatAttackProfile> _profiles;
            private readonly IReadOnlyList<OwnedCharacterRecord> _owned;
            private readonly MovementEnvironmentFacts _terrainEnvironment;
            private readonly HashSet<long> _visibleTerrainIds;
            private readonly HashSet<CellCoord> _ventCells;
            private readonly HashSet<CellCoord> _warnedRockCells;
            private readonly HashSet<EntityId> _explosiveVentOccupants;
            private readonly CharacterCombatFacts[] _terrainOccupants;
            private readonly HashSet<CellCoord> _structureCells;
            private readonly HashSet<CellCoord> _knownStaticCells;
            private readonly bool _preBoundaryImpact;
            private readonly CellCoord? _tailCell;

            private ReadSet(CombatCommandInput input)
            {
                var state = input.State;
                _phase = state.Phase;
                _turn = state.Turn;
                _objective = state.Objective;
                _width = state.BoardWidth;
                _height = state.BoardHeight;
                _gimmicks = state.Gimmicks;
                _ruleReads = StageGimmickComposition.Default.CaptureForecastReads(input);
                _hasBattle = input.Battle != null;
                _definitions = input.Battle?.GimmickDefinitions?.ToArray() ?? Array.Empty<StageGimmickSpec>();
                _rails = input.Battle?.RailCells?.ToArray() ?? Array.Empty<CellCoord>();
                foreach (var unit in input.Characters)
                {
                    if (unit.OwnershipRole == CharacterOwnershipRole.Main && _mainCount++ == 0) _main = unit;
                    if (unit.EntityId == state.Objective.TargetEntityId) _objectiveTarget = unit;
                }
                _profiles = input.Profiles;
                _owned = input.Owned;
                // 지형 원본의 분류도 가시 타일에 한정한다. 숨은 출구의 추가나 위치 변경은 캐시 적중 여부에도 드러내지 않는다.
                var visible = TurnEndTerrainForecast.ObserveEnvironment(input);
                if (visible == null) return;
                _preBoundaryImpact = CombatTurnCalculator.HasEnemyEndImpact(state);
                var terrain = visible.Tiles.OfType<StaticTerrainFact>();
                if (!terrain.Any(t => EnvironmentTerrainRules.IsTerrain(t, input.EnvironmentBindings, StaticTerrainKind.Quicksand)))
                {
                    // 다칸 개체의 다른 몸칸에도 정적 지형이 확인되면 숨은 저번호 분기공을 배제할 수 있다.
                    _knownStaticCells = terrain.Select(t => t.Cell).ToHashSet();
                    _terrainEnvironment = new MovementEnvironmentFacts(terrain.Where(t =>
                        EnvironmentTerrainRules.IsTerrain(t, input.EnvironmentBindings, StaticTerrainKind.Fumarole)).ToArray());
                    return;
                }
                _terrainEnvironment = visible;
                var rock = _gimmicks.Entries.OfType<RockfallGimmickState>().SingleOrDefault();
                if (rock?.Phase == RockfallGimmickPhase.Warning && rock.NextBoundaryCount == _turn.CompletedControllerTurnCount + 1)
                    _warnedRockCells = rock.WarnedCells.ToHashSet();
                _visibleTerrainIds = new HashSet<long>(input.EnvironmentBindings.TerrainSourceIds);
                _visibleTerrainIds.IntersectWith(_terrainEnvironment.Tiles.Select(t => t.Id));
                _ventCells = terrain.Where(t => EnvironmentTerrainRules.IsTerrain(t, input.EnvironmentBindings, StaticTerrainKind.Fumarole))
                    .Select(t => t.Cell).ToHashSet();
                _terrainOccupants = input.Characters.Where(TurnEndTerrainOccupancy.IsEligible).ToArray();
                _explosiveVentOccupants = _terrainOccupants.Where(c => c.OccupiedCells.Any(_ventCells.Contains) &&
                    TurnEndTerrainForecast.MayExplodeOnDeath(state, c)).Select(c => c.EntityId).ToHashSet();
                _structureCells = new HashSet<CellCoord>(state.Structures.Where(s => !s.Health.IsDead).SelectMany(s => s.OccupiedCells));
                _tailCell = TailOccupancy.Cell(state, input.Characters);
            }

            internal static ReadSet Capture(CombatCommandInput input) =>
                new ReadSet(input ?? throw new ArgumentNullException(nameof(input)));

            internal bool Matches(ReadSet other) => Difference(other) == null;

            /// <summary>처음 다른 항목의 이름이다. 모두 같으면 null이다(측정이 놓친 이유를 센다).</summary>
            internal string Difference(ReadSet other)
            {
                if (other == null) return "none";
                if (_phase != other._phase || _width != other._width || _height != other._height || !_turn.SameValues(other._turn) ||
                    !_objective.SameValues(other._objective)) return "state";
                if (!_gimmicks.SameValues(other._gimmicks)) return "gimmicks";
                if (_hasBattle != other._hasBattle || _definitions.Length != other._definitions.Length || !_rails.SequenceEqual(other._rails))
                    return "battle";
                for (int i = 0; i < _definitions.Length; i++)
                    if (!ReferenceEquals(_definitions[i], other._definitions[i])) return "battle";
                if (_ruleReads.Length != other._ruleReads.Length)
                {
                    var longer = _ruleReads.Length > other._ruleReads.Length ? _ruleReads : other._ruleReads;
                    return "rule:" + longer[Math.Min(_ruleReads.Length, other._ruleReads.Length)].Key;
                }
                for (int i = 0; i < _ruleReads.Length; i++)
                {
                    var (key, reads) = _ruleReads[i];
                    if (key != other._ruleReads[i].Key || !Equals(reads, other._ruleReads[i].Reads))
                        return "rule:" + key;
                }
                if (_mainCount != other._mainCount || !EnemyReadSetValues.SameCharacter(_main, other._main)) return "main";
                if (!EnemyReadSetValues.SameCharacter(_objectiveTarget, other._objectiveTarget)) return "objective";
                if (!EnemyReadSetValues.SameProfiles(_profiles, other._profiles)) return "profiles";
                if (!EnemyReadSetValues.SameOwned(_owned, other._owned)) return "owned";
                if ((_terrainEnvironment == null) != (other._terrainEnvironment == null) ||
                    _preBoundaryImpact != other._preBoundaryImpact ||
                    _terrainEnvironment != null && !_terrainEnvironment.SameValues(other._terrainEnvironment)) return "terrain";
                if ((_visibleTerrainIds == null) != (other._visibleTerrainIds == null)) return "terrain";
                if (_knownStaticCells != null && !_knownStaticCells.SetEquals(other._knownStaticCells)) return "terrain";
                if (_visibleTerrainIds != null)
                {
                    if (!_visibleTerrainIds.SetEquals(other._visibleTerrainIds)) return "terrain";
                    if (_tailCell != other._tailCell || !_structureCells.SetEquals(other._structureCells) ||
                        !_explosiveVentOccupants.SetEquals(other._explosiveVentOccupants) ||
                        !SameTerrainOccupants(other._terrainOccupants)) return "terrain occupants";
                }
                return null;
            }

            private bool SameTerrainOccupants(CharacterCombatFacts[] other)
            {
                if (_terrainOccupants.Length != other.Length) return false;
                for (int i = 0; i < other.Length; i++)
                {
                    var a = _terrainOccupants[i];
                    var b = other[i];
                    if (ReferenceEquals(a, b)) continue;
                    if (a.EntityId != b.EntityId || a.Anchor != b.Anchor ||
                        TurnEndTerrainForecast.CanStillAct(a) != TurnEndTerrainForecast.CanStillAct(b) ||
                        !a.OccupiedCells.SequenceEqual(b.OccupiedCells)) return false;
                    // 경고 낙석을 맞은 생존자의 체력과 특성·상태를 첫 배치에 전달한다.
                    if (_warnedRockCells != null && a.OccupiedCells.Any(_warnedRockCells.Contains) && !a.SameValues(b))
                        return false;
                    // 분기공에서 먼저 사망하면 이 몸체가 막던 모래지옥 출구가 빈다.
                    if (a.OccupiedCells.Any(_ventCells.Contains) && (!a.Health.Equals(b.Health) ||
                        Domain.Traits.Rules.ReconstructionTraitRule.CanTrigger(a) != Domain.Traits.Rules.ReconstructionTraitRule.CanTrigger(b)))
                        return false;
                }
                return true;
            }
        }

        internal sealed class Builder : IDisposable
        {
            private IEnumerator<int> _steps;
            private StageHazardForecast _result;
            private bool _complete;
            private bool _disposed;
            private bool _faulted;
            private long _version;
            internal bool IsComplete { get { RequireActive(); return _complete; } }
            internal long WorkVersion { get { RequireActive(); return _version; } }
            internal Builder(CombatCommandInput input)
            {
                if (input == null) throw new ArgumentNullException(nameof(input));
                _steps = Prepare(input).GetEnumerator();
            }
            internal void Step()
            {
                RequireActive();
                if (_complete) return;
                try
                {
                    _complete = !_steps.MoveNext();
                    _version++;
                    if (_complete) { _steps.Dispose(); _steps = null; }
                }
                catch
                {
                    _faulted = true;
                    _steps?.Dispose();
                    _steps = null;
                    _result = null;
                    throw;
                }
            }
            private IEnumerable<int> Prepare(CombatCommandInput input)
            {
                long current = input.State.Turn.CompletedControllerTurnCount;
                // 밤 종료가 없어 늘 다음 두 진영 종료까지 본다(밤 삭제 설계 2026-11-10).
                long last = checked(current + 2);
                var ordered = new SortedDictionary<(long Boundary, int Order), HazardCellFact>();
                int order = 0;
                yield return 0;
                CharacterCombatFacts main = null, objectiveTarget = null;
                foreach (var unit in input.Characters)
                {
                    if (unit.OwnershipRole == CharacterOwnershipRole.Main)
                    {
                        if (main != null) throw new InvalidOperationException("메인은 유일해야 합니다.");
                        main = unit;
                    }
                    if (unit.EntityId == input.State.Objective.TargetEntityId) objectiveTarget = unit;
                    yield return 0;
                }
                if (main == null) throw new InvalidOperationException("메인 사실이 필요합니다.");
                if (input.State.Objective.Kind == BattleObjectiveKind.DesignatedBossDefeated && objectiveTarget == null)
                    throw new InvalidOperationException("지정 보스 목표의 대상 사실이 필요합니다.");
                if (input.State.Phase != CombatFlowPhase.Finished)
                {
                    if (input.State.Turn.ControllerPhase != CombatControllerPhase.Enemy)
                        throw new InvalidOperationException("적 진영의 다음 기회까지 예측하려면 적 진영 입력이 필요합니다.");
                    foreach (var next in StageGimmickComposition.Default.ForecastSteps(input, last))
                    {
                        if (next.HasValue)
                        {
                            var fact = next.Value;
                            bool atCurrent = fact.BoundaryCount == current;
                            bool unknownDesignation = ReferenceEquals(fact.Designation, HazardDesignation.Unknown);
                            if (fact.BoundaryCount < current || atCurrent && !fact.Cell.HasValue || fact.BoundaryCount > last ||
                                fact.Cell.HasValue && !input.State.IsInside(fact.Cell.Value) ||
                                !fact.Cell.HasValue && fact.Gaps == CombatAssessmentGap.None ||
                                fact.Designation != null && (unknownDesignation ? fact.Cell.HasValue : !(atCurrent && fact.Cell.HasValue)))
                                throw new InvalidOperationException("예측의 시간·칸·불확실성 근거가 잘못되었습니다.");
                            ordered.Add((fact.BoundaryCount, order++), fact);
                        }
                        yield return 0;
                    }
                }
                var facts = new List<HazardCellFact>();
                var cells = new Dictionary<CellCoord, List<int>>();
                var entries = new Dictionary<CellCoord, int>();
                var unknown = new List<int>();
                var damageGroups = new List<int>();
                var groupEnds = new Dictionary<(StageGimmickId Id, long Boundary), int>();
                var represented = new HashSet<(StageGimmickId Id, long Boundary, int Site)>();
                HazardDesignation designation = null;
                long? designationUnknownAt = null;
                foreach (var pair in ordered)
                {
                    var fact = pair.Value;
                    int index = facts.Count;
                    facts.Add(fact);
                    if (fact.Cell.HasValue && fact.Impact != null && fact.Impact.AppliesWhenPositionUnknown &&
                        represented.Add((fact.Id, fact.BoundaryCount, fact.Site)))
                        damageGroups.Add(index);
                    groupEnds[(fact.Id, fact.BoundaryCount)] = index;
                    if (fact.BoundaryCount == current)
                    {
                        if (fact.Impact != null) entries.Add(fact.Cell.Value, index);
                        if (fact.Designation != null) designation = fact.Designation;
                    }
                    else if (fact.Cell is CellCoord cell)
                    {
                        if (!cells.TryGetValue(cell, out var indices)) cells.Add(cell, indices = new List<int>());
                        indices.Add(index);
                    }
                    else
                    {
                        if (ReferenceEquals(fact.Designation, HazardDesignation.Unknown)) designationUnknownAt ??= fact.BoundaryCount;
                        unknown.Add(index);
                    }
                    yield return 0;
                }
                // 완성된 목록과 색인은 이 결과로 소유권을 옮긴 뒤 다시 변경하지 않는다.
                _result = new StageHazardForecast(input, last, facts, cells, entries, unknown, damageGroups,
                    groupEnds, main, objectiveTarget, designation, designationUnknownAt);
                yield return 0;
            }
            internal StageHazardForecast Build()
            {
                RequireActive();
                if (!_complete) throw new InvalidOperationException("예측 준비가 끝나지 않았습니다.");
                return _result;
            }
            private void RequireActive()
            {
                if (_disposed) throw new ObjectDisposedException(nameof(Builder));
                if (_faulted) throw new InvalidOperationException("실패한 예측은 다시 진행할 수 없습니다.");
            }
            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                _steps?.Dispose();
                _steps = null;
                _result = null;
            }
        }
    }
}
