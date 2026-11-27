# UIBase 화면·그룹·위젯 수명

갱신일: 2026-11-19. 아래 정책은 현재 등록 코드 기준이며 과거 전환 작업의 상태와 구분한다.

## 등록 단위와 정책

- DeckButtonUI는 Combat 씬의 일반 UIBase이며 UIId.Deck의 Parallel 공통 부모다. ParentID는 None이고 GlobalUIBase의 씬 간 유지 대상이 아니다.
- DeckCardList는 Parallel UIGroup이며 ParentID = Deck이다. 네 UnitCardUI 멤버를 함께 표시하며 다른 Exclusive 화면이 열려도 이 정책으로 보존한다.
- CombatUnitInfo는 Exclusive이며 ParentID = Deck이다. 전투 정보창의 등록·개폐는 UISystem에서 처리한다. 카드 목록의 Parallel 정책과 별개다.
- CombatCardInfoUI는 Exclusive이며 ParentID = UnitCard다. 덱 카드들의 공용 상세창이고, UnitCardUI는 그룹 멤버이므로 개별 ID로 중복 등록하지 않는다.
- Exclusive의 범위는 기존처럼 전체 이력이다. 대상의 조상과 기존 Parallel을 보존하며, 같은 부모에만 한정하지 않는다.
- CombatHud와 CombatActionPanel은 씬에 등록되는 Parallel 화면이다.
- UnitHUDLayer는 공용 HUD Canvas의 Parallel UIGroup이다. 개별 UnitHUD는 그룹 멤버로 관리한다.

CombatHud=35, CombatActionPanel=36, CombatUnitInfo=37, UnitHUDLayer=38이다. 이 수명 정리에서 ID 값은 변경하지 않는다.

## 반복 표시 부품

UnitHUD, UnitCardView, PackItemSlotView, CombatRewardSlot, StageOfferCardView, ArtifactPoolItemView는
UIWidgetBase → UIBase를 상속하는 Parallel 내부 위젯이다.

위젯은 독립 이력을 만들지 않고 UIId.None을 사용한다. UISystem은 씬 수집에서 위젯의 소유 화면을
검증하고 별도 등록하지 않는다. 같은 객체의 UnitCardUI 또는 CombatUnitInfo가 카드 위젯을 소유할 수 있다.
동적 제안 카드·아티팩트 슬롯은 생성하는 상위 UI가 BindOwner로 연결한다.
위젯을 독립 등록하려는 호출과 소유 화면 누락·모호성은 예외다.

위젯의 개별 데이터 표시·숨김은 소유 화면이 Open/Hide로 제어한다.
화면 내부 아이콘·선택 표시·마스크·문구 등의 세부 활성 상태까지 독립 UI로 만들지는 않는다.
TutorialViewUI는 UIId.Tutorial의 Parallel 등록 화면이다. PackExpansion·CombatLogExpansion은 UIWidgetBase 내부 위젯이다.
UnitDamageText 같은 내부 텍스트 연출은 소유 화면 안에서 동작하며 별도 등록하지 않는다.

## 생성·등록·소비·해제

- UISystem 생성·등록: GlobalSystemFactory의 Global 내부 Builder.
- 보관·상위 노출: GlobalSystemGroup.UIServiceCommand. 상위에는 기존 Global Context만 노출한다.
- 소비: CombatDisplayServices.From이 Global Context에서 UI 서비스를 받아 Factory로 전달한다.
- 정적 화면: UISystem.BindScene에서 생성된 씬 인스턴스를 수집·등록·바인딩한다.
- 동적 HUD 그룹: CombatSceneDisplayFactory → CombatUnitHUDFactory.Create → UnitHUDLayer.AttachUISystem.
  IUIRuntimeRegistry.RegisterRuntimeUI가 등록·계층 검증·서비스 바인딩·최초 Hide를 완료한 뒤 고정 표시로 연다.
- 개별 HUD: FieldUnitPresenter가 생성하고 UnitHUDLayer.Register가 그룹 멤버·투영 추적을 함께 연결한다.
- 해제: CombatSceneDisplay → UnitHUDLayer.Release → 동적 등록 해제·멤버 제거·투영 콜백 해제 → Canvas 파괴.
  일반 Hide는 멤버 소유권을 유지한다. Release 이후 재사용은 거절한다.

UISystem.Shutdown은 남아 있는 동적 화면을 먼저 Hide하여 입력·렌더 콜백을 끊는다.
씬 재바인딩에서도 살아 있는 동적 UI의 등록 표식을 보존하여 이후 정상 해제할 수 있다.

UIGroup.RemoveInstance는 유닛의 임의 순서 해제를 지원하며 나머지 Stack 순서를 보존한다.
그룹을 다시 열어도 UnitHUD.SetOwnerVisible(false)인 풀/비활성 유닛의 HUD는 열지 않는다.
화면 밖 투영 숨김은 CanvasGroup으로 처리하여 피해 숫자·HP 연출과 고정 상태를 보존한다.

## 개폐와 콜백

등록 화면의 외부 개폐는 IUISystemService.OpenUI/OpenChildUI/CloseUI를 사용한다.
실제 활성 상태 변경과 정리는 UIBase.Open/Hide 및 OnUIOpened/OnUIHidden에서 수행한다.
UIBase는 부모 비활성화·씬 해제의 Unity 콜백도 같은 훅에 연결하고 중복 전환을 막는다.

DeckEditUI와 StageOfferScreenUI는 열기 버튼·레이아웃 수명 때문에 루트와 실제 패널의 표시를 구분한다.
이 화면의 Hide와 OnUIHidden은 같은 닫힘 정리를 사용한다. IsOpen을 먼저 false로 바꾸고 실제 열림 → 닫힘에만
OpenStateChanged(false)를 보낸다. 닫힘 알림에서 다시 열렸으면 이전 호출이 최신 패널을 끄지 않는다.
상위 GameObject 비활성화도 이 경로를 타며, 입력 토큰·Layer 반환은 기존 PopupViewScope가 다음 Tick에 처리한다.
이 알림·비활성화 훅에서 UISystem이나 입력 Layer를 재호출하지 않는다. Canvas.enabled만 끄는 것은 GameObject 비활성화와 다르므로 화면 닫기 요청은 UI 서비스를 사용한다.
DeckCombatConfirmUI의 포커스 복원·선택 해제는 OnUIHidden에서 수행하여 명시적 Hide와 부모 비활성화가 같은 정리를 거친다.

덱 열기 버튼은 UIInputBinding → DeckEditUI → IDeckEditOpenReceiver.RequestOpen → DeckEditPopupController 순서로 전달한다.
닫힌 동안에도 열기 입력을 받을 수 있도록 BindOpenRequest의 수신자 수명과 열린 동안의 IDeckEditInput 수명을 구분하며,
Controller Dispose 때 둘 다 해제한다. 버튼 입력을 Action이나 Inspector UnityEvent로 연결하지 않는다.

UI 서비스 없이 생성하는 기존 격리 전투 표시 시험은 명시적으로 직접 Open/Hide를 허용한다.
운영 CombatDisplayServices.From은 Global의 UI 서비스를 항상 전달한다.
프레임별 값 갱신만으로 사용자가 연 카드 목록을 CombatUnitInfo가 다시 닫지 않도록 한다.

## 덱 편집 프리팹 재사용

`Prefabs/UI/Deck/DeckEditUI.prefab`은 StageSelect 씬에 저장된 덱 편집 구성을 기준으로 내부 참조를 복구했다.
일반·출전 버튼, 출전 확인창, 고정 병종 슬롯 네 칸, 보유 목록·필터, 상세창 및 두루마리 연결을 포함한다.
공통 Overlay Canvas 아래의 UIId.StageSelect 부모에 두고 StageSelectPanelUI.deckEditUI로 연결한다.
자체 루트 Canvas는 만들지 않으며, 상세창 정렬용 자식 Canvas만 기존 ValidateChildCanvases 계약에 따라 포함한다.
현재 StageSelect 씬의 덱 화면은 별도로 저장된 구성이므로 이 프리팹 수정이 씬의 디자인을 자동 교체하지 않는다.
