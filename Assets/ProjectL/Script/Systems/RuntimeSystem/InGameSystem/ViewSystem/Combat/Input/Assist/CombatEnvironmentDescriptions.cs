using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Object.Enum;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Terrain.Enum;
using ProjectL.Systems.RuntimeSystem.Common.Descriptions;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using TerrainShatterPatternFacts = ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.TerrainShatterPatternFacts;
using TailBossPresentation = ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.TailBossPresentation;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Assist
{
    /// <summary>준비 시 검사한 환경 설명 틀에 현재 호버 사실의 값을 넣습니다. DB나 런타임 상태 사본은 갖지 않습니다.</summary>
    internal sealed class CombatEnvironmentDescriptions
    {
        private readonly Dictionary<ObjectContentKind, DescriptionTemplate<ObjectSourceFact>> _objects;
        private readonly Dictionary<TerrainContentKind, DescriptionTemplate<MovementTileFact>> _terrains;
        private readonly Dictionary<ObstacleContentKind, DescriptionTemplate<ObstacleContentProfile>> _obstacles;
        private readonly DescriptionTemplate<TraitTrailFact> _dustScreen;
        private readonly DescriptionTemplate<TornadoMemberSpec> _tornado;
        private readonly DescriptionTemplate<RockfallGimmickSpec> _rockfall;
        private readonly DescriptionTemplate<HaboobGimmickState> _haboob;
        private readonly DescriptionTemplate<CombatMeteorHoverFact> _meteorWarning;
        private readonly DescriptionTemplate<CombatLavaEruptionHoverFact> _lavaEruption;
        private readonly DescriptionTemplate<CombatLavaChainHoverFact> _lavaChainHead;
        private readonly DescriptionTemplate<CombatLavaChainHoverFact> _lavaChainWarning;
        private readonly DescriptionTemplate<CombatMeteorHoverFact> _meteorFlame;
        private readonly DescriptionTemplate<CombatWhiteFlameHoverFact> _whiteFlameWhite;
        private readonly DescriptionTemplate<CombatWhiteFlameHoverFact> _whiteFlameBlack;
        private readonly DescriptionTemplate<CombatStage1BossHoverFact> _stage1Wave;
        private readonly DescriptionTemplate<CombatStage1BossHoverFact> _stage1Roar;
        private readonly DescriptionTemplate<TerrainShatterPatternFacts> _tailShatterWarning;
        private readonly DescriptionTemplate<TailBossPresentation> _tailCell;
        private readonly DescriptionTemplate<SoulFieldFacts> _soul;

        internal CombatEnvironmentDescriptions(
            Dictionary<ObjectContentKind, DescriptionTemplate<ObjectSourceFact>> objects,
            Dictionary<TerrainContentKind, DescriptionTemplate<MovementTileFact>> terrains,
            Dictionary<ObstacleContentKind, DescriptionTemplate<ObstacleContentProfile>> obstacles,
            DescriptionTemplate<TraitTrailFact> dustScreen, DescriptionTemplate<TornadoMemberSpec> tornado,
            DescriptionTemplate<RockfallGimmickSpec> rockfall, DescriptionTemplate<HaboobGimmickState> haboob,
            DescriptionTemplate<CombatMeteorHoverFact> meteorWarning, DescriptionTemplate<CombatMeteorHoverFact> meteorFlame,
            DescriptionTemplate<CombatLavaEruptionHoverFact> lavaEruption,
            DescriptionTemplate<CombatLavaChainHoverFact> lavaChainHead, DescriptionTemplate<CombatLavaChainHoverFact> lavaChainWarning,
            DescriptionTemplate<CombatWhiteFlameHoverFact> whiteFlameWhite, DescriptionTemplate<CombatWhiteFlameHoverFact> whiteFlameBlack,
            DescriptionTemplate<CombatStage1BossHoverFact> stage1Wave, DescriptionTemplate<CombatStage1BossHoverFact> stage1Roar,
            DescriptionTemplate<TerrainShatterPatternFacts> tailShatterWarning, DescriptionTemplate<TailBossPresentation> tailCell,
            DescriptionTemplate<SoulFieldFacts> soul)
        {
            _objects = new Dictionary<ObjectContentKind, DescriptionTemplate<ObjectSourceFact>>(objects ?? throw new ArgumentNullException(nameof(objects)));
            _terrains = new Dictionary<TerrainContentKind, DescriptionTemplate<MovementTileFact>>(terrains ?? throw new ArgumentNullException(nameof(terrains)));
            _obstacles = new Dictionary<ObstacleContentKind, DescriptionTemplate<ObstacleContentProfile>>(obstacles ?? throw new ArgumentNullException(nameof(obstacles)));
            // 선택적 외형은 실제 해당 환경을 표시할 때 필요합니다. 등록된 외형의 틀은 Factory에서 모두 검사합니다.
            _dustScreen = dustScreen;
            _tornado = tornado;
            _rockfall = rockfall ?? throw new ArgumentNullException(nameof(rockfall));
            _haboob = haboob ?? throw new ArgumentNullException(nameof(haboob));
            _meteorWarning = meteorWarning ?? throw new ArgumentNullException(nameof(meteorWarning));
            _lavaEruption = lavaEruption ?? throw new ArgumentNullException(nameof(lavaEruption));
            _lavaChainHead = lavaChainHead ?? throw new ArgumentNullException(nameof(lavaChainHead));
            _lavaChainWarning = lavaChainWarning ?? throw new ArgumentNullException(nameof(lavaChainWarning));
            _meteorFlame = meteorFlame ?? throw new ArgumentNullException(nameof(meteorFlame));
            _whiteFlameWhite = whiteFlameWhite ?? throw new ArgumentNullException(nameof(whiteFlameWhite));
            _whiteFlameBlack = whiteFlameBlack ?? throw new ArgumentNullException(nameof(whiteFlameBlack));
            _stage1Wave = stage1Wave ?? throw new ArgumentNullException(nameof(stage1Wave));
            _stage1Roar = stage1Roar ?? throw new ArgumentNullException(nameof(stage1Roar));
            _tailShatterWarning = tailShatterWarning ?? throw new ArgumentNullException(nameof(tailShatterWarning));
            _tailCell = tailCell ?? throw new ArgumentNullException(nameof(tailCell));
            _soul = soul ?? throw new ArgumentNullException(nameof(soul));
        }

        internal string Object(ObjectContentKind kind, ObjectSourceFact source) =>
            Required(_objects, kind, "ObjectVisual.Description").Format(source);

        internal string Terrain(TerrainContentKind kind, MovementTileFact source) =>
            Required(_terrains, kind, "TerrainVisual.Description").Format(source);

        internal string Obstacle(ObstacleContentProfile source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            return Required(_obstacles, source.Kind, "UnitVisual.Description").Format(source);
        }

        internal string DustScreen(TraitTrailFact source) =>
            (_dustScreen ?? throw Missing("TraitVisual.DustScreen.TrailDescription")).Format(source);

        internal string Haboob(HaboobGimmickState source) => _haboob.Format(source);

        internal string Tornado(TornadoAreaFact area, IReadOnlyList<StageGimmickSpec> gimmicks)
        {
            var template = _tornado ?? throw Missing("TerrainVisual.Tornado.Description");
            if (!template.RequiresValues) return template.Format(null);
            var spec = Definition<TornadoGimmickSpec>(area.GimmickId.Value, gimmicks, "TerrainVisual.Tornado.Description");
            foreach (TornadoMemberSpec member in spec.Members)
                if (member.SourceId == area.SourceId) return template.Format(member);
            throw new InvalidOperationException($"[CombatEnvironmentDescriptions] TerrainVisual.Tornado.Description: 기믹 {area.GimmickId.Value}에서 원본 {area.SourceId}의 이동주기를 찾을 수 없습니다.");
        }

        internal string Rockfall(RockfallGimmickState state, IReadOnlyList<StageGimmickSpec> gimmicks) =>
            _rockfall.Format(_rockfall.RequiresValues
                ? Definition<RockfallGimmickSpec>(state.Id.Value, gimmicks, "RockfallVisual.Description") : null);

        /// <summary>메테오 경고 칸 설명입니다. 충돌까지 = 그 운석의 충돌 경계 − 지금 누계입니다.</summary>
        internal string MeteorWarning(MeteorGimmickState state, MeteorFootprint footprint, IReadOnlyList<StageGimmickSpec> gimmicks, long completedTurns) =>
            _meteorWarning.Format(_meteorWarning.RequiresValues
                ? new CombatMeteorHoverFact(Definition<MeteorGimmickSpec>(state.Id.Value, gimmicks, "MeteorVisual.WarningDescription"),
                    footprint.ImpactBoundaryCount - completedTurns) : null);

        /// <summary>메테오 불길 칸 설명입니다. 불길남은 = 그 불길의 사라지는 경계 − 지금 누계입니다.</summary>
        internal string MeteorFlame(MeteorGimmickState state, MeteorFlameArea flame, IReadOnlyList<StageGimmickSpec> gimmicks, long completedTurns) =>
            _meteorFlame.Format(_meteorFlame.RequiresValues
                ? new CombatMeteorHoverFact(Definition<MeteorGimmickSpec>(state.Id.Value, gimmicks, "MeteorVisual.FlameDescription"),
                    flame.ExpiresAtBoundaryCount - completedTurns) : null);

        internal string LavaChain(LavaChainGimmickState state, bool isHead, IReadOnlyList<StageGimmickSpec> gimmicks, long completedTurns)
        {
            var template = isHead ? _lavaChainHead : _lavaChainWarning;
            if (!template.RequiresValues) return template.Format(null);
            var spec = Definition<LavaChainGimmickSpec>(state.Id.Value, gimmicks, "LavaChainVisual");
            // 대기 중의 다음 경계는 경고 시작이고, 경고 중의 다음 경계는 발동입니다.
            long remaining = state.NextBoundaryCount - completedTurns + (state.IsWarning ? 0 : spec.WarningLeadControllerTurns);
            return template.Format(new CombatLavaChainHoverFact(remaining, spec.PushDistance));
        }

        internal string LavaEruption(LavaEruptionGimmickState state, IReadOnlyList<StageGimmickSpec> gimmicks, long completedTurns) =>
            _lavaEruption.Format(_lavaEruption.RequiresValues
                ? new CombatLavaEruptionHoverFact(Definition<LavaEruptionGimmickSpec>(state.Id.Value, gimmicks, "LavaEruptionVisual.WarningDescription"),
                    state.NextBoundaryCount - completedTurns) : null);

        /// <summary>백염 불꽃 칸 설명입니다(백염 View 계획 TP-17). 흰·검 틀 중 그 불꽃의 지금 색 틀을 씁니다.</summary>
        internal string WhiteFlame(WhiteFlameMember flame) =>
            (flame.IsBlack ? _whiteFlameBlack : _whiteFlameWhite).Format(new CombatWhiteFlameHoverFact(flame));

        /// <summary>1장 보스 음파 경고 칸 설명입니다(1장 보스 설계 SW7). 값은 그 보스의 특성 설정입니다.</summary>
        internal string Stage1Wave(CombatStage1BossHoverFact fact) =>
            _stage1Wave.Format(fact ?? throw new ArgumentNullException(nameof(fact)));

        /// <summary>1장 보스 포효 경고 칸 설명입니다(1장 보스 설계 SW7). 값은 그 보스의 특성 설정입니다.</summary>
        internal string Stage1Roar(CombatStage1BossHoverFact fact) =>
            _stage1Roar.Format(fact ?? throw new ArgumentNullException(nameof(fact)));

        /// <summary>2장 꼬리 보스 지형 분쇄 경고 칸(가운데·둘레) 설명입니다(꼬리 보스 View 계획 Te.1). 값은 Core 표시 사실의 지형 분쇄 값입니다.</summary>
        internal string TailShatterWarning(TerrainShatterPatternFacts facts) =>
            _tailShatterWarning.Format(facts ?? throw new ArgumentNullException(nameof(facts)));

        /// <summary>2장 꼬리 보스의 드러난 꼬리 칸 설명입니다(꼬리 보스 View 계획 Te.1). 토큰은 없습니다.</summary>
        internal string TailCell(TailBossPresentation presentation) =>
            _tailCell.Format(presentation ?? throw new ArgumentNullException(nameof(presentation)));

        /// <summary>소울 드랍 영혼 칸 설명입니다. 값은 그 영혼의 Buffer 사실(회복량·남은 진영 턴 종료 수)입니다.</summary>
        internal string Soul(SoulFieldFacts soul) =>
            _soul.Format(soul ?? throw new ArgumentNullException(nameof(soul)));

        /// <summary>상태의 기믹 번호는 1부터이며, 정의는 같은 전투 읽기에서 가져옵니다.</summary>
        private static T Definition<T>(int id, IReadOnlyList<StageGimmickSpec> gimmicks, string context) where T : StageGimmickSpec
        {
            if (gimmicks == null || id < 1 || id > gimmicks.Count || gimmicks[id - 1] is not T spec)
                throw new InvalidOperationException($"[CombatEnvironmentDescriptions] {context}: 기믹 {id}의 공개 정의가 없거나 {typeof(T).Name} 형식과 다릅니다.");
            return spec;
        }

        private static DescriptionTemplate<TSource> Required<TKey, TSource>(
            Dictionary<TKey, DescriptionTemplate<TSource>> templates, TKey key, string field) where TSource : class =>
            templates.TryGetValue(key, out var template) && template != null
                ? template : throw Missing($"{field}, Key: {key}");

        private static InvalidOperationException Missing(string context) =>
            new InvalidOperationException($"[CombatEnvironmentDescriptions] {context}: 설명 틀이 등록되지 않았습니다.");
    }
}
