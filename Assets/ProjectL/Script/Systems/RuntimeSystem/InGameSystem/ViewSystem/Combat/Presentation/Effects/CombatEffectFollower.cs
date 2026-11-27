using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.RenderSystem.Core.EffectSystem;
using UnityEngine;
using UnityEngine.Animations;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Effects
{
    /// <summary>
    /// 이펙트 하나의 받침입니다(이펙트 따라가기·회수 설계 FE2·FE6, 이펙트 끝 규칙 설계 EL5). 이펙트 창구(<see cref="CombatEffectWindow"/>)가 필드 루트 아래에 두고 빌려 주며,
    /// 창구가 내는 모든 이펙트가 이 받침의 자식으로 놓입니다(그 자리 이펙트도, 계획 TP-E30). 하는 일은 다섯입니다: 유닛의 표면 위치 따라가기(위치만, 표면 기준 EF1),
    /// 이벤트 지점에 붙기(위치·회전, 제약, 무기 부착 이펙트 설계 WA2), 따라가거나 붙은 유닛 표시가 숨으면 그리기 끄기·사라지면 바로 멈추기(FE11·Q-FE3·WA3),
    /// 시간 끝(낸 뒤 정한 초에 거둠), 손잡이(<see cref="CombatEffectHandle"/>)로 거두기. 오래 보이는 이펙트의 "언제 거두나"는 유지 표시 부품(<see cref="CombatPersistentEffects"/>)이 정합니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 매 프레임 끝(<see cref="LateUpdate"/>, 결과 재생이 유닛을 옮긴 뒤)에 추적 위치를 읽어 옮기고, 시간 끝을 셉니다. 결과 재생이 끝난 뒤에도 남은
    /// 이펙트를 다뤄야 해서 재생 Tick이 아니라 Unity 프레임 콜백을 씁니다(몸 글자 창구와 같은 까닭).
    /// </para>
    /// <para>
    /// 따라가던 유닛 표시가 사라지면(풀 반환·다른 유닛에 붙음) 이펙트를 바로 멈춥니다(결정 Q-FE3): 파티클을 지워 이펙트 시스템의 멈춤 알림으로 풀에 돌아가게 합니다.
    /// 같은 표시가 숨었을 뿐이면(배치 끌기에서 원래 유닛 숨김) 이펙트는 그대로 두고 그리기만 껐다가, 다시 보이면 켭니다(FE11).
    /// 회수는 자연스럽게 합니다(결정 Q-FE5): 방출만 멈추고(<see cref="ParticleStopNotifier.StopEmitting"/>) 남은 입자가 다 사라지면 같은 알림으로 풀에 돌아갑니다.
    /// </para>
    /// <para>
    /// 이펙트가 풀로 돌아가 자식이 없어지면 받침은 비어 다시 빌릴 수 있습니다(<see cref="IsFree"/>). 이펙트를 유닛 아래에 바로 붙이지 않는 까닭은
    /// 옛 결정과 같습니다(이펙트 설계 E-R1): 유닛 표시가 꺼지거나 파괴되면 이펙트가 같이 꺼지거나 파괴됩니다.
    /// </para>
    /// <para>
    /// 이벤트 지점에 붙는 이펙트(<see cref="BeginAttached"/>)도 부모는 필드 루트 그대로이고, 받침의 <see cref="ParentConstraint"/>가 지점을 따라가게 합니다
    /// (무기 부착 이펙트 설계 WA2, 결정 Q-WA1 A). 부모를 바꾸면 유닛 표시가 꺼지거나 파괴되는 도중에 되돌릴 수 없기 때문입니다.
    /// 제약은 처음 붙을 때 한 번 만들고(계획 TP-5), 받침이 다른 이펙트를 받거나 비거나 바로 멈출 때 끄고 원본을 비웁니다(받침은 다시 쓰임).
    /// 제약은 Unity가 애니메이션 평가 뒤·파티클 갱신 전에 풀어, 그 프레임의 지점 자세를 따라갑니다(Unity 확인 U-3).
    /// </para>
    /// </remarks>
    public sealed class CombatEffectFollower : MonoBehaviour
    {
        private readonly List<Transform> _children = new(2);
        // 숨긴 동안 끈 그리기입니다(FE11). 다시 보이거나 이펙트가 풀로 돌아갈 때 켜 둡니다(숨긴 채 돌아가면 다음에 쓸 때 보이지 않음).
        private readonly List<Renderer> _hiddenRenderers = new(2);
        private bool _hidden;
        private Func<(bool Bound, Vector3? Position)> _trackPosition;
        private bool _released;
        // 빌릴 때마다 오르는 사용 번호입니다. 손잡이가 같은 이펙트인지 판단합니다(받침은 다시 쓰임).
        private int _use;
        // 시간 끝까지 남은 초입니다. 0이면 시간 끝이 아닙니다(계획 TP-E29).
        private float _seconds;
        // 이펙트에 링 버퍼 파티클이 있는지입니다. 창구가 종류마다 한 번 판단해 넘깁니다(계획 TP-E25).
        private bool _ringBuffer;
        // 색 덮어쓰기(MaterialPropertyBlock)를 건 그리기입니다(이동 선택 화살표 덧칠, 이동 고스트 설계 D7).
        // 이펙트 인스턴스는 이펙트 시스템의 풀 것이라, 거두거나 다음에 빌리기 전에 받침이 지웁니다(덧칠된 채 풀에서 다시 쓰이지 않게).
        private readonly List<Renderer> _overridden = new(2);
        private readonly List<Renderer> _renderers = new(4);
        private readonly List<Material> _materials = new(2);
        private MaterialPropertyBlock _block;
        // 이벤트 지점에 붙는 제약입니다(무기 부착 이펙트 설계 WA2, 계획 TP-5). 처음 붙을 때 한 번 만들고, 붙지 않을 때는 꺼 두고 원본을 비웁니다.
        private ParentConstraint _constraint;
        private readonly List<ConstraintSource> _sources = new(1);
        // 지금 붙어 있는 지점입니다. 붙어 있으면 표시 조회의 위치는 쓰지 않습니다(계획 TP-6). 지점이 파괴되면 바로 멈춥니다.
        private Transform _attachedPoint;

        /// <summary>이펙트가 없어(끝나 풀로 돌아감) 다시 빌릴 수 있는지입니다.</summary>
        internal bool IsFree => transform.childCount == 0;

        /// <summary>지금 이펙트의 손잡이입니다. <see cref="Begin"/> 뒤에 읽습니다.</summary>
        internal CombatEffectHandle Handle => new(this, _use);

        /// <summary>그 사용 번호의 이펙트가 아직 보이는지입니다(거두기·끝·멈춤 전).</summary>
        internal bool IsLive(int use) => use == _use && !_released && !IsFree;

        /// <summary>그 사용 번호의 이펙트를 거둡니다. 이미 끝났거나 받침이 다른 이펙트를 받았으면 아무것도 하지 않습니다.</summary>
        internal void Recall(int use)
        {
            if (IsLive(use))
                Recall();
        }

        /// <summary>같은 사용 번호의 잔여 입자까지 지웁니다. 방출만 멈춘 뒤에도 사용할 수 있습니다.</summary>
        internal void RecallImmediately(int use)
        {
            if (use == _use && !IsFree)
                StopNow();
        }

        /// <summary>
        /// 그 사용 번호의 이펙트가 살아 있으면 받침을 월드 위치로 옮깁니다(하붑 View 계획 HP-23). 지역(Local) 파티클은 입자도 함께 움직이고, 월드(World) 파티클은 입자가 뒤에 남습니다.
        /// 유닛을 따라가는 받침은 다음 <see cref="LateUpdate"/>가 표면 위치로, 지점에 붙은 받침은 제약이 덮으므로, 따라가지도 붙지도 않는 이펙트에만 부릅니다.
        /// </summary>
        internal void MoveTo(int use, Vector3 position)
        {
            if (IsLive(use))
                transform.position = position;
        }

        /// <summary>
        /// 그 사용 번호의 이펙트 그리기에 색 덮어쓰기를 겁니다(이동 고스트 설계 D7). <paramref name="fill"/>은 재질마다 불리고, 그 재질에 덮어쓸 값을 블록에 채우면 참을 돌려줍니다.
        /// 앞서 건 덮어쓰기는 먼저 지웁니다. 덮어쓰기는 거둠·바로 멈춤·다음 빌림·이펙트가 풀로 돌아감 때 받침이 지웁니다.
        /// </summary>
        /// <returns>재질 하나라도 덮어썼으면 참입니다. 이미 끝났거나 받침이 다른 이펙트를 받았으면 거짓입니다.</returns>
        internal bool SetOverride(int use, Func<Material, MaterialPropertyBlock, bool> fill)
        {
            if (fill == null) throw new ArgumentNullException(nameof(fill));
            if (!IsLive(use))
                return false;
            ClearOverride();
            _block ??= new MaterialPropertyBlock();
            foreach (Transform child in Children())
            {
                child.GetComponentsInChildren(true, _renderers);
                for (int r = 0; r < _renderers.Count; r++)
                {
                    Renderer renderer = _renderers[r];
                    renderer.GetSharedMaterials(_materials);
                    bool any = false;
                    for (int m = 0; m < _materials.Count; m++)
                    {
                        _block.Clear();
                        if (!fill(_materials[m], _block))
                            continue;
                        renderer.SetPropertyBlock(_block, m);
                        any = true;
                    }
                    if (any)
                        _overridden.Add(renderer);
                }
            }
            _renderers.Clear();
            _materials.Clear();
            return _overridden.Count > 0;
        }

        /// <summary>그 사용 번호의 이펙트에 건 색 덮어쓰기를 지웁니다. 이미 끝났거나 받침이 다른 이펙트를 받았으면 아무것도 하지 않습니다.</summary>
        internal void ClearOverride(int use)
        {
            if (use == _use)
                ClearOverride();
        }

        /// <summary>
        /// 받침을 켭니다. <paramref name="trackPosition"/>이 있으면 그 표면 위치를 따라가고, 없으면 <paramref name="position"/>에 머뭅니다. 회전은 부모 기준 그대로입니다.
        /// </summary>
        /// <param name="body">
        /// 따라갈 위치 읽기입니다(<c>FieldUnitPresenter.TrackSurfacePresence</c>). <c>Bound</c>가 거짓이면 유닛 표시가 사라진 것이고, <c>Position</c>이 null이면 숨었을 뿐입니다.
        /// 따라가지 않으면 null입니다.
        /// </param>
        /// <param name="position">받침을 둘 월드 위치입니다(따라가면 지금 표면 위치, 숨어 있으면 낸 자리).</param>
        /// <param name="seconds">0보다 크면 낸 뒤 이 초에 거둡니다(시간 끝). 0이면 시간 끝이 아닙니다.</param>
        internal void Begin(Func<(bool Bound, Vector3? Position)> trackPosition, Vector3 position, float seconds)
        {
            BeginUse(trackPosition, seconds);
            transform.localRotation = Quaternion.identity;
            transform.position = position;
            gameObject.SetActive(true);
        }

        /// <summary>
        /// 받침을 켜고 이벤트 지점 <paramref name="point"/>에 붙입니다(무기 부착 이펙트 설계 WA2, 계획 TP-5·TP-7). 받침은 지금 지점의 위치·회전에 놓이고,
        /// 그 뒤로는 제약이 지점을 따라가게 합니다. <paramref name="presence"/>는 그 지점 유닛의 표시 조회이고, 위치는 쓰지 않고 숨음·사라짐만 봅니다(계획 TP-6).
        /// </summary>
        /// <param name="presence">지점 유닛의 표시 조회입니다(<c>FieldUnitPresenter.TrackSurfacePresence</c>).</param>
        /// <param name="point">붙을 이벤트 지점입니다. 제약 원본으로만 읽습니다.</param>
        /// <param name="seconds">0보다 크면 낸 뒤 이 초에 거둡니다(시간 끝). 0이면 시간 끝이 아닙니다.</param>
        internal void BeginAttached(Func<(bool Bound, Vector3? Position)> presence, Transform point, float seconds)
        {
            if (presence == null) throw new ArgumentNullException(nameof(presence));
            if (point == null) throw new ArgumentNullException(nameof(point));
            BeginUse(presence, seconds);
            point.GetPositionAndRotation(out Vector3 position, out Quaternion rotation);
            transform.SetPositionAndRotation(position, rotation);
            Attach(point);
            gameObject.SetActive(true);
        }

        // 빌릴 때마다 하는 공통 준비입니다. 앞 이펙트의 숨김·색 덮어쓰기·붙임을 되돌리고 사용 번호를 올립니다.
        private void BeginUse(Func<(bool Bound, Vector3? Position)> trackPosition, float seconds)
        {
            ShowRenderers();
            ClearOverride();
            Detach();
            _use++;
            _seconds = seconds > 0f ? seconds : 0f;
            _ringBuffer = false;
            _trackPosition = trackPosition;
            _released = false;
        }

        // 지점 하나를 원본으로 넣고 제약을 켭니다. 가중치 1·오프셋 0·위치/회전 세 축이고, 잠가서 받침을 다른 곳에서 옮겨도 오프셋이 바뀌지 않게 합니다.
        private void Attach(Transform point)
        {
            if (_constraint == null)
            {
                _constraint = gameObject.AddComponent<ParentConstraint>();
                _constraint.constraintActive = false;
                _constraint.translationAxis = Axis.X | Axis.Y | Axis.Z;
                _constraint.rotationAxis = Axis.X | Axis.Y | Axis.Z;
            }
            _sources.Clear();
            _sources.Add(new ConstraintSource { sourceTransform = point, weight = 1f });
            _constraint.SetSources(_sources);
            _constraint.SetTranslationOffset(0, Vector3.zero);
            _constraint.SetRotationOffset(0, Vector3.zero);
            _constraint.weight = 1f;
            _constraint.locked = true;
            _constraint.constraintActive = true;
            _attachedPoint = point;
        }

        // 제약을 끄고 원본을 비웁니다. 붙어 있지 않으면 아무것도 하지 않습니다. 받침은 지금 자리에 그대로 남습니다.
        // 붙었는지는 참조로 봅니다(`is not null`): 지점이 파괴됐어도 붙인 적이 있으면 끕니다.
        private void Detach()
        {
            bool attached = _attachedPoint is not null;
            _attachedPoint = null;
            if (!attached || _constraint == null)
                return;
            _constraint.constraintActive = false;
            _sources.Clear();
            _constraint.SetSources(_sources);
        }

        /// <summary>낸 이펙트의 회수 모양을 정합니다. 창구가 이펙트를 이 받침에 놓은 바로 뒤에 종류마다 기억한 판단으로 부릅니다(계획 TP-E25).</summary>
        internal void Adopt(bool ringBuffer) => _ringBuffer = ringBuffer;

        private void LateUpdate()
        {
            if (IsFree)
            {
                // 이펙트가 숨은 채 풀로 돌아갔으면 그리기를 되돌립니다(숨긴 그리기는 끝난 이펙트에도 남아 있음). 색 덮어쓰기도 같습니다.
                ShowRenderers();
                ClearOverride();
                Detach();
                _trackPosition = null;
                _seconds = 0f;
                gameObject.SetActive(false);
                return;
            }
            if (_trackPosition != null)
            {
                (bool bound, Vector3? trackedPosition) = _trackPosition();
                // 붙은 지점이 파괴됐으면(모델 교체 등) 표시가 사라진 것과 같이 다룹니다(무기 부착 이펙트 설계 WA3).
                if (!bound || (_attachedPoint is not null && _attachedPoint == null))
                {
                    // 표시가 사라졌습니다(사망 뒤 제거·풀 반환). 바로 멈춥니다(결정 Q-FE3). 붙어 있었으면 다른 유닛에 붙은 모델을 따라가지 않게 먼저 뗍니다.
                    _trackPosition = null;
                    Detach();
                    ShowRenderers();
                    StopNow();
                    return;
                }
                if (trackedPosition.HasValue)
                {
                    // 붙은 받침은 제약이 지점 자세로 옮깁니다. 표시 조회의 위치는 쓰지 않습니다(계획 TP-6).
                    if (_attachedPoint is null)
                        transform.position = trackedPosition.Value;
                    ShowRenderers();
                }
                else
                {
                    // 같은 표시가 숨었을 뿐입니다(배치 끌기 등). 이펙트는 그대로 두고 그리기만 끕니다(FE11).
                    HideRenderers();
                }
            }
            // 시간 끝입니다. 파티클과 같은 시계(크기 조정된 프레임 시간)로 셉니다(계획 TP-E29).
            if (_seconds > 0f && !_released)
            {
                _seconds -= Time.deltaTime;
                if (_seconds <= 0f)
                {
                    _seconds = 0f;
                    Recall();
                }
            }
        }

        // 자연스러운 회수입니다. 방출만 멈추고 남은 입자는 수명대로 사라집니다. 표면 위치 따라가기는 다 사라질 때까지 이어집니다.
        // 링 버퍼(Ring Buffer) 입자는 수명이 끝나도 죽지 않아(대체될 때까지 멈춰 남음) 방출만 멈추면 영원히 남으므로 바로 지웁니다(FE12).
        // 링 버퍼인지는 창구가 종류마다 한 번 판단해 넘긴 값입니다(Adopt, 계획 TP-E25).
        // 색 덮어쓰기는 거둘 때 지웁니다. 멈춤 알림이 이펙트를 바로 풀로 돌려 같은 프레임에 다시 빌려 갈 수 있기 때문입니다(덧칠된 채 다시 쓰이지 않게, 설계 D7).
        private void Recall()
        {
            _released = true;
            _seconds = 0f;
            ClearOverride();
            foreach (Transform child in Children())
            {
                if (_ringBuffer && child.TryGetComponent(out ParticleSystem kept))
                    kept.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
                else if (child.TryGetComponent(out ParticleStopNotifier notifier))
                    notifier.StopEmitting();
                else if (child.TryGetComponent(out ParticleSystem particles))
                    particles.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        // 바로 멈춤입니다. 파티클을 지워 이펙트 시스템의 멈춤 알림으로 풀에 돌아가게 합니다(설계 P3).
        private void StopNow()
        {
            _released = true;
            _seconds = 0f;
            ClearOverride();
            foreach (Transform child in Children())
                if (child.TryGetComponent(out ParticleSystem particles))
                    particles.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        /// <summary>숨기며 끈 그리기를 다시 켭니다. 숨긴 적이 없으면 아무것도 하지 않습니다. 창구가 이펙트를 모두 풀로 돌리기 전에도 부릅니다.</summary>
        internal void ShowRenderers()
        {
            _hidden = false;
            for (int i = 0; i < _hiddenRenderers.Count; i++)
                if (_hiddenRenderers[i] != null)
                    _hiddenRenderers[i].enabled = true;
            _hiddenRenderers.Clear();
        }

        // 자식 이펙트의 켜진 그리기를 끕니다(입자는 계속 돎). 이미 숨겼으면 그대로입니다.
        private void HideRenderers()
        {
            if (_hidden)
                return;
            _hidden = true;
            foreach (Transform child in Children())
                foreach (Renderer renderer in child.GetComponentsInChildren<Renderer>())
                    if (renderer.enabled)
                    {
                        renderer.enabled = false;
                        _hiddenRenderers.Add(renderer);
                    }
        }

        /// <summary>건 색 덮어쓰기를 모두 지웁니다(재질 칸마다 블록을 비움). 걸지 않았으면 아무것도 하지 않습니다. 창구가 이펙트를 모두 풀로 돌리기 전에도 부릅니다.</summary>
        internal void ClearOverride()
        {
            for (int r = 0; r < _overridden.Count; r++)
            {
                Renderer renderer = _overridden[r];
                if (renderer == null)
                    continue;
                renderer.GetSharedMaterials(_materials);
                for (int m = 0; m < _materials.Count; m++)
                    renderer.SetPropertyBlock(null, m);
            }
            _overridden.Clear();
            _materials.Clear();
        }

        // 받침이 지워질 때(창구 해제) 숨긴 그리기·색 덮어쓰기를 되돌립니다. 이펙트는 그 전에 풀로 돌아가 있습니다.
        private void OnDestroy()
        {
            ShowRenderers();
            ClearOverride();
        }

        // 자식 목록입니다. 멈춤 알림이 이펙트를 풀로 돌리며 부모를 바꿀 수 있어 먼저 모아 둡니다.
        private List<Transform> Children()
        {
            _children.Clear();
            for (int i = 0; i < transform.childCount; i++)
                _children.Add(transform.GetChild(i));
            return _children;
        }
    }
}
