# 시설 연속 구매 View 대응 — 변경 정리 (2026-11-27, 호진)

천명님 Core `b984bc4e3`(상점·훈련소·용병 고용소 연속 구매)를 머지한 `feature/Hojin/LastDance`에서 StageSelect 비전투 팝업을 맞췄다. 한 번 산 뒤에도 남은 상품을 계속 사고, 떠난다를 눌러야 노드가 끝난다. C#만 바꿨고 UI 프리팹·씬·DB 에셋은 건드리지 않았다. **컴파일 미확인, 새 시험 없음, 커밋 전, 미전달.**

Core 계약 원본은 천명님 [연속 구매 View 인계](2026-11-27-repeat-purchases-and-mercenary-offers-view-handoff.md)다. 그 문서의 "Popup changes for the View worker" 표 네 칸을 코드로 반영했다. 보유 한도 안내 문구만 글 표 에셋 한 줄이 남았다(§4).

## 1. 바뀐 동작

| 화면 | 전 | 지금 |
|---|---|---|
| 아이템 상점 | 하나 사면 모든 카드 잠김, "구매 완료" 표시 | 산 카드만 "구매 완료"·잠김(`IsPurchased`), 남은 카드는 계속 살 수 있음(같은 칸은 한 번만 — 사용자 지시, Core도 다시 사기를 `SoldOut`으로 거절 — Core 전달 문서 §5.122) |
| 용병 고용소 | 하나 고용하면 모든 카드 잠김 | 고용한 카드만 "구매 완료"·잠김. 같은 갈래 한도로 막힌 카드는 잠기기만 함(`CurrentShopData.IsRecruitmentUnavailable`). 나머지 카드·상세 미리보기는 그대로 |
| 훈련소(특성 강화) | 한 번 강화하면 유닛·특성·강화 버튼 모두 잠김 | 강화한 (유닛, 특성) 칸만 "구매 완료"·잠김(칸마다 한 번 — 사용자 지시), 다른 유닛·특성은 계속 강화. 등급·가격·기대 등급은 늘 최신 `TrainingChoices`. Core가 강화한 칸을 기억해 선택지에서 빼고 `IsTrained`로 공개, 다시 강화는 `SoldOut`(Core 전달 문서 §5.122) |
| 공통 | 구매 성공 = 노드 완료(`_awaitingExit`), 떠난다는 명령 없이 닫기 | 구매는 노드를 끝내지 않음. 떠난다가 `Complete`를 내고, 수락된 완료 결과에서만 닫음(0번 구매도 같음) |
| 공통 | 훈련소 단계 이동 뒤 0.2초 입력 잠금 | 단계 이동·구매 결과로 다시 그린 직후 0.35초 입력을 버림(Unity UI 다중 클릭 기준 0.3초보다 길게, 더블클릭의 두 번째 클릭이 한 번 더 사지 않게) |
| 용병 거절 `OwnershipLimitReached` | 상태 불일치 → 팝업 닫힘 | 정상 거절 → 안내창 + 팝업 유지·다시 그림 |
| 회복 | 한 방문에 한 번(적용하면 모든 카드 잠금) | 선택지마다 한 번씩 여러 번 적용(Core도 고침 — Core 전달 문서 §5.121). 적용한 카드만 "적용 완료"·잠김, 남은 카드는 Core 선택지 상태만 따름. 풀피면 체력 회복은 "회복 불가", 최대 체력을 올린 뒤에는 체력 회복이 열림 |

골드 부족은 여전히 Core가 판단한다. 아이템·용병 카드는 골드가 모자라도 버튼을 켜 두고 Core 거절(`InsufficientFunds`)을 안내창으로 낸다(기존 규칙). 훈련소 강화 버튼은 Core 선택지의 `CanPurchase`(잔액 ≥ 가격)로 켜고 끈다.

## 2. 바꾼 파일

- `ViewSystem/StageMap/Shop/IShopOfferContentBuilder.cs` — `Build(offer, CurrentShopData shop, text)`. 카드의 `IsButtonEnabled`가 그 칸 구매 명령의 한 원본.
- `ViewSystem/StageMap/Shop/ItemShopOfferContentBuilder.cs` — 산 칸만 완료·잠김(`IsPurchased`), 남은 칸은 선택 가능.
- `ViewSystem/StageMap/Shop/UnitShopOfferContentBuilder.cs` — 고용 = `IsPurchased`, 막힘 = `IsRecruitmentUnavailable`, 미리보기 늘 만듦.
- `ViewSystem/StageMap/Shop/ShopPopupModelBuilder.cs` — 방문 전체 잠금(`HasPurchase`) 걷음, 명령은 카드 허용으로.
- `ViewSystem/StageMap/Shop/ShopPopupController.cs` — `_awaitingExit` 걷음, 떠난다 = 늘 `Complete`, 결과 뒤 입력 잠금, 개발 골드 허용.
- `ViewSystem/StageMap/Shop/ShopResultPolicy.cs` — `OwnershipLimitReached` 정상 거절·새 안내 종류.
- `ViewSystem/StageMap/Shop/TrainingPopupModelBuilder.cs` — 잠금 걷음, 선택 유지, `FindOffer`가 영수증 대신 최신 선택지, 강화한 칸은 Core `CurrentShopData.IsTrained`로 완료·잠김.
- Core·Buffer(R2·R3) `CurrentShopData`·`ShopTransactions`·`ShopService`와 천명님 시험 넷 — Core 전달 문서 §5.122.
- `ViewSystem/StageMap/Recovery/RecoveryPopupModelBuilder.cs` — 적용한 칸(`Receipt.IsApplied`)만 완료·잠김, 남은 칸의 선택 허용은 Core 선택지 상태만.
- `ViewSystem/StageMap/Recovery/RecoveryPopupController.cs` — 결과 뒤 0.35초 입력 잠금.
- Core·Buffer 여덟과 천명님 시험 둘 — Core 전달 문서 §5.121.
- `DataBaseSystem/Data/View/Table/StageOfferText/Item/StageOfferErrorKind.cs` — 끝에 `OwnershipLimit = 13`.

## 3. 다른 작업자 줄

- **천명님**
  - `ShopPopupController.CanGrantDevelopmentGold`(`79d5febb6`): `!_awaitingExit && _displayContext?.HasPurchase == false` → `_displayContext != null`. 인계 문서대로 구매 뒤에도 열린 방문이면 개발 골드를 받는다. Core `ReadFundableVisit`도 구매 이력을 보지 않게 바뀌었다.
  - `ShopPopupModelBuilder` 클래스 설명 주석(`a5133b32c`)을 연속 구매 규칙으로 고쳤다.
  - `ShopPopupController.HandleResult`의 거절·완료 분기(`a5133b32c`)는 그대로다. 그 위 성공 분기에서 완료 처리만 걷었다.
- **민형님**: `ShopPopupController.CanSubmitNow` 한 줄(`ab8bee559`)에서 `_awaitingExit ||`를 걷었다. 뜻은 "영수증 없음 + 같은 방문 + 노드 미완료"로 같다.
- **현강님**
  - `UnitShopOfferContentBuilder`의 미리보기 줄(`e875d2636`): `unitPreview: hasPurchase ? default : BuildPreview(...)` → 늘 `BuildPreview(...)`. 고용한 뒤에도 남은 카드의 상세 미리보기를 쓰게 하려는 것이다.
  - 소리 줄(`UseMoney`·`Upgrade`)은 고치지 않았다. 이제 구매마다 한 번씩 난다.
- **용근님**: `RecoveryPopupModelBuilder`의 설명 줄(`Details(...)`, `25848ab60`)은 그대로다.

## 4. 에셋으로 채울 것(C# 밖, 사용자·Codex)

- `DataBaseSO/ViewGroup/StageOfferText/Item/StageOfferText_Mercenary.asset`
  - `errors`에 `kind: 13`(`OwnershipLimit`) 줄. 예: "보유 한도에 도달했습니다." 없으면 기본 글 "상점 상태가 바뀌어 화면을 다시 불러옵니다."가 나온다. 카드가 미리 잠기므로 드물게만 보인다.
  - `unavailableButtonText`가 비어 있다. `StageOfferTextData.UnavailableButtonText`가 빈 값이면 예외라서, 갈래 한도로 막힌 용병 카드는 지금 "선택한다" 글 그대로 잠근다. "고용 불가" 같은 글을 원하면 값을 채운 뒤 `UnitShopOfferContentBuilder`에서 그 글을 쓰게 바꾼다.

## 5. 회복 반복 적용

Core 작업자가 없어 사용자 지시로 Core도 고쳤다(2026-11-27). 바꾼 Core·Buffer 파일 여덟과 맞춘 천명님 시험 둘은 [Core 전달 문서 §5.121](2026-09-24-view-core-data-boundary-handoff.md)에 있다(천명님께 미전달). View는 완료 표시를 `Receipt.IsApplied`로 읽고, 회복 팝업에도 결과 뒤 0.35초 입력 잠금을 넣었다.

## 6. 보고만

`Shop/TrainingCardContentBuilder.cs`는 부르는 곳이 없다(옛 훈련 카드 경로). 지우지 않았다.

## 7. Unity 재생 확인 목록

1. 아이템 상점: 세 칸 중 하나를 사면 그 칸만 "구매 완료"로 잠기고 골드가 준다. 남은 두 칸을 차례로 사면 각각 잠긴다. 빠른 더블클릭(0.3초 안 두 번)으로는 한 번만 산다. 골드가 모자라면 안내창이 뜨고 팝업이 남는다.
2. 용병 고용소(1201·2202): 1,200골드 이상으로 둘을 차례로 고용한다. 고용한 카드만 "구매 완료"가 되고, 다른 카드는 계속 고용된다. 같은 갈래 서브가 2명이 되면 그 갈래 다른 카드가 잠긴다. 거절된 고용은 골드·보유를 바꾸지 않는다.
3. 훈련소: 한 유닛의 특성 하나를 강화하면 그 특성만 "구매 완료"·잠김이고 오른 등급이 보인다. 같은 유닛의 다른 특성, 다른 유닛의 특성은 계속 강화된다. 구매 뒤 고른 유닛이 처음 유닛으로 되돌아가지 않는다.
4. 떠난다: 0번 산 뒤, 여러 번 산 뒤 모두 한 번에 닫히고 노드가 클리어된다. 다시 들어갈 수 없다.
5. 구매 뒤 설정창 등으로 팝업을 가렸다가 다시 보면 같은 방문이 그대로 다시 그려진다. 맵으로 나갔다 돌아오면 끝나지 않은 방문이 복원된다.
6. 개발 빌드: 구매 뒤에도 개발 골드 단축키가 열린 상점·훈련소에서 듣는다.
7. 회복(풀피로 들어감): 체력 회복 카드는 "회복 불가"로 잠기고 최대 체력 증가는 살 수 있다. 최대 체력 증가를 사면 그 카드만 "적용 완료"로 잠기고, 체력 회복 카드가 열려 늘어난 만큼 회복된다. 골드가 두 번 준다.
8. 회복(풀피 아님으로 들어감): 처음부터 체력 회복을 살 수 있다. 산 뒤 그 카드만 잠기고 다른 선택지는 지금 체력·골드로 열리거나 잠긴다. 떠난다로 한 번에 끝난다.
