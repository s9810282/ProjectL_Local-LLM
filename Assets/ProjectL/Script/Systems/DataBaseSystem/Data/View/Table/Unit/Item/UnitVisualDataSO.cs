using System;
using System.Collections.Generic;
using ProjectL.Framework.DataBase;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.CombatPresentationSettings.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.Unit.Item
{
    /// <summary>유닛·구조물의 프리팹, 표시 이름, 아이콘입니다. 키는 EntityKey이고 View는 이 값을 Buffer에서 받습니다.</summary>
    [Serializable]
    internal sealed class UnitVisualData : IData
    {
        [SerializeField] private EntityKey key;
        [SerializeField] private GameObject prefab;
        [Tooltip("비워 두면 프리팹 이름을 표시합니다.")]
        [SerializeField] private string displayName;
        [Tooltip("호버에 표시할 설명입니다. 장애물도 이 Visual SO에서 작성합니다.")]
        [TextArea(2, 6)]
        [SerializeField] private string description;
        [Tooltip("타임라인 UI에 쓰는 아이콘입니다. 비워도 됩니다.")]
        [SerializeField] private Sprite timelineIcon;
        [Tooltip("유닛 정보 UI에 쓰는 아이콘입니다. 비워도 됩니다.")]
        [SerializeField] private Sprite infoIcon;
        [Tooltip("전투 유닛 HUD를 화면에 투영한 뒤 더하는 캔버스 Y 보정입니다. 양수면 위로 올립니다.")]
        [SerializeField] private float hudCanvasYOffset;
        [Header("메인 초상화 전용")]
        [Tooltip("왼쪽 상단 메인 초상화의 위치입니다. 프레임 내부 중앙 기준으로 +X는 오른쪽, +Y는 위쪽입니다. 덱 카드·유닛 상세창에는 적용하지 않습니다.")]
        [SerializeField] private Vector2 mainPortraitOffset = new Vector2(0f, -30f);
        [Tooltip("왼쪽 상단 메인 초상화의 크기 배율입니다. 1이면 프리팹 기본 크기입니다. 위치·배율 변경은 재생을 다시 시작해 확인하세요.")]
        [SerializeField, Min(0.01f)] private float mainPortraitScale = 1f;
        [Header("전투 표현")]
        [Tooltip("비워 두면 현재의 즉시 공격 표시를 유지합니다. 같은 연출 설정을 여러 유닛이 공유할 수 있습니다.")]
        [SerializeField] private CombatAttackPresentationSO attackPresentation;
        [Tooltip("피격·사망의 공유 표현 설정입니다. 비워 두면 기존 즉시 사실 표시를 유지합니다.")]
        [SerializeField] private CombatUnitReactionPresentationSO reactionPresentation;
        [Tooltip("공격·피격 애니메이션 클립 묶음입니다. 공격 표시가 있으면 공격 칸이 있는 묶음이 필수입니다(코드 모션 공격은 없음). 여러 유닛이 공유할 수 있습니다.")]
        [SerializeField] private CombatUnitAnimationSO animationPresentation;
        [Tooltip("아군일 때 선택·이동·취소 효과음 프리셋 번호입니다. -1이면 소리를 내지 않습니다. 적은 이 값 대신 전투 연출 설정의 적 공용 프리셋을 씁니다(View 3라운드 W9-2). 장애물(화약통·보급품) 외형이면 피해·파괴 효과음 프리셋이고, -1이면 프리셋 없이 냅니다(소리 창구 2차 Q-ES3). "
            + "공격·피격·사망 소리는 아래 \"전투 소리\" 줄입니다.")]
        [SerializeField, Min(-1)] private int unitSoundPreset = -1;
        [Tooltip("장애물(화약통·보급품) 외형에서만 씁니다. 다른 외형에 넣으면 DB 생성이 멈춥니다. 장애물이 피해를 받은 순간의 이펙트·흔들림이고, "
            + "시점은 Start(사건 순간)만, 이펙트 자리는 사건 칸(EventCell)만 됩니다. 지연을 주어도 다음 사건은 기다리지 않지만, 기차 사건과 결과 끝은 그만큼 기다립니다(이펙트 창구 확장 설계 EC5).")]
        [SerializeField] private CombatVisualCueInput obstacleHitCues = new();
        [Tooltip("일반 적 Structure 피격 이펙트입니다. Start·지연 0·SubjectBody만 허용합니다.")]
        [SerializeField] private CombatVisualCueInput structureHitCues = new();
        [Tooltip("일반 적 Structure(본진 등) 파괴 이펙트·흔들림입니다. 파괴하는 피격의 피격 이펙트(structureHitCues)와 함께 납니다. "
            + "Start·SubjectBody만 되고, 몸 표시가 그 순간 사라지므로 이펙트는 Stay In Place를 켜야 합니다. 장애물(화약통·보급품)은 obstacleDestroyedCues를 씁니다.")]
        [SerializeField] private CombatVisualCueInput structureDestroyedCues = new();
        [Tooltip("장애물(화약통·보급품) 외형에서만 씁니다. 다른 외형에 넣으면 DB 생성이 멈춥니다. 장애물이 파괴된 순간의 이펙트·흔들림이고, "
            + "시점은 Start(사건 순간)만, 이펙트 자리는 사건 칸(EventCell)만 됩니다. 지연을 주어도 다음 사건은 기다리지 않지만, 기차 사건과 결과 끝은 그만큼 기다립니다(이펙트 창구 확장 설계 EC5).")]
        [SerializeField] private CombatVisualCueInput obstacleDestroyedCues = new();

        [Header("전투 소리 — 줄마다 번호 · 시점 · 지연, 이 유닛만의 값")]
        [Tooltip("공격 소리 줄입니다(포효·스킬 공격 포함). 번호 = 공격 이벤트 칸 번호(UnitAttack 플레이어)입니다. 줄을 여럿 두면 다른 소리를 다른 시점에 냅니다. 비우면 공격 소리가 없습니다. "
            + "시점은 Start · Event1~5 · Contact(FirstHit) · End이고, Event2~5는 공격 본 단계 몸 클립에 그 표식이 있어야 합니다. "
            + "공격 표시(attackPresentation)가 없으면 사건 순간에만 나서 Start · 지연 0만 됩니다. 포효는 보스 공격 클립의 시점대로 냅니다. "
            + "스킬이 다른 공격 표시를 쓰면 그 공격이 받지 못하는 시점의 줄은 Event1에 냅니다. 소리 줄은 재생을 시작할 때 읽어 두므로, 재생 중에 고치면 다음 재생부터 반영됩니다.")]
        [SerializeField] private List<CombatUnitSoundCueEntry> attackSounds = new();
        [Tooltip("피격 소리 줄입니다. 번호 = 피격 효과음 프리셋입니다. 시점은 Start · Event1~5(피격 본 단계 몸 클립 표식) · End입니다. "
            + "반응 묶음(reactionPresentation)이 있어야 합니다. 피격 효과음 칸이 아직 AudioSystem에 없어 지금은 소리가 나지 않습니다(연결 대기).")]
        [SerializeField] private List<CombatUnitSoundCueEntry> hitSounds = new();
        [Tooltip("사망 소리 줄입니다. 번호 = 사망 효과음 프리셋(UnitDead)입니다. 시점은 사망 반응 기준 Start · End입니다. "
            + "반응 묶음(reactionPresentation)이 없으면 사건 순간에만 나서 Start · 지연 0만 됩니다. 추락 사망·자폭 사망(사망 큐 없음)은 그 순간에 시점·지연 없이 냅니다.")]
        [SerializeField] private List<CombatUnitSoundCueEntry> deathSounds = new();

        public EntityKey Key => key;
        public string Description => description ?? string.Empty;
        public GameObject Prefab => prefab;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) && prefab != null
            ? prefab.name
            : displayName;
        /// <summary>비어 있으면 null입니다.</summary>
        public Sprite TimelineIcon => timelineIcon;
        /// <summary>비어 있으면 null입니다.</summary>
        public Sprite InfoIcon => infoIcon;
        public float HudCanvasYOffset => hudCanvasYOffset;
        public Vector2 MainPortraitOffset => mainPortraitOffset;
        public float MainPortraitScale => mainPortraitScale;
        /// <summary>명시적으로 연결된 공격 표시 설정의 불변 사본입니다. 비어 있으면 null입니다.</summary>
        public CombatAttackPresentationData AttackPresentation => attackPresentation != null
            ? attackPresentation.CreateData()
            : null;
        /// <summary>공격 종류와 독립적인 피격·사망 설정입니다. 비어 있으면 null입니다.</summary>
        public CombatUnitReactionPresentationData ReactionPresentation => reactionPresentation != null
            ? reactionPresentation.CreateData()
            : null;
        /// <summary>공격·피격 클립 묶음의 불변 값입니다(클립 설계 AC1). 비어 있으면 null입니다(공격 표시가 있으면 부트 규칙이 막음, 포효 설계 RA8).</summary>
        public CombatUnitAnimationData AnimationPresentation => animationPresentation != null
            ? animationPresentation.CreateData()
            : null;
        /// <summary>클립 묶음에 스킬 특수 줄이 있는지입니다. 묶음 값을 만들지 않습니다(전투 조립 검사가 볼 외형만 고를 때, 특수 공격 동작 검토 L4).</summary>
        internal bool HasSkillSpecialAttacks => animationPresentation != null && animationPresentation.HasSkillRows;
        /// <summary>아군일 때의 선택·이동·취소 효과음 프리셋입니다. -1이면 소리 없음입니다. 장애물 외형이면 피해·파괴 프리셋이고, -1이면 프리셋 없이 냅니다(소리 창구 2차 Q-ES3).</summary>
        public int UnitSoundPreset => unitSoundPreset;
        /// <summary>장애물 피해 순간 큐입니다. 읽을 때마다 새 값을 만들고, 보관은 쓰는 쪽이 합니다(이펙트 창구 확장 계획 P6).</summary>
        internal CombatEventCues ObstacleHitCues => ReadCues(obstacleHitCues, nameof(obstacleHitCues));
        internal CombatEventCues StructureHitCues => (structureHitCues ?? new CombatVisualCueInput()).ToCues();
        /// <summary>일반 적 Structure 파괴 순간 큐입니다. 읽을 때마다 새 값을 만들고, 보관은 쓰는 쪽이 합니다(이펙트 창구 확장 계획 P6). 칸이 없는 옛 에셋은 빈 묶음입니다.</summary>
        internal CombatEventCues StructureDestroyedCues => (structureDestroyedCues ?? new CombatVisualCueInput()).ToCues();
        /// <summary>장애물 파괴 순간 큐입니다. 읽을 때마다 새 값을 만들고, 보관은 쓰는 쪽이 합니다(이펙트 창구 확장 계획 P6).</summary>
        internal CombatEventCues ObstacleDestroyedCues => ReadCues(obstacleDestroyedCues, nameof(obstacleDestroyedCues));
        /// <summary>
        /// 공격·피격·사망 소리 줄 묶음입니다(유닛 소리 설계 US1). 읽을 때마다 새 값을 만들고, 보관은 쓰는 쪽이 합니다(DB 규칙 P2).
        /// 그 유닛에서 쓸 수 있는 시점인지는 <see cref="Validate"/>가 외형 검사 한 곳에서 봅니다(계획 TP-3).
        /// </summary>
        /// <exception cref="ArgumentException">빈 줄이 있거나 줄 값이 규칙에 맞지 않을 때입니다.</exception>
        internal CombatUnitSoundsData Sounds => CombatUnitSoundsData.Read(attackSounds, hitSounds, deathSounds);

        internal void Validate()
        {
            if (key == EntityKey.None || !System.Enum.IsDefined(typeof(EntityKey), key))
                throw new InvalidOperationException($"[UnitVisualData] Entity key is invalid. Key: {key}");
            if (prefab == null)
                throw new InvalidOperationException($"[UnitVisualData] Prefab is required. Key: {key}");
            if (float.IsNaN(hudCanvasYOffset) || float.IsInfinity(hudCanvasYOffset))
                throw new InvalidOperationException($"[UnitVisualData] {nameof(hudCanvasYOffset)}은 유한한 값이어야 합니다. Key: {key}");
            ValidateMainPortrait();
            CombatAttackPresentationData attack = attackPresentation != null ? attackPresentation.CreateData() : null;
            CombatUnitReactionPresentationData reaction = reactionPresentation != null ? reactionPresentation.CreateData() : null;
            // 전투 클립 규칙(이벤트 컴포넌트·Idle 컨트롤러·클립 묶음)은 규칙 클래스 한 곳이 원본입니다(클립 설계 AC1·AC4).
            CombatUnitAnimationRules.ValidateUnit(prefab, animationPresentation, attack, reaction, ReadSounds(), $"Key: {key}");
            CombatPresentationSettingsData.ValidateSoundPreset(unitSoundPreset, $"{nameof(unitSoundPreset)} (Key: {key})");
            CombatEventCues obstacleHit = ObstacleHitCues;
            CombatEventCues structureHit = StructureHitCues;
            CombatPresentationCueRules.Require(structureHit, CombatCueEvent.StructureHit, $"[UnitVisualData] Key: {key}, structureHitCues");
            if (ObstacleContentProfile.IsNativeObstacleKey(key) && !structureHit.IsEmpty)
                throw new InvalidOperationException($"[UnitVisualData] 장애물에는 structureHitCues를 넣을 수 없습니다. Key: {key}");
            CombatEventCues structureDestroyed = StructureDestroyedCues;
            CombatPresentationCueRules.Require(structureDestroyed, CombatCueEvent.StructureDestroyed, $"[UnitVisualData] Key: {key}, structureDestroyedCues");
            if (ObstacleContentProfile.IsNativeObstacleKey(key) && !structureDestroyed.IsEmpty)
                throw new InvalidOperationException($"[UnitVisualData] 장애물에는 structureDestroyedCues를 넣을 수 없습니다(장애물은 obstacleDestroyedCues). Key: {key}");
            CombatEventCues obstacleDestroyed = ObstacleDestroyedCues;
            CombatPresentationCueRules.Require(obstacleHit, CombatCueEvent.ObstacleHit, $"[UnitVisualData] Key: {key}");
            CombatPresentationCueRules.Require(obstacleDestroyed, CombatCueEvent.ObstacleDestroyed, $"[UnitVisualData] Key: {key}");
            // 장애물 큐는 장애물 외형에서만 받습니다. 장애물인지는 Core 규칙 하나를 그대로 씁니다(계획 P18).
            if (!ObstacleContentProfile.IsNativeObstacleKey(key) && (!obstacleHit.IsEmpty || !obstacleDestroyed.IsEmpty))
                throw new InvalidOperationException(
                    $"[UnitVisualData] 장애물 큐({nameof(obstacleHitCues)}·{nameof(obstacleDestroyedCues)})는 장애물(화약통·보급품) 외형에서만 씁니다. Key: {key}");
        }

        private void ValidateMainPortrait()
        {
            if (float.IsNaN(mainPortraitOffset.x) || float.IsInfinity(mainPortraitOffset.x)
                || float.IsNaN(mainPortraitOffset.y) || float.IsInfinity(mainPortraitOffset.y))
                throw new InvalidOperationException($"[UnitVisualData] mainPortraitOffset은 유한한 좌표여야 합니다. Key: {key}");
            if (float.IsNaN(mainPortraitScale) || float.IsInfinity(mainPortraitScale) || mainPortraitScale <= 0f)
                throw new InvalidOperationException($"[UnitVisualData] mainPortraitScale은 유한한 양수여야 합니다. Key: {key}");
        }

        private CombatUnitSoundsData ReadSounds()
        {
            try
            {
                return Sounds;
            }
            catch (ArgumentException error)
            {
                throw new InvalidOperationException($"[UnitVisualData] 전투 소리 값이 잘못되었습니다: {error.Message} Key: {key}", error);
            }
        }

        private CombatEventCues ReadCues(CombatVisualCueInput input, string name) =>
            (input ?? throw new InvalidOperationException($"[UnitVisualData] {name} 칸이 없습니다. Key: {key}")).ToCues();
    }

    [CreateAssetMenu(fileName = "NewUnitVisualData", menuName = "ProjectL/Database/View/UnitVisualData")]
    internal sealed class UnitVisualDataSO : DatabaseItem
    {
        [SerializeField] private UnitVisualData unitVisualData = new();

        public override IData GetData() => unitVisualData;
    }
}
