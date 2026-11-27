using System;
using System.Collections.Generic;
using ProjectL.Framework.DataBase;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.Trait.Item
{
    /// <summary>
    /// 유닛 특성의 표시 이름, 아이콘, 설명과 발동 연출, 흔적 지형 외형입니다. 키는 InGame과 같은 TraitKey입니다.
    /// 발동 연출은 발동 종류마다 한 줄이고(<see cref="TraitActivationVisual"/>, 특성 발동 연출 설계 TA2), 줄이 없는 발동은 화면에 아무것도 내지 않습니다.
    /// 상시 이펙트 목록(<see cref="AlwaysEffects"/>)은 조건이 맞는 동안 늘 보이는 이펙트입니다(이펙트 끝 규칙 설계 EL3).
    /// </summary>
    [Serializable]
    internal sealed class TraitVisualData : IData
    {
        [SerializeField] private TraitKey key;
        [SerializeField] private string displayName;
        [Tooltip("레벨업 특성 획득과 훈련소에서 사용하는 성장 특성 이름입니다.")]
        [SerializeField] private string growthName;
        [Tooltip("레벨업에서 획득할 때 표시하는 설명입니다. 중괄호 안의 토큰은 성장 정의의 값으로 바뀝니다.")]
        [SerializeField, TextArea(2, 6)] private string growthDescription;
        // 운영의 레벨업 단계는 획득만 사용합니다. 저장된 강화형 문구는 유지합니다.
        [SerializeField, HideInInspector] private string enhancedGrowthName;
        [SerializeField, HideInInspector] private string enhancedGrowthDescription;
        [Tooltip("특성 아이콘입니다. 비워도 됩니다.")]
        [SerializeField] private Sprite icon;
        [TextArea(2, 6)]
        [SerializeField] private string description;
        [Tooltip("유닛 정보에서 먼지 연막의 아군 사거리 감소 면제 또는 희생의 사망 방지가 적용될 때 덧붙이는 설명입니다.")]
        [SerializeField, TextArea(1, 3)] private string additionalEffectDescription;
        [Tooltip("대상 유닛에 부착하는 표시 프리팹입니다. 부착물을 붙이는 특성(지금은 가시 폭탄)만 쓰고, 그 특성은 필수입니다(비우면 부트의 DB 생성이 멈춤).")]
        [SerializeField] private GameObject attachmentPrefab;
        [Tooltip("부착물을 대상 몸 상자 윗면 가운데에서 옮길 거리입니다(월드 단위, 유닛 방향 기준 — 유닛이 돌면 같이 돎). "
            + "윗면 높이는 유닛마다 몸 상자에서 정해지므로 키가 다른 유닛도 머리 위에 붙습니다. 0이면 프리팹 피벗이 윗면 가운데에 놓이고, 띄우려면 Y를 올립니다.")]
        [SerializeField] private Vector3 attachmentOffset;
        [Tooltip("대상이 Rider일 때 위치 보정에 더할 월드 Y 보정입니다. 양수면 위로 올립니다. 이펙트 큐의 Rider Y Offset과 같은 규칙(병과가 Rider인 캐릭터만)입니다.")]
        [SerializeField] private float attachmentRiderYOffset;
        [Tooltip("부착물의 회전 보정입니다(유닛 기준 오일러 각, 도). 프리팹 루트 회전 위에 더합니다.")]
        [SerializeField] private Vector3 attachmentRotation;
        [Tooltip("훈련 카드에 나오는 등급 수치 글입니다. {0} 지금, {1} 오르는 양, {2} 다음. 값이 둘인 특성은 {3}·{4}·{5}가 둘째 값입니다. "
            + "숫자 줄을 표시하는 훈련 카드에 필수이며, 효과 여부만 표시하는 카드는 사용하지 않습니다.")]
        [SerializeField] private string rankValueFormat;
        [Tooltip("훈련소 현재·다음 등급에 공통으로 쓰는 문장입니다. {0} 첫 수치, {1} 둘째 수치, {2} 효과 적용 여부. 반경 등 이름 토큰은 게시된 특성 설정에서 읽습니다.")]
        [SerializeField, TextArea(2, 6)] private string rankDescriptionFormat;
        [Tooltip("첫 수치가 발동 기준이면 켭니다. 훈련소에서 바뀐 발동 기준은 노란색으로 표시합니다.")]
        [SerializeField] private bool rankAmountIsActivationThreshold;
        [Tooltip("훈련소 비교 색상입니다. 첫 수치가 효과 수치이고 커질수록 유리하면 켭니다. 게임 판정에는 쓰지 않습니다.")]
        [SerializeField] private bool rankAmountHigherIsBetter = true;
        [Tooltip("둘째 수치가 커질수록 유리하면 켭니다. 게임 판정에는 쓰지 않습니다.")]
        [SerializeField] private bool rankSecondAmountHigherIsBetter = true;
        [Tooltip("훈련 카드에 나오는 효과 적용 여부 글입니다. {0} 현재 상태, {1} 다음 상태이며 두 자리를 모두 사용해야 합니다. "
            + "상태 낱말은 훈련 텍스트 표에서 읽습니다. 효과 여부가 등록된 특성에만 설정합니다.")]
        [TextArea(1, 3)]
        [SerializeField] private string rankEffectFormat;
        [Tooltip("이 특성이 발동할 때의 연출입니다. 발동 종류마다 한 줄이고, 줄이 없는 발동은 화면에 아무것도 내지 않습니다(지금과 같음).")]
        [SerializeField] private List<TraitActivationVisual> activations = new();
        [Tooltip("조건이 맞는 동안 몸에 늘 붙어 보이는 이펙트 목록입니다(희생·굳건한 의지 등). 항목마다 조건 하나와 이펙트 하나입니다. "
            + "끝은 조건이 정합니다(조건이 켜지면 내고 꺼지면 거둠). 조건이 꺼질 때까지 남아야 하므로 반복(Loop)·링 버퍼 파티클이 맞습니다.")]
        [SerializeField] private List<TraitAlwaysEffectEntry> alwaysEffects = new();
        [Tooltip("이 특성이 이동 경로에 남기는 흔적 지형(땅 다지기·먼지 연막)의 외형입니다. 흔적을 남기지 않는 특성은 비워 둡니다. "
            + "흔적을 남기는 특성인데 비우면 그 흔적은 그리지 않습니다(경고 한 번). 칸 하나에 흔적 하나씩, 칸 표면(타일·지형 윗면) 가운데에 놓습니다.")]
        [SerializeField] private GameObject trailPrefab;
        [Tooltip("흔적 외형을 칸 표면 가운데에서 옮길 거리입니다(필드 기준, 월드 단위). 바닥과 겹쳐 깜박이면 Y를 조금 올립니다.")]
        [SerializeField] private Vector3 trailLocalOffset;
        [Tooltip("먼지 연막 칸에 호버했을 때의 설명입니다. 비우면 설명 없이 범위만 표시합니다. "
            + "{사거리감소량}·{피해감소율}은 연막의 현재 수치로 바뀝니다. 특성 아이콘의 Description과 따로 작성합니다.")]
        [TextArea(2, 6)]
        [SerializeField] private string trailDescription;
        // 상시 이펙트 값입니다. DB 생성 검사(Validate)가 만들고, 같은 연결 동안 같은 객체를 돌려줍니다(유지 표시 부품이 값 객체로 "같은 이펙트"를 가림).
        [NonSerialized] private IReadOnlyList<TraitAlwaysEffect> _always;

        public TraitKey Key => key;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? key.ToString() : displayName;
        internal string GrowthName => string.IsNullOrEmpty(growthName) ? null : growthName;
        internal string GrowthDescription => growthDescription ?? string.Empty;
        internal string EnhancedGrowthName => string.IsNullOrEmpty(enhancedGrowthName) ? null : enhancedGrowthName;
        internal string EnhancedGrowthDescription => enhancedGrowthDescription ?? string.Empty;
        /// <summary>비어 있으면 null입니다.</summary>
        public Sprite Icon => icon;
        public string Description => description ?? string.Empty;
        internal string AdditionalEffectDescription => additionalEffectDescription;
        internal GameObject AttachmentPrefab => attachmentPrefab;
        /// <summary>부착물을 몸 상자 윗면 가운데에서 옮길 거리입니다(월드 단위, 유닛 방향 기준).</summary>
        internal Vector3 AttachmentOffset => attachmentOffset;
        /// <summary>대상이 Rider일 때 더할 월드 Y 보정입니다. Rider 판정은 이펙트 창구(<c>CombatEffectWindow.AdditionalWorldOffsetOf</c>) 한 곳입니다.</summary>
        internal float AttachmentRiderYOffset => attachmentRiderYOffset;
        /// <summary>부착물의 회전 보정입니다(유닛 기준). 프리팹 루트 회전 위에 더합니다.</summary>
        internal Quaternion AttachmentRotation => Quaternion.Euler(attachmentRotation);

        /// <summary>
        /// 대상 유닛에 부착물을 붙이는 특성인지입니다. 지금은 가시 폭탄뿐이고, 전투 사건 재생 조립이 그 줄과 부착물 프리팹을 필수로 읽습니다.
        /// 그래서 표에 그 줄이 있고 프리팹이 있는지를 부트의 DB 생성에서 확인합니다(가시 폭탄 Phase 4 D2). 규칙의 원본은 이곳 하나입니다.
        /// </summary>
        internal static bool RequiresAttachment(TraitKey key) => key == TraitKey.ThornBomb;
        /// <summary>등급 수치 글의 꼴입니다. 숫자 줄을 표시하지 않는 특성은 비어 있습니다.</summary>
        internal string RankValueFormat => rankValueFormat;
        internal string RankDescriptionFormat => rankDescriptionFormat;
        internal bool RankAmountIsActivationThreshold => rankAmountIsActivationThreshold;
        internal bool RankAmountHigherIsBetter => rankAmountHigherIsBetter;
        internal bool RankSecondAmountHigherIsBetter => rankSecondAmountHigherIsBetter;
        /// <summary>현재·다음 효과 적용 여부를 표시하는 글의 꼴입니다. 숫자 전용 특성은 비어 있습니다.</summary>
        internal string RankEffectFormat => rankEffectFormat;
        /// <summary>먼지 연막 칸 호버의 전용 설명입니다. 빈 값이면 설명 패널을 열지 않습니다.</summary>
        public string TrailDescription => trailDescription ?? string.Empty;

        /// <summary>그 발동 종류의 방향을 가리지 않는(Any) 연출 줄입니다. 없으면 false입니다(그 발동은 화면에 아무것도 내지 않음).</summary>
        internal bool TryGetActivation(TraitActivationKind kind, out TraitActivationVisual activation) =>
            TryGetActivation(kind, CombatActivationDirection.Any, out activation);

        /// <summary>
        /// 그 발동 종류의 줄 하나입니다(Any 줄이 먼저, 없으면 첫 방향 줄). 줄 목록을 보여 주는 도구(특성 연출 확인 도구)가 씁니다.
        /// 재생은 방향까지 보고 고르므로 이 함수를 쓰지 않습니다.
        /// </summary>
        internal bool TryGetFirstActivation(TraitActivationKind kind, out TraitActivationVisual activation)
        {
            if (TryGetActivation(kind, out activation))
                return true;
            if (activations != null)
                for (int i = 0; i < activations.Count; i++)
                    if (activations[i] != null && activations[i].Kind == kind)
                    {
                        activation = activations[i];
                        return true;
                    }
            activation = null;
            return false;
        }

        /// <summary>
        /// 그 발동 종류·방향과 꼭 맞는 연출 줄입니다(이펙트 끝 규칙 설계 EL7). 없으면 false입니다. 방향 줄이 없을 때 Any 줄로 가는 것은 쓰는 쪽(View 발동 줄 보관)이 정합니다.
        /// </summary>
        internal bool TryGetActivation(TraitActivationKind kind, CombatActivationDirection direction, out TraitActivationVisual activation)
        {
            if (activations != null)
            {
                for (int i = 0; i < activations.Count; i++)
                {
                    if (activations[i] != null && activations[i].Kind == kind && activations[i].Direction == direction)
                    {
                        activation = activations[i];
                        return true;
                    }
                }
            }
            activation = null;
            return false;
        }

        /// <summary>
        /// 조건이 맞는 동안 늘 보이는 이펙트 목록입니다(이펙트 끝 규칙 설계 EL3). 항목 번호가 유지 이펙트 열쇠의 일부입니다. 비어 있으면 빈 목록입니다.
        /// </summary>
        internal IReadOnlyList<TraitAlwaysEffect> AlwaysEffects => _always ??= BuildAlways();

        /// <summary>발동 연출 줄 목록입니다(빈 칸 없음, DB 생성 때 검사). 줄을 모두 훑는 곳(몸 글자 프리팹 모으기)이 씁니다.</summary>
        internal IReadOnlyList<TraitActivationVisual> Activations =>
            activations != null ? activations.AsReadOnly() : (IReadOnlyList<TraitActivationVisual>)Array.Empty<TraitActivationVisual>();

        /// <summary>
        /// 이 특성이 남기는 흔적 지형의 외형입니다(특성 시스템 View 설계 TS7, 결정 Q-TS5 A). 프리팹이 없으면 false입니다(그 흔적은 그리지 않음).
        /// 어느 특성이 흔적을 남기는지는 Core가 정하고, 이 칸은 외형만 줍니다.
        /// </summary>
        internal bool TryGetTrail(out GameObject prefab, out Vector3 localOffset)
        {
            prefab = trailPrefab;
            localOffset = trailLocalOffset;
            return trailPrefab != null;
        }

        internal void Validate()
        {
            if (key == TraitKey.None || !System.Enum.IsDefined(typeof(TraitKey), key))
                throw new InvalidOperationException($"[TraitVisualData] Trait key is invalid. Key: {key}");
            if (!IsFinite(trailLocalOffset))
                throw new InvalidOperationException($"[TraitVisualData] 흔적 위치 보정이 유한한 수가 아닙니다. Key: {key}, Offset: {trailLocalOffset}");
            if (!IsFinite(attachmentOffset) || !IsFinite(attachmentRotation) || !float.IsFinite(attachmentRiderYOffset))
                throw new InvalidOperationException($"[TraitVisualData] 부착물 위치·회전 보정이 유한한 수가 아닙니다. Key: {key}, Offset: {attachmentOffset}, Rotation: {attachmentRotation}, Rider Y: {attachmentRiderYOffset}");
            if (RequiresAttachment(key) && attachmentPrefab == null)
                throw new InvalidOperationException($"[TraitVisualData] 부착물을 붙이는 특성은 부착물 프리팹이 필요합니다. Key: {key}");
            ValidateRankValueFormat();
            ValidateRankEffectFormat();
            // 연결마다 새로 만들어 인스펙터에서 고친 값을 다음 DB 생성부터 씁니다.
            _always = BuildAlways();
            if (activations == null)
                return;
            var kinds = new HashSet<(TraitActivationKind, CombatActivationDirection)>();
            for (int i = 0; i < activations.Count; i++)
            {
                TraitActivationVisual activation = activations[i]
                    ?? throw new InvalidOperationException($"[TraitVisualData] 발동 연출 줄 {i}이 비었습니다. Key: {key}");
                activation.Validate(key);
                if (!kinds.Add((activation.Kind, activation.Direction)))
                    throw new InvalidOperationException($"[TraitVisualData] 발동 연출 줄이 같은 발동 종류·방향을 두 번 씁니다. Key: {key}, Kind: {activation.Kind}, Direction: {activation.Direction}");
            }
        }

        private void ValidateRankValueFormat()
        {
            if (string.IsNullOrWhiteSpace(rankValueFormat))
                return;
            try
            {
                string.Format(rankValueFormat, new object[6]);
            }
            catch (FormatException error)
            {
                throw new InvalidOperationException($"[TraitVisualData] 등급 수치 글의 꼴이 맞지 않습니다. Key: {key}", error);
            }
        }

        private void ValidateRankEffectFormat()
        {
            if (string.IsNullOrWhiteSpace(rankEffectFormat))
            {
                return;
            }

            // 실제 치환 결과로 확인하므로 이스케이프된 중괄호는 값 자리로 세지 않습니다.
            const string currentMarker = "\u001F현재효과\u001F";
            const string nextMarker = "\u001F다음효과\u001F";
            string formatted;
            try
            {
                formatted = string.Format(rankEffectFormat, currentMarker, nextMarker);
            }
            catch (FormatException error)
            {
                throw new InvalidOperationException($"[TraitVisualData] rankEffectFormat의 꼴이 맞지 않습니다. Key: {key}", error);
            }

            if (!formatted.Contains(currentMarker) || !formatted.Contains(nextMarker))
            {
                throw new InvalidOperationException($"[TraitVisualData] rankEffectFormat에 현재 {{0}}와 다음 {{1}} 자리가 모두 필요합니다. Key: {key}");
            }
        }

        private IReadOnlyList<TraitAlwaysEffect> BuildAlways()
        {
            if (alwaysEffects == null || alwaysEffects.Count == 0)
                return Array.Empty<TraitAlwaysEffect>();
            var values = new TraitAlwaysEffect[alwaysEffects.Count];
            for (int i = 0; i < alwaysEffects.Count; i++)
            {
                string context = $"[TraitVisualData] Key: {key}, 상시 이펙트 {i}";
                TraitAlwaysEffectEntry entry = alwaysEffects[i] ?? throw new InvalidOperationException($"{context}: 항목이 비었습니다.");
                try
                {
                    values[i] = entry.ToData(context);
                }
                catch (ArgumentOutOfRangeException error)
                {
                    throw new InvalidOperationException($"{context}: {error.Message}", error);
                }
            }
            return Array.AsReadOnly(values);
        }

        private static bool IsFinite(Vector3 value) =>
            float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);
    }

    [CreateAssetMenu(fileName = "NewTraitVisualData", menuName = "ProjectL/Database/View/TraitVisualData")]
    internal sealed class TraitVisualDataSO : DatabaseItem
    {
        [SerializeField] private TraitVisualData traitVisualData = new();

        public override IData GetData() => traitVisualData;
    }
}
