namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.Artifact.Item
{
    /// <summary>
    /// 드롭 이펙트를 내는 기준 시점입니다. Drop 애니메이션 위의 순간이며, 이펙트 자체의 준비·사라짐이 아닙니다(아티팩트 Drop·Idle 설계 §3.2).
    /// 이펙트는 이 순간 + 지연(초)에 나오고, 사라지는 때는 파티클이 스스로 정합니다.
    /// </summary>
    /// <remarks>기본값이 <see cref="Start"/>라 새 항목은 바로 "Drop 시작"입니다(계획 TP-2). 에셋이 번호로 저장하므로 새 값은 끝에만 더합니다.</remarks>
    internal enum ArtifactDropEffectAnchor
    {
        /// <summary>Drop 애니메이션이 시작하는 순간입니다(클립 0초).</summary>
        Start = 0,

        /// <summary>Drop 클립에 찍은 <c>ClipEvent</c> 이벤트의 순간입니다(예: 판에 닿는 프레임). Drop 클립과 그 이벤트가 있어야 합니다.</summary>
        Event = 1,

        /// <summary>Drop 클립이 끝나는 순간입니다(클립 길이). Drop 클립이 없으면 시작과 같은 0초입니다.</summary>
        End = 2,
    }
}
