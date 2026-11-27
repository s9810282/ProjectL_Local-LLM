using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit
{
    /// <summary>건물 피격의 표시 자격·몸 위치·출력을 공유합니다. 피해 분배와 사실 반영 시점은 호출자가 소유합니다.</summary>
    internal sealed class CombatStructureHitFeedback
    {
        private readonly Func<EntityId, Pose?> _body;
        private readonly Action<EntityKey, EntityId, Pose> _cue;
        private readonly Action<EntityKey, EntityId, Pose> _destroyedCue;
        private readonly Action<Vector3, int> _damage;

        /// <param name="destroyedCue">이 피격으로 파괴된 순간의 큐입니다(본진 파괴 이펙트). 피격 큐 바로 뒤, 사실 반영(몸이 사라짐) 전에 같은 몸 자리로 부릅니다.</param>
        internal CombatStructureHitFeedback(Func<EntityId, Pose?> body, Action<EntityKey, EntityId, Pose> cue,
            Action<EntityKey, EntityId, Pose> destroyedCue, Action<Vector3, int> damage)
        {
            _body = body ?? throw new ArgumentNullException(nameof(body));
            _cue = cue ?? throw new ArgumentNullException(nameof(cue));
            _destroyedCue = destroyedCue ?? throw new ArgumentNullException(nameof(destroyedCue));
            _damage = damage ?? throw new ArgumentNullException(nameof(damage));
        }

        /// <summary>기존 적 건물 표시 조건입니다. 고유 장애물은 자신의 피드백 경로를 사용합니다.</summary>
        internal static bool CanShow(CombatStructureEvent hit) =>
            hit.Final.Owner == Owner.Enemy && !ObstacleContentProfile.IsNativeObstacleKey(hit.Final.Definition.Key);

        /// <summary>
        /// 후속 사건 시점에 피격 큐를 한 번 냅니다. 이 피격으로 파괴됐으면 같은 몸 자리에서 파괴 큐도 냅니다(본진 파괴 이펙트).
        /// 분할하지 않은 숫자는 같은 몸 위치에 이어서 표시합니다.
        /// </summary>
        internal void ShowHit(CombatStructureEvent hit, bool showDamage)
        {
            int loss = hit.Expected.Health.CurrentHealth - hit.Final.Health.CurrentHealth;
            if (loss <= 0 || !CanShow(hit)) return;
            Pose body = RequireBody(hit);
            _cue(hit.Final.Definition.Key, hit.Final.EntityId, body);
            if (IsDestroyedBy(hit)) _destroyedCue(hit.Final.Definition.Key, hit.Final.EntityId, body);
            if (showDamage) _damage(body.position, loss);
        }

        /// <summary>이 사건 전에는 서 있었고 이 사건으로 파괴됐는지입니다.</summary>
        private static bool IsDestroyedBy(CombatStructureEvent hit) => !hit.Expected.IsDestroyed && hit.Final.IsDestroyed;

        /// <summary>
        /// 탄별 접촉의 숫자만 표시합니다. 체력·파괴는 진행하지 않습니다. 피격 큐는 앞 탄이 <see cref="ShowContactHit"/>,
        /// 마지막 탄(출처 해제가 연 Core 사건)이 <see cref="ShowHit"/>로 냅니다.
        /// </summary>
        internal void ShowDamage(CombatStructureEvent hit, int amount)
        {
            if (amount <= 0 || !CanShow(hit)) return;
            _damage(RequireBody(hit).position, amount);
        }

        /// <summary>연발 앞 탄의 접촉 피격입니다(2026-11-11). 피격 큐만 내고 숫자(<see cref="ShowDamage"/>)·체력·파괴는 진행하지 않습니다.</summary>
        internal void ShowContactHit(CombatStructureEvent hit)
        {
            if (hit == null) throw new ArgumentNullException(nameof(hit));
            if (hit.Expected.Health.CurrentHealth - hit.Final.Health.CurrentHealth <= 0 || !CanShow(hit)) return;
            _cue(hit.Final.Definition.Key, hit.Final.EntityId, RequireBody(hit));
        }

        /// <summary>
        /// 장애물 타수 바뀜(사건 52)의 숫자입니다(기둥·플랫폼 View 설계 2판 Q-PP3 B). 잃은 타수를 피격 숫자 자리에 냅니다(피해 0 맞음도 1).
        /// 피격 큐·소리는 바로 뒤의 장애물 반응 사건(<see cref="CombatObstacleReactionEvent"/>)이 지금처럼 냅니다. 몸이 없으면 숫자를 내지 않습니다.
        /// </summary>
        internal void ShowObstacleHits(CombatObstacleDurabilityEvent hit)
        {
            if (hit == null) throw new ArgumentNullException(nameof(hit));
            int lost = CombatObstacleHits.LostBy(hit);
            if (lost <= 0) return;
            if (_body(hit.Final.EntityId) is Pose body)
                _damage(body.position, lost);
        }

        private Pose RequireBody(CombatStructureEvent hit) =>
            _body(hit.Final.EntityId) ?? throw new InvalidOperationException($"Structure 피격 표시의 몸 자리가 없습니다: {hit.Final.EntityId}");
    }
}
