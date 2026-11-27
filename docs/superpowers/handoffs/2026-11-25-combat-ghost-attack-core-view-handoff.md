# View 검증 인계 — 고스트 자리에서 바로 공격 (이동 → 적 클릭 = 이동 후 공격)

2026-11-26 갱신 · 천명 → View 작업자 · 미전달 · [설계](../specs/2026-11-25-combat-ghost-attack-design.md) GA1~GA6 · [계획](../plans/2026-11-25-combat-ghost-attack-plan.md) 실행 기록 §4 · Core 기록 [Core 전달 문서 §5.117](2026-09-24-view-core-data-boundary-handoff.md)

> 처음(11-25)에는 View 구현을 넘기는 문서였지만, 사용자 지시("view가 해야하는 작업도 한번 진행해봐, 이후 검증과 자잘한 확인들을 view 인계로")로 **Core와 View 구현을 모두 천명 세션에서 넣었다.** 이 문서는 이제 **Unity 재생 검증과 세부 조정 요청**이다. 컴파일은 Unity 6000.0.73f1 배치 모드로 확인했고 Core·View 시험은 통과했지만, **Play 모드 재생은 한 번도 하지 않았다.**

## 1. 무엇이 바뀌었나 (플레이어 기준)

```text
[이동 모드] ──빈 목적지 클릭──► 고스트가 서고, 승인되면 자동으로 [고스트 공격 모드]
   고스트 공격 모드에서:
   ├─ 유닛·구조물 칸 클릭 ─► 조준이 되면: 이동 명령 → 이동 결과가 다 그려지면 같은 조준으로 공격 명령 → 공격 모드 자동 해제
   │                        조준이 안 되면: 이동하지 않고 공격 거절 안내
   ├─ 고스트 칸 다시 클릭 ─► 이동만 확정 → 이동 결과 뒤 실제 자리 공격 모드 자동 진입(가용성 답 = 공격 가능일 때만)
   ├─ 출발 칸(원본) 클릭 ──► 고스트 버림 → 이동 모드(취소 효과음)
   ├─ 다른 빈 칸 클릭 ─────► 범위 안이면 그 칸으로 새 고스트(승인되면 다시 고스트 공격), 밖이면 고스트 정리
   ├─ 우클릭 · G · 공격 버튼 ─► 고스트 버림 → 이동 모드
   └─ 이동 중 숨은 효과로 실제 정지 칸이 다르면 ─► 공격하지 않고 "이동 중 상황이 바뀌어 공격하지 않았습니다" + 실제 자리 공격 모드
```

- 고스트 공격 모드 동안: 경로·고스트·이동 범위는 그대로 보이고, 그 위에 **고스트 자리 기준** 공격 범위가 깔린다. 적 위 호버 = 고스트 자리에서 친 예상 체력·넉백·궤적(궤적은 고스트 칸에서 출발).
- 빈 칸은 공격으로 받지 않는다(계획 TP-2 — 방향·칸 조준 유닛도 빈 칸 클릭 = 새 목적지). 빈 칸을 향한 공격은 이동만 확정 뒤 일반 공격 모드에서.
- 드래그 이동은 지금 그대로(놓으면 바로 이동).
- 튜토리얼 1-1 이동 연습(step 18, `MoveOnly`)은 이동 뒤 공격 조회가 막혀 지금처럼 클릭 이동만 한다. 공격 연습(step 22)은 고스트 공격이 된다.

## 2. 코드 지도

### 2.1 Core (계산)

| 파일 | 내용 |
|---|---|
| `CoreCaculator/Application/Combat/CombatMoveAttackPreview.cs`(새) | 이동 뒤 공격 범위/예상. `ProjectMove`(이동 부분만, 불변 `CombatMoveProjection`)·`Range`·`Attack` |
| `CombatMovementCalculator.PreviewProjected` | 공개 이동 견적 + 이동 뒤 입력. 이 미리보기에서는 `preservePublic: true`(양측 공개 지형 유지 — 벽 있는 맵에서 공격 계산이 멈추던 결함 수정) |
| `CombatSystem/CombatPreviewService.cs` | 새 종류 둘. **이동 투영 캐시 한 칸**(전투·조회 판·진영 턴·행위자·경로가 같으면 재사용) — 고스트를 세운 채 호버할 때 이동을 다시 계산하지 않음 |
| `Contracts/Combat/CombatPreviewResult.cs` | `ForMoveAttackRange`·`ForMoveAttack`·`IsAfterMoveAttack`. 이동 실패면 승인 문맥이 null일 수 있음(일반 이동 견적과 같음) |
| `BufferSystems/Core/BattleTransactions.cs` | 게시 모양 검사 |
| `BufferSystems/CombatView/CombatViewPreviewKind.cs`·`CombatViewPreview.cs` | `MoveAttackRange = 16`·`MoveAttack = 17`, 요청 생성 |

### 2.2 View (입력·표시)

| 파일 | 내용 |
|---|---|
| `Input/MovePath/CombatGhostCandidate.cs`(새) | 승인 고스트 값(행위자·경로·공격 기준 칸 = Core 투영 행위자 자리) |
| `Input/MovePath/ICombatGhostMove.cs`(새) | 공격 입력 → 이동 입력: 고스트 이동 제출·교체·정리 |
| `Input/MovePath/CombatMovementQuote.cs` | **승인 유지 조건 변경**: 슬롯 소유 → 승인 때의 조회 판 번호와 같음(TP-3). 고스트 공격이 슬롯을 써도 이동 확정 자격 유지. `TrySubmit(out number)` |
| `Input/MovePath/CombatClickMove.cs` | 승인 순간·후보 소멸 알림, `TrySubmitGhost`·`Retarget`·`IsGhostReady` |
| `Input/MovePath/CombatPathInput.cs` | `ICombatGhostMove` 구현, `HoldClickForAttack`(고스트 공격 동안 후보 사실을 공격 포인터 대상으로 읽음), `BindGhost` |
| `Input/Interaction/AttackTargetingInteraction.cs` | 고스트 출처(`_ghost`): 범위 `MoveAttackRange`·호버/이유 `MoveAttack`, 방향 조준·쓸기 쪽을 고스트 칸 기준, 고스트 클릭 차례(`ReleaseInGhost`), 이어 칠 공격·자동 공격 모드(`TickFollowUp`), 모든 종료가 `Exit` 한 곳에서 고스트 정리 |
| `Input/Interaction/CombatInteraction.cs` | 두 기능을 잇는 한 곳(생성자 `BindGhost`·`BindGhostMove`), `OnGhostReady`·`OnGhostEnded`, 전경 전환이 클릭 후보를 남김(`BeginForeground(next, keep)`), Tick 끝 후속 |
| `Input/CombatInputPolicy.cs` | 새 종류 국면 = Combat, 튜토리얼 `AttackPractice` 허용 |
| `Input/Assist/CombatActionNotice.cs` | 안내 `GhostAttackInterrupted` |
| `Input/Contracts/ICombatAttackTrajectoryFeedback.cs`·`Display/Feedback/CombatAttackFeedback.cs`·`CombatAttackTrajectory.cs` | 궤적 출발 칸 덮어쓰기 `SetAttackOrigin` |

Factory·씬·프리팹·SO 변경 없음.

## 3. 확인된 것 (배치 모드)

- 컴파일: Unity 6000.0.73f1 배치 모드, 오류 0, 바꾼 파일 새 경고 0.
- Core 시험(새로 씀, 사용자 허락): `Assets/Tests/EditMode/CombatMoveAttackPreviewTests.cs`(8) · `CoreIntegration/MoveAttackPreviewPublicationTests.cs`(3 + 측정 1, 운영 DB 어댑터 → 미리보기 서비스 → Buffer 게시 → 실제 이동·공격 명령). 결과가 실제 이동 뒤 공격과 같음, 벽 있는 맵, 이동 실패, 캐시 재사용·무효화 포함. 관련 기존 시험 포함 186/186 통과.
- 독립 리뷰 지적 중 고친 것: 벽 있는 맵 예외(재현 시험으로 확인 후 수정), 이동 실패 시 예외(시험이 먼저 잡음), 호버마다 이동 재계산(캐시: 호버 1.39 → 0.55ms, 일반 공격 미리보기 0.57ms와 같음), 위치 이동 시 공격 기준 칸.
- View 시험 어셈블리(`ProjectL.Tests.View`·`CombatViewBoundary`) 45/45 통과 — 고스트 공격을 직접 확인하는 View 시험은 없다(View 작업 규칙).
- 기존 실패 1건 `EnemyActionAssessmentTests.FrozenRoutePreviewAndExecutionRemainEquivalent`는 이 작업과 무관(호진님 `e13632bcc`가 명령 결과에 `SoulSettlement`를 더해 11-12 고정 기준 파일과 달라짐).

## 4. 재생 확인 부탁 (체크리스트)

| # | 장면 | 볼 것 |
|---|---|---|
| 1 | 근접 유닛 클릭 이동 → 고스트 | 승인 직후 공격 범위가 고스트 자리 기준으로 깔리는지, 경로·고스트·이동 범위가 그대로인지 |
| 2 | 고스트 상태에서 적 호버 | 예상 체력·넉백·궤적이 고스트에서 출발하는지 |
| 3 | 사거리 안 적 클릭 | 걷고 → 바로 공격, 공격 뒤 공격 모드 해제, 명령 2건(이동·공격) |
| 4 | 사거리 밖 적 클릭 | 이동하지 않고 거절 안내, 고스트 유지 |
| 5 | 고스트 칸 재클릭 | 이동만, 결과 뒤 실제 자리 공격 모드 자동 진입 |
| 6 | 출발 칸 클릭 / 우클릭 / G | 고스트·공격 범위·경로가 모두 지워지고 이동 모드(이동 범위 다시 보임) |
| 7 | 다른 빈 칸 클릭 | 새 고스트로 바뀌고 다시 고스트 공격 모드 |
| 8 | 방향 조준(샷건)·전체 조준·여러 칸 대상(보스)·쓸기(죽음의 손) | 고스트 칸 기준 방향·쓸기 쪽이 맞는지 |
| 9 | 벽 있는 맵 | 예외 없이 동작(Core 시험으로는 확인) |
| 10 | 무장 해제·기본 공격 없음 유닛 | 고스트에서 공격 불가 안내 한 번, 이동만 확정은 됨 |
| 11 | 튜토리얼 1-1 step 18·22 | 18 = 지금처럼 클릭 이동, 22 = 고스트 공격으로 공격 목표 달성 |
| 12 | 숨은 지뢰 등으로 정지 칸이 달라짐 | 공격 안 하고 안내 + 실제 자리 공격 모드 |
| 13 | 원거리(곡사·직선) 유닛 | 궤적 출발이 고스트 칸 |

## 5. 세부 조정 후보 (View 판단)

- **다른 아군 클릭**: 지금은 공격 모드처럼 "공격 거절" 안내다(고스트 공격 동안 정보창 선택이 막힘). 설계 §2의 "고스트 버리고 그 아군 선택"으로 바꿀지.
- **빈 칸 호버**: 공격 호버 색(중립)이 빈 칸에도 칠해진다. 이동 목적지 호버로 보이게 할지.
- **공격 불가 안내 빈도**: 공격할 수 없는 유닛은 고스트가 설 때마다 안내가 뜬다. 줄일지(예: 같은 이유는 한 턴 한 번).
- **고스트 확정·이어 칠 공격 사이 소리·연출**: 지금은 이동 결과 뒤 바로 공격 명령. 간격이 어색하면 연출 쪽 조정.
- **이동 범위 + 공격 범위 겹침 색**: 겹친 강조 규칙 그대로. 가독성 확인.
- **이동 되돌리기(R)** 를 고스트 상태에서 누를 때의 동작(지금은 기존 되돌리기 규칙 그대로, 고스트와 따로 놂).
- **보스 대기 반응(포효 예약)**: 이동 미리보기는 반응을 건너뛰므로(G13), 이동으로 보스가 맞아 포효가 예약되는 드문 경우 고스트 예상과 실제가 다를 수 있다(실제 정지 칸이 달라지면 #12 길로 빠짐).

## 6. 커밋 묶음

Core 새 파일 1(+ `.meta`)·View 새 파일 2(+ `.meta`)·시험 새 파일 2(+ `.meta`)와 바꾼 파일을 한 커밋 권장(View가 새 미리보기 종류·결과 계약을 씀). 작업 트리의 FMOD 캐시·글꼴 변경은 이 작업이 아님.
