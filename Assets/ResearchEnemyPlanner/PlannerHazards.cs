using System;
using System.Collections.Generic;
using System.Diagnostics;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyPlanner
{
    /// <summary>
    /// 계획 하나가 쓰는 기믹 경고 읽기(LLMTest/docs/2026-12-01-planner-gimmick-forecast-design.md GF1·GF2).
    /// 게임 AI와 같은 공통 위험 예보(<see cref="StageHazardForecast"/>) 하나를 계획의 시작 판에서 만들고, 유닛이 어느 칸에 서면 무엇을
    /// 잃는지를 묻는다. 기믹 규칙·기믹 상태는 직접 읽지 않는다. 예보의 범위는 이번 적 턴 끝과 다음 플레이어 턴 끝이다.
    /// 일꾼 묶음마다 하나씩 만들고 한 번에 한 스레드만 쓴다(계획 TP-10, 여러 코어 설계 MC1): 예보 객체와 착지 기억 안에 바뀌는 상태가 있어
    /// 여러 스레드가 함께 쓸 수 없다. 같은 시작 판에서 만들므로 묶음마다 답은 같다.
    /// 예외는 거르지 않는다: 계획이 실패로 끝나 게임 AI가 그 결정을 고른다(TP-11).
    /// </summary>
    internal sealed class PlannerHazards
    {
        private readonly CombatCommandInput _root;
        private readonly StageHazardForecast _forecast;
        private readonly HazardLandingMemo _landings;
        // 마지막으로 물은 (유닛 사실, 칸)의 답 하나(여러 코어 설계 MC2). 빠른 이동 점수가 같은 유닛 사실로 두 번 묻는 것을 한 번으로 줄인다.
        private CharacterCombatFacts _cellUnit;
        private CellCoord _cellAt;
        private HazardExposure _cellExposure;
        private readonly Stopwatch _watch;
        private CombatCommandInput _board;
        private Dictionary<long, HazardExposure> _exposures;
        private bool _boardEnds;
        private bool? _rootEnds;

        /// <summary>판 값에서 손실에 곱하는 값(<see cref="Contracts.Combat.EnemyAi.EnemyTurnPlannerStyle.HazardWeight"/>).</summary>
        internal double Weight { get; }
        /// <summary>예보 사실 수(진단).</summary>
        internal int FactCount => _forecast.Facts.Count;
        /// <summary>예보에 물은 수(진단). 기억한 답을 쓴 것은 세지 않는다.</summary>
        internal int Queries { get; private set; }
        /// <summary>기억한 답을 쓴 수(진단).</summary>
        internal int MemoHits { get; private set; }
        /// <summary>예보를 만들고 묻는 데 쓴 시간(밀리초, 진단).</summary>
        internal double Milliseconds => _watch.Elapsed.TotalMilliseconds;

        private PlannerHazards(CombatCommandInput root, StageHazardForecast forecast, HazardLandingMemo landings, double weight,
            Stopwatch watch)
        {
            _root = root;
            _forecast = forecast;
            _landings = landings;
            Weight = weight;
            _watch = watch;
        }

        /// <summary>
        /// 시작 판(공정 입력, 적 차례)에서 예보를 만든다. 무게가 0이거나 예보가 비어 있으면 null이다(계획 TP-2).
        /// 빈 예보 = 예보 사실이 0개이고 적이 보는 턴 종료 지형(분기공·모래지옥)도 없는 판. 그런 판에서는 어느 유닛·어느 칸의 답도 손실 0이다.
        /// </summary>
        internal static PlannerHazards Create(CombatCommandInput root, double weight)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            if (weight <= 0) return null;
            var watch = Stopwatch.StartNew();
            StageHazardForecast forecast;
            using (var builder = new StageHazardForecast.Builder(root))
            {
                while (!builder.IsComplete) builder.Step();
                forecast = builder.Build();
            }
            if (forecast.Facts.Count == 0 && TurnEndTerrainForecast.Observe(root) == null) return null;
            // 날림(토네이도 등)이 있으면 착지 계산의 기본 집합을 계획마다 한 번 만들어 둔다. 빠진 착지 결과는 물을 때 계산된다.
            HazardLandingMemo landings = null;
            if (forecast.HasRelocation)
            {
                landings = new HazardLandingMemo(root, counting: false);
                foreach (var _ in forecast.PrepareBaseSteps(landings)) { }
            }
            watch.Stop();
            return new PlannerHazards(root, forecast, landings, weight, watch);
        }

        /// <summary>
        /// 그 판의 필드에 산 우리(적) 유닛마다 지금 칸의 노출을 묻는다(열쇠 = 개체 번호). 행동 뒤 판을 예보에 넘겨, 다른 유닛의 배치가
        /// 필요한 평가(승패 대상, 턴 종료 지형, 착지)가 그 판을 보게 한다. 경로는 비운다: 이동 도중의 효과는 엔진이 이미 정산했다(GF3).
        /// 같은 판을 다시 물으면 앞의 답을 돌려준다(계획 TP-3: 손실 항과 기회 항이 함께 쓴다).
        /// </summary>
        internal IReadOnlyDictionary<long, HazardExposure> Exposures(CombatCommandInput board)
        {
            if (board == null) throw new ArgumentNullException(nameof(board));
            if (ReferenceEquals(board, _board)) return _exposures;
            var result = new Dictionary<long, HazardExposure>();
            var world = ReferenceEquals(board, _root) ? null : board;
            _watch.Start();
            try
            {
                foreach (var unit in PlannerEvaluator.Living(board, Owner.Enemy))
                {
                    Queries++;
                    result[unit.EntityId.Value] = _forecast.Evaluate(unit, Array.Empty<CellCoord>(), unit.Anchor.Value,
                        projectedWorld: world, landings: _landings);
                }
            }
            finally
            {
                _watch.Stop();
            }
            _boardEnds = StageEnds(board, world);
            _board = board;
            _exposures = result;
            return result;
        }

        /// <summary>
        /// 그 판에서 unit(우리 유닛)이 지금 칸에 서 있을 때 기믹으로 잃는 체력이다(점수용 손실: 날림 뒤는 착지 기대값, 그 밖은 가능한
        /// 가장 큰 손실 — 게임 AI의 점수와 같은 값, 설계 Q-GF3 A). 판 값의 손실 항이 부른다. 예보 형식은 평가기에 드러내지 않는다.
        /// </summary>
        internal double ScoredLoss(CombatCommandInput board, CharacterCombatFacts unit) =>
            Exposures(board).TryGetValue(unit.EntityId.Value, out var exposure) ? Scored(exposure) : 0.0;

        /// <summary>시작 판 기준으로 unit이 cell에 서 있을 때 기믹으로 잃는 체력이다(이동만 후보의 빠른 점수용, <see cref="AtCell"/>).</summary>
        internal double ScoredLossAt(CharacterCombatFacts unit, CellCoord cell) => Scored(AtCell(unit, cell));

        /// <summary>
        /// 그 판에서 unit(우리 유닛)이 다음 자기 차례에 칠 수 없다고 볼지(설계 GF5, 계획 TP-7 정정): 다음 기회에 속박되거나, 예보가
        /// 다음 공격을 예상할 수 없다고 답한 때(날려 위치를 모름 등 — 게임 AI가 다음 턴 공격 예상을 끄는 규칙과 같다).
        /// 다만 예보 범위 안에서 메인·목표 대상이 기믹으로 확실히 죽어 전투가 끝나는 판이면 늘 false다. 예보는 그때 "다음 기회 없음"을
        /// 모든 유닛에 붙이는데, 계획 AI는 그 승패를 값으로 세지 않으므로(설계 GF9) 그대로 쓰면 메인을 기믹에서 구하는 계획이 좋아 보인다.
        /// </summary>
        internal bool LosesNextStrike(CombatCommandInput board, CharacterCombatFacts unit)
        {
            var exposures = Exposures(board);
            return !_boardEnds && exposures.TryGetValue(unit.EntityId.Value, out var exposure) && Loses(exposure);
        }

        /// <summary>시작 판 기준으로 unit이 cell에 서 있을 때 다음 자기 차례에 칠 수 없다고 볼지(이동만 후보의 빠른 점수용).</summary>
        internal bool LosesNextStrikeAt(CharacterCombatFacts unit, CellCoord cell) => !RootStageEnds && Loses(AtCell(unit, cell));

        /// <summary>시작 판에서 전투가 기믹으로 끝나는지(진단·빠른 점수용). 계획 하나 동안 한 번 묻는다.</summary>
        internal bool RootStageEnds => _rootEnds ??= StageEnds(_root, null);

        /// <summary>
        /// 하붑 구름이 (완료 진영 누계 + offset) 경계까지 옮겨 갈 수 있어, 그 뒤의 공격에서 누구를 지정할 수 있는지 모르는지(기믹 경고 읽기
        /// 계획 TP-18). 예보의 지정 제약 답(<see cref="StageHazardForecast.CanDesignateAt"/>)이 모름이면 참이다. offset 1 = 이번 적 턴 끝(플레이어의
        /// 다음 공격 앞), 2 = 다음 플레이어 턴 끝(우리의 다음 공격 앞). 구름이 없거나 옮겨 가지 않으면 거짓이다.
        /// </summary>
        internal bool ForgetsHaboob(int offset)
        {
            if (offset < 1 || offset > 2) throw new ArgumentOutOfRangeException(nameof(offset));
            long boundary = _root.State.Turn.CompletedControllerTurnCount + offset;
            return _forecast.CanDesignateAt(CellCoord.Zero, CellCoord.Zero, boundary) == null;
        }

        private static bool Loses(HazardExposure exposure) =>
            exposure.AdditionalBindAtNextOpportunity || !exposure.AllowsNextStrikeEstimate;

        /// <summary>
        /// 예보 범위 안에서 그 판의 메인(또는 지정 목표 대상)이 기믹으로 확실히 죽어 전투가 끝나는지. 예보 안의 같은 판정
        /// (StageHazardForecast.TerminalCutoffs의 확정 경계)과 같은 뜻: 확정 손실이 남은 체력 이상이고 버텨 내지 않음.
        /// </summary>
        private bool StageEnds(CombatCommandInput board, CombatCommandInput world)
        {
            var kind = board.State.Objective.Kind;
            var target = board.State.Objective.TargetEntityId;
            _watch.Start();
            try
            {
                foreach (var unit in board.Characters)
                {
                    bool isMain = unit.OwnershipRole == CharacterOwnershipRole.Main;
                    if (!isMain && unit.EntityId != target) continue;
                    if (!PlannerEvaluator.OnField(unit) || !BattleOutcomeCalculator.Resolve(isMain, !isMain, kind).IsStageEnded) continue;
                    Queries++;
                    var exposure = _forecast.Evaluate(unit, Array.Empty<CellCoord>(), unit.Anchor.Value, projectedWorld: world,
                        landings: _landings);
                    if (exposure.KnownHpLoss >= unit.Health.CurrentHealth && !exposure.SurvivesLethalLoss) return true;
                }
                return false;
            }
            finally
            {
                _watch.Stop();
            }
        }

        private static double Scored(HazardExposure exposure) =>
            (double)exposure.ScoredHpLoss.Numerator / exposure.ScoredHpLoss.Denominator;

        /// <summary>
        /// 시작 판 기준으로, 그 유닛이 cell에 서 있을 때의 노출이다(이동만 후보의 빠른 점수용, 계획 TP-6). 다른 유닛은 시작 판의 자리에
        /// 있다고 본다. unit은 이미 cell로 옮긴 사실이어야 한다. 같은 유닛 사실(같은 객체)·같은 칸을 이어서 물으면 앞의 답을 돌려준다.
        /// 2026-12-02 전에는 계획 하나 동안 (개체, 칸, 남은 체력)으로 기억했다. 예보는 유닛의 상태(속박·재구성 등)도 읽으므로, 그 열쇠가
        /// 같아도 상태가 다른 판에서는 처음 물은 판의 답이 나갔다. 일꾼마다 기억을 따로 두면 처음 묻는 판이 달라지므로 고쳤다(여러 코어 설계 MC2).
        /// </summary>
        internal HazardExposure AtCell(CharacterCombatFacts unit, CellCoord cell)
        {
            if (unit == null) throw new ArgumentNullException(nameof(unit));
            if (ReferenceEquals(unit, _cellUnit) && cell == _cellAt)
            {
                MemoHits++;
                return _cellExposure;
            }
            HazardExposure known;
            Queries++;
            _watch.Start();
            try
            {
                known = _forecast.Evaluate(unit, Array.Empty<CellCoord>(), cell, landings: _landings);
            }
            finally
            {
                _watch.Stop();
            }
            _cellUnit = unit;
            _cellAt = cell;
            _cellExposure = known;
            return known;
        }
    }
}
