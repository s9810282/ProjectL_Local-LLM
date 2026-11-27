# 전투 맵 바닥 타일 맞춤 설계 (초안)

> **2026-11-10 후속 설계:** 제작 규격 2·OutlineCellSpacing 기반 배경/타일 공통 배율과 Combat/Authoring 동일 적용은 [공통 배율 설계](2026-11-10-combat-map-common-scale-design.md)를 따른다. 아래 TA1~TA4는 기존 동작의 이력/이전 기준이며 새 배율 계약은 아직 미구현이다. 새 모델로 바꿔도 기존 표시 결과를 보존해야 하며, 맞지 않는 기존 간격은 자동 수정하지 않고 전환을 보류한다. 10-31 소수 크기 지원을 이미 삭제한 것으로 해석하지 않는다.

- 날짜: 2026-10-28
- 범위: 배경 방식 `PrefabWithTiles`(구멍 난 바닥 프리팹 + 타일)의 배경·타일을 필드에 맞춰 놓는 규칙
- 상태: 결정 완료(2026-10-28 사용자 "모두 A" — Q-TA1~Q-TA6 모두 A, 이어서 Q-TA1은 사용자 지시로 C "기준점은 `ViewStageDataSO` 값"으로 바꿈, 그 뒤 "타일 루트는 배경 자식이 아니라 칸 루트 아래, 배경과 같은 오프셋" → TA1~TA3 개정 3, 이어서 "기준점 = 게임 (0,0) 칸이 놓일 타일 맵 칸 좌표" → TA2·TA3 개정 4, 이어서 "MapTile 배경 하위로 넣고 Offset x,y,z" → TA1~TA3 개정 5). Task 계획 [map-tile-alignment-plan](../plans/2026-10-28-combat-map-tile-alignment-plan.md)
- 앞 단계: 타일 데이터·생성은 끝남(CLAUDE.md "2026-10-28 전투 맵 바닥 타일"). 한 번 구현한 원점 맞춤(맵 루트를 거꾸로 돌림)은 사용자 지시로 롤백함

## 1. 요구 (사용자, 2026-10-28)

| 번호 | 요구 |
|---|---|
| R1 | 타일 맵 크기는 스테이지 필드 크기와 따로 정한다. |
| R2 | 필드가 타일 맵보다 작아도 중앙이 맞아야 한다. **→ 개정 4(10-28 사용자): 자동 중앙 대신 기준점(게임 (0,0)이 놓일 타일 칸)으로 데이터가 자리를 정한다. 중앙에 두려면 그 값을 고른다.** |
| R3 | 타일 맵(지금 16 × 16, 짝수)과 필드(지금 홀수)의 짝·홀이 어떻게 섞여도 된다. |
| R4 | 스테이지 전투 데이터의 (0,0)은 화면 좌하단이며 바꾸지 않는다. |
| R5 | 짝·홀이 다르면 **칸 경계와 타일 경계를 맞추고, 중앙은 반 칸 옮긴다**(사용자 선택 "경계 맞추고 반 칸 이동"). **→ 개정 4: 기준 타일 모서리 = 칸 모서리라 경계는 늘 맞고, 반 칸 규칙은 쓰지 않는다.** |
| R6 | 배경과 타일은 함께 움직인다. 타일은 늘 구멍에 붙어 있어야 한다. |

## 2. 지금 구조에서 확인한 사실

- 배경·타일은 Combat 씬 로드 −195(`SceneNodeOrder.CombatBackdrop`)에 세운다. 순서는 `BindSceneUI`(−200) → 배경·타일(−195) → `BindCameras`(−190) → LifeCycle(0) → View 연결·필드 구성(+100)이다.
- 배경 프리팹 안의 Day·Night 카메라는 배경을 세운 직후 월드 기준 자세로 읽힌다(카메라 조작 설계 CC6). 맵 위치는 −195 안에서 끝나야 한다.
- 필드(`FieldView`·`FieldGridMapper`)는 +100에 만든다. −195에는 없다.
- 보드 크기는 −195에도 Buffer에서 읽을 수 있다. 전투 준비 Job이 씬 전환보다 먼저 돈다(`CombatPlan.RegisterEntry`: 준비 → 전환).
- 칸 간격은 GridOutline 모드(운영 `StageFieldView_Default`의 `fieldDisplayMode: 1`)면 View DB `outlineCellSpacing`(지금 1 × 1)이다. 칸 프리팹 모드는 연결 때 칸 프리팹을 만들어 재서 정하므로 −195에는 모른다.
- 필드는 칸 루트 원점을 격자 중앙으로 놓는다. 칸 루트는 회전하면 안 되고(격자 아웃라인·데칼이 그리지 않음), 월드 크기는 1이어야 한다(`ValidateCellsRoot`).
- 카메라가 배경 안에 있어 배경 회전이 곧 화면 방향이다. R4는 배경 회전 값과 카메라 배치로 지켜진다.
- (작성 때) 타일 루트 값에 구멍 자리(배경 −90°·0.5배)를 한 번 더 적고 있었다(SSOT 위반). TA1·TA2로 기준점 하나만 남겼다.

## 3. 짝·홀 규칙 (R2·R3·R5) — 개정 4로 대신함

> 개정 4(10-28)부터 코드는 이 규칙을 쓰지 않는다. 자리는 기준점(TA2)이 정하고, 아래 표는 "가운데에 가깝게 두려면 기준점을 어떻게 고르나"의 참고로만 남긴다(예: 9칸 필드·16타일·k = 1이면 가운데는 3.5 → 3 또는 4).

필드 한 축의 칸 수를 W, 칸 간격을 c, 같은 축의 타일 수를 T, 타일 한 장의 월드 크기를 k·c(k는 1 이상의 정수)라 하자. 둘 다 중앙에 두면 필드 경계는 c(i − W/2), 타일 경계는 kc(j − T/2)에 온다.

- 타일 경계를 s만큼 옮겨 필드 경계에 얹으려면 `s / c ≡ (kT − W) / 2 (mod 1)`이어야 한다.
- 그래서 **s는 0 아니면 c/2**다. `(kT − W)`가 짝수면 0(중앙 그대로), 홀수면 c/2(반 칸)다. k와 상관없이 늘 필드 반 칸이다.

| 타일 수 T | k | 필드 W | (kT − W) | 옮김 |
|---|---|---|---|---|
| 16 | 1 | 15 | 1 | 반 칸 |
| 16 | 1 | 9 | 7 | 반 칸 |
| 16 | 1 | 16 | 0 | 없음 |
| 16 | 1 | 10 | 6 | 없음 |
| 16 | 2 | 15 | 17 | 반 칸 |

타일 루트가 배경과 같은 배율 보정을 받아 지금 Test 값은 타일 2 × 0.5 = 1 = 칸 간격, k = 1이다.

## 4. 설계

### TA1 타일 루트는 배경 자식, 배경 로컬 Offset에 놓음 (2026-10-28 개정 5)

- 타일 루트(`MapTileRoot`)는 배경 인스턴스 아래 자식으로 두고, 배경 로컬 위치 `offset`(x, y, z)에 회전 없이·배율 1로 놓는다(10-28 사용자 "MapTile 배경 하위로 넣고 Offset 넣는걸로 하자 x,y,z. 그 후에 조정하는걸로"). 배경의 회전·배율은 부모라서 그대로 받는다.
- 그래서 타일 축은 배경 축이고, 구멍 자리는 `offset` 하나로 적는다. 타일 격자 가운데는 타일 루트 원점이다.
- 타일 루트는 배경과 함께 없어진다(배경 표시가 따로 들고 있지 않음).
- 거쳐 온 안(기록): ① 프리팹 안 기준점 컴포넌트(만들었다가 지움) → ② 타일 루트를 배경 자식으로(기준점 값 자리) → ③ 칸 루트 아래 필드 기준(회전·배율 없음) → ④ 칸 루트 아래 배경과 형제·같은 보정(개정 3·4) → ⑤ 지금 안(배경 자식 + Offset x·y·z).

### TA2 기준점 값 (2026-10-28 개정 5)

- 값은 `ViewStageDataSO`(그 안의 프랍 → 타일 배치)에 있다(Q-TA1 → C).
- `offset`(실수 셋): 타일 루트의 배경 로컬 위치. 타일 격자 가운데(구멍 가운데)가 여기에 오고, y는 타일 바닥(피벗) 높이다. 배경 로컬 좌표라 배경 배율이 곱해진다. 개정 4 뒤에 잠깐 둔 `tileOffset`(칸 단위)·`anchorHeight`를 대신한다(형식이 달라 옛 값은 이어지지 않음, Test는 같은 자리로 옮겨 적음).
- `anchorTile`(정수 둘): **게임 그리드 (0,0) 칸이 놓일 타일 맵 칸 좌표**(10-28 사용자 선택 "타일 맵 칸 좌표"). 화면(필드) 기준으로 타일 맵 좌하단(필드 −X·−Z) 타일이 (0,0)이고, x = 필드 X·y = 필드 Z 방향 타일 수다. 배경 회전과 무관하다(타일 루트 순서 `KindAt`과는 회전만큼 다를 수 있음). 타일 한 장이 칸 여럿(k > 1)이면 그 타일의 좌하단 칸이 (0,0)이다. 0 이상은 DB가, 타일 맵 안인지는 맞춤 계산이 본다(회전에 따라 화면 기준 가로·세로 수가 바뀌어서).
- `tileSize`는 타일 루트 단위(배경 배율이 걸리기 전)다.
- 타일 종류별 외형은 공유 SO `CombatMapTileSetSO`의 항목(프리팹 + 윗면 높이 `surfaceHeight`, 타일 루트 단위)이다(10-28 사용자 "타일마다 높이가 다름"). 높이는 지금 보관만 하고, Core까지 넘기는 설계는 열린 일이다(계획 §6.8).
- 칸 자리(`CenterOf`)·격자 가운데(`GridCenter`)는 `CombatMapTilesData`의 격자 모서리 한 줄에서 나온다. 타일이 배경 자식이라 구멍과 타일은 늘 붙어 있다(R6).

### TA3 맵 맞춤은 −195에 코드가 한다 (배경을 옮기면 타일이 따라옴, 개정 5)

배경에 보정을 넣고 그 아래 타일 루트를 세운 직후, 카메라를 읽기 전에 아래를 차례로 한다. 필드는 그대로 둔다(R4, Core 좌표·필드 동작 무변경).

1. **기울기 검사**: 타일 격자 면이 필드 바닥면과 평행이어야 한다. 아니면 진입 오류다.
2. **회전 보정(Q-TA3)**: 타일 가로축이 필드 X·Z축 중 가까운 쪽과 평행하도록 남은 각(최대 45°)만큼 배경을 격자 가운데 기준으로 돌린다(타일은 자식이라 따라옴). 카메라도 같이 돈다. 어떤 90° 단위로 볼지는 `rotationOffset`이 정한다(R4).
3. **크기 검사**: 필드 기준 타일 한 장의 크기(배율 보정 반영)가 그 축 칸 간격의 정수배(k ≥ 1)여야 한다. 아니면 진입 오류다.
4. **옮김 계산(개정 4)**: 타일 맵 좌하단이 놓일 자리 = 게임 (0,0) 칸 좌하단(`FieldGridMapper.CornerLocal`) − 기준점 × 타일 한 장(필드 축). 지금 격자 가운데에서 그 자리까지의 차가 옮길 양이다. 타일이 90°·270° 돌았으면 필드 X축 타일 수는 세로 칸 수다. 기준 타일이 타일 맵 밖이면 진입 오류다.
5. **수평 이동**: 배경을 그만큼 수평으로 옮긴다(타일은 따라옴). 높이는 데이터 값 그대로다.
6. **넘침 비교(Q-TA5)**: 기준 타일에서 필드가 타일 맵 +X·+Z 쪽 밖으로 넘치면 알린다(칸 단위 비교).

- 이 방식에서 `positionOffset`의 x·z는 쓰이지 않는다(툴팁에 적음). 다른 배경 방식(Prefab·MapDefinition)은 지금과 같다.
- 맞춤 계산은 순수 함수(`CombatMapTileAlignment`)에 두고, 배경 표시는 그 결과를 배경 Transform에 적용한다.

### TA4 −195에 넘기는 필드 사실

- 보드 크기: `CombatDisplayValueReader`가 Buffer에서 읽어 넘긴다(새 읽기 하나). 전투가 없으면 타일 방식은 진입 오류다.
- 칸 간격: View DB `StageFieldViewData`의 GridOutline 칸 간격이다. 격자 아웃라인 렌더러가 같은 값을 쓰므로, 설정 → `FieldCellSpacing` 변환은 한 함수로 같이 쓴다(SSOT).
- 칸 프리팹 모드는 −195에 칸 간격을 모른다(Q-TA6).

### TA5 바꾸지 않는 것

- 필드·유닛·Core 좌표, `FieldGridMapper`·`FieldGridDecal`·`FieldView`·`CombatSceneDisplay`(R4).
- 카메라 읽기 시점(−195 안, 맞춤 뒤).
- 높이 맞춤(타일 윗면 = 필드 평면)은 이번 범위 밖이다. 데이터로 맞춘다.
- 렌더링: 타일 프리팹의 레이어·Rendering Layer(`FieldGround`가 없어 격자 데칼이 안 찍힘, 낮·밤 레이어 한 벌)는 에셋 작업이라 사용자에게 넘긴다.

## 5. 정할 것

| 번호 | 질문 | 권장 | 다른 안 | 이유 |
|---|---|---|---|---|
| Q-TA1 | 구멍 기준점을 어떻게 표시할까 | A 빈 컴포넌트(가칭 `CombatMapTileAnchor`)를 붙인 Transform | B 이름 찾기(`MapTileAnchor`) | **결정 C(10-28 사용자, A에서 바꿈): 프리팹에 넣지 않고 `ViewStageDataSO`의 기준점 값(배경 기준)으로.** |
| Q-TA2 | 타일 루트 위치·회전·크기 값 | A 남기고 기준점 기준 미세 조정으로 | B 없애고 기준점 하나로 | **Q-TA1 C에 따라 루트 위치가 곧 기준점(합침, TA2). 회전·크기 칸은 빼고 배경 것을 따름(10-28 사용자 "위치만 남겨"), 기준점은 칸 단위 자리 + 높이(10-28 사용자 "칸 단위 + 높이").** |
| Q-TA3 | 타일 축이 필드 축과 90° 단위로 맞지 않을 때 | **A** 남은 각만큼 자동 보정(맵·카메라 함께) | B 진입 오류 | 경계 맞춤(R5)은 축이 평행해야만 된다. A는 −88.55° 같은 값도 막지 않고 −90°로 맞춘다. 대신 넣은 각이 그대로 쓰이지 않는다. |
| Q-TA4 | 반 칸 옮길 방향 **(개정 4로 쓰지 않음 — 기준점이 자리를 정함)** | **A** 맵을 +X·+Z 쪽으로(필드가 타일 (0,0) 쪽에 붙음) | B −X·−Z 쪽으로 | 어느 쪽이든 경계는 맞고 차이는 반 칸뿐이라, 고정 규칙 하나만 있으면 된다. A는 남는 반 칸이 필드 (0,0)의 반대쪽(+X·+Z)에 생긴다. |
| Q-TA5 | 필드가 타일 맵보다 클 때(개정 4: 기준 타일에서 넘칠 때) | **A** 경고 한 줄 | B 진입 오류 | 넘친 칸은 배경 메시 위에 놓일 뿐 전투는 된다. 맵 툴이 생기면 그때 검사로 올릴 수 있다. |
| Q-TA6 | 칸 프리팹 모드에서 타일 방식 | **A** 타일 방식은 GridOutline만(아니면 진입 오류) | B 칸 프리팹 크기를 미리 재는 함수를 만들어 같이 씀 | 운영 설정은 GridOutline이다. B는 −195에 칸 프리팹을 재는 길이 하나 더 생긴다. |

## 6. 바뀔 파일 (예상)

| 구분 | 파일 | 내용 |
|---|---|---|
| 새 | `ViewSystem/Combat/Display/Map/CombatMapTileAlignment.cs` | 회전 보정·크기 검사·기준점 옮김 순수 계산(개정 4, 옛 반 칸 옮김) |
| 고침 | `StageViewPropDataSO.cs` | `positionOffset`·`rotationOffset` 툴팁 |
| 고침 | `CombatMapTilesData.cs` | 루트 값 → 타일 루트 배경 로컬 위치 `offset`(x·y·z)·기준점 `anchorTile`(정수, 게임 (0,0)이 놓일 타일 칸), 격자 가운데 = 루트 원점 |
| 고침 | `StageMapTilePresenter.cs` → `StageMapTiles.cs` | 정적 `Build`, 배경 아래 타일 루트를 `offset` 자리에(개정 5) |
| 고침 | `StageViewPropPresenter.cs` | 맞춤 순서(타일 → 보정 → 이동 → 카메라 읽기) |
| 고침 | `CombatLoadedScene.cs`·`CombatDisplayValueReader.cs` | 보드 크기를 −195에 넘김 |
| 고침 | `FieldCellSpacing.cs`·`FieldOutlineRenderer.cs` | 설정 → 칸 간격 변환 한 함수 |
| 고침 | `CombatSceneDisplayFactory.cs` | 배경 생성에 필드 설정 넘김(연결 줄, 민형님 공유 문서에 기록) |
| 에셋 | `Test.asset` | 기준점 칸 단위 자리 (−1, 0)·높이 −2를 넣고 옛 루트 키 셋을 지움(프리팹은 고치지 않음) |

시험은 쓰지 않는다(View 작업 지시). 컴파일·재생 확인은 사용자가 Unity에서 한다.

## 7. 확인 방법 (Unity)

1. Test 스테이지(필드 9 × 9, 타일 16 × 16, k = 1): 칸 경계와 타일 경계가 겹치고, 게임 (0,0) 칸이 화면 기준 타일 `anchorTile` 칸에 있다. (3, 3)이면 10-28 사용자 스크린샷(개정 3·기준점 0)과 같은 자리다.
2. `anchorTile`을 (4, 4)로: 맵이 화면 좌하단 쪽으로 타일 한 장 옮겨진다. 필드 크기를 짝수로 바꿔도 경계는 겹친다.
3. 배경 `rotationOffset`을 −88.55°로: −90°일 때와 같은 화면이다(Q-TA3 A).
4. 필드 (0,0) 칸이 화면 좌하단이다(R4).
5. 배경 `positionOffset` x·z를 바꿔도 맵 자리가 같고, 회전·배율을 바꾸면 타일도 같이 돌고 커져 구멍에 붙어 있다.
6. 다른 배경 방식 스테이지(A·B·C·보스)는 화면이 그대로다.

## 8. 예상 점수 (7기준, 알려진 문제 기준)

| 기준 | 지금(롤백 상태) | 설계대로 | 근거 |
|---|---|---|---|
| SSOT | 6 | 9 | 구멍 자리 한 곳, 칸 간격 변환 한 함수, 맞춤 규칙 한 함수 |
| SOLID | 8 | 8.5 | 계산(순수 함수)과 적용(배경 표시) 분리 |
| FW | 9 | 9 | 씬 Node 순서·카메라 수집 그대로 |
| 독립성 | 8 | 8.5 | 필드·표시·Core 무변경, 다른 배경 방식 그대로 |
| 캡슐화 | 8 | 8.5 | 기준점 찾기는 컴포넌트 한 곳 |
| C#/Unity 권장 | 8 | 8.5 | 컴포넌트 표시, 수명은 Transform 부모가 정함 |
| If/Tick | 9 | 9 | 진입 때 한 번, Tick 없음 |
| 합 | 약 8.0 | 약 8.7 | |

남는 것: 높이 맞춤 규칙 없음, 타일 렌더링 레이어(에셋), 칸 프리팹 모드 미지원(Q-TA6 A).

## 9. TA6 타일 세트 챕터 키 (2026-11-21, 구현 — 컴파일 미확인, 새 시험 없음, Unity 확인 대기)

사용자 요청: "CombatMapTileSet에 ChapterKey 값 받아서 구분되게, Prefab도 챕터별 구분되게." 결정(사용자): **스테이지가 세트를 직접 고르고 세트의 챕터를 검사**(챕터 키로 자동 고르기 안은 고르지 않음), **프리팹은 챕터 폴더로 나누고 2장은 1장 프리팹의 Variant**.

- 챕터 키 = 맵 키(Stage Root `mapKey`, `StageMapBackground.chapterKey`와 같은 값).
- 값: `CombatMapTileSetSO.chapterKey`(`Min(1)`, 기본 1). 검사(1 이상)는 `CreateVisuals` 한 곳, 타일 배치 `CombatMapTilesData.ChapterKey`가 세트의 값을 들고 간다(생성자 끝 인자).
- 규칙 원본: 배경 표시 `StageViewPropPresenter.Show(stageKey, chapterKey, boardSize)`. 바닥 타일 배치가 있고 `chapterKey ≥ 1`인데 세트 챕터와 다르면 **아무것도 세우기 전에** 예외(전투 진입 F1). `chapterKey < 1`은 챕터를 모르는 것(맵 없는 특성 연출 확인 도구, 0)이라 대조하지 않는다. 타일 배치 읽기(`data.MapTiles`)를 세우기 앞으로 옮겼다(잘못된 값도 세우기 전에 멈춤, 결과는 전과 같음).
- 챕터 값: 표시 값 읽기 `CombatDisplayValueReader.CurrentMapKey`(Core 현재 진행, 맵 없으면 0) 하나를 표시 값 `MapKey`와 배경 세우기(`CombatLoadedScene.Load`)가 함께 쓴다. View는 InGame DB를 읽지 않는다(P6).
- SO 모드 도구(호진님 영역, 공유 [tile-chapter-key-hojin-share](../handoffs/2026-11-21-combat-map-tile-chapter-key-hojin-share.md)): 세트 목록은 스테이지 챕터 세트만(`CombatStageSoCatalog.TileSetsOf(mapKey)`), 다른 챕터 세트가 들어 있으면 경고, '타일 만들기'는 그 챕터 첫 세트, 저장 검사(`CheckPairs`)가 챕터가 다르면 막는다. 문구는 도구 쪽 함수 하나 `CombatStageSoAssets.TileSetChapterProblem`(SO 모드 화면·저장 검사·맵 에디터가 함께 씀).
- 맵 에디터(배경 편집 씬 `CombatMapAuthoring` 루트 Inspector·FBX 배치 창 전투 미리보기, 2026-11-21 사용자 "맵 에디터도 업데이트"): 둘이 쓰는 스테이지 맥락 `FbxCombatStageContext`가 Root 챕터(`RootMapKey`)·타일 세트 이름과 챕터·대조 문구를 읽어 정보 줄 "챕터"·"타일 세트"와 경고(`DrawChapter`)를 그린다. 작업실은 세트를 고르지 않으므로 **막지 않고 알리기만** 한다(배경 맞춤은 타일 크기만 보고 챕터와 무관, 고치는 곳은 SO 모드). FBX 배치 창은 ViewStage·표 해시가 바뀔 때만 맥락을 다시 읽어, 세트 에셋의 Chapter Key만 고친 경우는 ViewStage를 다시 고르면 반영된다.
- 에셋:
  - 세트: `CombatMapTileSet_Temp` → `DataBaseSO/ViewGroup/CombatMapTile/CombatMapTileSet_Chapter1.asset`(이름만 바꿈, GUID 그대로, `chapterKey: 1`), 새 `CombatMapTileSet_Chapter2.asset`(`chapterKey: 2`, 종류·높이는 1장과 같고 프리팹만 2장 Variant).
  - 프리팹: 1장 타일 7개(`dummy_background_tile*`)와 원본 FBX를 `Prefabs/Stage/MapProp/Test/NewTest/{Prefabs,Source}/` → `Prefabs/Stage/MapTile/Chapter1/`·`Chapter1/Source/`(GUID 그대로, 배경 `dummy_background_foundation (1)`·`NewNewStageTest`는 그대로). 2장 = `Prefabs/Stage/MapTile/Chapter2/Chapter2_{Tile1~4,BrokenTile,Boundary,BoundaryCorner}.prefab`(1장 프리팹의 Prefab Variant, 이름 외 덮어쓰기 없음 — 2장 아트가 오면 Variant 안 모델만 바꾼다).
  - 2장 스테이지 맵 프랍 셋(`StageViewProp_Chapter2_Boss`·`_Regular`·`Test 2`)이 2장 세트를 가리킨다. 1장 19개는 1장 세트 그대로(GUID가 같아 파일 무변경).
- 확인(Unity): ① 1장 스테이지 진입 화면 그대로 ② 2장 스테이지 진입 화면 그대로(Variant라 같은 모델) ③ 2장 스테이지 맵 프랍에 1장 세트를 넣고 진입 → 세우기 전 예외 ④ SO 모드에서 2장 스테이지의 세트 목록에 2장 세트만, 1장 세트를 넣은 작업본은 경고·저장 막힘 ⑤ 타일 세트 Inspector에 Chapter Key 칸 ⑥ 특성 연출 확인 씬 배경 그대로 ⑦ 맵 에디터(배경 편집 씬 루트·FBX 배치 창)에서 2장 ViewStage를 고르면 "챕터 2"·"타일 세트 CombatMapTileSet_Chapter2 (챕터 2)", 챕터가 다르면 경고만(불러오기는 됨).

## 10. TA7 지형 외형 챕터 모습 (2026-11-22, 구현 — 컴파일 미확인, 새 시험 없음, Unity 확인 대기)

사용자 요청: "Terrain에도 챕터별 구분 넣어줄래." 결정(사용자): **외형 안에 챕터 모습 목록**(챕터마다 외형 에셋을 따로 두는 안은 고르지 않음 — 이름·설명·방식이 챕터마다 갈라지고 호버 문구·SO 모드 이름 목록까지 챕터로 골라야 해서), **프리팹은 챕터 폴더로 나누고 2장은 1장 프리팹의 Variant**(TA6과 같은 꼴).

- 값: 지형 외형 SO `TerrainVisualDataSO`의 새 목록 `chapterLooks`(줄 = `TerrainChapterLookInput`: `chapterKey`(Min 1)·`prefab`·`localOffset`·`localScale`·`surfaceHeight`·이웃 모양 칸 다섯). 줄 하나가 그 챕터의 모습 전체이고, 이름·설명·아이콘·표시 방식·약한 지반 하강량·토네이도 설정은 기본 외형 값을 모든 챕터가 함께 쓴다. 줄이 없는 챕터는 기본 모습이다.
- 규칙 원본: 순수 값 `TerrainVisualData`. `ChapterKey`(기본 모습 0, 챕터 모습 1 이상)와 고르기 `ForChapter(chapterKey)`(줄이 있으면 그 모습, 없거나 0 이하면 기본). 검사는 생성자 한 곳(`CreateChapterLooks`): 챕터 1 이상·두 줄 금지·종류와 표시 방식이 기본과 같음·**이웃 모양 사용 여부(모양 칸이 하나라도 있는지)가 기본과 같음**(스테이지 외형 회전 금지 검사가 챕터마다 달라지지 않게, SO 모드 `EdgeShapeTerrainKinds`도 기본 모습만 봄)·**토네이도는 줄 금지**(전용 연출 설정이 프리팹 크기에 묶임). 줄 하나의 규칙(타일 위는 프리팹 필수 등)은 기본 모습과 같은 생성자 검사를 지나고, 오류 문구 앞에 "챕터 n 모습:"이 붙는다. DB 생성(부트) 때 멈춘다.
- 표시: 지형 표시 `FieldTerrainPresenter`가 `BindChapter(chapterKey)`로 이번 전투 챕터를 받고, 외형 읽기를 모두 `VisualOf`·`TryVisualOf`(= 그 챕터 모습) 둘로 지난다(높이 표 채우기·이웃 표·그릴 수 있는지·외형 선택·약한 지반 진입·종류 바뀜). 풀 열쇠 `TerrainLookKey`에 고른 모습의 챕터(`visual.ChapterKey`, 기본 = 0)를 넣어 풀마다 한 모습만 담기고, 챕터 모습이 없는 챕터들은 같은 풀을 쓴다. 챕터는 표시 설치 `CombatSceneDisplay.Install` → `CombatFieldDisplay.Build(state, values.MapKey)` → 지형 표시(바닥 타일 연결 다음). 챕터 값은 TA6과 같은 `CombatDisplayValueReader.CurrentMapKey` 하나다.
- 바뀌지 않는 것: 호버 설명(`CombatEnvironmentText`·`CombatEnvironmentDescriptionFactory` — 이름·설명은 모든 챕터 공통), 토네이도 표시(줄 금지라 기본 모습), 특성 연출 확인 도구(챕터를 묶지 않아 0 = 기본 모습), 외형 표 조회 계약 `ITerrainVisualTableQuery`(종류마다 하나 그대로), Factory.
- SO 모드 도구(호진님 영역, 공유 [tile-chapter-key-hojin-share](../handoffs/2026-11-21-combat-map-tile-chapter-key-hojin-share.md) §4): 3D 미리보기 외형 표 `CombatStageSoAssets.TerrainVisuals()`가 챕터 모습 줄도 읽고(`VisualTable` 끝 선택 인자), `CombatStageSoVisual.ForChapter`(게임 `ForChapter` 사본)·`CombatStageSoVisuals.Of(layer, guid, chapterKey)`로 배치(`CombatStageSoPreview.RebuildPlacements`)와 칸 높이(`RaiseSurfaces`)가 작업본 `mapKey`의 모습을 쓴다. 2D 이름 목록·바닥 교체 판정(방식은 공통)은 그대로.
- 에셋:
  - 폴더: 새 `Prefabs/Stage/Terrain/`(+ `Chapter1/`·`Chapter2/`, 각 아래 `Wall/`·`HighGround/`).
  - 1장: 벽 7개 폴더째 `Prefabs/Stage/MapProp/Wall/` → `Terrain/Chapter1/Wall/`(폴더 `.meta` 포함, GUID 그대로 — 참조는 벽 외형 하나뿐, 04·07은 전부터 참조 없음), 고지대 셋 `Prefabs/Default/Environment/HeightGround_{Center,OneSide,TwoSide}` → `Terrain/Chapter1/HighGround/`(GUID 그대로, 꼬리 보스 외형의 임시 꼬리도 같은 GUID라 그대로).
  - 2장 Variant 8개(이름 외 덮어쓰기 없음): `Terrain/Chapter2/Wall/Chapter2_prop_wall0{1,2,3,5,6}_001.prefab`(벽 외형이 쓰는 다섯만), `Terrain/Chapter2/HighGround/Chapter2_HeightGround_{Center,OneSide,TwoSide}.prefab`. 약한 지반 2장은 TA6의 `MapTile/Chapter2/Chapter2_BrokenTile`.
  - 외형 줄(챕터 2 하나씩, 보정·배율·높이는 기본과 같은 값): `TerrainVisual_Wall`(모양 칸 배치도 기본과 같은 짝), `TerrainVisual_HighGround`(배율 1.3333334·높이 0.59999996, 비어 있던 세 모양 칸도 기본처럼 Center Variant), `TerrainVisual_WeakGround`(높이 −0.2). 모래폭풍·존재 변경·토네이도·낭떠러지는 효과라 줄 없음(모든 챕터 공통).
- 확인(Unity): ① 컴파일·부트 DB 생성 ② 1장 스테이지 벽·고지대·약한 지반 화면 그대로 ③ 2장 스테이지도 그대로(Variant라 같은 모델) — 2장 Variant 안 모델을 바꿔 보면 2장에서만 바뀜 ④ 외형 SO Inspector "챕터별 모습" 목록 ⑤ 줄 규칙: 토네이도에 줄을 넣거나, 고지대 2장 줄의 모양 칸을 모두 비우면 DB 생성 예외 ⑥ SO 모드 3D에서 2장 스테이지의 벽·고지대가 2장 Variant(모델을 바꿔 보면 구분됨) ⑦ 꼬리 보스 임시 꼬리 그대로(고지대 Center GUID 유지).
