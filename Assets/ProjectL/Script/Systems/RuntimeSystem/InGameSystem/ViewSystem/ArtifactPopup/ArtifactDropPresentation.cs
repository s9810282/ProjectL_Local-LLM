using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Artifact.Item;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.ArtifactPopup
{
    /// <summary>
    /// 배치에 성공한 아티팩트의 Drop 애니메이션을 시작하고, 정해 둔 시각에 드롭 이펙트를 냅니다(아티팩트 Drop·Idle 설계 §4·§5, 계획 c.3).
    /// 팝업 뷰가 <c>Configure</c>에서 한 번 만들고 갖습니다(계획 TP-7). Buffer·Core를 모르고, 대상은 배치 모델 보관부에서 찾습니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 이펙트 내는 시각은 연출 값이 Drop 시작부터 흐른 초로 미리 정렬해 둡니다(계획 TP-18). 여기서는 Drop마다 시작 시각과 커서만 들고,
    /// 매 프레임 흐른 시간까지의 항목을 목록 순서로 모두 냅니다. 한 프레임이 길어도 지난 항목을 빠뜨리지 않습니다.
    /// 시간은 게임 시간(<see cref="Time.time"/>)이라 모델 그래프와 같은 시계이고, timeScale이 0이면 함께 멈춥니다.
    /// </para>
    /// <para>이펙트 자리는 Drop을 시작할 때 판 위 확정 자세로 한 번 정하고, 모델 애니메이션을 따라가지 않습니다(설계 §3.2).</para>
    /// </remarks>
    internal sealed class ArtifactDropPresentation
    {
        private readonly ArtifactPlacedModels _models;
        private readonly ArtifactDropEffects _effects;
        // 이펙트를 아직 다 내지 않은 Drop입니다. 다시 쓰는 목록이라 Drop이 끝나도 할당이 남지 않습니다.
        private readonly List<ActiveDrop> _active = new();

        internal ArtifactDropPresentation(ArtifactPlacedModels models, ArtifactDropEffects effects)
        {
            _models = models ?? throw new ArgumentNullException(nameof(models));
            _effects = effects ?? throw new ArgumentNullException(nameof(effects));
        }

        /// <summary>대상의 Drop을 시작합니다. 같은 인스턴스가 진행 중이면 안 낸 이펙트를 버리고 처음부터 다시 시작합니다.</summary>
        /// <exception cref="InvalidOperationException">그 인스턴스가 지금 보드 표시에 없을 때입니다.</exception>
        internal void PlayDrop(int instanceId)
        {
            if (!_models.TryGetPlacement(instanceId, out ArtifactModelPlayback playback,
                    out ArtifactPresentationData presentation, out Pose pose))
            {
                throw new InvalidOperationException(
                    $"[ArtifactDropPresentation] 배치 성공 결과의 인스턴스가 지금 보드 표시에 없습니다. InstanceId: {instanceId}");
            }
            RemoveActive(instanceId);
            if (presentation == null) return;
            playback?.PlayDrop();
            if (presentation.DropEffects.Count > 0)
                _active.Add(new ActiveDrop(instanceId, presentation, pose, Time.time, 0));
        }

        /// <summary>
        /// 시작한 Drop의 이펙트를 시각에 맞춰 냅니다. 진행 중인 Drop이 없으면 바로 돌아갑니다. 표시 중일 때 뷰 Tick이 매 프레임 부릅니다.
        /// </summary>
        internal void Tick()
        {
            if (_active.Count == 0) return;
            float now = Time.time;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                ActiveDrop drop = _active[i];
                IReadOnlyList<ArtifactPresentationData.TimedEffect> effects = drop.Presentation.DropEffects;
                float elapsed = now - drop.StartTime;
                int cursor = drop.Cursor;
                while (cursor < effects.Count && effects[cursor].FireSeconds <= elapsed)
                {
                    ArtifactDropEffect effect = effects[cursor].Effect;
                    cursor++;
                    // 낸 뒤 실패하면 같은 항목을 다시 내지 않도록 커서를 먼저 옮깁니다.
                    _active[i] = drop.WithCursor(cursor);
                    _effects.Play(effect.Effect, drop.Pose.position + drop.Pose.rotation * effect.PositionOffset,
                        drop.Pose.rotation * effect.RotationOffset);
                }
                if (cursor >= effects.Count) _active.RemoveAt(i);
            }
        }

        /// <summary>
        /// 판의 모델을 다시 집을 때 그 인스턴스의 Drop과 안 낸 이펙트를 취소합니다. 이미 낸 이펙트는 제자리에서 스스로 끝납니다(설계 §4).
        /// </summary>
        internal void Cancel(int instanceId)
        {
            RemoveActive(instanceId);
            _models.PlaybackOf(instanceId)?.StopDrop();
        }

        /// <summary>팝업을 숨길 때 안 낸 이펙트를 모두 버리고 낸 이펙트를 거둡니다. 나중에 몰아서 내지 않습니다.</summary>
        internal void CancelAll()
        {
            _active.Clear();
            _effects.StopAll();
        }

        private void RemoveActive(int instanceId)
        {
            for (int i = _active.Count - 1; i >= 0; i--)
                if (_active[i].InstanceId == instanceId) _active.RemoveAt(i);
        }

        private readonly struct ActiveDrop
        {
            internal ActiveDrop(int instanceId, ArtifactPresentationData presentation, Pose pose, float startTime, int cursor)
            {
                InstanceId = instanceId;
                Presentation = presentation;
                Pose = pose;
                StartTime = startTime;
                Cursor = cursor;
            }

            internal int InstanceId { get; }
            internal ArtifactPresentationData Presentation { get; }
            internal Pose Pose { get; }
            internal float StartTime { get; }
            internal int Cursor { get; }

            internal ActiveDrop WithCursor(int cursor) => new(InstanceId, Presentation, Pose, StartTime, cursor);
        }
    }
}
