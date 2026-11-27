# DB SO 실시간 반영(에디터 전용) 설계 초안

> 상태: **결정 완료(2026-11-17 사용자). Task 계획 [db-so-live-reload-plan](../plans/2026-11-17-db-so-live-reload-plan.md)(LR-0~LR-d). LR-a~LR-c 구현 완료(Unity 확인 Ua·Ub·Uc 문제 없음 — 사용자), 구현 메모는 §12.**
> - Q-LR1 = "바로"(사용자 "원하는 건 필드 색·카메라 조작처럼 바로") — 방향은 §10, §4 표(A 기준)는 버림.
> - Q-LR7 = B(사용자 "다른 것과 통일, 일괄 테스트를 위한 구조").
> - Q-LR9 = A(사용자 "Core 측은 안 해도 됨") — Core 코드 무변경, Core 값은 다음 전투 준비부터.
> - Q-LR5 = A, 공유 메모도 없음(사용자 "View 측 작업만, 다른 영역도 안 해도 됨").
> - Q-LR2~Q-LR4·Q-LR6 = 권장 A(사용자 "계획 세우고 7기준으로 검토").
> - Q-LR8 = 계획 TP-1 B(사용자 "B: 색·카메라 즉시 유지"): ② 다시 세우기 + ① 가벼운 다시 적용은 필드 색·카메라 두 자리로만. 유닛 연출 값은 ①에 넣지 않고 ②가 맡는다.
> 2판 바뀐 것: 이미 있는 필드 색·카메라 실시간 신호를 공통 신호 하나로 옮김(LR4), §4 반영 시점을 "다시 읽는 순간" 기준으로 풀어 씀, Q-LR1에 A+(유닛 연출 값은 같은 전투의 다음 공격부터) 추가.
> 요청(2026-11-17 사용자): "지금 SO로 되어 있는 데이터들, InGame·View 그룹 가리지 말고 런타임에도 수정이 반영되게. 빌드에서는 참조가 안 돼야 한다."
> 읽는 법: §1 지금 구조 → §2 목표·범위 → §3 설계 LR1~LR6 → §4 반영 시점 표 → §6 정할 것.

---

## 1. 지금 구조 (코드로 확인한 사실)

### 1.1 DB는 부트 때 한 번 찍는다

- `GameBootstrap`(`ViewSystem/Boot/GameBootstrap.cs:177`)이 `DataBaseFactory.Create(databaseCatalog)`를 **재생마다 한 번** 부른다.
- 그룹 Factory(`InGameDataBaseFactory`·`ViewDataBaseFactory`·`RenderDataBaseFactory`)가 표 객체를 만들고, 표 생성자가 SO의 `GetData()`를 불러 자기 사전에 넣는다(예 `UnitTable`의 `_dataByKey`).
- 그 뒤 SO를 다시 읽는 곳은 없다. 그래서 재생 중 SO를 고쳐도 표는 부트 때 값이다.
- 그룹 사이 검사도 Factory에 있다(`ValidateTargetingReferences`, 성장 특성 목록 검사 `TraitGrowthCatalogValidator`, 플레이어 스킬 주인 검사 등). 잘못된 값은 부트에서 멈춘다.

### 1.2 SO는 두 꼴이다

| 꼴 | `GetData()` | 예 | 재생 중 SO를 고치면 지금 |
|---|---|---|---|
| A 새 값 | 부를 때마다 새 불변 Data(DB 규칙 P2) | InGame 24개 전부, View `Haboob`·`Rockfall`·`LobbyMotion`·`ObjectVisual`·`TerrainVisual`·`*.ToData()` 꼴 등 | 표가 옛 값을 계속 든다 |
| B 직렬화 객체 그대로 | SO가 든 `[Serializable]` 객체를 그대로 내줌 | View `UnitVisual`·`TraitVisual`·`CombatPresentationSettings`·`StageFieldView`·`InputSettings`·`Railway`·`ThornField`·`StageViewProp`·`Tutorial`·`CategoryVisual`, Render 셋 | 그 객체가 같은 객체로 남아 있으면 일부는 이미 바뀌어 보인다. Unity가 안쪽 객체를 새로 끼우는지는 확인 안 됨(필드 색 설계 U-0) |

- (2026-11-17 검토 정정) `CombatCameraSettingsSO`는 DB에 없다 — DB 코드에 그 필드가 없고 씬 바인딩 `CombatSceneCameraBinding.settings`만 참조한다(`StageViewProp_Chapter2_*`에 옛 직렬화 값만 남음). 아래 "9종"과 LR4의 "스테이지 표시 표로 다시 읽음"은 이 점에서 틀렸고, 계획 2판 TP-15가 바로잡는다(카메라 SO는 View 입력으로 보되 후보 DB는 만들지 않음).
- 아이템 SO 58개(InGame 24·View 31·Render 3), 아이템이 참조하는 입력 SO 9종(`CombatAttackPresentationSO`·`CombatCodeMotionSO`·`CombatProjectileSO`·`CombatUnitAnimationSO`·`CombatUnitReactionPresentationSO`·`CombatCameraSettingsSO`·`StageNodeHoverStyleSO`·`CombatMapTileSetSO`·`TornadoPresentationSettingsSO`). 모두 네임스페이스 `ProjectL.Systems.DataBaseSystem.Data` 아래다.

### 1.3 쓰는 쪽은 대부분 "표"를 들고, 일부만 "값"을 든다

- **표를 들고 쓸 때 묻는 곳(대부분):** Core `CharacterRosterService`·`ShopService`·`StageGeneratorSystem`·`StageServiceManager`·`RunStartService`·`RunDeckService`·`BattleEntryService`·`ArtifactEditingService`, View `TutorialViewSystem`, UI `UnitCardUI`·`DeckEditUI`, 로비·스테이지 맵의 표 인자 대부분. → **표 안 값만 바꿔 끼우면 다음 조회부터 새 값이 나온다.**
- **값을 한 번 붙잡는 곳(예외):**

| 곳 | 붙잡는 것 | 언제 | 영역 |
|---|---|---|---|
| `CombatViewSystem._displayTables` | 필드·레일·가시밭·낙석·하붑·연출 설정 Data, 소리 프리셋·큐 값·상태 줄 표 | 서비스 수명(InitData 한 번) | 우리 |
| `CombatViewSystem._inputSources` | 위 묶음 참조 | 첫 입력 생성 때 한 번 | 우리 |
| `CombatUnitPresentationValues` | 유닛 연출 값(공격·반응·클립) | 전투마다(`Configure` 때 비움) | 우리 |
| `CombatAdvanceService._settings` | 적 AI 조정값 | 서비스 수명 | Core(천명님) |
| `ItemInventoryService._definitions` | 아이템 정의 목록 | 서비스 수명 | Core(천명님) |
| `MapProgressBuffer` | 맵 목록 등록 | 서비스 수명 | Buffer(천명님) |
| `UnityInputBridge` | 입력 설정·액션 복제 | 서비스 수명 | GlobalSystem(민형님) |
| `RenderSystemGroup` | Render 표(이펙트·빛·재질) | 서비스 수명 | GlobalSystem(민형님) |
| `LobbyViewSystem` | 아티팩트 팝업 설정 `Config` | 서비스 수명 | 로비(호진님) |
| `StageMapViewSystem` | 맵 표시 `Config` | 서비스 수명 | 스테이지 맵(호진님) |

- Core 전투 상태는 전투 준비 때 유닛 수치 등을 복사한다. 전투 중 표가 바뀌어도 그 전투는 옛 값이다(Core 규칙, 이 설계는 바꾸지 않음).

### 1.4 이미 있는 실시간 반영 둘

- 필드 색: `StageFieldViewDataSO.OnValidate` → 정적 신호 `StageFieldViewData.EditorChanged` → `FieldView`가 전투 중 바로 다시 그림(필드 색 DB 설계 FC3, `#if UNITY_EDITOR`).
- 카메라 조작: `CombatCameraSettingsSO.EditorRevision`(`OnValidate`마다 +1) → `CombatCameraSession`이 매 Tick 비교해 다시 읽음.
- 둘 다 SO 하나 전용이다. 공통 장치는 없다.

---

## 2. 목표와 범위

- **목표:** 에디터 재생 중 DB에 든 SO(InGame·View 그룹 전부와 그 아래 입력 SO)를 고치면, DB 표가 새 값을 내준다. 표를 들고 쓰는 곳은 고치지 않아도 다음 조회부터 새 값을 쓴다. 값을 붙잡는 우리 영역은 다음에 다시 읽는 때(다음 전투 진입) 새 값을 쓴다.
- **빌드:** 새 코드와 연결 줄은 모두 `#if UNITY_EDITOR`다. 빌드(개발 빌드 포함)에는 감지·다시 읽기·신호가 없고, 표는 지금처럼 부트 때 한 번 찍힌다(P-LR1).
- **범위 밖:**
  - 전투 중 바로 반영(진행 중인 표시·재생 부품을 다시 만드는 것). 이미 있는 필드 색·카메라만 그대로(Q-LR1).
  - Core 전투 상태에 이미 복사된 값(그 전투는 옛 값).
  - 프리팹·재질 등 SO가 아닌 에셋의 변경, 이미 만든 인스턴스.
  - 재생 중 새로 생긴 선택 표(부트 때 없던 강화·성장 등): 다음 재생부터(P-LR6).
  - 다른 영역의 붙잡은 값(§1.3 표 아래 일곱 줄): Q-LR5.

---

## 3. 설계

### LR1. 감지는 한 곳 — 에디터 변경 사건 (Q-LR3)

- 새 에디터 전용 파일 하나가 `UnityEditor.ObjectChangeEvents.changesPublished`를 받는다. 인스펙터 수정·Undo·Redo가 남기는 "에셋 속성 바뀜" 사건만 본다.
- 저장·외부 변경(도구가 Undo 없이 쓴 에셋, git으로 바뀐 에셋)은 `AssetPostprocessor.OnPostprocessAllAssets`로 함께 받는다.
- 대상 판정 규칙 하나: 바뀐 객체가 `ScriptableObject`이고 형식의 네임스페이스가 `ProjectL.Systems.DataBaseSystem.Data`로 시작하면 DB 입력 SO다. 목록에 없는 같은 형식 에셋(쓰지 않는 스테이지 등)을 고쳐도 다시 읽지만 결과가 같아 해가 없다.
- 재생 중이고 DB가 등록됐을 때만 표시를 남기고, 다시 읽기는 `EditorApplication.update`에서 프레임마다 많아야 한 번 한다(슬라이더를 끄는 동안 사건이 많아도 한 번).
- SO 파일 67개에 `OnValidate`를 더하지 않는다(Framework `DatabaseItem`은 바꿀 수 없고, 다른 작업자 파일이 많다).

### LR2. 다시 읽기는 부트와 같은 길 — 후보 DB (Q-LR2)

- 다시 읽을 때 `DataBaseFactory.Create(catalog)`를 **그대로** 한 번 더 불러 후보 DB를 만든다. 표 생성자의 `Validate`, 그룹 사이 참조 검사, 성장 특성 목록 검사가 부트와 똑같이 돈다(검사 원본은 지금 코드 하나).
- 후보를 만드는 동안 예외가 나면 산 DB는 그대로 두고 경고를 남긴다(LR5).
- Factory·표·SO 파일은 바꾸지 않는다.

### LR3. 산 표의 안을 후보 표 것으로 바꿔 끼운다 (Q-LR2)

- 쓰는 쪽은 산 표 객체를 들고 있다. 그래서 **표 객체는 그대로 두고, 그 안의 필드만** 후보 표의 필드로 바꾼다. 쓰는 쪽은 아무것도 고치지 않아도 다음 조회부터 새 값을 받는다.
- 짝 맞추기: 산 DB와 후보 DB의 InGame·View 그룹 객체(`InGameDataBase`·`ViewDataBase`)에서 표 조회 속성을 이름으로 짝짓는다. 같은 표가 두 속성에 나오면(예 `ArtifactBoardConfig`) 한 번만 바꾼다.
- 바꾸기: 두 표의 구체 형식이 같을 때만, 그 형식(과 부모 형식)의 인스턴스 필드를 후보 → 산 표로 복사한다(에디터 전용 리플렉션 한 함수). 표는 만들 때 채우고 읽기만 하는 조회 객체라, 한 프레임 안에서 필드를 바꿔도 쓰는 쪽은 바뀐 앞뒤만 본다.
- 다른 표를 참조하는 표(`StageViewPropTable`·`StageEnvironmentVisualTable` ← `ViewStageTable`)는 복사 뒤 후보의 바탕 표를 가리킨다. 후보 표들은 한 번에 만든 일관된 묶음이라 값이 맞다.
- 산 쪽이 비어 있고 후보에만 있는 선택 표, 형식이 다른 표는 바꾸지 않고 "다음 재생부터"를 한 번 알린다(P-LR6).
- Render 그룹은 바꾸지 않는다(Q-LR6).

### LR4. 다시 읽었다는 신호 하나 — 모든 실시간 반영이 이것만 본다 (Q-LR7 B)

- 같은 파일이 에디터 전용 `Revision`(다시 읽을 때마다 +1)과 `Reloaded` 사건을 낸다. "DB 입력 SO가 바뀌어 표가 새 값이 됐다"는 사실의 원본은 이것 하나다.
- 받는 쪽은 두 꼴뿐이다.
  - **다음에 다시 만들기:** 판 번호를 기억했다가, 다시 만드는 때(전투 연결 등) 번호가 다르면 새로 만든다(LR6).
  - **바로 다시 읽기:** `Reloaded`를 받아 그 자리에서 표에 다시 묻는다. 지금 바로 반영하는 둘(필드 색·카메라)을 여기로 옮긴다.
- **필드 색:** `StageFieldViewDataSO.OnValidate`·`StageFieldViewData.EditorChanged`·`BindEditorOwner`·`_editorOwner`·`IsSameEditorSource`를 걷는다. 전투 표시가 `Reloaded`를 받아 필드 설정 표에서 지금 설정을 읽고 `FieldView`에 색을 다시 넣게 한다(색·`fillAlpha`만, 모양 값은 다음 전투 — FC3 범위 그대로). 표에는 등록된 SO만 있으므로 "다른 필드 SO의 신호를 거르는" 장치(묶음 끝 검토 L2)가 필요 없어진다. 인스펙터가 안쪽 객체를 새로 끼우는지(U-0)도 상관없어진다 — 표가 `GetData()`로 다시 읽기 때문이다.
- **카메라 조작:** `CombatCameraSettingsSO.EditorRevision`·`OnValidate`를 걷는다. 카메라 시점이 공통 `Revision`을 비교하고, 바뀌면 지금 스테이지의 카메라 설정을 DB 길(스테이지 표시 표)로 다시 읽는다. SO를 직접 들지 않는다.
- 그래서 SO 파일에는 실시간 반영용 코드가 하나도 남지 않는다. 새 값을 바로 보고 싶은 곳이 생기면 같은 신호를 받는 줄 하나만 더한다(일괄 시험용 구조).

### LR5. 값이 잘못됐을 때 (Q-LR4)

- 후보 DB 만들기가 실패하면(타이핑 중 0, 빈 참조 등) 산 DB를 그대로 두고 콘솔 경고를 남긴다. 같은 문구는 다시 남기지 않는다. 값이 고쳐져 후보가 성공하면 "다시 읽음" 한 줄과 함께 바꿔 끼운다.
- 오류 경계(F1)로 게임을 멈추지 않는다. 그 값으로는 다음 재생의 부트가 멈춘다는 것을 경고 문구에 적는다.
- 꼴 B SO(직렬화 객체 그대로)는 Unity가 그 객체를 바로 고치므로, 잘못된 값이 쓰는 쪽에 바로 보일 수 있다. 지금도 그렇고 이 설계로 막지 못한다(P-LR5).

### LR6. 우리 영역의 붙잡은 값

- `CombatViewSystem`: 전투 연결(`OnCombatSceneLoaded` 씬 로드 −195) 직전에 판 번호가 바뀌었으면 `_displayTables = CombatDisplayTables.From(view)`로 다시 만들고, 입력 재료 묶음 `_inputSources`도 비운다(다음 첫 입력 생성 때 새 묶음). 다시 만들기가 실패하면 옛 묶음을 쓰고 경고(LR5와 같음). 전투 중에는 바꾸지 않는다.
- 유닛 연출 값 보관(`FieldUnitPresenter._presentationValues`, 외형 키별 공격·반응·클립 값): 지금은 전투 진입(`Configure`)에서만 비운다. Q-LR1 A면 그대로(다음 전투부터), A+면 `Reloaded`에서도 비워 같은 전투의 다음 공격·피격부터 새 값을 읽는다(이미 시작한 연출은 끝까지 옛 값).
- 특성 확인 환경 `TraitActivationPreviewHost`(자기 DB를 따로 만듦): 등록하지 않는다(P-LR7).
- 필드 색·카메라는 LR4대로 공통 신호로 옮긴다(Q-LR7 B).

---

## 4. 반영 시점 표 (Q-LR1 A 기준 — 3판에서 버림, 지금 구조가 언제 다시 읽는지의 기록으로 남김. "바로"의 구조는 §10)

"다음에 다시 읽을 때"는 그 값을 쓰는 코드가 **표에 다시 묻는 순간**이다. 표 안은 SO를 고친 다음 프레임에 이미 새 값이고, 그 뒤 언제 새 값이 보이는지는 쓰는 코드가 언제 묻느냐로 정해진다. 코드로 확인한 순간은 아래와 같다.

| 고친 SO | 다시 묻는 순간 = 반영되는 때 | 근거 |
|---|---|---|
| 유닛 수치·지정 방식·특성(`Unit_*`·`TargetingMethod`), 스테이지 전투 데이터(적 배치·필드·경제), 전투 아이템 정의 | **다음 전투 준비** — 스테이지 맵에서 전투 노드에 들어가 Core가 전투 정의를 만드는 순간. 진행 중인 전투는 Core가 준비 때 복사한 값이라 끝까지 옛 값 | `DatabaseBattleInitializationSource.Read`·`BattleEntryService`가 진입 때 표를 읽음 |
| 보유 캐릭터 수치 표시·성장 판단 | **다음 계산 때** — 정보창·덱 편집을 다시 열거나 성장 판단을 다시 할 때 | `CharacterRosterService`·`CharacterStatsQueryService`가 부를 때마다 유닛 표에서 다시 계산 |
| 맵 모양·스테이지 후보 | **다음 챕터 진입** — 맵을 새로 만드는 순간 | `StageGeneratorSystem.PrepareGraph` |
| 상점·강화·회복 상품, 로드아웃·로스터 | **다음 그 노드 진입·다음 Run 시작(로비 출발)** | 상점·회복·Run 시작 서비스가 그때 표를 읽음 |
| 유닛 외형, 공격·반응·클립 연출 SO, 특성·상태·아이템·스킬 외형 | **다음 전투 씬 진입** — Combat 씬을 불러 표시를 세우는 순간. A+면 같은 전투의 **다음 공격·피격부터** | `FieldUnitPresenter`가 외형 키별로 보관하고 진입(`Configure`) 때 비움 |
| 필드 설정(색 외)·레일·가시밭·낙석·하붑·연출 설정·소리 프리셋 | **다음 전투 씬 진입** | `CombatViewSystem._displayTables`를 전투 연결 직전에 다시 만듦(LR6) |
| 필드 색·`fillAlpha`, 카메라 조작 | **바로**(다음 프레임) | 공통 신호를 받아 다시 읽음(LR4) |
| 로비·스테이지 맵의 표 값(노드 외형·문구·팝업 외형) | **다음에 그릴 때** — 팝업을 다시 열거나 노드에 다시 호버하거나 씬에 다시 들어올 때 | 표를 들고 그릴 때 물음 |
| 적 AI 조정, 상점 지급용 아이템 정의 | **다음 재생** | Core가 서비스 시작 때 한 번 만들어 둠(Q-LR5) |
| 맵 개수·새 맵 | **다음 재생** | Buffer가 시작 때 맵을 등록(Q-LR5) |
| 로비 아티팩트 팝업 설정·스테이지 맵 표시 설정 | **다음 재생** | 다른 영역이 시작 때 설정 값을 붙잡음(Q-LR5) |
| 입력 설정, Render 표 | **다음 재생** | GlobalSystem이 시작 때 붙잡음(Q-LR5·Q-LR6) |

- 같은 재생 안에서 "전투를 나갔다 다시 들어가기"가 빠른 확인 경로다. 개발 진입(Combat 바로 시작)으로 시작했으면 다음 전투 노드에 들어갈 때다.

---

## 5. 7기준 점검과 예상

| 기준 | 점검 | 예상 |
|---|---|---|
| SSOT | 검사는 부트 Factory 하나를 다시 씀. 감지 규칙·신호는 새 파일 한 곳이고, 필드 색·카메라도 그 신호로 옮겨 SO 쪽 신호가 없어짐(Q-LR7 B) | 9.5 |
| SOLID | 감지·다시 읽기·바꿔 끼우기·신호가 한 파일 안 작은 클래스 셋. 쓰는 쪽은 표 계약 그대로 | 9.0 |
| FW 계약 | Framework·Factory·서비스 키 무변경. 부트 연결 줄만 `#if UNITY_EDITOR` | 9.5 |
| 독립성 | 표·SO·Core 파일 무변경. 새 표는 자동으로 포함 | 9.0 |
| 캡슐화 | 리플렉션이 표의 private 필드를 씀 — 에디터 전용 한 함수에 가둠 | 7.5 |
| C#/Unity 권장 | `ObjectChangeEvents`·`AssetPostprocessor`는 Unity 권장 감지. readonly 필드를 리플렉션으로 쓰는 것은 권장이 아님(Q-LR2 B면 풀림) | 7.5 |
| 무의미한 If/Tick | 재생 중·등록됨·바뀜 표시가 있을 때만 일함. 빌드에는 Tick 없음 | 9.0 |

- 평균 약 8.7(알려진 문제 기준, 2판). Q-LR2 B면 캡슐화·권장 구조가 오르지만 표 55개(다른 작업자 파일 다수)를 고치고 새 표마다 빠뜨릴 수 있어 독립성이 내려간다(약 8.6).

---

## 6. 정할 것

| 번호 | 질문 | 권장 | 다른 안 |
|---|---|---|---|
| Q-LR1 | 반영 시점(§4 표) | **A** 표는 고친 순간 새 값, 쓰는 곳은 다시 묻는 순간부터(우리 전투 표시는 다음 전투 진입). 전투 중 바로는 필드 색·카메라만 | A+ A에 더해 유닛 연출 값(공격·반응·클립) 보관을 신호에 비워 같은 전투의 다음 공격·피격부터 — 우리 파일 한 곳, 이미 시작한 연출은 옛 값 / B 전투 중에도 모두 바로 — 표시·재생 부품을 재생 도중 다시 만들어야 해 범위가 매우 크고 위험 |
| Q-LR2 | 산 표 안을 바꾸는 방식 | **A** 후보 DB를 만들어 표 필드를 리플렉션으로 복사(에디터 전용 한 함수, 표 파일 무변경, 새 표 자동 포함) | B 표마다 에디터 전용 `EditorAdopt(other)`(명시적, 표 55개 수정, 새 표마다 추가해야 함) |
| Q-LR3 | 감지 | **A** `ObjectChangeEvents` + 에셋 가져오기, 대상 = DB 네임스페이스 아래 SO 형식 | B 카탈로그 의존 목록만(정확하지만 프리팹까지 훑어 시작이 느림) |
| Q-LR4 | 잘못된 값 | **A** 산 DB 유지 + 같은 문구 한 번 경고, 고쳐지면 반영 | B 오류 경계로 멈춤 |
| Q-LR5 | 다른 영역이 붙잡은 값(Core 적 AI·아이템 정의, Buffer 맵 목록, GlobalSystem 입력·Render, 로비·스테이지 맵 설정) | **A** 이번엔 고치지 않고 반영 시점 표에 "다음 재생"으로 적고, Core는 전달 문서에 요청, 나머지는 공유 메모 | B 사용자 지시로 이번에 같이 고침(쓸 때 읽기로, 파일 여섯~일곱) |
| Q-LR6 | Render 그룹 | **A** 바꾸지 않음(요청이 InGame·View) | B 표도 바꿔 끼움(쓰는 RenderSystem이 붙잡아 효과는 다음 재생) |
| Q-LR7 | 이미 있는 필드 색·카메라 신호 | **B로 결정(2026-11-17 사용자 "다른 것과 통일, 일괄 테스트를 위한 구조")** — 공통 신호로 옮기고 SO 쪽 신호를 걷음(LR4). 확인된 동작은 Unity에서 다시 확인 | (A 그대로 — 버림) |

## 7. 설계에서 정한 것 (확인 대상)

- **P-LR1** "빌드에서 참조 안 됨" = 새 파일 전체와 부트 연결 줄이 `#if UNITY_EDITOR`. 개발 빌드(`DEVELOPMENT_BUILD`)에도 없다.
- **P-LR2** 새 파일 자리는 `DataBaseSystem/Editor/`(지금 에디터 전용 DB 파일들과 같은 자리, 같은 어셈블리 + `#if UNITY_EDITOR`). 이름 가칭 `DataBaseLiveReload.cs`.
- **P-LR3** 등록은 `GameBootstrap`이 DB를 만든 직후 한 줄(`Begin(catalog, database)`), 정리는 종료·재생 끝(`playModeStateChanged`)에서. 도메인 리로드를 끈 설정에서도 정적 상태가 남지 않게 시작 때 비운다.
- **P-LR4** 다시 읽기 비용은 아이템 58개 `GetData` + 그룹 검사 한 번. 슬라이더 끌기 중에는 프레임마다 한 번까지. 느리면 끄는 동안은 멈췄다가 놓을 때 한 번으로 바꾼다(Unity 확인에서 잼).
- **P-LR5** 꼴 B SO의 잘못된 값은 막지 못한다(§LR5).
- **P-LR6** 부트 때 없던 선택 표·형식이 다른 표는 바꾸지 않고 "다음 재생부터" 한 번 알림.
- **P-LR7** 특성 확인 환경(따로 만든 DB)은 등록하지 않음. 필요하면 같은 `Begin` 한 줄.
- **P-LR8** 표가 내준 컬렉션(예 `GetAllUnits()`의 값 모음)을 따로 들고 있는 곳은 옛 모음을 계속 본다. 지금 그런 곳은 찾지 못했다(구현 때 다시 확인).
- **P-LR9** 필드 색을 다시 넣는 주인은 전투 표시(`FieldView`를 가진 쪽)다. `FieldView`는 신호를 직접 받지 않고, 표시가 표에서 읽은 설정을 넘겨받는다(필드가 DB 표를 알지 않게). 카메라 시점은 카메라 설정 원본을 DB 길로만 읽는다.

## 8. Phase(안)

- **LR-a 기반:** 새 파일(감지·후보 DB·바꿔 끼우기·신호) + `GameBootstrap` 연결 줄. 이것만으로 표를 들고 쓰는 곳(§1.3 위쪽)은 모두 다음 조회부터 반영.
- **LR-b 우리 영역:** `CombatViewSystem` 전투 연결 전 다시 만들기·입력 재료 비우기, (A+면) 유닛 연출 값 보관 비우기.
- **LR-c 옮기기:** 필드 색·카메라를 공통 신호로(LR4), SO 쪽 `OnValidate`·`EditorChanged`·`EditorRevision`·출처 대조 장치 걷기.
- **LR-d 문서·공유:** 반영 시점 안내(viewDocs), Core 전달 문서 요청(Q-LR5 A면 적 AI·아이템 정의), 민형님·호진님 공유 메모, 묶음 끝 검토.

## 10. 3판 — 모두 "바로" (Q-LR1 결정)

### 10.1 왜 표 바꿔 끼우기만으로는 바로가 안 되나

- 표 안은 다음 프레임에 새 값이 된다(LR1~LR3). 그런데 전투 표시는 전투에 들어갈 때 표에서 값을 꺼내 **부품 수십 개의 생성자에 넣어** 만든다(`CombatSceneDisplayFactory.Create` — 연출 값 묶음 `CombatEventPresentationValues.From(...)`, 붕괴 설정, 가시밭 프리팹, 필드 설정, 유닛 크기, 소리 프리셋, 큐 값 등). 만든 뒤에는 표에 다시 묻지 않는다.
- 필드 색·카메라가 바로 되는 것은 그 둘만 "바뀌면 다시 읽는" 길을 따로 가졌기 때문이다.
- Core도 같다. 전투 준비 때 유닛 수치·지정 방식·적 배치를 전투 상태에 복사하고, 진행 중에는 표를 보지 않는다.

### 10.2 층마다 바로 반영하는 방법

| 층 | 방법 | 범위 |
|---|---|---|
| L1 데이터(공통) | LR1~LR4 그대로: 감지 → 후보 DB → 산 표 안 바꿔 끼우기 → 신호 `Reloaded` | 새 에디터 전용 파일 하나 + 부트 한 줄 |
| L2 전투 View | 신호 하나에 반응 둘(LR4의 두 꼴을 바로 쪽으로) — ① **제자리 다시 읽기**: 끌기 중에도 매 신호 즉시. 필드 색·카메라(옮김), 유닛 연출 값 보관 비우기(다음 공격·피격부터). ② **표시 다시 세우기**: 재생·입력이 쉬고 고치기가 잠깐 멈추면, 같은 전투 위에서 전투 표시를 내려놓고 새 표로 다시 세운다. 프리팹·모양·연출 값·소리 프리셋 등 나머지 모두가 여기서 반영된다 | 우리 영역(Q-LR8) |
| L3 Core 진행 중 전투 | 전투 상태에 복사된 정의 값을 새 정의로 바꾸는 개발 전용 입구 | Core(천명님) — Q-LR9 |
| L4 다른 영역 | 로비·스테이지 맵(호진님), 입력·Render(GlobalSystem, 민형님), UI(현강님)가 같은 신호에 ①이나 ②로 반응 | Q-LR5 |

### 10.3 표시 다시 세우기(②)의 모양

- 지금도 표시는 "사실(Buffer) + DB 값"으로 다시 그릴 수 있게 되어 있다(`CombatSceneDisplay.Install`이 다시 설치를 받고, 필드·오브젝트 View를 재사용, D8). 다시 세우기는 이 길을 같은 전투 안에서 한 번 더 타는 것이다.
- 때: 신호 뒤 결과 재생이 없고(P = S), 전경 입력(끌기·조준)이 없고, 마지막 신호에서 짧은 시간(가칭 0.3초)이 지났을 때. 재생 중에 고치면 재생이 끝난 뒤 세운다(P-LR10).
- 하지 않는 것: 진입 연출(보드 상승·유닛 등장), 로딩 준비(유닛 미리 만들기 단계), 배경 맵 다시 세우기(씬 수명). 카메라 시점(이동·회전·줌)은 유지한다(P-LR11).
- 풀리는 것: 그 순간의 선택·호버·공격 모드·HUD 애니메이션. 다시 세운 뒤 선택은 같은 유닛이 살아 있으면 다시 고른다(P-LR12).
- 대가: 다시 세울 때 한 번 끊김(전투 진입의 표시 부분만, 측정 필요). 끌기 중 매 프레임이 아니라 멈춘 뒤 한 번이라 연속 끊김은 없다.
- 필드 색·카메라처럼 ①로 바로 보이는 값도 ②가 뒤따라 한 번 돈다(같은 결과). 색만 바뀌었으면 ②를 건너뛰는 비교는 계획에서 정한다.

### 10.4 정할 것 (3판)

| 번호 | 질문 | 권장 | 다른 안 |
|---|---|---|---|
| Q-LR8 | 전투 View를 바로 반영하는 방식 | **A** ① 제자리 다시 읽기(색·카메라·유닛 연출 값) + ② 표시 다시 세우기(나머지 전부). 새 값 종류가 늘어도 ②가 자동으로 받음 | B 부품마다 "쓸 때 표에 묻기"로 바꿈 — 끊김·상태 풀림이 없지만 생성자로 값을 받는 부품 수십 곳을 고치고, 프리팹·메시·모양은 결국 다시 만들어야 하며, 새 값마다 규칙을 지켜야 함 |
| Q-LR9 | Core 값(유닛 수치·지정 방식·특성·적 배치 등)을 진행 중 전투에 | **B** 바로 — Core에 개발 전용 "정의 다시 읽기" 입구를 두고 살아 있는 유닛의 정의 값(공격력·사거리·이동력·지정 방식·특성 등)만 바꿈. 현재 체력·위치·행동 상태·이미 배치된 적은 그대로. 최대 체력이 바뀔 때 현재 체력 처리 등 뜻은 Core 설계에서 정함. Core 영역이라 누가 만들지 정해야 함(천명님 요청 / 사용자 지시로 이 작업에서) | A 다음 전투 준비부터(Core 무변경) |
| Q-LR5 | 다른 영역도 바로 | **A** 이번엔 L1·L2만, 다른 영역은 공유 메모로 "같은 신호에 ①/②로 반응하면 된다"를 넘김(그때까지는 다음 진입·다음 재생) | B 사용자 지시로 이번에 같이(로비·스테이지 맵 범위 다시 세우기, 입력 설정 다시 읽기 등 — 다른 작업자 파일) |

### 10.5 설계에서 정한 것 (3판 추가)

- **P-LR10** 다시 세우기는 재생·입력이 쉴 때만. 재생 도중 표시를 갈아 끼우지 않는다(재생 중 부품이 들고 있는 대여·연출을 끊지 않게).
- **P-LR11** 다시 세우기는 전투 진입의 "표시 부분"만 다시 탄다 — 진입 연출·로딩 준비·배경은 빼고, 카메라 시점은 유지.
- **P-LR12** 선택은 같은 유닛이 살아 있으면 다시 고른다. 공격 모드·끌기 중 입력은 쉴 때만 세우므로 남아 있지 않다.

### 10.6 Phase(안, 3판)

- **LR-a 기반:** §8과 같음.
- **LR-b 제자리 다시 읽기:** 필드 색·카메라 옮기기, SO 쪽 신호 걷기, 유닛 연출 값 보관 비우기.
- **LR-c 표시 다시 세우기:** 다시 세우는 때 판정, 진입 연출·로딩 준비 없는 설치 갈래, 카메라 시점·선택 유지.
- **LR-d Core(Q-LR9 B면):** Core 설계(뜻 정하기) → 구현 또는 천명님 요청.
- **LR-e 문서·공유·검토.**

## 11. Unity 확인(안, 3판 기준 — 옛 §9)

1. 재생 중 유닛 SO(`Unit_*`)의 공격력을 바꾸고 같은 전투의 다음 공격 피해가 바뀌는지(Q-LR9 B면; A면 다음 전투).
2. 공격 연출 SO(투사체 속도 등)를 바꾸고 같은 전투의 다음 공격에서 바뀌는지.
3. 연출 설정 SO(추락 시간 등)·유닛 외형 프리팹을 바꾸고, 고치기를 멈춘 뒤 표시가 다시 세워져 바뀌는지(카메라 시점 유지, 진입 연출 안 나옴). 재생 중에 고치면 재생이 끝난 뒤 세워지는지.
4. 값을 잘못 넣으면(Min 아래 등) 경고 한 번, 게임은 계속, 고치면 "다시 읽음".
5. 공통 신호로 옮긴 필드 색·카메라 실시간 반영이 지금처럼 되는지(전투를 나갔다 다시 들어와도, 쓰지 않는 필드 설정 SO를 고쳐도 전투 필드 색이 안 바뀌는지 포함).
6. 슬라이더를 끄는 동안 프레임이 크게 떨어지지 않는지(Profiler로 다시 읽기 시간).
7. 재생을 끝냈다 다시 시작해도 경고·구독이 겹치지 않는지.
8. 빌드(또는 `UNITY_EDITOR` 없는 컴파일)에서 새 코드가 없는지.

## 12. 구현 메모 (LR-a~LR-c, 2026-11-17, 컴파일은 사용자 Unity 확인 Ua·Ub·Uc로 갈음)

기록의 원본은 [계획 §7.2~§7.4](../plans/2026-11-17-db-so-live-reload-plan.md)다. 여기는 설계와 달라진 것과 지금 구조의 요점만 적는다.

### 12.1 데이터 층(LR1~LR4)

- 새 파일 셋은 `Systems/DataBaseSystem/Editor/`에 있고 파일 통째 `#if UNITY_EDITOR`다. 런타임 어셈블리(`ProjectL.Systems`) 안이라 부트가 바로 부를 수 있다.
  - `DataBaseInputChanges` — 감지. 속성 변경 사건(인스펙터·Undo·Redo)과 에셋 가져오기를 받는다. DB 네임스페이스 SO만 고르고 InGame·View·Render로 나눈다. 저장 때 같은 바뀜을 두 번 받지 않는다. 가져오기 콜백 `DataBaseInputImportListener`도 이 파일에 있다.
  - `DataBaseTableSwap` — 그룹 형식이 직접 선언한 인터페이스 형식 속성을 이름으로 짝짓고, 구체 형식이 같은 표끼리 인스턴스 필드를 복사한다.
  - `DataBaseLiveReload` — 수명(`Begin`/`End`)·0.25초 기다림·후보 DB·경고 한 번·판 번호를 맡는다.
- **판 번호는 둘이다(LR4 바뀜, 사용자 결정 "둘로 나눔").**
  - `ViewEditRevision`은 View 입력 SO(DB 밖 카메라 설정 포함)가 바뀐 에디터 프레임마다 오른다. 가벼운 다시 적용이 본다.
  - `ViewRevision`은 0.25초 뒤 View 표를 바꿔 끼웠을 때만 오른다. 다시 세우기가 본다.
  - 이유: 하나로 두면 끄는 동안 바로 보이는 필드 색·카메라(Q-LR1)와, 손을 멈춘 뒤 한 번만 하는 다시 세우기가 같은 때를 쓸 수 없다.
- DB에 든 SO인지는 `EditorUtility.CollectDependencies(카탈로그)`로 메모리 참조를 따라 센다. 처음 보는 SO가 나올 때만 다시 세고, 한 번 다시 읽을 때 많아야 한 번이다. DB 밖 SO(카메라 설정)만 바뀌면 후보 DB를 만들지 않는다.
- 바뀐 그룹의 표만 바꿔 끼운다. Render SO만 바뀌면 후보 DB를 만들지 않고 "다음 재생부터"를 한 번 알린다.
- 후보 DB를 만들지 못하면 그 그룹을 기억했다가 다음 다시 읽기에 합친다(묶음 끝 검토 M2). View 표를 바꿔 끼울 때는 바꾸기 전 값을 기록해 두어, 전투 화면 다시 세우기가 실패하면 되돌린다(M1, §12.2). 카탈로그는 Framework 형식이라 형식으로 알아본다(L2).
- 에셋 삭제·이동·새 에셋은 받지 않는다(다음 재생부터).

### 12.2 전투 View(§10.3)

- 조정자의 에디터 코드는 `CombatViewSystem.DataReload.cs`(파일 통째 `#if UNITY_EDITOR`) 하나에 있다. 본 파일에는 C# 부분 메서드 선언 셋만 있다(`KeepViewQueryForDataReload`·`SyncDisplayTablesWithDataReload`·`TickDataReload`). 빌드에는 구현이 없어 부르는 줄도 컴파일러가 지우므로, 본 파일에 `#if`가 없다.
- ① 가벼운 다시 적용: `ViewEditRevision`이 바뀐 프레임에 표시의 에디터 전용 입구 `ApplyEditedSettings`를 부른다. 필드 색은 지금 필드 설정 표의 설정으로 다시 넣는다. 카메라는 그 설정 SO의 Unity 바뀜 횟수(`EditorUtility.GetDirtyCount`)가 바뀌었을 때만 다시 적용한다.
- ② 다시 세우기는 아래 차례다.
  1. 조건: 표 묶음이 지금 `ViewRevision`보다 낡았고, 입력이 쉰다. 쉬는지는 원본 식 `CombatInputPolicy.CanShowGuidance`(이름 그대로, Q-L0-1 A)에 전경 입력 없음을 더해 본다.
  2. 데이터 미리 검사: 카메라 설정 값, 새 표 묶음. 실패하면 지금 화면을 그대로 둔다.
  3. 카메라 시점과 고른 유닛을 읽고 `Detach`한다.
  4. `AttachCore(root, rebuild)`로 다시 세운다. 이때 로딩 준비는 없고, 진입 연출은 끝난 상태로 시작하며, 카메라 시점은 `Begin(restore)`로 맞춘다.
  5. 실패하면 View 표를 마지막으로 바꿔 끼우기 전 값으로 되돌리고(`DataBaseLiveReload.TryRevertLastViewSwap`, 묶음 끝 검토 M1) 옛 묶음으로 한 번 더 세운다. 그것도 실패하면 F1이다. 표 묶음이 외형 표를 산 표 참조로 들기 때문에 옛 묶음만으로는 외형 값이 돌아오지 않아서 되돌린다.
- 연결은 따로 표 묶음을 기억하지 않는다. 묶음은 연결을 만들기 직전에만 바꾸므로 "묶음이 낡음 = 연결이 낡은 표로 세워짐"이다.
- 표 묶음은 생성자에서 자기 판 번호(`BuiltViewRevision`)를 찍는다.
- 진입 연출의 "끝난 상태"는 만든 뒤 `StartSettled()`로 건다. 보드 진입은 준비하지 않기만 하면 끝난 단계이고, 배치 안내는 `PrepareSettled`로 준비 완료에서 시작한다. 보드 연출 파일과 그 Factory(현강님 줄)는 바뀌지 않았다.
- 옛 필드 색 신호(`StageFieldViewData.EditorChanged`·출처 대조·SO `OnValidate`)와 옛 카메라 신호(`CombatCameraSettingsSO.EditorRevision`·세션의 `EditorApplication.update` 구독)는 걷었다(Q-LR7 B).

### 12.3 반영 시점과 한계

- 무엇이 언제 바뀌는지는 반영 시점 안내 [db-so-live-reload-guide](../viewDocs/db-so-live-reload-guide.md) 한 곳에 적었다.
- 알려진 한계:
  - 배경(맵 프랍·바닥 타일·낙석 터널)은 다시 세우지 않는다.
  - Core가 복사한 값은 다음 전투 준비부터다.
  - 다른 영역의 붙잡은 값은 다음 재생부터다.
  - 꼴 B 표에 조립 때만 걸리는 잘못된 값이 들어가면, 표를 되돌려도 같은 객체라 옛 값으로도 실패해 F1이 된다.
  - 휠 줌 애니메이션 도중에 다시 세우면 렌즈 기준값이 어긋날 수 있다.
  - Unity 일시정지 중에는 가벼운 다시 적용도 다음 프레임에 된다.
  - 특성 확인 씬의 필드 색·카메라 실시간 반영은 없어졌다.
