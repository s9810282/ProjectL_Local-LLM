using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyTactical
{
    /// <summary>
    /// 세션 하나가 쓰는 기믹 경고 읽기(LLMTest/docs/2026-12-08-tac-core-port-design.md §12). 시뮬레이터에는 없고 게임 쪽 판에만 있다.
    /// 게임 AI와 같은 공통 위험 예보(<see cref="StageHazardForecast"/>)를 세션의 판에서 한 번 만들고, 유닛이 어느 칸으로 가면 기믹으로
    /// 무엇을 잃는지 묻는다. 기믹 규칙 · 기믹 상태는 직접 읽지 않는다. 예보의 범위는 이번 적 턴 끝과 다음 플레이어 턴 끝이다.
    /// 예외는 거르지 않는다: 그 결정은 지금 게임 AI로 넘어간다(설계 FP9).
    /// </summary>
    internal sealed class TacHazards
    {
        private readonly StageHazardForecast _forecast;
        private readonly HazardLandingMemo _landings;

        /// <summary>이 세션에서 물은 후보 칸 가운데 기믹 손실이 있는 칸 수(기록의 gimmick.cells).</summary>
        internal int Cells { get; private set; }
        /// <summary>그 가운데 확실히 죽는 칸 수(기록의 gimmick.doomed).</summary>
        internal int Doomed { get; private set; }

        private TacHazards(StageHazardForecast forecast, HazardLandingMemo landings)
        {
            _forecast = forecast;
            _landings = landings;
        }

        /// <summary>
        /// 세션의 판에서 예보를 만든다. 스위치(<see cref="TacValues.ReadHazards"/>)가 꺼져 있거나 예보가 비어 있으면 null이다.
        /// 빈 예보 = 예보 사실이 0개이고 턴 종료 지형(분기공 · 모래지옥)도 없는 판. 그런 판에서는 어느 칸의 답도 손실 0이다
        /// (계획 AI의 <c>PlannerHazards.Create</c>와 같은 판정).
        /// </summary>
        internal static TacHazards Create(CombatCommandInput input)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (!TacValues.ReadHazards) return null;
            StageHazardForecast forecast;
            using (var builder = new StageHazardForecast.Builder(input))
            {
                while (!builder.IsComplete) builder.Step();
                forecast = builder.Build();
            }
            if (forecast.Facts.Count == 0 && TurnEndTerrainForecast.Observe(input) == null) return null;
            // 날림(토네이도 등)이 있으면 착지 계산의 기본 집합을 세션마다 한 번 만들어 둔다. 빠진 착지 결과는 물을 때 계산된다.
            HazardLandingMemo landings = null;
            if (forecast.HasRelocation)
            {
                landings = new HazardLandingMemo(input, counting: false);
                foreach (var _ in forecast.PrepareBaseSteps(landings)) { }
            }
            return new TacHazards(forecast, landings);
        }

        /// <summary>
        /// unit이 path를 따라 cell로 갔을 때(제자리면 path는 null) 기믹으로 잃는 것. 게임 AI의 치명 착지 판정과 같은 꼴로 묻는다:
        /// 움직이기 전의 유닛, 경로, 끝 칸. 이동 도중의 진입 효과도 예보가 센다.
        /// value = 잃는 유닛 값 ‰(체력 몫 × 점수용 손실 + 쓰러지면 살아 있음 몫), lost = 점수용 손실(최대 체력의 ‰),
        /// doomed = 확실히 죽는다(게임 AI의 <see cref="EnemyActionCandidates.IsCertainLethal"/>).
        /// 점수용 손실은 게임 AI의 점수와 같은 값이다(날림 뒤는 착지 기대값, 그 밖은 가능한 가장 큰 손실).
        /// </summary>
        internal (int value, int lost, bool doomed) At(CharacterCombatFacts unit, MovementPath path, CellCoord cell)
        {
            if (unit == null) throw new ArgumentNullException(nameof(unit));
            IReadOnlyList<CellCoord> steps = path == null ? Array.Empty<CellCoord>() : path.Cells;
            var exposure = _forecast.Evaluate(unit, steps, cell, landings: _landings);
            int hp = unit.Health.CurrentHealth, max = unit.Health.MaxHealth;
            bool doomed = EnemyActionCandidates.IsCertainLethal(hp, exposure, false);
            long permille = EnemyUtilityScorer.LossPermille(exposure.ScoredHpLoss, hp, max);
            bool falls = doomed || (!exposure.SurvivesLethalLoss && hp > 0 &&
                exposure.ScoredHpLoss.CompareTo(HazardLoss.Of(hp)) >= 0);
            int value = (int)(TacValues.HealthShare * permille / 1000) + (falls ? TacValues.AliveShare : 0);
            if (value > 0 || doomed) Cells++;
            if (doomed) Doomed++;
            return (value, (int)permille, doomed);
        }
    }
}
