using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit
{
    /// <summary>
    /// 유닛 표시 하나의 HUD가 일시 피드백(<see cref="CombatUnitHudFeedback"/>)에 주는 것입니다(연출 조립 설계 §9 I-2). <see cref="FieldUnitView"/>가 구현합니다.
    /// HUD가 없는 표시에서 피해 숫자는 아무 일도 하지 않습니다. 예상 체력은 HUD가 없어도 체력 숫자에 보입니다.
    /// </summary>
    internal interface ICombatUnitHudTarget
    {
        /// <summary>켜져 있는지입니다.</summary>
        bool IsActive { get; }

        /// <summary>확정된 피해 숫자를 보입니다.</summary>
        void ShowDamage(int damage);

        bool ShowItemActivation(string text, Color color);
        bool IsHoldingItemActivation { get; }
        void ClearItemActivation();

        /// <summary>예상 잔여 체력을 보입니다(체력 숫자 포함). null이면 지웁니다.</summary>
        void SetHealthPreview(int? health);

        /// <summary>
        /// 연출이 사실보다 먼저 보인 피해만큼 체력 표시(바·숫자)를 낮춰 둡니다(2026-11-18 HUD 먼저 보인 체력). 사실 체력보다 낮을 때만, 이미 붙잡은 값보다 낮을 때만 바꿉니다.
        /// 사실 체력이 그 값 이하가 되면 저절로 놓습니다. <paramref name="shield"/>가 null이면 사실의 보호막을 그대로 씁니다.
        /// </summary>
        void HoldHealth(int health, int? shield);

        /// <summary>붙잡은 체력 표시를 놓습니다. 다음 사실 그리기가 HUD를 사실 값으로 다시 씁니다.</summary>
        void ReleaseHeldHealth();
    }
}
