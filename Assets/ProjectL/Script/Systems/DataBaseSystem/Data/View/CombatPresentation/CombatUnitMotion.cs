using System;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation
{
    /// <summary>
    /// 공격·피격·특수 공격이 아닌 전투 동작의 열쇠입니다(2026-11-21 사용자 "발구르기 애니메이션 창구는 클립 묶음에"). 맞는 대상이 없는 동작이라
    /// 특수 공격 줄(스킬·특성 공격, <see cref="CombatSpecialAttackKey"/>)과 따로 둡니다. 값은 끝에만 더하고 번호를 바꾸지 않습니다(에셋에 정수로 저장).
    /// </summary>
    internal enum CombatUnitMotionKey
    {
        /// <summary>비어 있음입니다. 줄에 쓰면 거절합니다.</summary>
        None = 0,

        /// <summary>1장 보스 발구르기(사건 82)입니다. 첫 이벤트(발이 땅에 닿는 순간)에 발구르기 큐·소리와 잔해 낙하가 시작합니다.</summary>
        Stage1Stomp = 1,

        /// <summary>
        /// 2장 꼬리 보스 휩쓸기(사건 75)입니다(꼬리 보스 View 설계 TB10). 첫 이벤트(꼬리가 대상에 닿는 순간)에 휩쓸기 출처를 해제해 대상들의 피격·밀림이 함께 시작하고,
        /// 사건 범위 보이기를 끝내며 휩쓸기 큐·소리를 냅니다. 클립은 그 뒤 끝까지 돕니다. 줄이 없으면 꼬리 보스 표현 설정의 휩쓸기 시간 뒤가 그 순간입니다.
        /// </summary>
        TailSweep = 2,

        /// <summary>
        /// 2장 꼬리 보스 지형 분쇄(사건 70)의 꼬리 찌르기입니다(꼬리 보스 View 설계 TB16). 분쇄가 시작하면 보스가 이 동작을 재생하고, 첫 이벤트(꼬리가 땅에 박히는 순간)
        /// + 그 줄 지연에 중앙 칸 이펙트·불길 칸 이펙트·소리가 납니다. 그 뒤 꼬리 모델이 중앙 칸에서 솟아 뚫고, 그 순간 대상들이 맞습니다(꼬리 보스 표현 설정의 시간 둘).
        /// 줄이 없으면 이펙트가 분쇄 시작에 납니다.
        /// </summary>
        TailShatter = 3,

        /// <summary>
        /// 2장 꼬리 보스 꼬리 회수(사건 69 노출 → 경고 대기)의 보스 동작입니다(꼬리 보스 View 설계 TB21). 회수가 시작하면 꼬리 모델이 솟아 뚫기 클립을 역재생하며
        /// 칸 아래로 들어가고, 다 들어간 뒤 보스가 이 동작을 재생합니다(2026-11-23 사용자 "꼬리가 먼저 사라지고 나서 실행"). 동작이 끝나면 보통 Idle로 섞여 돌아갑니다.
        /// 이벤트 줄은 순간으로 쓰지 않습니다(표식 셋은 동작 줄 규칙이라 필요). 줄이 없으면 꼬리가 들어간 뒤 바로 보통 Idle로 섞입니다.
        /// </summary>
        TailRetract = 4,
    }

    /// <summary>
    /// 패턴 동작 줄 하나의 입력입니다. 동작 열쇠 + 공격 칸과 같은 모양의 동작(앞·본·뒤 단계, 몸·탑승물·부속 클립, 이벤트 줄, 재생 배율, 블렌드)입니다.
    /// </summary>
    [Serializable]
    internal sealed class CombatUnitMotionInput
    {
        [Tooltip("이 줄을 쓰는 동작입니다(예: Stage1Stomp = 1장 보스 발구르기, TailSweep = 2장 꼬리 보스 휩쓸기, TailShatter = 2장 꼬리 보스 지형 분쇄의 꼬리 찌르기, "
            + "TailRetract = 2장 꼬리 보스 꼬리 회수). 동작마다 한 줄입니다.")]
        [SerializeField] private CombatUnitMotionKey key = CombatUnitMotionKey.None;
        [Tooltip("이 동작입니다. 공격 칸과 같은 규칙입니다(본 단계 몸 클립 필수, ClipStart·ClipEvent·ClipEnd 표식, 부속 클립은 이벤트 없음·몸과 다른 뼈). "
            + "첫 이벤트 줄([Event1, 0, 지연]은 적지 않아도 맨 앞)이 그 동작의 순간입니다(발구르기 = 발이 땅에 닿는 순간, 휩쓸기 = 꼬리가 대상에 닿는 순간, 지연은 그 뒤 초).")]
        [SerializeField] private CombatClipMotionInput motion = new();

        // Unity 직렬화가 쓰는 기본 생성자입니다.
        public CombatUnitMotionInput()
        {
        }

        /// <summary>값으로 만듭니다.</summary>
        /// <param name="field">문구에 넣을 칸 이름입니다.</param>
        /// <exception cref="InvalidOperationException">규칙에 맞지 않을 때입니다(문구에 칸 이름과 이유).</exception>
        internal CombatUnitMotionData ToData(string field)
        {
            if (key == CombatUnitMotionKey.None || !System.Enum.IsDefined(typeof(CombatUnitMotionKey), key))
                throw new InvalidOperationException($"{field} — 동작 열쇠(key)가 비었거나 정의되지 않았습니다: {key}");
            CombatClipMotion clip = (motion ?? throw new InvalidOperationException($"{field} — 동작 칸이 없습니다"))
                .ToData($"{field}.motion", allowsPre: true)
                ?? throw new InvalidOperationException($"{field} — 동작의 본 단계 몸 클립이 비어 있습니다(빈 줄은 두지 않습니다)");
            return new CombatUnitMotionData(key, clip);
        }
    }

    /// <summary>패턴 동작 줄 하나의 값입니다.</summary>
    internal sealed class CombatUnitMotionData
    {
        internal CombatUnitMotionData(CombatUnitMotionKey key, CombatClipMotion motion)
        {
            if (key == CombatUnitMotionKey.None)
                throw new ArgumentException("[CombatUnitMotionData] 동작 열쇠가 비어 있습니다.", nameof(key));
            Key = key;
            Motion = motion ?? throw new ArgumentNullException(nameof(motion));
        }

        /// <summary>동작 열쇠입니다.</summary>
        internal CombatUnitMotionKey Key { get; }

        /// <summary>동작입니다.</summary>
        internal CombatClipMotion Motion { get; }
    }
}
