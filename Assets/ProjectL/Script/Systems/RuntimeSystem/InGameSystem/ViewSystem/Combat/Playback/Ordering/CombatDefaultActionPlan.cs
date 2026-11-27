using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Ordering
{
    /// <summary>
    /// 지금 규칙 그대로의 계획입니다(행동 단위 연출 순서 설계 AO5 "기본 계획", 계획 TP-2·Ta.2).
    /// Core 순서대로 하나씩 재생하고, 같은 "같은 순간" 묶음(<see cref="CombatConcurrentGroups"/>)이면서 주체가 다를 때만 겹칩니다(동시 처리 설계 C2).
    /// 묶음 해석과 그 특수 규칙은 결과 전체를 보는 <see cref="CombatConcurrentGroups"/>가 그대로 갖고, 이 계획은 그 답을 읽어 옛 순차 재생기 규칙을 냅니다.
    /// </summary>
    /// <remarks>
    /// 옛 <c>OrderedCombatPresentation.CanStart</c>·<c>IsOvertakable</c>를 옮긴 것입니다. 동작은 같습니다.
    /// 공격이 아닌 행동은 모든 행동이 계획을 가질 때까지 이 계획을 씁니다(설계 AO7).
    /// </remarks>
    internal sealed class CombatDefaultActionPlan : ICombatActionPlan
    {
        private readonly CombatConcurrentGroups _groups;

        internal CombatDefaultActionPlan(CombatConcurrentGroups groups)
        {
            _groups = groups ?? throw new ArgumentNullException(nameof(groups));
        }

        public string Name => "기본 계획";

        /// <summary>
        /// 설계 C2: 앞의 모든 사건이 완료됐거나, 같은 묶음이면서 주체가 다르면 시작 후보입니다. 같은 유닛의 걸음은 앞 사건 완료를 기다리므로 차례로 돕니다.
        /// </summary>
        public bool CanStart(int index, ICombatPlanProgress progress)
        {
            if (progress == null) throw new ArgumentNullException(nameof(progress));
            for (int j = progress.First; j < index; j++)
            {
                // 경로 끝 연출(방향 복귀·밀린 뒤 펴기)을 기다리는 걸음도 다른 진행 중 사건과 같은 규칙입니다(2026-11-23 사용자 "여기서 고쳐줘",
                // 꼬리 보스 View 계획 §6.4). 같은 묶음의 다른 대상은 지나가고(앞 대상이 펴는 동안 뒤 대상이 밀림), 같은 대상·묶음 밖 사건은 기다립니다.
                // 스스로 걷기는 공격 출처의 후속이 아니라 보통 묶음 밖이므로, 방향 복귀가 끝날 때까지 뒤 사건이 그대로 기다립니다(옛 C-1 검토 2 동작).
                // 같은 묶음의 앞 사건은 아직 시작하지 않았어도 지나갈 수 있다(설계 C2 규칙 2, 계획 C-2에서 C-1 제한을 풂).
                // 예: 걸음 Gate에 막힌 이동자 피해 뒤의 이웃 피해는 접촉 순간, 접촉 밖 후속 뒤의 관통 대상은 화살이 닿는 순간 시작한다.
                if (progress.IsCompleted(j) || _groups.CanOverlap(j, index)) continue;
                // 진행 중인 앞 사건을 이 사건이 앞질러도 되는지는 표시가 답한다(재생 계약 CanOvertake — 피격 중 같은 명중의 상태 표시).
                if (progress.IsStarted(j) && progress.Playback.CanOvertake(progress.EventAt(j), progress.EventAt(index))) continue;
                return false;
            }
            return true;
        }

        /// <summary>지금 규칙에는 출처 신호를 기다리는 시작 조건이 없어 <see cref="CanStart"/>와 같습니다(옛 출처 후속 정리 동작 그대로).</summary>
        public bool CanStartBeforeSourceEnds(int index, ICombatPlanProgress progress) => CanStart(index, progress);

        /// <summary>
        /// 묶음 밖의 미완료 사건은 뒤 사건 누구도 지나갈 수 없습니다(설계 C4 훑기 멈춤).
        /// 표시가 앞지르기를 허용한 진행 중 사건(피격 중 상태 표시)만 너머를 보고, 실제 시작은 <see cref="CanStart"/>가 사건마다 정합니다.
        /// </summary>
        public bool StopsScan(int index, ICombatPlanProgress progress)
        {
            if (progress == null) throw new ArgumentNullException(nameof(progress));
            return _groups.IsBarrier(index) && !(progress.IsStarted(index) && progress.Playback.IsOvertakable(progress.EventAt(index)));
        }

        public bool TryGetScheduledSubject(int index, out EntityId subject) => _groups.TryGetScheduledSubject(index, out subject);
    }
}
