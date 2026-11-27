using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Attack;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Ordering
{
    /// <summary>
    /// 순차 연출(<see cref="OrderedCombatPresentation"/>)이 결과 하나를 재생할 때 표시 쪽에 거는 계약 전체입니다(구조 리팩토링 설계 D6).
    /// </summary>
    /// <remarks>
    /// <para>
    /// 예전에는 순서 준비·Barrier·이동 시작/끝을 형식 검사(as/is)로 꺼내 썼고, 구현하지 않은 표시는 대기를 조용히 건너뛰었습니다.
    /// 이제는 모두 이 계약의 일부입니다. 기다릴 것이 없는 구현은 "대기 없음·즉시 완료"로 구현합니다
    /// (Barrier는 항상 시작 가능·완료, 순서 준비·이동 시작은 아무것도 하지 않음, 이동 끝은 바로 완료 통지).
    /// </para>
    /// <para>
    /// 결과 준비·사건·Barrier·이동 시작/끝·진행/취소는 이 계약 말고는 소비자가 없어 별도 계약으로 나누지 않고 여기에 둡니다(구조 개선 SV3).
    /// 이동 연결(<see cref="CombatMovementPlayback"/>)이 따로 받는 <see cref="ICombatMovementPlaybackPresenter"/>만 분리합니다. 걸음은 유닛별 레인에서 함께 돌 수 있고
    /// 걸음별 사건 완료는 시작 때 넘긴 통지로 받습니다(동시 처리 설계 C5·C6).
    /// </para>
    /// <para>
    /// 구현: 재생 조정 <see cref="CombatSceneEventPlayback"/>(해제 뒤 사건 시작 거절, 리팩토링 설계 D9).
    /// 표시는 <see cref="ICombatBattleDisplay.EventPlayback"/>으로 이 구현을 넘기기만 합니다(연출 조립 설계 §9 I-4).
    /// 사건 Presenter(<see cref="CombatSceneEventPresenter"/>)는 같은 이름의 멤버를 갖지만 이 계약을 구현하지 않습니다.
    /// 해제 방어가 없는 사건 Presenter를 연출(<see cref="ICombatPresentation.Attach"/>)에 넘기면 컴파일 오류가 납니다.
    /// </para>
    /// </remarks>
    internal interface ICombatEventPlayback : ICombatMovementPlaybackPresenter
    {
        /// <summary>
        /// 결과 하나의 표시를 준비합니다. 원본 순회는 유지하되 Railway 직후의 직접 사망은 해당 발동 안에서 접촉 순으로 표시할 수 있습니다.
        /// </summary>
        void BeginPresentation(CombatResult result);

        /// <summary>
        /// 순차 재생기가 붙을 때(<see cref="ICombatPresentation.Attach"/>) 자기 후속 정리 질문을 넘깁니다(유닛 행동 계획 TP-13). 대신 맞은 수호자의 돌아오기가 이 답을 기다립니다.
        /// 기다릴 것이 없는 구현은 받아 두지 않아도 됩니다.
        /// </summary>
        void BindSettlement(ICombatSourceSettlement settlement);

        /// <summary>
        /// 비이동 사건 하나를 표시합니다. <paramref name="completed"/>는 순차 진행을 넘겨도 된다는 사건 완료 통지이며(히트 타이밍 설계 H3),
        /// 공격 사건은 완료 정책에 따라 남은 공격 연출(투사체 비행·반동)보다 먼저 올 수 있습니다. 결과 전체 완료가 아니므로
        /// 순차 연출은 모든 사건 소비 뒤에도 <see cref="IsPresentationComplete"/>를 기다리고, 최종 표시·결과 확인은 기존 결과 완료 경로만 합니다.
        /// 중복·늦은 콜백의 결과 확인은 View 소유자가 막습니다.
        /// </summary>
        /// <param name="scheduledSubject">
        /// 순차 재생기가 정한 묶음 주체입니다(<see cref="CombatConcurrentGroups.TryGetScheduledSubject"/>). 여러 대상 밀림에서 한 대상이 일으킨 주체 없는 사건만 값이 있고,
        /// 시작 단정이 그 사건을 그 대상의 일로 봅니다(동시 밀림 대상 차례 계획 TP-1). 질의(<see cref="CanBeginPresentationEvent"/>)와 같은 값을 넘깁니다.
        /// </param>
        void BeginEvent(CombatEvent combatEvent, Action completed, EntityId? scheduledSubject);

        /// <summary>
        /// 원본 순회와 후속 정산 전에 남은 표시를 기다리는 Barrier입니다. Railway 묶음은 열차·모든 접촉 사망의 완료까지 대기합니다.
        /// </summary>
        /// <param name="scheduledSubject">순차 재생기가 정한 묶음 주체입니다(<see cref="BeginEvent"/>와 같음). 대부분의 사건은 null입니다.</param>
        bool CanBeginPresentationEvent(CombatEvent item, EntityId? scheduledSubject);

        /// <summary>
        /// 시작했지만 아직 완료되지 않은 사건 <paramref name="started"/>를 뒤 사건이 앞지를 수 있는지입니다. 거짓이면 순차 재생기는 그 사건이 묶음 밖일 때
        /// 지금처럼 훑기를 멈춥니다(장벽). 참이어도 실제로 앞지르는지는 사건마다 <see cref="CanOvertake"/>가 정합니다.
        /// 지금은 피격 자세 동안 같은 명중의 상태 표시만 먼저 재생하는 피격이 참입니다. 기다릴 것이 없는 구현은 늘 거짓입니다.
        /// </summary>
        bool IsOvertakable(CombatEvent started);

        /// <summary>
        /// 진행 중인 사건 <paramref name="started"/>를 뒤 사건 <paramref name="later"/>가 앞질러 시작해도 되는지입니다(순차 재생 시작 조건의 예외 하나).
        /// 사이의 다른 사건은 순차 재생기가 지금 규칙대로 봅니다. 기다릴 것이 없는 구현은 늘 거짓입니다.
        /// </summary>
        bool CanOvertake(CombatEvent started, CombatEvent later);

        /// <summary>남은 표시가 없는지입니다(Barrier). 결과의 최종 사실은 이것이 참일 때만 표시합니다.</summary>
        bool IsPresentationComplete { get; }

        /// <summary>
        /// 결과 동안 남는 공격 출처 신호(대상 해제·사건 완료·전체 종료)의 읽기입니다(행동 단위 연출 순서 계획 TP-5). 신호의 원본은 표시의 공격 Gate이고,
        /// 행동 계획이 "출처가 그 대상을 해제한 뒤" 같은 시작 조건을 이것으로 묻습니다. 결과 시작·취소에 비워집니다.
        /// </summary>
        ICombatSourceSignals Signals { get; }

        /// <summary>
        /// 그 사건이 활성 출처 공격자 자신의 상태 표시이고, 실제 대상에 닿은 뒤라 출처 전체 종료 전에 보여도 되는지입니다(공격 Gate 규칙 2의 공격자 갈래가 원본).
        /// 공격 계획의 "동작 끝" 계기가 묻습니다(행동 단위 연출 순서 계획 TP-9). 기다릴 것이 없는 구현은 늘 거짓입니다.
        /// </summary>
        bool CanShowAttackerStatus(CombatEvent item);

        /// <summary>
        /// 사건 <paramref name="item"/>의 앞 부분 <paramref name="part"/>를 지금 한 번 냅니다(행동 단위 연출 순서 설계 AO3 2판 부분 항목, 계획 TP-20).
        /// 언제 낼지는 순서 원본(<see cref="CombatPresentationOrder"/>)이 박자 계기로 정합니다. 사건 자체의 시작·완료와는 따로이고, 같은 부분을 두 번 부르지 않습니다.
        /// 1단계는 반사의 앞 부분(<see cref="CombatEventPart.ReflectionPreview"/>, 반사 발동 사건으로 부름) 하나입니다.
        /// </summary>
        void ShowEarlyPart(CombatEvent item, CombatEventPart part);

#if UNITY_EDITOR
        /// <summary>
        /// 에디터 추적 기록용입니다(행동 단위 연출 순서 계획 TP-12). 표시가 이 사건의 시작을 막는 첫 이유 이름입니다. 막지 않으면 null입니다.
        /// <see cref="CanBeginPresentationEvent"/>와 같은 판단을 읽기만 합니다.
        /// </summary>
        string DescribeStartBlock(CombatEvent item, EntityId? scheduledSubject);
#endif

        /// <summary>
        /// 마지막 걸음 뒤 경로 종료 연출이 끝나야 다음 사건으로 진행합니다. 취소는 완료가 아닙니다. 접촉으로 걸음 사건 완료가 일찍 와서
        /// 아직 보간 중이면 방향 복귀를 보간 끝 뒤로 미루고 바로 완료합니다(이동 접촉 설계 M3, 미룬 복귀는 남은 표시).
        /// </summary>
        void BeginMovementEnd(CombatCharacterEvent lastStep, Action completed);

        /// <summary>
        /// 경로 종료를 시작할 수 있는지입니다. 보간 중인 마지막 걸음은 방향 복귀 예약만 하므로 바로 허용하고,
        /// 보간이 끝났으면 사건 시작과 같은 표시 자원을 기다립니다. 거짓이면 걸음 완료 상태를 유지하고 다음 Tick에 다시 묻습니다.
        /// </summary>
        bool CanBeginMovementEnd(CombatCharacterEvent lastStep);

        /// <summary>기존 View Tick에서 진행 중인 연출을 진행합니다.</summary>
        void TickPresentation(float deltaTime);

        /// <summary>진행 중인 연출을 취소합니다. 취소는 완료 통지가 아닙니다.</summary>
        void CancelPresentation();
    }
}
