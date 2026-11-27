using System;
using ProjectL.Framework.DataBase;
using ProjectL.Systems.DataBaseSystem.Data.Render.Table.Effect.Enum;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.WhiteFlame.Item
{
    /// <summary>
    /// 불꽃 한 색의 모습 입력입니다(백염 View 설계 WF10, 계획 TP-3). 프리팹 또는 이펙트 종류 중 정확히 하나를 채웁니다.
    /// 위치·회전 보정은 두 길 모두 칸 표면 자리에 같은 식으로 더합니다(하붑 구름·유지 이펙트와 같은 규칙).
    /// </summary>
    [Serializable]
    internal sealed class WhiteFlameLookInput
    {
        [Tooltip("불꽃 몸 프리팹입니다. 이펙트를 쓰려면 비우고 아래 Effect를 고릅니다(둘 중 정확히 하나).")]
        [SerializeField] private GameObject prefab;
        [Tooltip("불꽃 몸으로 낼 Render 이펙트 종류입니다. 프리팹을 쓰려면 Empty로 둡니다(둘 중 정확히 하나). 이펙트는 불꽃이 있는 동안 계속 보이도록 내고, 불꽃이 움직이면 따라 옮깁니다.")]
        [SerializeField] private EffectType effect = EffectType.Empty;
        [Tooltip("칸 표면 기준 위치 보정입니다(x 오른쪽·y 위·z 앞, 월드 단위).")]
        [SerializeField] private Vector3 positionOffset;
        [Tooltip("칸 회전 뒤에 더하는 회전입니다(오일러 각).")]
        [SerializeField] private Vector3 rotationOffset;

        /// <exception cref="InvalidOperationException">프리팹과 이펙트가 둘 다 비었거나 둘 다 찼을 때, 이펙트 종류가 정의되지 않았을 때입니다.</exception>
        internal WhiteFlameLook ToData(string name) => new(prefab, effect, positionOffset, rotationOffset, name);
    }

    /// <summary>
    /// 불꽃 한 색의 모습 값입니다(백염 View 설계 WF10). 프리팹(<see cref="Prefab"/>) 또는 이펙트(<see cref="Effect"/>) 중 정확히 하나입니다.
    /// 어느 길인지는 몸 부품 하나(View <c>FieldWhiteFlameBody</c>)만 압니다.
    /// </summary>
    internal sealed class WhiteFlameLook
    {
        /// <exception cref="InvalidOperationException">프리팹과 이펙트가 둘 다 비었거나 둘 다 찼을 때, 이펙트 종류가 정의되지 않았을 때입니다.</exception>
        internal WhiteFlameLook(GameObject prefab, EffectType effect, Vector3 positionOffset, Vector3 rotationOffset, string name)
        {
            bool hasPrefab = prefab != null;
            bool hasEffect = effect != EffectType.Empty;
            if (hasPrefab == hasEffect)
                throw new InvalidOperationException($"[WhiteFlameVisualData] {name}: 프리팹과 이펙트 중 정확히 하나를 채워야 합니다(프리팹 {(hasPrefab ? "있음" : "없음")}, 이펙트 {effect}).");
            if (hasEffect && !CombatPresentationEffectRules.IsPlayable(effect))
                throw new InvalidOperationException($"[WhiteFlameVisualData] {name}: {CombatPresentationEffectRules.PlayableRule} 값: {effect}");
            if (!IsFinite(positionOffset) || !IsFinite(rotationOffset))
                throw new InvalidOperationException($"[WhiteFlameVisualData] {name}: 보정 값은 유한해야 합니다.");

            Prefab = prefab;
            Effect = effect;
            PositionOffset = positionOffset;
            RotationOffset = Quaternion.Euler(rotationOffset);
        }

        /// <summary>몸 프리팹입니다. 이펙트 길이면 null입니다.</summary>
        public GameObject Prefab { get; }

        /// <summary>몸 이펙트 종류입니다. 프리팹 길이면 <see cref="EffectType.Empty"/>입니다.</summary>
        internal EffectType Effect { get; }

        /// <summary>이펙트 길인지입니다.</summary>
        internal bool IsEffect => Effect != EffectType.Empty;

        /// <summary>칸 표면 기준 위치 보정입니다(월드 단위).</summary>
        public Vector3 PositionOffset { get; }

        /// <summary>칸 회전 뒤에 더하는 회전입니다.</summary>
        public Quaternion RotationOffset { get; }

        private static bool IsFinite(Vector3 value) => float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);
    }

    /// <summary>
    /// 백염의 표현 값입니다(백염 View 설계 WF2). 불꽃 자리·색·방향·획득·쓸기·보호 수명은 Core 값이라 포함하지 않습니다.
    /// </summary>
    internal sealed class WhiteFlameVisualData : IData
    {
        /// <summary>흰 불꽃(획득할 수 있음)의 모습입니다.</summary>
        internal WhiteFlameLook WhiteLook { get; }

        /// <summary>검은 불꽃(쿨다운 중, 닿으면 화상)의 모습입니다.</summary>
        internal WhiteFlameLook BlackLook { get; }

        /// <summary>다음 이동 방향 화살촉의 재질입니다(<c>_BaseColor</c>가 있어야 함, 계획 TP-7).</summary>
        public Material ArrowMaterial { get; }

        /// <summary>화살촉 길이입니다(필드 로컬 단위, 토네이도 화살촉과 같음 — 칸 간격 1.5 기준).</summary>
        public float ArrowLength { get; }

        /// <summary>화살촉 너비입니다(필드 로컬 단위).</summary>
        public float ArrowWidth { get; }

        /// <summary>화살촉을 칸 표시 높이에서 띄우는 거리입니다.</summary>
        public float ArrowLift { get; }

        /// <summary>흰 불꽃의 화살촉 색입니다(그 길은 획득될 때만 탐).</summary>
        public Color WhiteArrowColor { get; }

        /// <summary>검은 불꽃의 화살촉 색입니다(그 길은 반드시 탐).</summary>
        public Color BlackArrowColor { get; }

        /// <summary>불꽃이 2칸을 움직이는 시간입니다(초, 설계 Q-WF5 A). 천천히 출발해 천천히 멈추고, 가운데 칸은 절반 시각에 지납니다.</summary>
        public float MoveSeconds { get; }

        /// <summary>흰 불꽃을 얻는 순간의 이펙트·흔들림입니다. 이펙트 자리는 얻은 유닛 몸입니다.</summary>
        internal CombatEventCues PickupCues { get; }

        /// <summary>움직이는 검은 불꽃이 칸에 닿아 유닛을 태우는 순간의 이펙트·흔들림입니다. 이펙트 자리는 그 칸입니다.</summary>
        internal CombatEventCues BurnCues { get; }

        /// <summary>불꽃 색이 바뀌는 순간의 이펙트·흔들림입니다. 이펙트 자리는 불꽃 칸입니다.</summary>
        internal CombatEventCues TurnCues { get; }

        /// <summary>불꽃 칸 호버 설명의 이름입니다. 백염 보호·검은 불꽃 화상 상태 설명의 출처 이름으로도 씁니다(계획 TP-14).</summary>
        public string DisplayName { get; }

        /// <summary>흰 불꽃 칸 호버 설명 틀입니다(토큰은 계획 TP-17).</summary>
        public string WhiteDescription { get; }

        /// <summary>검은 불꽃 칸 호버 설명 틀입니다(토큰은 계획 TP-17).</summary>
        public string BlackDescription { get; }

        /// <exception cref="InvalidOperationException">값이 범위를 벗어나거나 모습·재질이 규칙에 맞지 않을 때입니다.</exception>
        /// <exception cref="ArgumentException">큐가 칸 규칙에 맞지 않을 때입니다.</exception>
        internal WhiteFlameVisualData(WhiteFlameLook whiteLook, WhiteFlameLook blackLook,
            Material arrowMaterial, float arrowLength, float arrowWidth, float arrowLift, Color whiteArrowColor, Color blackArrowColor,
            float moveSeconds, CombatEventCues pickupCues, CombatEventCues burnCues, CombatEventCues turnCues,
            string displayName, string whiteDescription, string blackDescription)
        {
            WhiteLook = whiteLook ?? throw new ArgumentNullException(nameof(whiteLook));
            BlackLook = blackLook ?? throw new ArgumentNullException(nameof(blackLook));
            if (arrowMaterial == null)
                throw new InvalidOperationException("[WhiteFlameVisualData] 화살촉 재질(arrowMaterial)이 필요합니다.");
            RequirePositive(arrowLength, nameof(arrowLength));
            RequirePositive(arrowWidth, nameof(arrowWidth));
            RequireNotNegative(arrowLift, nameof(arrowLift));
            RequirePositive(moveSeconds, nameof(moveSeconds));
            if (pickupCues == null) throw new ArgumentNullException(nameof(pickupCues));
            if (burnCues == null) throw new ArgumentNullException(nameof(burnCues));
            if (turnCues == null) throw new ArgumentNullException(nameof(turnCues));
            CombatPresentationCueRules.Require(pickupCues, CombatCueEvent.WhiteFlamePickup, "[WhiteFlameVisualData] 획득 큐");
            CombatPresentationCueRules.Require(burnCues, CombatCueEvent.WhiteFlameBurn, "[WhiteFlameVisualData] 화상 접촉 큐");
            CombatPresentationCueRules.Require(turnCues, CombatCueEvent.WhiteFlameTurn, "[WhiteFlameVisualData] 색 바뀜 큐");

            ArrowMaterial = arrowMaterial;
            ArrowLength = arrowLength;
            ArrowWidth = arrowWidth;
            ArrowLift = arrowLift;
            WhiteArrowColor = whiteArrowColor;
            BlackArrowColor = blackArrowColor;
            MoveSeconds = moveSeconds;
            PickupCues = pickupCues;
            BurnCues = burnCues;
            TurnCues = turnCues;
            DisplayName = displayName ?? string.Empty;
            WhiteDescription = whiteDescription ?? string.Empty;
            BlackDescription = blackDescription ?? string.Empty;
        }

        private static void RequirePositive(float value, string name)
        {
            if (!float.IsFinite(value) || value <= 0f)
                throw new InvalidOperationException($"[WhiteFlameVisualData] {name}은(는) 유한한 양수여야 합니다: {value}");
        }

        private static void RequireNotNegative(float value, string name)
        {
            if (!float.IsFinite(value) || value < 0f)
                throw new InvalidOperationException($"[WhiteFlameVisualData] {name}은(는) 0 이상의 유한한 값이어야 합니다: {value}");
        }
    }

    [CreateAssetMenu(fileName = "NewWhiteFlameVisualData", menuName = "ProjectL/Database/View/WhiteFlameVisualData")]
    internal sealed class WhiteFlameVisualDataSO : DatabaseItem
    {
        [Header("불꽃 모습")]
        [Tooltip("흰 불꽃(밟고 진영 끝까지 서 있으면 보호를 줌)의 모습입니다. 프리팹 또는 이펙트 중 정확히 하나를 채웁니다.")]
        [SerializeField] private WhiteFlameLookInput whiteLook = new();
        [Tooltip("검은 불꽃(쿨다운 중, 들어오거나 지나가면 화상)의 모습입니다. 프리팹 또는 이펙트 중 정확히 하나를 채웁니다.")]
        [SerializeField] private WhiteFlameLookInput blackLook = new();

        [Header("다음 이동 화살촉")]
        [Tooltip("다음 이동 방향 화살촉 재질입니다(_BaseColor가 있어야 함). 화살촉 꼭지는 도착 칸 가운데입니다.")]
        [SerializeField] private Material arrowMaterial;
        [Tooltip("화살촉 길이입니다. 필드 로컬 단위(토네이도 화살촉과 같음)이고, 칸 간격은 보통 1.5입니다.")]
        [SerializeField, Min(.001f)] private float arrowLength = .6f;
        [Tooltip("화살촉 너비입니다. 필드 로컬 단위입니다.")]
        [SerializeField, Min(.001f)] private float arrowWidth = .8f;
        [Tooltip("화살촉을 칸 표시 높이에서 띄우는 거리입니다.")]
        [SerializeField, Min(0f)] private float arrowLift = .05f;
        [Tooltip("흰 불꽃의 화살촉 색입니다. 그 길은 불꽃이 획득될 때만 탑니다.")]
        [SerializeField] private Color whiteArrowColor = new(.9f, .85f, 1f, .9f);
        [Tooltip("검은 불꽃의 화살촉 색입니다. 그 길은 반드시 탑니다.")]
        [SerializeField] private Color blackArrowColor = new(.35f, .1f, .5f, .95f);

        [Header("이동")]
        [Tooltip("불꽃이 2칸을 움직이는 시간(초)입니다. 천천히 출발해 천천히 멈추며 미끄러집니다(가운데에서 대칭). 가운데 칸 유닛은 절반 시각에, 도착 칸 유닛은 끝에 탑니다.")]
        [SerializeField, Min(.001f)] private float moveSeconds = .5f;

        [Header("연출 큐")]
        [Tooltip("흰 불꽃을 얻는 순간의 이펙트·흔들림입니다. 시점은 Start만, 이펙트 자리는 SubjectBody(= 얻은 유닛 몸)만 됩니다.")]
        [SerializeField] private CombatVisualCueInput pickupCues = new();
        [Tooltip("움직이는 검은 불꽃이 칸에 닿아 유닛을 태우는 순간의 이펙트·흔들림입니다. 시점은 Start만, 이펙트 자리는 EventCell(= 접촉 칸)만 됩니다.")]
        [SerializeField] private CombatVisualCueInput burnCues = new();
        [Tooltip("불꽃 색이 바뀌는 순간(흰 → 검 = 획득, 검 → 흰 = 쿨다운 끝)의 이펙트·흔들림입니다. 시점은 Start만, 이펙트 자리는 EventCell(= 불꽃 칸)만 됩니다. 비워도 됩니다.")]
        [SerializeField] private CombatVisualCueInput turnCues = new();

        [Header("호버 설명")]
        [Tooltip("불꽃 칸 호버 설명의 이름입니다. 백염 보호와 검은 불꽃 화상 상태 설명의 출처 이름으로도 씁니다.")]
        [SerializeField] private string displayName = "백염";
        [Tooltip("흰 불꽃 칸 호버 설명입니다. 쓸 수 있는 토큰: {쿨다운}(흰 불꽃은 0), {이동칸}(다음 진영 끝에 움직일 칸 수 — 예고 방향이 있으면 2, 막혔으면 0). 숫자 토큰만 쓸 수 있습니다.")]
        [TextArea(2, 6)]
        [SerializeField] private string whiteDescription;
        [Tooltip("검은 불꽃 칸 호버 설명입니다. 쓸 수 있는 토큰: {쿨다운}(흰색으로 돌아오기까지 남은 진영 끝 수), {이동칸}(다음 진영 끝에 움직일 칸 수 — 예고 방향이 있으면 2, 막혔으면 0). 숫자 토큰만 쓸 수 있습니다.")]
        [TextArea(2, 6)]
        [SerializeField] private string blackDescription;

        public override IData GetData() => new WhiteFlameVisualData(
            (whiteLook ?? throw new InvalidOperationException("[WhiteFlameVisualDataSO] 흰 불꽃 모습 칸이 없습니다.")).ToData("흰 불꽃 모습(whiteLook)"),
            (blackLook ?? throw new InvalidOperationException("[WhiteFlameVisualDataSO] 검은 불꽃 모습 칸이 없습니다.")).ToData("검은 불꽃 모습(blackLook)"),
            arrowMaterial, arrowLength, arrowWidth, arrowLift, whiteArrowColor, blackArrowColor, moveSeconds,
            (pickupCues ?? throw new InvalidOperationException("[WhiteFlameVisualDataSO] 획득 큐 칸이 없습니다.")).ToCues(),
            (burnCues ?? throw new InvalidOperationException("[WhiteFlameVisualDataSO] 화상 접촉 큐 칸이 없습니다.")).ToCues(),
            (turnCues ?? throw new InvalidOperationException("[WhiteFlameVisualDataSO] 색 바뀜 큐 칸이 없습니다.")).ToCues(),
            displayName, whiteDescription, blackDescription);
    }
}
