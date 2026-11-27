using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks
{
    /// <summary>다른 기믹의 최초 점유를 포함한 보드에서 시작 배치와 첫 경고를 정하는 규칙이다.</summary>
    internal interface IAssembledBoardGimmickRule
    {
        StageGimmickState InitializeOnBoard(CombatCommandState state, EnvironmentSemanticBindings bindings,
            CellCoord? tailCell, StageGimmickSpec definition, StageGimmickId id, ref uint randomState);
    }

    internal interface IStageGimmickRule
    {
        StageGimmickKey Key { get; }
        bool RunsAt(StageGimmickBoundaryPhase phase);

        /// <summary>호출자의 지역 난수만 진행시키며, 상태가 없는 기믹은 null을 반환합니다.</summary>
        StageGimmickState Initialize(CombatCommandState initialState, StageGimmickSpec definition,
            StageGimmickId id, ref uint randomState);

        IEnumerator<HazardCellFact?> EnumerateForecast(CombatCommandInput input, StageGimmickSpec definition,
            StageGimmickId id, long lastBoundaryCount);

        /// <summary>이 규칙의 예보가 공통 읽기 집합 밖에서 읽는 사실의 값 비교용 사본이다. 없으면 null이다.</summary>
        object CaptureForecastReads(CombatCommandInput input, StageGimmickSpec definition, StageGimmickId id);

        CombatCommandTransition TryAdvance(CombatCommandInput input, StageGimmickSpec definition,
            StageGimmickId id, StageGimmickBoundary? boundary);
    }

    /// <summary>
    /// 결과를 Buffer에 게시하기 전에 이 기믹의 근거를 다시 계산해 검증하는 기믹이다.
    /// Buffer는 <see cref="StageGimmickPublication.Validate"/> 하나만 부르고 개별 검증기를 알지 않는다.
    /// 새 기믹은 검증기를 이 선언으로만 연결한다(설계 B3, 2026-11-22).
    /// </summary>
    internal interface IStageGimmickPublicationRule
    {
        void ValidatePublication(CombatCommandTransition transition, IReadOnlyList<CharacterCombatFacts> preparedCharacters);
    }

    /// <summary>
    /// 점유는 아니지만 Nexus 증원이 피해야 하는 범위를 가진 기믹이다(하부브 구름·토네이도 범위).
    /// 확정 점유 칸은 공통 점유 규칙이 따로 빼므로 여기에 넣지 않는다.
    /// </summary>
    internal interface IStageGimmickReinforcementRule
    {
        void AddReinforcementAvoidCells(CombatCommandInput input, StageGimmickState state, ISet<CellCoord> cells);
    }

    /// <summary>
    /// 유닛이 칸에 도착한 순간(일반·강제 이동, 합법 배치)에 반응하는 기믹이다.
    /// </summary>
    internal interface IStageGimmickEntryRule
    {
        /// <summary>도착자의 현재 투영 사실을 읽어 효과를 적용한다. 반응이 없으면 아무것도 바꾸지 않는다.</summary>
        void ApplyEntry(MovementProjection projection, StageGimmickSpec definition, StageGimmickId id, EntityId arriver);
    }
}
