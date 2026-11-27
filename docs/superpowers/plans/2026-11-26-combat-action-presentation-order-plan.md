# 전투 행동 단위 연출 순서 Task 계획 (1단계: 공격 행동)

- 날짜: 2026-11-26
- 설계: [action-presentation-order-design](../specs/2026-11-26-combat-action-presentation-order-design.md) AO1~AO8
- 결정: 2026-11-26 사용자 "권장안대로 계획" = Q-AO1~Q-AO8 모두 A, P1~P6 그대로
- 상태: **AO-0~AO-b 완료(2026-11-26 사용자 "AO-b까지 진행해" = TP-1~TP-19 그대로, Unity 에디터 로그상 컴파일 성공, 재생 확인 대기 — §5.4), 재생 보고 반영 §5.5·§5.6, 2판(박자 기준)으로 AO-c 다시 계획, AO-c 코드 완료(§5.7 — TP-6·Tc.2·Tc.3은 사용자 결정으로 2단계로 미룸, ④는 ③을 기다리지 않음), 재생 보고 반영 §5.8, AO-d 문서·공유 완료(§5.9), 묶음 끝 검토 §5.10. 2판에서 고친·더한 TP-9·TP-17·TP-18·TP-20은 확인 대상.** 실행 기록 §5.
- 2026-11-26 보충: 사용자 "인스펙터로 볼 수 있어야" → "Settings table SO"(설계 AO9·AO10·Q-AO9 A) → TP-12 고침, TP-17~TP-19·Ta.6·Tc.1·Tc.6 더함.
- 2026-11-26 2판(박자 기준): 사용자 "동시 처리되는 연출을 구분해야" → "Revise around beats"(설계 AO3·AO9 2판, P7·P8) → TP-9·TP-17·TP-18 다시 씀, TP-20·Tc.7 더함, Tc.1·Tc.6·Uc·커밋 묶음 고침. AO-0~AO-b 코드는 그대로 쓴다(역할 분류기·반사 연쇄·순서 원본·신호 기록이 박자 해석의 바탕).
- 진행 규칙
  - Phase마다 멈추고 보고한다(리뷰 지점).
  - 전투 View 작업이라 새 시험을 쓰지 않고 MSBuild도 돌리지 않는다. 컴파일·재생 확인은 사용자가 Unity에서 하고, 보고에는 "컴파일 미확인"을 적는다.
  - 검토 에이전트는 묶음 끝(AO-d)에 한 번 돌린다.
  - 커밋·push는 사용자가 한다.

---

## 0. 착수 전 확인

| 항목 | 내용 |
|---|---|
| 작업 트리 | 시작 시점 변경은 에디터가 바꾼 `FMODStudioCache.asset` 하나(이번 범위 아님) |
| 조립 | `OrderedCombatPresentation`은 Factory(`InGameViewSystemFactory.cs:65`)가 인자 없이 만든다. 새 부품은 그 안에서 만들어 Factory를 바꾸지 않는다. 공격 Gate는 `CombatAttackPlayback.cs:73`이 만든다 |
| 다른 작업자 줄 | 바꿀 파일 대부분에 천명님 줄이 있다(`CombatConcurrentGroups` 반사 예외, `CombatHitGate` 상태 갈래, `CombatThornHeartHits`, `OrderedCombatPresentation` 앞지르기, `ICombatEventPlayback`). 착수 전 설계·계획을 천명님께 공유하는 것을 권장한다(미전달이어도 착수 가능, 사용자 결정) |
| 겹치는 작업 | 고스트 자리 공격(GA-b·GA-c, 커밋 전)은 Input 쪽 파일이라 겹치지 않는다 |

---

## 1. 계획에서 정한 것 (확인 대상)

- **TP-1. 순서 원본 하나.** 새 `Playback/Ordering/CombatPresentationOrder`가 순차 재생기의 순서 질문을 모두 받는다.
  - 지금 재생기가 `CombatConcurrentGroups`에 묻는 곳은 다섯이다(`Begin`·`CanOverlap`·`IsBarrier`·`TryGetScheduledSubject`·`IsHitFollowUpOf`). 이것과 `CanStart`의 앞 사건 고리를 옮긴다.
  - 재생기에는 "시작해도 되나(`CanStart`)·훑기를 멈추나(`StopsScan`)·묶음 주체·출처 후속인가" 넷만 남는다.
- **TP-2. 행동 계획 계약 `ICombatActionPlan`.** 행동 구간 하나를 맡는다. 계획은 둘이다.
  - 기본 계획 `CombatDefaultActionPlan`: 지금 규칙(`CombatConcurrentGroups`의 묶음·특수 규칙 + 지금 `CanStart` 고리 + 표시의 Gate)을 그대로 감싼다.
  - 공격 계획 `CombatAttackActionPlan`: AO-c에서 만든다.
  - `CombatConcurrentGroups`는 결과 전체를 지금처럼 한 번 해석한다(특수 규칙이 구간을 넘어 보는 것이 있어서). 기본 계획은 그 답을 읽는다.
- **TP-3. 공격 구간.** 구간 시작이 `CombatAttackEvent` 또는 `CombatPlayerSkillAttackEvent`인 행동 구간이다.
  - 공격 사건보다 앞에 기록되는 선행 구간(끌어오기, 죽음의 손 휩쓸기 걸음)은 앞 구간이라 1단계에 기본 계획 그대로다. 조기 공격 동작(`CombatPreAttackPlayback`·`CombatPreAttackPresentationStarts`)도 그대로다.
- **TP-4. 특성 추가 공격.** 공격 구간 안의 추가 공격 시작(`CombatEventTypeTable.OpensAttackSource`)은 같은 공격 계획이 맡는다.
  - 추가 공격 시작 사건 자체는 "연쇄"다. 지금처럼 원 출처 전체 종료 뒤에 시작한다(결정 Q-TD1 A, Gate 규칙 1).
  - 그 하위 출처의 명중·밀림은 하위 출처의 해제 신호로 판단한다(후속 대응은 지금 `CombatHitFollowUps`가 이미 한다).
- **TP-5. 런타임 신호 기록 `CombatSourceSignals`(새, `Presentation/Attack/`).**
  - Gate는 출처를 끝내면 해제 기록을 비운다(`EndAnimation` → `Clear`). 그래서 결과 동안 신호를 따로 남긴다. 남기는 것은 셋이다: 출처마다 해제된 대상, 사건 완료 통지, 전체 종료.
  - 결과 시작·취소에 비운다.
  - 표시는 재생 계약 `ICombatEventPlayback`에 새 멤버 하나(`Signals`, 읽기 계약 `ICombatSourceSignals`)로 넘긴다.
- **TP-6. Gate 순서 규칙 이전(Q-AO3 A) 방식.**
  - 시작 질의 `CombatStartQuery`에 새 칸 "순서는 계획이 정함"(`PlanOrdered`)을 둔다. 공격 계획이 역할로 정한 사건(명중·명중 부속·밀림·반사·정산)이면 순차 재생기가 이 칸을 켜서 묻는다.
  - 칸이 켜져 있으면 `CombatAttackPlayer.FindBlock`이 Gate의 순서 규칙을 건너뛴다. 건너뛰는 것은 규칙 1의 공격자 자신·대응되지 않은 이동, 규칙 2 출처 후속이다.
  - Gate에 남는 것: 새 출처·행동 시작은 이전 출처 전체 종료 뒤(출처가 하나씩이라는 자원 조건)와 해제·종료 신호.
  - 행동 실행 중 히트 전 막기(`CombatPieceRunPlayer.FindBlock`의 `_actionRun`)와 주체 막기·통과 규칙은 그대로다(자원).
  - 연쇄·모름 사건은 칸을 켜지 않아 지금 Gate 규칙을 그대로 받는다.
- **TP-7. 역할 분류 원본 `CombatActionRoles`(새, `Playback/Ordering/`)와 역할 열거 `CombatEventRole`.** 공격 구간의 분류 규칙은 아래와 같다.
  - **동작:** 구간 시작 사건.
  - **명중·명중 부속·밀림:** 출처의 후속(`CombatHitFollowUps.TryGet`, 대상 = 후속 대상). 이동이면 밀림, 피해·사망·재구성이면 명중, 나머지는 명중 부속이다. 출처 후속 판정은 지금 원본을 그대로 쓴다(새 판정을 만들지 않음).
  - **반사:** 반사 발동(`CombatEventSubjects.TryGetThornHeartReflection`)부터, 같은 구간에서 근원 공격 그룹이 `ReflectionAttackGroup`인 사건 전부. 근원 열쇠가 없는 사건은 반사로 세지 않는다.
  - **정산:** 근원이 없고 주체가 없는 정리 사건(영혼·결과 등 — 형식 표 처리기 칸 Soul·Facts 중 원본 변경 제외).
  - **연쇄:** 위에 들지 않고 원인을 Core 사실로 찾을 수 있는 사건(걸음 접촉 `CombatStepContacts.TryGetGroup`·추가 공격 시작). 1단계에서 연쇄의 시작 조건은 기본 계획의 답이다(TP-9).
  - **모름:** 나머지. 지금처럼 장벽이다.
- **TP-8. 같은 유닛 규칙(AO4-1).** 사건 i보다 앞에서 주체가 같은 미완료 사건이 있으면 시작하지 않는다. 주체는 지금처럼 형식 표 주체, 없으면 묶음 주체다. **바뀜(AO-a 실행 기록 §5.2):** 순서 원본이 전역으로 덧붙이지 않고, 기본 계획은 묶음 규칙이, 공격 계획은 해석기(TP-9 2판 "늘 기다리는 것")가 피격 중 상태 앞지르기 예외와 함께 지킨다.
- **TP-9(2판, 박자 기준 — 설계 AO3 2판). 공격 계획의 시작 판단 = 박자 해석.** 사건 i(역할 R, 주체 X, 출처 S, 공격자 A)는 (R, 전체) 항목이 든 박자를 찾아 판단한다.
  - **늘 기다리는 것(박자와 무관):**
    - 같은 주체의 앞 미완료 사건(AO4-1). 예외 하나: 진행 중인 앞 사건을 표시가 앞지르기를 허용하면(`CanOvertake` — 피격 중 같은 명중의 상태 표시) 지나간다(옛 규칙 그대로).
    - 앞의 "모름" 미완료 사건(장벽).
  - **박자 계기:**

    | 박자 계기 | 사건 i의 시작 조건 |
    |---|---|
    | 행동 시작 | 지금 규칙(앞 행동이 끝남) |
    | 대상 X 해제 | S가 X를 해제. 관통의 접촉 밖 후속이면 S 전체 종료 |
    | 동작 끝 | S 전체 종료. 단 공격자 부속 중 상태 표시는 지금 Gate 공격자 갈래 그대로 "대상 접촉 뒤"(`HasReachedStatusContact`를 신호 기록 쪽으로 옮겨 Gate와 한 함수) |
    | 기본 규칙 | 기본 계획의 답(지금 `CanOverlap`·`CanOvertake`·대상 차례·끊긴 경로 그대로) + 지금 Gate 그대로(`PlanOrdered` 끔) |
    | 구간 끝 | 구간 안 앞 사건 전부 |

  - 같은 박자의 다른 항목, 앞 박자의 항목은 기다리지 않는다(P7). 반사 사건이 명중·밀림을 막지 않는 것이 이 줄에서 나온다(가시갑옷 a~d).
  - `StopsScan`: 모름만 미완료면 멈춘다. 기본 규칙 박자의 연쇄는 기본 계획의 `IsBarrier`를 따른다.
  - **부분 항목(②′ 반사 숫자):** TP-20.
- **TP-10. 묶음 주체.** 반사 사건 중 주체가 없는 것(반사 발동)은 묶음 주체 = 공격자다(`TryGetScheduledSubject`). 그러면 표시의 시작 검사가 모든 유닛 연출이 아니라 공격자 연출만 기다린다.
- **TP-11. 1단계에 분류기를 읽게 바꾸는 앞당김 부품은 반사 둘만이다.**
  - `CombatThornHeartHits`: 반사 연쇄에서 처음 체력이 준 사건을 맞는 순간에 보인다.
  - 기본 계획의 반사 예외 `FindReflectionWaits`: 반사 연쇄 전체를 대기로 표시한다. 보스 패턴 등 공격이 아닌 구간의 반사는 1단계 동안 기본 계획이라, 판정을 분류기 하나로 맞춰 a~c가 거기서도 풀린다. d는 남는다.
  - 밀림 앞 피격·연발·휩쓸기·피격 중 상태·가시 폭탄 부착은 판정이 지금도 한 곳이라 1단계에 바꾸지 않는다(설계 AO6을 좁힘, 2단계).
- **TP-12. 개발 재생 추적 기록 `CombatPresentationTrace`(새, `Playback/Ordering/`, 통째 `#if UNITY_EDITOR`).**
  - 늘 메모리에 기록한다. 결과마다 사건별로 `[색인] 형식(종류) 주체 역할 계획 적용된 줄 | 시작 시각 · 완료 시각 · 막은 이유`다. 이것을 인스펙터 칸이 그린다(TP-18).
  - 콘솔 출력은 메뉴 `ProjectL > Combat > 연출 순서 콘솔 출력`으로 켜고 끈다(EditorPrefs, 이 PC만, 기본 꺼짐).
  - 막은 이유는 기존 `CombatStartBlock`을 쓴다.
- **TP-13. 회귀 기준(Q-AO8 A).** AO-0 인벤토리 표(§2 AO-0)가 원본이다. 줄마다 "지금 화면 동작·그것을 만드는 규칙·새 표의 줄·같아야 하나"를 적는다. "같아야 함"이 아닌 줄만 바뀌어도 된다.
- **TP-14. 확인용 전투는 사용자 로컬 설정.** 가시갑옷 보유, 넉백 적(무덤지기·라이더), 보호막 있는 적(a·b 재현용 — 예: 무덤지기에 단독 행동 특성), 넉백 경로 위 지뢰(d 재현용)가 필요하다. 커밋하지 않는다.
- **TP-15. 이번에 걷는 것.** 기본 계획 쪽 반사 예외는 걷지 않고 분류기를 읽게 바꾼다(TP-11). 공격이 아닌 구간이 아직 쓰기 때문이다. 공격 구간은 그 예외를 거치지 않는다. 다른 특수 규칙 12개는 공격이 아닌 구간도 쓰므로 그대로 둔다.
- **TP-16. 새 파일 `.meta`.** Unity가 만든다. 커밋 때 `.cs`와 함께 넣는다.
- **TP-17(2판). 순서 표 = 박자 목록 형식(설계 AO9 2판).**
  - 박자 값 `CombatActionBeat`(readonly struct)의 칸은 넷이다: 번호(정수, 화면용 ①②…), 계기 `CombatBeatTrigger`, 설명 문구, 항목 목록.
  - 항목 값 `CombatBeatItem`(readonly struct)은 역할(`CombatEventRole`)과 부분 `CombatEventPart`다.
  - 계기 열거 `CombatBeatTrigger`: `ActionStart`·`TargetContacted`(첫 접촉, 접촉 기록이 없으면 해제)·`TargetReleased`·`SourceEnded`·`DefaultRule`·`SegmentEnd`.
  - 부분 열거 `CombatEventPart`: `Whole`(사건 전체)·`ReflectionPreview`(반사의 숫자·소리, 1단계는 이 하나만 — P8).
  - 공격 표는 `CombatAttackActionPlan.Beats`(정적 읽기 전용 목록) 하나다. 설계 AO3의 공격 표 2판이 이 목록의 원본 내용이다.
    - ① `ActionStart`: 동작
    - ② `TargetReleased`: 명중·명중 부속·밀림
    - ②′ `TargetContacted`: 반사(`ReflectionPreview`)
    - ③ `SourceEnded`: 공격자 부속·반사(`Whole`)
    - ④ `DefaultRule`: 연쇄·모름
    - ⑤ `SegmentEnd`: 정산
  - 계획의 시작 판단은 사건 역할의 (역할, `Whole`) 항목이 든 박자를 찾아 그 계기만 보는 해석기 하나다(TP-9). 역할마다 if 갈래가 없다.
  - 검사(표를 처음 읽을 때, 전투 연결 때 드러남):
    - 역할마다 `Whole` 항목은 정확히 한 박자에 있다.
    - 같은 (역할, 부분)은 두 번 없다.
    - `Whole`이 아닌 부분은 그 역할의 `Whole` 박자보다 번호가 앞이다.
  - `PlanOrdered`(TP-6)는 "그 사건 박자의 계기가 `DefaultRule`이 아님"으로 정한다. 따로 적지 않는다.
  - 1판의 줄 형식(`CombatActionOrderRow`·`CombatActionOrderStart`·기다리는 앞 역할 비트)은 쓰지 않는다. 기다림은 TP-9의 "늘 기다리는 것"과 박자 계기로 정해지고, 줄마다 따로 적지 않는다.
- **TP-18. 인스펙터 칸(설계 AO10).**
  - 새 `Playback/Ordering/CombatActionOrderSettingsEditor.cs`(통째 `#if UNITY_EDITOR`)는 `CombatPresentationSettingsDataSO`의 사용자 지정 인스펙터다.
  - 먼저 기존 칸을 그대로 그린다(`DrawDefaultInspector` — 속성 그리기·툴팁 유지). 그 아래 읽기 전용 접이 칸 둘을 그린다.
    - **행동 연출 순서 표:** 순서 원본의 행동 종류 → 계획 대응 표, 계획마다 박자 목록을 박자 단위로 묶어 그린다(예: "② 대상이 맞는 순간(대상마다) — 명중 · 명중 부속 · 밀림"). 기본 계획은 설명 한 줄.
    - **마지막 결과:** 재생 중에만. TP-12 기록의 최근 결과를 결과마다 접고, 그 안에서 박자로 묶어 사건 줄을 보인다(같은 박자 항목의 시작 시각이 나란히 보여 함께 시작했는지 바로 보임). 재생 중 칸이 열려 있으면 계속 다시 그린다(`RequiresConstantRepaint`).
  - 이 SO에는 지금 사용자 지정 인스펙터가 없다(2026-11-26 grep 확인). 그래서 겹치지 않는다.
  - 행동 종류 → 계획 대응은 순서 원본의 정적 표(`CombatPresentationOrder.Plans`) 하나다. 구간을 계획으로 보내는 판단과 인스펙터가 같은 표를 읽는다.
- **TP-19. 마지막 결과 기록의 수명.**
  - 최근 5개 결과만 남기고 오래된 것부터 버린다.
  - 재생을 끝내거나 도메인을 다시 읽으면 비운다(`RuntimeInitializeOnLoadMethod(SubsystemRegistration)` + 재생 상태 바뀜 — DB 실시간 반영과 같은 방식).
  - 연출 취소 때는 그 결과에 "취소" 표시만 하고 남긴다.
- **TP-20(2판). 부분 항목 실행(②′ 반사 숫자).**
  - 순차 재생기가 Tick마다 부분 항목이 있는 사건을 본다. 그 부분의 박자 계기가 왔고 아직 내지 않았으면, 재생 계약의 새 입구 `ShowEarlyPart(사건, 부분)`으로 그 부분을 한 번 낸다. 사건 자체의 시작은 그 사건 박자(③)의 일이다.
  - 사건 Presenter는 그 입구를 `CombatThornHeartHits`의 "그 반사 체력 사건을 지금 보임"으로 넘긴다. 숫자·소리·체력 붙잡기 그리기는 지금 그대로다.
  - 첫 접촉 신호: 클립 공격의 접촉 알림(`CombatAttackStart`의 `contactFeedback`·`targetFeedback`)이 신호 기록에 `MarkContacted(출처, 대상)`를 남긴다. 관통이 아니면 첫 접촉에 그 출처의 맞는 대상 모두, 관통이면 닿은 대상만이다(천명님 11-25 동작 그대로).
  - 꼬리 휩쓸기·분쇄처럼 접촉 알림이 없는 출처는 `TargetContacted` 계기가 해제(`TargetReleased`)와 같다.
  - 걷는 것:
    - §5.6에서 넣은 Gate 해제 알림(`CombatHitGate`·`CombatAttackPlayback`의 `targetReleased`, `CombatThornHeartHits.Release`)
    - `CombatAttackStart`의 반사 갈래(`TryGetContact`로 `release`·`contactFeedback`·`targetFeedback`에 반사를 끼우던 것)
  - 공격이 아닌 구간(보스 패턴)은 2단계까지 기본 계획이다. 그래서 그 구간의 반사 숫자는 순서 원본이 기본 계획 구간에도 반사 부분 항목만은 같은 규칙으로 낸다. 반사 연쇄는 구간 종류와 무관한 규칙이라서다. §5.6 동작(휩쓸기·분쇄에서 피격·밀림·반사 숫자가 함께)은 그대로 남는다.

---

## 2. Phase별 Task

### AO-0 인벤토리 (코드 변경 없음)

- **Ta0.1** 공격 구간이 지금 기대는 규칙·해석기·통과 규칙을 코드로 대조해 아래 표를 확정한다(지금 표는 후보).
- **Ta0.2** 줄마다 "같아야 함/바뀌어도 됨"을 정하고 사용자 확인을 받는다.
- **Ta0.3** 표를 Unity 확인 목록(§3 Uc)으로 옮긴다.

| # | 지금 화면 동작 | 만드는 규칙 | 새 표의 줄 | 같아야 하나(안) |
|---|---|---|---|---|
| 1 | 대상이 맞는 순간 피격 | Gate 규칙 2·`FirstRelease` | 명중: S가 X 해제 | 같음 |
| 2 | 여러 대상 동시 피격(산탄 등) | 동시 묶음 C1·C2 | 명중: 다른 주체는 서로 기다리지 않음 | 같음 |
| 3 | 관통: 화살이 닿는 대상부터, 접촉 밖 후속은 끝에 | `CombatHitFollowUps.ReleasedByHit`·대상별 해제 | 명중: 해제 또는 S 종료 | 같음 |
| 4 | 연발 탄별 숫자·앞 탄 접촉 피격·끊고 다시 | `CombatVolleyDamageNumbers`·`CombatVolleyContactHits`·`CombatNextHitPass` | 그대로(표시 부품) | 같음 |
| 5 | 넉백 피격과 동시 밀림 | `CombatKnockbackLeadIns`·`CombatPushAlongsidePass` | 밀림: S가 X 해제 + 같은 주체 | 같음 |
| 6 | 여러 대상 동시 밀림, 한 대상이 일으킨 일은 그 대상 차례 | `AttachTargetTurns` | 밀림 다른 주체 통과 + 연쇄는 기본 계획 | 같음 |
| 7 | 끊긴 넉백 경로의 대상은 차례로 | `SplitInterruptedPaths` | 밀림: 같은 주체 규칙 | 바뀜(반사가 끼면 더 이상 반사 뒤로 밀리지 않음) |
| 8 | 작렬 부딪힘이 날아간 피격 실행을 끊음 | `CrashCollisions`·`CutByCollisions` | 연쇄: 기본 계획 | 같음 |
| 9 | 공격자 자신 후속(넉백 발동 등)은 공격 끝 뒤, 상태는 접촉 뒤 | Gate 규칙 1·2 공격자 갈래·`HasReachedStatusContact` | 부속(X = A) | 같음 |
| 10 | 피격 중 같은 명중의 상태 표시 | `CombatHitStatusPass`·`CanOvertake` | 부속(X) + 표시 통과 규칙 그대로 | 같음 |
| 11 | 반사: 숫자는 맞는 순간, 피격 반응 없음 | `CombatThornHeartHits`·`FindReflectionWaits` | 반사: S 종료, 다른 대상을 막지 않음 | 바뀜(a~d에서 밀림이 반사를 기다리지 않음) |
| 12 | 희생 대신 맞기·돌아오기 | `CombatGuardLead`·`IsSettled`·`IsHitFollowUpOf` | 그대로 | 같음 |
| 13 | 처치 연쇄·추가 공격은 원 공격 끝 뒤 | Gate 규칙 1·`OpensAttackSource` | 연쇄: 기본 계획 | 같음 |
| 14 | 가시 폭탄 부착물은 피격 순간 | `CombatThornBombAttachMoments` | 그대로 | 같음 |
| 15 | 넉백 경로 위 오브젝트·지뢰·약한 지반 진입 | `CombatStepContacts`·걸음 Gate·`AttachEntryRecords` | 연쇄: 기본 계획 | 같음 |
| 16 | 피해 중 아이템 발동 | 근원 있는 아이템 사건 = 출처 후속, 없는 것은 `AttachItemEvents` | 부속(소지자) 또는 기본 계획 | 같음 |
| 17 | 사망 뒤 영혼·결과 | 묶음 밖 장벽 | 정산 | 같음 |
| 18 | 플레이어 스킬 경로 투사체의 접촉마다 해제 | 스킬 처리기·해제 | 명중 | 같음 |

### AO-a 틀 (화면 변화 없음)

- **Ta.1** `ICombatActionPlan`(새): `Begin(result, segment)`, `CanStart(index, progress)`, `StopsScan(index, progress)`, `TryGetScheduledSubject`, `IsHitFollowUpOf`, `PlansOrder(index)`(TP-6 칸에 쓰임, 기본 계획은 늘 false).
- **Ta.2** `CombatDefaultActionPlan`(새): 지금 `CanStart` 고리(`CanOverlap`·`CanOvertake`)와 `IsBarrier && !IsOvertakable`를 그대로 옮긴다. 진행 상태(사건 상태 배열·재생 계약)는 읽기 계약 `ICombatPlanProgress`로 받는다.
- **Ta.3** `CombatPresentationOrder`(새): 결과 시작에 `CombatConcurrentGroups.Begin`을 한 번 하고 구간마다 계획을 고른다. 1단계 AO-a에서는 모든 구간이 기본 계획이다. 같은 유닛 규칙(TP-8)은 여기서 덧붙인다. 지금 고리가 이미 같은 주체를 막으므로 동작은 같다.
- **Ta.4** `OrderedCombatPresentation`: `_groups` 다섯 호출을 순서 원본 호출로 바꾼다. `CanStart`·`IsOvertakable` 지역 함수는 기본 계획으로 옮긴다.
- **Ta.5** `CombatSourceSignals`(새)와 Gate 연결: `Release`·`ReleaseAll`·`NotifyCompleted`·`EndAnimation`이 기록한다. `ICombatEventPlayback.Signals`로 넘긴다. 아직 읽는 곳은 없다.
- **Ta.6** `CombatPresentationTrace`(새, TP-12·TP-19)와 콘솔 출력 메뉴. 재생기의 시작·완료·막은 이유를 결과마다 메모리에 남긴다. 인스펙터 칸은 AO-c(Tc.6)에서 그리므로, AO-a 확인은 콘솔 출력으로 한다.
- **완료 기준:** 화면 동작이 HEAD와 같다. 콘솔 출력을 켜면 사건마다 한 줄이 나온다.

### AO-b 역할 분류기 (화면 변화 없음 예상)

- **Tb.1** `CombatEventRole`(새 열거)·`CombatActionRoles`(새, TP-7). 결과 시작에 순서 원본이 공격 구간만 분류한다. 출처 후속은 순차 재생기가 이미 가진 `CombatHitFollowUps` 해석을 재사용한다(같은 결과를 두 번 해석하지 않음).
- **Tb.2** 반사 연쇄 판정을 분류기 한 곳으로 둔다. `CombatEventSubjects`의 반사 판정 둘은 분류기가 부르는 바탕 함수로 남는다.
- **Tb.3** `CombatThornHeartHits.Begin`이 분류기의 반사 연쇄를 읽는다(TP-11).
- **Tb.4** 기본 계획의 반사 예외(`FindReflectionWaits`)가 분류기의 반사 연쇄 전체를 대기로 표시한다(TP-11·TP-15). 공격이 아닌 구간의 a~c가 여기서 풀린다(화면이 바뀌는 유일한 곳 — 보스 패턴 반사).
- **Tb.5** 추적 로그에 역할 칸을 채운다.
- **완료 기준:** 공격 구간의 화면 동작이 HEAD와 같다(분류만 하고 아직 쓰지 않음). 추적 로그의 역할이 §2 AO-0 표와 맞는다.

### AO-c 공격 계획 (화면 바뀜)

- **Tc.1** 박자 목록 형식(TP-17 2판): 새 `CombatActionBeat`·`CombatBeatItem`·`CombatBeatTrigger`·`CombatEventPart`. `CombatAttackActionPlan`(새)의 정적 박자 목록 `Beats`와 그것을 읽는 해석기 `CanStart`·`StopsScan`(TP-9 2판). 신호는 `ICombatSourceSignals`에서 읽는다.
- **Tc.2** Gate의 공격자 상태 갈래 판정(`HasReachedStatusContact`)을 신호 기록 쪽으로 옮겨 Gate와 공격 계획이 같은 함수를 부른다.
- **Tc.3** `CombatStartQuery`에 `PlanOrdered` 칸, `CombatAttackPlayer.FindBlock`이 그 칸이면 Gate 순서 규칙을 건너뛴다(TP-6). Gate에 순서 규칙과 자원 조건을 나누는 입구 둘(`CanBeginResource`·`CanBeginOrdered`)을 둔다.
- **Tc.4** 순서 원본이 공격 구간을 공격 계획으로 보낸다.
- **Tc.5** 반사 발동의 묶음 주체 = 공격자(TP-10).
- **Tc.6** 설정 표 SO 인스펙터 칸(TP-18): 새 `CombatActionOrderSettingsEditor`. 순서 원본의 행동 종류 → 계획 대응 표(`CombatPresentationOrder.Plans`)와 공격 계획 `Beats`를 박자 단위로, 추적 기록의 최근 결과를 박자로 묶어 그린다. 추적 기록에 "박자" 칸(사건의 박자 번호·부분을 낸 시각)을 채운다.
- **Tc.7** 부분 항목 실행(TP-20): 순차 재생기의 부분 항목 확인, 재생 계약 `ShowEarlyPart`, 신호 기록 `MarkContacted`(+ 읽기 `IsContacted`), `CombatAttackStart` 접촉 알림이 첫 접촉을 남김. §5.6 Gate 해제 알림과 `CombatAttackStart` 반사 갈래 걷기. 기본 계획 구간의 반사 부분 항목도 같은 규칙으로.
- **완료 기준:**
  - §3 Uc 목록. 가시갑옷 a~d에서 밀림이 맞는 순간에 나온다. 나머지 줄은 AO-0 표대로다.
  - 설정 표 SO 인스펙터에서 공격 순서 표 줄 목록이 보인다.
  - 재생 중 마지막 결과 칸의 역할·적용된 줄이 화면에서 본 순서와 맞는다.

### AO-d 마무리

- **Td.1** 문서
  - 설계 §9 구현 메모
  - 동시 처리 설계 C1·C2와 히트 타이밍 설계 H3 머리에 "공격 행동은 대신함" 표시
  - 폴더 배치 안내(새 파일 여섯·§2 규칙 "행동 연출 순서는 행동 계획 하나")
  - 추적 로그 사용법 한 단락
- **Td.2** 공유(미전달)
  - 천명님: 반사·Gate·순차 재생기 줄과 바뀐 동작
  - 민형님: 없음(Factory 무변경 예상, 바뀌면 Factory 공유 문서에 한 절)
- **Td.3** 묶음 끝 검토 한 번(새 에이전트, 7기준 + 컴파일 오류 후보). 결과는 보고만 하고, 반영은 사용자 결정 뒤에 한다.
- **Td.4** 2단계(보스 패턴) 계획 후보 메모: 넘어갈 특수 규칙 목록.

---

## 3. Unity 확인 목록

- **Ua (AO-a, 화면 변화 없음):**
  1. 근접 단일 공격
  2. 산탄 여러 대상
  3. 아킴보 연발
  4. 발리스타 충격 볼트 넉백
  5. 무덤지기 넉백(가시갑옷 없음)
  6. 여러 대상 동시 밀림
  7. 넉백 경로 위 지뢰
  8. 1장 보스 포효
  9. 토네이도
  10. 추적 로그 켜기·끄기, 예외 없음
- **Ub (AO-b):**
  - Ua 전체가 같음
  - 추적 로그 역할 칸이 AO-0 표와 맞음
  - 가시갑옷 숫자가 맞는 순간 그대로
  - 보스 포효 + 가시갑옷(보호막 있는 보스면 a·b)에서 밀림이 반사를 기다리지 않음
- **Uc (AO-c):**
  - AO-0 표 18줄을 줄마다 확인
  - 가시갑옷 a(보호막 일부 흡수)·b(전부 흡수)·c·d(경로 위 지뢰)에서 피격·밀림·반사 숫자가 함께 나오고(②·②′), 반사 사실은 공격 끝 뒤(③)
  - 아킴보 연발 + 가시갑옷: 반사 숫자는 첫 탄, 명중은 마지막 탄(지금과 같음)
  - 꼬리 휩쓸기·분쇄 + 가시갑옷: §5.6 동작 그대로(피격·밀림·반사 숫자가 함께, 뒤 보스 피격 반응 없음)
  - 희생 대신 맞기
  - 처치 연쇄
  - 라이더 무장 해제 + 넉백
  - 죽음의 손
  - 플레이어 스킬(화약꽃·마탄)
  - 설정 표 SO(`CombatPresentationSettings_Default`) 인스펙터
    - 기존 칸이 전과 같게 그려지고 값을 고칠 수 있음
    - 맨 아래 "행동 연출 순서 표"에 행동 종류 → 계획 대응과 공격 박자 목록이 박자 단위로 보임(재생 없이)
    - "마지막 결과"에서 같은 박자 항목(예: ② 명중·밀림)의 시작 시각이 같음
    - 재생 중 "마지막 결과"가 결과마다 늘고 최근 5개만 남음
    - 재생을 끝내면 비워짐
    - 칸을 열어 두어도 프레임이 크게 떨어지지 않음

---

## 4. 커밋 묶음

| 묶음 | 파일 |
|---|---|
| AO-a | 새 `.cs` 다섯(`ICombatActionPlan`·`CombatDefaultActionPlan`·`CombatPresentationOrder`·`CombatSourceSignals`·`CombatPresentationTrace`) + `.meta`, 바뀐 `OrderedCombatPresentation`·`ICombatEventPlayback`·`CombatSceneEventPlayback`·`CombatHitGate`·`CombatAttackPlayback` |
| AO-b | 새 `CombatEventRole`·`CombatActionRoles` + `.meta`, 바뀐 `CombatThornHeartHits`·`CombatConcurrentGroups`·`CombatEventSubjects`·`CombatPresentationTrace` |
| AO-c | 새 `CombatAttackActionPlan`·`CombatActionBeat`(`CombatBeatItem`·`CombatBeatTrigger`·`CombatEventPart` 같은 파일 또는 각 파일)·`CombatActionOrderSettingsEditor` + `.meta`, 바뀐 `OrderedCombatPresentation`·`ICombatEventPlayback`·`CombatSceneEventPlayback`·`CombatSceneEventPresenter`·`CombatStartQuery`·`CombatAttackPlayer`·`CombatHitGate`·`CombatAttackPlayback`·`CombatAttackStart`·`CombatThornHeartHits`·`CombatSourceSignals`·`CombatPresentationOrder`·`CombatPresentationTrace` |
| AO-d | 문서만 |

- AO-a·AO-b·AO-c는 각각 따로 커밋해도 컴파일된다(앞 Phase만 의존).
- 사용자 로컬 확인용 전투 설정(TP-14)은 넣지 않는다.

---

## 5. 실행 기록

### 5.1 AO-0 인벤토리 (2026-11-26, 사용자 "As is, start AO-0" → "AO-b까지 진행해" = TP-1~TP-19 그대로, 코드 변경 없음)

§2 AO-0 표 18줄을 코드와 대조했다. 고친 줄은 셋이다.

- **9줄:** 넉백 발동 사건(`KnockbackApplied`)은 주체가 공격자이고 근원이 원 공격 열쇠라 "공격자 부속"이다. 지금도 Gate 규칙 2의 공격자 갈래로 공격 끝 뒤에 시작한다. 같음.
- **15줄:** 넉백 경로 위 발동(지뢰·오브젝트)은 1단계에서 "모름"으로 분류한다. 계획 TP-7은 걸음 접촉을 연쇄로 보려 했지만, 걸음 접촉 해석(`CombatStepContacts`)은 표시 쪽 부품이라 순서 쪽에서 쓰려면 연결이 하나 더 필요하다. 1단계는 연쇄·모름 모두 기본 계획을 따르므로 결과가 같아 미뤘다.
- **16줄:** 아이템 사건(`CombatItemEvent`)은 형식 표에 근원이 없어 출처 후속이 아니다. "모름"이고 지금처럼 `AttachItemEvents`(기본 계획)를 따른다.

정산은 영혼(`CombatSoulEvent`)·결과(`CombatOutcomeEvent`) 두 형식이다. "같아야 하나"는 표 그대로(7·11줄만 바뀜)로 진행했다.

### 5.2 AO-a 틀 (2026-11-26, Unity 에디터 로그상 컴파일 성공 — 재생·시험 미확인, 새 시험 없음)

- **새 파일(`.meta`는 Unity가 만듦):**
  - `Playback/Ordering/ICombatActionPlan.cs`: 계획 계약 `ICombatActionPlan`과 진행 상태 읽기 `ICombatPlanProgress`.
  - `Playback/Ordering/CombatDefaultActionPlan.cs`: 옛 `CanStart`·`IsBarrier && !IsOvertakable`를 그대로 옮김.
  - `Playback/Ordering/CombatPresentationOrder.cs`: 결과마다 묶음 해석 한 번, 행동 구간마다 계획 고르기(지금은 모두 기본 계획).
  - `Playback/Ordering/OrderedCombatPresentation.Trace.cs`: 에디터 전용 부분 파일.
  - `Playback/Ordering/CombatPresentationTrace.cs`: 기록·콘솔 출력 메뉴 `ProjectL > Combat > 연출 순서 콘솔 출력`.
  - `Presentation/Attack/CombatSourceSignals.cs`: 신호 기록 + 읽기 계약 `ICombatSourceSignals`.
- **바꾼 파일:**
  - `OrderedCombatPresentation`(부분 클래스로, 순서 질문 다섯을 순서 원본으로, 추적 기록 지점)
  - `ICombatEventPlayback`(`Signals`, 에디터 전용 `DescribeStartBlock`)
  - `CombatSceneEventPlayback`·`CombatSceneEventPresenter`(두 멤버 넘김)
  - `CombatHitGate`(해제·사건 완료·전체 종료를 신호 기록에)
  - `CombatAttackPlayback`(신호 기록의 주인, 결과 시작·취소에 비움)
- **화면 동작:** 옛 순차 재생기와 같다. 차례 판정은 같은 식을 옮겼고, 표시 쪽 질의 순서도 같다. 늘어난 것은 에디터 전용 기록과, 표시가 막은 사건의 막는 이유 읽기뿐이다.
- **계획과 다른 점**
  - **TP-8:** 같은 유닛 규칙을 순서 원본이 늘 덧붙이지 않는다. 덧붙이면 피격 중 같은 유닛의 상태 표시 앞지르기(`CanOvertake`)가 막혀 옛 동작과 달라진다. 기본 계획은 묶음 규칙이 이미 같은 주체를 막는다. 같은 유닛 규칙은 공격 계획(AO-c)의 해석기가 그 예외와 함께 지킨다.
  - **Ta.1:** `Begin(result, segment)`·`PlansOrder`는 넣지 않았다. 묶음 해석은 순서 원본이 결과마다 한 번 하고 계획은 그 답을 읽는다. `PlansOrder`는 쓰는 곳(AO-c)과 함께 넣는다.
  - **추적 기록의 막는 이유:** 재생 계약에 에디터 전용 멤버로 둔다(폴더 배치 안내 "표시 쪽 입구가 필요하면 그 계약에 `#if UNITY_EDITOR` 멤버로").

### 5.3 AO-b 역할 분류기 (2026-11-26, 컴파일 미확인 — §5.4에 결과)

- **새 파일:**
  - `Playback/Ordering/CombatReflectionChains.cs`: 반사 연쇄 찾기 규칙 원본과 값 `CombatReflectionChain`.
  - `Playback/Ordering/CombatEventRole.cs`: 역할 열거 + 화면 이름.
  - `Playback/Ordering/CombatActionRoles.cs`: 공격 구간 분류기.
- **반사 연쇄 규칙:** 반사 발동 + 같은 구간에서 근원의 공격 그룹이 모두 반사 공격 그룹인 사건이다. 근원 없는 사건(이동 등)은 넣지 않는다. 공격자의 사망·재구성이 있는 연쇄는 표시해 둔다(`EndsAttacker`).
- **바꾼 파일:**
  - `CombatConcurrentGroups`: `FindReflectionWaits`가 연쇄 전체를 대기로 표시한다. 사망·재구성 연쇄는 지금처럼 원래 순서다. `CanOverlap` 반사 갈래에 "연쇄 사건과 주체가 같은 사건은 기다림" 조건 하나를 더했다. 분류기에 출처 후속·연쇄를 내준다(`FollowUps`·`Reflections`).
  - `CombatThornHeartHits`: 연쇄에서 공격자 체력이 처음 준 사건을 맞는 순간에 보인다(잃은 체력 규칙은 지금처럼 `CombatCharacterHits`).
  - `CombatEventSubjects`: 주석만.
  - `CombatPresentationOrder`: 분류기 연결, `RoleAt`·`RoleNameAt`.
- **계획과 다른 점: 화면이 바뀌는 범위가 넓다.**
  - 계획은 "AO-b는 공격 구간 화면 변화 없음, 보스 패턴 반사만 바뀜"이었다. 그런데 반사 예외는 기본 계획(모든 구간)에 있어서, 공격 구간의 a~c(공격자 방어 효과·보호막 흡수·피해 뒤 정산)도 AO-b에서 풀린다.
  - d(밀림 경로가 끊김)는 그대로 남는다(AO-c).
  - 기록에 맞게 §3 Ub에 공격 구간 a~c 확인을 더한다.

### 5.4 Unity 확인 (사용자, AO-a·AO-b 묶음)

- **Ua(화면 변화 없음):** §3 Ua 1~10.
- **Ub:**
  - Ua 전체가 같음.
  - 콘솔 출력을 켜면 결과마다 한 묶음이 나오고, 공격 구간 사건에 역할(동작·명중·밀림·반사·공격자 부속 등)이 붙음. 다른 구간은 역할 칸이 비어 있음.
  - 가시갑옷 기본 경우(무덤지기 1대1): 숫자는 맞는 순간, 피격과 밀림이 함께.
  - 가시갑옷 a·b(보호막 있는 공격자): 이제 피격과 밀림이 함께, 반사 처리는 공격 끝 뒤.
  - 가시갑옷 d(넉백 경로 위 지뢰): 아직 반사 뒤에 밀림(AO-c에서 풀림).
  - 보스 포효·꼬리 휩쓸기 + 가시갑옷: 밀림이 반사를 기다리지 않음.

### 5.5 재생 보고: 분쇄는 반사 뒤에 날아감 (2026-11-26)

- **보고:** 사용자 "꼬리 휩쓸기 시, 피격-밀림 그 후 보스에게 반사딜이 들어가는데. 분쇄에서는 피격 → 반사딜 → 넉백". 휩쓸기는 AO-b 의도대로 됐다.
- **원인:** 분쇄 중앙 대상의 Core 순서는 피격(74 포함) → 반사 연쇄 → 착지(71) → 날아가는 걸음이다.
  - 착지 사건은 형식 표에 근원이 없어 묶음 밖 장벽이고, 반사 대기 예외도 같은 묶음 사건만 앞지르게 한다.
  - 그래서 착지가 반사(보스가 분쇄를 끝낼 때까지 기다림)를 기다렸고, 걸음은 장벽인 착지 뒤라 함께 밀렸다.
  - 휩쓸기는 밀림 요약(77)을 그 묶음에 붙이는 규칙(`AttachTailSweepPushes`)이 이미 있어 풀렸다. 분쇄 착지(71)에는 같은 규칙이 없었다.
- **고친 것(`CombatConcurrentGroups`, Unity 에디터 로그상 컴파일 성공, 재생 확인 대기):**
  - 새 규칙 `AttachShatterLandings`: 착지 사건을 그 분쇄의 피격 묶음(분쇄 출처 열쇠)에 그 대상을 주체로 붙인다.
  - 착지와 그 대상 첫 이동 사이의 그 대상 묶음 밖 사건(위치 보정 체력 정규화)도 같이 붙인다.
- **계획과 다른 점:** 기본 계획 쪽 특수 규칙이 13개에서 14개가 된다(TP-15는 "있는 것은 그대로"였다). 보스 패턴이 계획으로 옮겨 가는 2단계에서 휩쓸기 규칙과 함께 걷는다.
- **반사가 없어도 바뀌는 것:** 착지가 장벽이 아니라서, 같은 분쇄 불길에 맞은 다른 유닛의 피격 반응이 끝나기를 기다리지 않고 중앙 대상이 날아간다.
- **확인:**
  - 분쇄 + 가시갑옷(중앙 대상): 피격과 날아감이 함께, 반사는 분쇄가 끝난 뒤.
  - 분쇄에 불길 대상이 여럿: 중앙 대상이 다른 대상의 피격 반응을 기다리지 않음.
  - 착지 칸이 없어 떨어지는 경우: 지금과 같음.
  - Core는 분쇄 반사를 중앙 대상에게만 한다(`TerrainShatterCalculator.ApplyDamage`의 `if (isCenter) damage.Reflect(victim)`). 불길에만 맞은 아군은 반사가 없다(천명님 규칙, 그대로).

### 5.6 반사딜을 밀림과 같은 순간에 (2026-11-26)

- **요청:** 사용자 "밀림 이후에 반사딜이 아니라, 피격 후에 밀림·반사딜 이 2개가 동시에 들어가야 자연스럽다".
- **원인:** 반사 숫자 앞당김(`CombatThornHeartHits`)은 클립 공격(`CombatAttackEvent`)의 접촉에만 걸려 있었다. 꼬리 휩쓸기·분쇄처럼 공격 사건이 아닌 출처의 반사는 보스가 패턴을 끝낸 뒤 사건 차례에 보스 피격으로 나왔다.
- **고친 것:**
  - 공격 Gate가 대상을 해제하는 순간 알린다(`CombatHitGate` 생성 인자 `targetReleased` → `CombatAttackPlayback` → 사건 Presenter가 `CombatThornHeartHits.Release`를 넘김).
  - 반사를 일으킨 출처가 그 아군을 해제하면 그 순간 공격자에게 숫자·피격 소리·체력 붙잡기를 낸다. 휩쓸기는 꼬리 끝이 그 아군에 닿을 때, 분쇄는 꼬리가 솟는 순간이고, 둘 다 그 대상이 밀리기(날아가기) 시작하는 순간과 같다.
  - 반사 연쇄의 출처 찾기(`CombatReflectionChains.SourceOf`)는 공격 사건만이 아니라 사건 형식 표가 출처로 답하는 사건 모두다(공격 그룹·공격자가 같은 것).
  - 클립 공격은 지금처럼 접촉(연발 첫 탄·관통 그 아군)에서 먼저 보이고, 해제 알림은 이미 보였으면 아무것도 하지 않는다(한 반사는 한 번).
- **바뀌는 것:** 꼬리 보스(보스 패턴)의 반사 피해는 이제 보스 피격 반응 없이 숫자·소리·체력만 맞는 순간에 나온다. 반사 체력 사건이 사건 차례에 오면 사실만 반영한다. 클립 공격 적과 같은 규칙이다(설계 Q-AO5 A를 모든 출처로 넓힘).
- **확인:**
  - 휩쓸기·분쇄 + 가시갑옷: 피격·밀림(날아감)·반사 숫자가 같은 순간에 나옴. 뒤에 보스 피격 반응이 다시 나오지 않음.
  - 일반 넉백 적(무덤지기) + 가시갑옷: 전과 같음.
  - 1장 보스 포효 + 가시갑옷: 반응 공격이 있는 포효면 같은 순간에 나옴.


### 5.7 AO-c 공격 계획 (2026-11-26, 사용자 "AO-c 시작", Unity 에디터 로그상 컴파일 성공 — 그 뒤 이름 세 곳만 바꿈, 재생 미확인, 새 시험 없음)

- **착수 중 정한 것(사용자 결정 둘, 2026-11-26):**
  - **TP-6·Tc.2·Tc.3은 2단계로 미룸("1단계는 Gate 유지").** 공격 계획의 박자 조건은 Gate 규칙 1·2와 같거나 더 엄격합니다. 그래서 Gate 순서 규칙을 건너뛰어도 화면 차이가 없습니다. 반면 건너뛰려면 시작 질의와 시작 단정(사건·걸음) 양쪽에 칸을 넘겨야 하고, 빠지면 단정 예외로 전투가 멈춥니다. 이번에는 박자 계기가 순차 재생기 쪽 조건이고, 표시의 Gate가 같은 규칙을 한 번 더 봅니다. 설계 Q-AO3 A(Gate 순서 규칙 이전)는 2단계에서 합니다.
  - **④ 기본 규칙 박자는 ③ 동작 끝 항목을 기다리지 않음("기다리지 않음").** 같은 구간의 ③(반사·공격자 부속) 중 다른 유닛 것만 건너뛰고, 나머지는 지금 규칙(Core 순서)대로 기다립니다. 넉백 경로 위 지뢰가 유닛이 도착할 때 터지고, 그 뒤 걸음도 멈추지 않습니다. 설계 AO4-4 "모름은 앞 사건 전부"를 이만큼 좁힙니다(설계 P7과 맞춤).
- **새 파일(`.meta`는 Unity가 만듦):**
  - `Playback/Ordering/CombatActionBeat.cs`: 계기 `CombatBeatTrigger`, 부분 `CombatEventPart`, 항목 `CombatBeatItem`, 박자 `CombatActionBeat`, 계기 판단 규칙 `CombatBeatTriggerRules`(공격 계획과 앞 부분 항목이 같이 씀).
  - `Playback/Ordering/CombatAttackActionPlan.cs`: 박자 목록 `Beats`(① 행동 시작 동작 / ② 대상 해제 명중·명중 부속·밀림 / ②′ 대상 첫 접촉 반사 숫자·소리 / ③ 동작 끝 공격자 부속·반사 / ④ 기본 규칙 연쇄·모름 / ⑤ 구간 끝 정산), 처음 만들 때 표 검사, 해석기 `CanStart`·`StopsScan`·묶음 주체.
  - `Playback/Ordering/CombatActionOrderSettingsEditor.cs`(통째 `#if UNITY_EDITOR`): 설정 표 SO 인스펙터. 기존 칸 + "행동 연출 순서 표"(행동 종류 → 계획, 공격 박자 목록) + "마지막 결과"(재생 중, 구간·박자로 묶음).
- **바꾼 파일:**
  - `CombatPresentationOrder`: 행동 종류 → 계획 표 `Plans`·`PlanKindOf`, 공격 구간을 공격 계획으로(Tc.4), 앞 부분 항목 `TakeDueEarlyPart`(반사 연쇄마다, 계기는 공격 표 ②′ 줄), `BeatLabelAt`.
  - `CombatActionRoles`: 사건마다 박자 계기의 출처 색인·대상, 반사 연쇄의 주체 없는 사건이면 공격자(TP-10). 공격 구간 판정은 `Plans` 표를 읽음.
  - `OrderedCombatPresentation`(+ `.Trace`): Tick마다 사건 훑기 앞뒤에서 계기가 온 앞 부분을 재생 계약으로 냄, 추적 기록에 박자·앞 부분 시각.
  - `CombatPresentationTrace`: 사건 기록에 박자·앞 부분 시각.
  - `ICombatEventPlayback`·`CombatSceneEventPlayback`·`CombatSceneEventPresenter`: `ShowEarlyPart(사건, 부분)`, `CanShowAttackerStatus(사건)`.
  - `CombatSourceSignals`: 열린 출처(`IsOpen` — Gate 열기·닫기), 첫 접촉(`IsContacted` — 관통 조우·관통 아닌 탄의 첫 접촉).
  - `CombatHitGate`: 열기·닫기를 신호에 남김, 공격자 상태 갈래를 `IsAttackerStatusReady` 하나로(Gate와 계획이 같은 답). §5.6 해제 알림(`targetReleased`) 걷음.
  - `CombatAttackPlayback`: 생성 인자 `targetReleased` 걷음, `IsAttackerStatusReady`·`MarkContacted`·`MarkContactedAll`.
  - `CombatAttackStart`: 반사 갈래(`TryGetContact`로 해제·접촉에 반사를 끼우던 것)를 걷고 접촉 신호만 남김(반사를 일으키는 출처일 때만 — 지금 조립 꼴 그대로).
  - `CombatThornHeartHits`: 반사 발동 사건(연쇄 머리)으로 찾음, `ShowPreview`·`IsReflectionSource`. `TryGetContact`·`Release` 걷음.
- **계기 조건(해석기, TP-9 2판):**
  - 늘 기다림: 같은 유닛의 앞 미완료 사건(피격 중 상태 앞지르기는 통과), 같은 구간의 기본 규칙 박자 항목(겹치는 묶음은 통과), 앞 구간의 미완료 사건(지금 규칙).
  - ② 대상 해제 = 출처 사건 완료 ∧ (출처가 그 대상을 해제 ∨ 출처가 열려 있지 않음). ③ 동작 끝 = 출처 사건 완료 ∧ (출처가 열려 있지 않음 ∨ 표시가 공격자 상태 표시를 허락). ②′ 대상 첫 접촉 = 접촉 ∨ 해제 ∨ (출처 사건 완료 ∧ 열려 있지 않음).
  - "출처 사건 완료"를 함께 보는 까닭: 공격 사건이 간격·조기 동작으로 늦게 연출되는 동안 Gate가 아직 그 출처를 열지 않아 "열려 있지 않음"으로 보이기 때문입니다. Gate를 열지 못하고 끝난 출처(유닛 표시 없음)는 열려 있지 않음 = 끝남입니다(지금 Gate가 출처 없을 때 모두 허락하는 것과 같음).
- **계획과 다른 점:**
  - TP-6·Tc.2·Tc.3 미룸(위 결정). 그래서 `CombatStartQuery`·`CombatAttackPlayer`는 바꾸지 않았습니다. 공격자 상태 예외는 Gate 함수 하나를 재생 계약으로 묻습니다(Tc.2의 "같은 함수" 목적은 지킴).
  - TP-8: 같은 유닛 규칙의 주체는 묶음 주체 → 형식 표 주체 순입니다(표시의 시작 검사와 같음).
  - 앞 부분 항목은 사건 전체 항목이 아니라 반사 연쇄 머리(반사 발동 사건)에 둡니다. 연쇄 하나에 숫자 하나라서입니다.
- **같이 고친 것:** AO-b의 `CombatThornHeartHits`가 출처 사건으로 대기 목록을 잡아, 출처 하나가 반사 둘을 일으키면(범위 공격이 가시갑옷 아군 둘을 맞힘) 같은 키로 예외였습니다. 반사 발동 사건으로 잡아 풀었습니다.
- **화면이 바뀌는 곳(공격 구간):**
  - 밀림·명중이 반사와 무관하게 대상이 맞는 순간에 나옵니다(가시갑옷 a~d — d 포함).
  - 넉백 경로 위 지뢰·오브젝트는 유닛이 닿을 때(③을 기다리지 않음). 가시갑옷이 없어도 끊긴 경로(지뢰 등)의 밀림이 공격 끝까지 기다리던 것이 맞는 순간으로 바뀝니다(옛 사용자 결정 (a) "끊긴 경로는 그 대상만 차례로"를 공격 구간에서 대신함).
  - 반사 발동 사건은 공격자 연출만 기다립니다(TP-10, 다른 유닛 피격 반응을 기다리지 않음).
- **확인(§3 Uc + 아래):**
  - 콘솔 출력·인스펙터 "마지막 결과"에서 공격 구간 사건에 박자(①~⑤)가 붙고, ② 명중·밀림과 ②′ 반사 숫자 시각이 같음.
  - 범위 공격이 가시갑옷 아군 둘을 맞힘: 예외 없이 숫자 둘.
  - 넉백 경로 위 지뢰(가시갑옷 없음): 밀림이 맞는 순간 시작, 지뢰는 도착할 때.
  - 설정 표 SO 인스펙터 칸 둘(§3 Uc 목록).

### 5.8 재생 보고: 2마리 이상 밀려 떨어지면 추락 소리가 먼저 남 (2026-11-27, Unity 에디터 로그상 컴파일 성공, 재생 확인 대기)

- **보고:** 사용자 "특성에 의해 낭떠러지로 밀렸을 때 추락에는 시간이 걸리지만 사운드는 미리 나옴" → "정확히는 2마리 이상 밀렸을 경우" → 고칠 방향 "B: 도착 즉시 추락".
- **원인:** 넉백 대상은 "밀림과 함께 가는 피격" 실행(피격 클립 길이만큼)을 갖고, 그 통과 규칙(`CombatPushAlongsidePass`)은 캐릭터 사건이 아닌 사건을 모두 통과시켰습니다.
  - 대상이 둘 이상이면 대상 차례 규칙이 추락 사건(`CombatFallEvent`, 주체 없음)을 그 대상의 일(묶음 주체)로 묶습니다. 그래서 추락 사건은 그 대상의 실행만 보고, 통과 규칙에 걸려 도착하자마자 시작해 추락 소리·큐를 냈습니다.
  - 뒤따르는 추락 사망(캐릭터 사건)은 통과하지 못해 피격 실행이 끝날 때까지 기다렸고, 가라앉기(추락 조립)가 그만큼 늦었습니다.
  - 1마리면 추락 사건에 주체가 없어 모든 유닛 연출(그 피격 실행 포함)을 기다려, 소리와 추락이 함께 늦게 나왔습니다. AO-c와 무관하고 대상 차례 규칙 때부터 있던 어긋남입니다.
- **고친 것:**
  - `CombatPushAlongsidePass`: 그 유닛의 추락에 늘 끊깁니다(`IsCutBy` 첫 줄). 그래서 모든 규칙이 끊길 수 있습니다(`Cuttable` = 참). 밀림 지연(1장 보스 패턴)과 함께 써도, 추락은 밀림 걸음 뒤에만 오고 밀림 걸음은 피격 사건 완료를 기다리므로, 끊기는 때는 이미 완료를 알린 뒤입니다.
  - `CombatFactEventHandler`: 추락 사건이면 소리·사실 반영 전에 그 유닛의 실행을 끊습니다(새 생성 인자 `cutRun` = `CombatHitStart.CutPrevious`, 사건 Presenter 한 줄).
  - `CombatEventTypeTable`: 추락 사건의 주체 = 떨어지는 유닛(구조물). 1마리일 때도 같은 길(그 유닛 연출만 기다림 → 실행 끊음)을 타게 합니다. 도착은 그 유닛의 걸음 레인 막기가 기다립니다.
  - `CombatHitStart`: 밀림 지연 주석만.
- **화면이 바뀌는 것:**
  - 넉백·죽음의 손 휩쓸기로 낭떠러지에 들어간 유닛은 도착(과 펴기) 뒤 바로 소리와 함께 떨어집니다. 피격 클립은 그때 끊깁니다. 1마리·여러 마리 모두입니다.
  - 추락 사건이 이제 그 유닛 연출만 기다려, 다른 유닛 연출(다른 대상의 피격 등)이 끝나기를 기다리지 않습니다.
  - 용암 분출·꼬리 분쇄(착지 칸 없음)에서 떨어지는 대상의 추락 사건이 그 묶음에 들어(주체가 생겨 묶음 규칙이 받음), 다른 대상을 기다리지 않습니다.
- **확인:**
  - 넉백으로 2마리 이상이 낭떠러지에 떨어짐: 각자 도착하자마자 소리·가라앉기가 함께.
  - 1마리 넉백 추락: 같음(전에는 피격 클립 끝까지 서 있다 떨어짐).
  - 죽음의 손 휩쓸기 추락, 1장 보스 음파·포효 밀림 추락(밀림 지연), 약한 지반 붕괴 추락.
  - 장애물(화약통 등)이 밀려 떨어짐.

### 5.9 AO-d 마무리 (2026-11-27, 사용자 "AO-d 진행해", 코드 변경 없음)

- **Td.1 문서:**
  - 설계 §9 구현 메모(새 파일 12개, 설계와 다른 점, 재생 보고 반영).
  - 대신함 표시: [동시 처리 설계](../specs/2026-10-17-combat-concurrent-presentation-design.md) 머리(공격 행동의 시작 순서는 박자 목록, C1 묶음 해석은 남음), [히트 타이밍 설계](../specs/2026-10-16-combat-hit-timing-design.md) 머리(공격 Gate는 신호 원본, 1단계는 규칙 1·2도 함께).
  - [폴더 배치 안내](../viewDocs/combat-view-folder-guide.md): 갱신 줄, §1.1 `Ordering/` 칸, §2 규칙 줄 셋(행동 연출 순서 / 사건의 앞 부분 / 재생 순서 확인).
- **Td.2 공유(미전달):** 천명님 [공유 메모](../handoffs/2026-11-27-combat-action-presentation-order-cheon-share.md)(바뀐 줄 아홉 파일·바뀐 동작·1단계 결정·확인 부탁 셋). 민형님은 없음(Factory 무변경). Core 전달 문서는 고치지 않음(Core 변경·요청 없음).
- **추적 기록 보는 법:**
  - 콘솔: 메뉴 `ProjectL > Combat > 연출 순서 콘솔 출력`(이 PC만, 기본 꺼짐)을 켜면 결과가 끝날 때(취소 포함) `[연출 순서] 결과 N — 초` 한 묶음이 남습니다. 줄마다 `[색인] 형식(종류) 주체 | 구간 계획 · 역할 · 박자 | 앞 부분 · 시작 · 완료 | 기다림`입니다. "기다림 순서"는 계획이 막은 것, 그 밖(`AttackGate`·`PieceSubject`·`StepLane` 등)은 표시가 막은 것입니다.
  - 인스펙터: `CombatPresentationSettings_Default` 맨 아래 "행동 연출 순서 표"(재생 없이 — 행동 종류 → 계획, 공격 박자 목록)와 "마지막 결과"(재생 중 — 최근 5개 결과, 구간·박자로 묶음). 같은 박자 항목의 시작 시각이 같으면 함께 시작한 것입니다.
- **Td.4 2단계 후보:**
  - **Gate 순서 규칙 이전(TP-6·Tc.2·Tc.3, 설계 Q-AO3 A):** 시작 질의·시작 단정(사건·걸음)에 "계획이 정함" 칸을 함께 넘기고, Gate를 자원 조건·순서 규칙 둘로 나눔. 단정과 질의가 어긋나면 예외로 멈추므로 둘을 같은 값으로 묶는 것부터.
  - **행동 종류별 계획(설계 AO7):** 보스 패턴 → 기믹 턴 끝 → 나머지. 옮길 때마다 그 행동만 쓰던 묶음 특수 규칙을 걷습니다. 지금 `CombatConcurrentGroups.Begin`의 규칙과 쓰는 행동:

    | 규칙 | 쓰는 행동 | 옮길 계획 |
    | --- | --- | --- |
    | `AttachPatternPushes` | 1장 보스 음파·포효 | 보스 패턴 |
    | `AttachTailSweepPushes`·`AttachShatterLandings` | 꼬리 휩쓸기·분쇄 | 보스 패턴 |
    | `AttachSweepMoves` | 죽음의 손 휩쓸기(공격 앞 구간) | 공격 앞 구간(선행 구간)을 공격 계획에 넣을 때 |
    | `AttachLavaEruptionTargets`·`AttachWhiteFlameRecipients`·`AttachFumaroleRecipients`·`AttachRockfallRecipients` | 용암 분출·백염·분기공·낙석 | 기믹 턴 끝 |
    | `AttachItemEvents`·`AttachEntryRecords`·`AttachTargetTurns`·`SplitInterruptedPaths`·`FindReflectionWaits` | 공통(아이템·약한 지반 진입·여러 대상 밀림·끊긴 경로·반사) | 모든 행동이 계획을 가진 뒤 역할·박자로 대신 |

  - **앞당김 부품 → 부분 항목(설계 AO6·P8):** 밀림 앞 피격(`CombatKnockbackLeadIns`), 연발 탄별 숫자·접촉 피격(`CombatVolleyDamageNumbers`·`CombatVolleyContactHits`), 휩쓸기 피격(`CombatSweepHits`), 피격 중 상태(`CombatHitStatusPass`), 가시 폭탄 부착 순간(`CombatThornBombAttachMoments`).
  - **기본 계획 구간의 끊긴 경로:** 보스 패턴 밀림 경로 위 지뢰 등에서 반사가 아직 장벽입니다(보스 패턴 계획이 풉니다).
  - **걸음 접촉 연쇄:** 1단계는 "모름"으로 분류합니다. 걸음 접촉 해석(`CombatStepContacts`)을 순서 쪽이 읽게 되면 "연쇄"로 나눕니다.
- **Td.3 묶음 끝 검토:** §5.10.

### 5.10 묶음 끝 검토 (2026-11-27, 새 에이전트 하나, 읽기 전용 — 반영은 사용자 결정 뒤)

- **대상:** AO-a·AO-b·AO-c, §5.5·§5.6·§5.8 수정. 검토 기준 = 7기준(SSOT·SOLID·FW·독립성·캡슐화·C#/Unity·If/Tick).
- **컴파일 오류 후보: 없음.** Editor.log 마지막 기록이 가장 늦은 수정보다 뒤이고 `error CS` 줄이 없음. partial 메서드 여덟·새 재생 계약 멤버 넷·이름 충돌·`#if UNITY_EDITOR` 짝·CustomEditor 중복을 직접 대조. 시험 657개 중 바뀐 API를 부르는 곳 0.
- **멈춤(서로 기다림): 찾지 못함.** 모든 규칙이 앞 색인만 봐서 순환이 없음. 경우별 대조(단타·여러 대상 넉백·연발·관통·가시갑옷·추가 공격·희생·플레이어 스킬·선행 구간·간격·표시 없는 공격자)는 M1·M2 말고 지금과 같음.
- **높음: 없음.**
- **중간**
  - **M1 반사 숫자·소리가 두 번 나올 수 있음.** 출처가 Gate를 열지 못하고 사건 시작 안에서 바로 끝날 때(공격자 클립·표시가 없어 `CombatAttackStart.TryBegin`이 거짓). 훑기 안에서 반사 피해가 시작되면 `WasShown`이 거짓이라 `ShowUnsplit`으로 숫자가 나오고(`CombatCharacterEventHandler.cs:92-99`), 훑기 뒤 `ShowDueEarlyParts`에서 ②′가 열려 `ShowPreview`가 남은 대기 목록으로 한 번 더 냄. 보스 패턴도 Gate 없이 끝나면 같음. 경로는 코드로 확인, 얼마나 자주 나는지는 추정.
    - 권장: 반사 피해 사건이 보이지 않은 채 시작하면(캐릭터 처리기 else 갈래) `CombatThornHeartHits`의 대기 목록에서 그 반사를 뺌. "반사 발동 사건이 시작됐으면 버림"은 §5.6 보스 패턴 시점을 되돌리므로 쓰지 않음.
  - **M2 희생 돌아오기 대기(`IsSettled`)의 뜻이 바뀜.** `IsSettled`는 "기다리는 후속 중 지금 시작할 수 없는 것은 세지 않음"인데, 공격 계획의 `CanStart`가 박자 계기까지 보게 돼 아직 해제되지 않은 수호자의 명중 후속도 세지 않게 됨. 수호자가 첫 Hit보다 늦게 해제되는 조립(관통에서 수호자가 첫 조우가 아닌 경우 등)이면 수호자가 맞기 전에 돌아갈 수 있음(추정). 인벤토리 12번 "같음"이 깨질 수 있는 곳.
    - 권장: 계획에 "순서로만 막힘" 질문을 하나 더 둠 — ②·②′처럼 출처 신호를 기다리는 항목은 "시작할 수 있음"으로 셈(같은 실행 안에서 해제되므로 서로 멈추지 않음), ③ 동작 끝만 세지 않음(옛 TS-g M1이 피한 서로 기다림). 기본 계획은 지금 `CanStart` 그대로.
  - **M3 접촉 신호를 반사 출처일 때만 기록함**(`CombatAttackStart.cs:280`). Gate 신호의 뜻이 소비자 하나(가시 심장)에 묶여, 뒤에 다른 앞 부분 항목·②′ 계기를 더하면 조용히 "해제 = 접촉"으로 떨어짐.
    - 권장: 클립 공격이면 접촉을 늘 기록(목록 몇 칸).
- **낮음**
  - L1 쓰지 않는 코드: `ICombatSourceSignals.HasCompleted`·`HasEnded`와 그 기록, `CombatPresentationTrace.Version`(설명과 달리 인스펙터가 안 씀), `CombatPresentationOrder.Count`·`RoleAt`.
  - L2 판단 두 벌: 앞 부분 항목을 둘지(순서 원본 = 출처 있는 연쇄 모두, 가시 심장 = 잃은 체력이 있는 연쇄), `CombatReflectionChains.Find`가 결과마다 두 번 돎(규칙은 하나), `CombatAttackActionPlan.SubjectOf`가 `CombatStartQuery.TryGetSubject`의 주체 규칙을 다시 씀.
  - L3 캡슐화: `CombatConcurrentGroups.FollowUps`·`Reflections`가 바꿀 수 있는 객체를 내줌, `ICombatPlanProgress.Playback`이 재생 계약 전체를 계획에 줌(읽기 질문만 담은 좁은 계약 권장), `CombatActionBeat.Items`가 배열을 그대로 내줌.
  - L4 낡은 주석: 추락에 주체가 생겨 `AttachShatterLandings` remarks("추락·사망은 묶음 밖")·`AttachLavaEruptionTargets` 설명("추락 기록 건너뜀")이 코드와 다름(동작 변화는 §5.8이 의도한 것). 착지 칸이 없는 분쇄면 구간 끝까지 그 대상 사건을 붙임(추정, 위험 작음).
  - L5 에디터 비용: 추적 기록이 막힌 사건마다 Tick마다 `FindBlock`을 한 번 더 부름, 인스펙터 `_openResults`가 줄지 않음.
  - L6 늘 거짓인 갈래: 공격 구간에서는 모든 사건이 역할을 받아 `CanStart`·`StopsScan`의 "박자 없음" 갈래에 닿지 않음(방어 코드로 둘 만함).
  - L7 `CombatPushAlongsidePass.Cuttable => true`는 "추락은 그 유닛 밀림 걸음 뒤에만 온다"에 기댐. 지금 Core 순서·같은 유닛 대기로는 지켜짐(추정, 위험 작음).
- **7기준 평균 약 7.9:** SSOT 7.5 · SOLID 7.5 · FW 9.5 · 독립성 7.0 · 캡슐화 7.0 · C#/Unity 8.5 · If/Tick 8.0.
- **결정 대기:** 반사 범위(권장 M1 → M2 → M3, 낮음은 L1·L4 먼저, L3 좁은 계약은 2단계 Gate 이전과 함께).

### 5.11 검토 반영 M1·M2·M3 (2026-11-27, 사용자 "Fix M1, M2, M3", 컴파일 문제 없음 — 사용자 확인·에디터 로그 01:06 빌드 성공, 새 시험 없음, 재생 미확인)

- **M1 반사 숫자 두 번:** `CombatThornHeartHits`에 피해 사건 → 반사 발동 사건 표(`_artifactOf`)와 `Forget(damage)`를 두고, 캐릭터 처리기(`CombatCharacterEventHandler.TryBeginBeforeFacts`)가 앞 부분이 아직 안 보인 피해를 사건 차례에 시작할 때(`WasShown` 거짓 갈래) 부릅니다. 그 사건이 숫자·피격을 내고, 뒤에 계기가 와도 `ShowPreview`는 아무것도 안 합니다. "반사 발동 사건이 시작되면 버림"은 §5.6 보스 패턴 시점을 되돌려 쓰지 않았습니다.
- **M2 희생 돌아오기 대기:** 계획 계약 `ICombatActionPlan`에 질문 `CanStartBeforeSourceEnds`(출처가 끝나기 전에 시작할 수 있는지 — 출처의 접촉·해제 신호만 기다리는 것도 참)를 더하고, 출처 후속 정리 `OrderedCombatPresentation.IsSettled`가 `CanStart` 대신 이것을 씁니다.
  - 기본 계획: `CanStart`와 같음(옛 동작 그대로).
  - 공격 계획: ②·②′ 계기 박자 항목은 늘 지키는 순서(`WaitsAlways`)만 봄 → 수호자가 아직 맞지 않았으면 그 명중 후속을 세어 돌아가지 않음. ③ 동작 끝 항목은 `CanStart` 그대로(세면 출처 실행과 서로 기다림 — 유닛 행동 계획 TP-13).
  - 대상 해제는 같은 출처 실행 안에서 와서 세어도 멈추지 않습니다. 해제가 출처 끝에만 오는 조립이면 옛 기본 규칙도 같은 후속을 셌으므로 위험은 전과 같습니다.
- **M3 접촉 신호:** `CombatAttackStart`가 클립 공격이면 늘 접촉 신호를 남깁니다(관통·범위 부채꼴 = 대상별 `TargetContactSignal`, 그 밖 = 출처 첫 접촉 `SourceContactSignal`, 단타 근접은 해제가 곧 접촉). 일반 클립 조립(`ComposeClip`)과 범위 조립(`TryComposeArea`) 둘 다입니다.
  - 그래서 `CombatThornHeartHits.IsReflectionSource`·`_sources`와 `CombatAttackStart`의 생성 인자 `thornHeartHits`를 걷었습니다(Presenter 생성 줄 하나, Factory 무변경).
  - 보이는 것이 바뀔 수 있는 곳: 여러 타 범위 공격(`TryComposeArea`)이 가시갑옷 아군을 맞히면 반사 숫자가 마지막 타 → 첫 타로(일반 클립 공격의 "연발은 첫 탄"과 같은 규칙). 지금 반사가 닿는 범위 공격 데이터는 확인하지 않았습니다.
- **바꾼 파일:** `Playback/Support/CombatThornHeartHits`·`CombatAttackStart`, `Playback/Handlers/CombatCharacterEventHandler`, `Playback/Ordering/ICombatActionPlan`·`CombatDefaultActionPlan`·`CombatAttackActionPlan`·`CombatPresentationOrder`·`OrderedCombatPresentation`·`CombatActionBeat`(주석), `Presentation/Attack/CombatSourceSignals`(주석), `Playback/CombatSceneEventPresenter`(생성 줄). 새 파일 없음.
- **Unity 확인(추가):**
  - 공격자 표시·클립이 없는 적이 가시갑옷 아군을 칠 때 반사 숫자가 한 번만 나옴.
  - 희생 수호자가 관통·연발 공격에서 맞은 뒤에 돌아옴(맞기 전에 돌아가지 않음), 공격자가 반사로 죽는 경우 멈추지 않음.
  - 연발·관통 가시갑옷 반사 숫자 시점이 전과 같음(첫 탄·그 아군에 닿을 때).
- **남은 낮음:** L1~L7 그대로(§5.10).
- **스테이지(2026-11-27 사용자 "컴파일 확인했어, 문제 없음 스테이지에 올려"):** 이 작업 파일 46개(코드 15 수정 + 새 `.cs` 12·`.meta` 12, 문서 7)를 스테이지, 커밋 전. 뺀 것: FMOD 캐시·카탈로그, 글꼴 에셋 다섯, `Akimbo.prefab`, `Combat.unity`, URP·그래픽 설정 셋(이 작업이 아님). 이어서 사용자 지시("커밋해줘")로 Claude가 이 46개를 한 커밋으로 커밋(push 안 함).

### 5.12 재생 보고: 여러 대상 보스 패턴에서 "포효 → 피격 → 반사 → 피격" (2026-11-27, 사용자 "그렇게 고쳐", 컴파일 미확인, 새 시험 없음, 시험 변경 없음, 재생 확인 대기)

- 보고: 포효에 여러 유닛이 맞으면 가끔 "포효 → 피격 → 반사 → 피격"이 됨(다음 대상의 피격이 앞 대상의 반사 뒤로 밀림).
- 원인:
  - Core는 보스 패턴 피해(`BossPatternDamage` — 음파·포효·꼬리 휩쓸기·분쇄)를 대상마다 "피해 → 가시 심장 반사"로 정산하고, 밀림은 모든 피해 뒤에 몰아서 낸다. 그래서 반사 연쇄가 대상과 대상 사이에 낀다.
  - 반사 연쇄를 원 공격 묶음의 다른 유닛이 앞지르게 하는 예외(`CombatConcurrentGroups.FindReflectionWaits`, AO-b)는 **원 묶음에 밀림 걸음이 있을 때만** 켜졌다(넉백 공격용 조건).
  - 밀리는 대상이 하나도 없으면(헤비, 잔해·벽에 버팀 — 발구르기 잔해는 아군 바로 아래에 놓이고 열 그림자 뒤로는 잔해 위 아군만 맞음, 모두 사망) 반사 발동이 장벽으로 남는다.
  - 반사 체력 사건은 패턴 행위자(보스) 자신의 후속이라 패턴 연출 끝까지 기다리므로(`CombatHitFollowUps.AddPatternFollowUp`), 다음 대상의 피격이 포효 동작 끝 + 반사 뒤로 밀렸다.
  - 패턴은 기본 계획 구간이라 공격 계획(AO-c)의 박자 규칙이 닿지 않는다.
- 고친 것(`Playback/Ordering/CombatConcurrentGroups.cs` 한 곳, 용근 줄): 반사 대기를 켜는 조건에 "원 묶음에서 반사 뒤에 **다른 대상**(공격자도, 반사를 일으킨 아군도 아닌 유닛)의 사건이 있음"을 더함(`IsOtherTarget`). 밀림 조건은 그대로다.
- 결과(예상): 포효 → 모든 대상 함께 피격 → (포효 연출 끝) → 반사. 밀림이 있을 때와 같은 모양이다. 대상 하나·밀림 없음은 지금처럼 피격 → 반사.
- 함께 바뀌는 것: 같은 규칙을 쓰는 음파·꼬리 휩쓸기·분쇄(중앙 대상만 반사), 적의 여러 대상 공격(공격 계획도 `CanOverlap`을 씀 — 다른 대상이 한 대상의 반사를 기다리지 않음).
- Unity 확인(사용자):
  1. 포효·음파에 밀리지 않는 대상(헤비·잔해 바로 위) 둘 이상 + 가시 심장: 모든 대상이 함께 맞고, 반사는 그 뒤.
  2. 밀리는 대상이 있는 포효: 전과 같음(피격·밀림 함께, 반사 뒤).
  3. 대상 하나·밀림 없음: 피격 → 반사 그대로.
  4. 적 범위 공격이 가시 심장 아군 둘 이상을 칠 때 피격이 반사 사이로 갈라지지 않음.

### 5.13 1장 보스 반사딜도 맞는 순간에 — 2장 꼬리 보스와 맞춤 (2026-11-27, 사용자 "B로 지금 맞춰", 컴파일 미확인, 새 시험 없음, 시험 변경 없음, 재생 확인 대기)

- 보고: 2장 꼬리 보스는 공격과 동시에 반사딜이 보이는데, 1장 보스(음파·포효)는 밀림까지 끝난 뒤에 보임.
- 원인: 두 보스가 다른 재생 길을 탄다.
  - 꼬리 보스 휩쓸기·분쇄 사건은 Core가 공격 그룹을 실어 주는 행동 시작이라 공격 출처다. 반사 연쇄 규칙(`CombatReflectionChains.SourceOf`)이 출처를 찾고, 반사 앞 부분(숫자·소리·체력, `CombatThornHeartHits.ShowPreview`)이 그 아군이 맞는 순간(공격 표 ②′ 계기 `TargetContacted`)에 나온다.
  - 1장 보스 충격(80·85)은 공격 그룹이 없어 View가 따로 둔 패턴 출처 길(충격 ~ 정산 구간을 후속으로, 1장 보스 계획 §5.13)이다. 반사 연쇄 규칙이 공격 출처만 찾아 출처가 −1이 되고, 앞 부분이 열리지 않는다. 반사 체력 사건은 패턴 행위자(보스) 자신의 후속이라 패턴 연출 끝(밀림 뒤)까지 기다린다.
- 고친 것(`Playback/Ordering/CombatReflectionChains.cs` `SourceOf` 하나, 용근 줄): 패턴 충격(`OpensPatternSource`)은 행위자가 반사를 받는 공격자이고 반사 발동이 그 충격 구간(`CombatConcurrentGroups.PatternWindowEnd` — 후속 대응과 같은 구간) 안이면 출처로 본다.
- 대조: 공격 Gate는 패턴 충격도 출처로 열고(`Begin`), 후속 대응이 맺은 대상마다 해제 신호를 남긴다(`Release`·`ReleaseAll` → `CombatSourceSignals.MarkReleased`). 계기 `TargetContacted`는 해제 신호로도 열린다. 그래서 반사 숫자는 음파면 바람이 그 아군에 닿는 순간, 포효면 포효가 맞는 순간에 나온다. 반사 체력 사건은 지금처럼 연출 끝에 사실만 반영한다(이미 보였으면 숫자·소리를 다시 내지 않음).
- 함께 바뀌는 것: 출처 색인을 읽는 역할 분류기(`CombatActionRoles`)·추적 기록의 반사 줄이 출처를 갖게 된다. 패턴 구간은 기본 계획이라 재생 순서 판단은 그대로다.
- 남은 차이: 두 보스가 여전히 다른 재생 길(공격 출처 / 패턴 출처)이다. 하나로 합치려면 Core가 80·85에 공격 그룹을 싣고 View 패턴 출처 길을 걷는 설계가 필요하다(사용자가 이번에는 고르지 않은 안 C).
- Unity 확인(사용자):
  1. 포효·음파가 가시 심장 아군을 칠 때 보스 반사 숫자·소리가 그 아군이 맞는 순간에 나옴(밀림 끝을 기다리지 않음). 보스 체력 바도 그때 줄어듦.
  2. 반사 숫자가 두 번 나오지 않음(연출 끝에 다시 나오지 않음).
  3. 2장 꼬리 보스·일반 공격의 반사는 전과 같음.
