using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Handlers
{
    /// <summary>기존 Gate 해제 뒤 Structure의 피격 피드백과 사실 반영을 수행합니다.</summary>
    internal sealed class CombatStructureEventHandler : CombatEventHandler
    {
        private readonly CombatStructureHitFeedback _feedback;
        private readonly Action<StructureCombatFacts> _apply;
        private readonly Func<CombatEvent, bool> _isSplit;
        private readonly Action<CombatObstacleDurabilityEvent> _beforeDurabilityApplied;
        /// <summary>파괴 큐 없이 피격 큐·숫자·사실만 다루는 조립입니다. 운영 조립은 피드백을 받는 생성자를 씁니다(사건 Presenter).</summary>
        internal CombatStructureEventHandler(Func<EntityId, Pose?> body, Action<EntityKey, EntityId, Pose> cue,
            Action<Vector3, int> damage, Action<StructureCombatFacts> apply)
            : this(new CombatStructureHitFeedback(body, cue, (_, __, ___) => { }, damage), apply)
        {
        }

        /// <param name="isSplit">연발 연결이 없으면 전체 숫자를 표시하는 기존 단독 처리 경로입니다.</param>
        /// <param name="beforeDurabilityApplied">장애물 타수 바뀜(사건 52)을 반영하기 직전, 아직 보이는 표시로 할 일입니다(무너질 기둥 모델 사본 세우기, 2026-11-21 사용자). 없으면 null입니다.</param>
        internal CombatStructureEventHandler(CombatStructureHitFeedback feedback, Action<StructureCombatFacts> apply,
            Func<CombatEvent, bool> isSplit = null, Action<CombatObstacleDurabilityEvent> beforeDurabilityApplied = null)
        {
            _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
            _apply = apply ?? throw new ArgumentNullException(nameof(apply));
            _isSplit = isSplit;
            _beforeDurabilityApplied = beforeDurabilityApplied;
        }

        internal override bool TryBeginBeforeFacts(CombatEvent e, Action completed, int version) =>
            TryBeginBeforeFacts(e, e, completed, version);

        internal override bool TryBeginBeforeFacts(CombatEvent e, CombatEvent original, Action completed, int version)
        {
            // 장애물 타수 바뀜(사건 52)은 잃은 타수 숫자만 냅니다. 피격 큐는 뒤따르는 장애물 반응 사건이 냅니다(기둥·플랫폼 View 설계 PP2).
            if (e is CombatObstacleDurabilityEvent durability)
            {
                _feedback.ShowObstacleHits(durability);
                return false;
            }
            _feedback.ShowHit((CombatStructureEvent)e, _isSplit?.Invoke(original) != true);
            return false;
        }

        internal override void ApplyFacts(CombatEvent e)
        {
            if (e is CombatObstacleDurabilityEvent durability)
            {
                // 타수 0이 된 장애물(기둥 포함)은 이 순간 사라집니다. 무너질 기둥은 사라지기 직전 같은 모습의 사본을 세워 두고,
                // 붕괴 클립·잔해는 뒤따르는 사건 53·54가 냅니다(기둥·플랫폼 View 설계 PP3, 2026-11-21 사용자).
                _beforeDurabilityApplied?.Invoke(durability);
                _apply(durability.Final);
                return;
            }
            _apply(((CombatStructureEvent)e).Final);
        }
    }
}
