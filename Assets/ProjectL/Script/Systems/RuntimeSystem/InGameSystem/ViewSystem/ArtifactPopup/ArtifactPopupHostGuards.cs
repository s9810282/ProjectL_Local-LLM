using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Artifact.Item;
using ProjectL.Systems.RuntimeSystem.BufferSystems.ArtifactView;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Artifact;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Common;
using UnityEngine;

// 아티팩트 팝업 컨트롤러가 공유 장면(입력 Buffer·3D 보드·UI)을 "현재 호스트만" 쥐게 하는 감싸개 넷입니다.
// 정책은 IPopupViewHost 한 곳에 적혀 있습니다. 감싼 계약에 멤버가 생길 때만 이 파일이 바뀝니다(로비 리팩토링 3차 설계 LR3-2).
namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.ArtifactPopup
{
    /// <summary>정리 중 재진입한 새 연결의 공유 입력을 보존합니다.</summary>
    internal sealed class OwnedArtifactWriter : IArtifactViewBufferWriteSink
    {
        private readonly IArtifactViewBufferWriteSink _writer;
        private readonly IPopupViewHost _host;

        internal OwnedArtifactWriter(IArtifactViewBufferWriteSink writer, IPopupViewHost host)
        {
            _writer = writer ?? throw new ArgumentNullException(nameof(writer));
            _host = host ?? throw new ArgumentNullException(nameof(host));
        }

        public int Submit(ArtifactViewCommandData command) => _host.IsCurrent ? _writer.Submit(command) : 0;
        public int SetPreview(ArtifactViewPreviewData preview) => _host.IsCurrent ? _writer.SetPreview(preview) : 0;

        public void ClearPreview()
        {
            if (_host.IsCurrent) _writer.ClearPreview();
        }

        public void RemoveCommandsThrough(int number)
        {
            if (_host.IsCurrent) _writer.RemoveCommandsThrough(number);
        }

        public void Clear()
        {
            if (_host.IsCurrent) _writer.Clear();
        }
    }

    /// <summary>이전 연결의 드래그 정리가 새 표시를 변경하지 않도록 합니다.</summary>
    internal sealed class OwnedArtifactPresenter : IArtifactPopupPresenter, IArtifactDragPresenter, IArtifactDropPresentation
    {
        private readonly IArtifactPopupPresenter _boardPresenter;
        private readonly IArtifactDragPresenter _presenter;
        private readonly IArtifactDropPresentation _drop;
        private readonly IPopupViewHost _host;

        internal OwnedArtifactPresenter(IArtifactPopupPresenter boardPresenter, IArtifactDragPresenter presenter,
            IArtifactDropPresentation drop, IPopupViewHost host)
        {
            _boardPresenter = boardPresenter ?? throw new ArgumentNullException(nameof(boardPresenter));
            _presenter = presenter ?? throw new ArgumentNullException(nameof(presenter));
            _drop = drop ?? throw new ArgumentNullException(nameof(drop));
            _host = host ?? throw new ArgumentNullException(nameof(host));
        }

        public void PlayDrop(int instanceId)
        {
            if (_host.IsCurrent) _drop.PlayDrop(instanceId);
        }

        public void Show()
        {
            if (_host.IsCurrent) _boardPresenter.Show();
        }

        public void Hide()
        {
            if (_host.IsCurrent) _boardPresenter.Hide();
        }

        public void Render(ArtifactPopupBoard board)
        {
            if (_host.IsCurrent) _boardPresenter.Render(board);
        }

        public void ClearBoard()
        {
            if (_host.IsCurrent) _boardPresenter.ClearBoard();
        }

        public void Tick()
        {
            if (_host.IsCurrent) _boardPresenter.Tick();
        }

        public void BeginDrag(GameObject prefab, ArtifactPresentationData presentation, int instanceId, bool placed)
        {
            if (_host.IsCurrent) _presenter.BeginDrag(prefab, presentation, instanceId, placed);
        }

        public void MoveDragPivot(Vector3? localPosition, Rotation4 rotation)
        {
            if (_host.IsCurrent) _presenter.MoveDragPivot(localPosition, rotation);
        }

        public void ClearPreview()
        {
            if (_host.IsCurrent) _presenter.ClearPreview();
        }

        public void ShowPreview(ArtifactPlacementPreview preview, int width, int height)
        {
            if (_host.IsCurrent) _presenter.ShowPreview(preview, width, height);
        }

        public void EndDrag()
        {
            if (_host.IsCurrent) _presenter.EndDrag();
        }
    }

    /// <summary>공유 화면 콜백 뒤에도 현재 호스트만 표시 값을 갱신합니다.</summary>
    internal sealed class OwnedArtifactDisplay : IArtifactPopupDisplay
    {
        private readonly IArtifactPopupDisplay _screen;
        private readonly IPopupViewHost _host;

        internal OwnedArtifactDisplay(IArtifactPopupDisplay screen, IPopupViewHost host)
        {
            _screen = screen ?? throw new ArgumentNullException(nameof(screen));
            _host = host ?? throw new ArgumentNullException(nameof(host));
        }

        public void RenderPool(IReadOnlyList<ArtifactPoolItemContent> items)
        {
            if (_host.IsCurrent) _screen.RenderPool(items);
        }

        public void ShowStatus(string message)
        {
            if (_host.IsCurrent) _screen.ShowStatus(message);
        }

        public void ShowDetail(string name, string description)
        {
            if (_host.IsCurrent) _screen.ShowDetail(name, description);
        }
    }

    /// <summary>
    /// 현재 호스트만 공유 화면의 닫기 연결·닫기 허용을 바꿉니다. 화면 ID·열림 상태와 알림은 그대로 전달합니다.
    /// </summary>
    internal sealed class OwnedArtifactLifetime : IArtifactPopupLifetime
    {
        private readonly IArtifactPopupLifetime _screen;
        private readonly IPopupViewHost _host;

        internal OwnedArtifactLifetime(IArtifactPopupLifetime screen, IPopupViewHost host)
        {
            _screen = screen ?? throw new ArgumentNullException(nameof(screen));
            _host = host ?? throw new ArgumentNullException(nameof(host));
        }

        public UIId ID => _screen.ID;

        public event Action<bool> OpenStateChanged
        {
            add => _screen.OpenStateChanged += value;
            remove => _screen.OpenStateChanged -= value;
        }

        public bool IsOpen => _screen.IsOpen;

        public void BindClose(IArtifactPopupCloseReceiver receiver)
        {
            if (_host.IsCurrent) _screen.BindClose(receiver);
        }

        public void SetCanClose(bool value)
        {
            if (_host.IsCurrent) _screen.SetCanClose(value);
        }
    }
}
