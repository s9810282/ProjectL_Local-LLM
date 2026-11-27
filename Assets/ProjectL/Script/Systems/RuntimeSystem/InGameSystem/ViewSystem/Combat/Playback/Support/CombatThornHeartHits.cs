using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Ordering;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support
{
    /// <summary>가시 심장 반사의 앞 부분(공격자 피해 숫자·피격 소리·체력 붙잡기)을 그리는 부품입니다(행동 단위 연출 순서 설계 AO6, 계획 TP-20).</summary>
    /// <remarks>
    /// <para>
    /// 어느 사건이 반사인지는 반사 연쇄 규칙(<see cref="CombatReflectionChains"/>) 하나가 정합니다(계획 TP-11). 연쇄에서 공격자의 체력이 처음 준 사건을 보입니다.
    /// </para>
    /// <para>
    /// 언제 보일지는 이 부품이 정하지 않습니다. 순서 원본의 앞 부분 항목(공격 순서 표 ②′ "대상 첫 접촉")이 계기가 오면 재생 계약의 앞 부분 입구로
    /// <see cref="ShowPreview"/>를 부릅니다(반사 발동 사건 = 연쇄 머리). 연발은 첫 탄, 관통은 그 아군에 닿을 때, 근접·범위·꼬리 휩쓸기·분쇄는 그 아군이 맞는 순간입니다.
    /// 옛 두 길(클립 공격 접촉에 끼운 반사 갈래, Gate 해제 알림 — 계획 §5.6)은 걷었습니다. 한 반사는 한 번만 보입니다.
    /// </para>
    /// <para>
    /// 앞 부분을 보이기 전에 반사 피해 사건이 먼저 시작하면(출처가 Gate를 열지 못하고 바로 끝남 — 공격자 표시·클립 없음) 그 사건이 숫자를 내므로,
    /// 캐릭터 처리기가 <see cref="Forget"/>로 앞 부분을 버립니다(묶음 끝 검토 M1 — 숫자 두 번 막기).
    /// </para>
    /// </remarks>
    internal sealed class CombatThornHeartHits
    {
        private readonly CombatUnitHudFeedback _hud;
        private readonly CombatEventAudio _sound;
        private readonly CombatReflectionChains _reflections = new();
        // 반사 발동 사건(연쇄 머리)마다 아직 보이지 않은 반사 피해 사건입니다. 출처 하나에 반사가 여럿일 수 있어(범위 공격이 가시갑옷 아군 둘을 맞힘) 머리로 찾습니다.
        private readonly Dictionary<CombatEvent, CombatCharacterEvent> _pending = new();
        // 아직 보이지 않은 반사 피해 사건 → 그 반사 발동 사건(연쇄 머리)입니다. 피해 사건이 먼저 시작하면 머리를 찾아 앞 부분을 버립니다.
        private readonly Dictionary<CombatEvent, CombatEvent> _artifactOf = new();
        private readonly HashSet<CombatEvent> _shown = new();

        internal CombatThornHeartHits(CombatUnitHudFeedback hud, CombatEventAudio sound)
        {
            _hud = hud ?? throw new ArgumentNullException(nameof(hud));
            _sound = sound ?? throw new ArgumentNullException(nameof(sound));
        }

        internal void Begin(CombatResult result)
        {
            Clear();
            IReadOnlyList<CombatEvent> events = result.Events;
            _reflections.Find(events);
            IReadOnlyList<CombatReflectionChain> chains = _reflections.Chains;
            IReadOnlyList<int> members = _reflections.Members;
            for (int c = 0; c < chains.Count; c++)
            {
                CombatReflectionChain chain = chains[c];
                // 출처 사건을 찾지 못한 반사는 지금처럼 사건 차례에 보입니다(앞 부분 항목도 열리지 않음).
                if (chain.SourceIndex < 0) continue;
                for (int m = chain.MemberStart; m < chain.MemberStart + chain.MemberCount; m++)
                {
                    if (events[members[m]] is not CombatCharacterEvent damage || CombatCharacterHits.HealthLoss(damage) <= 0 ||
                        !CombatEventSubjects.IsReflectionDamage(damage, chain.Reflection, chain.Attacker))
                        continue;
                    _pending[events[chain.ArtifactIndex]] = damage;
                    _artifactOf[damage] = events[chain.ArtifactIndex];
                    break;
                }
            }
        }

        /// <summary>
        /// 반사 발동 사건 <paramref name="artifact"/>(연쇄 머리)의 반사 앞 부분을 지금 보입니다. 순서 원본의 앞 부분 항목이 계기가 왔을 때 부릅니다.
        /// 이미 보였거나 보일 반사가 없으면 아무것도 하지 않습니다.
        /// </summary>
        internal void ShowPreview(CombatEvent artifact)
        {
            if (artifact == null) throw new ArgumentNullException(nameof(artifact));
            Show(artifact);
        }

        /// <summary>
        /// 앞 부분을 보이기 전에 반사 피해 사건 <paramref name="damage"/>가 사건 차례에 시작했습니다. 그 사건이 숫자·피격을 내므로 앞 부분을 버립니다(묶음 끝 검토 M1).
        /// 반사 피해가 아니거나 이미 보였으면 아무것도 하지 않습니다.
        /// </summary>
        internal void Forget(CombatEvent damage)
        {
            if (damage != null && _artifactOf.Remove(damage, out CombatEvent artifact))
                _pending.Remove(artifact);
        }

        // 반사 하나를 보입니다. 한 번만 보이도록 대기 목록에서 꺼낸 것만 냅니다.
        private void Show(CombatEvent artifact)
        {
            if (!_pending.Remove(artifact, out CombatCharacterEvent damage)) return;
            _artifactOf.Remove(damage);
            _shown.Add(damage);
            _hud.ShowDamage(damage.Final.EntityId, CombatCharacterHits.HealthLoss(damage));
            // 재구성은 피격 연출이 끝날 때 체력을 복구하므로 그 값을 미리 보이지 않습니다.
            if (!CombatCharacterHits.AppliesFactsAfterReaction(damage))
                _hud.HoldHealth(damage.Final.EntityId, damage.Final.Health.CurrentHealth, damage.Final.TraitEffects.ActiveShieldTotal);
            if (damage.Kind == CombatEventKind.HealthChanged)
                _sound.PlayNow(_sound.HitSoundsOf(damage.Final.EntityId));
        }

        internal bool WasShown(CombatEvent damage) => _shown.Contains(damage);

        internal void Clear()
        {
            _reflections.Clear();
            _pending.Clear();
            _artifactOf.Clear();
            _shown.Clear();
        }
    }
}
