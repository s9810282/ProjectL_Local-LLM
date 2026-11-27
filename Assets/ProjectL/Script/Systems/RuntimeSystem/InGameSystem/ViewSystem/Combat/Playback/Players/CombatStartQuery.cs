using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Ordering;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Players
{
    /// <summary>
    /// 시작 조건을 어느 자리에서 묻는지입니다(연출 조립 설계 B11). 같은 규칙을 자리마다 다르게 적용하므로,
    /// 겹침 허용·사망 겹침은 호출자가 불리언으로 조합하지 않고 이 값에서 정합니다.
    /// </summary>
    internal enum CombatStartProfile
    {
        // 0은 쓰지 않습니다. 기본값 질문(default)이 겹침 허용으로 조용히 통과하지 않고 겹침 없는 단정처럼 막게 합니다.
        /// <summary>
        /// 사건·걸음·복귀를 시작해도 되는지입니다. 스케줄러의 질의와 시작 직전 단정이 같은 판단을 씁니다(연출 조립 설계 §9 I-1, 결정 Q-R14 A).
        /// 사건 완료를 알린 출처의 남은 연출과 겹침을 허용합니다.
        /// </summary>
        Start = 1,

        /// <summary>결과 하나를 받기 전의 단정입니다. 사건 재생은 쉬어야 하며 결과 없이 시작한 외형 생성은 계속 진행할 수 있습니다.</summary>
        Result,

        /// <summary>기차 동시 사망을 겹쳐 시작하기 전의 단정입니다. 반응은 사망끼리만 겹칠 수 있습니다(동시 처리 설계 C7).</summary>
        ConcurrentDeaths,
    }

    /// <summary>시작을 막는 첫 이유입니다(연출 조립 설계 B11). 예외 문구와 진단에 씁니다.</summary>
    internal enum CombatStartBlock
    {
        None,

        /// <summary>조각 실행(공격·피격·사망 포함) 중 유닛 표시가 사라졌습니다. 다음 Tick이 그 원인으로 실패를 알립니다.</summary>
        Unavailable,

        /// <summary>공격 출처 Gate가 아직 이 사건을 허락하지 않습니다(히트 타이밍 설계 H3).</summary>
        AttackGate,

        // 옛 AttackBusy(코드 모션 공격 진행 중)는 코드 모션과 함께 걷었습니다(포효 설계 RA8). 히트 전 공격은 조각 실행이 막습니다(PieceBusy·PieceSubject).

        /// <summary>조각 행동 실행(조립된 포효·소환)이 진행 중이고 겹침이 허용되지 않습니다(조각·조립 설계 BP5).</summary>
        PieceBusy,

        /// <summary>
        /// 사건 주체(또는 모든 유닛)의 조각 유닛 실행(조립된 피격·사망, 그 반응 움직임 포함)이 진행 중입니다(조각·조립 설계 BP5).
        /// 옛 막는 이유 <c>Reaction</c>(반응 재생기)은 반응이 조각 실행 안으로 옮겨 이 값에 합쳤습니다(피격 구조 정리 설계 HC1).
        /// </summary>
        PieceSubject,

        /// <summary>사건 주체(또는 모든 유닛)의 걸음 레인이 진행 중입니다(동시 처리 설계 C5).</summary>
        StepLane,

        /// <summary>걸음 Gate가 아직 이 사건을 허락하지 않습니다(이동 접촉 설계 M4).</summary>
        StepGate,

        /// <summary>간격 뒤 처리할 대기 사건이 있습니다.</summary>
        Waiting,
        /// <summary>다음 사건을 막는 필드 외형 연출(토네이도 생성·축소, 바닥 교체 무너짐의 떨림)이 진행 중입니다(타일 교체 설계 TR8).</summary>
        FieldAppearance,
    }

    /// <summary>
    /// 시작 조건 질문 하나입니다(연출 조립 설계 B11). 프로필과 시작할 사건을 묶습니다.
    /// </summary>
    internal readonly struct CombatStartQuery
    {
        private CombatStartQuery(CombatStartProfile profile, CombatEvent item, EntityId? scheduledSubject = null)
        {
            Profile = profile;
            Item = item;
            ScheduledSubject = scheduledSubject;
        }

        internal CombatStartProfile Profile { get; }

        /// <summary>시작할 사건입니다. 결과 시작·동시 사망 프로필에서는 없습니다.</summary>
        internal CombatEvent Item { get; }

        /// <summary>
        /// 순차 재생기가 정한 묶음 주체입니다(동시 밀림 대상 차례 계획 TP-1). 여러 대상 밀림에서 한 대상이 일으킨 주체 없는 사건(추락·지나간 칸 오브젝트 발동 등,
        /// <see cref="CombatConcurrentGroups.TryGetScheduledSubject"/>)만 값이 있고, 그 사건은 그 대상의 일로 막기 판정을 받습니다. 없으면 사건 형식 표의 주체를 씁니다.
        /// </summary>
        internal EntityId? ScheduledSubject { get; }

        /// <summary>
        /// 막기 판정이 볼 주체입니다. 묶음 주체가 있으면 그것, 없으면 사건 형식 표의 주체입니다. 시작할 사건이 없거나 둘 다 없으면 거짓입니다.
        /// 주체 막기 판정(<see cref="CombatSubjectBlocking"/>)과 유닛 실행의 통과 규칙 조회가 이것 하나를 씁니다.
        /// </summary>
        internal bool TryGetSubject(out EntityId subject)
        {
            if (ScheduledSubject is EntityId scheduled)
            {
                subject = scheduled;
                return true;
            }
            if (Item != null && CombatEventTypeTable.TryGetSubject(Item, out subject))
                return true;
            subject = EntityId.Empty;
            return false;
        }

        /// <summary>사건 완료를 알린 출처(공격·포효·걸음)의 남은 연출과 겹쳐도 되는지입니다.</summary>
        internal bool AllowsOverlap => Profile == CombatStartProfile.Start;

        /// <summary>반응을 사망끼리만 겹치는지입니다.</summary>
        internal bool AllowsDeaths => Profile == CombatStartProfile.ConcurrentDeaths;

        /// <param name="scheduledSubject">순차 재생기가 정한 묶음 주체입니다(<see cref="ScheduledSubject"/>). 대부분의 사건은 null입니다.</param>
        internal static CombatStartQuery Start(CombatEvent item, EntityId? scheduledSubject = null) =>
            new(CombatStartProfile.Start, item ?? throw new ArgumentNullException(nameof(item)), scheduledSubject);

        internal static CombatStartQuery Result() => new(CombatStartProfile.Result, null);

        internal static CombatStartQuery ConcurrentDeaths() => new(CombatStartProfile.ConcurrentDeaths, null);
    }
}
