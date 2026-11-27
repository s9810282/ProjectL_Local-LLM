# 전투 분기공 View 대응 설계 (초안)

- 날짜: 2026-11-22
- 상태: **결정 완료(2026-11-22 사용자 "권장안대로" = Q-FM1~Q-FM9 모두 A — §3). P1~P9(§4)는 설계대로 두고 확인 대상으로 남김.** 코드·에셋 변경 없음. Task 계획 [fumarole-view-plan](../plans/2026-11-22-combat-fumarole-view-plan.md).
- 요청: 사용자 "분기공 코어 구현 내용 파악해줘" → "설계 시작"
- Core 원본: 천명님 `f42a0a587`(11-20, 정산·사건 88·Buffer 검증), `12e84e4f6`(11-21, 적 AI 위험 예측 보정). [Core → View 인계](../handoffs/2026-11-20-chapter-terrain-core-view-handoff.md) "Play a Fumarole activation", [Core 계획 Phase 2](../plans/2026-11-19-chapter-2-terrain-core-plan.md). 코드 `Application/Combat/FumaroleSettlement.cs`·`FumarolePublication.cs`·`TurnEndTerrainOccupancy.cs`·`EnvironmentalHealthLoss.cs`, 계약 `Contracts/Combat/CombatFumaroleEvent.cs`·`TurnEndTerrainDefinition.cs`, 호출 자리 `CombatTurnCalculator.ResolveEndBoundary`(`SettleTerrain`).
- 기준 구조:
  - 모래지옥([quicksand-view-design](2026-11-22-combat-quicksand-view-design.md)) — 같은 턴 끝 지형이라 같은 꼴을 씁니다. 지형 외형이 참조하는 연출 설정 SO, 값 묶음이 지형 외형 표에서 읽음(Factory 무변경), 처리기 칸 하나.
  - 낙석·용암 분출·백염의 동시 묶음 규칙(`CombatConcurrentGroups.AttachRockfallRecipients`·`AttachLavaEruptionTargets`·`AttachWhiteFlameRecipients`) — 근원 없는 환경 피해를 여러 대상이 함께 받는 꼴.

## 1. 확인한 사실 (코드 대조)

### 1.1 Core 규칙

| 항목 | 값·규칙 | 원본 |
|---|---|---|
| 언제 | 플레이어 턴 끝(`EndPlayerTurn`)·적 국면 끝(`CompleteEnemyTurn`) 둘 다. 한 라운드에 두 번 터질 수 있음. 턴 끝 경계 안에서 기믹(만료·예약·점유) 뒤, 모래지옥·아이템 앞 | `ResolveEndBoundary`·`SettleTerrain` |
| 대상 | 살아 있는 필드 유닛, 진영 무관. **공개 여부를 보지 않음**(플레이어에게 숨은 분기공도 발동) | `TurnEndTerrainOccupancy.Capture`·`HasTerrain`(관찰자 없음) |
| 차례 | 경계에서 점유를 한 번 잡고 유닛 ID 순. 발동 직전에는 생존만 다시 봄 | `SettleTerrain`·`CurrentOccupant` |
| 몸이 여러 칸 | 밟은 분기공 중 원본 ID가 가장 작은 것 하나. 유닛당 한 번 | `TurnEndTerrainOccupancy.Find` |
| 추첨 | 환경 난수로 세 쌍 중 하나, 같은 확률. 쌍은 정확히 3개(계약이 강제) | `EnvironmentRandom.Choose`·`TurnEndTerrainDefinition.ForFumarole` |
| 기본값 | (체력 10%, 보호막 15%)·(20%, 30%)·(30%, 45%). 발동 직전 최대 체력 기준, 내림 | `TerrainDefinitionDataSO.fumaroleRolls`·`FumaroleRoll` |
| 체력 | `min(현재 체력, 최대 × 비용%)`만큼 **보호막을 거치지 않고** 잃음. 죽을 수 있음. 재구성 특성이면 재구성. 잃으면 물 양동이를 버림 | `EnvironmentalHealthLoss`·`WaterBucketApplication.DiscardAfterHealthLoss` |
| 보호막 | 살아남으면 `최대 × 보호막%`. 출처 `Terrain·Fumarole` 하나에 쌓임(다른 분기공에서 받은 잔량 포함), **만료 없음**(소모될 때까지). 죽으면 0. 비용 0인 추첨(최대 체력이 작을 때)도 보호막은 줌 | `FumaroleSettlement.GrantShield` |
| 손패로 갈 때 | 기존 보호막 규칙 그대로 — 손패·적 대기로 가면 잔량 0(배치 단계 손 회수는 잔량 유지·자격만 끔, Core 전달 문서 §5.73) | `AppliedStatusRules.ClearForReserve` |
| 밟을 때 | 진입을 막지 않음(막는 지형은 벽·낭떠러지뿐). 지나가도 아무 일 없음 | `EnvironmentTerrainRules.BlocksVoluntaryEntry` |
| 게시 검사 | Buffer가 추첨·체력·보호막을 다시 대조하고, 다르면 게시하지 않음 | `FumarolePublication.Validate` |
| 예측 | 적 AI 전용(적이 보는 분기공의 손실 범위 — 최대 100이면 10~30). 플레이어 미리보기 없음 | `TurnEndTerrainForecast.Fumarole` |
| 배치 고정 | 전투 준비 뒤 분기공을 더하거나 뺄 수 없음(공개 범위만 바뀔 수 있음), 같은 원본의 추첨 설정은 바뀌지 않음 | `StaticTerrainFact.SuccessorFailure` |

### 1.2 사건 계약·차례

- `CombatFumaroleEvent`(88 `FumaroleResolved`): `Terrain`(지형 사실 — 원본 ID·칸·공개 범위·추첨 설정), `RecipientId`, `RollIndex`·`Roll`(뽑은 쌍), 난수 전후 값, `BeforeLoss`·`FinalHealth`, `ActualHealthLoss`, `ShieldGranted`.
- 보호막 숫자 잔량은 대상의 `ShieldStatus`(지형 출처)에 있고, 다른 분기공에서 받은 잔량을 포함할 수 있습니다(인계 문서).
- 대상 하나의 차례(`FumaroleSettlement.Resolve`):

```
88
→ [HealthChanged 또는 Died]  (비용 0이면 없음)
   또는 [Reconstructed → 재구성 발동 CombatEffectsEvent]
→ [보호막 CombatTraitStateEvent]  (받은 보호막이 있을 때만)
→ [물 양동이 아이템 사건]  (들고 있었을 때만)
```

- 대상마다 위 차례를 유닛 ID 순으로 반복하고, 그 뒤에 모래지옥 89·90, 아이템, 턴 정리 사건이 옵니다.
- 88은 같은 단계 사건 목록의 맨 앞에 들어갑니다(`projection.Events.Insert(0, activation)`).

### 1.3 지금 켜면 생기는 일

- **보이는 분기공이 하나라도 있으면 멈춤:** `EnvironmentVisualKinds.TerrainKind`(`Display/Map/EnvironmentVisualKinds.cs:19`)에 분기공 줄이 없어 예외(F1). 같은 판정을 거치는 지형 표시·환경 호버도 같습니다(모래지옥 줄만 QS-a에서 넣음).
- 88은 사건 형식 표에 없어 경고 뒤 건너뜁니다.
- 체력 사건은 공격자 없는 보통 피격으로 재생됩니다(유닛 피격 큐·피해 숫자, 맞은 방향 = 지금 회전의 뒤쪽 — `CombatHitDirection` 대체 갈래). 사망·재구성도 지금 길 그대로입니다.
- 보호막 상태 사건은 그 순간 HUD 보호막 아이콘과 보호막 유지 이펙트(`UnitStatusVisual_Shield`의 `whileEffect`)를 켭니다. 상태 설명의 출처 이름 "분기공"은 이미 있습니다(`CombatStatusDescriptionFormatter.cs:125`, 천명님 `9fcd30f4d` — 하드코딩 글자).
- 대상이 여럿이면 피해 근원이 없어 동시 묶음이 생기지 않고 한 명씩 차례로 맞습니다(추정, 낙석 규칙 RP-8과 같은 이유).
- 분출 이펙트는 없습니다. 어느 쌍이 뽑혔는지는 피해 숫자·보호막 잔량으로만 드러납니다.
- 데이터: InGame 지형 정의(`DataBaseSO/InGameGroup/Terrain/Item`)·View 지형 외형(`ViewGroup/TerrainVisual/Item`)·스테이지 배치 모두 분기공 없음 → 운영에서는 닿지 않습니다.

### 1.4 쓸 수 있는 것

- **분출 이펙트:** 민형님 `Render/Effect/EventEffect/Fumarole/Fumarole.prefab`(+ README), Render 이펙트 표 `EffectType.Fumarole = 35`로 등록됨. 루트 = 바닥 중심(위치·회전 0, 크기 1), 파티클 시스템 8개, 레이어 0, **Looping 끔·Play On Awake 켬·Duration 4초**(약 3.5초에 잦아듦). 시간 흐름(README): 균열 0~0.1초, 돌판 0.025초, 압력 기둥 0.105초, 수증기 0.12~0.22초 시작·약 1초 분출. 전투 연결·C# 컴파일은 미확인.
- **바닥에 늘 있는 분기공 외형은 없음.** 이펙트 안의 균열·돌판은 분출 동안만 보입니다. 균열 텍스처 `Resources/VFX/Textures/Crack.png`는 있음.
- **값 자리 꼴:** 모래지옥 설정 SO(`QuicksandPresentationSettingsSO`)를 지형 외형 칸이 참조하고, 사건 연출 값 묶음(`CombatEventPresentationValues.From`)이 지형 외형 표에서 꺼냄 → Factory 무변경.
- **호버 수치:** 토큰 `DescriptionToken<MovementTileFact>.From<StaticTerrainFact>(이름, 값)`이 사실에서 정수를 읽음. 분기공 사실의 `EndOccupancy.FumaroleRolls`는 public이라 비율 여섯을 그대로 꺼낼 수 있습니다(쌍은 늘 3개).
- **보호막 HUD·유지 이펙트:** 지금 길 그대로 됩니다(상태 키당 한 아이콘으로 합침, 출처 목록에 "분기공").

## 2. 설계

### FM1 안전망 — 그려지기만 (화면: 분기공이 보이고 호버 설명이 나옴, 체력·보호막은 지금처럼)

- `EnvironmentVisualKinds.TerrainKind`에 `StaticTerrainKind.Fumarole → TerrainContentKind.Fumarole` 한 줄.
- 새 View 지형 외형 `TerrainVisual_Fumarole`(키 10): 방식 `OnTile`, 프리팹 = 임시 분기공 바닥 판(Q-FM1), 표면 높이 0(유닛을 올리지 않음), 이름 "분기공"·설명 초안(FM7). 지형 외형 표에 등록.
- 환경 설명 토큰 표 `CombatEnvironmentTokenBindings.Terrain`에 분기공 줄(FM7). 전투 진입 때 등록된 외형마다 이 표를 묻으므로, 외형을 등록하면 이 줄이 함께 있어야 합니다(모래지옥 때 찾은 것과 같음).
- 사건 형식 표에 88 한 줄: 이 단계에서는 사실 처리기, 주체 = `RecipientId`, 걸음 접촉 구간을 끊음(`endsStepContacts`). 경고가 없어집니다.

### FM2 연출 값 — 지형 외형이 참조하는 분기공 연출 설정

- 새 View 값 `FumarolePresentationSettingsData`·`SO`(`DataBaseSystem/Data/View/Table/Terrain/Item/`, 모래지옥 설정 옆):
  - 분출 큐 `CombatVisualCueInput` — 새 큐 칸 `CombatCueEvent.Fumarole = 28`. 기준 시점 Start(분출 시작)만, 자리 EventCell(그 대상이 받은 분기공 칸)·SubjectBody(대상 몸), 지연 허용.
  - 피격까지 시간 `hitDelaySeconds` — 분출 시작부터 대상의 체력 사건이 시작할 때까지(초, 0 이상). 기본 0.15(README의 압력 기둥 0.105초·수증기 0.12초 뒤).
  - 분출 소리 프리셋(기본 −1).
  - 값 검사는 기존 `CombatPresentationSettingsData.ValidateSeconds`·`ValidateSoundPreset`·`CombatPresentationCueRules.Require`를 그대로 부름.
- `TerrainVisualDataSO`에 칸 `fumarolePresentation` — 종류가 분기공이면 필수, 아니면 비워야 함(토네이도·모래지옥 칸과 같은 자리에서 검사).
- 기본 에셋 `FumarolePresentation_Default.asset`: 큐 하나(이펙트 `Fumarole`(35)·Start·EventCell·지연 0), 피격까지 0.15초.
- 사건 연출 값 묶음이 지형 외형 표에서 분기공 설정을 꺼냄(모래지옥과 같은 길, Factory 무변경 예상).
- 화면 변화 없음.

### FM3 처리기 — 사건 88

- 새 처리기 칸 `CombatEventHandlerSlot.Fumarole`·새 `Playback/Handlers/CombatFumaroleEventHandler`.
- 88을 시작하면 그 대상의 유닛 실행 하나를 엽니다.
  1. 분출 큐(FM2)를 Start에 붙입니다. 이펙트는 기다리지 않고 4초 뒤 스스로 끝납니다.
  2. 분출 소리를 Start에 냅니다.
  3. 기다림 조각 `hitDelaySeconds`(완료 대상). 끝나면 88을 완료합니다.
- 대상의 다음 사건(체력·재구성)은 주체 막기로 88 완료 뒤에 시작하므로, 분출에 맞춰 맞습니다. 새 순서 규칙은 없습니다.
- 그 분기공이 플레이어에게 숨어 있거나, 대상 표시가 없거나, 필드 밖·죽음이면 연출 없이 바로 완료합니다(P1·P9).

### FM4 피격·사망·재구성

- 지금 캐릭터 처리기 그대로입니다(유닛 피격 큐·피해 숫자·젖힘, 사망 반응, 재구성 RE 길). 새 코드 없음(Q-FM4).
- 비용 0인 추첨은 체력 사건이 없어 분출만 보이고 보호막이 붙습니다(P7).

### FM5 보호막

- 지금 상태 사건 길 그대로입니다. 체력 사건 뒤 상태 사건이 반영되는 순간 HUD 보호막 아이콘·잔량과 보호막 유지 이펙트가 켜집니다(Q-FM5).
- 이미 다른 보호막으로 유지 이펙트가 돌고 있으면 다시 재생하지 않습니다(상태 외형의 다시 재생 계기 규칙 그대로).

### FM6 여러 대상 — 함께 분출

- 같은 턴 끝의 분기공 발동은 함께 시작합니다(Q-FM2).
- 새 동시 묶음 규칙 `CombatConcurrentGroups.AttachFumaroleRecipients`: 88이 이어지는 구간을 한 묶음으로 하고, 묶음에는 각 88과 그 대상의 뒤따르는 사건(체력·재구성·보호막·물 양동이)만 넣습니다. 모래지옥 89, 다른 유닛의 사건, 근원 있는 사건(사망 연쇄 등)을 만나면 멈춥니다(낙석 규칙 꼴).
- 같은 유닛의 순서는 지금 `CanOverlap`이 지킵니다. 정확한 멈춤 조건(특히 뒤 턴 정리 단계의 상태 사건이 묶음에 끼지 않게 하는 것)은 Task 계획에서 정합니다.

### FM7 호버

- 지형 외형의 이름·설명으로 지금 환경 설명 틀이 그대로 보입니다.
- 토큰 여섯 `체력1`~`체력3`·`보호막1`~`보호막3` = Core 사실 `EndOccupancy.FumaroleRolls[i]`의 비율(Q-FM8). View는 비율을 베끼지 않습니다.
- 설명 초안(에셋이 원본, 기획 확인): "턴이 끝날 때 이 칸 위의 유닛은 최대 체력의 {체력1}%·{체력2}%·{체력3}% 중 하나를 잃고, 살아남으면 각각 {보호막1}%·{보호막2}%·{보호막3}%의 보호막을 얻습니다. 보호막은 쌓이고 쓰기 전까지 사라지지 않습니다."
- 다음 턴 끝의 예상 손실 미리보기는 하지 않습니다(Core에 플레이어 시점 조회가 없음, §5).

### FM8 상태 설명 출처 이름

- `CombatStatusDescriptionFormatter`의 하드코딩 "분기공"을 분기공 지형 외형 이름으로 바꿉니다(Q-FM7). 낙석·용암 분출·백염이 자기 외형 이름을 쓰는 것과 같은 꼴이고, 이름의 원본이 외형 한 곳이 됩니다.
- 상태 묶음 생성(`CombatUnitStatusFactory.cs:40`, 우리 줄)이 지형 외형 표에서 분기공 외형을 넘깁니다. 바뀌는 줄은 천명님 `9fcd30f4d` 줄이라 변경 정리를 넘깁니다.

### FM9 소리

- 소리 표 슬롯 하나(분출)는 연결 대기(null)로 두고 프리셋 값은 FM2 설정에서 읽습니다(모래지옥과 같은 꼴). 사운드 작업자 안내에 한 줄.

## 3. 결정할 것

**결정(2026-11-22 사용자 "권장안대로"): 아래 아홉 모두 권장 A.**

| 번호 | 질문 | 안 | 권장 |
|---|---|---|---|
| Q-FM1 | 바닥 외형 아트 | A 임시 프리팹(균열 텍스처 바닥 판, `Prefabs/Default/Environment/`, 낭떠러지 임시 꼴) + 민형님 아트 요청 메모 / B 민형님 아트가 올 때까지 FM1을 미룸(그동안 분기공이 있는 전투는 멈춤) / C 분출 이펙트의 바닥 판 메시·균열 재질을 멈춘 채 씀(파티클 전용 셰이더라 멈춘 모습이 맞을지 불확실) | **A** — 지금 아트로 바로 됨. 프리팹만 바꾸면 되는 자리 |
| Q-FM2 | 여러 대상 | A 같은 턴 끝의 분기공은 함께 분출·함께 맞음(FM6) / B Core 순서대로 한 명씩 | **A** — 용암 분출(Q-LE1 B)·낙석 수신자와 같은 성질이고, 대상이 많아도 턴 끝이 길어지지 않음 |
| Q-FM3 | 분출과 피격 시점 | A 분출 시작 뒤 `hitDelaySeconds`(기본 0.15초) / B 분출 이펙트가 끝날 때(약 1초 분출 뒤) / C 동시 | **A** — 값 하나로 C(0)도 되고, 수증기가 솟는 순간에 맞음 |
| Q-FM4 | 피격 모습 | A 지금 보통 피격(유닛 피격 큐·젖힘) / B 분기공 전용 반응(젖힘 없이 위로 들썩 등 새 조각) | **A** — 다른 환경 피해(용암 분출·낙석)와 같음. 전용 반응은 보고 나서 |
| Q-FM5 | 보호막 받는 순간 | A 지금 HUD·보호막 유지 이펙트만 / B 설정에 "보호막 받음" 큐 칸을 더해 몸에 이펙트 | **A** — 새 코드 없이 됨. 약하면 B를 나중에 |
| Q-FM6 | 연출 값 자리 | A 분기공 지형 외형이 참조하는 설정 SO(모래지옥 꼴) / B 전투 연출 설정 표의 새 묶음 / C 지형 외형 SO에 칸을 바로 | **A** — 지형 종류 하나의 표시 값이 그 외형 한 곳에 모임, Factory·`ViewGroup.asset` 무변경 |
| Q-FM7 | 상태 설명 출처 이름 | A 분기공 지형 외형 이름으로(FM8, 천명님 줄 한 줄·우리 Factory 줄 한 줄) / B 하드코딩 그대로 | **A** — 이름이 외형과 설명 두 곳에 따로 있게 되지 않음 |
| Q-FM8 | 호버 수치 | A 토큰으로 Core 비율을 보임(FM7) / B 고정 문구만 | **A** — 비율을 바꾸면 설명이 따라감 |
| Q-FM9 | 확인용 데이터 | A InGame 지형 정의 `Terrain_Fumarole`(종류 10, 기본 비율)은 Claude가 만들어 커밋, 시험 스테이지 배치는 사용자가 로컬에서 / B 배치까지 Claude가 만들고 커밋 / C 둘 다 사용자 | **A** — 모래지옥 Q-QS7 A와 같음. 정의는 운영에도 필요한 원본, 배치는 아직 운영 결정 전 |

## 4. 설계에서 정한 것 (확인 대상)

- P1 숨은 분기공(플레이어에게 공개되지 않음)에서는 분출 큐·소리·기다림을 내지 않습니다. 피격·보호막은 늘 보입니다(필드 유닛은 공개 사실). 모래지옥 P1과 같음.
- P2 88의 주체는 대상입니다. 행동 시작이 아니라 적 행동 간격을 만들지 않고, 걸음 접촉 구간을 끊습니다.
- P3 분출 자리는 그 대상이 받은 분기공 칸(`Terrain.Cell`) 하나입니다. 몸이 여러 칸이어도 하나입니다.
- P4 분출 이펙트는 기다리지 않고 스스로 끝납니다(약 4초). 결과 취소 때 회수는 지금 이펙트 창구 규칙 그대로입니다.
- P5 분출 이펙트 크기는 프리팹 그대로입니다(칸 크기 맞춤은 프리팹·Unity에서).
- P6 지형 외형의 표면 높이는 0, 챕터 모습 줄은 없습니다(2장 전용).
- P7 비용 0인 추첨도 분출·기다림은 그대로이고 피격만 없습니다.
- P8 기본 큐는 지연 0, 자리 EventCell입니다.
- P9 대상 표시가 없거나 필드 밖·죽음이면 88은 바로 완료합니다(사실만).

## 5. 고칠 곳 (예상, 계획에서 확정)

| 묶음 | 파일 | 내용 | 작성자 |
|---|---|---|---|
| 표시 | `Display/Map/EnvironmentVisualKinds.cs` | 한 줄 | 우리 |
| 호버 | `Input/Assist/CombatEnvironmentTokenBindings.cs` | 분기공 줄(토큰 여섯) | 우리 |
| 형식 표 | `Playback/Ordering/CombatEventTypeTable.cs` | 88 줄, 칸 `Fumarole` | 우리 |
| 동시 묶음 | `Playback/Ordering/CombatConcurrentGroups.cs` | `AttachFumaroleRecipients` | 우리 |
| 재생 | 새 `Playback/Handlers/CombatFumaroleEventHandler.cs` | FM3 | 새 파일 |
| 재생 연결 | `Playback/Handlers/CombatEventHandlerTable.cs`·`Playback/CombatSceneEventPresenter.cs`·`Playback/Support/CombatEventPresentationValues.cs` | 처리기 칸·생성·값 꺼내기 | 우리(계획에서 줄 작성자 확인) |
| 값 | 새 `FumarolePresentationSettingsData.cs`·`SO.cs`, `TerrainVisualDataSO.cs`(칸·검사), `CombatPresentationCueRules.cs`(큐 칸 28) | FM2 | 새 파일 / 우리 |
| 출처 이름 | `Display/Unit/CombatStatusDescriptionFormatter.cs`, `Factory/Runtime/InGame/View/CombatUnitStatusFactory.cs` | FM8 | 천명님 줄 하나 — 공유 / 우리 |
| 소리 | `Playback/Support/CombatEventSounds.cs` | 슬롯 하나 null | 현강님 줄 섞임 — 공유 |
| 에셋 | `TerrainVisual_Fumarole.asset`·`FumarolePresentation_Default.asset`·`TerrainVisualDataTable.asset` 한 줄, 임시 프리팹·재질(Q-FM1 A), (Q-FM9 A) `InGameGroup/Terrain/Item/Terrain_Fumarole.asset`·지형 정의 표 한 줄 | | 코드와 한 커밋 |
| Factory | 출처 이름 한 줄 외에는 없음 예상 | | |

## 6. 원칙 점검 (예상)

- SSOT: Core 규칙(대상·추첨·손실·보호막)을 베끼지 않고 사건 값만 읽음. 비율은 호버도 Core 사실에서 읽음. 이름은 외형 한 곳(Q-FM7 A).
- SOLID: 값(SO)·처리기(분출과 기다림)·동시 묶음(순서)·호버(토큰)를 나눔. 새 종류 하나에 처리기 칸 하나 = 지금 확장 규칙대로. 피격·보호막은 지금 처리기를 그대로 씀.
- FW 계약: 새 서비스·Job 없음, Factory는 우리 줄 한 줄.
- 변경 독립성: 분기공 값은 그 지형 외형 한 곳. 다른 지형·사건에 영향 없음. 동시 묶음 규칙은 88에서만 시작.
- 캡슐화·Tick: 처리기는 조각 셋만, 동시 묶음 해석은 결과마다 한 번.
- 남는 것: 동시 묶음의 멈춤 조건이 Core 사건 차례에 기댐(계획에서 정확히), 플레이어용 예상 손실 미리보기 없음.
- 예상 약 8.9(알려진 문제 기준).

## 7. Phase (안)

- **FM-0 확인용 데이터** — `Terrain_Fumarole` 정의(Q-FM9), 사용자 로컬 시험 배치(분기공 2칸 이상, 재구성 특성 적 하나·물 양동이 유닛 하나 권장 — 인계 문서 확인 목록).
- **FM-a 안전망** — FM1. 화면: 분기공 바닥 판이 보이고 호버 설명이 나옴, 멈추지 않음. 체력·보호막은 지금처럼.
- **FM-b 값** — FM2. 화면 변화 없음.
- **FM-c 재생** — FM3·FM6·FM8·FM9. 화면: 턴 끝에 분기공이 함께 분출하고 수증기가 솟는 순간 맞음, 그 뒤 보호막.
- **FM-d 문서·공유·검토** — 폴더 배치 안내, 이펙트·소리 창구 안내·사운드 작업자 안내, 공유 메모(천명님 출처 이름 줄·현강님 소리 슬롯·민형님 바닥 아트 요청), 묶음 끝 검토.

## 8. 범위 밖

- 플레이어용 턴 끝 예상 손실 미리보기(Core에 플레이어 시점 조회가 없음 — 필요하면 요청).
- 분기공 칸에서 늘 피어오르는 작은 수증기(반복 이펙트) — 바닥 아트가 정해진 뒤.
- 분기공 전용 피격 반응(Q-FM4 B), 보호막 받는 순간 큐(Q-FM5 B).

## 9. 구현 메모 (2026-11-22, FM-0~FM-c — 계획 §4.1, 컴파일·Unity 미확인)

- FM1 안전망: 지형 종류 대응은 새 입구 `EnvironmentVisualKinds.TerrainKind(StaticTerrainKind)` 하나로 모았습니다(계획 TP-12). 사실 입구와 상태 설명(FM8)이 같은 입구를 부릅니다. 외형 `TerrainVisual_Fumarole`은 임시 균열 판(`Prefabs/Default/Environment/Terrain_Fumarole.prefab`, 정렬 순서 −2 — 약한 지반 판과 같음)이고 크기 1.6·보정 y 0.01입니다.
- FM2 값: `FumarolePresentationSettingsData`·`SO`, 지형 외형 칸 `fumarolePresentation`, 기본 에셋 `FumarolePresentation_Default`(피격까지 0.15초·이펙트 `Fumarole` 하나). 값 묶음은 모래지옥 때 더한 지형 외형 표 인자로 읽어 Factory 생성 줄은 그대로입니다.
- FM3 처리기 `CombatFumaroleEventHandler`: 유닛 실행 하나 = 기다림 조각(완료 대상) + 분출 큐 + 분출 소리. 큐 자리는 새 입구 `CombatCuePoints.ForSubjectOnCell`(몸·칸 둘).
- FM6 동시 묶음 `CombatConcurrentGroups.AttachFumaroleRecipients`: 88 값(`ActualHealthLoss`·`ShieldGranted`)으로 정해진 뒤 사건과 물 양동이 버림(`ItemEventReason.DamageTaken`)만 넣습니다. 아이템 규칙보다 먼저 돕니다.
- FM8: 상태 설명의 지형 출처 이름 = 그 종류의 지형 외형 이름(천명님 줄 한 줄, 공유 메모 §1).
- 공유: [분기공 공유](../handoffs/2026-11-22-combat-fumarole-view-share.md)(미전달).
