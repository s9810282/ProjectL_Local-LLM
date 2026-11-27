using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Contracts;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit
{
    /// <summary>
    /// 유닛 HUD의 일시 피드백입니다(연출 조립 설계 §9 I-2, 결정 Q-R15 A). 사건 재생의 피해 숫자와 입력 미리보기의 예상 체력을 보이고,
    /// 어느 대상에 보였는지를 기억해 지웁니다. 표시는 <see cref="ICombatUnitTargets"/>로 찾고 HUD 계약(<see cref="ICombatUnitHudTarget"/>)으로만 씁니다.
    /// </summary>
    /// <remarks>
    /// <see cref="FieldUnitPresenter.HudFeedback"/>이 한 번 만듭니다. 사실에서 파생해 매번 다시 쓰는 HUD 상태(체력·상태 칸·공격력 등)는
    /// 사실 그리기(<see cref="FieldUnitPresenter.RenderFacts"/>)가 맡습니다. 사실 그리기는 시작할 때 예상 체력을 지웁니다.
    /// </remarks>
    internal sealed class CombatUnitHudFeedback
    {
        private readonly ICombatUnitTargets _targets;
        private readonly HashSet<EntityId> _healthPreviewTargets = new();
        private readonly HashSet<EntityId> _heldHealthTargets = new();
        private readonly HashSet<EntityId> _itemActivationTargets = new();
        private EntityId _victoryItemHolder;

        internal CombatUnitHudFeedback(ICombatUnitTargets targets) =>
            _targets = targets ?? throw new ArgumentNullException(nameof(targets));

        /// <summary>사건 재생 시 확정된 HP 감소량을 지금 켜진 유닛 HUD에 전달합니다. 0 이하는 보이지 않습니다.</summary>
        internal void ShowDamage(EntityId id, int damage)
        {
            if (damage <= 0)
                return;
            if (_targets.TryGetHud(id, out var target) && target.IsActive)
                target.ShowDamage(damage);
        }

        // 승리 정산에 발동한 아이템은 결과창이 문구를 바로 가리지 않도록 유지 시간만 기다립니다.
        internal bool IsHoldingVictoryItemText => !_victoryItemHolder.IsEmpty &&
            _targets.TryGetHud(_victoryItemHolder, out var target) && target.IsActive && target.IsHoldingItemActivation;

        internal bool ShowItemActivation(EntityId id, string text, Color color, bool holdResult)
        {
            if (!_targets.TryGetHud(id, out var target) || !target.IsActive || !target.ShowItemActivation(text, color))
                return false;

            _itemActivationTargets.Add(id);
            if (holdResult)
                _victoryItemHolder = id;
            return true;
        }

        internal void ClearItemActivations()
        {
            _victoryItemHolder = EntityId.Empty;
            foreach (EntityId id in _itemActivationTargets)
                if (_targets.TryGetHud(id, out var target))
                    target.ClearItemActivation();
            _itemActivationTargets.Clear();
        }

        /// <summary>Core가 제공한 예상 잔여 체력을 기존 대상에만 표시합니다. 이전 대상은 먼저 복원합니다.</summary>
        internal void ShowAttackHealthPreview(in AttackPreview attack)
        {
            ClearAttackHealthPreview();
            var bombHealth = attack.ThornBombFinalHealth;
            foreach (AttackTargetPreview preview in attack.Targets.Span)
                if (!bombHealth.ContainsKey(preview.TargetId))
                    ShowHealth(preview.TargetId, ShownHealthOf(preview));
            foreach (var health in bombHealth)
                ShowHealth(health.Key, health.Value.Reconstructed ? 0 : health.Value.HealthAfter);
        }

        private void ShowHealth(EntityId id, int health)
        {
            if (!_targets.TryGetHud(id, out var target))
                return;
            target.SetHealthPreview(health);
            _healthPreviewTargets.Add(id);
        }

        /// <summary>
        /// 플레이어 스킬 예보의 예상 끝 체력을 기존 대상에만 표시합니다(전투 스킬 View 설계 SK2, 계획 TP-6). 이전 대상은 먼저 복원하고,
        /// 지우기는 공격 예상 체력과 같은 <see cref="ClearAttackHealthPreview"/>입니다. 끝 체력의 규칙(죽음·재구성 = 0)은 예보 읽기가 정합니다.
        /// </summary>
        internal void ShowHealthPreview(IReadOnlyList<CombatHealthPreview> healths)
        {
            if (healths == null) throw new ArgumentNullException(nameof(healths));
            ClearAttackHealthPreview();
            for (int i = 0; i < healths.Count; i++)
            {
                CombatHealthPreview preview = healths[i];
                ShowHealth(preview.TargetId, preview.Health);
            }
        }

        // 미리보기에 보일 예상 체력의 규칙 한 곳입니다(재구성 연출 설계 RE3·계획 TP-12). 재구성될 대상은 Core 예상 체력이 최대라 그대로 보이면
        // "피해 없음"처럼 보이므로 치명 예상인 0을 보입니다. 재구성 여부는 Core 칸이 정하고 View는 체력 수로 짐작하지 않습니다.
        private static int ShownHealthOf(AttackTargetPreview preview) => preview.TargetReconstructs ? 0 : preview.TargetHealthAfter;

        /// <summary>공격 대상의 예상 체력을 복원합니다.</summary>
        internal void ClearAttackHealthPreview()
        {
            foreach (EntityId id in _healthPreviewTargets)
            {
                if (_targets.TryGetHud(id, out var target))
                    target.SetHealthPreview(null);
            }
            _healthPreviewTargets.Clear();
        }

        /// <summary>
        /// 연출이 Core 피해 사건보다 먼저 보인 피해만큼 그 유닛의 체력 표시를 낮춰 둡니다(2026-11-18 사용자 "DeadHand·Akimbo HUD", 먼저 보인 체력).
        /// 피해 숫자를 사건보다 먼저 내는 곳(연발 탄별 숫자, 죽음의 손 밀림 시작의 피격)이 숫자와 함께 부릅니다. 체력 원본은 그대로 Core 사실이고,
        /// 사실 체력이 그 값 이하가 되면(그 피해 사건 반영) 표시가 저절로 놓습니다. 재생 취소·결과 끝에는 <see cref="ReleaseHeldHealth"/>가 모두 놓습니다.
        /// </summary>
        /// <param name="shield">보일 보호막입니다. null이면 사실의 보호막을 그대로 씁니다.</param>
        internal void HoldHealth(EntityId id, int health, int? shield = null)
        {
            if (!_targets.TryGetHud(id, out var target))
                return;
            target.HoldHealth(health, shield);
            _heldHealthTargets.Add(id);
        }

        /// <summary>붙잡은 체력 표시를 모두 놓습니다. 사실 그리기 전에 불러 다음 그리기가 사실 값으로 다시 쓰게 합니다.</summary>
        internal void ReleaseHeldHealth()
        {
            foreach (EntityId id in _heldHealthTargets)
            {
                if (_targets.TryGetHud(id, out var target))
                    target.ReleaseHeldHealth();
            }
            _heldHealthTargets.Clear();
        }

        /// <summary>풀로 돌아간 표시를 예상 체력·붙잡은 체력 대상에서 뺍니다. 표시 복원은 풀 정리가 담당합니다.</summary>
        internal void OnReturned(EntityId id)
        {
            _healthPreviewTargets.Remove(id);
            _heldHealthTargets.Remove(id);
        }
    }
}
