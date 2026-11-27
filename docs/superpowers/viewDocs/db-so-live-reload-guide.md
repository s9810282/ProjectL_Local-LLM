# DB SO 실시간 반영 안내 — 재생 중 고친 값이 언제 보이나

> 2026-11-17 작성(LR-d). 원본 설계 [db-so-live-reload-design](../specs/2026-11-17-db-so-live-reload-design.md) §10·§12, 실행 기록 [계획](../plans/2026-11-17-db-so-live-reload-plan.md) §7.
> 에디터 전용이다. 빌드(개발 빌드 포함)에는 이 코드가 없다.

---

## 1. 무엇을 하나

Unity 에디터에서 **재생 중** DB ScriptableObject(InGame·View 그룹)를 고치면, 재생을 멈추지 않고 같은 재생에 반영한다.

- 켜는 법은 따로 없다. `Boot` 씬에서 재생하면(Play From Boot 포함) 부트가 DB를 만든 직후 켠다. 재생이 끝나면 꺼진다.
- 특성 확인 씬(`Dev/TraitActivationPreview`)처럼 자기 DB를 따로 만드는 씬에서는 켜지지 않는다.

## 2. 콘솔에 나오는 줄

| 줄 | 뜻 |
|---|---|
| `[DB 실시간 반영] 다시 읽음: InGame·View — 표 N개 바꿈.` | 손을 멈추고 0.25초 뒤 표 안 값을 새 값으로 바꿨다. 뒤에 "건너뜀(다음 재생부터): …"가 붙으면 그 표는 이번 재생에서 바뀌지 않는다(처음 한 번만 적힘). |
| `[DB 실시간 반영] 다시 읽지 못해 옛 값을 그대로 씁니다. …` | 잘못된 값이라 새 DB를 만들지 못했다. 게임은 옛 값으로 계속된다. 같은 잘못이면 다시 적지 않는다. 고치면 다시 읽는다. 그동안 고친 다른 그룹 값도 그때 함께 반영된다. |
| `[DB 실시간 반영] Render 입력은 재생 중 다시 읽지 않습니다(다음 재생부터 반영).` | 이펙트·빛·재질 표를 고쳤다. 다음 재생부터 보인다. |
| `[CombatViewSystem] DB 실시간 반영: 전투 표시를 새 값으로 다시 세웠습니다.` | 전투 화면을 같은 전투 위에서 새 값으로 다시 세웠다(§4). |
| `[CombatViewSystem] DB 실시간 반영: 새 값으로 전투 표시를 다시 세우지 못해 View 표를 고치기 전 값으로 되돌리고 옛 값으로 다시 세웁니다. …` | 조립 때만 걸리는 잘못된 값이다. View 표를 고치기 전 값으로 되돌리고 옛 값 화면으로 돌아갔다. 그 SO는 잘못된 값 그대로이고, 고치면 다시 시도한다. |
| `[CombatViewSystem] DB 실시간 반영: 카메라 조작 설정 값이 잘못돼 …` | 카메라 설정이 잘못돼 다시 세우지 않았다. 고치면 다시 세운다. |

## 3. 고친 것이 언제 보이나

"쉴 때"는 플레이어가 배치 국면이나 자기 턴에 아무것도 들고 있지 않은 때다. 결과 재생 중·적 턴·끄는 중·확인창이 열린 동안은 쉬지 않는 때다.

| 고친 것 | 보이는 때 |
|---|---|
| 필드 설정 SO(`StageFieldView_*`)의 **색** | **바로.** 슬라이더를 끄는 동안에도, 적 턴에도 바뀐다. |
| 필드 설정 SO의 모양 값(두께·재질·높이·데칼 등) | 손을 멈추고 0.25초 뒤, 쉴 때 전투 화면을 다시 세우면 |
| 카메라 조작 설정 SO(`CombatCameraSettings_*`) | **바로.** 지금 시점을 새 범위로 맞춘다. 다시 세우지 않는다. |
| 전투 View 값 — 유닛 외형(프리팹·크기·소리), 공격 연출·투사체·코드 모션, 피격 반응, 클립 묶음, 전투 연출 설정, 오브젝트·지형 외형, 레일·낙석·하붑 외형, 특성·상태·아이템·스킬 외형 | 손을 멈추고 0.25초 뒤, 쉴 때 전투 화면을 다시 세우면(같은 전투) |
| 배경 맵(스테이지 맵 프랍·바닥 타일·낙석 터널 자리) | 다음 전투에 들어갈 때(배경은 다시 세우지 않음) |
| InGame 값 — 유닛 수치·지정 방식·특성·적 배치·필드·스테이지·경제·로드아웃 등 | 표는 0.25초 뒤 바뀐다. Core가 그 값을 다시 묻는 때(다음 전투 준비·다음 노드·다음 상점 등)부터 보인다. **진행 중인 전투는 Core가 준비 때 복사한 옛 값이다.** |
| Core가 처음에 붙잡는 값 — 적 AI 조정, 아이템 정의 목록 | 다음 재생부터 |
| 다른 영역이 처음에 붙잡는 값 — 맵 목록(맵 진행 Buffer), 입력 설정, 아티팩트 팝업 설정, 스테이지 맵 표시 설정 | 다음 재생부터. 그 영역에서 표를 들고 그때그때 묻는 값은 다음 조회부터 |
| Render 표(이펙트·빛·재질) | 다음 재생부터 |
| 에셋 삭제·이동·새 SO 만들기 | 다음 재생부터. 새 항목은 표 SO의 목록에 넣는 순간(표 SO가 바뀜) 반영된다 |

Unity 일시정지(Pause) 중에 고친 값은 다시 재생하거나 한 프레임 넘기면 보인다.

### 3.1 폴더·SO마다 — 같은 재생에 반영되나 (2026-11-17 코드 대조)

반영되는 때는 셋으로 나뉜다.
- **바로:** 끄는 동안 보인다.
- **같은 재생:** 그 값을 읽는 곳이 다음에 다시 물을 때 보인다.
- **다음 재생:** 값을 처음에 복사해 붙잡는 곳이 있어 재생을 다시 해야 보인다.

- 폴더는 `Assets/ProjectL/DataBaseSO/` 아래다. 각 폴더에는 표 SO(`…DataTableSO`) 하나와 항목 SO(`…DataSO`)가 있다.
- 표 SO의 목록을 바꾸면(항목을 넣고 빼기) 항목을 고친 것과 같은 때 보인다.
- 한 SO를 여러 곳이 읽으면 읽는 곳마다 때가 다르다. 칸에는 읽는 곳을 함께 적었다.
- "읽는 곳"은 2026-11-17 코드를 대조한 결과다. 새로 읽는 곳이 생기면 달라질 수 있다.

**`InGameGroup/` — 규칙 값(Core가 읽음).** 진행 중인 전투에는 반영되지 않는다. Core가 전투 준비 때 값을 전투 상태로 복사하기 때문이다.

| 폴더 | 안의 SO | 반영 | 언제 보이나 / 읽는 곳 |
|---|---|---|---|
| `Unit/` | `UnitDataSO` | 같은 재생 | 다음 전투 준비, 덱·로스터·스탯 조회, 다음 상점, 새 Run |
| `Targeting/` | `TargetingMethodDataSO` | 같은 재생 | 다음 전투 준비(유닛 스펙) |
| `Field/` | `FieldDataSO` | 같은 재생 | 다음 전투 준비 |
| `Structure/` | `StructureDataSO` | 같은 재생 | 다음 전투 준비 |
| `Loadout/` | `EnemyLoadoutDataSO`·`UnitRosterDataSO` | 같은 재생 | 다음 전투 준비 |
| `Loadout/` | `PlayerLoadoutDataSO` | 같은 재생 | 다음 새 Run·로스터 조회 |
| `Economy/` | `StageEconomyDataSO` | 같은 재생 | 다음 전투 준비 |
| `Stage/` | `StageRootDataSO`, 스테이지 내용 SO(`CombatStageData`·`ShopStageData`·`EventStageData`·`EnhancementStageData`), 회복 선택지 SO | 같은 재생 | 다음 노드·전투 진입·회복·상점, 다음 챕터의 맵 만들기. 이미 만든 맵 그래프는 그대로 |
| `Terrain/`·`Obstacle/`·`Object/` | `TerrainDefinitionDataSO`·`ObstacleDefinitionDataSO`·`ObjectDefinitionDataSO` | 같은 재생 | 전투 스테이지가 참조하는 정의라 다음 전투 준비 |
| `StageMap/` | `StageMapDataSO` | **일부만** | 다음 챕터의 맵 만들기·맵 조회는 같은 재생. 맵 진행 Buffer의 맵 목록은 **다음 재생**(`MapProgressBuffer`가 시작 때 등록) |
| `Category/` | `CategoryConfigDataSO` | 같은 재생 | 다음 전투 준비, 로스터·스탯 조회, 다음 상점 |
| `TraitGrowth/` | `CategoryTraitProgressionDataSO`·`TraitGrowthDefinitionDataSO` | 같은 재생 | 다음 전투 준비, 로스터·스탯 조회, 다음 상점 |
| `Recovery/` | `RecoveryOptionDataSO` | 같은 재생 | 다음 회복 노드 |
| `Artifact/` | `ArtifactDefinitionDataSO` | 같은 재생 | 다음 아티팩트 편집·로드아웃 읽기 |
| `PlayerSkill/` | `PlayerActiveSkillDataSO` | 같은 재생 | 다음 전투 준비 |
| `ConsumableItem/` | `ConsumableItemDataSO` | **일부만** | 다음 상점·다음 전투 준비는 같은 재생. 아이템 지급·장착 판정의 정의 목록은 **다음 재생**(`ItemInventoryService`가 시작 때 복사) |
| `Enhancement/` | `EnhancementDataTableSO`(표만) | 해당 없음 | 표는 만들지만 지금 런타임에서 읽는 곳이 없다 |
| `EnemyAi/` | `EnemyAiTuningDataSO` | **다음 재생** | `CombatAdvanceService`가 시작 때 값으로 바꿔 둠 |
| `ArtifactBoard/` | `ArtifactBoardConfigDataSO` | **다음 재생** | 부트의 보드 준비가 한 번 읽음 |
| `ChapterTable/`·`CharacterTable/`·`DescriptionTable/`·`ItemTable/`·`MethodTable/`·`ObjectTable/`·`ObstacleTable/`·`StageTable/`·`TerrainTable/`·`UpgradeStatisticTable/` | 엑셀 원본 표 `…MasterDataTableSO` | 해당 없음 | 게임 런타임이 읽지 않는다(DB 생성에서 표를 만들지 않음) |

**`ViewGroup/` — 표현 값(View·UI가 읽음).**

| 폴더 | 안의 SO | 반영 | 언제 보이나 / 읽는 곳 |
|---|---|---|---|
| `StageFieldView/` | `StageFieldViewDataSO` | **바로**(색) / 같은 재생(나머지) | 색은 끄는 동안 바로. 모양 값(두께·재질·높이·데칼 등)은 전투 화면 다시 세우기 |
| `CombatCamera/` | `CombatCameraSettingsSO` | **바로** | 전투 카메라. DB 밖 SO라 씬 바인딩이 참조하고, 다시 읽기·다시 세우기 없이 바로 맞춘다 |
| `UnitVisual/` | `UnitVisualDataSO` | 같은 재생 | 전투: 다시 세우기. 덱 편집·유닛 카드·스테이지 맵 팝업·로비: 다음에 그 화면을 그릴 때 |
| `CombatPresentation/` | 유닛 외형이 참조하는 부품 SO: 공격 연출 `CombatAttackPresentationSO`, 투사체 `CombatStraightProjectileSO`·`CombatArcProjectileSO`, 코드 모션 `CombatMeleeMotionSO`·`CombatShootMotionSO`·`CombatMortarMotionSO`, 클립 묶음 `CombatUnitAnimationSO`, 피격 반응 `CombatUnitReactionPresentationSO` | 같은 재생 | 전투 화면 다시 세우기 |
| `TraitVisual/` | `TraitVisualDataSO` | 같은 재생 | 전투: 다시 세우기. 덱 편집·유닛 카드·스테이지 맵 팝업: 다음에 그릴 때 |
| `CategoryVisual/` | `CategoryVisualDataSO` | 같은 재생 | 전투: 다시 세우기. 덱 편집: 다음에 그릴 때 |
| `ConsumableItemVisual/` | `ConsumableItemVisualDataSO` | 같은 재생 | 전투: 다시 세우기. 스테이지 맵 팝업: 다음에 열 때 |
| `ObjectVisual/`·`UnitStatusVisual/`·`PlayerSkillVisual/` | `ObjectVisualDataSO`·`UnitStatusVisualDataSO`·`PlayerSkillVisualDataSO` | 같은 재생 | 전투 화면 다시 세우기 |
| `TerrainVisual/` | `TerrainVisualDataSO`, 토네이도 연출 `TornadoPresentationSettingsSO` | 같은 재생 | 전투 화면 다시 세우기 |
| `RailwayVisual/`·`RockfallVisual/`·`HaboobVisual/` | 각 `…VisualDataSO` | 같은 재생 | 전투 화면 다시 세우기 |
| `CombatPresentationSettings/` | `CombatPresentationSettingsDataSO` | 같은 재생 | 전투 화면 다시 세우기 |
| `StageViewProp/` | `ViewStageDataSO`(배경 맵·바닥 타일·낙석 터널·환경 회전) | 같은 재생 | 환경 회전은 다시 세우기. 배경 맵·바닥 타일은 다음 전투 진입(배경은 씬 수명이라 다시 세우지 않음) |
| `CombatMapTile/` | 바닥 타일 세트 `CombatMapTileSetSO` | 같은 재생 | 배경이 쓰므로 다음 전투 진입 |
| `TutorialDefinition/` | `TutorialDefinitionDataSO` | 같은 재생 | 튜토리얼이 다음에 정의를 찾을 때 |
| `StageNodeVisual/`·`StageMapBackground/`·`StageOfferText/`·`RecoveryOptionVisual/` | 각 `…DataSO` | 같은 재생 | 스테이지 맵을 다음에 그릴 때·팝업을 다음에 열 때 |
| `StageMapView/` | `StageMapViewDataSO`, 노드 호버 모양 `StageNodeHoverStyleSO` | **다음 재생** | `StageMapViewSystem`이 서비스 시작 때 설정을 복사 |
| `Artifact/` | 아티팩트 외형 `ArtifactViewDataSO` | 같은 재생 | 로비 아티팩트 팝업을 다음에 그릴 때 |
| `Artifact/` | 아티팩트 팝업 설정 `ArtifactPopupConfigDataSO` | **다음 재생** | `LobbyViewSystem`이 서비스 시작 때 복사 |
| `LobbyVisual/` | 로비 모델·보드·움직임·캐릭터 표시·시설 호버(`Lobby…DataSO` 다섯) | **다음 재생** | `LobbyViewSystem`이 서비스 시작 때 복사 |
| `InputSettings/` | `InputSettingsDataSO` | **다음 재생** | `UnityInputBridge`가 시작 때 입력 액션을 만듦 |

**`RenderGroup/` — 렌더 값.**

| 폴더 | 안의 SO | 반영 | 언제 보이나 |
|---|---|---|---|
| `EffectTable/`·`LightTable/`·`MaterialTable/`·`TempMaterialTable/` | `EffectDataSO`·`LightDataSO`·`MaterialDataSO` | **다음 재생** | 실시간 반영이 Render를 다시 읽지 않는다(Q-LR6 A). 고치면 콘솔에 "Render 입력은 재생 중 다시 읽지 않습니다"가 한 번 나온다 |

**그 밖**

| 에셋 | 반영 | 언제 보이나 |
|---|---|---|
| 카탈로그 `DataBaseSO/DatabaseCatalogSO.asset`, 그룹 SO `InGameGroup.asset`·`ViewGroup.asset`·`RenderGroup.asset` | 같은 재생 | 카탈로그를 고치면 InGame·View를 모두 다시 읽고, 그룹 SO를 고치면 그 그룹을 다시 읽는다. 보이는 때는 그 안의 표마다 위 표대로다 |
| `DataBaseSO` 밖의 SO(씬·프리팹이 직접 참조) | 이 기능과 무관 | 그 SO를 읽는 컴포넌트가 언제 읽느냐에 따른다 |

## 4. 전투 화면 다시 세우기

전투 View 값은 전투에 들어갈 때 부품 수십 개에 넣어 만들기 때문에, 표만 바꿔서는 화면이 바뀌지 않는다. 그래서 쉴 때 같은 전투 위에서 화면을 내려놓고 새 값으로 다시 세운다.

- **다시 하지 않는 것:** 진입 연출(보드 상승·유닛 등장·배치 안내·카드 등장), 로딩 준비, 배경 맵.
- **이어 받는 것:** 카메라 시점(이동·줌·회전), 고른 유닛(살아 있으면). 배치 국면이면 카드 UI가 그대로 열린다.
- **버리는 것:** 진행 중이던 카메라 줌·회전 애니메이션, 호버, HUD 애니메이션. 쉴 때만 세우므로 공격 모드·끌기는 남아 있지 않다.
- **실패하면:** 경고를 남기고, View 표를 마지막으로 바꿔 끼우기 전 값으로 되돌린 뒤 옛 값으로 한 번 더 세운다. 그것도 실패하면 오류 정지(F1)다. 되돌리는 것은 마지막 한 번의 바꿔 끼우기다(그 전에 바꿔 끼운 값은 그대로).

## 5. 알려진 한계

- **꼴 B 표**(SO가 든 객체를 그대로 내는 표, 예: 필드 설정)는 잘못된 값이 산 객체에 바로 들어간다. 표를 되돌려도 같은 객체라 옛 값이 아니다. 그래서 조립 때만 걸리는 잘못된 값(예: 필드 채우기 재질을 셰이더 속성이 없는 재질로)이면 옛 값으로도 다시 세우지 못해 오류 정지가 된다.
- **Render 항목이 잘못되면** 새 DB를 만들지 못해 InGame·View도 다시 읽지 못한다(경고 문구에 적힘).
- **여러 단계 동작 중 바꾸기:** Core·재생의 여러 단계 동작(상점 제안 → 구매 등) 도중에 표가 바뀌면 옛 값과 새 값이 섞이거나, 지운 줄을 찾지 못해 오류 정지가 날 수 있다.
- **휠 줌 직후 다시 세우기:** 처음 크기로 돌아가는 휠 줌 애니메이션 도중에 다시 세우면, 렌즈 기준값이 조금 어긋날 수 있다.
- **저장하지 않은 SO의 바깥 변경:** 이번 재생에서 고치고 저장하지 않은 SO를 밖(git 등)에서 바꾸면, 그 가져오기를 저장으로 보고 건너뛴다.
- **재생 중 스크립트 다시 컴파일:** 실시간 반영이 꺼진다(다음 재생부터 다시).

## 6. 새 값을 더하는 개발자에게

- **View DB 표에 넣은 값은 따로 할 일이 없다.** 전투 표시 조립(`CombatSceneDisplayFactory`)이 표 묶음(`CombatDisplayTables`)에서 읽으면, 다시 세우기가 새 값으로 다시 조립한다.
- **가벼운 다시 적용(바로)은 필드 색·카메라 두 자리로만 둔다.** 다른 값을 "바로" 보이게 하려고 이 길을 넓히지 않는다(계획 TP-1).
- **표 클래스는 생성자에서 채운 값만 갖는다.** 표 바꿔 끼우기는 표의 인스턴스 필드를 통째로 복사한다. 그래서 지연 캐시·사건 구독·고쳐 쓰는 상태를 표에 두면 안 된다.
- **표가 준 값을 서비스 수명 동안 붙잡아 두면** 그 값은 다음 재생부터 바뀐다. 표를 들고 그때그때 묻는 쪽이 실시간 반영을 받는다.
- **조정자에 에디터 전용 코드를 더할 때**는 부분 파일 `CombatViewSystem.DataReload.cs`를 쓴다. 본 파일에는 부분 메서드 선언만 둔다([폴더 배치 안내](combat-view-folder-guide.md) §2).

## 7. 코드 위치

| 무엇 | 파일 |
|---|---|
| 감지(속성 변경·가져오기, 그룹 나누기, 저장 중복 건너뛰기) | `Systems/DataBaseSystem/Editor/DataBaseInputChanges.cs` |
| 표 바꿔 끼우기 | `Systems/DataBaseSystem/Editor/DataBaseTableSwap.cs` |
| 수명·0.25초 기다림·후보 DB·경고·판 번호 `ViewEditRevision`·`ViewRevision` | `Systems/DataBaseSystem/Editor/DataBaseLiveReload.cs` |
| 켜고 끄기 | `ViewSystem/Boot/GameBootstrap.cs`(`Begin`·`End`, `#if UNITY_EDITOR`) |
| 전투 화면 반응(가벼운 다시 적용·다시 세우기) | `ViewSystem/Combat/CombatViewSystem.DataReload.cs` |
| 표 묶음 판 번호 | `ViewSystem/Combat/CombatDisplayTables.cs`(`BuiltViewRevision`) |
| 다시 세우기 값·카메라 시점 값 | `ViewSystem/Combat/Display/CombatDisplayRebuildSeed.cs`, `ViewSystem/Combat/Presentation/Cameras/CombatCameraViewState.cs` |
