using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Movement;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>사슬 사건이 필드에 경고를 표시하거나 뻗기·회수 조각을 얻는 창구입니다.</summary>
    internal interface ICombatLavaChainField
    {
        void ShowState(LavaChainGimmickState state, FieldGridMapper mapper);
        ICombatPresentationPiece CreateMove(CombatLavaChainEvent chain, FieldGridMapper mapper,
            CombatLavaChainContactEvent contact, CombatBody? recipient);
        void EndMotion();
    }
}
