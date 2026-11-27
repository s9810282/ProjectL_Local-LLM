using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Artifact.Item;
using UnityEngine;
using UnityEngine.Serialization;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Artifact;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.ArtifactPopup
{
    /// <summary>
    /// 아티팩트 팝업의 3D 보드·모델·드래그 프리뷰를 그립니다. DB·Buffer 조회는 시스템이 맡습니다.
    /// </summary>
    /// <remarks>
    /// <para>UI 목록·버튼·문구는 현강 UI 구조의 <c>ArtifactPopupUI</c>가 맡습니다.</para>
    /// <para>
    /// 판에 놓인 모델은 배치 모델 보관부(<see cref="ArtifactPlacedModels"/>), 끄는 모델은 드래그 표시(<see cref="ArtifactDragDisplay"/>)가 들고,
    /// 둘 다 모델 풀(<see cref="ArtifactModelPool"/>)로 빌립니다. 이 뷰는 바닥·표시 켜고 끄기·씬 루트와 위임만 맡습니다(아티팩트 Drop·Idle 계획 TP-17).
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class ArtifactPopupView : MonoBehaviour, IArtifactPopupPresenter, IArtifactDragPresenter, IArtifactDropPresentation
    {
        [SerializeField] private Transform worldRoot;
        // 팝업 동안 숨길 로비 공간 루트입니다. 저작 칸을 두지 않고 로비 연결이 Configure 때 넘깁니다(로비 리팩토링 2차 설계 M-12).
        private GameObject _lobbyRoot;
        // 보드 전체 바닥 모델 하나입니다. 옛 이름 cellPrefab의 씬 값을 그대로 읽습니다(로비 리팩토링 2차 설계 N-67).
        [FormerlySerializedAs("cellPrefab")]
        [SerializeField] private GameObject floorPrefab;
        private Transform _storage;
        private ArtifactPopupConfigData _config;
        private bool _suppressedLobby;
        private ArtifactBoardMapper _mapper;
        private ArtifactDragDisplay _drag;
        // 판 모델과 바닥을 빌리는 풀입니다. 드래그 표시는 자기 풀을 따로 씁니다(계획 TP-14).
        private ArtifactModelPool _boardModels;
        private ArtifactPlacedModels _placed;
        // 바닥은 표시 수명당 하나입니다. 보드가 바뀌어도 다시 빌리지 않고 ClearBoard에서만 돌려놓습니다(설계 §6).
        private GameObject _floor;
        // 드롭 연출입니다. 드래그 표시처럼 Configure에서 한 번 만듭니다(계획 TP-7).
        private ArtifactDropPresentation _dropPresentation;
        private ArtifactDropEffects _dropEffects;
        internal Transform WorldRoot => worldRoot;

        /// <param name="dropEffects">드롭 이펙트 창구입니다. 로비 시스템이 런타임 수명으로 한 번 만든 것이라 연결이 바뀌어도 같은 객체입니다.</param>
        internal void Configure(ArtifactPopupConfigData config, GameObject lobbyRoot, ArtifactDropEffects dropEffects)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (dropEffects == null) throw new ArgumentNullException(nameof(dropEffects));
            if (_config != null && !ReferenceEquals(_config, config))
                throw new InvalidOperationException("[ArtifactPopupView] 표시 설정은 실행 중 바뀌지 않아야 합니다.");
            if (_dropEffects != null && !ReferenceEquals(_dropEffects, dropEffects))
                throw new InvalidOperationException("[ArtifactPopupView] 드롭 이펙트 창구는 실행 중 바뀌지 않아야 합니다.");
            _config = config;
            _dropEffects = dropEffects;
            _lobbyRoot = lobbyRoot != null ? lobbyRoot : throw new ArgumentNullException(nameof(lobbyRoot));
            if (transform.IsChildOf(lobbyRoot.transform))
                throw new InvalidOperationException("[ArtifactPopupView] 팝업 표시는 숨기는 로비 공간 루트 밖에 있어야 합니다.");
            // 보드 좌표 변환기는 여기서 하나만 만들고 드래그 표시·포인터 판정이 함께 씁니다. 드래그 표시도 이 입구 하나에서 준비합니다
            // (로비 리팩토링 2차 설계 N-02·N-03). 설정은 실행 중 DB 값 하나라 연결이 바뀌어도 같은 객체입니다.
            _mapper ??= new ArtifactBoardMapper(worldRoot, config);
            // 풀 저장소는 조회 멤버가 아니라 이 준비 입구에서 만듭니다(N-64).
            if (_storage == null) _storage = CreateStorage();
            _drag ??= new ArtifactDragDisplay(worldRoot, _storage, config, _mapper);
            _boardModels ??= new ArtifactModelPool(_storage, 0);
            _placed ??= new ArtifactPlacedModels(_boardModels, worldRoot, _mapper);
            _dropPresentation ??= new ArtifactDropPresentation(_placed, dropEffects);
        }
        /// <summary>보드 칸 ↔ 위치 변환기입니다. <see cref="Configure"/> 뒤에만 있습니다.</summary>
        internal ArtifactBoardMapper BoardMapper => _mapper
            ?? throw new InvalidOperationException("[ArtifactPopupView] Configure 전에는 보드 변환기가 없습니다.");
        private ArtifactDragDisplay Drag => _drag
            ?? throw new InvalidOperationException("[ArtifactPopupView] Configure 전에는 드래그 표시가 없습니다.");
        private ArtifactPlacedModels Placed => _placed
            ?? throw new InvalidOperationException("[ArtifactPopupView] Configure 전에는 배치 모델 보관부가 없습니다.");
        // 드래그 계약은 명시적 구현 한 방식으로 둡니다(N-68). 숨김이 함께 쓰는 EndDrag만 private 본문을 둡니다.
        void IArtifactDragPresenter.BeginDrag(GameObject prefab, ArtifactPresentationData presentation, int instanceId, bool placed)
        {
            Drag.Begin(prefab, presentation);
            if (!placed) return;
            // 판의 모델을 다시 집으면 그 Drop과 안 낸 이펙트를 취소합니다. 이미 낸 이펙트는 제자리에서 끝납니다(설계 §4).
            _dropPresentation?.Cancel(instanceId);
            Placed.Hide(instanceId);
        }
        void IArtifactDropPresentation.PlayDrop(int instanceId) =>
            (_dropPresentation ?? throw new InvalidOperationException("[ArtifactPopupView] Configure 전에는 드롭 연출이 없습니다."))
                .PlayDrop(instanceId);
        void IArtifactDragPresenter.MoveDragPivot(Vector3? localPosition, Rotation4 rotation) =>
            Drag.MovePivot(localPosition, rotation);
        void IArtifactDragPresenter.ClearPreview() => Drag.ClearPreview();
        void IArtifactDragPresenter.ShowPreview(ArtifactPlacementPreview preview, int width, int height)
            => Drag.Show(preview, width, height);
        void IArtifactDragPresenter.EndDrag() => EndDrag();
        private void EndDrag()
        {
            // 숨김은 Configure 전(정리 중)에도 불릴 수 있어 드래그 표시·보관부가 없으면 건너뜁니다.
            _drag?.Hide();
            _placed?.ShowAll();
        }
        internal void Validate()
        {
            if (worldRoot == null || floorPrefab == null)
                throw new InvalidOperationException("[ArtifactPopupView] worldRoot와 바닥 프리팹(floorPrefab) 참조가 필요합니다.");
            if (transform.IsChildOf(worldRoot))
                throw new InvalidOperationException("[ArtifactPopupView] 팝업 표시는 숨기는 보드 루트(worldRoot) 밖에 있어야 합니다.");
        }
        public void Show()
        {
            worldRoot.gameObject.SetActive(true);
            if (_lobbyRoot == null) throw new InvalidOperationException("[ArtifactPopupView] Configure 전에는 표시할 수 없습니다.");
            if (!_suppressedLobby && _lobbyRoot.activeSelf)
            {
                _suppressedLobby = true;
                _lobbyRoot.SetActive(false);
            }
        }
        public void Hide()
        {
            try
            {
                // 안 낸 드롭 이펙트를 버리고 낸 이펙트를 거둔 뒤 모델을 돌려놓습니다. 나중에 몰아서 내지 않습니다(설계 §4).
                _dropPresentation?.CancelAll();
                EndDrag();
                ClearBoard();
            }
            finally
            {
                if (worldRoot != null) worldRoot.gameObject.SetActive(false);
                if (_suppressedLobby && _lobbyRoot != null) _lobbyRoot.SetActive(true);
                _suppressedLobby = false;
            }
        }
        void IArtifactPopupPresenter.Render(ArtifactPopupBoard board) => Render(board);
        private void Render(ArtifactPopupBoard board)
        {
            if (board == null) throw new ArgumentNullException(nameof(board));
            if (_config == null) throw new InvalidOperationException("[ArtifactPopupView] Configure로 View DB 표시 설정을 먼저 받아야 합니다.");
            try
            {
                if (_floor == null) ShowFloor();
                Placed.Render(board);
                // 보유 목록 UI는 ArtifactPopupUI가 그립니다. 여기서는 드래그 모델만 미리 준비합니다.
                for (int i = 0; i < board.PlacedItems.Count; i++)
                    Drag.Prepare(board.PlacedItems[i].ModelPrefab, board.PlacedItems[i].Cells.Count);
                for (int i = 0; i < board.PoolItems.Count; i++)
                    Drag.Prepare(board.PoolItems[i].ModelPrefab, board.PoolItems[i].Cells.Count);
            }
            catch
            {
                ClearBoard();
                throw;
            }
        }

        /// <summary>판·드래그 모델의 재생(Idle 반복·Drop 끝 섞기)과 드롭 이펙트를 진행합니다. 표시 중일 때 팝업 Tick이 매 프레임 부릅니다(계획 TP-8).</summary>
        void IArtifactPopupPresenter.Tick()
        {
            _dropPresentation?.Tick();
            _placed?.Tick();
            _drag?.Tick();
        }

        // 바닥 모델은 4×4 판에 손으로 맞춘 고정 아트입니다. 논리 칸·boardCenter와 상관없이 판 루트 원점에 하나만 놓습니다.
        // boardCenter는 그 위 격자(칸 위치·입력 평면)만 옮깁니다(로비 리팩토링 2차 설계 §4.1, Q-R2-5 C).
        private void ShowFloor()
        {
            GameObject floor = _boardModels.Rent(floorPrefab, null, worldRoot);
            _floor = floor;
            floor.transform.localPosition = Vector3.zero;
            floor.transform.localRotation = floorPrefab.transform.localRotation;
            floor.transform.localScale = floorPrefab.transform.localScale * _config.CellScale;
            floor.SetActive(true);
        }

        public void ClearBoard()
        {
            List<Exception> failures = null;
            try
            {
                _placed?.Clear();
            }
            catch (Exception error)
            {
                (failures ??= new()).Add(error);
            }
            GameObject floor = _floor;
            _floor = null;
            if (!ReferenceEquals(floor, null))
            {
                try
                {
                    _boardModels.Return(floor);
                }
                catch (Exception error)
                {
                    (failures ??= new()).Add(error);
                }
            }
            if (failures != null) throw new AggregateException("[ArtifactPopupView] 아티팩트 모델 풀 정리 중 실패했습니다.", failures);
        }

        private Transform CreateStorage()
        {
            var obj = new GameObject("ArtifactPopupPoolStorage", typeof(RectTransform));
            obj.transform.SetParent(transform, false);
            obj.SetActive(false);
            return obj.transform;
        }

        // 로비 씬을 나가며 이 뷰가 파괴될 때 한 번 불립니다. 배치·회수 때는 불리지 않습니다(계획 TP-15, 사용자 확정 "OnDestroy 유지").
        // 모델 인스턴스는 씬과 함께 파괴되고, 남는 것은 그래프뿐이라 두 풀이 그래프를 없앱니다.
        private void OnDestroy()
        {
            try
            {
                _drag?.Dispose();
            }
            finally
            {
                _boardModels?.Dispose();
                _dropPresentation = null;
                _placed = null;
                _floor = null;
            }
        }
    }
}
