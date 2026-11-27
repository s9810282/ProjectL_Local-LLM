using System;
using ProjectL.Framework.DataBase;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.LavaChain.Item
{
    /// <summary>
    /// 용암 사슬의 표현 값입니다(용암 사슬 View 설계). 원본 리그의 기준점·재질, 대기 머리, 뻗기·회수 연출, 경고 경로 표지를 담습니다.
    /// 경로·접촉·발동 주기는 Core 값이라 포함하지 않습니다.
    /// </summary>
    internal sealed class LavaChainVisualData : IData
    {
        /// <summary>원본 프리팹에서 <see cref="HeadAnchor"/>와 같은 부모 아래에 있는 ChainMesh 렌더러입니다. 머리 위치·재질의 원본입니다.</summary>
        public SkinnedMeshRenderer SourceRenderer { get; }

        /// <summary>원본 프리팹의 머리 기준점입니다. 표시할 때 이 점이 칸 중심에 놓입니다.</summary>
        public Transform HeadAnchor { get; }

        /// <summary>ChainMesh 로컬 좌표로 추출한 머리(Chain_Base) 메시입니다. 뾰족한 끝은 로컬 -Z입니다.</summary>
        public Mesh HeadMesh { get; }

        /// <summary>머리를 제외한 원본 고리 전체입니다. UV0은 원본 색, UV1은 길이 마스크입니다. 표시가 정점을 읽어 고리 하나씩으로 나누므로 Read/Write가 켜져 있어야 합니다.</summary>
        public Mesh BodyMesh { get; }

        /// <summary>몸통 고리의 길이 마스크 재질입니다.</summary>
        public Material BodyMaterial { get; }

        /// <summary>몸통 메시 로컬 Z축의 반복 간격입니다. 이웃 고리가 맞물리는 길이를 포함합니다.</summary>
        public float BodyRepeatPitch { get; }

        /// <summary>원본 리그 대비 몸통 배율입니다. 몸통만 바뀌고(고리 굵기·길이·간격), 머리와 이어진 자리는 머리를 따라갑니다. 머리 배율과 같은 값이면 원본 비율입니다.</summary>
        public float BodyScale { get; }

        /// <summary>발동마다 처음 뻗기 전에 머리가 제자리에서 드릴처럼 돌며 기다리는 시간입니다(초). 0이면 바로 뻗습니다.</summary>
        public float LaunchWindupSeconds { get; }

        /// <summary>머리 전진 속도입니다(월드 거리/초).</summary>
        public float ExtendSpeed { get; }

        /// <summary>꼬리 회수의 평균 속도입니다(월드 거리/초). 회수 시간 = 사슬 길이 ÷ 이 값이고, 그 안의 빠르기는 <see cref="RetractFeel"/>의 곡선이 정합니다.</summary>
        public float RetractSpeed { get; }

        /// <summary>머리가 마지막 칸에 닿은 뒤 회수를 시작하기 전까지 몸통을 뻗은 채 두는 시간입니다(초).</summary>
        public float RetractHoldSeconds { get; }

        /// <summary>뻗은 채 멈춘 동안의 떨림과 회수 진행 곡선·채찍(좌우 출렁임·튀어 오름·고리 달그락거림)·마지막 스냅입니다.</summary>
        internal LavaChainRetractFeel RetractFeel { get; }

        /// <summary>원본 리그 대비 머리 배율입니다. 머리만 바뀌고 몸통 크기는 <see cref="BodyScale"/>이 정합니다.</summary>
        public float HeadScale { get; }

        /// <summary>칸 표면에서 사슬을 띄우는 거리입니다.</summary>
        public float SurfaceLift { get; }

        /// <summary>머리가 멈춰 있는 동안 위아래로 오르내리는 높이입니다(월드 단위, 가운데 기준 위아래 각각). 0이면 움직이지 않습니다.</summary>
        public float IdleBobHeight { get; }

        /// <summary>오르내림 한 번(위 → 아래 → 위)의 시간입니다(초).</summary>
        public float IdleBobSeconds { get; }

        /// <summary>머리가 앞으로 뻗는 동안 진행 축을 따라 도는 속도입니다(도/초). 0이면 돌지 않습니다.</summary>
        public float DrillDegreesPerSecond { get; }

        /// <summary>오르내림이 잦아들거나 되살아나는 시간과, 회전이 최고 속도에 닿는 시간입니다(초).</summary>
        public float HeadMotionBlendSeconds { get; }

        /// <summary>예고 경로의 가운데 칸에 놓는 바닥 느낌표입니다.</summary>
        public GameObject WarningMarkPrefab { get; }

        /// <summary>표지 크기입니다(칸 대비 비율).</summary>
        public float WarningMarkSize { get; }

        /// <summary>표지를 칸 표시 높이에서 띄우는 거리입니다.</summary>
        public float WarningMarkLift { get; }

        public string DisplayName { get; }
        public string HeadDescription { get; }
        public string WarningDescription { get; }

        /// <exception cref="InvalidOperationException">참조가 비었거나 원본 리그 구조가 맞지 않거나 값이 범위를 벗어날 때입니다.</exception>
        internal LavaChainVisualData(SkinnedMeshRenderer sourceRenderer, Transform headAnchor, Mesh headMesh, Mesh bodyMesh,
            Material bodyMaterial, float bodyRepeatPitch, float bodyScale, float launchWindupSeconds, float extendSpeed, float retractSpeed, float retractHoldSeconds,
            LavaChainRetractFeel retractFeel, float headScale, float surfaceLift, float idleBobHeight, float idleBobSeconds, float drillDegreesPerSecond,
            float headMotionBlendSeconds, GameObject warningMarkPrefab, float warningMarkSize, float warningMarkLift,
            string displayName, string headDescription, string warningDescription)
        {
            // 사슬이 없는 전투도 이 표를 만들므로, 잘못된 값은 사슬 전투까지 기다리지 않고 DB를 만들 때 실패합니다.
            if (sourceRenderer == null || headAnchor == null || headMesh == null ||
                sourceRenderer.sharedMaterial == null || sourceRenderer.transform.parent != headAnchor.parent)
                throw new InvalidOperationException("[LavaChainVisualData] 원본 리그의 렌더러·머리 기준점과 머리 메시 참조를 확인하세요.");
            // 경고의 유일한 표시라 비울 수 없습니다(메테오 표지와 다름).
            if (warningMarkPrefab == null)
                throw new InvalidOperationException("[LavaChainVisualData] 경고 경로 표지 프리팹(warningMarkPrefab)이 필요합니다.");
            if (bodyMesh == null || bodyMaterial == null || !(bodyMesh.bounds.size.z > 0f))
                throw new InvalidOperationException("[LavaChainVisualData] 길이 마스크 재질과 몸통 메시가 필요합니다.");
            // 표시가 몸통 메시의 정점을 읽어 고리 하나씩으로 나눕니다. 읽을 수 없는 메시는 사슬이 처음 나올 때가 아니라 여기서 막습니다.
            if (!bodyMesh.isReadable)
                throw new InvalidOperationException("[LavaChainVisualData] 몸통 메시(bodyMesh)는 Read/Write가 켜져 있어야 합니다. 고리 하나씩으로 나눠 움직입니다.");
            CombatPresentationValueRules.RequirePositive(bodyRepeatPitch, nameof(bodyRepeatPitch));
            CombatPresentationValueRules.RequirePositive(bodyScale, nameof(bodyScale));
            CombatPresentationValueRules.RequireNonNegative(launchWindupSeconds, nameof(launchWindupSeconds));
            CombatPresentationValueRules.RequirePositive(extendSpeed, nameof(extendSpeed));
            CombatPresentationValueRules.RequirePositive(retractSpeed, nameof(retractSpeed));
            CombatPresentationValueRules.RequireNonNegative(retractHoldSeconds, nameof(retractHoldSeconds));
            CombatPresentationValueRules.RequirePositive(headScale, nameof(headScale));
            CombatPresentationValueRules.RequireNonNegative(surfaceLift, nameof(surfaceLift));
            CombatPresentationValueRules.RequireNonNegative(idleBobHeight, nameof(idleBobHeight));
            CombatPresentationValueRules.RequirePositive(idleBobSeconds, nameof(idleBobSeconds));
            CombatPresentationValueRules.RequireNonNegative(drillDegreesPerSecond, nameof(drillDegreesPerSecond));
            CombatPresentationValueRules.RequirePositive(headMotionBlendSeconds, nameof(headMotionBlendSeconds));
            CombatPresentationValueRules.RequirePositive(warningMarkSize, nameof(warningMarkSize));
            CombatPresentationValueRules.RequireNonNegative(warningMarkLift, nameof(warningMarkLift));

            SourceRenderer = sourceRenderer;
            HeadAnchor = headAnchor;
            HeadMesh = headMesh;
            BodyMesh = bodyMesh;
            BodyMaterial = bodyMaterial;
            BodyRepeatPitch = bodyRepeatPitch;
            BodyScale = bodyScale;
            LaunchWindupSeconds = launchWindupSeconds;
            ExtendSpeed = extendSpeed;
            RetractSpeed = retractSpeed;
            RetractHoldSeconds = retractHoldSeconds;
            RetractFeel = retractFeel ?? throw new ArgumentNullException(nameof(retractFeel));
            HeadScale = headScale;
            SurfaceLift = surfaceLift;
            IdleBobHeight = idleBobHeight;
            IdleBobSeconds = idleBobSeconds;
            DrillDegreesPerSecond = drillDegreesPerSecond;
            HeadMotionBlendSeconds = headMotionBlendSeconds;
            WarningMarkPrefab = warningMarkPrefab;
            WarningMarkSize = warningMarkSize;
            WarningMarkLift = warningMarkLift;
            DisplayName = displayName ?? string.Empty;
            HeadDescription = headDescription ?? string.Empty;
            WarningDescription = warningDescription ?? string.Empty;
        }
    }

    [CreateAssetMenu(fileName = "NewLavaChainVisualData", menuName = "ProjectL/Database/View/LavaChainVisualData")]
    internal sealed class LavaChainVisualDataSO : DatabaseItem
    {
        [Header("원본 리그")]
        [Tooltip("원본 프리팹의 HeadAnchor와 같은 부모 아래에 있는 ChainMesh 렌더러입니다. 머리 위치와 재질을 여기서 읽습니다.")]
        [SerializeField] private SkinnedMeshRenderer sourceRenderer;
        [Tooltip("원본 프리팹의 머리 기준점입니다. 표시할 때 이 점이 칸 중심에 놓입니다.")]
        [SerializeField] private Transform headAnchor;
        [Tooltip("ChainMesh 로컬 좌표로 추출한 머리(Chain_Base) 메시입니다.")]
        [SerializeField] private Mesh headMesh;
        [Tooltip("머리를 제외한 원본 고리 전체입니다. UV0은 원본 색, UV1은 길이 마스크에 사용합니다. 고리 하나씩으로 나눠 움직이므로 Read/Write가 켜진 메시여야 합니다(서로 떨어진 덩어리 하나가 고리 하나).")]
        [SerializeField] private Mesh bodyMesh;
        [Tooltip("몸통 고리의 길이 마스크 재질입니다.")]
        [SerializeField] private Material bodyMaterial;
        [Tooltip("몸통 메시 로컬 Z축의 반복 간격입니다. 이웃 고리가 맞물리는 길이를 포함합니다.")]
        [SerializeField, Min(0.01f)] private float bodyRepeatPitch = 28.15912f;
        [Tooltip("원본 리그 대비 몸통 배율입니다. 몸통만 바뀌고(고리 굵기·길이·간격) 머리 크기는 그대로입니다. 머리와 이어진 자리는 머리를 따라갑니다. Head Scale과 같은 값이면 원본 프리팹 비율입니다.")]
        [SerializeField, Min(0.01f)] private float bodyScale = 0.3f;

        [Header("뻗기·회수")]
        [Tooltip("발동마다 처음 뻗기 전에 머리가 제자리에서 드릴처럼 돌며 기다리는 시간(초)입니다. 회전 속도는 '머리 생동감'의 드릴 속도이고, 이 시간이 끝나면 전진 속도로 뻗습니다. 접촉 사이에 다시 뻗을 때는 기다리지 않습니다. 0이면 바로 뻗습니다.")]
        [SerializeField, Min(0f)] private float launchWindupSeconds = 1f;
        [Tooltip("머리 전진 속도입니다(월드 거리/초).")]
        [SerializeField, Min(0.01f)] private float extendSpeed = 10f;
        [Tooltip("꼬리 회수의 평균 속도입니다(월드 거리/초). 회수 시간 = 사슬 길이 ÷ 이 값이고, 그 시간 안의 빠르기 변화는 '회수 손맛'의 진행 곡선이 정합니다. 막힌 칸 접촉 뒤 머리가 성공 칸으로 물러날 때도 이 속도를 씁니다.")]
        [SerializeField, Min(0.01f)] private float retractSpeed = 7f;
        [Tooltip("머리가 마지막 칸에 닿은 뒤 회수를 시작하기 전까지 몸통을 뻗은 채 두는 시간(초)입니다.")]
        [SerializeField, Min(0f)] private float retractHoldSeconds = 0.2f;

        [Header("뻗은 채 멈춤 — 팽팽한 사슬의 떨림")]
        [Tooltip("머리가 마지막 칸에 박힌 뒤 뻗은 채 멈춘 동안(Retract Hold Seconds) 팽팽한 사슬이 좌우로 떠는 최대 폭(월드 단위, 사슬 가운데 기준)입니다. 양 끝(머리·출발점)은 움직이지 않고, 멈춤이 끝날 때까지 잦아듭니다. 0이면 떨지 않습니다.")]
        [SerializeField, Min(0f)] private float twangAmplitude = .2f;
        [Tooltip("떨림의 빠르기(초당 횟수)입니다. 잔물결이 머리에서 꼬리 쪽으로 퍼집니다.")]
        [SerializeField, Min(0f)] private float twangFrequency = 7f;

        [Header("머리 박힘 — 마지막 칸에서 벽에 박히듯")]
        [Tooltip("머리가 마지막 칸에 닿은 순간 진행 방향으로 더 파고드는 거리(월드 단위)입니다. 보이는 머리(와 거기 붙은 사슬)만 나아가고, Core가 정한 머리 칸·접촉 시점은 그대로입니다. 뻗은 채 멈춘 동안 박혀 있다가 회수를 시작하며 빠져나옵니다. 0이면 박히지 않습니다.")]
        [SerializeField, Min(0f)] private float impaleDepth = .5f;
        [Tooltip("닿은 뒤 Impale Depth까지 파고드는 시간(초)입니다. 짧을수록 쾅 박힙니다. 0이면 닿는 프레임에 바로 박힙니다.")]
        [SerializeField, Min(0f)] private float impaleSeconds = .06f;
        [Tooltip("회수를 시작하며 박힌 머리가 제자리로 빠져나오는 시간(초)입니다. 회수 시간보다 길면 회수 시간에 맞춥니다. 0이면 회수 첫 프레임에 바로 빠집니다.")]
        [SerializeField, Min(0f)] private float impaleReleaseSeconds = .15f;

        [Header("회수 손맛 (청소기 선처럼)")]
        [Tooltip("회수 시간 비율(가로 0~1)에 따라 꼬리가 당겨 온 비율(세로 0~1)입니다. 기본은 처음엔 느리다가 점점 빨라져 빨려 들어가는 곡선입니다. 0~1 밖의 값은 잘립니다.")]
        [SerializeField] private AnimationCurve retractCurve = new(new Keyframe(0f, 0f, 0f, 0f), new Keyframe(1f, 1f, 3f, 3f));
        [Tooltip("회수 중 사슬이 좌우로 출렁이는 최대 폭(월드 단위, 꼬리 끝 기준)입니다. 머리에 물린 쪽은 움직이지 않고 꼬리로 갈수록 커지며, 사슬이 짧아질수록 잦아듭니다. 물결이 너무 가팔라 고리가 접힐 정도면(약 40도) 폭을 그만큼 줄여 그립니다. 0이면 좌우로 출렁이지 않습니다.")]
        [SerializeField, Min(0f)] private float whipAmplitude = .7f;
        [Tooltip("출렁이는 사슬이 좌우 가운데를 지날 때 바닥에서 튀어 오르는 최대 높이(월드 단위, 꼬리 끝 기준)입니다. 좌우 끝에서는 바닥에 닿습니다. 0이면 뜨지 않고 바닥에서만 출렁입니다.")]
        [SerializeField, Min(0f)] private float whipLift = .4f;
        [Tooltip("회수를 시작할 때의 사슬 길이 하나에 들어가는 물결 수입니다. 키우면 잘게 꿈틀거립니다. 물결 하나는 고리 6개 길이보다 짧아지지 않습니다(짧은 사슬에서 고리가 번갈아 꺾여 떨려 보이지 않게).")]
        [SerializeField, Min(0f)] private float whipWaves = 2f;
        [Tooltip("물결이 꼬리에서 머리 쪽으로 흘러가는 빠르기(초당 물결 수)입니다.")]
        [SerializeField, Min(0f)] private float whipFrequency = 4.5f;
        [Tooltip("출렁임이 꼬리 쪽으로 갈수록 커지는 정도입니다. 1이면 머리에서 꼬리까지 고르게 커지고, 클수록 끝부분만 크게 휘둘립니다. 1보다 작으면 사슬이 머리에서 꺾여 나옵니다.")]
        [SerializeField, Min(.01f)] private float whipTailBias = 1.3f;
        [Tooltip("떨거나 출렁이는 동안 고리 하나하나가 줄 축을 따라 제 박자로 달그락거리며 도는 최대 각도(도)입니다. 0이면 돌지 않습니다.")]
        [SerializeField, Min(0f)] private float linkRattleDegrees = 12f;
        [Tooltip("고리가 달그락거리는 빠르기(초당 횟수)입니다.")]
        [SerializeField, Min(0f)] private float linkRattleFrequency = 9f;
        [Tooltip("마지막 고리가 머리로 들어가는 순간 머리가 앞으로 튕기는 거리(월드 단위)입니다. 0이면 튕기지 않습니다.")]
        [SerializeField, Min(0f)] private float snapKickDistance = .35f;
        [Tooltip("튕겼다 제자리로 돌아오는 시간(초)입니다.")]
        [SerializeField, Min(.01f)] private float snapKickSeconds = .3f;

        [Header("머리 배치")]
        [Tooltip("원본 리그 대비 머리 배율입니다. 머리만 바뀌고 몸통 크기는 Body Scale이 정합니다.")]
        [SerializeField, Min(0.01f)] private float headScale = 0.3f;
        [Tooltip("칸 표면에서 사슬을 띄우는 거리입니다.")]
        [SerializeField, Min(0f)] private float surfaceLift = 0.2f;

        [Header("머리 생동감")]
        [Tooltip("머리가 멈춰 있는 동안(대기·경고) 위아래로 숨 쉬듯 오르내리는 높이입니다(월드 단위, 가운데 기준 위아래 각각). 0이면 가만히 떠 있습니다.")]
        [SerializeField, Min(0f)] private float idleBobHeight = .06f;
        [Tooltip("오르내림 한 번(위 → 아래 → 위)의 시간(초)입니다.")]
        [SerializeField, Min(.01f)] private float idleBobSeconds = 2.4f;
        [Tooltip("머리가 앞으로 뻗는 동안 진행 축을 따라 드릴처럼 도는 속도(도/초)입니다. 멈추면 감속하며 원래 자세(한 바퀴 단위)로 돌아옵니다. 0이면 돌지 않습니다.")]
        [SerializeField, Min(0f)] private float drillDegreesPerSecond = 900f;
        [Tooltip("사슬이 움직이기 시작하거나 멈출 때 오르내림이 잦아들고 되살아나는 시간이자, 회전이 최고 속도에 닿는 시간(초)입니다.")]
        [SerializeField, Min(.01f)] private float headMotionBlendSeconds = .15f;

        [Header("경고 경로 표지")]
        [Tooltip("예고 경로의 가운데 칸에 놓는 바닥 느낌표 프리팹입니다. 비울 수 없습니다.")]
        [SerializeField] private GameObject warningMarkPrefab;
        [Tooltip("표지 크기입니다(칸 대비 비율).")]
        [SerializeField, Min(.001f)] private float warningMarkSize = .9f;
        [Tooltip("표지를 칸 표시 높이에서 띄우는 거리입니다.")]
        [SerializeField, Min(0f)] private float warningMarkLift = .01f;

        [Header("호버 설명")]
        [Tooltip("머리 칸과 경고 경로 칸에 표시할 이름입니다.")]
        [SerializeField] private string displayName;
        [Tooltip("머리 칸의 설명입니다. {발동까지}는 사슬이 뻗기까지 남은 진영 턴 종료 횟수, {밀림}은 옆으로 미는 칸 수입니다.")]
        [SerializeField, TextArea(2, 6)] private string headDescription;
        [Tooltip("경고 경로 칸의 설명입니다. 머리 설명과 같은 {발동까지}, {밀림} 토큰을 쓸 수 있습니다.")]
        [SerializeField, TextArea(2, 6)] private string warningDescription;

        public override IData GetData() => new LavaChainVisualData(sourceRenderer, headAnchor, headMesh, bodyMesh, bodyMaterial,
            bodyRepeatPitch, bodyScale, launchWindupSeconds, extendSpeed, retractSpeed, retractHoldSeconds,
            new LavaChainRetractFeel(retractCurve, whipAmplitude, whipLift, whipWaves, whipFrequency, whipTailBias,
                linkRattleDegrees, linkRattleFrequency, twangAmplitude, twangFrequency, impaleDepth, impaleSeconds, impaleReleaseSeconds,
                snapKickDistance, snapKickSeconds),
            headScale, surfaceLift, idleBobHeight, idleBobSeconds, drillDegreesPerSecond, headMotionBlendSeconds,
            warningMarkPrefab, warningMarkSize, warningMarkLift, displayName, headDescription, warningDescription);
    }
}
