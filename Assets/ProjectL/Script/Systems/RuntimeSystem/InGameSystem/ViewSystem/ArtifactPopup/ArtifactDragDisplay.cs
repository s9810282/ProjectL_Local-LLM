using System;
using System.Collections.Generic;
using ProjectL.Framework.Utility;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Artifact.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Artifact;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.ArtifactPopup
{
    /// <summary>포인터를 따라가는 드래그 모델과 Core가 확인한 점유 칸을 표시합니다.</summary>
    /// <remarks>
    /// 드래그 모델의 Idle은 집기(<see cref="Begin"/>)~놓기(<see cref="Hide"/>)에 묶습니다(아티팩트 Drop·Idle 설계 §4).
    /// 모델은 응답을 기다리는 동안에도 포인터를 따라갑니다.
    /// </remarks>
    internal sealed class ArtifactDragDisplay : IDisposable
    {
        // 배치 가능 표시는 가시심장처럼 칸 중심과 받침대 중심이 조금 다른 모델에서도 받침대 안에 들어갑니다.
        private const float ValidPreviewCellRatio = .85f;
        private const float InvalidPreviewCellRatio = .9f;

        private readonly Transform _root;
        private readonly ArtifactPopupConfigData _config;
        private readonly ArtifactBoardMapper _mapper;
        // 프리팹마다 하나씩 미리 만드는 드래그 모델 풀입니다(지금 동작 그대로). 재생 부품의 수명도 이 풀이 맡습니다(계획 TP-14).
        private readonly ArtifactModelPool _models;
        private readonly List<UnityEngine.UI.Image> _cells = new();
        private readonly CustomPool<UnityEngine.UI.Image> _cellPool;
        private readonly RectTransform _canvas;
        private GameObject _model;
        private GameObject _prefab;
        private ArtifactModelPlayback _playback;
        // 앞에서부터 켜 둔 미리보기 칸 수입니다. 칸 이미지는 반환하지 않고 다시 씁니다(로비 리팩토링 2차 설계 N-37).
        private int _shownCells;

        /// <param name="mapper">팝업 표시가 만든 보드 좌표 변환기 하나입니다(로비 리팩토링 2차 설계 N-02).</param>
        internal ArtifactDragDisplay(Transform root, Transform storage, ArtifactPopupConfigData config, ArtifactBoardMapper mapper)
        {
            // GameObject를 만들기 전에 인자를 먼저 검사합니다(로비 리팩토링 2차 설계 N-70).
            _root = root != null ? root : throw new ArgumentNullException(nameof(root));
            if (storage == null) throw new ArgumentNullException(nameof(storage));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _models = new ArtifactModelPool(storage, 1);
            var canvasObject = new GameObject("ArtifactPreviewCells", typeof(RectTransform), typeof(Canvas));
            _canvas = canvasObject.GetComponent<RectTransform>();
            _canvas.SetParent(root, false);
            _canvas.localRotation = Quaternion.Euler(90, 0, 0);
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            canvasObject.SetActive(false);
            _cellPool = new CustomPool<UnityEngine.UI.Image>(new PoolContext<UnityEngine.UI.Image>(() =>
            {
                var obj = new GameObject("PreviewCell", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
                obj.transform.SetParent(_canvas, false);
                var image = obj.GetComponent<UnityEngine.UI.Image>();
                image.raycastTarget = false;
                obj.SetActive(false);
                return image;
            }, 0));
        }

        internal void Prepare(GameObject prefab, int cellCount)
        {
            // 프리팹을 잡는 생성 함수는 풀이 없을 때만 만듭니다. 이미 있으면 보드 갱신마다 클로저를 할당하지 않습니다(R2-e Codex 검수).
            _models.Prepare(prefab);
            // 신규 항목 모양의 최대 셀 수만큼 미리 만들어 둡니다. 이동 중에는 다시 씁니다.
            EnsureCells(cellCount);
        }

        /// <param name="presentation">그 아티팩트의 연출입니다(없으면 null). <c>idle.playWhileDragging</c>이 켜져 있으면 Idle을 0초부터 재생합니다.</param>
        internal void Begin(GameObject prefab, ArtifactPresentationData presentation)
        {
            Hide();
            // 모델 프리팹은 외형 표의 필수 칸이라 null이면 풀이 예외입니다(로비 재평가 R-M-03).
            _prefab = prefab;
            _model = _models.Rent(prefab, presentation, _root);
            _model.SetActive(false);
            _playback = _models.PlaybackOf(_model);
            if (presentation != null && presentation.PlaysIdleWhileDragging) _playback?.PlayIdle();
        }

        /// <summary>드래그 모델의 재생을 진행합니다(Idle 반복). 표시 중일 때 팝업 Tick이 매 프레임 부릅니다.</summary>
        internal void Tick() => _playback?.Tick();

        internal void MovePivot(Vector3? localPosition, Rotation4 rotation)
        {
            if (_model == null) return;
            if (localPosition is Vector3 position)
                ArtifactBoardMapper.ApplyModelPose(_model.transform, _prefab, position, rotation);
            if (_model.activeSelf != localPosition.HasValue)
                _model.SetActive(localPosition.HasValue);
        }

        internal void Show(ArtifactPlacementPreview preview, int width, int height)
        {
            if (preview?.Shape == null)
            {
                ClearPreview();
                return;
            }
            var shape = preview.Shape.Cells;
            bool isValid = preview.FailureReason == ArtifactActionFailureReason.None;
            Color color = isValid ? _config.PreviewValidColor : _config.PreviewInvalidColor;
            float cellRatio = isValid ? ValidPreviewCellRatio : InvalidPreviewCellRatio;
            Vector2 cellSize = Vector2.one * (_config.CellSpacing * cellRatio);
            // 기존 칸 이미지를 다시 쓰고, 남는 칸만 끕니다(N-37·N-38).
            EnsureCells(shape.Count);
            for (int i = 0; i < shape.Count; i++)
            {
                CellCoord cell = preview.Anchor + shape[i];
                Vector3 position = _mapper.CellPosition(cell.X, cell.Y, width, height, .03f);
                UnityEngine.UI.Image image = _cells[i];
                image.color = color;
                RectTransform rect = image.rectTransform;
                rect.sizeDelta = cellSize;
                rect.localPosition = new Vector3(position.x, position.z, -position.y);
                if (!image.gameObject.activeSelf) image.gameObject.SetActive(true);
            }
            for (int i = shape.Count; i < _shownCells; i++)
                _cells[i].gameObject.SetActive(false);
            _shownCells = shape.Count;
            SetCanvasActive(_shownCells > 0);
        }

        internal void ClearPreview() => ClearCells();

        internal void Hide()
        {
            ClearPreview();
            GameObject model = _model;
            _model = null;
            _playback = null;
            _prefab = null;
            // 재생 멈춤·기본 자세·저장소로 돌려놓기는 풀의 반환이 맡습니다.
            if (!ReferenceEquals(model, null)) _models.Return(model);
        }

        /// <summary>드래그 모델 풀이 만든 그래프를 없앱니다. 팝업 뷰가 파괴될 때(로비 씬 종료) 한 번 부릅니다.</summary>
        public void Dispose()
        {
            _model = null;
            _playback = null;
            _prefab = null;
            _models.Dispose();
        }

        private void EnsureCells(int count)
        {
            while (_cells.Count < count)
            {
                UnityEngine.UI.Image image = _cellPool.Get();
                image.gameObject.SetActive(false);
                _cells.Add(image);
            }
        }

        private void ClearCells()
        {
            for (int i = 0; i < _shownCells; i++)
            {
                UnityEngine.UI.Image image = _cells[i];
                if (image != null) image.gameObject.SetActive(false);
            }
            _shownCells = 0;
            SetCanvasActive(false);
        }

        private void SetCanvasActive(bool active)
        {
            if (_canvas != null && _canvas.gameObject.activeSelf != active) _canvas.gameObject.SetActive(active);
        }
    }
}
