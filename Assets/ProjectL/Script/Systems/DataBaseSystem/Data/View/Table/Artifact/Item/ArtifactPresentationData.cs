using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.Artifact.Item
{
    /// <summary>
    /// 아티팩트 하나의 Idle·Drop 애니메이션과 드롭 이펙트 목록의 불변 값입니다(아티팩트 Drop·Idle 설계 §3). 연출 SO가 DB를 만들 때마다 새로 만듭니다(P2).
    /// 수 조건과 이펙트 내는 시각 계산의 원본은 이 생성자입니다. 재생 시간·진행 위치 같은 런타임 상태는 갖지 않아 여러 아티팩트가 같이 써도 됩니다.
    /// </summary>
    internal sealed class ArtifactPresentationData
    {
        private static readonly IReadOnlyList<TimedEffect> NoEffects = Array.Empty<TimedEffect>();

        /// <param name="effects">입력 목록 순서의 드롭 이펙트입니다. null이거나 비면 없습니다.</param>
        /// <param name="owner">문구에 넣을 연출 SO 이름입니다.</param>
        /// <exception cref="InvalidOperationException">배율·섞기 시간이 맞지 않거나, Event 시점을 고른 항목이 있는데 Drop 클립의 ClipEvent가 없을 때입니다.</exception>
        internal ArtifactPresentationData(AnimationClip idleClip, float idleSpeed, bool playsIdleWhileDragging,
            AnimationClip dropClip, float dropSpeed, float toIdleBlendSeconds,
            IReadOnlyList<ArtifactDropEffect> effects, string owner)
        {
            RequirePositive(idleSpeed, $"{owner} idle.speed");
            RequirePositive(dropSpeed, $"{owner} drop.speed");
            if (float.IsNaN(toIdleBlendSeconds) || float.IsInfinity(toIdleBlendSeconds) || toIdleBlendSeconds < 0f)
                throw new InvalidOperationException($"{owner} drop.toIdleBlendSeconds: 0 이상의 유한한 초여야 합니다. 현재 {toIdleBlendSeconds}.");

            IdleClip = idleClip;
            IdleSpeed = idleSpeed;
            PlaysIdleWhileDragging = playsIdleWhileDragging;
            DropClip = dropClip;
            DropSpeed = dropSpeed;
            ToIdleBlendSeconds = toIdleBlendSeconds;
            float dropLength = dropClip != null ? dropClip.length : 0f;
            DropSeconds = dropLength / dropSpeed;
            DropEffects = Schedule(effects, dropClip, dropLength, dropSpeed, owner);
        }

        internal AnimationClip IdleClip { get; }
        internal float IdleSpeed { get; }

        /// <summary>끄는 동안의 드래그 모델에도 Idle을 재생할지입니다. 꺼져 있으면 드래그 모델은 기본 자세입니다.</summary>
        internal bool PlaysIdleWhileDragging { get; }

        internal AnimationClip DropClip { get; }
        internal float DropSpeed { get; }

        /// <summary>Drop 끝에서 Idle/기본 자세로 섞는 초입니다.</summary>
        internal float ToIdleBlendSeconds { get; }

        /// <summary>Drop 클립의 실제 재생 시간(클립 길이 ÷ 재생 배율)입니다. Drop 클립이 없으면 0입니다.</summary>
        internal float DropSeconds { get; }

        /// <summary>
        /// 드롭 이펙트를 내는 시각 순으로 정렬한 목록입니다(같은 시각이면 입력 목록 순서, 계획 TP-18). 재생은 Drop 시작부터 흐른 초를 보고 커서를 앞으로 옮기기만 합니다.
        /// </summary>
        internal IReadOnlyList<TimedEffect> DropEffects { get; }

        /// <summary>Idle이나 Drop 클립이 하나라도 있는지입니다. 있으면 프리팹에 <see cref="ArtifactModelView"/>가 필요하고, 재생 부품이 Animator를 맡습니다.</summary>
        internal bool HasClip => IdleClip != null || DropClip != null;

        /// <summary>드롭 이펙트 하나와 그것을 내는 시각(Drop 시작부터 흐른 실제 초)입니다.</summary>
        internal readonly struct TimedEffect
        {
            internal TimedEffect(float fireSeconds, ArtifactDropEffect effect)
            {
                FireSeconds = fireSeconds;
                Effect = effect;
            }

            internal float FireSeconds { get; }
            internal ArtifactDropEffect Effect { get; }
        }

        // 내는 시각 = 기준 시점의 클립 시각 ÷ Drop 재생 배율 + 지연(설계 §3.2). DB를 만들 때 한 번이라 정렬은 단순 삽입 정렬로 둡니다(같은 시각의 입력 순서 유지).
        private static IReadOnlyList<TimedEffect> Schedule(IReadOnlyList<ArtifactDropEffect> effects, AnimationClip dropClip,
            float dropLength, float dropSpeed, string owner)
        {
            if (effects == null || effects.Count == 0) return NoEffects;
            float? eventTime = null;
            bool eventRead = false;
            var timed = new TimedEffect[effects.Count];
            for (int i = 0; i < effects.Count; i++)
            {
                ArtifactDropEffect effect = effects[i] ?? throw new InvalidOperationException($"{owner} dropEffects[{i}]: 빈 항목입니다.");
                float anchorTime;
                switch (effect.Anchor)
                {
                    case ArtifactDropEffectAnchor.Event:
                        if (!eventRead)
                        {
                            eventTime = FindClipEvent(dropClip);
                            eventRead = true;
                        }
                        anchorTime = eventTime ?? throw new InvalidOperationException(dropClip == null
                            ? $"{owner} dropEffects[{i}]: Event 시점은 Drop 클립이 있어야 합니다. Start·End를 쓰거나 Drop 클립을 넣으세요."
                            : $"{owner} dropEffects[{i}]: Event 시점인데 Drop 클립 '{dropClip.name}'에 {nameof(ArtifactModelView.ClipEvent)} 이벤트가 없습니다. 애니메이션 창(FBX 클립이면 가져오기 설정의 Events)에서 찍으세요.");
                        break;
                    case ArtifactDropEffectAnchor.End:
                        anchorTime = dropLength;
                        break;
                    default:
                        anchorTime = 0f;
                        break;
                }

                var item = new TimedEffect(anchorTime / dropSpeed + effect.Delay, effect);
                int at = i;
                while (at > 0 && timed[at - 1].FireSeconds > item.FireSeconds)
                {
                    timed[at] = timed[at - 1];
                    at--;
                }
                timed[at] = item;
            }
            return timed;
        }

        // Drop 클립에서 가장 이른 ClipEvent 시각입니다. 다른 이름의 이벤트는 보지 않습니다(설계 §3.2). 없으면 null입니다.
        private static float? FindClipEvent(AnimationClip clip)
        {
            if (clip == null) return null;
            float? earliest = null;
            AnimationEvent[] events = clip.events;
            for (int i = 0; i < events.Length; i++)
            {
                AnimationEvent item = events[i];
                if (item.functionName != nameof(ArtifactModelView.ClipEvent)) continue;
                if (earliest == null || item.time < earliest.Value) earliest = item.time;
            }
            return earliest;
        }

        private static void RequirePositive(float value, string field)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f)
                throw new InvalidOperationException($"{field}: 0보다 큰 유한한 배율이어야 합니다. 현재 {value}.");
        }
    }
}
