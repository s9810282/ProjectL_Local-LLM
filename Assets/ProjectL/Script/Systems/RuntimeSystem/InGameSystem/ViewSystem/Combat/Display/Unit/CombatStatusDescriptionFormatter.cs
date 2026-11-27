using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.LavaEruption.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Rockfall.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.WhiteFlame.Item;
using ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase.ViewTable;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit
{
    /// <summary>확정된 출처와 서로 다른 수명을 문구로만 옮깁니다.</summary>
    internal sealed class CombatStatusDescriptionFormatter
    {
        private readonly ITraitVisualTableQuery _traits;
        private readonly RockfallVisualData _rockfall;
        private readonly LavaEruptionVisualData _lavaEruption;
        private readonly WhiteFlameVisualData _whiteFlame;
        private readonly ITerrainVisualTableQuery _terrains;
        /// <param name="terrains">지형 외형 표입니다. 지형 출처(분기공 보호막 등)의 이름을 그 지형 외형에서 읽습니다(분기공 View 계획 TP-12).</param>
        internal CombatStatusDescriptionFormatter(ITraitVisualTableQuery traits, RockfallVisualData rockfall, LavaEruptionVisualData lavaEruption,
            WhiteFlameVisualData whiteFlame, ITerrainVisualTableQuery terrains)
        {
            _traits = traits ?? throw new ArgumentNullException(nameof(traits));
            _rockfall = rockfall ?? throw new ArgumentNullException(nameof(rockfall));
            _lavaEruption = lavaEruption ?? throw new ArgumentNullException(nameof(lavaEruption));
            _whiteFlame = whiteFlame ?? throw new ArgumentNullException(nameof(whiteFlame));
            _terrains = terrains ?? throw new ArgumentNullException(nameof(terrains));
        }
        internal string Describe(string summary, StatusEffectSnapshot snapshot)
        {
            var text = new StringBuilder(summary);
            if (snapshot is BleedingEffectSnapshot bleeding)
            {
                foreach (var contributor in bleeding.Stacks.GroupBy(stack => stack.Origin))
                {
                    text.Append($"\n{Origin(contributor.Key)}: {contributor.Count()}중첩 / 턴 시작마다 피해 {BleedingDamage(contributor)}");
                }
                return text.ToString();
            }

            if (snapshot is AttackIncreaseEffectSnapshot attack && attack.HeldForAttackAmount > 0)
                text.Append($"\n다음 공격 보유분: +{attack.HeldForAttackAmount} / 다음 공격 완료까지");
            if (snapshot is DefenseIncreaseEffectSnapshot defense && defense.PositionAmount > 0)
                text.Append($"\n위치 조건 충족 중 방어력 +{defense.PositionAmount}");
            foreach (var source in snapshot.Sources)
            {
                text.Append("\n").Append(Origin(source.Origin)).Append(": ");
                text.Append(source.Status switch
                {
                    AttackIncreaseStatus value => $"공격력 +{value.Amount}",
                    AttackDecreaseStatus value => $"공격력 {value.ReductionPercent}% 감소",
                    DefenseIncreaseStatus value => $"방어력 +{value.Amount}",
                    DefenseDecreaseStatus value => $"방어력 {value.ReductionPercent}% 감소",
                    ShieldStatus value => $"잔여 예산 {value.RemainingBudget} / {(value.Eligible ? "적용 가능" : "현재 비활성")} / 마지막 초기화 {value.LastResetControllerTurnCount}",
                    WeaknessExposureStatus value => $"받는 피해 {value.IncreasePercent}% 증가" +
                        (value.Movement.HasValue ? $" / 이동 기록 #{value.Movement.Value.MoveCommandNumber}" : string.Empty),
                    ActionRestrictionStatus value => value.Key == StatusEffectKey.Bind ? "이동 제한"
                        : value.Key == StatusEffectKey.Stun ? "기절" : "행동 제한",
                    TauntedStatus => "도발",
                    // 2026-11-07 폭주·용암포·출혈, 2026-11-10 재구성으로 생긴 상태입니다(값은 Core 상태가 그대로 줌).
                    FireStatus value => $"턴 시작마다 피해 {value.Damage}",
                    BleedingStatus value => $"출혈 {value.Stacks.Count}중첩 / 턴 시작마다 피해 {BleedingDamage(value.Stacks)}",
                    MovementRangeDecreaseStatus value => $"이동력 {value.Magnitude} 감소",
                    ReconstructionStatus => "재구성 중(이동·공격 불가)",
                    // 분출 공격 배율은 받은 직후 대기하다 자기 진영의 다음 턴 시작에 켜집니다(용암 분출 View 설계 LE1, 결정 Q-LE5 A — 아이콘은 같고 문구만 다름).
                    LavaEruptionAttackStatus value => value.IsActive
                        ? $"공격력 {value.MultiplierPercent}%"
                        : $"다음 자기 턴부터 공격력 {value.MultiplierPercent}%",
                    // 백염 보호는 얻은 뒤 시작한 자기 턴의 끝만 셉니다(백염 View 계획 TP-14). 아직 자기 턴이 시작되지 않았으면 그 사실을 붙입니다.
                    // 보호 내용(직접 조준 막기·사거리)은 상태 외형 설명 틀이 맡고, Core 수치는 여기 쓰지 않습니다(설계 WF1).
                    WhiteFlameStatus value => value.HasStartedOwnTurn ? "백염 보호" : "백염 보호(다음 자기 턴부터 셈)",
                    _ => throw new InvalidOperationException($"상태 세부 표시가 없습니다: {source.Status.GetType().Name}")
                });
                text.Append(" / ").Append(source.LifetimeKind switch
                {
                    StatusEffectLifetimeKind.ControllerTurnEnds => $"관리 턴 종료 {source.RemainingControllerTurnEnds}회 남음",
                    StatusEffectLifetimeKind.AffectedSideTurnEnds => $"대상 진영 턴 종료 {source.RemainingAffectedSideTurnEnds}회 남음",
                    StatusEffectLifetimeKind.UntilReserveReturnOrDeath => "대상이 예비 영역으로 귀환하거나 사망할 때까지",
                    StatusEffectLifetimeKind.AttackCompletion => "다음 공격 완료까지",
                    StatusEffectLifetimeKind.BattleEnd => "전투 종료까지",
                    StatusEffectLifetimeKind.ReconciledBudget => "예산·적용 조건에 따라 유지",
                    StatusEffectLifetimeKind.CurrentEligibility => "조건이 맞는 동안",
                    StatusEffectLifetimeKind.AffectedSideTurnStarts => $"대상 진영 턴 시작 {source.RemainingAffectedSideStarts}회 남음",
                    StatusEffectLifetimeKind.NextAffectedSideTurnEnd => "대상 진영의 다음 턴 종료까지",
                    // 다음 자기 턴 시작에 켜져 자기 턴 종료 횟수만큼 갑니다(분출 공격 배율·백염, 계획 TP-13). 남은 횟수는 켜지기 전에는 유지 횟수 그대로입니다.
                    StatusEffectLifetimeKind.NextOwnTurnWindow => $"자기 턴 종료 {source.RemainingAffectedSideTurnEnds}회 남음",
                    _ => throw new InvalidOperationException($"출처 수명 표시가 없습니다: {source.LifetimeKind}")
                });
            }
            return text.ToString();
        }
        /// <summary>
        /// 출혈의 다음 턴 시작 피해입니다. 중첩마다 걸어 준 유닛의 단계 피해를 그대로 가지므로 중첩 피해의 합입니다(Core 출혈 규칙).
        /// HUD 표시 변환(<c>CombatUnitStatusFactory</c>)과 이 설명 문구가 함께 부르는 한 곳입니다.
        /// </summary>
        internal static int BleedingDamage(IEnumerable<BleedingStack> stacks)
        {
            if (stacks == null) throw new ArgumentNullException(nameof(stacks));
            int total = 0;
            foreach (var stack in stacks)
                total += stack.Damage;
            return total;
        }

        private string Origin(EffectOriginKey? origin)
        {
            if (!origin.HasValue) return "출처 정보 없음";
            var value = origin.Value;
            string name = value.Kind == EffectOwnerKind.Trait && _traits.TryGetTraitVisual((TraitKey)value.DefinitionKey, out var visual)
                ? visual.DisplayName : value.Kind switch
                {
                    EffectOwnerKind.Trait => $"특성 {value.DefinitionKey}",
                    EffectOwnerKind.Category => $"병과 {value.DefinitionKey}",
                    EffectOwnerKind.Artifact => $"유물 {value.DefinitionKey}",
                    EffectOwnerKind.Item => $"아이템 {value.DefinitionKey}",
                    // 기절(스킬 단죄)이 거는 상태의 출처입니다(관통·죽음의 손 View 설계 §3.10, PD-b~d 검토 H1). 스킬 이름 외형은 스킬 View 작업에서 정합니다.
                    EffectOwnerKind.PlayerSkill => $"스킬 {value.DefinitionKey}",
                    EffectOwnerKind.StageGimmick when value.DefinitionKey == (int)StageGimmickKey.Rockfall => _rockfall.DisplayName,
                    EffectOwnerKind.StageGimmick when value.DefinitionKey == (int)StageGimmickKey.LavaEruption => _lavaEruption.DisplayName,
                    // 백염 보호와 검은 불꽃의 화상이 같은 출처 꼴입니다(백염 View 계획 TP-14).
                    EffectOwnerKind.StageGimmick when value.DefinitionKey == (int)StageGimmickKey.WhiteFlame => _whiteFlame.DisplayName,
                    EffectOwnerKind.StageGimmick => $"기믹 {value.DefinitionKey}",
                    // 지형 출처의 키는 정적 지형 종류 값입니다. 이름은 그 종류의 지형 외형 한 곳에서 읽습니다(분기공 View 설계 FM8, 계획 TP-12).
                    EffectOwnerKind.Terrain => _terrains.GetTerrainVisual(EnvironmentVisualKinds.TerrainKind((StaticTerrainKind)value.DefinitionKey)).DisplayName,
                    _ => throw new InvalidOperationException($"표시할 수 없는 출처 종류: {value.Kind}")
                };
            // 분기공 보호막은 여러 칸에서 받은 잔량을 하나의 출처로 집계합니다.
            if (value.Kind == EffectOwnerKind.Terrain && value.OwnerInstanceId == 0) return name;
            return $"{name} · 출처 #{value.OwnerInstanceId}";
        }
    }
}
