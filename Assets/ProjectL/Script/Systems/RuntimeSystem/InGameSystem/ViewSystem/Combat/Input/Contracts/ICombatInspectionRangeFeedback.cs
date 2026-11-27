using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Contracts
{
    /// <summary>
    /// 정보창이 고른 유닛의 범위 답을 입력이 표시에 넘기는 좁은 입구입니다(보스 패턴 정보창 설계 BI10). 구현은 선택 표시(<c>CombatSelectionDisplay</c>)입니다.
    /// 답을 묻고 판·유닛을 대조하는 것은 입력(<c>CombatSelectedUnitRangeRequest</c>)이 하고, 표시는 받은 답을 그리기만 합니다.
    /// </summary>
    /// <remarks>표시가 해제된 뒤에는 고른 유닛이 늘 비어 있고 넘긴 답을 무시합니다(D9).</remarks>
    internal interface ICombatInspectionRangeFeedback
    {
        /// <summary>정보창이 고른 캐릭터입니다(적 포함). 고른 것이 없거나 구조물이면 <see cref="EntityId.Empty"/>입니다(계획 TP-19).</summary>
        EntityId InspectedCharacterId { get; }

        /// <summary>고른 유닛의 범위 답을 넘깁니다. 정보창에 보이는 것(1장 음파 보스 패턴)이 바뀌면 정보창을 다시 그립니다.</summary>
        void ShowRangeAnswer(UnitAttackRangeResult answer);

        /// <summary>넘긴 답을 지웁니다(고른 유닛·전투·조회 판이 바뀜). 정보창에 그 답의 내용이 보였으면 다시 그립니다.</summary>
        void ClearRangeAnswer();
    }
}
