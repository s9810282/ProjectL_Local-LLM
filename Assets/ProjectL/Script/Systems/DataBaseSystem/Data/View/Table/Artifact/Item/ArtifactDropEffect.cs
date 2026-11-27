using System;
using ProjectL.Systems.DataBaseSystem.Data.Render.Table.Effect.Enum;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.Artifact.Item
{
    /// <summary>
    /// 드롭 이펙트 항목 하나의 입력입니다(아티팩트 Drop·Idle 설계 §3.2). 연출 SO의 목록 칸 하나이며, 목록의 항목은 같은 종류라도 모두 냅니다.
    /// 이펙트 프리팹과 풀 설정은 Render DB가 원본이고, 여기서는 종류·시점·자리 보정만 고릅니다.
    /// </summary>
    [Serializable]
    internal sealed class ArtifactDropEffectEntry
    {
        [Tooltip("낼 이펙트입니다. Render DB 이펙트 표에 등록돼 있어야 합니다(없으면 처음 낼 때 예외). 한 번 터지고 스스로 끝나는 파티클만 넣습니다.")]
        [SerializeField] private EffectType effect = EffectType.Empty;
        [Tooltip("기준 시점입니다. Drop 애니메이션 위의 순간이며 이펙트의 준비·사라짐이 아닙니다. Start = Drop 시작, Event = Drop 클립의 ClipEvent, End = Drop 클립 끝.")]
        [SerializeField] private ArtifactDropEffectAnchor anchor = ArtifactDropEffectAnchor.Start;
        [Tooltip("기준 시점 뒤 이펙트까지의 초입니다. Drop 재생 배율은 적용하지 않습니다.")]
        [SerializeField, Min(0f)] private float delay;
        [Tooltip("놓인 자리(판 위 차지한 칸들의 가운데) 기준 위치 보정입니다. x = 오른쪽, y = 위, z = 아티팩트 앞(놓은 방향 기준), 월드 단위입니다.")]
        [SerializeField] private Vector3 positionOffset;
        [Tooltip("놓은 방향 뒤에 더하는 회전입니다(오일러 각, 도). 예: 위로 뿜는 이펙트를 바닥에 눕히려면 (-90, 0, 0).")]
        [SerializeField] private Vector3 rotationOffset;

        // Unity 직렬화가 쓰는 기본 생성자입니다.
        public ArtifactDropEffectEntry()
        {
        }

        /// <param name="owner">문구에 넣을 연출 SO 이름과 칸입니다.</param>
        /// <exception cref="InvalidOperationException">값이 규칙에 맞지 않을 때입니다(문구에 위치와 이유).</exception>
        internal ArtifactDropEffect ToValue(string owner) =>
            new(effect, anchor, delay, positionOffset, rotationOffset, owner);
    }

    /// <summary>
    /// 드롭 이펙트 항목 하나의 불변 값입니다. 수 조건의 원본은 이 생성자입니다. 위치·회전 보정은 어떤 값이든 뜻이 있어 검사하지 않습니다.
    /// 내는 시각(기준 시점 + 지연)은 Drop 클립을 아는 연출 값(<see cref="ArtifactPresentationData"/>)이 구합니다.
    /// </summary>
    internal sealed class ArtifactDropEffect
    {
        internal ArtifactDropEffect(EffectType effect, ArtifactDropEffectAnchor anchor, float delay,
            Vector3 positionOffset, Vector3 rotationOffset, string owner)
        {
            if (effect == EffectType.Empty || !System.Enum.IsDefined(typeof(EffectType), effect))
                throw new InvalidOperationException($"{owner}: Empty가 아닌 정의된 이펙트 종류가 필요합니다. 현재 {effect}.");
            if (!System.Enum.IsDefined(typeof(ArtifactDropEffectAnchor), anchor))
                throw new InvalidOperationException($"{owner}: 정의된 기준 시점이 필요합니다. 현재 {(int)anchor}.");
            if (float.IsNaN(delay) || float.IsInfinity(delay) || delay < 0f)
                throw new InvalidOperationException($"{owner}: 지연은 0 이상의 유한한 초여야 합니다. 현재 {delay}.");
            Effect = effect;
            Anchor = anchor;
            Delay = delay;
            PositionOffset = positionOffset;
            RotationOffset = Quaternion.Euler(rotationOffset);
        }

        internal EffectType Effect { get; }
        internal ArtifactDropEffectAnchor Anchor { get; }

        /// <summary>기준 시점 뒤 초입니다. Drop 재생 배율을 적용하지 않습니다.</summary>
        internal float Delay { get; }

        /// <summary>놓인 자리 기준 위치 보정입니다(x 오른쪽·y 위·z 아티팩트 앞, 월드 단위).</summary>
        internal Vector3 PositionOffset { get; }

        /// <summary>놓은 방향 뒤에 더하는 회전입니다. 오일러 각 입력을 값을 만들 때 한 번 바꿉니다.</summary>
        internal Quaternion RotationOffset { get; }
    }
}
