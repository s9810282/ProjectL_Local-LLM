using System;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Terrain.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces
{
    /// <summary>
    /// 모래지옥이 유닛 하나를 옮기는 조각입니다(모래지옥 View 설계 QS4, 계획 Tc.6). 자세 대여 하나 안에서 세 구간을 지납니다:
    /// 입구에서 깊이만큼 가라앉기(점점 빨라짐) → 출구 아래 깊이에서 숨음 → 출구에서 올라오기(끝에서 느려짐, 바퀴 수만큼 돎).
    /// 경로가 없다는 Core 성질 그대로 바닥 위를 지나지 않습니다. 끝 자세는 호출자가 넘긴 착지 자세(도착 칸의 서 있는 자세)라서
    /// 사실 반영·자세 반환과 이어져도 튀지 않습니다(토네이도 들어 올림과 같은 규칙, 계획 TP-15). 곡선 식은 가라앉기·올라오기 조각과 같은 원본을 씁니다(TP-3).
    /// </summary>
    internal sealed class CombatQuicksandTransportPiece : ICombatPresentationPiece
    {
        private readonly EntityId _unit;
        private readonly Pose _landing;
        private readonly QuicksandPresentationSettingsData _settings;
        private readonly Vector3 _up;
        private ICombatUnitPose _pose;
        private Vector3 _start;
        private Quaternion _startRotation;
        private float _elapsed;
        private bool _ended;

        /// <param name="unit">자세 채널을 빌린 참가자입니다. 조립이 그 채널을 적어야 합니다.</param>
        /// <param name="landing">도착 칸에 서 있을 표시 자세입니다. 올라오기의 끝 위치·회전입니다.</param>
        /// <param name="settings">모래지옥 연출 설정입니다(시간·깊이·바퀴 수).</param>
        /// <param name="worldUp">필드의 위쪽 축입니다. 길이가 0이면 월드 위쪽을 씁니다.</param>
        internal CombatQuicksandTransportPiece(EntityId unit, Pose landing, QuicksandPresentationSettingsData settings, Vector3 worldUp)
        {
            if (unit.IsEmpty)
                throw new ArgumentException("모래지옥이 옮길 유닛이 비어 있습니다.", nameof(unit));
            if (!float.IsFinite(landing.position.sqrMagnitude))
                throw new ArgumentException("모래지옥 착지 위치가 올바르지 않습니다.", nameof(landing));
            _unit = unit;
            _landing = landing;
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _up = worldUp.sqrMagnitude > 0f ? worldUp.normalized : Vector3.up;
        }

        public bool IsEnded => _ended;

        public void Begin(CombatPieceContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            _pose = context.Pose(_unit);
            _start = _pose.Position;
            _startRotation = _pose.Rotation;
            _elapsed = 0f;
            _ended = Apply();
        }

        public void Tick(float deltaTime)
        {
            _elapsed += deltaTime;
            _ended = Apply();
        }

        public void Cancel()
        {
        }

        /// <summary>지금 경과로 자세를 놓습니다. 끝났으면 true입니다(끝 자세는 착지 자세 그대로).</summary>
        private bool Apply()
        {
            QuicksandPresentationSettingsData settings = _settings;
            if (_elapsed >= settings.TotalSeconds)
            {
                _pose.ApplyPose(_landing.position, _landing.rotation);
                return true;
            }
            if (_elapsed < settings.SinkSeconds)
            {
                float sink = CombatSinkPiece.SinkDistance(_elapsed, settings.SinkSeconds, settings.Depth);
                _pose.ApplyPose(_start - (_up * sink), _startRotation);
                return false;
            }
            float riseElapsed = _elapsed - settings.RiseStartSeconds;
            // 숨은 동안은 진행률 0(출구 아래 깊이)입니다.
            float progress = riseElapsed <= 0f ? 0f : settings.RiseSeconds <= 0f ? 1f : Mathf.Clamp01(riseElapsed / settings.RiseSeconds);
            CombatRisePiece.RisePose(_landing.position, _landing.rotation, _up, settings.Depth, settings.RiseTurns, progress,
                out Vector3 position, out Quaternion rotation);
            _pose.ApplyPose(position, rotation);
            return false;
        }
    }
}
