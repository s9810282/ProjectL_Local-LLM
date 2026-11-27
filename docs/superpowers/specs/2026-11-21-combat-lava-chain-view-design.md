# 전투 용암 사슬 View 대응 설계 (초안)

- 날짜: 2026-11-21
- 상태: **초안 — 결정 대기 Q-LC1~Q-LC7(§3).** 코드·에셋 변경 없음.
- 요청: 사용자 "현재 코어에 구현되어있는 용암 사슬 관련 내용 파악해봐" → "`Render/Effect/EventEffect/ChainEffect/Chain_Rig` 확인해봐" → "설계 시작"
- Core 원본: 천명님 [Core → View 인계](../handoffs/2026-11-18-meteor-lava-chain-lava-eruption-core-view-handoff.md) §1·§3·§6~§8, 코드 `Application/Combat/StageGimmicks/LavaChainGimmickRule.cs`·`LavaChainGeometry.cs`·`LavaChainGimmickEvidenceValidator.cs`, 계약 `Contracts/Combat/LavaChainGimmickEvents.cs`·`LavaChainGimmickState.cs`·`Contracts/Commands/StageGimmicks/LavaChainGimmickSpec.cs`
- 아트: 민형님 `Script/Render/Effect/EventEffect/ChainEffect/Chain_Rig.prefab`(`2ea50221e`·`ad9037e8c`, 2026-11-20), 메시 `Resources/VFX/Chain_Rig.fbx`
- 기준 구조: 백염([white-flame-view-design](2026-11-20-combat-white-flame-view-design.md) — 판 위 몸·방향 화살표·몸 부품), 용암 분출([lava-eruption-view-design](2026-11-19-combat-lava-eruption-view-design.md) — 기믹마다 View DB 표·처리기), 메테오([meteor-view-design](2026-11-19-combat-meteor-view-design.md) — 행동 실행으로 사건 완료를 늦춤), 포효 예고([roar-forecast-design](2026-11-10-combat-roar-forecast-design.md) — Core 미리보기 조회 + 배경 조회기)

## 1. 확인한 사실 (코드 대조)

### 1.1 Core 규칙

| 항목 | 값·규칙 | 원본 |
|---|---|---|
| 작성 | 스테이지 SO `lavaChain` 칸: 켜기, 시작 머리 칸, 주기(2 이상, 기본 3), 경고 선행(1 이상·주기 미만, 기본 1), 밀림 칸 수(1 이상, 기본 1) | `LavaChainGimmickAuthoring`·`LavaChainGimmickSpec` |
| 시간 단위 | 진영 종료 한 번(플레이어 끝·적 끝 따로). 기본값이면 경고 누계 2, 뻗기 3, 다음 경고 5, 뻗기 6 … | `Initialize`·`Warn`·`Extend` |
| 쉴 때 | 머리 칸 하나만 막는다(`BlockingCells`). 공격은 막지 않는다 | `LavaChainGimmickState` |
| 경고 | 머리 바로 옆 8칸 중 판 안·막히지 않은 칸만 후보, 환경 난수로 방향 하나. 후보가 없으면 방향 없는 경고(그 주기에는 안 움직임) | `ChooseHeading` |
| 막는 칸 | 벽(지형 분류), 살아 있는 구조물(기둥 포함), 기믹 막는 칸(지금은 사슬 머리뿐), 드러난 2장 꼬리 보스 꼬리 칸. 분출 경고 십자·유닛은 막지 않음 | `HardBlockers`·`GimmickOccupancyRules` |
| 뻗기 | 경고 방향으로 한 칸씩 판 끝까지. 막는 칸 바로 앞에서 멈춤 | `Extend` |
| 접촉 | 유닛이 있는 칸에 닿으면 그 칸 유닛마다(ID 순) 한 번: 진행 방향의 왼쪽·오른쪽 중 판 끝이 가까운 쪽부터 밀림 칸 수만큼 갈 수 있으면 한 칸씩 강제 이동(지형 진입·추락·도착 효과 그대로). 갈 곳이 없거나 강제 이동 면역이면 즉사 처리. 살아남은 유닛이 그 칸에 남으면(재구성 등) 머리는 그 앞에서 멈춤 | `ResolveContact`·`FindLanding` |
| 거둠 | 사슬 몸은 사라지고 머리만 마지막 칸에 남는다. 거둘 때 다시 맞지 않음. 옛 머리 칸은 비워짐 | `Extend` 끝·인계 §3 |
| 같은 진영 종료 | 메테오 → 분출 → 사슬(`Scheduled`), 그 뒤 백염 `EndOccupancy` → 정리 → 경고들(`Warning`) | `CombatTurnCalculator.ResolveEndBoundary`·인계 §1 |
| 예보 | Core 안에 `EnumerateForecast`(경고 중이면 머리에서 방향을 따라 막는 칸 전까지의 칸, 결과 = 밀림)가 있으나 **적 AI만 쓴다** — View가 읽을 공개 입구가 없다 | `LavaChainGimmickRule.EnumerateForecast` |

### 1.2 사건·상태 계약

- `CombatLavaChainEvent`(61 `LavaChainAdvanced`) — `Step` Warning·Retracted, `Boundary`, `Expected`·`Final`(`LavaChainGimmickState`: `HeadCell`·`IsWarning`·`Heading`(8방향 또는 null)·`NextBoundaryCount`), `HeadPath`(원래 머리부터 실제로 들어간 칸까지 차례대로). 경고면 `HeadPath` = [머리] 하나.
- `CombatLavaChainContactEvent`(62 `LavaChainContact`) — `GimmickId`, `PathIndex`(머리가 들어가려던 칸의 경로 번호 — 멈춘 접촉이면 `HeadPath` 길이보다 클 수 있음), `ContactCell`, `RecipientId`, `From`, `LandingCell`(계획한 밀림 끝, 실패면 null), `FinalCell`(도착 효과 뒤, 죽으면 null), `Failure`(None·Immune·NoLanding), `Survived`.
- **한 번 뻗을 때의 사건 차례(코드 `Extend`·`ResolveContact`):**
  `[62 접촉 1 → 칸 효과 정리 → Moved(Forced, 특성 없음) × 밀림 칸 수 → 진입·추락·도착 사건 / 실패면 즉사 체력 사건]` → `[62 접촉 2 → …]` → **`61 Retracted`(맨 끝)**.
  - 뻗기를 알리는 사건이 접촉보다 **뒤에** 온다. 접촉이 없으면 `61 Retracted` 하나뿐이다.
  - 뻗기 직전 상태는 그 `61`의 `Expected`(= 바로 앞 경고의 `Final`)이고, 이것이 지금 보이는 상태와 같다.
- 경고 `61 Warning`은 같은 진영 종료의 `Warning` 단계에서 따로 온다.
- Buffer: `CombatStateData.Gimmicks`에 `LavaChainGimmickState`(결과 끝 맞추기 원본), `StageGimmicks`에 `LavaChainGimmickSpec`(호버 수치). 사슬은 걸린 상태(버프·디버프)를 만들지 않는다.
- 게시 때 `CombatStateBuffer`가 `LavaChainGimmickEvidenceValidator`로 접촉 차례·밀림 사건·경로를 검사한다 — View는 Core 차례를 그대로 믿어도 된다.

### 1.3 지금 켜면 생기는 일

- 사건 61·62는 사건 형식 표에 없어 경고 뒤 건너뜀. 머리·방향·사슬 모두 화면에 없다.
- **멈추는 곳은 없다**(걸린 상태가 없어 HUD 표시 변환 문제 없음).
- 보이지 않는 머리 칸이 이동·배치를 막는다(Core 범위 답에서 빠져 구멍으로 보이고, 이유가 화면에 없다).
- 밀림은 지금 밀림 걸음(옆으로 미끄러짐 + 젖힘)으로 나오고, 즉사는 사망 반응으로 나온다 — 원인이 보이지 않을 뿐 사실은 맞다.
- 데이터: `lavaChain` 칸이 켜진 스테이지 없음(`Test`·`Combat_LD_P35` 모두 `enabled: 0`, 머리 칸 (0, 0)).

### 1.4 아트 `Chain_Rig.prefab` (파일 대조, Unity 미확인)

- 뼈 48개 한 줄(`Chain_Base` → `Chain_01` … `Chain_46` → `Chain_46_end`)에 감긴 사슬 메시 하나(`SkinnedMeshRenderer`, 재질은 FBX 안 재질). 고리 하나 약 0.61, **전체 약 30.6 월드 단위**(뼈 길이 합 0.306 × 안쪽 크기 100). 기본 칸 간격 1.5면 15×15 판의 가장 긴 대각 경로(14칸 ≈ 29.7)를 겨우 덮는 길이다.
- Animation Rigging: 루트 `RigBuilder` → `Chain Damping Rig`(`Rig`) → `DampedTransform` 45개(각 뼈가 부모 뼈를 회전 감쇠 0.5로 따라감, 위치 감쇠 0). 애니메이션 클립·컨트롤러는 없다 — 루트가 움직이거나 돌 때만 휜다.
- 안쪽 `Chain_Rig`에 `RigBuilder`·`Animator`가 하나 더 있고 그 Rig 칸은 비어 있다(아무 일 안 함). 겹친 Animator에서 제약이 뼈를 잡는지는 Unity 확인 대상.
- 루트 파티클은 손잡이뿐(방출·렌더러 꺼짐, Looping, Play On Awake 꺼짐) + `ParticleStopNotifier`. Render 이펙트 표에 `EffectType.Chain = 43`으로 등록돼 있다.
- 이펙트 창구로 내면 위치(`CombatEffectHandle.MoveTo`)만 바꿀 수 있고 인스턴스·뼈에는 손이 닿지 않는다. 길이를 경로에 맞추려면 프리팹을 우리가 직접 놓아야 한다(LC3).

## 2. 설계 (LC1~LC9)

### LC1 값: 새 View DB 표 `LavaChainVisual`(설정 하나)

메테오·분출·백염과 같은 꼴(Q-LC6 A).

| 묶음 | 칸 |
|---|---|
| 사슬 몸 | 사슬 프리팹(필수, 기본 `Chain_Rig.prefab`), 바닥 위 높이, 칸 크기 배율을 곱할지 |
| 머리 | 쉴 때 보이는 길이(칸 단위, Q-LC3 A) 또는 머리 프리팹(Q-LC3 B) |
| 경고 | 화살표 길이·높이·색(백염 화살촉 `FieldArrowhead` 재사용), 경고 큐(자리 = 머리 칸) |
| 뻗기 | 한 칸 시간(기본 0.06초), 거둠 시간(기본 0.3초), 접촉 큐(자리 = 접촉 칸, 머리가 닿는 순간), 즉사 큐(선택, 자리 = 대상 몸) |
| 호버 | 표시 이름, 머리 설명 틀, 경고 경로 설명 틀(토큰 LC7) |

값 검사는 Data 생성자 한 곳, 부트 DB 생성에서 실패. 코드와 에셋(`DataBaseSO/ViewGroup/LavaChainVisual/`·`ViewGroup.asset` 한 줄)은 한 커밋. Render 이펙트 `Chain`(43)은 Q-LC1 A면 쓰지 않는다(민형님께 알림).

### LC2 표시: `Display/Map/FieldLavaChainPresenter`

- 기믹 ID마다 사슬 하나(몸 부품 LC3 하나 + 화살표 하나). 많아야 몇 개라 풀 없음.
- 쉴 때: 머리 칸에 짧은 사슬(Q-LC3). 경고 중이고 방향이 있으면 머리에서 그 방향으로 화살표(백염과 같은 부품). 방향 없는 경고면 화살표 없음.
- 결과 끝·설치 `Render(gimmicks, mapper)`가 `LavaChainGimmickState`로 머리·방향을 다시 맞추고 펼친 몸을 거둔다(재연결·다시 세우기·재생 취소 포함). 사건은 순간에 맞추고 끝에서 Buffer 값이 이긴다(다른 기믹과 같은 규칙).
- 진입 연출: 판이 올라온 뒤 보인다(`CombatEntryDeferredDisplay` 한 줄).
- 필드 창구 `CombatFieldEventPorts`에 좁은 계약 `ICombatLavaChainField` 한 칸(설정·`ShowWarning`·`ExtendTo`·`Retract`·칸 자리).
- 사슬의 지금 끝(펼친 길이)은 Presenter가 기억한다. 뻗기 직전 상태는 지금 보이는 상태(§1.2)라서 결과 시작 해석이 따로 필요 없다. 접촉이 왔는데 그 기믹이 "방향 있는 경고"로 보이지 않으면 계약 오류로 예외.

### LC3 사슬 몸: `Display/Map/FieldLavaChainBody` — 뼈 펼치기 (Q-LC1 A)

- 프리팹을 사슬 전용 루트 아래에 인스턴스로 놓는다(이펙트 창구 아님).
- 준비 때 한 번 뼈 줄과 뼈마다 시작점부터의 누적 거리를 읽는다. 펼침 축 = 첫 뼈 → 끝 뼈 방향(프리팹 안 회전 보정을 코드에 박지 않음).
- 그리기 입력은 "시작 자리·방향·보이는 길이" 셋:
  - 루트를 시작 칸 표면 위(높이 칸)에 놓고 펼침 축을 방향에 맞춘다(대각이면 칸 대각 거리).
  - 누적 거리가 보이는 길이를 넘는 첫 뼈의 크기를 0으로 → 그 뒤 고리가 모두 한 점으로 접혀 안 보인다. 나머지는 원래 크기.
  - 거둘 때는 `Chain_Base`를 축 따라 앞으로 밀고 보이는 길이를 그만큼 줄여, 끝(머리)은 제자리에 두고 꼬리가 머리 쪽으로 감겨 들어가게 한다.
- `DampedTransform`은 위치를 원래 간격대로 쓰고 크기는 건드리지 않아 이 방법과 다투지 않을 것으로 본다. 루트가 돌지 않으면 휨도 없다 — 휨이 필요 없으면 인스턴스의 `RigBuilder`·`Animator`를 꺼 매 프레임 비용을 없앤다(계획에서 정하고 Unity로 확인).
- 사슬 전체 길이가 이 판의 가장 긴 경로보다 짧으면 설치 때 경고 한 번(칸 간격을 키운 스테이지). 그때는 보이는 길이를 전체 길이에서 자른다.

### LC4 재생: 사건 형식 표 두 줄 + 처리기 `CombatLavaChainEventHandler`

| 사건 | 처리 |
|---|---|
| `61` Warning | 사실 시점에 화살표를 `Final.Heading`으로, 경고 큐·소리. 바로 완료 |
| `62` 접촉 | **행동 실행**(완료 = 머리가 접촉 칸에 닿는 순간): 사슬 끝을 지금 자리에서 `ContactCell`의 가까운 변까지 칸마다 한 칸 시간으로 늘림 → 닿는 순간 접촉 큐·소리, 실패(`Failure ≠ None`)면 즉사 큐 → 완료. 같은 칸의 두 번째 접촉은 늘릴 것 없이 바로 큐 |
| `61` Retracted | **행동 실행**: 사슬 끝을 `Final.HeadCell`까지 맞춤(남은 칸은 늘리고, 살아남은 유닛 때문에 멈췄으면 그 앞으로 줄임) → 거둠 시간 동안 꼬리를 머리로 감음 → 머리를 새 칸 짧은 사슬로 → 완료. 방향 없는 경고였으면(`HeadPath` 하나) 아무것도 안 하고 완료 |

- 61·62 모두 주체·근원이 없어 지금 규칙대로 **묶음 밖 장벽**이다. 그래서 접촉 1의 밀림 걸음은 접촉 1이 끝난(머리가 닿은) 뒤 시작하고, 접촉 2는 접촉 1의 밀림·추락·사망이 끝난 뒤 시작한다 — Core 차례 그대로이고 새 동시 묶음 규칙이 필요 없다.
- 밀림·추락·즉사·재구성은 지금 캐릭터·사실 처리기 길 그대로(사슬 전용 피격 규칙 없음). 밀림은 이동 원인이 Forced(특성 없음)라 지금 밀림 걸음 모양·젖힘으로 나온다(Q-LC5).
- 거둠이 끝나야 다음 사건(백염 획득·경고 등)이 간다(Q-LC4 A). 그래서 같은 결과의 `61 Warning`이 거둠 도중에 화살표를 켜는 일이 없다(백염의 "예고 미룸" 같은 장치가 필요 없음).
- 조각은 `Presentation/Pieces/CombatLavaChainExtendPiece`(지금 끝 → 목표 길이, 유닛을 빌리지 않음)·`CombatLavaChainRetractPiece` 둘. 몸 자리만 바꾸고 사실은 쓰지 않는다.

### LC5 경고 경로 칸 (Q-LC2 A): Core 미리보기 조회 + 강조 층

- 메테오·분출은 경고 칸을 모두 그리는데, 사슬은 "어디까지 뻗나"가 막는 칸(벽·구조물·다른 머리·꼬리)에 달려 있고 그 칸은 경고 뒤에도 바뀐다(기둥 파괴·잔해 벽 등). View가 막는 칸 규칙을 베끼면 Core 규칙 사본이 된다.
- 그래서 포효 예고(RF-a)와 같은 꼴로 **Core 미리보기 종류 하나**를 더한다(사용자 지시가 있어야 우리가 Core를 고친다 — Q-LC2):
  - Core: 새 종류 `LavaChainForecast`(행위자 없음) → 기존 `EnumerateForecast`와 같은 길로 기믹마다 경로 칸 목록 → 새 결과 형식. Buffer 요청 한 줄. 기록은 Core 전달 문서(제목 갱신).
  - View: 배경 조회기 `Input/Interaction/CombatLavaChainForecastTracker`(포효 예고 조회기 꼴 — 사실 정체성 = 전투 번호·`QueryRevision`, 재생 중엔 안 묻고, 경고 중인 사슬이 있을 때만) → 표시가 새 강조 층 `LavaChainPath`에 칠함(테두리·채우기·평소에도 그림, 필드 색 `lavaChainPathColor`).
- 층 비트: `FieldHighlightLayer`는 `uint`이고 30번까지 쓴다(백염 경로). 사슬 경로가 **31번(마지막)** 을 쓴다. 2장 꼬리 보스 계획 TB-b의 `ulong` 넓히기가 먼저 들어오면 그 뒤 번호.
- 칸 채우기 종류가 26개가 되어 `FieldSortingOrders.OutlineBase`(24) 한도를 넘는다 — 그 값을 먼저 올린다(백염 구현 메모가 남긴 일).
- Q-LC2 B(화살표만)를 고르면 이 절과 Core 변경·층 비트가 모두 빠진다.

### LC6 호버 설명

`CombatEnvironmentDescriptions`가 메테오·백염 칸과 같은 자리에서 머리 칸(그리고 LC5가 있으면 경로 칸) 설명을 붙인다(호버 사실 `CombatLavaChainHoverFact`, 백염 꼴). 토큰은 `CombatEnvironmentTokenBindings`에 사슬 줄: `{발동까지}`(= 상태 `NextBoundaryCount` − 지금 누계), `{밀림}`(`PushDistance`). 수치는 Core 상태·`LavaChainGimmickSpec`에서만 읽는다. 방향은 화살표가 보인다.

### LC7 소리

소리 표 `CombatEventSounds`에 `LavaChainWarning`·`LavaChainContact` 두 함수. 맞는 슬롯이 없어 다른 기믹처럼 기존 슬롯을 임시로(계획에서 고름) — 사운드 작업자 안내에 새 슬롯 요청 한 줄.

### LC8 연결

`ViewTableKey`·`ViewDataBase`·`ViewDataBaseFactory` 한 줄씩, `CombatDisplayTables.LavaChain`, `CombatSceneDisplayFactory`·`CombatTraitPreviewFactory` 표시 생성 줄, `CombatFieldDisplay` 결과 끝 `Render`, `CombatEntryDeferredDisplay` 한 줄, 처리기 표 칸 `LavaChain`, 형식 표 두 줄 — Factory·ViewTableKey는 민형님 공유 새 절. LC5를 하면 미리보기 종류 `StageOf` 한 줄·배경 조회기 연결·층 표 한 줄·필드 색 칸도.

### LC9 범위 밖

- 이동·배치 미리보기의 "이 칸으로 가면 사슬에 밀림" 표시, 머리 칸을 눌렀을 때 전용 거절 안내(Core 거절 이유가 공용이면 Core 요청).
- 사슬 몸의 휨 연출(루트를 흔드는 것), 정식 재질·이펙트(민형님).
- 1장 보스·꼬리 보스·백염과의 같은 진영 종료 함께 재생은 지금 차례 규칙 그대로(새 규칙 없음) — 인계 §8.7·§8.8로 확인만.

## 3. 정할 것

| 번호 | 질문 | 권장 |
|---|---|---|
| Q-LC1 | 사슬 몸을 어떻게 그리나 | **A 프리팹을 직접 놓고 뼈를 펼침**(LC3 — 보이는 길이만큼만, 넘는 고리는 뼈 크기 0으로 숨김, 거둘 때 꼬리를 머리로 감음). B Render 이펙트 `Chain`(43)을 그대로 냄 — 30.6 길이 고정이라 짧은 경로에서도 판 밖까지 삐져나오고 끝을 맞출 수 없음. C 민형님께 의도한 쓰임새를 먼저 묻고 그동안 머리·화살표·밀림만 |
| Q-LC2 | 경고 때 경로 칸 | **A Core 미리보기 종류를 우리가 더해 경로 칸을 칠함**(LC5, 포효 예고 RF-a 꼴 — Core 변경이라 사용자 허락이 필요). B 머리 + 방향 화살표만(칸 없음, Core·층 무변경). C 판 끝까지 칸을 칠함(벽 무시 — 틀린 칸이 보임) |
| Q-LC3 | 쉴 때 머리 모습 | **A 같은 사슬 프리팹을 짧게**(한 칸 길이, 방향 = 경고 방향, 없으면 마지막으로 뻗은 방향). B 머리 프리팹 칸을 따로 두고 민형님께 아트 요청(그동안 임시 프리팹) |
| Q-LC4 | 거둠 동안 다음 사건 | **A 행동 실행 — 거둠이 끝나야 다음 사건**(0.3초쯤, 차례가 단순). B 막지 않는 곁들임 — 같은 결과의 경고 화살표를 거둠 끝까지 미루는 장치가 필요(백염 꼴) |
| Q-LC5 | 밀림 모양 | **A 지금 밀림 걸음 그대로**(옆으로 미끄러짐 + 젖힘). B 작렬처럼 빠른 밀림 이동 종류 — 사슬 밀림을 가려낼 원인 칸이 Core 사건에 없어(Forced, 특성 없음) 결과 시작 해석이 하나 더 필요 |
| Q-LC6 | 값 자리 | **A 새 View DB 표 `LavaChainVisual`**(기믹마다 표 하나). B 전투 연출 설정 표에 묶음 |
| Q-LC7 | 확인용 전투 | **A 사용자가 `Test` 스테이지의 `lavaChain.enabled`를 켜고 머리 칸을 배치 구역 밖 걸을 수 있는 칸으로**(커밋하지 않음) |

## 4. Phase(안)

- **LC-a 값:** `LavaChainVisual` 표 코드·에셋·연결 줄(LC1·LC8 일부). 화면 변화 없음.
- **LC-b 표시:** `FieldLavaChainPresenter`·몸 부품 `FieldLavaChainBody`·화살표·결과 끝 `Render`·진입 연출(사건 없이 결과 끝에 머리가 새 칸·방향으로 나타남). 뼈 펼치기를 여기서 Unity로 먼저 확인.
- **LC-c 재생:** 형식 표 두 줄·처리기·조각 둘·소리(LC4·LC7).
- **LC-d 경고 경로(Q-LC2 A일 때만):** Core 미리보기 종류·결과·Buffer 요청 한 줄(Core 전달 문서 기록) → View 배경 조회기·층·색·정렬 순서 한도 올리기.
- **LC-e 호버·문서:** 설명·토큰(LC6), 폴더 배치 안내, 공유(민형님 Factory·`Chain` 이펙트 안 씀·`Chain_Rig` 안쪽 RigBuilder, 호진님 View DB 표, 사운드 작업자, LC-d를 했으면 천명님), 묶음 끝 검토.

새 시험은 쓰지 않는다, 전투 View라 MSBuild도 돌리지 않는다 — 컴파일·재생은 Unity에서 사용자가 확인.

착수 조건: 작업 트리에 1장 보스 SW 변경이 커밋 전으로 남아 있고 같은 파일을 많이 고친다(`CombatEventTypeTable`·`CombatEventHandlerTable`·`CombatFieldEventPorts`·`CombatFieldDisplay`·`CombatSceneDisplayFactory`·`CombatTraitPreviewFactory`·`ViewTableKey`·`ViewDataBase(Factory)`·`CombatDisplayTables`·`FieldHighlightLayers`·`FieldColorsData`·`CombatEntryDeferredDisplay`). SW 커밋 뒤가 낫다. 꼬리 보스 연결 줄 묶음과는 층 비트·형식 표가 겹친다 — 먼저 착수한 쪽이 커밋한 뒤 다른 쪽.

## 5. 7기준 미리 보기

- SSOT: 방향·경로·접촉 대상·밀림 끝·생존·마지막 머리는 Core 사실·사건만 쓴다. 경고 경로 칸도 Core 예보(LC5)라 막는 칸 규칙 사본이 없다. 사슬 지금 끝은 Presenter 한 곳.
- SOLID: 값(표)·표시(Presenter)·몸(뼈 펼치기 부품)·재생(처리기·조각 둘) 넷, 처리기 표·형식 표에 한 줄씩 더하는 확장.
- FW: 새 표는 기존 View DB 표 등록 꼴, 연결 줄만 Factory. LC5의 Core 미리보기는 기존 미리보기 종류 등록 꼴.
- 독립성: 밀림·추락·사망은 지금 공용 길이라 사슬 코드가 그 길을 바꾸지 않는다(공용 길을 바꾸면 모든 기믹 회귀 — 인계 §7). 사슬 값을 바꿔도 다른 기믹 코드 무변경.
- 캡슐화: 처리기는 좁은 창구 `ICombatLavaChainField`만, 몸 부품의 뼈·인스턴스는 밖에 안 보임.
- If/Tick: 조각은 실행 동안만 돌고 평소 Tick 없음. LC3에서 리그를 끄면 쉬는 사슬의 매 프레임 비용도 없음.
