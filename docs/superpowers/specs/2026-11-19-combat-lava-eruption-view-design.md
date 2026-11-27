# 전투 용암 분출 View 대응 설계 (초안)

- 날짜: 2026-11-19
- 상태: **결정 완료(2026-11-19 사용자 "Q-LE1 : 피격 받는 유닛들 동시에 / Q-LE7는 어차피 코어 측 처리아님? / 나머지는 권장안대로" = Q-LE1 B·Q-LE2~Q-LE6 A·Q-LE7은 Core 사실대로 — §3.1).** 코드·에셋 변경 없음. Task 계획 [lava-eruption-view-plan](../plans/2026-11-19-combat-lava-eruption-view-plan.md) 작성. **LE-a~LE-c 코드·에셋 완료(2026-11-19, 컴파일 미확인, 계획 §4.1).**
- 요청: 사용자 "기믹 : 용암 분출, 코어 상 구현내용 확인해봐" → "설계 진행"
- Core 원본: 천명님 [Core → View 인계](../handoffs/2026-11-18-meteor-lava-chain-lava-eruption-core-view-handoff.md) §1·§4·§6~§8, 코드 `Application/Combat/StageGimmicks/LavaEruptionGimmickRule.cs`, 계약 `Contracts/Combat/LavaEruptionGimmickEvents.cs`·`LavaEruptionGimmickState.cs`·`Contracts/CombatEffects/LavaEruptionAttackStatus.cs`
- 기준 구조: 메테오([meteor-view-design](2026-11-19-combat-meteor-view-design.md), 경고 → 발동, 같은 기믹 상태 읽기), 걸음 모양([step-motion-style-design](2026-10-28-combat-step-motion-style-design.md), 이동 종류마다 모양), 플랫폼 프레임 소속([pillar-platform-view-design](2026-11-18-combat-pillar-platform-view-design.md) PP5, 결과 시작에 사건 소속을 해석)

## 1. 확인한 사실 (코드 대조)

### 1.1 Core 규칙

| 항목 | 값·규칙 | 원본 |
|---|---|---|
| 시간 단위 | 진영 종료 한 번(플레이어 끝·적 끝을 따로 셈) | 인계 §1 |
| 주기 | 기본 주기 3·선행 2 → 경고 누계 1, 분출 3, 다음 경고 4, 분출 6 … | `Initialize`·`Warn`·`Erupt` |
| 경고 | 십자(중심 + 상하좌우 5칸) 1~3개를 환경 난수로 고름. 서로 안 겹침, 중심은 판 가장자리 줄 밖. 막는 칸 = 살아 있는 구조물·장애물, 일반 진입이 막힌 지형, 기믹 점유, 이동 플랫폼. **유닛 칸은 막지 않음** | `Plan`·`BlockedCells` |
| 자리 모자람 | 최소 개수를 못 놓으면 그 주기 건너뜀(`CycleSkipped`), 다음 경고는 한 주기 뒤 | `Warn` |
| 경고 칸 성질 | 이동·공격을 막지 않음 | 인계 §4 |
| 취소 | 분출 때 막힌 칸이 생긴 십자는 취소, 다른 자리로 다시 고르지 않음 | `Erupt` |
| 대상 | 누구도 움직이기 전에, 남은 십자에 몸이 걸친 필드 생존 유닛(아군·적). 한 유닛은 십자 하나에서만 | `CaptureTargets` |
| 착지 | 대상마다 Core가 난수로 고름. 출발 십자 중심 기준 반경(기본 3) 정사각형 안, 출발 십자 칸·앞 대상 예약 칸 제외, 몸 전체가 설 수 있어야 함. 강제 이동 면역이거나 자리가 없으면 제자리 | `LandingCandidates` |
| 도착 | 지형 진입(낭떠러지 추락·약한 지반) → 칸 효과·도착 효과(지뢰 등) | `ResolveTarget` |
| 손실 | 그 뒤 최대 체력 `maximumHealthLossPercent`%(기본 10)를 직접 깎음. 보호막·피해 배율 없음, 사망·재구성은 보통 규칙 | `ResolveTarget`·`HealthLoss` |
| 공격 배율 | 살아남으면 `LavaEruptionAttack`(버프). 받은 직후 **대기**, 그 유닛 진영의 다음 턴 시작에 **켜짐**, 공격력 `attackMultiplierPercent`%(기본 200), 자기 턴 끝 `attackWindowOwnTurns`(기본 1)번 동안. 다시 받으면 바꿔 씀. `EffectiveAttackPower`에 이미 반영 | `LavaEruptionAttackStatus`·`AppliedStatusRules`·`CombatEffectiveStatsCalculator` |
| 같은 진영 종료 | 메테오 → 분출 → 용암 사슬 순 | 인계 §1 |

### 1.2 사건·상태 계약

- `CombatLavaEruptionEvent`(66 `LavaEruptionAdvanced`) — `Step` Warning·CycleSkipped·Resolved, `Expected`·`Final`(`LavaEruptionGimmickState`), `CancelledCenters`. Warning의 `Final.WarnedCenters`가 새 십자 중심, `WarningCells`가 칸 다섯씩.
- `CombatLavaEruptionActivationEvent`(68) — 분출 시작. `CancelledCenters`·`Targets`(원래 대상 + 출발 중심, ID 순).
- `CombatLavaEruptionLaunchEvent`(67) — 대상마다. `SourceCenter`·`RecipientId`·`From`·`LandingCell`(null = 제자리)·`FinalCell`(도착 효과 뒤, 죽으면 null)·`BeforeLoss`·`FinalHealth`·`HealthLoss`·`AttackStatus`.
- 한 분출의 사건 차례(코드 `Erupt`·`ResolveTarget`):
  `68 Activation` → [대상 1: `67 Launch` → 칸 효과 정리 사건 → `Moved`(Forced, 원인 특성 없음) → 진입·도착 사건(추락·지뢰 등) → 체력 사건(`Damaged`·`Died`·`Reconstructed`) → 버프 상태 사건 `CombatTraitStateEvent`] → [대상 2 …] → `66 Resolved`.
  - `67`은 그 대상의 이동·체력 사건보다 **앞**에 끼워진다(`Events.Insert(eventIndex, launch)`).
  - 착지 `Moved` 하나가 여러 칸을 한 번에 건너뛴다(출발 → 착지).
- Buffer: `CombatStateData.Gimmicks`에 `LavaEruptionGimmickState`(결과 끝 맞추기 원본), `StageGimmicks`에 `LavaEruptionGimmickSpec`(호버 수치).
- 상태 읽기: `CharacterData.StatusEffectSnapshots`의 `LavaEruptionAttackEffectSnapshot.Status`(배율·유지·남은 턴 끝·`IsActive`).

### 1.3 지금 켜면 생기는 일

- 사건 66·67·68은 사건 형식 표에 없어 경고 뒤 건너뜀. 경고 십자도, 분출도 화면에 없음.
- 착지 `Moved`는 지금 밀림(Forced) 걸음으로 재생 — 출발에서 착지까지 여러 칸을 땅 위로 0.2초에 미끄러짐(앞 보고의 "순간 이동처럼"은 틀림, 바로잡음).
- **살아남은 대상이 생기면 HUD가 멈춤:** `LavaEruptionAttack` 표시 변환이 `CombatUnitStatusFactory`에 없어 `[CombatEffectFormatters] 표시 변환이 등록되지 않았습니다`(F1).
- 데이터: `CombatStageData.lavaEruption` 칸이 있는 에셋은 `Test` 하나이고 꺼짐. 아트: 용암·분출 이펙트 없음(Render 이펙트 표에 해당 종류 없음).

## 2. 설계 (LE1~LE8)

### LE1 상태 HUD 먼저 (멈춤 막기)

- 표시 변환 한 줄: `CombatEffectFormatter<LavaEruptionAttackEffectSnapshot>(StatusEffectKey.LavaEruptionAttack, s => s.Status.MultiplierPercent, s => s.Status.RemainingOwnTurnEnds)`(Factory 연결 줄 — 민형님 공유).
- 상태 외형 에셋 `UnitStatusVisual_LavaEruptionAttack`(버프, 임시 아이콘, 설명 틀 `{0}`·`{1}`) + 표 등록.
- 대기·켜짐 구분(Q-LE5 A): 상태 설명 갈래(`CombatStatusDescriptionFormatter`)가 `IsActive`가 거짓이면 "다음 자기 턴부터" 문장을 앞에 붙임. 아이콘은 같음.
- 계획 중 찾음(계획 TP-13): 그 설명 갈래에 분출 버프의 상태 줄·수명 줄(`NextOwnTurnWindow`)·출처 이름 줄이 모두 없어, 표시 변환만 넣으면 아이콘 호버에서 다시 멈춘다. 셋을 함께 넣는다.
- 이 한 묶음만으로 켜도 멈추지 않는다 — 그래서 첫 Phase.

### LE2 값: 새 View DB 표 `LavaEruptionVisual`(설정 하나)

메테오 `MeteorVisual`과 같은 꼴(Q-LE6 A). 칸:

| 묶음 | 칸 |
|---|---|
| 경고 | 표지 프리팹(십자마다 하나, 선택 — 비면 층만), 표지 높이, 경고 큐(`CombatVisualCueInput`, 자리 = 십자 가운데) |
| 분출 | 분출 큐(이펙트·흔들림, 자리 = 남은 십자 가운데), 취소 큐(선택) |
| 발사 | 뛰기 높이·뛰기 시간(LE4의 높은 호), 발사 큐(자리 = 대상 몸, 출발 순간), 착지 큐(착지 순간) |
| 호버 | 표시 이름, 경고 설명 틀(토큰 LE6) |

값 검사는 Data 생성자 한 곳, 부트 DB 생성에서 실패. 코드와 에셋(`DataBaseSO/ViewGroup/LavaEruptionVisual/`·`ViewGroup.asset` 한 줄)은 한 커밋.

### LE3 표시: `Display/Map/FieldLavaEruptionPresenter`

- 경고: 강조 층 `LavaEruptionWarning`(새 층, 테두리·채우기·평소에도 그림, 필드 색 `lavaEruptionWarningColor`) + 십자마다 가운데 표지(Q-LE3 A, 메테오 표지 부품 `FieldCellMarkers.ShowAt` 재사용). 칸 원본은 Core `WarningCells`.
- 결과 끝 `Render(gimmicks, mapper)`가 `LavaEruptionGimmickState`로 다시 맞춘다(재연결·다시 세우기 포함). 사건은 순간에 맞추고 끝에서 Buffer 값이 이김(메테오·낙석과 같은 규칙).
- 필드 창구 `CombatFieldEventPorts`에 좁은 계약 `ICombatLavaEruptionField` 한 칸.

### LE4 발사 움직임: 새 이동 종류 `Launched` (Q-LE2 A)

- 결과 시작 해석 `Playback/Support/CombatLavaEruptionLaunches`(플랫폼 `CombatPlatformFrames`·죽음의 손 `CombatSweepHits`와 같은 꼴): 각 `67`(착지 있음)마다 같은 대상의 바로 뒤 `Moved`(그 대상의 다음 `67`·`66` 전, `Final` 앵커 = `LandingCell`)를 찾아 "발사 걸음"으로 기억. 결과 끝·취소에 비움.
- 이동 종류 판정 원본 `CombatMovementKinds.Of`가 이 해석을 받아 발사 걸음이면 `Launched`(새 값)를 돌려줌. 성질: 스스로 이동 아님(돌지 않음·접촉 Gate 규칙은 밀림과 같음). 적 행동 간격도 같은 판정을 부르므로 한 곳에서 정해짐.
- 모양 표 `CombatStepStyles`에 `Launched` → 뛰기 모양 `CombatHopStepStyle(뛰기 시간, 뛰기 높이)`(값은 LE2). 착지가 보간 끝이라 착지 칸 오브젝트(지뢰 등) 접촉도 지금 걸음 접촉 규칙대로 착지 순간.
- 그래서 걸음 레인·자세·배치·접촉·사실 반영 길을 새로 만들지 않는다. 발사 전용 조각 없음.

### LE5 재생: 사건 형식 표 세 줄 + 처리기 `CombatLavaEruptionEventHandler`

| 사건 | 처리 |
|---|---|
| `66` Warning | 사실 시점에 경고 켜기(`Final`), 경고 큐·소리. 다음 사건을 막지 않음 |
| `66` CycleSkipped | 아무것도 안 함 |
| `66` Resolved | 경고를 `Final`로 맞춤(빈 경고) |
| `68` Activation | 남은 십자마다 분출 큐, 취소 십자는 취소 큐. 경고는 이 순간 모두 끔(Q-LE4 A). 바로 완료 |
| `67` Launch | 발사 큐(대상 몸)·소리를 내고 바로 완료. 착지 있음 → 뒤따르는 `Moved`가 LE4로 높은 호. 착지 없음(`LandingCell` null = Core가 "제자리"로 정함) → 큐만, 움직임 없음(§3.1) |

- `66`·`68`은 주체가 없어 지금 규칙대로 묶음 밖 장벽. `67`의 주체는 대상(`RecipientId`).
- 대상끼리는 **동시에**(Q-LE1 B, LE9): 모든 대상이 함께 뛰어 함께 착지하고, 각자 진입 효과 → 손실 숫자·피격 → 버프 아이콘이 자기 차례로 이어진다. 한 유닛 안의 순서는 지금 규칙(같은 주체는 앞 사건이 끝나야 시작)이 지킨다.
- 손실·사망·재구성·버프 아이콘은 지금 캐릭터 처리기·상태 사건 길 그대로(분출 전용 피격 규칙 없음). **확인 대상:** 근원 없는 환경 손실(`CombatHealthOperationKind.Environment`)이 피격 반응·숫자로 나오는지(낙석과 같은 꼴, 재생으로 확인).
- 착지 큐는 발사 걸음이 끝날 때 — 이동 표시가 그 걸음 끝에 처리기 쪽 큐를 부르는 길이 필요한지, 착지 큐를 없애고 분출 큐·지형 효과로 충분한지 Phase LE-c에서 판단(정하면 계획에 적음).

### LE6 호버 설명

`CombatEnvironmentText`가 메테오 경고 칸과 같은 자리에서 분출 경고 칸 설명을 붙인다. 토큰은 `CombatEnvironmentTokenBindings`에 분출 줄: `{분출까지}`(남은 진영 종료 수 = 상태 `NextBoundaryCount` − 지금 누계), `{피해율}`, `{반경}`, `{배율}`, `{유지}`. 수치는 Core `LavaEruptionGimmickSpec`·상태에서만 읽는다.

### LE7 소리

소리 표 `CombatEventSounds`에 `LavaEruptionWarning`·`LavaEruptionBurst` 두 함수. 맞는 슬롯이 없어 메테오처럼 기존 슬롯을 임시로(경고 = `MineExplosion`, 분출 = `FallStone`) — 사운드 작업자 안내에 새 슬롯 요청 한 줄.

### LE9 동시 발사·피격: 동시 묶음 규칙 하나 (Q-LE1 B)

- 동시 묶음 원본 `CombatConcurrentGroups`에 규칙 하나 `AttachLavaEruptionTargets`(낙석 `AttachRockfallRecipients`와 같은 꼴): 각 `68` 뒤부터 그 분출의 `66` Resolved 전까지, 근원 없는 사건(`67`·캐릭터 사건·상태 사건) 중 주체가 그 분출의 `Targets` 수신자인 것을 분출마다 새 묶음 하나로 둔다. 같은 묶음·다른 주체라 서로 기다리지 않고(지금 `CanOverlap`), 같은 유닛 차례는 그대로.
- 착지 칸은 Core가 예약으로 겹치지 않게 골라서, 함께 날아도 같은 칸에 두 몸이 내리지 않는다.
- 대상이 아닌 사건(지뢰 발동·낭떠러지 추락 기록·다른 근원의 피해 등)은 지금처럼 묶음 밖이거나 다른 묶음이다. 그런 사건이 중간에 끼면 그 사건이 끝날 때까지 뒤 사건이 기다린다(지금 규칙 — 그 지점만 차례 재생). 규칙은 그 사건을 만나도 멈추지 않고 뒤의 대상 사건을 계속 같은 묶음에 넣어, 낀 사건이 끝나면 다시 함께 간다(낙석 규칙은 다른 사건에서 멈춤 — 다른 점).
- Core 순서상 앞 대상의 도착 효과(예: 지뢰 폭발)가 뒤 대상을 친 피해는 뒤 대상의 발사보다 앞이다. 같은 유닛 차례 규칙 덕분에 뒤 대상은 **원래 자리에서 맞고 나서** 날아간다 — Core 사실과 같다.
- 이 규칙은 순서 해석 한 곳이고 처리기·발사 해석(LE4)은 바꾸지 않는다.

### LE10 칸 순차 분출 (2026-11-19 사용자 "용암 분출 연출, 중앙칸 -> 주변 4칸 식으로 순차 실행. 피격 처리도 이 순차에 맞춰줘")

- 분출 큐는 십자 가운데 하나가 아니라 **칸마다**: 터지는 십자마다 가운데 칸에 바로, 주변 4칸에 `armDelaySeconds`(표 칸, 기본 0.25초, 0이면 다섯 칸 함께) 뒤. 십자가 여럿이면 같은 차례의 칸끼리 함께. 칸 순서는 Core `LavaEruptionGimmickState.Cross`(0 = 가운데) 그대로. 취소 큐는 지금처럼 취소된 십자 가운데에 한 번, 소리는 분출 순간 한 번.
- 발사·피격도 이 순서: 대상(67)은 **서 있던 칸이 터지는 순간**에 발사 큐를 내고 완료한다. 몸이 출발 십자의 가운데 칸에 걸쳤으면 바로, 주변 칸에만 걸쳤으면 주변 칸 간격만큼 그 대상의 유닛 실행(기다림 조각)으로 기다린다. 같은 대상의 착지 걸음·진입 효과·손실·버프는 그 뒤로 밀리고(같은 주체 차례 규칙), 다른 대상은 기다리지 않는다(LE9 동시 묶음 그대로).
- 판정 자리: 처리기 `CombatLavaEruptionEventHandler` 하나(분출 칸 큐·발사 시각). 늦춘 곁들임 큐는 순간 큐 내는 곳의 새 입구 `CombatMomentCuePlayback.PlayAccentAfter`(시작 기준 시점을 미루는 `CombatCueAnchors.StartAt`), 칸 자리는 창구 `ICombatLavaEruptionField.CellPose`(옛 `CenterPose`).
- 앞 대상의 도착 효과가 뒤 대상을 친 경우(LE9 마지막 줄)는 그대로 — 뒤 대상은 맞고 나서 자기 칸 차례에 날아간다.

### LE8 연결·범위 밖

- 연결: `ViewTableKey`·`ViewDataBase`·`ViewDataBaseFactory` 한 줄씩, `CombatDisplayTables.LavaEruption`, `CombatSceneDisplayFactory`·`CombatTraitPreviewFactory` 표시 생성 줄, `CombatFieldDisplay` 결과 끝 `Render`, 처리기 표 칸 `LavaEruption`, 상태 표시 변환 한 줄 — Factory·ViewTableKey는 민형님 공유 새 절.
- 범위 밖: Core 예보(다음 경고 전 예고), 이동·공격 미리보기의 "경고 칸으로 들어가면 날아감" 표시, 용암 사슬·백염·꼬리 보스.

## 3. 정할 것

| 번호 | 질문 | 권장 |
|---|---|---|
| Q-LE1 | 대상 여럿을 어떻게 날리나 | **A 사건 순서대로 하나씩**(대상마다 뛰기 → 진입 효과 → 손실 → 다음 대상, 뛰기 0.4초쯤). B 모두 한꺼번에 — 발동 순간 모든 발사 걸음을 미리 찾아 함께 날리고 뒤 사건을 붙잡아야 함. 앞 대상의 도착 효과가 뒤 대상 위치를 바꾸면 어긋남 |
| Q-LE2 | 발사 움직임을 어디서 | **A 걸음 레인의 새 이동 종류 `Launched`(높은 호)** — 레인·접촉·사실 반영을 그대로 씀. B 발사 사건 처리기가 자세를 빌려 직접 날리고 `Moved`는 사실만(플랫폼 꼴) — 착지 접촉을 따로 맞춰야 함 |
| Q-LE3 | 경고 표시 | **A 층(테두리·채우기) + 십자마다 가운데 표지**(표지 프리팹 없으면 층만). B 층만 |
| Q-LE4 | 경고를 언제 끄나 | **A 분출 발동 순간 모두 끄고 남은 십자마다 분출 큐**. B 끝(`Resolved`)까지 남김 — 대상이 다 날아갈 때까지 십자가 보임 |
| Q-LE5 | 버프 대기·켜짐 구분 | **A 설명 문구만**("다음 자기 턴부터"). B 아이콘 흐리게 — GlobalSystem `UnitHUD`(현강님) 변경 필요 |
| Q-LE6 | 값 자리 | **A 새 View DB 표 `LavaEruptionVisual`**(메테오 꼴, 기믹마다 표 하나). B 전투 연출 설정 표에 묶음 |
| Q-LE7 | 착지 자리가 없는 대상 | **A 발사 큐만**(제자리에서 손실·버프). B 제자리 작은 뜀 |

### 3.1 결정 (2026-11-19 사용자)

- **Q-LE1 = B 동시에**("피격 받는 유닛들 동시에") → LE9.
- **Q-LE7 = 질문 아님, Core 사실대로**(사용자 "어차피 코어 측 처리아님?" — 맞음). 착지 자리가 없으면 Core가 `LandingCell` = null로 "제자리"를 정하고 그 자리에서 손실·버프를 준다. View가 정하는 것은 그때 보이는 모습뿐이라 가짜 뜀(B) 없이 발사 큐만 낸다(옛 권장 A와 같음).
- **Q-LE2~Q-LE6 = A**(권장안대로).

## 4. Phase(안)

- **LE-a 상태 HUD·값:** 표시 변환·상태 외형·설명 갈래(LE1), `LavaEruptionVisual` 표 코드·에셋·연결 줄(LE2). 이것만으로 켜도 멈추지 않음(사건은 아직 건너뜀).
- **LE-b 표시:** `FieldLavaEruptionPresenter`·층·색·결과 끝 `Render`(사건 연출 없이 결과 끝에 경고가 나타남).
- **LE-c 재생:** 사건 형식 표 세 줄·처리기·발사 해석·이동 종류 `Launched`·동시 묶음 규칙(LE9)·소리.
- **LE-d 호버·문서:** 설명·토큰, 폴더 배치 안내, 공유(민형님 Factory·호진님 View DB 표·현강님(Q-LE5 B일 때)·사운드 작업자), 묶음 끝 검토.

확인용: 사용자가 `Test` 스테이지의 `lavaEruption.enabled`를 켬(커밋하지 않음). 새 시험은 쓰지 않는다, 전투 View라 MSBuild도 돌리지 않는다 — 컴파일·재생은 Unity에서 사용자가 확인.

## 5. 7기준 미리 보기

- SSOT: 십자·대상·착지·손실·버프 수명은 Core 사실·사건만, View는 그리기만. 이동 종류 판정은 `CombatMovementKinds.Of` 한 곳(발사 해석을 받음), 착지 접촉은 지금 걸음 접촉 규칙 하나.
- SOLID: 값(표)·표시(Presenter)·재생(처리기)·발사 해석 넷, 처리기 표·모양 표·이동 종류에 한 줄씩 더하는 확장.
- FW: 새 표는 기존 View DB 표 등록 꼴, 연결 줄만 Factory.
- 독립성: 분출 값을 바꿔도 메테오·낙석·플랫폼 코드 무변경. 이동 종류에 값이 하나 늘어 `IsSelfDriven`·모양 표·적 행동 간격이 그 값을 알아야 함(빠뜨리면 첫 걸음에서 예외 — 지금 규칙).
