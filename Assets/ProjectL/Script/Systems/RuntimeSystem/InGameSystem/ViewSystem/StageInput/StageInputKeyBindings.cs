using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.InputSystem.Configuration;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.InputSystem.View;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.StageInput
{
    /// <summary>
    /// 스테이지 입력의 키 설정 대상과 충돌 그룹입니다. 물리 키는 입력 에셋이 소유합니다.
    /// 충돌 그룹은 같은 때 켜지는 맵끼리 묶습니다. 배치 맵과 전투 맵은 함께 켜지지 않으므로(<see cref="StageInputLayers"/>)
    /// 전투 시작(배치)은 전투 맵 키들과 다른 그룹입니다. 그래서 전투 시작과 턴 종료가 같은 키(기본 Space)를 쓸 수 있습니다.
    /// 그룹 1은 아티팩트 입력이 씁니다.
    /// </summary>
    internal static class StageInputKeyBindings
    {
        private const int CombatGroup = 0;
        private const int DeploymentGroup = 2;

        internal static IReadOnlyList<KeyBindingDefinition> Definitions { get; } = Array.AsReadOnly(new[]
        {
            new KeyBindingDefinition(KeyBindingAction.EnterCombat, StageInputNames.Deployment.Map, StageInputNames.Deployment.EnterCombat, DeploymentGroup),
            new KeyBindingDefinition(KeyBindingAction.EndTurn, StageInputNames.Combat.Map, StageInputNames.Combat.EndTurn, CombatGroup),
            new KeyBindingDefinition(KeyBindingAction.AttackMode, StageInputNames.Combat.Map, StageInputNames.Combat.AttackMode, CombatGroup),
            new KeyBindingDefinition(KeyBindingAction.Return, StageInputNames.Combat.Map, StageInputNames.Combat.Return, CombatGroup),
            // 같은 그룹이라 되돌리기·턴 종료 등을 스킬 키로 바꾸면 겹침으로 막습니다(전투 스킬 View 설계 SK6·P16).
            new KeyBindingDefinition(KeyBindingAction.Skill, StageInputNames.Combat.Map, StageInputNames.Combat.Skill, CombatGroup)
        });
    }
}
