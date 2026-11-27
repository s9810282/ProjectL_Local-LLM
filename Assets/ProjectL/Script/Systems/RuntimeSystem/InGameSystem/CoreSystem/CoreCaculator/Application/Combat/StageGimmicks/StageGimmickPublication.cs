using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks
{
    /// <summary>
    /// Buffer가 전투 결과를 게시하기 전에 부르는 기믹 근거 검증의 입구다. 어떤 기믹이 검증기를 가지는지는
    /// 기믹 규칙의 <see cref="IStageGimmickPublicationRule"/> 선언이 정하고, Buffer는 이 함수 하나만 안다.
    /// </summary>
    public static class StageGimmickPublication
    {
        public static void Validate(CombatCommandTransition transition, IReadOnlyList<CharacterCombatFacts> preparedCharacters) =>
            StageGimmickComposition.ValidatePublication(transition, preparedCharacters);
    }
}
