using System;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.Terrain.Item
{
    /// <summary>모래지옥이 유닛을 옮기는 연출의 조절값입니다(모래지옥 View 설계 QS2). 모래지옥 지형 외형에만 연결하고, 다음 전투 조립부터 적용됩니다.</summary>
    [CreateAssetMenu(fileName = "QuicksandPresentation", menuName = "ProjectL/Database/View/Quicksand Presentation")]
    internal sealed class QuicksandPresentationSettingsSO : ScriptableObject
    {
        [Header("옮기기 (입구에서 가라앉기 → 숨음 → 출구에서 올라오기)")]
        [Tooltip("입구에서 가라앉는 시간(초)입니다. 점점 빨라집니다.")]
        [SerializeField, Min(0f)] private float sinkSeconds = .5f;
        [Tooltip("가라앉는 깊이이자 출구에서 올라오기 시작하는 깊이입니다(월드 단위). 유닛 키보다 깊어야 바닥 아래로 다 숨습니다.")]
        [SerializeField, Min(0f)] private float depth = 1.5f;
        [Tooltip("바닥 아래에 숨어 있는 시간(초)입니다.")]
        [SerializeField, Min(0f)] private float hiddenSeconds = .15f;
        [Tooltip("출구에서 올라오는 시간(초)입니다. 끝에서 느려집니다.")]
        [SerializeField, Min(0f)] private float riseSeconds = .5f;
        [Tooltip("올라오며 도는 바퀴 수입니다. 0이면 돌지 않습니다.")]
        [SerializeField, Min(0f)] private float riseTurns;

        [Header("소리 (-1 = 프리셋 없음)")]
        [Tooltip("가라앉기 시작 순간의 효과음 프리셋입니다. AudioSystem 슬롯이 생길 때까지는 나지 않습니다.")]
        [SerializeField, Min(-1)] private int sinkSoundPreset = -1;
        [Tooltip("출구에서 올라오기 시작 순간의 효과음 프리셋입니다. AudioSystem 슬롯이 생길 때까지는 나지 않습니다.")]
        [SerializeField, Min(-1)] private int riseSoundPreset = -1;

        [Header("연출 큐")]
        [Tooltip("옮겨지는 유닛마다 내는 이펙트·흔들림입니다. 시점 Start = 입구에서 가라앉기 시작, End = 출구에서 올라오기 끝이고, 자리는 그 시점의 유닛 몸(SubjectBody)만 됩니다. "
            + "지연은 0만 됩니다(도착 칸을 옮기기가 끝나는 순간 그리므로, 늦게 끝나는 큐가 있으면 유닛이 입구로 되돌아가 보임). 플레이어에게 숨은 모래지옥에서는 내지 않습니다. "
            + "Start 이펙트는 Stay In Place를 켜 두기를 권합니다(끄면 몸을 따라가 땅속을 지나 출구로 옮겨 갑니다).")]
        [SerializeField] private CombatVisualCueInput cues = new();

        internal QuicksandPresentationSettingsData GetData() => new(sinkSeconds, depth, hiddenSeconds, riseSeconds, riseTurns,
            sinkSoundPreset, riseSoundPreset,
            (cues ?? throw new InvalidOperationException("[QuicksandPresentationSettingsSO] 연출 큐 칸이 없습니다.")).ToCues());
    }
}
