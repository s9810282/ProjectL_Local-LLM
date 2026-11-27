using System;
using System.Collections.Generic;
using ProjectL.Framework.Utility;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Artifact.Item;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.ArtifactPopup
{
    /// <summary>
    /// 아티팩트 모델의 프리팹별 풀과, 인스턴스마다 붙는 재생 부품의 수명을 한 곳에서 맡습니다(계획 b.3·TP-14). 판과 드래그가 각자 하나씩 씁니다.
    /// 빌리기 = 풀에서 꺼내 연출을 묶음, 반환 = 재생을 멈추고 기본 자세로 되돌린 뒤 저장소로, <see cref="Dispose"/> = 만든 그래프를 모두 없앰(계획 TP-15).
    /// </summary>
    /// <remarks>
    /// 배치·회수를 반복해도 인스턴스와 그래프는 꺼내고 돌려놓기만 합니다. 인스턴스는 풀이 비었을 때만 만들고, 그래프는 클립 있는 연출을 처음 묶을 때만 만듭니다(계획 §4 반복 조작, TP-16).
    /// 저장소는 꺼진 오브젝트라, 돌려놓은 모델은 그리지 않고 그래프도 멈춰 있습니다.
    /// </remarks>
    internal sealed class ArtifactModelPool : IDisposable
    {
        private readonly Transform _storage;
        private readonly int _initialSize;
        private readonly ModelLifecycle _lifecycle;
        private readonly Dictionary<GameObject, CustomPool<GameObject>> _pools = new();
        private readonly Dictionary<GameObject, CustomPool<GameObject>> _owners = new();
        private readonly Dictionary<GameObject, ArtifactModelPlayback> _playbacks = new();

        /// <param name="storage">돌려놓은 모델을 둘 꺼진 저장소입니다.</param>
        /// <param name="initialSize">프리팹마다 미리 만들 수입니다. 판은 0, 드래그는 1(지금 동작 그대로)입니다.</param>
        internal ArtifactModelPool(Transform storage, int initialSize)
        {
            _storage = storage != null ? storage : throw new ArgumentNullException(nameof(storage));
            if (initialSize < 0) throw new ArgumentOutOfRangeException(nameof(initialSize));
            _initialSize = initialSize;
            _lifecycle = new ModelLifecycle(this);
        }

        /// <summary>프리팹의 풀을 준비합니다(없을 때만 만듦, 미리 만들 수만큼 인스턴스 생성).</summary>
        internal void Prepare(GameObject prefab)
        {
            if (prefab == null) throw new ArgumentNullException(nameof(prefab));
            if (!_pools.ContainsKey(prefab))
                _pools.Add(prefab, CreatePool(prefab));
        }

        /// <summary>
        /// 모델을 꺼내 <paramref name="parent"/> 아래에 두고 연출을 묶어 돌려줍니다. 꺼진 채이며, 부르는 쪽이 자세를 정한 뒤 켜고 재생합니다.
        /// 재생 부품은 <see cref="PlaybackOf"/>로 받습니다(클립 있는 연출을 묶은 적이 없으면 null).
        /// </summary>
        internal GameObject Rent(GameObject prefab, ArtifactPresentationData presentation, Transform parent)
        {
            Prepare(prefab);
            CustomPool<GameObject> pool = _pools[prefab];
            GameObject model = pool.Get();
            _owners[model] = pool;
            try
            {
                model.transform.SetParent(parent, false);
                if (_playbacks.TryGetValue(model, out ArtifactModelPlayback playback))
                    playback.Bind(presentation);
                else if (presentation != null && presentation.HasClip)
                {
                    playback = new ArtifactModelPlayback(model);
                    _playbacks.Add(model, playback);
                    playback.Bind(presentation);
                }
                return model;
            }
            catch
            {
                Return(model);
                throw;
            }
        }

        /// <summary>모델의 재생 부품입니다. 클립 있는 연출을 묶은 적이 없는 인스턴스면 null입니다.</summary>
        internal ArtifactModelPlayback PlaybackOf(GameObject model) =>
            model != null && _playbacks.TryGetValue(model, out ArtifactModelPlayback playback) ? playback : null;

        /// <summary>모델을 풀로 돌려놓습니다(재생 멈춤·기본 자세·저장소). 이미 파괴된 모델이면 건너뜁니다.</summary>
        /// <exception cref="InvalidOperationException">이 풀에서 빌린 모델이 아닐 때입니다.</exception>
        internal void Return(GameObject model)
        {
            if (ReferenceEquals(model, null)) throw new ArgumentNullException(nameof(model));
            if (!_owners.TryGetValue(model, out CustomPool<GameObject> pool))
                throw new InvalidOperationException("[ArtifactModelPool] 이 풀에서 빌린 모델이 아닙니다.");
            if (model == null) return;
            pool.Return(model);
        }

        /// <summary>만든 그래프를 모두 없앱니다. 팝업 뷰가 파괴될 때(로비 씬 종료) 한 번 부릅니다. 인스턴스는 씬과 함께 파괴됩니다.</summary>
        public void Dispose()
        {
            foreach (ArtifactModelPlayback playback in _playbacks.Values)
                playback.Dispose();
            _playbacks.Clear();
            _owners.Clear();
            _pools.Clear();
        }

        private CustomPool<GameObject> CreatePool(GameObject prefab) =>
            new(new PoolContext<GameObject>(() => Create(prefab), _initialSize, null, _lifecycle));

        private GameObject Create(GameObject prefab)
        {
            GameObject model = UnityEngine.Object.Instantiate(prefab, _storage, false);
            model.SetActive(false);
            return model;
        }

        private sealed class ModelLifecycle : IPoolLifecycle<GameObject>
        {
            private readonly ArtifactModelPool _owner;
            internal ModelLifecycle(ArtifactModelPool owner) => _owner = owner;

            public void OnGet(GameObject item)
            {
            }

            public void OnBeforeReturn(GameObject item)
            {
                _owner.PlaybackOf(item)?.Release();
                item.SetActive(false);
                item.transform.SetParent(_owner._storage, false);
                item.transform.localPosition = Vector3.zero;
                item.transform.localRotation = Quaternion.identity;
            }

            public void OnReturn(GameObject item)
            {
            }
        }
    }
}
