using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces
{
    /// <summary>
    /// 1장 보스 확성기 하나를 맡은 음파 열로 옮기는 조각입니다(1장 보스 설계 §7 SW13, 계획 §4.1 Tc.1). 시작 = 지금 자리, 끝 = 도착입니다.
    /// 모든 확성기가 같은 시간(값 표 <c>speakerMoveSeconds</c>)으로 함께 도착합니다(설계 P7). 화면 표시일 뿐이라 지나가는 칸·유닛에 아무 판정도 만들지 않습니다.
    /// </summary>
    /// <remarks>
    /// 시작할 때 확성기의 열(<see cref="FieldStage1BossSpeaker.Column"/>)을 도착 열로 바꿉니다. 결과 끝 다시 맞추기는 그 열의 자리에 세우므로,
    /// 취소되거나 결과 끝이 먼저 와도 도착 자리와 같습니다. 취소하면 도착 자리로 바로 옮깁니다. 확성기가 지워졌으면 바로 끝납니다.
    /// </remarks>
    internal sealed class CombatSpeakerMovePiece : ICombatPresentationPiece
    {
        private readonly FieldStage1BossSpeaker _speaker;
        private readonly int _column;
        private readonly Pose _destination;
        private readonly float _seconds;
        private readonly bool _smooth;
        private Pose _origin;
        private float _elapsed;

        /// <param name="destination">맡은 열의 확성기 자리입니다(<c>FieldStage1BossSpeakers.PoseAt</c>).</param>
        /// <param name="seconds">가는 시간입니다(0 이상, 0이면 시작에 바로 도착).</param>
        /// <param name="smooth">처음·끝이 느린 부드러운 이동인지입니다(아니면 일정 속도).</param>
        internal CombatSpeakerMovePiece(FieldStage1BossSpeaker speaker, int column, Pose destination, float seconds, bool smooth)
        {
            _speaker = speaker != null ? speaker : throw new ArgumentNullException(nameof(speaker));
            if (column < 0) throw new ArgumentOutOfRangeException(nameof(column));
            if (!float.IsFinite(seconds) || seconds < 0f) throw new ArgumentOutOfRangeException(nameof(seconds));
            _column = column;
            _destination = destination;
            _seconds = seconds;
            _smooth = smooth;
        }

        public bool IsEnded { get; private set; }

        public void Begin(CombatPieceContext context)
        {
            _elapsed = 0f;
            IsEnded = false;
            if (_speaker == null)
            {
                IsEnded = true;
                return;
            }
            _speaker.Column = _column;
            // 예고 이동이 남아 있으면 여기서 자리를 넘겨받습니다(둘이 같은 Transform을 옮기지 않게).
            _speaker.StopMove();
            Transform root = _speaker.transform;
            _origin = new Pose(root.position, root.rotation);
            if (_seconds <= 0f)
                Arrive();
        }

        public void Tick(float deltaTime)
        {
            if (IsEnded) return;
            if (_speaker == null)
            {
                IsEnded = true;
                return;
            }
            _elapsed = Mathf.Min(_elapsed + deltaTime, _seconds);
            float t = _elapsed / _seconds;
            if (_smooth) t = Mathf.SmoothStep(0f, 1f, t);
            _speaker.transform.SetPositionAndRotation(Vector3.Lerp(_origin.position, _destination.position, t),
                Quaternion.Slerp(_origin.rotation, _destination.rotation, t));
            if (_elapsed >= _seconds)
                Arrive();
        }

        public void Cancel()
        {
            if (IsEnded) return;
            Arrive();
        }

        private void Arrive()
        {
            IsEnded = true;
            if (_speaker != null)
                _speaker.transform.SetPositionAndRotation(_destination.position, _destination.rotation);
        }
    }
}
