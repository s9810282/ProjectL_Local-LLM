# 전투 기둥·이동 플랫폼·장애물 타수 View 설계 초안 — 2026-11-18

상태: **결정 완료(2026-11-18 사용자 "Q-PP3: UI 작업까지 우리가 해야함. 일단 이대로 계획 세워봐" — Q-PP3 A이고 `UnitHUD`·`HUD.prefab` 칸 UI도 이 작업에서, 나머지 권장 A).** Task 계획 [pillar-platform-view-plan](../plans/2026-11-18-combat-pillar-platform-view-plan.md). 코드·에셋 변경 없음.

**2판 결정(2026-11-18 사용자 "UI 일단 칸으로 나누지 말고 현재 타수 / 최대 타수를 HP처럼 보여줘도 되는 거 아냐? 작업 순서는 기둥을 뒤로 미루고 플랫폼 작업부터"):** Q-PP3 = B — 장애물 HUD는 지금 체력 바·숫자에 남은/필요 타수를 넣음(칸 UI·HUD 프리팹 변경 없음, `UnitHUD.SetStructure` 한 줄). 순서는 안전망 → 플랫폼(표시·재생·예보) → 타수 → 기둥. 아래 PP2 "타수 칸" 문장은 이 결정이 대신한다.

**구현 메모(2026-11-19, PP-a~PP-d + 맵 에디터, 기록 계획 §4.1):** PP4 표면 높이는 하지 않음(바탕 0이라 필요 없음). PP5 같은 원본 프레임 차례는 주체 막기 갈래(Q-PP5 A) 대신 묶음 밖 장벽으로 충족. PP6 예보는 끝 자리 칸·끝 방향 화살표만이고 조건부 예보도 같은 모양. PP1 메운 낭떠러지 외형은 PP-f까지 "외형 없음 = 원래 바닥 타일".

원본 요청: 천명님 Core → View 인계 `2026-11-16-pillar-platform-core-view-handoff.md`(사용자가 받아 전달, 저장소 밖 Downloads 판). Core 기준은 `0d92812d0`·`8d66c7788`이며 둘 다 이 브랜치(`feature/Yonggeun/Refector-Stage`)에 이미 있다.

이 설계는 인계 문서의 "View-owned follow-up" 표와 수동 확인 목록을 우리 구조(사건 형식 표·처리기 칸·조각 조립·표시 창구) 위에 어떻게 얹을지 정한다. Core가 정한 규칙(타수, 쓰러지는 방향, 플랫폼 순서·경로·RNG, 탑승자)은 View가 다시 계산하지 않는다.

---

## 1. 확인 사실 (2026-11-18 코드 대조)

### 1.1 View에 지금 없는 것

전투 View(`ViewSystem/Combat/`)에서 아래 이름을 쓰는 곳은 0이다.

- 사건 52~58: `CombatObstacleDurabilityEvent`·`CombatPillarFallEvent`·`CombatPillarTerrainEvent`·`CombatPlatformBoundaryEvent`·`CombatPlatformMotionEvent`·`CombatPlatformStepEvent`·`CombatEnvironmentRandomEvent`
- 사실: `MovingPlatformFact`, `StaticTerrainKind.FilledCliff`, `StructureCombatFacts.ObstacleDurability`
- 미리보기: `PlatformForecast`(종류 15), `AttackPreview.PillarFalls`

### 1.2 내용을 켜면 바로 멈추는 곳 (결함 후보)

| # | 경우 | 어디서 | 왜 |
|---|---|---|---|
| F-1 | 플랫폼이 있는 스테이지에 들어감 | `EnvironmentVisualKinds.TerrainKind` ← `TerrainViewSet.TryShow`·`CombatEnvironmentText:64` | Core는 플랫폼을 `TerrainSourceIds`에 넣는다(`CellEnvironmentQuery.cs:113`). View의 종류 대응에 `MovingPlatformFact` 갈래가 없어 예외 → F1 |
| F-2 | 기둥이 낭떠러지를 메움 | 같은 함수 | `FilledCliff` 갈래가 없어 결과 끝 표시 갱신에서 예외 → F1 |

지금 데이터에서는 닿지 않는다: 모든 스테이지 `movingPlatforms: []`, 장애물 정의 표 에셋이 InGame 그룹에 없다(`Obstacle_PowderBarrel`·`Obstacle_Supplies` 항목만 있고 `requiredHits` 값이 없음 — 등록 전에 값이 필요, 내용 담당 몫).

### 1.3 지금 조용히 빠지는 것

- 형식 표에 없는 사건은 경고 한 번 뒤 건너뛴다(`OrderedCombatPresentation:99`). 최종 위치는 결과 끝 표시 갱신이 맞춘다 → 기둥·플랫폼은 순간 이동처럼 보인다.
- **장애물 피격이 이제 `CombatStructureEvent`가 아니다.** Core `ObstacleReactionCalculator.DamageStructure`는 장애물이면 예외를 내고, 장애물은 `ChangeDurability` → `CombatObstacleDurabilityEvent`만 낸다. 그래서 지금 화약통 피격 반응·피해 숫자·파괴 큐(`obstacleDestroyedCues`)·장애물 소리처럼 `CombatStructureEvent`를 보던 연출은 장애물에서는 나오지 않을 것이다(장애물 정의가 켜진 전투에서, 확인 대상 P1).
- 장애물의 `Health`는 이제 생존만(1/1·0/1, `StructureCombatFacts.cs:18`). HUD 체력 바·`Apply(…, CurrentHealth, MaxHealth)`는 1/1로 보인다.

### 1.4 Core 사건 순서 (플랫폼 한 칸 이동)

`PlatformMotionCalculator.Move`·`MovementProjection.ApplyPlatformFrame` 기준, 한 플랫폼의 사건 목록은 이렇다.

```text
55 PlatformPrelude (경계 전체 앞에 하나)
  56 PlatformMotionResolved (그 플랫폼 앞)
    [탑승자 위치 수식 정리·특성 상태 사건]   ← 칸마다
    57 PlatformStepped (Translation)          ← 프레임 머리
    CombatMovementSourceEvent (플랫폼 Expected → Final)  = Step.SourceChange
    CombatCharacterEvent Moved (Forced) × 탑승자          = 같은 프레임의 증거
    [진입 효과: 토네이도 던짐·지형 진입·사망 …]   ← 그 칸 결과, 마지막 것이 Step.CompletionEvent
    57 PlatformStepped (Turnaround)           ← 끝점이면 바로, 제자리
    CombatMovementSourceEvent (방향만 바뀜)
  56 … 다음 플랫폼
```

- 탑승자 이동은 **보통 강제 이동 사건(Moved·Forced)** 으로 함께 온다. 지금 View는 이것을 밀림 걸음으로 따로 재생할 것이다 → 플랫폼과 탑승자가 따로 움직이는 이중 재생이 된다(인계 "do not animate each representation").
- 56의 `Steps`, 57, SourceChange, Moved는 같은 실행의 네 표현이다.

### 1.5 비슷한 선례

| 필요 | 선례 |
|---|---|
| 환경 원본마다 인스턴스 + 방향 화살표 | `FieldTornadoPresenter`(토네이도 View TN3), 화살표 `FieldArrowhead` |
| 사건 묶음 해석을 결과 시작에 한 번 | `CombatKnockbackLeadIns`·`CombatSweepHits`·`CombatThornBombAttachMoments` |
| 배경 미리보기 조회(플레이어 입력 동안) | `CombatRoarForecastTracker`·`ICombatRoarForecastFeedback` |
| 사건 순간 지형 바꿈 | `FieldTerrainPresenter.ShowChanged`·`TerrainViewSet.TryReplace` |
| 몸 기울여 쓰러뜨리기 | 없음(새 조각) — 가라앉기 `CombatSinkPiece`·젖힘 `CombatHitLean` 꼴 |

---

## 2. 설계

### PP1 안전망: 종류 대응과 지형 표시가 플랫폼을 건너뜀

- `TerrainContentKind`에 `MovingPlatform`·`FilledCliff`를 끝에 더한다(Q-PP1). `EnvironmentVisualKinds.TerrainKind`에 두 갈래.
- **플랫폼은 `TerrainViewSet`이 그리지 않는다.** 움직이는 몸은 PP4 표시가 맡는다(토네이도와 같은 꼴). `TryShow`가 `MovingPlatform` 종류면 false — 판정은 `CombatEnvironmentFacts`에 한 곳(`IsMovingPlatform`)으로.
- 플랫폼 밑 원래 낭떠러지는 다른 원본 ID라 지금처럼 보인다(인계 "Raw cliff remains underneath").
- `FilledCliff`는 지형 외형 표 항목 하나(`TerrainVisual_FilledCliff`, 바닥 교체 방식 + 채운 바닥 프리팹, Q-PP2). 원본 ID는 원래 낭떠러지 것을 이어 쓰므로 `TryReplace`가 같은 자리 외형을 바꾼다.
- 환경 설명(`CombatEnvironmentText`)은 두 종류의 문구를 외형 표에서 읽는다(플랫폼 설명 = "매 경계마다 길이만큼 움직임" 초안, 기획 확인).

이것만 넣어도 F-1·F-2는 풀린다(재생은 아직 순간 이동).

### PP2 장애물 타수

- 사건 52 형식 표 줄: 처리기 칸 `Structure`, 주체 = 장애물, 근원 = `Origin`(피해 근원과 같은 열쇠라 동시 묶음에 그대로 들어감).
- 처리기는 52를 지금 구조물 피격과 같은 길로: 피격 큐(`hitCues`)·흔들림·소리, `Final.IsDestroyed`면 파괴 큐(`obstacleDestroyedCues` — 화약통 폭발 자리)도 여기로 옮긴다. 옛 `CombatStructureEvent` 갈래는 장애물이 아닌 구조물만.
- 피해 숫자: 장애물은 체력 숫자를 내지 않는다. `CombatVolleyDamageNumbers`·`CombatStructureHitFeedback`은 장애물이면 숫자 대신 "남은 타수" 표시(Q-PP3).
- HUD: 장애물은 체력 바 대신 타수(`RemainingHits`/`RequiredHits`). 규칙 원본은 View 한 곳 `CombatObstacleHits`(남은·필요·파괴 판정) — `FieldUnitPresenter`·HUD·숫자가 부른다. `UnitHUD`(현강님) 표시 모양은 Q-PP3.
- 피해 0 맞음도 한 타 줄어든다 → 52가 오면 늘 피격 반응을 낸다(체력 변화로 거르지 않음).

### PP3 기둥 쓰러짐

- 순서(Core): 52(기둥 파괴) → 53 `PillarFell` → 그 안의 사망·자식 장애물 파괴(52·53 연쇄) → 54 `PillarTerrainChanged` 여럿.
- 52의 기둥 파괴는 몸을 숨기지 않는다. 숨김은 53이 맡는다(쓰러진 뒤).
- 53 처리기 = 쓰러짐 조립: 몸 기울기 조각(새 `CombatTopplePiece` — 바닥 모서리를 축으로 `Direction` 쪽 90° 회전, ease-in, 길이는 `FallLength`로 몸 높이를 맞춤 없음, 그대로 회전) → 착지 순간 신호에서 충격 큐(이펙트·흔들림·소리, 자리 = `ImpactCells` 가운데들) → 몸 숨김. 사건 완료 = 착지(뒤의 깔림 사망·연쇄가 착지 뒤에 시작). 근원 칸이 사라졌어도 사건의 `Direction`만 쓴다(인계).
- 깔림 사망은 보통 사망 사건(`Died`)으로 오므로 지금 사망 조립 그대로. 재구성·보급 보상 표시는 결과에 없는 것은 내지 않는다(지금 구조로 충족).
- 54는 사건 순간 지형 바꿈(`ShowChanged` 길): 보통 바닥 → 새 벽(새 원본 ID — `TerrainViewSet`에 없는 ID라 지금 `TryReplace`가 false → **새 원본 넣기 입구 `TryAdd`** 가 필요), 낭떠러지 → `FilledCliff`(PP1). 원래 기둥 칸에는 잔해가 없다(Core가 사건을 안 냄).
- 값: 설정 표 "기둥 쓰러짐 연출" 칸 둘(쓰러지는 시간·곡선) + 기둥 장애물 외형의 충격 큐 목록(사건 큐 확장 EC 꼴, 순간 칸 `PillarImpact`).

### PP4 플랫폼 표시

- 새 `Display/Map/FieldPlatformPresenter`: 원본 ID마다 인스턴스 하나, `ReadPlatforms()`로 결과 끝·설치 때 맞춤. 자리 = `OccupiedCells` 가운데, 회전 = `Spec`의 모양 축, 방향 화살표 = `Spec.TravelAxis` × `TravelSign`(재생 밖에서는 늘 지금 방향, 표시 다시 붙이기 뒤에도 같은 규칙으로 다시 그림).
- 외형 값: 새 View 외형(Q-PP4) — 길이 1~3 프리팹 또는 칸 프리팹 하나 × 길이, 화살표 프리팹, 표면 높이(탑승자가 그 위에 서는 높이 → 높이 표 `FieldSurfaceHeights`에 플랫폼 칸을 지형 층으로 올림).
- 플랫폼 칸의 격자 테두리·호버는 지금 규칙(지형 높이만) 그대로.

### PP5 플랫폼 재생

- 결과 시작에 한 번 훑는 새 `Playback/Support/CombatPlatformFrames`(선례 `CombatSweepHits` 꼴): 57 Translation마다 그 `SourceChange`와 바로 뒤 탑승자 Moved(Forced) 사건들을 그 프레임 소속으로 기억.
- 형식 표 줄:
  - 55·56·58: 처리기 칸 `Platform`, 할 일 없음(바로 완료, 경고 없음). 58은 RNG 증거라 화면 없음.
  - 57: 처리기 칸 `Platform`. Translation = 프레임 조립(플랫폼 몸 미끄러짐 + 탑승자 몸 같은 시간 같은 곡선, 이동 종류 새 값 `Platform` — 걸음 모양 표 한 줄, 뛰기·젖힘 없음). Turnaround = 화살표 반전 + 짧은 멈춤. 완료 = 프레임 끝.
  - 프레임 소속 SourceChange·Moved: 사실만 반영(재생 없음, 걸음 레인을 열지 않음) — `CombatMovementPresentation.BeginStep` 앞에서 `CombatPlatformFrames.IsClaimed` 한 줄.
- 진입 효과(토네이도 던짐·사망·지형 진입)는 프레임 뒤 사건으로 지금 처리기가 그 순서대로 재생 → 던져진 탑승자는 다음 57의 `Passengers`에 없으니 저절로 빠진다(`TransportEnded`도 같은 뜻, View가 따로 기억하지 않음).
- 정지(`NontransportableOccupant`·`Blocked`)는 걸음 사건이 없어 화면 변화 없음. 경계 결과도 지금처럼 결과 하나 → 받음 응답은 기존 재생 끝에서 나감(`AcknowledgePresented`, 새 Gate 없음).
- 같은 플랫폼의 다음 57은 앞 프레임 완료를 기다린다(주체 = 플랫폼 원본 ID — 엔티티 ID가 아니라 원본이라 주체 막기 규칙에 "환경 원본 주체" 갈래가 필요, Q-PP5).
- 표시 위치와 Buffer 최종 위치가 다를 수 있음: 재생 중 플랫폼·탑승자 위치는 사건의 Expected/Final만 쓰고, 결과 끝 표시 갱신이 최신 사실로 맞춘다(인계 그대로, 지금 규칙과 같음).

### PP6 미리보기

- 공격 미리보기 `PillarFalls`: 공격 호버 응답에 있으면 새 강조 층 `PillarImpact`(충격 칸 채움)·잔해/메움 칸 표지(지형 바뀜 칸은 테두리 굵게 또는 아이콘), 깔릴 유닛은 지금 예상 체력 0 표시를 같은 응답의 결과로(Core가 이미 계산). 출처 규칙은 넉백 미리보기와 같은 `CombatKnockbackPreview` 갈래 꼴(조준 > 전경 입력 중이면 없음).
- 플랫폼 예보(종류 15): 배경 조회 새 `Input/Interaction/CombatPlatformForecastTracker`(포효 예고 꼴, Q-PP6) — 플레이어 입력 동안 판(battle·`QueryRevision`·턴·경계)이 바뀔 때 한 번 묻고, `Source.Matches`로 낡은 답을 버림, 요청 번호마다 `ClearPreview(number)`. 그리기 = 플랫폼마다 경로 점선(궤적 선 부품 재사용) + 끝 자리 고스트 외곽 + 끝 방향 화살표. 조건부(`KnownInformationConditional`)는 색을 옅게만 하고 문구는 없음(스킬 예보 결정과 같은 꼴, Q-PP7).
- 미리보기 슬롯은 하나라 공격 호버·범위·복귀 견적과 함께 `CombatPreviewSlotRule`을 지난다.

### PP7 입력

- 플랫폼 재생 중 입력은 지금처럼 닫혀 있다(P < S). 턴 시작 효과·AI는 다음 결과라 View가 할 일 없음.
- 일반 탑승·하차는 보통 이동이라 할 일 없음. 장애물 넉백이 플랫폼 앞에서 멈추는 것도 Core 결과 그대로라 할 일 없음.

---

## 3. 정할 것

| # | 질문 | 권장 |
|---|---|---|
| Q-PP1 | 새 종류 자리 | **A** `TerrainContentKind`(InGame DB 열거, DB 공유)에 끝 값 둘 — 인계가 `EnvironmentVisualKinds`에 넣으라고 함 / B View 전용 열거 |
| Q-PP2 | 메워진 낭떠러지 외형 | **A** 바닥 교체 방식 + 임시 프리팹(일반 타일 복제, 색만 다름) / B 낭떠러지와 같은 검은 판 위에 덮개 |
| Q-PP3 | 장애물 타수 HUD·숫자 | **A** HUD 체력 바 자리에 칸(pip) N개, 피격 숫자 대신 "-1", 칸 그리기는 현강님 `UnitHUD`에 새 입구 하나(우리가 넣고 공유) / B 숫자 "2/3"만 |
| Q-PP4 | 플랫폼 외형 자리 | **A** 새 View 표 `PlatformVisual`(설정 하나: 칸 프리팹·화살표 프리팹·표면 높이·한 칸 시간, 레일 설정 꼴) / B 지형 외형 표 `MovingPlatform` 항목에 칸 더하기 |
| Q-PP5 | 플랫폼 프레임 주체 | **A** 주체 막기에 "환경 원본" 갈래(원본 ID) + 탑승자 엔티티도 주체로 함께 / B 플랫폼 사건은 순차 장벽(묶음 밖, 앞 사건 모두 기다림) |
| Q-PP6 | 플랫폼 예보 보이는 때 | **A** 플레이어 입력 동안 늘(포효 예고처럼) / B 플랫폼 칸 호버 때만 |
| Q-PP7 | 조건부 예보 표시 | **A** 옅은 색만 / B 안내 문구 한 줄 |
| Q-PP8 | 장애물 타수 연출이 지금 화약통에도 걸리는지 확인 | **A** PP-a에서 정적 대조(어느 스테이지가 장애물 정의를 켜는지) 후 보고 / B Unity 재생으로만 확인 |

설계에서 정한 것(확인 대상): P1 장애물 피격 연출은 지금 끊겨 있을 것(§1.3), P2 쓰러짐 길이와 무관하게 몸은 90° 회전만, P3 착지 = 사건 완료, P4 Turnaround는 0.15초 멈춤, P5 표면 높이로 탑승자가 플랫폼 위에 섬.

---

## 4. Phase(안)

| Phase | 내용 | 화면 |
|---|---|---|
| PP-a 안전망 | PP1 + 사건 52~58 형식 표 줄(빈 처리기, 경고 없음) + 52 사실 반영 | 멈추지 않음, 순간 이동 |
| PP-b 장애물 타수 | PP2 | 타수 HUD·피격·파괴 큐 |
| PP-c 기둥 | PP3(쓰러짐 조각·충격 큐·`TryAdd`·54) | 쓰러짐·잔해·메움 |
| PP-d 플랫폼 표시 | PP4 | 자리·화살표 |
| PP-e 플랫폼 재생 | PP5 | 함께 움직임·반전 |
| PP-f 미리보기 | PP6 | 충격 칸·예보 경로 |
| PP-g 문서·공유·검토 | 폴더 안내, 공유(현강님 HUD·호진님 표·민형님 Factory·천명님 Core 전달 문서), 묶음 끝 검토 | — |

확인용 내용이 필요하다: 플랫폼 하나·기둥 하나·장애물 정의 표 등록이 있는 시험 스테이지(사용자 또는 내용 담당, 운영 스테이지는 건드리지 않음). PP-a는 내용 없이도 착수 가능.

---

## 5. 영향

- 다른 작업자 줄: `TerrainContentKind`(DB 공유), `UnitHUD`(현강님, Q-PP3 A일 때), Factory 생성 줄(새 표시·처리기 인자, 민형님), View DB 그룹 한 줄(Q-PP4 A).
- Core 변경·요청: 없음(인계 계약 그대로). 확인 질문만 — 54 새 벽 원본이 `TerrainSourceIds`에 들어가는지, 플랫폼 `KnownTo`가 늘 양쪽 공개인지.
- 시험: 새 시험 없음(View 규칙). 기존 시험은 형식 표 줄 수를 세는 우리 시험만 기대값이 바뀔 수 있음.

## 6. 7기준 예상

SSOT(타수 규칙 `CombatObstacleHits` 하나, 프레임 소속 `CombatPlatformFrames` 하나, 플랫폼 판정 `CombatEnvironmentFacts` 하나)·SOLID(사건마다 처리기 칸, 표시는 원본 종류마다)·FW(새 Job·Gate 없음, 받음 응답 기존 길)·독립성(각 Phase 단독으로 동작)·캡슐화·C#/Unity·If/Tick(플랫폼 표시는 결과 끝·사건 순간에만, 매 프레임 일 없음) — 약 8.7(추정).

## 부록. 기둥 붕괴 클립 (2026-11-21 사용자, 컴파일 미확인)

사용자 "Obstacle 기둥 연출, 기존 이펙트로 만들어둔 것에서 구성 변경. `Resources/VFX/StonePillar_Collapse` 사용, 기본 모델 Prefab화해 사용 및 기둥 파괴 시 애니메이션 실행, 애니메이션이 forward 방향이라 실행 직전 방향 회전".

- 모델: 새 `Prefabs/Environment/Gameplay/StonePillar.prefab`(빈 루트 + FBX 자식, 레이어 20, FBX 내장 재질·배율 1 — 크기·재질은 에디터에서 조정). `UnitVisual_Pillar` 프리팹을 임시 `Cube_Supplies`에서 이것으로 바꿈.
- FBX: 메시 하나 + 블렌드셰이프 43개, 테이크 `Scene` 약 2초(블렌드셰이프 곡선만, Transform 곡선 없음). 클립 경로는 FBX 루트(SkinnedMeshRenderer) 기준.
- 흐름: 사건 52 반영 직전에 기둥 표시와 같은 자리·회전·배율의 사본을 세움(`CombatPillarCollapseModels.HoldIfFalling`, 낙하가 따르는 파괴만 — Core 53 생성 조건과 같음) → 52 반영으로 표시는 사라짐 → 사건 53에서 사본을 Core 낙하 방향(`Direction`, 8방향)으로 쓰러지게 돌린 뒤 클립 재생 → 땅에 닿는 시각(`pillarCollapseImpactSeconds`, 기본 1초)에 사건 53이 끝나 깔림 사망·잔해(54)가 그 순간 시작 → 클립의 남은 부분은 사본이 스스로 끝까지 재생하고 사라짐. 52~53 사이에 다른 반응이 끼어도 기둥이 비지 않는다(옛 방식은 52에서 바로 사라짐).
- 값: 설정 표 새 칸 `pillarCollapseClip`(기본 에셋 = FBX `Scene`), `pillarBreakEffect`는 클립이 있으면 붕괴 시작에 함께 내고 기다리지 않음(기본 에셋 Boom → Empty), `pillarBreakMaxSeconds` 2 → 3(클립 약 2초가 잘리지 않게). 클립이 없거나 사본이 없으면 옛 이펙트 대기.
- 2차(같은 날 사용자 "회전을 지금의 반대 180도", "애니메이션과 유닛 사망·잔해 타이밍 맞추기"): 클립은 모델 −Z 쪽으로 쓰러지게 만들어져 있어 모델 +Z를 낙하 방향의 반대로 둠. 클립 재생은 조각 실행 밖의 부품 `Presentation/Environment/CombatModelClipPlayer`(MonoBehaviour, `SampleAnimation`, 끝에 스스로 지움)로 옮기고, 사건 53은 닿는 시각까지만 기다림(`CombatWaitPiece`) — 조각 실행으로 클립 끝까지 붙잡으면 그동안 주체 없는 잔해 지형 사건과 동시 사망이 막히기 때문. 닿는 시각 기본 1초는 FBX 곡선 추정(몸통 스윙 정점 0.87초·몸통 Drop 1.07초·윗부분 구르기 시작 1.1초). 결과 끝에는 쓰지 않은 사본만, 취소·해제 때는 무너지는 중인 사본까지 지움. 옛 1차 조각 `CombatModelClipPiece`는 걷음.
- 3차(같은 날 사용자 "칸마다 큐 추가"): 설정 표 새 칸 `pillarImpactCues`(큐 칸 `CombatCueEvent.PillarImpact = 26`, 시점 Start만·자리 EventCell만). 땅에 닿는 순간(붕괴면 닿는 시각, 클립·사본이 없으면 사건 53 순간) Core `ImpactCells`마다 곁들임 실행으로 냄(`CombatMomentCuePlayback.PlayAccentAfter`, 다음 사건을 막지 않음). EventCell = 각 영향 칸(보통 3칸, 판 끝에서 줄어듦). 이펙트는 칸마다, 흔들림은 첫 칸 한 번만.
- 남김: 같은 기둥의 유닛 실행이 남아 있으면(옛 갈래) 붕괴는 시작하되 기다리지 않음. 사본 → 회전은 순간(돌아가는 동작 없음).

- 4차(2026-11-22 사용자 "Pillar Collapse Clip 실행 안 됨", 컴파일 미확인): 민형님 `2026210a4`로 FBX가 바뀜(테이크 `MedievalPillar_AcceleratingCollapse`, 메시 `MedievalPillar`와 뼈대 `MedievalPillar_FractureRig`가 형제). 클립 경로는 FBX 루트 기준인데 재생 기준이 메시 객체(첫 SkinnedMeshRenderer)라 경로가 하나도 맞지 않았음 → 재생 기준 = 모델 안 첫 Animator 객체(FBX 루트, 없으면 모델 루트), 그 Animator는 재생 동안 끔. 사용자가 외형 프리팹을 FBX 인스턴스 `Prefabs/Environment/Gameplay/StonePillar_Collapse.prefab`으로, 설정 표 클립을 새 테이크로 바꿈(옛 `StonePillar.prefab`은 사용자가 지움). 닿는 시각 1초는 옛 FBX 추정값이라 새 클립에 맞게 다시 볼 것.
- 4차 이어서(같은 날 사용자 "방향 반대로 넘어짐"): 새 클립은 모델 +Z 쪽으로 쓰러져, 모델 +Z를 낙하 방향으로 둠(`FacingOf`의 `LookRotation(fall, up)`, 2차의 −Z 전제는 옛 FBX).
- 잔해 3종(2026-11-22 사용자 "Debris Prefab Offset, 하단·중단·상단 3종류, 각도 y 60~120 랜덤 창구", 컴파일 미확인): 설정 칸 `pillarDebrisPrefab` → 묶음 `pillarDebris`(새 `CombatPillarDebrisSettings` — 자리 `bottom`·`middle`·`top`마다 프리팹·위치 보정 `offset`, `yawMin` 60·`yawMax` 120). 자리는 기둥 칸에서 칸 거리(가로·세로 중 큰 쪽) 1 = 하단, 낙하 길이와 같으면 상단, 사이는 중단(`FieldPillarDebris.PartOf`, 판 끝에서 잘리면 상단 없음). Y 각도는 처음 놓을 때 범위에서 한 번 골라 원본마다 기억(결과 끝 다시 그려도 같음), 회전 = 필드 회전 × Y 각도 × 프리팹 회전, 보정은 돌린 잔해 기준 × 지형 칸 배율. 자리 프리팹이 비면 그 잔해는 일반 벽 외형. 자리 판단에 낙하 사건이 필요해 지형 표시 입구 `ShowPillarTerrain(CombatPillarTerrainEvent, mapper)`로 바꿈(필드 창구 칸·기둥 처리기도). 기본 에셋 = 작업 트리 `MedievalPillarButtom`·`Center`·`Top` 프리팹. Factory 두 줄은 속성 이름만(`PillarDebris`).
- (대신함 — 아래 길이 보정) 크기 곡선 무시(같은 날 사용자 "Scale 커브 무시하고 프리팹 크기 유지", 컴파일 미확인): 새 FBX 테이크에 뼈 12개 크기 곡선이 있음(가져오기 `removeConstantScaleCurves: 0`). FBX는 그대로 두고 `CombatModelClipPlayer`가 재생 시작 때 클립 루트 아래 모든 Transform 크기를 기억해, 클립을 넣을 때마다 그 값으로 되돌림(위치·회전 곡선만 적용).
- 길이 보정 C안(같은 날 사용자 "기둥 길이를 조절했는데 클립에서 다시 길어짐" → C, 컴파일 미확인): 원인 = 외형 프리팹 루트 크기 (2, 1.3, 2)는 루트 축 기준이라 누우면 길이가 2배 축으로 감. FBX 확인: 조각 뼈 `Base`·`Shaft`·`Capital`·부스러기 `Chip_01~08`이 모두 `MedievalPillar_FractureRig` 아래 형제이고 각자 위치 곡선으로 움직임, 부스러기는 처음 크기 0 → 크기 곡선으로 나타남(앞 줄의 크기 곡선 무시는 부스러기를 끝까지 숨겨 걷음). `CombatModelClipPlayer`: 길이 배율 = 클립 루트 Y ÷ Z, 루트 크기를 (X, Z, Z)로, 클립을 넣을 때마다 맨 위 SkinnedMeshRenderer 뼈의 위치를 루트 Y·Z로 배율만큼 줄이고, 0초에 보이던 조각 뼈는 루트 위쪽과 나란한 자기 축 크기도 줄임(넣기 전 프리팹 자세로 되돌려 누적 없음). 쓰러짐은 루트 Y·Z 평면이라는 전제, 배율 1이면 그대로.
- 착지 자리 맞춤(같은 날 사용자 "기둥이 쓰러진 자리랑 잔해 위치가 다름, 칸 기준은 맞춰야 함", 컴파일 미확인): 클립 끝 조각 자리(지금 프리팹 크기 추정 기둥에서 약 1.3·2.5·3.9)와 잔해 칸 가운데(곧은 낙하 1.5·3.0·4.5, 대각선 약 2.1·4.2·6.4)가 어긋남 → 클립을 칸에 맞춤. 기둥 처리기 `LandingsOf`가 기둥 칸에서 낙하 방향 1·2·…·낙하 길이 칸의 바탕 가운데(잔해 벽 자리와 같음, 영향 칸 아니거나 판 밖이면 없음)를 넘기고, `CombatModelClipPlayer`가 0초에 보이던 조각 뼈를 시작 높이 순(하단 → 상단)으로 짝지어 클립 끝 위치를 미리 잰 뒤 끝에 그 자리에 눕게 가로 차이를 더함(그 조각이 앞으로 간 비율만큼, 높이·회전은 클립 그대로). 부스러기는 그대로. 잔해 위치 보정은 무작위 Y 각도와 함께 돌아, 0이면 잔해 기준점이 조각 기준점과 같은 가로 자리.
- 잔해 바꿔치기(같은 날 사용자 스크린샷 "애니메이션 측 잔해 3개가 꼬임", 컴파일 미확인): 자리를 칸에 맞춘 뒤 닿는 순간(사건 54) 생긴 잔해와 아직 굴러가는 클립 조각이 같은 칸에서 다른 각도로 겹쳐 보였음 → 붕괴 클립이 재생 중이면 새 잔해 전용 외형을 숨긴 채 놓고(`FieldPillarDebris` 숨김 목록·`Reveal`), 클립이 끝나 모델이 사라질 때 드러냄(`CombatModelClipPlayer` 끝 알림 → `CombatPillarCollapseModels.WhenFinished`, 연출 취소로 모델이 지워져도 그때 드러냄). 칸 사실·깔림 사망은 지금처럼 사건 시점. 필드 창구 `ShowPillarTerrain`은 숨김 인자를 받고 드러내는 일을 돌려줌(`Func<…, bool, Action>`, Factory 줄 무변경). 남은 것: 바꿔치기 순간 잔해 회전(무작위 Y)과 조각 회전이 다르면 튐.
- 짝짓기 고침(같은 날 사용자 진단 로그, 컴파일 미확인): Unity에서 부스러기 8개가 0초에 크기 0이 아니라 '보이는 조각'으로 세어져, 하단·중단 칸이 `Chip_08`·`Chip_07`에, 상단 칸이 `Base`에 짝지어졌음(`Base`가 끝 칸으로 끌려가 `Shaft`·`Capital`과 겹침 — 스크린샷의 꼬임, 스폰 잔해 겹침이 원인이라던 앞 줄 진단은 틀림). 기둥 조각 = 시작 자세에서 클립 루트 세로축 위에 선 뼈(가로 거리 ≤ 가장 높은 뼈 높이의 5%)로 고름 — 로그상 `Base`·`Shaft`·`Capital`은 축 위(0, 0), 부스러기는 0.3 이상 떨어짐. 길이 축 축소도 기둥 조각만. 진단 로그 `[기둥붕괴진단]`(에디터 전용)은 확인 뒤 지움.
- 잔해 회전·묻힘(같은 날 사용자 "맞게 눕음, 잔해 로테이트도 맞춰줘", 컴파일 미확인): 진단 로그 지움. 잔해 프리팹 메시(Chapter2 `StonePillar_Collapse.fbx`의 `MedievalPillarButtom`·`Center`·`Top`)는 이미 눕힌 모양(길이 = 자기 X, 루트 Y 180)이라 잔해 방향을 낙하 방향 기준으로 바꿈 — 회전 = `FieldPillarDebris.FallFacing`(낙하 방향, 클립 모델과 같은 규칙 하나 — 기둥 처리기 `FacingOf`도 부름) × Y 각도 × 프리팹 회전, `yawMin`·`yawMax` 뜻 = 낙하 방향 기준(기본·에셋 90/90, 같으면 고정). 끝이 반대면 270(또는 −90). 클립 쪽 결함 고침: 길이 보정이 기둥 조각 위치의 Y·Z를 함께 줄여 누운 조각이 굵기만큼 땅에 묻혔음 → 기둥 조각은 위치 중 지금 길이 축 방향 성분만 줄임(서 있으면 높이, 누우면 앞뒤 거리), 부스러기는 Y·Z 그대로.
- 잔해 칸 배율 뺌(같은 날 사용자 "칸 배율 빼기", 컴파일 미확인): 잔해 크기·위치 보정에 지형 칸 배율(0.75)을 곱하지 않음 — 무너진 기둥(유닛)과 같은 단위라 같은 프리팹 값이면 같은 크기. 기본 에셋 보정 Y 0.95 → 0.7125(지금 보이는 높이 그대로).
- 연기로 가리고 바꿈(같은 날 사용자 "애니메이션이 약간 떠 있어 잔해로 뚝 바뀜 → 바닥에 닿을 때 Smoke로 가리고 바꿈", 컴파일 미확인): 설정 칸 `pillarDebrisSwapSeconds`(기본·에셋 1.2초) — 이 클립 시각에 재생을 끊고 모델을 지워 잔해를 드러냄(`CombatModelClipPlayer` 끊는 시각, 착지 자리 맞춤도 이 시각 자세 기준). 연기는 이미 있는 땅에 닿는 순간 큐 `pillarImpactCues`(에셋 `TowerSmoke` 50, 영향 칸마다)를 씀 — 닿는 시각(1초) 연기 → 1.2초 바꿈. 클립의 남은 부분(구르기)은 재생하지 않음.
- 잔해를 바꿔치기 순간에(같은 날 사용자 "TowerSmoke 끝나고 잔해 나옴", 컴파일 미확인): 잔해 지형 사건(54)은 깔림 사망 연출 등 앞 사건이 끝난 뒤 와서, 1.2초에 모델을 지운 뒤 사건 54까지 빈 틈 → 연기가 걷힌 뒤 잔해가 나왔음. 결과 시작에 낙하마다 뒤따르는 지형 사건을 모아 두고(`CombatPillarCollapseModels.Begin`·`TerrainOf`), 바꿔치기 순간(클립 끝 알림) 잔해 전용 외형만 바로 놓음(새 필드 창구 칸 `ShowPillarDebris` → `FieldTerrainPresenter.ShowPillarDebris`, Factory 연결 줄 하나 — 민형님 공유 대상). 사건 54는 이미 놓은 잔해를 건너뜀. 전용 외형이 없는 자리·메우기는 지금처럼 사건 54. 칸 사실은 그대로 사건 54.
- 메운 낭떠러지도 잔해 모습(같은 날 사용자 "낭떠러지에 잔해 떨어지면 생기는 타일도 잔해 모습", 컴파일 미확인): 메운 낭떠러지(`FilledCliff`)는 외형이 없어 바닥 타일만 다시 켜졌음 → `FieldPillarDebris`가 새 벽과 같은 규칙(하단·중단·상단 프리팹·낙하 방향)으로 그 칸에도 잔해를 놓고, 그 칸 바닥 타일은 켜지 않음(사건 시점 `Unmark` 건너뜀, 결과 끝 `MarkShownCells`가 `VisitFilledCliffs`로 계속 끔 — 잔해가 구멍을 덮음). 잔해 높이는 칸 바탕 대신 타일 바탕(구멍 깊이가 아니라 바닥 높이). 전용 외형이 없는 자리는 옛 동작(타일 켬).
- 메운 낭떠러지 보정(같은 날 사용자 "타일이 될 때 offset, pivot이 중앙", 컴파일 미확인): 자리마다 새 칸 `filledCliffOffset` — 그 잔해가 메운 낭떠러지 칸에 놓일 때 보통 `offset` 대신 씀(기준 = 바닥 타일 윗면, 잔해와 함께 돎, 기본·에셋 0 = 잔해 가운데가 바닥 높이). 놓을 때 종류로 한 번 고름.
- 7기준 검토(약 7.9) 권장 반영(2026-11-23 사용자 "권장대로 반영", 컴파일 미확인): M1·M3·L1~L3 잔해 드러내기는 붕괴마다 끝 알림 하나(재생 끝 = 잔해 놓기·드러내기, 연출 취소·해제·바깥 지움 = 숨긴 것만 드러냄 — 새 필드 창구 칸 `RevealPillarDebris`·Factory 한 줄), 사건 54 입구는 돌려주는 일 없음, 모델은 지운 뒤 알림·모델 삭제(`OnDestroy`)에는 알림 없음, 재생 시작이 성공한 뒤에만 맡김, 취소 알림마다 실패를 모아 끝에 던짐. M2 착지 자리 = 잔해 지형 사건(54) 칸(Core 잔해 칸 자격이 원본), 조각 짝은 맨 아래 = 하단·맨 위 = 상단·가운데 = 가운데 칸 차례(`PartOf`와 같음), 칸 거리·바닥 자리는 `FieldPillarDebris.DistanceOf`·`GroundOf` 하나. M4 사본 세우기는 결과 시작에 모은 낙하가 가리키는 52 사건만(Core 낙하 조건 사본 `WillFall` 걷음). M5 클립 부품 이름 `CombatPillarCollapsePlayer`(기둥 전용, `git mv`·GUID 그대로). L4 바꾸는 시각 ≥ 닿는 시각, L5 두 시각 검사는 수 규칙 `RequireNonNegative`(처리기는 값을 믿음, 값 묶음 기본값 0), L6 착지 차이 문턱은 기둥 높이 비례, L7 길이 배율 절댓값(세로 부호 유지), L8 낡은 문구, L9 쓰지 않는 `HasAny` 삭제, L10 사라진 잔해 원본은 다시 그릴 때 기억에서 뺌, L11 `fall.PillarId`·새 잔해 벽은 회전 계산 없이 바로 끝.
