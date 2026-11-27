using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Artifact.Item;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Artifact;
using ProjectL.Systems.RuntimeSystem.Common.Descriptions;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.ArtifactPopup
{
    /// <summary>스냅샷 변경을 감지하고 View DB 외형을 표시 값으로 바꿔 3D와 UI에 전달합니다.</summary>
    internal sealed class ArtifactBoardRefresher
    {
        private readonly IArtifactBufferReadSink _board;
        private readonly Func<int, ArtifactViewData> _findVisual;
        private readonly IArtifactPopupPresenter _presenter;
        private readonly IArtifactPopupDisplay _screen;
        private readonly ArtifactPopupStatus _status;
        private readonly Dictionary<int, (ArtifactViewData Data, string Description)> _visuals = new();
        private ArtifactBufferSnapshot _drawn;
        // 보드가 바뀌기 직전에 끌기를 취소하는 콜백입니다. 늘 넘기므로 필수 인자입니다(로비 리팩토링 2차 설계 N-25).
        private readonly Action _beforeBoardChange;

        internal ArtifactBoardRefresher(IArtifactBufferReadSink board,
            Func<int, ArtifactViewData> findVisual, IArtifactPopupPresenter presenter,
            IArtifactPopupDisplay screen, ArtifactPopupStatus status, Action beforeBoardChange)
        {
            _board = board ?? throw new ArgumentNullException(nameof(board));
            _findVisual = findVisual ?? throw new ArgumentNullException(nameof(findVisual));
            _presenter = presenter ?? throw new ArgumentNullException(nameof(presenter));
            _screen = screen ?? throw new ArgumentNullException(nameof(screen));
            _status = status ?? throw new ArgumentNullException(nameof(status));
            _beforeBoardChange = beforeBoardChange ?? throw new ArgumentNullException(nameof(beforeBoardChange));
        }

        internal void Reset() => _drawn = null;

        internal void Refresh()
        {
            ArtifactBufferSnapshot current = _board.Current;
            if (!ReferenceEquals(current, _drawn))
            {
                _beforeBoardChange();
                _visuals.Clear();
                if (!current.IsInitialized)
                {
                    _presenter.ClearBoard();
                    _screen.RenderPool(Array.Empty<ArtifactPoolItemContent>());
                }
                else
                {
                    ArtifactPopupItem[] placed = ToItems(current.PlacedItems);
                    ArtifactPopupItem[] pool = ToItems(current.PoolItems);
                    _presenter.Render(new ArtifactPopupBoard(current.BoardWidth, current.BoardHeight, placed, pool));
                    var poolContent = new ArtifactPoolItemContent[current.PoolItems.Count];
                    for (int i = 0; i < poolContent.Length; i++)
                    {
                        ArtifactData item = current.PoolItems[i];
                        var visual = Visual(item.ArtifactId);
                        poolContent[i] = new ArtifactPoolItemContent(item.ArtifactId, item.InstanceId, item.Cells,
                            visual.Data.DisplayName, visual.Description, visual.Data.Icon);
                    }
                    _screen.RenderPool(poolContent);
                }
                _drawn = current;
                _status.SetWaiting(!current.IsInitialized);
            }
        }

        internal void ShowDetail(int artifactId)
        {
            var visual = Visual(artifactId);
            _screen.ShowDetail(visual.Data.DisplayName, visual.Description);
        }

        internal void ClearDetail() => _screen.ShowDetail(string.Empty, string.Empty);

        /// <summary>외형의 모델 프리팹입니다. 외형 표의 필수 칸이라 DB를 만들 때 검사가 끝났습니다.</summary>
        internal GameObject GetModel(int artifactId) => Visual(artifactId).Data.Prefab;

        internal Rotation4 GetInitialPlacementRotation(int artifactId) => Visual(artifactId).Data.InitialPlacementRotation;

        /// <summary>외형의 Idle·Drop·드롭 이펙트 연출입니다. 없으면 null입니다(드래그 모델의 Idle에 씀, 계획 b.5).</summary>
        internal ArtifactPresentationData GetPresentation(int artifactId) => Visual(artifactId).Data.Presentation;

        private (ArtifactViewData Data, string Description) Visual(int artifactId)
        {
            if (_visuals.TryGetValue(artifactId, out var visual)) return visual;
            ArtifactViewData data = _findVisual(artifactId);
            var template = new DescriptionTemplate<ArtifactBufferSnapshot>($"ArtifactVisual.{artifactId}.Description",
                data.Description, Amount("인원차당공격력", "last-stand"), Amount("회복량", "stage_clear_heal"),
                Amount("반사피해량", "night_reflect_damage"));
            visual = (data, template.Format(_board.Current));
            _visuals.Add(artifactId, visual);
            return visual;

            DescriptionToken<ArtifactBufferSnapshot> Amount(string token, string entryId) =>
                new(token, board => (decimal)(double)board.GetEffectAmount(artifactId, entryId));
        }

        private ArtifactPopupItem[] ToItems(IReadOnlyList<ArtifactData> source)
        {
            var items = new ArtifactPopupItem[source.Count];
            for (int i = 0; i < items.Length; i++)
            {
                ArtifactData item = source[i];
                ArtifactViewData visual = Visual(item.ArtifactId).Data;
                items[i] = new ArtifactPopupItem(item.InstanceId, item.Cells, visual.Prefab, item.Rotation, visual.Presentation);
            }
            return items;
        }
    }
}
