using System;
using System.Collections.Generic;
using ProjectL.Framework.Utility;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit
{
    /// <summary>
    /// 폭탄 ID별 부착물을 유닛 표시의 대여 수명에 맞춰 관리합니다. 자리 = 대상 몸 상자 윗면 가운데 + 특성 외형의 위치 보정(유닛 방향 기준),
    /// 회전 = 유닛 표시 회전 × 회전 보정 × 프리팹 루트 회전입니다. 대상이 Rider면 월드 Y 보정을 더합니다(이펙트와 같은 판정, 붙이는 순간 한 번 구함).
    /// 보정 값의 원본은 가시 폭탄 특성 외형(<c>TraitVisualData</c>)입니다.
    /// </summary>
    internal sealed class ThornBombAttachmentPresenter : IDisposable
    {
        private readonly GameObject _prefab;
        private readonly Transform _parent;
        private readonly Vector3 _offset;
        private readonly Quaternion _rotation;
        private readonly float _riderYOffset;
        private readonly Func<EntityId, float, Vector3> _additionalOffsetOf;
        private readonly Func<EntityId, Func<(bool Bound, Pose? Top)>> _track;
        private readonly CustomPool<GameObject> _pool;
        private readonly Dictionary<long, Attachment> _active = new();
        private readonly List<long> _stale = new();
        private GameObject _root;
        private int _created;
        private bool _disposed;

        /// <param name="offset">몸 상자 윗면 가운데에서 옮길 거리입니다(월드 단위, 유닛 방향 기준).</param>
        /// <param name="rotation">프리팹 루트 회전 위에 더할 회전 보정입니다(유닛 기준).</param>
        /// <param name="riderYOffset">대상이 Rider일 때 더할 월드 Y 보정입니다.</param>
        /// <param name="additionalOffsetOf">(유닛, Rider Y 보정) → 더할 월드 보정입니다. Rider 판정 원본(<c>CombatEffectWindow.AdditionalWorldOffsetOf</c>)을 넘깁니다.</param>
        /// <param name="track">유닛의 몸 윗면·표시 회전 조회를 만듭니다(<c>FieldUnitPresenter.TrackBodyTopPresence</c>).</param>
        internal ThornBombAttachmentPresenter(GameObject prefab, Vector3 offset, Quaternion rotation, float riderYOffset,
            Func<EntityId, float, Vector3> additionalOffsetOf, Transform parent, Func<EntityId, Func<(bool Bound, Pose? Top)>> track)
        {
            _prefab = prefab != null ? prefab : throw new ArgumentNullException(nameof(prefab));
            _offset = offset;
            _rotation = rotation * prefab.transform.localRotation;
            if (!float.IsFinite(riderYOffset)) throw new ArgumentOutOfRangeException(nameof(riderYOffset));
            _riderYOffset = riderYOffset;
            _additionalOffsetOf = additionalOffsetOf ?? throw new ArgumentNullException(nameof(additionalOffsetOf));
            _parent = parent != null ? parent : throw new ArgumentNullException(nameof(parent));
            _track = track ?? throw new ArgumentNullException(nameof(track));
            _pool = new CustomPool<GameObject>(new PoolContext<GameObject>(Create, 0));
        }

        /// <summary>
        /// 부착물을 설치 때 그 수까지 만들어 풀에 넣습니다(가시 폭탄 View 인계 D6, GC 끊김 설계 GH6). 재생 도중 첫 부착에서 <c>Instantiate</c>하지 않게 합니다.
        /// 이미 만든 수가 그만큼이면 아무것도 하지 않습니다.
        /// </summary>
        internal void Prewarm(int count)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (_disposed) throw new ObjectDisposedException(nameof(ThornBombAttachmentPresenter));
            while (_created < count)
                _pool.Return(Create());
        }

        internal void Sync(ThornBombStateSet state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            _stale.Clear();
            foreach (long id in _active.Keys)
                _stale.Add(id);
            foreach (var bomb in state.Bombs)
            {
                _stale.Remove(bomb.BombId);
                if (_active.TryGetValue(bomb.BombId, out var item) && !item.Track().Bound)
                    Remove(bomb.BombId);
                Attach(bomb);
            }
            foreach (long id in _stale)
                Remove(id);
            _stale.Clear();
        }

        internal void Attach(ThornBombSnapshot bomb)
        {
            if (bomb == null) throw new ArgumentNullException(nameof(bomb));
            if (_disposed) throw new ObjectDisposedException(nameof(ThornBombAttachmentPresenter));
            if (_active.ContainsKey(bomb.BombId)) return;

            var track = _track(bomb.TargetId);
            if (track == null || !track().Bound) return;
            // 보정을 먼저 구해, 조회가 실패해도 풀에서 꺼낸 모델을 잃지 않게 합니다.
            Vector3 extra = _additionalOffsetOf(bomb.TargetId, _riderYOffset);
            var item = new Attachment(_pool.Get(), track, extra);
            _active.Add(bomb.BombId, item);
            Position(item);
        }

        internal void Remove(long bombId)
        {
            if (!_active.Remove(bombId, out var item)) return;
            item.Model.SetActive(false);
            _pool.Return(item.Model);
        }

        internal void Tick()
        {
            foreach (var item in _active.Values)
                Position(item);
        }

        internal void Clear()
        {
            foreach (var item in _active.Values)
            {
                item.Model.SetActive(false);
                _pool.Return(item.Model);
            }
            _active.Clear();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Clear();
            if (_root == null) return;
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(_root);
            else
                UnityEngine.Object.DestroyImmediate(_root);
        }

        private GameObject Create()
        {
            if (_root == null)
            {
                _root = new GameObject("ThornBombAttachments");
                _root.transform.SetParent(_parent, false);
            }
            var model = UnityEngine.Object.Instantiate(_prefab, _root.transform, false);
            model.SetActive(false);
            _created++;
            return model;
        }

        private void Position(Attachment item)
        {
            var (bound, top) = item.Track();
            bool visible = bound && top.HasValue;
            if (visible)
            {
                Pose pose = top.Value;
                item.Model.transform.SetPositionAndRotation(pose.position + pose.rotation * _offset + item.Extra, pose.rotation * _rotation);
            }
            if (item.Model.activeSelf != visible) item.Model.SetActive(visible);
        }

        private readonly struct Attachment
        {
            internal readonly GameObject Model;
            internal readonly Func<(bool Bound, Pose? Top)> Track;
            // 붙이는 순간 구한 월드 보정(Rider Y)입니다. 병과는 전투 중 바뀌지 않아 매 프레임 다시 묻지 않습니다.
            internal readonly Vector3 Extra;

            internal Attachment(GameObject model, Func<(bool Bound, Pose? Top)> track, Vector3 extra)
            {
                Model = model;
                Track = track;
                Extra = extra;
            }
        }
    }
}
