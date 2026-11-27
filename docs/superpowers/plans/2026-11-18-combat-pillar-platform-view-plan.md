# 전투 기둥·이동 플랫폼·장애물 타수 View Task 계획 — 2026-11-18 (2판)

설계: [pillar-platform-view-design](../specs/2026-11-18-combat-pillar-platform-view-design.md)(PP1~PP7). 상태: **계획 2판, 코드 착수 전.**

## 0. 결정과 착수 조건

### 0.1 결정

- 1판(2026-11-18 사용자 "Q-PP3: UI 작업까지 우리가 해야함. 일단 이대로 계획 세워봐"): Q-PP3 UI도 우리, 나머지 권장 A.
- **2판(2026-11-18 사용자 "UI 일단 칸으로 나누지 말고 현재 타수 / 최대 타수를 HP처럼 보여줘도 되는 거 아냐? 작업 순서는 기둥을 뒤로 미루고 플랫폼 작업부터"):**
  - **Q-PP3 = B로 바뀜:** 장애물 HUD는 지금 체력 바·숫자를 그대로 쓰고 값만 `RemainingHits`/`RequiredHits`. 칸 UI·새 프리팹·HUD 프리팹 변경 없음. 바꾸는 `UnitHUD` 줄은 `SetStructure`의 값 한 줄(현강님 줄 — 공유 메모). 피격 숫자는 잃은 타수 "-N"(체력 숫자와 같은 자리·같은 모양).
  - **순서:** 안전망 → 플랫폼(표시 → 재생 → 예보) → 장애물 타수 → 기둥(메운 낭떠러지·기둥 미리보기 포함) → 문서.
- 설계 P1~P5 그대로.

### 0.2 착수 조건

- 죽음의 손 피격(`CombatSweepHits`, 커밋 전)이 `CombatCharacterEventHandler`·`CombatSceneEventPresenter`를 고치고 있다. 먼저 커밋 권장(겹치는 Phase: PP-c 플랫폼 재생·PP-f 기둥).
- 확인용 내용(T-0): 플랫폼은 PP-b부터, 장애물 정의 표는 PP-e부터, 기둥은 PP-f부터 필요.

### 0.3 진행 규칙

- Phase마다 멈추고 보고. 새 시험 없음, MSBuild 안 돌림, 보고에 "컴파일 미확인". 검토 에이전트는 묶음 끝(PP-g)에 한 번.
- 새 `.cs`는 `.meta`를 함께(GUID 새로). SO 코드와 바뀐 기본 에셋은 한 커밋.

---

## 1. Phase와 Task

`C` = `Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/ViewSystem/Combat`, `DV` = `Assets/ProjectL/Script/Systems/DataBaseSystem/Data/View`, `VDB` = `Assets/ProjectL/DataBaseSO/ViewGroup`.

### T-0 확인용 내용 (커밋 안 함, 사용자 결정)

- Ta0.1 `Test.asset` `environment.movingPlatforms` 둘(길이 2·3, 하나는 낭떠러지 위, 끝점에서 반전되게).
- Ta0.2 장애물 정의 표 에셋 + `InGameGroup.asset` 한 줄, `Obstacle_PowderBarrel`·`Obstacle_Supplies` `requiredHits` 임시 3·1.
- Ta0.3 기둥 정의 하나(`requiredHits` 2, `fallLength` 3)·배치 둘(하나는 낭떠러지 쪽).
- 지금 `Test.asset`에 다른 작업 변경이 있어 넣을 때 따로 본다.

### PP-a 안전망 (화면: 멈추지 않음, 순간 이동)

| Task | 파일 | 내용 |
|---|---|---|
| a.1 | `DataBaseSystem/Data/InGame/Table/Terrain/Enum/TerrainContentKind.cs` | 끝에 `MovingPlatform = 8`·`FilledCliff = 9`(Q-PP1 A, DB 공유 파일) |
| a.2 | `C/Display/Map/EnvironmentVisualKinds.cs` | 두 갈래 |
| a.3 | `C/Display/Map/CombatEnvironmentFacts.cs` | `IsMovingPlatform(source)` 하나 |
| a.4 | `C/Display/Map/TerrainViewSet.cs` | `TryShow`·`TryReplace`가 플랫폼이면 그리지 않음 |
| a.5 | 지형 외형 표 검사 | 외형이 없어도 되는 종류(`MovingPlatform`) 갈래. `FilledCliff` 외형은 PP-f — 그 전엔 "외형 없음 = 안 그림"(낭떠러지가 메워지면 결과 끝에 구멍이 사라지고 빈 바닥, 지금 데이터로는 닿지 않음) |
| a.6 | `C/Input/Assist/CombatEnvironmentText.cs` | 두 종류는 외형 문구가 생길 때까지 설명 건너뜀 |
| a.7 | `C/Playback/Ordering/CombatEventTypeTable.cs` | 사건 52~58 줄, 처리기 칸 새 값 `Platform`·`Pillar`. 52는 `Structure` 칸·주체 = 장애물·근원 = `Origin`. 이 Phase에서는 사실만(경고 없음) |
| a.8 | `C/Playback/Handlers/CombatEventHandlerTable.cs`·새 `CombatPlatformEventHandler.cs`·`CombatPillarEventHandler.cs`(빈 꼴, + `.meta`) | 칸 연결 |
| a.9 | Q-PP8 A | 어느 스테이지가 장애물 정의를 켜는지 정적 대조 → 보고 |

정한 것: TP-1 처리기 칸을 플랫폼·기둥 따로.

Unity 확인 Ua: ① 플랫폼 있는 Test 진입이 멈추지 않음 ② 콘솔에 "표시 계약 없음" 경고 0.

### PP-b 플랫폼 표시

| Task | 파일 | 내용 |
|---|---|---|
| b.1 | 새 `DV/Table/PlatformVisual/`(Data·SO·Table, + `.meta`), `ViewTableKey`·`ViewDataBase`·Factory 연결 줄, `VDB/PlatformVisual/`(설정 하나)·`ViewGroup.asset` 한 줄 | Q-PP4 A: 칸 프리팹·화살표 프리팹·표면 높이·한 칸 시간·반전 멈춤(0.15)·설명 문구 |
| b.2 | 새 `C/Display/Map/FieldPlatformPresenter.cs` | 원본 ID마다 인스턴스(칸 프리팹 × 길이, 모양 축), 화살표 = `TravelAxis` × `TravelSign`, `Render(ReadPlatforms(), mapper)`·`Release`·재생용 `Place(id, anchor, sign)` |
| b.3 | `C/Display/Map/CombatFieldDisplay.cs`·설치·결과 끝 갱신·해제 목록 | 연결 |
| b.4 | `C/Display/Field/FieldSurfaceHeights.cs`·지형 다시 채우기 | 플랫폼 칸 = 표면 높이(탑승자가 그 위) |
| b.5 | `C/Input/Assist/CombatEnvironmentText.cs` | 플랫폼 설명 문구(b.1) |
| b.6 | 임시 `Prefabs/Default/Environment/Platform_Cell.prefab`(+ `.meta`), 화살표는 `Prefabs/Combat/Arrow.prefab` 재사용 | 아트 전 |

Unity 확인 Ub: ① 처음 자리·방향 ② 표시 다시 붙이기 뒤 방향 ③ 밑 낭떠러지 보임 ④ 일반 탑승·하차 ⑤ 결과 끝 자리(재생 전이라 순간 이동).

### PP-c 플랫폼 재생

| Task | 파일 | 내용 |
|---|---|---|
| c.1 | 새 `C/Playback/Support/CombatPlatformFrames.cs` | 결과 시작에 57 Translation마다 `SourceChange`·뒤 Moved(Forced) 탑승자 사건을 소속으로, `IsClaimed(e)`, 취소·끝에 비움 |
| c.2 | `C/Presentation/Movement/CombatMovementKind.cs`·`CombatStepStyles.cs`·새 `CombatPlatformStepStyle.cs` | 이동 종류 `Platform`(미끄러짐, 높이 0, 시간 = b.1 값) |
| c.3 | `C/Playback/Handlers/CombatPlatformEventHandler.cs` | 57 Translation: 플랫폼 몸(`Place` 보간)과 `Passengers` 몸을 같은 시간·곡선(배치 대여 `Interpolate`), 완료 = 프레임 끝. Turnaround: 화살표 반전 + 멈춤. 55·56·58은 바로 완료 |
| c.4 | `C/Playback/Support/CombatMovementPresentation.cs`·`CombatFactEventHandler.cs` | `IsClaimed`면 걸음 레인을 열지 않고 사실만 |
| c.5 | `C/Playback/Players/CombatSubjectBlocking.cs`·형식 표 주체 | Q-PP5 A: 57 주체 = 플랫폼 원본 + 탑승자, 같은 원본의 다음 프레임은 앞 프레임 완료까지 |
| c.6 | `C/Playback/Ordering/CombatConcurrentGroups.cs` | 프레임 뒤 진입 효과 순서 확인, 필요하면 한 줄 |

정한 것: TP-2 프레임 소속 = 그 Translation의 `SourceChange` 바로 뒤에 이어지는 탑승자 Moved(Forced)만, TP-3 탑승자 HUD·젖힘 없음, TP-4 받음 응답은 기존 길.

Unity 확인 Uc: ① 3→4→3→2·반전 뒤 화살표 ② 3→4→3 왕복 ③ 두·세 탑승자 한 번씩만 ④ 토네이도 던짐 뒤 빠짐 ⑤ 사망 탑승자 빠짐 ⑥ 정지(막힘·장애물 탑승) 화면 그대로·다음 턴 진행 ⑦ 재생 중 입력 없음 ⑧ 받음 응답 뒤 턴 시작 효과 ⑨ 첫 플레이어 턴 건너뜀 ⑩ 끝 결과 탈출.

### PP-d 플랫폼 예보

| Task | 파일 | 내용 |
|---|---|---|
| d.1 | `C/Input/CombatInputPolicy.cs` `StageOf`·`CanQueryPlatformForecast` | 종류 15(행위자 없음, 안정 상태 식 공유) — 없으면 요청 때 예외 |
| d.2 | 새 `C/Input/Interaction/CombatPlatformForecastTracker.cs`·`C/Input/Contracts/ICombatPlatformForecastFeedback.cs`(+ `.meta`) | 포효 예고 꼴, `Source.Matches`로 낡은 답 버림, 요청 번호 `ClearPreview(number)`, `CombatPreviewSlotRule` |
| d.3 | `C/Display/Map/FieldPlatformPresenter.cs` | 경로 점선(궤적 선 부품)·끝 자리 외곽·끝 방향 화살표, 조건부면 옅게(Q-PP7 A) |
| d.4 | 연결 입력 묶음·입력 분배 Tick 끝 | 포효 예고와 같은 자리 |

Unity 확인 Ud: ① 3→4→3→2 예보 ② 행동 뒤 예보 바뀜 ③ 낡은·바뀐 요청이 안 그려짐 ④ 공격 호버·범위와 슬롯 겹침 없음.

### PP-e 장애물 타수

| Task | 파일 | 내용 |
|---|---|---|
| e.1 | 새 `C/Display/Unit/CombatObstacleHits.cs` | 규칙 원본: `IsObstacle`·`Current`(남은)·`Maximum`(필요)·`LostBy(event)` |
| e.2 | `GlobalSystem/UISystem/Screens/Stage/UnitHUD.cs`(현강님) `SetStructure` | 장애물이면 `SetHealth(남은, 필요)`(e.1을 부름) — 한 줄, 바·숫자·장애물 색은 지금 그대로 |
| e.3 | `C/Display/Unit/FieldUnitPresenter.cs` | 장애물이면 `view.Apply`에 체력 대신 타수(붙잡은 체력·체력 숫자 글자도 같은 값) |
| e.4 | `C/Display/Unit/CombatStructureHitFeedback.cs` | 52 입구 `ShowObstacleHit(e)`: 피격 큐·흔들림, 숫자 "-N"(0 피해 맞음도 1) |
| e.5 | `C/Playback/Handlers/CombatStructureEventHandler.cs` | 52 처리: 피격 조립 → 사실, `Final.IsDestroyed`면 파괴 큐(`obstacleDestroyedCues`)·소리. 옛 `CombatStructureEvent` 장애물 갈래는 닿지 않아 지움 |
| e.6 | `C/Playback/Support/CombatVolleyDamageNumbers.cs`·`CombatEventSounds.cs`·형식 표 순간 칸 | 연발 숫자·소리·장애물 순간을 52에서도 |

정한 것: TP-5 HUD는 체력 바 그대로(2판 Q-PP3), TP-6 공격 미리보기의 장애물 예상 값도 같은 식이면 e.1로(응답에 장애물 예상 타수가 없으면 표시 안 함 — 착수 때 확인).

Unity 확인 Ue: ① 화약통 3/3·보급 1/1 ② 피해 0 공격도 −1 ③ 연발이 −2 ④ 파괴 때 폭발 큐 ⑤ 본부 체력 바 그대로.

### PP-f 기둥 (메운 낭떠러지·기둥 미리보기 포함)

| Task | 파일 | 내용 |
|---|---|---|
| f.1 | `VDB/TerrainVisual/Item/TerrainVisual_FilledCliff.asset`(+ `.meta`)·표 등록, 임시 `Prefabs/Default/Environment/Terrain_FilledCliff.prefab` | Q-PP2 A 바닥 교체 + 임시 채운 바닥, a.5 갈래에서 `FilledCliff` 뺌, 설명 문구 |
| f.2 | 새 `C/Presentation/Pieces/CombatTopplePiece.cs` | 자세 대여로 방향 쪽 바닥 모서리를 축에 90° 회전, 끝 신호 `End` |
| f.3 | `DV/CombatPresentation/CombatPresentationSettingsData`·SO·기본 에셋 | `pillarFallSeconds`(0.45)·`pillarFallCurve` |
| f.4 | `C/Playback/Handlers/CombatPillarEventHandler.cs` | 53: 쓰러짐 조립 → 착지 큐 → 몸 숨김, 완료 = 착지. 52의 기둥 파괴는 숨기지 않음 |
| f.5 | `C/Display/Map/TerrainViewSet.cs`·`FieldTerrainPresenter.cs`·필드 창구 | 새 입구 `TryAdd(source)`, 54 순간 처리(새 벽 = 추가, 메움 = 바꿈) |
| f.6 | 기둥 외형·착지 순간 큐(EC 순간 칸 `PillarImpact`) | 이펙트·흔들림, 기둥 외형 에셋(임시 프리팹) |
| f.7 | `C/Display/Field/FieldHighlightLayers.cs`·`FieldView` 씬 색·새 `C/Display/Feedback/CombatPillarFallPreview.cs`·`CombatAttackFeedback` | 공격 응답 `PillarFalls` → 층 `PillarImpact`(채움)·`PillarDebris`(테두리), 출처 규칙은 넉백과 같은 판정 |

정한 것: TP-7 길이와 무관하게 90°, TP-8 깔림 사망은 지금 사망 조립, TP-9 연쇄는 Core 순서대로 차례.

Unity 확인 Uf: ① 8방향 ② 벽 너머까지 ③ 원래 칸 잔해 없음 ④ 바닥 → 벽, 낭떠러지 → 채운 바닥 ⑤ 깔림 사망(재구성 무시) ⑥ 화약통 연쇄·보급 보상 없음 ⑦ 플랫폼 탑승자 깔림(플랫폼 남음) ⑧ 메운 바닥이 플랫폼 경로면 다음 경계에서 반전 ⑨ 충격·잔해 칸 호버.

### PP-g 문서·공유·검토

- 폴더 배치 안내(새 파일, §2 규칙 "플랫폼 프레임 소속은 `CombatPlatformFrames` 한 곳", "장애물 타수 값은 `CombatObstacleHits` 한 곳").
- 공유(미전달): 현강님(`UnitHUD.SetStructure` 한 줄·장애물 숫자 "-N"), 호진님(`TerrainContentKind` 두 값·`PlatformVisual` 표·채운 바닥 외형), 민형님(Factory 연결 줄), 천명님 Core 전달 문서 새 절(요청 없음, 확인 둘 — 새 벽 원본이 `TerrainSourceIds`에 드는지, 플랫폼 `KnownTo` 양쪽 공개인지).
- 설계 구현 메모, 묶음 끝 검토(새 에이전트 하나, 7기준).

---

## 2. 계획에서 정한 것 (확인 대상)

TP-1~TP-9(위 각 Phase). 설계와 다른 것: Q-PP3이 A → B(2판 사용자 결정), 메운 낭떠러지 외형을 안전망에서 기둥 Phase로 옮김.

## 3. 커밋 묶음

1. PP-a(열거·대응·사건 줄).
2. PP-b(`PlatformVisual` 코드·`VDB/PlatformVisual/`·`ViewGroup.asset` 한 커밋 — 없으면 DB 생성 실패, 임시 프리팹 포함).
3. PP-c, PP-d.
4. PP-e(`UnitHUD.cs` 한 줄 포함).
5. PP-f(외형 에셋·표 등록 한 커밋, 설정 SO 코드·기본 에셋 한 커밋).
6. PP-g 문서.

---

## 4. 실행 기록

### 4.1 PP-a~PP-d + 맵 에디터 코드·에셋 완료 (2026-11-19, 사용자 "PP-d 까지 진행하고 맵 에디터에 넣는거 까지 진행해")

컴파일 미확인, 새 시험 없음, 시험 변경 없음(`Assets/Tests`는 10-27에 지워져 고칠 가짜 없음), Unity 확인 Ua~Ud·Ue(에디터) 대기. MSBuild 안 돌림(진행 규칙). 검토 에이전트는 묶음 끝(PP-g)로 미룸.

**PP-a 안전망**
- `TerrainContentKind` 끝에 `MovingPlatform = 8`·`FilledCliff = 9`(DB 공유 파일), `TerrainDefinitionData.Validate`가 두 값을 지형 정의로 만들지 못하게 막음(외형 전용 종류).
- `EnvironmentVisualKinds` 두 갈래, `CombatEnvironmentFacts.IsMovingPlatform`·`HasShownPlatform`, `TerrainViewSet.TryShow`·`TryReplace`가 플랫폼을 그리지 않음, `FieldTerrainPresenter.CanDisplay`가 외형 항목 없는 종류를 안 그림(메운 낭떠러지는 바닥 교체가 풀려 원래 타일이 보임), 환경 설명은 외형 없는 종류를 건너뜀.
- 형식 표 줄: 52 = 사실 칸(주체 장애물, 근원 `Origin`) + 사실 처리기 `ApplyStructure`, 53·54 = 사실 칸(결과 끝 갱신에 맡김), 55~58 = 새 처리기 칸 `Platform`. 기둥 처리기 칸은 PP-f에서(계획 a.7과 다른 점 — 쓰이지 않는 칸을 미리 두지 않음).
- a.9(Q-PP8) 정적 대조: 장애물 정의 표 에셋이 없어 지금 어느 스테이지에서도 장애물 타수가 켜지지 않음 → 화약통 연출은 지금은 끊기지 않음(표를 등록하는 순간 끊김, PP-e 대상).

**PP-b 플랫폼 표시**
- 새 View DB 표 `PlatformVisual`(설정 하나): `DV/Table/Platform/PlatformVisualDataTableSO.cs`·`Item/PlatformVisualDataSO.cs`(Data 포함), 조회 `PlatformVisualTable`, 키 `ViewTableKey.PlatformVisual`, `ViewDataBase`·`ViewDataBaseFactory`·`CombatDisplayTables.Platform` 연결 줄, 에셋 `DataBaseSO/ViewGroup/PlatformVisual/`(표 + `PlatformVisual_Default`)·`ViewGroup.asset` 한 줄. 스크립트·폴더·에셋 `.meta`는 GUID를 직접 정해 만듦(에셋이 스크립트 GUID를 참조하므로).
- 임시 아트 `Prefabs/Default/Environment/Platform/Platform_Cell.prefab`(얇은 상자 1.9×0.12×1.9, 한 칸 = 2 기준)·`PlatformSurface.mat`(낭떠러지 재질 복사, 갈색), 화살표는 `Prefabs/Combat/Arrow.prefab` 재사용.
- 새 `C/Display/Map/FieldPlatformPresenter.cs`(원본마다 루트 + 칸 N개 + 화살표, `Render`·`BeginFrame`·`TickFrame`·`Show`·예보) — `CombatFieldDisplay`가 결과 끝에 `ReadPlatforms()`로 그리고 기믹 정리·해제 목록에 들어감, Factory 둘(운영·특성 미리보기)이 만듦.
- 계획과 다른 점: b.4(표면 높이) 안 함 — 낭떠러지·바닥이 바탕 0이라 탑승자가 같은 높이, 플랫폼 칸은 바탕(타일 윗면)에 놓음. b.5 플랫폼 칸 호버 설명은 넣음(플랫폼이 덮는 모든 칸).

**PP-c 플랫폼 재생**
- 새 `C/Playback/Support/CombatPlatformFrames.cs`(결과 시작에 57 Translation마다 `SourceChange` 바로 뒤 탑승자 Moved를 소속으로), 새 `C/Presentation/Pieces/CombatPlatformFramePiece.cs`(플랫폼 몸 + 탑승자 자세 대여를 같은 시간·SmoothStep으로), 새 `C/Playback/Handlers/CombatPlatformEventHandler.cs`(Translation = 필드 행동 조립·끝에 탑승자 도착 사실·플랫폼 자리·그리기, Turnaround = 화살표 뒤집기 + 멈춤, 시작 못 하면 사실만).
- `CombatMovementPresentation`이 소속 이동은 걸음을 만들지 않고 사실만(`BeginStep`·`EndMovement`), 사건 Presenter가 결과 시작·취소·끝에 소속을 채우고 비움, 처리기 표 인자 `platform`.
- 계획과 다른 점: c.5 주체 막기 갈래(Q-PP5 A) 대신 플랫폼 사건을 묶음 밖 장벽으로 둠 — 같은 원본의 다음 프레임이 앞 프레임을 기다리는 뜻은 같고(더 엄격), 주체 막기 규칙을 고치지 않음. c.2 새 이동 종류는 만들지 않음(걸음 레인을 안 쓰고 조각이 직접 옮김).

**PP-d 플랫폼 예보**
- 입력 정책 `StageOf`에 종류 15(전투), `CanQueryPlatformForecast`, 새 `C/Input/Interaction/CombatPlatformForecastTracker.cs`(포효 예고 꼴, 판마다 한 번, 낡은 답은 읽기 창구가 숨김), 새 계약 `C/Input/Contracts/ICombatPlatformForecastFeedback.cs`(주인 = 플랫폼 표시, 입력 피드백 묶음 `PlatformForecast`), 입력 분배 Tick 끝에서 포효 예고 바로 뒤.
- 그리기: 새 강조 층 `PlatformForecast`(평소에도 그림, 포효 예고 바로 위)·색 `FieldColorsData.platformForecastColor`(기본 에셋 한 줄) — 움직이는 플랫폼의 끝 자리 칸 + 끝 방향 화살표.
- 계획과 다른 점: d.3 경로 점선은 그리지 않음(끝 자리·끝 방향만), 조건부 예보(Q-PP7 A 옅게)는 지금 같은 모양(화살표 투명도를 바꿀 창구가 없음).

**맵 에디터(SO 모드)**
- 작업본 형식 7 → 8, `platformSourceIds`(번호 예약만) → 편집 목록 `platforms`(`CombatStageSoPlatform`: Core `MovingPlatformSpec`으로 값 검사·처음 칸·경로 칸), SO 읽기·쓰기(`movingPlatforms`), 배치 검사의 플랫폼 받침 칸을 저장된 에셋 대신 작업본에서.
- 새 `Tool/Editor/CombatLayoutWindow.SoPlatforms.cs`: 도구 `플랫폼`(누른 칸에 길이 2 가로 플랫폼), 기믹 배치 항목·끌어 놓기 그림자, 기믹 패널 목록(길이·모양 축·경로 두 끝·시작 위치·처음 방향·지우기), 2D·3D 칸 색(경로 옅게·처음 칸 진하게)·처음 방향 화살표 글자, 검사(판 밖 경로·처음 칸 겹침). 값 규칙은 저장 검사(복제본 GetData)가 Core 계약으로 막음.
- 사용법 `Tool/SO모드 사용법.md` §5.14. 3D 미리보기에 플랫폼 몸은 그리지 않음.

**Unity 확인(사용자)**
- Ua: 플랫폼 있는 스테이지 진입이 멈추지 않음, "표시 계약 없음" 경고 0.
- Ub: 처음 자리·화살표 방향, 밑 낭떠러지 보임, 일반 탑승·하차, 표시 다시 붙이기 뒤 방향.
- Uc: 3→4→3→2·반전 뒤 화살표, 왕복, 두·세 탑승자가 한 번씩만 움직임, 토네이도 던짐·사망 뒤 빠짐, 정지(막힘) 그대로·다음 턴 진행, 재생 중 입력 없음, 끝 결과 탈출.
- Ud: 플레이어 턴에 끝 자리 칸·화살표, 행동 뒤 바뀜, 공격 호버·범위와 겹침 없음.
- Ue(에디터): 플랫폼 도구로 놓기·목록 편집·지우기, 저장 뒤 SO `environment.movingPlatforms` 값, 다시 열기, 잘못된 값 저장 막힘, 판 밖·겹침 검사.

**커밋(사용자)**: 새 `.cs` 열(+ `.meta` — 셋은 직접 만듦, 나머지는 Unity가 만듦), `PlatformVisual` 코드·에셋·`ViewGroup.asset`·`StageFieldView_Default.asset`·`FieldColorsData.cs`·임시 프리팹/재질은 한 커밋(없으면 DB 생성 실패), 에디터 파일 여섯과 사용법은 같은 커밋 권장. 죽음의 손 묶음(같은 처리기 파일)이 커밋 전이라 `CombatSceneEventPresenter.cs`에 두 작업이 섞임.

### 4.2 PP-e 장애물 타수·PP-f 기둥 코드·에셋 완료 (2026-11-19, 사용자 "기둥까지 전부 진행하고 마지막 검토 돌려")

컴파일 미확인, 새 시험 없음, 시험 변경 없음, Unity 확인 대기.

**설계 사실 바로잡음:** 설계 §1.3의 "장애물 피격 연출이 끊겨 있을 것"은 틀림 — Core는 타수 사건(52) 바로 뒤에 장애물 반응 사건(`CombatObstacleReactionEvent`, 맞음·파괴)을 지금처럼 내고, 화약통 피격 큐·소리·파괴 폭발은 그 사건으로 나옴. 끊긴 것은 HUD(1/1)뿐이었음.

**PP-e**
- 새 `C/Display/Unit/CombatObstacleHits.cs`(타수 규칙 한 곳: 장애물 판정·지금/최대·잃은 타수·미리보기 바꾸기).
- `UnitHUD.SetStructure`(현강님 줄) 장애물이면 `SetHealth(남은, 필요)`, `FieldUnitPresenter`가 체력 숫자에 타수를 넘기고 `FieldUnitView.SetCountsHits`로 장애물 표시를 알림 → 공격 미리보기 예상 값(Core는 생존 0/1)을 타수로 바꿈(파괴 예상 = 0, 아니면 한 타 줄인 값).
- 사건 52 형식 표 칸 = 구조물, 구조물 처리기가 잃은 타수 숫자 "-N"(`CombatStructureHitFeedback.ShowObstacleHits`)과 사실 반영. 피격 큐는 반응 사건 그대로.

**PP-f**
- 메운 낭떠러지 외형 항목은 만들지 않음(계획 f.1과 다른 점) — 외형이 없으면 구멍 외형이 빠지고 원래 바닥 타일이 보여 "메운 바닥"과 같음. 그 대신 높이 채우기·타일 표시도 외형 없는 종류를 건너뜀(PP-a에서 놓친 예외 자리 둘, `FieldTerrainPresenter.FillSurface`·`MarkShown`).
- 새 `C/Presentation/Pieces/CombatTopplePiece.cs`(쓰러지는 쪽 바닥 모서리를 축에 90°, 점점 빨라짐), 새 `C/Playback/Handlers/CombatPillarEventHandler.cs`(53 = 쓰러짐 → 땅에 닿으면 흔들림(포효 흔들림 값 임시) → 파괴 사실·그리기, 54 = 사건 시점 지형), 처리기 칸 `Pillar`, 구조물 처리기가 쓰러질 기둥의 파괴 사실을 쓰러짐 끝까지 미룸(`HoldsUntilFall`).
- 지형: `TerrainViewSet.TryAdd`(새 잔해 벽), `FieldTileReplacement.Unmark`(메운 칸 타일 다시 켜기), `FieldTerrainPresenter.ShowPillarTerrain`, 필드 창구 `ShowPillarTerrain`.
- 설정 `pillarFallSeconds`(0.45, 설정 SO·기본 에셋·`CombatEventPresentationValues.PillarFallSeconds`).
- 미리보기: 층 `PillarImpact`(충격 칸 채우기)·`PillarDebris`(잔해·메움 칸 테두리), 색 `pillarImpactColor`(기본 에셋 한 줄), 넉백 미리보기와 같은 때 그리고 지움(`CombatAttackFeedback`).
- 계획과 다른 점: 충격 이펙트·소리 큐 없음(흔들림만), 기둥 외형 에셋은 만들지 않음(지금 기둥 정의·외형 없음 — 내용 담당), 메운 칸 호버 설명 없음.

**Unity 확인 Uf(추가)**: 8방향 쓰러짐, 벽 너머까지, 깔림 사망이 땅에 닿은 뒤, 잔해 벽·메운 바닥이 그 순간 보임, 원래 칸 잔해 없음, 연쇄 기둥, 장애물 HUD 3/3·잃은 타수 숫자, 공격 호버 충격 칸.

### 4.3 기둥 흐름 바꿈 (2026-11-19, 사용자 "피가 0이 됐을 때 기둥 모델 SetActive(false), 이펙트 출력, 이펙트 출력 종료와 함께 잔해 생성")

§4.2의 쓰러짐(`CombatTopplePiece`·쓰러짐 끝까지 파괴 미루기·포효 흔들림 빌리기)을 걷고 다음으로 바꿈(컴파일 미확인):
- 타수 0(사건 52): 다른 장애물처럼 그 순간 파괴 사실을 반영 → 기둥 모델이 사라짐.
- 사건 53: 기둥 칸에 파괴 이펙트를 내고 이펙트가 끝날 때 사건 완료(새 `C/Presentation/Pieces/CombatEffectWaitPiece.cs`, 스스로 안 멈추면 최대 기다림에서 끝).
- 사건 54: 그 뒤 잔해 벽·메운 바닥을 사건 시점에 보임(깔림 사망·자식 파괴도 53 뒤).
- 설정: `pillarFallSeconds` → `pillarBreakEffect`(기본 Boom 임시)·`pillarBreakMaxSeconds`(2초), 기본 에셋 두 줄.

### 4.4 묶음 끝 검토 (2026-11-19, 새 에이전트 하나, 읽기 전용)

컴파일 오류 후보 0(생성자·멤버·GUID·강조 층 표·에디터 도구 이름표 대조). 7기준 약 8.3 → 높음 고친 뒤 약 8.6(추정).

반영(컴파일 미확인):
- **높음 1** 공격으로 부순 기둥에서 F1 — 사건 53은 공격 맞는 순간 뒤 남은 클립 구간에도 시작하는데 행동 범위 조립은 공격 실행이 있으면 예외. → 기둥의 유닛 범위 조립으로(`ForUnit`, 빌리는 채널 없음), 같은 기둥 실행이 남았으면 이펙트만 내고 기다리지 않음.
- **중간 1** 최대 기다림·취소 때 이펙트가 안 거둬짐 → 손잡이 `Recall()`.
- 낮음 1 `pillarBreakMaxSeconds` 검사를 양수(`ValidateStepSeconds`)로, 낮음 4 플랫폼 모양 사본 걷고 Core `Spec.FootprintAt`, 낮음 5 칸 위치 보정에 필드 회전, 낮음 6 메울 때 붕괴 떨림 안 씀.

그대로: 낮음 2(값 묶음 선택 인자 기본값 — 운영은 늘 설정 값), 낮음 3(`UnitHUD` 타수 판정 — GlobalSystem이라 View 규칙을 못 부름, 현강님 공유), 낮음 7(미리보기 여러 타), 낮음 8(탑승자 자세 못 빌리면 순간 이동, 경고 없음), 낮음 9(새 `.meta` 커밋에 포함).

### 4.5 재생 보고 고침 (2026-11-19, 컴파일 미확인)

- 채우기 정렬 예외("가장 깊은 채우기 정렬 순서가 칸 테두리에 닿았습니다") → `FieldSortingOrders.OutlineBase` 16 → 24(새 층 셋으로 채우기 깊이가 늘어서).
- 플랫폼이 칸마다 멈춰 보임 → 프레임 조각 곡선을 SmoothStep에서 일정 속도로(`CombatPlatformFramePiece`).
- 화살표 겹침 → 예보 화살표를 따로 두지 않고, 예보 동안 플랫폼의 화살표 하나를 끝 자리 앞·끝 방향으로 옮김, 예보를 지우면 되돌림(예보가 사라졌다는 보고 뒤 고친 판).

### 4.6 기둥 잔해 전용 프리팹 (2026-11-19, 사용자 "잔해 전용 프리팹 추가" → "Yes, add it", 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

Core는 잔해를 보통 벽(`StaticTerrainKind.Wall`)으로 만들어 사실만으로는 일반 벽과 구별되지 않는다. 그래서 View가 사건 54에서 새로 생긴 벽의 원본 ID를 그 전투 동안 기억한다.
- 설정 표 칸 `pillarDebrisPrefab`(비우면 지금처럼 일반 벽 외형 `TerrainVisual_Wall`), 기본 에셋 한 줄(`{fileID: 0}`) — 코드와 한 커밋.
- 새 `C/Display/Map/FieldPillarDebris.cs`(+ `.meta`): 기억·놓기(칸 바탕, 필드 회전, 지형 칸 배율)·결과 끝 맞춤·정리.
- `TerrainViewSet` 끝 선택 인자 `hidden`(잔해 원본은 일반 외형으로 안 그림), `FieldTerrainPresenter` 끝 선택 인자 `pillarDebrisPrefab`, Factory 두 줄(`CombatSceneDisplayFactory`·`CombatTraitPreviewFactory`, 민형님 공유 대상).
- 한계: 칸 높이(표면)는 벽 외형 값 그대로, 이웃 모양 고르기는 잔해에 안 걸림, 같은 전투 위 다시 세우기(에디터 실시간 반영)에서는 기억이 비어 잔해가 일반 벽으로 돌아감.
- **Unity 확인 Ug**: 프리팹 넣으면 기둥 파괴 뒤 잔해가 그 프리팹, 비우면 일반 벽, 잔해 위 호버·이동 막힘은 그대로, 전투 다시 들어가면 잔해 없음.

### 4.7 기둥 설명 토큰 등록 (2026-11-19, 사용자 재생 보고, 컴파일 미확인)

`UnitVisual_Pillar`를 넣자 Combat 진입 때 `InvalidOperationException: [CombatEnvironmentTokenBindings] 장애물 설명 등록이 없습니다: Pillar` — 환경 설명 조립이 외형이 있는 장애물 종류마다 토큰 표를 묻는데 `Pillar` 갈래가 없었다(PP-f에서 빠뜨림). `CombatEnvironmentTokenBindings.Obstacle`에 `Pillar` 줄(토큰 `쓰러짐길이` = Core `FallLength`, 지금 문구는 토큰 없이 고정)을 더함. 기둥 묶음과 함께 커밋.

### 4.8 기둥 깔림 연출 (2026-11-19, 사용자 "기둥이 적에게 데미지 입힐 때 연출" → 고른 것 "이펙트·흔들림", 값 자리 "설정 표", 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

Core 깔림은 즉사(남은 체력 전부, 방어·아이템·재구성 없음, 사망 사건 피해 원인 `PillarCrush`)라 연출 자리는 사망 조립이다.
- 설정 표 칸 `pillarCrushCues`(전투 연출 큐 묶음, 기본 비어 있음 = 지금 화면 그대로), 규칙은 사망 칸과 같음(`CombatCueEvent.Death` — 시점 Start·End, 자리 SubjectBody), 기본 에셋 세 줄 — 코드와 한 커밋.
- 값 묶음 `CombatEventPresentationValues.PillarCrushCues`(끝 선택 인자) → 캐릭터 처리기 생성 인자 → `TryBeginDeath`가 `DamageCause == PillarCrush`일 때 `ComposeDeath` 끝 선택 인자 `extraCues`로 넘김. 조립은 사망 칸 큐와 같은 기준 시점 표·자리로 이펙트·흔들림만 더함(사망 소리는 한 번).
- 아군·적 모두 같음. 사망 반응 설정이 없는 유닛, 같은 결과에서 추락·자폭으로 죽는 유닛에는 나지 않음.
- **Unity 확인 Uh**: 설정 표 깔림 큐에 이펙트(SubjectBody·Start)·흔들림을 넣고 기둥으로 적을 깔면 사망 반응과 함께 이펙트·흔들림, 공격으로 직접 죽인 유닛에는 안 남, 비우면 전과 같음.
- 이어서(같은 날 사용자 "각 항목마다 위치에 있는게 맞는듯 옮겨줘", Uh 확인됨): 설정 SO의 큐 칸 셋을 "전투 연출 큐" 묶음에서 각 연출 묶음 끝으로 옮기고 빈 머리말을 지움 — `fallCues` → 낭떠러지 추락, `pillarCrushCues` → 기둥 파괴, `weakGroundCollapseCues` → 약한 지반 붕괴. 필드 이름·값 그대로(직렬화는 이름으로 맞춰 값 유지), 기본 에셋 줄 순서도 같게 맞춤(사용자가 넣은 깔림 흔들림 값 유지).

## 2026-11-26 기둥 Animator 빌드 대응

> **정정(2026-11-26 용근 세션, 코드 대조):** 이 절의 Manual PlayableGraph 구현(`75220087f`)은 병합 `136f7c4e7`의 충돌 해결에서 빠졌다. 지금 `CombatPillarCollapsePlayer.cs`는 현강님 `5deffca77` 판(`SampleAnimation` + Animator를 켜고 컨트롤러를 비움)과 같다. 남은 것은 프리팹 Animator와 이 절이다. 아래 "SampleAnimation 호출 없음"과 사용자 빌드 확인은 빠진 판 기준이며, 지금 조합을 빌드에서 확인한 기록은 없다. 정리 방향은 [클립 재생 하나로 설계](../specs/2026-11-26-combat-view-clip-sampling-design.md). 그 설계(Q-CM1 A)로 Animator 준비와 샘플이 공용 `Presentation/Pieces/CombatClipSampling`으로 옮겨졌다(같은 날 CM-a, 컴파일·빌드 미확인). 기둥은 `ClipRootOf`가 고른 객체로 `PrepareModel`을 부르고, 프리팹 Animator는 그대로 쓴다.

- 사용자 요청: 실제 프로젝트 기둥에 Animator 재생을 적용하고 검토한다.
- 범위: `CombatPillarCollapsePlayer.cs`, 운영 외형 `StonePillar_Collapse.prefab`. Core·DB 값·사건 순서는 변경하지 않는다.
- 구현: 프리팹 FBX 루트에 Animator를 연결했다. 기존 설정 클립을 Controller 없이 Manual PlayableGraph로 평가하고 기존 길이·착지 보정을 적용한다. 보정 전 자세를 저장·복원하여 보정 누적을 막는다. 정상 완료·초기화 실패·OnDestroy에서 그래프를 해제한다.
- 구조 검토: SSOT는 기존 클립·교체 시각·착지 자리 입력을 유지한다. 재생·그래프 수명은 기둥 전용 부품이 소유하고 외부 호출 계약은 동일하다. SOLID 검토 결과 새 서비스·인터페이스 분리 없이 기존 책임 범위로 제한했다. Framework 등록·조립 계약은 변경하지 않는다. 사본과 취소 알림은 기존 소유자가 관리하며 기둥 외 기능 수정은 없다.
- 정적 확인: 외형 DB → 프리팹 → VFX FBX 및 설정 클립 GUID 일치. FBX 바이너리 존재(LFS 포인터 아님). 프리팹 로컬 fileID 중복 없음, Animator 추가 연결 확인. 재생 코드에 UnityEditor 의존·SampleAnimation 호출 없음. 변경 파일 git diff --check 통과.
- **컴파일 미확인. 실제 Player 빌드·재생 미확인.** 프로젝트 지침에 따라 Test 코드를 추가하거나 MSBuild/Unity 컴파일·재생을 실행하지 않았다. 빌드 정상 동작을 확정한 기록은 아니다.
- 사용자 Unity 확인: 프리팹 루트 Animator 존재(Controller None은 정상), 컴파일 오류 없음, Player 빌드 성공, 직선·대각선 낙하 시 길이 및 착지 칸 유지, 1초 충돌·1.2초 잔해 교체, 붕괴 도중 포기/씬 종료 후 오류·잔존 모델 없음.
