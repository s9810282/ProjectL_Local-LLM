using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.Artifact.Item
{
    /// <summary>
    /// 아티팩트 하나의 Idle·Drop 애니메이션과 드롭 이펙트 목록을 입력합니다(아티팩트 Drop·Idle 설계 §3.1). 외형 SO(<see cref="ArtifactViewDataSO"/>)가 참조하며,
    /// 표에 따로 등록하지 않습니다(계획 TP-3). 여러 아티팩트가 같은 연출 SO를 써도 됩니다. 조회마다 새 불변 값을 만듭니다(P2).
    /// </summary>
    /// <remarks>
    /// 클립을 넣으면 그 아티팩트 프리팹의 Animator 오브젝트에 <see cref="ArtifactModelView"/>가 하나 있어야 합니다(외형 검사).
    /// 전투 연출 형식과 엮지 않은 아티팩트 전용 형식이며, 연결 방식(클립 + 기준 시점·지연·보정의 이펙트 목록)만 전투와 같습니다.
    /// </remarks>
    [CreateAssetMenu(fileName = "ArtifactPresentation", menuName = "ProjectL/Database/View/Artifact Presentation")]
    internal sealed class ArtifactPresentationSO : ScriptableObject
    {
        [Tooltip("판에 놓인 동안 반복하는 Idle 애니메이션입니다.")]
        [SerializeField] private IdleInput idle = new();
        [Tooltip("배치에 성공한 순간 한 번 재생하는 Drop 애니메이션입니다. 끝나면 Idle로 돌아갑니다.")]
        [SerializeField] private DropInput drop = new();
        [Tooltip("배치에 성공했을 때 내는 이펙트 목록입니다. 0개 이상이며, 같은 종류를 여러 번 넣어도 모두 나옵니다.")]
        [SerializeField] private List<ArtifactDropEffectEntry> dropEffects = new();

        /// <exception cref="InvalidOperationException">값이 규칙에 맞지 않을 때입니다(문구에 SO 이름·칸·이유).</exception>
        internal ArtifactPresentationData ToData()
        {
            string owner = $"[ArtifactPresentation] {name}";
            IdleInput idleInput = idle ?? new IdleInput();
            DropInput dropInput = drop ?? new DropInput();
            var effects = new ArtifactDropEffect[dropEffects?.Count ?? 0];
            for (int i = 0; i < effects.Length; i++)
            {
                ArtifactDropEffectEntry entry = dropEffects[i]
                    ?? throw new InvalidOperationException($"{owner} dropEffects[{i}]: 빈 항목입니다.");
                effects[i] = entry.ToValue($"{owner} dropEffects[{i}]");
            }
            return new ArtifactPresentationData(idleInput.Clip, idleInput.Speed, idleInput.PlayWhileDragging,
                dropInput.Clip, dropInput.Speed, dropInput.ToIdleBlendSeconds, effects, owner);
        }

        [Serializable]
        private sealed class IdleInput
        {
            [Tooltip("반복할 Idle 클립입니다. 비우면 기본 자세로 둡니다.")]
            [SerializeField] private AnimationClip clip;
            [Tooltip("재생 배율입니다. 1은 기본, 2는 두 배 빠르기입니다. 0보다 커야 합니다.")]
            [SerializeField, Min(0.01f)] private float speed = 1f;
            [Tooltip("끄는 동안의 드래그 모델에도 Idle을 재생할지입니다. 애니메이션이 드래그에 어색하면 끕니다(끄면 드래그 모델은 기본 자세).")]
            [SerializeField] private bool playWhileDragging = true;

            internal AnimationClip Clip => clip;
            internal float Speed => speed;
            internal bool PlayWhileDragging => playWhileDragging;
        }

        [Serializable]
        private sealed class DropInput
        {
            [Tooltip("배치 성공 때 한 번 재생할 Drop 클립입니다. 비우면 동작 없이 이펙트만 냅니다. 이펙트를 맞출 순간이 있으면 그 프레임에 ClipEvent 이벤트를 찍습니다(선택).")]
            [SerializeField] private AnimationClip clip;
            [Tooltip("재생 배율입니다. 클립의 ClipEvent 시각에도 같이 적용되고, 이펙트 지연(초)·섞기 초는 바꾸지 않습니다. 0보다 커야 합니다.")]
            [SerializeField, Min(0.01f)] private float speed = 1f;
            [Tooltip("Drop 끝에서 Idle/기본 자세로 섞는 초입니다. 0이면 바로 바뀝니다.")]
            [SerializeField, Min(0f)] private float toIdleBlendSeconds;

            internal AnimationClip Clip => clip;
            internal float Speed => speed;
            internal float ToIdleBlendSeconds => toIdleBlendSeconds;
        }
    }
}
