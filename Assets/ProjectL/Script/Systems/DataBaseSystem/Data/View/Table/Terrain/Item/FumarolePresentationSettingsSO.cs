using System;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.Terrain.Item
{
    /// <summary>분기공이 턴 끝에 분출하는 연출의 조절값입니다(분기공 View 설계 FM2). 분기공 지형 외형에만 연결하고, 다음 전투 조립부터 적용됩니다.</summary>
    [CreateAssetMenu(fileName = "FumarolePresentation", menuName = "ProjectL/Database/View/Fumarole Presentation")]
    internal sealed class FumarolePresentationSettingsSO : ScriptableObject
    {
        [Header("분출 → 피격")]
        [Tooltip("분출이 시작한 뒤 그 유닛이 맞기(체력이 줄기) 시작할 때까지의 시간(초)입니다. 0이면 분출과 같은 순간에 맞습니다. "
            + "분출 이펙트(Fumarole)는 약 0.1초에 압력 기둥, 0.12초부터 수증기가 솟습니다. 플레이어에게 숨은 분기공에서는 기다리지 않고 바로 맞습니다.")]
        [SerializeField, Min(0f)] private float hitDelaySeconds = .15f;

        [Header("소리 (-1 = 프리셋 없음)")]
        [Tooltip("분출 시작 순간의 효과음 프리셋입니다. AudioSystem 슬롯이 생길 때까지는 나지 않습니다.")]
        [SerializeField, Min(-1)] private int eruptionSoundPreset = -1;

        [Header("연출 큐")]
        [Tooltip("분기공에 서 있던 유닛마다 분출 시작(Start)에 내는 이펙트·흔들림입니다. 자리는 그 분기공 칸(EventCell) 또는 그 유닛 몸(SubjectBody)이고, 지연을 줄 수 있습니다. "
            + "지연이 위의 Hit Delay Seconds보다 길면 그 큐가 날 때까지 맞는 것도 늦어집니다(실제로 맞는 시각 = 둘 중 긴 쪽). "
            + "플레이어에게 숨은 분기공에서는 내지 않습니다. 분출 이펙트는 기다리지 않고 스스로 끝납니다.")]
        [SerializeField] private CombatVisualCueInput cues = new();

        internal FumarolePresentationSettingsData GetData() => new(hitDelaySeconds, eruptionSoundPreset,
            (cues ?? throw new InvalidOperationException("[FumarolePresentationSettingsSO] 연출 큐 칸이 없습니다.")).ToCues());
    }
}
