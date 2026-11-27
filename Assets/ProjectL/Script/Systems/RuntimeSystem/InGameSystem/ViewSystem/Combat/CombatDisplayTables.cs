using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.CombatPresentationSettings.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.PlayerSkill.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Unit.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Haboob.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Platform.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Railway.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Rockfall.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Meteor.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.LavaEruption.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Stage1Boss.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.StageField.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.TailBoss.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.WhiteFlame.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.SoulField.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.LavaChain.Item;
using ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase;
using ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase.ViewTable;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Selection;
#if UNITY_EDITOR
using ProjectL.Systems.DataBaseSystem.Editor;
#endif

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat
{
    /// <summary>
    /// 전투 씬 표시(<see cref="CombatSceneDisplay"/>)가 쓰는 View DB 조회 묶음입니다(구조 리팩토링 설계 D4).
    /// </summary>
    /// <remarks>
    /// <see cref="CombatViewSystem"/>은 이 묶음만 보관하고 표시 구현의 개별 표를 알지 않습니다.
    /// <c>CombatSceneDisplayFactory</c>가 개별 표를 필요한 협력 객체에 전달합니다. 값은 View DB가 원본이며 여기서는 참조만 들고 있습니다.
    /// </remarks>
    internal sealed class CombatDisplayTables
    {
        /// <summary>모든 표를 받습니다. 부르는 곳은 View DB에서 고르는 <see cref="From"/> 하나입니다.</summary>
        internal CombatDisplayTables(
            StageFieldViewData field,
            RailwayVisualData railway,
            RockfallVisualData rockfall,
            MeteorVisualData meteor,
            LavaEruptionVisualData lavaEruption,
            Stage1BossVisualData stage1Boss,
            WhiteFlameVisualData whiteFlame,
            SoulFieldVisualData soulField,
            LavaChainVisualData lavaChain,
            HaboobVisualData haboob,
            PlatformVisualData platform,
            TailBossVisualData tailBoss,
            IUnitVisualTableQuery units,
            ITraitVisualTableQuery traits,
            IStageViewPropTableQuery stageProps,
            IObjectVisualTableQuery objects,
            ITerrainVisualTableQuery terrains,
            IStageEnvironmentVisualTableQuery environments,
            CombatPresentationSettingsData presentationSettings,
            IConsumableItemVisualTableQuery items,
            ICategoryVisualTableQuery categories,
            IUnitStatusVisualTableQuery statuses,
            IPlayerSkillVisualTableQuery playerSkills, IViewStageTableQuery viewStages,
            IBossPatternVisualTableQuery bossPatterns)
        {
#if UNITY_EDITOR
            // 이 묶음을 만든 때의 View 판 번호입니다(DB SO 실시간 반영 계획 TP-11). 조정자가 판 번호가 다르면 새 묶음을 만듭니다.
            BuiltViewRevision = DataBaseLiveReload.ViewRevision;
#endif
            Field = field ?? throw new ArgumentNullException(nameof(field));
            Railway = railway ?? throw new ArgumentNullException(nameof(railway));
            Rockfall = rockfall ?? throw new ArgumentNullException(nameof(rockfall));
            Meteor = meteor ?? throw new ArgumentNullException(nameof(meteor));
            LavaEruption = lavaEruption ?? throw new ArgumentNullException(nameof(lavaEruption));
            Stage1Boss = stage1Boss ?? throw new ArgumentNullException(nameof(stage1Boss));
            WhiteFlame = whiteFlame ?? throw new ArgumentNullException(nameof(whiteFlame));
            SoulField = soulField ?? throw new ArgumentNullException(nameof(soulField));
            LavaChain = lavaChain ?? throw new ArgumentNullException(nameof(lavaChain));
            Haboob = haboob ?? throw new ArgumentNullException(nameof(haboob));
            Platform = platform ?? throw new ArgumentNullException(nameof(platform));
            TailBoss = tailBoss ?? throw new ArgumentNullException(nameof(tailBoss));
            Units =units ?? throw new ArgumentNullException(nameof(units));
            // 특성 외형은 유닛 HUD 표시에 필요한 필수 의존성이다(구조 개선 VR5). 기본값 null로 숨기지 않는다.
            Traits = traits ?? throw new ArgumentNullException(nameof(traits));
            StageProps = stageProps ?? throw new ArgumentNullException(nameof(stageProps));
            ViewStages = viewStages ?? throw new ArgumentNullException(nameof(viewStages));
            Objects = objects ?? throw new ArgumentNullException(nameof(objects));
            Terrains = terrains ?? throw new ArgumentNullException(nameof(terrains));
            Environments = environments ?? throw new ArgumentNullException(nameof(environments));
            PresentationSettings = presentationSettings ?? throw new ArgumentNullException(nameof(presentationSettings));
            // 아이템 외형은 가방 칸과 유닛 HUD 아이콘에 필요한 필수 의존성이다(가방 설계 P3).
            Items = items ?? throw new ArgumentNullException(nameof(items));
            Categories = categories ?? throw new ArgumentNullException(nameof(categories));
            // 걸린 상태(버프·디버프) HUD 칸의 줄 표다. 만들 때 줄마다 외형·설명 틀을 확인한다(특성 발동 연출 설계 TA9).
            UnitStatuses = ProjectL.Systems.Factory.Runtime.InGame.View.CombatUnitStatusFactory.Create(
                statuses ?? throw new ArgumentNullException(nameof(statuses)), Traits, Rockfall, LavaEruption, WhiteFlame, Terrains);
            // 소리 프리셋은 외형 표·설정 표에서 고른다. 입력과 표시가 같은 객체를 받는다(View 3라운드 W9-2, 계획 TP-26).
            SoundPresets = new CombatSoundPresets(Units, Objects, Items, PresentationSettings);
            // 사건 순간의 연출 큐도 같은 외형 표·설정 표에서 읽는다. 소리 프리셋과는 다른 값이라 따로 둔다(이펙트 창구 확장 설계 §7.4).
            // 특성 발동 큐는 특성 외형 표의 발동 연출 줄에서 읽는다(특성 발동 연출 설계 TA2).
            // 플레이어 액티브 스킬 외형(아이콘·이름·설명·공격 연출)이다. 스킬 종류를 아는 곳은 이 표뿐이다(전투 스킬 View 설계 SK5).
            PlayerSkills = playerSkills ?? throw new ArgumentNullException(nameof(playerSkills));
            RequirePlayerSkillRows(PlayerSkills);
            RequireSpecialAttackRows(Units, PlayerSkills);
            // 사건 51 처리기는 이 묶음으로 스킬 외형을 받는다(사건 재생 Factory·Presenter 생성 줄 무변경, 전투 스킬 View 계획 TP-14).
            CueSources = new CombatCueSources(Units, Objects, Items, Traits, PresentationSettings, statuses, PlayerSkills);
            // 특성이 아닌 보스 패턴의 정보창 줄이다. 만들 때 보여 주는 키마다 외형 줄·설명 틀을 확인한다(보스 패턴 정보창 설계 BI5·BI6, 계획 TP-3·TP-4).
            BossPatterns = new CombatBossPatternTexts(bossPatterns ?? throw new ArgumentNullException(nameof(bossPatterns)));
        }

        // Core 스킬 키마다 외형 줄이 있는지 전투 조립 때 봅니다. 빠지면 스킬을 쓸 때가 아니라 전투 진입 때 멈춥니다(상태 외형 표와 같은 방식, SK-a 검토 L7).
        private static void RequirePlayerSkillRows(IPlayerSkillVisualTableQuery skills)
        {
            foreach (PlayerSkillKey key in (PlayerSkillKey[])Enum.GetValues(typeof(PlayerSkillKey)))
            {
                if (key != PlayerSkillKey.None && !skills.TryGet(key, PlayerSkillUpgradeKey.None, out _))
                    throw new InvalidOperationException($"[CombatDisplayTables] 플레이어 스킬 외형 줄이 없습니다: {key}. PlayerSkillVisual 표에 줄을 더하세요.");
            }
        }

        // 클립 묶음의 스킬 특수 줄마다, 그 스킬이 쓸 수 있는 공격 표시(강화 없음 + 강화 줄)로 줄 검사를 합니다(특수 공격 동작 계획 TP-6).
        // 어느 공격 표시와 짝인지 외형 표만으로는 몰라 부트가 아니라 여기서 봅니다(특성 줄은 부트의 외형 검사가 봄, TP-5). 빠진 표식·지점은 스킬을 쓸 때가 아니라 전투 진입 때 멈춥니다.
        private static void RequireSpecialAttackRows(IUnitVisualTableQuery units, IPlayerSkillVisualTableQuery skills)
        {
            foreach (UnitVisualData unit in units.GetAllUnitVisuals())
            {
                // 스킬 줄이 있는 묶음만 값을 만듭니다(묶음 생성은 클립 이벤트 읽기·에디터 곡선 검사를 다시 돌려서, 검토 L4).
                if (!unit.HasSkillSpecialAttacks) continue;
                CombatUnitAnimationData animation = unit.AnimationPresentation;
                // 스킬 외형의 공격 표시는 늘 있어서(PlayerSkillVisualData 필수) 유닛 자신의 것으로 내려가지 않습니다.
                for (int i = 0; animation != null && i < animation.SpecialAttacks.Count; i++)
                {
                    CombatSpecialAttackData row = animation.SpecialAttacks[i];
                    if (row.Key.Trigger != CombatSpecialAttackTrigger.Skill) continue;
                    var skill = (PlayerSkillKey)row.Key.Value;
                    IReadOnlyList<PlayerSkillVisualLook> looks = skills.LooksOf(skill);
                    for (int l = 0; l < looks.Count; l++)
                        CombatUnitAnimationRules.ValidateSpecialAttack(unit.Prefab, row, row.PresentationFor(looks[l].Attack, null), $"[CombatDisplayTables] Key: {unit.Key}, 스킬 외형 {skill} {l}번째 모습");
                }
            }
        }

#if UNITY_EDITOR
        /// <summary>
        /// 이 묶음을 만든 때의 View 판 번호(<see cref="DataBaseLiveReload.ViewRevision"/>)입니다. 에디터 전용입니다(DB SO 실시간 반영 계획 TP-11).
        /// 묶음 안 설정 값·파생 값(소리 프리셋·큐 값·상태 줄 표)은 만들 때 꺼낸 것이라, 표를 바꿔 끼운 뒤에는 묶음을 새로 만들어야 새 값이 됩니다.
        /// </summary>
        internal int BuiltViewRevision { get; }
#endif

        /// <summary>필드 외형 설정(칸 프리팹·표시 모드·유닛 크기 등)입니다.</summary>
        internal StageFieldViewData Field { get; }

        /// <summary>레일·열차 외형 설정입니다.</summary>
        internal RailwayVisualData Railway { get; }

        /// <summary>낙석 표현 설정입니다(돌·느낌표 프리팹, 낙하 값, 큐, 소리, 호버 설명).</summary>
        internal RockfallVisualData Rockfall { get; }

        /// <summary>메테오 표현 설정입니다(운석·표지 프리팹, 낙하 값, 큐, 불길 이펙트, 호버 설명 — 메테오 View 설계 MT1).</summary>
        internal MeteorVisualData Meteor { get; }

        /// <summary>용암 분출 표현 설정입니다(표지 프리팹, 큐, 날아가는 호 값, 호버 설명 — 용암 분출 View 설계 LE2).</summary>
        internal LavaEruptionVisualData LavaEruption { get; }

        /// <summary>1장 보스 패턴 표현 설정입니다(포효 방향 표지, 큐, 호버 설명 — 1장 보스 패턴 View 설계 SW5).</summary>
        internal Stage1BossVisualData Stage1Boss { get; }

        /// <summary>백염 표현 설정입니다(흰·검 불꽃 모습, 화살촉, 이동 시간, 큐, 호버 설명 — 백염 View 설계 WF2·WF10).</summary>
        internal WhiteFlameVisualData WhiteFlame { get; }
        internal SoulFieldVisualData SoulField { get; }

        /// <summary>용암 사슬 표현 설정입니다(원본 리그·머리·몸통, 뻗기·회수 값, 경고 화살표).</summary>
        internal LavaChainVisualData LavaChain { get; }

        /// <summary>하붑 표현 설정입니다(구름 이펙트, 소리, 호버 설명).</summary>
        internal HaboobVisualData Haboob { get; }

        /// <summary>이동 플랫폼 표현 설정입니다(칸·화살표 프리팹, 한 칸 시간, 호버 설명 — 기둥·플랫폼 View 설계 PP4).</summary>
        internal PlatformVisualData Platform { get; }

        /// <summary>챕터 2 꼬리 보스 패턴 표현 설정입니다(꼬리·경고 표지·휩쓸기 화살표, 큐, 맞는 순간 시간, 호버 설명 — 꼬리 보스 View 설계 TB1).</summary>
        internal TailBossVisualData TailBoss { get; }

        internal IUnitVisualTableQuery Units { get; }

        internal ITraitVisualTableQuery Traits { get; }
        internal ICategoryVisualTableQuery Categories { get; }

        internal IStageViewPropTableQuery StageProps { get; }
        internal IViewStageTableQuery ViewStages { get; }

        internal IObjectVisualTableQuery Objects { get; }

        internal ITerrainVisualTableQuery Terrains { get; }

        /// <summary>스테이지별 환경 배치 회전입니다(Object·Terrain 외형이 함께 씁니다).</summary>
        internal IStageEnvironmentVisualTableQuery Environments { get; }

        /// <summary>전투 연출의 전역 시간·크기 값입니다. 원본은 View DB 설정 표 한 곳입니다(연출 조립 설계 §9 I-5).</summary>
        internal CombatPresentationSettingsData PresentationSettings { get; }

        /// <summary>소모 아이템의 아이콘·이름·설명입니다. 키는 InGame 아이템 키와 같습니다(가방 설계 P3).</summary>
        internal IConsumableItemVisualTableQuery Items { get; }

        /// <summary>전투 소리 프리셋 번호의 답입니다. 원본은 유닛·오브젝트·아이템 외형 표와 전투 연출 설정 표입니다(View 3라운드 W9-2, 소리 창구 2차).</summary>
        internal CombatSoundPresets SoundPresets { get; }

        /// <summary>사건 순간의 연출 큐 값의 답입니다. 원본은 오브젝트·유닛(장애물)·아이템 외형 표와 전투 연출 설정 표입니다(이펙트 창구 확장 설계 EC5).</summary>
        internal CombatCueSources CueSources { get; }

        /// <summary>유닛에 걸린 상태(버프·디버프)를 HUD 상태 칸으로 바꾸는 줄 표입니다. 원본은 상태 외형 표(View DB)입니다(특성 발동 연출 설계 TA9).</summary>
        internal CombatUnitStatuses UnitStatuses { get; }

        /// <summary>플레이어 액티브 스킬의 외형입니다. 키는 Core 스킬·강화 키입니다(전투 스킬 View 설계 SK5).</summary>
        internal IPlayerSkillVisualTableQuery PlayerSkills { get; }

        /// <summary>특성이 아닌 보스 패턴(2장 꼬리 보스·1장 음파 보스)의 정보창 줄을 만듭니다. 원본은 보스 패턴 외형 표(View DB)입니다(보스 패턴 정보창 설계 BI5).</summary>
        internal CombatBossPatternTexts BossPatterns { get; }

        /// <summary>View DB에서 전투 표시에 필요한 표를 모읍니다. 하나라도 없으면 DB 구성 오류로 던집니다.</summary>
        internal static CombatDisplayTables From(IViewQuery query)
        {
            if (query == null)
                throw new ArgumentNullException(nameof(query));

            return new CombatDisplayTables(
                query.StageFieldViewTableQuery.Config
                    ?? throw new InvalidOperationException("[CombatDisplayTables] StageFieldView 설정이 없습니다."),
                query.RailwayVisualTableQuery.Config
                    ?? throw new InvalidOperationException("[CombatDisplayTables] RailwayVisual 설정이 없습니다."),
                query.RockfallVisualTableQuery.Config
                    ?? throw new InvalidOperationException("[CombatDisplayTables] RockfallVisual 설정이 없습니다."),
                query.MeteorVisualTableQuery?.Config
                    ?? throw new InvalidOperationException("[CombatDisplayTables] MeteorVisual 설정이 없습니다."),
                query.LavaEruptionVisualTableQuery?.Config
                    ?? throw new InvalidOperationException("[CombatDisplayTables] LavaEruptionVisual 설정이 없습니다."),
                query.Stage1BossVisualTableQuery?.Config
                    ?? throw new InvalidOperationException("[CombatDisplayTables] Stage1BossVisual 설정이 없습니다."),
                query.WhiteFlameVisualTableQuery?.Config
                    ?? throw new InvalidOperationException("[CombatDisplayTables] WhiteFlameVisual 설정이 없습니다."),
                query.SoulFieldVisualTableQuery?.Config
                    ?? throw new InvalidOperationException("[CombatDisplayTables] SoulFieldVisual 설정이 없습니다."),
                query.LavaChainVisualTableQuery?.Config
                    ?? throw new InvalidOperationException("[CombatDisplayTables] LavaChainVisual 설정이 없습니다."),
                query.HaboobVisualTableQuery.Config
                    ?? throw new InvalidOperationException("[CombatDisplayTables] HaboobVisual 설정이 없습니다."),
                query.PlatformVisualTableQuery?.Config
                    ?? throw new InvalidOperationException("[CombatDisplayTables] PlatformVisual 설정이 없습니다."),
                query.TailBossVisualTableQuery?.Config
                    ?? throw new InvalidOperationException("[CombatDisplayTables] TailBossVisual 설정이 없습니다."),
                query.UnitVisualTableQuery
                    ?? throw new InvalidOperationException("[CombatDisplayTables] UnitVisual 표가 없습니다."),
                query.TraitVisualTableQuery
                    ?? throw new InvalidOperationException("[CombatDisplayTables] TraitVisual 표가 없습니다."),
                query.StageViewPropTableQuery
                    ?? throw new InvalidOperationException("[CombatDisplayTables] StageViewProp 표가 없습니다."),
                query.ObjectVisualTableQuery
                    ?? throw new InvalidOperationException("[CombatDisplayTables] ObjectVisual 표가 없습니다."),
                query.TerrainVisualTableQuery
                    ?? throw new InvalidOperationException("[CombatDisplayTables] TerrainVisual 표가 없습니다."),
                query.StageEnvironmentVisualTableQuery
                    ?? throw new InvalidOperationException("[CombatDisplayTables] StageEnvironmentVisual 표가 없습니다."),
                query.CombatPresentationSettingsTableQuery?.Config
                    ?? throw new InvalidOperationException("[CombatDisplayTables] CombatPresentationSettings 설정이 없습니다."),
                query.ConsumableItemVisualTableQuery
                    ?? throw new InvalidOperationException("[CombatDisplayTables] ConsumableItemVisual 표가 없습니다."),
                query.CategoryVisualTableQuery
                    ?? throw new InvalidOperationException("[CombatDisplayTables] CategoryVisual 표가 없습니다."),
                query.UnitStatusVisualTableQuery
                    ?? throw new InvalidOperationException("[CombatDisplayTables] UnitStatusVisual 표가 없습니다."),
                query.PlayerSkillVisualTableQuery
                    ?? throw new InvalidOperationException("[CombatDisplayTables] PlayerSkillVisual 표가 없습니다."),
                query.ViewStageTableQuery,
                query.BossPatternVisualTableQuery
                    ?? throw new InvalidOperationException("[CombatDisplayTables] BossPatternVisual 표가 없습니다."));
        }
    }
}
