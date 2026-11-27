using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Traits.Rules
{
    /// <summary>
    /// 특성 규칙이다. 구현은 인스턴스 상태(필드·자동 속성 저장소)를 갖지 않는다.
    /// <c>TraitRegistry.CreateDefault</c>가 등록마다 규칙 인스턴스 하나를 모든 전투·유닛에 공유하므로,
    /// 유닛별 값은 정의(<c>TraitDefinition</c>)에, 변하는 값은 런타임 상태(<c>TraitRuntimeState</c>)에 둔다.
    /// <c>TraitRegistrySharingTests</c>가 이 약속을 검사한다.
    /// </summary>
    internal interface ICombatTraitRule
    {
        TraitKey Key { get; }
    }
}