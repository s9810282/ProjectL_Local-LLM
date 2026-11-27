# DB SO 실시간 반영(에디터 전용) Task 계획

> 상태: **2판(2026-11-17, 코드 착수 전). 7기준 검토 1차(새 에이전트, §6) 반영.** 설계 [db-so-live-reload-design](../specs/2026-11-17-db-so-live-reload-design.md) 3판(§3 LR1~LR6, §10).
> **TP-1 = B 결정(2026-11-17 사용자 "B: 색·카메라 즉시 유지"), TP-2~TP-20 그대로(사용자 "그대로, LR-0 진행"). LR-0 완료(§7.1, 코드 변경 없음) — TP-17을 고쳤고, Q-L0-1 = A(이름 그대로). LR-a 코드 완료(§7.2, Ua 문제 없음) — 진행 중 Q-LRa-1 = "둘로 나눔"(판 번호 둘, TP-1·TP-15 고침). LR-b 코드 완료(§7.3, Ub 문제 없음) — 계획과 다른 점 D-b1~D-b8. LR-c 코드 완료(§7.4, Uc 문제 없음) — 계획과 다른 점 D-c1~D-c3. LR-d 문서·묶음 끝 검토 완료(§7.5, 약 9.36). 검토 권장 반영(§7.6, 사용자 "권장대로 반영", Ud 문제 없음 — 작업 끝, 커밋은 사용자) — M2·M1(진짜 되돌리기)·L2·L10·L1·L12, L9는 지금대로 둠(사용자).**
> 진행 규칙(CLAUDE.md): Phase마다 멈추고 보고, View 작업이라 새 시험 없음, 전투 View라 MSBuild 없음(컴파일 미확인으로 보고), 커밋·push는 사용자.

---

## 0. 결정 요약

| 질문 | 결정 | 출처 |
|---|---|---|
| Q-LR1 반영 시점 | 바로 | 사용자 "필드 색·카메라처럼 바로" |
| Q-LR2 표 바꿔 끼우기 | A 후보 DB + 리플렉션 필드 복사 | 권장 적용 |
| Q-LR3 감지 | A 변경 사건 + 에셋 저장, DB 네임스페이스 SO | 권장 적용 |
| Q-LR4 잘못된 값 | A 옛 값 유지 + 경고 한 번 | 권장 적용 |
| Q-LR5 다른 영역 | A 고치지 않음, 공유 메모도 없음 | 사용자 "다른 영역도 안 해도 됨" |
| Q-LR6 Render | A 바꾸지 않음 | 권장 적용 |
| Q-LR7 옛 실시간 신호 | B 공통 구조로 통일 | 사용자 |
| Q-LR8 전투 View 방식 | TP-1 B: 다시 세우기 + 필드 색·카메라만 가벼운 다시 적용 | 사용자 "B: 색·카메라 즉시 유지" |
| Q-LR9 Core 진행 중 전투 | A Core 무변경 | 사용자 "Core 측은 안 해도 됨" |

## 1. 착수 전 확인한 코드 사실 (2판에서 고침)

- 전투 표시는 연결(`CombatViewSystem.Attach`) 때 계약 `ICombatSceneFactory.CreateDisplay` → `CombatSceneDisplayFactory.Create`가 표 묶음 `CombatDisplayTables`의 값을 부품 생성자에 넣어 만든다. 표 묶음은 서비스 수명(`InitData`)에 한 번 만든다(`CombatViewSystem.cs:153`).
- 연결은 동기다: `AttachCreated → TakeDisplay → ContinueAttach → ShowBattle`(첫 그리기). **다만 운영 입구 `Attach(root)`는 늘 로딩 준비 `CombatUnitPreparation`을 만들고(`:451-466`), 이 준비는 로딩 시스템만 진행시킨다**(씬 준비 노드 `GetScenePreparation`, `:251-257`). 로딩 밖에서 만들면 끝나지 않아 `IsPreparationPending` → `IsEntryPresentationPending`이 계속 참이고 입력이 붙지 않는다(검토 H2, 코드로 다시 확인).
- 연결 해제 `Detach`(`:682-720`)는 진행 사실·관측·입력 Buffer를 되돌리고 표시를 반환한다. 연결 시작 `TakeDisplay`(`:558-566`)는 입력 Buffer를 비우고 재생·진행 사실을 새로 시작한다. 연출 확인 번호(P)는 Buffer가 유지한다. Job Runner Tick이 View Tick보다 먼저라, 같은 View Tick 안의 `Detach`→`Attach`는 골격이 중간 상태를 보지 않는다(검토 확인).
- 진입 연출 `CombatEntryPresentation`은 보드 진입·배치 안내·미룬 표시 셋을 묶고, 표시 설치가 `PrepareDisplay`·`Prepare`를, 배치 UI 그리기가 `RenderDeployment`를 부른다. 진입 연출을 빼면 배치 UI도 사라진다.
- **카메라 조작 설정 `CombatCameraSettingsSO`는 DB에 없다**(DB 코드 필드 없음, 씬 바인딩 `CombatSceneCameraBinding.settings`만 참조 — 검토 확인, `StageViewProp_Chapter2_*`에 옛 직렬화 값만 남음). 설계 §1.2·LR4의 "DB 입력"·"스테이지 표시 표로 다시 읽음"은 틀렸다(설계 고침).
- 카메라 시점은 연결마다 `binding.Capture()`로 기준 자세에서 시작한다. `binding.ReadSettings()`·`CombatSceneRoot.ValidateReferences()`는 **자세 연결이 묶여 있으면 예외**를 던진다(`CombatSceneCameraBinding.cs:57-59`). 기본 설정이 자세 줌을 켜 산 연결이 묶여 있으므로, 연결을 놓기 전에는 이 둘을 부를 수 없다(검토 H1, 코드로 다시 확인).
- 이미 있는 실시간 반영 두 길: 필드 색(`StageFieldViewDataSO.OnValidate` → `StageFieldViewData.EditorChanged` → `FieldView.OnConfigEdited`), 카메라(`CombatCameraSettingsSO.EditorRevision` → `CombatCameraSession.RefreshEditorSettings` → `CombatCameraView.ApplyEditorSettings`). 시험에서 이 이름을 쓰는 곳은 없다. 특성 확인 씬도 두 길을 쓴다(`CombatCameraFactory.cs:37`).
- 안정된 입력 구간 식은 `CombatInputPolicy.CanShowGuidance`(`:55-63`, 입력 가능·공통 조건·막힘 아님·재생 아님·처리 안 된 명령 없음·플레이어 입력 국면·배치/전투·지금 Layer·미표시 결과 없음)다. 배경 조회의 `CanQueryInStableState`(`:165-167`)는 앞부분에 국면·Layer가 없고 뒤 `CanPreview`에 있다.
- 표 클래스 48개는 생성자에서 채운 사전·목록·설정 값과 다른 표 참조(`_viewStages` 둘)뿐이다. 지연 캐시·사건 구독·가변 상태가 없다(검토 확인). 표가 돌려준 값을 따로 붙잡는 곳은 Core 둘(아이템 정의·적 AI 조정)뿐이다.
- 고칠 파일의 작성자: `GameBootstrap`(용근·현강님·호진님 — 새 줄만), `StageFieldViewDataSO`·`FieldView` 신호 줄(우리 FC), 카메라 넷(우리 CC·CR), 진입 연출(우리, `CombatDeploymentPresentation`은 blame에 Twinsgm 14줄 — LR-0에서 줄 단위 확인), `CombatInputPolicy`(우리 주, 호진님·현강님 줄 — `CanShowGuidance` 작성자 LR-0 확인).

## 2. 계획에서 정한 것 (사용자 확인 대상)

- **TP-1 (B로 결정, 2026-11-17 사용자 "B: 색·카메라 즉시 유지")** 전투 View는 다시 세우기 + **가벼운 다시 적용 한 곳**으로 반응한다.
  - 필드 색과 카메라 조작만 끄는 동안 바로(지금처럼, 적 턴에도) 적용한다. ~~다시 세우기와 같은 View 판 번호 하나를 본다.~~ **판 번호는 둘이다(Q-LRa-1 "둘로 나눔", §7.2):** 가벼운 적용은 바뀐 프레임마다 오르는 `ViewEditRevision`을, 다시 세우기는 0.25초 뒤 View 표를 바꿔 끼울 때 오르는 `ViewRevision`을 본다.
  - 카메라 SO만 바뀌면 다시 세우지 않는다(가벼운 적용이 다 맡음). 필드 설정 SO가 바뀌면 색은 바로, 모양까지 맞추려 쉴 때 다시 세우기 한 번.
  - 두 번째 반응 길은 "필드 팔레트·카메라 시점의 `Apply(settings)`" 두 자리로만 제한한다. 새 값을 더 바로 보이게 하고 싶어도 이 길을 넓히지 않고 다시 세우기에 맡긴다.
  - 버린 안 A(다시 세우기 하나로 통일)는 필드 색·카메라가 지금보다 느려져 Q-LR1과 충돌했다(검토 §6).
- **TP-2** InGame 표도 바꿔 끼운다(Core 코드 무변경). Core는 다음 조회부터 새 값이다. 진행 중 전투는 Core가 복사한 옛 값이다.
- **TP-3** 다른 영역 파일은 고치지 않는다. 그 영역 표도 바꿔 끼워져 표를 들고 쓰는 곳은 다음 조회부터 새 값, 값을 붙잡는 곳은 다음 재생부터.
- **TP-4** 기다림(마지막 바뀜에서 0.25초)은 데이터 층 한 곳에만 둔다. 전투 View는 따로 기다리지 않는다.
- **TP-5** 후보 DB를 만드는 함수는 부트가 `DataBaseFactory.Create`를 넘긴다. DB 층은 지금도 Factory를 참조하지 않는다(검토 확인).
- **TP-6** 표 바꿔 끼우기는 InGame·View 그룹 객체의 표 조회 속성을 이름으로 짝짓고, 구체 형식이 같은 표끼리 인스턴스 필드를 복사한다. **산 쪽만 있거나 후보 쪽만 있는 선택 표**, 형식이 다른 표는 건너뛰고 "다음 재생부터"를 한 번 알린다(검토 L6).
- **TP-7 (2판 고침, 검토 H1)** 다시 세우기 전 미리 검사는 **데이터만** 한다: 새 표 묶음(`CombatDisplayTables.From`), 카메라 설정 값(바인딩의 에디터 전용 입구가 `settings.CreateData()`만 부름). 씬·카메라 참조 검사(`ReadSettings`·`root.ValidateReferences`)는 연결을 놓은 뒤 지금 `Attach` 안의 자리에 그대로 둔다.
- **TP-8 (2판 고침, 검토 H2)** 다시 세우기 = `Detach()` + 새 입구 `AttachForRebuild(root, seed)`를 같은 View Tick 안에서 차례로. `Attach(root)`의 몸통을 `AttachCore(root, preparationInput, seed)`로 나누고, 운영 `Attach`는 지금처럼 로딩 준비를 만들고, 다시 세우기 입구는 **로딩 준비를 만들지 않는다**. "진입 끝난 상태"는 seed가 정한다(보드 진입 끝남, 배치 안내는 연출 없이 지금 국면대로, 미룬 표시는 바로 보임). 배경(씬 수명 — 맵 프랍·바닥 타일·낙석 터널)은 다시 세우지 않는다(검토 L8, 한계로 문서화).
- **TP-9 (2판 고침, 검토 L12)** 이어 받는 것: 카메라 시점 오프셋·크기·방위각(놓기 전 `Restore`가 0으로 만들기 전에 읽고, 새 설정 범위로 다시 맞춤), 고른 유닛(살아 있으면). 진행 중이던 줌·회전 보간, 공격 모드·호버·HUD 애니메이션은 버린다.
- **TP-10 (2판 고침, 검토 M1)** "쉴 때" = 안정된 입력 구간 식 하나 + `CombatInteraction.HasForegroundPreview`(입력 소유자 + 경로 클릭 후보)가 없음. 안정 구간 식은 지금 `CanShowGuidance`를 중립 이름 하나(가칭 `IsStableInputWindow`)로 바꿔 안내와 다시 세우기가 같이 부른다(이름이 둘이 되지 않게 부르는 곳 `CombatViewSystem.cs:823`도 고침). 이 식은 플레이어 입력 국면·지금 Layer·미표시 결과 없음까지 보아 적 턴·후처리·튜토리얼·옵션 창 중에는 세우지 않는다. 첫 그리기·확인창은 이 식에 이미 들어 있어 따로 보지 않는다.
- **TP-11 (2판 고침, 검토 M4)** 표 묶음 `CombatDisplayTables`가 자기가 만들어진 View 판 번호를 가진다. `CurrentDisplayTables()` 하나가 판 번호가 다르면 새 묶음을 만들어 돌려주고(실패면 옛 묶음·경고), 연결은 연결 때 받은 묶음을 기억한다. 다시 세우기 조건은 "`CurrentDisplayTables()`가 연결이 든 것과 다른 객체를 돌려줌" 하나다. 씬 들어갈 때·다시 세울 때 모두 이 함수를 부른다. 새 묶음을 만들면 입력 재료 `_inputSources`를 비운다.
- **TP-12 (2판 고침, 검토 L4)** 특성 확인 환경(자기 DB)은 등록하지 않는다. 옛 신호를 걷으므로 그 씬의 필드 색·카메라 실시간 반영이 모두 없어진다(보고).
- **TP-13 (2판 고침, 검토 L5)** 빌드에서 빠짐: 새 파일 전부 파일 통째 `#if UNITY_EDITOR`. 조정자 `CombatViewSystem`의 에디터 코드(판 번호 확인·다시 세우기·`_viewQuery`)는 `partial` 파일 하나(가칭 `CombatViewSystem.DataReload.cs`)에 모으고, 본 파일에는 Tick의 부르는 줄 하나만 `#if`로 둔다. 다시 세우기에 넘기는 값(진입 끝난 상태·카메라 시점)은 값 하나 `CombatDisplayRebuildSeed`로 묶어 계약·Factory에 **끝 선택 인자 하나**로 넘긴다(서명마다 `#if`로 쪼개지 않음). seed 형식 자체는 빌드에 남지만 빌드에서는 늘 null이다.
- **TP-14** 시험: 새 시험 없음. 걷는 이름을 쓰는 시험은 없다. 서명은 끝 선택 인자로 두어 기존 호출이 그대로 컴파일되게 한다.
- **TP-15 (새, 검토 M3)** 감지가 바뀐 SO를 네임스페이스로 InGame·View·Render로 나눈다. **판 번호는 View 것만 낸다**(받는 곳이 View뿐, 검토 L1 — `Reloaded` 사건은 두지 않음). InGame SO만 바뀌면 표는 바꿔 끼우되 View 판 번호는 그대로라 전투 View를 다시 세우지 않는다(화면이 바뀌지 않는데 끊김만 생기는 것을 막음). 카메라 SO는 View 입력이지만 DB에 없어 후보 DB를 만들지 않고 ~~판 번호만 올린다~~ **`ViewEditRevision`만 올린다(§7.2 — `ViewRevision`은 그대로라 다시 세우지 않음)**.
- **TP-16 (새, 검토 M2)** 다시 세우기 뒤 연결이 실패하면 경고를 남기고 **옛 표 묶음으로 한 번 더** `AttachForRebuild`한다. 그것도 실패할 때만 F1이다. 다시 세우기 중 `Detach` 예외는 씬 이탈과 같이 F1이다(검토 L11).
- **TP-17 (검토 L7, LR-0에서 고침 §7.1)** 정적 수명: 사건 구독은 `Begin`에서 한 번(이미 구독했으면 건너뜀)·`End`에서 풂. 재생 시작 때 `RuntimeInitializeOnLoadMethod(SubsystemRegistration)`로 정적 값을 비우고(선례 `GameBootstrap.cs:138`), `ExitingPlayMode`에서 `End`, `Begin`이 판 번호를 0으로 되돌린다.
- **TP-18 (새, 검토 L2)** 저장(Ctrl+S) 때 같은 변경을 두 번 다시 읽지 않는다: 가져오기 경로가 마지막 다시 읽기 뒤 이미 속성 변경 사건으로 받은 에셋이면 건너뛴다. 저장이 가져오기를 부르는지는 T0.1에서 확인.
- **TP-19 (새, 검토 L9·L10)** 알려진 한계로 문서화: 재생·Core의 여러 단계 동작(상점 제안 → 구매 등) 도중 표가 바뀌면 옛 값·새 값이 섞이거나 지운 줄 때문에 찾기 실패(F1)가 날 수 있다. 꼴 B SO는 잘못된 값이 산 객체에 바로 들어간다. Render 항목이 잘못되면 후보 DB가 실패해 InGame·View 반영도 막힌다(경고 문구에 적음).
- **TP-20 (검토 L3, TP-1 B로 정리)** `FieldTrajectoryLines.ReapplyColors`·`FieldKnockbackMarkers.ReapplyColors`·`FieldView.QueueRepaintAll`·`CombatCameraView`의 맞춤 식은 가벼운 다시 적용이 계속 쓰므로 남긴다. 걷는 것은 SO 쪽 신호와 출처 대조 장치, 세션의 `EditorApplication.update` 구독뿐이다(Tc.1·Tc.2).

## 3. Phase와 Task

### LR-0 착수 전 확인 (코드 변경 없음)

- T0.1 `ObjectChangeEvents`(6000.0.73): 재생 중 SO 인스펙터 수정·슬라이더 끌기·Undo·Redo·배열 크기 바꾸기가 `ChangeAssetObjectProperties`를 내는지, 객체 얻는 길, 저장이 `OnPostprocessAllAssets`를 부르는지(TP-18). 재생 확인이 필요하면 Ua로.
- T0.2 그룹 객체 `InGameDataBase`·`ViewDataBase`의 표 조회 속성과 선택 표(null 가능) 목록.
- T0.3 `Attach(root)` 몸통 나누기 자리(TP-8), `CombatEntryPresentation`·보드·배치·미룬 표시에 "끝난 상태로 시작"을 넣을 자리.
- T0.4 `CombatCameraView` 시점 상태(오프셋·크기·방위각)와 지금 `ApplyEditorSettings`의 맞춤 식, `Restore` 순서.
- T0.5 `CombatSelectionState`의 고른 유닛 읽기·다시 고르기.
- T0.6 줄 작성자: `CombatDeploymentPresentation`, `CanShowGuidance`, `CombatViewSystem.cs:823`.

### LR-a 데이터 층

새 파일 셋(파일 통째 `#if UNITY_EDITOR`, 자리 `DataBaseSystem/Editor/`, `.meta`는 Unity가 만듦):

- Ta.1 `DataBaseInputChanges.cs` — 감지. 변경 사건과 가져오기를 받아 대상 규칙 `IsDatabaseInput`(ScriptableObject, 형식 네임스페이스가 `ProjectL.Systems.DataBaseSystem.Data`로 시작)과 그룹 나누기(`.Data.InGame`/`.Data.View`/`.Data.Render`)로 "바뀐 그룹"과 시각만 남긴다. 저장 중복 건너뛰기(TP-18). `[InitializeOnLoad]` 구독(TP-17).
- Ta.2 `DataBaseTableSwap.cs` — 바꿔 끼우기(TP-6).
- Ta.3 `DataBaseLiveReload.cs` — 수명·판단·판 번호. `Begin(catalog, live, rebuild)`/`End()`. `EditorApplication.update`에서 바뀜이 있고 0.25초가 지나면: InGame·View·Render DB SO가 바뀌었으면 후보 DB를 만들어(예외면 경고 한 번, Render 원인 안내) 바꿔 끼우고, View 입력(카메라 SO 포함)이 바뀌었으면 `ViewRevision` +1. 콘솔 한 줄(다시 읽은 그룹·건너뛴 표).
- Ta.4 `GameBootstrap`: DB 생성 직후 `Begin`, 종료 정리에 `End`(각 `#if UNITY_EDITOR` 한 줄).
- Ua(사용자): `Unit_*` 공격력을 바꾸면 "다시 읽음" 한 줄·다음 전투 피해 바뀜·전투 View는 다시 세우지 않음. 잘못된 값은 경고 한 번·게임 계속. 슬라이더를 끄는 동안 다시 읽기는 멈춘 뒤 한 번. 저장해도 두 번 읽지 않음. 재생 다시 시작 때 겹침 없음.

### LR-b 전투 View 다시 세우기

- Tb.1 `CombatDisplayTables`에 만들어진 View 판 번호(에디터 전용 값), `CombatViewSystem.DataReload.cs`(partial)에 `CurrentDisplayTables()`(TP-11). `OnCombatSceneLoaded`·`Attach`가 부른다.
- Tb.2 정책: `CanShowGuidance` → 중립 이름(TP-10), 부르는 곳 고침.
- Tb.3 `Attach(root)` → `AttachCore(root, preparationInput, seed)` 나누기, 다시 세우기 입구 `AttachForRebuild(root, seed)`(로딩 준비 없음, TP-8).
- Tb.4 다시 세우기 `RebuildForDataReload()`(partial): 조건(TP-10·TP-11) → 데이터 미리 검사(TP-7) → seed 만들기(카메라 시점·고른 유닛, TP-9) → `Detach()` → `AttachForRebuild` → 실패면 옛 묶음으로 한 번 더(TP-16) → 고른 유닛 다시 고르기. Tick 맨 앞(결과 소비 전)에서 부른다.
- Tb.5 seed 값 `CombatDisplayRebuildSeed`(진입 끝난 상태·카메라 시점) — 계약 `ICombatSceneFactory.CreateDisplay`, `CombatSceneFactory`, `CombatSceneDisplayFactory.Create`, `CombatCameraFactory.Create`에 끝 선택 인자 하나(TP-13). 진입 연출 "끝난 상태로 시작" 갈래.
- Tb.6 `CombatCameraView` 시점 상태 읽기·되돌리기(새 설정 범위로 맞춤 — 지금 `ApplyEditorSettings`의 맞춤 식을 이 함수로 옮김).
- Ub(사용자): 전투 중 공격 연출 SO·연출 설정·유닛 외형 프리팹을 바꾸고 손을 멈추면 다시 세워짐(진입 연출 없음, 카메라 시점·고른 유닛 유지, 배치 국면이면 배치 UI 그대로, 입력 다시 붙음). 재생 중·적 턴·옵션 창 중에 고치면 끝난 뒤 세워짐. 다시 세울 때 끊김 시간(Profiler). 잘못된 재질 등 조립 때만 걸리는 값이면 경고 뒤 옛 값으로 다시 세워짐.

### LR-c 옛 실시간 신호 → 공통 판 번호 (Q-LR7 B)

- TP-1 B:
  - Tc.1 필드 색: `StageFieldViewData.EditorChanged`·`BindEditorOwner`·`_editorOwner`·`NotifyEditorChanged`·`IsSameEditorSource`, `StageFieldViewDataSO`의 바인딩 줄·`OnValidate` 걷기. `FieldView`는 SO 신호 대신 "새 설정 색 적용" 입구 하나만 갖고(지금 `OnConfigEdited` 몸통), 조정자의 partial 파일이 `ViewEditRevision`이 바뀐 프레임에(§7.2) 지금 필드 설정 표 값으로 그 입구를 부른다.
  - Tc.2 카메라: `CombatCameraSettingsSO._editorRevision`·`EditorRevision`·`OnValidate`, `CombatCameraSession`의 `EditorApplication.update` 구독 걷기. 세션은 `ViewEditRevision`이 바뀐 Tick에(§7.2) 바인딩의 에디터 전용 입구로 설정 값을 다시 읽어 시점에 적용한다(Tb.6과 같은 맞춤 식).
- Uc(사용자): 필드 색·카메라가 새 길로 끄는 동안 바로 바뀌는지(적 턴 포함), 카메라 SO만 바꾸면 다시 세우지 않는지, 필드 설정 SO를 바꾸면 색은 바로·쉴 때 한 번 다시 세우는지, 쓰지 않는 필드 설정 SO를 고쳐도 전투 필드 색이 안 바뀌는지.

### LR-d 문서·검토

- Td.1 설계 §12 구현 메모, 폴더 배치 안내, 반영 시점 안내(새 viewDocs 한 장 — 무엇이 언제 바뀌나, TP-3·TP-8 배경·TP-19 한계), CLAUDE.md 현재 상태 줄.
- Td.2 묶음 끝 검토(새 에이전트 하나, 7기준).
- 공유: 없음(TP-3). 다른 작업자 줄은 이름 바꾸기 한 곳(TP-10, LR-0 작성자 확인 뒤 우리 줄이 아니면 사용자에게 먼저 물음) 말고 고치지 않는다.

## 4. 커밋 묶음 (사용자)

- LR-a: 새 `.cs` 셋 + `.meta` + `GameBootstrap` 두 줄 — 한 커밋.
- LR-b·LR-c: 같은 커밋 권장(따로면 옛 길과 새 길이 겹치거나 실시간 반영이 잠깐 사라짐).

## 5. 위험과 대응

| 위험 | 대응 |
|---|---|
| 리플렉션 복사가 표 상태를 망가뜨림 | 표 48개 모두 생성자 채움뿐(검토 확인), 새 표가 상태를 가지면 TP-6 건너뛰기 |
| 다시 세우기가 연결 불변식을 깸 | 안정 구간에서만, 같은 Tick 안 동기, 기존 `Detach` 그대로, 로딩 준비 없는 입구 |
| 다시 세운 연결이 실패 | TP-7 데이터 미리 검사 + TP-16 옛 묶음으로 다시, 그래도 실패면 F1 |
| 쓸모없는 다시 세우기 | TP-15 View 입력이 바뀔 때만 |
| 끊김 | Ub에서 잼 |

## 7. 실행 기록

### 7.1 LR-0 착수 전 확인 완료 (2026-11-17 사용자 "그대로, LR-0 진행", 코드 변경 없음)

TP-2~TP-20은 그대로(사용자). 확인한 것:

- **T0.1 변경 사건 API(6000.0.73 문서 XML로 확인):**
  - `ObjectChangeEvents.changesPublished(ObjectChangeEventsHandler)`, `ObjectChangeKind.ChangeAssetObjectProperties`, `ObjectChangeEventStream.GetChangeAssetObjectPropertiesEvent(i, out args)`가 있다. 인자에는 `instanceId`·`guid`가 있고, 객체는 `EditorUtility.InstanceIDToObject`로 얻는다.
  - 문서 설명은 "메모리의 에셋 객체 속성이 바뀜, 예: `Undo.RecordObject`"다. 인스펙터 수정은 Undo를 남기므로 해당될 것으로 본다. 재생 중에도 나는지, 저장(Ctrl+S)이 `OnPostprocessAllAssets`를 부르는지는 **Ua에서 확인**한다(추정).
  - Enter Play Mode Options는 켜져 있고 값은 0이다(`ProjectSettings/EditorSettings.asset:27-28`). 0은 "도메인·씬 다시 읽기 둘 다 함"이라 재생마다 정적 값이 초기화된다.
  - 정적 초기화 선례는 `GameBootstrap.cs:138`의 `SubsystemRegistration`이다. `[InitializeOnLoad]` 선례는 에디터 어셈블리(`Tool/Editor`)뿐이다.
  - **TP-17 고침:** 사건 구독은 `[InitializeOnLoad]` 대신 `Begin`에서 한 번(중복 막음)·`End`에서 풀고, `SubsystemRegistration`에서 정적 값을 비운다. 런타임 어셈블리 안 `AssetPostprocessor` 파생 형식을 Unity가 찾는지도 Ua에서 확인한다.
- **T0.2 그룹 표 속성:**
  - `InGameDataBase` 속성 21개. 그중 선택 표(null 가능)는 `EnemyAiTuning`·`PlayerActiveSkills`·`CategoryTraitProgressions`·`TraitGrowthDefinitions`·`Enhancements` 다섯이다. `ArtifactBoardConfig`는 `DataBaseGroupSystem`도 같은 객체를 낸다.
  - `ViewDataBase` 속성 26개는 모두 필수다.
  - 속성에 없는 표는 `ViewStageTable` 하나다. 이 표는 파생 표 둘(`StageViewPropTable`·`StageEnvironmentVisualTable`의 `_viewStages`)만 참조한다. 파생 표의 필드를 복사하면 후보의 바탕 표를 가리키게 되어 값이 맞는다.
  - DB 밖에서 서비스 키로 표를 직접 꺼내는 곳은 없다. Render 그룹은 속성 셋이고 바꾸지 않는다(TP-12 그대로).
- **T0.3 `Attach` 나눌 자리·진입 끝난 상태:**
  - `Attach(root)`(`CombatViewSystem.cs:435-467`)는 앞부분(검사·배경 고르기·`CreateDisplay`)과 뒷부분(`CreateUnitPreparation` → `AttachCreated(…, preparation)`)으로 나뉜다. 다시 세우기 입구는 앞부분을 같이 쓰고 준비를 만들지 않은 채 `AttachCreated(…, preparation: null)`을 부르면 된다(`AttachCreated`는 null을 받음).
  - 보드 진입 `CombatBoardEntryPresentation`은 처음 단계가 `Phase.Complete`(enum 0)이고, `Prepare`를 불러야 대기 단계가 된다. 미룬 표시도 `PrepareDisplay`가 불릴 때만 미룬다. 그래서 **"끝난 상태" = `CombatEntryPresentation`이 보드의 `PrepareDisplay`·`Prepare`를 부르지 않음**이면 되고, 보드 파일·`CombatBoardEntryFactory`(현강님 소리 인자 줄 있음)는 고치지 않는다.
  - 배치 안내 `CombatDeploymentPresentation`은 `Prepare`가 대기 단계로 둔다. 다시 세울 때는 새 입구(가칭 `PrepareSettled`)가 준비 완료 단계로 둔다. 그러면 첫 `Render`가 배치 국면일 때 카드를 연다(`changed` 판단 그대로).
  - 고칠 파일은 `CombatEntryPresentation`(우리 59줄)·`CombatDeploymentPresentation`의 우리 줄(`Prepare` 옆 새 메서드)뿐이다. 현강님 14줄은 소리·카드 Tick이라 닿지 않는다.
- **T0.4 카메라 시점:**
  - `CombatCameraView`의 시점 값은 `_offset`(Vector2)·`_size`·`_yaw`이고, 보간 중인 값은 `_remainingKeyRotation`·`_rotationSpan`·`_rotationProgress`다.
  - `Restore`(`:345-`)가 셋을 0·처음 크기로 되돌리므로 그 전에 읽는다.
  - 새 설정 범위로 맞추는 식은 지금 `ApplyEditorSettings`(`:125-148`)의 오프셋·크기 맞춤과 `Place`다. 이 식을 함수 하나로 꺼내 가벼운 다시 적용(TP-1 B)과 다시 세운 뒤 되돌리기가 같이 부른다.
  - 카메라 파일 넷은 모두 우리 줄이다.
- **T0.5 고른 유닛:** 연결이 든 선택 읽기 `ICombatSelectionReader.SelectedEntityId`로 읽는다. 다시 세운 뒤 표시의 `ICombatUnitInspection.InspectUnit(entity)`로 다시 고른다. 다시 고르는 것은 그 유닛이 표시 사실에 있을 때만이다.
- **T0.6 줄 작성자(얕은 clone 아님, blame 그대로):**
  - **`CanShowGuidance`(`CombatInputPolicy.cs:55-63`)와 부르는 곳(`CombatViewSystem.cs:820-825`)은 호진님 튜토리얼 줄**이다(`[호진] 튜토리얼 업데이트`).
  - `CombatDeploymentPresentation` 현강님 14줄은 소리·카드 Tick이다. `CombatDisplayTables`에는 호진님 17줄·현강님 5줄이 있다. 판 번호 칸은 새 줄로만 더한다.
  - 나머지 고칠 파일(카메라 넷·`CombatEntryPresentation`·`CombatSceneFactory`·`CombatCameraFactory`)은 우리 줄이다.
  - `CombatSceneDisplayFactory`의 현강님 12줄은 이번에 닿지 않는 자리다(끝 선택 인자만 더함).
- **TP-10 결정 필요(Q-L0-1):** 안정 구간 식의 이름을 바꾸면 호진님 줄 둘(함수 이름·부르는 곳)을 고친다.
  - **A(권장):** 이름을 그대로 두고, 새 에디터 전용 함수가 `CanShowGuidance`를 부른다. 원본 식은 하나이고 호진님 줄은 무변경, 공유도 없다(TP-3과 맞음). 대신 이름이 "안내"라는 뜻으로 남으므로 새 함수 주석에 "안정 구간 식의 원본은 `CanShowGuidance`"를 적는다.
  - B: 중립 이름으로 바꾼다. 영역 안 줄이라 고칠 수는 있지만 호진님께 변경 정리를 넘겨야 한다.
  - **결정 A(2026-11-17 사용자 "A로, LR-a 진행").** TP-10은 이름을 바꾸지 않는다. LR-b의 에디터 전용 함수가 `CanShowGuidance`를 부르고, 주석에 원본 자리를 적는다.

### 7.2 LR-a 데이터 층 코드 완료 (2026-11-17 사용자 "A로, LR-a 진행", 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Ua 대기)

- **진행 중 결정 Q-LRa-1 = "둘로 나눔"(2026-11-17 사용자).** 계획 안에 서로 맞지 않는 줄이 있었다. TP-1 B는 "필드 색·카메라는 끄는 동안 바로, 다시 세우기와 같은 판 번호 하나", Ta.3은 "판 번호는 마지막 바뀜 0.25초 뒤에만 오름"이다. 그대로면 색·카메라가 손을 멈춘 뒤에야 바뀌고, 카메라 SO만 바꿔도 다시 세우기가 돈다. 그래서 판 번호를 둘로 나눴다(TP-1·TP-15 고침).
  - `DataBaseLiveReload.ViewEditRevision`: View 입력 SO(DB 밖 카메라 설정 포함)가 바뀐 에디터 프레임마다 1 오른다. 가벼운 다시 적용(LR-c, 필드 색·카메라)이 본다.
  - `DataBaseLiveReload.ViewRevision`: 0.25초 뒤 View 표를 바꿔 끼웠을 때만 1 오른다. 다시 세우기·`CurrentDisplayTables()`(LR-b)가 본다.
- **새 파일 셋(`Systems/DataBaseSystem/Editor/`, 파일 통째 `#if UNITY_EDITOR`, `.meta`는 Unity가 만듦):**
  - `DataBaseInputChanges.cs` — 감지. 그룹 열거 `DataBaseInputGroups`(InGame·View·Render, 카탈로그처럼 그룹 밖이면 All), 대상 규칙 `GroupOf`(ScriptableObject + 네임스페이스 `ProjectL.Systems.DataBaseSystem.Data` 아래), 속성 변경 사건(`ObjectChangeEvents`, `ChangeAssetObjectProperties`)·가져오기 받기, 저장 중복 건너뛰기(TP-18), 마지막 바뀜 시각, 지난번 뒤 바뀐 그룹. 가져오기 콜백 `DataBaseInputImportListener : AssetPostprocessor`도 이 파일 안에 둔다.
  - `DataBaseTableSwap.cs` — 바꿔 끼우기(TP-6). 그룹 형식이 직접 선언한 공개 인스턴스 속성 중 형식이 인터페이스인 것을 이름으로 짝짓는다. 구체 형식이 같으면 형식 계층의 인스턴스 필드를 모두 복사한다. 한쪽만 있거나 형식이 다르면 이름을 돌려준다.
  - `DataBaseLiveReload.cs` — 수명·판단·판 번호. `Begin(catalog, live, rebuild)`/`End()`, `EditorApplication.update` Tick, `ExitingPlayMode`에서 `End`, `SubsystemRegistration`에서 비우기(TP-17), 경고 한 번(Q-LR4 A), 콘솔 한 줄(다시 읽은 그룹·바꾼 표 수·처음 건너뛴 표).
- **`GameBootstrap` 새 줄 셋(모두 `#if UNITY_EDITOR`):** using 한 줄, DB 생성 직후 `DataBaseLiveReload.Begin(databaseCatalog, database, DataBaseFactory.Create)`, `ShutdownOnce`의 종료 플래그 뒤 `End()`. 다른 줄은 바꾸지 않았다.
- **계획에서 더 정한 것(사용자 확인 대상):**
  - P-a1 DB에 든 SO인지는 `EditorUtility.CollectDependencies(카탈로그)`로 메모리 참조를 따라 센다. 저장하지 않은 표 수정(새 항목 넣기)도 맞게 판단한다. 다시 세는 것은 처음 보는 SO가 나올 때뿐이고, 한 번 다시 읽을 때 많아야 한 번이다. DB를 다시 읽으면 "DB 밖" 기억을 비운다(그 사이 표에 넣었을 수 있어서). DB 밖 SO(카메라 설정 등)만 바뀌면 후보 DB를 만들지 않는다(TP-15).
  - P-a2 그룹별로 바꿔 끼운다. InGame SO만 바뀌면 InGame 표만, View SO만 바뀌면 View 표만, 카탈로그가 바뀌면 둘 다다. 후보 DB는 늘 통째로 만든다(부트와 같은 길).
  - P-a3 Render SO만 바뀌면 후보 DB를 만들지 않고 "Render는 다음 재생부터"를 한 번 알린다.
  - P-a4 에셋 삭제·이동·새 에셋은 받지 않는다. 산 표는 옛 값을 쓰고 다음 재생에 반영된다. 새 항목은 표 SO에 넣는 순간(표 SO 바뀜) 반영된다.
  - P-a5 `Begin`은 재생 중이 아니면 아무것도 하지 않는다(에디트 모드에서 Bootstrap을 만드는 경우).
  - P-a6 Tick 예외는 다시 읽기 한 번마다 `LogException` 한 번이다. 이때 산 표 일부만 새 값일 수 있다(다음 재생에서 모두 맞춰짐). 게임은 멈추지 않는다.
- **새로 적는 한계(TP-19에 더함):** 이번 재생에서 고치고 저장하지 않은 SO를 밖(git 등)에서 바꾸면, 그 가져오기를 저장으로 보고 건너뛴다. 재생 중 스크립트를 다시 컴파일하면 실시간 반영이 꺼진다(다음 재생부터 다시).
- **Ua(사용자, Unity):**
  1. 재생 중 `Unit_*` 공격력을 바꾸면 0.25초 뒤 콘솔에 "[DB 실시간 반영] 다시 읽음: InGame — 표 N개 바꿈." 한 줄이 나온다. 다음 전투부터 피해가 바뀐다(진행 중 전투는 Core가 복사한 옛 값, TP-2). 전투 화면은 다시 세우지 않는다.
  2. 부트 DB 검사에 걸리는 값(예: 유닛 두 개에 같은 키)을 넣으면 경고가 한 번 나오고 게임은 계속된다. 같은 잘못이면 다시 나오지 않는다. 고치면 "다시 읽음"이 나온다.
  3. 슬라이더를 끄는 동안에는 "다시 읽음"이 나오지 않고, 손을 멈추면 한 번만 나온다.
  4. 고친 SO를 저장(Ctrl+S)해도 "다시 읽음"이 두 번 나오지 않는다.
  5. 재생을 멈췄다 다시 시작해 한 번 고치면 한 줄만 나온다(구독 겹침 없음).
  6. 카메라 조작 설정 SO(`CombatCameraSettings_Default`)만 바꾸면 "다시 읽음"이 나오지 않는다.
  7. View SO(예: 전투 연출 설정)를 바꾸면 "다시 읽음: View"가 나온다. 화면은 아직 바뀌지 않는다(LR-b 전).
  8. Render SO(이펙트 표 등)를 바꾸면 "Render 입력은 재생 중 다시 읽지 않습니다"가 한 번 나온다.
  9. 재생 중 Undo·Redo도 다시 읽는다.
  10. DB SO 에셋을 우클릭 → Reimport하면 "다시 읽음"이 나온다(가져오기 길이 런타임 어셈블리에서 불리는지 확인).
  11. 재생 밖에서 SO를 고쳐도 아무 줄도 나오지 않는다.
- **Ua 문제 없음(2026-11-17 사용자 "Ua 문제 없음, LR-b").**

### 7.3 LR-b 전투 표시 다시 세우기 코드 완료 (2026-11-17 사용자 "Ua 문제 없음, LR-b", 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Ub 대기)

- **동작:** View 표를 바꿔 끼우면(`ViewRevision`이 오름), 입력이 쉬는 동안 같은 Tick 안에서 `Detach()` → 다시 연결한다.
  - 다시 연결은 로딩 준비를 만들지 않는다. 진입 연출(보드 상승·배치 안내·카드 등장)은 끝난 상태로 시작한다.
  - 카메라 시점(이동·줌·방위각)과 고른 유닛을 이어 받는다.
  - 새 표로 세우지 못하면 경고 뒤 옛 표로 한 번 더 세운다. 그것도 실패하면 오류 정지(F1)다. 다시 세우기 중 `Detach` 예외도 Tick 밖으로 던져 F1이다(TP-16).
  - 세운 뒤 콘솔에 "[CombatViewSystem] DB 실시간 반영: 전투 표시를 새 값으로 다시 세웠습니다." 한 줄을 남긴다.
- **새 파일 셋(`.meta`는 Unity가 만듦):**
  - `Combat/CombatViewSystem.DataReload.cs` — 파일 통째 `#if UNITY_EDITOR`. 조정자의 에디터 전용 부분이다.
    - 표 묶음 새로 만들기, 쉴 때 판단, 카메라 설정 미리 검사, 다시 세우기, 옛 표로 다시, 고른 유닛 다시 고르기를 맡는다.
  - `Combat/Display/CombatDisplayRebuildSeed.cs` — 다시 세우기 값(카메라 시점)이다. 있으면 진입이 끝난 상태로 시작한다. 빌드에도 형식은 남지만 늘 null이다(TP-13).
  - `Combat/Presentation/Cameras/CombatCameraViewState.cs` — 카메라 시점 값이다(오프셋·크기·방위각·줌아웃 끝이었는지).
- **바꾼 파일:**
  - `CombatViewSystem.cs` — `partial`로 바꿨다. 부분 메서드 선언 셋(`KeepViewQueryForDataReload`·`SyncDisplayTablesWithDataReload`·`RebuildForDataReload`)을 두고 `InitData`·Tick 맨 앞·씬 로드·연결에서 부른다.
    - `Attach(root)` → `AttachCore(root, rebuild)`로 나눴다. 다시 세우기면 선택 유닛 준비를 만들지 않는다.
  - `CombatDisplayTables.cs` — 새 줄만 더했다: `#if UNITY_EDITOR` 판 번호 칸 `BuiltViewRevision`, 생성자 맨 앞에서 그때 판 번호를 찍는다.
  - `Display/ICombatBattleDisplay.cs` — 에디터 전용 멤버 `TryReadCameraView`를 더했다. `CombatSceneDisplay.cs`가 구현한다.
  - `Display/ICombatSceneFactory.cs`·`Factory/.../CombatSceneFactory.cs`·`CombatSceneDisplayFactory.cs` — 끝 선택 인자 `rebuild` 하나를 더했다.
    - 조립이 `cameraSession.Begin(rebuild?.CameraView)`를 부르고, 다시 세우기면 진입 연출에 `StartSettled()`를 건다.
  - `Presentation/Entry/CombatEntryPresentation.cs` — `StartSettled`를 더했다. 끝난 상태면 보드 준비 둘을 부르지 않고 배치 안내만 `PrepareSettled`로 둔다.
  - `Presentation/Entry/CombatDeploymentPresentation.cs` — `PrepareSettled`(준비 완료로 시작)를 더했다. 첫 그리기가 지금 국면대로 카드를 연다.
  - `Presentation/Cameras/CombatCameraView.cs` — 시점 읽기 `TryReadState`·되돌리기 `RestoreState`를 더했다. 맞춤 식은 `FitView` 하나로 꺼내 지금 `ApplyEditorSettings`도 부르게 했다(동작 같음, Tb.6).
  - `Presentation/Cameras/CombatCameraSession.cs` — `TryReadView`를 더하고, `Begin(restore = null)`이 되돌릴 시점을 받게 했다.
  - `Input/CombatSceneInput.cs` — `HasForegroundPreview` 한 줄을 더했다(입력 기능 묶음의 값을 그대로 냄).
- **계획과 다른 점(사용자 확인 대상):**
  - D-b1 판 번호는 `ViewRevision`이다(Q-LRa-1 "둘로 나눔"). 가벼운 적용 쪽 `ViewEditRevision`은 LR-c가 쓴다.
  - D-b2 연결이 따로 표 묶음을 기억하지 않는다(TP-11의 "연결은 연결 때 받은 묶음을 기억"을 바꿈). 묶음은 연결을 만들기 직전(씬 로드·연결·다시 세우기)에만 바꾸므로, "묶음이 지금 판보다 낡음"이 곧 "연결이 낡은 표로 세워짐"이다. 부분 파일 머리말에 불변식으로 적었다.
  - D-b3 다시 세우기 입구 `AttachForRebuild`를 따로 두지 않았다. 부분 파일이 `AttachCore(root, rebuild)`를 바로 부른다.
  - D-b4 카메라 시점은 `CombatCameraFactory.Create`가 아니라 `CombatCameraSession.Begin(restore)`로 넘긴다. 시점은 시작할 때 맞추는 값이라서다. 카메라 Factory 서명과 특성 확인 조립은 바뀌지 않는다.
  - D-b5 본 파일에는 `#if`가 하나도 없다(TP-13의 "Tick 한 줄만 `#if`"보다 줄임). C# 부분 메서드는 구현이 없으면(빌드) 부르는 줄도 컴파일러가 지운다.
  - D-b6 진입 연출의 "끝난 상태"는 생성 인자가 아니라 만든 뒤 부르는 `StartSettled()`로 건다. 진입 연출을 만드는 줄(`CombatSceneDisplayFactory.cs:176`)이 현강님 줄이라 그 줄을 바꾸지 않으려는 것이다. 다른 작업자 줄은 바꾸지 않았다.
  - D-b7 카메라 설정 미리 검사가 실패하면 그 판에서는 세우지 않고 경고를 한 번 낸다. 쉴 때마다 다시 검사해, 설정을 고치면 다시 세운다.
  - D-b8 고른 유닛은 정보 선택(`SelectedEntityId`) 하나를 `InspectUnit`으로 다시 고른다. 선택 원본이 하나라 행위자 선택도 같이 돌아온다. 없는 유닛이면 선택 검사가 비운다.
- **알려진 한계(TP-19에 더함):** 휠 줌 애니메이션(설정 `ZoomSeconds`) 도중에 다시 세우면, 새 카메라 연결이 움직이는 중인 렌즈 값을 기준값으로 읽을 수 있다. 줌 끝값이 처음 렌즈와 같을 때만 그렇다(되돌림이 0초 효과를 내지 않음). 그러면 씬을 나갈 때 렌즈가 처음 값과 조금 다를 수 있다. SO를 고친 뒤 0.25초가 지나야 세우므로, 게임 화면에서 휠을 굴리는 중에는 거의 생기지 않는다.
- **Ub(사용자, Unity):**
  1. 전투 중(배치 또는 플레이어 턴, 아무것도 안 들고 있을 때) 전투 연출 설정 SO 값을 바꾸고 손을 멈추면 콘솔에 "다시 세웠습니다" 한 줄이 나온다. 다음 공격·피격부터 새 값으로 보인다.
  2. 유닛 외형 SO의 프리팹이나 크기를 바꾸면 다시 세운 뒤 필드 유닛이 새 외형으로 보인다.
  3. 다시 세울 때 보드 상승·배치 안내·카드 등장 연출이 다시 나오지 않는다.
  4. 카메라 이동·줌·회전한 시점이 그대로 남는다.
  5. 고른 유닛이 그대로 골라져 있고, 정보창·이동 범위가 다시 보인다.
  6. 배치 국면이면 카드 UI가 그대로 열려 있고, 다시 세운 뒤 카드 끌기·배치가 된다. 전투 국면이면 이동·공격·턴 종료가 된다.
  7. 결과 재생 중·적 턴·끄는 중(카드·경로·공격 조준)에 SO를 고치면 그동안 세우지 않고, 끝나고 쉴 때 한 번 세운다.
  8. InGame SO만(예: 유닛 공격력) 바꾸면 다시 세우지 않는다.
  9. 조립 때만 걸리는 잘못된 값을 넣으면 경고 뒤 옛 값으로 다시 세워지고 게임이 계속된다. 다만 꼴 B 표(SO가 든 객체를 그대로 내는 표, 예: 필드 설정 `StageFieldViewData`)는 옛 묶음도 같은 객체라 옛 값으로도 실패해 오류 정지가 된다(TP-19 꼴 B 한계, 예: 필드 채우기 재질을 셰이더 속성이 없는 재질로).
  10. 다시 세울 때 끊기는 시간(Profiler, 가능하면).
  11. 튜토리얼 전투(1-1)에서 SO를 고쳐도 튜토리얼 진행이 깨지지 않는다(안내가 뜰 수 있는 구간에서 세우므로 확인 필요).
  12. 씬을 나갔다 다시 들어와도(다음 전투) 새 값이 그대로 쓰인다.
- **Ub 문제 없음(2026-11-17 사용자 "Ub 문제 없음, LR-c").**

### 7.4 LR-c 옛 실시간 신호 → 공통 판 번호 코드 완료 (2026-11-17 사용자 "Ub 문제 없음, LR-c", 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Uc 대기)

- **동작:** 필드 색과 카메라 조작 설정은 SO 쪽 신호 대신 `DataBaseLiveReload.ViewEditRevision` 하나로 바로 반영한다(TP-1 B, Q-LR7 B).
  - 조정자 Tick 맨 앞의 부분 메서드 `TickDataReload`가 처리한다. View 입력이 바뀐 프레임이면 가벼운 다시 적용을 하고(끄는 동안·적 턴에도), 그 뒤 다시 세우기 조건을 본다(LR-b 그대로).
  - 가벼운 다시 적용은 표시의 에디터 전용 입구 `ApplyEditedSettings(지금 필드 설정 표의 설정)` 하나다. 필드 색(`FieldView.ApplyEditedColors`)과 카메라(`CombatCameraSession.ApplyEditedSettings`) 두 자리만 맞춘다.
- **걷은 것:**
  - 필드 색: `StageFieldViewData.EditorChanged`·`_editorOwner`·`BindEditorOwner`·`NotifyEditorChanged`·`IsSameEditorSource`, `StageFieldViewDataSO`의 `GetData` 안 바인딩 줄·`OnValidate`, `FieldView`의 구독 장치(`_listeningToConfigEdits`·`_editedConfig`·`ListenToConfigEdits`와 부르는 줄 셋·`OnConfigEdited`).
  - 카메라: `CombatCameraSettingsSO`의 `_editorRevision`·`EditorRevision`·`OnValidate`, `CombatCameraSession`의 `EditorApplication.update` 구독·`WatchEditorSettings`·`RefreshEditorSettings`.
  - 걷은 줄은 모두 우리 줄(FC·CC)이다. 다른 작업자 줄은 바꾸지 않았다.
- **바꾸거나 더한 것:**
  - `FieldView.ApplyEditedColors(current)` — 옛 `OnConfigEdited`의 본문만 남겼다(팔레트·칸 전체·궤적·넉백 화살표 색). 출처 대조는 없다. 지금 필드 설정 표가 든 설정을 받으므로, 쓰지 않는 필드 설정 SO를 고쳐도 색이 같다.
  - `CombatFieldDisplay.ApplyEditedColors`, `CombatSceneDisplay.ApplyEditedSettings`, 표시 계약 `ICombatBattleDisplay.ApplyEditedSettings` — 모두 `#if UNITY_EDITOR`.
  - `CombatCameraSession.BindEditorSettings(settings)`(옛 `WatchEditorSettings`, `CombatCameraFactory` 한 줄) — `ApplyEditedSettings()`는 설정 SO의 Unity 바뀜 횟수(`EditorUtility.GetDirtyCount`)가 지난 적용 뒤 바뀌었을 때만 `ApplyEditorSettings`(맞춤 식 `FitView`)를 부른다.
  - `CombatViewSystem.cs` — 부분 메서드 이름을 `RebuildForDataReload` → `TickDataReload`로 바꿨다(가벼운 적용 + 다시 세우기). 부분 파일에 `_appliedEditRevision`·`ApplyEditedSettingsForDataReload`를 더했다.
- **계획과 다른 점(사용자 확인 대상):**
  - D-c1 카메라 다시 적용은 "View 입력이 바뀐 프레임" ∧ "카메라 설정 SO의 바뀜 횟수가 바뀜"일 때만 한다. 다른 View SO만 끄는 동안 카메라를 프레임마다 다시 구성하지 않게 하려는 것이다(옛 SO 쪽 신호 대신 Unity의 바뀜 횟수를 씀).
  - D-c2 필드 색은 View 입력이 바뀐 프레임마다 다시 넣는다(출처 대조 없음). 다른 View SO를 끄는 동안에도 같은 색을 다시 넣는다. GridOutline은 바뀐 색만 다시 그려 화면 변화와 할당이 없다. CellPrefab 모드는 칸 색을 다시 칠한다(편집하는 동안만).
  - D-c3 가벼운 다시 적용은 게임 Tick에서 한다. Unity 일시정지(Pause) 중에는 바뀌지 않고, 다시 재생하거나 한 프레임 넘길 때 바뀐다(옛 필드 색·카메라는 일시정지 중에도 바뀌었음).
- **알려진 한계·보고:**
  - Unity가 인스펙터 수정 때 SO 안 설정 객체를 새로 만들어 끼우는 경우(필드 색 설계 FC 검토 L1, U-0 미확인)에는, 끄는 동안 필드 색이 바뀌지 않을 수 있다. 그때는 손을 멈추고 0.25초 뒤 표를 바꿔 끼운 다음 프레임에 바뀐다. 옛 길은 SO가 지금 객체를 넘겨 이 경우도 받았다. Uc에서 확인한다.
  - 특성 확인 씬(`TraitActivationPreview`)은 실시간 반영을 걸지 않는다(TP-12). 그래서 그 씬의 필드 색·카메라 실시간 반영은 이제 없다.
- **Uc(사용자, Unity):**
  1. 전투 중 필드 설정 SO의 색을 끄는 동안 필드 칸 색·궤적·넉백 화살표 색이 바로 바뀐다. 적 턴 중에도 바뀐다. 끄는 동안 안 바뀌고 손을 멈춘 뒤에만 바뀌면 위 한계이니 알려 주세요.
  2. 손을 멈추면 "다시 세웠습니다" 한 줄이 나오고(쉴 때), 그 뒤에도 색이 그대로다.
  3. 카메라 조작 설정 SO 값(이동 속도·줌 범위 등)을 바꾸면 바로 반영되고, "다시 읽음"·"다시 세웠습니다"가 나오지 않는다.
  4. 다른 View SO(예: 연출 설정)를 끄는 동안 카메라가 튀거나 움직이지 않는다.
  5. 쓰지 않는 필드 설정 SO를 고쳐도 전투 필드 색이 바뀌지 않는다.
  6. 일시정지 중 고친 값은 다시 재생하면 바로 보인다.
  7. 재생 밖에서 SO를 고쳐도 아무 일도 없다(옛 `OnValidate` 경고·예외가 없어야 함).
- **Uc 문제 없음(2026-11-17 사용자 "Uc 문제 없음, LR-d").** 끄는 동안 필드 색이 늦는 한계는 드러나지 않았다(Unity가 SO 안 설정 객체를 다시 쓰는 것으로 봄 — 추정).

### 7.5 LR-d 문서·묶음 끝 7기준 검토 (2026-11-17 사용자 "Uc 문제 없음, LR-d", 코드 변경 없음)

- **문서:**
  - 설계 §12 구현 메모.
  - 폴더 배치 안내: 새 형식 셋의 자리, §2 규칙 "조정자에 에디터 전용 코드를 더할 때".
  - 새 반영 시점 안내 [db-so-live-reload-guide](../viewDocs/db-so-live-reload-guide.md).
  - CLAUDE.md 현재 상태 줄.
  - 공유 메모는 없다(TP-3, Q-LR5 A).
- **묶음 끝 검토(새 에이전트 하나, 읽기 전용, 7기준): 약 9.36.**
  - 기준별: SSOT 8.75 · SOLID 9.25 · FW 9.75 · 독립성 9.0 · 캡슐화 9.75 · C#/Unity 9.5 · If/Tick 9.5.
  - 컴파일 오류 후보 0. API 이름은 6000.0.73 문서 XML로 대조했다.
  - 높음 0, 중간 2, 낮음 12. 리플렉션 바꿔 끼우기(Q-LR2 A)와 사용자가 받아들인 한계는 감점하지 않았다.
  - M1·M2·L2는 이 세션이 코드로 다시 확인했다.
  - **M1 (중간, SSOT)** "옛 값으로 다시 세우기"가 실제로는 대부분 새 값이다.
    - 표 묶음 `CombatDisplayTables`는 표 9개(`Units`·`Traits`·`StageProps`·`Objects`·`Terrains`·`Environments`·`Items`·`Categories`·`PlayerSkills`)와 그것을 든 `SoundPresets`·`CueSources`를 **산 표 참조**로 든다. 그 안은 다시 세우기 전에 이미 바뀌었다.
    - 그래서 옛 묶음으로 돌아가는 것은 꼴 A 설정(낙석·하붑 등)·상태 줄 표 정도다.
    - 외형 표 값 때문에 조립 때만 생기는 실패는 두 번째 시도도 실패해 F1이다(Q-LR4 A "게임 계속"과 다름).
    - 권장: (a) 문서·경고 문구만 사실대로 고치기. (b) 진짜 되돌리기 — 표 바꿔 끼우기가 바꾸기 전 값을 기록으로 돌려주고, 다시 세우기가 실패하면 View 표를 되돌린 뒤 옛 묶음으로 세운다.
  - **M2 (중간, 독립성)** 후보 DB 생성이 실패하면, 그동안 모은 바뀐 그룹을 버린다.
    - 예: 잘못된 View SO 때문에 실패하는 동안 고친 InGame SO는, View를 고쳐 다시 읽어도 반영되지 않는다(콘솔에는 "다시 읽음: View"만 나옴).
    - Render 항목이 잘못된 동안의 수정도 모두 사라진다. Render를 고치면 Render만 바뀐 것이라 다시 시도하지 않는다.
    - 권장: 실패한 그룹을 기억했다가 다음 다시 읽기에 합치기(5줄 안팎).
  - **낮음:**
    - L1 "줌아웃 끝" 판정이 두 곳이다(`CombatCameraView`).
    - L2 카탈로그 에셋이 Framework 형식(`ProjectL.Framework.DataBase.DatabaseCatalogSO`)이라 감지에서 빠진다. 그래서 `All` 갈래 주석과 P-a2 "카탈로그가 바뀌면 둘 다"가 실제와 다르다.
    - L3 표시 계약에 에디터 전용 멤버 둘이 있다(ISP).
    - L4 표 묶음 생성자가 에디터 정적 값을 읽는다.
    - L5 조정자 부분 파일이 약 230줄이다(TP-13 선택의 결과).
    - L6 Framework 수명 밖에서 표 안을 바꾼다(에디터 전용이라 계약 위반 아님).
    - L7 빌드에 다시 세우기 전용 코드(`CombatCameraViewState`·카메라 읽기/되돌리기·`StartSettled`·`PrepareSettled`·`HasForegroundPreview`)가 남는다. 동작에는 영향이 없다.
    - L8 "표는 생성자에서 채우기만 한다"는 전제를 지키는 장치가 없다.
    - L9 다시 읽은 뒤 `_outside`를 비워, DB 밖 SO(카메라)를 고칠 때마다 `CollectDependencies`로 다시 센다.
    - L10 카메라 설정이 잘못된 동안, 표가 낡고 쉬는 Tick마다 `CreateData()`를 부른다.
    - L11 겹치거나 닿지 않는 검사 셋이 있다.
    - L12 `CombatSoundPresets`의 "재생 중 바꾸면 다음 재생부터" 주석이 낡았다.
  - **참고(감점 안 함):**
    - 쉴 때 판단에 카메라 가운데 버튼 끌기·Z/C 회전 보간이 들어 있지 않다(끄는 도중 다시 세우면 끌기 기준점이 버려질 수 있음, 추정).
    - 카메라 SO를 Reimport·git으로 바꾸면 바뀜 횟수가 그대로라 가벼운 적용이 맞추지 않을 수 있다(추정).
  - **권장 반영 순서:** M2 → M1 → L2 → L10 → L1·L12 → L9. 예상: M2와 M1 문서 정정이면 약 9.57, L9까지면 약 9.7.
  - **반영 결정(2026-11-17 사용자 "권장대로 반영"): M2, M1 (b) 진짜 되돌리기, L2, L10, L1, L12, L9.** 실행은 §7.6.

### 7.6 검토 권장 반영 (2026-11-17 사용자 "권장대로 반영", 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Ud 대기)

- **M2 실패한 그룹 다시 시도** — `DataBaseLiveReload`의 세션.
  - 후보 DB를 만들지 못하면 그 그룹을 `_retryGroups`에 기억한다. 다음 다시 읽기에서 이번 바뀜과 합치고, 성공하면 비운다.
  - 잘못된 값을 고치는 바뀜이 Render뿐이어도, 그동안 고친 InGame·View가 함께 반영된다.
  - DB 밖 SO(카메라)만 바뀐 때는 다시 시도하지 않는다. 그 바뀜은 DB와 무관해서다.
- **M1 진짜 되돌리기:**
  - `DataBaseTableSwap.Undo`(바꾸기 전 값의 기록)를 더했다. `Swap(…, undo)`이 필드마다 바꾸기 전 값을 적는다.
  - 세션은 View 표를 바꿔 끼울 때마다 마지막 기록 하나를 갖는다.
  - 새 입구 `DataBaseLiveReload.TryRevertLastViewSwap()`이 그 기록으로 View 표를 되돌린다. 한 번만 쓰고, 판 번호는 그대로 둔다.
  - 전투 부분 파일은 새 값으로 다시 세우기가 실패하면 먼저 이것을 부른 뒤 옛 묶음으로 다시 세운다. 경고 문구에 "View 표를 고치기 전 값으로 되돌리고"를 더했다.
  - 되돌리는 것은 마지막 한 번의 바꿔 끼우기뿐이다. 꼴 B 표는 되돌려도 같은 객체라 옛 값이 아니다(TP-19 그대로).
  - 그 SO는 잘못된 값 그대로이므로, 다시 고치면 새로 다시 읽고 다시 세우기를 시도한다.
- **L2** 감지 규칙 `GroupOf`가 카탈로그 형식(`DatabaseCatalogSO`, Framework)이면 모든 그룹으로 친다. `All` 주석도 고쳤다.
- **L10** 카메라 설정 미리 검사가 실패하면 그 SO와 Unity 바뀜 횟수를 기억한다. 그 SO가 다시 바뀔 때까지 `CreateData()`를 되풀이하지 않는다.
- **L1** `CombatCameraView.IsFullyZoomedOut` 하나로 합쳤다(설정 다시 적용·시점 읽기가 부름).
- **L12** `CombatSoundPresets` 주석 둘: 보관 수명은 전투 표 묶음과 같다. 반영은 에디터 실시간 반영이 묶음을 새로 만드는 때(다시 세우기·다음 전투 진입)부터다.
- **L9는 하지 않았다 → 지금대로 둠(2026-11-17 사용자 "둬도 문제는 없는 거 아닌가? 그냥 둬").** 지금 동작은 맞고, 비용만 조금 든다(DB를 다시 읽은 뒤 DB 밖 SO를 처음 고칠 때 0.25초 뒤 카탈로그 전체를 한 번 다시 셈).
  - 권장했던 고침("DB 밖 SO 기억은 표·그룹 SO가 바뀐 때만 비움")은 틀린 경우가 있다. 항목 SO나 그 아래 부품 SO(공격 연출 → 투사체 부품 등)를 고쳐 새 SO를 참조하게 해도, 그 새 SO는 계속 "DB 밖"으로 남는다. 그러면 그 SO를 고쳐도 다음 재생까지 반영되지 않는다.
  - 대안: "DB 밖" 기억은 그대로 두고, 판단할 때 그 사이 바뀐 DB 안 SO들의 참조만 따라가 다시 센다. 새 참조는 반드시 바뀐 DB 안 SO에서 생기기 때문이다. 카탈로그 전체를 다시 세지 않는다.
  - 다른 안: 지금대로 둔다. DB를 다시 읽은 뒤 DB 밖 SO를 처음 고칠 때 카탈로그 전체를 한 번 다시 센다. 0.25초 뒤 한 번이고, 끄는 동안 매 프레임은 아니다.
- **문서:** 반영 시점 안내 §2 콘솔 줄 둘·§4 실패·§5 꼴 B, 설계 §12.1·§12.2·§12.3.
- **바뀐 파일:**
  - `DataBaseTableSwap.cs`·`DataBaseLiveReload.cs`·`DataBaseInputChanges.cs`
  - `CombatViewSystem.DataReload.cs`
  - `CombatCameraView.cs`
  - `CombatSoundPresets.cs`(주석)
  - 다른 작업자 줄은 없다.
- **Ud(사용자, Unity):**
  1. 잘못된 View SO 값으로 다시 읽기가 실패하는 동안 InGame SO(유닛 공격력)를 고친다. 그다음 View SO를 바로잡으면 "다시 읽음: InGame·View"가 나오고, 공격력도 반영된다.
  2. Render 항목을 잘못 넣은 채 InGame SO를 고친 뒤 Render를 고치면, "다시 읽음"에 InGame이 나온다.
  3. 조립 때만 걸리는 잘못된 외형 값(DB 검사는 통과하지만 전투 조립·첫 그리기에서 예외가 나는 값. 꼴 B 필드 설정은 제외 — 마땅한 예가 없으면 건너뛰어도 됨)을 넣고 쉬면, "View 표를 고치기 전 값으로 되돌리고 옛 값으로 다시 세웁니다" 경고가 나오고 게임이 계속된다(F1 아님). 다시 고치면 다시 세운다.
  4. 카메라 조작 설정 값을 검사에 걸리게 넣은 동안 콘솔 경고가 한 번만 나오고, 그 SO를 고치면 다시 검사한다.
  5. 카탈로그 에셋(`DatabaseCatalogSO`)의 그룹 칸을 다시 넣으면 "다시 읽음: InGame·View"가 나온다.
  6. Uc까지의 동작(필드 색·카메라 바로, 다시 세우기, 줌아웃 끝 유지)이 그대로다.
- **Ud 문제 없음(2026-11-17 사용자). DB SO 실시간 반영 작업(LR-0~LR-d·검토 반영) 끝 — 남은 것은 사용자 커밋.**

## 6. 7기준 검토 1차 (2026-11-17, 새 에이전트 하나, 읽기 전용)

- 점수(1판 그대로 구현했을 때): SSOT 7.5 · SOLID 7.5 · FW 7.5 · 독립성 7.0 · 캡슐화 6.5 · C#/Unity 7.0 · If/Tick 7.5 = **평균 약 7.2**.
- 권장 보완을 모두 반영했을 때 예상: SSOT 9.0 · SOLID 8.5 · FW 8.0(리플렉션은 남음) · 독립성 8.0 · 캡슐화 7.5 · C#/Unity 8.5 · If/Tick 9.0 = **약 8.4**(알려진 문제 기준).
- 높음 둘(코드로 다시 확인함):
  - H1 미리 검사가 산 연결 때문에 늘 실패 → TP-7.
  - H2 `Attach(root)`가 로딩 밖에서 끝나지 않는 준비를 만들어 입력이 안 붙음 → TP-8.
- 중간 넷:
  - M1 "쉴 때" 식이 적 턴·후처리·Layer를 보장 못함 → TP-10.
  - M2 연결 실패면 게임이 멈춤 → TP-16.
  - M3 쓸모없는 다시 세우기(InGame SO·카메라 SO) → TP-15.
  - M4 본 판 번호 두 곳 → TP-11.
- 낮음 열둘:
  - L1 `Reloaded` 받는 곳 없음 → TP-15.
  - L2 저장 때 두 번 다시 읽기 → TP-18.
  - L3 죽는 코드 목록 → TP-20.
  - L4 특성 확인 씬 카메라도 잃음 → TP-12.
  - L5 서명·`#if` 정리 → TP-13.
  - L6 반대 쪽 선택 표 → TP-6.
  - L7 정적 수명 → TP-17.
  - L8 배경은 다시 세우지 않음 → TP-8 문서.
  - L9 동작 도중 바뀜 → TP-19.
  - L10 Render 실패가 막음 → TP-19.
  - L11 Detach 예외 → TP-16.
  - L12 카메라 보간 → TP-9.
- 계획 §1 사실 틀린 것 다섯(로딩 준비·안정 식 줄·계약 한 겹·작성자·Detach 줄)과 설계의 카메라 SO 오류 하나 → §1과 설계에서 고침.
- TP-1 의견: 구조로는 찬성. 다만 사용자가 기준으로 든 필드 색·카메라가 느려져 Q-LR1과 충돌하므로 명시 확인이 필요하다. 거절되면 같은 판 번호를 보는 가벼운 다시 적용 한 곳(필드 팔레트·카메라 시점의 `Apply(settings)`)으로 제한하라 → TP-1 B로 권장안을 바꿈.
