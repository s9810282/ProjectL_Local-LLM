# UI → Core 직접 호출 정리 설계 (2026-11-21, 초안)

작성: 천명(Core) 세션. 코드 기준 `c2cc1e36e`(develop 병합 뒤). **결정 대기: Q-1~Q-4.**

## 0. 배경과 이미 끝난 것

원칙: View·UI는 Core 상태를 Buffer로 읽고, 쓰기는 요청 Buffer → LifeCycle Job → Core로만 한다.
조사(이 세션)에서 이 원칙을 벗어난 경로를 찾았고, 원인이 하나이고 고칠 곳이 적은 것은 먼저 고쳤다.

| 경로 | 원인 | 처리 |
|---|---|---|
| 전투 카드 정보·비전투 유닛 상세·전투 표시 → `IRunDeckService.Read()` | Core 보유 능력치 Buffer가 전투 중 `BattleActive`로 막아서 우회 | **고침** `b027fdf88`: 막기 걷음, 세 곳 Buffer 경로로 |
| 로비 → `RunStart.ReadMainOptions` | 로비엔 Run이 없어 Buffer에 담을 상태가 없음(정의 조회) | 정의 조회로 둠. 로비 연결 때 로드아웃·유닛 `Validate()`를 걷었다가 **되돌림**(2026-11-21): 천명님 `RunStartMainSelectionTests.ReadMainOptions_MalformedDefinitionThrows`가 이 이중 방어를 의도로 확인하고, 걷어서 얻는 이득이 거의 없음 |

남은 셋은 Buffer 계약·실행 경로·다른 작업자 코드가 함께 바뀌어 아래에서 정한다.

## 1. 노드 진입 가능 여부 (StageSelect 호버 외곽선)

**지금:** `StageNodeAvailabilityReader`(호진, 11-05 사용자 승인 예외)가 호버 Tick에서 보이는 노드마다
`IChapterProgressionCoordinator.PrepareStageEntry`를 부르고 결과를 노드별로 캐시한다(키 = 현재 노드·성장 대기·Run 결과·노드 클리어).
- 문제: 매 프레임 Core 판정 진입점(+ DB 검사 `ValidateEntry`·`StageData.Validate`)이 View에서 돈다. 데이터·바인딩 오류가 진입이 아니라 호버 때 Core 예외로 터진다.
- 판정이 보는 사실: Run 결과, 성장 상태(`ReadTraitGrowthProgress`), 맵 클리어, 챕터 노드 진행, 현재 선택, 스테이지 정의(DB).
- 걸림돌: Stage·Map·Current 진행 Buffer에 **버전 값이 없다** → "언제 다시 게시하나"를 정해야 한다.

**안**
- **A(권장) 요청 기반 게시:** 보유 능력치 Buffer와 같은 꼴. 새 Buffer 저장소(진입 가능 노드 집합 + 원본 지문) + 요청 Sink, Core Tick 게시자가 요청이 있고 지문이 바뀌었으면 챕터 노드 전부에 `PrepareStageEntry`를 돌려 게시. 지문 = RunId·Run 결과·현재 맵·현재 노드·맵 클리어·노드 클리어 비트·로스터 버전·성장 제안 참조·처리/확인 번호(성장 쪽 `SameSource`와 같은 사실). View는 게시값만 읽고, 게시 대기면 외곽선을 비운다.
  - 클릭 승인은 지금처럼 진입 경로가 다시 판정한다(외곽선은 표시 전용 — 게시가 한 프레임 늦어도 안전).
- B 진행 Buffer에 버전 추가: Stage/Map/Current 진행 Buffer 쓰기마다 버전 +1, 지문을 버전 셋으로. 깔끔하지만 Buffer 쓰기 지점 전부를 고친다.
- C 그대로 두되 조회 포트로: 정상 상태에서 예외 대신 거절만 돌리게 Core만 다듬음. 매 프레임 직접 호출은 남는다.

**Q-1:** A / B / C (권장 A). 고칠 곳(A): Buffer 새 파일 하나·`BufferSystemGroup`·Factory/키 연결 줄(민형님 공유), Core 게시자 하나, View `StageNodeAvailabilityReader`·`StageMapViewSystem` 생성 줄(호진님 공유).

### 1.1 Phase 3 실행 기록 (2026-11-21, 사용자 "§1 진행", A안)

- **Buffer** 새 `BufferSystems/Stage/StageEntryAvailabilityBuffer.cs`: 읽기 `IStageEntryAvailabilityReadSink.TryGetAvailable(map, out nodeIds)`(게시값이 지금 원본과 같을 때만 true), 요청 `IStageEntryAvailabilityRequestSink.RequestRefresh(map)`(마지막 맵 하나), 저장 `IStageEntryAvailabilityStore`(요청 맵·현재 여부·원본 잡기·게시). 원본 지문 `StageEntryAvailabilitySource` = Run·결과, 전투·필드 캐릭터 수·로스터 버전·걸린 성장 제안·처리/확인 번호(성장 진행 읽기와 같은 사실), 현재 맵·선택 노드, 맵 클리어, 노드별 ID·스테이지 키·클리어. 비교는 새 배열 없이(단 `GetStages`가 매번 읽기 전용 감싸개 하나를 만듦).
- **연결**: 키 셋(`StageProgressBufferKey.EntryAvailability*`), `IBufferQuery`/`BufferSystemGroup` 속성 셋과 원본 연결 `BindSources`, `BufferSystemFactory` 한 줄(민형님 공유).
- **Core** 새 `InGameSystem/CoreSystem/StageEntryAvailabilityPublisher.cs`(Tick): 요청이 있고 게시값이 낡았을 때만 그 맵의 시작 노드 외 모든 노드에 `PrepareStageEntry`를 부르고 게시. 계산 중 원본이 바뀌면 Buffer가 거절하고 다음 Tick에 다시. `InGameCoreSystemFactory` 한 줄.
- **View**(호진님 줄): `StageNodeAvailabilityReader`가 Core 진입 준비 대신 게시값만 읽고 대기면 요청(성장 Stage 사실·노드 캐시 걷음, 생성 인자 셋), `StageNodeHoverFeedback.SetDisplayedChapter`의 캐시 비우기 걷음, `StageMapViewSystem` 생성 줄.
- 바뀌는 동작: 맵을 처음 보거나 진행이 바뀐 직후 한 프레임은 외곽선이 비었다가 Core Tick 게시 뒤 나온다. 판정 데이터 오류는 호버가 아니라 Core Tick(StageSelect에서 요청이 있을 때)에서 드러난다.

## 2. 덱 확정 (StageSelect 덱 편집 팝업)

**지금:** `DeckEditPopupController`(현강)가 `IRunDeckService.Read/Evaluate/Confirm`을 직접 부른다. `Confirm`은 그 자리에서 `RunDeckWriteSink.TryPublish`까지 간다 — **운영 경로에서 UI가 Core/Buffer 상태를 직접 바꾸는 유일한 곳.**
- 원인: Run 덱 설계 §7.1(천명, 10-19)이 동기 호출로 정함. 드래그마다 바로 판정이 필요하고, 확정은 가능 시점 재확인과 게시가 끊기지 않아야 해서.
- 그런데 Job도 같은 Unity 실행 문맥에서 동기로 돌므로 "재확인 → 게시"가 끊기지 않는 성질은 Job 경로에서도 지켜진다.

**안**
- **A(권장) 확정만 요청 → Stage Job:** `Evaluate`(드래그마다)·팝업 열 때 `Read`는 동기 조회로 둔다(쓰기 아님). `Confirm`은 회복·성장과 같은 요청 수명으로: 팝업이 덱 확정 요청을 제출 → `StagePlan`에 덱 확정 단계(`StageStepKind`)·Job(`IRunDeckService.Confirm` 호출)·처리 확인 → 결과를 Buffer에 → 팝업이 다음 프레임에 결과를 읽어 닫기·실패 안내.
  - 바뀌는 동작: 확정 버튼 → 결과 표시가 한 프레임 늦다. 팝업은 대기 중 입력을 막는다(회복 팝업과 같음).
- B 그대로(문서화된 예외): §7.1 결정 유지. 이름·문서만 "동기 명령 포트"로 명시.

**Q-2:** A / B (권장 A). 고칠 곳(A): Buffer 요청·결과(새 파일), `StagePlan`·새 Job(LifeCycle — 담당 확인 필요), `DeckEditPopupController`(현강님 공유), Run 덱 설계 §7.1 "대신함" 표시.

### 2.1 Phase 4 착수 전 발견 (2026-11-21, 코드 변경 없음) — Q-2 다시 결정 필요

- **A안이 그대로는 성립하지 않는다.** 덱 편집 가능 시점의 권위 `StageDeckEditWindow.ReadReason`은 **Job Runner가 비었을 때만** 편집을 허락한다(`!IsRunnerIdle → JobPending`, 그 밖에 미등록 요청·열린 상호작용). 확정을 Job으로 옮기면 그 Job이 도는 동안 Runner가 비지 않아 Core `Confirm`이 늘 `WrongPhase`를 돌려준다. Run 덱 설계 §7.1이 동기 호출을 고른 실제 이유가 이것이다("노드 상호작용 사이의 빈 틈"에서만 편집).
- 출전(`Depart`)도 지금은 같은 호출 안에서 "확정 → 전투 진입 명령 제출"을 잇는다. Job으로 가면 확정 결과를 기다렸다가 진입하도록 팝업 흐름이 바뀐다.
- **다시 고를 안**
  - **B′(권장) 동기 확정을 명시된 예외로 둔다:** 편집 가능 시점 정의(Runner 빈 틈)를 지키는 유일한 꼴. 대신 예외임을 코드에 드러낸다 — 팝업이 `IRunDeckService` 전체가 아니라 좁은 명령 포트(확정 하나)와 조회 포트(Read·Evaluate)로 나눠 받게 하고, Run 덱 설계 §7.1을 "UI 직접 쓰기의 유일한 승인 예외"로 표시. 동작 변화 없음.
  - **A′ Job 경로 + 편집 창 예외:** `StageDeckEditWindow`가 "도는 Job이 덱 확정 Job 하나뿐"이면 Runner 바쁨을 무시하도록 사실을 하나 더 받는다. Stage 흐름(호진님)·편집 창·팝업 흐름·출전 순서가 모두 바뀌고, 편집 창이 특정 Job을 알게 되는 결합이 생긴다.

### 2.2 Phase 4 실행 기록 (2026-11-21, 사용자 "동기 유지(B′)", 동작 변화 없음)

- Core `RunDeckService.cs`: `IRunDeckService`를 조회 포트 `IRunDeckQuery`(Read·Evaluate)와 확정 포트 `IRunDeckCommand`(Confirm)로 나누고 `IRunDeckService : IRunDeckQuery, IRunDeckCommand`로 둠(서비스 등록·`CoreGroup.Deck`·다른 소비자 무변경). `IRunDeckCommand` 문서에 "View 직접 쓰기의 유일한 승인 예외, 새 UI 쓰기 경로를 이 꼴로 더하지 않음"과 그 이유(편집 가능 시점 = Runner 빈 틈)를 적음.
- View(현강님 줄): `DeckEditPopupController`가 조회 포트와 확정 포트를 따로 받음(확정은 `ConfirmDraft`만), `DeckEditPopupViewFactory`가 같은 서비스를 두 포트로 넘김.
- Run 덱 설계 문서(`2026-10-19-run-deck-main-category-design.md`)는 작업 트리에 없어(git 기록에만 있음) 표시를 코드 문서와 이 절에 둠.
- 이로써 운영 경로에서 UI가 Core를 직접 부르는 곳: 덱 조회·평가(동기 조회 포트), 덱 확정(승인 예외), 로비 메인 후보(정의 조회). 진입 가능 노드·보유 능력치·회복 상태(이름 정정)는 정리됨.

## 3. 회복 상태 (회복 팝업)

**지금:** 인터페이스 `IRecoveryStateReadSink`가 **Buffer 네임스페이스에 선언**돼 있는데, 구현은 Core `RecoveryStateQueryService` 하나뿐이고 `CoreGroup.RecoveryState`로 나간다. 팝업이 열린 동안 매 Tick 투영(`Capture`→`Project`)을 계산한다.
- `Capture`의 예외 넷은 진입 문맥 불일치 같은 **진짜 계약 위반**이라 막는 것 자체는 맞다(과한 막기 아님).
- 문제는 이름이 Buffer 읽기처럼 보여 "Buffer만 읽는다"는 규칙 점검에서 빠지는 것.

**안**
- **A(권장) 이름을 사실대로:** `IRecoveryStateQuery`(Core 네임스페이스)로 옮기고 동작은 그대로. View 호출 줄은 형식 이름만 바뀐다.
- B Buffer 게시: 보유 능력치 꼴로 Core Tick이 `Capture` 사실이 바뀔 때만 투영해 게시. 팝업은 게시값만 읽음. 계산 위치만 옮기고 이득은 작다.

**Q-3:** A / B (권장 A). 고칠 곳(A): 인터페이스 파일 이동(`.meta` GUID 유지), `InGameCoreSystemGroup`(서비스 키·그룹 노출 — 민형님 공유), View 다섯 파일 형식 이름(호진님 공유).

### 3.1 Phase 2 실행 기록 (2026-11-21, 사용자 "§3 진행", 컴파일 미확인)

- 인터페이스를 `BufferSystems/Recovery/IRecoveryStateReadSink.cs` → `InGameSystem/CoreSystem/RecoverySystem/IRecoveryStateQuery.cs`로 `git mv`(`.meta` GUID 그대로, MonoBehaviour·SO 아님이라 `MovedFrom` 불필요), 네임스페이스 `…CoreSystem.RecoverySystem`, 이름 `IRecoveryStateQuery`. 동작·서명 그대로.
- 바꾼 곳: Core `RecoveryStateQueryService`·`InGameCoreSystemGroup`(그룹 노출 형식), 서비스 키 `InGameCoreSystemServiceKey.RecoveryState`(형식 인자 — 민형님 공유), View 다섯(`RecoveryPopupController`·`RecoveryPopupViewFactory`·`StageMapViewNoncombatRestore`·`StageMapViewPopupServices`·`StageMapViewServices` — 형식 이름과 using만, 호진님 공유).
- 쓰지 않게 된 `using …BufferSystems.Recovery;`를 위 일곱 파일에서 걷음(그 네임스페이스는 `RecoveryView` 폴더 형식도 담지만 일곱 파일 모두 쓰지 않음을 확인).
- 시험 참조 없음. 옛 이름은 과거 인계 문서 넷에만 남음(고치지 않음).

## 4. Core 안에서 끝나는 과한 막기 (다른 작업자 코드 없음)

조사에서 나온 것 중 Core만 고치면 되는 것. 정상 흐름에서 생길 수 있는 상태를 예외(→ F1) 대신 거절·상태로.

| # | 위치 | 지금 | 안 |
|---|---|---|---|
| 4-1 | `RunDeckService.TryCapture` "설치된 덱은 적법한 정규 순서여야" | 예외(에디터 DB 실시간 반영으로 병과가 바뀌면 닿음) | Read만 새 상태(`DeckReadStatus.InvalidDefinition`) + 경고 한 번, Evaluate·Confirm은 그대로 |
| 4-2 | `CharacterRosterService.ReadTraitGrowthProgressCore` "동결 제안 대상 단계가 변경" | 예외 → StageSelect F1 | `TraitGrowthProgressStatus` 새 값(`StaleOffer`) → 선택 처리에서 거절 |
| 4-3 | `RecoveryStageService` 낡은 상태를 예외로 알리고 받는 쪽이 잡아 재시도 | 예외를 흐름 제어로 | 이미 있는 `RecoveryFailureReason.StaleEntry`·`WrongPhase` 반환 |
| 4-4 | `BattleEntryService.ValidateCombatTarget` 비전투 대상 | 예외(운영은 미리 갈라서 데이터 불일치 때만) | `Reject(UnsupportedStageType)`(상점 경로와 같은 꼴) |

**Q-4:** 4-1~4-4 중 할 것(권장 모두, 순서 4-2 → 4-1 → 4-3 → 4-4). Core 시험 기대값 변경 포함.

### 4.1 Phase 1 실행 기록 (2026-11-21, 사용자 "권장안대로", 컴파일 미확인)

코드를 끝까지 읽은 뒤 4-1~4-3은 **과한 막기가 아니라 맞는 불변식 검사**로 판단해 구현하지 않았다(사용자 확인 대기).

- **4-4 고침:** `BattleEntryService.ValidateCombatTarget`이 비전투 대상이면 `Reject(UnsupportedStageType)`를 돌려준다. 정의 없음·키/맵 불일치는 데이터 오류라 예외 그대로. `GameBootstrap` 주석 두 곳(용근 줄)을 사실에 맞춤. 시험 영향 없음(예외를 기대하는 시험 셋은 "이미 준비된 전투" 예외).
- **4-2 고침(사용자 "4-2는 제대로 고쳐"):** 상태만 돌려주면 낡은 제안이 Buffer에 남아 성장이 멈추므로, 버리고 새로 만드는 길을 넣었다.
  - Buffer: 거래 `ITraitGrowthTransaction.DiscardOffer(run, revision, expectedOffer)`(원본·안전 시점만 확인)와 저장소 `ITraitGrowthStateStore.DiscardOffer()`.
  - Core `CharacterRosterService`: 낡음 판정 `IsOfferCurrent`(대상 보유 기록 없음 또는 다음 단계·종류가 제안과 다름) 하나. 진행 읽기는 낡은 제안이면 예외 대신 `ChoiceRequired` + 제안 없음(= Stage 흐름 `NeedsOffer` → 준비 Job)을 돌려주고 Buffer는 바꾸지 않는다. `PrepareNextTraitGrowthOffer`가 같은 판정으로 다시 확인한 뒤 버리고, 다음 성장이 있으면 새 제안을 게시한다.
  - 낡은 제안으로 들어온 선택은 지금처럼 `NotUnlocked`로 거절된다(팝업은 `StaleOffer`와 같은 "선택이 바뀜" 안내). 결과 확인 뒤 Stage 흐름이 다시 읽어 준비가 교체한다.
  - 시험: 천명님 `TraitGrowthStageGateTests.FrozenTargetUnsupportedCategoryChange_ReportsDiagnostic`(낡음 = 진단 예외)를 `FrozenTargetCategoryChange_DiscardsStaleOfferOnNextPreparation`(읽기 = 준비 필요, 준비 = 버림)으로 바꿈.
  - 다른 작업자 코드 무변경(Stage 흐름의 `NeedsOffer`가 그대로 준비 Job을 건다).
- **4-1 보류:** `b027fdf88` 뒤 `Read()`를 부르는 곳은 덱 편집 팝업 하나다. 정규 순서가 아닌 덱은 편집 자체가 불가능해 상태로 바꾸면 팝업이 "준비 중"으로 멈추고 내용 오류가 가려진다. 4-2와 같이 에디터 DB 실시간 반영·내용 오류로만 닿는다.
- **4-3 보류:** `PrepareOperation`은 정상 상태(진입 없음·불일치·완료됨)를 이미 `Mismatch(WrongPhase/EntryMismatch/StaleEntry)`로 돌려준다. 남은 예외는 한 동기 호출 안의 원본 재확인(재진입 방지)이고, 처리 쪽 catch는 처리 중 요청 취소를 다루는 것이다.
- 같은 묶음: 로비 메인 후보 중복 검사 걷기(§0).

## 5. 순서(안)

1. §4 Core 과한 막기(다른 작업자 코드 없음) → 2. §3 A(이름) → 3. §1 A(노드 게시) → 4. §2 A(덱 확정 Job). Phase마다 멈추고 보고, 다른 작업자 줄은 공유 메모.

## 6. 별개로 전할 것

Core 통합 시험 묶음(`ProjectL.Tests.CoreIntegration`)에 UI 시험 3개가 있어 UI 변경이 Core 시험 컴파일을 깬다: `CombatStructureInspectionTests`(HUD.prefab 직접 로드)·`OwnedUnitSlotInfoInputTests`(현강), `CombatCameraZoomPoseTests`(용근).

**옮김(2026-11-21, 사용자 "알아서 바꿔, 담당자에게는 내가 나중에 말함"):** 새 시험 묶음 `Assets/Tests/EditMode/View/ProjectL.Tests.View.asmdef`(참조: Framework·Systems·Core.Contracts·ugui·TestRunner, Application 없음)로 세 파일을 `.meta`와 함께 `git mv`, 네임스페이스 `ProjectL.Tests.CoreIntegration` → `ProjectL.Tests.View`(시험 내용 무변경), Systems `AssemblyInfo.cs`에 `InternalsVisibleTo("ProjectL.Tests.View")` 한 줄. 배치 확인: Core 6740(실패 1)·CoreIntegration 1376(실패 1, 1421에서 45 빠짐)·View 45개 모두 통과 — 남은 실패 둘은 기존의 무관한 것.
