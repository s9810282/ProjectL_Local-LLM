using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Artifact.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.ArtifactPopup
{
    /// <summary>
    /// 판에 놓인 아티팩트 모델을 InstanceId별로 들고 있습니다(배치 모델 보관부, 설계 §6·계획 b.4·TP-17).
    /// 보드가 바뀌면 바뀐 것만 반영합니다: 같은 InstanceId·같은 프리팹은 자세만 고치고, 새 것만 빌리고, 사라진 것만 돌려놓습니다.
    /// 그래서 하나를 놓아도 다른 모델의 Idle이 처음으로 돌아가지 않습니다.
    /// </summary>
    /// <remarks>InstanceId는 한 아티팩트에 묶여 있어 연출 설정은 비교하지 않습니다. 보드 변경은 편집 결과 때만이고, 쓰는 임시 목록은 다시 씁니다.</remarks>
    internal sealed class ArtifactPlacedModels
    {
        private readonly ArtifactModelPool _pool;
        private readonly Transform _root;
        private readonly ArtifactBoardMapper _mapper;
        private readonly Dictionary<int, Placed> _models = new();
        private readonly HashSet<int> _seen = new();
        private readonly List<int> _gone = new();
        // 마지막으로 반영한 보드 크기입니다. 드롭 이펙트 자리를 구할 때 씁니다.
        private int _boardWidth;
        private int _boardHeight;

        internal ArtifactPlacedModels(ArtifactModelPool pool, Transform root, ArtifactBoardMapper mapper)
        {
            _pool = pool ?? throw new ArgumentNullException(nameof(pool));
            _root = root != null ? root : throw new ArgumentNullException(nameof(root));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
        }

        /// <summary>보드의 배치 아이템을 반영합니다. 도중 실패하면 예외를 그대로 전파하고, 전체 정리는 부르는 쪽(<see cref="Clear"/>)이 합니다.</summary>
        internal void Render(ArtifactPopupBoard board)
        {
            if (board == null) throw new ArgumentNullException(nameof(board));
            _boardWidth = board.Width;
            _boardHeight = board.Height;
            _seen.Clear();
            for (int i = 0; i < board.PlacedItems.Count; i++)
            {
                ArtifactPopupItem item = board.PlacedItems[i];
                if (item.Cells.Count == 0)
                    throw new InvalidOperationException("[ArtifactPlacedModels] 배치된 아티팩트는 보드 절대 칸이 하나 이상 있어야 합니다.");
                if (!_seen.Add(item.InstanceId))
                    throw new InvalidOperationException($"[ArtifactPlacedModels] 같은 InstanceId가 보드에 둘 이상입니다: {item.InstanceId}");

                if (_models.TryGetValue(item.InstanceId, out Placed placed))
                {
                    if (ReferenceEquals(placed.Prefab, item.ModelPrefab))
                    {
                        // 끄는 동안의 드래그 표시와 같은 자세 식 하나를 씁니다(로비 리팩토링 2차 설계 M-09).
                        _mapper.ApplyModelPose(placed.Model.transform, item.ModelPrefab, item.Cells, default, item.Rotation,
                            board.Width, board.Height);
                        _models[item.InstanceId] = placed.Moved(item);
                        continue;
                    }
                    _models.Remove(item.InstanceId);
                    _pool.Return(placed.Model);
                }

                GameObject model = _pool.Rent(item.ModelPrefab, item.Presentation, _root);
                ArtifactModelPlayback playback;
                try
                {
                    _mapper.ApplyModelPose(model.transform, item.ModelPrefab, item.Cells, default, item.Rotation,
                        board.Width, board.Height);
                    model.SetActive(true);
                    playback = _pool.PlaybackOf(model);
                    playback?.PlayIdle();
                }
                catch
                {
                    _pool.Return(model);
                    throw;
                }
                _models.Add(item.InstanceId, new Placed(item, model, playback));
            }

            _gone.Clear();
            foreach (KeyValuePair<int, Placed> pair in _models)
                if (!_seen.Contains(pair.Key)) _gone.Add(pair.Key);
            for (int i = 0; i < _gone.Count; i++)
            {
                Placed placed = _models[_gone[i]];
                _models.Remove(_gone[i]);
                _pool.Return(placed.Model);
            }
        }

        /// <summary>
        /// InstanceId의 재생 부품·연출과 판 위 확정 자세(월드)입니다. 지금 보드 표시에 없으면 false입니다(드롭 연출이 결과의 대상을 찾을 때, 계획 c.3).
        /// </summary>
        internal bool TryGetPlacement(int instanceId, out ArtifactModelPlayback playback, out ArtifactPresentationData presentation,
            out Pose pose)
        {
            if (_models.TryGetValue(instanceId, out Placed placed))
            {
                playback = placed.Playback;
                presentation = placed.Presentation;
                pose = _mapper.PlacedWorldPose(placed.Cells, placed.Rotation, _boardWidth, _boardHeight);
                return true;
            }
            playback = null;
            presentation = null;
            pose = default;
            return false;
        }

        /// <summary>InstanceId의 재생 부품입니다. 없거나 클립 없는 모델이면 null입니다.</summary>
        internal ArtifactModelPlayback PlaybackOf(int instanceId) =>
            _models.TryGetValue(instanceId, out Placed placed) ? placed.Playback : null;

        /// <summary>판의 모델을 집을 때 원래 표시를 숨깁니다(지금 동작 그대로). 재생은 이어집니다.</summary>
        internal void Hide(int instanceId)
        {
            if (_models.TryGetValue(instanceId, out Placed placed) && placed.Model != null) placed.Model.SetActive(false);
        }

        /// <summary>드래그가 끝나면 숨겼던 모델을 다시 켭니다.</summary>
        internal void ShowAll()
        {
            foreach (Placed placed in _models.Values)
                if (placed.Model != null && !placed.Model.activeSelf) placed.Model.SetActive(true);
        }

        /// <summary>놓인 모델의 재생을 진행합니다(Idle 반복·Drop 끝 섞기). 표시 중일 때 팝업 Tick이 매 프레임 부릅니다.</summary>
        internal void Tick()
        {
            foreach (Placed placed in _models.Values)
                placed.Playback?.Tick();
        }

        /// <summary>모든 모델을 돌려놓습니다(초기화 안 됨·숨김·실패 정리). 실패를 모아 끝에 한 번 던집니다.</summary>
        internal void Clear()
        {
            List<Exception> failures = null;
            foreach (Placed placed in _models.Values)
            {
                try
                {
                    _pool.Return(placed.Model);
                }
                catch (Exception error)
                {
                    (failures ??= new()).Add(error);
                }
            }
            _models.Clear();
            if (failures != null) throw new AggregateException("[ArtifactPlacedModels] 아티팩트 모델 풀 정리 중 실패했습니다.", failures);
        }

        private readonly struct Placed
        {
            internal Placed(ArtifactPopupItem item, GameObject model, ArtifactModelPlayback playback)
            {
                Prefab = item.ModelPrefab;
                Presentation = item.Presentation;
                Cells = item.Cells;
                Rotation = item.Rotation;
                Model = model;
                Playback = playback;
            }

            private Placed(Placed source, ArtifactPopupItem moved)
            {
                Prefab = source.Prefab;
                Presentation = source.Presentation;
                Cells = moved.Cells;
                Rotation = moved.Rotation;
                Model = source.Model;
                Playback = source.Playback;
            }

            internal GameObject Prefab { get; }
            internal ArtifactPresentationData Presentation { get; }
            internal IReadOnlyList<CellCoord> Cells { get; }
            internal Rotation4 Rotation { get; }
            internal GameObject Model { get; }
            internal ArtifactModelPlayback Playback { get; }

            /// <summary>같은 모델을 옮긴 뒤의 칸·방향입니다. 모델·재생 부품·연출은 그대로입니다.</summary>
            internal Placed Moved(ArtifactPopupItem item) => new(this, item);
        }
    }
}
