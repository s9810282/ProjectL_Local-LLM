using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation
{
    /// <summary>
    /// 특수 공격 줄을 고르는 조건의 종류입니다(특수 공격 동작 설계 SA1, 계획 TP-1). 0은 기본값 칸이라 줄 검사가 거절합니다.
    /// 쓸기 방향 둘(3·4)은 죽음의 손 기본 공격의 좌우 동작입니다(쓸기 방향 공격 설계 SS1 — 클립 묶음에 칸을 따로 두지 않음).
    /// </summary>
    internal enum CombatSpecialAttackTrigger
    {
        /// <summary>플레이어 액티브 스킬(사건 51)입니다. 강화와 상관없이 스킬 키 하나로 고릅니다(결정 Q-SA1 A).</summary>
        Skill = 1,

        /// <summary>특성 추가 공격(난사·연쇄 폭발 등)입니다. 발동한 특성 키로 고릅니다.</summary>
        Trait = 2,

        /// <summary>
        /// 죽음의 손이 공격 방향 기준 왼쪽으로 쓰는 기본 공격입니다(Core <c>AttackResult.Sweep.Side</c> = Left, 쓸기 방향 공격 설계 SS1). 키 칸은 쓰지 않습니다.
        /// 공격 사건의 동작만 바꾸고, 시작 기준·공격 소리는 공격 칸 그대로입니다.
        /// </summary>
        SweepLeft = 3,

        /// <summary>죽음의 손이 오른쪽으로 쓰는 기본 공격입니다(Sweep.Side = Right — 방향을 고르지 않으면 Core가 이쪽으로 정함). 규칙은 <see cref="SweepLeft"/>와 같습니다.</summary>
        SweepRight = 4
    }

    /// <summary>
    /// 특수 공격 줄의 열쇠입니다(종류 + 키, 계획 TP-1). 공격 모양이 싣고(<c>CombatAttackShape.SpecialKey</c>), 클립 묶음이 이 열쇠로 줄을 고릅니다.
    /// <see cref="Skill"/>·<see cref="Trait"/>·<see cref="Sweep"/>로만 만듭니다. 쓸기 열쇠는 키 값이 0입니다(종류가 방향을 담음).
    /// </summary>
    internal readonly struct CombatSpecialAttackKey : IEquatable<CombatSpecialAttackKey>
    {
        private CombatSpecialAttackKey(CombatSpecialAttackTrigger trigger, int value)
        {
            Trigger = trigger;
            Value = value;
        }

        /// <summary>조건의 종류입니다.</summary>
        internal CombatSpecialAttackTrigger Trigger { get; }

        /// <summary>스킬 키 또는 특성 키의 정수 값입니다.</summary>
        internal int Value { get; }

        /// <summary>스킬 줄 열쇠입니다.</summary>
        /// <exception cref="ArgumentException">키가 None이거나 정의되지 않았을 때입니다.</exception>
        internal static CombatSpecialAttackKey Skill(PlayerSkillKey key)
        {
            if (key == PlayerSkillKey.None || !System.Enum.IsDefined(typeof(PlayerSkillKey), key))
                throw new ArgumentException($"[CombatSpecialAttackKey] 스킬 키가 잘못되었습니다: {key}", nameof(key));
            return new CombatSpecialAttackKey(CombatSpecialAttackTrigger.Skill, (int)key);
        }

        /// <summary>특성 줄 열쇠입니다.</summary>
        /// <exception cref="ArgumentException">키가 None이거나 정의되지 않았을 때입니다.</exception>
        internal static CombatSpecialAttackKey Trait(TraitKey key)
        {
            if (key == TraitKey.None || !System.Enum.IsDefined(typeof(TraitKey), key))
                throw new ArgumentException($"[CombatSpecialAttackKey] 특성 키가 잘못되었습니다: {key}", nameof(key));
            return new CombatSpecialAttackKey(CombatSpecialAttackTrigger.Trait, (int)key);
        }

        /// <summary>죽음의 손 쓸기 방향 줄 열쇠입니다(쓸기 방향 공격 설계 SS1). 방향은 Core 사실(<c>AttackResult.Sweep.Side</c>)입니다.</summary>
        /// <exception cref="ArgumentOutOfRangeException">방향이 Left·Right가 아닐 때입니다(Core가 검사한 값이라 계약 위반).</exception>
        internal static CombatSpecialAttackKey Sweep(AttackSweepSide side) => side switch
        {
            AttackSweepSide.Left => new CombatSpecialAttackKey(CombatSpecialAttackTrigger.SweepLeft, 0),
            AttackSweepSide.Right => new CombatSpecialAttackKey(CombatSpecialAttackTrigger.SweepRight, 0),
            _ => throw new ArgumentOutOfRangeException(nameof(side), side, "[CombatSpecialAttackKey] 쓸기 방향은 Left·Right여야 합니다.")
        };

        /// <summary>쓸기 방향 줄 열쇠인지입니다.</summary>
        internal bool IsSweep => IsSweepTrigger(Trigger);

        /// <summary>조건 종류가 쓸기 방향(<see cref="CombatSpecialAttackTrigger.SweepLeft"/>·<see cref="CombatSpecialAttackTrigger.SweepRight"/>)인지입니다. 판정 원본 한 곳입니다.</summary>
        internal static bool IsSweepTrigger(CombatSpecialAttackTrigger trigger) =>
            trigger == CombatSpecialAttackTrigger.SweepLeft || trigger == CombatSpecialAttackTrigger.SweepRight;

        public bool Equals(CombatSpecialAttackKey other) => Trigger == other.Trigger && Value == other.Value;

        public override bool Equals(object obj) => obj is CombatSpecialAttackKey other && Equals(other);

        public override int GetHashCode() => ((int)Trigger * 397) ^ Value;

        public override string ToString() => Trigger switch
        {
            CombatSpecialAttackTrigger.Skill => $"스킬 {(PlayerSkillKey)Value}",
            CombatSpecialAttackTrigger.Trait => $"특성 {(TraitKey)Value}",
            CombatSpecialAttackTrigger.SweepLeft => "쓸기 왼쪽",
            _ => "쓸기 오른쪽"
        };
    }

    /// <summary>
    /// 특수 공격 줄 하나의 입력입니다(설계 SA1, 계획 TP-1·TP-19). 조건(스킬/특성 + 키)이 맞는 공격은 공격 칸 대신 이 줄의 동작을 씁니다.
    /// 동작은 공격 칸과 같은 모양이고, 특성 줄은 공격 표시를 따로 고를 수 있습니다(비우면 유닛 자신의 공격 표시).
    /// </summary>
    [Serializable]
    internal sealed class CombatSpecialAttackMotionInput
    {
        [Tooltip("이 줄을 고르는 조건입니다. Skill = 플레이어 액티브 스킬(강화와 상관없이 스킬 키 하나), Trait = 특성 추가 공격(난사 등), "
            + "SweepLeft·SweepRight = 죽음의 손이 공격 방향 기준 왼쪽·오른쪽으로 쓰는 기본 공격(키 칸은 None, 시작 기준·공격 소리는 공격 칸 그대로).")]
        [SerializeField] private CombatSpecialAttackTrigger trigger = CombatSpecialAttackTrigger.Skill;
        [Tooltip("trigger가 Skill일 때의 스킬 키입니다. Trait 줄에서는 None으로 둡니다.")]
        [SerializeField] private PlayerSkillKey skill = PlayerSkillKey.None;
        [Tooltip("trigger가 Trait일 때의 특성 키입니다(예: KillChainAttack = 난사). Skill 줄에서는 None으로 둡니다.")]
        [SerializeField] private TraitKey trait = TraitKey.None;
        [Tooltip("이 줄의 공격 동작입니다. 공격 칸과 같은 규칙입니다(본 단계 몸 클립 필수, 이벤트 줄 = 원거리 한 발 / 근접 맞는 순간). "
            + "큐의 Event1~5 시점은 이 줄 본 단계 몸 클립의 표식(ClipEvent~ClipEvent5)을 봅니다.")]
        [SerializeField] private CombatClipMotionInput motion = new();
        [Tooltip("Trait·SweepLeft·SweepRight 줄만: 이 공격에 쓸 공격 표시(큐·투사체)입니다. 비우면 그 유닛 자신의 공격 표시입니다. "
            + "Skill 줄은 비워 둡니다(스킬의 공격 표시는 PlayerSkillVisual 표가 정함).")]
        [SerializeField] private CombatAttackPresentationSO attackPresentation;

        // Unity 직렬화가 쓰는 기본 생성자입니다.
        public CombatSpecialAttackMotionInput()
        {
        }

        /// <summary>스킬 줄인지입니다(값을 만들지 않고 입력만 봄 — 전투 조립 검사가 볼 묶음을 고를 때 씀, 검토 L4).</summary>
        internal bool IsSkill => trigger == CombatSpecialAttackTrigger.Skill;

        /// <summary>값으로 만듭니다(줄 검사 계획 TP-2·TP-19).</summary>
        /// <param name="field">문구에 넣을 칸 이름입니다.</param>
        /// <exception cref="InvalidOperationException">규칙에 맞지 않을 때입니다(문구에 칸 이름과 이유).</exception>
        internal CombatSpecialAttackData ToData(string field)
        {
            CombatSpecialAttackKey key = trigger switch
            {
                CombatSpecialAttackTrigger.Skill => SkillKey(field),
                CombatSpecialAttackTrigger.Trait => TraitKeyOf(field),
                CombatSpecialAttackTrigger.SweepLeft => SweepKey(field, AttackSweepSide.Left),
                CombatSpecialAttackTrigger.SweepRight => SweepKey(field, AttackSweepSide.Right),
                _ => throw new InvalidOperationException($"{field} — 조건 종류(trigger)가 정의되지 않았습니다: {(int)trigger}")
            };
            if (trigger == CombatSpecialAttackTrigger.Skill && attackPresentation != null)
                throw new InvalidOperationException(
                    $"{field} — 스킬 줄에는 공격 표시(attackPresentation)를 넣지 않습니다(스킬의 공격 표시는 PlayerSkillVisual 표가 정함). 비워 두세요");
            CombatClipMotion clip = (motion ?? throw new InvalidOperationException($"{field} — 동작 칸이 없습니다"))
                .ToData($"{field}.motion", allowsPre: true)
                ?? throw new InvalidOperationException($"{field} — 동작의 본 단계 몸 클립이 비어 있습니다(빈 특수 줄은 두지 않습니다)");
            CombatAttackPresentationData presentation = attackPresentation != null ? attackPresentation.CreateData() : null;
            return new CombatSpecialAttackData(key, new CombatClipAttackData(clip), presentation);
        }

        private CombatSpecialAttackKey SkillKey(string field)
        {
            if (skill == PlayerSkillKey.None || !System.Enum.IsDefined(typeof(PlayerSkillKey), skill))
                throw new InvalidOperationException($"{field} — Skill 줄의 스킬 키(skill)가 비었거나 정의되지 않았습니다: {skill}");
            if (trait != TraitKey.None)
                throw new InvalidOperationException($"{field} — Skill 줄에 특성 키(trait = {trait})가 들어 있습니다. None으로 둡니다");
            return CombatSpecialAttackKey.Skill(skill);
        }

        private CombatSpecialAttackKey TraitKeyOf(string field)
        {
            if (trait == TraitKey.None || !System.Enum.IsDefined(typeof(TraitKey), trait))
                throw new InvalidOperationException($"{field} — Trait 줄의 특성 키(trait)가 비었거나 정의되지 않았습니다: {trait}");
            if (skill != PlayerSkillKey.None)
                throw new InvalidOperationException($"{field} — Trait 줄에 스킬 키(skill = {skill})가 들어 있습니다. None으로 둡니다");
            return CombatSpecialAttackKey.Trait(trait);
        }

        // 쓸기 줄은 종류가 방향을 담아 키 칸을 쓰지 않습니다. 값이 남아 있으면 다른 줄로 착각한 것이라 막습니다.
        private CombatSpecialAttackKey SweepKey(string field, AttackSweepSide side)
        {
            if (skill != PlayerSkillKey.None || trait != TraitKey.None)
                throw new InvalidOperationException($"{field} — {trigger} 줄에는 키 칸(skill = {skill}, trait = {trait})을 쓰지 않습니다. 둘 다 None으로 둡니다");
            return CombatSpecialAttackKey.Sweep(side);
        }
    }

    /// <summary>
    /// 특수 공격 줄 하나의 값입니다(설계 SA1, 계획 TP-4·TP-19). 동작의 시작 기준은 기본(AfterLead·0)입니다 — 시작 기준은 일반 공격 칸에만 있습니다(설계 SA3).
    /// 쓸기 줄(공격 사건)은 선행 구간 앞당김 지도가 공격 칸의 시작 기준을 읽어, 그 기준으로 이 줄의 동작을 시작합니다(쓸기 방향 공격 설계 SS2).
    /// </summary>
    internal sealed class CombatSpecialAttackData
    {
        internal CombatSpecialAttackData(CombatSpecialAttackKey key, CombatClipAttackData attack, CombatAttackPresentationData presentation)
        {
            Key = key;
            Attack = attack ?? throw new ArgumentNullException(nameof(attack));
            if (presentation != null && key.Trigger == CombatSpecialAttackTrigger.Skill)
                throw new ArgumentException("[CombatSpecialAttackData] 스킬 줄에는 공격 표시를 두지 않습니다.", nameof(presentation));
            Presentation = presentation;
        }

        /// <summary>이 줄을 고르는 열쇠입니다.</summary>
        internal CombatSpecialAttackKey Key { get; }

        /// <summary>이 줄의 공격 동작입니다.</summary>
        internal CombatClipAttackData Attack { get; }

        /// <summary>
        /// 특성·쓸기 줄이 고른 공격 표시입니다. 없으면 null이고 그 유닛 자신의 공격 표시를 씁니다. 스킬 줄은 늘 null입니다(스킬 외형 표의 공격 표시를 씀).
        /// </summary>
        internal CombatAttackPresentationData Presentation { get; }

        /// <summary>
        /// 이 줄로 쓰는 공격 표시의 규칙 한 곳입니다(계획 TP-19, 검토 SSOT): 줄이 고른 것 → 받은 것(스킬 외형의 공격 표시) → 유닛 자신의 것.
        /// 부트 검사(특성 줄)·전투 조립 검사(스킬 줄)·재생(공격 시작)이 모두 이것을 부릅니다.
        /// </summary>
        /// <param name="received">받은 공격 표시입니다(스킬 사건이면 스킬 외형의 것, 특성 추가 공격은 null).</param>
        /// <param name="own">그 유닛 자신의 공격 표시입니다.</param>
        internal CombatAttackPresentationData PresentationFor(CombatAttackPresentationData received, CombatAttackPresentationData own) =>
            Presentation ?? received ?? own;
    }
}
