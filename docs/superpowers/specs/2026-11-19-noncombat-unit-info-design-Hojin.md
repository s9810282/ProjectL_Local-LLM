# 비전투 유닛 인포 버튼 — 조사·구현 설계안 (2026-11-19)

상태: 2026-11-19 최신 사용자 정정 — 보유 유닛 Phase A 구현, 전투 종료 보상 초상화는 제외. 상단 메인 초상화와 훈련소 선택 초상화의 인포도 제외한다. 특성 획득·훈련소 보유 목록은 유지하고 덱 편집·출전의 기존 인포를 복구한다. 구현 계획은 ../plans/2026-11-19-noncombat-unit-info-plan-Hojin.md.

## 1. 사용자 요청과 제약

- 비전투에서 실제 유닛을 보여주는 UI에 인포 버튼을 제공하고, 클릭한 유닛의 상세정보를 연다. 용병 고용소 카드의 예시 이미지와 기존 덱 카드의 i 버튼을 기준으로 한다.
- Core 직접 수정 없음. DeckCardList·CombatUnitInfo·FieldCamera·Architecture는 변경하지 않는다. 이전 대기 유닛/덱/훈련소 디자인 변경을 보존한다.
- 기존 상세창의 이름·초상화·병종·레벨·경험치·능력치·특성·범위 표시를 재사용하는 것이 제안이다. 같은 종류라도 성장 상태가 다른 보유 유닛은 OwnedId로 구분한다.
- Test 코드·도우미·MSBuild·커밋·push 없음. 사용자가 요청한 Unity 실행·스크린샷은 수행하며 미도달 경로는 미확인으로 남긴다.

## 2. 운영 경로에서 찾은 표시 위치

현재 Build Settings는 Boot / Lobby / StageSelect / Combat이다. UI 스크립트, 모델 생성자, 직렬화 프리팹 연결을 함께 조사했다.

| 화면/위치 | 현재 원본 | 현재 인포 상태 | 연결에 필요한 대상 |
|---|---|---|---|
| 덱 편집·출전의 편성 카드 | DeckSlot.prefab / DeckEditSlotView / DeckEditUI | 버튼·상세 연결 있음 | 기존 유지·대조 |
| 덱 편집·출전의 대기 카드 | OwnedUnitSlot.prefab / OwnedUnitSlot / DeckEditUI | 버튼·상세 연결 있음 | 기존 유지·대조 |
| 용병 고용소 상품 카드 | StageEventOfferCard.prefab → StageOfferUI / UnitShopOfferContentBuilder | PurchaseButton만 있음. ItemInfo·DetailsInfo라는 객체는 인포 버튼이 아님 | ShopOfferId, CharacterKey, InitialLevel과 동일 상품의 미리보기 |
| 훈련소 보유 유닛 목록 | TrainingUI.prefab의 UnitRow0~6 / TrainingSelectionCard | 선택 버튼만 있음 | 각 행의 OwnedId |
| 훈련소 선택 유닛 상단 초상화 | TrainingUI.prefab / TrainingUI | 최신 사용자 요청으로 제거 | 인포 제외 |
| 특성 선택/성장 대상 초상화 | TraitGrowthUI.prefab / StageOfferLayoutView.unitFace | 없음 | TraitGrowthOffer.OwnedId |
| 로비 메인 후보 목록 | LobbyDeckPanel.prefab / LobbyDeckListItemView | 카드 클릭/호버로 이름·초상화 상세만 제공 | 선택 후보 CharacterKey, 로드아웃 미리보기 |
| 로비 메인 후보의 큰 상세 초상화 | LobbyDeckPanel.prefab / LobbyDeckUI.details | UnitCardView의 인포 버튼을 코드가 숨김 | 현재 표시 후보 CharacterKey |
| 상단 메인 초상화 | GlobalUICanvas.prefab / MainCharactorUI / MainCharacterPortrait | 최신 사용자 요청으로 제거 | 모든 씬에서 인포 제외 |

CombatEndUI의 승리 보상 참가자 초상화는 최신 사용자 정정으로 제외한다. 앞선 포함 승인보다 이 결정이 우선하며, 추가했던 보상 버튼·바인딩·Combat 씬의 공용 상세 인스턴스를 제거한다. 특성 획득/선택의 유닛 초상화는 유지한다.

유닛 대상이 아닌 회복·소모품·특성·아티팩트 아이콘에 유닛 인포 버튼을 일괄 추가하지 않는다. 이미 열린 유닛 상세창의 초상화에 자기 자신을 다시 여는 인포 버튼도 넣지 않는다. 로비/맵의 3D 말, 튜토리얼의 설명 그림은 이번 2D 유닛 UI 목록과 구분한다.

## 3. 데이터 확인 결과

### 3.1 보유 유닛: 기존 경로 재사용 가능

- ICharacterStatsReadSink.ReadOwned()는 현재 Run 보유 유닛의 배치 전 스냅샷이다. OwnedCharacterStatsReader가 Pending을 만나면 기존 RequestRefresh를 요청한다.
- OwnedCharacterStatsSnapshot의 동일 원본에서 능력치·특성 설명값·경험치·범위 정보를 사용한다. View 외형은 UnitVisual/TraitVisual Query로 결합한다.
- 훈련소 모델은 각 보유 유닛 행에 OwnedId를 전달한다. TraitGrowthPopupModelBuilder도 초상화와 Offer.OwnedId를 함께 전달해야 한다.
- 상품/행의 현재 목록 인덱스나 이미지 Sprite만으로 대상을 역추정하지 않는다.

### 3.2 미보유 유닛: 공개 조회가 부족함

- ShopPurchaseSnapshot은 상품 ID·유닛 키·초기 레벨·가격을 제공하지만 상세 능력치/특성/범위 스냅샷은 없다.
- RunStartMainOptions는 기본 메인 키와 후보 키 목록만 제공한다. LobbyMainCards와 LobbyDeckUI.ShowDetails도 이름·초상화만 그리고 능력치는 비운다.
- CharacterStatsBuffer/Core CharacterStatsQueryService는 현재 Owned 목록만 계산한다. 일반 CharacterKey+Level 미리보기 API는 확인되지 않았다.
- 기존 DeckEditorSnapshot은 보유 로스터 기준으로 만들어지므로 미보유 후보의 정확한 대체 자료가 아니다. 같은 종류의 보유 유닛이 있더라도 그 성장 수치를 판매 상품에 복사하면 안 된다.
- View에서 InGame SO를 읽거나 성장·특성 규칙을 복제하거나, 가짜 보유 유닛/Run/전투를 생성해서 조회하지 않는다.
- Core 요청 원본: handoffs/2026-09-24-view-core-data-boundary-handoff.md §76. 요청 작성만 했고 전달·구현·담당자 합의는 미확인이다.

## 4. 구현 방식 제안

### 대안 검토

1. **권장: 독립 비전투 공용 상세창 + 기존 상세 표시 위젯 재사용.** 기존 덱의 자식 UI를 다른 화면에서 강제로 열 필요가 없다. 각 화면은 명시적인 대상만 전달하며 상세 표시와 수명은 공용 창이 담당한다.
2. 화면마다 DeckSlotInfoUI를 복사: 같은 UIId 중복 등록과 덱 부모 의존성, 디자인 수정 분산이 생겨 채택하지 않는다.
3. 고용/로비 후보의 능력치를 View에서 직접 계산: 현재 P6/Core 경계를 위반하므로 채택하지 않는다.

사용자는 공용 상세창의 보유 유닛 우선 구현을 승인했다. 승리 보상 포함 승인은 후속 요청으로 철회했다.

### 상세창과 입력

- 이름 제안: NonCombatUnitInfoUI / UIId.NonCombatUnitInfo. 등록 단위는 전체 상세창 하나이며 각 i 버튼은 UIWidgetBase 또는 기존 위젯 내부 입력이다.
- 일반 UIBase 기반으로 씬당 한 벌만 등록하는 방향을 우선한다. ParentID=None, Parallel로 원래 화면을 닫지 않는다. SlotInfoPannel의 표시 디자인·DeckSlotInfoStats/Abilities/Experience/Ranges 재사용 가능 범위를 Task 때 확정하며 전투 상세 구현을 수정하지 않는다.
- 씬/팝업 조립 지점에서 상세창 표시 계약을 바인딩한다. 새 조회 편의를 위한 루트 서비스 재등록이나 Find 기반 전역 검색을 넣지 않는다.
- 외부 개폐는 UISystem.OpenUI/CloseUI. 생성/검증/바인딩은 씬 Bind와 해당 Scope 연결 시점이다. 첫 입력 전에 필수 버튼·표시 참조를 검증한다.
- 앞쪽 표시 Canvas/입력 차단 배경으로 두루마리와 원래 화면 위에 표시한다. 설정/로딩 같은 상위 창과의 Sort Order는 기존 Canvas 값을 확인해 정한다. 원래 화면의 선택·구매·맵 이동 입력은 상세가 열린 동안 차단한다.
- 닫기/뒤로가기 입력은 상세창부터 처리하고 원래 화면의 선택과 스크롤 위치를 복원한다. 원래 화면 Hide·데이터 교체·씬 Exit 시 해당 요청을 취소하고 상세/입력 연결을 해제한다.
- UIInputBinding/IUIInputReceiver로 인포 입력을 별도 슬롯에 연결한다. Button.onClick 영구 이벤트/람다는 추가하지 않는다. i 클릭이 카드 선택·구매·유닛 교체로 전파되지 않게 한다.
- 정보 조회 가능 여부와 구매/강화 가능 여부를 분리한다. 골드 부족·최대 강화·이미 선택된 유닛이어도 상세 조회는 가능해야 한다. 닫기/제출 대기 같은 수명 차단은 별도 판정한다.
- 구매/성장/후보 변경으로 요청 대상이 유효하지 않으면 이전 정보를 그대로 두지 않는다. Pending/유효하지 않은 대상/구성 오류를 구분하고 실패를 성공처럼 무시하지 않는다.

## 5. 단계 제안과 완료 기준

### Phase A: 보유 유닛 상세 경로

- 공용 상세창의 한 벌 등록·표시·닫기·입력 차단 수명을 연결한다.
- 훈련소 보유 유닛 목록과 특성 선택 초상화에 i 버튼과 OwnedId를 연결한다. 상단 메인 초상화와 훈련소 선택 초상화는 인포를 제공하지 않는다.
- 기존 덱 편집/출전의 i 연결을 유지하고, 꺼진 상세 부모 Canvas를 복구해 실제 열기·닫기와 대상 일치를 확인한다.
- 디자인/입력/참조 정적 검수와 사용자가 요청한 실제 Unity 캡처를 수행한 뒤 멈추고 보고한다.

### Phase B: 미보유 후보 상세 경로

- Core가 판매 상품/로드아웃 후보용 미리보기를 제공한 뒤 그 계약을 인수한다.
- 용병 고용소와 로비 후보 목록/큰 초상화의 i를 연결한다. 상단 메인 초상화는 제외한다.
- 고용/선택을 수행하지 않은 조회, 골드 부족, 동일 종류의 다른 보유 유닛, 후보/Run/씬 변경을 확인한다.
- Core 데이터가 없는 채 인포 버튼만 켜고 전체 구현 완료라고 보고하지 않는다.

### 후속 정정: 전투 종료 보상 제외

CombatEndUI/CombatRewardSlot/CharactorReward의 이번 인포 추가와 Combat 씬의 NonCombatUnitInfoUI 인스턴스를 제거한다. 공용 상세는 StageSelect에 한 벌만 유지한다. 특성 선택 UI는 그대로 포함하며 전투 HUD/손패/CombatUnitInfo/DeckCardList는 변경하지 않는다.

## 6. 규약 검토와 검증 인계

- SSOT: 사실/계산은 Core/Buffer, 이름·아이콘·설명 표현은 View DB, 상세 대상은 요청 컨텍스트 한 곳. 화면별 성장 계산 복제 없음.
- SOLID: 카드 입력·대상 선택·상세 표시·조립을 분리(S), 기존 상세 위젯과 UI 계약으로 확장(O/L), 좁은 요청/표시 계약(I), Scope/Factory에서 의존성을 명시적으로 연결(D).
- JMH/FW: UIId 한 벌, UIBase 등록/이력(FW-008/009), Factory → Group 보관 → Export → 소비 경로 유지(FW-001/002/003). 조립과 표시를 별도 책임으로 두고 Build 이후 서비스 구조를 바꾸지 않는다.
- 독립성: 고용 상품의 대상 선택 변경은 고용 모델/입력에, 상세 디자인 변경은 공용 표시 프리팹에, 새 데이터 의존성은 Factory/Scope에 한정한다. 공용 계약 변경 시 관련 호출자 수명만 함께 대조한다.
- 정적 확인: UIId 중복, 프리팹 참조/부모, 인포 버튼 Raycast/UISystem 경로, 숨김/재바인딩 해제, 미보유 데이터를 보유 데이터로 오인하는 경로.
- Unity 사용자 확인: i 클릭만으로 구매/강화/선택/교체가 일어나지 않음, 해당 유닛과 수치 일치, 닫기/뒤로가기, 두루마리 위 표시, 이전 선택/스크롤 복원, 필터/후보 교체, 씬/Run 전환 후 잔존 UI 없음.

Phase A 구현 완료. 실제 Unity 재컴파일·훈련소/StageSelect 인포 캡처를 확인했다. 특성 선택 실제 클릭과 ESC/해상도별 확인은 남아 있다. 승리 보상은 최신 범위에서 제외됐다. 상세 증거와 미확인 범위는 계획의 실행 기록을 따른다.
