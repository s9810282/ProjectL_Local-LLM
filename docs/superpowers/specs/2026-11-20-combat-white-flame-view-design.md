# 전투 백염(하얀 불꽃) View 대응 설계 (초안)

- 날짜: 2026-11-20
- 상태: **구현 완료(WF-a~WF-d, 컴파일 미확인, 구현 메모 §6). 결정 완료(2026-11-20 사용자 "권장안대로 하되, 불꽃의 모습은 Effect일 수도 있음 창구 열어놔줘" = Q-WF1~Q-WF7 A + WF10 불꽃 모습 창구 — §3.1).** 코드·에셋 변경 없음. Task 계획 [white-flame-view-plan](../plans/2026-11-20-combat-white-flame-view-plan.md) 작성.
- 요청: 사용자 "기믹. 하얀 불꽃 코어상 구현 내용 확인해줘" → "설계 시작"
- Core 원본: 천명님 `730ee91a8`(2026-11-18), [Core 설계](2026-11-18-white-flame-core-design.md), [Core → View 인계](../handoffs/2026-11-18-meteor-lava-chain-lava-eruption-core-view-handoff.md) §1·§5·§6~§8
- 기준 구조: 용암 분출([lava-eruption-view-design](2026-11-19-combat-lava-eruption-view-design.md) — 상태 HUD 먼저, 기믹마다 View DB 표, 동시 묶음 규칙 LE9, 대상별 기다림 LE10), 이동 플랫폼([pillar-platform-view-design](2026-11-18-combat-pillar-platform-view-design.md) — 판 위 몸을 프레임 조각으로 옮김, 원본마다 인스턴스, 화살표 프리팹), 메테오([meteor-view-design](2026-11-19-combat-meteor-view-design.md) — 경고 층·호버 사실)

## 1. 확인한 사실 (코드 대조)

### 1.1 Core 규칙

| 항목 | 값·규칙 | 원본 |
|---|---|---|
| 작성 | 스테이지 SO `whiteFlame` 칸: 켜기, 불꽃 수 1~3, 시작 칸 목록(비우면 무작위) | `WhiteFlameGimmickAuthoring`·`WhiteFlameGimmickSpec` |
| 시작 자리 | 걸을 수 있고 플랫폼이 아닌 칸, 서로 다름. 벽·낭떠러지·구조물·플랫폼·막는 기믹·꼬리 칸은 안 됨. 유닛이 선 칸은 됨(설치 때는 아무것도 주지 않음) | `WhiteFlameMovement.Board.BlockedReason` |
| 불꽃 상태 | 불꽃마다 `FlameId`(1부터)·`Cell`·`RemainingCooldown`(0 = 흰, 1~3 = 검)·`Heading`(상하좌우 하나 또는 없음). 처음엔 모두 흰색이고 첫 방향이 이미 있음 | `WhiteFlameGimmickState`·`WhiteFlameMember` |
| 시점 | 진영 끝마다(플레이어·적 따로) 두 번: `EndOccupancy`(획득·이동, 메테오·분출·사슬이 끝난 위치에서) → 정리 → `Warning`(다음 방향) | `CombatTurnCalculator.ResolveEndBoundary`·`WhiteFlameGimmickRule.RunsAt` |
| 획득 | 흰 불꽃 칸에 서 있는 생존 필드 유닛 모두(진영 무관)가 백염 상태를 얻음. 획득을 이동보다 **먼저** 전부 처리 | `WhiteFlameGimmickRule.Resolve` |
| 이동 | 방향대로 2칸(가운데 → 도착). 길이 막히면 제자리. 불꽃 번호 순서로 예약(앞 불꽃의 실제 도착 칸·아직 안 정한 불꽃의 시작 칸) | `WhiteFlameMovement.ResolveDestinations` |
| 색 | 획득된 불꽃은 이동 **전에** 검게(쿨다운 3). 검은 불꽃은 진영 끝마다 1씩 줄고, 3번째 끝에는 이동·접촉 **뒤에** 흰색 | `Resolve`·인계 §5 |
| 화상(쓸기) | 움직인 검은 불꽃이 지나간 두 칸(가운데·도착)의 유닛에게 화상 3회. 그 불꽃을 획득한 유닛은 그 이동에서 제외. 제자리 불꽃은 쓸지 않음 | `Resolve.Burn` |
| 화상(진입) | 걷거나 밀려 검은 불꽃 칸에 들어오면 화상 3회(보통 도착 길). 이동 되돌리기면 화상도 되돌아감 | `ApplyEntry`·`CollectEntryReceipts` |
| 백염 상태 | `StatusEffectKey.WhiteFlame = 22`(버프) — 적이 이 유닛 칸을 **직접** 고를 수 없음(방향형 샷건 단독 대상·다른 칸 대포 스플래시는 맞음), 사거리 고정 1(대포 2, 최소 사거리 유지). 얻는 즉시 걸림. 얻은 뒤 **시작한** 자기 진영 턴 2번의 끝에 사라짐. 다시 얻으면 처음부터 | `WhiteFlameStatus`·`CombatAttackQueries.FixedWhiteFlameRange`·`DirectAimFailure` |
| 적 AI | 보호를 위협 계산에 반영 | `EnemyThreatField` |

### 1.2 사건·상태 계약

- `CombatWhiteFlameEvent`(78 `WhiteFlameAdvanced`) — `Boundary.Phase`(`EndOccupancy`·`Warning`), `Expected`·`Final`(`WhiteFlameGimmickState`), `Contacts`(불꽃 ID·칸·대상·`IsPickup`, 획득이 먼저 → 쓸기 접촉이 불꽃 번호·가운데 → 도착 순). `Warning`이면 접촉 목록이 비어 있음.
- 한 `EndOccupancy`의 사건 차례(코드 `TryAdvance`·`Resolve`): `78`이 맨 앞(`events.Insert(0, …)`) → 획득 대상마다 상태 사건 `CombatTraitStateEvent`(백염) → 쓸기 접촉마다(값이 바뀔 때만) `CombatTraitStateEvent`(화상). 접촉 표지는 상태가 안 바뀌어도 `Contacts`에 남는다(인계 §5).
- `EndOccupancy` 뒤 `Final.Flames`의 `Heading`은 비어 있고, 같은 경계의 `Warning` 사건이 다음 방향을 싣는다.
- Buffer: `CombatStateData.Gimmicks`에 `WhiteFlameGimmickState`(결과 끝 맞추기 원본), `StageGimmicks`에 `WhiteFlameGimmickSpec`.
- 상태 읽기: `CharacterData.StatusEffectSnapshots`의 `WhiteFlameEffectSnapshot.Status`(`RemainingOwnTurnEnds`·`HasStartedOwnTurn`), 출처 `EffectOriginKey(StageGimmick, 기믹 ID, 80, "white-flame-{n}")`. 백염 화상도 같은 출처 꼴(`FireStatus`).

### 1.3 지금 켜면 생기는 일

- 사건 78은 형식 표에 없어 경고 뒤 건너뜀. 불꽃·방향·이동 모두 화면에 없음.
- **유닛이 불꽃을 얻는 순간 HUD가 멈춤:** 상태 22의 표시 변환이 `CombatUnitStatusFactory`에 없어 `[CombatEffectFormatters] 표시 변환이 등록되지 않았습니다`(F1). 상태 외형(`UnitStatusVisual_WhiteFlame`)도 없다.
- 표시 변환만 넣어도 아이콘 호버에서 다시 멈춤: 상태 설명 갈래(`CombatStatusDescriptionFormatter`)에 `WhiteFlameStatus` 줄이 없다(`상태 세부 표시가 없습니다`). 수명 줄(`NextOwnTurnWindow`)은 LE-a가 이미 넣었다.
- 백염 화상은 화상 표시가 있어 멈추지 않지만, 출처 이름이 "기믹 80"으로 나온다.
- 공격: 보호된 유닛 칸은 Core 범위 답(`RangeCells`)에서 이미 빠져 범위 강조에 구멍으로 보인다. 그 칸을 누르면 거절 이유 `AppointCellRejected`가 조용한 거절(`CombatActionNotice`)이라 안내가 없다.
- 데이터: `whiteFlame` 칸이 켜진 스테이지 없음(`Test`도 꺼짐). 아트: 민형님 `Script/Render/Effect/EventEffect/WhiteFlame/WhiteFlame.prefab`(흰 중심·보라 바깥, 3초 반복, Local 시뮬레이션, 바닥 기준·크기 1). Render 이펙트 표에는 없음. 검은 불꽃 아트는 없음.

## 2. 설계 (WF1~WF9)

### WF1 상태 HUD 먼저 (멈춤 막기)

- 표시 변환 한 줄: `CombatEffectFormatter<WhiteFlameEffectSnapshot>(StatusEffectKey.WhiteFlame, s => s.Status.RemainingOwnTurnEnds)`(Factory 연결 줄 — 민형님 공유).
- 상태 외형 에셋 `UnitStatusVisual_WhiteFlame`(버프, 임시 아이콘, 설명 틀 `{0}` = 남은 자기 턴 끝) + 표 등록.
- 상태 설명 갈래 한 줄: `WhiteFlameStatus value => value.HasStartedOwnTurn ? "백염 보호" : "백염 보호(다음 자기 턴부터 셈)"`.
- 출처 이름 한 줄: `StageGimmick` 80이면 백염 표의 표시 이름(백염 상태·백염 화상 둘 다). 그래서 설명 갈래 생성자가 백염 설정을 받는다(낙석·분출과 같은 꼴).
- 문구에 사거리 1·2 같은 Core 수치를 쓰지 않는다(쓰면 Core 규칙 사본). 문구는 "적이 직접 노릴 수 없음, 사거리가 짧아짐" 수준이다.
- 이 묶음만으로 켜도 멈추지 않는다 — 첫 Phase.

### WF2 값: 새 View DB 표 `WhiteFlameVisual`(설정 하나)

메테오·분출과 같은 꼴(Q-WF6 A).

| 묶음 | 칸 |
|---|---|
| 불꽃 몸 | 흰 불꽃 모습·검은 불꽃 모습(둘 다 필수). 모습마다 **프리팹 또는 이펙트 종류 중 하나**(WF10) + 위치·회전 보정(칸 표면 기준). 기본: 흰 = 프리팹 `WhiteFlame.prefab`, 검 = 임시 검은 프리팹(Q-WF2 A) |
| 방향 | 화살표 프리팹(선택 — 비우면 경로 층만), 화살표 높이 |
| 이동 | 이동 시간(2칸, 기본 0.5초) |
| 큐 | 획득 큐(자리 = 획득 유닛 몸, 획득 순간), 화상 접촉 큐(자리 = 접촉 칸, 불꽃이 그 칸에 닿는 순간), 색 바뀜 큐(선택, 자리 = 불꽃 칸) — 모두 `CombatVisualCueInput`, 비워도 됨 |
| 호버 | 표시 이름, 흰 불꽃 설명 틀, 검은 불꽃 설명 틀(토큰 WF7) |

값 검사는 Data 생성자 한 곳, 부트 DB 생성에서 실패. 코드와 에셋(`DataBaseSO/ViewGroup/WhiteFlameVisual/`·`ViewGroup.asset` 한 줄)은 한 커밋.

### WF3 표시: `Display/Map/FieldWhiteFlamePresenter`

- 불꽃마다 몸 하나(열쇠 = 기믹 ID + `FlameId`, 많아야 셋이라 풀 없음 — 플랫폼과 같음). 몸은 지금 색의 모습으로 만들고(WF10), 색이 바뀌면 그 자리에서 옛 몸을 거두고 새 색의 몸을 만든다. 자리는 칸 표면 + 그 모습의 보정.
- 방향(Q-WF3 A): `Heading`이 있으면 가운데·도착 두 칸을 새 강조 층 `WhiteFlamePath`(테두리·채우기·평소에도 그림, 필드 색 `whiteFlamePathColor`)에 넣고, 화살표 하나를 가운데 칸 위에 그 방향으로 둔다. 화살표 색은 불꽃 색을 따라 둘로(흰 경로 = 획득될 때만 탐, 검은 경로 = 반드시 탐 — Core 예보의 두 경우와 같은 뜻). 방향이 없으면 화살표·경로 없음.
- 결과 끝·설치 `Render(gimmicks, mapper)`가 `WhiteFlameGimmickState`로 몸·색·화살표·경로를 다시 맞춘다(재연결·다시 세우기 포함). 사건은 순간에 맞추고 끝에서 Buffer 값이 이긴다(메테오·분출과 같은 규칙).
- 진입 연출: 다른 기믹처럼 판이 올라온 뒤 보인다(`CombatEntryDeferredDisplay` 한 줄).
- 필드 창구 `CombatFieldEventPorts`에 좁은 계약 `ICombatWhiteFlameField` 한 칸(설정·`BeginMove`·`TickMove`·`SetBlack`·`ShowHeadings`·칸 자리).

### WF4 재생: 사건 형식 표 한 줄 + 처리기 `CombatWhiteFlameEventHandler`

| 단계 | 처리 |
|---|---|
| `EndOccupancy` | 한 실행 안에서: ① 화살표·경로를 끔 ② 획득 접촉마다 획득 큐, 획득된 불꽃을 검게(`Expected` 흰 → `Final` 검) ③ 움직이는 불꽃을 `Expected.Cell` → `Final.Cell`로 이동 시간 동안 옮김(제자리·막힌 불꽃은 안 움직임) ④ 쓸기 접촉마다 불꽃이 그 칸에 닿는 순간(가운데 = 이동 시간 절반, 도착 = 끝) 화상 접촉 큐 ⑤ 이동이 끝나면 쿨다운이 끝난 불꽃을 희게(`Expected` 검 → `Final` 흰) |
| `Warning` | 화살표·경로를 `Final.Flames`의 방향으로 맞춤. 바로 완료 |

- 이동은 조각 `Presentation/Pieces/CombatWhiteFlameMovePiece`(플랫폼 `CombatPlatformFramePiece` 꼴, 몸 자리만 옮김 — 유닛을 빌리지 않음). 모양은 2칸 직선 등속(Q-WF5 A).
- 78은 주체가 없어 지금 규칙대로 묶음 밖 장벽이다. 사건은 획득 순간에 바로 완료하고, 불꽃 이동·쓸기 접촉 큐는 막지 않는 곁들임 실행 하나로 돈다(유닛 채널을 빌리지 않음). 결과 끝이 그 실행보다 먼저 오면 `Render`가 최종 자리로 맞춘다(목적지가 같아 튀지 않음). 정한 꼴은 계획 TP-8.
- 색 바뀜·이동은 사건 사실로만 정한다(획득 여부 = `Contacts.IsPickup`, 흰/검 = `IsBlack` 비교). View가 Core 규칙을 다시 계산하지 않는다.

### WF5 아이콘 시각 (Q-WF1 A)

- 획득 대상의 백염 아이콘은 획득 순간(78 바로 뒤 상태 사건이라 그대로 바로).
- 쓸기 대상의 화상 아이콘은 **불꽃이 그 칸에 닿는 순간**: 처리기가 쓸기 접촉 대상마다 그 대상의 기다림 실행(첫 쓸기 접촉 시각만큼, 용암 분출 LE10 꼴)을 열어, 같은 대상의 뒤 상태 사건이 그만큼 밀린다.
- 대상끼리 서로 기다리지 않게 동시 묶음 규칙 하나 `CombatConcurrentGroups.AttachWhiteFlameRecipients`(분출 `AttachLavaEruptionTargets` 꼴): 각 78 `EndOccupancy` 뒤, 근원 없는 사건 중 주체가 그 사건 `Contacts` 대상인 것을 한 묶음으로.
- 한계: 획득 대상이 다른 불꽃에 쓸리기도 하면 그 대상의 백염 아이콘도 첫 쓸기 시각까지 늦는다(같은 대상 차례 규칙). 드문 경우라 받아들인다.
- 진입 화상(걸어 들어감)은 지금 길 그대로 — 도착 걸음 뒤 화상 아이콘. 진입 접촉 큐는 범위 밖(WF9).

### WF6 공격 보호: View 추가 없음

- 범위·조준은 Core 답(`AttackAims`·`RangeCells`·`BasicAttackCells`)만 쓴다. 보호 칸이 범위에서 빠지는 것, 사거리 고정, 만료 뒤 범위 복귀는 Core가 다시 답한다.
- 보호 칸 클릭은 지금처럼 조용히 거절. 전용 안내("백염 보호 중")를 내려면 Core 거절 이유를 나눠야 한다(`AppointCellRejected`는 공용) — 범위 밖, 필요하면 Core 요청.

### WF7 호버 설명

`CombatEnvironmentDescriptions`가 메테오 경고 칸과 같은 자리에서 불꽃 칸 설명을 붙인다(호버 사실 `CombatWhiteFlameHoverFact`, 메테오 `CombatMeteorHoverFact` 꼴). 토큰은 `CombatEnvironmentTokenBindings`에 백염 줄: `{쿨다운}`(검은 불꽃 남은 진영 끝 = `RemainingCooldown`), `{다음 이동}`(있음/없음 또는 방향 이름). 수치는 Core 상태에서만 읽는다. 쿨다운 숫자는 판 위에 따로 쓰지 않는다(Q-WF4 A).

### WF8 소리

소리 표 `CombatEventSounds`에 `WhiteFlamePickup`·`WhiteFlameBurn` 두 함수. 맞는 슬롯이 없어 메테오·분출처럼 기존 슬롯을 임시로 — 사운드 작업자 안내에 새 슬롯 요청 한 줄.

### WF10 불꽃 모습 창구: 프리팹 또는 이펙트 (2026-11-20 사용자 "불꽃의 모습은 Effect일 수도 있음 창구 열어놔줘")

- 값: 모습 하나 = 프리팹(`GameObject`) **또는** 이펙트 종류(Render `EffectType`) 중 정확히 하나 + 위치·회전 보정. 둘 다 비거나 둘 다 차면 Data 생성자가 거절(부트 DB 생성에서 실패). 흰·검 모습이 서로 다른 길이어도 된다.
- 자리 규칙은 하나: 칸 표면 자리 + 보정을 `CombatCuePoints.Apply`로(하붑 구름·유지 이펙트와 같은 식). 프리팹·이펙트 둘 다 같은 자리를 받는다.
- 몸의 두 구현을 표시 안 작은 부품 하나가 가른다(`FieldWhiteFlameBody` — 만들기·옮기기·살아 있나·거두기):
  - 프리팹: 불꽃 전용 루트 아래 인스턴스, `transform.position`으로 옮김, 거둘 때 지움.
  - 이펙트: 이펙트 창구 `CombatEffectWindow.Play(type, pose, CombatEffectPlacement.Stay.AsHeld())`의 손잡이, `CombatEffectHandle.MoveTo`로 옮김, `Recall`로 거둠. 재생 취소의 `StopAll`로 끊긴 몸은 다음 `Render`가 다시 낸다(살아 있지 않으면 새로) — 하붑 구름과 같은 규칙.
- Presenter·처리기·이동 조각은 어느 길인지 모른다(몸 부품만 앎). 그래서 나중에 민형님이 불꽃을 Render 이펙트로 등록하면 표 값만 바꾸면 된다(`EffectType` 새 값과 Render 이펙트 표 항목은 민형님 쪽, 이번에는 만들지 않음).
- 이펙트 길의 한계: 이펙트 창구 받침은 숨김 상태를 몸 따라가기로만 다루므로 진입 연출 동안은 `Render` 전까지 내지 않는다(지금 진입 보류 길이 그렇게 함).

### WF9 연결·범위 밖

- 연결: `ViewTableKey`·`ViewDataBase`·`ViewDataBaseFactory` 한 줄씩, `CombatDisplayTables.WhiteFlame`, `CombatSceneDisplayFactory`·`CombatTraitPreviewFactory` 표시 생성 줄, `CombatUnitStatusFactory` 표시 변환·설명 갈래 인자, `CombatFieldDisplay` 결과 끝 `Render`, `CombatEntryDeferredDisplay` 한 줄, 처리기 표 칸 `WhiteFlame`, 형식 표 한 줄, 층 표 한 줄·필드 색 칸 — Factory·ViewTableKey는 민형님 공유 새 절.
- 범위 밖: 진입 접촉 큐(검은 불꽃 칸에 걸어 들어갈 때), 이동·공격 미리보기의 "이 칸으로 가면 화상/보호" 표시, Core 예보(`HazardCellFact`) 소비, 보호 거절 안내, 검은 불꽃 정식 아트(민형님 요청).

## 3. 정할 것

| 번호 | 질문 | 권장 |
|---|---|---|
| Q-WF1 | 백염·화상 아이콘을 언제 | **A 획득 = 바로, 화상 = 불꽃이 그 칸에 닿는 순간**(WF5, 분출 LE9·LE10 꼴 — 동시 묶음 규칙 하나 + 대상별 기다림). B 불꽃이 다 움직인 뒤 한꺼번에 — 처리기만, 규칙 추가 없음. 백염 아이콘이 이동만큼 늦음 |
| Q-WF2 | 검은 불꽃 모습 | **A 임시 검은 프리팹을 우리가 만듦**(`WhiteFlame.prefab` 변형 + 색만 어둡게 한 머티리얼 사본, View 쪽 `Prefabs/Default/Environment/WhiteFlame/`에, Render 원본 무변경) + 민형님 정식 아트 요청. B 검은 칸 비우면 흰 프리팹 + 검은 불꽃 칸 강조 층(층 비트 하나 더). C 흰 프리팹 그대로 + 불꽃 위 쿨다운 숫자 |
| Q-WF3 | 다음 이동 표시 | **A 경로 두 칸 강조 층 하나 + 화살표 하나**(층 `WhiteFlamePath`). B 화살표만 — 층 비트를 쓰지 않음 |
| Q-WF4 | 검은 불꽃 쿨다운 | **A 호버 설명만**(메테오 "남은 턴은 호버만"과 같음). B 불꽃 위 숫자 |
| Q-WF5 | 이동 모양 | **A 2칸 직선 등속 미끄러짐**. B 작은 호 |
| Q-WF6 | 값 자리 | **A 새 View DB 표 `WhiteFlameVisual`**(기믹마다 표 하나). B 전투 연출 설정 표에 묶음 |
| Q-WF7 | 확인용 전투 | **A 사용자가 `Test` 스테이지의 `whiteFlame.enabled`를 켬**(시작 칸은 유닛 배치 구역 안 하나 권장, 커밋하지 않음) |

### 3.1 결정 (2026-11-20 사용자)

- **Q-WF1~Q-WF7 = A**(권장안대로).
- **추가 WF10:** 불꽃 모습은 프리팹 대신 이펙트일 수도 있어 둘 다 받는 창구를 연다. 지금 기본값은 프리팹(흰 = `WhiteFlame.prefab`, 검 = 임시 검은 프리팹).

### 3.2 층 비트 (Q-WF3 A이므로 알아 둘 것)

`FieldHighlightLayer`는 `uint`이고 지금 27번까지 쓴다. 1장 보스 설계(SW, 계획 작성·착수 전)가 28·29를 잡아 두었다. 백염 경로가 30을 쓰면 남는 것은 31 하나다. 그 뒤 층이 더 필요하면 `ulong`으로 넓히는 일이 따로 있어야 한다(층 표·팔레트·칸 상태 전체, 이번 범위 밖). Q-WF2 B를 고르면 31까지 다 쓴다.

## 4. Phase(안)

- **WF-a 상태 HUD·값:** 표시 변환·상태 외형·설명 갈래·출처 이름(WF1), `WhiteFlameVisual` 표 코드·에셋·연결 줄(WF2), Q-WF2 A면 임시 검은 프리팹. 이것만으로 켜도 멈추지 않음(사건은 아직 건너뜀).
- **WF-b 표시:** `FieldWhiteFlamePresenter`·층·색·화살표·결과 끝 `Render`·진입 연출(사건 연출 없이 결과 끝에 불꽃이 새 자리·색·방향으로 나타남).
- **WF-c 재생:** 형식 표 한 줄·처리기·이동 조각·동시 묶음 규칙·대상별 기다림·소리.
- **WF-d 호버·문서:** 설명·토큰, 폴더 배치 안내, 공유(민형님 Factory·아트 요청, 호진님 View DB 표, 사운드 작업자), 묶음 끝 검토.

착수 조건: 용암 분출 LE 묶음(지금 커밋 전)이 같은 파일 다수(`CombatUnitStatusFactory`·`CombatStatusDescriptionFormatter`·`CombatSceneDisplayFactory`·`CombatFieldDisplay`·`FieldHighlightLayers`·`FieldColorsData`·`ViewTableKey`·`ViewDataBase(Factory)`·`CombatEventTypeTable`·`CombatEventHandlerTable`·`CombatConcurrentGroups`·`CombatEntryDeferredDisplay`)를 고쳐 놓아 LE 커밋 뒤가 낫다. 1장 보스 SW와는 층 비트·층 표·형식 표가 겹친다 — 먼저 착수한 쪽이 커밋한 뒤 다른 쪽.

새 시험은 쓰지 않는다, 전투 View라 MSBuild도 돌리지 않는다 — 컴파일·재생은 Unity에서 사용자가 확인.

## 5. 7기준 미리 보기

- SSOT: 불꽃 자리·색·방향·획득·쓸기·보호 수명은 Core 사실·사건만, View는 그리기만. 흰/검 판정은 `IsBlack`, 획득은 `Contacts`, 범위는 Core 범위 답. 출처 이름은 설명 갈래 한 곳.
- SOLID: 값(표)·표시(Presenter)·재생(처리기·이동 조각)·순서(동시 묶음 규칙 한 줄) 넷, 처리기 표·형식 표·층 표에 한 줄씩 더하는 확장.
- FW: 새 표는 기존 View DB 표 등록 꼴, 연결 줄만 Factory.
- 독립성: 백염 값을 바꿔도 메테오·분출·플랫폼 코드 무변경. 이동 조각은 유닛 채널을 빌리지 않아 걸음 레인과 섞이지 않음. 공격 보호는 Core 답 그대로라 View 공격 코드 무변경.
- 캡슐화: 처리기는 좁은 창구 `ICombatWhiteFlameField`만, Presenter 안 인스턴스·화살표는 밖에 안 보임.
- If/Tick: 이동 조각은 실행 동안만 돌고, 평소 Tick 없음(불꽃 파티클은 Unity가 돌림).

## 6. 구현 메모 (2026-11-20, WF-a~WF-d, 컴파일 미확인)

실행 기록은 [계획](../plans/2026-11-20-combat-white-flame-view-plan.md) §4. 설계와 달라진 것만 적는다.

- **WF3 예고 미룸:** Core는 같은 진영 끝 경계에서 이동(`EndOccupancy`) 바로 뒤 예고(`Warning`)를 낸다. 이동은 다음 사건을 막지 않는 곁들임 실행이라, 예고를 그대로 켜면 화살표가 불꽃보다 먼저 도착 칸에 보인다. 표시가 이동 중의 예고를 미뤘다가 이동 끝에 켠다(규칙은 `FieldWhiteFlamePresenter` 한 곳).
- **WF3 크기:** 불꽃 몸은 프리팹(또는 이펙트) 크기 그대로이고 칸 크기 배율을 곱하지 않는다.
- **WF4 획득·화상 함께 받는 대상:** 가운데 칸이 다른 흰 불꽃 칸을 지나가면 그 칸의 획득 대상이 같은 진영 끝에 쓸릴 수 있다. 그 대상은 화상 기다림을 두지 않고 획득·화상을 함께 바로 보인다(기다리면 먼저 오는 획득 아이콘까지 늦어짐).
- **WF7 토큰:** 설명 틀은 숫자 토큰만 받아 `{다음 이동}` 대신 `{이동칸}`(방향 있으면 2, 막혔으면 0)을 쓴다. 방향은 화살표가 보인다.
- **WF8 소리:** 표 칸 없이 소리 표 함수 둘이 임시 슬롯을 낸다(획득 = `Haboob`, 화상 = `MineExplosion`, 화상은 사건 하나에 한 번 첫 접촉 순간).
- **층·정렬 순서:** 경로 층으로 칸 채우기 종류가 25개가 되어 `FieldSortingOrders.OutlineBase`(24)의 한도에 닿았다. 다음 채우는 층은 이 값을 먼저 올린다.
- **경로 식 사본:** Core `WhiteFlameMember.Path`가 internal이라 View 사본 하나(`Display/Map/CombatWhiteFlamePath`)를 경로 칸 표시·호버가 함께 쓴다(묶음 끝 검토 M1). 쓸기 접촉의 가운데/도착은 사본이 아니라 Core 도착 칸으로 가른다.
- **이동 번호:** 한 결과에 진영 끝 이동이 둘 이어져도 앞 이동을 끝으로 맞춘 뒤 새 이동을 시작한다(묶음 끝 검토 L4).
