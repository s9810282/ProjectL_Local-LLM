# 스테이지 선택 비전투 팝업 접기·펴기 설계 (초안, 2026-11-27)

- 요청(호진): 비전투 스테이지 팝업이 열리면 선택을 끝내기 전까지 맵 카메라를 움직이거나 노드 설명을 볼 수 없어 불편하다. 웹 창 최소화처럼 종이를 접어 두고 맵을 둘러본 뒤 다시 펴고 싶다.
- 상태: 설계 초안. 코드·프리팹 변경 없음. Task 계획 전.

## 1. 사용자 결정 (2026-11-27)

| 번호 | 결정 |
|---|---|
| D1 | 적용 범위: 이벤트(회복)·아이템 상점·용병 고용·훈련 팝업. 덱 편집·증강·스킬 강화 팝업은 넣지 않는다. |
| D2 | 접힌 동안 노드를 누르면 무시한다. 이번 노드를 끝내지 않았으니 다른 노드로 갈 수 없다. |
| D3 | 펴기 버튼은 화면 아래 가운데, 맨 아래에 붙이지 않고 조금 올린 자리. 화살표 아이콘 뒤에 버튼 배경 이미지를 둔다. |
| D4 | 접힌 동안 ESC는 지금처럼 설정 창을 연다. |
| D5 | 접기 버튼은 종이 오른쪽 위 빈 공간. 아이콘은 유닛 정보 화면 오른쪽 위의 뒤로가기 아이콘을 쓰되 화살표가 아래를 향하게 돌린다. 펴기 버튼은 같은 아이콘을 위로 향하게 돌린다. |
| D6 | 접기 = 종이가 말리는 연출, 펴기 = 종이가 펼쳐지는 연출(지금 닫기·열기 연출과 같음). |

## 2. 지금 구조 (코드 확인)

- 팝업 화면: 아이템 상점·용병 고용은 `StageScreenRootUI.ShopScreen`(`StageOfferUI`), 이벤트(회복)는 `RecoveryScreen`(같은 `StageOfferUI` 형식의 다른 인스턴스), 훈련은 `TrainingUI`. 모두 공용 두루마리 `ScrollPanelPresentation`을 쓴다(`IScrollPopupDisplay`).
- 컨트롤러: 상점·용병·훈련은 `ShopPopupController`, 이벤트는 `RecoveryPopupController`. 열기·닫기 수명은 둘 다 `StagePopupViewLifetime` 하나가 맡는다(덱 편집도 같은 부품을 쓴다).
- 두루마리: `PlayClose()`는 말리며 내려가고 배경을 밝힌다. 숨은 뒤에는 루트 CanvasGroup·딤의 Raycast가 꺼져 맵을 가리지 않는다. `PlayOpen()`은 올라오며 펼친다. 내용(`ContentRoot`) 입력은 다 펴진 뒤(`IsFullyOpen`)에만 켜진다. 지금은 닫을 때만 `PlayClose()`를 부르고, 그때 `Closed` 알림을 받아 논리 화면을 닫는다(`StagePopupViewLifetime.CloseThen`).
- 입력 Layer: 팝업이 열리면 `PopupInputSession`이 Layer를 `StageSelectionInputLayers.Popup`(공용 맵 = 설정 열기만)으로 바꾸고, 닫히면 `Selection`(맵 선택 + 공용 맵)으로 돌린다.
- 맵 입력 판정(`StageMapViewScope`): 노드 호버·배경 끌기·휠은 `IsMapIdle()`, 노드 진입은 `CanEnterNode()` = `IsMapIdle()` + 선택 화면 표시. `IsMapIdle()`은 팝업이 하나라도 열려 있거나 Layer가 맵 선택이 아니면 거짓이라, 팝업이 열린 동안 맵 입력이 모두 꺼진다.
- `StageMapInteraction`은 이미 두 판정을 따로 받는다(`canInteractWithMap` = 호버·끌기·휠, `canEnterNode` = 노드 진입). 노드를 눌렀는데 진입이 안 되면 그 누름을 무시한다.

## 3. 설계

### MN1. 접힘은 팝업 수명 안의 상태다

- `StagePopupViewLifetime`에 `IsMinimized`와 `Minimize()`·`Restore()`를 둔다. 접어도 팝업은 논리적으로 열린 채다(UISystem 화면·입력 세션·컨트롤러 그대로). 이번 노드의 선택은 끝나지 않는다.
- `Minimize()`: 열려 있고, 닫는 중이 아니고, 두루마리가 다 펴졌을 때만. 두루마리 `PlayClose()`를 부르고(닫기 알림은 구독하지 않음) 입력 Layer를 MN2의 접힘 Layer로 바꾼다.
- `Restore()`: 접힌 상태일 때만. 입력 Layer를 `Popup`으로 되돌리고 두루마리 `PlayOpen()`을 부른다.
- 접힌 채 닫히는 경우(외부 Hide·씬 이탈·오류·폐기)는 접힘 상태를 지우고 펴기 버튼을 숨긴다. 닫기 경로(`CloseThen`)는 접힌 상태에서 들어오지 않는다(내용 입력이 꺼져 있어 닫기 버튼을 누를 수 없음). 들어오면 펴지 않고 바로 닫는다.
- 덱 편집도 같은 부품을 쓰지만 접기 버튼이 없으므로(MN4) 접힘에 들어가지 않는다.

### MN2. 접힌 동안의 입력 Layer

- 새 Layer `StageSelectionInputLayers.PopupMinimized` = 이름 `StageMapPopupMinimized`, 맵 선택 액션 맵 + 공용 맵. 이름이 달라 `Selection`과 구별된다(Layer는 이름으로 같음을 판정).
- 공용 맵이 켜져 있어 ESC는 지금처럼 설정 창을 연다(D4).
- `PopupInputSession`에 지금 수명을 쥔 채 허용 Layer만 바꾸는 입구를 더한다(토큰 확인, 다른 소유자면 예외). 닫을 때 복귀 Layer는 그대로 `Selection`이다.

### MN3. 맵 둘러보기 판정

- `StageMapViewScope`에 `CanBrowseMap()`을 둔다: `IsMapIdle()`이거나, (팝업이 하나 접혀 있고 + 결과를 기다리지 않고 + 맵 문맥이 안정 + 맵이 상호작용 가능 + Layer가 `PopupMinimized`).
- `StageMapInteraction`의 `canInteractWithMap`과 호버 Tick(`TickHover`)이 `CanBrowseMap()`을 쓴다. 카메라 끌기·휠·노드 호버·노드 설명 상자가 접힌 동안 동작한다.
- `CanEnterNode()`는 바꾸지 않는다. 팝업이 열려 있으면(접혀 있어도) 거짓이라 노드를 눌러도 무시된다(D2).
- 다른 판정(덱 열기·증강 열기·개발 도구·비전투 복원 등)은 계속 `IsMapIdle()`을 본다. 접힌 동안 그것들은 열리지 않는다.

### MN4. 접기·펴기 버튼은 팝업 화면 안의 위젯

- 새 위젯 `ScrollPopupMinimizeControl`(MonoBehaviour, `UIBase` 아님 — 이미 등록된 팝업 화면 내부의 세부 위젯):
  - 접기 버튼: 두루마리 `ContentRoot` 안 오른쪽 위. 종이와 함께 말리고, 다 펴졌을 때만 눌린다(두루마리 내용 입력 규칙 그대로).
  - 펴기 버튼: 팝업 화면 루트 아래, `ScrollPanelPresentation` 밖(두루마리가 숨으면 그 안의 입력이 꺼지므로). 화면 아래 가운데에서 조금 올린 자리(D3). 버튼 배경 이미지 + 화살표 아이콘.
  - 입력은 `UIInputBinding`·`IUIInputReceiver`(Button 클릭·Submit 유지, `onClick` 리스너 없음).
  - 펴기 버튼은 접힘 상태이고 두루마리가 다 숨었을 때만 보인다. 펴기를 누르면 바로 숨긴다.
- 아이콘: 뒤로가기 아이콘 스프라이트를 그대로 쓰고 RectTransform 회전으로 방향을 정한다(접기 = 아래, 펴기 = 위). 새 그림은 만들지 않는다.
- 화면 연결: `IScrollPopupDisplay`에 선택 참조 `MinimizeControl`을 더한다. `StageOfferUI`(상점·회복 두 인스턴스)·`TrainingUI` 프리팹에만 연결한다. 같은 기반을 쓰는 증강·스킬 강화·덱 편집 화면은 비워 둔다(접기 기능을 쓰지 않는 화면이라는 명시적 선택, 비우면 버튼이 없음).
- 컨트롤러(`ShopPopupController`·`RecoveryPopupController`)는 화면의 위젯을 수명 부품의 `Minimize`·`Restore`에 묶기만 한다.

### MN5. 접힌 동안 팝업 안에서 연 하위 창

- 상점·훈련에서 유닛 상세 같은 하위 창(UISystem 자식 UI)이 열린 채 접으면, 접을 때 하위 창을 닫는다(권장). 하위 창은 두루마리 밖일 수 있어 접힌 맵 위에 남지 않게 한다.

### MN6. 기록·공유

- 바뀌는 곳은 모두 스테이지 선택·공용 팝업 쪽(호진 영역)이다. 화면 클래스(`StageOfferUI`·`TrainingUI`·`StageOfferScreenUI`)와 두 프리팹에 현강님 작성 줄이 있으면 변경 정리 메모를 남긴다.
- 프리팹 배치(버튼 자리·크기·배경 이미지·아이콘 회전)는 Codex 몫, C#은 Claude 몫이다.

## 4. 원칙 점검

- SSOT: 접힘 상태는 `StagePopupViewLifetime` 한 곳. 맵을 만져도 되는지는 `CanBrowseMap()` 한 곳, 노드 진입은 기존 `CanEnterNode()` 그대로. 두루마리 연출은 기존 `PlayClose`·`PlayOpen`을 다시 쓴다(새 연출 코드 없음).
- SOLID: 위젯은 표시·입력만, 수명 부품은 상태·입력 Layer, 맵 판정은 Scope가 맡는다. 두루마리 부품·입력 서비스(GlobalSystem)는 바꾸지 않는다.
- FW·UI 규약: 새 화면 등록 없음(등록된 팝업 화면 내부 위젯). 버튼 입력은 `UIInputBinding`. 필수 참조 누락은 예외, 선택 참조(`MinimizeControl`)는 접기 미사용 화면의 명시적 선택.
- 기능 독립성: 접기를 쓰지 않는 팝업·전투·로비는 동작이 같다. 노드 진입 판정과 비전투 복원 경로는 그대로다.

## 5. 정할 것

| 번호 | 질문 | 권장 |
|---|---|---|
| Q-MN1 | 접힌 동안 하위 창(유닛 상세 등)이 열려 있으면 | A: 접을 때 닫는다 / B: 하위 창이 열려 있으면 접기 버튼을 막는다 |
| Q-MN2 | 접힌 동안 다른 노드에 마우스를 올리면 지금처럼 노드 강조·연결선 표시도 할지 | A: 설명 상자와 함께 지금 호버 표시를 그대로 보인다 |
| Q-MN3 | 펴기 버튼에 키 입력을 줄지 | A: 마우스 클릭·Submit만(새 단축키 없음) |
| Q-MN4 | 펴기 버튼이 나타날 때 연출 | A: 두루마리가 다 숨은 순간 바로 보인다(새 연출 없음) |

## 6. Phase(안)

- MN-0 확인: 세 화면 루트에 두루마리 밖의 전체 화면 Raycast 그래픽이 있는지(있으면 접힌 동안 맵을 가림), 하위 창 목록, 작성자 줄.
- MN-a 수명·입력: `StagePopupViewLifetime` 접힘 상태, `PopupInputSession` Layer 바꾸기 입구, `PopupMinimized` Layer.
- MN-b 맵 판정: `CanBrowseMap()`, 호버 Tick·맵 입력 연결.
- MN-c 위젯·연결: `ScrollPopupMinimizeControl`, `IScrollPopupDisplay` 선택 참조, 컨트롤러 둘 연결. Codex가 프리팹 셋(`StageOfferUI` 두 인스턴스·`TrainingUI`)에 버튼 배치.
- MN-d 문서·검토: 사용 안내, 변경 정리 메모, 묶음 끝 검토.

## 7. Unity 확인(구현 뒤)

1. 이벤트·아이템 상점·용병 고용·훈련 팝업에서 접기 버튼이 종이 오른쪽 위에 보이고, 누르면 종이가 말리며 숨는다.
2. 접힌 동안 카메라 끌기·휠·노드 호버·노드 설명 상자가 동작한다.
3. 접힌 동안 노드를 눌러도 아무 일도 없다.
4. 접힌 동안 ESC로 설정 창이 열리고, 닫으면 접힌 상태로 돌아온다.
5. 화면 아래 가운데(조금 올린 자리)의 펴기 버튼을 누르면 종이가 펼쳐지고 팝업을 다시 쓸 수 있다.
6. 덱 편집·증강·스킬 강화 팝업에는 접기 버튼이 없다.
7. 접힌 채 씬을 떠나거나 다시 들어와도 버튼이 남지 않고, 돌아오면 팝업이 정상으로 다시 열린다.
