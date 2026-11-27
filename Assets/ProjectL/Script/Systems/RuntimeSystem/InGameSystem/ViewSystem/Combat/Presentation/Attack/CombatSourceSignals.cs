using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Attack
{
    /// <summary>
    /// 결과 동안 남는 공격 출처 신호의 읽기입니다(행동 단위 연출 순서 계획 TP-5). 행동 계획이 시작 조건(출처가 그 대상을 해제한 뒤·출처 전체 종료 뒤)을 묻습니다.
    /// </summary>
    internal interface ICombatSourceSignals
    {
        /// <summary>그 출처가 그 대상을 해제했는지(맞은 순간이 지났는지)입니다.</summary>
        bool IsReleased(CombatEvent source, EntityId target);

        /// <summary>그 출처가 사건 완료(순차 진행 허용)를 알렸는지입니다.</summary>
        bool HasCompleted(CombatEvent source);

        /// <summary>그 출처의 연출과 자원 정리가 모두 끝났는지(전체 종료)입니다.</summary>
        bool HasEnded(CombatEvent source);

        /// <summary>
        /// 그 출처가 지금 Gate에 열려 있는지(출처 수명 시작 ~ 전체 종료·취소)입니다. 출처 사건이 완료됐는데 열려 있지 않으면 끝났거나 Gate를 열지 못한 것입니다(박자 계기 규칙).
        /// </summary>
        bool IsOpen(CombatEvent source);

        /// <summary>그 출처가 그 대상에 처음 닿았는지입니다(클립 공격은 늘 알림 — 연발 첫 탄·관통 그 대상, 묶음 끝 검토 M3). 접촉 알림을 내지 않는 출처(단타 근접 등)는 늘 거짓입니다.</summary>
        bool IsContacted(CombatEvent source, EntityId target);
    }

    /// <summary>
    /// 공격 Gate(<see cref="CombatHitGate"/>)가 내는 신호를 결과 하나 동안 남깁니다(행동 단위 연출 순서 계획 TP-5·Ta.5).
    /// Gate는 출처가 끝나면 해제 기록을 비우므로(<see cref="CombatHitGate.EndAnimation"/>), 끝난 출처의 신호를 묻는 자리(행동 계획)는 이 기록을 읽습니다.
    /// </summary>
    /// <remarks>
    /// 신호의 원본은 Gate 하나입니다. 이 객체는 기록만 하고 판단하지 않습니다. 결과 시작·취소에 공격 재생(<see cref="CombatAttackPlayback"/>)이 비웁니다.
    /// 한 결과의 출처·대상은 몇 개뿐이라 목록을 처음부터 훑고, 결과마다 새로 할당하지 않습니다.
    /// </remarks>
    internal sealed class CombatSourceSignals : ICombatSourceSignals
    {
        private readonly List<(CombatEvent Source, EntityId Target)> _released = new();
        private readonly List<CombatEvent> _completed = new();
        private readonly List<CombatEvent> _ended = new();
        private readonly List<(CombatEvent Source, EntityId Target)> _contacted = new();
        // 관통이 아닌 탄의 첫 접촉은 그 출처의 맞는 대상 모두의 접촉입니다(천명님 11-25 반사 숫자 동작). 대상 목록은 Gate가 알고 여기서는 출처만 남깁니다.
        private readonly List<CombatEvent> _contactedAll = new();
        // Gate는 출처를 하나씩만 엽니다. 지금 열린 출처입니다(없으면 null).
        private CombatEvent _open;

        public bool IsReleased(CombatEvent source, EntityId target)
        {
            for (int i = 0; i < _released.Count; i++)
                if (ReferenceEquals(_released[i].Source, source) && _released[i].Target == target)
                    return true;
            return false;
        }

        public bool HasCompleted(CombatEvent source) => Contains(_completed, source);

        public bool HasEnded(CombatEvent source) => Contains(_ended, source);

        public bool IsOpen(CombatEvent source) => source != null && ReferenceEquals(_open, source);

        public bool IsContacted(CombatEvent source, EntityId target)
        {
            if (Contains(_contactedAll, source)) return true;
            for (int i = 0; i < _contacted.Count; i++)
                if (ReferenceEquals(_contacted[i].Source, source) && _contacted[i].Target == target)
                    return true;
            return false;
        }

        /// <summary>Gate가 그 출처의 수명을 열었음을 남깁니다.</summary>
        internal void MarkOpened(CombatEvent source) => _open = source ?? throw new ArgumentNullException(nameof(source));

        /// <summary>Gate가 그 출처를 닫았음을 남깁니다(전체 종료·취소·시작 실패). 다른 출처가 열려 있으면 그대로 둡니다.</summary>
        internal void MarkClosed(CombatEvent source)
        {
            if (ReferenceEquals(_open, source)) _open = null;
        }

        /// <summary>그 출처가 그 대상에 처음 닿았음을 남깁니다(관통 조우).</summary>
        internal void MarkContacted(CombatEvent source, EntityId target)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (!IsContacted(source, target)) _contacted.Add((source, target));
        }

        /// <summary>그 출처의 탄이 처음 닿았음을 남깁니다(관통이 아님 — 맞는 대상 모두의 접촉).</summary>
        internal void MarkContactedAll(CombatEvent source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (!Contains(_contactedAll, source)) _contactedAll.Add(source);
        }

        /// <summary>그 출처가 그 대상을 해제했음을 남깁니다. 같은 쌍은 한 번만 남깁니다.</summary>
        internal void MarkReleased(CombatEvent source, EntityId target)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (!IsReleased(source, target)) _released.Add((source, target));
        }

        /// <summary>그 출처가 사건 완료를 알렸음을 남깁니다.</summary>
        internal void MarkCompleted(CombatEvent source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (!HasCompleted(source)) _completed.Add(source);
        }

        /// <summary>그 출처가 전체 종료됐음을 남깁니다.</summary>
        internal void MarkEnded(CombatEvent source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (!HasEnded(source)) _ended.Add(source);
        }

        /// <summary>모든 기록을 비웁니다(결과 시작·취소).</summary>
        internal void Reset()
        {
            _released.Clear();
            _completed.Clear();
            _ended.Clear();
            _contacted.Clear();
            _contactedAll.Clear();
            _open = null;
        }

        private static bool Contains(List<CombatEvent> list, CombatEvent source)
        {
            for (int i = 0; i < list.Count; i++)
                if (ReferenceEquals(list[i], source))
                    return true;
            return false;
        }
    }
}
