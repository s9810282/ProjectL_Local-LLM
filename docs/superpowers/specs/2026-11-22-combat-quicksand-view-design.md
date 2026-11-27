# 전투 모래지옥 View 대응 설계 (초안)

- 날짜: 2026-11-22
- 상태: **결정 완료(2026-11-22 사용자 "권장안대로" = Q-QS1~Q-QS8 모두 A — §3). P1~P8(§4)은 설계대로 두고 확인 대상으로 남김.** 코드·에셋 변경 없음. Task 계획 [quicksand-view-plan](../plans/2026-11-22-combat-quicksand-view-plan.md).
- 요청: 사용자 "코어에 구현 되어있는 모래지옥 파악" → "설계 시작"
- Core 원본: 천명님 `f42a0a587`(11-20, 정산·사건·검증), `12e84e4f6`(11-21, 적 AI 출구 위험 가중). [Core → View 인계](../handoffs/2026-11-20-chapter-terrain-core-view-handoff.md), [Core 계획 Phase 3](../plans/2026-11-19-chapter-2-terrain-core-plan.md). 코드 `Application/Combat/QuicksandSettlement.cs`·`QuicksandPublication.cs`·`TurnEndTerrainOccupancy.cs`, 계약 `Contracts/Combat/CombatQuicksandEvent.cs`, 호출 자리 `CombatTurnCalculator.ResolveEndBoundary`(`SettleTerrain`).
- 기준 구조:
  - 토네이도 던짐(`CombatCharacterEventHandler.TryBeginTornado`) — 자세 대여 하나 안에서 조각 하나가 출발 자세 → 착지 칸의 서 있는 자세까지 옮김(끝 자세 = 도착 사실이라 튀지 않음).
  - 플랫폼 프레임 소속([pillar-platform-view-design](2026-11-18-combat-pillar-platform-view-design.md) PP5, `CombatPlatformFrames`) — 결과 시작에 "이 `Moved`는 앞 사건이 이미 보였음"을 해석, 이동 표시는 사실만.
  - 지형 외형의 종류 전용 설정 SO(`TerrainVisualDataSO.tornadoPresentation` → `TornadoPresentationSettingsSO`).

## 1. 확인한 사실 (코드 대조)

### 1.1 Core 규칙

| 항목 | 값·규칙 | 원본 |
|---|---|---|
| 언제 | 플레이어 턴 끝·적 국면 끝 둘 다. 턴 끝 경계 안에서 기믹(만료·예약·점유) 뒤, 아이템 앞. 같은 경계의 분기공(2장)이 먼저 | `ResolveEndBoundary`·`SettleTerrain` |
| 켜지는 조건 | 켜진 모래지옥이 판에 2개 이상. 빈 모래지옥은 혼자 발동하지 않음 | `LegalExits` |
| 발동자 | 살아 있는 필드 유닛(진영 무관, 강제 이동 면역도). 몸의 한 칸만 닿아도 됨. 몸 아래 여럿이면 원본 ID가 가장 작은 것이 입구 | `TurnEndTerrainOccupancy.Find` |
| 차례 | 경계에서 점유자를 한 번 잡고 유닛 ID 순. 발동 직전마다 생존·같은 입구 접촉·이번 경계에 옮겨졌는지 다시 봄. 앞 착지가 판을 바꾸면 뒤 출구도 바뀜 | `SettleTerrain`·`LegalExits` |
| 출구 후보 | 다른 켜진 모래지옥 전부(원본 ID 순, 자기 몸 아래 것 제외) | `LegalExits` |
| 순간 이동 / 교환 | 출구가 비면 순간 이동. 출구에 살아 있는 필드 유닛이 있으면 교환(진영 무관) | `LegalExits` |
| 평행 이동 | 몸 전체를 입구 → 출구만큼, 상대는 반대로 같은 거리. 회전 그대로 | `Translate` |
| 출구 거름 | 판 밖·설 수 없음·두 도착 몸 겹침·여러 칸 몸이 위치 보정 칸에 걸림·상대가 이번 경계에 이미 옮겨짐 | `LegalExits`·`CanLand` |
| 고르기 | 합법 0 = 아무 일 없음, 1 = 추첨 없음, 2 이상 = 환경 난수 한 번 | `TryResolve` |
| 이동 성질 | 경로 없음, 행동력 안 씀, 위치 교환 특성 보호막 없음, 떠날 때 위치 보정 능력치 풀림 | 계획 3.3·`Depart` |
| 착지 | 두 배치를 모두 옮긴 뒤 유닛 ID 순. 지금 강제 이동 착지 규칙 그대로(지형 진입·지뢰 등)와 사망 연쇄까지 끝낸 뒤 다음. 첫 착지로 상대가 죽거나 밀리거나 전투가 끝나면 상대 착지는 생략 | `TryResolve` |
| 한 번만 | 옮겨진 유닛(상대 포함)은 이번 경계에 다시 안 옮겨짐. 착지가 새 발동을 부르지 않음 | `transported` |
| 밟을 때 | 진입을 막지 않고, 중간에 밟아도 아무 일 없음(`TriggersArrivalRule = false`) | `StaticTerrainFact`·`EnvironmentTerrainRules` |
| 배치 고정 | 전투 준비 뒤 모래지옥을 더하거나 뺄 수 없음(공개 범위만 바뀔 수 있음) | `CombatStateBuffer` |

### 1.2 사건 계약·차례

- `CombatQuicksandEvent`(89 `QuicksandResolved`): `Entry`·`Exit`(지형 사실), `InitiatorMove`·`PartnerMove`(null = 순간 이동) — **뒤에 오는 `Moved` 사건 객체 그 자체**, `LegalExitSourceIds`·`ChoiceIndex`·난수 전후 값, `Arrivals`.
- `QuicksandArrival`(90 `QuicksandArrivalSettled`): `ParticipantId`, `Events`(그 착지가 낸 사건 — 목록에도 그대로 있음). 한 착지 묶음을 닫는 표지입니다.
- 한 발동의 차례(`TryResolve`):

```
[떠나는 유닛의 위치 보정 정리 사건] → 89
→ Moved(발동자, Forced) → Moved(상대, 교환일 때만)
→ [발동자 착지 효과 사건] → 90 → [상대 착지 효과 사건] → 90
```

- 이동 원인의 모래지옥 표지 `CombatMovementCause.QuicksandEntry`는 `internal`이고 Core 계약 어셈블리(`ProjectL.Core.Contracts`)는 `ProjectL.Systems`에 열려 있지 않습니다. **View는 89의 `InitiatorMove`·`PartnerMove` 참조로만 모래지옥 이동을 알아봅니다.**
- Buffer: `QuicksandPublication.Validate`가 같은 규칙으로 다시 계산해 대조하고, 다르면 게시하지 않습니다.

### 1.3 지금 켜면 생기는 일

- **보이는 모래지옥이 하나라도 있으면 멈춤:** `EnvironmentVisualKinds.TerrainKind`(`Display/Map/EnvironmentVisualKinds.cs:30`)에 `Quicksand` 줄이 없어 예외(F1). 같은 판정을 거치는 지형 표시·환경 호버(`CombatEnvironmentText`)도 같습니다.
- 89·90은 사건 형식 표에 없어 경고 뒤 건너뜁니다.
- 두 `Moved`는 일반 밀림(Forced) 걸음으로 재생됩니다. 입구에서 먼 출구까지 땅 위로 한 걸음 시간에 미끄러질 것으로 봅니다(추정, Unity 미확인). 교환이면 두 걸음이 차례로입니다(같은 근원 묶음이 아님 — 추정).
- 데이터: InGame 지형 정의(`DataBaseSO/InGameGroup/Terrain/Item`)·View 지형 외형(`ViewGroup/TerrainVisual/Item`)·스테이지 배치 모두 모래지옥 없음 → 운영에서는 닿지 않습니다.

### 1.4 쓸 수 있는 것

- **아트:** 민형님 `Render/Effect/EventEffect/SandHell/SandHell.prefab`(+ README). 반복 재생하는 바닥 소용돌이 파티클 하나, 루트 = 바닥 중심 Y 0, 표면 1.4 단위(투명 여백 포함), 모든 파티클 Scaling Mode Hierarchy, 레이어 0(낮·밤 카메라 모두 그림), Play On Awake·Looping·**Prewarm 끔(처음 켜질 때 약 3초 동안 표면이 드러남)**. Render 이펙트 표 `EffectType.SandHell = 39`로도 등록됨. 유닛이 빨려 드는 연출은 들어 있지 않음.
- **조각:** `CombatSinkPiece`(제자리 가라앉기, ease-in)·`CombatRisePiece`(아래에서 올라오며 돎, ease-out), 토네이도 `CombatTornadoLiftPiece`(대여 하나로 출발 → 착지 자세).
- **사실 해석 꼴:** `CombatPlatformFrames.IsClaimed` → `CombatMovementPresentation.BeginStep`·`EndMovement`가 걸음 없이 사실만.
- **걸음 접촉 Gate:** 레인 걸음에서만 켜집니다(`CombatStepContactGate.BeginStep`). 걸음을 만들지 않은 `Moved` 뒤의 착지 효과(지뢰 발동 등)는 막히지 않고 Core 순서로 재생됩니다(플랫폼 탑승자 착지와 같음).

## 2. 설계

### QS1 안전망 — 그려지기만 (화면: 모래지옥이 보이고, 이동은 아직 미끄러짐)

- `EnvironmentVisualKinds.TerrainKind`에 `StaticTerrainKind.Quicksand → TerrainContentKind.Quicksand` 한 줄.
- 새 View 지형 외형 `TerrainVisual_Quicksand`(키 12): 방식 `OnTile`, 프리팹 = `SandHell.prefab`, 표면 높이 0(유닛을 올리지 않음), 크기는 칸에 맞게(1.5 ÷ 1.4 ≈ 1.07, 값은 계획에서), 이름 "모래지옥"·설명 초안(§2 QS7). 지형 외형 표에 등록.
- 사건 형식 표에 89·90 두 줄(이 단계에서는 둘 다 사실 처리기 — 경고가 없어짐). 89는 주체 없음(묶음 밖 장벽).

### QS2 연출 값 — 지형 외형이 참조하는 모래지옥 연출 설정

- 새 View 값 `QuicksandPresentationSettingsData`·`SO`(`DataBaseSystem/Data/View/Table/Terrain/Item/`, 토네이도 설정 옆):
  - 가라앉기 시간·깊이, 숨은 동안 시간, 올라오기 시간·도는 바퀴 수(값과 검사는 기존 `CombatPresentationSettingsData.Validate*` 재사용)
  - 연출 큐 `CombatVisualCueInput`(기준 시점 Start = 가라앉기 시작, End = 올라오기 끝, 이펙트·흔들림)
  - 소리 프리셋 둘(가라앉기·올라오기, 기본 −1)
- `TerrainVisualDataSO`에 칸 `quicksandPresentation` — 종류가 모래지옥이면 필수, 아니면 비워야 함(토네이도 칸과 같은 규칙, 같은 자리에서 검사). 기본 에셋 `QuicksandPresentation_Default.asset`(토네이도 기본 에셋 옆).
- 화면 변화 없음.

### QS3 결과 시작 해석 — 모래지옥이 옮긴 `Moved`

- 새 `Playback/Support/CombatQuicksandActivations`: 결과 시작에 89마다 `InitiatorMove`·`PartnerMove`(참조)를 기억하고, 그 `Moved`가 "앞 사건이 이미 보인 이동"인지 답합니다. 칸·이름으로 추측하지 않습니다(Core가 사건 참조를 줌). 사건 Presenter가 결과 시작에 채우고 취소·결과 끝에 비웁니다.
- 이동 표시(`CombatMovementPresentation`)는 그 `Moved`를 걸음 없이 사실만 맞추고 바로 완료합니다(경로 끝 방향 복귀·펴기 없음). 플랫폼 프레임과 같은 성질이라 표지를 하나로 합치는 안을 권장합니다(Q-QS5).

### QS4 이동 조각 — 가라앉았다 출구에서 올라오기

- 새 `Presentation/Pieces/CombatQuicksandTransportPiece`: 자세 대여 하나 안에서 세 구간.
  1. 가라앉기: 지금 자세에서 깊이만큼 아래로(`CombatSinkPiece.SinkDistance`와 같은 곡선 함수를 부름).
  2. 숨은 동안: 착지 자세 아래 깊이에 둠(바닥 아래라 안 보임).
  3. 올라오기: 착지 자세까지(`CombatRisePiece`와 같은 ease-out·도는 식 — 식 원본을 한 곳으로 꺼내 둘이 부름, 계획에서 자리 정함).
- 끝 자세 = 착지 칸의 서 있는 자세(`CombatShownFacts.StandingPoseOf(move.Final)`) — 토네이도와 같은 규칙이라 대여를 돌려줄 때 튀지 않습니다.
- 회전은 바꾸지 않습니다(Core도 안 바꿈). 도는 바퀴 수 0이 기본이면 회전 없음.

### QS5 처리기 — 사건 89

- 새 처리기 칸 `CombatEventHandlerSlot.Quicksand`·새 `Playback/Handlers/CombatQuicksandEventHandler`.
- 89를 시작하면 행동 실행(`CombatComposition.ForAction`) 하나에 발동자(와 상대)의 자세를 빌리고 이동 조각을 하나씩 **함께 시작**합니다(Q-QS2). 큐(QS2)는 참가자마다 Start·End 자리에 붙고, 소리는 같은 두 시점에 냅니다.
- 끝나면 두 `Final` 사실을 반영해 그리고 89를 완료합니다. 그 뒤 두 `Moved`는 QS3대로 사실만(같은 값이라 화면 변화 없음), 착지 효과 사건은 Core 순서대로 지금 처리기가 재생합니다.
- 참가자 표시가 없거나 자세를 빌리지 못하면 그 참가자는 사실만 바로 반영합니다(추락 연출과 같은 대체).
- 89는 묶음 밖 장벽이라 앞 연출이 모두 끝난 뒤 시작하고, 발동이 여럿이면 Core 순서(유닛 ID)대로 하나씩입니다.

### QS6 착지 효과·표지 사건 90

- 착지 효과는 이동 조각이 끝난(올라온) 뒤 Core 순서로 나옵니다. 걸음이 없어 걸음 접촉 Gate가 켜지지 않으므로 기다릴 것이 없습니다(§1.4).
- 90은 사실 처리기 한 줄(가리키는 사건은 목록에 있어 따로 재생하지 않음). 89·90은 걸음 접촉 구간을 끊는 줄로 둡니다(`endsStepContacts`, 앞 걸음 구간에 붙지 않게).

### QS7 호버

- 지형 외형의 이름·설명으로 지금 환경 설명 틀이 그대로 보입니다. 설명 초안: "턴이 끝날 때 이 칸 위의 유닛은 다른 모래지옥으로 빨려 나갑니다. 그 칸에 유닛이 있으면 서로 자리를 바꿉니다." (에셋이 원본, 기획 확인)
- 출구 후보 강조는 이번에 하지 않습니다(Q-QS6). 합법 출구 판정은 Core 규칙(`LegalExits`, internal)이라 View가 베끼면 사본이 생깁니다.

### QS8 소리

- 소리 표 슬롯 둘(가라앉기·올라오기)은 연결 대기(null)로 두고 프리셋 값은 QS2 설정에서 읽습니다(토네이도 들어 올림·착지 소리와 같은 꼴). 사운드 작업자 안내에 두 줄.

## 3. 결정할 것

**결정(2026-11-22 사용자 "권장안대로"): 아래 여덟 모두 권장 A.**

| 번호 | 질문 | 안 | 권장 |
|---|---|---|---|
| Q-QS1 | 이동 모양 | A 입구에서 가라앉았다 출구에서 올라옴 / B 입구 → 출구로 높은 호를 그리며 날아감(용암 분출 착지 꼴) / C 사라졌다 바로 나타남 | **A** — 모래지옥 이펙트(소용돌이)와 맞고, 경로가 없다는 Core 성질(벽·유닛 위를 지나지 않음)을 그대로 보임 |
| Q-QS2 | 교환 때 두 유닛 | A 함께 가라앉고 함께 올라옴 / B 차례로 | **A** — Core가 두 배치를 함께 확정한 뒤 착지(인계 §2 "show both placement changes together") |
| Q-QS3 | 지형 외형 | A `SandHell.prefab`을 그대로 타일 위 외형(OnTile)으로 / B 바닥 타일 교체(ReplaceTile)용 모래 타일 프리팹을 새로 만들고 SandHell을 위에 | **A** — 지금 아트로 바로 됨. 바닥이 꺼진 모습이 필요하면 B를 나중에 |
| Q-QS4 | 연출 값 자리 | A 모래지옥 지형 외형이 참조하는 설정 SO(토네이도 꼴) / B 전투 연출 설정 표의 새 묶음 / C 새 View DB 표 | **A** — 지형 종류 하나의 표시 값이 그 종류 외형 한 곳에 모임(Factory·`ViewGroup.asset` 무변경) |
| Q-QS5 | "이미 보인 이동" 표지 | A 플랫폼 프레임과 모래지옥이 함께 쓰는 표지 하나로 합침(이동 표시의 확인 줄 하나, 플랫폼 줄도 고침) / B 모래지옥 확인 줄을 하나 더 | **A** — 같은 사실("앞 사건이 이 이동을 이미 보였음")의 확인이 두 벌이 되지 않음 |
| Q-QS6 | 호버 출구 미리보기 | A 이번엔 설명 글만 / B 다른 모래지옥 칸을 강조(View가 "다른 켜진 모래지옥 = 후보"를 베낌, 합법 여부는 모름) / C Core에 플레이어 시점 출구 조회를 요청한 뒤 | **A** |
| Q-QS7 | 확인용 데이터 | A InGame 지형 정의 `Terrain_Quicksand`(종류 12)는 Claude가 만들어 커밋, 시험 스테이지 배치(2칸 이상)는 사용자가 로컬에서 / B 배치까지 Claude가 만들고 커밋 / C 둘 다 사용자 | **A** — 정의는 운영에도 필요한 원본, 배치는 아직 운영 결정 전(Core 계획 "production placement remains pending") |
| Q-QS8 | 범위 | A 모래지옥만(분기공 88은 따로) / B 분기공도 함께 | **A** — 분기공은 체력·보호막 연출이 따로라 설계 문서를 나눔. 다만 분기공도 같은 `TerrainKind` 예외에 걸리니 2장 배치 전에 필요 |

## 4. 설계에서 정한 것 (확인 대상)

- P1 숨은 모래지옥(플레이어에게 공개되지 않은 입구·출구)에서는 큐·소리를 내지 않습니다. 유닛 움직임은 늘 보입니다(필드 유닛은 공개 사실).
- P2 89는 주체 없음 = 묶음 밖 장벽, 발동 하나씩 Core 순서.
- P3 착지 효과는 올라온 뒤 시작합니다(지뢰가 몸이 다 나온 뒤 터짐).
- P4 끝 자세 = 착지 칸 서 있는 자세(토네이도 규칙). 발동 중 회전 없음.
- P5 자세를 빌리지 못한 참가자는 사실만 바로 반영합니다.
- P6 Prewarm 꺼진 SandHell은 전투 진입·풀 재사용 때 약 3초 동안 드러납니다 — 받아들입니다(바꾸려면 민형님 프리팹 쪽, 우리는 고치지 않음).
- P7 89·90은 걸음 접촉 구간을 끊습니다.
- P8 모래지옥 이동은 적 행동 간격을 만들지 않습니다(행동 시작 아님).

## 5. 고칠 곳 (예상, 계획에서 확정)

| 묶음 | 파일 | 내용 | 작성자 |
|---|---|---|---|
| 표시 | `Display/Map/EnvironmentVisualKinds.cs` | 한 줄 | 우리 |
| 형식 표 | `Playback/Ordering/CombatEventTypeTable.cs` | 89·90 줄, 칸 `Quicksand` | 우리 |
| 재생 | 새 `Playback/Support/CombatQuicksandActivations.cs`·`Playback/Handlers/CombatQuicksandEventHandler.cs`·`Presentation/Pieces/CombatQuicksandTransportPiece.cs` | QS3~QS5 | 새 파일 |
| 재생 연결 | `Playback/Handlers/CombatEventHandlerTable.cs`·`Playback/CombatSceneEventPresenter.cs`·`Playback/Support/CombatMovementPresentation.cs`(+ Q-QS5 A면 `CombatPlatformFrames.cs`) | 처리기 칸·결과 시작/비움·사실만 확인 | 우리 |
| 값 | 새 `QuicksandPresentationSettingsData.cs`·`SO.cs`, `TerrainVisualDataSO.cs`(데이터 칸·검사) | QS2 | 새 파일 / 지형 외형은 우리 줄 위주(작성자 계획에서 확인) |
| 소리 | `Playback/Support/CombatEventSounds.cs` | 슬롯 둘 null | 현강님 줄 섞임 — 공유 |
| 에셋 | `TerrainVisual_Quicksand.asset`·`QuicksandPresentation_Default.asset`·`TerrainVisualDataTable.asset` 한 줄, (Q-QS7 A) `InGameGroup/Terrain/Item/Terrain_Quicksand.asset` | | 코드와 한 커밋 |
| Factory | 없음 예상 — 값은 지형 외형 표(이미 표시 표 묶음에 있음)에서 사건 Presenter 값 묶음으로 실음(계획에서 확인) | | |

## 6. 원칙 점검 (예상)

- SSOT: Core 규칙(출구·차례·착지)을 베끼지 않고 사건 값·참조만 읽음. 이동 소속은 89 참조 한 곳(칸 추측 없음). Q-QS5 A면 "이미 보인 이동" 확인도 한 곳.
- SOLID: 해석(소속)·조각(움직임)·처리기(조립·사실)·값(SO) 나눔. 새 종류 하나에 처리기 칸 하나 = 지금 확장 규칙대로.
- FW 계약: 새 서비스·Job 없음, Factory 무변경 예상.
- 변경 독립성: 모래지옥 값은 그 지형 외형 한 곳, 다른 지형·이동 종류에 영향 없음(Q-QS5 A의 플랫폼 줄은 동작 같음).
- 캡슐화·Tick: 조각은 할당 없는 진행만, 결과 시작 해석은 결과마다 한 번.
- 남는 것: 이동 조각의 곡선 식을 가라앉기·올라오기 조각과 공유하는 자리(계획에서), 출구 미리보기 없음(Q-QS6).
- 예상 약 8.8(알려진 문제 기준).

## 7. Phase (안)

- **QS-0 확인용 데이터** — `Terrain_Quicksand` 정의(Q-QS7), 사용자 로컬 시험 배치(모래지옥 2~3칸, 지뢰 하나).
- **QS-a 안전망** — QS1. 화면: 모래지옥 이펙트가 보이고 호버 설명이 나옴, 멈추지 않음. 이동은 아직 미끄러짐.
- **QS-b 값** — QS2. 화면 변화 없음.
- **QS-c 재생** — QS3~QS6·QS8. 화면: 가라앉았다 올라옴, 교환은 함께, 착지 효과는 그 뒤.
- **QS-d 문서·공유·검토** — 폴더 배치 안내, 이펙트·소리 창구 안내·사운드 작업자 안내, 공유 메모, 묶음 끝 검토.

## 8. 범위 밖

- 2장 분기공(사건 88, Q-QS8).
- 플레이어용 출구 예보(Core에 플레이어 시점 조회가 없음 — 필요하면 요청, Q-QS6 C).
- 빨려 드는 클립·유닛 크기 줄이기(모양은 Q-QS1에서, 클립은 없음).
- 운영 스테이지 배치(기획·Core 결정 대기).

## 9. Unity 확인 목록 (안)

인계 §"View integration"의 셋을 포함합니다.

1. 모래지옥 2칸 이상이 놓인 전투에 들어가도 멈추지 않고 소용돌이가 칸마다 보임(밤 화면 포함), 호버에 이름·설명.
2. 빈 출구로 순간 이동: 플레이어 턴 끝·적 국면 끝 둘 다, 입구에서 가라앉고 출구에서 올라옴, 벽·유닛 위로 미끄러지지 않음.
3. 적과 교환 + 지뢰에 착지: 두 유닛이 함께 가라앉고 함께 올라온 뒤 지뢰가 터짐, 첫 착지로 상대가 죽으면 상대 착지 없음.
4. 출구가 여럿이면 매번 다를 수 있음(난수), 출구가 막히면 발동 없음.
5. 여러 칸 유닛(보스 등)이 모서리로 닿은 경우에도 몸 전체가 같은 거리만큼 옮겨짐.
6. 재생 뒤 필드·HUD가 Buffer 사실과 같음.

## 10. 공유 대상 (설계 확정 뒤)

- 천명님: View 대응 착수 알림, 질문 둘 — 숨은 모래지옥이 발동하면 공개되는지(지금 Core는 공개 범위를 바꾸지 않는 것으로 읽힘), 플레이어 시점 출구 조회가 필요해질 때의 모양.
- 민형님: `SandHell.prefab`을 지형 외형으로 씀(Prewarm·크기 확인).
- 호진님: 지형 외형 새 칸 `quicksandPresentation`(SO 모드 3D 미리보기는 프리팹만 읽어 영향 없음 예상).
- 현강님·사운드 작업자: 소리 슬롯 둘.

## 11. 구현 메모 (2026-11-22, QS-0~QS-c 코드·QS-d 문서, 컴파일·Unity 미확인)

자세한 파일 목록은 [계획 §4.1](../plans/2026-11-22-combat-quicksand-view-plan.md)입니다. 설계와 다르게 된 곳만 적습니다.

- **QS1 안전망에 한 줄 더:** 환경 설명 토큰 표 `CombatEnvironmentTokenBindings.Terrain`에 `Quicksand`(고정 문구). 전투 진입 때 등록된 지형 외형마다 이 표를 물어(`CombatEnvironmentDescriptionFactory`), 외형만 등록하면 모래지옥이 없는 전투도 진입에서 멈췄을 것입니다. §1.3의 "멈추는 곳" 목록에 빠져 있던 곳입니다.
- **QS1 크기:** 타일 위 외형의 크기·보정은 "한 칸 = 2 기준"이고 표시가 칸 간격 배율을 곱합니다. 크기는 2 ÷ 1.4 = 1.4285715(§2의 "1.5 ÷ 1.4 ≈ 1.07"은 틀림).
- **QS3:** `CombatQuicksandActivations`는 정적 도우미입니다(표지 채우기·참가자·큐 나누기). 89가 참가자 이동을 직접 가리켜 결과마다 기억할 것이 없고, 공용 표지 `CombatClaimedMoves`는 사건 Presenter가 소유합니다(Q-QS5 A). 플랫폼 프레임도 같은 표지를 씁니다.
- **P1(숨은 모래지옥):** 큐를 시작·끝 두 묶음으로 나눠 보이는 쪽만 붙입니다. 큐 자리가 없으면 이펙트는 빠지지만 흔들림은 자리와 무관하게 나기 때문입니다.
- **QS4:** 올라오기 식은 `CombatRisePiece.RisePose`(정적)로 꺼내 소환 등장과 함께 씁니다. 이동 조각은 시간이 다 되면 착지 자세를 그대로 둡니다(바퀴 수가 정수가 아니어도 끝 회전 = 착지 회전).
- **QS2 큐 규칙:** 큐 칸 `Quicksand = 27`. 토네이도 지연 문구를 공용 `RelocationNoDelayRule`로 넓혔습니다.
- **TP-1:** 값 묶음 `CombatEventPresentationValues.From`에 지형 외형 표를 넘깁니다(Factory 두 줄).
- **모래지옥 수:** Core는 모래지옥을 둘씩 짝짓지 않고 켜진 모래지옥 전부를 하나의 망으로 씁니다(3·4개도 됨, 턴 끝에 발동이 여럿일 수 있음). View는 발동마다 89 하나를 Core 순서대로 재생하므로 개수와 무관합니다.
- 공유(미전달): [모래지옥 공유](../handoffs/2026-11-22-combat-quicksand-view-share.md) — 천명님 질문 둘·민형님 Factory 두 줄·현강님 파일 셋·호진님 지형 외형 칸·사운드 슬롯 둘.
