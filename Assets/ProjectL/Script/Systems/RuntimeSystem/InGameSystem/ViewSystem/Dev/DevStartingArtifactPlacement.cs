#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.Text;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Artifact;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.ArtifactSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Dev
{
    /// <summary>
    /// 개발 진입의 시작 아티팩트를 Core 공개 배치(<see cref="IArtifactEditingService.Place"/>)로 아티팩트 보드에 놓습니다.
    /// 전투는 보드에 놓인 아티팩트의 효과만 읽으므로, 놓는 것이 곧 효과를 켜는 것입니다.
    /// </summary>
    /// <remarks>
    /// 자리는 아티팩트마다 회전 R0 → R90 → R180 → R270, 그 안에서 아래 줄부터 왼쪽 칸부터 처음으로 Core가 받아 준 곳입니다.
    /// 지금 효과는 보드 위치와 무관해 자리를 고르게 하지 않습니다. 배치 가능 판정(경계·겹침·보유)은 모두 Core가 하고,
    /// 여기서는 자리 때문인 거절(보드 밖·겹침)만 다음 자리로 넘기고 그 밖의 거절은 예외로 바꿉니다.
    /// 거절 앞에서 이미 놓인 아티팩트는 되돌리지 않습니다(시작 아이템과 같음, 다시 시작은 새 런타임).
    /// 보드는 부트 때 한 번 준비되고 새 Run이 다시 만들지 않으므로, 부르는 시점은 보드 준비 뒤 아무 때나 됩니다(GameBootstrap이 정함).
    /// </remarks>
    internal static class DevStartingArtifactPlacement
    {
        private static readonly Rotation4[] Rotations = { Rotation4.R0, Rotation4.R90, Rotation4.R180, Rotation4.R270 };

        /// <summary>
        /// 목록 순서대로 놓고, 놓은 자리를 로그 한 줄로 돌려줍니다. 목록이 비면 아무것도 부르지 않고 null입니다.
        /// 거절이면 줄·아티팩트 ID·사유를 담은 예외를 던지고 남은 줄은 놓지 않습니다.
        /// </summary>
        internal static string Apply(IArtifactEditingService artifacts, IArtifactBufferReadSink board,
            IArtifactEditResultReadSink results, IReadOnlyList<int> artifactIds)
        {
            if (artifacts == null) throw new ArgumentNullException(nameof(artifacts));
            if (board == null) throw new ArgumentNullException(nameof(board));
            if (results == null) throw new ArgumentNullException(nameof(results));
            if (artifactIds == null) throw new ArgumentNullException(nameof(artifactIds));
            if (artifactIds.Count == 0)
                return null;
            if (!board.Current.IsInitialized)
                throw new InvalidOperationException("[DevStartingArtifacts] 아티팩트 보드가 준비되기 전에는 시작 아티팩트를 놓을 수 없습니다.");

            var log = new StringBuilder();
            for (int i = 0; i < artifactIds.Count; i++)
            {
                if (i > 0) log.Append(", ");
                log.Append(PlaceFirstFit(artifacts, board, results, artifactIds[i], i + 1));
            }
            return log.Append(" (보드 ").Append(board.Current.BoardWidth).Append('×')
                .Append(board.Current.BoardHeight).Append(')').ToString();
        }

        private static string PlaceFirstFit(IArtifactEditingService artifacts, IArtifactBufferReadSink board,
            IArtifactEditResultReadSink results, int artifactId, int line)
        {
            int width = board.Current.BoardWidth;
            int height = board.Current.BoardHeight;
            foreach (Rotation4 rotation in Rotations)
            {
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        var anchor = new CellCoord(x, y);
                        artifacts.Place(artifactId, anchor, rotation);
                        ArtifactActionResult result = results.LastEditResult
                            ?? throw new InvalidOperationException(
                                $"[DevStartingArtifacts] 아티팩트 배치가 결과를 남기지 않았습니다. 줄 {line}, ID {artifactId}");
                        if (result.Succeeded)
                            return $"{artifactId}@({x},{y}) {rotation}";
                        if (result.FailureReason == ArtifactActionFailureReason.OutOfBounds ||
                            result.FailureReason == ArtifactActionFailureReason.CellOccupied)
                            continue;
                        throw new InvalidOperationException(
                            $"[DevStartingArtifacts] 개발 시작 아티팩트 배치가 거절됐습니다. 줄 {line}, ID {artifactId}, 사유 {result.FailureReason}");
                    }
                }
            }
            throw new InvalidOperationException(
                $"[DevStartingArtifacts] 아티팩트 보드에 놓을 자리가 없습니다. 줄 {line}, ID {artifactId}, 보드 {width}×{height}. 목록을 줄이세요.");
        }
    }
}
#endif
