using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Selection
{
    /// <summary>선택 읽기와 화면 좌표·유닛 ID의 선택 입력, 결과에 따른 선택 갱신을 제공합니다.</summary>
    internal interface ICombatUnitInspection
    {
        ICombatSelectionReader Selection { get; }
        /// <summary>고른 아군의 기본 공격 지정 방식입니다. 게시된 방식이 없으면 null입니다.</summary>
        TargetingMethodSpec ReadSelectedAttackMethod(long queryRevision);
        bool TryPickInspection(float screenX, float screenY, out CellCoord? cell, out EntityId entity);
        /// <summary>정보 대상을 선택합니다. 포인터 입력으로 선택했을 때 fromInput이 참입니다.</summary>
        void InspectUnit(EntityId entity, bool fromInput);

        /// <summary>필드에 표시된 아군을 선택하고 정보창을 갱신합니다.</summary>
        bool TrySelectActor(EntityId actor);

        /// <summary>현재 정보 선택을 해제하고 표시를 갱신합니다.</summary>
        void Deselect();

        /// <summary>결과 연출 뒤 최종 표시를 그리기 전에 선택 상태만 갱신합니다.</summary>
        void ApplyResult(CombatResult result);
    }
}
