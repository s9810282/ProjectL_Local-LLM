# 개발 단축키 F8·F9 — 챕터 1·2 보스 바로 진입 Task 계획

- 날짜: 2026-11-26
- 설계: [dev-boss-entry-shortcut-design](../specs/2026-11-26-dev-boss-entry-shortcut-design.md) DB1~DB5
- 결정: **Q-DB1~Q-DB4 모두 A**(2026-11-26 사용자 "권장안대로 구현"). Q-DB4 A = 사용자 지시로 이 세션이 다른 작업자 영역(천명님 개발 도구·단축키, 호진님 StageSelect 입력)을 고치고 공유 메모로 넘긴다. P1~P4 그대로.
- 진행 규칙: Phase가 끝나면 멈추고 보고한다. 새 시험 없음, MSBuild 없음(컴파일 미확인으로 보고). 커밋은 사용자.

## 1. Task (DB-a)

| Task | 내용 | 파일 |
|---|---|---|
| T1 | 키 칸 둘 `developmentChapter1BossKey`(F8)·`developmentChapter2BossKey`(F9) + 읽기 속성, 기본 에셋 두 줄(F8 = 101, F9 = 102) | `DataBaseSystem/Data/View/Table/InputSettings/Item/InputSettingsDataSO.cs`, `DataBaseSO/ViewGroup/InputSettings/Item/InputSettings_Default.asset` |
| T2 | 개발 수신 계약에 `DevelopmentBossEntryRequested(int chapterKey)`, 슬롯 전달, 단축키 만들기 둘(`CreateChapter1BossShortcut`·`CreateChapter2BossShortcut`, StageSelect 맵), 등록 두 줄 | `StageSelectionInput/IStageSelectionInputReceiver.cs`·`StageSelectionReceiverSlot.cs`·`StageSelectionInputController.cs`·`StageSelectionInputFactory.cs` |
| T3 | 오류 경계 수신이 개발 도구의 `RequestBossEntry`를 부르고, 바로 거절이면 콘솔 경고 | `StageSelectionInput/FaultReportingStageSelectionReceiver.cs` |
| T4 | 보스 진입 요청 하나 `DevBossEntry`(시작 판단·단계 Tick·로그) | 새 `ViewSystem/Dev/DevBossEntry.cs`(+ `.meta`) |
| T5 | 개발 도구: 계약에 `RequestBossEntry`, `ISystemTick`으로 요청을 돌림, `PostBindService`에서 Buffer 넷을 받음, 정지 때 버림 | `Dev/IDevelopmentTools.cs`·`Dev/DevelopmentTools.cs` |
| T6 | 정적 대조(모든 새 코드가 `#if UNITY_EDITOR \|\| DEVELOPMENT_BUILD` 안, 부르는 곳·구현 짝, 시험 가짜 0) | — |

## 2. 계획에서 정한 것 (확인 대상)

- **TP-1** 단계: 챕터 이동 기다림(F9를 1장에서) → 보스 앞까지 건너뛰기 → 노드 진입 명령 → 결과 확인. 각 단계는 `ReadContext`가 Available일 때만 나아가고, `Unavailable`·`Busy`면 기다린다.
- **TP-2** 한 단계가 30초(프레임 시간 합, 단계마다 다시 셈 — §5.2에서 바뀜)를 넘게 기다리면 경고 뒤 버린다. 맵을 떠나 전투에 들어가는 등으로 영원히 남지 않게 하려는 것이다.
- **TP-3** 진행 중인 요청이 있으면 새 F8·F9는 경고 뒤 무시한다.
- **TP-4** 기다리는 동안 Run이 바뀌거나 챕터가 목표와 다르게 바뀌면 경고 뒤 버린다.
- **TP-5** 건너뛰기가 `Busy`로 거절되면 다음 Tick에 다시 시도한다. 다른 거절은 경고 뒤 버린다.
- **TP-6** 로그 머리는 `[개발 N장 보스]`다. 키는 설정에서 바뀔 수 있어 키 이름을 적지 않는다.
- **TP-7** 예상 밖 예외는 개발 도구의 다른 명령처럼 오류 경계(F1)로 보낸다.
- **TP-8**(구현 때 더함, §5.1) 챕터 이동 뒤에는 활성 씬이 그 챕터의 StageSelect 씬이 될 때까지 기다린다.

## 3. 커밋 묶음

- 한 커밋: 입력 설정 SO 코드 + 기본 에셋(키 값 원본), 입력 넷, 오류 경계 수신, 개발 도구 둘, 새 `DevBossEntry.cs` + `.meta`.
- 클립 재생 정리 묶음과는 따로 커밋할 수 있다(겹치는 파일 없음).

## 4. 확인 (사용자)

1. 에디터 Play: StageSelect 1장에서 F8 → 콘솔 `[개발 1장 보스]` 줄 → 1장 보스 전투 진입.
2. StageSelect 1장에서 F9 → 2장 씬으로 다시 로드 → 자동으로 2장 보스 전투 진입.
3. StageSelect 2장에서 F9 → 2장 보스. F8 → 경고만.
4. 상점·이벤트 팝업이 열려 있거나 전투 중에는 거절·무반응. 진행 중에 다시 누르면 경고.
5. 개발 빌드(Development Build)에서 1~3. 콘솔 대신 Player.log에 같은 줄.
6. 일반(비개발) 빌드에는 키가 없다(코드가 빠짐).

## 5. 실행 기록

### 5.1 DB-a 코드 완료 (2026-11-26, 사용자 "권장안대로 구현", 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Unity·빌드 확인 대기)

- T1: 입력 설정 칸 둘 `developmentChapter1BossKey`(F8)·`developmentChapter2BossKey`(F9) + 툴팁·읽기 속성. 기본 에셋 두 줄(101·102).
- T2: 개발 수신 계약 `DevelopmentBossEntryRequested(int chapterKey)`, 슬롯 전달, 단축키 만들기 `CreateChapter1BossShortcut`·`CreateChapter2BossShortcut`(StageSelect 맵, 액션 이름 `DevelopmentChapter1Boss`·`DevelopmentChapter2Boss`), 입력 Factory 등록 두 줄.
- T3: `FaultReportingStageSelectionReceiver.DevelopmentBossEntryRequested`. 오류 경계 안에서 `RequestBossEntry`를 부르고, 바로 거절이면 `[개발 N장 보스] 거절: …` 경고.
- T4: 새 `ViewSystem/Dev/DevBossEntry.cs`(+ `.meta`, GUID `2da59f29de87483c9163b64e4137304f`).
  - `Start`가 지금 문맥으로 갈래를 정한다: 같은 챕터면 건너뛰기부터. 바로 다음 챕터면 `GoToNextChapter`를 걸고 기다린다. 그 밖이면 거절한다.
  - `Tick` 단계: 챕터 씬 기다림 → `PrepareJumpToNode` → `SelectStageNode` 제출 → 결과 확인. TP-1~TP-6을 따른다.
- T5: 개발 도구에 `RequestBossEntry`(진행 중이면 거절, TP-3)와 `ISystemTick`을 더했다. 요청 하나를 돌리고, 예상 밖 예외는 오류 경계로 보낸다(TP-7). `PostBindService`에서 Buffer 넷(Stage 진행·StageView 읽기/쓰기·Stage 명령 결과)을 받고, `Shutdown`에서 비운다. 등록은 지금 `AddModule<ISystemModule>`이 Tick도 잡아서 Factory는 무변경이다.
- T6 정적 대조
  - 새 코드는 모두 `#if UNITY_EDITOR || DEVELOPMENT_BUILD` 안이다. 입력 설정 칸만 F1~F3 칸처럼 밖에 있다.
  - 부르는 곳과 구현 짝이 맞다. 시험 가짜에 `IDevelopmentTools`·개발 수신 계약 구현은 0이다.
  - 새 using `LifeCycleSystem.Base`(씬 규칙 `SceneIndices` 읽기만)와 이름 겹침이 없다.
  - 바꾼 파일은 모두 CRLF 그대로다.
- 계획과 다른 점 하나(TP-8로 더함): 챕터를 옮길 때는 활성 씬 번호가 `SceneIndices.StageForChapter(목표)`가 될 때까지 기다린다. Stage 수명은 진행 중인 맵 명령이 있으면 챕터 씬으로 다시 들어가지 않아서(`StageLifeCycle.IsInOtherChapterScene`), 옛 씬에서 명령을 내면 옛 씬에서 바로 전투로 가 버리기 때문이다.
- 확인할 것(정적으로 못 봄)
  - Core 통합 시험 중 개발 도구를 켜는 조립(`TrainingGroundTestRuntime` 등)에 Buffer 그룹이 있는지. 개발 도구 `PostBindService`가 이제 Buffer 그룹을 요구한다. 전체 런타임에는 늘 있다.

### 5.2 DB-b 공유·묶음 끝 검토·반영 (2026-11-26, 컴파일 미확인)

- 공유 메모 [dev-boss-entry-shortcut-share](../handoffs/2026-11-26-dev-boss-entry-shortcut-share.md)(천명님·호진님·민형님, 미전달). 바꾼 줄 작성자는 blame으로 셈: 개발 단축키 블록·개발 도구는 천명님 `79d5febb6`·`4782921e1`, `StageSelectionInputFactory` 파일 주인은 호진님.
- 묶음 끝 검토(새 에이전트 하나, 읽기 전용): **컴파일 오류 후보 없음**, F1로 번지는 길 없음. 개발 도구를 켜는 Core 통합 시험(`TrainingGroundTestRuntime` 등)은 View 개발 도구를 조립하지 않아 Buffer 요구와 무관하다. 높음 0·중간 1·낮음 5, 7기준 약 8.1.
  - **중간(결함, 코드로 확인): 보스 노드는 전투라 Stage 수명이 전투 준비 명령(`TryProcessNextBattleCommand`)으로 처리하고, 결과 종류는 `Battle`이다(`StageCommandProcessingService`). 그런데 비전투 직행을 본떠 `Node`로 대조해서, 성공해도 늘 "결과가 맞지 않음" 경고가 남고 거절 이유도 묻혔다.** → `Battle`로 대조한다. 성공 로그는 "전투 준비 수락"이다.
  - 낮음 반영
    - 같은 챕터 길도 씬 확인부터 한다. F3 직후 옛 씬에서 누른 경우 때문이다. 단계 이름 `WaitChapter` → `WaitScene`.
    - 챕터 이동 결과 `TargetChapterKey`가 목표와 다르면 그 자리에서 거절한다.
    - 시간 제한을 단계마다 다시 센다(30초/단계, TP-2 바뀜).
    - 보스 판정은 Core 노드 길 규칙 `StageNodeRoutes.IsBossCombat` 하나를 쓴다. View에서 Core `StageSystem` 규칙을 읽는 첫 자리다(개발 전용, 읽기만).
    - 문맥이 쓸 수 있을 때 이미 보장되는 "남은 맵 요청 없음" 확인 둘과 StageView 읽기 Buffer를 걷었다. 닿지 않는 옛 챕터 대기 갈래도 걷었다.
    - 낡은 주석 셋을 고쳤다(정상 길 문장 → 출전 화면·덱 편집을 건너뜀, 개발 도구·계약 요약).
  - 그대로 둔 것
    - 지금 씬 번호를 Stage 수명은 로딩 서비스로, 여기는 활성 씬으로 읽는다(단일 씬 로딩이라 같은 사실이고, 주석에 적음).
    - 맵 쪽 진입 조건(`CanEnterNode`·보상 막기)을 건너뛰는 것은 개발 단축키의 뜻이라 문서에만 적었다.

### 5.3 F1(개발 즉시 승리) 튜토리얼 허용 (2026-11-26 사용자 "F1 허용으로 바꿔", 컴파일 미확인, 새 시험 없음)

- 원인: `CombatInputPolicy`(천명님 `79d5febb6` 줄)의 튜토리얼 허용표 `AllowsTutorialCommand`에 개발 승리가 없었다. 그래서 튜토리얼 입력 제한(이동만·공격 연습·턴 종료만) 동안 늘 막혔다. F1 갈래도 연습 목표 대기 중이면 막았다.
- 바꾼 것(`ViewSystem/Combat/Input/CombatInputPolicy.cs`, 개발 전용 `#if` 안)
  - `AllowsTutorialCommand`가 개발 승리면 맨 앞에서 허용한다.
  - `CanSubmit` F1 갈래의 `!IsTutorialPracticeGoalPending`을 걷었다.
  - 거절 이유 `DevelopmentVictoryBlock`에서 튜토리얼 두 줄("튜토리얼 입력 제한"·"튜토리얼 연습 목표 대기")을 걷었다(조건 순서는 `CanSubmit`과 같게).
- 그대로인 것: 공통 자격(전투 차례·입력 Layer·확인창·결과 재생·처리 안 된 명령 등). 그래서 튜토리얼 설명창처럼 입력이 닫힌 순간에는 지금처럼 막힌다.
- 튜토리얼 쪽: 세션 전투가 도중에 끝나면 튜토리얼 Plan이 `TutorialEndReason.BattleEnded`로 세션을 끝낸다(`TutorialPlan.cs:82`·`:180`). 그래서 F1로 이겨도 튜토리얼이 기다리며 멈추지 않는다(정적 대조, 재생 미확인).
- 시험: 튜토리얼 중 F1 거절을 확인하는 시험은 없다(grep).
- 확인(사용자): 1-1 튜토리얼 이동 연습·공격 연습 단계에서 F1 → 즉시 승리 → 튜토리얼이 끝나고 결과 화면·다음 흐름으로 넘어가는지.

### 5.4 빌드 재생 보고 → Core 보스 진입 갈래 (2026-11-26 사용자 "1장에서 F9 → 2장 StageSelect로 가고 보스로 안 감", "배치 연출 동안 F8 먹통" → "A: Core에 보스용 갈래", 컴파일 미확인, 새 시험 없음)

- 증거: Development 빌드 `LocalLow/DefaultCompany/Project_L_v2/Player.log`·`Player-prev.log`.
  - F8은 누를 때마다 `[개발 1장 보스] 보스(노드 9·10) 앞까지 건너뛰기 거절(NoSupportedPath)`였다.
  - F9는 `챕터 1 → 2 이동…` 뒤 줄이 없다(2장 씬은 열림, 다음 줄 전에 종료).
- 원인
  - 기존 `PrepareJumpToNode`(천명님 개발 명령)는 일반 전투 노드만 통과로 표시한다(`DevelopmentNavigationActions`, 시험 `PlanJump_AllRoutesThroughUnsupportedNodesHaveNoSupportedPath`가 고정).
  - 1장 맵(`StageMap_Chapter1`: 6단, 폭 2~3, 상점·회복·강화 각 최소 1)은 보스까지 모든 길에 비전투 노드가 끼는 일이 흔하다.
  - 설계 때 이 제약을 확인하지 않았다(설계 §1.3 "일반 전투 노드만 지나는 길"을 적고도 맵 구조와 대조하지 않음).
- 고친 것
  - Core(Core 전달 문서 §5.119): 새 개발 명령 `PrepareBossJump`. 보스 대상 전용이고, 보스가 아닌 모든 노드를 통과로 표시한다. 기존 두 명령·시험은 그대로다.
  - View: `IDevelopmentTools.PrepareBossJump`(입구·다시 그리기는 기존 건너뛰기와 같음), `DevBossEntry`가 이것을 쓴다.
  - **배치 연출 중에 눌러도 기다렸다 진행**(사용자 보고 2): 시작할 때 거절하던 "지금은 쓸 수 없음"을 걷었다. 새 첫 단계 `Begin`이 맵이 준비되면 갈래(같은 챕터·다음 챕터 이동·거절)를 정한다. `RequestBossEntry`는 진행 중인 요청이 있거나 도구가 멈췄을 때만 바로 거절한다.
  - **단계 로그**: 요청 받음, 단계가 바뀔 때, 한 단계에서 처음 기다릴 때(이유) 한 줄씩 남긴다. 이번처럼 어디서 멈췄는지 보이게 하려는 것이다.
  - 챕터 이동이 `Busy`면 기다린다(전에는 바로 거절).
- 확인(사용자, 개발 빌드)
  1. 1장 배치 연출 중 F8 → `요청을 받았습니다` → 연출 뒤 `보스 앞까지 건너뜀(노드 n개 통과)` → `진입 명령` → `전투 준비 수락` → 1장 보스 전투.
  2. 1장에서 F9 → `챕터 1 → 2 이동` → 2장 씬 → 같은 줄들 → 2장 보스 전투.
  3. 키를 눌렀는데 `요청을 받았습니다` 줄이 없으면, 그 순간 입력 맵이 꺼져 키가 아예 안 들어온 것이다(배치 연출이 입력을 막는 경우). 그때 알려 주시면 입력 쪽을 본다.

### 5.5 빌드 확인 (2026-11-26 사용자 "확인했음")

- 사용자가 빌드에서 §5.4 고침을 확인했다(F8·F9 보스 진입). 개별 로그·단계는 받지 않았다.
- 사용자 지시("일단 개발자 툴만 스테이지에 올려")로 이 묶음의 파일만 스테이지했다. F1 튜토리얼 허용(§5.3)·Core 보스 갈래(§5.4)를 포함하고, 클립 재생 정리 묶음과 CLAUDE.md는 뺐다. 커밋은 사용자가 한다.
