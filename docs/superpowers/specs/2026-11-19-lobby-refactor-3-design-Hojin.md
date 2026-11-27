# 로비 리팩토링 3차 설계

- 작성자: 호진(이호진)
- 상태: 구현 완료(2026-11-19, Ua·Ub·Uc 문제 없음 — 사용자, 커밋 전). 결정은 Q-LR3-1~Q-LR3-4 모두 A(사용자 "권장안대로, 계획 써줘"). 구현 메모는 §9이고, Task 계획은 [로비 리팩토링 3차 계획](../plans/2026-11-19-lobby-refactor-3-plan-Hojin.md)이다.
- 범위: 사용자 지시(2026-11-19) "내쪽만 바꾸는 코드라면 설계 써줘". **호진 줄만 바꾸는 항목만** 넣었다. Core·그래픽·다른 작업자 영역에 걸리는 것은 §5에 이유와 함께 적고 설계하지 않는다.
- 근거: 2026-11-19 로비 검토(채팅 보고). 기준 판 `82c33f3fe`. 관점별 검토 넷(성능 / SSOT·Core 경계 / SOLID·변경 독립성 / FW·UI 규약·수명)을 돌렸고, 강한 지적은 코드로 다시 확인했다. 정적 검토이며 Profiler 측정은 없다.
- 앞 차수: [1차 설계](2026-11-04-lobby-refactor-design-Hojin.md), [2차 설계](2026-11-05-lobby-refactor-2-design-Hojin.md), [2차 재평가](2026-11-05-lobby-view-reevaluation-Hojin.md).

## 1 원칙

- 동작은 바꾸지 않는다. 바뀌는 것은 LR3-9의 "메인 모델 검사 시점"과 LR3-6의 "UISystem 열림 목록 맞춤" 둘뿐이고, 둘 다 §6에서 정한다.
- 가장 단순한 안을 먼저 고른다. 새 파일·새 참조·새 검사를 최소로 한다.
- 다른 작업자 줄은 내용을 바꾸지 않는다. 같은 파일 안에서 자리만 옮겨지면 공유 메모 한 줄로 알린다.
- 새 시험 코드는 만들지 않고 MSBuild는 돌리지 않는다. 보고에는 "컴파일 미확인"을 적고, 확인은 사용자 Unity 재생으로 한다.

## 2 지금 점수 (2026-11-19 검토, 로비 코드만)

| 기준 | 점수 | 깎인 까닭 |
|---|---|---|
| 성능(코드) | 92.5 | 낮음 셋(P3·P4·P5). 씬 조명·라벨 Raycast는 §5(그래픽) |
| SSOT | 90 | 낮음 넷(S3·S6·S7·P6) |
| Core 경계 | 82.5 | 중간 둘(S1·S2, 모두 §5), 낮음 하나(S5) |
| SOLID | 82.5 | 중간 하나(D2), 낮음 일곱 |
| 변경 독립성 | 90 | 중간 하나(D1), 낮음 하나(D3) |
| FW 계약 | 95 | 낮음 둘(F2·F3), MUST 위반 0 |
| UI 규약 | 92.5 | 낮음 셋(F4·F5·F6) |

점수는 100에서 깎았다: 높음 −20, 중간 −7.5, 낮음 −2.5. 낮음은 기준마다 −10까지만 깎는다.

## 3 설계 항목

### LR3-1 서비스 연결: 조립은 Initialize에서, 하위 묶음은 System이 직접 (D1·F2·S5)

**지금**
- `LobbyViewSystem.PostBindService`가 "InitData가 먼저 끝났다"고 가정하고, 아니면 예외를 던진다(`LobbyViewSystem.cs:65-66`).
  - 가이드는 InitData와 PostBindService 사이 순서를 고정하지 않는다(`framework-programmer-guide.md:63`).
- 그 자리에서 인자 24개짜리 `LobbyViewServices`를 만든다(`LobbyViewServices.cs:34-46`). 이 생성자가 안에서 하위 묶음 넷(Scene·Input·Deck·Artifact)을 다시 만든다(`:57-64`). 그래서 팝업 하나를 더하거나 그 팝업의 서비스를 바꾸면 24인자 생성자와 호출 자리를 함께 고쳐야 한다.
- `LobbyViewServices.UI`(`:85`)는 쓰는 곳이 없다.
- View 묶음이 `ILobbyProgressReader`를 받는다(`:44`). 그 `Read()`는 구체 `LobbyDepartureRequest`를 돌려주는데(`LobbyProgressFacts.cs:47`), View가 쓰는 것은 "아티팩트 정지" 하나다(`:64`).

**바꿀 것**
- 역할을 이렇게 나눈다.
  - `InitData`: View DB 조회를 보관한다.
  - `PostBindService`: 루트 Reader를 보관한다.
  - `Initialize`: 둘이 모두 있는지 확인한 뒤 묶음을 만들고, 그다음 씬 노드를 등록한다(지금 순서 그대로).
- 하위 묶음 넷은 `LobbyViewSystem`이 이름 있는 인자로 직접 만든다. `LobbyViewServices`는 하위 묶음 넷과 공용 값만 받는다: 출발 창구·안내 글자·입력 Layer·소리·메인 후보 조회·초상화 연결. 인자는 24개에서 약 10개로 준다.
- `LobbyViewServices.UI`를 지운다.
- 아티팩트 정지 대리자(`() => progress.Read().IsArtifactStopped`)는 System이 만들어 `ArtifactPopupServices`에 넘긴다. View 묶음은 `ILobbyProgressReader`를 받지 않는다.
- 메인 후보 조회(`RunStart.ReadMainOptions`)는 자리만 옮기고 그대로 둔다. Buffer로 바꾸는 것은 Core 요청이다(§5 C1).

**원칙 점검**
- SRP: System은 연결만 한다. 묶음은 모으기만 한다.
- 독립성: 팝업 하나의 서비스를 바꿀 때는 그 묶음과 System `Compose` 한 곳만 고친다. 팝업을 하나 더할 때는 묶음 클래스, `Compose`, 루트 묶음의 인자·속성, `LobbySceneFactory` 목록 한 줄을 고친다. 옛 24인자 생성자를 거치지 않는다(구현 뒤 검토 L7로 고침).
- FW-016: 단계 사이 순서를 가정하지 않는다.
- ISP: View가 출발 요청 변경자에 닿을 길이 없어진다.
- Core 경계: 지금과 같다.

**다른 작업자 줄**
- `LobbyViewServices.cs`의 `audio` 인자·`Audio` 속성(현강님)은 내용을 그대로 둔다.
- `LobbySceneFactory.cs:33`의 `services.Audio`(현강님)도 그대로 쓴다.

**고칠 파일:** `LobbyViewSystem.cs`, `LobbyViewServices.cs`

### LR3-2 아티팩트 팝업 컨트롤러 나누기 (D2)

**지금**
- `ArtifactPopupController.cs`는 419줄이고, 바뀌는 이유가 여럿이다: 수명 연결, 입력 중계, 닫기 수신, Tick 조립, 그리고 "교체된 연결 막기" 감싸개 넷(`OwnedWriter`·`OwnedPresenter`·`OwnedDisplay`·`OwnedLifetime`, `:297-417`).
- 감싸는 계약 중 하나에 멤버가 생기면 이 파일을 고쳐야 한다.

**바꿀 것**
- 감싸개 넷을 같은 폴더의 새 파일 `ArtifactPopupHostGuards.cs`로 옮긴다. 각각 `internal sealed` 클래스로 두고, 본문은 그대로다.
- 컨트롤러는 약 300줄이 되고 수명·입력만 남는다.
- "교체된 연결의 쓰기는 버린다"는 정책 문장은 `IPopupViewHost` 주석 한 곳에 둔다. 덱 컨트롤러는 같은 정책을 코드 안 검사로 하는데, 코드는 그대로 두고 주석이 같은 문장을 가리키게 한다.

**원칙 점검**
- SRP: 감싸개는 "공유 장면 계약이 바뀔 때"만 바뀐다.
- 동작은 같다.
- 새 파일 하나와 `.meta`를 함께 만든다.

### LR3-3 출발 시설 항목은 출발 흐름이 직접 (D6)

**지금**
- 시설 실행 표 재료 중 출발 항목만 Scope가 `new LobbyFacilityAction(() => true, _departure.Submit)`로 만든다(`LobbyViewScope.cs:166-167`).
- `LobbyFacilityAction`을 쓰는 곳은 여기 하나다.

**바꿀 것**
- `LobbyDepartureFlow`가 `ILobbyFacilityAction`을 구현한다. `CanOpen`은 지금처럼 늘 참이다(막힘은 실행 표의 `CanRunFacility`가 본다). `Open()`은 `Submit()`이다.
- Scope는 `_departure`를 그대로 넘긴다.
- 쓰는 곳이 없어지는 `LobbyFacilityAction.cs`(+ `.meta`)를 지운다. 우리 코드 파일이며 에셋이 아니다.

**원칙 점검:** 출발 사전 조건이 바뀌면 출발 흐름 한 곳만 고친다(OCP·SRP).

**앞 결정과의 관계:** 2차 계획 c1의 "실행 항목은 컨트롤러가 직접 구현하지 않고 출발은 감싸개로 든다" 중 출발 부분을 대신한다. 팝업은 지금처럼 `ILobbyPopup`이 실행 항목이다.

### LR3-4 덱 팝업 의존 좁히기 (D4·D5)

**지금**
- 덱 Presenter는 화면 계약 `ILobbyDeckDisplay`로 받으면서, 슬롯 번호는 구체 `LobbyDeckUI.CloseSlot`·`SelectSlot`에서 읽는다(`LobbyDeckPresenter.cs:112·118`).
- `LobbyDeckPopupFactory`는 구체 `LobbyMainSelection`을 받는데, 쓰는 것은 `Candidates`와 Presenter에 넘기는 쓰기 계약뿐이다(`LobbyDeckPopupFactory.cs:16·25`).

**바꿀 것**
- 두 슬롯 상수를 `ILobbyDeckDisplay`로 옮긴다(인터페이스 상수). 화면과 Presenter가 같은 상수를 읽는다.
- `LobbyDeckPopupFactory`는 `ILobbyMainSelectionWriter`를 받는다.
- `ILobbySceneFactory`는 Scope가 선택에 출발 흐름·모델 표시를 연결해야 해서 구체 형식을 그대로 받는다.

**원칙 점검:** DIP. 같은 숫자를 한 곳에서만 정한다(SSOT).

**고칠 파일:** `ILobbyDeckDisplay.cs`, `LobbyDeckUI.cs`, `LobbyDeckPresenter.cs`, `LobbyDeckPopupFactory.cs`

### LR3-5 출발 창구의 안 쓰는 입구 걷기 (D8)

**지금:** `ILobbyViewBufferWriteSink.Submit()`(인자 없음)를 부르는 곳이 없다(`LobbyViewBuffer.cs:23·42`).

**바꿀 것**
- 인터페이스 멤버와 명시 구현 한 줄을 지운다.
- 요청의 "메인 없음(null)" 갈래는 실행 쪽(`LobbyDepartureRequest`·새 Run Job)도 걸려 있으므로 이번에는 그대로 둔다. 걷을지는 다음 차수에 본다.

### LR3-6 팝업 수명: 외부 숨김 때 UISystem 열림 목록 맞추기, 구독 계약 문서 (F5·F9)

**지금**
- UISystem 밖에서 화면이 숨겨지는 경우가 있다(부모 Canvas 끔 → `OnDisable` → `Hide`).
- 이때 `PopupViewScope`는 입력과 막힘만 풀고(`PopupViewScope.cs:124-127`, `:222-230`) `CloseUI`를 부르지 않는다. 그래서 UISystem의 열린 목록과 이력이 남는다(`UISystem.cs:416-423`).
- 그다음 Esc(`BackCloseUI`)는 이미 숨은 팝업을 닫느라 한 번 헛돈다.

**바꿀 것**
- 외부 숨김을 다음 Tick에 정리할 때(`HiddenExternally` → `FinishClose`), 현재 연결이고 UI 호출 중이 아니며 화면이 정말 닫혀 있으면 `CloseScreen()`을 한 번 부른다.
- 안전한 까닭: 로비 두 화면의 `Hide`는 이미 닫힌 상태에서 알림이 없다(`LobbyDeckUI.Hide`의 `wasOpen`, `ArtifactPopupUI.Hide`의 `wasOpen`). UISystem이 먼저 닫은 경우에도 목록에서 빼기만 하므로 해가 없다.
- `PopupViewScope`는 스테이지 맵 팝업도 쓴다. 그 화면들의 `Hide`가 같은 성질인지, 이력 비우기 뒤 기본 화면 복귀(`_historyFallback`)가 거기서 의도대로 도는지는 계획 단계에서 확인한다.
- `IPopupViewScreen.Subscribe`에 "구독자는 예외를 던지지 않는다. 팝업 수명은 자기 처리 예외를 오류 경계로 보낸다"를 주석으로 적는다(F9).

**바꾸지 않는 것(F8)**
- 교체된 연결에서 난 예외를 로그만 남기는 곳(`PopupViewScope.cs:72-80·195-202`, `ArtifactPopupController.cs:119-127`)은 그대로 둔다.
- 진짜 구성 오류라면 현재 연결이 같은 일을 할 때 다시 나서 오류 경계에 닿는다. 교체 중인지를 예외만 보고 가려내는 코드는 더 위험하다.

### LR3-7 화면 ID·입력 Layer 이름의 원본을 하나로 (F4)

**지금**
- 덱 화면은 UI 자신의 ID를 읽는다(`LobbyDeckPopupViewScreen.cs:17`). 아티팩트 화면은 `UIId.Artifact`를 코드에 박아 둔다(`ArtifactPopupViewScreen.cs:18`).
- 덱 팝업 Layer 이름은 문자열 `"LobbyDeckPopup"` 그대로다(`LobbyInputLayers.cs:13`).

**바꿀 것**
- `IArtifactPopupLifetime`에 `UIId ID { get; }`를 더한다. `ArtifactPopupUI`는 `UIBase.ID`로 이미 갖고 있다.
- `OwnedLifetime`(LR3-2 뒤 새 파일)이 ID를 그대로 넘기고, 아티팩트 화면 연결은 그 값을 쓴다.
- Layer 이름은 `LobbyInputNames`의 상수로 옮긴다(값 그대로).

### LR3-8 수신 슬롯의 안 쓰는 Export 걷기 (F3)

**지금**
- `LobbyReceiverSlot`·`ArtifactInputSlot`이 `IExportSystemServices`를 구현한다(`LobbyReceiverSlot.cs:39-47`, `ArtifactInputSlot.cs:60-66`).
- 그런데 등록하는 곳이 없다. 슬롯은 입력 Factory가 만들어 `InGameViewInputContext`로 건넨다(`LobbyInputFactory.cs`).
- 남아 있으면 루트 조회로 우회할 여지가 생긴다.

**바꿀 것**
- 두 슬롯에서 `IExportSystemServices` 구현을 지운다.
- 조회 키 `LobbyInputKey`·`ArtifactInputKey`는 쓰는 곳이 없지만 ServiceKeys 연결 영역이라 지우지 않고 보고만 한다.
- 계획 단계에서 `ExportServices`를 목록으로 부르는 곳이 없는지 다시 확인한다.

### LR3-9 메인 모델 검사는 쓰는 순간 하나로 (P6, 2026-11-19 예외 기준)

**지금**
- 덱 카드를 만들 때 후보 전원의 모델 프리팹을 미리 검사한다(`LobbyMainCards.cs:33`). 같은 검사를 표시 순간에도 한다(`LobbyViewScene.cs:75·103`).
- `MainModelPrefab.Require`는 성공할 때도 보간 문자열을 만든다(`MainModelPrefab.cs:42`).

**바꿀 것**
- 카드를 만들 때 하는 모델 검사(`:33`)를 지운다. 카드는 아이콘과 이름만 쓰므로, 아이콘 검사(`:31-32`)는 그대로 둔다. 카드를 만드는 것이 아이콘을 쓰는 순간이기 때문이다.
- 모델은 처음 표시(씬 시작)와 메인 교체 때 쓰는 순간 검사하고, 없으면 예외로 멈춘다. 사용자 2026-11-19 기준 "봤는데 없다면 예외"와 같다.
- `Require`의 메시지 문자열은 그대로 둔다(계획 TP-6). 검사 함수(`ViewPrefabRules`)가 성공할 때도 그 문자열을 인자로 받기 때문에, 실패 때만 만들려면 검사 함수를 바꿔야 한다. 메인 교체는 사용자 조작 때만 일어나 이득보다 변경이 크다.

**바뀌는 동작**
- 모델이 틀린 후보는 로비 연결 때가 아니라 그 후보를 고를 때 멈춘다.
- 로비 메인 선택 설계 LM2의 "연결 때 후보 외형 확인" 중 모델 부분을 되돌리는 것이라 Q-LR3-1로 정한다.

**바꾸지 않는 것:** 메인을 바꿀 때 복제본을 지우고 새로 만드는 것은 그대로다. 사용자 조작 때만 일어나고, 키별 복제본 보관은 참조·수명이 늘어 이득보다 크다.

### LR3-10 문서

- 팝업 안에서 여는 화면은 UISystem 자식 UI(`OpenChildUI`, 같은 Layer)로 열고 입력 세션을 새로 쥐지 않는다는 규칙을 적는다(D3). 지금 그런 기능은 없고, 규칙만 적는다.
- 2차 설계 머리의 상태 줄을 지금 상태로 고친다. 지금은 "설계 초안"으로 남아 있는데, 실제로는 R2-a~R2-f가 끝났다.

## 4 측정 먼저 (이번 Phase에 넣지 않음)

아래 셋은 코드만 보면 낮음이지만, 고치면 구조나 프리팹이 바뀐다. 사용자 Profiler 기록을 본 뒤 정한다(Q-LR3-4).

| ID | 내용 | 볼 기록 |
|---|---|---|
| P3 | 아티팩트 팝업을 처음 열 때 모델 풀·드래그 모델·보유 슬롯 생성과 `ForceRebuildLayoutImmediate`가 한 프레임에 몰림(`ArtifactPopupView.cs:141-149`, `ArtifactDragDisplay.cs:58-70`, `ArtifactPopupUI.cs:235-267`) | 첫 열기 프레임의 CPU 시간·GC |
| P4 | 끄는 칸이 바뀌면 지난 프리뷰를 지우고, Core 답이 올 때까지 1프레임 비었다가 다시 켬(`ArtifactDragController.cs:262`) | 끌기 중 Canvas 재빌드, 깜빡임이 보이는지 |
| P5 | 로비 글자·덱 패널·아티팩트 UI가 Overlay Canvas 하나를 공유. 덱 호버마다 상세 카드를 두 번 SetActive함(`LobbyDeckPresenter.cs:144-154`) | 덱 호버 때 `Canvas.SendWillRenderCanvases` |

- 기록은 빌드(Development Build)에서 한다: 로비 대기 5초, 덱 카드 호버 왕복, 아티팩트 첫 열기, 아티팩트 끌기.
- P4는 성능보다 의도가 먼저다. 틀린 칸 프리뷰를 남기지 않으려는 것이면 그대로 둔다.

## 5 이 설계 밖 (다른 구역에 걸림 — 설계하지 않음)

| ID | 무엇 | 구역 | 왜 여기서 안 하나 |
|---|---|---|---|
| C1 | 메인 후보·기본 메인을 View가 Core `RunStart.ReadMainOptions`로 직접 묻고, LifeCycle Job 상수 `RunStartJob.DefaultLoadoutKey`를 씀(`LobbyViewSystem.cs:72·100·172`). "기본 메인은 후보 안" 검사도 Core와 View 두 곳(S7) | Core(천명님) | Core가 Buffer 읽기 싱크에 게시해야 고칠 수 있다. 요청은 Core 전달 문서로 |
| C2 | Core 안에서 "후보로 보이는 조건"(`RunStartService.cs:73`)과 "출발 때 받아 주는 조건"(`PlayerLoadoutRosterPlanner.cs:42`, `CharacterRosterRules.cs:27-31`)이 다름. 보인 후보가 출발 때 거절될 수 있음 | Core(천명님) | Core 내부 규칙 |
| G1 | 정적인 방인데 실시간 소프트 그림자 광원 셋. Spot 1 + Point 2라 매 프레임 그림자 시점 13개(`Lobby.unity:1717·1838·1987`, `PC_RPAsset` 추가 광원 그림자 켬) | 그래픽(예은님 `cd301287c`) | 화면 느낌이 바뀌어 아트 확인 필요. 코드 변경 없음 |
| G2 | 시설 라벨 월드 Canvas 셋에 GraphicRaycaster와 Raycast Target이 켜져 있어 매 프레임 UI Raycast에 맞고, 판정기가 버림(`Lobby.prefab:1745·2071·2377`) | 그래픽 프리팹(민형님 `ab8bee559`) | 프리팹만 고치면 되지만 다른 작업자 프리팹 |
| G3 | 로비 Volume에 스크립트를 찾을 수 없는 컴포넌트 둘(Outline `:78`, OasisFog `:264`). Bloom 3.98·DOF 켜짐 | 그래픽 | Missing Script는 지우지 않고 보고만 |
| H1 | 출발 Job이 Lobby 환경음 정지·RunStart 효과음을 냄(`LobbyTransitionJob.cs:45·49`). 환경음 끄기는 View에도 있음(`LobbyViewSystem.cs:145-146`) | 현강님 줄 + Job 연결 줄 `JobRegisterSystem.cs:65`(민형님) | 실행 계층에서 표현을 빼려면 현강님·민형님 줄을 바꿔야 함 |
| H2 | 로비에서 옵션 '런 포기'를 누르면 "현재 전투를 포기하시겠습니까?"가 뜨고, Y를 눌러도 아무 일이 없음(`OptionUI.cs:316-327·354-358`) | 현강님 UI | 공유 메모로 |
| H3 | 옵션 UI가 전투 View·LifeCycle을 직접 조회(`OptionUI.cs:134-137`). 메인 UI의 매 프레임 갱신, 안내 위치 매 프레임 쓰기, 투명 차단판 그리기, 버튼 눌림 Update | 현강님 UI | 공유 메모로 |
| X1 | "Run 메인 찾기" 규칙이 두 벌(`MainCharacterPortrait.cs:80-91`, `MainModelPrefab.cs:17-30`) | 두 사본은 호진 코드. 합칠 자리가 Core 폴더 `BufferSystems/Run`(천명님)이거나, 현강님 `MainCharactorUI.cs:77` 연결을 바꿔야 함 | 자리를 정한 뒤 다음 차수로 |
| — | 공용 체스 말 복제가 전투 래그돌 `CombatUnitRagdoll`을 참조(`ChessPieceClone.cs:34`) | 전투(용근님) | 그대로 둠 |

## 6 정할 것 (권장은 굵게)

- **Q-LR3-1** LR3-9: 메인 모델 검사를 쓰는 순간 하나로 옮길까?
  - **A. 옮긴다.** 11-19 예외 기준을 따른다.
  - B. 연결 때 미리 검사를 남긴다. LM2 그대로다.
- **Q-LR3-2** LR3-1의 "조립을 Initialize로"를 스테이지 맵에도 적용할까? `StageMapViewSystem.cs:80`이 같은 꼴이고 호진 파일이다.
  - **A. 이번에 함께 한다.**
  - B. 로비만 한다.
- **Q-LR3-3** LR3-6: 외부에서 숨겨진 팝업을 UISystem에도 닫았다고 알릴까?
  - **A. 알린다.** 스테이지 맵 화면은 계획 단계에서 확인한다.
  - B. 그대로 둔다. Esc가 한 번 헛도는 것을 받아들인다.
- **Q-LR3-4** §4(P3·P4·P5)를 어떻게 할까?
  - **A. Profiler 기록 뒤 정한다.**
  - B. 지금 설계에 넣는다.

## 7 예상 점수 (알려진 문제 기준, 로비 코드만)

| 기준 | 지금 | 이 설계 뒤 | §5까지 풀리면 |
|---|---|---|---|
| 성능(코드) | 92.5 | 92.5(P6 낮음은 SSOT로 셈) | 92.5~100(§4 측정 결과에 따라) |
| SSOT | 90 | 92.5 | 97.5 |
| Core 경계 | 82.5 | 85 | 100 |
| SOLID | 82.5 | 92.5 | 92.5 |
| 변경 독립성 | 90 | 97.5 | 97.5 |
| FW 계약 | 95 | 100 | 100 |
| UI 규약 | 92.5 | 97.5 | 97.5 |
| 평균 | 89.3 | 94.0 | 약 96~98 |

남는 낮음:
- 이 설계 뒤에도 남는 것: S6(아티팩트 바닥 아트 4×4 고정), D9·D13·D14, F6(N-65로 미룬 슬롯 프리팹), D3(규칙만 적음).
- §5가 풀려야 없어지는 것: S3·S7(X1·C1), S1·S2(C1·H1).

## 8 Phase(안)

| Phase | 항목 | Unity 확인 |
|---|---|---|
| R3-a | LR3-1(+ Q-LR3-2 A면 스테이지 맵) | 로비 진입·재진입, 덱·아티팩트 팝업 열기·닫기, 출발, 스테이지 선택 진입 |
| R3-b | LR3-2·LR3-3·LR3-4·LR3-5·LR3-7·LR3-8 | 아티팩트 끌기·회전·배치·닫기, 덱 카드 고정·선택·닫기, 시설 셋 실행, 출발 거절 안내 |
| R3-c | LR3-6·LR3-9 | 팝업이 열린 채 로비 Canvas가 꺼졌다 켜질 때 Esc 한 번에 닫히는지, 메인 교체·처음 표시 |
| R3-d | LR3-10, 묶음 끝 검토(새 에이전트 하나), Codex 검수 | — |

- Phase마다 멈추고 보고한다.
- 결정 뒤 Task 계획은 `plans/2026-11-19-lobby-refactor-3-plan-Hojin.md`에 쓴다.

## 9 구현 메모 (2026-11-19)

**한 것**
- LR3-1~LR3-10을 R3-a~R3-d에서 구현했다.
- 사용자 Unity 확인은 Ua·Ub·Uc 모두 문제 없음이다. R3-d의 주석·문서 변경은 컴파일 확인 대상이 아니다.
- 실행 기록은 [계획 §10](../plans/2026-11-19-lobby-refactor-3-plan-Hojin.md)이다.

**설계와 다른 점**
- TP-5: 이미 닫힌 상태의 닫힘 알림은 무시한다. 한 줄을 더했다.
- TP-6: `MainModelPrefab`의 메시지 문자열은 바꾸지 않았다.
- 감싸개 생성자에 null 검사를 더했다.

**묶음 끝 검토(새 에이전트 하나)**
- 높음·중간 0, 낮음 8. 이번 차수 점수는 약 9.2/10(SSOT·SOLID·FW·Core·독립성 합침).
- 반영: L1 `PopupViewScope` 맞춤 닫기의 전제 주석, L2 낡은 예외 문구 둘과 M-14 주석의 모델 예외, L4 `IPopupViewHost`의 스테이지 맵 구절, L5 LR3-3 앞 결정 관계(이 문서), L7 LR3-1 독립성 문장(이 문서).
- 그대로 둔 것:
  - L3: 감싸개가 `internal`이 된 것.
  - L5 코드 쪽: `Submit`을 private으로 바꾸는 것.
  - L6: 스테이지 선택 수신 슬롯 둘의 Export와 쓰지 않는 조회 키. 다음 차수 후보.
  - L8: 메인 선택이 `Selected`를 먼저 바꾸고 모델을 표시하는 순서. 실패하면 오류 경계로 멈춘다. 같은 파일을 RM-a(로비 메인 유지)가 함께 고치고 있다.

**예상 점수(알려진 문제 기준, 로비 코드만)**
- 검토의 새 낮음(L3·L6)을 더하면 SOLID 90, FW 97.5로 보아 평균은 약 93이다(§7의 94.0에서 조정).

**같은 파일의 다른 작업**
- RM-a "Run 종료 후 로비 메인 유지"(`2026-11-19-lobby-return-main-*`)가 R3-a 위에 `LobbyViewSystem.cs`·`LobbyMainSelection.cs`를 함께 고쳤다.
- 검토에서 충돌은 없었다. 다만 커밋을 묶을 때 `LobbyViewSystem.cs`는 두 작업의 줄이 섞여 있다.
