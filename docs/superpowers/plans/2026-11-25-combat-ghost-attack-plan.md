# 전투 Task 계획 — 고스트 자리에서 바로 공격

2026-11-25 · 코드 착수 전 · [설계](../specs/2026-11-25-combat-ghost-attack-design.md) GA1~GA6 · 결정 Q-GA1~Q-GA6 모두 권장(사용자 "권장안대로 계획")

결정 요약: 확정은 두 명령 차례(이동 → 결과 소비 직후 같은 조준 공격), 고스트 칸 재클릭 = 이동만 확정 + 실제 자리 공격 모드 자동 진입, 취소 = 출발 칸 원본 클릭·우클릭, 드래그는 그대로, 범위 밖 대상 클릭 = 거절 안내만·고스트 유지, Core 미리보기 변경은 이 작업에서 직접 구현. 새 시험은 쓰지 않는다(View 작업 규칙). MSBuild를 돌리지 않는다(전투 View 규칙) — 컴파일·재생 확인은 사용자.

## 0. 계획에서 정한 것 (사용자 확인 대상)

설계와 다르거나 설계가 정하지 않은 것:

| 번호 | 정한 것 | 이유 |
|---|---|---|
| **TP-1 (설계와 다름)** | 첫 클릭은 지금처럼 `Move` 미리보기. 견적이 **표시·승인된 뒤** 공격 입력이 고스트 출처로 들어가 `MoveAttackRange`를 묻는다(두 번 왕복). 설계 GA4의 "첫 요청부터 `MoveAttackRange`"는 쓰지 않는다. | 이동 견적은 이동 입력(`CombatClickMove`)이, 공격 범위는 공격 입력(`AttackTargetingInteraction`)이 각자 소유한 채로 둘 수 있다. 튜토리얼 이동 연습 단계(`MoveOnly`, 1-1 step 18)는 `AttackRange` 계열을 막으므로 넘겨주기만 안 하면 지금 동작 그대로다. 추가 지연은 Core 미리보기 한 번(보통 다음 프레임). |
| **TP-2** | 고스트 상태의 클릭 차례: ① 출발 칸(원본) = 취소 ② 고스트 칸 = 이동만 확정 ③ **유닛·구조물이 있는 칸** = 공격(조준 가능하면 이동+공격, 아니면 거절 안내) ④ **빈 칸**은 공격하지 않음 — 이동 범위 안이면 새 고스트, 밖이면 지금 클릭 이동처럼 후보 정리. | 방향 조준(샷건 등)은 아무 칸이나 방향 조준이 되고(`AimFor` → `NearestDirectionAim`), 칸 조준 유닛은 빈 칸도 조준이 된다. 빈 칸까지 공격으로 받으면 "다른 목적지 고르기"가 불가능하다. 대가: 고스트 상태에서 빈 칸을 향한 방향·칸 공격은 못 한다(이동만 확정 뒤 일반 공격 모드에서는 지금처럼 됨). |
| TP-3 | 이동 승인은 슬롯 소유 대신 "승인 때의 전투 ID·`QueryRevision`·결과 순번·행위자·경로"와 지금 사실이 같으면 유지(`CombatMovementQuote`). 실제 검증은 Core가 명령의 `MovementContext`로. | 고스트 상태에서 슬롯이 `MoveAttackRange`·`MoveAttack`으로 바뀌어도 이동 확정 자격이 남아야 한다. |
| TP-4 | 공격 입력의 "행위자 자리 출처" 값 `CombatAttackOrigin`(확정 자리 / 고스트: 경로·예상 정지 칸). 고스트 출처에서 앵커를 읽던 세 곳(방향 조준·쓸기 쪽·궤적 출발점)은 예상 정지 칸을 쓴다. | 앵커를 읽는 자리가 셋이라 출처 값 하나로 모은다(SSOT). |
| TP-5 | 고스트 공격 진입은 다른 입력 소유자를 정리하는 전경 전환(`BeginForeground`)에서 **이동 클릭 후보를 남긴다.** | 경로·고스트 표시는 이동 입력이 계속 소유한다. |
| TP-6 | 이어 칠 공격 조건이 깨졌을 때 안내 문구는 공용 행동 안내 한 줄 "이동 중 상황이 바뀌어 공격하지 않았습니다." — 거절 계약에 갈래 하나. | 설계 GA3. |
| TP-7 | Core 새 미리보기의 첫 동작 준비(리허설) 추가는 하지 않는다. 재생 확인에서 첫 호버가 끊기면 그때 넣는다. | 측정 전 추가하지 않음. |
| TP-8 | 튜토리얼 문구(1-1 step 16 "드래그하세요", 19 "공격 버튼으로 공격 모드를 켜세요")는 지금 흐름으로도 맞아 고치지 않는다. `AttackPractice`(step 22) 허용표에 새 미리보기 두 종류를 더한다. | 버튼 흐름은 그대로 남는다. |

## 1. Phase

### GA-a Core·Buffer 미리보기 두 종류 (화면 변화 없음)

| Task | 파일 | 내용 |
|---|---|---|
| a.1 | `BufferSystems/CombatView/CombatViewPreviewKind.cs` | `MoveAttackRange = 16`, `MoveAttack = 17` (끝에 더함) |
| a.2 | `BufferSystems/CombatView/CombatViewPreview.cs`(요청 값 `CombatViewPreviewData`) | 생성 함수 `MoveAttackRange(actor, path)`·`MoveAttack(actor, path, aim, side)` — 기존 칸(경로·조준·쓸기 쪽) 재사용 |
| a.3 | `CoreCaculator/Application/Combat/CombatMovementCalculator.cs` | `Preview` 본문을 내부 입구 `PreviewProjected(input, rules, out CombatCommandInput projected)`로, 옛 `Preview`는 그것을 부름(동작 같음). 실패면 `projected = null` |
| a.4 | `CoreCaculator/Contracts/Combat/CombatPreviewResult.cs` | `ForMoveAttackRange(number, move, context, range)`·`ForMoveAttack(number, move, context, attack)` |
| a.5 | `CoreSystem/CombatSystem/CombatPreviewService.cs` | 종류 → 명령 종류 `Move`(조립), 계산: 이동 미리보기 + 문맥 → 성공이면 `projected.WithIntent(Attack, aim, …)`로 `GetAttackRange`/공격 `Preview` |
| a.6 | `BufferSystems/Core/BattleTransactions.cs` `PublishPreview` | 새 종류의 응답 모양 검사(이동 + 문맥 필수, 이동 성공이면 범위/공격 필수) |
| a.7 | Core 전달 문서 §5 | 기록(사용자 지시 Core 변경) + 제목 갱신 |

확인: 기존 `Move`·`AttackRange`·`Attack` 미리보기 동작 같음(코드 대조), 화면 변화 없음.

### GA-b View 고스트 공격 상태 (범위·호버·취소)

| Task | 파일 | 내용 |
|---|---|---|
| b.1 | `Input/CombatInputPolicy.cs` | `StageOf` 두 줄(Combat), `AllowsTutorialPreview`의 `AttackPractice`에 두 종류(TP-8) |
| b.2 | `Input/MovePath/CombatMovementQuote.cs` | 승인 보관 TP-3: `IsApproved`가 승인 사실과 지금 사실 대조, 응답 문맥 대조 함수 공유 |
| b.3 | `Input/Interaction/CombatAttackOrigin.cs`(새) | 출처 값(TP-4) |
| b.4 | `AttackTargetingInteraction.cs` | `EnterGhost(facts, actor, origin)`: 범위 요청 `MoveAttackRange`, 호버 `MoveAttack`, 앵커 읽던 세 곳을 출처로, 응답의 이동 부분이 실패면 고스트 종료 |
| b.5 | `CombatClickMove.cs`·`CombatPathInput.cs` | 견적 표시·승인 순간 고스트 공격 진입 요청(좁은 콜백, 공격 입력을 직접 알지 않음), 후보 교체·취소 때 고스트 공격 종료 |
| b.6 | `Interaction/CombatInteraction.cs` | 넘겨주기 연결, 전경 전환이 클릭 후보를 남김(TP-5), 클릭 차례 TP-2 분배 |
| b.7 | 궤적 `Display/Feedback/CombatAttackTrajectory.cs` | 출발점을 출처에서(고스트면 예상 정지 칸 표면) |
| b.8 | 이동 범위 층 | 고스트 공격 동안 남김(겹친 강조 규칙 그대로) |

확인(Ub): 첫 클릭 → 경로·고스트 → 고스트 자리 공격 범위·대상 표시 / 호버 예상 체력·넉백·궤적이 고스트에서 출발 / 출발 칸 클릭·우클릭·다른 아군·G로 정리, 명령 0건 / 빈 칸 클릭으로 고스트 교체 / 튜토리얼 step 18에서는 고스트 공격 없음.

### GA-c 확정·이어 칠 공격·이동만 확정

| Task | 파일 | 내용 |
|---|---|---|
| c.1 | 이동 입력 좁은 계약 `ICombatGhostMove`(새, `Input/MovePath/`) | `TrySubmitMove(out int number)` — 승인된 이동 제출, 클릭 후보 정리 |
| c.2 | `AttackTargetingInteraction.SubmitTarget` | 고스트 출처면 이동 제출 → `(전투·행위자·예상 정지 칸·조준·쓸기 쪽·이동 명령 번호)` 기억 |
| c.3 | 같은 파일 `CommandResolved`·`AfterResult` | 이동 결과면 GA3 조건 대조 → 같은 조준 `Attack` 제출, 어긋나면 실제 자리 공격 모드 + TP-6 안내. 포기·종료·씬 해제면 버림 |
| c.4 | `CombatClickMove` confirm 갈래·`CombatInteraction` | 이동만 확정 → 이동 결과 뒤 `CanEnter`면 실제 자리 공격 모드 자동 진입(튜토리얼 제한이면 들어가지 않음) |
| c.5 | 거절 계약 | TP-6 갈래·문구 |

확인(Uc): 범위 안 적 클릭 → 걷고 바로 공격, 공격 뒤 공격 모드 자동 해제 / 숨은 효과로 정지 칸이 달라지면 공격 안 함 + 안내 / 고스트 칸 재클릭 → 이동 뒤 공격 모드 / 공격 비용 부족·무장 해제면 범위 비고 이동만 확정 가능 / 이동 Undo(R) 기존대로 / 튜토리얼 step 22 공격 목표 달성.

### GA-d 문서·검토

- 클릭 최단 이동 설계 §4·행동 버튼 설계 A2에 "대신함" 표시, 폴더 배치 안내에 새 파일 둘·규칙 한 줄.
- 공유: 호진님(튜토리얼 허용표·문구 확인), 현강님(행동 안내 문구 한 줄 — 행동 안내가 현강님 줄이면). 미전달.
- 묶음 끝 검토 한 번(새 에이전트, 7기준).
- 설계 §7 구현 메모, CLAUDE.md 현재 상태.

## 2. 순서·멈춤

GA-a → (보고) → GA-b → (보고, Ub) → GA-c → (보고, Uc) → GA-d. Phase마다 멈추고 보고한다.

## 3. 커밋 묶음(사용자)

- GA-a: Buffer 종류·요청 값·Core 셋·`BattleTransactions`는 한 커밋(종류만 있고 게시 검사가 없으면 미리보기 응답이 버려짐).
- GA-b·GA-c: 새 `.cs` 둘(+ `.meta`)과 바꾼 입력 파일 한 커밋 권장.

## 4. 실행 기록

### 4.1 GA-a Core·Buffer 미리보기 코드 완료 (2026-11-25, 사용자 "일단 core적인 요소만 추가", 컴파일 미확인, 새 시험 없음, 시험 변경 없음, 화면 변화 없음)

| Task | 바꾼 것 |
|---|---|
| a.1 | `CombatViewPreviewKind.MoveAttackRange = 16`·`MoveAttack = 17` |
| a.2 | `CombatViewPreviewData.MoveAttackRange(attacker, path)`·`MoveAttack(attacker, path, aim, sweepSide)` (경로·조준 필수 검사) |
| a.3 | `CombatMovementCalculator.PreviewProjected(input, rules, out projected)`(internal), 옛 `Preview`는 이것을 부름 — 본문 같음 |
| a.4 | `CombatPreviewResult.ForMoveAttackRange`·`ForMoveAttack`, 생성자 "내용 하나" 규칙에 이동 + 범위/공격 묶음만 예외, 읽기 `IsAfterMoveAttack` |
| a.5 | **계획과 다른 점:** 계산을 서비스 안이 아니라 Core Application 새 공개 함수 `Application/Combat/CombatMoveAttackPreview.cs`(+ `.meta`) `Range`·`Attack`에 둠 — `ProjectL.Core.Application`의 internal(`PreviewProjected`)은 시스템 어셈블리에서 보이지 않아서. 서비스는 명령 종류 대응(→ `Move` 조립)·`switch` 두 줄만. 이동 부분은 조준·쓸기 쪽을 지운 이동 의도로 계산하고, 승인 문맥은 일반 이동 견적과 같은 `MovementContextCalculator.Capture` |
| a.6 | `BattleTransactions.PublishPreview` — 새 종류 요청이면 이동 견적·문맥(같은 개체·전투) 필수, 이동 성공 ⇔ 범위(또는 공격) 있음, 반대 칸 없음. 다른 종류 요청에 묶음 응답이 오면 예외 |
| a.7 | Core 전달 문서 §5.117·제목 |

**컴파일 확인(2026-11-25, 사용자 "컴파일도 너가 확인해줘"):** Unity 6000.0.73f1 배치 모드(에디터 꺼진 상태) — `Tundra build success`, `ProjectL.Core.Contracts`·`ProjectL.Core.Application`·`ProjectL.Systems`·`ProjectL.Tests.Core` 다시 컴파일, 오류 0, 바꾼 파일 경고 0. EditMode 시험·재생은 돌리지 않음.

**View는 인계로 넘김(2026-11-25 사용자 "view는 인계 문서로 넘겨주고 일단 core 기능만 완성"):** GA-b~GA-d는 [Core → View 인계](../handoffs/2026-11-25-combat-ghost-attack-core-view-handoff.md)에 계약·코드 자리·할 일을 정리해 넘긴다(미전달). 이 계획의 Task 표·TP는 인계받는 쪽의 원본으로 그대로 둔다.

**b.1만 먼저 넣음(2026-11-25 사용자 "빠르게 쳐낼 수 있는 view 작업, core쪽에서 최대한"):** `CombatInputPolicy.StageOf` 두 종류 = Combat, `AllowsTutorialPreview`의 `AttackPractice`에 두 종류(`MoveOnly`는 그대로). 배치 모드 다시 컴파일 성공. 나머지 GA-b(b.2~b.8)·GA-c는 클릭 동작·승인 수명을 바꾸는 일이라 인계로 넘김.

하지 않은 것: (위 b.1 외) View 입력 소유자·표시 변경. 지금 View는 새 종류를 묻지 않아 이 변경으로 화면·동작이 바뀌지 않는다. 새 `.cs` 하나(+ `.meta`)와 바꾼 Core·Buffer 파일은 한 커밋.

### 4.2 Core 리뷰·시험·최적화 (2026-11-25~26, 사용자 "변경된 core 코드 독자적으로 리뷰, 오류·병목, 테스트 허락")

- 독립 리뷰(새 에이전트 하나, 코드만 줌) + 시험이 찾은 결함 둘을 고침: **이동 실패 시 승인 문맥 null로 응답 생성이 예외**(시험이 먼저 잡음 — 막힌 칸·이미 이동한 유닛에서 전투가 멈췄을 것) → 성공한 이동만 문맥 필수, Buffer 검사도 같게. **벽 있는 맵에서 공격 계산 예외**(공개 투영이 벽을 한쪽 공개로 바꿔 `WallGeometryBuilder`가 거절 — 수정을 되돌린 재현 실행으로 확인) → 이 미리보기만 `preservePublic: true`(적 AI 후속 추정과 같은 규칙). 공격 기준 칸 = Core 투영 행위자 자리(위치 이동 대비). Buffer 검사에 공격자 ID 대조(경로 대조는 정규화 차이로 예외가 날 수 있어 넣지 않음).
- 최적화: 미리보기 서비스에 이동 투영 캐시 한 칸(전투·조회 판·진영 턴·행위자·경로). 측정(작은 시험 맵, 300회 평균): 이동 뒤 공격 1.39 → 0.55ms(일반 공격 0.57ms와 같음), 이동 뒤 범위 0.87 → 0.22ms.
- 새 시험(사용자 허락): `Assets/Tests/EditMode/CombatMoveAttackPreviewTests.cs`(8)·`CoreIntegration/MoveAttackPreviewPublicationTests.cs`(3 + 측정 1, `Explicit`). 관련 기존 시험 포함 186/186. 기존 실패 1건(`EnemyActionAssessmentTests.FrozenRoutePreviewAndExecutionRemainEquivalent`)은 무관 — 호진님 `e13632bcc`의 `SoulSettlement`가 11-12 고정 기준과 달라짐.
- 리뷰 지적 중 받아들임(문서만): 이동 미리보기가 대기 반응(포효 예약 등)을 건너뜀(G13) — 실제 정지 칸이 달라지면 이어 칠 공격 조건(GA3)에서 빠짐.

### 4.3 View GA-b·GA-c 구현 (2026-11-26, 사용자 "view가 해야하는 작업도 진행, 검증과 자잘한 확인은 view 인계로", 배치 모드 컴파일 성공, View 시험 어셈블리 45/45, Play 재생 미확인)

- 새 파일 `Input/MovePath/CombatGhostCandidate.cs`·`ICombatGhostMove.cs`(+ `.meta`). **계획과 다른 점:** TP-4의 `CombatAttackOrigin`은 만들지 않고 `CombatGhostCandidate`를 출처 값으로 씀. 고스트 클릭 차례는 공격 입력 안(`ReleaseInGhost`) — 공격 모드 동안 누름이 이동 입력을 거치지 않아서(`CanInspectOnPress`). 연결은 Factory가 아니라 `CombatInteraction` 생성자 한 곳(Factory 무변경). 이어 칠 공격은 결과 후처리가 아니라 매 Tick(`TickFollowUp`) — 결과가 다 그려져야 `CanSubmit`이 참이라서.
- 찾은 충돌 둘을 고침: 이동 승인이 슬롯 소유에 묶여 고스트 공격이 슬롯을 쓰면 후보가 스스로 취소됨 → 승인 유지 = 조회 판 번호(TP-3). 클릭 후보 사실이 포인터 대상 = 이동을 요구해 공격 모드에서 취소됨 → `HoldClickForAttack`.
- 검증·세부 조정은 [View 검증 인계](../handoffs/2026-11-25-combat-ghost-attack-core-view-handoff.md) §4·§5(미전달).

