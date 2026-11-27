using System;
using ProjectL.Framework.DataBase;
using ProjectL.Systems.DataBaseSystem.Data.Render.Table.Effect.Enum;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.Meteor.Item
{
    /// <summary>
    /// 메테오(운석)의 표현 값입니다(메테오 View 설계 MT1). 운석 칸·순서·피해·불길 수명은 Core 값이라 포함하지 않습니다.
    /// </summary>
    internal sealed class MeteorVisualData : IData
    {
        /// <summary>
        /// 운석 낙하 이펙트입니다(Render 이펙트 표, 기본 <see cref="EffectType.Meteorite"/> = 민형님 Meteo.prefab). 떨어짐·꼬리를 이펙트가 모두 그리고
        /// View는 운석 자리에 내기만 합니다(설계 MT3 2판). 비울 수 없습니다.
        /// </summary>
        public EffectType FallEffect { get; }

        /// <summary>낙하 이펙트의 착지 자리 기준 위치 보정입니다(월드 단위, 필드 방향 기준).</summary>
        public Vector3 FallPositionOffset { get; }

        /// <summary>낙하 이펙트의 회전 보정입니다(오일러 각).</summary>
        public Vector3 FallRotationOffset { get; }

        /// <summary>
        /// 낙하 이펙트를 낸 뒤 땅에 닿는 순간까지의 시간입니다(초). 이 순간에 충돌 큐·소리·불길·그 운석의 피해가 납니다.
        /// 이펙트 프리팹의 돌이 땅에 닿는 시간과 맞춥니다(Meteo.prefab은 약 1초). 이 순간 이펙트를 거둬 꼬리가 사그라듭니다.
        /// </summary>
        public float ImpactDelaySeconds { get; }

        /// <summary>충돌 사건이 시작된 뒤 낙하 이펙트를 내기까지 기다리는 시간입니다(초). 운석 사이 간격을 벌릴 때 씁니다. 0이면 바로 냅니다.</summary>
        public float DropDelaySeconds { get; }

        /// <summary>경고 운석마다 가운데 칸에 눕혀 놓는 표지입니다. 없으면 경고 칸 강조만 보입니다(계획 TP-7, 설계 Q-MT7 A).</summary>
        public GameObject WarningMarkPrefab { get; }

        /// <summary>표지 판의 크기입니다(칸 대비 비율).</summary>
        public float WarningMarkSize { get; }

        /// <summary>표지를 칸 표시 높이에서 띄우는 거리입니다.</summary>
        public float WarningMarkLift { get; }

        /// <summary>경고 시작의 이펙트·흔들림입니다. 이펙트 자리는 경고 운석마다 그 가운데입니다.</summary>
        internal CombatEventCues WarningCues { get; }

        /// <summary>운석이 땅에 닿는 순간의 이펙트·흔들림입니다. 이펙트 자리는 그 운석 가운데입니다.</summary>
        internal CombatEventCues ImpactCues { get; }

        /// <summary>불길 칸마다 두는 지속 이펙트 종류입니다. <see cref="EffectType.Empty"/>면 이펙트 없이 강조만 보입니다(계획 TP-8).</summary>
        public EffectType FlameEffect { get; }

        /// <summary>불길 이펙트의 칸 표면 기준 위치 보정입니다(월드 단위, 필드 방향 기준).</summary>
        public Vector3 FlamePositionOffset { get; }

        /// <summary>불길 이펙트의 회전 보정입니다(오일러 각).</summary>
        public Vector3 FlameRotationOffset { get; }

        /// <summary>경고 칸 호버 설명의 이름입니다.</summary>
        public string DisplayName { get; }

        /// <summary>불길 칸 호버 설명의 이름입니다.</summary>
        public string FlameDisplayName { get; }

        /// <summary>경고 칸 호버 설명 틀입니다.</summary>
        public string WarningDescription { get; }

        /// <summary>불길 칸 호버 설명 틀입니다.</summary>
        public string FlameDescription { get; }

        /// <exception cref="InvalidOperationException">낙하 이펙트가 비었거나 값이 범위를 벗어날 때입니다.</exception>
        /// <exception cref="ArgumentException">큐가 칸 규칙에 맞지 않을 때입니다.</exception>
        internal MeteorVisualData(EffectType fallEffect, Vector3 fallPositionOffset, Vector3 fallRotationOffset, float impactDelaySeconds,
            float dropDelaySeconds, GameObject warningMarkPrefab, float warningMarkSize, float warningMarkLift,
            CombatEventCues warningCues, CombatEventCues impactCues, EffectType flameEffect, Vector3 flamePositionOffset,
            Vector3 flameRotationOffset, string displayName, string flameDisplayName, string warningDescription, string flameDescription)
        {
            if (!CombatPresentationEffectRules.IsPlayable(fallEffect))
                throw new InvalidOperationException($"[MeteorVisualData] 낙하 이펙트(fallEffect)는 Empty가 아닌 정의된 종류여야 합니다: {fallEffect}");
            RequireFinite(fallPositionOffset, nameof(fallPositionOffset));
            RequireFinite(fallRotationOffset, nameof(fallRotationOffset));
            RequirePositive(impactDelaySeconds, nameof(impactDelaySeconds));
            RequireNotNegative(dropDelaySeconds, nameof(dropDelaySeconds));
            RequirePositive(warningMarkSize, nameof(warningMarkSize));
            RequireNotNegative(warningMarkLift, nameof(warningMarkLift));
            if (warningCues == null) throw new ArgumentNullException(nameof(warningCues));
            if (impactCues == null) throw new ArgumentNullException(nameof(impactCues));
            CombatPresentationCueRules.Require(warningCues, CombatCueEvent.MeteorWarning, "[MeteorVisualData]");
            CombatPresentationCueRules.Require(impactCues, CombatCueEvent.MeteorImpact, "[MeteorVisualData]");
            if (!CombatPresentationEffectRules.IsKnown(flameEffect))
                throw new InvalidOperationException($"[MeteorVisualData] 정의되지 않은 불길 이펙트입니다: {flameEffect}");
            RequireFinite(flamePositionOffset, nameof(flamePositionOffset));
            RequireFinite(flameRotationOffset, nameof(flameRotationOffset));

            FallEffect = fallEffect;
            FallPositionOffset = fallPositionOffset;
            FallRotationOffset = fallRotationOffset;
            ImpactDelaySeconds = impactDelaySeconds;
            DropDelaySeconds = dropDelaySeconds;
            WarningMarkPrefab = warningMarkPrefab;
            WarningMarkSize = warningMarkSize;
            WarningMarkLift = warningMarkLift;
            WarningCues = warningCues;
            ImpactCues = impactCues;
            FlameEffect = flameEffect;
            FlamePositionOffset = flamePositionOffset;
            FlameRotationOffset = flameRotationOffset;
            DisplayName = displayName ?? string.Empty;
            FlameDisplayName = flameDisplayName ?? string.Empty;
            WarningDescription = warningDescription ?? string.Empty;
            FlameDescription = flameDescription ?? string.Empty;
        }

        /// <summary>불길 이펙트를 내는지입니다. 비어 있으면 강조 층만 보입니다.</summary>
        internal bool HasFlameEffect => FlameEffect != EffectType.Empty;

        private static void RequirePositive(float value, string name)
        {
            if (!float.IsFinite(value) || value <= 0f)
                throw new InvalidOperationException($"[MeteorVisualData] {name}은(는) 유한한 양수여야 합니다: {value}");
        }

        private static void RequireNotNegative(float value, string name)
        {
            if (!float.IsFinite(value) || value < 0f)
                throw new InvalidOperationException($"[MeteorVisualData] {name}은(는) 0 이상의 유한한 값이어야 합니다: {value}");
        }

        private static void RequireFinite(Vector3 value, string name)
        {
            if (!float.IsFinite(value.x) || !float.IsFinite(value.y) || !float.IsFinite(value.z))
                throw new InvalidOperationException($"[MeteorVisualData] {name}은(는) 유한한 값이어야 합니다: {value}");
        }
    }

    [CreateAssetMenu(fileName = "NewMeteorVisualData", menuName = "ProjectL/Database/View/MeteorVisualData")]
    internal sealed class MeteorVisualDataSO : DatabaseItem
    {
        [Header("운석 낙하 이펙트")]
        [Tooltip("운석 낙하 이펙트 종류입니다(Render DB 이펙트 표). 기본 Meteor = Meteo.prefab(돌이 위에서 떨어지며 불·연기 꼬리). 떨어짐은 이펙트가 모두 그리고 View는 운석 가운데 자리에 냅니다. Empty는 안 됩니다.")]
        [SerializeField] private EffectType fallEffect = EffectType.Meteorite;
        [Tooltip("낙하 이펙트의 착지 자리(운석 칸들의 가운데, 가장 높은 칸 표면) 기준 위치 보정입니다(월드 단위, 필드 방향 기준).")]
        [SerializeField] private Vector3 fallPositionOffset;
        [Tooltip("낙하 이펙트의 회전 보정입니다(오일러 각).")]
        [SerializeField] private Vector3 fallRotationOffset;
        [Tooltip("낙하 이펙트를 낸 뒤 땅에 닿는 순간까지의 시간(초)입니다. 이 순간 충돌 큐·소리·불길과 그 운석에 맞은 유닛의 피격이 함께 나고, 낙하 이펙트를 거둬 꼬리가 사그라듭니다. 이펙트의 돌이 땅에 닿는 시간과 맞추세요(Meteo.prefab은 약 1초).")]
        [SerializeField, Min(.001f)] private float impactDelaySeconds = 1f;
        [Tooltip("충돌 사건이 시작된 뒤 낙하 이펙트를 내기까지 기다리는 시간(초)입니다. 운석은 Core 사건 순서대로 하나씩 떨어지며, 운석 사이 간격을 벌릴 때 씁니다. 0이면 바로 냅니다.")]
        [SerializeField, Min(0f)] private float dropDelaySeconds = .1f;

        [Header("경고 표지")]
        [Tooltip("경고 운석마다 가운데 칸에 눕혀 놓는 표지 프리팹입니다. 비워도 되고, 그러면 경고 칸 강조만 보입니다.")]
        [SerializeField] private GameObject warningMarkPrefab;
        [Tooltip("표지 판의 크기입니다(칸 대비 비율).")]
        [SerializeField, Min(.001f)] private float warningMarkSize = 1.5f;
        [Tooltip("표지를 칸 표시 높이에서 띄우는 거리입니다.")]
        [SerializeField, Min(0f)] private float warningMarkLift = .01f;

        [Header("연출 큐")]
        [Tooltip("경고 시작의 이펙트·흔들림입니다. 시점은 Start만, 이펙트 자리는 EventCell(= 경고 운석마다 그 가운데)만 됩니다.")]
        [SerializeField] private CombatVisualCueInput warningCues = new();
        [Tooltip("운석이 땅에 닿는 순간의 이펙트·흔들림입니다. 시점은 End만, 이펙트 자리는 EventCell(= 그 운석 가운데)만 됩니다.")]
        [SerializeField] private CombatVisualCueInput impactCues = new();

        [Header("불길")]
        [Tooltip("불길 칸마다 두는 지속 이펙트 종류입니다(Render DB 이펙트 표에 등록된 것). Empty면 이펙트 없이 강조 층만 보입니다.")]
        [SerializeField] private EffectType flameEffect = EffectType.Empty;
        [Tooltip("불길 이펙트의 칸 표면 기준 위치 보정입니다(월드 단위, 필드 방향 기준).")]
        [SerializeField] private Vector3 flamePositionOffset;
        [Tooltip("불길 이펙트의 회전 보정입니다(오일러 각).")]
        [SerializeField] private Vector3 flameRotationOffset;

        [Header("호버 설명")]
        [Tooltip("경고 칸 호버 설명의 이름입니다.")]
        [SerializeField] private string displayName;
        [Tooltip("불길 칸 호버 설명의 이름입니다.")]
        [SerializeField] private string flameDisplayName;
        [Tooltip("경고 칸 호버 설명입니다. 쓸 수 있는 토큰: {피해율}(최대 체력 %), {충돌까지}(충돌까지 남은 진영 턴 종료 수), {화상}(화상이 가는 진영 턴 시작 수). 값은 스테이지 Core 설정에서 읽습니다.")]
        [TextArea(2, 6)]
        [SerializeField] private string warningDescription;
        [Tooltip("불길 칸 호버 설명입니다. 쓸 수 있는 토큰: {불길남은}(불길이 꺼질 때까지 남은 진영 턴 종료 수), {화상}(화상이 가는 진영 턴 시작 수).")]
        [TextArea(2, 6)]
        [SerializeField] private string flameDescription;

        public override IData GetData() => new MeteorVisualData(fallEffect, fallPositionOffset, fallRotationOffset, impactDelaySeconds,
            dropDelaySeconds, warningMarkPrefab, warningMarkSize, warningMarkLift,
            (warningCues ?? throw new InvalidOperationException("[MeteorVisualDataSO] 경고 큐 칸이 없습니다.")).ToCues(),
            (impactCues ?? throw new InvalidOperationException("[MeteorVisualDataSO] 충돌 큐 칸이 없습니다.")).ToCues(),
            flameEffect, flamePositionOffset, flameRotationOffset, displayName, flameDisplayName, warningDescription, flameDescription);
    }
}
