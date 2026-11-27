using System;
using ProjectL.Systems.DataBaseSystem.Data.Render.Table.Effect.Enum;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.CombatPresentationSettings.Item
{
    /// <summary>
    /// 챕터(맵 키) 하나의 소환 이펙트입니다(2026-11-21 사용자 "챕터 별 소환 이펙트 세팅"). 보스 소환·Nexus 증원·전투 진입 때 적 등장이
    /// 바닥에서 올라오기 시작하는 순간에 그 유닛 칸 바닥에 냅니다. 유닛을 따라가지 않고, 끝 시간이 되면 방출을 멈춰 자연스럽게 사라집니다.
    /// 줄이 없는 챕터는 이펙트 없이 등장합니다. 등장 연출은 이 이펙트를 기다리지 않습니다.
    /// </summary>
    [Serializable]
    internal sealed class CombatChapterSpawnEffect
    {
        [Tooltip("이 줄을 쓰는 챕터의 맵 키입니다(StageMap SO의 mapKey, 1장 = 1). 같은 키를 두 줄에 쓸 수 없습니다.")]
        [SerializeField, Min(1)] private int mapKey = 1;
        [Tooltip("낼 이펙트입니다. Render DB 이펙트 표에 등록돼 있어야 합니다.")]
        [SerializeField] private EffectType effect = EffectType.Empty;
        [Tooltip("유닛 칸 바닥 위치에 더하는 보정입니다(월드 단위).")]
        [SerializeField] private Vector3 positionOffset;
        [Tooltip("이펙트 회전입니다(오일러 각, 월드 기준).")]
        [SerializeField] private Vector3 rotationOffset;
        [Tooltip("올라오기 시작하는 순간부터 이펙트를 낼 때까지의 지연입니다(초). 0이면 올라오기 시작과 함께 냅니다.")]
        [SerializeField, Min(0f)] private float delaySeconds;
        [Tooltip("이펙트를 낸 뒤 방출을 멈출 때까지의 시간입니다(초). 0이면 소환 연출의 올라오는 시간(Summon Rise Seconds)을 씁니다. 반복 프리팹도 이 시간에 멈춥니다.")]
        [SerializeField, Min(0f)] private float endSeconds;

        internal int MapKey => mapKey;
        internal EffectType Effect => effect;
        internal Vector3 PositionOffset => positionOffset;
        internal Vector3 RotationOffset => rotationOffset;
        internal float DelaySeconds => delaySeconds;
        internal float EndSeconds => endSeconds;

        /// <summary>줄 하나의 값 조건을 봅니다. 틀리면 예외입니다.</summary>
        internal void Validate(string context)
        {
            if (mapKey < 1)
                throw new ArgumentOutOfRangeException(context, mapKey, "[CombatChapterSpawnEffect] 맵 키는 1 이상이어야 합니다.");
            if (!CombatPresentationEffectRules.IsPlayable(effect))
                throw new ArgumentOutOfRangeException(context, effect, $"[CombatChapterSpawnEffect] {CombatPresentationEffectRules.PlayableRule}");
            CombatPresentationValueRules.RequireNonNegative(delaySeconds, $"{context}.{nameof(delaySeconds)}");
            CombatPresentationValueRules.RequireNonNegative(endSeconds, $"{context}.{nameof(endSeconds)}");
        }
    }
}
