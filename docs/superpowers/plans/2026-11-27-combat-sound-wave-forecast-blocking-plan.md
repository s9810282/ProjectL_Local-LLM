# 전투 1장 보스 음파 예고 — 벽·잔해에서 끊기 Task 계획

- 날짜: 2026-11-27
- 설계: [sound-wave-forecast-blocking-design](../specs/2026-11-27-combat-sound-wave-forecast-blocking-design.md) WB1~WB7
- 결정: 사용자 "권장안대로 계획"(2026-11-27) = Q-WB1~Q-WB5 모두 A. 설계에서 정한 P1~P7도 그대로 둔다(P7의 답은 TP-4).
- 상태: **WB-a~WB-c 코드 완료(2026-11-27 사용자 "WB-c View까지 진행", TP 그대로), 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Unity 확인 Ua·Ub·Uc 대기, 커밋 전.** 실행 기록은 §6이다. 남은 것은 WB-d(문서·공유·검토)다.

## 0. 착수 조건

- 고칠 파일 중 커밋 전 변경이 있는 것은 없다(2026-11-27 `git status` 기준). 작업 트리의 `Combat.unity`·`Akimbo.prefab`·글꼴·렌더 설정 변경은 이 작업과 무관하니 커밋에 섞지 않는다.
- Core 파일 여덟은 거의 천명님 줄이다(blame). 사용자 지시(Q-WB1 A)로 이 작업에서 고치고, Core 전달 문서 §5.120·§86에 기록한다.

## 1. 진행 규칙

- Phase(WB-a → WB-b → WB-c → WB-d)마다 멈추고 보고한다.
- 전투 View 작업 규칙에 따라 MSBuild는 돌리지 않는다. 컴파일과 재생 확인은 사용자가 Unity에서 하고, 보고에는 "컴파일 미확인"을 적는다(TP-12).
- 새 시험은 쓰지 않는다. Core 시험도 사용자가 지시할 때만 쓴다(TP-13).
- 기존 시험이 컴파일에서 깨지면 호출만 맞춘다. 실행에서 깨지는 다른 사람 시험은 고치기 전에 묻는다. 실행 확인 대상(천명님 시험)은 `SoundWavePublicationTests`·`SoundWaveWarningTests`·`SoundWaveImpactTests`·`SoundWaveCycleTests`·`Stage1BossPatternCycleTests`·`CombatChangeEvidenceCoverageTests`다.

## 2. 계획에서 정한 것 (TP)

| # | 정한 것 | 이유·설계와 다른 점 |
|---|---|---|
| TP-1 | 멈춘 칸 값 형식 `Contracts/Combat/SoundWaveStopCells`를 새로 둔다. 정렬(x 순)·검사(예약 열 안, 열마다 하나)·찾기(`TryGet(column, out cell)`)를 이 한 곳이 맡는다. 80·79·예보가 이 값을 든다. 80의 공개 `BlockedCells`·`TryGetBlockedCell`은 그대로 두고 안에서 위임한다. | **설계에 없던 형식.** 80 생성자의 검사가 79·예보에 두 벌 더 생기지 않게 하려는 것. View도 이 형식 하나로 받는다. |
| TP-2 | 훑기 클래스 `Application/Combat/SoundWaveStops`(새 파일 하나)를 둔다. 막는 것 모음(벽 칸 집합·잔해 사전)을 한 번 만들고, 열 하나의 멈춘 칸을 찾고, 예약 전체의 멈춘 칸을 만든다. 예보 계산 `Forecast`도 이 클래스에 둔다. | 파일을 더 늘리지 않는다. 예보 계산은 훑기를 결과로 감싸는 몇 줄이다. |
| TP-3 | 예보 결과 `Contracts/Results/SoundWaveForecastResult`는 sealed class다(`null` = 이 종류의 답이 아님, 플랫폼 예보와 같음). 원본 도장(전투 번호·조회 판·진영 턴 순번)과 `Matches(battle, revision, turnSequence)`를 든다. | 낡은 답 거르기를 다른 배경 조회와 같은 규칙으로. |
| TP-4 | Buffer 게시 거래(`BattleTransactions.PublishPreview`)가 종류·답 짝과 도장을 검사한다(P7의 답 = 필요). Buffer 읽기 쪽 숨김(지금 플랫폼 예보만 함)은 더하지 않고, 조회 객체가 도장으로 대조한다. | 게시 거래는 플랫폼·스킬·행동 조회가 모두 하는 검사라 같은 꼴로 둔다. 읽기 쪽까지 바꾸면 Buffer 변경이 하나 더 는다. |
| TP-5 | 79에 실을 멈춘 칸은 턴 시작 정산을 마친 상태(`Reserve`의 `final`)로 훑는다. 공개 검증도 같은 `final`로 다시 훑는다. 대조는 기존 검사(순서·난수·예약) **뒤에** 붙인다. | 기존 시험 `SoundWavePublicationTests:38`(예약을 바꾼 예고를 거절)이 지금 이유로 거절되게 하려는 것. |
| TP-6 | 경고 표시(`FieldStage1BossPresenter`)가 (예약, 멈춘 칸)과 다시 그리기용 마지막 보스 칸 사본·mapper를 기억한다. `SetWaveStops`는 경고 층만 다시 칠하고 확성기는 건드리지 않는다. | 조회 답만으로 확성기가 다시 서거나 걷지 않게. |
| TP-7 | 계약 둘을 `Input/Contracts/`에 둔다. `ICombatSoundWaveForecastFeedback`(`SetWaveStops(reservation, stops)`)와 `ICombatSoundWaveStops`(`StopsFor(reservation)` — 같은 예약이 아니면 `None`). 구현은 둘 다 경고 표시이고, 묶음 `CombatInputFeedback`이 생성 인자 하나를 더 받아 내놓는다. | 쓰는 쪽(조회 객체·호버)이 표시 형식을 모르게. 포효 예고·꼬리 보스 호버 계약과 같은 자리. |
| TP-8 | 조회 객체 규칙: 재생 중이면 걸린 요청만 비우고(답이 낡음) 그린 것은 둔다. 같은 (전투, 판, 예약)에는 한 번만 묻는다. 빈 답도 "답 받음"으로 센다. | 설계 WB6을 행동으로 풀어 쓴 것. |
| TP-9 | 슬롯 순서는 포효 예고 → 플랫폼 예보 → **음파 예보** → HUD 묶음이다. | 맞춤 자리가 `CombatSceneInputDriver.TickEnd` 한 곳이다. |
| TP-10 | 예약은 입력 분배가 Buffer `Current.SoundWave`로 읽어 넘긴다. 조회 객체는 Buffer 전투 상태를 직접 읽지 않는다. | 포효 예고가 캐릭터 목록을 받는 꼴과 같다. |
| TP-11 | 충격 모양의 영향 칸과 바람 접촉도 80의 멈춘 칸으로 같은 칸 규칙을 부른다(P5). 바람 접촉의 따로 자르기(`blocked && cell.Y <= stop.Y`)는 걷는다. 화면 차이는 없을 것으로 본다. 음파 모양은 방향을 고정하고, 영향 칸은 방향·목표점 계산에만 쓰인다(`CombatAttackFacing`·종류 전략). | 사본 걷기. 차이가 보이면 Ub에서 잡는다. |
| TP-12 | MSBuild를 돌리지 않는다. Core 부분도 같은 묶음이라 같게 한다. | CLAUDE.md 전투 View 규칙 |
| TP-13 | Core 시험은 쓰지 않는다. | CLAUDE.md View 작업 규칙. 필요하면 사용자가 지시(SW19 선례) |
| TP-14 | 공유 번호: Core 전달 문서 §5.120(변경 기록)·§86(천명님 확인), 민형님 Factory 공유 §66. 호버 생성자 줄을 바꾸는 다른 작업자는 구현 때 blame으로 다시 세어 공유한다. | 2026-11-27 기준 마지막 번호가 §5.119·§85·§65 |

## 3. Phase와 Task

### WB-a Core: 훑기 하나·예보 조회·예고 사건 칸 (화면 변화 없음)

| Task | 파일 | 할 일 |
|---|---|---|
| Ta.1 | 새 `Contracts/Combat/SoundWaveStopCells.cs` | TP-1 값 형식. `None`, 생성(예약 + 칸들 → 검사·정렬), `Cells`(읽기 전용), `TryGet`, `Count`. 검사 문구는 지금 80 생성자의 문구를 옮긴다. |
| Ta.2 | `Contracts/Combat/CombatSoundWaveImpactEvent.cs` | 생성자 검사를 Ta.1로 옮기고, `BlockedCells`·`TryGetBlockedCell`은 위임한다(공개 API 그대로). `Stops` 속성을 더한다. |
| Ta.3 | 새 `Application/Combat/SoundWaveStops.cs` | TP-2. 막는 것 모음은 `Capture`와 같은 식이다(벽 = `EnvironmentTerrainRules.TerrainCells(…, Wall)`, 잔해 = `IsStage1Debris && !IsDestroyed`의 칸 → 구조물). 함수는 셋이다: 열 하나의 멈춘 칸(위에서 아래로, 같은 칸이면 벽 먼저), 예약 전체 → `SoundWaveStopCells` + 막은 잔해 ID, `Forecast(input, revision)`. |
| Ta.4 | `Application/Combat/SoundWaveImpact.cs` | `Capture`가 Ta.3으로 열마다 멈춘 칸을 받고, 그 바로 위 칸까지만 유닛을 모은다. 막은 잔해 기록·`blocked`(x 순)·피격 대상 순서는 지금과 같게 대조한다. `ValidateEvidence`는 `impact.Stops`와 다시 훑은 값을 비교한다. |
| Ta.5 | 새 `Contracts/Results/SoundWaveForecastResult.cs` | TP-3. `Reservation`·`Stops`·도장·`Matches`. 예약이 없으면 `Empty` 예약 + `None`. |
| Ta.6 | `Contracts/Combat/CombatPreviewResult.cs` | 속성 `SoundWaveForecast`, 생성 인자·내용 수 한 줄, `ForSoundWaveForecast(number, forecast)`(null 거절). |
| Ta.7 | `Application/Combat/CombatCommandCalculator.cs` | 공개 입구 `GetSoundWaveForecast(input, revision)` → Ta.3 `Forecast`. |
| Ta.8 | `BufferSystems/CombatView/CombatViewPreviewKind.cs`·`CombatViewPreview.cs` | `SoundWaveForecast = 18`(요약 주석), `CombatViewPreviewData.SoundWaveForecast()`(행위자 없음, 플랫폼 예보와 같은 꼴). |
| Ta.9 | `CoreSystem/CombatSystem/CombatPreviewService.cs` | 종류 → 명령 종류 `Attack` 한 줄, 계산 갈래 한 줄(판 = `revision`), 게시 직전 판·진영 턴 검사 목록에 이 종류를 넣는다. |
| Ta.10 | `BufferSystems/Core/BattleTransactions.cs` | TP-4. 요청 종류 ↔ 답 짝, 도장이 지금 전투·판·진영 턴과 같은지 검사한다(다른 조회와 같은 꼴, 예외 문구 한국어). |
| Ta.11 | `Contracts/Combat/CombatSoundWaveWarningEvent.cs`·`Application/Combat/SoundWaveWarning.cs` | 79에 끝 선택 인자 `stops`(없으면 `None`)와 `Stops`·`BlockedCells`·`TryGetBlockedCell`을 둔다. `Reserve`가 `final`·`started.Input.EnvironmentBindings`로 Ta.3을 불러 싣는다(TP-5). |
| Ta.12 | `Application/Combat/SoundWavePublicationPolicy.cs` | `ValidateWarning` 끝에 `final`로 다시 훑어 `warning.Stops`와 대조한다(TP-5, 문구 "예고의 멈춘 칸"). |
| Ta.13 | Core 전달 문서 | §5.120(바꾼 Core·Buffer 파일, 동작 같음, 새 공개 형식·종류), §86(천명님 확인: 훑기 꺼내기가 `Capture` 의미와 같은지, 79 공개 검증에 대조를 붙인 자리), 제목 갱신. |

**Ua 확인(사용자):**
1. 컴파일
2. 음파 보스 전투에서 예고·충격·정산·잔해·밀림이 지금과 같다
3. 벽 있는 열의 충격 바람이 지금처럼 멈춘다
4. 콘솔에 "음파 게시 근거" 예외가 없다
5. 위 실행 확인 대상 시험

### WB-b View 표시: 칸 규칙·기억·예고 순간 끊김

| Task | 파일 | 할 일 |
|---|---|---|
| Tb.1 | `Display/Map/CombatStage1BossCells.cs` | `WaveCells(reservation, stops, rowCount, bossCells, into)`·`IsWaveCell(reservation, stops, cell, bossCells)`. 멈춘 칸이 있는 열은 그보다 위 칸만 넣는다. 클래스 요약의 "벽·잔해에서 끊지 않습니다(Q-SW1 A)"를 이 설계 WB4로 고친다. |
| Tb.2 | `Display/Map/ICombatStage1BossField.cs` | `ShowWave`에 `stops` 인자 하나. |
| Tb.3 | `Display/Map/FieldStage1BossPresenter.cs` | TP-6 기억. `ShowWave(…, stops, …)`가 기억을 바꾼다. `SetWaveStops`(TP-7 계약 구현): 지금 보인 예약과 같은 값이면 기억을 바꾸고 층만 다시 칠한다. `StopsFor`. `Render`는 Buffer 예약과 기억한 예약이 `SameValues`면 기억한 칸으로, 아니면 `None`으로 그리고 기억을 버린다. `ClearWave`·`Clear`가 기억을 비운다. |
| Tb.4 | 새 `Input/Contracts/ICombatSoundWaveForecastFeedback.cs`·`ICombatSoundWaveStops.cs` | TP-7 계약 둘(+ `.meta`는 Unity가 만듦). |
| Tb.5 | `Playback/Handlers/CombatStage1BossEventHandler.cs` | 79: `ShowWaveWarning(warning)`가 `warning.Stops`를 넘긴다. 80: 충격 모양 칸 `WaveCells(…, wave.Stops, …)`. 바람 접촉은 `IsWaveCell(…, wave.Stops, …)`로 바꾸고 따로 자르던 조건을 걷는다(TP-11). 끝 자리 계산의 `TryGetBlockedCell`은 그대로 둔다. |
| Tb.6 | `Input/Assist/CombatEnvironmentText.cs` | 생성 인자 `ICombatSoundWaveStops`를 꼬리 보스 호버 인자 옆에 둔다. `AppendStage1Boss`가 `StopsFor(wave)`를 넘긴다. |
| Tb.7 | `Display/CombatInputFeedback.cs` | 생성 인자 `stage1Boss`, 속성 `SoundWaveForecast`·`SoundWaveStops`. |
| Tb.8 | Factory `CombatSceneDisplayFactory.cs:208`·`CombatSceneInputFactory.cs:57-59` | 묶음 생성 줄에 `stage1Boss`, 호버 생성 줄에 `feedback.SoundWaveStops`. |

**Ub 확인:**
1. 컴파일
2. 벽·잔해가 있는 열은 예고 순간부터 그 칸 앞에서 경고가 끝나고, 충격 바람도 같은 테두리에서 멈춘다
3. 멈춘 칸과 그 너머를 호버하면 음파 설명이 없다
4. 막는 것이 없는 열은 지금처럼 열 전체다
5. 재생 뒤에도 모양이 유지된다

이 단계에서는 잔해를 부숴도 아직 늘어나지 않는다(WB-c 몫).

### WB-c View 조회: 플레이어 턴 중 바뀜 반영

| Task | 파일 | 할 일 |
|---|---|---|
| Tc.1 | `Input/CombatInputPolicy.cs` | `CanQuerySoundWaveForecast`(공유식 `CanQueryInStableState`), 국면 표 `StageOf`에 새 종류 한 줄(빠지면 요청 순간 예외). |
| Tc.2 | 새 `Input/Interaction/CombatSoundWaveForecastTracker.cs` | TP-8. `Sync(facts, reservation, hasForeground, answered, latest)`, `Clear`. 자기 답이고 도장·예약이 지금과 같으면 `SetWaveStops`. 묻기는 슬롯 규칙 `CombatPreviewSlotRule.ShouldRequestBackground`. 매 Tick 할당 없음. |
| Tc.3 | `Input/CombatSceneInput.cs` | 필드·생성 인자, `SyncSoundWaveForecast`, 정지·정리 두 자리(`:402`·`:418` 옆)에 `Clear`. |
| Tc.4 | `Input/CombatSceneInputDriver.cs` | `TickEnd`에서 플랫폼 예보 다음, HUD 묶음 앞에 부른다(TP-9). 예약은 `_state.Current?.SoundWave`(TP-10). |
| Tc.5 | Factory `CombatSceneInputFactory.cs:85-87`·`:113` | 조회 객체 생성 한 줄(`sources.InputRead`, `sources.InputWrite`, `feedback.SoundWaveForecast`), `CombatSceneInput` 생성 인자. |

**Uc 확인:**
1. 컴파일
2. 예고 열을 막은 잔해를 플레이어가 부수면, 결과 뒤 그 열 경고가 판 끝까지 늘어난다
3. 기둥이 무너져 잔해 벽이 생기면 결과 뒤 줄어든다
4. 적 턴 내내 마지막 모양이 유지된다(깜빡임 없음)
5. 이동 범위·HUD 행동 아이콘·포효 예고가 눈에 띄게 늦어지지 않는다
6. 콘솔 예외가 없다

### WB-d 문서·공유·검토

| Task | 할 일 |
|---|---|
| Td.1 | 1장 보스 설계 §3 Q-SW1 줄·§7.10 끝 줄에 "대신함(2026-11-27, 음파 예고 끊기 설계 WB7)". |
| Td.2 | 폴더 배치 안내(`viewDocs/combat-view-folder-guide.md`): 새 파일 셋 자리, §2 규칙 줄 "1장 보스 음파 멈춘 칸은 Core 값만(예고 사건·예보 조회·충격 사건), View 자르기는 `CombatStage1BossCells` 하나". |
| Td.3 | 민형님 Factory 공유 §66(생성 줄 셋), 다른 작업자 줄 공유(TP-14). 모두 미전달로 둔다. |
| Td.4 | 설계 §8 구현 메모(설계와 다르게 된 곳), 이 계획 §6 실행 기록. |
| Td.5 | 묶음 끝 검토 하나(새 에이전트, 7기준 + 컴파일 오류 후보). 반영 여부는 사용자 결정. |

## 4. 커밋 묶음 (사용자)

1. **WB-a 한 커밋:** Core·Buffer 파일과 새 `.cs` 셋(+ `.meta`), Core 전달 문서. 형식과 검증이 함께 바뀌므로 나누지 않는다.
2. **WB-b·WB-c:** 한 커밋 또는 Phase마다. WB-b는 WB-a 형식(`SoundWaveStopCells`)에 기대므로 WB-a 뒤여야 한다. 새 계약·조회 `.cs` 셋(+ `.meta`).
3. **문서:** 설계·계획·폴더 안내·공유 메모·CLAUDE.md 줄.

## 5. 남기는 위험

- 배경 요청이 하나 늘어 슬롯 대기가 길어질 수 있다(예약이 활성인 판마다 한 번).
- 적 턴 중 기둥이 무너지면 경고는 다음 플레이어 입력까지 낡는다. 충격 바람은 80 값으로 맞게 멈춘다(Q-WB3 A).
- 79 공개 검증에 대조가 붙어, 수동으로 79를 만드는 천명님 시험이 실행에서 다른 이유로 실패할 수 있다(§1 실행 확인 대상).

## 6. 실행 기록

### 6.1 WB-a~WB-c 코드 (2026-11-27, 사용자 "WB-c View까지 진행", 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

사용자 지시로 Phase 사이에 멈추지 않고 WB-c까지 이어서 했다. MSBuild는 돌리지 않았다(TP-12). 정적 대조로 확인한 것은 바뀐 서명을 부르는 곳(생성자 셋·`ShowWave`·칸 규칙 둘), 미리보기 종류를 가르는 곳 셋(서비스·게시 거래·국면 표), 바뀐 C# 파일의 줄 끝 섞임 없음이다.

**새 파일 여섯**(`.meta`는 Unity가 만든다)
- Core: `Contracts/Combat/SoundWaveStopCells.cs`, `Contracts/Results/SoundWaveForecastResult.cs`, `Application/Combat/SoundWaveStops.cs`
- View: `Input/Contracts/ICombatSoundWaveForecastFeedback.cs`·`ICombatSoundWaveStops.cs`, `Input/Interaction/CombatSoundWaveForecastTracker.cs`

**바꾼 파일 스물둘**
- Core·Buffer(WB-a): `CombatSoundWaveImpactEvent`·`CombatSoundWaveWarningEvent`·`CombatPreviewResult`, `SoundWaveImpact`·`SoundWaveWarning`·`SoundWavePublicationPolicy`·`CombatCommandCalculator`, `CombatPreviewService`, `CombatViewPreviewKind`·`CombatViewPreview`·`BattleTransactions`
- View(WB-b): `CombatStage1BossCells`·`ICombatStage1BossField`·`FieldStage1BossPresenter`, `CombatStage1BossEventHandler`, `CombatEnvironmentText`, `CombatInputFeedback`
- View(WB-c): `CombatInputPolicy`·`CombatSceneInput`·`CombatSceneInputDriver`
- Factory: `CombatSceneDisplayFactory`(묶음 생성 줄 인자 하나)·`CombatSceneInputFactory`(호버 생성 줄 인자 하나, 조회 객체 생성 한 줄, 연결 입력 묶음 생성 인자 하나)
- 문서: Core 전달 문서 §5.120·§86·제목(Ta.13)

**계획과 다른 점**
1. Ta.11: 79에는 `Stops` 하나만 두었다. `BlockedCells`·`TryGetBlockedCell`은 80의 옛 공개 API를 지키려고 남긴 것이라, 새 사건에는 같은 값의 입구를 셋 두지 않았다.
2. Ta.1: `SoundWaveStopCells`에 `FitsIn(reservation)`(다른 예약으로 만든 값 거르기 — 79·예보 생성자·경고 표시가 씀)과 `SameCells`(79 검증·표시의 바뀜 거르기)를 더했다. `Of`는 예외에 적을 인자 이름을 받는다(80 생성자 문구 그대로).
3. Ta.4: 충격 검증 `ValidateEvidence`의 대조 줄은 그대로 두었다. `impact.BlockedCells`가 이제 `Stops.Cells`라 같은 대조다.
4. TP-8: 조회 객체의 `Clear`는 요청과 사실 정체성만 비우고 표시는 건드리지 않는다(지우는 계약이 없음). 결과 재생 중에는 걸린 요청만 비우고 "답 받음"은 둔다(같은 판이면 다시 묻지 않음). 표현 정리(`CancelPresentation`)에도 `Clear` 한 줄을 넣었다.
5. TP-3: 예보 답 `Matches`는 조회 판 0을 거른다(행동 가능 답의 `SourceRevision != 0`과 같은 규칙).
6. 경고 표시 `ShowWave`·`SetWaveStops`는 멈춘 칸이 예약 열 밖이면 예외다(Core 값이 늘 맞으므로 닿지 않는 갈래).

**확인할 것 (Ua·Ub·Uc 한 번에)**
1. 컴파일, 콘솔에 "음파 게시 근거"·"음파 예보의 종류" 예외가 없다.
2. 벽·잔해가 있는 열은 예고 순간부터 그 칸 앞에서 경고가 끝난다. 충격 바람·피격·밀림·잔해 제거는 지금과 같다.
3. 멈춘 칸과 그 너머를 호버하면 음파 설명이 없다. 막는 것이 없는 열은 지금처럼 열 전체다.
4. 플레이어가 예고 열의 잔해를 부수면 결과 뒤 그 열 경고가 판 끝까지 늘어난다. 기둥 잔해 벽이 생기면 줄어든다.
5. 적 턴 내내 마지막 모양이 유지된다(깜빡임 없음). 정산 뒤 경고가 꺼진다.
6. 이동 범위·HUD 행동 아이콘·포효 예고가 눈에 띄게 늦어지지 않는다.
7. 실행 확인 대상 시험(§1)
   - 손으로 만든 79를 공개 검증에 넣는 시험은 벽·잔해가 있는 판이면 새 대조("예고의 멈춘 칸")에서 실패할 수 있다.
   - 실패하면 천명님 시험이라 고치기 전에 여쭙는다.

**Unity 확인:** 사용자 "확인했음"(2026-11-27). 위 1~6은 문제 없음으로 받았다. 7(시험 실행)은 결과를 따로 받지 않았다.

### 6.2 WB-d 문서·공유·검토 (2026-11-27, 사용자 "확인했음, WB-d 진행")

- Td.1: 1장 보스 설계 §3 Q-SW1 줄·§7.10 끝 줄에 대신함 표시.
- Td.2: 폴더 배치 안내 머리 갱신 줄, §2 규칙 줄 "배경 조회 답이 늘 보이는 표시를 바꿀 때".
- Td.3: 공유 셋(모두 미전달).
  - 민형님 Factory 공유 §66.
  - 호진님 구조 공유 §24. blame 결과, 환경 설명 생성자의 영혼 인자 줄이 호진님 줄이라 다시 묶인 것을 알린다.
  - Core 전달 문서 §86 끝. 천명님 View 줄 셋(경고 표시 계약·경고 표시 본문·처리기 칸 판정)을 적었다.
- Td.4: 설계 §8 구현 메모.
- Td.5: 묶음 끝 검토는 §6.3.

### 6.3 묶음 끝 검토 (2026-11-27, 새 에이전트 하나, 읽기 전용, WB-a~WB-c 코드 기준 — §6.4 변경 전)

- 컴파일 오류 후보는 없다. `Capture` 나누기는 예전 훑기와 같은 결과다. 79 공개 검증과 어긋날 경로도 없다(`Reconcile`은 이동 되돌리기 기록만 바꿈).
- 7기준 약 8.3: SSOT 8.5, SOLID 8.0, FW 9.0, 독립성 8.0, 캡슐화 8.5, C#/Unity 8.5, If/Tick 7.5.
- **M1(중간, 결함):** 호버 설명 캐시(`CombatEnvironmentHover.cs:153`, 열쇠 = 상태 참조·칸·결과 번호)가 예보 답을 모른다.
  - 결과 끝 `Render` 뒤 같은 Tick에 호버가 예보 동기화보다 먼저 돈다. 그래서 옛 멈춘 칸으로 캐시한다.
  - 다음 프레임 `SetWaveStops`로 경고가 바뀌어도, 포인터가 멈춰 있으면 호버는 옛 값 그대로다.
- **L1:** 표시가 무시한 답(`SetWaveStops`가 조용히 돌아감)도 조회 객체는 "답 받음"으로 센다. 지금 흐름에서는 닿지 않는다.
- **L2:** 예고 큐 자리 `TryGetWaveTopCell`이 멈춘 칸을 모른다. §6.4에서 시작 줄과 함께 고쳤다.
- **L3:** 판이 바뀔 때마다 다시 묻는다. 벽·잔해가 그대로인 결과에도 묻고, 79 직후에도 묻는다. HUD 조회가 그만큼 늦다.
- **L4:** "멈춘 칸과 그 아래 제외" 규칙이 Core·View 두 곳에 있다. §6.4에서 `SoundWaveStopCells.Reaches` 하나로 View 쪽을 모았다. Core 훑기는 값을 만드는 쪽이라 자기 고리를 둔다.
- 반영 여부(M1·L1·L3)는 사용자 결정 대기.

### 6.4 확성기 뒤편 제외 — Core 시작 줄을 보스 기준으로 (2026-11-27, 사용자 "확성기 뒤편도 범위 안 뜨게" → "Core 규칙을 보스 기준으로", 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

설계 WB8.

- Core: `SoundWaveStops.StartRowOf`(보스 맨 아랫줄 − 1, 보스가 필드에 없으면 −1), `TryFind`가 시작 줄부터, `Of`가 캐릭터를 받음. `SoundWaveImpact.Capture`가 시작 줄부터 훑고 충격 사건에 싣고, 검증이 시작 줄까지 대조.
- 시작 줄을 함께 받는 곳:
  - 80 생성자 끝 선택 인자 `startRow`.
  - 예고 `Reserve`(`world.Characters`)와 그 공개 검증(게시 캐릭터).
  - 예보(`input.Characters`).
- 값: `SoundWaveStopCells`에 `StartRow`(null = 모름)·`Reaches(cell)`. 검사에 "멈춘 칸이 시작 줄보다 위", 비교 `SameCells`에 시작 줄.
- View: `WaveCells`·`IsWaveCell`·`TryGetWaveTopCell`이 `Reaches`를 부른다. 예고 큐도 확성기 뒤편에 안 나온다. 따로 두던 `StopRowOf`는 지웠다.
- 기존 시험: `SoundWaveImpactTests`는 보스가 (2~4, 9~11)이고 유닛·벽·잔해가 모두 8줄 이하라 결과가 같을 것으로 본다. 다른 음파 시험(§1 목록)은 보스 옆·위에 아군을 둔 사례가 있으면 실행에서 바뀔 수 있다. 바뀌면 고치기 전에 여쭙는다.
- 남긴 것: 열 고르기 `SoundWaveWarning.Select`는 그대로다(보스 옆 아군도 열 후보를 만듦). 천명님 확인 대상이다.

## 7. 포효로 넓히기 Task 계획 (WR-a~WR-d)

- 설계: 설계 §9 WR1~WR7.
- 결정: 사용자 "권장안대로 계획"(2026-11-27) = Q-WR1~Q-WR5 모두 A.
- 상태: **WR-a~WR-d 완료**(2026-11-27). WR-a~WR-c 코드는 사용자 "WR-c View까지 진행해"(§7.5), WR-d와 검토 반영은 사용자 "확인 후 WR-d 진행" → "검토 결과 나오면 권장대로 반영해"(§7.6·§7.7). 컴파일 미확인, 새 시험 없음, 시험 변경 없음. 아래 TP-W1~TP-W14는 확인 대상이다.
- 진행 규칙은 §1과 같다. MSBuild를 돌리지 않고, 새 시험을 쓰지 않으며, Phase마다 멈추고 보고한다.

### 7.1 계획에서 정한 것 (TP-W)

| # | 정한 것 | 이유·설계와 다른 점 |
|---|---|---|
| TP-W1 | 새 이름(파일 이름 바꾸기는 `.meta`도 함께 옮겨 GUID 유지 — 새 파일이라 `git mv` 대상 아님):<br>값 `SoundWaveStopCells` → `Contracts/Combat/Stage1PatternReach`(멤버 `None`·`StartRow`·`StopCells`·`TryGetStop`·`Reaches`·`FitsIn(columns)`·`SameValues`·`Of(columns, startRow, stops)`)<br>훑기 `SoundWaveStops` → `Application/Combat/Stage1PatternShadow`<br>답 `SoundWaveForecastResult` → `Contracts/Results/Stage1BossForecastResult`<br>종류 18 `SoundWaveForecast` → `Stage1BossForecast`(요청·답 칸·계산 입구·Buffer 검사 문구 같이)<br>계약 `ICombatSoundWaveForecastFeedback` → `ICombatStage1BossForecastFeedback`, `ICombatSoundWaveStops` → `ICombatStage1BossReach`<br>조회 `CombatSoundWaveForecastTracker` → `CombatStage1BossForecastTracker`, 정책 `CanQueryStage1BossForecast` | 설계 WR3 "이름은 계획에서 확정". 음파 전용 이름을 1장 보스 패턴 이름으로 넓힌다. |
| TP-W2 | 사건 속성 이름은 `Reach`다(79·80의 `Stops`도 `Reach`로). 80의 옛 공개 `BlockedCells`·`TryGetBlockedCell`은 그대로 두고 위임한다. 84·85에는 끝 선택 인자 `reach`를 둔다. | 이름 하나로 통일. 80 공개 API를 지킴(§6.1 계획과 다른 점 1과 같은 까닭) |
| TP-W3 | 포효 훑기는 열마다 **그 열의 가장 아래 부채꼴 칸까지만** 내려간다. 음파는 0줄까지다. | **설계에 없던 것.** 포효는 깊이가 있어, 부채꼴 아래 먼 곳의 잔해가 "막은 잔해"로 지워지면 안 됨 |
| TP-W4 | `Stage1RoarReservation`에 읽기 속성 `Columns`(부채꼴 칸의 열, 오름차순, 생성자에서 한 번)를 더한다. | 포효 사건 생성자·값 검사·훑기가 같은 열 목록을 쓰게(천명님 파일 한 줄 — Core 전달 기록) |
| TP-W5 | 포효 대상 = 닿는 부채꼴 칸에 걸친 살아 있는 아군, 맞은 칸 = 그 유닛 점유 칸 중 첫 닿는 칸(지금 `OccupiedCells.First(shape.Contains)`와 같은 순서) | 설계 WR1 |
| TP-W6 | 지우는 잔해 = 열을 막은 잔해 + 밀림을 버틴 잔해(`CleanupIds` 바꿈, 검증도 같은 함수) | 설계 WR2·Q-WR2 A |
| TP-W7 | 84의 닿는 범위는 `Reserve`가 턴 시작 정산 상태(`final`)·투영 캐릭터(`Project(started)`)로 만든다. 검증은 `Project(transition)` 캐릭터로 다시 만든다. | 음파 79(TP-5)와 같은 꼴 |
| TP-W8 | 85의 닿는 범위는 `Resolve`가 충격 입력 상태·캐릭터로 만든다. `ValidateImpact`가 다시 만들어 대조하고, 대상·이동 대조도 닿는 칸 기준이다. | 음파 80과 같은 꼴 |
| TP-W9 | 예보 답 하나에 음파·포효 둘(예약·닿는 범위 각각). 예약이 없는 쪽은 `Empty` + `None`. 조회 객체는 둘 중 하나라도 활성이면 묻는다. 사실 정체성 = (전투, 판, 음파 예약, 포효 예약). | 설계 WR3 — 슬롯 요청 하나 |
| TP-W10 | 경고 표시가 포효의 (예약, 닿는 범위)도 기억한다. 입구 `SetRoarReach`, 읽기 `RoarReachFor`. 방향 표지 자리(`RoarTopRow`)는 그대로 예약 모양이다. | 설계 WR5 |
| TP-W11 | **M1 고침:** 경고 표시가 기억한 닿는 범위가 바뀔 때마다 오르는 판 번호 `Version`을 `ICombatStage1BossReach`로 내놓는다. 환경 설명(`CombatEnvironmentText`)이 그 값을 `ReachVersion`으로 넘기고, 호버(`CombatEnvironmentHover`)가 캐시 열쇠(상태·칸·결과 번호)에 더한다. | 검토 M1·Q-WR5 A |
| TP-W12 | **L1 고침:** `SetWaveReach`·`SetRoarReach`가 받았는지를 bool로 돌려준다. 조회 객체는 받지 않은 답을 들고 있다가, 같은 정체성인 동안 매 Tick 다시 건넨다(Core에 다시 묻지 않음). | 검토 L1·Q-WR5 A. 검토 제안("받았을 때만 답 받음")을 그대로 하면 표시가 준비될 때까지 매 Tick 다시 물어 슬롯을 씀 |
| TP-W13 | 입력 분배가 Buffer `Current.SoundWave`·`Current.Stage1Pattern?.Roar`를 읽어 넘긴다. | TP-10과 같은 꼴 |
| TP-W14 | 공유 번호: Core 전달 문서 §5.121·§87(규칙 변경 확인), 민형님 Factory 공유 §66은 미전달이라 그 절을 새 이름으로 고친다. 호진님 구조 공유 §24도 이름만 고친다. | 2026-11-27 기준 마지막 번호 §5.120·§86 |

### 7.2 Phase와 Task

**WR-a 이름 넓히기 (음파 동작 같음, 화면 변화 없음)**

| Task | 할 일 |
|---|---|
| Wa.1 | 파일 이름 바꾸기 여섯(`.cs` + `.meta`), TP-W1. 클래스·네임스페이스 안 이름·주석을 바꾼다. |
| Wa.2 | 값 `Stage1PatternReach`: 예약 대신 열 목록(`IReadOnlyCollection<int>`)을 받는 `Of`·`FitsIn`. 음파 쪽 부르는 곳은 `reservation.Columns`를 넘긴다. |
| Wa.3 | 79·80 속성 `Stops` → `Reach`. 부르는 곳(Core 검증 둘, View 처리기·표시)을 맞춘다. |
| Wa.4 | 미리보기 종류·요청·답 칸·계산 입구·서비스·Buffer 검사·국면 표·정책 이름(TP-W1). 답은 아직 음파만 채운다(포효 칸은 WR-b). |
| Wa.5 | View 계약·조회 객체·묶음 속성·연결 입력 묶음·입력 분배·Factory 두 줄 이름. |

**Wa 확인:** 컴파일, 음파 경고·호버·충격이 WB8까지의 모습 그대로.

**WR-b Core 포효**

| Task | 할 일 |
|---|---|
| Wb.1 | `Stage1RoarReservation.Columns`(TP-W4). |
| Wb.2 | `Stage1PatternShadow`: 열 하나의 멈춤 찾기에 아래 끝 줄 인자(음파 0, 포효 = 그 열의 가장 아래 부채꼴 칸, TP-W3). 예약별 입구 둘 `WaveReach`·`RoarReach`(+ 막은 잔해를 돌려주는 꼴). |
| Wb.3 | `Stage1Roar.Resolve`: 대상·맞은 칸(TP-W5), `CleanupIds`(TP-W6), 85에 `reach`(TP-W8). |
| Wb.4 | `Stage1Roar.Reserve`: 84에 `reach`(TP-W7). 84·85 생성자 끝 선택 인자·`Reach` 속성(값이 예약 열 안인지 검사). |
| Wb.5 | `ValidateWarning`·`ValidateImpact`: 다시 만들어 대조, 대상·잔해·이동 대조를 닿는 칸으로. |
| Wb.6 | 예보 답에 포효 예약·닿는 범위(`state.Stage1Pattern?.Roar`). Buffer 검사는 그대로(도장만 봄). |
| Wb.7 | Core 전달 문서 §5.121·§87(규칙 변경·질문: 부채꼴 밖 벽이 막는 것, 그림자 속 잔해 남김, 방향 고르기 그대로), 제목 갱신. |

**Wb 확인:** 컴파일, 포효 충격에서 벽·잔해 뒤 아군이 안 맞고 막은 잔해만 지워지는지(경고는 아직 부채꼴 전체 — WR-c 몫), 콘솔 예외 없음.

**WR-c View 포효 + M1·L1**

| Task | 할 일 |
|---|---|
| Wc.1 | 칸 규칙: `IsRoarCell(reservation, reach, cell)`, 포효 경고 칸 펼치기 `RoarCells(reservation, reach, into)`(부채꼴 칸 중 `Reaches`). |
| Wc.2 | 경고 표시: 포효 (예약, 닿는 범위) 기억·`ShowRoar(…, reach, …)`·`SetRoarReach`·`RoarReachFor`·`Render`의 같은 예약 판단·`ClearRoar`·`Clear`(TP-W10). `ICombatStage1BossField.ShowRoar` 서명. |
| Wc.3 | 처리기: 84가 `warning.Reach`를 넘기고, 85 충격 모양 칸이 닿는 칸. |
| Wc.4 | 호버: 포효 칸 판정이 `RoarReachFor`. M1 — 판 번호 `Version`·`ReachVersion`·호버 캐시 열쇠(TP-W11). |
| Wc.5 | 조회 객체: 정체성에 포효 예약, 답의 두 칸을 넘기기, L1 — 받지 않은 답 다시 건네기(TP-W12). 입력 분배가 포효 예약도 넘김(TP-W13). |

**Wc 확인:**
1. 컴파일
2. 포효 예고 순간부터 벽·잔해 칸과 그 아래 부채꼴 칸이 경고에서 빠진다.
3. 잔해를 부수면 결과 뒤 늘어난다.
4. 호버가 포인터를 움직이지 않아도 경고와 같은 칸을 설명한다(음파·포효 모두).
5. 방향 표지는 지금 자리 그대로다.

**WR-d 문서·공유·검토**
- 1장 보스 설계 §2 SW2 "포효: `Roar.Cells`를 그대로 칠합니다"에 대신함 표시.
- 폴더 안내의 새 이름·§2 규칙 줄 이름 고침.
- 공유: 민형님 Factory §66·호진님 구조 §24 이름 고침(미전달). Core 전달 문서는 Wb.7.
- 설계 §9 구현 메모, 이 계획 실행 기록.
- 묶음 끝 검토 하나(새 에이전트).

### 7.3 커밋 묶음 (사용자)

- 음파 WB-a~WB8과 이 묶음은 같은 파일을 많이 고친다. 이미 커밋 전이므로 한 커밋으로 묶어도 된다.
- 나눈다면 WR-a는 WB 묶음과 같은 커밋이어야 한다. 이름만 바뀌므로 따로 두면 중간 판이 생긴다.
- WR-b(Core 규칙)와 WR-c(View)는 한 커밋으로 묶는다. WR-b만 있으면 경고가 실제와 다르다.
- 바뀐 이름 파일의 `.meta`를 함께 넣는다.

### 7.4 남기는 위험

- 포효 그림자에서 부채꼴 밖 칸의 벽도 막는다(Q-WR1 A). 비스듬한 부채꼴에서 보스 바로 아래 옆 칸의 벽이 바깥 열 전체를 가릴 수 있다. 천명님·기획 확인 대상이다.
- 기존 시험 `Stage1RoarTests.DebrisHoldsAllPushesAndOnlyInFanOrUsedPiecesAreCleared`는 결과가 같을 것으로 본다(부채꼴 안 잔해 (3,5)가 그 열의 막은 잔해라 지워짐). 하지만 시험 이름의 규칙("부채꼴 안 잔해는 지움")은 바뀐다. 실행에서 다르면 고치기 전에 여쭙는다(천명님 시험).
- 실행 확인 대상 시험: `Stage1RoarTests`, `Stage1BossInspectionTests`, `Stage1BossPatternCycleTests`, `UnitInspectionPublicationTests`, `CombatChangeEvidenceCoverageTests`, `TurnEndTerrainForecastTests`, 그리고 §1의 음파 시험.

### 7.5 실행 기록 — WR-a~WR-c (2026-11-27, 사용자 "WR-c View까지 진행해", 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

TP-W1~TP-W14 그대로 진행했다. Phase를 이어서 했고, Unity 확인(Wa·Wb·Wc)은 사용자가 한 번에 한다.

**바꾼 파일**

- 이름 바꾼 새 파일 여섯(`.cs` + `.meta` 함께 옮김, GUID 그대로, 모두 커밋 전이라 이력 없음)
  - Core: `Contracts/Combat/Stage1PatternReach.cs`, `Application/Combat/Stage1PatternShadow.cs`, `Contracts/Results/Stage1BossForecastResult.cs`
  - View: `Input/Contracts/ICombatStage1BossForecastFeedback.cs`, `Input/Contracts/ICombatStage1BossReach.cs`, `Input/Interaction/CombatStage1BossForecastTracker.cs`
- Core(천명님 줄, Core 전달 문서 §5.121·§87): `Stage1RoarReservation`(`Columns`), `Stage1RoarEvents`(84·85 `Reach`), `Stage1Roar`(`Reserve`·`Resolve`·`CleanupIds`·두 검증), 79·80 사건, `SoundWaveImpact`·`SoundWaveWarning`·`SoundWavePublicationPolicy`, `CombatPreviewResult`, `CombatCommandCalculator`, `CombatPreviewService`
- Buffer: `CombatViewPreviewKind`(`Stage1BossForecast = 18`), `CombatViewPreview`(요청), `BattleTransactions`(게시 검사)
- View: `CombatStage1BossCells`(포효 칸 규칙 둘), `ICombatStage1BossField`(`ShowRoar` 서명), `FieldStage1BossPresenter`(포효 기억·판 번호), `CombatStage1BossEventHandler`(84·85), `CombatEnvironmentText`·`CombatEnvironmentHover`(포효 칸 판정·M1), `CombatInputFeedback`·`CombatInputPolicy`·`CombatSceneInput`·`CombatSceneInputDriver`(이름·포효 예약 넘기기)
- Factory(민형님 공유 대상, 공유는 WR-d): `CombatSceneInputFactory` 두 줄(호버 인자 `feedback.Stage1BossReach`, 조회 객체 생성).

**계획과 다른 점**

1. 값의 열 목록 인자는 `IReadOnlyCollection<int>`가 아니라 `IReadOnlyList<int>`다(Wa.2). 두 예약의 `Columns`가 목록이라 그대로 넘긴다.
2. 포효 방향 표지는 예약이 활성이면 닿는 칸이 하나도 없어도 보인다(예전에는 칠할 칸이 없으면 숨김). TP-W10 "방향 표지 자리는 예약 모양 그대로"에 맞춘 것이다. 부채꼴 자체가 비면 지금처럼 숨긴다.
3. 조회 객체는 받지 않은 답을 결과 재생 중에는 건네지 않는다(재생이 끝난 뒤 같은 정체성이면 건넴). 재생 중에는 경고 표시가 사건 순간 값을 보여 주므로, 지난 판의 답이 끼지 않게 한 것이다.
4. 예약이 없는 쪽(음파만 있거나 포효만 있는 판)은 건네지 않고 받은 것으로 친다. 그렇지 않으면 경고 표시가 늘 false를 돌려줘 매 Tick 다시 건넨다.
5. 판 번호는 기억한 예약 또는 닿는 범위가 바뀔 때만 오른다(같은 값으로 다시 맞추는 결과 끝 `Render`는 올리지 않음).

**같이 고친 것**

- 앞서 sed로 고친 Core·Buffer 파일 열 개가 LF로 바뀌어 있어 CRLF로 되돌렸다(내용 무변경). 새로 쓴 `.cs`도 CRLF로 맞췄다.

**기존 시험**

- 컴파일: 79·80·84를 직접 만드는 시험(`CombatChangeEvidenceCoverageTests`·`SoundWavePublicationTests`)은 끝 선택 인자라 그대로 컴파일된다. 바뀐 View 입구(`ShowRoar`·칸 규칙·조회 객체)를 부르는 시험은 없다.
- 실행 확인 대상: §7.4 목록. 실패하면 고치기 전에 여쭙는다.

**Unity 확인 (사용자)**

1. 컴파일.
2. 음파: 경고·호버·충격·확성기가 WB8까지와 같다(이름만 바뀜).
3. 포효 예고 순간부터 벽·잔해 칸과 그 아래 부채꼴 칸이 경고에서 빠진다. 방향 표지 자리는 그대로다.
4. 포효 충격: 벽·잔해 뒤 아군이 맞지 않고 밀리지 않는다. 막은 잔해만 지워지고 그림자 속 잔해는 남는다.
5. 예고 뒤 잔해를 부수면 결과 뒤 포효·음파 경고가 늘어난다(예보 답).
6. 호버: 포인터를 움직이지 않아도 경고와 같은 칸을 설명한다(음파·포효, 검토 M1). 막힌 칸에서는 패턴 설명이 없다.
7. 콘솔에 예외가 없다(특히 79·84 검증 "시작 줄·멈춘 칸" 문구).

**남은 것**: WR-d(1장 보스 설계 SW2 대신함 표시, 폴더 안내 이름, 공유 §66·§24 이름 고침, 설계 §9 구현 메모, 묶음 끝 검토), 사용자 Unity 확인, 커밋(§7.3).

### 7.6 WR-d 문서·공유·묶음 끝 검토 (2026-11-27, 사용자 "확인 후 WR-d 진행")

- 1장 보스 설계 §2 SW2: 음파 줄·포효 줄에 대신함 표시 둘.
- 폴더 배치 안내: 머리에 WR 갱신 줄(새 이름 셋·칸 규칙 인자), §2 규칙 줄 "배경 조회 답이 늘 보이는 표시를 바꿀 때"의 이름·예시(받지 않은 답 다시 건넴·판 번호).
- 공유(모두 미전달): 민형님 Factory 공유 §66·호진님 구조 공유 §24의 이름 고침. blame으로 다시 셈 — 포효 View 줄(경고 표시·처리기·필드 입구)은 모두 용근 줄, 환경 설명의 포효 칸 판정 줄은 호진님 줄(`915977352`)이라 §24에 적음. Core 전달 문서 §87의 "천명님 View 줄" 목록은 그래서 비움.
- 설계 §9.5 구현 메모.
- 묶음 끝 검토(새 에이전트 하나, 읽기 전용): 약 8.4(SSOT 8.5·SOLID 8.0·FW 9.5·독립성 8.0·캡슐화 8.5·C#/Unity 8.5·If/Tick 8.0). 컴파일 오류 후보 0(옛 이름·생성자 인자·인터페이스 구현·어셈블리 경계·종류 18의 갈래 대조), 높음·중간 0, 낮음 6.
  - L1 음파 충격 `Capture`와 `WaveReach`가 열마다 훑는 짜임 두 벌.
  - L2 닿는 부채꼴 칸 펼치기가 Core·View 한 줄씩(그대로 둬도 됨).
  - L3 처리기 바람 끝 자리가 옛 입구 `TryGetBlockedCell`을 부름.
  - L4 경고 표시가 음파·포효마다 같은 꼴의 묶음을 두 번 가짐.
  - L5 표시 입구의 닿지 않는 `FitsIn` 검사 넷(방어용, 받아들일 수 있음).
  - L6(추정) 부채꼴 밖 잔해가 지워질 수 있음 — 결정 다시 보기 2와 같음.
  - 결정 다시 보기 셋: 보스 잔해가 늘 그림자를 만듦, 부채꼴 밖 잔해 제거, 포효 예고 큐 자리.
  - 실행에서 바뀔 수 있는 시험: `Stage1RoarTests.DebrisHoldsAllPushesAndOnlyInFanOrUsedPiecesAreCleared`(손 계산으로 통과, 이름의 규칙은 틀림), `Stage1BossPatternCycleTests.CrossingBothThresholdsResolvesWaveThenStompThenOneRoar`·`UnitInspectionPublicationTests.InspectionsFollowCommittedWaveStompAndRoarAcrossRevisions`(추정 통과).

### 7.7 검토 반영 (2026-11-27, 사용자 "검토 결과 나오면 권장대로 반영해", 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

- **L1 반영(Core, 천명님 줄):** `Stage1PatternShadow.WaveReach`에 막은 잔해 목록 선택 인자(`RoarReach`와 같은 꼴). `SoundWaveImpact.Capture`는 열마다 멈춘 칸을 직접 찾던 고리를 걷고, 그 닿는 범위의 `Reaches`로 대상을 모은다(`out` 값이 멈춘 칸·시작 줄 둘 → 닿는 범위 하나). 대상 차례·막은 잔해 차례·80 값은 그대로다(같은 예약 열 차례, 같은 판정). 충격 검증도 같은 값과 대조한다.
- **L3 반영(View):** 처리기 바람 끝 자리가 `wave.Reach.TryGetStop`. 80의 옛 공개 입구 `BlockedCells`·`TryGetBlockedCell`은 남김(TP-W2, `SoundWaveImpactTests`가 씀 — 검토의 "시험에도 없음"은 틀림).
- **L4 반영(View):** 새 `Display/Map/Stage1BossReachMemory.cs`(+ `.meta`, 직접 만든 GUID) — 경고 하나의 (예약, 닿는 범위, 격자) 기억과 "그림·받기·잊기"(바뀌었는지를 돌려줌). 경고 표시는 음파·포효마다 하나씩 갖고 판 번호만 합쳐 올린다. 음파 칠하기는 격자를 인자로 받는다(예약이 없을 때 기억의 격자가 비므로). 경고 표시 342 → 304줄.
- **그대로:** L2(검토가 그대로 둬도 된다고 함 — 판정은 `Reaches` 하나), L5(방어용 검사, 검토가 받아들일 수 있다고 함).
- **결정이 필요해 코드는 고치지 않음:** L6·결정 다시 보기 셋 → Core 전달 문서 §87 질문 4~6(천명님·기획). 바꾸려면 Q-WR1·Q-WR2·TP-W10을 다시 정해야 한다.
- 확인할 것(사용자 Unity): §7.5 목록 다시 — 특히 음파 충격 대상(벽·잔해 뒤·보스 옆 칸 안 맞음)과 바람 끝 자리가 그대로인지, 포효·음파 경고가 예보 답으로 바뀌는지.
