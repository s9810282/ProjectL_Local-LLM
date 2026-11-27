using System;
using System.Collections.Generic;
using System.Text;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Terrain.Enum;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Haboob.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.LavaChain.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.LavaEruption.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Meteor.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Platform.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Railway.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Rockfall.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.SoulField.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Stage1Boss.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.TailBoss.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.WhiteFlame.Item;
using ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase.ViewTable;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Character;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Combat;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Contracts;
using TerrainShatterPatternFacts = ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.TerrainShatterPatternFacts;
using TailBossPresentation = ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.TailBossPresentation;
using BossPatternFacts = ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.BossPatternFacts;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Assist
{
    /// <summary>공개된 환경 분류에 대응하는 Visual SO의 이름과 Description을 분리해 전달합니다. 일반 유닛은 설명 대상이 아닙니다.</summary>
    internal sealed class CombatEnvironmentText
    {
        // 위에서부터 기본 박스와 오른쪽 박스에 표시할 순서입니다.
        private enum HoverPriority
        {
            BossPattern,
            Gimmick,
            Structure,
            Object,
            Terrain
        }

        private readonly IObjectVisualTableQuery _objects;
        private readonly ITerrainVisualTableQuery _terrains;
        private readonly IUnitVisualTableQuery _units;
        private readonly ITraitVisualTableQuery _traits;
        private readonly RailwayVisualData _railway;
        private readonly RockfallVisualData _rockfall;
        private readonly LavaEruptionVisualData _lavaEruption;
        private readonly LavaChainVisualData _lavaChain;
        private readonly MeteorVisualData _meteor;
        private readonly HaboobVisualData _haboob;
        private readonly PlatformVisualData _platform;
        private readonly WhiteFlameVisualData _whiteFlame;
        private readonly Stage1BossVisualData _stage1Boss;
        private readonly TailBossVisualData _tailBoss;
        private readonly ICombatTailBossInspection _tailBossShown;
        // 1장 보스 경고가 지금 보이는 닿는 범위입니다(음파 예고 끊기 설계 WB5·WR5). 경고 표시와 같은 칸으로 자르려고 읽습니다.
        private readonly ICombatStage1BossReach _stage1Reach;
        private readonly ICharacterBufferReadSink _characters;
        private readonly SoulFieldVisualData _soulField;
        private readonly ICombatStateBufferReadSink _combat;
        private readonly CombatEnvironmentDescriptions _descriptions;
        private readonly List<(HoverPriority Priority, UIHoverContent Content)> _entries = new(4);
        private readonly StringBuilder _text = new StringBuilder(512);
        private readonly HashSet<string> _trailDescriptions = new(StringComparer.Ordinal);
        private readonly HashSet<string> _soulDescriptions = new(StringComparer.Ordinal);

        internal CombatEnvironmentText(IObjectVisualTableQuery objects, ITerrainVisualTableQuery terrains, IUnitVisualTableQuery units,
            RailwayVisualData railway, RockfallVisualData rockfall, MeteorVisualData meteor, LavaEruptionVisualData lavaEruption,
            LavaChainVisualData lavaChain, HaboobVisualData haboob, PlatformVisualData platform, WhiteFlameVisualData whiteFlame,
            Stage1BossVisualData stage1Boss, TailBossVisualData tailBoss, ICombatTailBossInspection tailBossShown, ICombatStage1BossReach stage1Reach,
            ICharacterBufferReadSink characters, ITraitVisualTableQuery traits, SoulFieldVisualData soulField, ICombatStateBufferReadSink combat,
            CombatEnvironmentDescriptions descriptions)
        {
            _objects = objects ?? throw new ArgumentNullException(nameof(objects));
            _terrains = terrains ?? throw new ArgumentNullException(nameof(terrains));
            _units = units ?? throw new ArgumentNullException(nameof(units));
            _railway = railway ?? throw new ArgumentNullException(nameof(railway));
            _rockfall = rockfall ?? throw new ArgumentNullException(nameof(rockfall));
            _lavaEruption = lavaEruption ?? throw new ArgumentNullException(nameof(lavaEruption));
            _lavaChain = lavaChain ?? throw new ArgumentNullException(nameof(lavaChain));
            _meteor = meteor ?? throw new ArgumentNullException(nameof(meteor));
            _haboob = haboob ?? throw new ArgumentNullException(nameof(haboob));
            _platform = platform ?? throw new ArgumentNullException(nameof(platform));
            _whiteFlame = whiteFlame ?? throw new ArgumentNullException(nameof(whiteFlame));
            _stage1Boss = stage1Boss ?? throw new ArgumentNullException(nameof(stage1Boss));
            _tailBoss = tailBoss ?? throw new ArgumentNullException(nameof(tailBoss));
            _tailBossShown = tailBossShown ?? throw new ArgumentNullException(nameof(tailBossShown));
            _stage1Reach = stage1Reach ?? throw new ArgumentNullException(nameof(stage1Reach));
            _characters = characters ?? throw new ArgumentNullException(nameof(characters));
            _traits = traits ?? throw new ArgumentNullException(nameof(traits));
            _soulField = soulField ?? throw new ArgumentNullException(nameof(soulField));
            _combat = combat ?? throw new ArgumentNullException(nameof(combat));
            _descriptions = descriptions ?? throw new ArgumentNullException(nameof(descriptions));
        }

        /// <summary>
        /// 같은 게시 안에서도 설명이 바뀔 수 있는 표시 값의 판 번호입니다(지금은 1장 보스 경고가 기억한 닿는 범위, 검토 M1).
        /// 호버 설명 캐시(<see cref="CombatEnvironmentHover"/>)가 열쇠에 넣어, 패턴 예보 답으로 경고 칸이 바뀌면 설명도 다시 만듭니다.
        /// </summary>
        internal int ReachVersion => _stage1Reach.Version;

        internal (UIHoverContent Primary, UIHoverContent Secondary) Build(CombatStateData state, CellCoord cell)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            _entries.Clear();
            _trailDescriptions.Clear();
            EnvironmentSemanticBindings bindings = state.EnvironmentBindings;
            IReadOnlyList<ObstacleContentProfile> obstacles = state.ObstacleContents;
            foreach (MovementTileFact source in state.Environment.Tiles)
            {
                // 이동 플랫폼은 여러 칸을 덮어 앵커 칸만으로 찾지 않습니다(기둥·플랫폼 View 계획 b.5). 문구는 플랫폼 표현 표입니다.
                if (source is MovingPlatformFact platform)
                {
                    if (CombatEnvironmentFacts.IsShown(platform) && platform.Occupies(cell))
                        AppendDescription(HoverPriority.Terrain, _platform.DisplayName, _platform.Description);
                    continue;
                }
                if (source.Cell != cell || !CombatEnvironmentFacts.IsShown(source)) continue;
                if (CombatEnvironmentFacts.IsDustScreen(source, out TraitTrailFact trail))
                {
                    var visual = _traits.GetTraitVisual(trail.Key);
                    string description = _descriptions.DustScreen(trail);
                    // 같은 완성 문구만 묶습니다. 수치가 다른 흔적은 유효 효과를 추측하지 않고 각각 표시합니다.
                    if (_trailDescriptions.Add(description))
                        AppendDescription(HoverPriority.Gimmick, visual.DisplayName, description);
                }
                else if (CombatEnvironmentFacts.IsTerrain(bindings, source.Id) && !CombatEnvironmentFacts.IsMovingPlatform(source))
                {
                    var kind = EnvironmentVisualKinds.TerrainKind(source);
                    // 외형 항목이 없는 종류(메워진 낭떠러지 — 기둥 Phase 전)는 설명하지 않습니다(기둥·플랫폼 View 계획 a.6).
                    if (!_terrains.TryGetTerrainVisual(kind, out var visual)) continue;
                    AppendDescription(HoverPriority.Terrain, visual.DisplayName, _descriptions.Terrain(kind, source));
                }
                else if (CombatEnvironmentFacts.TryGetObject(bindings, source, out ObjectSourceFact item))
                {
                    var kind = EnvironmentVisualKinds.ObjectKind(item);
                    var visual = _objects.GetObjectVisual(kind);
                    AppendDescription(HoverPriority.Object, visual.DisplayName, _descriptions.Object(kind, item));
                }
            }

            foreach (StructureCombatFacts structure in state.Structures)
            {
                if (!CombatEnvironmentFacts.TryGetObstacleAt(bindings, obstacles, structure, cell, out ObstacleContentProfile obstacle)) continue;
                var visual = _units.GetUnitVisual(structure.Definition.Key);
                AppendDescription(HoverPriority.Structure, visual.DisplayName, _descriptions.Obstacle(obstacle));
            }

            AppendSouls(cell);

            // 움직이는 토네이도는 환경 칸 목록에 없고, 덮는 칸마다 같은 설명을 보입니다(토네이도 View 설계 TN7).
            foreach (TornadoAreaFact area in state.ReadTornadoAreas(Owner.Player))
            {
                if (!ContainsCell(area.Cells, cell)) continue;
                var visual = _terrains.GetTerrainVisual(TerrainContentKind.Tornado);
                AppendDescription(HoverPriority.Gimmick, visual.DisplayName, _descriptions.Tornado(area, state.StageGimmicks));
            }

            foreach (StageGimmickState gimmick in state.Gimmicks.Entries)
            {
                // 먼지구름 칸입니다. 정적 모래폭풍(사거리 감소)과 다른 기믹이라 칸마다 자기 설명을 보입니다(하붑 View 계획 HP-11).
                if (gimmick is HaboobGimmickState haboob)
                {
                    if (ContainsCell(haboob.Cells, cell))
                        AppendDescription(HoverPriority.Gimmick, _haboob.DisplayName, _descriptions.Haboob(haboob));
                    continue;
                }
                // 메테오 경고·불길 칸입니다. 한 칸이 경고와 불길에 모두 들면 둘 다 보입니다(메테오 View 설계 MT5).
                if (gimmick is MeteorGimmickState meteor)
                {
                    AppendMeteor(meteor, state, cell);
                    continue;
                }
                if (gimmick is LavaChainGimmickState chain)
                {
                    bool isHead = cell == chain.HeadCell;
                    if (isHead || ContainsCell(chain.WarningPath, cell))
                        AppendDescription(HoverPriority.Gimmick, _lavaChain.DisplayName,
                            _descriptions.LavaChain(chain, isHead, state.StageGimmicks, state.CommandState.Turn.CompletedControllerTurnCount));
                    continue;
                }
                if (gimmick is LavaEruptionGimmickState eruption)
                {
                    if (ContainsCell(eruption.WarningCells, cell))
                        AppendDescription(HoverPriority.Gimmick, _lavaEruption.DisplayName,
                            _descriptions.LavaEruption(eruption, state.StageGimmicks, state.CommandState.Turn.CompletedControllerTurnCount));
                    continue;
                }
                // 백염 불꽃 칸입니다. 지금 칸의 불꽃 하나만 보이고, 흰·검 틀은 그 불꽃의 지금 색이 고릅니다(백염 View 계획 TP-17).
                if (gimmick is WhiteFlameGimmickState whiteFlames)
                {
                    AppendWhiteFlame(whiteFlames, cell);
                    continue;
                }
                // 낙석 경고 칸입니다. 칸은 대기 단계에 비어 있어 단계를 따로 보지 않습니다(낙석 계획 RP-10).
                if (gimmick is not RockfallGimmickState rockfall || !ContainsCell(rockfall.WarnedCells, cell)) continue;
                AppendDescription(HoverPriority.Gimmick, _rockfall.DisplayName, _descriptions.Rockfall(rockfall, state.StageGimmicks));
            }
            if (state.ReadRailwayWarningBoundary().HasValue && ContainsCell(state.RailCells, cell))
                AppendDescription(HoverPriority.Gimmick, "열차 접근", _railway.WarningDescription);
            AppendStage1Boss(state, cell);
            AppendTailBoss(cell);
            if (_entries.Count == 0) return default;
            return (_entries[0].Content, _entries.Count > 1 ? BuildSecondaryBox() : default);
        }

        private UIHoverContent BuildSecondaryBox()
        {
            UIHoverContent first = _entries[1].Content;
            if (_entries.Count == 2) return first;

            // 나머지 항목은 각각의 제목 바로 아래에 본문을 붙여 오른쪽 박스에 표시합니다.
            _text.Clear().Append(first.Description);
            for (int i = 2; i < _entries.Count; i++)
            {
                UIHoverContent entry = _entries[i].Content;
                _text.Append("\n\n<b>").Append(entry.Name).Append("</b>\n").Append(entry.Description);
            }
            return new UIHoverContent(first.Name, _text.ToString());
        }

        private void AppendMeteor(MeteorGimmickState meteor, CombatStateData state, CellCoord cell)
        {
            long completed = state.CommandState.Turn.CompletedControllerTurnCount;
            foreach (MeteorFootprint warning in meteor.Warnings)
            {
                if (!ContainsCell(warning.Cells, cell)) continue;
                AppendDescription(HoverPriority.Gimmick, _meteor.DisplayName, _descriptions.MeteorWarning(meteor, warning, state.StageGimmicks, completed));
                break;
            }
            // 겹친 불길은 Core 출처 규칙(가장 최근 충돌)과 같은 하나만 보입니다.
            MeteorFlameArea flame = meteor.FlameAt(new[] { cell });
            if (flame != null)
                AppendDescription(HoverPriority.Gimmick, _meteor.FlameDisplayName, _descriptions.MeteorFlame(meteor, flame, state.StageGimmicks, completed));
        }

        // 소울 드랍 영혼 칸입니다. 영혼 필드는 Buffer 읽기 창구에만 있고(CombatStateData 밖), 환경 호버는 재생이 끝난 뒤에만 열리므로
        // 지금 값이 영혼 표시(FieldSoulPresenter)가 그린 값과 같습니다. 소울 드랍을 여러 개 끼면 한 칸에 영혼이 여럿일 수 있어,
        // 흔적과 같이 완성 문구가 같은 영혼은 하나만 보이고 수치가 다르면 각각 보입니다.
        private void AppendSouls(CellCoord cell)
        {
            IReadOnlyList<SoulFieldFacts> souls = _combat.SoulField.Entries;
            if (souls.Count == 0) return;
            _soulDescriptions.Clear();
            for (int i = 0; i < souls.Count; i++)
            {
                if (souls[i].Cell != cell) continue;
                string description = _descriptions.Soul(souls[i]);
                if (_soulDescriptions.Add(description))
                    AppendDescription(HoverPriority.Object, _soulField.DisplayName, description);
            }
        }

        // Core는 불꽃끼리 칸이 겹치지 않게 둡니다(상태 생성자 검사). 그래서 처음 찾은 불꽃 하나입니다.
        private void AppendWhiteFlame(WhiteFlameGimmickState flames, CellCoord cell)
        {
            IReadOnlyList<WhiteFlameMember> members = flames.Flames;
            for (int i = 0; i < members.Count; i++)
            {
                if (members[i].Cell != cell) continue;
                AppendDescription(HoverPriority.Gimmick, _whiteFlame.DisplayName, _descriptions.WhiteFlame(members[i]));
                return;
            }
        }

        // 1장 보스 음파·포효 경고 칸입니다(1장 보스 설계 SW7, 계획 Td.1). 칸 판정은 경고 표시와 같은 규칙(CombatStage1BossCells), 수치는 그 보스의 Core 특성 설정입니다.
        // 두 경고 모두 경고 표시가 지금 보이는 닿는 범위로 자릅니다(음파 예고 끊기 설계 WB5·WR5) — 막힌 칸과 그 너머는 설명하지 않습니다.
        // 한 칸이 음파 열과 포효 부채꼴에 모두 들면 둘 다 보입니다. 보스가 필드에 없으면(죽음 — Core가 예약을 비움) 설명하지 않습니다.
        private void AppendStage1Boss(CombatStateData state, CellCoord cell)
        {
            // 같은 우선순위에서는 추가한 순서대로 보이므로 포효를 먼저 넣습니다.
            Stage1RoarReservation roar = state.Stage1Pattern?.Roar;
            if (roar != null && CombatStage1BossCells.IsRoarCell(roar, _stage1Reach.RoarReachFor(roar), cell) && TryGetBoss(roar.BossId, out CharacterData roarBoss))
                AppendDescription(HoverPriority.BossPattern, _stage1Boss.RoarDisplayName, _descriptions.Stage1Roar(HoverFactOf(state, roarBoss)));

            SoundWaveReservation wave = state.SoundWave;
            if (wave != null && TryGetBoss(wave.BossId, out CharacterData waveBoss) &&
                CombatStage1BossCells.IsWaveCell(wave, _stage1Reach.WaveReachFor(wave), cell, waveBoss.OccupiedCells ?? Array.Empty<CellCoord>()))
                AppendDescription(HoverPriority.BossPattern, _stage1Boss.WaveDisplayName, _descriptions.Stage1Wave(HoverFactOf(state, waveBoss)));
        }

        // 2장 꼬리 보스 지형 분쇄 경고 칸(가운데·둘레)과 드러난 꼬리 칸입니다(꼬리 보스 View 계획 Te.1). 칸은 꼬리 보스 표시가 마지막으로 그린 Core 표시 사실을
        // 그대로 읽고(다시 만들지 않음 — 묶음 끝 검토 L3, 호버는 결과 사이에만 열려 같은 게시의 값), 수치는 그 표시 사실의 지형 분쇄 값입니다.
        // 패턴이 없거나 끝났으면 표시 사실이 없어 설명하지 않습니다.
        // 보스 격파 목표 칸의 패턴 설명(patternDescription)은 보스 패턴 정보창 설계(2026-11-23 BI)가 맡아 여기서 하지 않습니다.
        private void AppendTailBoss(CellCoord cell)
        {
            TailBossPresentation tail = _tailBossShown.Shown;
            if (tail == null || tail.Phase == TailBossPatternPhase.Finished) return;
            if (tail.WarningCenter is CellCoord center && (center == cell || ContainsCell(tail.WarningFireCells, cell)) &&
                TryGetShatterFacts(tail, out TerrainShatterPatternFacts shatter))
                AppendDescription(HoverPriority.BossPattern, _tailBoss.WarningDisplayName, _descriptions.TailShatterWarning(shatter));
            if (tail.TailCell == cell)
                AppendDescription(HoverPriority.BossPattern, _tailBoss.TailDisplayName, _descriptions.TailCell(tail));
        }

        private static bool TryGetShatterFacts(TailBossPresentation tail, out TerrainShatterPatternFacts shatter)
        {
            IReadOnlyList<BossPatternFacts> patterns = tail.Patterns;
            for (int i = 0; i < patterns.Count; i++)
            {
                if (patterns[i] is not TerrainShatterPatternFacts found) continue;
                shatter = found;
                return true;
            }
            shatter = null;
            return false;
        }

        // 경고 표시가 보스로 보는 것과 같은 판정입니다(CombatStage1BossCells.IsOnFieldAlive).
        private bool TryGetBoss(EntityId id, out CharacterData boss) =>
            _characters.TryGet(id, out boss) && CombatStage1BossCells.IsOnFieldAlive(boss);

        private static CombatStage1BossHoverFact HoverFactOf(CombatStateData state, CharacterData boss) =>
            new(state.TraitSettings.For(boss.ToFacts()));

        private void AppendDescription(HoverPriority priority, string name, string description)
        {
            // 빈 설명은 정상 입력이며, 다른 문구로 대체하거나 패널을 열지 않습니다.
            if (string.IsNullOrWhiteSpace(description)) return;
            int index = _entries.Count;
            while (index > 0 && (int)_entries[index - 1].Priority > (int)priority) index--;
            _entries.Insert(index, (priority, new UIHoverContent(name ?? string.Empty, description)));
        }

        private static bool ContainsCell(IReadOnlyList<CellCoord> values, CellCoord cell)
        {
            for (int i = 0; i < values.Count; i++) if (values[i] == cell) return true;
            return false;
        }
    }
}
