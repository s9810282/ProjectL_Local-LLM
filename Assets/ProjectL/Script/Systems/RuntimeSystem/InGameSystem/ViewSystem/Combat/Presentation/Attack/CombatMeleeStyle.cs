using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Attack
{
    /// <summary>
    /// 근접 공격입니다(View 3라운드 W8). 투사체·궤적이 없고, 출처 발사를 하지 않습니다(클립 공격의 해제 조각으로 맞음).
    /// </summary>
    internal sealed class CombatMeleeStyle : CombatDirectAttackStyle
    {
        internal override CombatAttackPresentationKind Kind => CombatAttackPresentationKind.Melee;
    }
}
