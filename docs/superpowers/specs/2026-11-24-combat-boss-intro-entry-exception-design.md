# 보스 등장 시네마틱과 맵 생성 연출 — 보스 예외 설계 초안

- 작성: 2026-11-24 (용근 작업, Claude)
- 요청: "보스 씬 진입 시 보스 등장 시네마틱 연출이 있으니, 맵 생성 연출에서 보스를 예외 처리할 필요가 있어 보임"
- 상태: **결정 완료(2026-11-24 사용자 "권장안대로" = Q-BE1~Q-BE3 모두 A), 코드 완료 — 새 시험 없음, Unity 확인(§6) 문제 없음(2026-11-24 사용자), 구현 메모 §7, 사용자 지시로 Claude가 커밋(push 안 함)**
- 기준 판: HEAD `373859292`(민형님 `4818a07e1` 컷씬 추가·`31af9ed92` 챕터 2 보스 시네마틱 포함)

## 1. 지금 코드 (확인 사실)

### 1.1 진입 순서

`CombatEntryPresentation.Tick`이 셋을 차례로 돈다.

1. 맵 생성 연출 `CombatBoardEntryPresentation` — 로딩 대기 → 보드 타일 → 선로 → 구조물 → Object·플랫폼 → Nexus → **적 소환 상승**(줄마다 지연, 챕터별 소환 이펙트) → 끝(상시 효과·1장 확성기 공개 `RevealUnits`)
2. 보스 인트로 `CombatBossIntroPresentation` — 스테이지 View 데이터 `ViewStageData.Intro`(PlayerDirectorKey)가 있으면 타임라인 재생, 끝날 때까지 게임 UI·체력 글자를 가림
3. 배치 안내·카드 `CombatDeploymentPresentation`

### 1.2 등록된 인트로 둘

| 키 | 스테이지 View | 타임라인(Combat.unity 안 프리팹) | 보스 등장 방식 |
|---|---|---|---|
| `Stage1BossIntro = 1` | `StageViewProp_LD_P35` | `Stage1BossCutScene/CutSceneCamera` · `Boss1IntroTImeLine` | 보스 트랙 0초에 `Stage1Boss_Spawn_WallClimb`(4.6초, 벽을 타고 오름) |
| `Stage2BossIntro = 2` | `Test 2`(개발) | `Stage2BossCutSceneEffect/CutSceneCamera` · `Boss2IntroTimeLine` | `CartoonBossEruption` 신호(0.13초)에 지면 파열과 함께 나타남 |

### 1.3 보스 예외는 지금 챕터 2만

민형님 `31af9ed92`가 넣은 예외:

- `CombatEntryPresentation.Prepare` → `_board.Prepare(characters, structures, _intro.PrepareBossEntrance())`
- `CombatBossIntroPresentation.PrepareBossEntrance` → 그 키의 타임라인 `BossIntroTimeline.PrepareEntrance()`
- `BossIntroTimeline.PrepareEntrance()`는 **`cartoonEruption`이 있을 때만** 보스를 찾아 숨기고(`CartoonBossEruption.HoldBelowGround` → `CombatEntryVisibility.Hide`) 돌려준다. 없으면 `null`.
- 맵 생성 연출은 돌려받은 보스를 적 상승 목록에서 뺀다(줄 지연도 보스를 빼고 계산).

그래서:

- **챕터 2**: 보스가 맵 생성 동안 숨어 있다가 시네마틱 파열 신호에 나타남 — 의도대로.
- **챕터 1**: 파열 부품이 없어 `null` → **보스가 다른 적과 함께 땅에서 솟아오른 뒤(소환 이펙트 포함), 시네마틱이 벽 타기 등장을 처음부터 다시 함.** 등장이 두 번이고, 시네마틱 첫 프레임에 서 있던 보스가 클립 시작 자세로 튄다.

"이 보스는 시네마틱이 등장시킨다"는 사실이 "파열 부품이 있다"에 숨어 있어, 등장 방식이 다른 인트로가 생길 때마다 빠진다.

### 1.4 보스에 딸린 진입 표시

- 1장 확성기: 보드 시작에 붙잡고(`HoldSpeakers`) 맵 생성 끝(`RevealUnits`)에 `Spawn_FromGround`로 솟음 — 지금은 보스가 솟은 직후. 보스를 빼면 **보스가 아직 없는 상태에서 확성기만 먼저 솟고, 그 위로 시네마틱이 시작된다.**
- 보스 HUD·체력 글자: 인트로가 끝날 때까지 이미 가려짐(`HideGameplayUI`·`HideUnitHealthLabels`) — 바꿀 것 없음.
- 챕터별 소환 이펙트: 상승 목록에서 빠진 보스에는 나오지 않음 — 원하는 동작.

## 2. 설계

### BE1. 등록된 인트로의 보스는 늘 맵 생성의 적 상승에서 뺀다

인트로가 등록된 스테이지면 등장 방식과 상관없이 `BossIntroTimeline.PrepareEntrance()`가 보스(`bossKey`)를 찾아 숨기고 돌려준다. 맵 생성 연출 쪽(`CombatBoardEntryPresentation`)은 바꾸지 않는다 — 이미 "돌려받은 보스를 뺀다"만 알고 있다.

- 인트로가 없는 보스 스테이지(개발 스테이지 등)는 지금처럼 다른 적과 함께 솟는다.
- 인트로가 등록됐는데 보스가 씬에 없으면 지금 챕터 2처럼 예외(F1). 지금 챕터 1도 재생 직전 `Prepare`에서 같은 예외로 멈추므로 멈추는 시점만 앞당겨진다.

### BE2. 숨김·공개는 타임라인 한 곳이 쥔다

- 숨김 소유자를 `BossIntroTimeline` 하나로: `PrepareEntrance`가 보스 Renderer를 `CombatEntryVisibility`로 숨김.
- 공개 시점은 타임라인이 고른다.
  - 파열 부품이 있으면: 파열 신호 순간(지금 그대로). 파열 부품은 숨김을 따로 갖지 않고, `Bind` 때 받은 공개 함수를 신호에서 부름.
  - 없으면: 재생 직전 `Prepare(director)`에서 공개. 같은 프레임에 타임라인이 첫 자세를 적용하므로(Director는 `PreLateUpdate`에 평가) 서 있는 자세가 한 프레임 보이지 않아야 함 — Unity에서 확인.
- 정리: `CancelEntrance`·`Finish`가 숨김을 되돌림(지금 파열 `ResetEffect`가 하던 일).

### BE3. 1장 확성기는 시네마틱 뒤에 솟는다 (Q-BE2)

인트로가 있는 스테이지면 확성기 공개를 맵 생성 끝이 아니라 **인트로가 끝난 뒤**(배치 안내 시작 전)로 옮긴다. `CombatEntryPresentation`이 맵 생성 끝의 `RevealUnits` 중 확성기 공개만 인트로 끝으로 미룬다. 인트로가 없으면 지금처럼 맵 생성 끝.

## 3. 고칠 곳 (예상)

| 파일 | 작성자 | 변경 |
|---|---|---|
| `Combat/Presentation/BossIntroTimeline.cs` | 민형님 | `PrepareEntrance` 늘 보스 숨김·반환, 숨김 보유, `Prepare`에서 파열 없으면 공개, `CancelEntrance` 되돌림 |
| `Combat/Presentation/CartoonBossEruption.cs` | 민형님 | 숨김 보유 걷고 `Bind`의 공개 함수 호출 |
| `Combat/Presentation/Entry/CombatEntryPresentation.cs` | 우리·민형님 | 인트로가 있으면 확성기 공개를 인트로 끝으로 |
| `Combat/Presentation/Entry/CombatEntryDeferredDisplay.cs` | 우리 | `RevealUnits`에서 확성기 공개를 나눔(입구 하나 더) |

- Factory·에셋·타임라인·Core 무변경. 새 파일 없음.
- 민형님 파일 둘은 우리 영역(전투 View 폴더) 안이라 고치고 변경 정리를 넘긴다(공유 메모 새로).
- View 작업이라 새 시험 없음, MSBuild 안 돌림(컴파일 미확인).

## 4. 결정할 것

| 번호 | 질문 | 권장 |
|---|---|---|
| Q-BE1 | 예외 범위 | **A** 보스 유닛만 맵 생성에서 뺀다(보드·선로·구조물·다른 적 등장은 그대로) / B 보스 스테이지는 맵 생성 연출 전체를 건너뛰고 바로 시네마틱 |
| Q-BE2 | 1장 확성기 공개 시점 | **A** 시네마틱이 끝난 뒤 솟음 / B 지금처럼 맵 생성 끝(보스보다 먼저) / C 시네마틱 시작과 함께 |
| Q-BE3 | 챕터 1 보스 공개 시점 | **A** 시네마틱 재생 직전(코드) / B 민형님이 타임라인에 공개 신호를 넣음(에셋 작업 필요) |

## 5. 보고만 (이번 범위 밖)

- 1장 보스 경고 칸(음파·포효)은 지금처럼 보드 공개 때 나타난다. 진입 순간에 예약이 있으면 시네마틱 동안에도 칸 강조가 보인다.
- 보스에 진입 때부터 걸린 상시 효과(보호막 등)가 있으면 맵 생성 끝에 보스보다 먼저 보일 수 있다(지금 두 보스는 진입 상태 없음으로 봄, 확인 안 함).

## 6. 확인 목록 (구현 뒤 사용자 Unity)

1. 1장 보스 스테이지: 맵 생성 동안 보스가 보이지 않고 다른 적만 솟음 → 시네마틱 벽 타기로 처음 보임, 튀는 프레임 없음
2. 1장 확성기: (Q-BE2 A면) 시네마틱이 끝난 뒤 솟음
3. 2장(`Test 2`): 파열 신호에 나타나는 지금 동작 그대로
4. 인트로 없는 스테이지: 지금과 같음
5. 시네마틱 도중 포기·씬 이탈: 보스가 숨은 채 남지 않음

## 7. 구현 메모 (2026-11-24)

사용자 "권장안대로 진행해"(Q-BE1~Q-BE3 모두 A). 컴파일 미확인(전투 View 작업은 MSBuild 안 돌림), 새 시험 없음, 시험 변경 없음, Factory·에셋·Core 무변경, 새 파일 없음.

| 파일 | 변경 |
|---|---|
| `Combat/Presentation/BossIntroTimeline.cs`(민형님) | `PrepareEntrance` 늘 보스 숨김·반환(같은 보스면 그대로), 숨김 보유 `_heldBoss`·`_heldVisibility`·`RevealEntrance`, `Prepare`에서 파열 부품 있으면 공개 함수를 넘기고 없으면 바로 공개, `CancelEntrance`가 효과 끄기 뒤 숨김 되돌림(`finally`) |
| `Combat/Presentation/CartoonBossEruption.cs`(민형님) | `HoldBelowGround`·`_visibility` 걷음, `Bind(director, boss, reveal)`, `PlayEruption`이 공개 함수 한 번, `ResetEffect`는 보스를 보이지 않음 |
| `Combat/Presentation/Entry/CombatEntryDeferredDisplay.cs` | `_speakersAfterIntro`·`HoldSpeakersUntilIntro`(보드 진입이 없으면 여기서 붙잡음)·`RevealSpeakersAfterIntro`·`DropSpeakersAfterIntro`, 켜진 동안 `RevealUnits`·`Cancel`(보드 진입 끝도 지남)이 확성기를 건드리지 않음, `Begin`이 지난 예약을 지움 |
| `Combat/Presentation/Entry/CombatEntryPresentation.cs` | `PrepareDisplay` 끝에 인트로가 있으면 `HoldSpeakersUntilIntro`, 인트로가 끝난 Tick에 `RevealSpeakersAfterIntro`, `Cancel`에 `DropSpeakersAfterIntro` |

- `CombatBoardEntryPresentation`·`CombatBossIntroPresentation`은 바꾸지 않음 — 이미 "돌려받은 보스를 뺀다"·"타임라인에 묻는다"만 알고 있어 그대로 맞음.
- 개발용 우클릭 `Play Boss Intro`는 보스를 미리 숨기지 않게 됨(2장에서 파열 효과는 나오나 보스는 처음부터 보임).
- 공유: [민형님 공유](../handoffs/2026-11-24-boss-intro-entry-exception-minhyeong-share.md)(미전달).
