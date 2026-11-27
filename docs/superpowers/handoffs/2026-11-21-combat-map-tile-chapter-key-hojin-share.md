# 바닥 타일 세트 챕터 키·지형 외형 챕터 모습 — 호진님 공유 (SO 모드 도구, 2026-11-22 갱신, 미전달)

- 작성자: 용근(전투 View)
- 상태: 컴파일 미확인, 새 시험 없음, Unity 확인 대기, 커밋 전.
- 정책 원본: [타일 맞춤 설계 §9 TA6](../specs/2026-10-28-combat-map-tile-alignment-design.md#9-ta6-타일-세트-챕터-키-2026-11-21-구현--컴파일-미확인-새-시험-없음-unity-확인-대기)

## 1. 바뀐 것 (게임)

- 타일 세트 `CombatMapTileSetSO`에 **`chapterKey`**(챕터 = 맵 키, 기본 1)가 생겼습니다. 스테이지는 자기 챕터(Stage Root `mapKey`)의 세트만 쓸 수 있고, 다르면 **전투 진입 때 배경 표시가 멈춥니다**(`StageViewPropPresenter.Show`).
- 세트: `CombatMapTileSet_Temp` → `CombatMapTileSet_Chapter1`(GUID 그대로), 새 `CombatMapTileSet_Chapter2`.
- 타일 프리팹은 `Prefabs/Stage/MapTile/Chapter1/`(옛 `MapProp/Test/NewTest/Prefabs`에서 옮김, GUID 그대로)·`Chapter2/`(1장 프리팹의 Variant)입니다.

## 2. 고친 SO 모드 도구 줄 (호진님 파일)

| 파일 | 바뀐 것 |
|---|---|
| `Tool/Editor/CombatStageSoAssets.cs` | 필드 이름 상수 `TileSetChapter = "chapterKey"`, 읽기 `TileSetChapterKey(Object set)`(세트가 아니면 0), 대조 문구 `TileSetChapterProblem(tileSetGuid, mapKey)`(맞거나 세트 없음 = null, 아래 둘과 맵 에디터가 같이 씀), Root 맵 키 `RootMapKey(root)`. 카탈로그 `TileSets` 속성을 걷고 `TileSetsOf(int mapKey)`(그 챕터 세트만, 챕터마다 한 번 만들어 둠)로 바꿈 |
| `Tool/Editor/CombatLayoutWindow.SoTiles.cs` | '바닥 타일' 묶음의 세트 고르기가 `TileSetsOf(soDocument.mapKey)` — 이름 "타일 세트 (챕터 n)", 그 챕터 세트가 없으면 안내, 다른 챕터 세트가 들어 있으면 `TileSetChapterProblem` 경고. '타일 만들기'는 그 챕터 첫 세트 |
| `Tool/Editor/CombatStageSoValidation.cs` | `CheckPairs`가 바닥 타일 방식이면 `TileSetChapterProblem`이 낸 문구로 막음(배경 방식 이름을 읽으려고 `CombatStageSoNames`를 지역 변수로) |
| `Tool/SO모드 사용법.md` | 타일 세트 칸 설명·저장 검사 표 한 줄씩 |

## 3. 확인 부탁

- 세트의 Chapter Key를 Inspector에서 고치면 도구 목록은 **목록 새로고침** 뒤에 바뀝니다(다른 목록과 같음).
- 1장 스테이지를 틀로 2장 스테이지를 새로 만들면 1장 세트를 그대로 이어받아 저장 검사가 막습니다. 2장 세트를 고르면 풀립니다(자동으로 바꾸지는 않음).
- 3D 미리보기·맵 작업실 등 세트를 GUID로 읽는 곳은 바꾸지 않았습니다.

## 4. 지형 외형 챕터 모습 (2026-11-22 추가, 컴파일 미확인, 미전달)

정책 원본: [타일 맞춤 설계 §10 TA7](../specs/2026-10-28-combat-map-tile-alignment-design.md#10-ta7-지형-외형-챕터-모습-2026-11-22-구현--컴파일-미확인-새-시험-없음-unity-확인-대기)

- 게임: 지형 외형 SO `TerrainVisualDataSO`에 챕터 모습 목록 `chapterLooks`가 생겼습니다. 줄마다 `chapterKey`·`prefab`·`localOffset`·`localScale`·`surfaceHeight`·이웃 모양 칸 다섯(칸 이름은 기본 모습과 같음)이고, 그 챕터에서는 줄의 모습을, 줄이 없으면 기본 모습을 씁니다. 이름·설명·방식은 공통이라 외형은 지금처럼 종류마다 하나입니다.
- 고친 도구 줄(호진님 파일):

| 파일 | 바뀐 것 |
|---|---|
| `Tool/Editor/CombatStageSoAssets.cs` | 필드 이름 상수 `TerrainChapterLooks = "chapterLooks"`·`TerrainLookChapter = "chapterKey"`. `TerrainVisuals()`가 `VisualTable`의 끝 선택 인자 `looksPath`로 줄도 읽음(줄 하나 = 새 도우미 `VisualOf`, 방식은 기본 모습 것). 유닛·오브젝트 표는 그대로 |
| `Tool/Editor/CombatStageSoVisuals.cs` | `CombatStageSoVisual` 끝 선택 인자 `chapterLooks`·`ForChapter(chapterKey)`(게임 `TerrainVisualData.ForChapter` 사본), `Of(layer, guid, chapterKey = 0)`이 지형이면 그 챕터 모습, `RaiseSurfaces`가 `document.mapKey`를 넘김 |
| `Tool/Editor/CombatStageSoPreview.cs` | `RebuildPlacements`가 `document.mapKey`로 지형 모습을 고름(맵 키는 작업본 JSON에 있어 바꾸면 배치를 다시 놓음) |

- 그대로: 2D 이름 목록(`TerrainVisualNames`, 이름 공통), 이웃 모양 지형 목록(`EdgeShapeTerrainKinds` — 게임이 줄의 모양 사용 여부를 기본과 같게 막아 기본 모습만 봐도 됨), 토네이도 몸 비율(`TornadoBodyRatio` — 토네이도는 줄 금지), 바닥 교체 판정(`SoTiles.cs`의 `Of(...)?.ReplacesTile`, 방식 공통).
