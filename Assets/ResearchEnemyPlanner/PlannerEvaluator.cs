using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Movement;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyPlanner
{
    /// <summary>칠 수 있는 대상 하나(캐릭터 또는 적 본진).</summary>
    internal readonly struct PlannerTarget
    {
        internal CharacterCombatFacts Unit { get; }
        internal StructureCombatFacts Structure { get; }
        internal bool IsUnit => Unit != null;
        internal long Key => IsUnit ? Unit.EntityId.Value : -Structure.EntityId.Value;
        internal int Health => IsUnit ? Unit.Health.CurrentHealth : Structure.Health.CurrentHealth;
        internal IReadOnlyList<CellCoord> Cells => IsUnit ? Unit.OccupiedCells : Structure.OccupiedCells;

        internal PlannerTarget(CharacterCombatFacts unit) { Unit = unit; Structure = null; }
        internal PlannerTarget(StructureCombatFacts structure) { Unit = null; Structure = structure; }
    }

    /// <summary>
    /// 빠른 판 평가 V(설계 CP6). 식은 연구 시뮬레이터 <c>sim/evaluate.py</c>와 같다:
    /// V = 자산(우리) − 자산(상대) − 겁 × 위험 + 기회 × 기회 − 거리 벌점 + G1.
    /// 한 번의 계획 동안 쓰고, 도달 표는 계획 시작 판(<see cref="Base"/>) 기준으로 (유닛, 칸)마다 기억한다.
    /// 일꾼 묶음마다 하나씩 두고 한 번에 한 스레드만 쓴다. 기억 값은 열쇠와 계획 시작 판만으로 정해지므로 묶음마다 따로 채워도 답이 같다
    /// (여러 코어 설계 MC1·MC2).
    /// 식의 값(겁·기회·메인 배수·G1·걸음 벌점·증원 할인)은 <see cref="Style"/>(조정 에셋 프리셋)에서 읽는다.
    /// </summary>
    internal sealed class PlannerEvaluator
    {
        private readonly Dictionary<(long id, CellCoord cell, bool forget), Dictionary<CellCoord, int>> _reach =
            new Dictionary<(long, CellCoord, bool), Dictionary<CellCoord, int>>();
        private CombatCommandState _haboobFree;
        // 선 칸 하나의 덮는 칸(평가식 맞추기 계획 TP-2), 벽 형상·고지대 값(TP-5), 도달 표 진단(TP-12).
        private readonly Dictionary<(long id, CellCoord spot, bool forget), Dictionary<CellCoord, int>> _cover =
            new Dictionary<(long, CellCoord, bool), Dictionary<CellCoord, int>>();
        private WallGeometry _walls;
        private readonly Dictionary<Owner, AttackElevation> _elevations = new Dictionary<Owner, AttackElevation>();
        private readonly System.Diagnostics.Stopwatch _reachWatch = new System.Diagnostics.Stopwatch();

        /// <summary>도달 표를 새로 만든 수(진단, 평가식 맞추기 계획 TP-12).</summary>
        internal int ReachComputations { get; private set; }
        /// <summary>선 칸 하나의 덮는 칸을 새로 계산한 수.</summary>
        internal int CoverComputations { get; private set; }
        /// <summary>도달 표를 새로 만드는 데 쓴 시간(밀리초).</summary>
        internal double ReachMilliseconds => _reachWatch.Elapsed.TotalMilliseconds;
        private readonly Dictionary<string, Dictionary<CellCoord, int>> _fields = new Dictionary<string, Dictionary<CellCoord, int>>();
        // 거리 표 열쇠에 넣는 "걸어 들어갈 수 없는 칸" 집합의 번호(여러 코어 설계 MC2). 마지막으로 본 판의 집합 하나를 들고 있는다.
        private readonly Dictionary<string, int> _closedIds = new Dictionary<string, int>();
        private CombatCommandState _closedState;
        private EnvironmentSemanticBindings _closedBindings;
        private HashSet<CellCoord> _closed;
        private int _closedId;
        // 계획 시작 판의 유닛(ID → 사실). 도달 표·덮는 칸을 이 유닛으로 만든다(MC2).
        private readonly Dictionary<long, CharacterCombatFacts> _baseUnits = new Dictionary<long, CharacterCombatFacts>();
        private readonly Dictionary<EntityKey, double> _poolPower = new Dictionary<EntityKey, double>();
        private readonly CombatEffectEngine _engine = new CombatEffectEngine();
        private readonly TargetDamagePipeline _pipeline = new TargetDamagePipeline(new CategoryMatchupResolver(CategoryMatchupSpec.CreateDefault()));
        private readonly PlannerDamageMemo _damage;

        /// <summary>예상 피해 기억의 진단 수(계획 하나 동안).</summary>
        internal PlannerDamageMemo DamageMemo => _damage;

        internal CombatCommandInput Base { get; }
        /// <summary>이번 계획의 성향·계산 크기 값(조정 에셋 프리셋, 비어 있으면 기본값).</summary>
        internal EnemyTurnPlannerStyle Style { get; }
        /// <summary>
        /// 본진 값: 스테이지에 처음 배치된 적 캐릭터(죽은 유닛 포함)의 공격력 × 최대 HP 합. 증원으로 나온 유닛은 빼므로 전투 내내 같다.
        /// 시뮬레이터 <c>Evaluator.hq_value</c>와 같은 정의다(평가식 맞추기 설계 AL1, 2026-12-01). 그 전에는 증원도 더했다(이식 설계 TP-1).
        /// 나온 증원은 살아 있는 유닛으로, 남은 증원은 증원 할인 항으로 따로 센다(<see cref="Assets"/>).
        /// </summary>
        internal double HeadquartersValue { get; }
        /// <summary>빠른 V로 매긴 판 수(진단).</summary>
        internal int Evaluations { get; private set; }
        /// <summary>
        /// 이번 계획의 기믹 경고 읽기. 무게가 0이거나 예보가 빈 판이면 null이다(기믹 경고 읽기 설계 GF2).
        /// 판 값(<see cref="Value"/>)과 빠른 이동 점수(<see cref="QuickMoveScore"/>)가 손실 항으로 묻는다(GF3·GF4).
        /// </summary>
        internal PlannerHazards Hazards { get; }
        /// <summary>
        /// 플레이어의 다음 공격(위험 항·빠른 이동 점수의 맞을 피해)에서 하붑 구름을 잊나: 구름이 이번 적 턴 끝에 옮겨 가 새 구름을 모를 때
        /// (기믹 경고 읽기 계획 TP-15). 계획 시작 판의 예보로 한 번 정하고 계획 안의 모든 판에 같게 쓴다(TP-16). 예보가 없으면 false다.
        /// </summary>
        internal bool ForgetsHaboobForRisk { get; }
        /// <summary>우리의 다음 공격(기회 항·빠른 이동 점수의 칠 수 있는 것·승리 대상 걸음)에서 하붑 구름을 잊나: 다음 플레이어 턴 끝까지 옮겨 갈 때.</summary>
        internal bool ForgetsHaboobForChance { get; }

        internal PlannerEvaluator(CombatCommandInput root, EnemyTurnPlannerStyle style = null, PlannerHazards hazards = null)
        {
            Base = root ?? throw new ArgumentNullException(nameof(root));
            Hazards = hazards;
            ForgetsHaboobForRisk = hazards != null && hazards.ForgetsHaboob(1);
            ForgetsHaboobForChance = hazards != null && hazards.ForgetsHaboob(2);
            Style = style ?? EnemyTurnPlannerStyle.Default;
            _damage = new PlannerDamageMemo(ComputeDamage);
            foreach (var character in root.Characters) _baseUnits[character.EntityId.Value] = character;
            var reinforcements = root.State.Reinforcements;
            HeadquartersValue = root.Characters.Where(c => c.Owner == Owner.Enemy && !reinforcements.Contains(c.EntityId))
                .Sum(c => (double)c.Stats.AttackPower * c.Health.MaxHealth);
            foreach (var profile in root.Profiles)
                if (!_poolPower.ContainsKey(profile.Definition.Key))
                    _poolPower.Add(profile.Definition.Key, (double)profile.Definition.AttackPower * profile.Definition.MaxHealth);
        }

        // ---------------------------------------------------------------- 사실
        internal static Owner Other(Owner side) => side == Owner.Enemy ? Owner.Player : Owner.Enemy;

        internal static bool OnField(CharacterCombatFacts c) =>
            c.Area == CharacterRuntimeArea.Field && !c.Health.IsDead && c.Anchor.HasValue;

        internal static IEnumerable<CharacterCombatFacts> Living(CombatCommandInput board, Owner side) =>
            board.Characters.Where(c => c.Owner == side && OnField(c)).OrderBy(c => c.EntityId.Value);

        internal static bool IsMain(CharacterCombatFacts c) => c.OwnershipRole == CharacterOwnershipRole.Main;

        internal static IEnumerable<StructureCombatFacts> Headquarters(CombatCommandInput board) =>
            board.State.Structures.Where(s => s.Owner == Owner.Enemy && s.Definition.Key == EntityKey.Structure_Headquarters && !s.IsDestroyed);

        internal double Power(CharacterCombatFacts c)
        {
            double power = (double)c.Stats.EffectiveAttackPower * c.Health.CurrentHealth;
            return IsMain(c) ? power * Style.MainWeight : power;
        }

        internal double Assets(CombatCommandInput board, Owner side)
        {
            double total = Living(board, side).Sum(Power);
            if (side != Owner.Enemy) return total;
            bool alive = false;
            foreach (var hq in Headquarters(board))
            {
                alive = true;
                total += HeadquartersValue * hq.Health.CurrentHealth / Math.Max(1, hq.Health.MaxHealth);
            }
            var spec = board.Battle?.NexusReinforcements;
            var pool = board.State.Reinforcements;
            if (alive && spec != null && pool.IsEnabled)
                for (int index = 0; index < spec.Pool.Count; index++)
                    if (_poolPower.TryGetValue(spec.Pool[index].UnitKey, out var power))
                        total += Style.ReinforcementDiscount * power * pool.RemainingCount(spec, index);
            return total;
        }

        /// <summary>side가 칠 수 있는 상대: 상대 유닛 + (플레이어라면) 적 본진.</summary>
        internal static List<PlannerTarget> Targets(CombatCommandInput board, Owner side)
        {
            var targets = Living(board, Other(side)).Select(c => new PlannerTarget(c)).ToList();
            if (side == Owner.Player) targets.AddRange(Headquarters(board).Select(s => new PlannerTarget(s)));
            return targets;
        }

        /// <summary>
        /// 걸음 벌점의 거리를 재는 상대다(빠른 V·응수 걸음 벌점·빠른 이동 점수가 함께 부른다). 시뮬레이터 <c>step_targets</c>와 같다.
        /// 끄면 그 판에서 살아 있는 상대(<see cref="Targets"/>)다. 걸음 벌점 대상 고정(<see cref="EnemyTurnPlannerStyle.StepAnchor"/>)을 켜면
        /// 계획 시작 판(<see cref="Base"/>)에서는 살아 있었지만 이 판에서는 쓰러진 상대를 계획 시작 판의 칸으로 더한다.
        /// 가까운 상대를 잡았다고 남은 유닛들의 걸음 벌점이 한꺼번에 늘지 않게 한다(늘면 "잡으면 손해"로 계산돼 다 죽어가는 유닛을 잡지 않는다).
        /// 죽은 순간의 칸이 아니라 시작 판의 칸을 쓰는 까닭: Core는 사망한 캐릭터의 위치 값을 지운다(CombatCommandCalculator.Copy).
        /// 다음 턴 계획은 그때 살아 있는 상대로 새로 시작한다.
        /// </summary>
        internal List<PlannerTarget> StepTargets(CombatCommandInput board, Owner side)
        {
            var targets = Targets(board, side);
            if (!Style.StepAnchor) return targets;
            var standing = new HashSet<long>(targets.Select(t => t.Key));
            foreach (var fallen in Targets(Base, side))
                if (!standing.Contains(fallen.Key)) targets.Add(fallen);
            return targets;
        }

        /// <summary>그 피해로 잃는 자산.</summary>
        internal double Loss(PlannerTarget target, int damage) => Loss(target, (double)damage);

        /// <summary>
        /// 잃는 체력이 실수일 때의 같은 식(기믹의 점수용 손실은 착지 기대값이라 분수다). 정수를 넣으면 위 함수와 값이 같다.
        /// </summary>
        internal double Loss(PlannerTarget target, double damage)
        {
            if (target.IsUnit)
            {
                double lost = Math.Min(damage, target.Unit.Health.CurrentHealth) * target.Unit.Stats.EffectiveAttackPower;
                return IsMain(target.Unit) ? lost * Style.MainWeight : lost;
            }
            var health = target.Structure.Health;
            return HeadquartersValue * Math.Min(damage, health.CurrentHealth) / Math.Max(1, health.MaxHealth);
        }

        // ---------------------------------------------------------------- 도달 표·피해 예상
        /// <summary>
        /// 그 유닛이 cell에 있으면 다음 턴에 (이동해서) 공격이 실제로 맞는 칸 → 적용 비율(지정 칸 100, 스플래시 칸 스플래시 %).
        /// cell과 거기서 걸어 갈 수 있는 칸마다 <see cref="Cover"/>를 모은다. 같은 칸이면 큰 비율을 남긴다.
        /// 2026-12-01 전에는 게임의 공격 범위 표시 칸(<see cref="CombatAttackQueries.RangeCells"/>)을 모아 벽 가림을 보지 않았다
        /// (평가식 맞추기 설계 AL2). 지금은 시뮬레이터 <c>Evaluator.reach</c>와 같은 뜻이다.
        /// </summary>
        /// <param name="forgetHaboob">
        /// 참이면 하붑 구름을 뺀 판으로 만든다(기믹 경고 읽기 계획 TP-17): 구름이 그 공격 전에 옮겨 가 누구를 지정할 수 있는지 모를 때.
        /// 구름이 없는 판에서는 거짓과 같은 답이다. 공격 칸만 구하고 정산에는 쓰지 않는다.
        /// </param>
        /// <remarks>
        /// 답은 열쇠(유닛 ID, 칸, 구름을 잊나)와 계획 시작 판만으로 정해진다(여러 코어 설계 MC2). 넘겨받은 유닛에서는 ID만 읽고,
        /// 이동력·사거리·상태는 계획 시작 판의 그 유닛 것을 쓴다. 2026-12-02 전에는 넘겨받은 유닛의 사실로 만들어, 같은 열쇠라도
        /// 처음 물은 판에 따라 답이 달랐다. 일꾼마다 기억을 따로 두면 처음 묻는 판이 일꾼마다 달라지므로 이렇게 고쳤다.
        /// 계획 시작 판에서 필드에 없던 유닛(계획 중에 생긴 유닛 포함)은 빈 표다.
        /// </remarks>
        internal Dictionary<CellCoord, int> Reach(CharacterCombatFacts unit, CellCoord cell, bool forgetHaboob = false)
        {
            var key = (unit.EntityId.Value, cell, forgetHaboob);
            if (_reach.TryGetValue(key, out var cached)) return cached;
            var result = new Dictionary<CellCoord, int>();
            _reach.Add(key, result);
            if (!_baseUnits.TryGetValue(unit.EntityId.Value, out var origin) || !OnField(origin)) return result;
            unit = origin;
            var moved = CombatMovementCalculator.MoveTo(unit, cell);
            var characters = Base.Characters.Select(c => c.EntityId == unit.EntityId ? moved : c).ToArray();
            _reachWatch.Start();
            try
            {
                ReachComputations++;
                var state = forgetHaboob ? HaboobFree() : Base.State;
                var probe = Base.WithWorld(state, characters, Base.Main, Base.SoulCounts, Base.Souls, Base.EnvironmentBindings);
                var environment = Base.State.Environment.VisibleTo(unit.Owner);
                var profile = CombatCommandCalculator.RequiredProfile(Base, unit);
                var policy = _engine.EvaluateAttackTargeting(CombatCommandEffects.Capture(unit, profile)).Policy;
                var spots = new List<CellCoord> { cell };
                spots.AddRange(CombatMovementCalculator.UnitMoveCells(probe, moved, environment));
                foreach (var spot in spots)
                    foreach (var pair in Cover(unit.EntityId.Value, forgetHaboob, probe, CombatMovementCalculator.MoveTo(moved, spot),
                                 profile, policy, environment))
                        if (!result.TryGetValue(pair.Key, out var percent) || percent < pair.Value) result[pair.Key] = pair.Value;
            }
            finally
            {
                _reachWatch.Stop();
            }
            return result;
        }

        /// <summary>
        /// actor가 지금 칸(선 칸)에서 이번에 공격하면 실제로 맞는 칸 → 적용 비율(평가식 맞추기 설계 AL2, 계획 TP-2~TP-6).
        /// 조준 후보마다 지정 칸을 구하고(<see cref="AttackSelectionResolver"/>) 벽 가림을 적용한다(<see cref="AttackOcclusionResolver"/>).
        /// 실제 공격 판정이 지나는 같은 두 함수다. 그 칸에 대상이 있는지는 보지 않는다(시뮬레이터 <c>coverage_parts</c>와 같은 뜻).
        /// 답은 시작 칸과 상관없다: 조준 후보를 거르는 검사(하붑·직접 조준 보호)는 다른 유닛의 자리만 보고, 그 자리는 계획 시작 판의 자리다.
        /// 그래서 (유닛, 선 칸, 구름을 잊나)마다 기억해 도달 표들이 함께 쓴다. 공격자 사실은 계획 시작 판의 그 유닛 것이다
        /// (<see cref="Reach"/>가 그렇게 넘긴다, 여러 코어 설계 MC2).
        /// </summary>
        private Dictionary<CellCoord, int> Cover(long id, bool forgetHaboob, CombatCommandInput probe, CharacterCombatFacts actor,
            CombatAttackProfile profile, AttackTargetingPolicy policy, MovementEnvironmentFacts environment)
        {
            var spot = actor.Anchor.Value;
            var key = (id, spot, forgetHaboob);
            if (_cover.TryGetValue(key, out var cached)) return cached;
            CoverComputations++;
            var result = new Dictionary<CellCoord, int>();
            _cover.Add(key, result);
            int splash = profile.Method.SplashPercent;
            if (profile.UsesPiercingShot)
            {
                // 관통은 2026-12-01 전 규칙(공격 범위 표시 칸 + 그 둘레 스플래시)을 남긴다. 측정 판에 관통 유닛이 없어
                // 새 규칙을 검증할 수 없기 때문이다(평가식 맞추기 계획 TP-6).
                var direct = new HashSet<CellCoord>(CombatAttackQueries.RangeCells(probe, actor, profile, policy, environment));
                foreach (var target in direct) result[target] = 100;
                if (splash > 0)
                    foreach (var target in direct)
                        foreach (var offset in AppointShapeCalculator.CreateSplashOffsets(profile.Method.Splash))
                        {
                            var around = new CellCoord(target.X + offset.X, target.Y + offset.Y);
                            if (!Base.State.IsInside(around) || direct.Contains(around)) continue;
                            if (!result.TryGetValue(around, out var percent) || percent < splash) result[around] = splash;
                        }
                return result;
            }
            int range = CombatAttackQueries.SelectionRange(probe, actor, profile, environment);
            _walls ??= WallGeometryBuilder.Build(Base.State.BoardWidth, Base.State.BoardHeight, Base.State.Environment,
                Base.EnvironmentBindings, Base.State.WallBlocking);
            if (!_elevations.TryGetValue(actor.Owner, out var elevation))
                _elevations.Add(actor.Owner, elevation = AttackElevation.From(environment, Base.EnvironmentBindings));
            var designated = new List<CellCoord>();
            var additional = new List<CellCoord>();
            foreach (var candidate in CombatAttackQueries.AiRangeCandidates(probe, actor, profile, environment))
            {
                if (!(candidate is AttackAim aim)) continue;
                var (raw, failure) = AttackSelectionResolver.ResolveDirect(profile.Method, range, spot, actor.Owner, aim);
                if (failure != AttackFailureReason.None || raw == null) continue;
                // CombatAttackQueries.SelectionCellsDirect(비공개)의 칸 거르기와 같다: 판 밖 칸과, 주 칸이 없는 지정의 대포 옆 칸을 뺀다.
                // 주 칸 검사(판 안·하붑·직접 조준 보호·대포 옆 칸)는 조준 후보(AiRangeCandidates의 범위 칸 검사)가 이미 했다.
                designated.Clear();
                additional.Clear();
                for (int i = 0; i < raw.DesignatedCells.Length; i++)
                {
                    var cell = raw.DesignatedCells.Span[i];
                    if ((!policy.ExcludesAdjacentDirectCells || raw.PrimaryCell.HasValue ||
                         !CannonAppointExclusionCalculator.IsForbidden(actor.OccupiedCells, cell)) && Base.State.IsInside(cell))
                        designated.Add(cell);
                }
                for (int i = 0; i < raw.AdditionalCells.Length; i++)
                {
                    var cell = raw.AdditionalCells.Span[i];
                    if (Base.State.IsInside(cell)) additional.Add(cell);
                }
                var (reachable, _) = AttackOcclusionResolver.ResolveCellsDirect(spot,
                    new AttackCellSelection(raw.PrimaryCell, designated.ToArray(), additional.ToArray()), _walls, elevation, profile.Occlusion);
                for (int i = 0; i < reachable.DesignatedCells.Length; i++)
                    result[reachable.DesignatedCells.Span[i]] = 100;
                for (int i = 0; i < reachable.AdditionalCells.Length; i++)
                {
                    var cell = reachable.AdditionalCells.Span[i];
                    if (!result.TryGetValue(cell, out var percent) || percent < splash) result[cell] = splash;
                }
            }
            return result;
        }

        /// <summary>계획 시작 판에서 하붑 구름만 뺀 상태(TP-17). 엔진이 하붑을 보는 곳은 칸 지정 공격의 지정 검사 하나다.</summary>
        private CombatCommandState HaboobFree()
        {
            if (_haboobFree != null) return _haboobFree;
            var gimmicks = Base.State.Gimmicks;
            foreach (var entry in Base.State.Gimmicks.Entries)
                if (entry.Key == StageGimmickKey.Haboob) gimmicks = gimmicks.Without(entry.Id);
            _haboobFree = ReferenceEquals(gimmicks, Base.State.Gimmicks) ? Base.State : Base.State.With(gimmicks: gimmicks);
            return _haboobFree;
        }

        /// <summary>다음 턴 공격 한 번의 예상 피해(엔진 피해 식: 상성·방어·지형). 지형 판정 출발 칸은 공격자의 지금 칸.</summary>
        internal int Estimate(CombatCommandInput board, CharacterCombatFacts attacker, PlannerTarget target, int percent) =>
            Estimate(board, attacker, BaseDamage(board, attacker), target, percent);

        /// <summary>공격자의 공통 피해(프로필 + 공통 피해 식). 같은 판·같은 공격자면 대상과 상관없이 같다.</summary>
        internal static int BaseDamage(CombatCommandInput board, CharacterCombatFacts attacker) =>
            CombatAttackCalculator.CommonAttackDamage(board, attacker, CombatCommandCalculator.RequiredProfile(board, attacker),
                CombatDamageKind.OrdinaryAttack);

        /// <summary>
        /// 공통 피해(<see cref="BaseDamage"/>)를 미리 구해 둔 예상 피해. 한 공격자가 여러 대상을 볼 때 공통 피해를 한 번만 계산한다
        /// (할당 줄이기 AL-1, 결정 같음). 같은 답이 확실한 질문은 기억해 두고 다시 쓴다(<see cref="PlannerDamageMemo"/>).
        /// </summary>
        internal int Estimate(CombatCommandInput board, CharacterCombatFacts attacker, int damage, PlannerTarget target, int percent)
        {
            var role = percent >= 100 ? AttackTargetRole.Primary : AttackTargetRole.Additional;
            return _damage.Estimate(board, attacker, damage, target, role, percent);
        }

        /// <summary>Core 피해 식을 그대로 부른다(기억 없이).</summary>
        private int ComputeDamage(CombatCommandInput board, CharacterCombatFacts attacker, int damage, PlannerTarget target,
            AttackTargetRole role, int percent)
        {
            var result = target.IsUnit
                ? CombatDamageCalculator.Attack(board, _engine, _pipeline, attacker, target.Unit, damage, role, percent,
                    attacker.Anchor, null, board.State.Environment)
                : CombatDamageCalculator.Attack(board, _engine, _pipeline, attacker, null, damage, role, percent,
                    attacker.Anchor, null, board.State.Environment, targetHealth: target.Structure.Health);
            return Math.Max(0, result.FinalDamage);
        }

        /// <summary>
        /// 다음 턴에 기본 공격을 할 수 있나. 우리 유닛(own)은 이번 턴 끝에 무장 해제가 풀린다고 보고 제약을 보지 않는다
        /// (시뮬레이터 <c>_best_strike</c>의 own 규칙). 상대 유닛은 지금 제약을 본다.
        /// </summary>
        internal static bool CanStrike(CombatCommandInput board, CharacterCombatFacts unit, bool own) =>
            UnitBehaviorRules.CanBasicAttack(board, unit) && (own || !CombatActionAdmission.IsAttackRestricted(unit));

        /// <summary>그 유닛이 다음 턴에 고를 가장 좋은 공격 하나: (대상, 피해, 잃게 하는 자산). 없으면 대상 없음.</summary>
        internal (PlannerTarget? target, int damage, double value) BestStrike(CombatCommandInput board, CharacterCombatFacts attacker,
            IReadOnlyList<PlannerTarget> targets, bool own)
        {
            (PlannerTarget? target, int damage, double value) best = (null, 0, 0.0);
            if (!CanStrike(board, attacker, own)) return best;
            // 그 편의 다음 공격 때 구름을 모르면 구름을 뺀 도달 표(TP-15). own = 우리(적) 편의 다음 공격, 아니면 플레이어의 다음 공격.
            var reach = Reach(attacker, attacker.Anchor.Value, own ? ForgetsHaboobForChance : ForgetsHaboobForRisk);
            int? baseDamage = null;
            foreach (var target in targets)
            {
                int percent = 0;
                foreach (var c in target.Cells)
                    if (reach.TryGetValue(c, out var value) && value > percent) percent = value;
                if (percent <= 0) continue;
                baseDamage ??= BaseDamage(board, attacker);
                int damage = Estimate(board, attacker, baseDamage.Value, target, percent);
                double loss = Loss(target, damage);
                if (loss > best.value) best = (target, damage, loss);
            }
            return best;
        }

        // ---------------------------------------------------------------- 위험·기회·거리
        /// <summary>상대 유닛마다 우리 자산을 가장 많이 깎는 공격 하나를 고른다고 보고, 대상마다 피해를 더해 HP에서 자른다.</summary>
        internal double Risk(CombatCommandInput board, Owner side)
        {
            var incoming = new Dictionary<long, (PlannerTarget target, int damage)>();
            var mine = Targets(board, Other(side));
            foreach (var attacker in Living(board, Other(side)))
            {
                var (target, damage, _) = BestStrike(board, attacker, mine, own: false);
                if (!target.HasValue) continue;
                long key = target.Value.Key;
                incoming[key] = incoming.TryGetValue(key, out var sum) ? (sum.target, sum.damage + damage) : (target.Value, damage);
            }
            return incoming.Values.Sum(pair => Loss(pair.target, pair.damage));
        }

        /// <summary>
        /// (기회, 거리 벌점). 우리 유닛마다 다음 턴의 가장 좋은 공격 하나. 닿는 대상이 없으면 거리 벌점.
        /// 기회 모으기(<see cref="EnemyTurnPlannerStyle.PooledChance"/>)를 켜면 <see cref="Risk"/>처럼 대상마다 피해를 모아 그 대상의 남은 HP에서 자른다.
        /// 끈 식은 같은 대상을 노리는 유닛 수만큼 남은 HP를 겹쳐 세어, 지금 쳐서 HP를 깎으면 얻는 것(한 번)보다 기회(여러 번)가 더 줄었다.
        /// </summary>
        /// <param name="hazards">
        /// 우리(적) 편이고 예보가 있으면, 기믹 때문에 다음 자기 차례에 칠 수 없는 유닛(속박·위치 모름)의 기회를 0으로 본다
        /// (설계 GF5, 계획 TP-7). 걸음 벌점은 그대로다: 닿는 대상이 있던 유닛은 벌점도 0이다.
        /// </param>
        internal (double gain, double penalty) Opportunity(CombatCommandInput board, Owner side, bool hazards = true)
        {
            var targets = Targets(board, side);
            if (targets.Count == 0) return (0.0, 0.0);
            double gain = 0.0, penalty = 0.0;
            bool pooled = Style.PooledChance;
            var incoming = pooled ? new Dictionary<long, (PlannerTarget target, int damage)>() : null;
            Dictionary<CellCoord, int> field = null;
            bool reads = hazards && side == Owner.Enemy && Hazards != null;
            foreach (var unit in Living(board, side))
            {
                var (target, damage, value) = BestStrike(board, unit, targets, own: true);
                if (target.HasValue)
                {
                    if (reads && Hazards.LosesNextStrike(board, unit)) continue;
                    if (pooled)
                    {
                        long key = target.Value.Key;
                        incoming[key] = incoming.TryGetValue(key, out var sum) ? (sum.target, sum.damage + damage) : (target.Value, damage);
                    }
                    else gain += value;
                    continue;
                }
                field ??= DistanceField(board, StepTargets(board, side));
                penalty += Style.StepPenalty * Beyond(unit, field);
            }
            if (pooled) gain = incoming.Values.Sum(pair => Loss(pair.target, pair.damage));
            return (gain, penalty);
        }

        /// <summary>대상 옆 칸까지 걸음 중 이동·사거리로 못 메우는 만큼(시뮬레이터 거리 벌점과 같은 식). 길이 없으면 0.</summary>
        internal static int Beyond(CharacterCombatFacts unit, IReadOnlyDictionary<CellCoord, int> field)
        {
            if (!field.TryGetValue(unit.Anchor.Value, out var steps)) return 0;
            return Math.Max(0, steps - unit.Stats.MoveRange - Math.Max(0, unit.Stats.AppointRange - 1));
        }

        /// <summary>
        /// 대상 옆 칸까지 걷는 거리(유닛은 지나간다고 봄, 벽·낭떠러지·구조물은 못 지남).
        /// 답은 열쇠만으로 정해진다(여러 코어 설계 MC2): 열쇠 = 출발 칸들 + 그 판에서 걸어 들어갈 수 없는 칸 집합의 번호.
        /// 2026-12-02 전의 열쇠는 출발 칸들 + 살아 있는 구조물 수여서, 계획 안에서 지형이 바뀌면(약한 지반이 무너짐)
        /// 처음 물은 판의 지형으로 만든 표를 다른 판이 받았다.
        /// </summary>
        internal Dictionary<CellCoord, int> DistanceField(CombatCommandInput board, IReadOnlyList<PlannerTarget> targets)
        {
            var sources = new SortedSet<(int x, int y)>();
            foreach (var target in targets)
                foreach (var c in target.Cells)
                {
                    sources.Add((c.X + 1, c.Y));
                    sources.Add((c.X - 1, c.Y));
                    sources.Add((c.X, c.Y + 1));
                    sources.Add((c.X, c.Y - 1));
                }
            var closed = Closed(board, out int closedId);
            string key = string.Join(";", sources.Select(s => s.x + "," + s.y)) + "#" + closedId;
            if (_fields.TryGetValue(key, out var cached)) return cached;
            bool Open(CellCoord cell) => board.State.IsInside(cell) && !closed.Contains(cell);
            var distances = new Dictionary<CellCoord, int>();
            var queue = new Queue<CellCoord>();
            foreach (var (x, y) in sources)
            {
                var cell = new CellCoord(x, y);
                if (!Open(cell)) continue;
                distances[cell] = 0;
                queue.Enqueue(cell);
            }
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                foreach (var (dx, dy) in Steps)
                {
                    var next = new CellCoord(cell.X + dx, cell.Y + dy);
                    if (distances.ContainsKey(next) || !Open(next)) continue;
                    distances[next] = distances[cell] + 1;
                    queue.Enqueue(next);
                }
            }
            _fields.Add(key, distances);
            return distances;
        }

        /// <summary>
        /// 그 판에서 걸어 들어갈 수 없는 칸: 살아 있는 구조물의 칸 + 벽 + 받침 없는 낭떠러지. 벽·낭떠러지는 칸 하나 판정
        /// <see cref="EnvironmentTerrainRules.BlocksVoluntaryEntry"/>와 같은 규칙의 전체 나열(<see cref="EnvironmentTerrainRules.VoluntaryBlockedCellSteps"/>)이다.
        /// 번호는 같은 집합이면 같다(이 평가기 안에서 처음 본 순서). 같은 판을 이어서 물으면 다시 만들지 않는다.
        /// </summary>
        private HashSet<CellCoord> Closed(CombatCommandInput board, out int id)
        {
            if (ReferenceEquals(board.State, _closedState) && ReferenceEquals(board.EnvironmentBindings, _closedBindings))
            {
                id = _closedId;
                return _closed;
            }
            var cells = new HashSet<CellCoord>();
            foreach (var structure in board.State.Structures)
                if (!structure.IsDestroyed)
                    foreach (var cell in structure.OccupiedCells) cells.Add(cell);
            foreach (var cell in EnvironmentTerrainRules.VoluntaryBlockedCellSteps(board.State.Environment, board.EnvironmentBindings))
                if (cell.HasValue) cells.Add(cell.Value);
            string signature = string.Join(";", cells.OrderBy(c => c.Y).ThenBy(c => c.X).Select(c => c.X + "," + c.Y));
            if (!_closedIds.TryGetValue(signature, out id)) _closedIds.Add(signature, id = _closedIds.Count);
            _closedState = board.State;
            _closedBindings = board.EnvironmentBindings;
            _closed = cells;
            _closedId = id;
            return cells;
        }

        private static readonly (int dx, int dy)[] Steps = { (0, 1), (1, 0), (0, -1), (-1, 0) };

        // ---------------------------------------------------------------- 승리 대상 노림 G1
        /// <summary>적이 잡으면 이기는 것: 플레이어 메인(필드에 산 것).</summary>
        internal static List<PlannerTarget> WinTargets(CombatCommandInput board) =>
            Living(board, Owner.Player).Where(IsMain).Select(c => new PlannerTarget(c)).ToList();

        /// <summary>승리 대상 가치. 최대 HP 기준으로 고정한다(다쳐도 끌림이 줄지 않게).</summary>
        internal double WinValue(PlannerTarget target) =>
            (double)target.Unit.Stats.EffectiveAttackPower * target.Unit.Health.MaxHealth * Style.MainWeight;

        /// <summary>그 유닛이 cell에 있을 때 승리 대상까지 모자란 걸음. 다음 턴에 칠 수 있으면 0. 공격할 수 없는 종류·길 없는 칸도 0.</summary>
        internal int GoalSteps(CombatCommandInput board, CharacterCombatFacts unit, CellCoord cell, IReadOnlyList<PlannerTarget> targets)
        {
            if (targets.Count == 0 || !UnitBehaviorRules.CanBasicAttack(board, unit)) return 0;
            var reach = Reach(unit, cell, ForgetsHaboobForChance);
            foreach (var target in targets)
                if (target.Cells.Any(c => reach.TryGetValue(c, out var percent) && percent > 0)) return 0;
            var field = DistanceField(board, targets);
            if (!field.TryGetValue(cell, out var steps)) return 0;
            return Math.Max(0, steps - unit.Stats.MoveRange - Math.Max(0, unit.Stats.AppointRange - 1));
        }

        /// <summary>G1의 유닛 하나 몫(빼는 점수, 0 이상). 판 평가와 빠른 이동 점수가 함께 부른다.</summary>
        internal double GoalPenalty(CombatCommandInput board, CharacterCombatFacts unit, CellCoord cell, IReadOnlyList<PlannerTarget> targets)
        {
            if (Style.GoalStepPercent <= 0 || targets.Count == 0) return 0.0;
            int steps = GoalSteps(board, unit, cell, targets);
            if (steps == 0) return 0.0;
            double reference = targets.Max(WinValue);
            return Style.GoalStepPercent * reference / 100 * steps;
        }

        internal double GoalTerm(CombatCommandInput board)
        {
            var targets = WinTargets(board);
            if (targets.Count == 0) return 0.0;
            return -Living(board, Owner.Enemy).Sum(unit => GoalPenalty(board, unit, unit.Anchor.Value, targets));
        }

        // ---------------------------------------------------------------- 합
        /// <summary>끝난 판의 값(적 입장). 플레이어 패배 = 적 승리.</summary>
        internal static double Terminal(StageOutcome outcome) =>
            outcome == StageOutcome.Defeat ? EnemyTurnPlannerConfig.Win : -EnemyTurnPlannerConfig.Win;

        /// <summary>적 입장의 빠른 V.</summary>
        /// <param name="hazards">
        /// 기믹 손실 항을 뺄지. 한 턴 더 본 끝 판은 예보의 두 경계를 엔진으로 이미 지난 판이라 끈다(두 번 세지 않게, 설계 GF6).
        /// </param>
        internal double Value(PlannerState state, bool hazards = true)
        {
            Evaluations++;
            if (state.IsEnded) return Terminal(state.Outcome);
            var board = state.Input;
            double total = Assets(board, Owner.Enemy) - Assets(board, Owner.Player);
            total -= Style.Fear * Risk(board, Owner.Enemy);
            var (gain, penalty) = Opportunity(board, Owner.Enemy, hazards);
            total += Style.Opportunity * gain - penalty;
            if (hazards && Hazards != null) total -= HazardLoss(board);
            return total + GoalTerm(board);
        }

        /// <summary>
        /// 기믹 손실 항(설계 GF3): 그 판에서 필드에 산 우리 유닛마다, 지금 칸에 서 있으면 이번 적 턴 끝과 다음 플레이어 턴 끝의 기믹으로
        /// 잃는 자산의 합 × 기믹 손실 무게. 자산으로 바꾸는 식은 <see cref="Loss(PlannerTarget, double)"/> 하나다. 예보가 없으면 0.
        /// </summary>
        internal double HazardLoss(CombatCommandInput board)
        {
            if (Hazards == null) return 0.0;
            double total = 0.0;
            foreach (var unit in Living(board, Owner.Enemy))
                total += Loss(new PlannerTarget(unit), Hazards.ScoredLoss(board, unit));
            return Hazards.Weight * total;
        }

        /// <summary>
        /// 이동만 하는 후보를 엔진 없이 빠르게: 그 칸에서의 다음 턴 기회 − 겁 × 그 칸에서 맞을 피해 − 그 칸의 G1 몫.
        /// 시뮬레이터 <c>_quick_move_score</c>와 같은 식.
        /// </summary>
        internal double QuickMoveScore(CombatCommandInput board, CharacterCombatFacts unit, CellCoord destination)
        {
            var moved = CombatMovementCalculator.MoveTo(unit, destination);
            var targets = Targets(board, Owner.Enemy);
            double gain = BestStrike(board, moved, targets, own: true).value;
            int danger = 0;
            var self = new PlannerTarget(moved);
            foreach (var attacker in Living(board, Owner.Player))
            {
                if (!CanStrike(board, attacker, own: false)) continue;
                if (!Reach(attacker, attacker.Anchor.Value, ForgetsHaboobForRisk).TryGetValue(destination, out var percent) ||
                    percent <= 0) continue;
                danger += Estimate(board, attacker, self, percent);
            }
            double loss = (double)Math.Min(danger, unit.Health.CurrentHealth) * unit.Stats.EffectiveAttackPower *
                (IsMain(unit) ? Style.MainWeight : 1.0);
            if (gain == 0)
            {
                // 거리 대상은 판 값(Opportunity)과 같은 것: 걸음 벌점 대상 고정을 켜면 이번 계획에서 잡은 상대의 칸도 남는다.
                var field = DistanceField(board, StepTargets(board, Owner.Enemy));
                gain = -Style.StepPenalty * (field.TryGetValue(destination, out var steps) ? steps : 99);
            }
            // 그 칸에서 기믹 때문에 다음 차례에 칠 수 없으면 그 칸의 기회는 0이다(설계 GF5, 계획 TP-6). 걸음 벌점 갈래는 그대로다.
            else if (Hazards != null && Hazards.LosesNextStrikeAt(moved, destination)) gain = 0;
            double score = Style.Opportunity * gain - Style.Fear * loss;
            // 도착 칸의 기믹 손실(설계 GF4): 판 값과 같은 무게·같은 식. 다른 유닛은 계획 시작 판의 자리에 있다고 본다.
            if (Hazards != null) score -= Hazards.Weight * Loss(self, Hazards.ScoredLossAt(moved, destination));
            return score - GoalPenalty(board, moved, destination, WinTargets(board));
        }
    }
}
