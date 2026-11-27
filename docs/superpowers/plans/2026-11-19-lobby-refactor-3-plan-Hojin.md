# 로비 리팩토링 3차 계획

- 작성자: 호진(이호진)
- 상태: R3-a~R3-d 완료(2026-11-19, Ua·Ub·Uc 문제 없음 — 사용자, §10). 커밋 전이다. Codex 정적 검수는 사용자 요청 대기(§10.4). TP-1~TP-7 그대로(사용자 "그대로, R3-a 진행").
- 설계: [로비 리팩토링 3차 설계](../specs/2026-11-19-lobby-refactor-3-design-Hojin.md) LR3-1~LR3-10.
- 결정(2026-11-19 사용자 "권장안대로, 계획 써줘"): Q-LR3-1~Q-LR3-4 모두 A.
  - 메인 모델 검사는 쓰는 순간 하나로 옮긴다.
  - 조립을 Initialize로 옮기는 것은 스테이지 맵에도 함께 한다.
  - 외부에서 숨겨진 팝업은 UISystem에도 닫았다고 알린다.
  - P3·P4·P5는 Profiler 기록을 본 뒤 정한다.
- 범위: 호진 줄만 고친다. 설계 §5(Core·그래픽·현강님·걸침)는 넣지 않는다.

## 0 진행 규칙

- Phase가 끝날 때마다 멈추고 보고한다. 다음 Phase는 사용자 지시 뒤에 시작한다.
- 새 시험 코드는 만들지 않고, MSBuild도 돌리지 않는다. 보고에는 "컴파일 미확인"을 적는다. 컴파일과 재생 확인은 사용자가 Unity에서 한다.
- 깨진 기존 시험이 있으면 호출만 맞춘다(호진 작업 규칙). 지금 저장소에 로비 시험 참조가 있는지는 Phase마다 grep으로 확인한다.
- 커밋과 push는 사용자가 한다.
- 작업 트리의 FMOD 캐시 두 파일(`New Fmod Event Catalog.asset`, `FMODStudioCache.asset`)은 이번 작업과 무관하므로 건드리지 않는다.
- 다른 작업자 줄은 내용을 바꾸지 않는다. 자리만 옮겨지는 줄은 §8에 적는다.

## 1 기준 판

- HEAD `82c33f3fe`(브랜치 `feature/Hojin/11_03_StageSelect`).
- 착수 직전에 원격과 비교한다. 받을 커밋에 이 계획의 고칠 파일이 들어 있으면, 먼저 사용자에게 알린다.
- `StageMapViewSystem.cs`는 스테이지 선택 리팩토링 계획(`2026-11-09-stage-select-refactor-plan-Hojin.md`, SR-c는 지시 대기)도 다룬다. R3-a 착수 전에 그 계획에 커밋 전 변경이 없는지 확인한다.

## 2 Phase R3-a — 서비스 연결 (LR3-1, 스테이지 맵 포함)

### Task

**a.1 `LobbyViewSystem`: 단계 나누기**
- `InitData`는 지금처럼 View DB 조회를 보관한다.
- `PostBindService`는 루트 Reader(`ISystemServiceStoreReader`)를 필드에 보관만 한다. 지금 하는 "InitData 뒤인가" 검사(`:65-66`)는 지운다.
- `Initialize`는 다음 순서로 한다.
  1. View DB 조회와 Reader가 둘 다 있는지 확인한다. 없으면 예외를 던진다(TP-2).
  2. 새 private 함수 `Compose`로 묶음을 만든다.
  3. 지금처럼 씬 노드 둘을 등록한다.
  4. View DB 조회와 Reader 필드를 비운다.

**a.2 `LobbyViewSystem.Compose`: 하위 묶음 직접 만들기**
- 지금 `PostBindService` 본문(`:67-103`)을 옮긴다.
- 하위 묶음 넷을 이름 있는 인자로 직접 만든다.
  - `LobbySceneServices`
  - `LobbyInputServices`
  - `LobbyDeckServices`
  - `ArtifactPopupServices`: 아티팩트 정지 대리자는 `() => progress.Read().IsArtifactStopped`이고, 지역 변수 `progress`만 붙잡는다.
- 지금 `LobbyViewServices.cs:60-61`에 있는 주석 둘(M-03·M-06)은 `ArtifactPopupServices`를 만드는 줄 옆으로 옮긴다.
- 메인 후보 조회 대리자(`RunStart.ReadMainOptions`)와 초상화 연결은 자리만 옮긴다(설계 §5 C1).

**a.3 `LobbyViewServices`: 받는 것을 줄이기**
- 생성자는 하위 묶음 넷(`scene`, `input`, `deck`, `artifact`)과 공용 값(`departure`, `text`, `layers`, `audio`, `readMainOptions`, `bindMainPortrait`)만 받는다.
- 지금 하는 하위 묶음 생성, `artifactVisuals`·`progress` 검사, `UI` 속성을 지운다.
- `audio` 인자와 `Audio` 속성 줄(현강님)은 내용을 그대로 둔다.

**a.4 `StageMapViewSystem`: 같은 꼴로 바꾸기**
- `PostBindService`는 Reader를 보관만 한다.
- `Initialize`가 새 `Compose`(지금 `:81-139` 본문)를 부른 뒤 노드 셋을 등록한다.
- `:124`의 현강님 줄은 내용 그대로 옮긴다.

**a.5 다른 호출처 확인**
- `new LobbyViewServices(`와 `LobbyViewServices.UI`를 grep한다. 예상은 System 한 곳, `UI`는 0이다.
- `LobbySceneFactory`가 쓰는 `services.Deck`·`services.Artifact`·`services.Audio`가 그대로 있는지 본다.

### Unity 확인 Ua

1. Boot에서 로비로 진입한다. 시설 셋이 보이고 호버하면 빛나는지 본다.
2. 덱 팝업을 연다. 카드 고정, 메인 선택, 닫기를 해 본다.
3. 아티팩트 팝업을 연다. 끌기, 회전, 배치, 닫기를 해 본다.
4. 출발해 스테이지 선택으로 넘어간다. 맵, 노드 호버, 상점·회복·덱 편집 팝업을 확인한다.
5. Run을 끝내 로비로 돌아온 뒤 다시 출발한다(재진입).
6. 콘솔에 새 예외가 없는지 본다.

## 3 Phase R3-b — 작은 구조·정리 (LR3-2·3·4·5·7·8)

### Task

**b.1 LR3-2: 감싸개 넷을 새 파일로**
- 새 파일 `ViewSystem/ArtifactPopup/ArtifactPopupHostGuards.cs`와 그 `.meta`를 만든다. `.meta`는 Unity 기본 형식으로 쓰고 GUID는 새로 만든다.
- 컨트롤러의 private 중첩 클래스 넷을 `internal sealed` 클래스로 옮긴다. 이름은 TP-3을 따른다.
  - `OwnedArtifactWriter`
  - `OwnedArtifactPresenter`
  - `OwnedArtifactDisplay`
  - `OwnedArtifactLifetime`
- 본문은 그대로다. 컨트롤러는 생성자의 `new` 넷만 바꾼다.
- `IPopupViewHost` 요약 주석에 정책 한 문장을 적는다: "교체된 연결(IsCurrent 거짓)의 공유 장면 쓰기는 버린다."
- `LobbyDeckPopupController`에는 그 주석을 가리키는 한 줄을 적는다. 코드는 그대로다.

**b.2 LR3-3: 출발 시설 항목**
- `LobbyDepartureFlow`가 `ILobbyFacilityAction`을 명시적으로 구현한다. `CanOpen`은 늘 참, `Open`은 `Submit()`이다.
- `LobbyViewScope.FacilityActions`의 출발 줄은 `_departure`를 넘긴다.
- 쓰는 곳이 없어진 `LobbyFacilityAction.cs`와 `.meta`를 지운다.

**b.3 LR3-4: 덱**
- `ILobbyDeckDisplay`에 인터페이스 상수 `CloseSlot = -1`, `SelectSlot = -2`를 둔다. 주석: "화면 입력 슬롯 번호. 목록 칸(0 이상)과 겹치지 않는다."
- `LobbyDeckUI`의 같은 상수 둘(`:15·17`)을 지우고 계약의 상수를 쓴다. `LobbyDeckPresenter.cs:112·118`도 마찬가지다.
- `LobbyDeckPopupFactory`의 생성 인자와 필드를 `ILobbyMainSelectionWriter`로 바꾼다.

**b.4 LR3-5: 출발 창구**
- `ILobbyViewBufferWriteSink.Submit()`(`:23`)과 명시 구현(`:42`)을 지운다.
- 남는 private `Submit(EntityKey?)` 요약의 "두 제출 입구" 문구를 고친다. null 갈래는 남긴다(설계 LR3-5).

**b.5 LR3-7: 화면 ID·Layer 이름**
- `IArtifactPopupLifetime`에 `UIId ID { get; }`를 더한다. `ArtifactPopupUI`는 `:47`의 `UIBase.ID` 구현으로 이미 만족한다.
- `OwnedArtifactLifetime`은 `ID`를 그대로 넘긴다.
- `ArtifactPopupViewScreen.Id`는 `_screen.ID`를 쓴다.
- `LobbyInputNames`에 `DeckPopupLayer = "LobbyDeckPopup"`를 두고, `LobbyInputLayers.cs:13`이 그 상수를 쓴다. 값은 그대로다.

**b.6 LR3-8: 슬롯 Export**
- `LobbyReceiverSlot`과 `ArtifactInputSlot`에서 `IExportSystemServices`와 `ExportServices`를 지운다. 쓰지 않게 된 using도 정리한다.
- 확인한 사실: 두 슬롯의 `ExportServices`를 부르는 곳은 0이다. 입력 Factory가 만들어 `InGameViewInputContext`로만 넘긴다(`InGameViewSystemFactory.cs:62-63`).
- 조회 키 `LobbyInputKey`·`ArtifactInputKey`도 쓰는 곳이 0이지만 지우지 않는다. §8에 보고만 한다.

### Unity 확인 Ub

1. 아티팩트 팝업: 끌기, 좌우 회전, 놓기, 취소(우클릭·Esc), 닫기 버튼, 다시 열기를 해 본다.
2. 아티팩트 팝업이 열린 채 로비 연결이 바뀌는 경우(씬 재진입)에 콘솔 예외가 없는지 본다.
3. 덱 팝업: 카드를 클릭해 고정하고, 다른 카드 호버로는 바뀌지 않는지, 선택 버튼, 닫기 버튼을 확인한다.
4. 세 시설 실행: 덱, 아티팩트, 출발. 출발이 거절되면 안내 글자가 나오는지 본다(재현할 수 있을 때).
5. 덱 팝업 Layer에서 키 입력(닫기·공통 키)이 지금처럼 동작하는지 본다.

## 4 Phase R3-c — 팝업 수명·메인 모델 검사 (LR3-6·LR3-9)

### Task

**c.1 바꾸기 전 확인(코드 읽기)**
- `PopupViewScope`를 쓰는 화면 여섯이 "이미 닫힌 채 Hide를 다시 불러도" 열림 알림을 내지 않는지 본다.
  - 로비: `LobbyDeckUI`, `ArtifactPopupUI`
  - 스테이지 맵: `StageOfferScreenUI`(상점·회복), `DeckEditUI`, `TraitGrowthUI`
- 계획 때 확인한 것:
  - 로비 둘과 `StageOfferScreenUI`는 `wasOpen`으로 막는다.
  - `DeckEditUI.Hide`는 상세 창이 열려 있으면 `CloseUI(DeckSlotInfo)`를 부른다. 외부 숨김 뒤 남은 상세 창 기록도 정리되므로 해가 없어 보인다.
  - `TraitGrowthUI`는 착수 때 확인한다.
- 하나라도 Hide 때마다 알림을 내면 멈추고 묻는다(TP-4).
- UISystem의 이력 복귀 화면(`RestoreWhenHistoryEmpty`)은 참조 없는 `Clicker` 하나뿐이다. 그래서 닫기 알림 때문에 다른 화면이 열리는 일은 없다.

**c.2 LR3-6 F5: 외부 숨김을 UISystem에 알리기**
- `PopupViewScope.Tick`의 `HiddenExternally` 갈래에서 `FinishClose()` 뒤에 다음을 넣는다.

  ```csharp
  if (IsCurrent && !IsUiBusy && _state == State.Closed && !_screen.IsOpen) CloseScreen();
  ```

- 함께 `OnOpenStateChanged(false)`가 `_state == State.Closed`일 때는 아무것도 하지 않게 한다. 이미 닫힌 상태의 닫힘 알림 때문에 `HiddenExternally`로 다시 넘어가 매 Tick 닫기를 되풀이하는 일을 막는다(TP-5).

**c.3 LR3-6 F9: 구독 계약 주석**
- `IPopupViewScreen.Subscribe`에 다음 주석을 적는다: "구독자는 예외를 던지지 않는다. 팝업 수명은 자기 처리의 예외를 오류 경계로 보낸다."

**c.4 LR3-9: 메인 모델 검사를 쓰는 순간으로**
- `LobbyMainCards.Build`에서 `MainModelPrefab.Require(key, visual)`(`:33`)를 지운다.
- 요약 주석도 고친다: "아이콘은 카드를 만들 때 쓰므로 여기서 검사하고, 모델은 표시하는 순간 `LobbyViewScene`이 검사한다."
- `LobbyDeckPopupFactory`의 remarks 중 "외형 행·아이콘이 없으면 여기서 예외" 문구는 아이콘만 남게 고친다.
- `MainModelPrefab.Require`의 메시지 문자열은 그대로 둔다(TP-6).

### Unity 확인 Uc

1. 로비 덱 팝업을 연 채 Hierarchy에서 로비 Canvas(덱 패널의 부모)를 껐다 켠다. 그다음 Esc를 누른다. 이미 숨은 팝업을 닫느라 한 번 헛돌지 않고, 첫 Esc에 다음 동작이 바로 일어나는지 본다. 고치기 전 판에서 같은 순서로 한 번 해 두면 차이를 볼 수 있다.
2. 아티팩트 팝업으로 1번을 똑같이 해 본다.
3. 스테이지 선택의 상점·덱 편집 팝업으로 1번을 해 본다. 덱 편집은 상세 창을 연 상태로도 해 본다.
4. 메인을 바꿀 때 모델이 바뀌는지, 처음 로비에 들어올 때 기본 메인 모델이 나오는지 본다.
5. 콘솔에 새 예외가 없는지 본다.

## 5 Phase R3-d — 문서·검토

**d.1 팝업 겹침 규칙(D3)**
- `PopupInputSession` 요약 주석에 다음을 적는다: "팝업 안에서 여는 화면은 UISystem 자식 UI(`OpenChildUI`, 같은 Layer)로 열고 입력 세션을 새로 쥐지 않는다."

**d.2 2차 설계 상태 줄**
- [2차 설계](../specs/2026-11-05-lobby-refactor-2-design-Hojin.md) 머리의 "설계 초안"을 실제 상태로 고친다. 실제로는 R2-a~R2-f가 끝났고 재평가 90.8이다. 한 줄로 쓴다.

**d.3 설계 구현 메모**
- 3차 설계 끝에 구현 메모 절을 더한다: 한 것, 계획과 다른 점, 확인 상태.

**d.4 묶음 끝 검토**
- 새 에이전트 하나가 바뀐 파일을 읽기 전용으로 본다.
- 관점은 SSOT·SOLID·FW·Core 경계·독립성과 컴파일 오류 후보다.

**d.5 Codex 정적 검수**
- 문서와 계획, 바뀐 코드를 대조한다. read-only이고 자동 재시도는 없다.

**d.6 §8 공유 목록 정리**
- 전달 여부는 사용자가 정한다.

## 6 측정 기록 방법 (Q-LR3-4 A — 사용자 실행)

P3·P4·P5를 정하려면 이 기록이 필요하다. 설계 §5 G1(그림자) 설명 자료도 같은 기록에서 나온다.

- **어디서:** Development Build와 Autoconnect Profiler로 한다. 에디터 재생은 에디터 비용이 섞여 참고만 한다.
- **장면(각 5초 안팎):**
  1. 로비 대기(입력 없음)
  2. 덱 카드 호버 왕복
  3. 아티팩트 팝업을 처음 여는 순간
  4. 아티팩트 끌기(칸을 여러 번 바꿈)
- **볼 것:**
  - CPU 메인 스레드: `PlayerLoop`, `Canvas.SendWillRenderCanvases`, `GC.Alloc`
  - 렌더 스레드: 그림자(`Shadows.Draw`·`RenderShadowMaps` 계열)
  - 첫 열기 프레임: `Instantiate`, `Layout`
- **판단 기준:** 프레임당 8.3ms(120FPS). 넘는 프레임이 위 장면에서 나오면, 그 원인 항목(P3·P4·P5)을 3차에 더하는 설계 절을 쓴다. 넘지 않으면 그대로 둔다.

## 7 계획에서 정한 것 (확인 대상)

| TP | 내용 |
|---|---|
| TP-1 | 루트 Reader는 `Initialize`까지만 들고, 묶음을 만든 뒤 비운다. Framework 단계 계약(PostBindService → Initialize) 안에서만 쓴다 |
| TP-2 | `Initialize` 확인 예외 문구: "[Lobby] InitData와 PostBindService가 모두 끝나야 초기화할 수 있습니다." 스테이지 맵도 같은 꼴로 쓴다 |
| TP-3 | 감싸개 이름은 `OwnedArtifact…` 넷이다. 파일 하나에 두는 것은 같은 정책 하나라서다 |
| TP-4 | c.1에서 Hide 때마다 알림을 내는 화면이 나오면 c.2를 멈추고 묻는다 |
| TP-5 | 이미 닫힌 상태(`Closed`)의 닫힘 알림은 무시한다. c.2를 안전하게 하려고 더하는 것으로, 설계에 없던 한 줄이다 |
| TP-6 | `MainModelPrefab.Require`의 메시지 문자열은 바꾸지 않는다. 설계 LR3-9의 처음 안을 고친 것이다(설계에 반영함) |
| TP-7 | 인터페이스 상수(C# 8 이상)를 쓴다. Unity 6 컴파일은 사용자가 확인한다. 안 되면 같은 파일의 정적 클래스로 바꾼다 |

## 8 다른 작업자 줄·공유

**자리만 옮겨지고 내용은 그대로인 줄(현강님)**
- `LobbyViewServices.cs`의 `audio` 인자·`Audio` 속성
- `StageMapViewSystem.cs:124`(`… ui, notice, audio);`)
- `LobbySceneFactory.cs:33`은 바꾸지 않는다.
- 공유가 필요하면 한 줄 메모로 쓴다. 전달은 사용자가 정한다.

**보고만 하는 것(민형님 ServiceKeys 연결 영역)**
- 쓰지 않는 조회 키 `LobbyInputKey`·`ArtifactInputKey`. 지울지는 사용자가 정한다.

## 9 커밋 묶음 (권장, 사용자가 커밋)

1. R3-a: `LobbyViewSystem.cs`, `LobbyViewServices.cs`, `StageMapViewSystem.cs`
2. R3-b: 새 `ArtifactPopupHostGuards.cs`와 `.meta`, 지운 `LobbyFacilityAction.cs`와 `.meta`, 나머지 바꾼 파일
3. R3-c와 R3-d: 코드와 문서

- 셋을 한 커밋으로 묶어도 된다. Phase마다 Unity 확인을 받았다.
- `LobbyViewSystem.cs`에는 RM-a(로비 메인 유지) 줄도 섞여 있다. 그래서 RM-a를 같은 커밋에 넣거나, RM-a를 먼저 커밋해야 한다.
- 빼야 할 것: FMOD 캐시 두 파일, `Assets/ProjectL/Resources/Font/SCDream7 SDF.asset`(Unity가 바꾼 것).

## 10 실행 기록

(Phase마다 결과 요약만 남긴다: 한 것, 계획과 다른 점, 확인 상태, 커밋.)

### 10.1 R3-a (2026-11-19, 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Ua 대기)

**착수 전 확인**
- 원격 브랜치와 HEAD가 같다(받을 것 0).
- develop에도 고칠 세 파일을 바꾼 커밋이 없다.
- 작업 트리의 변경은 FMOD 캐시뿐이다. 스테이지 선택 계획에도 커밋 전 변경이 없다.

**한 것**
- `LobbyViewSystem`
  - `PostBindService`는 Reader를 보관만 한다.
  - `Initialize`가 두 재료를 확인한 뒤 새 `Compose`를 부르고, 재료를 비운 다음 노드를 등록한다.
  - `Compose`는 하위 묶음 넷(`LobbySceneServices`·`LobbyInputServices`·`LobbyDeckServices`·`ArtifactPopupServices`)을 이름 있는 인자로 직접 만든다.
  - 아티팩트 정지 대리자는 지역 `ILobbyProgressReader progress`만 붙잡는다.
- `LobbyViewServices`
  - 생성 인자가 24개에서 10개로 줄었다.
  - 하위 묶음 생성, `artifactVisuals`·`progress` 검사, 쓰지 않던 `UI` 속성을 지웠다.
- `StageMapViewSystem`: 같은 꼴로 바꿨다. 옛 `PostBindService` 본문이 `Compose`가 됐다.

**계획과 다른 점**
- 없다.
- 스테이지 맵의 `Compose` 안 `_loading` null 검사는 원래 있던 것을 그대로 두었다. 로비는 원래 검사가 없었고, 이번에도 더하지 않았다.

**다른 작업자 줄**
- 내용은 바꾸지 않았다.
- 현강님 줄 `LobbyViewServices`의 `Audio = audio ?? …`와 `Audio` 속성은 그대로다. 생성자 인자 목록 줄은 다시 썼다.
- `StageMapViewSystem`의 `… ui, notice, audio);`는 `Compose` 안으로 들여쓰기 그대로 옮겨졌다(diff에는 안 나옴).

**확인**
- `new LobbyViewServices(` 호출처는 System 한 곳이다.
- `LobbyViewServices.UI` 사용처는 0이다.
- `Assets/Tests`에서 두 System과 묶음을 참조하는 곳은 0이다.
- Unity 컴파일·재생은 사용자가 확인한다(Ua, §2).

**커밋:** 사용자(권장 묶음 1, §9).

**Unity 확인:** Ua 문제 없음(2026-11-19 사용자).

### 10.2 R3-b (2026-11-19, 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Ub 대기)

**한 것**
- b.1 새 `ArtifactPopup/ArtifactPopupHostGuards.cs`와 `.meta`를 만들었다(GUID 새로, 저장소 안 중복 없음).
  - 감싸개 넷의 새 이름: `OwnedArtifactWriter`·`OwnedArtifactPresenter`·`OwnedArtifactDisplay`·`OwnedArtifactLifetime`.
  - 컨트롤러는 생성 줄 넷만 바꿨고, 쓰지 않게 된 using 셋을 지웠다. 419줄에서 295줄이 됐다.
  - 정책 문장은 `IPopupViewHost` remarks에 두었다. 덱 컨트롤러와 `IArtifactPopupPresenter` 주석이 그 문장을 가리키게 고쳤다.
- b.2 `LobbyDepartureFlow`가 `ILobbyFacilityAction`을 명시적으로 구현한다(`CanOpen` 늘 참, `Open` = `Submit`). Scope의 출발 줄은 `_departure`를 넘긴다.
  - `LobbyFacilityAction.cs`와 `.meta`는 `git rm`으로 지웠다. 지운 상태가 스테이지돼 있다.
- b.3
  - `ILobbyDeckDisplay`에 `CloseSlot`·`SelectSlot` 인터페이스 상수를 두었다.
  - `LobbyDeckUI`는 같은 이름의 private 상수가 계약 값을 가리키게 해서, 화면 안의 쓰는 줄은 그대로다.
  - Presenter는 계약 상수를 읽는다.
  - `LobbyDeckPopupFactory`는 `ILobbyMainSelectionWriter`를 받는다.
- b.4 `ILobbyViewBufferWriteSink.Submit()`과 명시 구현을 지웠다. null 갈래는 남기고 주석으로 이유를 적었다.
- b.5
  - `IArtifactPopupLifetime.ID`를 더했다. `ArtifactPopupUI`는 `UIBase.ID`로 만족한다.
  - 감싸개가 ID를 넘기고, `ArtifactPopupViewScreen.Id`는 `_screen.ID`를 쓴다.
  - `LobbyInputNames.DeckPopupLayer`를 두었다(값 그대로).
- b.6 두 슬롯에서 `IExportSystemServices`·`ExportServices`와 쓰지 않게 된 using 둘을 지웠다. 클래스 요약에 "루트에 등록하지 않음"을 적었다.

**계획과 다른 점**
- 감싸개 생성자에 null 검사를 더했다. 옛 중첩 클래스에는 없었다. 컨트롤러가 이미 검사한 값만 넘기므로 동작은 같다.
- `IArtifactPopupPresenter` 주석 한 줄도 고쳤다. 옛 이름 `OwnedPresenter`를 가리키고 있었기 때문이다.

**확인**
- 옛 이름(`OwnedWriter` 등), `LobbyDeckUI.CloseSlot`, `LobbyFacilityAction`, 무인자 `Submit()`, 슬롯 `ExportServices`를 찾았다. `Assets` 전체(시험 포함)에서 남은 참조는 0이다.
- `IExportSystemServices`로 캐스트하는 곳도 0이다.

**보고**
- 작업 트리의 `Assets/ProjectL/Resources/Font/SCDream7 SDF.asset` 변경은 Unity가 바꾼 글꼴 아틀라스다(이번 작업 아님). 커밋에서 뺀다.

**커밋:** 사용자(권장 묶음 2, §9).

**Unity 확인:** Ub 문제 없음(2026-11-19 사용자).

### 10.3 R3-c (2026-11-19, 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Uc 대기)

**c.1 확인(코드 읽기, TP-4)**
- `PopupViewScope`를 쓰는 화면 여섯은 모두 이미 닫힌 상태에서 Hide를 다시 불러도 닫힘 알림을 내지 않는다.
  - `LobbyDeckUI`·`ArtifactPopupUI`·`StageOfferScreenUI`(상점·회복, `TraitGrowthUI`도 상속)·`DeckEditUI`는 `wasOpen`으로 막는다.
  - `UIBase` 기본 알림도 `_presentationOpen`으로 막는다.
- 여섯 모두 `OnUIOpened`를 덮어쓰지 않는다. 그래서 부모 Canvas가 다시 켜져도 스스로 다시 열리지 않는다. 외부 숨김은 실제 닫힘이므로 UISystem에도 닫혔다고 알리는 것이 맞다.
- `DeckEditUI`는 외부 숨김 때 상세 창 기록(`_infoId`)을 비운다. 맞춤 닫기에서는 UISystem이 자식 UI를 먼저 닫으므로 남은 상세 창 기록도 함께 정리된다.

**한 것**
- c.2 `PopupViewScope.Tick`의 외부 숨김 갈래: `FinishClose()` 뒤에 닫힘이 확정됐으면(현재 연결, UI 호출 중 아님, `Closed`, 화면 닫힘) `CloseScreen()`을 한 번 부른다.
- c.2 `OnOpenStateChanged(false)`는 이미 `Closed`이면 아무것도 하지 않는다(TP-5).
- c.3 `IPopupViewScreen.Subscribe`에 주석 둘을 적었다: "구독자는 예외를 던지지 않음", "이미 닫힌 화면의 Hide는 닫힘 알림을 내지 않음".
- c.4 `LobbyMainCards.Build`에서 모델 미리 검사를 지웠다. 요약 주석을 고쳤고, 쓰지 않게 된 using 하나를 지웠다.
  - 모델은 `LobbyViewScene`의 첫 표시와 `ShowMain`이 쓰는 순간 검사한다(지금 코드 그대로).
  - `LobbyDeckPopupFactory` 주석은 이미 "외형 행·아이콘"만 말하고 있어 고치지 않았다.

**계획과 다른 점:** 없다.

**바뀐 동작**
- 외부에서 숨겨진 팝업이 다음 Tick에 UISystem 열린 목록·이력에서도 빠진다.
- 모델이 틀린 메인 후보는 로비 연결 때가 아니라 그 후보를 고를 때 멈춘다(Q-LR3-1 A).

**커밋:** 사용자(권장 묶음 3, §9. R3-d 문서와 함께).

**Unity 확인:** Uc 문제 없음(2026-11-19 사용자).

### 10.4 R3-d (2026-11-19, 주석·문서만)

**한 것**
- d.1 `PopupInputSession` remarks에 "모달 입력 수명은 하나, 팝업 안 화면은 `OpenChildUI`로"를 적었다.
- d.2 2차 설계 머리 상태 줄을 "구현 완료(재평가 90.8), 다음은 3차"로 고쳤다.
- d.3 3차 설계 §9 구현 메모를 더했다. LR3-1 독립성 문장(L7)과 LR3-3 앞 결정 관계(L5)도 설계에서 고쳤다.
- d.4 묶음 끝 검토(새 에이전트 하나, 읽기 전용): 높음·중간 0, 낮음 8, 약 9.2/10.
  - 주석으로 반영: L1 `PopupViewScope` 맞춤 닫기의 전제, L2 두 System의 "초기화 뒤에 써야 합니다" 문구와 M-14 주석의 모델 예외 한 줄, L4 `IPopupViewHost`의 스테이지 맵 구절.
  - 그대로 둔 것은 설계 §9에 적었다: L3, L5 코드, L6, L8.
- d.5 Codex 정적 검수: 이 세션의 중계(`relay.ps1 review`)는 Phase A 중계 도구 검수 전용이다. 게임 C# 검수 연결은 개인 규칙상 Phase C에서 정하므로 요청하지 않았다. 사용자가 Codex에 직접 요청할 때 쓸 글은 아래와 같다.

  ```text
  읽기 전용으로 검수해 줘. 대상: 로비 리팩토링 3차.
  설계 docs/superpowers/specs/2026-11-19-lobby-refactor-3-design-Hojin.md,
  계획 docs/superpowers/plans/2026-11-19-lobby-refactor-3-plan-Hojin.md(§10 실행 기록).
  바뀐 코드는 계획 §10.1~§10.4에 적힌 파일만 본다. RM-a(LobbyReturnMain·LobbyMainSelection·LobbyViewSystem의 _returnMain/Tick 줄)는 범위 밖.
  볼 것: 설계·계획과 코드가 맞는지, 컴파일 오류 후보, PopupViewScope 상태 전이(외부 숨김 맞춤 닫기·Closed 알림 무시),
  SSOT·SOLID·FW 계약·Core 경계. 지적마다 수용/반려/사용자 판단으로 나눠 줘.
  ```

- d.6 §8 공유 목록을 정리했다(아래 §8 그대로, 전달은 사용자가 정한다).

**같은 파일의 다른 작업**
- 작업 트리에 RM-a "Run 종료 후 로비 메인 유지"(`2026-11-19-lobby-return-main-*`, 새 `LobbyReturnMain.cs`)가 R3-a 위에 함께 들어와 있다.
- 그 작업은 `LobbyViewSystem.cs`의 `_returnMain`·`Tick` 줄과 `LobbyMainSelection.cs`를 고쳤다. 검토에서 충돌은 없었다.
- 커밋을 묶을 때 `LobbyViewSystem.cs`는 두 작업의 줄이 섞여 있다(§9).
