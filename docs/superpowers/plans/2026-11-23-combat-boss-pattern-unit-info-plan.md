# 전투 보스 패턴 정보창 표시 Task 계획 (1장 음파 보스·2장 꼬리 보스)

- 날짜: 2026-11-23(2판 2026-11-24)
- 설계: [boss-pattern-unit-info-design](../specs/2026-11-23-combat-boss-pattern-unit-info-design.md)(2판, BI1~BI11).
  - 1판 결정: Q-BI1~Q-BI4·Q-BI6 권장 A. Q-BI5(임시 아이콘)는 이번 작업에서 뺌(2026-11-23 사용자 "Q-BI5는 빼고 해").
  - 2판 결정(2026-11-24 사용자 "보스는 해당 방식으로 통일. 기본 공격 방식은 추후 진행." + 질문 답 둘): Q-BI7 B(1장도 함께), Q-BI8 추후, Q-BI9 B(적 턴 동안 1장 줄 비움), Q-BI10 A(1장 값 = 범위 미리보기 답).
- 상태: **BI-a~BI-c 코드·에셋 완료(2026-11-24, 컴파일 미확인, Unity 확인 대기 — §4.3), 남은 것 BI-d.** 계획에서 정한 것 TP-1~TP-22와 설계 P1~P8은 쓴 그대로 진행했다(§1). 착수 조건은 풀렸다(§0).
- 진행 규칙(CLAUDE.md): Phase마다 멈추고 보고한다. 새 시험은 없고, 전투 View라 MSBuild도 돌리지 않는다(보고에 "컴파일 미확인"). 검토 에이전트는 묶음 끝(BI-d)에 한 번 돌린다.

## 0. 착수 조건

- 꼬리 보스 연결 묶음은 커밋됐다(`4b8715c49` "Stage2Boss 휩쓸기" — `ViewTableKey`·`ViewDataBase`·`ViewDataBaseFactory`·`CombatSceneDisplayFactory`·`CombatDisplayTables`·`CombatDisplayValues`·`CombatDisplayValueReader`·`CombatUnitRangeHover`·`CombatSelectionDisplay`). SelectArrow 묶음도 커밋됐다(`727263c0d`). **TP-1은 풀렸다.**
- 2026-11-24 작업 트리에 커밋 전인 것은 꼬리 보스 회수(TR) 변경이다. 이 계획이 고칠 파일과 겹치지 않는다. 다만 `StageFieldView_Default.asset` 등 에셋이 섞여 있으니 커밋 때 이 계획 파일만 고른다.

## 1. 계획에서 정한 것 (TP, 사용자 확인 대상)

| 번호 | 정한 것 | 이유 |
|---|---|---|
| TP-1 | 꼬리 보스 연결 묶음과 SelectArrow 묶음이 커밋된 뒤 착수한다 — **풀림(§0)** | 같은 파일 여섯 |
| TP-2 | 새 `.cs`·폴더의 `.meta`는 직접 쓴다(새 GUID). 에셋 YAML이 스크립트 GUID를 가리켜야 해서다 | 전투 스킬 SK-b와 같은 방법 |
| TP-3 | 검사·틀 해석 시점 = `CombatDisplayTables`를 만들 때. 운영에서는 부트의 View 초기화 `CombatViewSystem.InitData`이고, DB 실시간 반영의 다시 만들기와 특성 연출 확인 도구도 여기를 지난다 | 코드 대조로 바로잡음 — 설계 1판 초안의 "전투 진입 때"는 틀림(`CombatViewSystem.cs:163`) |
| TP-4 | 표 묶음이 `BossPatterns` 속성으로 `CombatBossPatternTexts`를 들고, 매퍼는 표 조회가 아니라 이것을 받는다 | 틀을 한 번만 해석한다. 검사와 쓰는 곳이 같은 객체다 |
| TP-5 | 외형 Data 검사: 키 `None`이면 거절, 정의 안 된 키면 거절, 이름이 공백이면 거절. 설명·아군 피해 줄은 비어도 됨 | 이름이 Hover 제목이라 빠지면 안 됨 |
| TP-6 | 조회: `Get(key)`(없으면 `KeyNotFoundException`)·`TryGet`. 같은 키 두 줄은 표 만들 때 거절한다 | 상태 외형 표 꼴 |
| TP-7 | 체력 경계 줄 형식: `체력 경계: ` + 줄마다 `{Percent}%({Health})`를 ` · `로 잇는다. 지난 경계는 `<color=#8C8C8C><s>…</s></color>`로 감싼다. 2장 휩쓸기는 예약이면 다음 줄 `꼬리 휩쓸기 예약됨`. 1장 단계 줄은 설계 BI4 표. 줄 사이는 `\n` | 설계 BI4. 경계 줄은 비율·체력·지남 셋을 받는 함수 하나(P2) |
| TP-8 | 설명 틀의 `\n` 글자(백슬래시 n)는 줄바꿈으로 바꾼다 | 특성 설명과 같은 규칙(`TraitDescriptionFormatter.Normalize`) |
| TP-9 | 아군 피해 줄은 그 키의 아군 피해 읽기가 있고(2장 둘), 값이 참이고, 칸이 비어 있지 않을 때만 붙인다 | 설계 BI2·BI3 |
| TP-10 | `Append`는 원래 배열을 복사한 새 배열을 돌려준다. 특성 줄 뒤에 패턴 줄을 붙이고, 대신하는 특성(음파 → 550) 줄은 뺀다. 플레이어 스킬 줄은 호진님 `aa5892e9b`가 빼서 순서 고려가 없다 | 배열을 공유하지 않음 |
| TP-11 | 에셋: 아이콘 칸은 비운다(Q-BI5 뺌). 이름은 "지형 분쇄"·"꼬리 휩쓸기"·"음파"·"발구르기"·"포효", 설명·아군 피해 줄은 설계 BI7 초안 그대로 | 결정 |
| TP-12 | 새 폴더 다섯의 `.meta`도 넣는다: `Table/BossPattern/`·`Table/BossPattern/Item/`·`Descriptions/BossPatterns/`·`DataBaseSO/ViewGroup/StageBossPatternVisual/`·그 `Item/` | 폴더 `.meta`가 빠지면 Unity가 새로 만들어 GUID가 PC마다 달라짐 |
| TP-13 | 검사할 키 = 토큰 표에 줄이 있는 키(이번에는 10·20·30·40·50 다섯). 토큰 표에 없는 키는 표 줄을 요구하지 않고 정보창에도 붙이지 않는다(설계 P4 — 붙일 때 키마다 한 번 경고) | Core가 키를 더해도 부트가 멈추지 않게(설계 §1.3) |
| TP-14 | 토큰·설명 함수는 `IBossPatternFacts`를 받는다(2장 `BossPatternFacts`도 구현). 줄 만들기 안쪽은 `IReadOnlyList<IBossPatternFacts>`를 받는 함수 하나다. 2장 목록(`IReadOnlyList<BossPatternFacts>`)은 공변이라 그대로 넘긴다 | 두 보스가 같은 길 |
| TP-15 | BI-b에서 매퍼·Presenter 서명에 1장 값 자리(`Stage1BossPresentation`)를 함께 만들고, BI-c 전까지는 null을 넘긴다 | BI-b만 켜도 되고(기능 독립성), BI-c가 서명을 다시 바꾸지 않음 |
| TP-16 | 공유 답 기억 `CombatUnitRangeAnswers`는 입력 Factory가 씬 입력마다(연결 수명) 하나 만들어 호버와 새 소유자에 넘긴다 | 호버의 지금 기억 수명과 같음 |
| TP-17 | 호버의 기억은 답 전체(`UnitAttackRangeResult`, readonly struct)와 칸 배열 둘을 한 항목으로 쥔다. 칸 배열은 넣을 때 한 번 만든다(지금과 같음) | 호버는 배열, 새 소유자는 `Stage1Boss`를 씀 |
| TP-18 | 새 소유자의 고른 유닛은 계약 `ICombatInspectionRangeFeedback.InspectedCharacterId`로 읽는다. `CombatInputFacts`에는 칸을 더하지 않는다 | 입력 사실 생성자는 많은 곳이 읽음. 고른 유닛과 답 넘기기가 같은 주인(선택 표시) |
| TP-19 | `InspectedCharacterId` = 선택 상태의 고른 ID가 보인 사실에서 캐릭터이면 그 ID, 아니면 Empty. 표시가 해제됐으면 Empty | 구조물은 범위 답이 없음 |
| TP-20 | 새 소유자는 포인터를 받지 않는다(`Target = None`, `IsBackground = true`). 목록 맨 뒤(호버 다음)다 | 같은 Tick에 다른 배경 요청이 먼저 슬롯을 씀 |
| TP-21 | 답을 표시에 넘기는 곳은 감시 단계 하나다. 응답 단계는 공유 기억에 넣기만 한다(다음 감시 단계가 넘김) | 넘기는 자리 하나. 한 Tick 늦어도 화면 차이 없음 |
| TP-22 | Presenter는 답을 받거나 지울 때 `CombatUnitInfo.ShowSelection()`만 부른다(`Refresh` 아님). 받을 때는 고른 유닛과 답의 유닛이 같을 때만 다시 그린다 | 선택이 바뀐 것이 아니라 선택 강조·HUD를 다시 맞출 필요 없음 |

## 2. Phase와 Task

### BI-a 값 (화면 변화 없음)

| Task | 할 일 | 파일 |
|---|---|---|
| Ta.1 | 불변 값 `BossPatternVisualData`(`Key`·`DisplayName`·`Icon`·`Description`·`FriendlyFireDescription`, 검사 TP-5) | 새 `DataBaseSystem/Data/View/Table/BossPattern/Item/BossPatternVisualData.cs` |
| Ta.2 | 입력 SO `BossPatternVisualDataSO`(칸 다섯·툴팁, `GetData()`가 매번 새로) | 새 `…/BossPattern/Item/BossPatternVisualDataSO.cs` |
| Ta.3 | 표 SO `BossPatternVisualDataTableSO` | 새 `…/BossPattern/BossPatternVisualDataTableSO.cs` |
| Ta.4 | 조회 `IBossPatternVisualTableQuery`·`BossPatternVisualTable`(TP-6) | 새 `DataBaseSystem/Queries/ViewDataBase/ViewTable/BossPatternVisualTable.cs` |
| Ta.5 | 연결 줄: `ViewTableKey.BossPatternVisual`, `ViewDataBase` 세 줄(계약 속성·속성·생성자 조회), `ViewDataBaseFactory` 한 줄 + using | 민형님 연결 줄(BI-d에서 공유) |
| Ta.6 | 에셋: 표 + 다섯 줄(TP-11), `ViewGroup.asset` 한 줄, `.meta`(TP-2·TP-12) | 새 `DataBaseSO/ViewGroup/StageBossPatternVisual/BossPatternVisualDataTable.asset`·`Item/BossPatternVisual_TerrainShatter`·`_TailSweep`·`_SoundWave`·`_Stage1Stomp`·`_Stage1Roar.asset` |

**Ua 확인(사용자):**

1. 컴파일된다.
2. Play From Boot로 부트가 DB 생성에서 멈추지 않는다.
3. 인스펙터에서 표와 다섯 줄의 칸 다섯이 보인다.

### BI-b 2장 표시 (2장 보스 정보창에 나옴)

| Task | 할 일 | 파일 |
|---|---|---|
| Tb.1 | ~~`CombatDisplayValues.TailBoss` 읽기~~ **건너뜀 — `4b8715c49`에 있음** | — |
| Tb.2 | 토큰 표 `BossPatternDescriptionBindings`: 다섯 키의 토큰(설계 BI3), 키마다 아군 피해 읽기(2장 둘)·대신하는 특성(음파 → `TraitKey.SoundWave`), `TryGet(key, out row)`·보여 주는 키 목록(TP-13·TP-14) | 새 `ViewSystem/Descriptions/BossPatterns/BossPatternDescriptionBindings.cs` |
| Tb.3 | `CombatBossPatternTexts`: 생성자에서 토큰 표의 키마다 줄 확인·틀 해석(BI6·TP-3·TP-13). 설명 = 틀 + 아군 피해 줄 + 상태 줄(TP-7~TP-9). `Append(abilities, id, tailBoss, stage1Boss)`(TP-10·TP-14, 모르는 키는 한 번 경고) | 새 `Combat/Selection/CombatBossPatternTexts.cs` |
| Tb.4 | 표 묶음: 생성 인자 `IBossPatternVisualTableQuery bossPatterns`, 속성 `BossPatterns = new CombatBossPatternTexts(…)`, `From` 한 줄 | `CombatDisplayTables.cs` |
| Tb.5 | 매퍼: 생성 인자 `CombatBossPatternTexts`, `Map`·`Character`에 `TailBossPresentation tailBoss, Stage1BossPresentation stage1Boss`, `traits` 줄 뒤 한 줄. Presenter: `_tailBoss` 받기(`Synchronize`)·넘기기(`ReadSelection`, 1장은 null — TP-15)·비우기(`Clear`) | `Selection/CombatInspectionInfo.cs`·`Selection/CombatInspectionPresenter.cs` |
| Tb.6 | 매퍼 생성 줄에 `tables.BossPatterns` | `Factory/Runtime/InGame/View/CombatSceneDisplayFactory.cs:186` |

**Ub 확인(사용자):** 설계 §6 "BI-b 뒤" 1~6. 1번 아이콘은 사용자가 에셋에 넣은 뒤 본다.

### BI-c 1장 표시 (1장 음파 보스 정보창에 나옴)

| Task | 할 일 | 파일 |
|---|---|---|
| Tc.1 | 공유 답 기억 `CombatUnitRangeAnswers`: 호버의 `RememberedAnswers`를 꺼내 항목을 답 전체 + 칸 배열 둘로(TP-17). 넣는 조건 `SourceRevision > 0 && SourceRevision == 지금 판`(설계 P6) | 새 `Input/Interaction/CombatUnitRangeAnswers.cs` |
| Tc.2 | 호버: 생성 인자로 공유 기억을 받고 안쪽 클래스를 지움. 받는 조건을 `SourceRevision`으로. 보이는 동작은 같음 | `Input/Interaction/CombatUnitRangeHover.cs` |
| Tc.3 | 표시 계약 `ICombatInspectionRangeFeedback`(설계 BI10). 주인 `CombatSelectionDisplay`(TP-19, 해제 뒤 무시). Presenter: `_rangeAnswer` 받기·지우기·`ReadSelection`이 고른 유닛과 같을 때만 `Stage1Boss`를 넘김(TP-22), `Clear`가 비움 | 새 `Input/Contracts/ICombatInspectionRangeFeedback.cs`, `Selection/CombatSelectionDisplay.cs`·`Selection/CombatInspectionPresenter.cs` |
| Tc.4 | 피드백 묶음: 속성 `InspectionRange`·생성 인자 `selection` | `Display/CombatInputFeedback.cs`, `Factory/Runtime/InGame/View/CombatSceneDisplayFactory.cs:207` |
| Tc.5 | 새 소유자 `CombatSelectedUnitRangeRequest`(설계 BI8·BI11, TP-18·TP-20·TP-21). 슬롯 규칙은 `CombatPreviewSlotRule` 그대로, 자격은 `CanInspectUnit` | 새 `Input/Interaction/CombatSelectedUnitRangeRequest.cs` |
| Tc.6 | 묶음: 생성 인자 하나·목록 맨 뒤(TP-20). 입력 Factory: 공유 기억 하나(TP-16)·호버 인자·새 소유자·묶음 인자 | `Input/Interaction/CombatInteraction.cs`, `Factory/Runtime/InGame/View/CombatSceneInputFactory.cs` |

**Uc 확인(사용자):** 설계 §6 "BI-c 뒤" 1~9. 사용자 로컬 시험 설정이 필요하다(지정 보스에 음파 특성 — 커밋하지 않음).

### BI-d 마무리

| Task | 할 일 |
|---|---|
| Td.1 | 폴더 배치 안내: `Selection/`·`Input/Interaction/`·`Input/Contracts/` 줄에 새 파일, §2에 규칙 둘("특성이 아닌 보스 패턴 정보창 줄은 `BossPatternVisual` 표 + `CombatBossPatternTexts`", "정보창이 쓰는 선택 유닛 범위 답은 `CombatSelectedUnitRangeRequest`가 받아 계약으로 넘김 — 호버와 답 기억 공유") |
| Td.2 | 꼬리 보스 계획 표시: TP-15는 "대신함(이 설계 Q-BI6 A)", Te.1의 Core 요청은 "필요 없음" |
| Td.3 | 공유(모두 미전달): 민형님 Factory 공유 새 절(연결 줄 셋 + Factory 셋), 현강님 구조 공유와 호진님 구조 공유 새 절(매퍼·Presenter·선택 표시 서명 줄), Core 전달 문서 새 절(창구 둘을 쓰기 시작함, 요청 없음, 제목 갱신 — CLAUDE.md 규칙) |
| Td.4 | 설계 구현 메모, CLAUDE.md 현재 상태 줄 |
| Td.5 | 묶음 끝 검토 에이전트 하나(7기준 + 컴파일 오류 후보) |

## 3. 커밋 묶음

- **BI-a:** 코드 넷 + 연결 줄 셋 + 에셋 여섯 + `ViewGroup.asset` + `.meta`를 **한 커밋**에 넣는다. 표가 없으면 DB 생성이 실패하고, 스크립트가 없으면 에셋이 깨진다.
- **BI-b:** BI-a 위에 얹는다. BI-a와 같은 커밋이어도 된다.
- **BI-c:** BI-b 위에 얹는다. 새 `.cs` 셋 + `.meta`와 바꾼 파일을 한 커밋에.
- 작업 트리의 꼬리 보스 회수(TR) 변경은 섞지 않는다.

## 4. 실행 기록

### 4.1 Core `9d7a884d9` 뒤 계획 점검 (2026-11-23 사용자 "9d7a884 코어 측 커밋 확인하고 계획 점검해봐", 코드 변경 없음)

`9d7a884d9`(천명님 "보스 패턴과 유닛 기본 공격 방식 조회 API 추가")는 develop 병합 `289b7f40a`로 이 브랜치에 들어와 있다. 인계는 [boss-pattern-and-unit-attack-inspection-core-view-handoff](../handoffs/2026-11-23-boss-pattern-and-unit-attack-inspection-core-view-handoff.md).

| 점검 | 결과 | 계획에서 바꾼 것 |
|---|---|---|
| 2장 창구(`ReadTailBossPresentation().Patterns`, 키 10·20, 값 칸) | 바뀌지 않음 | 없음 |
| `BossPatternKey`에 30·40·50 추가 | 설계 BI6("None 아닌 키 전부")대로면 부트 DB가 아니라 **표 묶음 생성(부트 `InitData`)에서 1장 키 줄이 없어 멈춤** | TP-13 — 검사 키는 토큰 표의 키 |
| 공통 계약 `IBossPatternFacts` | 2장 `BossPatternFacts`가 구현. 1장 목록은 이 계약의 목록 | TP-14 — 토큰·설명을 계약 형식으로 |
| 1장 음파 보스 패턴은 유닛 범위 미리보기 답 `Stage1Boss`로 | 지금 정보창은 미리보기를 묻지 않음. 넣으려면 선택 유닛 범위 답 흐름이 새로 필요 | 설계 Q-BI7 |
| 기본 공격 방식 `UnitAttackMethodFacts` | 정보창·덱 카드 아이콘용, 프리팹 칸 필요 | 설계 Q-BI8 |
| 착수 조건 | SelectArrow 묶음은 커밋됨(`727263c0d`). 꼬리 보스 연결 묶음은 그때 커밋 전 | §0 갱신, Tb.1 건너뜀 |
| 시험 | 우리가 고칠 시험 없음(그대로). Core 쪽은 인계 문서에 Core·CoreIntegration 결과가 있음(실패 하나는 `SoulEaterAuthoringTests`, 이 작업과 무관) | 없음 |

### 4.2 2판 — 1장 음파 보스 통일 (2026-11-24, 코드 변경 없음)

사용자 "보스는 해당 방식으로 통일. 기본 공격 방식은 추후 진행." 뒤 질문 둘을 했다.

- 첫 질문(1장 값 출처)에 사용자가 "2장은 Buffer 말고 Core가 연 창구 없음?"으로 되물었다. 2장 창구는 게시 상태의 읽기 함수 `ReadTailBossPresentation` 하나뿐이고 범위 답에는 2장 패턴이 없다고 답했다. 사용자가 "미리보기로 받기"를 골랐다(Q-BI10 A).
- 둘째 질문(적 턴 동안)은 "Core 안내대로 비움"(Q-BI9 B, 권장과 다름).

| 바뀐 것 | 내용 |
|---|---|
| 설계 | 2판: §1을 2장·1장·슬롯 사실로 나눔(플레이어 스킬 줄 삭제 `aa5892e9b`, 꼬리 보스 연결 커밋 `4b8715c49` 반영), BI3 토큰 다섯 키, BI4 상태 줄(경계 줄 공유·1장 단계 줄), BI5 `Append` 두 보스·특성 줄 숨김, BI8~BI11 새로, P1~P8 |
| 계획 | §0 착수 조건 풀림, TP-10·TP-11·TP-13 고침, TP-15~TP-22 더함, BI-c를 1장 표시로·마무리를 BI-d로, 에셋 다섯 줄 |
| 착수 조건 | 꼬리 보스 연결 묶음 커밋(`4b8715c49`)으로 TP-1 풀림. 지금 작업 트리의 TR 변경과는 고칠 파일이 겹치지 않음 |

### 4.3 BI-a~BI-c 코드·에셋 완료 (2026-11-24 사용자 "BI-c까지 진행해", 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Unity 확인 Ua·Ub·Uc 대기)

TP-1~TP-22·설계 P1~P8은 쓴 그대로 진행했다(사용자가 계획을 보고 진행을 지시함). 사용자 지시로 Phase 셋을 이어서 했고, 보고는 BI-c 뒤 한 번이다. 작업 중 사용자 커밋 `12d3ec3b6`(꼬리 보스 회수 등)이 들어왔고, 이 작업이 고친 파일과는 겹치지 않았다.

| Phase | 한 것 | 파일 |
|---|---|---|
| BI-a | 표·SO·조회(Ta.1~Ta.4), 연결 줄 셋(Ta.5), 표 + 다섯 줄 에셋(아이콘 비움, 설계 BI7 문구 초안)·`ViewGroup.asset` 끝 한 줄(Ta.6) | 새 `DataBaseSystem/Data/View/Table/BossPattern/{BossPatternVisualDataTableSO, Item/BossPatternVisualData, Item/BossPatternVisualDataSO}.cs`·`Queries/ViewDataBase/ViewTable/BossPatternVisualTable.cs`, `ViewTableKey`·`ViewDataBase`·`ViewDataBaseFactory`, 새 `DataBaseSO/ViewGroup/StageBossPatternVisual/`(표 + `Item/` 다섯) |
| BI-b | 토큰 표(다섯 키, 아군 피해 읽기, 음파 → 음파 특성 550 숨김), 줄 만들기 `CombatBossPatternTexts`(체력 경계·휩쓸기 예약·1장 단계 줄, 모르는 키 경고 한 번), 표 묶음 `BossPatterns`, 매퍼 `Map(…, tailBoss, stage1Boss)`, Presenter `_tailBoss`, Factory 매퍼 줄 | 새 `ViewSystem/Descriptions/BossPatterns/BossPatternDescriptionBindings.cs`·`Combat/Selection/CombatBossPatternTexts.cs`, `CombatDisplayTables`·`Selection/CombatInspectionInfo`·`Selection/CombatInspectionPresenter`·`CombatSceneDisplayFactory` |
| BI-c | 공유 답 기억 `CombatUnitRangeAnswers`(호버 안쪽 기억을 꺼냄, 넣는 조건 = 답의 `SourceRevision` = 지금 판), 호버가 그것을 받음, 계약 `ICombatInspectionRangeFeedback`(주인 선택 표시), Presenter 범위 답 받기·지우기, 피드백 묶음 `InspectionRange`, 새 배경 소유자 `CombatSelectedUnitRangeRequest`, 묶음 목록 맨 뒤, 입력 Factory 연결 | 새 `Combat/Input/Interaction/{CombatUnitRangeAnswers, CombatSelectedUnitRangeRequest}.cs`·`Combat/Input/Contracts/ICombatInspectionRangeFeedback.cs`, `CombatUnitRangeHover`·`Selection/CombatSelectionDisplay`·`Selection/CombatInspectionPresenter`·`Display/CombatInputFeedback`·`Input/Interaction/CombatInteraction`·`CombatSceneDisplayFactory`·`CombatSceneInputFactory` |

**계획과 다른 점(확인 대상):**

- **TP-15:** 서명은 BI-b에서 두 값을 받게 만들었다. Presenter는 BI-c까지 이어서 해 null 자리 판을 따로 두지 않았다.
- **TP-22 좁힘:** Presenter는 고른 유닛의 1장 표시 사실이 실제로 바뀔 때만(참조 비교) 정보창을 다시 그린다. 정보창이 열려 있을 때만이다. 아군 답이 와도 다시 그리지 않는다.
- **새 소유자 요청 정리:** 고른 유닛의 답이 공유 기억에 생기면(호버가 받음) 기다리던 자기 요청을 거둔다(Core 계산 한 번 덜함).
- **호버 정리:** 호버의 `_requestRevision`을 지웠다(판 대조를 기억 객체가 답의 `SourceRevision`으로 함).
- **경계 줄:** 경계가 없으면 "체력 경계:" 줄도 쓰지 않는다.
- **Factory 주석:** "주인 일곱" → "주인들"(속성이 늘어 낡은 수).

**정적 대조(컴파일 대신):**

- 새 `using`으로 생길 이름 충돌: `Application.Combat`·`Contracts.Combat`·`Contracts.Results`와 각 파일이 쓰는 형식 이름 사이 0.
- 생성자 호출처: 매퍼·묶음·피드백·호버·묶음 목록 모두 Factory 한 곳씩, 다른 곳 0(시험 포함).
- 새 GUID 20개 모두 저장소에 한 번씩(스크립트 아홉·폴더 다섯·에셋 여섯).
- `\n` 바꾸기 규칙은 `CombatBossPatternTexts`에 한 줄 사본으로 뒀다. 이미 세 곳에 같은 사본이 있다(특성 설명·회복 설명·훈련 등급, 다른 작업자 파일). 낮음, 묶음 끝 검토 대상.

**Unity 확인:** Ua(계획 §2 BI-a 1~3) → Ub(설계 §6 "BI-b 뒤" 1~6) → Uc(설계 §6 "BI-c 뒤" 1~9, 사용자 로컬 시험 설정 — 지정 보스에 음파 특성, 커밋 안 함).

**커밋 묶음(§3):** BI-a·BI-b·BI-c를 한 커밋에 넣어도 된다. 새 `.cs` 아홉 + `.meta`, 폴더 `.meta` 다섯, 에셋 여섯 + `.meta`, `ViewGroup.asset`, 바꾼 `.cs` 열둘. 작업 트리의 다른 변경(FMOD 캐시·글꼴·`CombatMapAuthoring.unity`·`DemonEnemyAnimationSetup.cs`·유닛 에셋 등)은 이 작업이 아니다.

**남은 것:** BI-d(폴더 배치 안내·꼬리 보스 계획 표시·공유 넷·설계 구현 메모·묶음 끝 검토).

### 4.4 발구르기 칸 뺌 (2026-11-24, Unity 확인 중 사용자 "발구르기를 빼자", 컴파일 미확인)

사용자 스크린샷(1장 보스 정보창)에서 칸은 넉백 특성 → 음파 → 발구르기 → (포효) 차례였다.

- 칸 줄이 가로 스크롤이라 넷째인 포효는 오른쪽 끝에 걸려 잘렸다.
- 음파 특성 칸은 의도대로 숨었다.
- 패턴 아이콘은 비어 있어 빈 틀로 보였다(Q-BI5).

**넉백 특성 검토:** 데이터에서 빼면 안 된다.

- 1장 포효는 자기 밀림 값이 없다. `Stage1Roar.PushDistance`가 보스의 넉백 특성 거리(4칸)를 읽는다.
- Core 정산도 "포효 밀림 = 진입 때 넉백 설정"인지 검사한다(`Stage1BossSchedule.cs:167`).
- 음파는 자기 값(2칸)을 쓴다. 보스는 일반 공격이 꺼져 있다(`canBasicAttack: 0`).

**결정(설계 Q-BI11):** 넉백 칸 숨기기(권장) 대신, 사용자가 발구르기 칸을 정보창에서 빼기로 했다. 넉백 칸은 그대로다.

**고친 것:**

- 토큰 표 `BossPatternDescriptionBindings`에 뺀 패턴 목록 `Hidden`(발구르기)과 `IsHidden`을 더했다. 보여 주는 키 `Keys`는 그 목록을 뺀다.
- `CombatBossPatternTexts`가 뺀 패턴을 경고 없이 건너뛴다. `StompPending` 단계 줄에 주석을 달았다.
- 토큰 줄·외형 표 줄·에셋 `BossPatternVisual_Stage1Stomp`는 남겼다. 목록에서 빼면 다시 보인다.

**잃는 것:**

- 1장 보스의 체력 경계(70%·30%)와 "음파 뒤 발구르기 예정" 줄이 정보창에 나오지 않는다.
- 포효 설명 초안의 "발구르기 다음 플레이어 턴에…" 문구는 그대로다(기획 확인 대상).

**사용자 질문 — "잠긴 특성 아이콘":** 발구르기 뒤 오른쪽 끝에 걸린 칸은 넷째 칸인 포효 패턴 칸이다.

- 아이콘이 비어 빈 틀만 보여 잠긴 칸처럼 보였다.
- 정보창 칸 코드(`CombatUnitInfoView`·`UnitAbilitySlot`)에는 잠김 개념이 없다.
- 발구르기를 뺀 뒤에는 포효가 셋째 칸이 된다.

Unity 확인 목록은 설계 §6 "BI-c 뒤"이고, 3판으로 고쳤다.

### 4.5 BI-d 문서·공유·묶음 끝 검토 (2026-11-24 사용자 "BI-d 진행해")

**문서·공유(모두 미전달):**

- 폴더 배치 안내: 새 파일 자리, §2 규칙 줄 둘.
- 꼬리 보스 계획: TP-15를 "대신함", Te.1을 "Core 요청 필요 없음"으로 표시.
- 공유: 민형님 Factory 공유 §64, 호진님 구조 공유 §23, 현강님 구조 공유 §32, Core 전달 문서 §83(제목 갱신, 요청 없음).
- 설계 §9 구현 메모.

**사용자가 에디터에서 바꾼 것(확인됨):**

- 에셋 폴더 이름을 `DataBaseSO/ViewGroup/BossPatternVisual/`에서 `StageBossPatternVisual/`로 바꿨다. 폴더 `.meta` GUID는 그대로라 참조가 깨지지 않는다. 문서 다섯(설계·이 계획·Factory 공유·호진님 공유·CLAUDE.md)의 경로를 이에 맞췄다.
- 아이콘을 넷(지형 분쇄·꼬리 휩쓸기·음파·포효)에 넣었다. 발구르기는 비어 있다(정보창에서 뺐으므로 보이지 않음). 그래서 TP-11·설계 BI7의 "아이콘 비움"은 이제 맞지 않는다.

**묶음 끝 검토(새 에이전트 하나, 정적 대조):** 컴파일 오류 후보 없음, 높음 0·중간 0·낮음 19, 7기준 약 9.39.

| 기준 | 점수 |
|---|---|
| SSOT | 9.0 |
| SOLID·SRP | 9.25 |
| Framework 계약 | 10.0 |
| 기능 독립성 | 9.25 |
| 캡슐화 | 9.75 |
| C#/Unity | 9.0 |
| If/Tick | 9.5 |

**낮음 목록과 권장(반영은 사용자 결정 대기):**

| 번호 | 문제 | 권장 |
|---|---|---|
| L1 | `\n` 바꾸기 규칙의 넷째 사본 | 그대로(다른 작업자 파일 셋을 같이 고쳐야 함, 후속 후보) |
| L2 | 답 → 칸 배열 식 두 벌(호버의 기억 못 한 답 갈래) | 반영: 그 갈래도 `new CombatUnitRangeAnswers.Answer(range)` |
| L3 | "같은 전투" 대조를 기억 밖 두 호출자가 따로 함 | 반영: `TryRemember`가 요청한 전투 번호를 받아 안에서 대조 |
| L4 | 자기 요청 기록(번호·유닛·전투)의 넷째 사본 | 그대로(후속 후보: 공용 값) |
| L5 | 부트에 한 번 만드는 표 묶음 안에 바뀌는 버퍼(`_patternRows`·`_text`·`_warnedKeys`) | 반영: 줄 버퍼 둘은 `Append` 안 지역 변수로(보스 정보창 갱신 때만 할당) |
| L6 | `CombatBossPatternTexts` 책임 여럿 | 그대로(229줄) |
| L7 | 선택 표시가 셋째 역할 | 그대로(다른 피드백 주인과 같은 꼴) |
| L8 | 호버의 `Clear`가 공유 기억을 비움(두 사용자 중 한쪽이 수명을 정함) | 반영: 호버는 비우지 않음. 판이 바뀌면 기억이 스스로 버리고, 연결이 끝나면 입력 묶음과 함께 사라짐 |
| L9 | 호버의 받는 조건이 바뀜(P6) | 그대로(받아들인 변경) |
| L10 | 1장 보스 없는 전투에서도 고른 캐릭터마다 판이 바뀌면 범위 조회 한 번 더 함(P5). HUD 가용성 조회보다 먼저 슬롯을 써서 그 답이 한 왕복 늦을 수 있음 | **결정 필요:** 그대로(P5, 기본 공격 방식 때 다시 씀) / 기본 공격 방식 전까지 전투 목표 대상만 묻기 |
| L11 | 선택 표시가 계약을 public 멤버로 구현 | 반영: 명시적 인터페이스 구현 |
| L12 | 정지(`Stop`)가 표시에 비우기를 알려 정보창을 다시 그림 | 반영: 정지는 자기 기록만 지움(Presenter는 `Clear`·`Release`가 스스로 비움) |
| L13 | 판이 바뀐 Tick에 새 판 답이 이미 기억에 있으면 정보창을 두 번 그림(지우기 → 넘기기) | 반영: 같은 유닛의 새 답이 있으면 지우기 없이 바로 넘김 |
| L14 | 기억 항목이 클래스(답마다 할당), 칸이 두 벌 | 그대로(답마다 한 번) |
| L15 | 보스를 고른 채 재생하면 사건마다 정보창 갱신에서 줄을 새로 만듦 | 그대로(매 프레임 아님) |
| L16 | 낡은 주석·문서: `CombatInteraction` 요약·인자 설명, 호버 요약의 "소유" 목록, SO 툴팁·토큰 표 요약의 뺀 패턴 예외, 폴더 이름, 아이콘 | 반영(주석·툴팁). 폴더·아이콘 문서는 위에서 맞춤 |
| L17 | 호버가 공유 기억을 포인터로 집을 때만 봄 — 고른 유닛 쪽이 같은 유닛 답을 먼저 넣어도 호버가 다시 물음 | 반영: `TryRequest` 앞에서도 기억을 봄 |
| L18 | L10과 같은 원인 | L10과 함께 |

검토가 참고로 적은 것: 1장 보스를 고른 채 명령하면 재생 동안 패턴 줄 둘이 빠지고 음파 특성 줄이 보였다가 돌아온다. Q-BI9 B와 Unity 확인 5번이 기대한 동작이다. 호버 중인 칸의 설명이 바뀔 수 있다는 점은 확인 대상이다.

### 4.6 검토 권장 반영 (2026-11-24 사용자 "권장대로 반영", 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

반영한 것은 L2·L3·L5·L8·L11·L12·L13·L16·L17 아홉이다. L10(고른 캐릭터마다 범위 조회)은 이 지시에 들어 있지 않아 그대로(P5)다.

| 번호 | 고친 것 | 파일 |
|---|---|---|
| L2·L3 | 받는 규칙을 공유 기억 한 곳으로. `TryRemember` → `Receive(requestedBattle, battle, revision, range)`: 늘 그릴 답 값을 돌려주고(칸 배열 식 하나), 같은 전투·답의 판 = 지금 판일 때만 기억 | `CombatUnitRangeAnswers`, 호버·새 소유자 응답 단계 |
| L8 | 공유 기억의 `Clear` 삭제, 호버 `Clear`가 기억을 비우지 않음. 판이 바뀌면 다음 답을 넣을 때 스스로 버리고, 연결이 끝나면 입력 묶음과 함께 사라짐 | `CombatUnitRangeAnswers`, `CombatUnitRangeHover` |
| L17 | 호버 `TryRequest` 첫머리에서 기억을 봄(정보창 쪽이 먼저 받은 답이면 그 답으로 그리고 기다리던 자기 요청을 거둠). `Pick`의 같은 확인은 지움(`TryRequest`가 맡음) | `CombatUnitRangeHover` |
| L12 | 새 소유자 `Stop`은 표시를 부르지 않고 자기 기록만 잊음(`ForgetShown`). 표시 쪽 사본은 Presenter `Clear`·`Release`가 비움 | `CombatSelectedUnitRangeRequest` |
| L13 | 감시 단계 차례를 바꿈: 넘긴 답이 지금과 같으면 끝 → 기억에 새 답이 있으면 비우지 않고 바로 넘김(Presenter가 전후 비교로 한 번만 그림) → 없으면 비우고 묻기 | `CombatSelectedUnitRangeRequest` |
| L5 | 줄 버퍼 둘(`_patternRows`·`_text`)을 `Append`마다 지역으로, 줄 만들기 함수 넷을 정적으로. 남는 바뀌는 상태는 모르는 키 경고 기록뿐 | `CombatBossPatternTexts` |
| L11 | 정보창 범위 답 계약을 명시적 인터페이스 구현으로 | `CombatSelectionDisplay` |
| L16 | 주석·툴팁: 묶음 생성자 `rangeHover`·`selectedRange` 인자 설명, 호버 요약의 소유 목록, SO 키 툴팁·토큰 표 요약에 뺀 패턴 예외 | `CombatInteraction`, `CombatUnitRangeHover`, `BossPatternVisualDataSO`, `BossPatternDescriptionBindings` |

**동작 차이:**

- 호버는 포커스를 잃거나 강제 선택이 끝나도 기억한 답을 남긴다. 같은 판이면 다시 집을 때 묻지 않는다(전에는 다시 물음).
- 고른 유닛의 새 판 답이 이미 기억에 있으면(호버가 받음) 정보창이 한 번만 다시 그려진다.

정적 대조: 지운 멤버(`TryRemember`·공유 기억 `Clear`·버퍼 필드)를 부르는 곳 0, 계약 멤버를 클래스 형식으로 부르는 곳 0(피드백 묶음이 계약으로만 냄).

**L10 결정(2026-11-24 사용자 "그대로 둠"):** 정보창에서 고른 캐릭터마다 범위 조회를 하는 방식(설계 P5)을 그대로 둔다. 판이 바뀌면 HUD 가용성 답이 한 왕복 늦어질 수 있다. 이 비용은 받아들이고, 나중에 기본 공격 방식 아이콘(Q-BI8)이 같은 답을 쓴다.

### 4.7 숨김을 SO로 옮김 (2026-11-24 사용자 "Hidden을 SO에 빼는 방향으로", 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

사용자 질문 "보스 패턴 비주얼 등록은 어디서? 발구르기도 테이블에서 안 뺐네"에서 시작했다. 정보창에 보일지를 코드(토큰 표의 `Hidden` 목록)가 정하던 것을 데이터로 옮겼다.

| 바뀐 것 | 파일 |
|---|---|
| 외형 줄에 숨김 칸 `hideInUnitInfo`(툴팁)를 더하고, 값 `HideInUnitInfo`를 생성자 끝 인자로 받음 | `BossPatternVisualDataSO`·`BossPatternVisualData` |
| 코드 목록 `Hidden`·`IsHidden` 삭제. `Keys`는 토큰 표의 모든 키(그 키마다 외형 줄 필요, 숨긴 줄도 검사) | `BossPatternDescriptionBindings` |
| 숨긴 줄은 정보창에 붙이지 않음(경고 없음). 숨긴 패턴은 특성 칸을 대신하지 않음 | `CombatBossPatternTexts` |
| 에셋 다섯 끝에 `hideInUnitInfo` 값: 발구르기만 1 | `StageBossPatternVisual/Item/` |

- **화면:** 바뀌지 않는다. 발구르기는 계속 정보창에 안 보인다.
- **기획자 쪽:** 패턴을 켜고 끄는 일은 에셋 칸 하나로 한다. 줄을 표에서 빼면 부트 검사(토큰 표의 키마다 외형 줄)에서 멈추므로, 숨길 때는 줄을 빼지 않고 칸을 켠다.
- **문서:** 설계 BI2 칸 표·BI3·3판 줄·Q-BI11·§9, 폴더 안내 §2 규칙 줄, 호진님 구조 공유 §23(칸 목록·아이콘 상태)을 고쳤다.
