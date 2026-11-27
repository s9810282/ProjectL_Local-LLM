using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Ordering
{
    /// <summary>
    /// 행동 구간 하나의 연출 순서를 정하는 계획입니다(행동 단위 연출 순서 설계 AO5, 계획 TP-2).
    /// 순서 원본(<see cref="CombatPresentationOrder"/>)이 구간마다 계획을 고르고, 순차 재생기의 순서 질문을 그 구간의 계획에 넘깁니다.
    /// </summary>
    /// <remarks>
    /// 계획은 "언제 시작하나"만 답합니다. 지금 시작해도 되는 자원(자세·클립·걸음 배치 대여, 주체 막기)은 표시가 답합니다(설계 P5).
    /// 사건 색인은 결과 전체의 색인입니다. 계획은 자기 구간의 사건에 대해서만 불립니다.
    /// </remarks>
    internal interface ICombatActionPlan
    {
        /// <summary>인스펙터·추적 기록에 보이는 계획 이름입니다.</summary>
        string Name { get; }

        /// <summary>사건 <paramref name="index"/>를 지금 시작 후보로 볼지입니다. 표시의 허락은 순차 재생기가 따로 묻습니다.</summary>
        bool CanStart(int index, ICombatPlanProgress progress);

        /// <summary>
        /// 사건 <paramref name="index"/>가 출처가 끝나기 전에 시작할 수 있는지입니다(출처의 대상 접촉·해제 신호만 기다리는 것도 참).
        /// 출처 후속 정리(<see cref="ICombatSourceSettlement"/> — 희생 수호자 돌아오기 대기)가 셀 후속을 고를 때 씁니다(묶음 끝 검토 M2).
        /// 거짓인 후속은 출처 전체 종료를 기다릴 수 있어, 세면 출처 실행과 서로 기다립니다.
        /// </summary>
        bool CanStartBeforeSourceEnds(int index, ICombatPlanProgress progress);

        /// <summary>
        /// 아직 끝나지 않은 사건 <paramref name="index"/>에서 순차 재생기가 뒤 사건 훑기를 멈출지입니다(장벽).
        /// 완료된 사건에는 묻지 않습니다.
        /// </summary>
        bool StopsScan(int index, ICombatPlanProgress progress);

        /// <summary>
        /// 그 사건을 표시의 시작 검사에서 어느 유닛의 일로 볼지(묶음 주체)입니다. 없으면 거짓이고, 표시는 사건 형식 표의 주체를 씁니다.
        /// </summary>
        bool TryGetScheduledSubject(int index, out EntityId subject);
    }

    /// <summary>
    /// 계획이 읽는 순차 재생기의 진행 상태입니다(행동 단위 연출 순서 계획 Ta.2). 읽기만 합니다.
    /// </summary>
    internal interface ICombatPlanProgress
    {
        /// <summary>첫 미완료 사건 색인입니다. 앞은 모두 완료입니다.</summary>
        int First { get; }

        /// <summary>재생 중인 결과의 사건입니다.</summary>
        CombatEvent EventAt(int index);

        /// <summary>그 사건이 완료됐는지입니다.</summary>
        bool IsCompleted(int index);

        /// <summary>그 사건이 시작됐고 아직 완료 통지 전인지입니다(걸음의 경로 끝 대기는 아님).</summary>
        bool IsStarted(int index);

        /// <summary>표시 쪽 재생 계약입니다. 앞지르기 질문(<see cref="ICombatEventPlayback.CanOvertake"/>)을 계획이 직접 묻습니다.</summary>
        ICombatEventPlayback Playback { get; }
    }
}
