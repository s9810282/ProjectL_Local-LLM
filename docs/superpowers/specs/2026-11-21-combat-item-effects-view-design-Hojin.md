# 전투 아이템 효과 View 대응 설계 (호진)

- 상태: 설계 초안(2026-11-21). IV1(외형 6줄)만 에셋으로 먼저 함(§8, Unity 미확인). 나머지는 결정 대기 Q-IV1·Q-IV3~Q-IV7.
- 같은 날 후속 사용자 지시: IV2의 효과 표시와 IV1의 설명 6종은 [아이템 설명·효과 표시 계획](../plans/2026-11-21-item-description-effect-display-plan-Hojin.md)으로 진행한다. DB 초기화 → 읽기 Buffer → Global 호버 경로로 R-IV1의 별도 Core 수정 요청을 대체한다. 아래 IV2 안과 Q-IV1은 이 후속 기록 이전의 검토 이력이며 나머지 효과 연출 범위는 계속 대기다.
- 계기: 사용자 "Core에서 아이템을 추가하고 열어놓은 걸로 아는데 확인" → "설계 시작".
- 받은 것: 천명님 Core 커밋 `58dab6855`(11-19, 아이템 10종 효과·SO 밸런싱·돈주머니 승리 정산)과 Core → View 인계 [combat-item-attack-completion](../handoffs/2026-11-19-combat-item-attack-completion.md). 인계 문서는 천명님 문서라 기준으로 삼지 않고, 아래 사실은 모두 지금 코드(HEAD `3a2a76950`)로 다시 확인했다.
- 이어 가는 설계: [가방 설계](2026-10-19-combat-pack-item-design.md)(외형 표·HUD 아이콘·사건 순간 장착 칸), [소리 창구 2차](2026-10-27-combat-environment-item-sound-design.md)(아이템 소리 프리셋), [이펙트 창구 확장](2026-10-28-combat-effect-cue-expansion-design.md)(사건 순간 큐).

## 1 지금 코드

### 1.1 Core가 주는 것

| 사실 | 자리 |
|---|---|
| InGame 표에 아이템 10종(키 1~10)이 모두 등록됐다. 수프 100G·30%, 행운의 편자 350G·100%, 행운의 동전 150G·1 HP, 돈주머니 250G·2배, 로프 속박 1턴, 물통 보호막 50%, 보물상자 결과 다섯 | `DataBaseSO/InGameGroup/ConsumableItem/` |
| 규칙 10종이 모두 등록됐다 | `ItemRuleRegistry` |
| 아이템 사건 하나(`CombatItemEvent`)가 발동 종류(`ActivationKind`: Healing·Bind·DamageMitigation·LethalProtection·Shield·DefenseIncrease·BarrierGranted·SelfDamage·DefenseOverride·GoldBonus), 소지자(`HolderId`), 실제 대상(`TargetId`), 단계(`Stage`), 이유(`Reason`), 적용량(`AppliedMagnitude`)을 싣는다 | `Contracts/Combat/CombatItemEvent.cs` |
| 로프의 대상은 맞은 적이다(`TargetId` ≠ 소지자). 수프·물통·상자·동전·편자는 대상 = 소지자다 | `AttackCompletedItemApplication`, 사건 생성자 검사 |
| 물통은 피해를 받으면 버려진다(`ItemDiscarded`, 이유 `DamageTaken`). 손패로 되돌리면 슬롯이 비고 한 개 돌려받는다(`ReturnedToHand`) | `ItemEquipmentCalculator.RefundReturn` |
| 돈주머니는 장착 중 교체·해제가 `MoneyBagLocked`로 거절된다. 승리 보너스는 승리 정산 단계(`VictorySettlement`)의 아이템 사건과 정산 값 `ItemBonusGold`로 온다 | `ItemEquipmentCalculator:42`, `CombatRewardSettlement`, `BattleRewardReceipt` |
| 보호 충전이 피해 한 번을 막으면 상태 사건(`CombatTraitStateEvent`) 바로 뒤에 보호 충전 사용 사건(87, `CombatBarrierChargeConsumedEvent`)이 온다. 둘은 같은 피해 근원을 갖는다 | `CombatDamageApplication.cs:149-157` |
| 상태 키 `DefenseOverride = 23`(디버프)·`BarrierCharge = 24`(버프)가 생겼다. 그러나 HUD가 읽는 공통 상태 읽기(`StatusEffectReadModel.Capture`)는 이 둘을 내지 않고, 스냅숏 형식도 없다 | `StatusEffectKey.cs`, `ChestStatuses.cs`, `StatusEffectReadModel.cs` |
| 아이템 수치 설명(SO 값에서 만든 문구)은 InGame `ConsumableItemData.Description`에 있고 상점 제안에만 실려 온다. 전투 Buffer에는 재고(키·수량)와 장착 키만 있고 설명이 없다 | `ShopCandidateSpec.ItemDescription`, `ItemInventorySnapshot` |

### 1.2 View가 지금 하는 것

| 일 | 지금 | 근거 |
|---|---|---|
| 장착·발동·버림·손패 복귀 순간에 HUD 장착 칸 바꾸기 | 됨. 물통 버림·돈주머니 복귀도 같은 길이다 | `CombatFactEventHandler.ShowEquippedItem` |
| 아이템 사건을 소지자 피격 묶음에 붙이기 | 됨 | `CombatConcurrentGroups.AttachItemEvents` |
| 돈주머니 잠금 안내 | 됨(천명님이 `58dab6855`에서 한 줄 더함) | `CombatActionNotice` |
| 아이템 이름·아이콘·분위기 문구 | **키 1~4만.** 5~10은 가방·HUD에서 그림 없이 키 숫자가 나온다 | 외형 표 에셋 넷, `PackUI.HoverEnter`, `FieldUnitPresenter.ItemStatus` |
| 발동 큐·소리 | 아이템 키당 큐 묶음 하나·소리 하나. 자리는 소지자 몸뿐이고 발동 종류를 모른다(상자 결과 다섯을 못 가름, 로프 대상 자리 없음). 지금 에셋 넷은 큐·소리가 비어 있다 | `CombatEventMoment.ForItem(itemKey, holder)`, `CombatCueSources.For` |
| 보호 충전 사용(87) | **형식 표에 줄이 없어** 경고 뒤 건너뛴다 | `CombatEventTypeTable` |
| 배리어 충전·방어 고정 HUD 아이콘 | 나오지 않는다(Core 상태 읽기가 내지 않음) | 1.1 |
| 상태 설명의 아이템 출처 | "아이템 10 · 출처 #n"처럼 키 숫자다 | `CombatStatusDescriptionFormatter.Origin` |
| 결과 화면 돈주머니 보너스 | 합계(`TotalGoldEarned`, 보너스 포함)만 나온다 | `CombatEndUI:143` |
| 가방 칸 | 8칸. 9종부터는 키 큰 쪽이 안 보이고 경고 한 줄 | `PackInventoryLayout`, `PackUI:147` |

### 1.3 지금 데이터에서 닿는 길

- 운영 상점의 아이템 후보는 `Shop_Item` 하나이고 키 1~4뿐이다. 그래서 상점 카드의 외형 없음 예외(`ShopPopupViewFactory.FindItemIcon`)는 지금 나지 않는다. 게다가 아이템 상점 스테이지(1203)가 루트 표에서 빠져 있어 맵에 나오지도 않았다. (11-21 뒤: 1203 다시 등록, 외형 5~10을 만든 뒤 후보 1~10 — §8.)
- 아이템을 얻는 길은 상점 구매·손패 복귀 환급·개발 시작 아이템(`DevStartingItemGrant`)뿐이다. **키 5~10은 지금 개발 진입에서만 손에 들어온다.** 화면 확인은 Play From Boot 시작 아이템으로 준다.
- 경제 설정은 `StageEconomy_1` 하나이고 클리어 보상이 켜져 있다. 그래서 인계 문서가 말한 "보상 없는 일반 승리에서 결과 화면 예외"는 지금 데이터에서 나지 않는다(이 설계 범위 밖, 보고만).

### 1.4 다른 작업자 영역에 닿는 곳

| 파일 | 영역 | 이 설계에서 |
|---|---|---|
| `CombatEndUI`·`PackUI`·결과 화면 프리팹 | 현강님 UI | IV6에서 글자 한 칸(권장안은 프리팹 무변경) |
| `CombatUnitStatusFactory`·Factory 생성 줄 | 민형님 Factory(연결 줄) | IV5·IV7에서 표시 변환 줄·생성 인자 |
| `StatusEffectReadModel`·스냅숏 형식 | Core(천명님) | IV5는 Core 요청이 먼저다 |
| `CombatActionNotice` | 현강님 + 천명님 줄 | 고치지 않음 |
| 외형 표·`CombatCueSources`·`CombatEventTypeTable`·사실 처리기 | 전투 View(가방·이펙트 창구 작업 줄) | IV1~IV4 |

각 파일의 실제 작성자는 착수 전 확인(IV-0)에서 blame으로 다시 세고, 고친 줄은 그 사람 공유 메모에 적는다.

## 2 목표와 범위

목표: 새 아이템 6종(키 5~10)이 전투에서 이름·아이콘 자리·효과별 연출로 보이고, 보호 충전 사용과 돈주머니 보너스가 화면에 드러나며, 상태 설명의 출처가 아이템 이름으로 나온다.

범위 밖:
- 상점 판매 등록(키 5~10을 상점 후보에 넣기) — 기획·Stage 담당이 정한다. 이 설계의 IV1이 끝나면 넣어도 카드가 멈추지 않는다.
- 아트(아이콘·발동 이펙트 프리팹)와 소리 슬롯. 칸만 열어 두고 값은 비운다.
- Core 계산 변경. 필요한 것은 요청으로 적는다(§4).
- 보상 없는 일반 승리의 결과 화면 예외(1.3).

## 3 설계

### IV1 외형 표 6줄

키 5~10의 외형 에셋 여섯을 `DataBaseSO/ViewGroup/ConsumableItemVisual/Item/`에 더하고 표에 등록한다(돈주머니·행운의 편자·물통·수프·행운의 동전·보물상자).

- 이름: InGame 표시 이름과 같은 글자(키 1~4와 같은 방식 — 이름이 두 곳에 있는 것은 가방 설계 P3에서 받아들인 기존 모양이다).
- 아이콘: 비워 둔다(Q-IV2). 비어 있으면 가방·HUD는 기본 그림, 상점 카드는 빈 그림이다.
- 분위기 문구: 초안을 넣거나 비운다(기획 문구가 오면 바꿈). 수치 문구는 넣지 않는다(IV2).
- 소리 프리셋 −1, 큐 비움.

이것만으로 가방·HUD 툴팁이 키 숫자 대신 이름을 보이고, 상점 카드 외형 예외 길이 닫힌다. 코드 변경은 없다.

### IV2 수치 설명의 원본

View 외형 표 설명은 분위기 문구이고, "피해의 30% 회복" 같은 수치 문구는 InGame SO 값에서 만들어진다. 같은 수치 문구를 View 표에 손으로 옮기면 밸런스를 고칠 때 두 곳이 어긋난다(인계 문서가 짚은 문제). View는 InGame을 읽지 않는다(P6).

| 안 | 내용 | 판단 |
|---|---|---|
| **A(권장)** | 툴팁은 지금처럼 이름 + 분위기 문구. Core에 "전투 읽기 계약에 아이템 키별 수치 설명" 요청(R-IV1)을 적고, 오면 툴팁 둘째 줄로 붙인다 | 원본 하나 유지. 그때까지 수치는 툴팁에 없다 |
| B | View 설명 칸에 수치 문구를 옮겨 적는다 | 두 벌. 튜닝 때 어긋남 |
| C | View가 InGame 표를 직접 읽는다 | P6 위반. 하지 않음 |

### IV3 효과별 큐 줄

보물상자는 결과 다섯(회복·방어 증가·보호 충전·자기 피해·방어 고정)이 같은 아이템 키로 온다. 지금 큐 값은 아이템 키당 하나라 다섯을 가를 수 없다.

- 사건 순간 값에 발동 종류를 싣는다: `CombatEventMoment.ForItem(itemKey, holder, target, activationKind)`. 형식 표 아이템 줄이 사건에서 그대로 옮긴다(순간인지 판정은 지금처럼 `Activated` 하나).
- 외형 칸 `effectCues`(목록): 줄 = 발동 종류 + 큐 묶음. 같은 종류 두 줄과 `Unspecified` 줄은 외형 검사에서 거절한다.
- 고르는 규칙은 외형 값 한 곳(`ConsumableItemVisualData.CuesFor(kind)`): 그 종류 줄이 있으면 그 큐, 없으면 지금 칸 `activationCues`. 큐 값 답(`CombatCueSources.For`)은 이 함수만 부른다.
- 소리는 지금처럼 아이템당 하나(Q-IV3). 상자 결과마다 다른 소리가 필요해지면 그때 줄에 소리 칸을 더한다.
- 효과가 겹쳐 소모만 된 경우(`DuplicateEffect`, 로프)도 같은 종류 줄을 쓴다.

에셋 큐는 비워 두므로 화면 변화는 없다. 아트가 오면 에셋 칸만 채운다.

### IV4 대상 자리

로프는 소지자가 아니라 맞은 적에게 속박을 건다. 지금 아이템 큐 자리는 소지자 몸뿐이다.

- 순간 값이 소지자와 대상을 둘 다 갖는다.
- 큐 자리 뜻: `ActorBody` = 소지자 몸, `SubjectBody` = 대상 몸(대상이 없거나 소지자이면 소지자). 지금 `SubjectBody`의 아이템 뜻(소지자)은 대상이 소지자인 아이템에서 그대로이고, 지금 에셋 넷의 큐가 비어 있어 뜻을 바꿔도 화면 변화가 없다(에셋 대조).
- 큐 자리 규칙(`CombatPresentationCueRules.AllowsPoint`)의 아이템 갈래는 지금 `SubjectBody`만 받는다. 아이템 순간에 `ActorBody`도 받도록 그 갈래를 나눈다(DB 규칙 한 곳).
- 사건 주체(묶음·막기 판정)는 지금처럼 소지자다. 자리만 바뀐다.

### IV5 보호 충전 사용 사건(87)

- 형식 표에 줄 하나: 주체 = 받은 유닛(`RecipientId`), 근원 = 피해 근원(같은 피격 묶음에 듦), 처리기 칸 = 사실(사실은 바로 앞 짝 상태 사건이 이미 바꾼다), 순간 = 새 순간 종류 `BarrierConsumed`(주체 자리).
- 큐·소리 값: 전투 연출 설정 표에 `barrierConsumedCues`·`barrierConsumedSoundPreset` 한 묶음(Q-IV5). 보호 충전은 출처와 관계없이 같은 모양으로 막는다. 큐 칸 `CombatCueEvent.BarrierConsumed`(맨 끝 새 값)와 규칙 표 줄(시점 Start, 자리 `SubjectBody`)을 더하고, 소리는 소리 표(`CombatEventSounds`)의 순간 갈래 한 줄로 낸다.
- 큐를 비워 두면 화면 변화는 "경고 없이 지나감"뿐이다.

### IV6 결과 화면 돈주머니 보너스

결과 화면은 합계(보너스 포함)만 보여 준다. 영수증에 `ItemBonusGold`가 있다.

| 안 | 내용 | 판단 |
|---|---|---|
| **A(권장)** | 보너스가 0보다 크면 기존 골드 글자에 덧붙인다: "+180 (돈주머니 +40)". 0이면 지금과 같다 | 프리팹 무변경, `CombatEndUI` 한 줄(현강님 줄 — 공유) |
| B | 결과 화면에 보너스 줄을 새로 둔다 | 현강님 프리팹·화면 배치 작업 |
| C | 결과 화면은 그대로, 승리 정산 아이템 사건의 큐(IV3 `GoldBonus` 줄)로만 보인다 | 코드 변경 없음. 숫자는 안 보임 |

덧붙이는 문구 틀은 바꿀 수 있게 결과 화면 쪽 설정 칸으로 둔다(연출 값은 빼 둔다는 메모 규칙).

### IV7 상태 설명의 아이템 출처 이름

상태 설명기(`CombatStatusDescriptionFormatter.Origin`)가 아이템 출처를 특성처럼 외형 표 이름으로 보인다: "보물상자 · 출처 #3". 외형이 없으면 지금처럼 "아이템 10". 설명기 생성 인자에 아이템 외형 표 하나를 더한다(Factory 생성 줄 하나). 로프 속박·상자 방어 증가가 바로 혜택을 받는다.

### IV8 배리어 충전·방어 고정 HUD 아이콘 (Core 요청 뒤)

Core가 두 상태의 스냅숏을 공통 상태 읽기에 넣어야 한다(R-IV2). 그 뒤 View는 같은 커밋에서:
- Factory 표시 변환 두 줄(`CombatUnitStatusFactory`) — 남은 충전 수, 고정 방어력.
- 상태 외형 에셋 둘(`UnitStatusVisual_BarrierCharge`·`_DefenseOverride`, 아이콘은 비움 또는 임시).
- 설명 갈래 두 줄(`BarrierChargeStatus`·`DefenseOverrideStatus`).

Core만 먼저 들어오면 HUD가 "표시 변환이 등록되지 않았습니다"로 멈춘다(용암 분출·백염 때와 같은 꼴). 그래서 Core 요청 문서에 "View 짝과 한 커밋"을 적는다.

### 바꾸지 않는 것

- 장착 칸 사건 순간 반영, 아이템 사건 묶음 붙이기, 돈주머니 잠금 안내 — 지금 코드로 된다(1.2).
- 랜턴과 0% 범위 피해: Core가 실제 소지자에게만 사건을 내므로 View는 사건의 소지자 자리에 큐를 낸다. 고칠 것 없음(재생 확인만).
- 이동 미리보기 낡음(`StaleContext`): 기존 다시 고르기 안내가 받는다(재생 확인만).
- 가방 8칸(Q-IV7).

## 4 Core 요청 (결정 뒤 Core 전달 문서에 적음)

| 번호 | 요청 | 필요한 곳 |
|---|---|---|
| R-IV1 | 전투 읽기 계약(재고 또는 아이템 정의 읽기)에 아이템 키별 수치 설명을 실어 달라. 상점 제안과 같은 문구 | IV2 A |
| R-IV2 | 보호 충전·방어 고정 스냅숏 형식과 공통 상태 읽기 포함. View 짝(IV8)과 한 커밋 | IV8 |

## 5 원칙 점검

| 기준 | 점검 |
|---|---|
| SSOT | 수치 문구는 InGame 한 곳(View에 옮기지 않음, IV2). 효과별 큐 고르기는 외형 값 함수 하나(IV3). 대상 자리 규칙은 큐 자리 해석 한 곳(IV4). 보호 충전 남은 수는 Core 상태 사건이 원본이고 87은 순간만 낸다(IV5) |
| SOLID | 새 발동 종류는 외형 줄을 더하는 것으로 대응(코드 갈래 없음, 개방-폐쇄). 결과 화면은 영수증 값만 읽는다 |
| FW 계약 | 새 서비스·등록 없음. UI는 기존 결과 화면 안에서만(권장안 A는 프리팹 무변경). Factory는 생성 인자 한 줄 |
| 기능 변경 독립성 | 상자 결과 연출 바꾸기 = 외형 에셋만. 보호 충전 연출 = 설정 표 칸만. 결과 화면 문구 = 결과 화면 설정 칸만. 남는 공통 경계는 사건 순간 값(아이템 줄에 칸 둘이 늘어남) |

## 6 Phase(안)

| Phase | 내용 | 화면 변화 |
|---|---|---|
| IV-0 | 착수 전 확인: 원격·작성자 blame·시험 참조 | 없음 |
| IV-a | IV1 외형 6줄 + IV7 출처 이름 | 5~10 이름이 나옴, 상태 출처가 이름으로 |
| IV-b | IV3 효과별 큐 + IV4 대상 자리(칸·순간 값·고르기, 에셋 큐는 비움) | 없음(아트 대기) |
| IV-c | IV5 보호 충전 사건 | 경고 사라짐 |
| IV-d | IV6 결과 화면 보너스 | 보너스가 있으면 문구 |
| IV-e | IV8 상태 아이콘(R-IV2가 온 뒤) | 배리어·방어 고정 아이콘 |
| IV-f | 문서·공유 메모(현강님·민형님·천명님 R-IV1/R-IV2)·묶음 끝 검토 | 없음 |

새 시험 코드는 만들지 않는다. 확인은 Play From Boot 시작 아이템으로 키 5~10을 주고 재생한다(인계 문서의 Unity 확인 표를 쓰되, 그 표의 View 바인딩 항목은 이 설계 뒤에 본다).

## 7 결정 대기

| Q | 질문 | 권장 |
|---|---|---|
| Q-IV1 | 수치 설명 원본 | A: Core 요청(R-IV1), 그때까지 툴팁은 이름·분위기 문구 |
| Q-IV2 | 새 외형 6줄의 아이콘 | A: 비움(아트 오면 칸만). B: 임시로 기존 아이콘 재사용 |
| Q-IV3 | 효과별 소리 | A: 아이템당 하나 유지 |
| Q-IV4 | 로프 대상 자리 | A: `ActorBody` = 소지자, `SubjectBody` = 대상. B: 새 자리 값을 더함 |
| Q-IV5 | 보호 충전 사용 큐의 자리 | A: 전투 연출 설정 표 한 묶음. B: 출처 아이템 외형마다 |
| Q-IV6 | 결과 화면 보너스 | A: 기존 골드 글자에 덧붙임(프리팹 무변경) |
| Q-IV7 | 가방 8칸과 아이템 10종 | 기획 확인. 상점이 지금 1~4만 팔아서 당장은 넘치지 않음. 그대로 두면 10종을 다 가질 때 9·10번이 가방에 안 보임 |

Q-IV2는 11-21 사용자 "둘 다 진행"으로 A(아이콘 비움)로 정해졌다(§8).

## 8 실행 기록

### IV1 외형 6줄 + 상점 후보 5~10 (2026-11-21, 에셋만)

- 요청: 사용자 "둘 다 진행" — 외형 6줄을 만들고 아이템 상점 후보에 5~10을 넣는다. 같은 날 아이템 상점 스테이지(1203)를 루트 표에 다시 등록했다([상점 계획 §3.5](../plans/2026-10-09-stage-shop-plan-Hojin.md)).
- 새 에셋 여섯(+ `.meta`): `DataBaseSO/ViewGroup/ConsumableItemVisual/Item/ConsumableItemVisual_MoneyBag`(5)·`_LuckyHorseshoe`(6)·`_WaterBucket`(7)·`_Soup`(8)·`_LuckyCoin`(9)·`_TreasureChest`(10). 이름은 InGame 표시 이름과 같은 글자(돈주머니·행운의 편자·물양동이·스프·행운의 동전·정체불명의 보물 상자), 아이콘·분위기 문구 비움, 소리·큐는 칸을 적지 않아 기본값(−1·비움). 이름은 Unity가 쓰는 `\u` 꼴이 아니라 UTF-8 글자로 적었다(같은 값, Unity가 다시 저장하면 바뀜).
- 등록: `ConsumableItemVisualDataTable.asset` 끝에 여섯 줄(4 → 10), `Shop_Item.asset`의 `items` 끝에 InGame 아이템 5~10 여섯 줄(4 → 10). 코드 변경 없음.
- 화면 차이: 가방·HUD 툴팁이 키 숫자 대신 이름을 보인다(설명은 비어 이름만). 상점 카드는 이름·가격·Core 수치 설명이 나오고 그림 칸은 꺼진다(`StageOfferCardView`가 빈 아이콘이면 Image를 끔). 상점은 방문마다 10종 중에서 뽑는다.
- 확인: 에셋 대조만(GUID 짝·표 등록·키 중복 없음). Unity 컴파일·DB 생성·재생 미확인. 시험 폴더가 지워져 있어 고칠 시험 참조 없음.
- 남은 것: 분위기 문구·아이콘(기획·아트), 나머지 IV2~IV8.

### 전투 가방 자동 열기 되살림 (2026-11-21, 코드 한 곳)

- 까닭: 사용자 "전투에서 아이템을 찾는 곳이 없다". 현강님 11-03 `eab27a5e9`가 아이템을 얻을 길이 없어 `PackUI.Refresh`의 `_ui.OpenUI(ID, true)`를 주석으로 막아 두었다.
- 한 것: 사용자 "다시 켬기"로 그 줄을 원래대로 되돌리고 까닭 주석 한 줄을 달았다. 표시 조건(배치 단계에서만)은 그대로다.
- 공유: [현강님 메모](../handoffs/2026-11-21-pack-reenable-hyeongang-share-Hojin.md)(미전달).
- 확인: 컴파일·재생 미확인. 배치 단계에서 가방이 열리고, 아이템을 유닛 위로 끌어 장착되는지, 전투 시작 때 닫히는지 볼 것.
