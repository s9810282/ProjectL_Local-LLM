# 개발 단축키 F8·F9(챕터 1·2 보스 바로 진입) — 천명님·호진님·민형님 공유

- 날짜: 2026-11-26
- 상태: **미전달.** 빌드 확인됨(2026-11-26 사용자 "확인했음"), 커밋 전.
- 설계: [dev-boss-entry-shortcut-design](../specs/2026-11-26-dev-boss-entry-shortcut-design.md), 계획: [dev-boss-entry-shortcut-plan](../plans/2026-11-26-dev-boss-entry-shortcut-plan.md)
- 왜: 빌드에서만 드러나는 연출 문제(기둥·꼬리·확성기)를 개발 빌드에서 보스로 바로 가 확인하려고. 사용자 지시로 이 세션(용근 쪽)이 고쳤습니다.

## 1. 무엇이 생겼나

- StageSelect 맵에서 팝업 없이 누르는 개발 단축키입니다. F1~F3처럼 에디터와 Development Build에서만 켜집니다.
  - **F8**: 1장 보스로 바로 진입합니다. 1장에 있을 때만 되고, 2장이면 경고만 남깁니다.
  - **F9**: 2장 보스로 바로 진입합니다. 1장에서 누르면 F3처럼 2장으로 옮긴 뒤, 2장 StageSelect 씬이 열리면 이어서 진입합니다.
- 흐름: 보스 노드 앞까지 일반 전투를 건너뜁니다(`PrepareJumpToNode`, 원래 있던 개발 명령 — 단축키에 처음 묶음). 그다음 정상 노드 입력(`SelectStageNode`)을 한 번 내고 결과를 확인합니다. 이후 전투 진입은 정상 길 그대로입니다.
- 로그는 `[개발 N장 보스] …`입니다. 거절·30초 안에 못 들어감·진행 중 다시 누름은 경고로만 남깁니다(F2·F3와 같은 꼴).

## 2. 바꾼 줄

| 대상 | 파일 | 바뀐 것 |
|---|---|---|
| **천명님** (단축키·개발 도구) | `InputSettingsDataSO.cs` + `InputSettings_Default.asset` | 키 칸 둘 `developmentChapter1BossKey`(F8)·`developmentChapter2BossKey`(F9), 읽기 속성 둘, 에셋 두 줄 |
| **천명님** | `StageSelectionInputController.cs` | 단축키 만들기 둘 `CreateChapter1BossShortcut`·`CreateChapter2BossShortcut`. F3와 같은 StageSelect 맵이고, 액션 이름은 `DevelopmentChapter1Boss`·`DevelopmentChapter2Boss`입니다 |
| **천명님** | `IStageSelectionInputReceiver.cs`(개발 수신 계약)·`StageSelectionReceiverSlot.cs` | `DevelopmentBossEntryRequested(int chapterKey)` 한 멤버와 전달 |
| **천명님** | `FaultReportingStageSelectionReceiver.cs` | 같은 이름 처리. 오류 경계 안에서 `RequestBossEntry`를 부르고, 바로 거절이면 경고 |
| **천명님** | `Dev/IDevelopmentTools.cs`·`Dev/DevelopmentTools.cs` | 새 멤버 `RequestBossEntry(int, out string)`. 개발 도구가 `ISystemTick`을 구현해 요청 하나를 돌립니다. `PostBindService`에서 Buffer 셋을 받습니다(Stage 진행·StageView 쓰기·Stage 명령 결과). 등록은 지금 `AddModule<ISystemModule>`이 그대로 잡습니다 |
| 새 파일 | `Dev/DevBossEntry.cs`(+ `.meta`) | 요청 하나의 단계(챕터 씬 기다림 → 건너뛰기 → 노드 진입 → 결과) |
| **천명님**(개발 단축키 묶음) · **호진님**(파일 주인, StageSelect 입력 조립) | `StageSelectionInputFactory.cs` | 개발 단축키 목록(`79d5febb6` 블록)에 두 줄. 그 밖의 조립은 무변경 |
| **민형님** | 없음 | Factory·서비스 키 무변경. `SceneIndices.StageForChapter`를 읽기만 합니다(챕터 씬이 열렸는지 확인용) |

Core·`GameBootstrap`은 바꾸지 않았습니다.

## 3. 알아 두실 것

- **Buffer 그룹 요구:** 개발 도구 `PostBindService`가 이제 Buffer 그룹(`BufferSystemKey.Buffer`)을 받습니다. 전체 런타임에는 늘 있습니다. 개발 도구를 켜는 시험 조립이 있으면 확인 부탁드립니다.
- **씬 확인 이유:** 2장으로 옮긴 뒤 그 챕터 씬이 열릴 때까지 기다리게 했습니다. 맵 명령이 걸려 있으면 Stage 수명이 챕터 씬으로 다시 들어가지 않아서(`IsInOtherChapterScene`), 옛 씬에서 진입 명령을 내면 옛 씬에서 바로 전투로 가 버립니다.
- **출전 화면 건너뜀:** 맵 클릭이 지나는 출전 화면(말 이동·덱 편집)과 맵 쪽 진입 조건은 건너뛰고, 지금 덱으로 전투 준비 명령까지 갑니다. 결과 종류는 `Battle`로 확인합니다.
- **Core 규칙 읽기:** 보스 노드 판정은 Core `StageNodeRoutes.IsBossCombat`을 그대로 부릅니다(읽기만, 개발 전용).
- **Core 보스 진입 갈래(천명님 개발 코드, 같은 날 추가):** 기존 건너뛰기는 일반 전투만 통과해서 1장 맵에서 늘 `NoSupportedPath`였습니다. 그래서 새 명령 `PrepareBossJump`를 더했습니다. 보스 대상 전용이고, 상점·회복·강화도 통과로 표시합니다. 바꾼 곳은 `IDevelopmentStateCommands`·`DevelopmentStateService`·`DevelopmentNavigationActions`의 끝 선택 인자이고, 기존 `SkipNextNode`·`PrepareJumpToNode`와 그 시험은 그대로입니다(Core 전달 문서 §5.119). 들르지 않은 비전투 노드를 깬 것으로만 표시해도 되는지 확인 부탁드립니다.

## 4. F1(개발 즉시 승리) 튜토리얼 허용 — 천명님 (2026-11-26 추가)

- 사용자 지시로 튜토리얼 중에도 F1이 되게 했습니다(`CombatInputPolicy.cs`, 개발 전용 `#if` 안).
  - `AllowsTutorialCommand`가 개발 승리면 맨 앞에서 허용합니다.
  - `CanSubmit` F1 갈래의 `!IsTutorialPracticeGoalPending`을 걷었습니다.
  - `DevelopmentVictoryBlock`의 튜토리얼 두 줄도 걷었습니다.
- 공통 자격(전투 차례·입력 Layer·확인창 등)은 그대로입니다.
- 이겼을 때는 튜토리얼 Plan이 `BattleEnded`로 세션을 끝내는 길을 탑니다. 의도한 막힘이었다면 알려 주세요.
