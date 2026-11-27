# 전투 보스 패턴 정보창 표시 설계 (1장 음파 보스·2장 꼬리 보스)

- 날짜: 2026-11-23(2판 2026-11-24)
- 요청: 사용자 "2장 보스의 휩쓸기·분쇄는 특성이 아니라 개별 판정이라 보스를 골라도 유닛 정보에 아무것도 안 뜸, Core가 열어 둔 창구 확인" → 창구 확인 → "설계 시작" → "Q-BI5는 빼고 해" → Core `9d7a884d9` 점검 → **"보스는 해당 방식으로 통일. 기본 공격 방식은 추후 진행."**
- 상태: **결정 완료, BI-a~BI-c 구현됨(계획 §4.3·§4.4, 컴파일 미확인).** Task 계획: [boss-pattern-unit-info-plan](../plans/2026-11-23-combat-boss-pattern-unit-info-plan.md).
  - 1판(11-23): 2장 꼬리 보스만. Q-BI1~Q-BI4·Q-BI6 권장 A, Q-BI5(임시 아이콘)는 뺌 — 아이콘 칸은 비워 두고 사용자가 넣는다.
  - 3판(11-24, 구현 뒤 Unity 확인에서): 1장 발구르기 칸은 정보창에서 뺀다(Q-BI11, 사용자 "발구르기를 빼자"). 토큰 줄·외형 줄은 남기고 외형 줄의 숨김 칸 `hideInUnitInfo`로 숨긴다(처음엔 코드 목록이었다가 사용자 "Hidden을 SO로").
  - 2판(11-24): 1장 음파 보스도 같은 정보창 줄로 넣는다(Q-BI7 B). 1장 값은 Core가 연 창구인 선택 유닛 범위 미리보기 답으로 받는다(Q-BI10). 그 답을 받을 수 없는 동안(적 턴·결과 재생)은 1장 줄을 비운다(Q-BI9, Core 안내대로). 기본 공격 방식 아이콘은 나중에 한다(Q-BI8).
- 관련: Core [패턴 UI 사실 설계](2026-11-22-chapter2-tail-boss-pattern-ui-facts-design.md)(천명님 `20bbea5bb`), [꼬리 보스 표시 계약](../handoffs/2026-11-18-chapter2-tail-boss-presentation-contract.md) "Pattern facts for UI", Core → View 인계 [boss-pattern-and-unit-attack-inspection](../handoffs/2026-11-23-boss-pattern-and-unit-attack-inspection-core-view-handoff.md)(천명님 `9d7a884d9`), 우리 [꼬리 보스 View 계획](../plans/2026-11-20-combat-tail-boss-view-plan.md)(TP-15·Te.1·Td.4), [1장 보스 패턴 View 설계](2026-11-19-combat-stage1-boss-pattern-view-design.md)

## 1. 지금 사실 (코드 대조, 2026-11-24 HEAD `5ad49c7be`)

### 1.1 정보창

| 사실 | 자리 |
|---|---|
| 정보창 능력 칸은 특성 상태에서만 만든다. 플레이어 스킬 줄은 호진님 `aa5892e9b`(11-23 04:18)가 빼서 지금은 예외가 없다. | `Combat/Selection/CombatInspectionInfo.cs:122` |
| 2장 보스는 특성이 없다. 빈 목록이면 유닛·병과·성장 구역이 모두 숨는다. 그래서 "아무것도 안 뜸". | `Unit_Chapter2TailBoss.asset:37`(`traits: []`), `CombatUnitInfoView.cs:646`(`root.SetActive(count > 0)`) |
| 정보창은 표시 갱신(설치·결과 끝)마다 `CombatInspectionPresenter.Synchronize(values)`로 같은 게시의 값을 받는다. 매퍼는 `Map(facts, owned, settings, ownedStats)`이다. | `CombatInspectionPresenter.cs:40-48`·`:68-75` |
| 정보창 줄 형식 `UnitCardTraitContent`(GlobalSystem UISystem — 현강님·호진님·용근 줄)에는 internal 생성자 `(TraitKey, TraitOrigin, icon, name, description, level)`가 있다. 정보창은 `Origin`이 `Growth`가 아니고 머리 칸(병과·메인 고유)이 아니면 그 줄을 유닛 구역에 놓는다. `Key`는 보유 등급을 찾는 데만 쓴다(적은 보유 등급이 없음). | `UnitCardTraitContent.cs:20·46-56`, `CombatUnitInfoView.cs:225-232·634-635` |
| 정보창을 다시 그리는 입구는 `CombatUnitInfo.ShowSelection()`이다. 묶어 둔 읽기 함수(`BindInspection`)로 표시 값을 새로 받는다. | `Display/Hud/CombatUnitInfo.cs:63·133`(현강님 파일) |
| 설명 틀 `DescriptionTemplate<T>`는 숫자 토큰만 받는다(`decimal`). 임계값 목록 같은 글자는 토큰으로 넣을 수 없다. | `RuntimeSystem/Common/Descriptions/DescriptionToken.cs` |
| 아이콘이 비면 칸 버튼은 남고 아이콘만 꺼진다. 화면에는 보이지 않는 칸이 된다. | `UnitAbilitySlot.cs:57-60` |
| `Assets/Tests`에 매퍼·표시 값·표 묶음·호버를 만드는 시험은 0이다. | grep |

### 1.2 2장 꼬리 보스 창구

| 사실 | 자리 |
|---|---|
| Core 창구는 하나다. 게시된 전투 상태의 읽기 함수 `CombatStateData.ReadTailBossPresentation(캐릭터 조회)`이다. 범위 미리보기 답에는 2장 패턴이 없다(Core가 꼬리 보스 전투면 1장 값을 비움). | `BufferSystems/Combat/CombatStateData.cs:34`, `Application/Combat/Stage1BossPatternFacts.cs:16` |
| `Patterns`는 지형 분쇄(10) → 꼬리 휩쓸기(20) 순서이고, `Finished`까지 모든 국면에서 같다. 일반 전투면 표시 사실 자체가 null이다. | `Application/Combat/TailBossPresentation.cs`, `BossPatternFacts.cs` |
| 값: 지형 분쇄 = `CenterDamage`·`SurroundingFireDamage`·`FriendlyFire`. 꼬리 휩쓸기 = `Damage`·`Radius`·`PushDistance`·`FriendlyFire`·`Thresholds`(줄마다 `Percent`·`Health`·`Consumed`, 높은 비율부터). 휩쓸기 예약은 같은 표시 사실의 `PendingSweep`이다. | 같은 파일 |
| 피해는 방어·보호막 전 기본 값이다. `Health`는 Core 판정과 같은 규칙으로 만든 값이라 View가 다시 계산하지 않는다. | 표시 계약 "Pattern facts for UI" |
| 표시 사실 읽기 `CombatDisplayValues.TailBoss`(꼬리 보스 계획 Tb.2)와 꼬리 칸 → 보스 고르기(Td.4)는 꼬리 보스 연결 묶음으로 커밋됐다. | `4b8715c49`, `CombatDisplayValueReader.cs:72` |

### 1.3 1장 음파 보스 창구 (Core `9d7a884d9`, 병합 `289b7f40a`)

| 사실 | 자리 |
|---|---|
| 1장 패턴은 유닛 범위 미리보기 답 `UnitAttackRangeResult.Stage1Boss`(`Stage1BossPresentation`: `BossId`·`Phase`·`Patterns`)로만 온다. 순서는 음파(30) → 발구르기(40) → 포효(50)이다. | `Contracts/Results/UnitAttackRangeResult.cs:23`, `Contracts/Combat/Stage1BossPresentation.cs` |
| Core가 값을 채우는 조건: 지정 보스 격파 목표의 대상이고, 필드에 산 적이고, 음파 특성 설정이 있고, 꼬리 보스 전투가 아니다. 공격을 못 하는 때(`BasicAttackDisabled`)에도 채운다. 옛 1×1 카운터 포효 보스는 음파 설정이 없어 null이다. | `Stage1BossPatternFacts.cs:12-29` |
| 값: 음파 = `Damage`·`PushDistance`·`NormalColumnLimit`(2)·`LowHealthColumnLimit`(3)·`LowHealthPercent`(50). 발구르기 = `Thresholds`(70%·30%, 줄마다 `Percent`·`Health`·`Consumed`)·`MaxDebrisCount`(2)·`DebrisHitPoints`(1). 포효 = `CurrentBaseDamage`·`CurrentRange`·`PushDistance`(아래쪽). 셋 다 `FriendlyFire`가 없다. | 같은 파일 `:32-90` |
| 국면 `Stage1RoarPhase`: `Wave` → `StompPending` → `AwaitingWarning` → `Warned` → `Wave`. | `Contracts/Combat/Stage1PatternState.cs:5` |
| 받는 절차(Core 안내): 선택한 유닛으로 `UnitAttackRange`를 요청하고, 전투 번호·요청 번호·유닛을 기억한다. 답의 `SourceRevision`이 지금 조회 판 `QueryRevision`과 같을 때만 받는다. 맞지 않으면 지난 내용을 지우고, 슬롯이 비면 다시 요청한다. 호버가 다른 유닛으로 가도 고른 유닛은 그대로다. 고른 유닛이 바뀌면 지난 내용을 바로 지운다. | 인계 문서 "Reading a selected unit" |
| 음파 패턴 줄을 보이면 같은 내용의 음파 특성 줄(`TraitKey.SoundWave = 550`, 외형 `TraitVisual_SoundWave`)은 숨긴다. | 인계 문서 "Rendering the Stage 1 pattern entries" |
| 1장 음파 순환은 운영 데이터에 없다(시험 내용뿐). 운영 1장 보스는 카운터 포효 보스이고 특성 줄이 보인다. 확인하려면 사용자 로컬 시험 설정이 필요하다(1장 보스 계획 SW-0과 같은 꼴). | 인계 문서 "Operational content" |

### 1.4 미리보기 슬롯과 유닛 호버

| 사실 | 자리 |
|---|---|
| `UnitAttackRange` 미리보기는 플레이어 입력 국면(배치·전투)에서만, 결과 재생 중이 아닐 때만 낼 수 있다(`CanInspectUnit`). 적 턴·결과 재생 동안에는 새 답이 없다. | `Input/CombatInputPolicy.cs:112-129` |
| 미리보기 슬롯은 하나다. 배경 요청(선택 행동 가용성·이동 모드 범위·호버)은 규칙 `CombatPreviewSlotRule` 하나를 따른다(R-a 남의 답 안 난 요청은 기다림, R-b 이미 답 받았거나 기다리는 중이면 다시 안 냄). | `Input/Interaction/CombatPreviewSlotRule.cs` |
| 배경 소유자는 입력 기능 묶음 `CombatInteraction`의 목록 뒤쪽에 있고, 전경 미리보기(공격 모드·Drag 등)가 없을 때만 `canShow`가 참이다. 응답은 목록 차례로 묻고 처음 "내 것"이라 답한 소유자가 받는다. | `CombatInteraction.cs:94-98·171-173·445-453` |
| 유닛 호버 `CombatUnitRangeHover`는 받은 범위 답을 (전투 번호, 조회 판, 유닛)마다 기억한다(성능 계획 P4). 기억하는 것은 칸 배열뿐이고 `Stage1Boss`는 버린다. 받을지는 "요청한 판 = 지금 판"으로 판단한다(`SourceRevision`이 생기기 전 방식). | `CombatUnitRangeHover.cs:170-197·399-428` |
| 입력은 정보창 선택을 연결(`CombatViewConnection.Selection`)에서 읽는다. 입력 사실에는 고른 아군 행위자만 있다(`SelectedActorId`). | `Input/CombatInputFactsReader.cs:52` |
| 표시가 입력에 주는 계약은 묶음 `CombatInputFeedback`이 속성 하나씩 내놓는다. 새 계약은 속성 하나와 그 주인으로 더한다. | `Display/CombatInputFeedback.cs` |

## 2. 목표와 범위

**목표**

- 2장 꼬리 보스와 1장 음파 보스를 고르면 정보창 유닛 구역에 패턴 칸이 보인다(2장 둘, 1장 셋). 두 보스가 같은 표·같은 줄 꼴을 쓴다.
- 칸에 호버하면 기존 특성 칸과 같은 공용 Hover 패널에 이름과 설명이 뜬다.
  - 설명에는 기본 피해·반경·사거리·밀림 거리, 체력 경계와 지난 경계, 지금 단계(휩쓸기 예약·1장 국면)가 들어간다.
- 값은 Core 사실에서만 읽는다. View는 판정 규칙을 다시 계산하지 않는다.

**범위 밖**

- 기본 공격 방식 아이콘(`UnitAttackMethodFacts`, 정보창·덱 카드) — 추후(Q-BI8). 다만 이 설계의 선택 유닛 범위 답 받기(BI8~BI10)는 그 기능이 다시 쓴다.
- 머리 위 HUD 패턴 상태 아이콘(Core 제안 4번, Q-BI6).
- 1장 음파 보스 운영 데이터 등록(보스 정의·스테이지 연결).
- Core·Buffer 변경, 정보창 프리팹 변경.

## 3. 설계

### BI1 — 2장 표시 사실 읽기 (이미 있음)

- `CombatDisplayValues.TailBoss`를 쓴다(꼬리 보스 연결 묶음 `4b8715c49`가 넣음).
- 새로 쓰지 않는다.

### BI2 — 새 View DB 표 `BossPatternVisual`

Core 열쇠 `BossPatternKey`를 그대로 열쇠로 쓴다. Core 설계는 이 열쇠를 "View 표가 아이콘·문구를 찾는 값"으로 냈다.

| 칸 | 뜻 |
|---|---|
| `patternKey` | `BossPatternKey`(None 금지) |
| `displayName` | 호버 제목. 비면 안 됨 |
| `icon` | 정보창 칸 아이콘 |
| `description` | 설명 틀. 쓸 수 있는 토큰은 BI3 |
| `friendlyFireDescription` | 그 패턴의 `FriendlyFire`가 참일 때만 덧붙이는 줄(비워도 됨). 특성 외형의 `AdditionalEffectDescription`과 같은 꼴. 1장 패턴은 `FriendlyFire`가 없어 쓰지 않음 |
| `hideInUnitInfo` | 켜면 정보창에 이 패턴 칸을 붙이지 않음(Q-BI11, 지금 발구르기). 줄·틀 검사는 그대로 |

- 파일: `DataBaseSystem/Data/View/Table/BossPattern/BossPatternVisualDataTableSO.cs`, `Item/BossPatternVisualData.cs`·`Item/BossPatternVisualDataSO.cs`, 조회 `Queries/ViewDataBase/ViewTable/BossPatternVisualTable.cs`(같은 키 두 줄 거절, `Get`·`TryGet`). 상태 외형 표 `UnitStatusVisual`과 같은 꼴이다.
- 연결 줄: `ViewTableKey.BossPatternVisual`, `ViewDataBase` 세 줄, `ViewDataBaseFactory` 한 줄(민형님 연결 줄), `CombatDisplayTables.BossPatterns`.
- 에셋: `DataBaseSO/ViewGroup/StageBossPatternVisual/BossPatternVisualDataTable.asset`과 줄 다섯 `Item/BossPatternVisual_TerrainShatter`·`_TailSweep`·`_SoundWave`·`_Stage1Stomp`·`_Stage1Roar`(+ `.meta`), `ViewGroup.asset` 한 줄. **코드와 한 커밋**(없으면 DB 생성 실패).

### BI3 — 설명 토큰 표

새 `ViewSystem/Descriptions/BossPatterns/BossPatternDescriptionBindings.cs`. 특성 토큰 표(`TraitDescriptionBindings`)와 같은 층·같은 꼴이다. 토큰은 `DescriptionToken<IBossPatternFacts>.From<TDerived>`로 만들어, 형식이 다르면 예외를 낸다.

| 패턴(키) | 토큰 | 값 |
|---|---|---|
| 지형 분쇄(10) | `{중심피해}` | `CenterDamage` |
| | `{불길피해}` | `SurroundingFireDamage` |
| 꼬리 휩쓸기(20) | `{피해}` | `Damage` |
| | `{반경}` | `Radius` |
| | `{밀림거리}` | `PushDistance` |
| 음파(30) | `{피해}` | `Damage` |
| | `{밀림거리}` | `PushDistance` |
| | `{열수}` | `NormalColumnLimit` |
| | `{저체력열수}` | `LowHealthColumnLimit` |
| | `{저체력비율}` | `LowHealthPercent` |
| 발구르기(40) | `{잔해수}` | `MaxDebrisCount` |
| | `{잔해내구}` | `DebrisHitPoints` |
| 포효(50) | `{피해}` | `CurrentBaseDamage` |
| | `{사거리}` | `CurrentRange` |
| | `{밀림거리}` | `PushDistance` |

키마다 함께 두는 값 둘:

- **아군 피해 읽기:** 그 패턴 형식의 `FriendlyFire`를 읽는 함수(2장 둘만, 1장은 없음).
- **대신하는 특성:** 그 패턴 줄을 보일 때 숨길 특성 키(음파 → `TraitKey.SoundWave`, 나머지는 없음). 규칙의 원본은 Core 인계 문서이고, 코드에서는 이 표 한 곳이다(P3).

**숨긴 패턴(Q-BI11):** 정보창에 안 보일 패턴은 외형 표 줄의 숨김 칸(`hideInUnitInfo`)을 켠다. 지금은 발구르기(40) 하나다.

- 숨긴 패턴은 정보창에 붙이지 않고, 특성 칸을 대신하지도 않는다. Core가 보내도 경고하지 않는다.
- 줄과 설명 틀은 그대로 검사한다(토큰 표의 키마다 외형 줄 필요). 칸을 끄면 바로 다시 보인다.
- 처음(11-24)에는 토큰 표 코드 안의 목록으로 숨겼다. 사용자 "Hidden을 SO로"에 따라 데이터 칸으로 옮겼다.

"다음 경계 체력"은 토큰으로 두지 않는다. 경계를 모두 지나면 값이 없어 틀이 실패하기 때문이다. BI4 상태 줄이 맡는다.

### BI4 — 상태 줄 (코드가 만듦)

설명 틀 뒤에 붙이는 줄이다. 틀이 숫자 토큰만 받아 목록·단계를 넣을 수 없어서다. 문구와 형식은 이 함수 한 곳에만 둔다(Q-BI3).

| 키 | 줄 |
|---|---|
| 꼬리 휩쓸기(20) | 체력 경계 줄 + `PendingSweep`이면 `꼬리 휩쓸기 예약됨` |
| 발구르기(40) | 체력 경계 줄 |
| 1장 셋 중 지금 국면의 패턴 | 단계 줄(아래 표) |

- **체력 경계 줄:** `체력 경계: 80%(800) · 50%(500) · 30%(300) · 10%(100)`.
  - 차례는 `Thresholds` 그대로(높은 비율부터)이고, 괄호 안은 `Health` 그대로다.
  - 지난 경계(`Consumed`)는 흐린 취소선(TMP `<color=#8C8C8C><s>…</s></color>`)으로 쓴다.
  - 2장 휩쓸기와 1장 발구르기가 같은 함수를 쓴다(경계 값 형식이 달라 비율·체력·지남 셋만 넘김).
- **1장 단계 줄**(초안, 기획 확인 대상):

  | `Phase` | 줄이 붙는 패턴 | 문구 |
  |---|---|---|
  | `Wave` | 음파 | `지금 단계: 음파` |
  | `StompPending` | 발구르기 | `음파 뒤 발구르기 예정` |
  | `AwaitingWarning` | 포효 | `다음 플레이어 턴에 포효 경고` |
  | `Warned` | 포효 | `포효 경고됨 · 이번 적 턴 끝에 발동` |

발구르기 칸을 뺀 뒤(Q-BI11)에는 발구르기 체력 경계 줄과 `StompPending` 단계 줄이 붙을 칸이 없어 보이지 않는다. 그래서 1장 보스의 체력 경계(70%·30%)는 정보창에 나오지 않는다.

설명 = 틀 결과 + (아군 피해면 `friendlyFireDescription`) + 상태 줄.

### BI5 — 정보창 줄 만들기

새 `Combat/Selection/CombatBossPatternTexts.cs` 하나.

- **만드는 때:** `CombatDisplayTables`를 만들 때 한 번 만든다(부트의 View 초기화 `CombatViewSystem.InitData`, DB 실시간 반영의 다시 만들기, 특성 연출 확인 도구 — 계획 TP-3). 그때 BI6 검사를 하고, 키마다 설명 틀을 미리 해석해 둔다. 갱신마다 틀을 다시 해석하지 않는다.
- **`Append(abilities, id, tailBoss, stage1Boss)`:** 고른 유닛이 보스인지 판단하는 곳은 여기 하나다.
  - `tailBoss?.BossId == id`면 2장 목록, 아니고 `stage1Boss?.BossId == id`면 1장 목록, 둘 다 아니면 받은 배열을 그대로 돌려준다.
  - 목록 차례대로 줄을 뒤에 붙인다. 토큰 표에 없는 키는 붙이지 않고 키마다 한 번 경고한다(P4).
  - 붙인 패턴이 대신하는 특성이 있으면 그 특성 줄을 뺀다(BI3).
- **줄 하나:** `new UnitCardTraitContent(TraitKey.None, TraitOrigin.Unit, look.Icon, look.DisplayName, 설명, level: null)`.
  - 기존 internal 생성자를 쓰므로 GlobalSystem 파일은 바꾸지 않는다(Q-BI1).
  - `Origin.Unit`이라 정보창이 유닛 구역에 놓고, 칸 수는 구역이 스스로 늘린다.
- **매퍼:** `CombatInspectionInfoMapper`가 생성 인자로 `CombatBossPatternTexts`를 받는다. `Map(…, TailBossPresentation tailBoss, Stage1BossPresentation stage1Boss)` 안 `traits` 줄 뒤에 한 줄을 넣는다.
- **Presenter:** `CombatInspectionPresenter`가 두 값을 들고 `ReadSelection`에서 넘긴다.
  - 2장: `Synchronize`가 `values.TailBoss`를 받아 둔다(결과 끝마다).
  - 1장: BI10의 범위 답을 받아 둔다(그 답의 `Stage1Boss`).
  - `Clear`·`Release`가 둘 다 비운다.
- **정보창 View·프리팹:** 무변경. 호버는 기존 특성 칸 호버 그대로다(제목 = 이름, 본문 = 설명).
- **값이 바뀌는 때:**
  - 2장: 결과 끝 갱신. 경계를 지나 `Consumed`·`PendingSweep`이 바뀌면 그 결과를 다 재생한 뒤 설명이 바뀐다.
  - 1장: 새 범위 답이 올 때(BI11).

### BI6 — 검사 시점

`CombatBossPatternTexts`를 만들면서 늘 검사한다(Q-BI4 A). 만드는 때는 BI5와 같다.

- 토큰 표에 줄이 있는 키(이번에는 다섯 모두)마다 외형 표 줄이 있어야 한다. 없으면 키 이름을 담은 예외로 멈춘다(계획 TP-13).
- 설명 틀의 토큰이 그 키의 토큰 표에 있어야 한다. 해석 실패면 같은 자리에서 멈춘다.
- Core가 나중에 키를 더하고 토큰 표에 줄이 없으면, 부트는 멈추지 않고 정보창에 붙일 때 경고만 한다(P4).

### BI7 — 아이콘·문구

- **아이콘:** 이번 작업에서 뺀다(Q-BI5, 사용자). 에셋의 아이콘 칸은 비워 두고 사용자가 넣는다. 비어 있는 동안에는 칸 버튼만 있고 아이콘 그림이 꺼져 화면에 잘 보이지 않는다(§1.1). 호버 영역은 남는다.

문구 초안(기획 확인 대상):

- **지형 분쇄:** "경고한 칸을 내려칩니다. 중심 칸에 기본 피해 {중심피해}, 주변 불길 칸에 기본 피해 {불길피해}를 줍니다. 중심 칸은 낭떠러지가 됩니다."
- **꼬리 휩쓸기:** "체력이 경계를 지나면 꼬리 휩쓸기를 예약합니다. 반경 {반경}칸 안의 대상에게 기본 피해 {피해}를 주고 {밀림거리}칸 밀어냅니다."
- **음파:** "플레이어 턴 시작에 열을 경고하고, 적 턴 끝에 경고한 열의 대상에게 기본 피해 {피해}를 주고 {밀림거리}칸 밀어냅니다. 경고하는 열은 {열수}개이고, 체력 {저체력비율}% 이하에서는 {저체력열수}개입니다."
- **발구르기:** "체력이 경계를 위에서 지나면 음파 뒤에 발을 구릅니다. 잔해를 최대 {잔해수}개 떨어뜨립니다(잔해 내구 {잔해내구})."
- **포효:** "발구르기 다음 플레이어 턴에 부채꼴을 경고하고, 그 적 턴 끝에 경고한 칸의 대상에게 기본 피해 {피해}를 주고 아래로 {밀림거리}칸 밀어냅니다. 사거리 {사거리}칸."
- **아군 피해 줄(2장 둘):** "보스의 아군도 피해를 입습니다."

### BI8 — 선택 유닛 범위 답 받기 (1장 길)

새 `Input/Interaction/CombatSelectedUnitRangeRequest.cs`. 입력 기능 묶음의 배경 소유자 하나이고, 호버처럼 미리보기 슬롯을 나눠 쓴다.

- **고른 유닛:** BI10 계약의 `InspectedCharacterId`(정보창이 고른 캐릭터, 적 포함). 구조물이나 빈 선택이면 비어 있다.
- **매 Tick(감시 단계):**
  1. 넘긴 답이 지금과 맞지 않으면(유닛·전투 번호·조회 판 중 하나가 다름) 표시에 비우기를 알린다(BI11).
  2. 고른 유닛이 없으면 자기 요청을 거두고 끝낸다.
  3. 공유 답 기억(BI9)에 (지금 전투, 지금 판, 그 유닛) 답이 있으면 그 답을 표시에 넘긴다. 요청하지 않는다.
  4. 없으면 배경 요청 규칙(`CombatPreviewSlotRule`)과 `CanInspectUnit`이 허락하고 `canShow`(전경 미리보기 없음)일 때 `UnitAttackRange(그 유닛)`를 요청한다. 전투 번호·요청 번호·유닛을 기억한다.
- **응답 단계:** 자기 요청 번호의 답이면 받는다. 유닛·전투 번호가 같고 `SourceRevision == 지금 QueryRevision`일 때만 공유 답 기억에 넣는다(Core 안내 그대로). 표시에 넘기는 것은 다음 감시 단계(3번)가 한다.
- **고른 유닛은 아군도 포함한다**(P5). 아군의 답에는 `Stage1Boss`가 없어 지금은 화면이 같다. 나중에 기본 공격 방식(Q-BI8)이 같은 답을 쓴다.
- **목록 자리:** 묶음 목록 맨 뒤(호버 다음). 같은 Tick에 이동 모드 범위·호버가 먼저 요청하면 이 요청은 슬롯이 빌 때까지 기다린다.
- **수명 단계:** 전경 진입·결과 재생 전·표현 정리 = 자기 요청만 거둔다(고른 유닛·넘긴 답은 그대로). 입력 정리·정지 = 자기 요청을 거두고 넘긴 답도 비운다.

### BI9 — 범위 답 기억을 호버와 나눔

호버의 `RememberedAnswers`를 새 `Input/Interaction/CombatUnitRangeAnswers.cs`로 꺼낸다. 호버와 BI8이 같은 객체 하나를 쓴다(연결 입력 묶음이 만듦).

- 기억하는 것: (전투 번호, 조회 판)마다 유닛 → 범위 답 전체(`UnitAttackRangeResult`)와 호버가 쓰는 칸 배열 둘. 판이 바뀌면 지난 판의 답을 모두 버린다(지금 규칙 그대로).
- 넣는 조건: `SourceRevision > 0`이고 지금 판과 같을 때. 호버의 지금 조건("요청한 판 = 지금 판")을 이것으로 바꾼다. 미리보기 서비스는 계산 중 판이 바뀌면 답을 버리므로 보통은 같은 결과다(P6).
- 그래서 사용자가 보스에 호버한 뒤 누르면 BI8은 다시 묻지 않고 호버가 받은 답을 쓴다. 호버 없이 누르거나(덱 카드·Tab 선택) 판이 바뀐 뒤면 BI8이 묻는다.
- 호버가 포인터를 잊을 때 기억을 비우는 지금 동작은 그대로 둔다. 그때 BI8은 필요하면 다시 묻는다.

### BI10 — 표시 계약 `ICombatInspectionRangeFeedback`

새 `Input/Contracts/ICombatInspectionRangeFeedback.cs`. 주인은 선택 표시 `CombatSelectionDisplay`이고, 입력 피드백 묶음 `CombatInputFeedback`이 속성 `InspectionRange`로 내놓는다.

| 멤버 | 뜻 |
|---|---|
| `EntityId InspectedCharacterId` | 정보창이 고른 캐릭터(적 포함). 없거나 구조물이거나 표시가 해제됐으면 Empty |
| `ShowRangeAnswer(UnitAttackRangeResult)` | 고른 유닛의 범위 답을 넘긴다. Presenter가 받아 두고 정보창을 다시 그린다 |
| `ClearRangeAnswer()` | 넘긴 답을 지운다. 받아 둔 것이 있었을 때만 정보창을 다시 그린다 |

- Presenter는 답의 유닛이 지금 고른 유닛과 같을 때만 `Stage1Boss`를 매퍼에 넘긴다. 클릭으로 고른 유닛이 바뀐 직후, 입력 Tick이 비우기 전에 정보창이 먼저 그려져도 지난 유닛의 줄이 섞이지 않는다.
- 정보창 다시 그리기는 `CombatUnitInfo.ShowSelection()` 하나다. 선택 강조·HUD 선택은 다시 맞추지 않는다(선택이 바뀐 것이 아님).
- 해제 뒤에는 넘긴 답을 무시한다(D9).

### BI11 — 1장 줄을 비우는 때 (Q-BI9: Core 안내대로)

- 고른 유닛이 바뀌거나, 전투가 바뀌거나, 조회 판이 바뀌면 바로 비운다(BI8 1번).
- 적 턴과 결과 재생 동안에는 새 답을 받을 수 없어(§1.4) 1장 줄이 비어 있다. 플레이어 입력 국면이 되고 슬롯이 비면 BI8이 다시 묻고, 답이 오면 줄이 다시 나온다.
- 비어 있는 동안 음파 특성 줄(550)은 숨기지 않는다(P7). 그래서 그동안 1장 보스 정보창에는 음파 특성 칸 하나가 보이고, 답이 오면 패턴 칸 셋으로 바뀐다.
- 2장 줄은 Buffer에서 결과 끝마다 읽으므로 적 턴에도 보인다. 두 보스의 차이는 Core 창구의 차이다.

## 4. 꼬리 보스 계획과의 관계

| 꼬리 보스 계획 | 이 설계 뒤 |
|---|---|
| Tb.2 `CombatDisplayValues.TailBoss` 읽기 | 꼬리 보스 연결 묶음이 넣음(`4b8715c49`). 이 설계는 그것을 씀 |
| TP-15 격파 목표 칸 설명에 패턴 줄 둘 | 정보창이 패턴 설명의 원본이 됨(Q-BI6 A) |
| Te.1 값이 internal이라 Core 요청 가능성 | 필요 없음(`Patterns`가 값을 줌) |
| Td.4 꼬리 칸 → 보스 고르기 | 커밋됨. 꼬리 칸을 눌러도 보스가 골라져 이 설계의 줄이 보임 |

- 같은 파일(`CombatUnitRangeHover`·`CombatSelectionDisplay`·`CombatSceneDisplayFactory`·`CombatInputFeedback`)에 Td.4 줄이 있다. 바꾸는 줄은 그 줄과 다르다.
- 지금 작업 트리에는 꼬리 보스 회수(TR) 변경이 커밋 전이다. 이 설계가 고칠 파일과는 겹치지 않는다(계획 §0).

## 5. 바뀌는 곳과 다른 작업자 줄

| 파일 | 바꿀 것 | 줄 주인 |
|---|---|---|
| 새 DB 파일 넷 + 에셋 여섯 | BI2 | 새 파일 |
| `ViewTableKey`·`ViewDataBase`·`ViewDataBaseFactory` | 표 연결 한 줄씩 | 민형님 연결 줄(공유 필요) |
| `CombatDisplayTables` | 표 읽기·`CombatBossPatternTexts` 생성 | 우리 줄 |
| 새 `Descriptions/BossPatterns/BossPatternDescriptionBindings.cs`·`Combat/Selection/CombatBossPatternTexts.cs` | BI3·BI4·BI5 | 새 파일 |
| `Selection/CombatInspectionInfo.cs`(매퍼) | 생성 인자·`Map` 인자 둘·한 줄 | 매퍼 서명 줄은 호진님·현강님 줄 → 변경 정리로 알림 |
| `Selection/CombatInspectionPresenter.cs` | 2장·1장 값 받기·넘기기·비우기, 정보창 다시 그리기 | 현강님·호진님 줄 → 변경 정리로 알림 |
| `Selection/CombatSelectionDisplay.cs` | BI10 계약 구현 | 우리 줄(DS3)·호진님 줄 섞임 — 바꾸는 줄은 새로 더함 |
| 새 `Input/Contracts/ICombatInspectionRangeFeedback.cs`·`Input/Interaction/CombatSelectedUnitRangeRequest.cs`·`Input/Interaction/CombatUnitRangeAnswers.cs` | BI8~BI10 | 새 파일 |
| `Input/Interaction/CombatUnitRangeHover.cs` | 답 기억을 공유 객체로, 받는 조건을 `SourceRevision`으로 | 우리 줄 |
| `Input/Interaction/CombatInteraction.cs` | 생성 인자 하나·목록 끝 한 칸 | 우리 줄 |
| `Display/CombatInputFeedback.cs` | 속성 하나·생성 인자 하나 | 우리 줄 |
| `Factory/Runtime/InGame/View/CombatSceneDisplayFactory.cs` | 매퍼 생성 인자 하나, 피드백 묶음 생성 인자 하나 | Factory 연결 줄(민형님 공유) |
| `Factory/Runtime/InGame/View/CombatSceneInputFactory.cs` | 공유 답 기억·새 소유자 만들기, 호버·묶음 생성 인자 | Factory 연결 줄(민형님 공유) |

- GlobalSystem 파일 무변경(Q-BI1 A).
- Core·Buffer 무변경. 시험 영향 없음(§1.1 grep).
- 새 파일은 `.meta`와 함께 넣는다(폴더 `BossPattern/`·`BossPatterns/` 포함).

## 6. Phase

| Phase | 할 일 | 화면 |
|---|---|---|
| BI-a 값 | BI2 표·SO·조회·연결 줄·에셋 여섯(아이콘 비움·문구 초안) | 변화 없음 |
| BI-b 2장 표시 | BI3 토큰 표(다섯 키), BI4·BI5 `CombatBossPatternTexts`, BI6 검사, 매퍼·Presenter(2장 값)·Factory 한 줄 | 2장 보스 정보창에 패턴 둘 |
| BI-c 1장 표시 | BI9 공유 답 기억(호버 바꿈), BI10 계약·선택 표시·Presenter(1장 값), BI8 소유자·묶음·Factory | 1장 음파 보스 정보창에 패턴 셋 |
| BI-d 마무리 | 폴더 배치 안내, 꼬리 보스 계획 표시, 공유(민형님·현강님·호진님·Core 전달 문서), 묶음 끝 검토 하나 | — |

Phase마다 멈추고 보고한다. 새 시험은 없고, 전투 View라 MSBuild도 돌리지 않는다(컴파일 미확인).

**Unity 확인 — BI-b 뒤(2장):**

1. 2장 보스 전투에서 보스를 고르면 정보창 유닛 구역에 칸 둘이 생긴다(아이콘은 사용자가 에셋에 넣은 뒤 보임).
2. 지형 분쇄에 호버하면 제목과 중심·불길 기본 피해가 맞게 뜬다.
3. 꼬리 휩쓸기에 호버하면 피해·반경·밀림 거리와 체력 경계 넷(HP 괄호)이 뜬다.
4. 보스 체력이 경계를 지난 뒤(결과 끝) 그 경계가 흐린 취소선이 되고 "꼬리 휩쓸기 예약됨"이 뜬다. 휩쓸기가 나간 뒤에는 예약 줄이 사라진다.
5. 일반 적·아군·구조물 정보창은 전과 같다.
6. 일반 전투(보스 없음)도 진입이 멈추지 않는다.

**Unity 확인 — BI-c 뒤(1장, 사용자 로컬 시험 설정 필요 — 지정 보스에 음파 특성):**

1. 호버 없이 덱·Tab으로 다른 유닛을 고른 뒤 보스 칸을 눌러도, 잠깐 뒤 정보창에 음파·포효 둘이 한 번씩 뜨고 음파 특성 칸은 사라진다. 발구르기는 뺐고(Q-BI11), 넉백 특성 칸은 그대로 맨 앞이다.
2. 배치 국면(첫 경고 전)에도 둘이 뜬다.
3. ~~발구르기 호버 → 경계 70%·30%와 HP~~ — 발구르기를 뺐으므로 확인하지 않는다(Q-BI11).
4. 단계 줄 차례: 음파 칸 "지금 단계: 음파" → 포효 칸 "다음 플레이어 턴에 포효 경고" → 포효 칸 "포효 경고됨". "음파 뒤 발구르기 예정"은 보이지 않는다.
5. 적 턴·결과 재생 동안에는 패턴 칸 둘이 비고 음파 특성 칸이 보인다. 플레이어 턴이 되면 다시 둘이 뜬다(Q-BI9).
6. 보스를 고른 채 다른 유닛에 호버해도 정보창은 보스 그대로다. 다른 유닛을 누르면 보스 줄이 바로 사라진다.
7. 옛 카운터 포효 보스(운영 1장 보스)는 포효 특성 칸 그대로다.
8. 공격 모드·이동 모드·Drag 중에도 공격 범위·이동 범위 표시가 전과 같고, 호버 범위도 전과 같다.
9. 전투를 나갔다 다시 들어오면 지난 전투의 줄이 남지 않는다.

## 7. 결정

1판(2026-11-23 사용자 "Q-BI5는 빼고 해"):

| 번호 | 질문 | 권장 | 결정 |
|---|---|---|---|
| Q-BI1 | 정보창 줄을 기존 internal 생성자(`TraitKey.None`·`Origin.Unit`)로 만들까(A), `UnitCardTraitContent`에 "보스 패턴" 종류를 더할까(B, GlobalSystem 파일 변경)? | A — 다른 영역 무변경, 정보창이 이미 유닛 구역에 놓음 | A |
| Q-BI2 | 패턴 외형을 새 표 `BossPatternVisual`로 둘까(A), 꼬리 보스 설정 표 `TailBossVisual`의 칸으로 둘까(B)? | A — Core 열쇠가 표 열쇠용, 꼬리 보스 연결과 따로 커밋 가능 | A |
| Q-BI3 | 체력 경계·예약 줄 문구를 코드 한 곳에 둘까(A), 표 칸 + 글자 토큰 지원(설명 틀 엔진 변경)으로 둘까(B)? | A — 목록 형식이라 틀로 못 넣음, 엔진은 특성·환경 설명도 씀 | A |
| Q-BI4 | 표 줄·토큰 검사를 늘 할까(A), 꼬리 보스가 있는 전투에서만 할까(B)? | A — 에셋이 코드와 한 커밋이라 늘 있음, 문제를 일찍 봄 | A |
| Q-BI5 | 임시 아이콘: 기존 특성 아이콘을 빌릴까(A), 비워 둘까(B)? | A | **이번 작업에서 뺌** — 아이콘 칸은 비워 두고 사용자가 넣음 |
| Q-BI6 | 꼬리 보스 계획 TP-15(격파 목표 칸 설명의 패턴 줄)를 없앨까(A, 정보창만), "휩쓸기 예약" 한 줄만 남길까(B)? 머리 위 HUD 상태 아이콘은 이번 범위 밖으로 둘까? | A, HUD 아이콘은 범위 밖 | A, HUD 아이콘은 범위 밖 |

2판(Core `9d7a884d9` 뒤, 2026-11-24 사용자 "보스는 해당 방식으로 통일. 기본 공격 방식은 추후 진행." + 질문 답 둘):

| 번호 | 질문 | 권장 | 결정 |
|---|---|---|---|
| Q-BI7 | 1장 음파 보스 패턴도 이번에 정보창에 넣을까? | 이번엔 2장만 | **B — 함께, 같은 표·같은 줄로 통일** |
| Q-BI8 | 기본 공격 방식 아이콘(`UnitAttackMethodFacts`)도 이번에 할까? | 이번 범위 밖 | **추후** |
| Q-BI9 | 적 턴·결과 재생 동안(새 답을 받을 수 없음) 1장 줄을 어떻게 할까? A = 같은 전투·같은 유닛의 마지막 답 유지, B = Core 안내대로 판이 바뀌면 비움 | A | **B — Core 안내대로 비움** |
| Q-BI11 | (구현 뒤 Unity 확인) 1장 정보창 칸이 넷(넉백·음파·발구르기·포효)이라 가로 스크롤에서 넷째가 잘린다. 포효 칸이 보일 때 넉백 특성 칸을 숨길까? | 넉백 칸 숨김(포효 밀림이 넉백 거리를 씀) | **발구르기 칸을 뺌**(사용자 "발구르기를 빼자"). 넉백 칸은 그대로. 숨기는 자리는 외형 줄의 숨김 칸(사용자 "Hidden을 SO로") |
| Q-BI10 | 1장 값을 어디서 읽을까? A = Core가 연 범위 미리보기 답, B = 2장처럼 Buffer 읽기 함수를 Core에 요청 | A | **A** (사용자 질문 "2장은 Buffer 말고 Core가 연 창구 없음?"에 "읽기 함수 하나뿐"으로 답한 뒤) |

설계에서 정한 것(P, 사용자 확인 대상):

| 번호 | 정한 것 | 이유 |
|---|---|---|
| P1 | 2장·1장 줄은 같은 함수 `Append` 하나가 만든다. 어느 보스인지는 표시 사실의 `BossId`로만 가린다 | 고른 유닛이 보스인지 판단하는 곳이 하나 |
| P2 | 체력 경계 줄은 2장 휩쓸기와 1장 발구르기가 같은 형식·같은 함수 | SSOT |
| P3 | "음파 줄이면 음파 특성 줄 숨김"은 토큰 표의 키 줄에 둔다(데이터 표 칸이 아님) | Core 규칙이라 기획 값이 아님 |
| P4 | 토큰 표에 없는 Core 키는 정보창에 붙이지 않고 키마다 한 번 경고한다(부트는 멈추지 않음) | Core가 키를 더해도 View가 멈추지 않게 |
| P5 | 범위 답은 고른 캐릭터 모두(아군 포함)로 묻는다. View가 "1장 보스일 것 같은 유닛"을 미리 거르지 않는다 | Core 조건을 베끼지 않음. 기본 공격 방식(Q-BI8)이 같은 흐름을 씀. 묶음 끝 검토 L10(판마다 조회 하나 더, HUD 가용성 답이 한 왕복 늦을 수 있음) 뒤에도 그대로 둠(2026-11-24 사용자) |
| P6 | 호버의 답 받는 조건을 "요청한 판 = 지금 판"에서 "`SourceRevision` = 지금 판"으로 바꾼다 | Core 안내. 보통은 같은 결과(Unity 확인 8) |
| P7 | 1장 답이 비어 있는 동안 음파 특성 줄은 숨기지 않는다 | 패턴 줄이 없을 때 그 보스의 음파 설명이 하나는 남음 |
| P8 | 1장 답을 받는 새 소유자는 정보창이 아니라 입력 묶음에 둔다(표시는 계약으로 받기만) | 미리보기 슬롯에 쓰는 것은 입력의 일이고, 슬롯 규칙(R-a·R-b)을 같이 지켜야 함 |

## 8. 원칙 점검

- **SSOT:** 값과 경계 HP는 Core 사실 하나, 문구는 DB 표 하나, 상태 줄 형식은 함수 하나다. 경계·국면 판정을 View가 베끼지 않는다. 범위 답 기억은 호버와 하나를 나눈다. 미리보기 슬롯 규칙은 지금 규칙 함수 하나다.
- **SOLID:** 정보창 View·프리팹은 바뀌지 않는다. 새 보스 패턴은 Core 키·사실 형식 + 토큰 표 줄 + 에셋 줄로 늘어난다. 범위 답 받기(입력)와 그리기(표시)는 계약 하나로 나뉜다.
- **FW 계약:** 표시는 Buffer를 읽기만 하고, 미리보기 슬롯에는 입력만 쓴다. 새 서비스는 DB 표 하나이고, Framework 변경은 없다.
- **기능 독립성:** BI-b(2장)는 BI-c(1장) 없이 켜지고 커밋할 수 있다. 꼬리 보스 필드 표시와도 따로다. 일반 전투는 두 표시 사실이 null이라 정보창이 같다. 호버는 기억 자리만 바뀌고 보이는 동작은 같다.

## 9. 구현 메모 (2026-11-24, BI-a~BI-d, 컴파일 미확인)

실행 기록의 원본은 [계획 §4.3·§4.4](../plans/2026-11-23-combat-boss-pattern-unit-info-plan.md)이다. 여기에는 설계와 달라진 것만 적는다.

- **다시 그리는 조건(BI10 좁힘):** Presenter는 고른 유닛의 1장 표시 사실이 실제로 바뀔 때(참조 비교)만 다시 그린다. 정보창이 열려 있을 때만이다. 아군 답이 와도 다시 그리지 않는다.
- **새 소유자(BI8 보탬):** 고른 유닛의 답이 공유 기억에 생기면(호버가 받음), 기다리던 자기 요청을 거둔다.
- **호버(BI9):** 받는 조건을 답의 `SourceRevision`으로 옮기면서, 요청한 판을 기억하던 `_requestRevision`을 걷었다. 같은 전투인지만 따로 본다.
- **발구르기 뺌(Q-BI11):** 외형 줄의 숨김 칸 `hideInUnitInfo`(발구르기 에셋만 켬)로 숨긴다. 토큰·외형 줄·에셋은 남겼다. 처음엔 토큰 표 코드 목록(`Hidden`)이었다가 사용자 "Hidden을 SO로"로 옮겼다(계획 §4.7).
- **상태 줄:** 경계가 없으면 "체력 경계:" 줄도 쓰지 않는다.
- **검토 반영(계획 §4.6):**
  - 받는 규칙은 공유 기억 `Receive` 한 곳이다(같은 전투·답의 판 = 지금 판).
  - 공유 기억은 아무도 비우지 않는다. 판이 바뀌면 스스로 버린다.
  - 호버도 묻기 전에 기억을 본다.
  - 새 소유자는 새 판 답이 있으면 비우지 않고 바로 바꿔 끼우고, 정지 때 표시를 부르지 않는다.
  - 줄 만들기 버퍼는 지역 변수다.
- **`\n` 바꾸기:** 규칙을 `CombatBossPatternTexts`에 한 줄 사본으로 뒀다. 같은 사본이 이미 셋 있다(특성 설명·회복 설명·훈련 등급).
- **공유(모두 미전달):**
  - 민형님: Factory 공유 §64.
  - 호진님: 구조 공유 §23.
  - 현강님: 구조 공유 §32.
  - 천명님: Core 전달 문서 §83(제목 갱신).
  - 꼬리 보스 계획 TP-15는 "대신함", Te.1의 Core 요청은 "필요 없음"으로 표시했다.
