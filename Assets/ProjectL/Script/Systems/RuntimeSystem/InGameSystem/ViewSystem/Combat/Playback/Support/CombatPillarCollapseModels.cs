using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.ErrorHandling;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Environment;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support
{
    /// <summary>
    /// 무너질 기둥의 모델 사본을 사건 52(타수 0)부터 세워 두고, 사건 53에서 붕괴 클립을 재생하는 동안 쥐고 있는 곳입니다(기둥 붕괴 연출, 2026-11-21 사용자).
    /// </summary>
    /// <remarks>
    /// <para>
    /// 기둥 표시는 타수 0이 된 사실 반영(사건 52) 때 다른 장애물처럼 사라집니다. 사건 53은 묶음 밖 장벽이라 그 사이에 다른 피격 반응이 끝나기를 기다릴 수 있어,
    /// 그동안 기둥이 비지 않게 표시가 사라지기 직전 같은 자리·회전·배율의 사본을 세워 둡니다. 사건 53의 처리기가 <see cref="StartCollapse"/>로 재생을 시작합니다.
    /// 세울지는 결과 시작(<see cref="Begin"/>)에 모은 낙하 사건이 그 52 사건을 가리키는지로 정합니다(Core 낙하 조건을 따로 베끼지 않음, 2026-11-22 검토 M4).
    /// </para>
    /// <para>
    /// 붕괴 하나는 끝 알림 하나를 맡깁니다(잔해 드러내기). 재생이 끝까지 가면 그 알림을 "끝남"으로, 연출 취소·해제나 모델이 바깥에서 지워진 경우는 "취소"로 한 번 부릅니다
    /// (2026-11-22 검토 M1·M3·L3 — 취소면 받는 쪽이 잔해를 새로 만들지 않고 숨긴 것만 드러냄).
    /// 결과 끝(<see cref="EndResult"/>)에는 아직 쓰지 않은 사본을 지우고 바깥에서 지워진 붕괴를 취소로 마칩니다. 무너지는 중인 사본은 잔해로 바꾸는 시각에 스스로 사라집니다.
    /// 연출 취소·해제(<see cref="Clear"/>)는 무너지는 중인 사본까지 모두 지웁니다.
    /// </para>
    /// </remarks>
    internal sealed class CombatPillarCollapseModels
    {
        private readonly Func<EntityId, GameObject> _copy;
        private readonly Dictionary<EntityId, GameObject> _held = new();
        // 무너지는 중인 기둥마다 모델과 맡긴 끝 알림(참 = 취소)입니다.
        private readonly Dictionary<EntityId, Collapse> _collapsing = new();
        // 이번 결과에서 낙하 사건마다 뒤따르는 기둥 지형 사건(54)입니다. 바꿔치기 순간 잔해를 사건 54보다 먼저 놓는 데 씁니다(2026-11-22 사용자 "연기 끝나고 잔해 나옴").
        private readonly Dictionary<CombatPillarFallEvent, List<CombatPillarTerrainEvent>> _terrains = new();
        // 이번 결과에서 낙하 사건이 가리키는 파괴 사건(52)입니다. 이 사건만 사본을 세웁니다. 사건 객체 그대로 비교합니다(Core가 같은 객체를 넣음).
        private readonly HashSet<CombatObstacleDurabilityEvent> _falling = new();
        private readonly List<EntityId> _pillars = new();

        private readonly struct Collapse
        {
            internal Collapse(GameObject model, Action<bool> finished)
            {
                Model = model;
                Finished = finished;
            }

            internal GameObject Model { get; }
            internal Action<bool> Finished { get; }
        }

        /// <param name="copy">그 개체의 지금 표시와 같은 사본을 만듭니다. 표시가 없으면 null입니다.</param>
        internal CombatPillarCollapseModels(Func<EntityId, GameObject> copy)
        {
            _copy = copy ?? throw new ArgumentNullException(nameof(copy));
        }

        /// <summary>결과 하나의 낙하 → 지형 사건 목록과 낙하가 가리키는 파괴 사건을 새로 채웁니다(결과 시작).</summary>
        internal void Begin(CombatResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            _terrains.Clear();
            _falling.Clear();
            IReadOnlyList<CombatEvent> events = result.Events;
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i] is CombatPillarFallEvent fall)
                {
                    _falling.Add(fall.Destruction);
                    continue;
                }
                if (events[i] is not CombatPillarTerrainEvent terrain) continue;
                if (!_terrains.TryGetValue(terrain.Fall, out List<CombatPillarTerrainEvent> list))
                    _terrains.Add(terrain.Fall, list = new List<CombatPillarTerrainEvent>(3));
                list.Add(terrain);
            }
        }

        /// <summary>그 낙하 뒤에 오는 기둥 지형 사건들입니다. 없으면 빈 목록입니다.</summary>
        internal IReadOnlyList<CombatPillarTerrainEvent> TerrainOf(CombatPillarFallEvent fall) =>
            fall != null && _terrains.TryGetValue(fall, out List<CombatPillarTerrainEvent> list) ? list : Array.Empty<CombatPillarTerrainEvent>();

        /// <summary>이 파괴 뒤에 기둥 낙하(사건 53)가 따르면 지금 표시의 사본을 세워 둡니다. 표시가 사라지기 전에 불러야 합니다.</summary>
        internal void HoldIfFalling(CombatObstacleDurabilityEvent e)
        {
            if (e == null || !_falling.Contains(e)) return;
            EntityId id = e.ObstacleId;
            if (_held.Remove(id, out GameObject old)) Destroy(old);
            GameObject copy = _copy(id);
            if (copy != null) _held.Add(id, copy);
        }

        /// <summary>세워 둔 사본이 있는지입니다.</summary>
        internal bool IsHeld(EntityId pillar) => _held.ContainsKey(pillar);

        /// <summary>
        /// 세워 둔 사본을 <paramref name="facing"/>으로 돌리고 붕괴 클립을 재생합니다. 사본은 잔해로 바꾸는 시각(<paramref name="stopSeconds"/>, 없으면 클립 끝)에 스스로 사라집니다.
        /// 사본이 없으면 false이고 <paramref name="finished"/>는 부르지 않습니다.
        /// </summary>
        /// <param name="landings">낙하 칸 순서(하단 → 상단)의 월드 착지 자리입니다. null 항목은 클립 그대로입니다.</param>
        /// <param name="finished">붕괴가 끝날 때 한 번 부릅니다. 인자는 취소인지입니다(재생 끝 = 거짓, 연출 취소·해제·바깥 지움 = 참). null이면 부르지 않습니다.</param>
        internal bool StartCollapse(EntityId pillar, AnimationClip clip, Quaternion facing, IReadOnlyList<Vector3?> landings, float? stopSeconds,
            Action<bool> finished)
        {
            if (clip == null) throw new ArgumentNullException(nameof(clip));
            if (!_held.Remove(pillar, out GameObject model)) return false;
            try
            {
                CombatPillarCollapsePlayer.Play(model, clip, facing, landings, () => Finish(pillar, cancelled: false), stopSeconds);
            }
            catch
            {
                Destroy(model);
                throw;
            }
            // 재생을 시작한 뒤에 맡깁니다. 시작이 실패하면 알림이 남지 않습니다(2026-11-22 검토 L2).
            _collapsing[pillar] = new Collapse(model, finished);
            return true;
        }

        /// <summary>그 기둥의 붕괴 클립이 아직 재생 중인지입니다. 모델이 바깥에서 지워졌으면 거짓입니다.</summary>
        internal bool IsCollapsing(EntityId pillar) => _collapsing.TryGetValue(pillar, out Collapse collapse) && collapse.Model != null;

        // 붕괴 하나를 마치고 맡긴 알림을 한 번 부릅니다. 이미 마쳤으면 아무 일도 하지 않습니다.
        private void Finish(EntityId pillar, bool cancelled)
        {
            if (!_collapsing.Remove(pillar, out Collapse collapse)) return;
            collapse.Finished?.Invoke(cancelled);
        }

        /// <summary>세워 둔 사본을 지웁니다(붕괴 없이 끝나는 길). 없으면 아무 일도 하지 않습니다.</summary>
        internal void Discard(EntityId pillar)
        {
            if (_held.Remove(pillar, out GameObject model)) Destroy(model);
        }

        /// <summary>
        /// 결과 끝입니다: 아직 쓰지 않은 사본을 지우고, 모델이 바깥에서 지워져 끝 알림이 오지 않을 붕괴를 취소로 마칩니다. 무너지는 중인 사본은 그대로 둡니다.
        /// </summary>
        internal void EndResult()
        {
            DestroyHeld();
            if (_collapsing.Count == 0) return;
            _pillars.Clear();
            foreach (KeyValuePair<EntityId, Collapse> pair in _collapsing)
                if (pair.Value.Model == null) _pillars.Add(pair.Key);
            FinishCancelled();
        }

        /// <summary>세워 둔 사본과 무너지는 중인 사본을 모두 지우고 붕괴를 취소로 마칩니다(연출 취소·해제). 여러 번 불려도 안전합니다.</summary>
        internal void Clear()
        {
            _terrains.Clear();
            _falling.Clear();
            DestroyHeld();
            if (_collapsing.Count == 0) return;
            _pillars.Clear();
            foreach (KeyValuePair<EntityId, Collapse> pair in _collapsing)
            {
                Destroy(pair.Value.Model);
                _pillars.Add(pair.Key);
            }
            FinishCancelled();
        }

        // _pillars의 붕괴를 취소로 마칩니다. 알림 하나가 실패해도 나머지를 마치고 끝에 모아 던집니다(2026-11-22 검토 L1).
        private void FinishCancelled()
        {
            List<Exception> errors = null;
            for (int i = 0; i < _pillars.Count; i++)
            {
                EntityId pillar = _pillars[i];
                CleanupErrors.Try(() => Finish(pillar, cancelled: true), ref errors);
            }
            _pillars.Clear();
            CleanupErrors.ThrowIfAny(errors, "[CombatPillarCollapseModels] 기둥 붕괴를 마치는 중 실패했습니다.");
        }

        private void DestroyHeld()
        {
            if (_held.Count == 0) return;
            foreach (GameObject copy in _held.Values) Destroy(copy);
            _held.Clear();
        }

        private static void Destroy(GameObject model)
        {
            if (model == null) return;
            if (Application.isPlaying) Object.Destroy(model);
            else Object.DestroyImmediate(model);
        }
    }
}
