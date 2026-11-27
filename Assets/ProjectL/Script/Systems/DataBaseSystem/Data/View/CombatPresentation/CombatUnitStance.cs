using System;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation
{
    /// <summary>
    /// 유닛 상태 동작의 열쇠입니다(꼬리 보스 View 설계 TB21·TB23). 상태가 켜진 동안 그 유닛의 바닥 Idle이 그 줄의 반복 클립으로 바뀌고,
    /// 맞으면 그 줄의 피격 동작을 씁니다(줄에 피격이 없으면 보통 피격). 값은 끝에만 더하고 번호를 바꾸지 않습니다(에셋에 정수로 저장).
    /// </summary>
    internal enum CombatUnitStanceKey
    {
        /// <summary>상태 없음입니다(바닥 = 프리팹 컨트롤러 Idle). 줄에 쓰면 거절합니다.</summary>
        None = 0,

        /// <summary>
        /// 2장 꼬리 보스가 꼬리를 땅에 넣은 동안입니다(분쇄 시작 ~ 회수 때 꼬리가 다 들어간 순간, 설계 TB21·계획 §8.7). 꼬리 공격 동작이 끝나면 이 Idle로 섞이고, 회수 동작이 끝나면 보통 Idle로 섞입니다.
        /// </summary>
        TailExposed = 1,
    }

    /// <summary>
    /// 상태 동작 줄 하나의 입력입니다(설계 TB22·TB23, 계획 TP-47·TP-48). 열쇠 + 반복 Idle 클립 + 바닥을 바꿀 때 섞기 시간 + 피격 동작(선택)입니다.
    /// </summary>
    [Serializable]
    internal sealed class CombatUnitStanceInput
    {
        [Tooltip("이 줄을 쓰는 상태입니다(예: TailExposed = 2장 꼬리 보스가 꼬리를 땅에 넣은 동안). 상태마다 한 줄입니다.")]
        [SerializeField] private CombatUnitStanceKey key = CombatUnitStanceKey.None;
        [Tooltip("그 상태 동안 바닥에서 반복하는 Idle 클립입니다(필수). 반복(Loop Time)을 켜고, 전투 클립 표식(ClipStart 등 애니메이션 이벤트)은 찍지 않습니다. "
            + "공격·피격 같은 사건 클립은 그대로 위에 얹히고, 끝나면 이 Idle로 돌아갑니다.")]
        [SerializeField] private AnimationClip idle;
        [Tooltip("사건 클립 없이 보이는 동안 바닥을 이 Idle로(또는 컨트롤러 Idle로) 바꿀 때 섞는 시간(초)입니다. 0이면 바로 바꿉니다.")]
        [SerializeField, Min(0f)] private float blendSeconds = .2f;
        [Tooltip("그 상태에서 맞았을 때의 피격 동작입니다. 묶음 피격 칸과 같은 규칙입니다(본 단계 몸 클립·표식 셋, 앞 단계 없음). 본 단계 몸 클립을 비우면 보통 피격 칸을 씁니다.")]
        [SerializeField] private CombatClipMotionInput hit = new();

        // Unity 직렬화가 쓰는 기본 생성자입니다.
        public CombatUnitStanceInput()
        {
        }

        /// <summary>값으로 만듭니다.</summary>
        /// <param name="field">문구에 넣을 칸 이름입니다.</param>
        /// <exception cref="InvalidOperationException">규칙에 맞지 않을 때입니다(문구에 칸 이름과 이유).</exception>
        internal CombatUnitStanceData ToData(string field)
        {
            if (key == CombatUnitStanceKey.None || !System.Enum.IsDefined(typeof(CombatUnitStanceKey), key))
                throw new InvalidOperationException($"{field} — 상태 열쇠(key)가 비었거나 정의되지 않았습니다: {key}");
            if (idle == null)
                throw new InvalidOperationException($"{field}.idle — 상태 Idle 클립이 비어 있습니다(빈 줄은 두지 않습니다)");
            try
            {
                CombatUnitAnimationRules.RequireStanceIdle(idle);
            }
            catch (InvalidOperationException error)
            {
                throw new InvalidOperationException($"{field}.idle — {error.Message}", error);
            }
            if (!float.IsFinite(blendSeconds) || blendSeconds < 0f)
                throw new InvalidOperationException($"{field}.blendSeconds — 섞기 시간은 0 이상의 유한한 값이어야 합니다: {blendSeconds}");
            CombatClipMotion hitMotion = (hit ?? throw new InvalidOperationException($"{field}.hit — 피격 칸이 없습니다"))
                .ToData($"{field}.hit", allowsPre: false);
            return new CombatUnitStanceData(key, idle, blendSeconds, hitMotion);
        }
    }

    /// <summary>상태 동작 줄 하나의 값입니다.</summary>
    internal sealed class CombatUnitStanceData
    {
        /// <exception cref="ArgumentException">열쇠가 비었거나 섞기 시간이 범위 밖일 때입니다.</exception>
        internal CombatUnitStanceData(CombatUnitStanceKey key, AnimationClip idle, float blendSeconds, CombatClipMotion hit)
        {
            if (key == CombatUnitStanceKey.None)
                throw new ArgumentException("[CombatUnitStanceData] 상태 열쇠가 비어 있습니다.", nameof(key));
            if (!float.IsFinite(blendSeconds) || blendSeconds < 0f)
                throw new ArgumentOutOfRangeException(nameof(blendSeconds), blendSeconds, "[CombatUnitStanceData] 섞기 시간은 0 이상의 유한한 값이어야 합니다.");
            Key = key;
            Idle = idle != null ? idle : throw new ArgumentNullException(nameof(idle));
            BlendSeconds = blendSeconds;
            Hit = hit;
        }

        /// <summary>상태 열쇠입니다.</summary>
        internal CombatUnitStanceKey Key { get; }

        /// <summary>그 상태 동안 바닥에서 반복하는 Idle 클립입니다.</summary>
        internal AnimationClip Idle { get; }

        /// <summary>바닥을 바꿀 때 섞는 시간(초)입니다. 0이면 바로 바꿉니다.</summary>
        internal float BlendSeconds { get; }

        /// <summary>그 상태에서 맞았을 때의 피격 동작입니다. 없으면 null이고 보통 피격 칸을 씁니다.</summary>
        internal CombatClipMotion Hit { get; }
    }
}
