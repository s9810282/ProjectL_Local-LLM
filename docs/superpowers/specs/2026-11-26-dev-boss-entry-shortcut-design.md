# 개발 단축키 F8·F9 — 챕터 1·2 보스 바로 진입 설계 초안

- 날짜: 2026-11-26
- 상태: **결정 완료 — Q-DB1~Q-DB4 모두 A, P1~P4 그대로(2026-11-26 사용자 "권장안대로 구현").** [Task 계획](../plans/2026-11-26-dev-boss-entry-shortcut-plan.md) DB-a.
- 요청: 사용자 "F1·F2·F3 개발자 버튼에 F8·F9로 챕터1 보스·챕터2 보스 진입, 빌드 버전에서 테스트하게"(같은 날 [클립 재생 하나로 설계](2026-11-26-combat-view-clip-sampling-design.md)의 빌드 확인용).
- 영역: **우리 영역 밖이 대부분이다.** StageSelect 입력·개발 도구는 천명님(`79d5febb6`·`4782921e1`), StageSelect 입력 구조는 호진님, Factory 연결 줄은 민형님이다. 사용자 지시가 있을 때만 고치고, 고치면 공유 메모로 넘긴다. Core는 바꾸지 않는다(필요한 명령이 이미 있음, §1.3).

## 1. 지금 사실

### 1.1 개발 단축키 F1~F3 (개발 빌드·에디터 전용, `#if UNITY_EDITOR || DEVELOPMENT_BUILD`)

| 키 | 어디서 | 하는 일 | 입구 |
|---|---|---|---|
| F1 | 전투(Combat 맵) | 즉시 승리 | `CombatInputController.CreateDevelopmentVictoryShortcut` |
| F2 | StageSelect(공통 맵) | Run 골드 +1000(상점·훈련소 방문 중) | `StageSelectionInputController.CreateRunGoldShortcut` |
| F3 | StageSelect | 다음 챕터로(씬 `StageSelect_Chapter2`로 다시 로드) | `StageSelectionInputController.CreateNextChapterShortcut` |

- 키 값은 View DB 입력 설정 `InputSettingsDataSO`(`developmentVictoryKey` 등)가 원본이다. 기본 에셋은 `InputSettings_Default.asset`이다.
- 액션은 `DevelopmentShortcut`이 런타임에 입력 맵에 더한다. 키 겹침은 `DevelopmentShortcutConflicts`가 본다.
- StageSelect의 두 키는 `StageSelectionInputFactory`가 등록한다. 받는 쪽은 슬롯 → `FaultReportingStageSelectionReceiver.DevelopmentNextChapterRequested` → `IDevelopmentTools`(Core 개발 명령 창구) 순이다. 거절은 콘솔 경고로 남긴다.
- F8·F9는 코드·입력 에셋 어디에도 쓰이지 않는다(grep).

### 1.2 이미 있는 보스 진입 길 (Boot 시작)

- `GameBootstrap`의 개발 진입 "Dev Battle Stage = Boss" + "Dev Chapter Key"로, 시작 때 그 챕터 보스 전투로 바로 들어간다.
- 개발 빌드에서도 Boot 씬에 저장된 값으로 돈다. EditorPrefs 덮어쓰기는 에디터 전용이다.
- 그래서 **코드 없이도** Boot 씬 값을 바꿔 빌드하면 그 보스로 바로 시작한다. 다만 빌드 한 번에 보스 하나다.
- 지금 작업 트리에서 다른 세션이 `GameBootstrap`·Play From Boot 설정을 고치는 중이다. 이 설계는 `GameBootstrap`을 건드리지 않는다.

### 1.3 Core에 이미 있는 개발 명령 (단축키에 안 묶임)

- `IDevelopmentTools.PrepareJumpToNode(context, 대상 노드)` → Core `DevelopmentNavigationActions.Execute(…, jump: true)`
  - 지금 자리에서 대상까지 **일반 전투 노드만** 지나는 길을 찾는다(`DevelopmentNavigationPlanner.PlanJump`).
  - 지나는 노드를 깬 것으로 게시하고, 대상을 고를 수 있는 자리로 옮긴다.
  - 그런 길이 없으면 `NoSupportedPath`로 거절한다.
- `IDevelopmentTools.GoToNextChapter(context)`: F3가 쓰는 명령이다.
- 노드 진입은 정상 입력과 같은 Buffer 명령 `StageViewCommandData.SelectStageNode(chapter, node)`로 낸다. 결과는 `IStageCommandResultReadSink.TryGetMapResult`로 확인한다.
- 이 꼴은 호진님 `Dev/DevNoncombatEntry`가 이미 쓴다(맵이 준비되면 한 번 내고 결과를 대조). 그 Tick은 `GameBootstrap`이 돌린다.
- 보스 노드는 Stage Buffer 노드 중 `MapRole == Boss`인 것이다.

## 2. 설계 (권장안 기준)

### DB1 키 값

- `InputSettingsDataSO`에 칸 둘을 더한다: `developmentChapter1BossKey`(기본 F8), `developmentChapter2BossKey`(기본 F9).
- 읽기 속성 둘을 더하고, 기본 에셋에 두 줄을 넣는다(코드와 한 커밋).
- 키를 None으로 두면 그 단축키는 없다(지금 `DevelopmentShortcut` 규칙 그대로).

### DB2 입력

- StageSelect 맵(`StageSelectionInputNames.Map`, F3와 같은 맵)에 단축키 둘을 둔다. 만드는 곳은 `StageSelectionInputController.CreateBossEntryShortcut(slot, chapterKey, 키 읽기)` 하나다.
- 받는 길: 슬롯 `DevelopmentBossEntryRequested(int chapterKey)` → 개발 수신 계약 같은 이름 → `FaultReportingStageSelectionReceiver`가 오류 경계 안에서 `IDevelopmentTools.RequestBossEntry(chapterKey)`를 부르고, 거절 이유를 콘솔에 남긴다(F3와 같은 꼴).
- 등록: `StageSelectionInputFactory`에 두 줄.
- 겹침 검사는 지금 장치가 그대로 본다.

### DB3 보스 진입 요청 하나 `Dev/DevBossEntry` (새 파일, 개발 전용)

- 요청 하나의 상태를 가진다: (필요하면) 챕터 이동 기다림 → 건너뛰기 → 노드 진입 요청 → 결과 확인 → 끝.
- **같은 챕터면**
  1. `ReadContext()`로 지금 챕터를 읽는다.
  2. Stage Buffer에서 그 챕터의 보스 노드를 찾는다.
  3. `PrepareJumpToNode(context, 보스)`를 부른다.
  4. 수락되면 `SelectStageNode(chapter, 보스)`를 한 번 낸다.
  5. 결과가 수락이면 끝이다. 그 뒤 전투 진입은 정상 길(StageLifeCycle → Combat)이 한다.
- **다른 챕터면(Q-DB1)**
  - 목표 챕터 = 지금 + 1이면 `GoToNextChapter`를 부르고 기다린다. 씬이 다시 로드되고 맵이 준비되면(`ReadContext`가 Available이고 그 챕터) 같은 챕터 길로 이어 간다.
  - 목표가 지금보다 앞이면 거절 경고만 남긴다. 이전 챕터로 가는 명령은 Core에 없다(Q-DB3).
- 이미 요청이 진행 중이면 새 키는 경고 뒤 무시한다. 거절(`NoSupportedPath`·`Busy` 등)은 경고 뒤 요청을 버린다.
  - 전투 중 오류(F1)가 아니라 콘솔 경고로 처리한다. 개발 단축키라 F2·F3와 같다. `DevNoncombatEntry`는 Boot 진입이라 예외를 던지는 것과 다르다.

### DB4 요청을 누가 돌리나

- `DevelopmentTools`(개발 도구 서비스, 씬을 넘어 산다)가 요청 하나를 갖고 Framework Tick 모듈(`ISystemTick`)로 돌린다.
- Buffer 읽기·쓰기(Stage 진행·StageView 명령·결과)는 `PostBindService`에서 서비스 저장소로 받는다.
- 씬을 넘는 F9 기다림 때문에 StageSelect 씬 수명 객체가 아니라 이 서비스가 맡는다.
- Factory에 모듈 등록 줄이 하나 생길 수 있다. 지금 등록 방식은 구현 계획 때 대조한다(민형님 연결 줄).
- `GameBootstrap`은 쓰지 않는다(§1.2).

### DB5 화면에 보이는 것

- 따로 UI는 없다. F2·F3처럼 콘솔(개발 빌드는 Player.log)에 한 줄씩 남긴다. 예: `[개발 F9] 챕터 1 → 2 이동, 보스 진입 대기`, `[개발 F9] 2장 보스(노드 n) 진입`, `[개발 F8] 거절: NoSupportedPath`.

## 3. 정할 것

| 번호 | 질문 | 권장 | 다른 안 |
|---|---|---|---|
| **Q-DB1** | 1장에서 F9(2장 보스) | **A** 2장으로 옮긴 뒤 맵이 준비되면 자동으로 보스 진입(한 번 누르면 끝) | **B** "F3로 먼저 2장으로" 경고만(구현이 작음, 씬을 넘는 기다림 없음) |
| **Q-DB2** | 진입 방식 | **A** 보스 앞까지 건너뛰고 보스 노드 진입까지 자동 | **B** 건너뛰기만, 보스 노드 클릭은 사람이 |
| **Q-DB3** | 2장에서 F8(1장 보스) | **A** 경고만(이전 챕터 명령 없음 — 새 Run으로 다시 시작하면 1장) | **B** Core에 "새 Run으로 1장 보스" 개발 명령 추가(Core·천명님) |
| **Q-DB4** | 누가 구현 | **A** 사용자 지시로 이 세션이 구현하고 천명님·호진님·민형님 공유 메모 | **B** 천명님께 요청 문서만(개발 도구 주인) |

설계에서 정한 것(확인 대상):
- **P1** StageSelect에서만 받는다. 전투·로비에서는 키가 없다(F3와 같은 맵).
- **P2** 보스까지 일반 전투 노드만 지나는 길이 없으면 Core가 거절한다. 그 거절은 그대로 보인다(건너뛰기 규칙은 바꾸지 않음).
- **P3** 키 기본값 F8·F9, 바꾸려면 입력 설정 에셋.
- **P4** Core·`GameBootstrap` 무변경.

## 4. Phase(안)

- **DB-a** 키·입력·요청·Tick(파일 약 8개: 입력 설정 SO·에셋, 입력 컨트롤러·슬롯·수신 계약·오류 경계 수신, 입력 Factory, 개발 도구 + 새 `DevBossEntry`)
- **DB-b** 공유 메모·검토

새 시험은 쓰지 않는다(View 작업 규칙). 컴파일 미확인으로 보고한다.

## 5. 지금 바로 빌드에서 보스를 보려면 (코드 없이)

1. Boot 씬 `GameBootstrap`에서 시작 구간 Combat, Use Dev Progress 켬, Dev Chapter Key 1 또는 2, Dev Battle Stage = Boss로 둔다.
2. Development Build로 빌드한다.
3. 시작하면 그 챕터 보스 전투로 바로 들어간다(보스 하나당 빌드 한 번).

이 방법은 지금 다른 세션이 고치는 `GameBootstrap`의 씬 값만 바꾸므로, 그 세션과 겹치지 않는지 먼저 확인한다.

## 6. 구현 메모 (2026-11-26, DB-a·DB-b, 컴파일·빌드 미확인)

- [계획](../plans/2026-11-26-dev-boss-entry-shortcut-plan.md) §5.1·§5.2.
- 새 `ViewSystem/Dev/DevBossEntry.cs`(+ `.meta`). 바꾼 곳은 입력 설정 SO·에셋, StageSelect 입력 다섯, 개발 도구 둘이다. Core·Factory·`GameBootstrap`은 무변경이다.
- 설계와 다른 점
  - 두 길 모두 그 챕터의 StageSelect 씬이 열린 것을 확인한 뒤 건너뛴다(TP-8).
  - 시간 제한은 단계마다 30초다.
  - 보스 전투 진입 결과 종류는 `Battle`이다.
  - 맵 클릭의 출전 화면(덱 편집)은 건너뛴다.
- 공유 메모 [dev-boss-entry-shortcut-share](../handoffs/2026-11-26-dev-boss-entry-shortcut-share.md)(미전달).
- **고침(같은 날, 빌드 재생 보고, 계획 §5.4):** 설계 §1.3의 기존 건너뛰기(일반 전투만 통과)로는 1장 맵에서 보스까지 길이 거의 없었다. 그래서 Core에 보스 전용 갈래 `PrepareBossJump`를 더했다(보스가 아닌 모든 노드 통과, Core 전달 문서 §5.119, 설계 P4 "Core 무변경"을 사용자 결정 A로 바꿈). 맵 준비 전에 눌러도 기다리는 첫 단계 `Begin`과 단계 로그도 더했다.
