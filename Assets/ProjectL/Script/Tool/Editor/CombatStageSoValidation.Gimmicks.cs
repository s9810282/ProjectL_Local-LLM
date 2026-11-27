using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using UnityEditor;
using UnityEngine;
using CellCoord = ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common.CellCoord;

namespace ProjectL.Tool.Editor
{
    internal static partial class CombatStageSoValidation
    {
        // 잘못된 값은 기믹 이름과 함께 한 번 보고하고 검사 복제본에서만 끕니다.
        // 유효한 기믹과 기존 전투 배치의 실제 SO GetData 검사가 계속 실행됩니다.
        private static void CheckChapterGimmickValuesOnCopy(CombatStageSoDocument document, UnityEngine.Object combatCopy, List<CombatStageSoIssue> issues)
        {
            using var copy = new SerializedObject(combatCopy);
            void Check(string field, string label, bool enabled, Action validate)
            {
                if (!enabled) return;
                try { validate(); }
                catch (ArgumentException exception)
                {
                    issues.Add(new CombatStageSoIssue(label + " 설정: " + exception.Message));
                    CombatStageSoAssets.DisableChapterGimmickOnCopy(copy, field);
                }
            }

            var meteor = document.meteor;
            Check(nameof(document.meteor), "메테오", meteor.enabled, () => new MeteorGimmickSpec(meteor.cycleControllerTurns,
                meteor.warningLeadControllerTurns, meteor.minimumMeteorCount, meteor.maximumMeteorCount, meteor.footprintSideLength,
                meteor.maximumHealthDamagePercent, meteor.fireAffectedSideStarts, meteor.flameControllerTurns));
            var chain = document.lavaChain;
            Check(nameof(document.lavaChain), "용암 사슬", chain.enabled, () => new LavaChainGimmickSpec(
                new CellCoord(chain.initialHeadCell.x, chain.initialHeadCell.y), chain.cycleControllerTurns, chain.warningLeadControllerTurns, chain.pushDistance));
            var eruption = document.lavaEruption;
            Check(nameof(document.lavaEruption), "용암 분출", eruption.enabled, () => new LavaEruptionGimmickSpec(eruption.cycleControllerTurns,
                eruption.warningLeadControllerTurns, eruption.minimumCrossCount, eruption.maximumCrossCount, eruption.landingRadius,
                eruption.maximumHealthLossPercent, eruption.attackMultiplierPercent, eruption.attackWindowOwnTurns));
            var flame = document.whiteFlame;
            Check(nameof(document.whiteFlame), "백염", flame.enabled, () => ValidateFlameInput(flame.flameCount, flame.startingCells));
            if (copy.hasModifiedProperties) copy.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ValidateFlameInput(int flameCount, IReadOnlyList<Vector2Int> cells) =>
            new WhiteFlameGimmickSpec(flameCount, cells.Select(cell => new CellCoord(cell.x, cell.y)).ToArray());

        internal static CombatStageSoIssue CheckLavaChainStart(CombatStageSoDocument document, CombatStageSoGrid grid, Vector2Int cell)
        {
            try
            {
                if (grid == null) return new CombatStageSoIssue("사슬 머리를 검사할 필드가 없습니다.");
                var board = StartBoard.FromWorkingCopy(document, grid);
                var issue = board.CheckCell(cell, whiteFlame: false);
                if (issue != null) return issue;
                // 백염 초기화 때 먼저 놓인 사슬 머리가 이 칸을 막습니다. 머리를 옮기는 편에서도 같은 겹침을 알립니다.
                return document.whiteFlame.enabled && document.whiteFlame.startingCells.Contains(cell)
                    ? ChainAndFlameOverlap(cell) : null;
            }
            catch (Exception exception) { return new CombatStageSoIssue("사슬 머리 검사: " + exception.Message, cell); }
        }

        internal static CombatStageSoIssue CheckWhiteFlameStarts(CombatStageSoDocument document, CombatStageSoGrid grid,
            int flameCount, IReadOnlyList<Vector2Int> cells)
        {
            try
            {
                // 개수·중복 규칙의 원본은 Core Spec입니다. 빈 목록은 무작위 모드입니다.
                ValidateFlameInput(flameCount, cells);
                if (cells.Count == 0) return null;
                if (grid == null) return new CombatStageSoIssue("백염 시작 칸을 검사할 필드가 없습니다.");
                var board = StartBoard.FromWorkingCopy(document, grid);
                foreach (var cell in cells)
                {
                    var issue = CheckFlameCell(board, document, cell);
                    if (issue != null) return issue;
                }
                return null;
            }
            catch (Exception exception) { return new CombatStageSoIssue("백염 시작 칸 검사: " + exception.Message); }
        }

        // 검사·저장·복제는 원본 SO에 쓰기 전에 동일한 판정을 임시 복제본의 실제 필드·호환 배치에 적용합니다.
        internal static void CheckGimmickStarts(CombatStageSoDocument document, CombatStageSoGrid grid,
            HashSet<Vector2Int> walls, HashSet<Vector2Int> cliffs, List<CombatStageSoPlaced> placed, HashSet<Vector2Int> platforms,
            List<CombatStageSoIssue> issues)
        {
            var board = new StartBoard(grid, walls, cliffs, placed, platforms);
            if (document.lavaChain.enabled)
            {
                var issue = board.CheckCell(document.lavaChain.initialHeadCell, whiteFlame: false);
                if (issue != null) issues.Add(issue);
            }
            if (!document.whiteFlame.enabled) return;
            foreach (var cell in document.whiteFlame.startingCells)
            {
                var issue = CheckFlameCell(board, document, cell);
                if (issue != null) issues.Add(issue);
            }
        }

        private static CombatStageSoIssue ChainAndFlameOverlap(Vector2Int cell) =>
            new CombatStageSoIssue($"용암 사슬 머리와 백염 시작 칸이 겹칩니다 ({cell.x}, {cell.y}).", cell);

        private static CombatStageSoIssue CheckFlameCell(StartBoard board, CombatStageSoDocument document, Vector2Int cell) =>
            document.lavaChain.enabled && document.lavaChain.initialHeadCell == cell ? ChainAndFlameOverlap(cell) : board.CheckCell(cell, whiteFlame: true);

        // Core의 CellEnvironmentQuery.ValidateInitialPlacement와 WhiteFlameMovement.Board가 확정 입력으로 막는 칸만 봅니다.
        // 최초 무작위 위치·꼬리 개체 등 전투 준비가 정하는 점유는 추측하지 않습니다.
        private readonly struct StartBoard
        {
            private readonly CombatStageSoGrid _grid;
            private readonly HashSet<Vector2Int> _walls, _cliffs, _platforms;
            private readonly List<CombatStageSoPlaced> _placed;

            internal StartBoard(CombatStageSoGrid grid, HashSet<Vector2Int> walls, HashSet<Vector2Int> cliffs,
                List<CombatStageSoPlaced> placed, HashSet<Vector2Int> platforms)
            {
                _grid = grid; _walls = walls; _cliffs = cliffs; _placed = placed; _platforms = platforms;
            }

            internal static StartBoard FromWorkingCopy(CombatStageSoDocument document, CombatStageSoGrid grid)
            {
                var (walls, cliffs) = CombatStageSoAssets.FixedTerrainCells(document, CombatStageSoAssets.Load(document.combatGuid));
                var platforms = new HashSet<Vector2Int>(document.platforms.SelectMany(platform => platform.InitialCells()));
                return new StartBoard(grid, walls, cliffs, document.Placements(grid), platforms);
            }

            internal CombatStageSoIssue CheckCell(Vector2Int cell, bool whiteFlame)
            {
                string reason = null;
                if (!_grid.Contains(cell)) reason = "필드 범위 밖입니다";
                else if (_walls.Contains(cell)) reason = "벽이 있습니다";
                else if (whiteFlame && _platforms.Contains(cell)) reason = "이동 플랫폼이 있습니다";
                else if (_cliffs.Contains(cell) && (whiteFlame || !_platforms.Contains(cell))) reason = "낭떠러지가 있습니다";
                else
                {
                    foreach (var item in _placed)
                    {
                        // 장애물도 Core에서 구조물 점유입니다. 일반 캐릭터는 백염과 같은 칸에 있을 수 있습니다.
                        if (item.Layer != CombatStageSoLayer.Structure && item.Layer != CombatStageSoLayer.Headquarters &&
                            item.Layer != CombatStageSoLayer.Obstacle && (whiteFlame || item.Layer != CombatStageSoLayer.Unit)) continue;
                        if (!item.Cells.Contains(cell)) continue;
                        reason = $"{CombatStageSoDocument.LayerName(item.Layer)} 배치와 겹칩니다";
                        break;
                    }
                }
                string label = whiteFlame ? "백염 시작 칸" : "용암 사슬 머리";
                return reason == null ? null : new CombatStageSoIssue($"{label} ({cell.x}, {cell.y}): {reason}.", cell);
            }
        }
    }
}
