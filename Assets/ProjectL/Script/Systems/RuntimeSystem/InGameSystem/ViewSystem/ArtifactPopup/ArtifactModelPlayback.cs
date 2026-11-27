using System;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Artifact.Item;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.ArtifactPopup
{
    /// <summary>
    /// 아티팩트 모델 인스턴스 하나의 Idle·Drop 재생입니다(아티팩트 Drop·Idle 설계 §3.3, 계획 b.2). 모델 풀이 인스턴스마다 하나 만들고 수명을 맡습니다.
    /// Effect 서비스·Buffer·보드 좌표를 모릅니다. 위치·회전·배율은 Mapper가 인스턴스 루트에 쓰고, 이 부품은 Animator 아래만 움직입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 클립이 있는 연출을 묶을 때만 Animator를 넘겨받습니다(원래 컨트롤러·루트 모션·이벤트 켜짐을 기억하고 비움·끔, 계획 TP-5·TP-16).
    /// 클립 없는 연출을 묶으면 되돌려 줍니다. 그래프는 처음 넘겨받을 때 한 번 만들고 인스턴스 수명 동안 다시 씁니다.
    /// </para>
    /// <para>
    /// 그래프는 Unity 게임 시간으로 돌고(설계 §6), <see cref="Tick"/>은 그 시간을 읽어 Idle 반복과 Drop 끝 섞기만 맞춥니다. 별도 시계는 없습니다.
    /// Idle 클립의 반복 설정(Loop Time)이 꺼져 있어도 반복합니다(데이터에서 검사하지 않기로 함, 계획 §6.1).
    /// </para>
    /// <para>
    /// <see cref="Dispose"/>는 인스턴스가 파괴될 때(로비 씬 종료의 팝업 뷰 <c>OnDestroy</c>) 한 번만 불리므로 그래프만 없애고 Animator는 건드리지 않습니다(이미 파괴됐을 수 있음).
    /// </para>
    /// </remarks>
    internal sealed class ArtifactModelPlayback : IDisposable
    {
        private const int IdleInput = 0;
        private const int DropInput = 1;

        private readonly GameObject _model;
        private Animator _animator;
        private Transform[] _restTransforms;
        private Vector3[] _restPositions;
        private Quaternion[] _restRotations;
        private Vector3[] _restScales;
        private RuntimeAnimatorController _controller;
        private bool _applyRootMotion;
        private bool _fireEvents;
        private bool _takenOver;
        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private AnimationClipPlayable _idle;
        private AnimationClipPlayable _drop;
        private ArtifactPresentationData _bound;
        private bool _dropping;

        internal ArtifactModelPlayback(GameObject model)
        {
            _model = model != null ? model : throw new ArgumentNullException(nameof(model));
        }

        /// <summary>
        /// 연출을 묶습니다. 같은 연출이면 아무것도 하지 않고, 다른 연출이면 클립 재생 노드만 바꿉니다(옛 노드는 그래프에서 없앰, 계획 TP-19).
        /// 클립이 없는 연출(또는 null)이면 Animator를 되돌려 주고 기본 자세로 둡니다. 재생은 시작하지 않습니다(<see cref="PlayIdle"/>).
        /// </summary>
        /// <exception cref="InvalidOperationException">클립이 있는데 모델에 <see cref="ArtifactModelView"/>가 없을 때입니다(DB 검사를 거치면 오지 않음).</exception>
        internal void Bind(ArtifactPresentationData presentation)
        {
            if (ReferenceEquals(presentation, _bound)) return;
            _bound = presentation;
            if (presentation == null || !presentation.HasClip)
            {
                HandBack();
                return;
            }
            TakeOver();
            ReplaceClips(presentation);
        }

        /// <summary>Idle을 0초부터 반복합니다. Idle 클립이 없으면 기본 자세입니다. 클립 없는 연출이면 아무것도 하지 않습니다.</summary>
        internal void PlayIdle()
        {
            if (!_takenOver) return;
            _dropping = false;
            if (_drop.IsValid()) _drop.Pause();
            if (_idle.IsValid())
            {
                _idle.SetTime(0d);
                _idle.Play();
            }
            SetWeights(_idle.IsValid() ? 1f : 0f, 0f);
            _graph.Play();
        }

        /// <summary>
        /// Drop을 0초부터 한 번 재생하고, 끝나면 <see cref="Tick"/>이 Idle로 섞습니다. Drop 클립이 없으면 아무것도 하지 않습니다(Idle 그대로).
        /// </summary>
        internal void PlayDrop()
        {
            if (!_takenOver || !_drop.IsValid()) return;
            _drop.SetTime(0d);
            _drop.Play();
            _dropping = true;
            SetWeights(0f, 1f);
            _graph.Play();
        }

        /// <summary>진행 중인 Drop을 그 자리에서 끝내고 Idle/기본 자세로 돌립니다(섞지 않음). 판의 모델을 다시 집을 때 부릅니다. Idle 시간은 이어 갑니다.</summary>
        internal void StopDrop()
        {
            if (!_dropping) return;
            _dropping = false;
            _drop.Pause();
            SetWeights(_idle.IsValid() ? 1f : 0f, 0f);
        }

        /// <summary>
        /// 그래프 시간을 읽어 Idle을 감고, Drop이 끝났으면 Idle/기본 자세로 섞습니다. 표시 중일 때 팝업 Tick이 매 프레임 부릅니다. 할당하지 않습니다.
        /// </summary>
        internal void Tick()
        {
            if (!_takenOver || !_graph.IsPlaying()) return;
            if (_idle.IsValid())
            {
                double length = _bound.IdleClip.length;
                double time = _idle.GetTime();
                if (length > 0d && time >= length) _idle.SetTime(time % length);
            }
            if (!_dropping) return;
            double end = _bound.DropClip.length;
            double local = _drop.GetTime();
            if (local < end) return;

            float idleWeight = _idle.IsValid() ? 1f : 0f;
            float blend = _bound.ToIdleBlendSeconds;
            float since = (float)((local - end) / _bound.DropSpeed);
            float progress = blend > 0f ? Mathf.Clamp01(since / blend) : 1f;
            if (progress < 1f)
            {
                SetWeights(idleWeight * progress, 1f - progress);
                return;
            }
            _dropping = false;
            _drop.Pause();
            SetWeights(idleWeight, 0f);
        }

        /// <summary>풀로 돌아갈 때 부릅니다. 그래프를 멈추고 기본 자세로 되돌립니다. Animator 넘겨받기와 그래프는 다시 빌릴 때를 위해 남깁니다.</summary>
        internal void Release()
        {
            if (!_takenOver) return;
            _dropping = false;
            _graph.Stop();
            RestorePose();
        }

        /// <summary>그래프를 없앱니다. 인스턴스가 파괴될 때 한 번만 부릅니다(로비 씬 종료). Animator는 건드리지 않습니다.</summary>
        public void Dispose()
        {
            if (_graph.IsValid()) _graph.Destroy();
            _graph = default;
            _mixer = default;
            _idle = default;
            _drop = default;
            _bound = null;
            _takenOver = false;
            _dropping = false;
        }

        private void TakeOver()
        {
            if (_takenOver) return;
            if (_animator == null)
            {
                ArtifactModelView view = ArtifactModelView.FindIn(_model)
                    ?? throw new InvalidOperationException(
                        $"[ArtifactModelPlayback] 연출에 클립이 있는데 모델 '{_model.name}'에 ArtifactModelView가 없습니다.");
                _animator = view.Animator;
                CaptureRestPose();
            }
            _controller = _animator.runtimeAnimatorController;
            _applyRootMotion = _animator.applyRootMotion;
            _fireEvents = _animator.fireEvents;
            _animator.runtimeAnimatorController = null;
            _animator.applyRootMotion = false;
            _animator.fireEvents = false;
            if (!_graph.IsValid())
            {
                _graph = PlayableGraph.Create($"ArtifactModel:{_model.name}");
                _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
                var output = AnimationPlayableOutput.Create(_graph, "Artifact", _animator);
                _mixer = AnimationMixerPlayable.Create(_graph, 2);
                output.SetSourcePlayable(_mixer);
            }
            _takenOver = true;
        }

        private void HandBack()
        {
            if (!_takenOver) return;
            _dropping = false;
            _graph.Stop();
            RestorePose();
            _animator.runtimeAnimatorController = _controller;
            _animator.applyRootMotion = _applyRootMotion;
            _animator.fireEvents = _fireEvents;
            _controller = null;
            _takenOver = false;
        }

        private void ReplaceClips(ArtifactPresentationData presentation)
        {
            _dropping = false;
            DestroyInput(ref _idle, IdleInput);
            DestroyInput(ref _drop, DropInput);
            if (presentation.IdleClip != null)
                _idle = CreateInput(presentation.IdleClip, presentation.IdleSpeed, IdleInput);
            if (presentation.DropClip != null)
            {
                _drop = CreateInput(presentation.DropClip, presentation.DropSpeed, DropInput);
                _drop.Pause();
            }
            SetWeights(0f, 0f);
        }

        private AnimationClipPlayable CreateInput(AnimationClip clip, float speed, int input)
        {
            AnimationClipPlayable playable = AnimationClipPlayable.Create(_graph, clip);
            playable.SetSpeed(speed);
            _graph.Connect(playable, 0, _mixer, input);
            return playable;
        }

        private void DestroyInput(ref AnimationClipPlayable playable, int input)
        {
            if (!playable.IsValid()) return;
            _graph.Disconnect(_mixer, input);
            playable.Destroy();
            playable = default;
        }

        private void SetWeights(float idle, float drop)
        {
            _mixer.SetInputWeight(IdleInput, idle);
            _mixer.SetInputWeight(DropInput, drop);
        }

        // Animator 아래 Transform의 기본 로컬 자세를 처음 넘겨받을 때 한 번 저장합니다(설계 §3.3). 인스턴스는 그때 풀에서 막 나온 기본 자세입니다.
        private void CaptureRestPose()
        {
            _restTransforms = _animator.GetComponentsInChildren<Transform>(true);
            int count = _restTransforms.Length;
            _restPositions = new Vector3[count];
            _restRotations = new Quaternion[count];
            _restScales = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                Transform item = _restTransforms[i];
                _restPositions[i] = item.localPosition;
                _restRotations[i] = item.localRotation;
                _restScales[i] = item.localScale;
            }
        }

        private void RestorePose()
        {
            if (_restTransforms == null) return;
            for (int i = 0; i < _restTransforms.Length; i++)
            {
                Transform item = _restTransforms[i];
                if (item == null) continue;
                item.localPosition = _restPositions[i];
                item.localRotation = _restRotations[i];
                item.localScale = _restScales[i];
            }
        }
    }
}
