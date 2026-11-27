using System;
using System.Collections.Generic;
using ProjectL.Framework.DataBase;
using ProjectL.Systems.DataBaseSystem.Data.Render.Table.Effect.Enum;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.Stage1Boss.Item
{
    /// <summary>
    /// 1장 보스 패턴(음파·발구르기·포효)의 표현 값입니다(1장 보스 패턴 View 설계 SW5, 계획 Tc.1).
    /// 열·부채꼴·피해·밀림 거리·잔해 자리는 Core 값이라 포함하지 않습니다. 충격의 몸 동작·소리는 보스 외형의 공격 표시·소리 줄이 정합니다.
    /// 발구르기는 낙석 발동이라 잔해가 떨어지는 모습·닿는 순간의 충돌 큐·소리는 낙석 표현 설정(<c>RockfallVisual</c>)이 정합니다(2026-11-21 사용자).
    /// </summary>
    internal sealed class Stage1BossVisualData : IData
    {
        /// <summary>
        /// 음파 경고 위 큰 화살표 색입니다(열마다 하나, 확성기 앞에서 음파가 닿는 끝까지, 보스 패턴 큰 화살표 설계 BA3). 모양은 필드 설정 표가 정하고, 겉선은 이 색을 어둡게 한 것입니다.
        /// </summary>
        public Color WaveArrowColor { get; }

        /// <summary>포효 경고 위 큰 화살표 색입니다(밀림 방향 묶음마다 하나). 옛 윗줄 방향 표지를 대신합니다(큰 화살표 설계 §2).</summary>
        public Color RoarArrowColor { get; }

        /// <summary>음파 예고 순간의 이펙트·흔들림입니다. 자리는 예고한 열마다 보스 바로 아래 칸입니다.</summary>
        internal CombatEventCues WaveWarningCues { get; }

        /// <summary>
        /// 음파가 떠나는 순간(확성기가 쏘는 순간 + 음파 피격 지연 = 음파 바람이 출발하는 때)의 이펙트·흔들림입니다. 자리는 공격한 확성기마다 그 확성기 자리이고
        /// (보스 바로 앞 줄 테두리, 1장 보스 설계 §7 SW15), 앞(+Z)은 음파가 내려가는 방향(보드 아래쪽)입니다. 열을 따라 날아가는 모양은 음파 바람(<see cref="WaveWindEffect"/>)이 맡습니다.
        /// </summary>
        internal CombatEventCues WaveImpactCues { get; }

        /// <summary>
        /// 음파 바람 이펙트입니다(1장 보스 계획 §5.19 — 투사체). 확성기마다 쏘는 순간 + 음파 피격 지연에 그 확성기 자리에서 나와 맡은 열을 따라 날아가고
        /// (Core가 음파가 멈췄다고 한 벽·잔해 칸 앞, 없으면 보드 끝까지 — 계획 §5.22),
        /// 지나가며 닿는 대상이 그 순간 맞습니다(피해·피격·밀림). 끝에 닿으면 방출을 멈춰 꼬리가 자연스럽게 사라집니다. Empty면 바람 없이 쏘는 순간 모두 함께 맞습니다.
        /// </summary>
        internal EffectType WaveWindEffect { get; }

        /// <summary>음파 바람이 나오는 자리의 위치 보정입니다(월드 단위, 확성기 기준 — +Z = 음파가 내려가는 쪽, +Y = 위).</summary>
        internal Vector3 WaveWindOffset { get; }

        /// <summary>음파 바람 이펙트의 회전 보정입니다(확성기 기준). 이펙트 프리팹의 앞이 +Z가 아니면 여기서 맞춥니다.</summary>
        internal Quaternion WaveWindRotation { get; }

        /// <summary>음파 바람이 날아가는 빠르기입니다(월드 단위/초, 0보다 큼).</summary>
        internal float WaveWindSpeed { get; }

        /// <summary>포효 예고 순간의 이펙트·흔들림입니다. 자리는 부채꼴 맨 윗줄 가운데 칸입니다.</summary>
        internal CombatEventCues RoarWarningCues { get; }

        /// <summary>발구르기 순간의 이펙트·흔들림입니다. 자리는 보스 칸 가운데입니다.</summary>
        internal CombatEventCues StompCues { get; }

        /// <summary>잔해 하나가 사라지는 순간(음파를 막음·포효 뒤·플레이어 공격)의 이펙트·흔들림입니다. 자리는 그 잔해 칸입니다.</summary>
        internal CombatEventCues DebrisBreakCues { get; }

        /// <summary>
        /// 음파의 피격 지연입니다: 확성기가 쏘는 순간(확성기 공격 클립 표식) 뒤 음파가 떠나기까지 더 기다리는 초입니다(0 이상). 대상은 바람이 닿을 때 맞고,
        /// 바람이 없으면(<see cref="WaveWindEffect"/> = Empty) 이 순간 모두 함께 맞습니다. 음파 때 보스 본체는 공격 동작이 없습니다.
        /// </summary>
        public float WaveHitDelay { get; }

        /// <summary>음파의 밀림 지연입니다: 대상이 맞은 뒤 그 대상이 밀리기 시작할 때까지의 초입니다(0 = 맞는 순간 함께 밀림).</summary>
        public float WavePushDelay { get; }

        /// <summary>포효의 피격 지연입니다(<see cref="WaveHitDelay"/>와 같은 뜻).</summary>
        public float RoarHitDelay { get; }

        /// <summary>포효의 밀림 지연입니다(<see cref="WavePushDelay"/>와 같은 뜻).</summary>
        public float RoarPushDelay { get; }

        /// <summary>확성기(음파 발동 물체) 프리팹입니다(필수, 설계 §7 SW10·P8). 루트 자리·방향은 코드가 정하고, 클립은 루트 기준 경로입니다.</summary>
        public GameObject SpeakerPrefab { get; }

        /// <summary>확성기 Idle 클립입니다(반복, 필수).</summary>
        public AnimationClip SpeakerIdleClip { get; }

        /// <summary>확성기 공격 클립입니다(필수). 쏘는 순간 = 클립 표식의 기준 이벤트이고(<see cref="SpeakerAttackTimings"/>), 음파가 떠나는 순간입니다(설계 SW14, 계획 §5.19).</summary>
        public AnimationClip SpeakerAttackClip { get; }

        /// <summary>확성기 공격 클립의 시각입니다(시작·쏘는 순간·끝, 클립 표식에서 읽음).</summary>
        internal CombatClipTimings SpeakerAttackTimings { get; }

        /// <summary>확성기가 나올 때 한 번 재생하는 클립입니다. 없으면 바로 나타나 Idle입니다.</summary>
        public AnimationClip SpeakerSpawnClip { get; }

        /// <summary>확성기를 보스 바로 앞 줄 칸 가운데에서 보스 쪽으로 옮기는 칸 수입니다(0 ~ 1, 0.5 = 두 줄 사이 테두리, 설계 SW10).</summary>
        public float SpeakerRowOffset { get; }

        /// <summary>
        /// 처음 나오는 확성기의 열입니다(설계 §7.9 SW18). 보스 가운데 열에서 몇 칸 떨어졌는지이고(음수 = 보드 왼쪽 x 감소), 수가 곧 처음 확성기 수입니다
        /// (1 ~ <see cref="MaxSpeakers"/>개, 서로 다름). 보스 등장 컷씬 구도가 무작위 열에 깨지지 않게 고정합니다. 음파 예고가 이미 있으면 예고 열이 먼저입니다.
        /// </summary>
        public IReadOnlyList<int> SpeakerInitialColumns { get; }

        /// <summary>음파 충격 때 확성기가 맡은 열까지 가는 초입니다(0 이상, 모두 함께 출발·도착, 설계 SW13·P7).</summary>
        public float SpeakerMoveSeconds { get; }

        /// <summary>이동을 부드럽게(처음·끝 느리게) 할지입니다. 끄면 일정 속도입니다(설계 P2).</summary>
        public bool SpeakerMoveSmooth { get; }

        /// <summary>확성기 최대 수입니다. Core 음파 열이 최대 3개입니다(보스 체력 절반 이하, <c>SoundWaveWarning.Select</c>).</summary>
        internal const int MaxSpeakers = 3;

        /// <summary>음파 경고 칸 호버 설명의 이름입니다.</summary>
        public string WaveDisplayName { get; }

        /// <summary>음파 경고 칸 호버 설명 틀입니다(토큰 {피해}·{밀치기거리}, 설계 SW7).</summary>
        public string WaveWarningDescription { get; }

        /// <summary>포효 경고 칸 호버 설명의 이름입니다.</summary>
        public string RoarDisplayName { get; }

        /// <summary>포효 경고 칸 호버 설명 틀입니다(토큰 {밀치기거리}, 설계 SW7).</summary>
        public string RoarWarningDescription { get; }

        /// <exception cref="InvalidOperationException">값이 범위를 벗어나거나 설명 틀이 비었을 때입니다.</exception>
        /// <exception cref="ArgumentException">큐가 칸 규칙에 맞지 않을 때입니다.</exception>
        internal Stage1BossVisualData(Color waveArrowColor, Color roarArrowColor,
            CombatEventCues waveWarningCues, CombatEventCues waveImpactCues, CombatEventCues roarWarningCues, CombatEventCues stompCues,
            CombatEventCues debrisBreakCues,
            EffectType waveWindEffect, Vector3 waveWindOffset, Vector3 waveWindRotation, float waveWindSpeed,
            float waveHitDelay, float wavePushDelay, float roarHitDelay, float roarPushDelay,
            GameObject speakerPrefab, AnimationClip speakerIdleClip, AnimationClip speakerAttackClip, AnimationClip speakerSpawnClip,
            float speakerRowOffset, IReadOnlyList<int> speakerInitialColumns, float speakerMoveSeconds, bool speakerMoveSmooth,
            string waveDisplayName, string waveWarningDescription, string roarDisplayName, string roarWarningDescription)
        {
            if (!CombatPresentationEffectRules.IsKnown(waveWindEffect))
                throw new InvalidOperationException($"[Stage1BossVisualData] waveWindEffect: {CombatPresentationEffectRules.KnownRule} 값: {waveWindEffect}");
            if (!IsFinite(waveWindOffset) || !IsFinite(waveWindRotation))
                throw new InvalidOperationException("[Stage1BossVisualData] 음파 바람 위치·회전 보정(waveWindOffset·waveWindRotation)은 유한한 값이어야 합니다.");
            if (!float.IsFinite(waveWindSpeed) || waveWindSpeed <= 0f)
                throw new InvalidOperationException($"[Stage1BossVisualData] waveWindSpeed은(는) 유한한 양수여야 합니다: {waveWindSpeed}");
            RequireDelay(waveHitDelay, nameof(waveHitDelay));
            RequireDelay(wavePushDelay, nameof(wavePushDelay));
            RequireDelay(roarHitDelay, nameof(roarHitDelay));
            RequireDelay(roarPushDelay, nameof(roarPushDelay));
            RequireColor(waveArrowColor, nameof(waveArrowColor));
            RequireColor(roarArrowColor, nameof(roarArrowColor));
            Require(waveWarningCues, "음파 예고 큐");
            Require(waveImpactCues, "음파 충격 큐");
            Require(roarWarningCues, "포효 예고 큐");
            Require(stompCues, "발구르기 큐");
            Require(debrisBreakCues, "잔해 부서짐 큐");
            RequireText(waveWarningDescription, nameof(waveWarningDescription));
            RequireText(roarWarningDescription, nameof(roarWarningDescription));
            if (speakerPrefab == null)
                throw new InvalidOperationException("[Stage1BossVisualData] 확성기 프리팹(speakerPrefab)이 비어 있습니다(필수, 1장 보스 설계 §7 P8).");
            if (speakerIdleClip == null)
                throw new InvalidOperationException("[Stage1BossVisualData] 확성기 Idle 클립(speakerIdleClip)이 비어 있습니다.");
            if (speakerAttackClip == null)
                throw new InvalidOperationException("[Stage1BossVisualData] 확성기 공격 클립(speakerAttackClip)이 비어 있습니다.");
            if (!float.IsFinite(speakerRowOffset) || speakerRowOffset < 0f || speakerRowOffset > 1f)
                throw new InvalidOperationException($"[Stage1BossVisualData] speakerRowOffset은(는) 0 ~ 1이어야 합니다: {speakerRowOffset}");
            int[] initialColumns = CopyInitialColumns(speakerInitialColumns);
            RequireDelay(speakerMoveSeconds, nameof(speakerMoveSeconds));

            WaveArrowColor = waveArrowColor;
            RoarArrowColor = roarArrowColor;
            WaveWarningCues = waveWarningCues;
            WaveImpactCues = waveImpactCues;
            RoarWarningCues = roarWarningCues;
            StompCues = stompCues;
            DebrisBreakCues = debrisBreakCues;
            WaveWindEffect = waveWindEffect;
            WaveWindOffset = waveWindOffset;
            WaveWindRotation = Quaternion.Euler(waveWindRotation);
            WaveWindSpeed = waveWindSpeed;
            WaveHitDelay = waveHitDelay;
            WavePushDelay = wavePushDelay;
            RoarHitDelay = roarHitDelay;
            RoarPushDelay = roarPushDelay;
            SpeakerPrefab = speakerPrefab;
            SpeakerIdleClip = speakerIdleClip;
            SpeakerAttackClip = speakerAttackClip;
            // 쏘는 순간은 다른 유닛 클립과 같은 표식 규칙으로 읽습니다(시작·기준 이벤트·끝 필수, 시각 규칙 하나).
            SpeakerAttackTimings = CombatClipEvents.ReadTimings(speakerAttackClip);
            SpeakerSpawnClip = speakerSpawnClip;
            SpeakerRowOffset = speakerRowOffset;
            SpeakerInitialColumns = Array.AsReadOnly(initialColumns);
            SpeakerMoveSeconds = speakerMoveSeconds;
            SpeakerMoveSmooth = speakerMoveSmooth;
            WaveDisplayName = waveDisplayName ?? string.Empty;
            WaveWarningDescription = waveWarningDescription;
            RoarDisplayName = roarDisplayName ?? string.Empty;
            RoarWarningDescription = roarWarningDescription;
        }

        private static void Require(CombatEventCues cues, string name)
        {
            if (cues == null) throw new ArgumentNullException(name);
            CombatPresentationCueRules.Require(cues, CombatCueEvent.Stage1Boss, $"[Stage1BossVisualData] {name}");
        }

        private static void RequireDelay(float seconds, string name)
        {
            if (!float.IsFinite(seconds) || seconds < 0f)
                throw new InvalidOperationException($"[Stage1BossVisualData] {name}은(는) 0 이상의 유한한 초여야 합니다: {seconds}");
        }

        // 처음 확성기 열 목록을 복사하며 검사합니다(1 ~ MaxSpeakers개, 서로 다름).
        private static int[] CopyInitialColumns(IReadOnlyList<int> columns)
        {
            if (columns == null || columns.Count < 1 || columns.Count > MaxSpeakers)
                throw new InvalidOperationException(
                    $"[Stage1BossVisualData] speakerInitialColumns은(는) 1 ~ {MaxSpeakers}개여야 합니다: {columns?.Count ?? 0}개");
            var copy = new int[columns.Count];
            for (int i = 0; i < copy.Length; i++)
            {
                copy[i] = columns[i];
                for (int j = 0; j < i; j++)
                    if (copy[j] == copy[i])
                        throw new InvalidOperationException($"[Stage1BossVisualData] speakerInitialColumns에 같은 열이 두 번 있습니다: {copy[i]}");
            }
            return copy;
        }

        private static bool IsFinite(Vector3 value) => float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);

        private static void RequireColor(Color color, string name)
        {
            if (!float.IsFinite(color.r) || !float.IsFinite(color.g) || !float.IsFinite(color.b) || !float.IsFinite(color.a))
                throw new InvalidOperationException($"[Stage1BossVisualData] {name}은(는) 유한한 색이어야 합니다: {color}");
        }

        private static void RequireText(string text, string name)
        {
            if (string.IsNullOrWhiteSpace(text))
                throw new InvalidOperationException($"[Stage1BossVisualData] {name}이(가) 비어 있습니다.");
        }
    }

    [CreateAssetMenu(fileName = "NewStage1BossVisualData", menuName = "ProjectL/Database/View/Stage1BossVisualData")]
    internal sealed class Stage1BossVisualDataSO : DatabaseItem
    {
        [Header("경고 큰 화살표 색 (모양은 필드 설정 표 StageFieldView의 Boss Pattern Arrow 묶음)")]
        [Tooltip("음파 경고 위에 열마다 놓는 큰 화살표의 색입니다(확성기 앞에서 음파가 닿는 끝까지, 벽·잔해에 막히면 그 앞까지). 겉선은 이 색을 어둡게 한 것입니다. 포효 화살표와 겹칠 수 있어 색으로 구분합니다.")]
        [SerializeField] private Color waveArrowColor = new(1f, .62f, .1f, 1f);
        [Tooltip("포효 경고 위에 밀리는 방향 묶음마다 놓는 큰 화살표의 색입니다(지금 Core는 포효 범위 전체를 한 방향으로 밀어 화살표 하나). 겉선은 이 색을 어둡게 한 것입니다.")]
        [SerializeField] private Color roarArrowColor = new(1f, .86f, .1f, 1f);

        [Header("연출 큐 (시점은 Start만, 이펙트 자리는 EventCell만)")]
        [Tooltip("음파 예고 순간입니다(플레이어 턴 시작). 이펙트는 예고한 열마다 보스 바로 아래 칸에 냅니다. 비워도 됩니다.")]
        [SerializeField] private CombatVisualCueInput waveWarningCues = new();
        [Tooltip("음파가 떠나는 순간입니다(확성기가 쏘는 순간 + 음파 피격 지연 = 음파 바람이 출발하는 때). 이펙트는 공격한 확성기마다 그 확성기 자리에 냅니다(앞 +Z = 음파가 내려가는 쪽). "
            + "열을 따라 날아가는 바람은 아래 '음파 바람' 칸이 맡고, 여기는 확성기 앞에서 터지는 이펙트·화면 흔들림처럼 한 자리 것을 넣습니다. 비워도 됩니다.")]
        [SerializeField] private CombatVisualCueInput waveImpactCues = new();
        [Tooltip("포효 예고 순간입니다(발구르기 다음 플레이어 턴 시작). 이펙트는 부채꼴 맨 윗줄 가운데 칸에 냅니다. 비워도 됩니다.")]
        [SerializeField] private CombatVisualCueInput roarWarningCues = new();
        [Tooltip("발구르기 순간입니다(음파 정산 뒤). 보스 클립 묶음에 패턴 동작 줄 Stage1Stomp가 있으면 그 동작의 첫 이벤트(+ 지연) = 발이 땅에 닿는 순간, 없으면 사건 순간입니다. "
            + "이펙트는 보스 칸 가운데에 냅니다. 흔들림을 두면 잔해가 떨어지기 시작할 때 화면이 흔들립니다. "
            + "발구르기는 낙석 발동이라, 잔해가 떨어지는 모습과 칸에 닿는 순간의 이펙트·소리는 낙석 표현 설정(RockfallVisual)의 돌·낙하 값·충돌 큐를 씁니다.")]
        [SerializeField] private CombatVisualCueInput stompCues = new();
        [Tooltip("잔해 하나가 사라지는 순간입니다(음파를 막았을 때·포효 정산 뒤·플레이어 공격으로 부서졌을 때, 잔해마다). 이펙트는 그 잔해 칸에 냅니다.")]
        [SerializeField] private CombatVisualCueInput debrisBreakCues = new();

        [Header("음파 바람 (투사체, 확성기 → 열 끝)")]
        [Tooltip("확성기가 쏘는 음파 바람 이펙트입니다(Render 이펙트 표). 쏘는 순간 + 음파 피격 지연에 확성기마다 나와 맡은 열을 따라 날아가고(벽·잔해가 막은 열은 그 칸 앞에서, 아니면 보드 끝에서 멈춤), "
            + "바람이 닿는 대상이 그 순간 맞습니다(피해 숫자·피격·밀림). 끝에 닿으면 방출을 멈춰 꼬리가 사라집니다. 비우면(Empty) 바람 없이 쏘는 순간 모두 함께 맞습니다.")]
        [SerializeField] private EffectType waveWindEffect;
        [Tooltip("바람이 나오는 자리의 위치 보정입니다(월드 단위, 확성기 기준 — +Z = 음파가 내려가는 쪽, +Y = 위). 스피커 입 자리로 맞춥니다.")]
        [SerializeField] private Vector3 waveWindOffset;
        [Tooltip("바람 이펙트의 회전 보정입니다(오일러 각, 확성기 기준). 이펙트 프리팹의 앞이 날아가는 쪽과 다르면 여기서 맞춥니다.")]
        [SerializeField] private Vector3 waveWindRotation;
        [Tooltip("바람이 날아가는 빠르기입니다(월드 단위/초). 칸 하나는 칸 간격만큼입니다(기본 필드 1.5).")]
        [SerializeField, Min(.01f)] private float waveWindSpeed = 12f;

        [Header("피격·밀림 타이밍 (초)")]
        [Tooltip("음파가 떠나는 시점을 늦추는 초입니다. 기준은 확성기가 쏘는 순간(확성기 공격 클립의 ClipEvent)이고, "
            + "음파 바람 출발·음파 충격 큐·카메라 흔들림이 함께 늦어집니다(대상은 바람이 닿을 때 맞음). 바람이 없으면(Empty) 이 순간 모두 함께 맞습니다. 음파 때 보스 본체는 공격 동작이 없습니다.")]
        [SerializeField, Min(0f)] private float waveHitDelay;
        [Tooltip("음파에 맞은 대상이 밀리기 시작할 때까지의 초입니다(대상마다 자기가 맞은 순간부터). 0이면 맞는 순간 함께 밀립니다.")]
        [SerializeField, Min(0f)] private float wavePushDelay;
        [Tooltip("포효가 대상을 맞히는 시점을 늦추는 초입니다(음파 피격 지연과 같은 뜻).")]
        [SerializeField, Min(0f)] private float roarHitDelay;
        [Tooltip("포효에 맞은 대상이 밀리기 시작할 때까지의 초입니다(음파 밀림 지연과 같은 뜻).")]
        [SerializeField, Min(0f)] private float roarPushDelay;

        [Header("확성기 (음파 발동 물체, 1장 보스 설계 §7)")]
        [Tooltip("확성기 프리팹입니다(필수). 루트 자리·방향은 코드가 정하고(보스 바로 앞 줄, 음파 방향을 봄), 크기·높이는 프리팹 값입니다. 메뉴 ProjectL > Animation > 1장 보스 확성기 준비가 만듭니다.")]
        [SerializeField] private GameObject speakerPrefab;
        [Tooltip("확성기 Idle 클립입니다(반복, 필수). 경로는 확성기 루트 기준입니다.")]
        [SerializeField] private AnimationClip speakerIdleClip;
        [Tooltip("확성기 공격 클립입니다(필수). 클립 표식 ClipStart·ClipEvent·ClipEnd가 있어야 하고, ClipEvent(쏘는 순간)가 음파가 맞히는 순간입니다. 음파 때 보스 본체는 공격 동작이 없습니다.")]
        [SerializeField] private AnimationClip speakerAttackClip;
        [Tooltip("확성기가 나올 때 한 번 재생하는 클립입니다(땅에서 나옴). 비우면 바로 나타나 Idle입니다.")]
        [SerializeField] private AnimationClip speakerSpawnClip;
        [Tooltip("확성기를 보스 바로 앞 줄 칸 가운데에서 보스 쪽으로 옮기는 칸 수입니다. 0.5면 보스 칸과 앞 줄 사이 테두리입니다.")]
        [SerializeField, Range(0f, 1f)] private float speakerRowOffset = .5f;
        [Tooltip("전투 시작(보스 등장)에 확성기가 나오는 열입니다. 보스 가운데 열에서 몇 칸 떨어졌는지이고(음수 = 보드 왼쪽, 0 = 보스 가운데 열), 개수가 곧 처음 확성기 수입니다(1 ~ 3개, 서로 달라야 함). "
            + "보스 등장 컷씬에서 보스 얼굴을 가리지 않도록 보스 칸 밖 열로 둡니다(3×3 보스면 ±2 이상). 보드 밖이 되는 열은 경고 뒤 빈 열 무작위로 대신합니다. "
            + "음파 예고가 이미 있으면 예고 열에 먼저 나오고, 예고가 이보다 많은 열을 고르면 모자란 만큼 그때 더 나옵니다(최대 3).")]
        [SerializeField] private int[] speakerInitialColumns = { -2, 2 };
        [Tooltip("음파 예고 때 확성기가 새로 맡은 열까지 걸어가는 초입니다(이미 서 있으면 충격 때 바로 쏨). 예고를 못 본 경우에는 충격 때 모두 함께 이만큼 걸어간 뒤 함께 쏩니다.")]
        [SerializeField, Min(0f)] private float speakerMoveSeconds = .6f;
        [Tooltip("켜면 처음·끝이 느린 부드러운 이동, 끄면 일정 속도입니다.")]
        [SerializeField] private bool speakerMoveSmooth = true;

        [Header("호버 설명")]
        [Tooltip("음파 경고 칸 호버 설명의 이름입니다.")]
        [SerializeField] private string waveDisplayName = "음파";
        [Tooltip("음파 경고 칸 호버 설명입니다(필수). 쓸 수 있는 토큰: {피해}(음파 피해), {밀치기거리}(밀리는 칸 수). 값은 보스의 음파 특성 설정에서 읽습니다.")]
        [TextArea(2, 6)]
        [SerializeField] private string waveWarningDescription;
        [Tooltip("포효 경고 칸 호버 설명의 이름입니다.")]
        [SerializeField] private string roarDisplayName = "포효";
        [Tooltip("포효 경고 칸 호버 설명입니다(필수). 쓸 수 있는 토큰: {밀치기거리}(밀리는 칸 수). 값은 보스의 넉백 특성 설정에서 읽습니다.")]
        [TextArea(2, 6)]
        [SerializeField] private string roarWarningDescription;

        public override IData GetData() => new Stage1BossVisualData(waveArrowColor, roarArrowColor,
            ToCues(waveWarningCues, nameof(waveWarningCues)), ToCues(waveImpactCues, nameof(waveImpactCues)),
            ToCues(roarWarningCues, nameof(roarWarningCues)),
            ToCues(stompCues, nameof(stompCues)), ToCues(debrisBreakCues, nameof(debrisBreakCues)),
            waveWindEffect, waveWindOffset, waveWindRotation, waveWindSpeed,
            waveHitDelay, wavePushDelay, roarHitDelay, roarPushDelay,
            speakerPrefab, speakerIdleClip, speakerAttackClip, speakerSpawnClip,
            speakerRowOffset, speakerInitialColumns, speakerMoveSeconds, speakerMoveSmooth,
            waveDisplayName, waveWarningDescription, roarDisplayName, roarWarningDescription);

        private static CombatEventCues ToCues(CombatVisualCueInput input, string name) =>
            (input ?? throw new InvalidOperationException($"[Stage1BossVisualDataSO] {name} 칸이 없습니다.")).ToCues();
    }
}
