using System;
using ProjectL.Framework.DataBase;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.LavaEruption.Item
{
    /// <summary>
    /// 용암 분출의 표현 값입니다(용암 분출 View 설계 LE2). 십자 칸·대상·착지 칸·손실·공격 배율은 Core 값이라 포함하지 않습니다.
    /// </summary>
    internal sealed class LavaEruptionVisualData : IData
    {
        /// <summary>경고 십자마다 가운데 칸에 눕혀 놓는 표지입니다. 없으면 경고 칸 강조만 보입니다(설계 Q-LE3 A).</summary>
        public GameObject WarningMarkPrefab { get; }

        /// <summary>표지 판의 크기입니다(칸 대비 비율).</summary>
        public float WarningMarkSize { get; }

        /// <summary>표지를 칸 표시 높이에서 띄우는 거리입니다.</summary>
        public float WarningMarkLift { get; }

        /// <summary>경고 시작의 이펙트·흔들림입니다. 이펙트 자리는 경고 십자마다 그 가운데입니다.</summary>
        internal CombatEventCues WarningCues { get; }

        /// <summary>분출 칸 하나가 터지는 순간의 이펙트·흔들림입니다. 터지는 십자마다 가운데 칸 → 주변 4칸 순서로 칸마다 냅니다(<see cref="ArmDelaySeconds"/>).</summary>
        internal CombatEventCues BurstCues { get; }

        /// <summary>
        /// 십자 가운데 칸이 터진 뒤 주변 4칸이 터지기까지의 시간입니다(초, 2026-11-19 사용자 "중앙칸 -> 주변 4칸 순차"). 분출 큐가 이 순서로 나고,
        /// 그 칸에 서 있던 대상도 그 칸이 터지는 순간에 날아갑니다(가운데 칸에 몸이 걸쳤으면 가운데 차례). 0이면 다섯 칸이 함께 터집니다.
        /// </summary>
        public float ArmDelaySeconds { get; }

        /// <summary>분출 순간 막혀 취소된 십자의 이펙트·흔들림입니다. 자리는 취소된 십자마다 그 가운데입니다(분출과 같은 큐 칸, 계획 TP-8).</summary>
        internal CombatEventCues CancelCues { get; }

        /// <summary>대상 하나가 날아가는 순간의 이펙트·흔들림입니다. 이펙트 자리는 그 대상 몸입니다.</summary>
        internal CombatEventCues LaunchCues { get; }

        /// <summary>날아가는 호의 꼭대기 높이입니다(칸 표면 기준, 설계 LE4).</summary>
        public float LaunchHopHeight { get; }

        /// <summary>출발에서 착지까지 걸리는 시간입니다(초, 거리와 상관없이 같음).</summary>
        public float LaunchHopSeconds { get; }

        /// <summary>경고 칸 호버 설명의 이름입니다. 분출이 준 공격 배율 상태의 출처 이름으로도 씁니다(계획 TP-13).</summary>
        public string DisplayName { get; }

        /// <summary>경고 칸 호버 설명 틀입니다(토큰은 설계 LE6).</summary>
        public string WarningDescription { get; }

        /// <exception cref="InvalidOperationException">값이 범위를 벗어날 때입니다.</exception>
        /// <exception cref="ArgumentException">큐가 칸 규칙에 맞지 않을 때입니다.</exception>
        internal LavaEruptionVisualData(GameObject warningMarkPrefab, float warningMarkSize, float warningMarkLift,
            CombatEventCues warningCues, CombatEventCues burstCues, float armDelaySeconds, CombatEventCues cancelCues, CombatEventCues launchCues,
            float launchHopHeight, float launchHopSeconds, string displayName, string warningDescription)
        {
            RequirePositive(warningMarkSize, nameof(warningMarkSize));
            RequireNotNegative(warningMarkLift, nameof(warningMarkLift));
            if (warningCues == null) throw new ArgumentNullException(nameof(warningCues));
            if (burstCues == null) throw new ArgumentNullException(nameof(burstCues));
            if (cancelCues == null) throw new ArgumentNullException(nameof(cancelCues));
            if (launchCues == null) throw new ArgumentNullException(nameof(launchCues));
            CombatPresentationCueRules.Require(warningCues, CombatCueEvent.LavaEruptionWarning, "[LavaEruptionVisualData] 경고 큐");
            CombatPresentationCueRules.Require(burstCues, CombatCueEvent.LavaEruptionBurst, "[LavaEruptionVisualData] 분출 큐");
            CombatPresentationCueRules.Require(cancelCues, CombatCueEvent.LavaEruptionBurst, "[LavaEruptionVisualData] 취소 큐");
            CombatPresentationCueRules.Require(launchCues, CombatCueEvent.LavaEruptionLaunch, "[LavaEruptionVisualData] 발사 큐");
            RequireNotNegative(armDelaySeconds, nameof(armDelaySeconds));
            RequireNotNegative(launchHopHeight, nameof(launchHopHeight));
            RequirePositive(launchHopSeconds, nameof(launchHopSeconds));

            WarningMarkPrefab = warningMarkPrefab;
            WarningMarkSize = warningMarkSize;
            WarningMarkLift = warningMarkLift;
            WarningCues = warningCues;
            BurstCues = burstCues;
            ArmDelaySeconds = armDelaySeconds;
            CancelCues = cancelCues;
            LaunchCues = launchCues;
            LaunchHopHeight = launchHopHeight;
            LaunchHopSeconds = launchHopSeconds;
            DisplayName = displayName ?? string.Empty;
            WarningDescription = warningDescription ?? string.Empty;
        }

        private static void RequirePositive(float value, string name)
        {
            if (!float.IsFinite(value) || value <= 0f)
                throw new InvalidOperationException($"[LavaEruptionVisualData] {name}은(는) 유한한 양수여야 합니다: {value}");
        }

        private static void RequireNotNegative(float value, string name)
        {
            if (!float.IsFinite(value) || value < 0f)
                throw new InvalidOperationException($"[LavaEruptionVisualData] {name}은(는) 0 이상의 유한한 값이어야 합니다: {value}");
        }
    }

    [CreateAssetMenu(fileName = "NewLavaEruptionVisualData", menuName = "ProjectL/Database/View/LavaEruptionVisualData")]
    internal sealed class LavaEruptionVisualDataSO : DatabaseItem
    {
        [Header("경고 표지")]
        [Tooltip("경고 십자마다 가운데 칸에 눕혀 놓는 표지 프리팹입니다. 비워도 되고, 그러면 경고 칸 강조만 보입니다.")]
        [SerializeField] private GameObject warningMarkPrefab;
        [Tooltip("표지 판의 크기입니다(칸 대비 비율).")]
        [SerializeField, Min(.001f)] private float warningMarkSize = 1f;
        [Tooltip("표지를 칸 표시 높이에서 띄우는 거리입니다.")]
        [SerializeField, Min(0f)] private float warningMarkLift = .01f;

        [Header("연출 큐")]
        [Tooltip("경고 시작의 이펙트·흔들림입니다. 시점은 Start만, 이펙트 자리는 EventCell(= 경고 십자마다 그 가운데)만 됩니다.")]
        [SerializeField] private CombatVisualCueInput warningCues = new();
        [Tooltip("분출 칸 하나가 터지는 순간의 이펙트·흔들림입니다. 시점은 Start만, 이펙트 자리는 EventCell(= 터지는 칸)만 됩니다. 십자마다 가운데 칸에 먼저, 주변 4칸에 Arm Delay Seconds 뒤에 칸마다 냅니다(흔들림도 칸마다 — 겹치면 창구가 더 센 것만 남김).")]
        [SerializeField] private CombatVisualCueInput burstCues = new();
        [Tooltip("십자 가운데 칸이 터진 뒤 주변 4칸이 터지기까지의 시간(초)입니다. 그 칸에 서 있던 대상도 그 칸이 터질 때 날아갑니다(가운데 칸에 몸이 걸쳤으면 가운데 차례). 0이면 다섯 칸이 함께 터집니다.")]
        [SerializeField, Min(0f)] private float armDelaySeconds = .25f;
        [Tooltip("분출 순간 막혀 취소된 십자(구조물이 들어섰거나 들어갈 수 없는 지형이 된 십자)의 이펙트·흔들림입니다. 시점·자리는 분출 큐와 같습니다. 비워도 됩니다.")]
        [SerializeField] private CombatVisualCueInput cancelCues = new();
        [Tooltip("대상 하나가 날아가는 순간의 이펙트·흔들림입니다. 시점은 Start만, 이펙트 자리는 SubjectBody(= 그 대상 몸)만 됩니다. 착지 자리가 없어 제자리에 남는 대상에게도 냅니다.")]
        [SerializeField] private CombatVisualCueInput launchCues = new();

        [Header("날아가기")]
        [Tooltip("날아가는 호의 꼭대기 높이입니다(칸 표면 기준). 0이면 땅 위로 미끄러집니다.")]
        [SerializeField, Min(0f)] private float launchHopHeight = 1.5f;
        [Tooltip("출발에서 착지까지 걸리는 시간(초)입니다. 거리와 상관없이 같습니다. 대상들은 함께 날아 함께 착지합니다.")]
        [SerializeField, Min(.001f)] private float launchHopSeconds = .6f;

        [Header("호버 설명")]
        [Tooltip("경고 칸 호버 설명의 이름입니다. 분출이 준 공격 배율 상태 설명의 출처 이름으로도 씁니다.")]
        [SerializeField] private string displayName;
        [Tooltip("경고 칸 호버 설명입니다. 쓸 수 있는 토큰: {분출까지}(분출까지 남은 진영 턴 종료 수), {피해율}(최대 체력 %), {반경}(날아가는 칸 반경), {배율}(공격 배율 %), {유지}(배율이 가는 자기 턴 수). 값은 스테이지 Core 설정에서 읽습니다.")]
        [TextArea(2, 6)]
        [SerializeField] private string warningDescription;

        public override IData GetData() => new LavaEruptionVisualData(warningMarkPrefab, warningMarkSize, warningMarkLift,
            (warningCues ?? throw new InvalidOperationException("[LavaEruptionVisualDataSO] 경고 큐 칸이 없습니다.")).ToCues(),
            (burstCues ?? throw new InvalidOperationException("[LavaEruptionVisualDataSO] 분출 큐 칸이 없습니다.")).ToCues(),
            armDelaySeconds,
            (cancelCues ?? throw new InvalidOperationException("[LavaEruptionVisualDataSO] 취소 큐 칸이 없습니다.")).ToCues(),
            (launchCues ?? throw new InvalidOperationException("[LavaEruptionVisualDataSO] 발사 큐 칸이 없습니다.")).ToCues(),
            launchHopHeight, launchHopSeconds, displayName, warningDescription);
    }
}
