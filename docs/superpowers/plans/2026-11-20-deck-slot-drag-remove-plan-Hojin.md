# 덱 편집·출전 슬롯 드래그 해제 구현 계획

> 실행: superpowers:executing-plans. 사용자 지시에 따라 현재 작업 공간에서 Codex가 단독 구현한다. 커밋·push·시험 코드·MSBuild는 수행하지 않는다.

**Goal:** 편성된 유닛을 슬롯 밖으로 드래그해 놓으면 기존 해제 명령으로 후보 목록에 돌려보낸다.

**Architecture:** DeckEditSlotView가 EventSystem 드래그 의도를 기존 IDeckEditDragReceiver로 전달한다. DeckEditUI가 기존 편집 권한·드래그 미리보기·취소 수명을 공유하며 IDeckEditInput.RemoveSlot을 호출한다. Draft와 Core 평가·확정 경로는 그대로 사용한다.

**Tech Stack:** Unity 6000.0.73f1, uGUI, C#.

**Spec:** 아래 사용자 요청 및 동작 설계.

## 사용자 요청 및 동작 설계

- 기존 버튼 해제 외에 편성된 유닛을 드래그해 후보 또는 편성 슬롯 밖에 놓으면 해제한다. 덱 편집·전투 출전이 같은 화면이므로 양쪽에 적용한다.
- 구현 선택: 네 편성 슬롯 중 어느 슬롯 위에 놓으면 기존 편성을 유지한다. 다른 병종 슬롯으로 이동·맞교환하는 새 규칙은 만들지 않는다.
- 메인 고정·편집 불가·출전 확인창 표시 제한은 기존 CanChangeSlot/CanInteract를 따른다. 드래그 시작과 종료 때 모두 확인한다.
- 초상화·카드 본문에서 드래그하며 Info/교체/삭제 버튼에서 시작한 드래그는 무시해 기존 버튼 입력을 유지한다. 정상 드래그는 클릭으로 중복 처리하지 않는다.
- 드래그 중에는 기존 Image 미리보기를 재사용한다. 해제는 마우스를 놓을 때만 한 번 요청한다.
- 화면 숨김·재바인딩·표시 갱신·포커스 상실은 편성 변경 없이 드래그를 취소한다. 다른 포인터·오래된 카드의 종료 입력을 적용하지 않는다.
- 해제 유닛을 현재 후보 필터가 숨긴다면 All로 돌아가도록 한다. UI의 표현 선택이며 편성 규칙을 새로 계산하지 않는다.

## 대안과 변경 범위

- 후보 패널에만 DropHandler를 추가하면 화면의 다른 빈 곳에 놓는 사용자 요구를 충족하지 못한다.
- 채택: 슬롯의 EndDrag에서 편성 슬롯의 RectTransform 안/밖만 판단하고 기존 해제를 재사용한다. 새 서비스·독립 팝업·Core API는 필요 없다.
- 수정 파일은 Screens/Stage의 DeckEditSlotView.cs, IDeckEditDragReceiver.cs, DeckEditUI.cs 및 설명 문서다. 기존 슬롯 컴포넌트를 확장하므로 프리팹·씬 재연결은 필요 없다.
- Core, DeckCardList, CombatUnitInfo, FieldCamera, Architecture 및 동시 작업 중인 초상화 에셋은 수정하지 않는다.

## UI·FW 및 독립성 검토

등록 단위는 기존 DeckEdit(UIBase, 부모 StageSelect)이다. DeckEditSlotView는 UIWidgetBase 내부 위젯이고 별도 UIId는 없다. StageMapSceneFactory → DeckEditPopupViewFactory → Controller의 조립, 기존 Global UI Context/UISystem 등록·조회 및 Open/Hide 경로를 유지한다. Prepare에서 기존 슬롯 수신자 바인딩을 재사용한다. 새 Builder 등록·루트 재노출·이벤트 구독·Button.onClick 추가가 없어 FW-001/002 등록 계약을 변경하지 않는다.

SSOT: 해제는 기존 RemoveSlot → Draft.RemoveSlot → Evaluate → Render, 확정은 기존 Confirm/StartCombat 경로 하나를 사용한다. SRP는 슬롯 입력/화면 제어/덱 규칙 경계를 유지한다. OCP는 기존 드래그 수신자 확장, LSP는 UIWidgetBase 숨김 정리 유지, ISP는 화면 내부 드래그 계약만 확장, DIP는 슬롯이 Controller/Core를 직접 참조하지 않는 방식으로 점검한다. 수정에 관계없는 전투 손패·유닛 정보·서비스 조립은 검증 범위에 끌어들이지 않는다.

## Phase D — 구현 및 정적 검수

- [x] Task 1: 슬롯 Begin/Move/End/Cancel 드래그 계약과 EventSystem 핸들러, 버튼 시작 제외·중복 클릭 억제·비활성 정리 연결.
- [x] Task 2: DeckEditUI에서 단일 드래그 수명·기존 미리보기 재사용, 영역 밖 해제·영역 안 유지, 기존 RemoveSlot 경로와 필터 보정 연결.
- [x] Task 3: 호출/구현 대응, 종료·취소·재바인딩 순서, diff·참조·변경 범위 정적 검수 및 문서 기록.

## Unity 사용자 확인 항목

1. 일반 덱 편집과 전투 출전에서 Heavy/Rider/Cannon을 후보·팝업 빈 공간으로 놓으면 슬롯이 비고 후보에 돌아오는지.
2. 원래 슬롯·다른 편성 슬롯 위에 놓으면 편성을 유지하는지. 후보에서 슬롯으로 넣는 기존 드래그가 유지되는지.
3. 메인 고정, 빈 슬롯, 편집 불가·출전 확인창 표시 중에는 드래그 해제가 되지 않는지.
4. Info/교체/삭제 버튼 클릭·Submit이 유지되고, 드래그 뒤 정보창이나 버튼 동작이 중복되지 않는지.
5. 드래그 중 창 닫힘·재표시·포커스 상실이 해제 없이 취소되며 다른 병종 필터에서도 해제 유닛을 찾을 수 있는지.

컴파일·재생 미확인. 실행 성공과 정적 검수 결과를 구분해 기록한다.

## Phase D 실행 기록

- 기존 C# 세 파일만 변경했다. 수신자 구현은 DeckEditUI 하나이고 네 신규 메서드를 슬롯과 연결했다. 기존 수신자 시험 대역 구현은 검색에서 발견되지 않아 기존 시험 수정도 하지 않았다.
- 슬롯 시작 단계는 버튼 출발·빈 슬롯·메인 고정·편집 불가를 차단한다. 종료 단계는 왼쪽 버튼·동일 포인터·원래 슬롯 객체·원래 보유 ID를 확인한다. 네 슬롯 중 하나에 포함되면 명령 없이 취소한다. 슬롯 범위 판정은 놓을 때만 RectTransform 네 개를 확인하며 별도 RaycastAll·매 프레임 검색·신규 프리뷰 Instantiate는 없다.
- 종료 처리 전에 화면의 드래그 슬롯을 -1로 비우고 슬롯 로컬 드래그 플래그도 정리해, 재표시/OnUIHidden의 재진입에서 RemoveSlot이 중복되지 않도록 검수했다. 상태 변경·재바인딩은 기존 CancelDrag 경로를 공유한다.
- 버튼 해제와 드래그 해제는 RemoveDeckSlot 한 곳에서 현재 권한·정보창 정리·후보 필터 보정 후 기존 Controller/Draft 평가 경로로 전달한다. 확정 전 초안이라는 기존 저장 정책은 유지한다.
- DeckEditUI.prefab의 네 슬롯은 기존 DeckSlot.prefab의 같은 스크립트를 참조한다. 원본 background/portrait의 RaycastTarget은 모두 1이고 해당 값의 인스턴스 override는 없음을 읽기 검사했다. allowMainCharacterChange는 0이다. 프리팹·씬 변경 없이 기존 연결에 적용된다.
- 자체 검수: 관련 C# `git diff --check` 통과, 변경 범위와 기존 입력·취소 호출 대조 완료. 실동작/컴파일 성공으로 간주하지 않는다. 사용자 단독 작업 지시에 따라 별도 에이전트 검수는 수행하지 않았다.
- 프로젝트 지시로 시험 코드·시험 도우미·MSBuild·EditMode·Unity 재생은 수행하지 않았다. **컴파일 미확인**, 사용자 재생 인수 대기. Core·DeckCardList·CombatUnitInfo 및 동시 초상화/텍스트박스 작업 파일은 수정하지 않았다. Phase D의 코드·정적 검수 종료 후 보고한다.
