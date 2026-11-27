# UI 연결 오류에 고치는 법이 나오게 하기 — 설계 초안 4판 (2026-11-21)

- 요청: 사용자 "나 혼자 고칠 수 있는 거라면 설계 써줘". UI 참조가 비었거나 구성이 틀렸을 때, 오류 문구만 보고 어디서 무엇을 고칠지 알 수 있게 한다.
- 상태: 설계 4판, 코드 변경 없음. **결정 완료(2026-11-21 사용자 "권장안대로"): Q-UR1 A·Q-UR2 A·Q-UR3 B·Q-UR4 B·Q-UR5 A·Q-UR6 A.** 다음은 구현 계획. 사용자가 확인한 목표 넷과 이 설계의 대응은 §10.
- 판 이력: 1판 Codex 검수(높음 2·중간 7·낮음 1) → 2판 → 재검수(보류, 높음 2·중간 5) → 3판 → 재검수(보류, 높음 0·중간 4) → 4판(§9). 4판은 다시 검수받지 않았다.
- 3판의 큰 줄기: **실행 중에는 지금 검사 호출 사슬을 그대로 둔다.** 바뀌는 것은 문구 형식, 화면 하나 안의 직렬화 문제를 한꺼번에 알리는 것, 선택 기능 경로에서 오류 줄을 내지 않는 것 셋이다. 에디터 메뉴는 열린 씬의 검사 화면을 하나씩 따로 찾아 부르므로, 하위 화면을 모아 붙이는 장치(2판의 `Include`·`External`)는 두지 않는다.
- 범위 원칙: **호진님이 만든 C# 파일과 호진님 폴더의 새 파일만** 고친다. 다른 분 파일·공용 기반(`UISystem/Base`, 공용 오류 경계, `GlobalUICanvas`, 공용 규칙 문서)·프리팹 에셋은 고치지 않는다(§2).

## 1. 지금 상태 (2026-11-21 코드 대조)

- **필수 구성:** UI 검사에 실패하면 예외가 난다. 오류 경계(`RuntimeFaultBoundary`)까지 가면 진행이 멈추고 `Debug.LogException(예외)`로 콘솔에만 남는다. 대상 오브젝트가 없어 콘솔 줄을 눌러도 문제 오브젝트로 가지 않는다(오류 경계 생성은 `Factory`, 다른 분 영역).
- **선택 기능:** 실패를 잡아 경고만 남기고 그 기능만 뺀다. 경고는 호진님의 `StageUIConfigurationWarning`(11-21)이 낸다. Hierarchy 경로 + 고치는 법 + 콘솔 클릭 시 오브젝트 강조를 이미 한다. 이 설계의 출발점이다. 지금 경고 자리는 다섯 곳이다.

  | 호출 자리 | 경우 |
  |---|---|
  | `StageScreenRootUI.FindAvailableTrainingScreen` | 훈련소 참조 없음·잘못 배치(대상 없음) / `trainingUI.Validate()` 실패 |
  | `StageMapCanvasView.FindAvailableUnitInfo` | 비전투 유닛 상세 `ValidateComposition()` 실패 / 상세가 씬에 없음(대상 없음) |
  | `OwnedUnitInfoButton`(열기 때) | 자기 `Validate()` 실패 → 경고 후 숨김 |
  | `StageOfferLayoutView.BindUnitInfo` | `unitInfoButton` 없음(대상 없음) |
  | `TrainingSelectionCard.BindUnitInfo` | `unitInfoButton` 없음(대상 없음). 이 칸은 유닛 행에만 필요하고 특성 카드에는 넣지 않음 |

- **문구:** 호진님 UI 24개(§2.1)는 대부분 검사가 있지만 형식이 제각각이다(고치는 법 있는 곳·없는 곳, 영어 문구 섞임). 첫 문제에서 바로 던지므로 빈 칸이 여럿이면 하나씩 고치며 여러 번 재생해야 한다.
- **검사 사슬:** 화면 검사가 하위 화면 검사를 부른다. 예: `StageMapViewSystem.ValidateRoot` → `StageMapCanvasView.ValidateComposition` → `StageSelectPanelUI.Validate` → `DeckEditUI.Validate`(용근님·현강님 파일) → `DeckCombatConfirmUI.Validate`(호진님). 범위 밖 검사가 다시 범위 안 화면을 부르기도 한다.
- **실행 중 상태에 기대는 검사가 섞여 있다.** `StageSelectPanelUI.Validate`는 `UIGroup.Instances`를 돈다. 이 getter는 그룹 준비(상태 변경)를 일으킨다. `OwnerGroup`도 실행 중에 정해지는 값이다. `LobbyBackgroundView`의 `image.canvas`는 읽을 때 캐시를 채운다.

## 2. 혼자 고칠 수 있는 것과 없는 것

| 대상 | 혼자? | 이유 |
|---|---|---|
| 호진님이 만든 UI C# 24개(§2.1)와 `StageMapViewSystem`·`TraitGrowthUI`의 검사·문구 | 가능 | 모두 호진님 작성(Codex 재검수에서도 확인). 다른 분이 고친 줄이 섞인 곳은 바꾼 뒤 메모 |
| `ViewSystem/Common` 아래 새 도우미 | 가능 | 이 폴더 바로 아래 C# 파일은 모두 호진님 것 |
| `Assets/ProjectL/Editor/` 아래 새 폴더의 에디터 도구 | 가능 | 새 파일만 더함 |
| 프리팹 에셋 | 읽기만 | `TrainingUI.prefab`(현강님), `UnitInfoPanel.prefab`(용근님), `ScrollPanelPresentation.prefab`(민형님) 등 작성자가 C#과 다르다. 고치지 않는다 |
| 검사가 없는 다른 분 UI 16개 | 불가 | 기준: `UISystem` 폴더에서 SerializeField가 있고 `Validate`·`Require`가 없는 파일 17개 중, 참조 칸이 없는 `StageOfferUI`(호진님)를 뺀 16개. 대부분 현강님 파일 |
| 범위 밖 검사(`DeckEditUI`·`ScrollPanelPresentation`·`DeckSlotInfo*`·`ValidateChildCanvases` 등)의 문구 | 불가 | 다른 분 파일. 그대로 부르고, 문구도 그대로 |
| `UISystem/Base`에 도우미 두기, 그룹 상태를 바꾸지 않고 읽는 입구 | 불가 | 현강님 영역(공용 기반) |
| 개발 중 화면에 오류 띄우기 | 불가 | 오류 경계·부트는 다른 분 영역. 따로 화면을 만들면 UIBase 등록 규약과 부딪힘 |

### 2.1 영향 범위

- **고치는 C# (호진님 작성, 24개)**
  - StageSelect: `StageSelectPanelUI`, `StageScreenRootUI`, `StageMapCanvasView`, `StageOfferScreenUI`, `StageOfferUI`, `StageOfferLayoutView`, `StageOfferCardView`, `TrainingUI`, `TrainingSelectionCard`, `DeckCombatConfirmUI`, `StageMapSceneRoot`
  - 공용 정보창: `NonCombatUnitInfoUI`, `UnitInfoPanelView`, `OwnedUnitInfoButton`
  - Lobby·Artifact: `LobbyDeckUI`, `LobbyDeckListItemView`, `LobbyCanvasView`, `LobbyBackgroundView`, `LobbySceneRoot`, `ArtifactPopupUI`, `ArtifactPopupView`, `ArtifactSceneRoot`
  - 기타: `EndingRunSummaryUI`(Combat 씬), `TitleUI`(Boot 씬)
  - 그 밖에 `StageMapViewSystem`(루트 검사 호출 쪽).
- **상속으로 함께 바뀌는 형식:** `StageOfferScreenUI`를 상속하는 `StageOfferUI`·`TraitGrowthUI`(둘 다 호진님 작성).
- **그대로 부르는 범위 밖 검사:** `DeckEditUI.Validate`, `ScrollPanelPresentation.ValidateForOpen`, `DeckSlotInfoStats`·`Experience`·`Abilities`·`Ranges`의 `Validate`, `StageMapCanvasView`가 부르는 `ValidateChildCanvases` 등. 부르는 자리·순서·문구가 바뀌지 않는다.
- **범위 밖을 거쳐 다시 불리는 범위 안 화면:** `DeckEditUI.Validate` → `DeckCombatConfirmUI.Validate`, `DeckEditUI`의 상세 패널 → `UnitInfoPanelView.ValidateReferences`. 이 화면들도 UR2의 출력 규칙을 따른다.
- **뺀 것:** `ScrollContentFit`(민형님 작성), `CombatLogUI`·`TurnCostSlot`(앞선 요청, 현강님 파일).

## 3. 목표 모습

필수 구성이 잘못되면 콘솔에 화면마다 이런 오류가 **한 번** 나오고, 같은 내용을 담은 예외가 오류 경계로 간다. 오류 줄을 누르면 Hierarchy에서 그 오브젝트가 강조된다.

```
[UI 연결 오류] TrainingUI 'Training' (UIId.Training) — 2건
위치: StageSelect 씬 > StageSelectCanvas > StageScreenRoot > Training
      (참고: 프리팹 TrainingUI.prefab의 인스턴스)
1) Gold Text (goldText) 칸이 비어 있습니다. TMP_Text가 필요합니다.
   고치는 법: 위 오브젝트의 인스펙터에서 Gold Text 칸에 TMP_Text를 연결하세요.
2) Unit Scroll > Content (unitScroll.content) 칸이 비어 있습니다. [대상: ScrollRect 'UnitScroll']
   고치는 법: 그 ScrollRect의 인스펙터에서 Content 칸에 목록 부모를 연결하세요.
```

- 선택 기능은 지금처럼 **경고 한 줄**만 남고 그 기능만 빠진다. 문구는 같은 형식이다. 오류 줄은 생기지 않는다(콘솔 Error Pause로 멈추지 않음).
- 고치는 법은 **문제가 난 오브젝트의 칸**을 가리킨다. 프리팹 경로는 참고로만 적는다(인스턴스 덮어쓰기 값이 우선하므로 단정하지 않음).
- Play 전에는 메뉴 하나로 **열린 씬**의 직렬화·배치 문제를 찾는다(UR5).

## 4. 설계

### UR1 문제 항목과 보고서 — `UIConfigurationReport`

`ViewSystem/Common/UIConfiguration/` 아래 새 파일들.

- **문제 항목 하나**가 가지는 것(3판 재검수 지적 4):
  - 실제 소유 컴포넌트(문제 칸이 있는 오브젝트).
  - **소유자 기준 필드 경로**(실제 소유자 안에서의 경로, 예: `ScrollRect`의 `content`, `LobbyDeckUI`의 `uniqueTrait.icon`, `abilities[2].icon`).
  - **화면 기준 설명 경로**(검사한 화면에서 따라간 경로, 예: `TrainingUI`의 `unitScroll.content`) — 문구에만 쓰고 식별에는 쓰지 않는다.
  - 필요한 형식(알 때), 종류(비어 있음·개수 다름·구성 틀림), **검사 규칙 ID**(화면 코드가 정하는 짧은 고정 문자열, 예: `"Layout.ChildOfScreen"`), 문제 문장, 고치는 법.
  - **식별자 = 소유 컴포넌트 + 소유자 기준 경로 + 검사 규칙 ID.** 같은 칸의 서로 다른 문제(다른 씬·잘못된 부모)는 규칙 ID가 달라 지워지지 않는다. 같은 칸을 두 화면이 같은 규칙으로 보면 한 번만 남는다.
- **보고서**는 화면 하나(시작 컴포넌트)에 묶이고 항목을 모은다. 모으기 입구:
  - `Require<T>(T value, string path)` — 시작 컴포넌트의 칸. `T`(선언 형식)로 필요한 형식을 안다. 고치는 법은 자동 문장.
  - `Require<T>(Component owner, T value, string path, string fix = null)` — 다른 컴포넌트의 칸(예: `unitScroll`의 `content`).
  - `RequireCount<T>(IReadOnlyList<T> items, string path, int count)` — 목록 칸 수와 빈 칸(`path[i]`).
  - `Fail(Component owner, string path, string ruleId, string problem, string fix)` — 비어 있지는 않지만 구성이 틀림. 규칙 ID를 꼭 받는다. `Require` 계열은 종류별 기본 규칙 ID를 쓴다.
  - `Has(Object value)` — 앞 칸이 비었으면 그 칸에 기대는 뒤 검사를 건너뛴다(NRE 대신).
  - 하위 화면의 `CheckConfiguration`은 부르지 않는다. 하위 화면은 자기 실행 중 입구에서 스스로 검사하고(UR3), 에디터 메뉴는 하위 화면도 따로 찾아 부른다(UR5). 그래서 같은 문제가 두 화면 보고서에 겹치지 않는다. 부모가 하위 컴포넌트의 칸을 직접 보는 경우를 위해 식별자로 중복을 뺀다.
- 칸 표시 이름(`goldText` → `Gold Text`)은 도우미 안의 변환 하나로 에디터·빌드 모두 같게 만든다. 인스펙터 표시와 드물게 다를 수 있다(미확인).
- 위치 문구: 씬 이름 + Hierarchy 경로. 에디터에서는 씬의 프리팹 인스턴스면 프리팹 경로를 참고로 덧붙인다(`#if UNITY_EDITOR`). 빌드에서는 씬·경로만.
- 에디터 메뉴(asmdef 없는 `Assets/ProjectL/Editor`)가 쓰므로 `UIConfigurationReport`·`IUIConfigurationCheck`는 public이다. 화면 쪽 구현은 명시적 구현이라 클래스 겉면에 드러나지 않는다.

### UR2 내보내기 — 필수는 오류, 선택은 경고

- **예외 형식:** `UIConfigurationException : InvalidOperationException`. 시작 컴포넌트와 항목 목록, 다 만든 문구를 담는다. `InvalidOperationException`을 상속하므로 지금 `catch (InvalidOperationException)` 하는 곳은 그대로 잡는다.
- **필수:** `UIConfigurationReport.ThrowIfInvalid(IUIConfigurationCheck check)` — 그 화면의 `CheckConfiguration`을 돌려 항목이 있으면:
  - 선택 기능 범위(아래 조용한 범위) 밖이면 `Debug.LogError(전체 문구, 시작 컴포넌트)` 한 줄을 남긴다.
  - 그리고 `UIConfigurationException`을 던진다.
  - 실행 중 상태 검사 실패도 `UIConfigurationReport.Fail…Throw`(같은 출력 규칙)로 바로 던진다.
- **한 번만 남기기 — 보장 범위(3판 재검수 지적 1):** 보장은 **"새 방식으로 바꾼 검사에서 난 실패 하나가 위로 퍼지는 동안 도우미 오류 줄은 많아야 한 줄"**이다. 예외는 위로 퍼질 뿐 호진님 코드 안에서 다시 잡혀 기록되지 않는다. 범위 밖 검사가 범위 안 화면을 불러 거기서 실패해도 같다. 다음은 보장 밖이다.
  - 범위 밖 검사 자체가 먼저 실패한 경우(예: `DeckEditUI`의 자기 검사): 도우미 오류 줄 없이 지금처럼 그 예외만 전달된다.
  - Unity 생명주기에서 바로 불린 검사(예: `DeckEditUI.Awake` → `Prepare` → `Validate` → 범위 안 화면): 오류 경계 밖이라 그 예외는 Unity가 직접 콘솔에 남긴다(도우미 오류 줄 + Unity 예외 줄).
  - 같은 구성을 나중에 다시 검사하는 경우(씬 연결 때 재검사 등): 그때 또 한 줄이 남을 수 있다. 실행 전체에서 한 번이라는 뜻이 아니다.
  - 공용 오류 경계나 다른 분 파일을 고쳐 전역 중복 제거까지 하지는 않는다.
- **선택:** `UIConfigurationReport.TryOptional(Component owner, string feature, Action validate)` — 
  - **조용한 범위**를 연다(이 동안 아래쪽 어떤 `ThrowIfInvalid`도 오류 줄을 남기지 않음). 범위는 겹쳐 열 수 있고(중첩 수), `try/finally`로 반드시 닫는다. 메인 스레드에서만 쓴다.
  - `validate`(지금 부르던 그대로의 전체 검사 — 직렬화·실행 중·범위 밖 검사 모두)를 부른다.
  - `InvalidOperationException`이 나면 경고 한 줄을 남기고 `false`. `UIConfigurationException`이면 그 소유자·문구를, 아니면(범위 밖 검사) `owner`와 예외 문구를 쓴다.
  - 계약: **동기 실행만**(비동기 작업으로 범위를 넘기지 않음), 경고는 `TryOptional` 호출마다 많아야 한 줄, 안쪽 `TryOptional`이 이미 잡아 `false`를 돌려주면 바깥은 그 `false`로 판단하고 다시 경고하지 않음, `validate`에는 **검사만** 넣는다(바인딩·열기·숨기기는 넣지 않아 그 실패를 삼키지 않음).
- **대상 없음(선택):** `UIConfigurationReport.Warn(Component owner, string feature, string path, string fix)` — 검사할 자식이 아예 없을 때 부모 칸을 가리켜 경고 한 줄. 지금 `StageUIConfigurationWarning.Report`의 자리.
- **선택 여부는 형식이 아니라 호출 자리마다 정한다.** §1 표의 다섯 자리만 선택이다. 같은 화면(`TrainingUI` 등)도 다른 자리에서 필수로 불리면 오류다. `TrainingSelectionCard.unitInfoButton`은 지금처럼 유닛 행에만 확인한다.

### UR3 검사의 두 부분 — `IUIConfigurationCheck`

- 화면은 `void CheckConfiguration(UIConfigurationReport report)`를 명시적으로 구현한다. 여기에는 아래 표의 앞 두 범주만 넣는다.

  | 범주 | 예 | 어디서 |
  |---|---|---|
  | 직렬화 값 | 칸이 비었나, 목록 칸 수 | `CheckConfiguration` |
  | 씬 배치 관계 | 자식인가(`IsChildOf`), 같은 씬인가, `GetComponentInParent<Canvas>(true)`가 같은가, 컴포넌트가 붙어 있나 | `CheckConfiguration` |
  | 등록·서비스·실행 상태 | `UIGroup.Instances`(준비를 일으킴), `OwnerGroup`, `IsRuntimeRegistered`, 서비스·Buffer, 준비·열기·바인딩 | 실행 중 검사(지금 `Validate` 안) |

- **분류 기준 하나 더 — 검사할 값을 어떻게 얻나(3판 재검수 지적 2):** 내용이 배치 관계라도 **검사할 대상 값을 실행 중 상태나 범위 밖 검사 결과에서 얻으면** 실행 중 검사로 남기고, 지금 순서 그대로 둔다. 메뉴는 이것을 보지 않는다고 적는다. 지금 확인된 예:
  - `StageMapCanvasView`의 중첩 Canvas 검사 — 범위 밖 `ValidateChildCanvases()`가 돌려준 허용 Canvas에 기댐.
  - `StageSelectPanelUI`의 멤버 같은 씬·Canvas 검사 — `UIGroup.Instances`로 얻은 멤버가 대상.
- **`CheckConfiguration` 계약:** 상태를 바꾸지 않는다. 읽어도 되는 것은 직렬화 칸, Transform 계층, `gameObject.scene`, `GetComponent…` 찾기, 코드 상수(`ID`·`ParentID`)뿐이다. 범위 밖 검사는 부르지 않는다. **읽을 때 캐시를 채우는 속성은 쓰지 않는다.** 구현 계획에서 파일마다 대조할 후보: `Graphic.canvas`, `TMP_Text.rectTransform`, `LobbySceneRoot`가 읽는 Cinemachine `Follow`·`LookAt`(설치된 패키지에서 캐시 경로 확인됨, Codex). 씬에 저장할 변경 표시가 안 생긴다는 것만으로 내부 상태가 그대로라고 증명되지는 않는다.
- **캐시 속성을 쓰던 검사는 판정을 바꾸지 않는다(3판 재검수 지적 3).** 예: `LobbyBackgroundView`는 `image.canvas`(부모 중 켜져 있고 enabled인 Canvas)를 지정 Canvas와 비교한다. `GetComponentInParent<Canvas>(true)`는 꺼진 Canvas도 찾아 결과가 다를 수 있다. 그래서
  - `CheckConfiguration`에는 "지정 Canvas의 하위인가"(`IsChildOf`)만 넣고,
  - "실제 표시 Canvas가 지정 Canvas인가"(`image.canvas` 비교)는 지금 그대로 실행 중 검사에 남긴다.
  - 판정 자체를 바꾸는 일은 하지 않는다(바꾸려면 §6에 동작 변경으로 적고 따로 결정).
- **실행 중 입구는 지금 `Validate`(또는 `ValidateReferences`·`ValidateComposition`) 그대로다.** 부르는 자리·시점이 같다. 새 모양:
  1. `ThrowIfInvalid(this)` — 이 화면의 직렬화·배치 문제를 모두 모아 한 번에(UR2).
  2. 통과하면 지금의 나머지 검사를 **지금 순서 그대로** 돈다. 등록·실행 상태 검사, 하위 화면의 `Validate()` 호출, 범위 밖 검사 호출이 여기 들어간다. 첫 실패에서 던진다(지금과 같음). 그래서 범위 밖 검사가 실패하면 그 뒤 검사(예: `Instances` 순회)로 넘어가지 않는다.
- **에디터 메뉴는 화면마다 `CheckConfiguration`만 부른다.** 하위 화면도 따로 찾아 부른다. 실행 중 검사·범위 밖 검사는 부르지 않는다.
- **바뀌는 점:** 한 화면의 직렬화·배치 문제는 한꺼번에 알린다. 그런 문제가 있으면 그 화면의 나머지 검사로 넘어가지 않는다. 두 종류 문제가 함께 있으면 직렬화·배치 쪽이 먼저 보인다.
- **안 바뀌는 점:** 각 `Validate`를 부르는 자리·시점, 하위·범위 밖 검사 호출과 그 순서, 예외 종류(`InvalidOperationException` 계열), 필수 실패 시 멈춤, 선택 실패 시 경고 후 그 기능만 뺌.

### UR4 대상 파일 옮기기

- §2.1의 24개 파일 검사를 UR1~UR3으로 옮긴다. 문구는 모두 한국어로.
- `StageMapSceneRoot`: 직렬화 칸 넷과 관계 검사(지금 `ValidateRoot`의 앞부분)를 루트의 `CheckConfiguration`으로 옮긴다. 실행 중 입구 `Validate()`를 새로 두고, 그 안에서 `ThrowIfInvalid(this)` 뒤에 지금처럼 `UI.ValidateComposition()`을 부른다(하위 실행 중 검사 사슬 유지, 재검수 지적 1). 에디터 메뉴는 `StageMapCanvasView`를 따로 찾아 검사한다.
- `StageMapViewSystem`: **루트 없음·출력 카메라 없음 검사는 호출 쪽에 남긴다.** 문구만 한국어로 고치고 `root.Validate()`를 부른다.
- 다섯 선택 자리는 `TryOptional`·`Warn`으로 바꾼다.
- `TrainingUI.RequireField` 같은 파일 안 작은 도우미는 지운다.
- 다른 분이 고친 줄이 섞인 파일은 바꾼 줄을 메모로 정리한다.
- 아래 표는 바꾸기 전후 호출 사슬이 같은지 볼 대응표의 틀이다. 구현 계획에서 24개 모두 채운다.

  | 화면 | 지금 실행 중 입구와 부르는 쪽 | 바꾼 뒤 | 하위·범위 밖 호출 |
  |---|---|---|---|
  | `StageMapSceneRoot` | (없음, `StageMapViewSystem.ValidateRoot`가 대신) | `root.Validate()`를 `StageMapViewSystem`이 부름 | `UI.ValidateComposition()` 그대로 |
  | `StageMapCanvasView` | `ValidateComposition()` ← `ValidateRoot` | 같음 | `StageSelectPanelUI.Validate`, `ValidateChildCanvases` 등 그대로 |
  | `StageSelectPanelUI` | `Validate()` ← `StageMapCanvasView` | 같음 | `DeckEditUI.Validate()` → 그다음 `Instances` 순회 그대로 |
  | … | … | … | … |

### UR5 Play 전 검사 메뉴 (열린 씬만)

- 새 에디터 파일 `Assets/ProjectL/Editor/UIConfiguration/UIConfigurationCheckWindow.cs`, 메뉴 `ProjectL > UI > UI 연결 검사`.
- **편집 모드에서만** 실행한다(재생 중에는 메뉴를 막음). Prefab Stage(프리팹 편집 화면)는 대상에서 뺀다.
- 대상: 열려 있는 일반 씬들에서 **꺼진 오브젝트까지 포함해** `IUIConfigurationCheck` 화면을 찾는다(숨겨진 팝업·템플릿도 검사).
- 각 화면의 `CheckConfiguration`을 한 번씩 부른다(UR3 계약대로 상태를 바꾸지 않음). 같은 문제가 두 화면에서 나오면 식별자로 한 번만 보인다.
- 창에 "위치 · 문제 · 고치는 법"을 보여 주고, 줄을 누르면 그 씬 오브젝트를 선택한다. 그사이 오브젝트가 없어졌으면 "대상이 없어졌습니다"로 표시한다. 콘솔에도 같은 문구를 남긴다.
- 결과 아래에 "이 메뉴가 보는 범위는 직렬화 값·씬 배치뿐이다. 실행 중 상태·범위 밖 검사·그 결과에 기대는 배치 검사·실제 표시 Canvas·필수 루트가 씬에 없는 경우는 보지 않는다. 결과 0건이 씬 전체 정상이라는 뜻은 아니다"를 적는다.
- **심각도 표시:** 메뉴는 실행 중 호출 자리를 모르므로 모든 결과를 "구성 문제"로 보인다. 결과 아래에 "훈련소·유닛 상세처럼 선택 기능으로 불리는 화면은 실행 중에는 경고 후 그 기능만 빠질 수 있다"를 적는다(필수·선택을 메뉴가 판정하지 않음).
- 메뉴가 상태를 바꾸지 않는지는 구현 뒤 사용자가 확인한다(메뉴 실행 전후 씬에 저장할 변경 표시가 생기지 않는지).
- 빌드에는 들어가지 않는다(에디터 폴더).

### UR6 문서

- 새 안내 "UI 연결 오류 고치는 법"을 `docs/superpowers/viewDocs/`에 둔다(오류 문구 읽는 법, 메뉴 쓰는 법, 새 화면에 검사 넣는 법, `CheckConfiguration` 계약과 세 범주 표, 선택 기능 쓰는 법).
- 현강님께는 "같은 도우미를 공용 Base로 옮겨 모든 UI가 쓰는 방안"과 "그룹 상태를 바꾸지 않고 멤버를 읽는 입구"를 제안 메모로만 남긴다(이번에 하지 않음).

## 5. 원칙 점검

- **SSOT:** 문구 형식·위치 계산·고치는 법 기본 문장·필수/선택 출력 규칙이 `UIConfigurationReport` 한 곳에 있다. 화면별 직렬화·배치 조건은 그 화면의 `CheckConfiguration` 한 곳이고, 실행 중 입구와 에디터 메뉴가 같은 함수를 부른다(에디터에 조건을 복제하지 않음). 실행 중 상태 조건은 지금처럼 `Validate` 한 곳.
- **SOLID:** 보고서는 모으기, 출력 함수는 심각도·출력, 화면은 무엇을 볼지, 에디터 창은 찾기·부르기·보여 주기(SRP). 새 화면은 입구만 구현하면 메뉴에 잡힌다(OCP). 인터페이스는 직렬화·배치 검사 하나만 담는다(ISP). 에디터는 인터페이스만 부르고 화면별 분기가 없다(DIP). 모든 구현이 "상태를 바꾸지 않는다"는 계약을 지켜야 메뉴에서 바꿔 끼울 수 있다(LSP) — UR3 계약, 구현 Phase마다의 정적 대조, 사용자의 메뉴 확인으로 지킨다.
- **FW 계약·규약:** 서비스 등록·Builder·Global Context·입력 규약은 바꾸지 않는다(검사 도우미는 서비스가 아님). 필수 구성 누락은 지금처럼 예외로 멈추고, 선택 기능은 지금처럼 경고 후 그 기능만 뺀다(`Assets/AGENTS.md` 예외 규약 — 정상 경로 근거를 계약에 남김). 새 화면을 만들지 않는다.
- **기능 변경의 독립성:** 한 화면의 검사를 고칠 때 UISystem·오류 경계를 고치지 않는다. 다만 공용 도우미·상속 기반(`StageOfferScreenUI`)을 바꾸면 그것을 쓰는 화면 모두에, 범위 밖 검사를 거쳐 불리는 화면을 바꾸면 그 사슬에 영향이 간다(§2.1). 에디터 도구를 지워도 게임은 그대로다.
- **성능:** 검사는 지금처럼 연결·열기 때만 돈다. 매 프레임 코드 없음. 보고서 객체는 검사 한 번에 하나, 문구 문자열은 문제가 있을 때만 만든다. 정상 경로 추가 할당 0은 약속하지 않는다(미확인).

## 6. 바뀌는 것과 안 바뀌는 것

| 항목 | 바뀜 |
|---|---|
| 필수 구성 오류 문구 | 형식 통일, 위치·고치는 법·실제 소유 오브젝트 포함, 한국어 |
| 필수 구성 오류 출력 | 예외 한 줄 → 실패 전파 하나당 화면 오류 한 줄(누르면 강조) + 예외 한 줄. 범위 밖 검사 자체의 실패는 지금처럼 예외만(§4 UR2 보장 범위) |
| 캐시 속성을 쓰던 판정(`image.canvas` 등) | 그대로(실행 중 검사에 남김) |
| 선택 기능 경고 | 같은 형식, 여전히 경고 한 줄(오류 줄 없음) |
| 한 화면의 여러 직렬화·배치 문제 | 첫 문제만 → 모두 한 번에 |
| 실행 중 상태·하위·범위 밖 검사 | 부르는 자리·순서·첫 실패에서 던짐 그대로, 호진님 쪽 문구만 형식 통일 |
| 검사를 부르는 자리·시점·멈추는 동작 | 그대로 |
| 정상 화면의 동작 | 그대로 |
| 다른 분 화면·범위 밖 검사 문구 | 그대로 |
| 프리팹·씬 에셋 | 그대로(고치지 않음) |

## 7. 정할 것

| 번호 | 질문 | 선택지 | 권장 |
|---|---|---|---|
| Q-UR1 | 필수 오류를 콘솔에 어떻게 남길까 | A 실패 전파 하나당 실패한 화면의 오류 한 줄(그 화면의 모든 문제, 누르면 강조) + 예외 한 줄(보장 범위는 UR2) / B 예외 한 줄만(강조 안 됨) / C 문제마다 오류 한 줄 + 예외 | A |
| Q-UR2 | 한 화면의 직렬화·배치 문제를 어떻게 알릴까 | A 모두 모아 한 번에(실행 중 상태 검사는 지금처럼 첫 문제에서) / B 지금처럼 첫 문제에서 멈춤 | A |
| Q-UR3 | 범위 | A §2.1의 24개 전부 / B StageSelect 11개 + 공용 정보창 3개(StageSelect가 기대는 것) 먼저, Lobby·Artifact·Boot·Ending은 다음 묶음 | B |
| Q-UR4 | 에디터 메뉴 검사 대상 | A 열린 씬 + 프리팹 단독 / B 열린 씬만(꺼진 오브젝트 포함, Prefab Stage 제외) / C 빌드 목록의 씬을 모두 열어 검사 | B |
| Q-UR5 | 에디터 메뉴를 이번에 할까 | A 이번에(편집 모드·열린 씬만) / B 실행 중 문구만 먼저, 메뉴는 다음 | A |
| Q-UR6 | 씬에 꼭 있어야 하는 루트가 없을 때 메뉴가 알릴까 | A 이번에는 안 함(실행 중에만 알림, 메뉴는 "보지 않음"이라고 적음) / B 씬별 필수 루트 표를 두고 메뉴가 알림 | A |

결정(2026-11-21 사용자 "권장안대로"): Q-UR1 A, Q-UR2 A, Q-UR3 B, Q-UR4 B, Q-UR5 A, Q-UR6 A.

## 8. Phase (안)

각 Phase 끝에서 남은 호출과 인터페이스가 맞아 컴파일이 깨지지 않게 한다(재검수 지적 7).

- **UR-a 도우미:** UR1·UR2의 새 파일(보고서·예외·조용한 범위·`TryOptional`·`Warn`·인터페이스). `StageUIConfigurationWarning.Report`는 **지우지 않고** 새 `Warn`을 부르는 이름만 남은 통로로 바꾼다(호출자 다섯이 그대로 컴파일, 문구만 새 형식). 화면 동작 변화 없음.
- **UR-b StageSelect + 공용 정보창:** StageSelect 11개, 상속 영향 `StageOfferUI`·`TraitGrowthUI`, 그리고 StageSelect가 기대는 `NonCombatUnitInfoUI`·`UnitInfoPanelView`·`OwnedUnitInfoButton`을 함께 옮긴다. 선택 자리 다섯을 `TryOptional`·`Warn`으로 바꾼다. `StageMapViewSystem`·`StageMapSceneRoot`도 여기서. UR4 대응표 14개분을 채운다.
- **UR-c 나머지:** Lobby·Artifact·Boot·Ending 10개. 호출자가 남지 않으면 `StageUIConfigurationWarning`을 지운다(호진님 파일).
- **UR-d 에디터 메뉴(UR5).**
- **UR-e 안내 문서·메모.**
- **Q-UR3 B일 때 이번 묶음 순서:** UR-a → UR-b → UR-d → UR-e로 끝내고(메뉴는 옮긴 화면만 잡음), UR-c는 다음 묶음으로 미룬다. `StageUIConfigurationWarning.Report(Component, string, string)`의 서명은 UR-c까지 그대로 유지한다.
- 상속형(`StageOfferUI`·`TraitGrowthUI`)은 기반 `StageOfferScreenUI`가 인터페이스를 구현하고, 하위형은 필요하면 기반의 보호 훅으로 자기 칸을 더한다(구현 계획에서 정함).

Phase마다 끝에 Codex 검수를 받는다. 검증은 Unity 컴파일, 일부러 칸 한두 개를 비운 뒤 재생해 문구·강조 확인, 선택 기능(훈련소) 칸을 비웠을 때 경고만 나오고 진행이 멈추지 않는지 확인, 메뉴 실행 결과와 실행 전후 씬 변경 표시 확인(사용자)이다. 새 시험은 만들지 않는다. C#을 바꾸면 보고에 "컴파일 미확인"을 적는다.

## 9. Codex 검수 기록 (모두 읽기 전용, 정적 대조만)

### 9.1 1판 검수 → 2판 반영

| 지적 | 판정 | 2판 반영 |
|---|---|---|
| 1 높음: 에디터 검사가 `UIGroup.Instances`로 그룹 상태를 바꿈 | 수용 | 검사를 둘로 나눔 |
| 2 높음: 일괄 `LogError`가 선택 기능 경고를 오류로 바꿈 | 수용 | 필수/선택 출력 분리(3판에서 보완) |
| 3 중간: 하위 검사 호출로 모으기 끊김·중복 | 수용 | `Include`·`External`(3판에서 둘 다 걷고 실행 중 사슬 유지 + 메뉴가 화면을 따로 찾는 방식으로 바꿈) |
| 4 중간: 프리팹 단독 검사는 씬 배치 판단 불가 | 수용 | 메뉴는 열린 씬만 |
| 5 중간: StageMap 루트 없음 검사는 호출 쪽 | 수용 | 호출 쪽에 남김(3판에서 하위 사슬 보완) |
| 6 중간: 프리팹 적용 단정·작성자 다름 | 수용 | 프리팹 경로는 참고, 에셋 읽기만 |
| 7 중간: 닫은 프리팹 오브젝트는 클릭 대상 불가 | 수용 | 프리팹 단독 안 함, "강조"로 정정 |
| 8 중간: 형식·필드 위치 계약 부족 | 수용 | `Require<T>`(3판에서 소유자·경로 보완) |
| 9 중간: 할당 0 근거 없음 | 수용 | 문구 정정 |
| 10 낮음: 범위 분류 섞임 | 수용 | §2.1 |

### 9.2 2판 재검수 → 3판 반영 ("구현 계획 보류"였음)

| 지적 | 판정 | 3판 반영 |
|---|---|---|
| 1 높음: `ThrowIfInvalid(root)`·`Include`로 바꾸면 하위 실행 중 검사를 부르는 길이 사라짐 | 수용(코드 확인) | UR3 실행 중 입구는 지금 `Validate` 그대로, `Include` 삭제(메뉴가 화면을 따로 찾음). UR4 `StageMapSceneRoot.Validate`가 `UI.ValidateComposition()`을 부름, 대응표 |
| 2 높음: 선택 기능 경로의 아래쪽 검사가 오류 줄을 먼저 남김, 직렬화만 받는 `WarnIfInvalid`는 실행 중·범위 밖 검사를 빠뜨림 | 수용 | UR2 조용한 범위 + `TryOptional`(전체 검사를 부르고 경고 한 줄) |
| 3 중간: 선택 자리 목록에 `TrainingSelectionCard` 빠짐, 대상 없음 보고 계약 없음 | 수용(코드 확인) | §1 표 다섯 자리, UR2 `Warn`, 호출 자리별 선택 |
| 4 중간: `External`이 첫 실패 중단·출력 한 번을 보장 못 함, 범위 밖 → 범위 안 재진입 | 수용 | `External` 삭제, 실행 중 사슬·첫 실패 던짐 유지, UR2 "한 번만 남기기", §2.1 재진입 목록 |
| 5 중간: 직렬화/실행 중 분류 모순, `Graphic.canvas` 같은 캐시 속성 | 수용 | UR3 세 범주 표·계약 |
| 6 중간: 다른 컴포넌트·중첩 필드 위치 계약 부족 | 수용 | UR1 문제 항목(실제 소유자·경로·형식·식별자), `Require(owner, …)` |
| 7 중간: Phase 순서가 호환을 깨뜨림 | 수용 | §8 통로 유지, 공용 정보창을 UR-b로 |
| 기타: 메뉴의 꺼진 오브젝트·Prefab Stage·재생 중·대상 없어짐·"0건 ≠ 정상" | 수용 | UR5 |

### 9.3 3판 재검수 → 4판 반영 ("구현 계획 보류", 높음 0·중간 4)

2판 높음 2건·중간 2건(선택 자리·Phase 호환)·기타는 "설계상 해결", 중간 3건은 "일부"로 판정됐다.

| 지적 | 판정 | 4판 반영 |
|---|---|---|
| 1 중간: "가장 먼저 실패한 화면 한 줄 + 예외 한 줄"은 모든 사슬의 보장이 아님(범위 밖 자체 실패, `DeckEditUI.Awake` 같은 생명주기 직접 호출, 재검사) | 수용 | UR2 보장 범위를 "실패 전파 하나당 도우미 오류 많아야 한 줄"로 좁히고 보장 밖 경우를 적음, §6 |
| 2 중간: 실행 중 값·범위 밖 결과에 기대는 배치 검사는 앞으로 옮길 수 없음, 캐시 getter 후보 더 있음 | 수용 | UR3 분류 기준 추가(값을 얻는 방법), 예 둘, 캐시 후보 목록, UR5 미검사 항목 |
| 3 중간: `Graphic.canvas` → `GetComponentInParent<Canvas>(true)`는 판정이 달라짐 | 수용 | UR3 정적 검사는 `IsChildOf`만, 실제 표시 Canvas 비교는 실행 중에 남김, §6 |
| 4 중간: 중복 식별자가 다른 문제를 지울 수 있음, 경로 기준 불명확 | 수용 | UR1 소유자 기준 경로·화면 기준 설명 경로·검사 규칙 ID, `Fail`에 규칙 ID |
| 기타: 조용한 범위 계약(동기·경고 단위·중첩 `false`·검사만), 메뉴 심각도 표시, Q-UR3 B일 때 묶음 끝, `Report` 서명 유지, 상속형 구현 방식 | 수용 | UR2 `TryOptional` 계약, UR5 심각도, §8 |

실행 기록: 스크래치 폴더 `codex-review-20261121-uiref`(1판)·`codex-review-20261121-uiref2`(2판)·`codex-review-20261121-uiref3`(3판), 세션 저장됨. 4판은 다시 검수받지 않았다.

## 10. 사용자가 확인한 목표와 이 설계 (2026-11-21)

사용자 확인: "UI 규약을 지키면서 상호작용하는 이미지·텍스트는 직접 참조, 오류가 나면 오류 메시지에서 해결 방안, 프리팹화가 되어 있고 같은 것은 프리팹으로 나눈다면 권장안대로".

| 목표 | 이 설계에서 | 비고 |
|---|---|---|
| UI 규약 유지 | 맞음 | UIBase 등록·입력·서비스 조립을 바꾸지 않음. 필수는 예외, 선택은 경고 후 기능 제외(§5) |
| 상호작용 이미지·텍스트는 직접 참조 | 이미 그렇고, 유지함 | 대상 24개는 모두 SerializeField 직접 참조. 이름으로 찾는 곳(`Find("...")`)은 대상에 없음(있는 곳은 `CombatLogUI`·`UnitHUD`, 현강님 파일·범위 밖) |
| 오류 메시지에 해결 방안 | 이 설계의 본론 | 위치·실제 소유 오브젝트·칸·고치는 법(§3, UR1·UR2) |
| 프리팹화·같은 것은 프리팹으로 | **이 설계에 들어 있지 않음** | 아래 |

**프리팹 현황 (호진님 화면, 2026-11-21 정적 대조):**
- 상점·회복(`StageOfferUI.prefab`, 호진님 작성)과 증강(`TraitGrowthUI.prefab`)의 카드는 이미 카드 프리팹 `StageEventOfferDescriptionCard`의 인스턴스로 나뉘어 있다.
- StageSelect 씬의 상점·회복·증강·훈련·유닛 상세·덱 편집 화면은 모두 프리팹 인스턴스다. 씬에 직접 놓인 것은 씬 뼈대(`StageSelectPanelUI`·`StageScreenRootUI`·`StageMapCanvasView`)뿐이다.
- 로비 덱 목록 항목(`LobbyDeckListItemView`)은 `LobbyDeckPanel` 프리팹 안에 있다.
- **예외: 훈련소 카드 9장**(`TrainingSelectionCard`, 유닛 행 7 + 특성 칸 2)은 `TrainingUI.prefab` 안에 하나하나 복사돼 있다. 카드 프리팹으로 나누면 한 장을 고칠 때 나머지도 같이 바뀐다. 다만 `TrainingUI.prefab`의 최초 작성자는 현강님(Twinsgm)이라 **호진님 혼자 고칠 범위가 아니다**. 프리팹 편집은 Codex 몫이기도 하다. 할지 말지는 따로 정한다.
