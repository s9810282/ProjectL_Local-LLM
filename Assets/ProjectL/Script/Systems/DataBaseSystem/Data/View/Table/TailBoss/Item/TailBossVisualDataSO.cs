using System;
using ProjectL.Framework.DataBase;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.TailBoss.Item
{
    /// <summary>
    /// 챕터 2 꼬리 보스 패턴(경고·지형 분쇄·꼬리 노출·휩쓸기)의 표현 값입니다(꼬리 보스 View 설계 TB1, 계획 Ta.1·Ta.2).
    /// 중심 칸·불길 칸·피해·밀림 거리·임계값은 Core 값이라 포함하지 않습니다. 보스 몸 외형은 유닛 외형 표(키 29)가 정합니다.
    /// </summary>
    internal sealed class TailBossVisualData : IData
    {
        /// <summary>
        /// 노출된 꼬리의 모습입니다(필수, 꼬리 보스 View 설계 TB18). 꼬리 보스 패턴이 있는 전투면 하나를 미리 만들어 숨겨 두고, 분쇄 때 중앙 칸에서 솟아 뚫습니다.
        /// Animator가 없어도 됩니다(클립은 꼬리 표시가 직접 재생). 클립 경로 기준은 이 프리팹 루트입니다.
        /// </summary>
        public GameObject TailPrefab { get; }

        /// <summary>꼬리 프리팹 크기에 곱하는 배율입니다(축마다).</summary>
        public Vector3 TailScale { get; }

        /// <summary>꼬리의 칸 바탕 기준 위치 보정입니다(월드 단위, 필드 방향 기준).</summary>
        public Vector3 TailPositionOffset { get; }

        /// <summary>꼬리의 회전 보정입니다(오일러 각, 필드 방향 기준).</summary>
        public Vector3 TailRotationOffset { get; }

        /// <summary>꼬리가 솟아 땅을 뚫는 클립입니다(필수, 설계 TB16·TB17). 분쇄 때 정방향, 회수 때 역방향으로 재생합니다.</summary>
        public AnimationClip TailEmergeClip { get; }

        /// <summary>다 솟은 꼬리가 반복하는 클립입니다(필수, 설계 TB18). 클립의 반복 설정과 상관없이 시각을 돌려 반복합니다.</summary>
        public AnimationClip TailIdleClip { get; }

        /// <summary>꼬리가 맞았을 때 한 번 재생하는 클립입니다(필수, 설계 TB18 — 다 솟은 동안만). 끝나면 Idle 처음으로 돌아갑니다.</summary>
        public AnimationClip TailHitClip { get; }

        /// <summary>솟아 뚫기(회수 때 역재생) 시간(초)입니다. 솟아 뚫기 클립 길이입니다.</summary>
        public float TailEmergeSeconds => TailEmergeClip.length;

        /// <summary>
        /// 분쇄 이펙트가 시작한 뒤 꼬리가 중앙 칸에서 솟기 시작할 때까지의 시간(초)입니다("이펙트가 끝날 때쯤", 설계 Q-TB22 A).
        /// </summary>
        public float TailEmergeDelaySeconds { get; }

        /// <summary>
        /// 꼬리가 솟기 시작한 뒤 땅을 뚫어 대상들이 맞는 순간까지의 시간(초)입니다(설계 Q-TB21 A). 솟아 뚫기 클립 길이 이하입니다.
        /// </summary>
        public float TailPierceHitSeconds { get; }

        /// <summary>
        /// 회수 때 꼬리를 칸 아래로 더 내리는 거리(월드 단위)입니다(꼬리 보스 View 설계 TB20, 계획 TP-55·TP-56). 솟아 뚫기 클립을 역재생하는 동안 같은 시간에 0에서 이 거리까지 곧게 내려가,
        /// 클립 첫 프레임에 남는 부분이 부서진 칸 위로 보이지 않게 합니다. 솟을 때는 쓰지 않습니다.
        /// </summary>
        public float TailRetractDepth { get; }

        /// <summary>꼬리만 맞았을 때(또는 몸과 함께 맞았을 때) 꼬리 쪽에 내는 이펙트·흔들림입니다. 자리는 꼬리 칸입니다(계획 TP-13).</summary>
        internal CombatEventCues TailHitCues { get; }

        /// <summary>경고 중심 칸에 눕혀 놓는 표지입니다. 없으면 강조 층만 보입니다.</summary>
        public GameObject WarningMarkPrefab { get; }

        /// <summary>경고 표지 크기 배율입니다(프리팹 크기에 곱함).</summary>
        public float WarningMarkScale { get; }

        /// <summary>경고 표지를 칸 표시 높이에서 띄우는 거리입니다.</summary>
        public float WarningMarkLift { get; }

        /// <summary>경고 순간의 이펙트·흔들림입니다. 자리는 경고 중심 칸입니다.</summary>
        internal CombatEventCues WarningCues { get; }

        /// <summary>
        /// 지형 분쇄 이펙트(중앙 칸)의 이펙트·흔들림입니다. 시점은 보스 꼬리 찌르기 동작의 첫 이벤트 + 그 줄 지연이고(동작 줄이 없으면 분쇄 시작, 설계 TB16),
        /// 자리는 분쇄 중심 칸입니다. 불길 칸마다의 이펙트는 <see cref="FireCues"/>입니다.
        /// </summary>
        internal CombatEventCues ShatterCues { get; }

        /// <summary>지형 분쇄 이펙트와 같은 순간 불길 칸마다 내는 이펙트입니다(흔들림은 칸 수만큼 겹치므로 <see cref="ShatterCues"/>에 둡니다). 자리는 그 칸입니다.</summary>
        internal CombatEventCues FireCues { get; }

        /// <summary>
        /// 분쇄 이펙트 순간(<see cref="ShatterCues"/>와 같은 기준)부터 중앙 칸 타일이 사라질 때까지의 시간(초)입니다(설계 TB24, 계획 TP-55·TP-60). 0이면 이펙트와 함께 사라집니다.
        /// 그 순간 그 분쇄의 낭떠러지(사건 72)를 미리 보이고, 72가 오면 다시 바꾸지 않습니다.
        /// </summary>
        public float ShatterTileVanishSeconds { get; }

        /// <summary>휩쓸기가 시작되는 순간의 이펙트·흔들림입니다. 자리는 휩쓸기 중심(보스 몸 가운데) 칸입니다.</summary>
        internal CombatEventCues SweepCues { get; }

        /// <summary>휩쓸기가 시작된 뒤 맞는 순간까지의 시간(초)입니다(계획 TP-8).</summary>
        public float SweepImpactSeconds { get; }

        /// <summary>
        /// 꼬리 끝 이벤트 지점 번호입니다(보스 프리팹 <c>CombatAnimationEvents</c>의 지점 목록 칸, 꼬리 보스 설계 TB14). -1이면 없음입니다.
        /// 휩쓸기 동작 줄이 있고 이 값이 0 이상이면 꼬리 끝이 지나는 대상부터 차례로 맞고, 아니면 맞는 순간 모두 함께 맞습니다.
        /// 그 칸에 지점이 실제로 있는지는 재생 때 봅니다(없으면 경고 한 번 뒤 모두 함께, 계획 TP-29·TP-33).
        /// </summary>
        public int SweepTipPoint { get; }

        /// <summary>
        /// 휩쓸기 범위 위 큰 화살표 색입니다(밀림 방향 묶음마다 하나, 보스 패턴 큰 화살표 설계 BA3). 모양은 필드 설정 표가 정하고, 겉선은 이 색을 어둡게 한 것입니다.
        /// </summary>
        public Color SweepArrowColor { get; }

        /// <summary>경고 칸 호버 설명의 이름입니다.</summary>
        public string WarningDisplayName { get; }

        /// <summary>경고 칸 호버 설명 틀입니다(토큰 {분쇄피해}·{불길피해}).</summary>
        public string WarningDescription { get; }

        /// <summary>꼬리 칸 호버 설명의 이름입니다.</summary>
        public string TailDisplayName { get; }

        /// <summary>꼬리 칸 호버 설명 틀입니다.</summary>
        public string TailDescription { get; }

        /// <summary>
        /// 보스 격파 목표 상태 칸에 붙이는 패턴 설명 틀입니다(계획 TP-15). 토큰 {다음패턴}·{휩쓸기예약}·{남은임계값}·{휩쓸기피해}.
        /// </summary>
        public string PatternDescription { get; }

        /// <exception cref="InvalidOperationException">꼬리 프리팹이 없거나 값이 범위를 벗어날 때입니다.</exception>
        /// <exception cref="ArgumentException">큐가 칸 규칙에 맞지 않을 때입니다.</exception>
        internal TailBossVisualData(GameObject tailPrefab, Vector3 tailScale, Vector3 tailPositionOffset, Vector3 tailRotationOffset,
            AnimationClip tailEmergeClip, AnimationClip tailIdleClip, AnimationClip tailHitClip,
            float tailEmergeDelaySeconds, float tailPierceHitSeconds, float tailRetractDepth, CombatEventCues tailHitCues,
            GameObject warningMarkPrefab, float warningMarkScale, float warningMarkLift, CombatEventCues warningCues,
            CombatEventCues shatterCues, CombatEventCues fireCues, float shatterTileVanishSeconds,
            CombatEventCues sweepCues, float sweepImpactSeconds, int sweepTipPoint, Color sweepArrowColor,
            string warningDisplayName, string warningDescription, string tailDisplayName, string tailDescription, string patternDescription)
        {
            if (tailPrefab == null)
                throw new InvalidOperationException("[TailBossVisualData] 꼬리 프리팹(tailPrefab)이 비어 있습니다.");
            if (!float.IsFinite(tailScale.x) || !float.IsFinite(tailScale.y) || !float.IsFinite(tailScale.z) ||
                tailScale.x <= 0f || tailScale.y <= 0f || tailScale.z <= 0f)
                throw new InvalidOperationException($"[TailBossVisualData] tailScale은(는) 축마다 유한한 양수여야 합니다: {tailScale}");
            RequireFinite(tailPositionOffset, nameof(tailPositionOffset));
            RequireFinite(tailRotationOffset, nameof(tailRotationOffset));
            RequireClip(tailEmergeClip, nameof(tailEmergeClip));
            RequireClip(tailIdleClip, nameof(tailIdleClip));
            RequireClip(tailHitClip, nameof(tailHitClip));
            RequireNotNegative(tailEmergeDelaySeconds, nameof(tailEmergeDelaySeconds));
            RequireNotNegative(tailPierceHitSeconds, nameof(tailPierceHitSeconds));
            if (tailPierceHitSeconds > tailEmergeClip.length)
                throw new InvalidOperationException(
                    $"[TailBossVisualData] tailPierceHitSeconds({tailPierceHitSeconds}초)은(는) 솟아 뚫기 클립 길이({tailEmergeClip.length}초, {tailEmergeClip.name}) 이하여야 합니다.");
            RequireNotNegative(tailRetractDepth, nameof(tailRetractDepth));
            RequireNotNegative(shatterTileVanishSeconds, nameof(shatterTileVanishSeconds));
            RequirePositive(warningMarkScale, nameof(warningMarkScale));
            RequireNotNegative(warningMarkLift, nameof(warningMarkLift));
            RequirePositive(sweepImpactSeconds, nameof(sweepImpactSeconds));
            if (sweepTipPoint < -1)
                throw new InvalidOperationException($"[TailBossVisualData] sweepTipPoint은(는) -1(없음) 이상이어야 합니다: {sweepTipPoint}");
            if (!float.IsFinite(sweepArrowColor.r) || !float.IsFinite(sweepArrowColor.g) || !float.IsFinite(sweepArrowColor.b)
                || !float.IsFinite(sweepArrowColor.a))
                throw new InvalidOperationException($"[TailBossVisualData] sweepArrowColor은(는) 유한한 색이어야 합니다: {sweepArrowColor}");
            Require(tailHitCues, "꼬리 피격 큐");
            Require(warningCues, "경고 큐");
            Require(shatterCues, "분쇄 큐");
            Require(fireCues, "불길 큐");
            Require(sweepCues, "휩쓸기 큐");
            // 불길 큐는 칸마다 내므로 흔들림을 두면 칸 수만큼 겹쳐 흔들립니다(전투 스킬 칸 큐와 같은 이유).
            if (fireCues.Shakes.Count > 0)
                throw new ArgumentException("[TailBossVisualData] 불길 큐에는 흔들림을 둘 수 없습니다(칸마다 흔들리므로 분쇄 큐에 두세요).", nameof(fireCues));

            TailPrefab = tailPrefab;
            TailScale = tailScale;
            TailPositionOffset = tailPositionOffset;
            TailRotationOffset = tailRotationOffset;
            TailEmergeClip = tailEmergeClip;
            TailIdleClip = tailIdleClip;
            TailHitClip = tailHitClip;
            TailEmergeDelaySeconds = tailEmergeDelaySeconds;
            TailPierceHitSeconds = tailPierceHitSeconds;
            TailRetractDepth = tailRetractDepth;
            TailHitCues = tailHitCues;
            WarningMarkPrefab = warningMarkPrefab;
            WarningMarkScale = warningMarkScale;
            WarningMarkLift = warningMarkLift;
            WarningCues = warningCues;
            ShatterCues = shatterCues;
            FireCues = fireCues;
            ShatterTileVanishSeconds = shatterTileVanishSeconds;
            SweepCues = sweepCues;
            SweepImpactSeconds = sweepImpactSeconds;
            SweepTipPoint = sweepTipPoint;
            SweepArrowColor = sweepArrowColor;
            WarningDisplayName = warningDisplayName ?? string.Empty;
            WarningDescription = warningDescription ?? string.Empty;
            TailDisplayName = tailDisplayName ?? string.Empty;
            TailDescription = tailDescription ?? string.Empty;
            PatternDescription = patternDescription ?? string.Empty;
        }

        private static void Require(CombatEventCues cues, string name)
        {
            if (cues == null) throw new ArgumentNullException(name);
            CombatPresentationCueRules.Require(cues, CombatCueEvent.TailBoss, $"[TailBossVisualData] {name}");
        }

        private static void RequireClip(AnimationClip clip, string name)
        {
            if (clip == null)
                throw new InvalidOperationException($"[TailBossVisualData] 꼬리 클립({name})이 비어 있습니다.");
            if (!float.IsFinite(clip.length) || clip.length <= 0f)
                throw new InvalidOperationException($"[TailBossVisualData] 꼬리 클립({name}, {clip.name})의 길이가 0입니다.");
        }

        private static void RequirePositive(float value, string name)
        {
            if (!float.IsFinite(value) || value <= 0f)
                throw new InvalidOperationException($"[TailBossVisualData] {name}은(는) 유한한 양수여야 합니다: {value}");
        }

        private static void RequireNotNegative(float value, string name)
        {
            if (!float.IsFinite(value) || value < 0f)
                throw new InvalidOperationException($"[TailBossVisualData] {name}은(는) 0 이상의 유한한 값이어야 합니다: {value}");
        }

        private static void RequireFinite(Vector3 value, string name)
        {
            if (!float.IsFinite(value.x) || !float.IsFinite(value.y) || !float.IsFinite(value.z))
                throw new InvalidOperationException($"[TailBossVisualData] {name}은(는) 유한한 값이어야 합니다: {value}");
        }
    }

    [CreateAssetMenu(fileName = "NewTailBossVisualData", menuName = "ProjectL/Database/View/TailBossVisualData")]
    internal sealed class TailBossVisualDataSO : DatabaseItem
    {
        [Header("꼬리")]
        [Tooltip("노출된 꼬리의 모습입니다(필수, Stage2BossTail). 꼬리 보스 패턴이 있는 전투면 하나를 미리 만들어 숨겨 두고, 분쇄 때 중앙 칸에서 솟아 뚫습니다. "
            + "Animator가 없어도 됩니다(아래 클립 셋을 꼬리 표시가 직접 재생). 클립 경로 기준은 이 프리팹 루트입니다.")]
        [SerializeField] private GameObject tailPrefab;
        [Tooltip("꼬리 프리팹 크기에 곱하는 배율입니다(축마다).")]
        [SerializeField] private Vector3 tailScale = Vector3.one;
        [Tooltip("꼬리의 칸 바탕(낭떠러지·메운 바닥) 기준 위치 보정입니다(월드 단위, 필드 방향 기준).")]
        [SerializeField] private Vector3 tailPositionOffset;
        [Tooltip("꼬리의 회전 보정입니다(오일러 각, 필드 방향 기준).")]
        [SerializeField] private Vector3 tailRotationOffset;
        [Tooltip("꼬리가 솟아 땅을 뚫는 클립입니다(필수, Tail_MountainPiercer). 분쇄 때 정방향으로, 회수 때 끝에서 처음으로 역재생합니다(같은 길이). 회수가 끝나야 휩쓸기가 시작합니다.")]
        [SerializeField] private AnimationClip tailEmergeClip;
        [Tooltip("다 솟은 꼬리가 반복하는 클립입니다(필수, Tail_Idle). 클립의 반복 설정과 상관없이 반복합니다.")]
        [SerializeField] private AnimationClip tailIdleClip;
        [Tooltip("다 솟은 꼬리가 맞았을 때 한 번 재생하는 클립입니다(필수, Tail_Hit). 끝나면 Idle 처음으로 돌아갑니다. 솟거나 들어가는 중에는 내지 않습니다.")]
        [SerializeField] private AnimationClip tailHitClip;
        [Tooltip("분쇄 이펙트(중앙 칸)가 시작한 뒤 꼬리가 솟기 시작할 때까지의 시간(초)입니다. \"이펙트가 끝날 때쯤\"에 맞춥니다.")]
        [SerializeField, Min(0f)] private float tailEmergeDelaySeconds = .4f;
        [Tooltip("꼬리가 솟기 시작한 뒤 땅을 뚫어 중앙·불길 칸 대상이 맞는 순간까지의 시간(초)입니다. 그 순간 경고가 꺼지고 중앙 대상은 날아갑니다. 솟아 뚫기 클립 길이 이하입니다.")]
        [SerializeField, Min(0f)] private float tailPierceHitSeconds;
        [Tooltip("회수 때 꼬리를 칸 아래로 더 내리는 거리(월드 단위)입니다. 솟아 뚫기 클립을 역재생하는 동안 같은 시간에 0에서 이 거리까지 곧게 내려갑니다. "
            + "클립 첫 프레임에 남는 부분이 부서진 칸 위로 보이면 늘립니다. 솟을 때는 쓰지 않습니다.")]
        [SerializeField, Min(0f)] private float tailRetractDepth = .5f;
        [Tooltip("꼬리가 맞았을 때 꼬리 칸에 내는 이펙트·흔들림입니다. 시점은 Start만, 자리는 EventCell(= 꼬리 칸)만 됩니다. 체력 바·피해 숫자는 보스 몸에 그대로 나옵니다.")]
        [SerializeField] private CombatVisualCueInput tailHitCues = new();

        [Header("경고")]
        [Tooltip("경고 중심 칸에 눕혀 놓는 표지 프리팹입니다(+Z가 앞). 비워도 되고, 그러면 경고 칸 강조만 보입니다.")]
        [SerializeField] private GameObject warningMarkPrefab;
        [Tooltip("경고 표지 크기 배율입니다(프리팹 크기에 곱함).")]
        [SerializeField, Min(.001f)] private float warningMarkScale = 1f;
        [Tooltip("경고 표지를 칸 표시 높이에서 띄우는 거리입니다.")]
        [SerializeField, Min(0f)] private float warningMarkLift = .02f;
        [Tooltip("경고 순간(아군 턴 시작)의 이펙트·흔들림입니다. 시점은 Start만, 자리는 EventCell(= 경고 중심 칸)만 됩니다.")]
        [SerializeField] private CombatVisualCueInput warningCues = new();

        [Header("지형 분쇄")]
        [Tooltip("분쇄 이펙트(중앙 칸)의 이펙트·흔들림입니다. 시점은 보스 꼬리 찌르기(클립 묶음 패턴 동작 줄 TailShatter)의 ClipEvent + 그 줄 지연이고, "
            + "그 줄이 없으면 분쇄 시작입니다. 큐 시점은 Start만, 자리는 EventCell(= 분쇄 중심 칸)만 됩니다.")]
        [SerializeField] private CombatVisualCueInput shatterCues = new();
        [Tooltip("분쇄 이펙트와 같은 순간 불길 칸마다 내는 이펙트입니다. 시점은 Start만, 자리는 EventCell(= 그 불길 칸)만 됩니다. 흔들림은 둘 수 없습니다(분쇄 큐에 두세요).")]
        [SerializeField] private CombatVisualCueInput fireCues = new();
        [Tooltip("분쇄 이펙트 순간(분쇄 큐와 같은 기준 = 보스 꼬리 찌르기의 ClipEvent + 그 줄 지연)부터 중앙 칸 타일이 사라질 때까지의 시간(초)입니다. 0이면 이펙트와 함께 사라집니다. "
            + "분쇄 큐 이펙트(예: Falling Rocks)의 지연과 같은 기준이라 함께 맞춥니다. 꼬리가 뚫는 순간보다 앞이면 그동안 중앙 칸 대상이 빈 구멍 위에 서 있는 것처럼 보입니다.")]
        [SerializeField, Min(0f)] private float shatterTileVanishSeconds;

        [Header("꼬리 휩쓸기")]
        [Tooltip("휩쓸기 시작 순간의 이펙트·흔들림입니다. 시점은 Start만, 자리는 EventCell(= 보스 몸 가운데 칸)만 됩니다.")]
        [SerializeField] private CombatVisualCueInput sweepCues = new();
        [Tooltip("휩쓸기가 시작된 뒤 맞는 순간까지의 시간(초)입니다. 이 순간 범위 안 유닛이 함께 맞고, 이어서 함께 밀립니다.")]
        [SerializeField, Min(.001f)] private float sweepImpactSeconds = .4f;
        [Tooltip("꼬리 끝 이벤트 지점 번호입니다(보스 프리팹 CombatAnimationEvents의 Event Points 칸). -1이면 없음입니다. "
            + "보스 클립 묶음에 휩쓸기 동작 줄(TailSweep)이 있고 이 값이 0 이상이면, 휘두르기 시작(ClipEvent)부터 끝(ClipEvent2, 없으면 클립 끝)까지 "
            + "꼬리 끝이 지나는 대상부터 차례로 맞고 그 순간 밀리기 시작합니다. 끝까지 못 지나간 대상은 끝에 함께 맞습니다. "
            + "-1이거나 동작 줄이 없으면 맞는 순간 모두 함께 맞습니다. 그 번호에 지점이 없으면 경고 한 번 뒤 모두 함께 맞습니다.")]
        [SerializeField, Min(-1)] private int sweepTipPoint = -1;
        [Tooltip("휩쓸기 범위 위에 밀리는 방향 묶음마다 놓는 큰 화살표의 색입니다(같은 방향으로 밀리는 칸들이 화살표 하나). 모양(너비·촉·겉선·높이)은 필드 설정 표(StageFieldView)의 "
            + "Boss Pattern Arrow 묶음이 세 패턴 공통으로 정하고, 겉선은 이 색을 어둡게 한 것입니다. 1장 보스 음파·포효 화살표와 겹칠 수 있어 색으로 구분합니다.")]
        [SerializeField] private Color sweepArrowColor = new(1f, .86f, .1f, 1f);

        [Header("호버 설명")]
        [Tooltip("경고 칸 호버 설명의 이름입니다.")]
        [SerializeField] private string warningDisplayName = "지형 분쇄 예고";
        [Tooltip("경고 칸 호버 설명입니다. 쓸 수 있는 토큰: {분쇄피해}(중심 칸 피해), {불길피해}(둘레 칸 피해). 값은 스테이지 Core 설정에서 읽습니다.")]
        [TextArea(2, 6)]
        [SerializeField] private string warningDescription;
        [Tooltip("꼬리 칸 호버 설명의 이름입니다.")]
        [SerializeField] private string tailDisplayName = "보스의 꼬리";
        [Tooltip("꼬리 칸 호버 설명입니다. 꼬리를 맞히면 보스 체력이 줄어듭니다.")]
        [TextArea(2, 6)]
        [SerializeField] private string tailDescription;
        [Tooltip("보스 격파 목표 칸 설명에 붙는 패턴 설명입니다. 쓸 수 있는 토큰: {다음패턴}, {휩쓸기예약}, {남은임계값}(체력 %), {휩쓸기피해}.")]
        [TextArea(2, 6)]
        [SerializeField] private string patternDescription;

        public override IData GetData() => new TailBossVisualData(tailPrefab, tailScale, tailPositionOffset, tailRotationOffset,
            tailEmergeClip, tailIdleClip, tailHitClip, tailEmergeDelaySeconds, tailPierceHitSeconds, tailRetractDepth, ToCues(tailHitCues, nameof(tailHitCues)),
            warningMarkPrefab, warningMarkScale, warningMarkLift, ToCues(warningCues, nameof(warningCues)),
            ToCues(shatterCues, nameof(shatterCues)), ToCues(fireCues, nameof(fireCues)), shatterTileVanishSeconds,
            ToCues(sweepCues, nameof(sweepCues)), sweepImpactSeconds, sweepTipPoint, sweepArrowColor,
            warningDisplayName, warningDescription, tailDisplayName, tailDescription, patternDescription);

        private static CombatEventCues ToCues(CombatVisualCueInput input, string name) =>
            (input ?? throw new InvalidOperationException($"[TailBossVisualDataSO] {name} 칸이 없습니다.")).ToCues();
    }
}
