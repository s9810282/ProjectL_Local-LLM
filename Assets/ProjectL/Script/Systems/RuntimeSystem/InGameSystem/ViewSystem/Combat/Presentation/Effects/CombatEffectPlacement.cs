using System;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Effects
{
    /// <summary>
    /// 이펙트 창구(<see cref="CombatEffectWindow"/>)가 이펙트 하나를 어떻게 놓고 언제 거두나입니다(이펙트 끝 규칙 설계 EL5). 값은 다섯입니다:
    /// 따라갈 유닛(비면 낸 자리에 머묾), 붙을 이벤트 지점(<see cref="AttachPoint"/>, 무기 부착 이펙트 설계 WA2), 시간 끝(0보다 크면 낸 뒤 그 초에 거둠),
    /// 부르는 쪽이 거둠(손잡이로), 그 거둠이 큐의 행동 끝에서 왔는지(<see cref="ActionBound"/>).
    /// 시간 끝도 부르는 쪽 거둠도 아니면 자연 끝입니다(프리팹이 스스로 멈출 때, 따라가기와는 무관).
    /// </summary>
    /// <remarks>
    /// 큐 값 → 놓기 값 변환은 <see cref="ForCue"/> 한 곳입니다(계획 TP-E26). 큐의 끝 열거(<see cref="CombatEffectEnd"/>)와 이 값의 끝은 층이 다릅니다:
    /// 큐는 "데이터가 고른 끝", 이 값은 "창구가 할 일"입니다. 오래 보이는 이펙트(상태 동안·보유 동안)는 부르는 쪽이 거두므로 <see cref="Held"/>로 냅니다.
    /// </remarks>
    internal readonly struct CombatEffectPlacement
    {
        private CombatEffectPlacement(EntityId follow, float seconds, bool held, bool actionBound = false, Transform attachPoint = null)
        {
            Follow = follow;
            Seconds = seconds;
            Held = held;
            ActionBound = actionBound;
            AttachPoint = attachPoint;
        }

        /// <summary>
        /// 낸 뒤 몸 위치를 따라갈 유닛입니다(위치만, 이펙트 따라가기 설계 FE1). 비면 낸 자리에 머뭅니다.
        /// 붙는 놓기 값(<see cref="IsAttached"/>)이면 그 지점의 유닛이고, 위치는 쓰지 않고 표시 조회로 수명(숨음·사라짐)만 봅니다(무기 부착 이펙트 설계 WA3).
        /// </summary>
        internal EntityId Follow { get; }

        /// <summary>
        /// 낸 뒤 위치·회전을 따라갈 이벤트 지점 Transform입니다(무기 부착 이펙트 설계 WA2). 받침의 제약 원본으로만 읽습니다. 붙지 않으면 null입니다.
        /// </summary>
        internal Transform AttachPoint { get; }

        /// <summary>이벤트 지점에 붙는지입니다. 지점 Transform이 파괴됐으면 거짓입니다(Unity 비교).</summary>
        internal bool IsAttached => AttachPoint != null;

        /// <summary>0보다 크면 낸 뒤 이 초가 지나면 거둡니다. 0이면 시간 끝이 아닙니다.</summary>
        internal float Seconds { get; }

        /// <summary>부르는 쪽이 손잡이(<see cref="CombatEffectHandle"/>)로 거두는지입니다. 끝나지 않는 것이 맞아 경고하지 않습니다(설계 EL6).</summary>
        internal bool Held { get; }

        /// <summary>
        /// 큐의 행동 끝(<see cref="CombatEffectEnd.UnitAction"/>)에서 온 부르는 쪽 거둠인지입니다. 발동의 행동 묶음(<see cref="CombatEffectActionGroup"/>)이 거두고,
        /// 늦어도 결과 끝에 창구가 거둡니다(계획 TP-E4).
        /// </summary>
        internal bool ActionBound { get; }

        /// <summary>프리팹이 스스로 멈출 때 끝나는지입니다(시간 끝도, 부르는 쪽이 거둠도 아님).</summary>
        internal bool IsNatural => !Held && Seconds <= 0f;

        /// <summary>낸 자리에 머물고 자연히 끝납니다.</summary>
        internal static CombatEffectPlacement Stay => default;

        /// <summary>낸 자리에 머물고 <paramref name="seconds"/>초 뒤 거둡니다(챕터별 소환 이펙트). 0 이하면 자연 끝입니다.</summary>
        internal static CombatEffectPlacement ForSeconds(float seconds) => new(EntityId.Empty, seconds > 0f ? seconds : 0f, held: false);

        /// <summary><paramref name="unit"/>의 몸 위치를 따라가고 자연히 끝납니다. 오래 보이는 이펙트는 <see cref="AsHeld"/>를 붙여 부르는 쪽이 거둡니다.</summary>
        internal static CombatEffectPlacement Following(EntityId unit)
        {
            if (unit.IsEmpty) throw new ArgumentException("따라갈 유닛이 비어 있습니다.", nameof(unit));
            return new CombatEffectPlacement(unit, 0f, held: false);
        }

        /// <summary>
        /// 큐 하나의 놓기 값입니다. 따라갈지는 큐(<see cref="CombatEffectCue.FollowsUnit"/>)가 정하고, 몸 유닛을 모르면 머뭅니다.
        /// 끝은 큐의 끝입니다(자연·시간·행동 끝 = 부르는 쪽이 거둠, 계획 TP-E26).
        /// 붙는 큐(<see cref="CombatEffectCue.AttachesToEventPoint"/>)의 붙임은 여기서 보지 않습니다. 지점 Transform은 시작 순간에만 꺼낼 수 있어,
        /// 꺼내는 쪽(이펙트 조각)이 이 값에 <see cref="AttachedTo"/>를 붙입니다. 끝 규칙의 원본은 이 함수 하나로 남습니다.
        /// </summary>
        /// <param name="unit">그 자리가 몸 자리일 때 몸의 유닛입니다. 지점·칸·접촉 자리는 비웁니다.</param>
        internal static CombatEffectPlacement ForCue(CombatEffectCue cue, EntityId unit)
        {
            if (cue == null) throw new ArgumentNullException(nameof(cue));
            EntityId follow = cue.FollowsUnit ? unit : EntityId.Empty;
            return cue.End switch
            {
                CombatEffectEnd.Natural => new CombatEffectPlacement(follow, 0f, held: false),
                CombatEffectEnd.Seconds => new CombatEffectPlacement(follow, cue.EndSeconds, held: false),
                CombatEffectEnd.UnitAction => new CombatEffectPlacement(follow, 0f, held: true, actionBound: true),
                _ => throw new ArgumentOutOfRangeException(nameof(cue), cue.End, "정의되지 않은 이펙트 끝입니다."),
            };
        }

        /// <summary>
        /// 같은 끝으로, <paramref name="unit"/>의 이벤트 지점 <paramref name="point"/>에 붙는 놓기 값입니다(무기 부착 이펙트 설계 WA2·WA5).
        /// 받침이 지점의 위치·회전을 따라가고, 유닛 표시 조회로 숨음(그리기 끔)·사라짐(바로 멈춤)을 봅니다.
        /// </summary>
        /// <exception cref="ArgumentException">유닛이 비었을 때입니다.</exception>
        /// <exception cref="ArgumentNullException">지점이 없을 때입니다.</exception>
        internal CombatEffectPlacement AttachedTo(EntityId unit, Transform point)
        {
            if (unit.IsEmpty) throw new ArgumentException("이벤트 지점의 유닛이 비어 있습니다.", nameof(unit));
            if (point == null) throw new ArgumentNullException(nameof(point));
            return new CombatEffectPlacement(unit, Seconds, Held, ActionBound, point);
        }

        /// <summary>같은 따라가기·붙임으로, 부르는 쪽이 손잡이로 거두는 놓기 값입니다. 시간 끝은 버립니다.</summary>
        internal CombatEffectPlacement AsHeld() => new(Follow, 0f, held: true, attachPoint: AttachPoint);
    }
}
