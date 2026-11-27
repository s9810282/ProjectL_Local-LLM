# 전투 챕터 2 꼬리 보스 View 대응 Task 계획

- 날짜: 2026-11-20
- 설계: [tail-boss-view-design](../specs/2026-11-20-combat-tail-boss-view-design.md)(TB1~TB9, 결정 Q-TB1~Q-TB10 모두 A — 2026-11-20 사용자 "권장안대로")
- 상태: **계획 작성, 코드 착수 전.** 계획에서 정한 것 TP-1~TP-15는 사용자 확인 대상(§1). **2026-11-23 §5 휩쓸기 동작 보충(TS-0~TS-c, TP-16~TP-24) 추가 — 착수 전.** **2026-11-23 §6 휩쓸기 대상별 피격 = 꼬리 끝 각도 추적(TT-0~TT-b, TP-25~TP-34) 추가 — 착수 전.** **2026-11-23 §7 지형 분쇄 연출(TK-0~TK-b, TP-35~TP-46) 추가 — 착수 전.**
- 진행 규칙(CLAUDE.md): Phase마다 멈추고 보고. 새 시험 없음, 전투 View라 MSBuild 없음 — 보고에 "컴파일 미확인". 검토 에이전트는 묶음 끝(TB-e)에 한 번.

## 0. 착수 조건

- **다른 세션 둘이 같은 파일을 고칠 예정:** 1장 보스 패턴 SW([계획](2026-11-20-combat-stage1-boss-pattern-view-plan.md), 착수 전)와 백염 WF([설계](../specs/2026-11-20-combat-white-flame-view-design.md), 계획 작성). 겹치는 곳: `FieldHighlightLayers`·`FieldHighlightPalette`·`FieldColorsData`(+ `StageFieldView_Default.asset`)·`CombatEventTypeTable`·`CombatEventHandlerTable`·`CombatSceneEventPresenter`·`CombatFieldEventPorts`·`CombatFieldDisplay`·`CombatSceneDisplayFactory`·`ViewTableKey`·`ViewDataBase(Factory)`·`CombatConcurrentGroups`·`CombatEventSounds`. **먼저 착수한 쪽이 커밋한 뒤 다른 쪽**(TP-1).
- **강조 층 비트:** SW가 28·29, WF가 30을 잡아 두어 남는 것은 31 하나다. 꼬리 보스는 셋이 필요해 TB-b 첫 Task로 층 형식을 `ulong`으로 넓힌다(TP-2). 코드 대조: `uint`는 열거 선언 한 곳뿐이고, 층 표 검사는 `Enum.GetValues` 순회라 형식과 무관하다.
- 지금 작업 트리: 용암 분출 LE는 커밋됨(`841604483`). 커밋 전 파일은 `Test.asset`·`PlayerLoadout_1`·FMOD 캐시·글꼴(이 작업과 무관).
- 확인용 진입(TP-14): 사용자가 `Stage_Chapter2_Regular` Root의 전투 상세를 `Combat_Chapter2_TailBoss_Draft`로 바꾼다(커밋하지 않음). Play From Boot "Dev Battle Stage = PlacedStage", 전투 정의 = 초안.

## 1. 계획에서 정한 것 (TP, 사용자 확인 대상)

| 번호 | 정한 것 | 이유 |
|---|---|---|
| TP-1 | SW·WF와는 먼저 착수한 쪽 커밋 뒤 착수 | §0 |
| TP-2 | `FieldHighlightLayer : uint` → `ulong`. 꼬리 보스 층은 32번부터(`1UL << 32`…) — SW·WF가 28~30을 써도 겹치지 않음 | 비트 모자람(설계 §4가 예고). 넓히기는 선언 한 줄 + 새 값만 `1UL` |
| TP-3 | 층 셋: `TailShatterCenter = 1UL << 32`·`TailShatterFire = 1UL << 33`(채움·평소에도 그림·덩어리, 메테오 경고 옆), `TailSweepArea = 1UL << 34`(채움·평소에도 그림, 범위 층들보다 아래 — 포효 예고와 같은 자리) | 계약 "중심과 불길을 따로" |
| TP-4 | 색 셋은 `FieldColorsData`: 중심 = 진한 빨강(0.95, 0.15, 0.1, 1), 불길 = 주황(1, 0.55, 0.1, 1), 휩쓸기 = 보라빛(0.6, 0.35, 0.95, 1), 기본 에셋 세 줄 | 색 원본은 필드 색 묶음(FC1). 값은 사용자가 조정 |
| TP-5 | 보스 외형: 새 `UnitVisual_Chapter2TailBoss.asset`(키 29)이 `UnitVisual_StageBoss1`의 프리팹·클립 묶음·반응을 빌림, 공격 표시는 비움(기본 공격 없음), 표 등록 | Q-TB1 A. 공격 표시가 없으면 공격 클립 검사도 걸리지 않음 |
| TP-6 | 꼬리 임시 모습: 고지대 `HeightGround_Center` 프리팹을 `TailBossVisual`의 꼬리 칸에 넣고 크기 보정 칸(`tailScale`, 기본 (0.6, 2.5, 0.6))으로 세운 기둥처럼 보이게 함. 새 프리팹은 만들지 않음 | Q-TB2 A. 아트가 오면 칸만 바꿈 |
| TP-7 | 표시 사실은 `CombatDisplayValueReader.Read()`가 같은 캐릭터 조회로 한 번 읽어 `CombatDisplayValues.TailBoss`에 담음(일반 전투면 null). 꼬리 보스 표시는 이것만 받음 | 계약 "같은 게시에서 두 조회" — 읽기 자리 한 곳 |
| TP-8 | 분쇄·휩쓸기 "맞는 순간" = 큐 시작 뒤 고정 시간(`shatterImpactSeconds`·`sweepImpactSeconds`, 기본 0.4). 그 순간 출처 해제 | 메테오 착지·포효와 같은 꼴. 모델 클립이 없어 클립 이벤트 대신 시간 |
| TP-9 | 꼬리 솟기·가라앉기 = 칸 바탕 아래 `tailDepth`(기본 1.5)와 칸 바탕 사이를 `tailRiseSeconds`(0.4)·`tailSinkSeconds`(0.3)로 옮기는 시간 조각. 결과 끝 `Render`는 바로 제자리 | 설계 TB3 표. 조각은 처리기 안에서 필드 창구를 부름 |
| TP-10 | 발사 해석 넓히기: `Playback/Support/CombatLavaEruptionLaunches` → `CombatLaunchMoves`(`git mv`, GUID 유지)가 용암 67과 꼬리 보스 71 둘을 등록. 이동 종류 판정 `CombatMovementKinds.Of(step, launches)`는 형식 이름만 바뀜 | Q-TB7 A. 용암 동작 무변경 |
| TP-11 | 밀림 묶음 `CombatConcurrentGroups.AttachTailSweepPushes`: 휩쓸기(75)마다 새 묶음 하나, 그 휩쓸기의 77들의 `Steps`(같은 사건 인스턴스)와 77 자신을 넣음. 규칙 자리는 진입 기록 규칙 앞(용암 `AttachLavaEruptionTargets`와 같은 자리) | 이동 원인의 휩쓸기 연결은 internal(설계 §1.2) |
| TP-12 | 접촉 부위 해석: 결과 시작 해석 새 `Playback/Support/CombatContactParts` — (공격 그룹, 대상) → 맞은 부위 목록(`Part`·`Cells`·`DeliveryIndex`, 공격 사건 `Attack.Hits[].Contacts`와 스킬 51의 `Hits`). 피격 시작·접촉 몸이 여기 한 곳만 물음 | SSOT. 피해 근원 쪽 부위 칸은 internal |
| TP-13 | 꼬리만 맞음 = 몸 피격 조립을 건너뛰고 필드 창구 `PlayTailHit`(꼬리 피격 큐: 이펙트·흔들림 자리 = 꼬리 몸 가운데)만. 체력 바·피해 숫자·사망은 그대로 보스. 둘 다 맞음 = 몸 피격 + 꼬리 큐 | Q-TB3 A. 꼬리에는 클립·자세 대여가 없어 큐만 |
| TP-14 | 확인용 진입은 일반 Root(`Stage_Chapter2_Regular`)를 바꿈 — **설계 Q-TB9 문구("보스 Root")와 다름**: 개발 진입 `PlacedStage`는 보스 역할 Root를 거절(개발 진입 설계 ④) | 코드 대조로 찾음 |
| TP-15 | ~~보스 패턴 설명은 격파 목표 상태 칸 설명(`CombatObjectiveDisplay`)에 줄 둘(다음 패턴·휩쓸기 예약·남은 임계값). 새 아이콘 없음~~ **대신함(2026-11-24):** 보스 패턴 설명의 원본은 정보창 패턴 칸이다([보스 패턴 정보창 설계](../specs/2026-11-23-combat-boss-pattern-unit-info-design.md) Q-BI6 A — 격파 목표 칸에는 넣지 않음, 구현 [계획 §4.3](2026-11-23-combat-boss-pattern-unit-info-plan.md)) | Q-TB10 A. 지금 1장 보스 포효 설명과 같은 자리 |

## 2. Phase

### TB-a 값·외형 (초안 전투에 들어갈 수 있게, 사건은 아직 건너뜀)

| Task | 내용 | 파일 |
|---|---|---|
| Ta.1 | `TailBossVisualData`(불변 값·검사)·`TailBossVisualDataSO`·`TailBossVisualDataTableSO`·조회 `TailBossVisualTable`·`ITailBossVisualTableQuery` | 새 `DataBaseSystem/Data/View/Table/TailBoss/`(+ `.meta`), `Queries/…`(메테오 표 꼴) |
| Ta.2 | 칸: 꼬리 프리팹(필수)·`tailScale`·위치·회전 보정·`tailDepth`·솟기/가라앉기 시간·꼬리 피격 큐, 중심 표지 프리팹(선택)·표지 크기·높이·경고 큐, 분쇄 큐·`shatterImpactSeconds`, 휩쓸기 큐·`sweepImpactSeconds`·범위 화살표 프리팹(선택), 소리 프리셋 넷(기본 -1), 이름·경고/꼬리 설명 틀 | 위 |
| Ta.3 | 연결 줄: `ViewTableKey.TailBossVisual`, `ViewDataBase` 조회 속성, `ViewDataBaseFactory` 한 줄, `CombatDisplayTables.TailBoss` | 민형님 연결 줄 셋 |
| Ta.4 | 에셋: `DataBaseSO/ViewGroup/TailBossVisual/TailBossVisualDataTable.asset`·`Item/TailBossVisual_Default.asset`(+ `.meta`), `ViewGroup.asset` 한 줄(코드와 한 커밋, TP-6) | |
| Ta.5 | 보스 외형 `UnitVisual_Chapter2TailBoss.asset`(+ `.meta`)·`UnitVisualDataTable` 한 줄(TP-5) | |
| Ta.6 | 색 세 칸(TP-4)·기본 에셋 세 줄 | `FieldColorsData`·`StageFieldView_Default.asset` |

Ua: 컴파일, 부트 DB 생성, 초안 전투 진입(보스가 맨 위 가운데 3×3에 서 있음), 일반 스테이지·1장 보스 화면 그대로. 사건 69~77 경고 로그는 아직 남음.

### TB-b 표시 (결과 끝에 경고·꼬리·휩쓸기 범위가 나타남)

| Task | 내용 |
|---|---|
| Tb.0 | 층 형식 `ulong`(TP-2) |
| Tb.1 | 층 셋(TP-3)·색 종류 셋·팔레트 세 줄·층 표 세 줄 |
| Tb.2 | 표시 사실 읽기(TP-7): `CombatDisplayValues.TailBoss`, `Read()` 한 줄 |
| Tb.3 | 계약 `Display/Map/ICombatTailBossField` — `Settings`, `ShowWarning(center, fireCells)`, `ClearWarning()`, `ShowTail(cell)`·`HideTail()`, 꼬리 높이 조각용 `SetTailDepth(t)`, `ShowSweepArea(area)`·`ClearSweepArea()`, `PlayTailHit(…)`, `TryGetTailBody(out body)` |
| Tb.4 | 표시 `Display/Map/FieldTailBossPresenter` — 경고 층·표지, 꼬리 인스턴스 하나(칸 바탕 높이, `tailScale`), 휩쓸기 층·칸마다 화살표(Q-TB4 A: `PendingSweep`이거나 보스 호버 중일 때만), `Render(presentation, mapper)`(null이면 모두 끔), `Clear`·`Release` |
| Tb.5 | 조립: `CombatSceneDisplayFactory` 생성 줄, `CombatFieldDisplay` 결과 끝 `Render`·정리 목록, `CombatFieldEventPorts.TailBoss`, `CombatTraitPreviewFactory` 한 줄 |
| Tb.6 | 보스 호버 때 휩쓸기 범위: 유닛 호버 소유자가 보스를 고를 때 필드 창구에 "범위 보이기"를 알림(입구 자리는 Tb.6 착수 때 `CombatUnitRangeHover`의 호버 표시 계약에 한 줄) |

Ub: 첫 아군 턴 결과 끝에 경고 중심·불길 칸, 첫 적 턴 뒤 낭떠러지(결과 끝)·꼬리, 임계값을 넘긴 뒤 휩쓸기 범위·화살표, 보스 호버 때 범위, 재진입해도 같은 칸, 보스 사망·포기 뒤 모두 꺼짐.

### TB-c 재생 (사건 시점 연출)

| Task | 내용 |
|---|---|
| Tc.1 | 사건 형식 표 아홉 줄 → 처리기 칸 `TailBoss`: 70·75 = 행동 시작·행위자 보스·출처 열기(`new CombatAttackSource(BossId, AttackGroup, null)`), 74·76 = 주체 대상·근원 `Origin`, 71·77 = 주체 대상, 69·72·73 = 묶음 밖 |
| Tc.2 | 처리기 `Playback/Handlers/CombatTailBossEventHandler` — 73 경고 켬·큐·소리, 70 조립(분쇄 큐 → `shatterImpactSeconds` 뒤 출처 해제·경고 끔, 완료 = 맞는 순간), 69 갈래(솟기·취소 = 경고만 끔·가라앉기·`Finished` = 모두 끔), 75 조립(범위 켬 → 큐 → 해제 → 범위 끔), 74·76·71·77 사실만 |
| Tc.3 | 낭떠러지(72): 지형 갈래 `CombatTerrainChanges.TryGetShatterCliff(e, out expected, out final)` 하나, 사실 처리기가 `Expected` null이면 새 원본으로 더하고(기둥 잔해 `TryAdd` 길), 아니면 `ShowChanged` |
| Tc.4 | 착지 이동(TP-10): `CombatLaunchMoves`가 71마다 바로 뒤 같은 대상의 강제 `Moved`를 등록 |
| Tc.5 | 밀림 묶음(TP-11) |
| Tc.6 | 처리기 표 칸·Presenter 생성 줄, 소리 표 함수 넷(`TailShatterWarning`·`TailShatter`·`TailRise`·`TailSweep`, 임시 슬롯은 메테오와 같은 것) |

Uc(계약 체크리스트 1·5·6·7번): 경고 순간·유닛을 옮겨도 고정, 분쇄 맞는 순간에 중심·불길 피해가 함께 반응 → 중심 유닛이 뛰어 착지(또는 추락) → 낭떠러지 → 꼬리 솟음. 중심이 막힌 경우·후보 없는 경고는 경고만 사라짐. 회수 → 휩쓸기 순서, 대상이 함께 밀림·벽 멈춤·대각선·추락이 Core 걸음과 같음, 다음 아군 턴 새 경고. 반응 중 전투 끝·포기에 겹침 표시 꺼짐.

### TB-d 접촉 부위 (꼬리를 맞히는 공격)

| Task | 내용 |
|---|---|
| Td.1 | 부위 해석 `CombatContactParts`(TP-12)를 Presenter 결과 시작·취소·끝에 맞춤(다른 결과 시작 해석과 같은 자리) |
| Td.2 | 피격 시작(`CombatHitStart`)이 꼬리만이면 몸 조립 대신 `PlayTailHit`, 둘 다면 둘 다(TP-13). 사망은 그대로 몸 |
| Td.3 | 투사체 접촉 몸: 꼬리 접촉 대상은 꼬리 몸(`TryGetTailBody`)으로 접촉 시각을 구함(직선 `CombatShotRoute`·투사체 해제 `CombatProjectileContacts`의 몸 조회 자리 — 착수 때 자리 확정, 일반 유닛은 무변경) |
| Td.4 | 꼬리 칸 호버·정보창: 칸 → 캐릭터를 찾는 곳(`CombatUnitRangeHover`·`CombatEnvironmentHover`·선택) 앞에 "표시 사실의 `TailCell`이면 `BossId`" 함수 하나(`Display/Map/CombatTailBossCells.OwnerAt`). 입력에 표시 사실을 넘기는 자리는 착수 때 정함(입력 사실 묶음에 한 칸 또는 표시 창구 읽기) |
| Td.5 | 조준은 지금 `ForCell(호버 칸)` 그대로 — 확인만 |

Ud(체크리스트 2·3·4번): 꼬리를 겨눴을 때·몸을 겨눴을 때 미리보기·피격이 그 부위에 나오고 체력 바는 하나, 둘 다 맞으면 순번대로, 첫 피격이 치명이면 사망·완료 한 번. 꼬리 낭떠러지를 메워도 꼬리 남음·배치 거절, 회수 뒤 칸이 다시 됨. 가시 폭탄: 부착 하나(몸 위, Q-TB8 A), 폭발 자리 = Core `Center`.

### TB-e 호버·문서·검토

| Task | 내용 |
|---|---|
| Te.1 | 보스 설명(TP-15)과 경고 칸·꼬리 칸 환경 설명(`CombatEnvironmentText` 두 줄), 토큰 `{분쇄 피해}`·`{불길 피해}`·`{휩쓸기 피해}`·`{남은 임계값}`·`{휩쓸기 예약}`(값은 `TailBossPatternSpec`·표시 사실). `TailBossPatternSpec`은 `CombatStateData`에서 internal이라 표시 사실 밖 값이 필요하면 Core 전달 문서 요청으로(착수 때 확인). **2026-11-24: Core 요청 필요 없음** — 값은 Core 표시 사실 `Patterns`(천명님 `20bbea5bb`)가 준다. 보스 설명(TP-15)은 보스 패턴 정보창이 대신함 |
| Te.2 | 폴더 배치 안내(새 파일 자리·§2 규칙 "꼬리 보스"), 설계 구현 메모 |
| Te.3 | 공유(미전달): 민형님 Factory 공유 새 절(연결 줄·보스·꼬리 모델 요청), 호진님 View DB 표 메모(새 표·발사 해석 이름 바꿈), 천명님 Core 전달 문서 새 절(View 대응 완료 범위·계약 체크리스트 결과 자리·질문), 사운드 작업자 안내 한 줄 |
| Te.4 | 묶음 끝 검토(새 에이전트 하나, 7기준) → 보고 |
| Te.5 | 평가 아티팩트 '적용 기록'은 평가 목록 밖 기능이라 차수 없음(보고만) |

Ue: 보스 상태 칸·경고 칸·꼬리 칸 호버 설명, 숫자가 SO 값과 같음. 체크리스트 7번 마지막(일반 스테이지·1장 보스 재진입) 다시.

## 3. 커밋 묶음(사용자)

1. TB-a 코드 + 에셋 + `ViewGroup.asset` + 보스 외형·표 + 색 칸·에셋(없으면 DB 생성 실패).
2. TB-b(층 `ulong` 포함)·TB-c(`CombatLaunchMoves` 이름 바꿈은 `.meta`와 함께).
3. TB-d·TB-e.
- `Stage_Chapter2_Regular` 확인용 변경은 넣지 않는다(TP-14). 운영 스테이지 2299 연결은 범위 밖(설계 §5).

## 4. 실행 기록

### 4.1 TB-a~TB-d 새 파일 먼저 (2026-11-20 사용자 "TB-d 까지 진행" → "새 파일 먼저", 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

**왜 새 파일만인가:** 착수 때 1장 보스 SW 세션이 같은 기존 파일 13곳 + `UnitVisualDataTable.asset`·`ViewGroup.asset`을 고치는 중이었다(마지막 수정 14:10). TP-1대로 기존 파일은 SW 커밋 뒤에 고치고, 지금은 겹치지 않는 새 파일만 둔다(사용자 결정).

**새 파일이 지금 컴파일을 깨지 않게:** 새 `.cs`는 모두 통째로 `#if PROJECTL_TAIL_BOSS_VIEW … #endif`로 묶었다. 이 기호는 어디에도 정의하지 않아 Unity 컴파일에서 빠진다(SW 세션의 Unity 확인을 막지 않음). 아직 없는 이름(큐 칸 `CombatCueEvent.TailBoss`, 강조 층 셋, 소리 함수 넷)을 이미 쓰고 있어서, **연결 줄을 넣는 같은 묶음에서 `#if` 줄 둘을 지워야 한다.** `.meta`는 Unity가 만든다(새 폴더 `DataBaseSystem/Data/View/Table/TailBoss/`·`Item/` 포함).

| 새 파일 | 계획 | 내용 |
|---|---|---|
| `DataBaseSystem/Data/View/Table/TailBoss/Item/TailBossVisualDataSO.cs` | Ta.1·Ta.2 | `TailBossVisualData`(불변 값·검사) + `TailBossVisualDataSO`(입력·툴팁) |
| `DataBaseSystem/Data/View/Table/TailBoss/TailBossVisualDataTableSO.cs` | Ta.1 | 설정형 표 |
| `DataBaseSystem/Queries/ViewDataBase/ViewTable/TailBossVisualTable.cs` | Ta.1 | 조회 `ITailBossVisualTableQuery`·`TailBossVisualTable`(아이템 정확히 하나) |
| `DataBaseSO/ViewGroup/UnitVisual/Item/Enemy/UnitVisual_Chapter2TailBoss.asset`(+ `.meta`) | Ta.5 | 키 29, `UnitVisual_StageBoss1`의 프리팹·반응·클립 묶음·사망 소리를 빌림, 공격 표시·공격 소리 비움(TP-5). **표 등록 전**이라 DB에 안 들어감 |
| `ViewSystem/Combat/Display/Map/ICombatTailBossField.cs` | Tb.3 | 필드 창구 |
| `ViewSystem/Combat/Display/Map/FieldTailBossPresenter.cs` | Tb.4 | 경고 층 둘·표지, 꼬리 인스턴스(칸 바탕 + 솟은 정도), 휩쓸기 층·화살표(예약·호버·사건 중에만), `Render`·`SetInspected`·`Clear`·`Release` |
| `ViewSystem/Combat/Presentation/Pieces/CombatTailMotionPiece.cs` | Tc.2 | 꼬리 솟기·가라앉기 시간 조각(TP-9) |
| `ViewSystem/Combat/Presentation/Pieces/CombatTailBossMarkPiece.cs` | Tc.2 | 맞는 순간 경고 끄기·휩쓸기 범위 끝내기(시간 없음) |
| `ViewSystem/Combat/Playback/Handlers/CombatTailBossEventHandler.cs` | Tc.2 | 73·70·69·75 처리(74·76·71·77은 사실만) |
| `ViewSystem/Combat/Playback/Support/CombatContactParts.cs` | Td.1 | 결과 시작 부위 해석(TP-12) |
| `ViewSystem/Combat/Display/Map/CombatTailBossCells.cs` | Td.4 | 꼬리 칸 → 보스(`TryGetOwnerAt`) |

**계획과 다른 점(2026-11-21 사용자 "이대로 둠" — D-1~D-7 그대로 확정):**

- D-1 **큐 칸은 하나(`CombatCueEvent.TailBoss`, Start만·자리 EventCell만)**. 1장 보스 SW가 같은 꼴(`Stage1Boss = 22`)로 했다. 경고·분쇄·불길·휩쓸기·꼬리 피격 큐가 모두 이 칸 규칙을 지난다. 처리기는 큐를 사실 시점에 곁들임(`PlayAccent`)으로 내고, 맞는 순간은 기다림 조각으로만 정한다.
- D-2 **불길 큐를 따로 둠**(`fireCues`, 칸마다 이펙트, 흔들림 금지). 설계 TB1의 "분쇄 큐(중심·불길 칸 이펙트)"를 중심 큐와 불길 큐 둘로 나눔 — 칸마다 흔들리지 않게.
- D-3 **소리 프리셋 칸 없음.** 계획 Ta.2의 "소리 프리셋 넷"은 빼고 메테오처럼 소리 표 함수 넷(`CombatEventSounds.TailShatterWarning`·`TailShatter`·`TailRise`·`TailSweep`)만 둔다.
- D-4 **휩쓸기 화살표 프리팹이 비면 화살표 없음**(설계 TB1의 "비면 넉백 화살표 프리팹"을 따르지 않음 — 표시가 필드 설정 표를 따로 받아야 해서). 에셋에 넉백 화살표 프리팹을 넣으면 같은 모습.
- D-5 **분쇄·휩쓸기는 출처 Gate를 열지 않는다.** 사건 형식 표의 출처 칸(묶음 대응)만 쓰고, 처리기는 맞는 순간까지 기다리는 조립의 완료로 사건을 끝낸다 — 가시 폭탄 폭발·메테오 착지와 같은 꼴(`CombatHitGate`는 공격 연출이 있을 때만 엶). 피해 묶음은 그 뒤 함께 시작한다.
- D-6 **분쇄 순간 강조(`CollectHighlight`) 없음.** 경고 층이 맞는 순간까지 칸을 보이므로 재생 강조를 겹치지 않는다.
- D-7 꼬리 크기 = 프리팹 × `tailScale` × 칸 배율(`TerrainCellScale`) — 타일 위 지형과 같은 규칙.

**코드 대조로 바로잡은 것:** 휩쓸기 밀림 걸음은 휩쓸기(행동 시작) 뒤 다음 행동 전까지의 이동이라 이미 "출처 이동 후속"으로 그 출처 묶음에 든다(`CombatHitFollowUps`). 함께 밀리지 못하게 막는 것은 대상 사이에 끼는 밀림 요약(77, 근원 없음 = 묶음 밖 장벽)이다. 그래서 TP-11의 규칙은 "77을 같은 휩쓸기 묶음·그 대상 주체에 붙이기"만 하면 된다(77의 `Steps`가 비면 — 면역 — 휩쓸기 출처 열쇠의 묶음).

### 4.2 SW 커밋 뒤 넣을 연결 줄 (다음 묶음)

| 파일 | 넣을 것 | 계획 |
|---|---|---|
| 새 `.cs` 열하나 | `#if PROJECTL_TAIL_BOSS_VIEW`·`#endif` 지움 | — |
| `CombatPresentationCueRules.cs` | `TailBoss = 29`(Start만, EventCell만) + `AllowsAnchor`·`AllowsPoint` 한 줄씩 — 23~28은 백염·기둥·모래지옥·분기공이 썼다(2026-11-23 확인, 처음 적은 23을 고침) | D-1 |
| `ViewTableKey`·`ViewDataBase`·`ViewDataBaseFactory` | `TailBossVisual` 한 줄씩 | Ta.3 |
| `CombatDisplayTables` | `TailBoss` | Ta.3 |
| 에셋 | `DataBaseSO/ViewGroup/TailBossVisual/TailBossVisualDataTable.asset`·`Item/TailBossVisual_Default.asset`(+ `.meta`, 꼬리 = `HeightGround_Center`), `ViewGroup.asset` 한 줄, `UnitVisualDataTable.asset`에 키 29 한 줄 | Ta.4·Ta.5 |
| `FieldColorsData`·`StageFieldView_Default.asset` | 색 셋 | Ta.6 |
| `FieldHighlightLayers` | `: ulong`, 층 셋(32~34)·층 표 세 줄 | Tb.0·Tb.1 |
| `FieldHighlightPalette` | 색 종류 셋 | Tb.1 |
| `CombatDisplayValues`·`CombatDisplayValueReader` | `TailBoss` = `state.ReadTailBossPresentation(_characters)` | Tb.2 |
| `CombatFieldDisplay` | 생성·결과 끝 `Render(values.TailBoss, mapper)`·`Clear`·`Release` | Tb.5 |
| `CombatSceneDisplayFactory`·`CombatTraitPreviewFactory` | Presenter 생성 줄 | Tb.5 |
| `CombatFieldEventPorts` | `TailBoss` 칸 | Tb.5 |
| `CombatUnitRangeHover`(또는 호버 표시 계약) | 보스 호버 때 `SetInspected(true/false)` | Tb.6 |
| `CombatEventTypeTable` | 아홉 줄(Tc.1, 72는 `Facts`) | Tc.1 |
| `CombatEventHandlerTable`·`CombatSceneEventPresenter` | 처리기 칸 `TailBoss`·생성 줄, 결과 시작·취소·끝에 `CombatContactParts` | Tc.6·Td.1 |
| `CombatTerrainChanges`·`CombatFactEventHandler` | 낭떠러지(72) 갈래 | Tc.3 |
| `CombatLavaEruptionLaunches` → `CombatLaunchMoves`(`git mv`)·호출처 셋 | 71 등록 | Tc.4 |
| `CombatConcurrentGroups` | 77 붙이기 | Tc.5(§4.1 바로잡음) |
| `CombatEventSounds` | 함수 넷(임시 슬롯) | Tc.6 |
| `CombatHitStart` | 꼬리만 = 꼬리 큐만, 둘 다 = 몸 + 꼬리 큐 | Td.2 |
| 투사체 접촉 몸 조회 자리 | 꼬리만이면 `TryGetTailBody` | Td.3 |
| 호버·정보창·환경 설명의 칸 → 캐릭터 찾기 | `CombatTailBossCells.TryGetOwnerAt` 먼저 | Td.4 |

Ua~Ud 확인은 이 연결 묶음 뒤에 한 번에(계획 §2의 확인 목록 그대로).

## 5. 휩쓸기 동작 보충 (설계 §7 TB10~TB12, 2026-11-23)

- 결정: Q-TB11~Q-TB14 모두 A(2026-11-23 사용자 "권장안대로"). 상태: **계획 작성, 코드·에셋 착수 전.** 계획에서 정한 것 TP-16~TP-24는 사용자 확인 대상.
- 착수 조건(2026-11-23 git 확인): 1장 보스 SW(`3a89066b3`·`6b28d7717`·`222daae53`)·분기공(`f900cb03d`)·모래지옥(`94f8dd3b8`)이 커밋돼 §4.2 연결 줄 묶음을 지금 넣을 수 있다. 큐 칸은 28까지 차서 꼬리 보스 = 29(§4.2 표 고침).
- 휩쓸기 클립 `Prefabs/Characters/New/Enemy/Stage2Boss/Animation/Snake_Flowing_Return_Final.anim`: 4.4초·30fps·반복 꺼짐·**이벤트 없음**·Animator 루트 곡선 없음, 뼈 경로는 공격 클립과 같은 `TailBoss_Rig/…`. 꼬리 조절 뼈 `CTRL_Tail_*`가 있어 모델 몸에 꼬리가 있다(분쇄 때 꼬리 인스턴스 TB2와 겹치는지 판단 자료, 설계 §7.4).

### 5.1 계획에서 정한 것 (TP-16~TP-24)

| 번호 | 정한 것 | 이유 |
|---|---|---|
| TP-16 | 열쇠 `CombatUnitMotionKey.TailSweep = 2`만 더함. 분쇄 열쇠는 분쇄 동작 때 | 설계 §7.4, 사용자 "휩쓸기부터" |
| TP-17 | 맞는 순간을 고르는 처리기 함수 하나: 동작 줄이 있으면 클립 항목의 첫 이벤트 신호 + 그 줄 지연, 없으면 실행 시작 + `sweepImpactSeconds` | 설계 TB10 SSOT |
| TP-18 | 75 조립 = 행동 실행 + **출처 완료**(`FromSource(75, 보스, FirstRelease)`). 줄이 있으면 보스 클립 채널을 빌려 클립 조각을 둔다(기다리지 않음 — 끝까지 돌며 실행 전체 종료만 늘림). 맞는 순간에 해제 조각(`ICombatSourceLifetime.ReleaseAll`) → 범위 끄기 조각 → 큐(`CombatCueComposer`, Start = 맞는 순간)·소리 조각. **계획 D-5("출처 Gate를 열지 않음")는 75만 바뀐다** — 행동 실행은 진행 중 모든 사건을 막아서, 해제 뒤에도 클립이 도는 동안 피해·밀림이 겹쳐 시작하려면 출처 완료여야 한다(클립 공격 `CombatClipAttack`과 같은 꼴). 분쇄(70)는 분쇄 동작 때까지 D-5 그대로 | 설계 TB10 |
| TP-19 | 처리기 생성 인자 둘 더함: 유닛 표시 창구(`CombatUnitPresentationWindow` — 1장 보스 처리기와 같은 것)·출처 수명(`ICombatSourceLifetime`). Presenter 생성 줄은 §4.2 연결 묶음 안 | 동작 찾기·해제 입구 |
| TP-20 | 사실 시점(`ApplyFacts`)에는 범위 켜기만 남기고 휩쓸기 큐·소리는 조립으로 옮긴다(Q-TB13 A). 조립을 시작하지 못하면 범위를 바로 끄고 큐·소리를 그때 낸다(발구르기 `ShowStompNow` 꼴) | 시작 실패 때 범위가 남지 않게 |
| TP-21 | 보스 방향은 돌리지 않고 자세 채널은 빌리지 않는다(클립 채널만) | 설계 TB10(3×3, 둘레 전체) |
| TP-22 | 에셋(Q-TB14 A). Claude: `CombatUnitAnimation_Stage2Boss` 공격 칸 비움, `motions`에 한 줄(열쇠 2, 본 단계 몸 = `Snake_Flowing_Return_Final`, 이벤트 줄 비움 = 기본 [Event1, 0, 0]), `UnitVisual_Chapter2TailBoss.attackPresentation` 비움. 사용자: 클립 표식 셋(`ClipStart`·`ClipEvent` = 꼬리가 대상에 닿는 프레임·`ClipEnd`). **표식 전에 줄을 넣으면 부트 DB 생성이 멈춘다** → 줄은 표식 뒤(TS-b2) | 설계 TB12 |
| TP-23 | 피격·밀림 동시성은 새 코드 없이 넉백 길(밀림 앞 피격 `CombatKnockbackLeadIns` + 밀림 걸음 = 75 출처 이동 후속, 77 붙이기는 §4.1 바로잡음 그대로) | 설계 TB11 |
| TP-24 | `CombatUnitAnimationSO.motions` 툴팁·`CombatUnitMotion.cs` 문서에 TailSweep 한 줄 | 기획자 안내 |

### 5.2 Phase

| Phase | 누가 | 내용 | 화면 |
|---|---|---|---|
| TS-0 | 사용자 | `Snake_Flowing_Return_Final`에 표식 셋. 끝나면 알려 주기 | — |
| TS-a | Claude | 열쇠(TP-16)·툴팁(TP-24)·처리기 75 갈래(TP-17·TP-18·TP-20·TP-21)·생성 인자(TP-19). 처리기는 아직 `#if` 안 | 변화 없음 |
| TS-b1 | Claude | 공격 칸·공격 표시 비우기(TP-22 앞 둘) — 지금 넣어도 부트 문제 없음(공격 표시가 없으면 공격 클립 검사가 걸리지 않음) | 변화 없음 |
| TS-b2 | Claude | 동작 줄(TP-22 셋째) — TS-0 뒤 | 변화 없음(처리기 연결 전) |
| TS-c | Claude | §4.2 연결 줄 묶음 전부(큐 칸 29, Presenter 생성 줄에 TP-19 인자 둘) + `#if` 지움 | 꼬리 보스 패턴 전체가 나옴 |

Uh(휩쓸기 확인, TS-c 뒤 Ua~Ud와 함께):

1. 부트·진입 문제 없음(보스 공격 칸·공격 표시 비운 뒤).
2. 임계값을 넘긴 뒤 다음 적 턴: 꼬리가 가라앉음 → 보스가 휘두름 → 표식 프레임에 대상 모두 함께 피격하고 그 순간 밀리기 시작(젖힘·도착 뒤 폄) → 범위 꺼짐·큐·소리.
3. 벽·유닛에 막힘, 대각선, 추락, 면역(피격만), 죽는 대상(피격·사망만)이 Core 걸음과 같음.
4. 보스 반사 피해가 있으면 휘두르기 클립이 끝난 뒤 보스 피격.
5. 동작 줄을 빼면 0.4초 고정으로 같은 차례.

커밋 묶음(사용자): TS-a 코드(열쇠)와 TS-b2 에셋(열쇠 2를 쓰는 줄)은 한 커밋이거나 코드가 먼저 — 열쇠 없이 줄이 든 에셋이면 DB 생성이 멈춘다. TS-c는 §3 커밋 묶음 1~3과 함께.

### 5.3 실행 기록 — TS-a·TS-b1 (2026-11-23 사용자 "TS-a·b1 진행", 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

| 파일 | 바꾼 것 | 계획 |
|---|---|---|
| `DataBaseSystem/Data/View/CombatPresentation/CombatUnitMotion.cs` | 열쇠 `TailSweep = 2`·문서, 줄 입력 툴팁 둘에 휩쓸기 | TP-16·TP-24 |
| `DataBaseSystem/Data/View/CombatPresentation/CombatUnitAnimationSO.cs` | `motions` 툴팁에 TailSweep 한 줄 | TP-24 |
| `ViewSystem/Combat/Playback/Handlers/CombatTailBossEventHandler.cs`(아직 `#if`) | 생성 인자 둘(`CombatUnitPresentationWindow presentation`·`ICombatSourceLifetime lifetime`, `pieces` 뒤), 사실 시점은 범위 켜기만, 75 조립 `TryBeginSweep`(행동 실행 + `FromSource(75, 보스, FirstRelease)`, 맞는 순간에 해제 조각 → 범위 끝 → 큐 → 소리), 맞는 순간 원본 `SweepImpact`(동작 줄 있으면 클립 채널 대여 + 클립 조각 + 첫 이벤트 신호·지연, 없으면 `sweepImpactSeconds`), 시작 실패 `ShowSweepImpactNow`, 클래스 문서 | TP-17~TP-21 |
| `DataBaseSO/.../AnimationClip/Stage2/Enemy/CombatUnitAnimation_Stage2Boss.asset` | 공격 칸 본 단계 몸 비움(피격 칸 그대로) | TP-22 앞 |
| `DataBaseSO/.../UnitVisual/Item/Stage2/Enemy/UnitVisual_Chapter2TailBoss.asset` | 공격 표시 비움(HEAD 값과 같아짐 — 사용자가 넣었던 `CombatAttack_Melee`를 뺌) | TP-22 앞 |

- 계획과 다른 점: **휩쓸기 큐는 조립 안 큐 구성(`CombatCueComposer`)이 아니라 맞는 순간의 호출 조각(`CombatInvokePiece`)이 지금 곁들임 길(`PlayAt` → `CombatMomentCuePlayback.PlayAccent`)로 낸다.** 조립 안 구성은 이펙트·카메라 창구 인자가 둘 더 필요해 TP-19(인자 둘)를 넘는다. 큐의 Start는 그대로 맞는 순간이고, 실행 진행은 복사본을 돌아 진행 중 새 곁들임 실행을 열어도 된다(`CombatPieceRunPlayer` Tick). 휩쓸기 소리는 `CombatEventSoundPiece`.
- 처리기는 아직 `#if PROJECTL_TAIL_BOSS_VIEW` 안이라 컴파일·화면 변화 없음. 소리 함수 `CombatEventSounds.TailSweep`·사건 형식 표 75 줄·Presenter 생성 줄은 TS-c(§4.2)에서.
- 열쇠를 더한 `CombatUnitMotion.cs`는 컴파일되는 파일이다(값 하나 더함, 쓰는 곳은 아직 `#if` 안 처리기뿐).
- 보고만: 보스 공격 칸을 비워 `Stage2Boss_Attack.anim`을 참조하는 곳이 없어졌다(지우지 않음). 같은 폴더 `Stage2Boss_TailStab.anim`도 참조 0(분쇄 동작 후보).
- 다음: TS-0(사용자 표식) → TS-b2(동작 줄) → TS-c(연결 줄 묶음).

### 5.4 실행 기록 — TS-c 연결 줄 묶음 (2026-11-23 사용자 "TS-c 진행", 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

§4.2 표를 모두 넣고 새 파일 열 개의 `#if PROJECTL_TAIL_BOSS_VIEW`를 지웠다. 이제 꼬리 보스 패턴이 화면에 나온다(Unity 확인 전).

| 묶음 | 바꾼 것 |
|---|---|
| 큐·표·에셋 | 큐 칸 `CombatCueEvent.TailBoss = 29`(Start·EventCell만), `ViewTableKey`·`ViewDataBase`·`ViewDataBaseFactory` 한 줄씩, `CombatDisplayTables.TailBoss`, 새 에셋 `DataBaseSO/ViewGroup/TailBossVisual/TailBossVisualDataTable.asset`·`Item/TailBossVisual_Default.asset`(+ `.meta`, 폴더 `.meta` 둘, 꼬리 = `HeightGround_Center`, 휩쓸기 화살표 = `Prefabs/Combat/Arrow.prefab`), `ViewGroup.asset` 한 줄 |
| 색·층 | `FieldColorsData` 색 셋(+ `StageFieldView_Default.asset` 세 줄), `FieldHighlightLayer : ulong`·층 셋(32~34)·층 표 세 줄·색 종류 셋(34~36)·팔레트 셋, `FieldSortingOrders.OutlineBase` 25 → 28(채우기 종류 29개) |
| 표시 | `CombatDisplayValues.TailBoss` = 표시 값 읽기의 `state.ReadTailBossPresentation(_characters)`, `CombatFieldDisplay`(생성 인자·결과 끝 `Render`·정리·해제), `RenderObjects` 넷째 인자, Factory 둘(전투 씬·특성 확인 씬 Presenter 생성 줄), 필드 창구 칸 `TailBoss` |
| 재생 | 사건 형식 표 아홉 줄(72는 사실 칸)·처리기 칸 `TailBoss`, 처리기 표 인자, Presenter 생성 줄(`_attacks`를 출처 수명으로) |
| 낭떠러지(72) | `CombatTerrainChanges.TryGetShatterCliff`, 사실 처리기 갈래(이전 원본 없음 = 새로 더함, 있으면 종류 바뀜 길), 새 지형 입구 `FieldTerrainPresenter.ShowAdded`(바닥 교체 칸이면 그 타일만 끔), 필드 창구 `ShowTerrainAdded` |
| 착지(71) | `git mv CombatLavaEruptionLaunches → CombatLaunchMoves`(GUID 유지)가 용암 67과 꼬리 보스 71을 함께 등록, 호출처 넷 이름 바꿈 |
| 밀림 요약(77) | `CombatConcurrentGroups.AttachTailSweepPushes` — 77을 그 대상 마지막 걸음의 묶음(면역이면 휩쓸기 출처 열쇠 묶음)에 |
| 소리 | `CombatEventSounds` 넷(`TailShatterWarning`·`TailShatter`·`TailRise`·`TailSweep`, 임시 슬롯) |
| 접촉 부위 | 새 `Playback/Support/CombatTailHits.cs`(부위 해석 `CombatContactParts`를 가짐 — 결과 시작·취소·끝), 피격 시작 `CombatHitStart.TryBegin`이 꼬리만이면 꼬리 큐만(몸 피격 건너뜀), 공격 재생 몸 덮어쓰기 `CombatShotBodyOverride`(꼬리만 맞힌 탄 = 꼬리 몸) |
| 꼬리 칸·보스 호버 | 새 `Input/Contracts/ICombatTailBossInspection.cs`(구현 = 꼬리 보스 표시, 마지막으로 그린 표시 사실), `CombatInputFeedback.TailBossInspection`, 유닛 호버(꼬리 칸이면 보스, 보스 고르면 휩쓸기 범위), 클릭 정보창(`CombatSelectionDisplay.TryPickInspection`) |

**계획과 다른 점(사용자 확인 대상):**

- D-8 새 지형 입구는 기둥 잔해 길(`ShowPillarTerrain`)을 빌리지 않고 `ShowAdded` 하나를 새로 둠(기둥 전용 판단이 섞이지 않게). 이웃 모양 종류는 결과 끝에 맡김.
- D-9 입력이 꼬리 칸을 아는 자리 = 표시 쪽 좁은 계약 `ICombatTailBossInspection`(마지막으로 그린 표시 사실). 입력이 Buffer에서 따로 읽지 않음(TP-7 "읽는 자리 한 곳").
- D-10 보스 호버의 휩쓸기 범위는 호버 표시 계약이 아니라 호버 소유자가 고른 유닛이 바뀔 때 알림 — 보스는 기본 공격이 없어 Core 범위 답이 비어도 범위가 나오게.
- D-11 부위 해석은 Presenter가 직접 갖지 않고 `CombatTailHits`가 가짐(피격 시작·투사체 몸이 같은 한 곳을 묻게).
- D-12 `FieldSortingOrders.OutlineBase` 25 → 28(계획에 없던 필수 변경, 표시기 구성 검사가 멈춤).
- D-13 환경 설명 호버(`CombatEnvironmentHover`)는 고치지 않음 — 꼬리 칸 설명(TB-e Te.1)과 함께.

**보고:** 같은 파일에 다른 세션(이동 드래그 선택 화살표 작업)의 변경이 함께 있다 — `CombatSceneDisplayFactory.cs`(이펙트 창구 생성 위치·이동 표시 생성 인자)·`StageFieldView_Default.asset`(`movementDragMode` 등). 커밋 때 hunk를 나눈다. 새 `.cs` 둘(`CombatTailHits`·`ICombatTailBossInspection`)의 `.meta`는 Unity가 만든다.

**Unity 확인(Ua~Ud + Uh):** 부트·진입(일반 스테이지·1장 보스 화면 그대로 포함) → 경고 → 분쇄(맞는 순간 함께 피격 → 착지 호 또는 추락 → 낭떠러지 → 꼬리 솟음) → 노출(꼬리 겨누기·꼬리 칸 호버·클릭) → 회수·휩쓸기(Uh, 동작 줄 없으면 0.4초) → 끝. 확인 대상 하나: 분쇄 착지 걸음이 착지 사건(71) 뒤라 피해 묶음과 같은 묶음 번호인데 사이에 장벽(71)이 있다 — 착지가 피격 뒤에 오는지 본다.

**재생 보고(2026-11-23 사용자):** 아군 턴 종료 직후 적 진영 시작 결과를 Core 검증기가 거절(`지형 분쇄 근거 불일치: 현재 상태에서 허용한 패턴 변경`) — View 변경과 무관(게시 전 검증), 분쇄가 화면에 오지 않음. 사용자 허락으로 넣은 임시 진단(`DescribeRejected`)으로 원인 확인 뒤 되돌림: 검증기 `TerrainShatterEvidenceValidator.cs:30`이 진영 시작 턴 값을 최종 턴 값과 통째로 비교하는데, 사용자 로컬 `Test 2`의 Nexus 증원이 적 진영 시작 사건 뒤에 적 원본 목록을 늘려 늘 다름(계산 쪽은 순번으로만 찾아 받아들임). 꼬리 보스 패턴 + 증원이 함께 켜진 전투에서만 나고 운영 초안은 증원이 꺼져 있음. 사용자 지시로 `:30`을 국면·제어자 단계·순번 비교로 임시 수정(컴파일 미확인, 천명님 검토 대기, Core 전달 문서 §5.110).

**재생 보고 2(2026-11-23 사용자):** 휩쓸기 때 `[CombatComposition] 출처 완료 조립의 항목은 기다리지 않습니다.` — TS-a 조립이 출처 완료(첫 해제)인데 해제·범위 끝 조각에 `waits: true`를 붙인 결함. 둘 다 기다림을 뺌(완료는 Gate 정책, 클립 공격과 같은 꼴, 컴파일 미확인).

**설계 보충(2026-11-23 사용자 "꼬리에 닿는 순간으로" → "A안으로 설계"):** 휩쓸기 대상마다 꼬리 끝이 그 대상의 각도를 지나는 순간 해제 — [설계 §8](../specs/2026-11-20-combat-tail-boss-view-design.md) TB13~TB15, 결정 완료(Q-TB15~Q-TB20 모두 A) → Task는 §6(TT-0~TT-b, 코드 착수 전).

**남은 것:** TS-0 표식(사용자) → TS-b2 동작 줄, TB-e(호버 설명 Te.1·꼬리 칸 환경 설명, 폴더 배치 안내 Te.2, 공유 Te.3 — 민형님 Factory·호진님 View DB 표·사운드 작업자·천명님, 묶음 끝 검토 Te.4).

## 6. 휩쓸기 대상별 피격 — 꼬리 끝 각도 추적 (설계 §8 TB13~TB15, 2026-11-23)

- 근거: [설계 §8](../specs/2026-11-20-combat-tail-boss-view-design.md) TB13~TB15, 결정 완료(2026-11-23 사용자 "권장안대로" = Q-TB15~Q-TB20 모두 A).
- 상태: **계획 작성, 코드 착수 전.** 계획에서 정한 것 TP-25~TP-34는 사용자 확인 대상.
- 진행 규칙: Phase마다 멈추고 보고. 새 시험 없음, 전투 View라 MSBuild 없음(보고에 "컴파일 미확인"). 검토 에이전트는 TB-e 묶음 끝에 한 번(§2 TB-e Te.4) — 이 절의 변경도 거기서 함께 본다.

### 6.1 계획에서 정한 것 (TP-25~TP-34)

| 번호 | 정한 것 | 이유 |
|---|---|---|
| TP-25 | 회전 중심(Q-TB15 A)의 보스 점유 칸은 지금 보인 사실(`CombatShownFacts.OccupiedCellsOf`)에서 읽는다. 처리기 생성 인자 하나(`Func<EntityId, IReadOnlyList<CellCoord>>`)를 더하고 Presenter 생성 줄(우리 줄)이 `_facts.OccupiedCellsOf`를 넘긴다. 못 찾으면 Core `Center` 칸 가운데로 | 보인 사실이 재생 중 위치의 원본(공격 조립 `CombatAttackStart`와 같은 입구). 꼬리 보스 표시 사실(`TailBossPresentation.BodyCells`)은 결과 끝에 그린 값이라 재생 중 원본이 아님 |
| TP-26 | 각도 규칙은 새 조각 파일 안 정적 함수 하나(`AngleOf(pivot, grid)` — 칸 단위 좌표, 도 단위). 대상 각도는 `ContactCell` 가운데(+0.5), 꼬리 끝은 `mapper.WorldToGrid(지점 위치)` | 설계 TB13 SSOT. 같은 공간에서 재야 필드 회전·칸 크기와 무관 |
| TP-27 | 지나감 판정 = 시작 각도 기준으로 쌓은 각도(프레임마다 `Mathf.DeltaAngle`)의 [최소, 최대] 구간. 대상의 상대 각도(`DeltaAngle(시작, 대상)`, -180~180)나 ±360 값 하나가 구간에 들면 해제. 구간 폭 ≥ 360이면 남은 대상 모두 | 방향을 고르지 않아도 클립이 정함(설계 TB13). 되돌아오는 동작은 구간을 넓히지 않아 다시 풀지 않음(Gate도 무시) |
| TP-28 | 조각 시작(`Begin`)에 시작 각도를 읽고 상대 각도 0인 대상을 그 순간 푼다. 대상 목록·각도 배열은 조립 때 한 번 만들고(프레임마다 할당 없음), 풀린 대상은 순번으로 표시 | 설계 TB13 비용 |
| TP-29 | 지점을 못 읽으면(그 번호 지점 없음·클립 대여 없음, 시작이든 Tick이든) 경고 한 번 + 남은 대상 모두 해제 + 조각 끝(Q-TB19 A). 매퍼가 없으면 조립 때 추적 조각 대신 지금 해제 조각 | 피격은 반드시 보이게 |
| TP-30 | 휘두르기 끝 = 동작 줄 이벤트 목록의 Event2 줄(신호 `CombatClipEventSignals.SignalOf(Event2)` + 그 줄 지연), 없으면 클립 조각 끝 신호(`CombatPieceSignal.End`). 그 시점에 "남은 대상 해제"(`CombatInvokePiece` → 조각 `Finish`)와 범위 끄기(`CombatTailBossMarkPiece.EndSweep`)를 둔다(Q-TB17·Q-TB18 A) | 끝 시점 고르는 곳도 처리기 함수 하나(TP-17의 맞는 순간 함수 옆) |
| TP-31 | 추적 조립은 동작 줄이 있고 `sweepTipPoint` ≥ 0일 때만. 아니면 지금 조립 그대로(맞는 순간 `ReleaseAll`·범위 끄기). 큐·소리는 두 길 모두 휘두르기 시작(Q-TB13 A 그대로) | 지점 넣기 전 화면 무변경 |
| TP-32 | 해제 입구는 처리기가 만드는 대리자 `target => _lifetime.Release(sweep, target, version)` 하나를 조각에 넘김(음파 바람 조각과 같은 꼴). 취소되면 조각은 풀지 않고 끝남(출처는 실행이 비움) | 앞선 예와 같은 수명 규칙 |
| TP-33 | 새 칸 `sweepTipPoint`(정수, 기본 -1, 검사 ≥ -1)는 휩쓸기 묶음 머리 아래. 기본 에셋에 `sweepTipPoint: -1` 한 줄. 지점이 프리팹에 실제로 있는지는 재생 때(TP-29) | 지점은 프리팹 사실이라 DB 검사로 못 봄(이펙트 지점과 같음) |
| TP-34 | 새 파일 자리 `Presentation/Pieces/CombatTailSweepTrackPiece.cs`(조각 폴더, 폴더 배치 안내 §2 "조각"). Factory·필드 창구·Core 무변경 | 조각은 조각 폴더 |

### 6.2 Phase

| Phase | 누가 | 내용 | 화면 |
|---|---|---|---|
| TT-0 | 사용자 | 보스 프리팹 꼬리 끝 뼈 아래 빈 Transform `TailTip` → `CombatAnimationEvents.eventPoints`에 등록(순번 알려 주기). `Snake_Flowing_Return_Final` 표식 넷(`ClipStart`·`ClipEvent` = 휘두르기 시작·`ClipEvent2` = 휘두르기 끝·`ClipEnd`) — §5 TS-0을 대신함 | — |
| TT-a | Claude | 설정 칸·기본 에셋 한 줄(TP-33), 새 조각(TP-26~TP-29·TP-32), 처리기 `TryBeginSweep` 갈래·끝 시점 함수(TP-30·TP-31), 처리기 생성 인자·Presenter 생성 줄(TP-25). TT-0 전에 해도 됨(기본 -1) | 변화 없음 |
| TT-b | Claude | TT-0 뒤: §5 TS-b2 동작 줄(열쇠 2, 본 단계 몸 = `Snake_Flowing_Return_Final`, 이벤트 목록 [Event1, 0, 0]·[Event2, 0, 0]) + `TailBossVisual_Default.sweepTipPoint` = 알려 준 순번 | 꼬리 끝이 지나는 대상부터 차례로 피격 |

Ut(꼬리 끝 확인, TT-b 뒤 — §5 Uh 2를 대신함):

1. 부트·진입 문제 없음.
2. 휩쓸기 턴: 휘두르기 시작에 큐·소리, 꼬리 끝이 지나는 대상부터 하나씩 피격하고 그 순간 밀리기 시작(젖힘·도착 뒤 폄), 첫 피격 때 다음 사건이 진행.
3. 휘두르기 끝에 남은 대상(꼬리 끝이 못 지나간 대상)이 함께 피격하고 범위가 꺼짐.
4. 시계/반시계 어느 쪽 클립이든 지나간 순서대로.
5. `sweepTipPoint`를 -1로 되돌리면 지금처럼 맞는 순간 모두 함께.
6. 없는 번호를 넣으면 경고 한 번 뒤 휘두르기 시작에 모두 함께.

커밋 묶음(사용자): TT-a 코드와 설정 SO 코드·기본 에셋 한 줄은 한 커밋. TT-b 에셋은 TT-a 코드·열쇠(TS-a)와 같은 커밋이거나 그 뒤.

### 6.3 실행 기록 — TT-0·TT-a·TT-b (2026-11-23 사용자 "TT-0 진행했어" → "Stage2Boss_Attack으로 하고 … 작업 진행하면 해결 될듯", 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

- TT-0(사용자): 휩쓸기 클립을 `Snake_Flowing_Return_Final` 대신 **`Stage2Boss_Attack`**(2.87초)으로 정함(사용자 결정 — 계획 §5 TS-0·§6.2 TT-0의 클립 이름을 대신함). 표식·`TailTip` Transform·보스 묶음 동작 줄(열쇠 2, 본 단계 몸 = `Stage2Boss_Attack`, 재생 배율 1.3)은 사용자가 넣음.
- 사용자 작업 대조 뒤 Claude가 고친 에셋 둘(설계 Q-TB20 A는 사용자 몫이었으나, 사용자가 작업 진행으로 풀기를 바라서 고침 — 확인 대상):
  - `Stage2Boss_Attack.anim` 0초의 `ClipEvent` 하나를 지움. 0초와 0.633초에 둘이 있어 부트 DB 생성이 "ClipEvent 이벤트가 둘 이상입니다"로 멈췄음(코드로는 풀리지 않는 에셋 규칙 위반). 남은 표식: `ClipStart` 0 · `ClipEvent` 0.633 · `ClipEvent2` 0.867 · `ClipEnd` 2.867.
  - `Stage2Boss.prefab`의 `CombatAnimationEvents.eventPoints`에 `TailTip` 하나를 넣음(0번 칸). `TailTip`은 FBX 뼈 하나의 자식이고 위치 0 — 그 뼈가 꼬리 끝인지는 확인 대상.
- TT-a 코드:
  - `TailBossVisualDataSO.cs`: Data 속성 `SweepTipPoint`·생성 인자·검사(-1 이상), 입력 칸 `sweepTipPoint`(기본 -1)·툴팁.
  - 새 `Presentation/Pieces/CombatTailSweepTrackPiece.cs`(`.meta`는 Unity가 만듦): 각도 규칙 `AngleOf` 하나, 시작 각도 기준 상대 각도, 쌓은 각도 [최소, 최대] 구간 판정, `Finish`(남은 대상 해제, 시작 전에 불려도 됨), 지점을 못 읽으면 경고 한 번 + 남은 대상 해제, 취소는 풀지 않음, 배열은 만들 때 한 번.
  - 처리기 `CombatTailBossEventHandler`: 동작 클립 항목 `SweepClip`, 맞는 순간 `SweepImpact`, 휘두르기 끝 `SweepEnd`(Event2 줄, 없으면 클립 끝), 추적 조각 `TryCreateTrack`(지점 번호 -1·매퍼 없음·대상 없음이면 null = 지금 조립), 회전 중심 `PivotOf`(보인 사실 점유 칸 상자 가운데, 없으면 Core 중심 칸 가운데). 생성 인자 `occupiedCells` 하나.
  - Presenter 생성 줄(우리 줄): `_facts.OccupiedCellsOf`를 넘김.
- TT-b 에셋: 보스 묶음 동작 줄 이벤트 목록에 `[Event2, 0, 0]`(Event1 줄은 기본으로 앞에 붙음), `TailBossVisual_Default.sweepTipPoint` = 0.
- 계획과 다른 점: 조각 이름은 계획대로 `CombatTailSweepTrackPiece`(범용 이름 제안은 답이 없어 계획 그대로), 휩쓸기 클립 이름(위), 프리팹 지점·표식 고침(위).
- 보고만: `Snake_Flowing_Return_Final.anim`·`Stage2Boss_TailStab.anim`은 지금 참조 없음(지우지 않음).
- 남은 것: Unity 확인 Ut 1~6(§6.2), TB-e.

### 6.4 재생 보고 — 대상마다 피격 → 밀림이 차례로 돎 (2026-11-23 사용자 "하나씩 피격 → 밀림이 됐는데? 의도는 먼저 맞은 애가 날아가는 도중 다음 유닛 피격" → "여기서 고쳐줘", 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

- 꼬리 끝 추적은 의도대로 대상마다 제때 풀었다. 막은 곳은 재생 순서 규칙 `OrderedCombatPresentation.CanStart`의 예외 한 줄이었다: 앞 사건이 "경로 끝 연출"(`Ending` — 마지막 걸음 뒤 방향 복귀·밀린 뒤 펴기) 상태면 그보다 뒤 사건을 **묶음과 관계없이** 막았다(동시 처리 계획 §119 "경로 끝 연출 대기 뒤 사건을 막는다(옛 동작)", C-1 검토 2에서 낮음으로 남긴 것).
  - Core 순서는 [피해 모두 → 대상마다 걸음들]이라, A가 도착해 몸을 펴는 동안 B·C의 남은 걸음이 모두 멈춰 "A 피격 → A 밀림 → B 피격 → B 밀림"처럼 보였다. 모두 함께 맞던 때는 드러나지 않다가 대상마다 시점이 달라지며 드러났다.
- 고친 것: 그 예외 줄을 지움. 펴는 중인 걸음도 다른 진행 중 사건과 같은 규칙(같은 묶음 + 다른 주체면 지나감, 같은 대상·묶음 밖은 기다림)이다. 스스로 걷기는 공격 출처의 후속이 아니라 보통 묶음 밖이므로 방향 복귀가 끝날 때까지 뒤 사건이 그대로 기다린다.
- 영향 범위: 대상이 여럿인 밀림 묶음 모두(넉백·충격 볼트·작렬·죽음의 손·1장 보스 패턴 밀림·가시 폭탄·용암 분출·꼬리 휩쓸기). 앞 대상이 펴는 동안 뒤 대상의 남은 걸음이 멈추던 것이 없어진다.
- 같은 원리(앞 대상의 일이 뒤 대상을 막음)의 다른 장치 — 앞 대상이 일으킨 묶음 밖 사건(추락·지뢰 등) — 는 다른 세션의 [동시 밀림 대상 차례 설계](../specs/2026-11-23-combat-push-group-target-turns-design.md)가 묶음 해석(`CombatConcurrentGroups`)에서 푼다. 그 설계는 "스케줄러는 고치지 않는다"고 적었는데 이 한 줄이 스케줄러를 고쳤다 — 그 세션에 알릴 것(파일은 겹치지 않음).
- Unity 확인: 휩쓸기 대상 여럿 — 먼저 맞은 대상이 날아가는 동안 꼬리 끝이 지나는 다음 대상이 맞고 함께 날아감. 일반 넉백 대상 둘 2칸 — 둘째 걸음이 앞 대상 펴기를 기다리지 않음. 스스로 걷기 뒤 공격 — 방향 복귀 뒤 공격(지금과 같음).

**재생 보고 2(같은 날 사용자 "밀림은 순차인데 피격 모션이 끝나고서야 밀리는데"):** 밀림 앞 피격(`CombatKnockbackLeadIns` → `CombatHitStart.BeginPushHit`) 길을 타지 않는 것으로 보이나 코드만으로는 원인을 못 좁혀, 에디터 전용 임시 진단 로그 `[꼬리휩쓸기진단]` 셋을 넣음(`CombatKnockbackLeadIns` 휩쓸기 뒤 사건 차례·밀림 앞 피격 표시, `CombatHitStart.TryBegin` 피격마다 길 판정, `OrderedCombatPresentation.Start` 걸음 시작 시각). 원인을 찾으면 지움. 같은 시각 다른 세션(동시 밀림 대상 차례 계획)이 `OrderedCombatPresentation.cs`를 함께 고치는 중(`ScheduledSubjectOf`) — 커밋 때 hunk를 나눔.

**재생 확인(같은 날 사용자 "순차적으로 밀리는거 확인했어"):** 먼저 맞은 대상이 날아가는 도중 다음 대상이 맞고 밀리는 것 확인. 임시 진단 로그 셋은 지움(`CombatKnockbackLeadIns.cs`는 HEAD와 같아짐, `CombatHitStart.cs`·`OrderedCombatPresentation.cs`는 진단 줄만 걷음). 피격 모션 뒤 밀림으로 보였던 원인은 로그 없이 풀려 특정하지 못함 — 다른 세션의 동시 밀림 대상 차례 변경이 같은 때 들어온 것과 관련 있을 수 있음(확인 안 함).

## 7. 지형 분쇄 연출 — 보스 꼬리 찌르기 + 꼬리 모델 (설계 §9 TB16~TB19, 2026-11-23)

- 근거: [설계 §9](../specs/2026-11-20-combat-tail-boss-view-design.md) 3판, 결정 완료(2026-11-23 사용자 "권장안대로" = Q-TB21·Q-TB22·Q-TB24~Q-TB27 모두 A, 보스 몸 동작은 사용자가 B로 정함).
- 상태: **계획 작성, 코드 착수 전.** 계획에서 정한 것 TP-35~TP-46은 사용자 확인 대상.
- 진행 규칙: Phase마다 멈추고 보고. 새 시험 없음, 전투 View라 MSBuild 없음(보고에 "컴파일 미확인"). 검토 에이전트는 TB-e 묶음 끝에 한 번(§2 TB-e Te.4).

### 7.1 계획에서 정한 것 (TP-35~TP-46)

| 번호 | 정한 것 | 이유 |
|---|---|---|
| TP-35 | 꼬리 표시 계약(`ICombatTailBossField`)의 "솟은 정도"(`ShowTail(cell, raise)`·`SetTailRaise(raise)`)는 그대로 두고 뜻만 바꾼다: 0~1 = 솟아 뚫기 클립의 정규 시각(0 = 첫 프레임, 1 = 끝). 1이고 조각이 몰지 않으면 Idle 반복. 새 멤버 `PlayTailHit()` 하나 | 계약·호출자(조각·호버·접촉 부위)를 거의 그대로 둠 |
| TP-36 | 꼬리 모델 부품 `Display/Map/FieldTailBossTail`(MonoBehaviour)은 꼬리 표시가 인스턴스를 만들 때 붙인다(`AddComponent`, 프리팹 무변경). 확성기 `FieldStage1BossSpeaker`와 같은 꼴(`SampleAnimation`, 보이는 동안만 Update) | Q-TB26 A. 사용자 프리팹을 고치지 않음 |
| TP-37 | 미리 만들기: `Render`에 표시 사실이 있으면(패턴 있는 전투) 꼬리 인스턴스를 만들어 숨겨 둔다. 표시 사실이 없으면 만들지 않는다 | 설계 TB18 |
| TP-38 | 솟기·가라앉기 시간 조각 `CombatTailMotionPiece`(Rise·Sink)은 시간 인자만 솟아 뚫기 클립 길이로 받는다(정방향 0 → 1, 역방향 1 → 0). 조각 코드는 그대로 | 클립 시각 대응은 꼬리 표시가 함(TP-35) |
| TP-39 | 분쇄 시점 셋은 처리기 함수 하나가 정한다: 이펙트 = 보스 동작 첫 이벤트 + 그 줄 지연(줄이 없으면 사건 시작), 꼬리 나옴 = 이펙트 + `tailEmergeDelaySeconds`, 맞는 순간 = 꼬리 나옴 + `tailPierceHitSeconds`. 앞 시점에 초를 더하는 작은 도우미 하나(`CombatPieceStart`의 종류·항목·신호·지연을 그대로 두고 지연만 더함) | 설계 TB16 SSOT |
| TP-40 | 보스 동작 클립·첫 이벤트 시점은 휩쓸기와 공통 함수 둘(`PatternClip(composition, boss, key, out motion)`·`PatternMoment(clip, motion, fallbackSeconds)`)로 이름을 바꿔 함께 쓴다. 휩쓸기 끝(`SweepEnd`)·꼬리 끝 추적은 그대로 | 설계 TB16 |
| TP-41 | 꼬리를 보일 수 없으면(매퍼 없음) 이펙트 시점에 해제 조각(`ReleaseAll`)·경고 끄기 — 꼬리 조각 없이 | 피격은 반드시 보이게 |
| TP-42 | 노출(69 경고 → 노출): 꼬리가 보이면 사실만(조립 없음). 안 보이면 `ShowTail(cell, 1)`(Idle)만. 회수(69 노출 → 경고 대기): 꼬리가 보이면 Sink(클립 길이) — 지금 그대로 | 설계 TB17 |
| TP-43 | `Render`(진입·결과 끝)는 이미 같은 칸에 다 솟은 꼬리가 보이면 다시 놓지 않는다(Idle이 처음으로 튀지 않게). 아니면 `ShowTail(cell, 1)` | 결과 끝마다 Idle이 끊기지 않게 |
| TP-44 | 꼬리 Hit: `CombatTailHits.PlayTailHit`이 꼬리를 맞힌 사건(꼬리만·몸과 함께)마다 `PlayTailHit()`. 꼬리 부품은 다 솟은 Idle일 때만 `Tail_Hit`을 처음부터(맞는 중이면 다시 처음부터), 솟거나 들어가는 중이면 무시 | Q-TB25 A |
| TP-45 | 걷는 칸: `tailDepth`·`tailRiseSeconds`·`tailSinkSeconds`·`shatterImpactSeconds`(SO·Data·검사·툴팁). 새 칸: `tailEmergeClip`·`tailIdleClip`·`tailHitClip`(필수)·`tailEmergeDelaySeconds`(기본 0.4, 0 이상)·`tailPierceHitSeconds`(기본 0, 0 이상, 솟아 뚫기 길이 이하). 기본 에셋은 새 프리팹·클립·`tailScale` (1, 1, 1)로, 걷은 칸 줄은 지움 | 설계 TB19 |
| TP-46 | 열쇠 `CombatUnitMotionKey.TailShatter = 3`·툴팁은 TK-a에, 보스 묶음 동작 줄(열쇠 3, `Stage2Boss_TailStab`, [Event1, 0, 0])은 TK-0(표식) 뒤 TK-b에. 지연 창구(Q-TB27 A)는 그 줄의 지연 칸이라 기본 0으로 두고 사용자가 맞춤 | 표식 없이 줄을 넣으면 부트가 멈춤 |

### 7.2 Phase

| Phase | 누가 | 내용 | 화면 |
|---|---|---|---|
| TK-0 | 사용자 | `Stage2Boss_TailStab`에 표식 셋(`ClipStart`·`ClipEvent` = 꼬리가 땅에 박히는 프레임·`ClipEnd`). 끝나면 알려 주기 | — |
| TK-a | Claude | 열쇠(TP-46 앞부분)·외형 표 칸(TP-45)·기본 에셋·꼬리 부품(TP-36)·꼬리 표시(TP-35·TP-37·TP-43·TP-44 계약)·처리기 분쇄·노출·회수 갈래(TP-39~TP-42)·접촉 부위 Hit 호출(TP-44). TK-0 전에 해도 됨(동작 줄이 없으면 이펙트가 사건 시작) | 꼬리 모델이 분쇄 때 솟아 뚫고 Idle·Hit·역재생 회수 |
| TK-b | Claude | TK-0 뒤: 보스 묶음 동작 줄(TP-46) | 보스 꼬리 찌르기 뒤 이펙트 |

Uk(분쇄 확인, TK-b 뒤 — TK-a 뒤에도 꼬리 모델 부분은 볼 수 있음):

1. 부트·진입 문제 없음(꼬리 보스 외형 표 새 칸·클립 셋).
2. 경고 다음 적 턴: 보스 꼬리 찌르기 → (지연) 중앙 셀 이펙트·불길 이펙트·소리 → (`tailEmergeDelaySeconds`) 꼬리가 중앙 셀에서 솟아 뚫음 → (`tailPierceHitSeconds`) 중앙·불길 칸 대상이 함께 맞고 경고 꺼짐, 중앙 대상은 날아감.
3. 솟아 뚫기가 끝나면 Idle 반복. 꼬리를 공격하면 `Tail_Hit` 한 번 뒤 Idle.
4. 다음 적 턴 회수: 꼬리가 역재생으로 들어간 뒤 휩쓸기.
5. 결과 끝·다음 턴에 꼬리 Idle이 처음으로 튀지 않음(TP-43).
6. 꼬리 보스가 없는 전투에서 꼬리 인스턴스가 만들어지지 않음.

커밋 묶음(사용자): TK-a 코드와 외형 표 SO 코드·기본 에셋(새 칸·걷은 칸)은 한 커밋. 사용자 꼬리 에셋 폴더(`Stage2BossTail/` + 폴더 `.meta`)는 그 기본 에셋과 같은 커밋이거나 그 앞. TK-b 에셋은 열쇠 3 코드(TK-a)와 같은 커밋이거나 그 뒤.

### 7.3 실행 기록 — TK-a (2026-11-23 사용자 "그대로, TK-a 진행", 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

- 열쇠: `CombatUnitMotion.cs` `TailShatter = 3`·문서, 줄 툴팁, `CombatUnitAnimationSO.motions` 툴팁 한 줄.
- 외형 표 `TailBossVisualDataSO.cs`: 걷음 `tailDepth`·`tailRiseSeconds`·`tailSinkSeconds`·`shatterImpactSeconds`(Data 속성·생성 인자·검사·툴팁). 새 칸 `tailEmergeClip`·`tailIdleClip`·`tailHitClip`(필수, 길이 0 거절)·`tailEmergeDelaySeconds`(0 이상, 기본 0.4)·`tailPierceHitSeconds`(0 이상, 솟아 뚫기 길이 이하), 파생 `TailEmergeSeconds` = 솟아 뚫기 길이. `tailScale` 기본 (1, 1, 1). 분쇄 큐 툴팁을 새 시점으로.
- 기본 에셋 `Stage2BossVisual/Item/TailBossVisual_Default.asset`: 걷은 줄 넷 지움, 클립 셋(`Tail_MountainPiercer`·`Tail_Idle`·`Tail_Hit`)·시간 둘. 꼬리 프리팹(`Stage2BossTail.prefab`)·`tailScale` (1, 1, 1)은 사용자가 이미 넣어 둠.
- 새 `Display/Map/FieldTailBossTail.cs`(`.meta`는 Unity가 만듦): 꼬리 인스턴스 루트 부품, `SampleAnimation`으로 솟아 뚫기(조각이 시각을 냄)·Idle 반복·Hit 한 번 → Idle, 다 솟은 뒤 1을 다시 받으면 그대로.
- 꼬리 표시 `FieldTailBossPresenter`: 인스턴스를 만들 때 부품을 붙여 클립 셋을 묶음(TP-36), `Render`에 표시 사실이 있으면 미리 만들어 숨김(TP-37), `PlaceTail`은 칸 바탕에 세우기만(깊이 걷음), 솟은 정도는 부품에 넘김, 같은 칸에 다 솟은 꼬리면 다시 놓지 않음(TP-43), 새 `PlayTailHit()`. 계약 `ICombatTailBossField` 문서·새 멤버.
- 조각 `CombatTailMotionPiece`: 곡선을 걷고 시간 그대로(솟은 정도 = 클립 시각, TP-38).
- 처리기 `CombatTailBossEventHandler`: 분쇄 `TryBeginShatter`(출처 완료 — 보스 꼬리 찌르기 → 이펙트(첫 이벤트 + 줄 지연, 없으면 시작) → 꼬리 나옴(+ 나옴 지연, 꼬리 첫 프레임에 두고 솟기 조각·솟음 소리) → 맞는 순간(+ 뚫는 시간, 모두 해제·경고 끄기), 매퍼 없으면 이펙트 순간에 해제), 시작 실패면 `ShowShatterImpactNow`. 분쇄 큐·소리는 사실 시점에서 조립으로 옮김(`PlayShatterCues` 하나). 노출은 꼬리가 없을 때만 Idle로 둠, 회수는 솟아 뚫기 길이로 역재생. 공통 함수 `PatternClip`·`PatternMoment`(옛 `SweepClip`·`SweepImpact`, 휩쓸기도 부름)·`Later`. 옛 `BeginTimed` 지움.
- 접촉 부위 `CombatTailHits.PlayTailHit`: 꼬리를 맞힌 사건이면 `PlayTailHit()`(TP-44).
- 계획과 다른 점: 솟음 소리(`TailRise`)를 노출 사건에서 꼬리 나옴 순간으로 옮김(꼬리가 솟는 때가 바뀌어서).
- Factory·창구·Core 무변경. 다른 작업자 줄 없음.
- 남은 것: TK-0(사용자: `Stage2Boss_TailStab` 표식 셋) → TK-b 보스 묶음 동작 줄, Unity 확인 Uk(§7.2).

### 7.4 실행 기록 — TK-0·TK-b (2026-11-23 사용자 "표식 찍었어" → "넣었는데 확인 좀", 에셋만, 컴파일 미확인)

- TK-0(사용자): `Stage2Boss_TailStab` 표식 `ClipStart` 0 · `ClipEvent` 1.533 · `ClipEnd` 2.967(클립 2.967초). 처음엔 꼬리 모델 클립 `Tail_MountainPiercer`에 찍혔음(`ClipStart` 0 · `ClipEvent` 0.767 · `ClipEnd` 2.367) — 그 표식은 지금 코드가 읽지 않음(맞는 순간은 `tailPierceHitSeconds`, 쓰임은 사용자 결정 대기).
- TK-b: 보스 묶음 `CombatUnitAnimation_Stage2Boss` `motions`에 열쇠 3 줄(본 단계 몸 = `Stage2Boss_TailStab`, 이벤트 [Event1, 0, 0] — 지연 칸이 애니메이션 → 이펙트 지연 창구(설계 Q-TB27 A), 재생 배율 1, 블렌드 끔).
- 확인 대상: 부트 DB 생성(클립 규칙 — 표식 셋·반복 꺼짐·루트 곡선), 분쇄 순서 Uk 2.

### 7.5 분쇄 중앙 칸 이펙트 등록 (2026-11-23 사용자 "설정값 내가 바꿨는데, Effect가 지금 안 들어가 있는데?" → "Stage2BossTailEruption EffectTable에 등록 안 되어 있으면 등록해서 넣어줘", 에셋·열거 한 줄, 컴파일 미확인)

- 원인: `TailBossVisual_Default`의 큐가 모두 비어 있었음(`shatterCues`·`fireCues` 등 `effects: []`) — 코드는 이펙트 순간에 큐를 내지만 낼 것이 없었음. 사용자가 바꾼 값 `tailPierceHitSeconds` 0.767(꼬리 클립 ClipEvent에 맞춤).
- Render 이펙트 등록: `EffectType.Stage2BossTailEruption = 53`(끝에 더함 — 같은 파일 52 `MeleeAttack`은 다른 세션의 커밋 전 줄이라 커밋 때 나눔), 표 항목 `RenderGroup/EffectTable/Items/Stage2BossTailEruption.asset`(+ `.meta`, 풀 0/4, 프리팹 루트 = ParticleSystem + `ParticleStopNotifier` 있음 확인, 반복 없음 1.9초), `EffectDataTable.asset` 한 줄. 프리팹은 민형님 `Render/Effect/AttackEffect/Stage2BossTailEruption/`(`4818a07e1`, 커밋됨).
- `TailBossVisual_Default.shatterCues`에 이펙트 한 줄: 53 · Start · EventCell(중앙 칸) · 끝 Natural. 불길 칸(`fireCues`)은 비움(사용자 "중앙 셀에 지정").
- 확인 대상: 이펙트 1.9초에 비해 꼬리 나옴 지연 `tailEmergeDelaySeconds` 0.4초 — "이펙트가 끝날 때쯤"이면 1.5초 안팎. 크기·높이·회전은 큐 줄의 보정 칸.
- 공유 대상(미전달): 민형님 — Render 이펙트 표 등록(종류 53·표 항목).

## 8. 회수 깊이·보스 세 동작·꼬리 넣은 채 피격·타일 사라지는 순간 (설계 §10 TB20~TB22·§11 TB23·TB24, 2026-11-23)

- 근거: 설계 §10(결정 완료 — Q-TB28~Q-TB33 모두 A)·§11(결정 대기 Q-TB34·Q-TB35, 이 계획은 권장 A를 전제로 씀).
- 진행 규칙: Phase마다 멈추고 보고. View 작업이라 새 시험 없음·MSBuild 없음(컴파일 미확인). 코드 Phase(TR-a~TR-c)는 클립 나누기(TR-0)를 기다리지 않는다 — 줄이 없으면 지금 동작 그대로라서.

### 8.1 계획에서 정한 것 (TP-47~TP-60)

| 번호 | 정한 것 | 이유·확인 |
|---|---|---|
| TP-47 | 새 파일 `DataBaseSystem/Data/View/CombatPresentation/CombatUnitStance.cs`(열쇠 `CombatUnitStanceKey`·줄 입력·값 셋, + `.meta`는 Unity가 만듦) | 패턴 동작 줄 파일(`CombatUnitMotion.cs`) 꼴. 열쇠는 `None = 0`·`TailExposed = 1`, 끝에만 더함 |
| TP-48 | 상태 줄 칸: `key`·`idle`(반복 클립, 필수)·`blendSeconds`(0 이상, 기본 0.2)·`hit`(피격 동작 `CombatClipMotionInput`, 선택) | 설계 TB22·TB23·Q-TB33 A. 피격 칸은 묶음 피격 칸과 같은 `ToData(…, allowsPre: false)` |
| TP-49 | 규칙(부트 DB 생성 때, `CombatUnitAnimationRules` 한 곳): 상태 Idle = 길이 양수·반복 **켬**·루트 곡선 금지·표식(전투 클립 이벤트) 없음 / 상태 피격 = 묶음 피격 칸과 같은 규칙 / 같은 열쇠 두 줄 거절 | 사건 클립 규칙 `RequireEventClip`과 반대인 반복 규칙만 새로 |
| TP-50 | 클립 채널 바닥 = 작은 섞개(입력 0 컨트롤러 Idle·입력 1 상태 Idle), 위층 섞기(`_weights`)와 따로 가중치 하나·섞기 시계 하나. 입구 `SetStance(AnimationClip idle, float blend)`·`ClearStance(float blend)` | 위층·꼬리·Out 규칙은 "바닥" 하나를 그대로 봄(설계 TB21). 섞는 동안은 `FieldUnitView.Update`가 지금 꼬리처럼 채널을 진행(`HasBaseBlend`) |
| TP-51 | 컨트롤러 없는 유닛도 상태 Idle이면 그 클립이 바닥(그래프·Animator를 켬), 끄면 지금처럼 쉬는 자세·Animator 끔 | 지금 보스는 컨트롤러 있음. 갈래는 채널 안 한 곳 |
| TP-52 | 유닛 상태 원본 = `FieldUnitView`의 지금 열쇠 하나. 창구 입구 `CombatUnitPresentationWindow.SetStance(EntityId, CombatUnitStanceKey)`(None = 끔, 표시가 없거나 묶음에 줄이 없으면 아무것도 안 함), 풀 반환·준비·해제는 None | 설계 TB23 |
| TP-53 | `TryGetHitClip`이 상태가 켜져 있고 그 줄에 피격이 있으면 그것을 줌 | 고르는 곳 하나(설계 §11.1). 피격 조립 셋·`PlaysHitMotion` 무변경 |
| TP-54 | 동작 열쇠 `CombatUnitMotionKey.TailRetract = 4`(끝에 더함, 툴팁) | 설계 TB22 |
| TP-55 | 꼬리 보스 외형 표 새 칸 둘: `tailRetractDepth`(0 이상, 기본 **0.5** — 값은 사용자가 보고 맞춤)·`shatterTileVanishSeconds`(0 이상, 기본 0) | 설계 TB20·TB24 |
| TP-56 | 꼬리 표시에 "내려간 거리" 하나(`PlaceTail`이 아래로 뺌), 입구 `SetTailLower(float)`. 가라앉기 조각이 진행 비율 × 깊이로 함께 옮김(솟기·Idle·`ShowTail`은 0) | 설계 TB20·Q-TB28 A. 조각 생성 인자에 깊이 |
| TP-57 | 분쇄 조립 시작(`AtStart`)에 상태 켬 항목, 회수 조립 시작에 끔 항목. 결과 끝 맞추기는 `CombatFieldDisplay.RenderObjects`의 꼬리 그리기 바로 뒤 한 곳(꼬리 칸 있음 = 켬, 없음·패턴 끝 = 끔, 보스 ID는 표시 사실 `BossId`) | 설계 TB21. 필드 표시가 유닛 표시 창구를 받는지 TR-c 착수 때 확인 — 없으면 씬 표시 `RenderObjects` 한 줄로(Factory 무변경 유지) |
| TP-58 | 회수 조립 = 보스 회수 동작(`PatternClip(…, TailRetract)`) + 꼬리 가라앉기 시작 `PatternMoment(clip, motion, 0)`. 완료 = 일반 완료, 기다리는 항목은 가라앉기 하나(보스 클립은 기다리지 않음) | 설계 Q-TB31·Q-TB32 A. 휩쓸기가 보스 클립 채널 대여로 회수 클립 끝까지 기다리는지 Unity 확인 Ur 4 |
| TP-59 | 새 수집기 `Playback/Support/CombatShatterCliffs.cs`(+ `.meta`): 결과 시작에 72를 그 분쇄로 짝지음, `TryShow(shatter)`가 한 번만 보이고 표시, `WasShown(cliff)`. 사건 Presenter가 결과 시작·취소·끝에 Begin/Clear(다른 수집기와 같은 자리) | 설계 TB24 |
| TP-60 | 타일 사라짐 순간 = 분쇄 조립의 이펙트 순간 + `shatterTileVanishSeconds`, 꼬리 처리기가 사실 처리기와 같은 창구 둘(새로 더함 / 종류 바뀜)을 받아 부름. 사실 처리기 72 갈래는 `WasShown`이면 건너뜀 | Presenter가 두 처리기 생성 줄에 같은 수집기·창구를 넘김(Factory 무변경 예상) |

### 8.2 Phase

- **TR-0 (사용자, 에셋)**: `Stage2Boss_TailStab` 나누기(설계 §10.4) + 꼬리 넣은 채 피격 클립(반복 끔·표식 셋). 코드 Phase와 함께 가도 됨.
- **TR-a 값**: 새 `CombatUnitStance.cs`(TP-47·TP-48), 묶음 SO·Data 칸 `stances`·`TryGetStance`, 규칙(TP-49), 열쇠 `TailRetract = 4`(TP-54), 꼬리 보스 외형 표 칸 둘(TP-55)·기본 에셋 두 줄(코드와 한 커밋). 화면 변화 없음. **Ua**: 컴파일·부트 통과, 인스펙터에 새 칸.
- **TR-b 채널·창구**: 클립 채널 바닥 섞개(TP-50·TP-51), `FieldUnitView` 상태(TP-52)·Update 진행, 창구 `SetStance`·`TryGetHitClip`(TP-53). 화면 변화 없음(아무도 켜지 않음). **Ub**: 보통 Idle·공격·피격 그대로.
- **TR-c 처리기·꼬리 표시**: 꼬리 내려가기(TP-56), 분쇄·회수 조립(TP-57·TP-58·TP-60), 수집기(TP-59)·사실 처리기 갈래, 결과 끝 맞추기(TP-57). **Uc**: ① 타일이 이펙트 순간 + 초에 사라짐(0이면 이펙트와 함께) ② 72에서 다시 바뀌지 않음 ③ 회수 때 꼬리가 칸 아래로 들어가 안 보임 ④ (줄 넣기 전) 보스 동작 지금과 같음.
- **TR-d 에셋·문서**(TR-0 뒤): 보스 묶음 열쇠 3 줄 = 나눈 공격 클립, 열쇠 4 줄 = 회수 클립(이벤트 [Event1, 0, 0]), 상태 줄(TailExposed·Idle·피격). 폴더 안내·창구 안내·설계 구현 메모·공유. **Ur**: ① 공격 → 그 Idle로 섞임 ② 노출 동안 보스가 맞으면 상태 피격 → 상태 Idle ③ 회수 동작 → ClipEvent에 꼬리 들어감 → 보통 Idle ④ 휩쓸기가 회수 클립 끝 뒤 시작 ⑤ 결과를 건너뛰어도(결과 끝 그리기) 상태가 맞음.

### 8.3 실행 기록 — TR-a (2026-11-23 사용자 "그대로, TR-a 진행" = Q-TB34·Q-TB35 A·TP-47~TP-60 그대로, 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

- 새 `DataBaseSystem/Data/View/CombatPresentation/CombatUnitStance.cs`(`.meta`는 Unity가 만듦): 열쇠 `CombatUnitStanceKey`(None 0·TailExposed 1), 줄 입력 `CombatUnitStanceInput`(key·idle·blendSeconds 기본 0.2·hit), 값 `CombatUnitStanceData`.
- 묶음: SO 칸 `stances`(머리말 "상태 동작")·`ReadStances`, 빈 묶음 판정에 상태 줄 포함, Data 생성자 끝 선택 인자 `stances`·`Stances`·`TryGetStance`(None·줄 없음 = false)·같은 열쇠 두 줄 거절.
- 규칙: `CombatUnitAnimationRules.RequireStanceIdle`(길이 양수·반복 켬·애니메이션 이벤트 없음·루트 곡선 금지, 줄 입력이 부름), 외형 검사가 상태 피격마다 반응 묶음 필수·이벤트 줄 지연 0·같은 이벤트 한 번, 피격 큐·피격 소리 표식 검사. 표식 검사는 큐 규칙 파일의 피격 갈래를 함수로 꺼냄 — `FindHitCueError`·`FindHitSoundError`(`FindUnitError`·`FindUnitSoundError`가 부르고 동작 같음).
- 동작 열쇠 `TailRetract = 4`(문서·툴팁 둘).
- 꼬리 보스 외형 표: `TailRetractDepth`(기본 0.5)·`ShatterTileVanishSeconds`(기본 0), 생성자 인자 자리 = `tailPierceHitSeconds` 뒤·`fireCues` 뒤, 음수 거절. 기본 에셋 `TailBossVisual_Default` 두 줄(코드와 한 커밋 — 사용자가 바꾼 `tailEmergeDelaySeconds` 0.2도 이 파일에 있음).
- 화면 변화 없음(아무도 상태를 켜지 않고, 새 칸은 TR-c부터 읽음). 계획과 다른 점: 표식 검사 함수 둘을 꺼낸 것(TP-49 "같은 표식 조건"을 한 곳으로).
- **Ua**: ① 컴파일·부트 DB 생성 통과 ② 클립 묶음 인스펙터에 "상태 동작" 목록, 꼬리 보스 외형에 `Tail Retract Depth`·`Shatter Tile Vanish Seconds` ③ 전투 진입·보스 동작 지금과 같음.

### 8.4 실행 기록 — TR-b (2026-11-23 사용자 "TR-c 까지 진행해", 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

- 클립 채널 `UnitClipChannel`: 바닥 = 작은 섞개(입력 0 컨트롤러 Idle·입력 1 상태 Idle, 섞개 입력 0에 늘 꽂힘). 입구 `SetStance(clip, blend)`·`ClearStance(blend)`·`IsBaseBlending`·`TickBase`(가중치 하나·시계 하나, 위층 섞기와 따로). 다 거두면 상태 Idle을 빼고 아래 되돌리기 한 번(위층을 뺄 때와 같은 규칙).
- "섞을 바닥이 있나"를 `_controller != null`에서 `HasIdleBase`(컨트롤러 또는 상태 Idle)로 — In·Out 블렌드, Out 시작, 사건 클립 없는 동안 그래프·Animator 끄기(`StopIfIdleless` 한 곳), `Resume`. 컨트롤러 없는 유닛은 상태 Idle을 바로 바꾸고(TP-51) 그동안 Animator를 켬. 꺼진 표시(Pause ~ Resume)에서는 상태를 바꿔도 그래프를 돌리지 않음(`_paused`).
- `FieldUnitView`: 상태 열쇠·섞기 시간 하나(TP-52), 다시 묶기·풀 반환은 섞지 않고 거둠, 채널 해제는 None, `Update`가 바닥 섞기 진행. 표시 계약 `ICombatUnitPresentationTarget`에 `Stance`·`SetStance(key, row)`.
- 창구: `SetStance(EntityId, key)`(줄 없는 유닛은 아무것도 안 함, 꺼진 표시도 기억), `TryGetHitClip`이 상태 줄 피격을 먼저 봄(TP-53).
- 화면 변화 없음(상태 줄이 있는 묶음이 아직 없음). **Ub**: 보통 Idle·공격·피격·Out 섞기 지금과 같음(특히 컨트롤러 없는 유닛).

### 8.5 실행 기록 — TR-c (같은 지시, 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

- 회수 깊이: 꼬리 표시에 내려간 거리 하나(`SetTailLower`, 새로 두기·거두기 = 0, `PlaceTail`이 필드 아래쪽으로 뺌), 가라앉기 조각이 같은 진행 비율로 깊이를 옮김(`Sink(field, seconds, depth)`).
- 회수 조립(`TryBeginRetraction`): 시작에 상태 끔 → 보스 회수 동작(`TailRetract`) → 그 첫 이벤트 + 줄 지연에 가라앉기(기다리는 항목 하나). 보스 클립을 빌리지 못하면 동작 없이 한 번 더, 그것도 못 하면 꼬리를 바로 거둠(계획에 없던 안전장치 — 빌리기 실패로 꼬리가 남은 채 휩쓸기가 시작하지 않게). 보이는 꼬리가 없으면 상태만 끔. 패턴 끝(Finished)도 상태 끔. 옛 `BeginMotion`은 걷음.
- 분쇄 조립: 시작에 상태 켬(Q-TB30 A), 이펙트 + `shatterTileVanishSeconds`에 낭떠러지 미리 보이기(매퍼 없으면 72 그대로). 조립을 못 하는 갈래(`ShowShatterImpactNow`)도 상태 켬.
- 새 `Playback/Support/CombatShatterCliffs.cs`(+ `.meta`는 Unity가 만듦): 결과 시작에 분쇄 ↔ 72 짝, `ShowFor(shatter)`·`Show(cliff)`가 한 번만 보임. 새로 더하기/종류 바뀜 갈래를 사실 처리기에서 이리로 옮김 — 사실 처리기 생성 인자 `showTerrainAdded` → `showShatterCliff`(우리 줄), 72 갈래는 한 줄. 사건 Presenter가 만들고 결과 시작·취소·끝에 Begin/Clear(다른 수집기와 같은 자리), 꼬리 처리기 생성 인자 끝에 넘김. Factory 무변경.
- 결과 끝 맞추기(TP-57): 필드 표시가 유닛 창구를 받지 않아 씬 표시 `CombatSceneDisplay` 결과 끝 그리기의 꼬리 그리기 바로 뒤 한 줄(꼬리 칸 있음 = 켬, 없음·패턴 끝 = 끔).
- **Uc**: ① 타일이 이펙트 순간(+ `shatterTileVanishSeconds`)에 사라지고 72에서 다시 바뀌지 않음 ② Falling Rocks와 함께 맞춰 봄 ③ 회수 때 꼬리가 칸 아래로 들어가 부서진 칸 위에 안 보임(부족하면 `tailRetractDepth` 늘림) ④ 회수 뒤 휩쓸기가 지금처럼 시작 ⑤ 보스 동작·Idle은 지금과 같음(동작 줄 4·상태 줄은 TR-d).
- 고친 파일(모두 우리 줄): 클립 채널·유닛 표시·표시 계약·창구·꼬리 표시·꼬리 계약·꼬리 움직임 조각·꼬리 처리기·사실 처리기·사건 Presenter·씬 표시 + 새 수집기.

### 8.6 실행 기록 — TR-0·TR-d (2026-11-23 사용자 "클립 넣었어, TR-d 진행해", 에셋 한 줄·문서, 컴파일 미확인, 새 시험 없음)

- TR-0(사용자): 클립 넷 `Stage2Boss_TailStab_Enter`·`_Idle`·`_Exit`·`_Hit`(+ `.meta`, 커밋 전), 옛 `Stage2Boss_TailStab`(+ `.meta`) 삭제. 보스 묶음 `CombatUnitAnimation_Stage2Boss` 줄도 사용자가 넣음: 열쇠 3 본 단계 = `_Enter`(이벤트 [Event1, 0, 0]), 열쇠 4 = `_Exit`(이벤트 목록 비움 = [Event1, 0, 0]), 상태 TailExposed = Idle `_Idle`·섞기 0.2·피격 본 단계 `_Hit`.
- 대조(Claude): 표식 셋 — `_Enter` 0·1.5·1.733, `_Exit` 0·0.067·1.233, `_Hit` 0·0.2·1.0, `_Idle` 표식 없음. 루트 곡선 없음(넷 모두). 반복: 셋은 꺼짐(맞음), **`_Idle`이 꺼져 있어 켬**(`m_LoopTime: 1`, 상태 Idle 규칙 — 꺼져 있으면 부트 DB 생성 멈춤). 옛 클립 GUID를 가리키는 곳 없음.
- 보고: 동작 줄·상태 피격의 블렌드(In·Between·Out)가 모두 꺼져 있어, 꼬리 공격·회수·상태 피격이 끝나면 Idle로 바로 바뀜(튀면 그 줄의 blendOut을 켬). 회수 ClipEvent가 0.067초라 꼬리는 회수 동작 거의 처음에 들어가기 시작함(값은 그 줄 이벤트 지연으로도 늦출 수 있음).
- 문서: 폴더 배치 안내(갱신 줄·`Support/` 줄·§2 규칙 줄 둘), 이펙트·소리 창구 안내 53번 줄(타일 사라짐 기준), 설계 §11.6 구현 메모.
- **Ur**: ① 컴파일·부트 통과 ② 꼬리 공격 끝 → 꼬리 넣은 채 Idle ③ 그동안 보스가 맞으면 `_Hit` → 그 Idle ④ 회수 동작 → 꼬리 들어감 → 보통 Idle ⑤ 회수 뒤 휩쓸기 ⑥ 타일 사라짐·회수 깊이(Uc) ⑦ 결과를 건너뛰어도 상태가 맞음.
- 남은 것: Unity 확인(Ub·Uc·Ur), 공유(호진님 — 클립 묶음 새 칸 `stances`·상태 Idle 규칙, TB-e Te.3에 함께), 커밋(새 `.cs` 둘 `CombatUnitStance`·`CombatShatterCliffs` + `.meta`, 클립 넷 + `.meta`와 묶음 에셋·옛 클립 삭제는 한 커밋).

### 8.7 회수 순서 바꿈 (2026-11-23 사용자 "_Exit 클립은 꼬리가 먼저 사라지고 나서 실행돼야 함", 코드 한 갈래·문서, 컴파일 미확인, 새 시험 없음)

- 바뀐 것(설계 TB21·Q-TB31 A를 대신함): 회수 = 꼬리 역재생 + 칸 아래로 내려가기(회수 시작부터) → 꼬리 숨김 → **그 순간** 상태 끔 + 보스 회수 동작(`TailRetract`, `_Exit`) → 끝나면 보통 Idle. 꼬리가 들어가는 동안 보스는 꼬리 넣은 채 Idle 그대로.
- 완료는 그대로 꼬리가 다 들어간 순간(Q-TB32 A). 휩쓸기는 행동 실행(보스 회수 클립)이 끝날 때까지 기다림.
- 동작 줄 4의 이벤트 줄은 순간으로 쓰지 않게 됨(표식 셋은 동작 줄 규칙이라 그대로 필요). 꼬리가 사라진 뒤 회수 동작까지 틈을 두는 창구는 없음 — 필요하면 말씀.
- 고친 곳: 꼬리 처리기 `BeginRetraction`(가라앉기를 시작에, 상태 끔·보스 클립을 가라앉기 끝 뒤), `PatternClip` 끝 선택 인자 시작 시점, 열쇠 문서·묶음 SO 툴팁.
- **Ur 4 바뀜**: 꼬리 들어감(보스는 꼬리 넣은 채 Idle) → 꼬리 사라짐 → `_Exit` → 보통 Idle.

### 8.8 꼬리·몸 피격 동시 (2026-11-23, 설계 §12 TB25, 컴파일 미확인, 새 시험 없음)

- 사용자 보고 "Akimbo 2발로 꼬리를 쏘면 꼬리 1회, 몸 1회" → 탄마다 꼬리·몸이 함께 맞게: 앞 탄 접촉 피격도 꼬리 피격(`TryBeginContact`), 마지막 탄 사건 피격은 꼬리만이어도 몸 피격을 냄(`TryBegin`의 건너뛰기 걷음), `PlayTailHit`은 반환값 없음. 몸만 맞으면 꼬리 그대로.
- **Uh**: ① Akimbo로 꼬리 → 꼬리 Hit·몸 `_Hit`가 두 번 함께 ② 몸 → 몸만 ③ 꼬리 Hit이 다시 맞으면 처음부터.

### 8.9 실행 기록 — TB-e (2026-11-23 사용자 "TB-e 진행해" → 중간에 꼬리·몸 피격 동시(§8.8) → "TB-e 이어서", 컴파일 미확인, 새 시험 없음)

- **Te.1 호버 설명**: 경고 칸(가운데·둘레)·드러난 꼬리 칸 설명 — `CombatEnvironmentText.AppendTailBoss`(칸은 Core 표시 사실 `ReadTailBossPresentation`, 패턴 없음·끝이면 없음), 틀 둘(`CombatEnvironmentDescriptions.TailShatterWarning`·`TailCell`), 토큰 `{분쇄피해}`·`{불길피해}`(값 = `TerrainShatterPatternFacts`), 연결 줄 둘(설명 틀 Factory·입력 Factory). 비어 있던 에셋 문구 둘에 초안(사용자가 고칠 것). **보스 패턴 설명(TP-15, `patternDescription`)은 하지 않음** — 보스 패턴 정보창 설계(BI)가 맡음(CLAUDE.md "TP-15·Te.1은 이 설계로 다시 정할 것").
- **Te.2**: 폴더 배치 안내 갱신 줄(꼬리 보스 파일 자리)·§2 규칙 줄 "몸과 다른 부위가 칸에 드러나는 보스", 설계 구현 메모 §11.6·§12.
- **Te.3 공유(미전달)**: 새 [꼬리 보스 공유](../handoffs/2026-11-23-combat-tail-boss-view-share.md)(민형님 — Factory·ServiceKeys 연결 줄·Render 이펙트 53·꼬리 모델/보스 프리팹 메모, 호진님 — View 표 `TailBossVisual`·클립 묶음 `stances`·동작 열쇠·`CombatLaunchMoves` 이름 바꿈), Core 전달 문서 §82(대응 범위·계약 체크리스트 자리·확인 둘, 제목 갱신), 사운드 작업자 안내 꼬리 보스 소리 네 줄(임시 슬롯).
- **Te.4**: 묶음 끝 검토(새 에이전트 하나, 7기준) — 결과는 아래 §8.10.
- Te.5: 평가 아티팩트 '적용 기록'은 평가 목록 밖 기능이라 차수 없음.
- **Ue**: ① 경고 칸·불길 칸 호버에 이름 + 피해 수치 ② 꼬리 칸 호버에 꼬리 설명(낭떠러지 설명과 함께) ③ 문구 틀 오류 없이 전투 진입.

### 8.10 묶음 끝 검토 (2026-11-23, 새 에이전트 하나, 7기준, 읽기 전용)

- 점수 약 **8.1**(SSOT 7.5·SOLID 7.5·FW 9.5·독립성 8.0·캡슐화 8.0·C#/Unity 8.0·If/Tick 8.5). 컴파일 오류 후보 0, 높음 0.
- **M1**: 결과 끝 상태 맞추기(`CombatSceneDisplay` 한 줄)가 꼬리 그리기 조건(`FieldTailBossPresenter.Render`)을 다시 씀 + 수명·순서만 맡는 씬 표시가 꼬리 보스를 앎 → 권장: 판정 `IsTailShown` 하나를 `CombatTailBossCells`에 두고 Render·상태 맞추기가 함께 부름, 맞추기는 필드 표시 `RenderObjects`로(대리자), `global::` 대신 using.
- 낮음: L1 래그돌(Pause) 중에도 바닥 섞기 끝 되돌리기가 돎(지금 보스 프리팹엔 래그돌 없어 잠복) / L2 꼬리 피격 입구가 갈려 보스를 죽이는 탄·죽음의 손 휩쓸기 피격 길에서 빠짐 → 입구 둘로 모음 / L3 호버마다 표시 사실 전체를 다시 만듦(칸이 바뀔 때만이라 작음) → 꼬리 표시가 든 값 재사용 / L4 결과 끝 `ShowTail` 조기 반환이 높이를 다시 맞추지 않음(타일 높이 ≠ 0 챕터에서만, 잠복) / L5 채널 없이 기억한 상태를 나중 채널에 안 걸음(지금 닿지 않음) / L6 분쇄도 회수처럼 동작 없이 다시 시도 / L7 낡은 주석("회수 시작에 끔" 셋)·안 쓰는 멤버(`CombatContactParts.IsTailOnly`·`HitsTail`, `UnitClipChannel.HasBase`)·쓰지 않는 using·닿지 않는 `HideTail` 폴백.
- 문제 없음으로 확인: 채널 섞기 무게·시간·컨트롤러 없는 유닛·Dispose, 상태 켬·끔 경로(L1 빼고), 회수 다시 시도의 부작용 없음, 낭떠러지 한 번 보이기·취소, `CanStart` Ending 예외 삭제(`CanOverlap`이 같은 주체·묶음 밖을 계속 막음).
- 반영 결정 대기.

### 8.11 검토 권장 반영 (2026-11-23 사용자 "권장대로 반영", 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

- **M1**: 꼬리 보임 판정 `CombatTailBossCells.IsTailShown` 하나 — 꼬리 표시 `Render`가 꼬리 그리기와 "꼬리 넣은 채" 상태 맞추기에 함께 씀(패턴 끝이면 상태 끔). 상태 입구는 꼬리 표시 생성 인자(`units.Presentation.SetStance`, Factory 두 줄 — 운영 표시·특성 연출 확인 도구). 씬 표시 `CombatSceneDisplay`의 상태 줄은 걷어 그 파일은 HEAD와 같음(계획 TP-57·§8.5의 자리를 바꿈).
- **L1**: 클립 채널이 멈춘 동안(래그돌·꺼진 표시) 바닥 섞기를 진행하지 않고, 상태 Idle을 다 거둔 뒤 아래 되돌리기는 `Resume` 때로 미룸(`_restoreOnResume`).
- **L2**: 꼬리 피격 입구 `CombatHitStart.PlayPartHits` 하나 — 캐릭터 처리기 Core 사건 시작(피격·사망 공통 — 보스를 죽이는 탄도), 연발 앞 탄 접촉 피격, 죽음의 손 휩쓸기 피격의 맞는 순간. 사건 피격 `TryBegin` 안의 호출은 걷음.
- **L3**: 환경 설명이 꼬리 표시가 마지막으로 그린 표시 사실(`ICombatTailBossInspection.Shown`, 새 읽기)을 읽음 — `ReadTailBossPresentation`을 다시 부르지 않음. 입력 Factory 환경 설명 줄에 `feedback.TailBossInspection`.
- **L4**: 결과 끝 `ShowTail`이 같은 칸·다 솟은 꼬리면 클립은 그대로 두고 자리만 다시 맞춤(낭떠러지가 바탕 높이를 바꿨을 때). 확인 대상: 타일 높이가 0이 아닌 챕터에서 결과 끝에 꼬리가 낭떠러지 바닥으로 한 번 내려앉아 보일 수 있음.
- **L5**: 유닛 표시가 상태 Idle 클립도 기억하고, 채널이 상태보다 늦게 생기면 섞기 없이 걸어 줌.
- **L6**: 분쇄도 보스 클립을 빌리지 못하면 동작 없이 한 번 더 시작(`TryBeginShatter(…, withMotion)`), 닿지 않게 된 `ShowShatterImpactNow` 걷음.
- **L7**: 회수 둘째 시도 뒤 닿지 않는 `HideTail` 폴백 걷음, 쓰지 않는 `CombatContactParts.IsTailOnly(사건)`·`HitsTail`·`UnitClipChannel.HasBase`·`CombatShatterCliffs`의 using 걷음, 낡은 주석("회수 시작에 끔") 둘·설계 TB23 "바뀜" 표시, 꼬리 피격 문서 입구 이름.
- 공유 메모 Factory 표 고침(꼬리 표시 셋째 인자·환경 설명 인자). **Uf**: ① 꼬리 넣은 채 Idle이 결과를 건너뛰어도 맞음 ② Akimbo로 보스를 죽이는 마지막 탄도 꼬리 Hit ③ 결과 끝 꼬리 자리 ④ 경고 칸·꼬리 칸 호버 그대로.

### 8.12 첫 분쇄 뒤 보스가 땅속에 묻힘 고침 (2026-11-24 사용자 "최초 분쇄 공격 시에는 TailStab_Idle이 안 들어감" → 진단 로그, 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

- **증상**: 첫 분쇄의 꼬리 찌르기(`_Enter`)가 끝나면 보스 모델이 안 보임(체력 바만 남음). 꼬리를 때리거나 다음 분쇄 때는 보였다고 보고됨.
- **원인(재생 진단 로그 `[꼬리보스진단]` 두 번, 2026-11-24)**: 렌더러·가중치·그래프는 정상(on=1·forceOff=0, 바닥 = 상태 Idle 1.0). `_Enter`를 빼는 순간 채널의 아래 되돌리기(`RestorePose`)가 뼈를 준비 때 자세로 돌리는데, 이 모델은 준비 때 자세의 Root가 y −3.63(몸이 땅속)입니다. 그 뒤 상태 Idle 재생(`AnimationClipPlayable`)이 움직이는 곡선(가슴·머리)은 다시 쓰지만 값이 일정한 곡선(Root·Pelvis 위치 등)은 다시 쓰지 않아 Root가 −3.63에 남았습니다. 컨트롤러 Idle은 매 프레임 다시 써서 보통 피격 뒤에는 문제가 없었습니다. `_Idle` 클립을 다시 저장(바인딩 717개)해도 같아 클립 파일 문제가 아님을 확인.
- **고침**(`UnitClipChannel`, 우리 줄): 바닥이 상태 Idle로 드러나는 순간 그 Idle 클립을 지금 시각으로 한 번 `SampleAnimation`해 모든 곡선을 채움(`ResampleStance`) — 위층을 빼고 바닥으로 돌아온 때(`End`), 멈춘 동안 미룬 되돌리기를 재개 때 한 때, 상태 Idle 섞기가 다 끝난 때·0초로 바로 켠 때. 위층이 덮고 있거나 멈춘 동안(래그돌 등)은 찍지 않음. 움직이는 곡선은 같은 프레임 그래프 평가가 다시 덮음.
- **확인(2026-11-24 재생 로그)**: 첫 분쇄의 `_Enter`를 뺀 뒤, Akimbo 두 발 꼬리 피격(`_Hit` 두 번)을 뺀 뒤 모두 Root가 y 0.02(땅 위)에 남음, 오류 없음. 진단 로그는 확인 뒤 지움(`FieldUnitView`는 커밋된 판과 같아짐, `UnitClipChannel`은 고침 17줄만 남음).
- **Ug 남은 것**: 회수 뒤 보통 Idle로 돌아오는지, 두 번째 분쇄도 같은지(이번 재생에서는 회수·두 번째 분쇄 전에 끝남).

### 8.13 회수 뒤 다시 땅속으로 내려감 고침 (2026-11-24 사용자 "꼬리 공격 회수 후 바닥으로 내려감", 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

- **원인**: §8.12와 같은 원리를 다른 자리에서 놓쳤음. 회수 때 상태 Idle을 거두는 순간(`FinishStanceClear`)에도 아래 되돌리기가 Root를 준비 때 자세(y −3.63)로 돌리는데, 그때 위에서 도는 회수 동작(`_Exit`, 사건 클립 위층)도 클립 재생이라 값이 일정한 곡선을 다시 써 주지 않음. §8.12 고침은 바닥이 상태 Idle일 때만 찍어 이 자리를 덮지 못했음.
- **고침**(`UnitClipChannel`, 우리 줄): `ResampleStance` → `ResampleVisible` — 아래 되돌리기를 하는 모든 자리(`End`·`CrossFade`(앞 위층을 뺄 때)·`FinishFadeAt`·`FinishStanceClear`·`Resume`)와 상태 Idle을 켠 때 바로 뒤, 지금 보이는 클립을 그 시각으로 한 번 `SampleAnimation`: 위층이 있으면 그 위층의 층 클립(몸·탑승물·부속), 없으면 컨트롤러 Idle(층 0의 가장 무거운 클립, 상태 Idle 가중치 1 미만일 때)과 상태 Idle(가중치 0 초과일 때) 차례로. 컨트롤러 재생을 필드 `_controllerPlayable`로 기억. 멈춘 동안은 찍지 않음.
- 함께 바뀌는 것: 래그돌 시작 직전 꼬리 끊기(`CutTail` → `End`)가 이제 준비 때 자세(이 모델은 땅속)가 아니라 지금 Idle 자세를 남긴 채 래그돌로 넘김.
- **Uh2 문제 없음(2026-11-24 사용자)** — §8.12 남은 확인(회수 뒤·두 번째 분쇄)도 함께 끝남. 확인 항목: ① 회수(`_Exit`) 동안과 끝난 뒤 보스가 땅 위 ② 첫·두 번째 분쇄 뒤 꼬리 넣은 채 Idle ③ 꼬리 피격 뒤 ④ 보통 피격(꼬리 넣기 전) 뒤 ⑤ 다른 유닛(카우보이 말·부속 클립 유닛) 공격·피격 뒤 자세 이상 없음.
