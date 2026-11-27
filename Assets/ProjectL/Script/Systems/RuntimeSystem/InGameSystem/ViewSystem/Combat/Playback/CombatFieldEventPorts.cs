using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Movement;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback
{
    /// <summary>
    /// 사건 Presenter가 필드 표시(오브젝트·토네이도·낙석·하붑(모래폭풍)·지형 바뀜·특성 흔적·필드 외형 연출·필드 강조)에 닿는 창구입니다(View 3라운드 W9-3, 결정 Q-V27 A).
    /// 화약통·지뢰 폭발은 이 창구가 아니라 외형의 순간 큐로 냅니다(이펙트 창구 확장 설계 EC9).
    /// 창구는 모두 필수입니다.
    /// 운영 표시와 특성 확인 표시 모두 표시 Factory의 <c>CombatSceneDisplayFactory.CreateFieldPorts</c> 한 함수로 필드 표시들의 메서드를 넘깁니다(평가 C4-02).
    /// </summary>
    internal sealed class CombatFieldEventPorts
    {
        /// <param name="presentHighlight">재생 강조 층에 칸을 둡니다(빈 목록 = 지움).</param>
        /// <param name="objectBody">오브젝트 원본의 걸음 접촉 몸입니다(이동 접촉 설계 M2).</param>
        /// <param name="hideObject">발동한 오브젝트 원본을 사건 시점에 숨깁니다(이동 접촉 설계 M6).</param>
        /// <param name="showTerrainChange">지형의 전후 사실을 표시하고, 하강을 시작할 때 그 칸 점유자의 높이 갱신을 연결합니다.</param>
        /// <param name="showTrail">특성 흔적 원본(땅 다지기·먼지 연막)을 사건 시점에 놓거나 바꾸거나 지웁니다(특성 시스템 View 설계 TS7).</param>
        /// <param name="showTerrainAdded">이전 원본 없이 새로 생긴 정적 지형을 사건 시점에 보입니다(꼬리 보스 분쇄 낭떠러지, 꼬리 보스 View 계획 Tc.3).</param>
        /// <param name="tickAppearance">필드 외형 연출(토네이도 생성·축소, 바닥 교체 무너짐)을 진행합니다(타일 교체 설계 TR8).</param>
        /// <param name="appearancePlaying">필드 외형 연출이 하나라도 진행 중인지입니다. 결과 끝 사실 반영이 기다립니다.</param>
        /// <param name="appearanceBlocksStart">다음 사건 시작을 막는 필드 외형 연출이 있는지입니다(무너짐은 떨리는 동안만).</param>
        /// <param name="cancelAppearance">필드 외형 연출을 멈춥니다.</param>
        /// <param name="tornado">움직이는 토네이도 표시입니다(토네이도 View 계획 TP-3).</param>
        /// <param name="rockfall">낙석 표시입니다(낙석 View 계획 RP-4).</param>
        /// <param name="meteor">메테오 경고·불길·운석 몸 표시입니다(메테오 View 계획 Tb.3).</param>
        /// <param name="lavaEruption">용암 분출 경고 표시입니다(용암 분출 View 계획 Tb.4).</param>
        /// <param name="lavaChain">용암 사슬의 머리·예고와 뻗기·회수 표시입니다.</param>
        /// <param name="haboob">하붑(모래폭풍) 구름 표시입니다(하붑 View 계획 HP-6).</param>
        /// <param name="stage1Boss">1장 보스 음파·포효 경고 표시입니다(1장 보스 패턴 View 계획 Tb.4).</param>
        /// <param name="whiteFlame">백염 불꽃·방향·경로 표시입니다(백염 View 계획 Tb.4).</param>
        /// <param name="platform">이동 플랫폼 표시입니다(기둥·플랫폼 View 설계 PP5).</param>
        /// <param name="tailBoss">챕터 2 꼬리 보스 경고·꼬리·휩쓸기 범위 표시입니다(꼬리 보스 View 계획 Tb.3).</param>
        /// <param name="showPillarTerrain">기둥 지형 바뀜(사건 54)을 사건 시점에 보입니다 — 메운 낭떠러지·새 잔해 벽(기둥·플랫폼 View 설계 PP3).
        /// 셋째 인자가 참이면 새로 놓는 잔해 전용 외형을 숨겨 둡니다(드러내기는 붕괴 끝 알림이 <paramref name="showPillarDebris"/>·<paramref name="revealPillarDebris"/>로).</param>
        /// <param name="showPillarDebris">잔해 전용 외형을 지금 보입니다(붕괴 클립을 잔해로 바꾸는 순간).</param>
        /// <param name="revealPillarDebris">숨겨 둔 잔해만 드러냅니다(붕괴가 취소로 끝날 때).</param>
        internal CombatFieldEventPorts(
            Action<IReadOnlyList<CellCoord>> presentHighlight,
            Func<ObjectSourceFact, FieldGridMapper, CombatBody> objectBody,
            Action<long> hideObject,
            Action<StaticTerrainFact, StaticTerrainFact, FieldGridMapper, Func<CellCoord, Action>> showTerrainChange,
            Action<TraitTrailFact, FieldGridMapper> showTrail,
            Action<StaticTerrainFact, FieldGridMapper> showTerrainAdded,
            Action<float> tickAppearance, Func<bool> appearancePlaying, Func<bool> appearanceBlocksStart, Action cancelAppearance,
            ICombatTornadoField tornado,
            ICombatRockfallField rockfall,
            ICombatMeteorField meteor,
            ICombatLavaEruptionField lavaEruption,
            ICombatLavaChainField lavaChain,
            ICombatHaboobField haboob,
            ICombatStage1BossField stage1Boss,
            ICombatWhiteFlameField whiteFlame,
            FieldSoulPresenter souls,
            ICombatPlatformField platform,
            ICombatTailBossField tailBoss,
            Action<CombatPillarTerrainEvent, FieldGridMapper, bool> showPillarTerrain,
            Action<CombatPillarTerrainEvent, FieldGridMapper> showPillarDebris,
            Action<long> revealPillarDebris)
        {
            PresentHighlight = presentHighlight ?? throw new ArgumentNullException(nameof(presentHighlight));
            ObjectBody = objectBody ?? throw new ArgumentNullException(nameof(objectBody));
            HideObject = hideObject ?? throw new ArgumentNullException(nameof(hideObject));
            ShowTerrainChange = showTerrainChange ?? throw new ArgumentNullException(nameof(showTerrainChange));
            ShowTrail = showTrail ?? throw new ArgumentNullException(nameof(showTrail));
            ShowTerrainAdded = showTerrainAdded ?? throw new ArgumentNullException(nameof(showTerrainAdded));
            TickAppearance = tickAppearance ?? throw new ArgumentNullException(nameof(tickAppearance));
            AppearancePlaying = appearancePlaying ?? throw new ArgumentNullException(nameof(appearancePlaying));
            AppearanceBlocksStart = appearanceBlocksStart ?? throw new ArgumentNullException(nameof(appearanceBlocksStart));
            CancelAppearance = cancelAppearance ?? throw new ArgumentNullException(nameof(cancelAppearance));
            Tornado = tornado ?? throw new ArgumentNullException(nameof(tornado));
            Rockfall = rockfall ?? throw new ArgumentNullException(nameof(rockfall));
            Meteor = meteor ?? throw new ArgumentNullException(nameof(meteor));
            LavaEruption = lavaEruption ?? throw new ArgumentNullException(nameof(lavaEruption));
            LavaChain = lavaChain ?? throw new ArgumentNullException(nameof(lavaChain));
            Haboob = haboob ?? throw new ArgumentNullException(nameof(haboob));
            Stage1Boss = stage1Boss ?? throw new ArgumentNullException(nameof(stage1Boss));
            WhiteFlame = whiteFlame ?? throw new ArgumentNullException(nameof(whiteFlame));
            Souls = souls ?? throw new ArgumentNullException(nameof(souls));
            Platform = platform ?? throw new ArgumentNullException(nameof(platform));
            TailBoss = tailBoss ?? throw new ArgumentNullException(nameof(tailBoss));
            ShowPillarTerrain = showPillarTerrain ?? throw new ArgumentNullException(nameof(showPillarTerrain));
            ShowPillarDebris = showPillarDebris ?? throw new ArgumentNullException(nameof(showPillarDebris));
            RevealPillarDebris = revealPillarDebris ?? throw new ArgumentNullException(nameof(revealPillarDebris));
        }

        internal Action<IReadOnlyList<CellCoord>> PresentHighlight { get; }
        internal Func<ObjectSourceFact, FieldGridMapper, CombatBody> ObjectBody { get; }
        internal Action<long> HideObject { get; }
        internal Action<StaticTerrainFact, StaticTerrainFact, FieldGridMapper, Func<CellCoord, Action>> ShowTerrainChange { get; }
        internal Action<TraitTrailFact, FieldGridMapper> ShowTrail { get; }
        internal Action<StaticTerrainFact, FieldGridMapper> ShowTerrainAdded { get; }
        internal Action<float> TickAppearance { get; }
        internal Func<bool> AppearancePlaying { get; }
        internal Func<bool> AppearanceBlocksStart { get; }
        internal Action CancelAppearance { get; }
        internal ICombatTornadoField Tornado { get; }
        internal ICombatRockfallField Rockfall { get; }
        internal ICombatMeteorField Meteor { get; }
        internal ICombatLavaEruptionField LavaEruption { get; }
        internal ICombatLavaChainField LavaChain { get; }
        internal ICombatHaboobField Haboob { get; }
        internal ICombatStage1BossField Stage1Boss { get; }
        internal ICombatWhiteFlameField WhiteFlame { get; }
        internal FieldSoulPresenter Souls { get; }
        internal ICombatPlatformField Platform { get; }
        internal ICombatTailBossField TailBoss { get; }
        internal Action<CombatPillarTerrainEvent, FieldGridMapper, bool> ShowPillarTerrain { get; }
        /// <summary>
        /// 기둥 잔해 전용 외형(새 벽·메운 낭떠러지)만 지금 보입니다(지형 사건 54보다 먼저 — 붕괴 클립을 잔해로 바꾸는 순간). 숨겨 두었으면 드러내고, 전용 외형이 없는 자리는 아무것도 하지 않습니다(그 칸은 사건 54가 일반 외형으로 그림).
        /// </summary>
        internal Action<CombatPillarTerrainEvent, FieldGridMapper> ShowPillarDebris { get; }
        /// <summary>숨겨 둔 기둥 잔해 외형만 드러냅니다(붕괴가 취소로 끝날 때, 새로 만들지 않음).</summary>
        internal Action<long> RevealPillarDebris { get; }
    }
}
