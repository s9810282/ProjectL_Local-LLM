# 아이템 설명·효과 표시 정정 계획 (호진)

> 실행: 현재 대화에서 Codex가 직접 수행한다. 프로젝트 지시에 따라 시험 코드·MSBuild·자동 EditMode·커밋·push는 하지 않는다.

- 최신 요청(2026-11-22): 상점의 설명·효과 표시를 다시 교환한다. **본문은 효과, 아이콘 호버는 설명**, 본문의 `수량 1 ·`은 삭제한다. 이름·가격과 전투 가방의 효과 호버는 유지한다. 아이템 10종 모두 대상.
- 출처: 사용자 첨부 `아이템 기획서.pptx` 5~14쪽의 **설명**. 효과 수치는 현재 Core가 만든 상점 `ShopPurchaseSnapshot.ItemDescription`이 원본이다.
- 기존 변경 보존: 가방 자동 열기, 외형 5~10 등록, 상점 후보 추가는 작업 시작 전 변경이다.

## 설계와 범위

상점 `ItemShopOfferContentBuilder`는 기존 상점 영수증의 효과 문구를 본문으로, View 외형의 설명을 별도 `IconTooltipText`로 전달한다. 아이템 상점(1203)의 `StageOfferText_Shop`에서 ItemDetails 형식은 `{0}`만 쓴다. `StageOfferCardView`는 아이콘 영역의 `ItemEffectHoverBinding`에 호버 문구를 전달한다. 사용자 후속 지시대로 **GlobalUICanvas의 기존 HoverPannel**을 상점·가방 모두 재사용한다. `IUITextPresentation.ShowHover/MoveHover/UnHover`로 열고 닫으며 새 UIId·텍스트 표시 서비스·로컬 효과 패널은 만들지 않는다. 호버 이탈·비활성·다시 그리기·입력 불가 때 숨긴다. 그림이 비어도 그림 틀의 Raycast Target으로 호버한다.

전투 가방의 효과 문구는 새 `ItemDescriptionBuffer`의 읽기 계약으로 받는다. 기존 `MapProgressBuffer.InitData`와 같은 DB → Buffer 초기화 방식으로 `ConsumableItemData.Description` 문자열을 그대로 게시한다. `BufferSystemFactory`에서 서비스·초기화 모듈을 등록하고 `BufferSystemGroup`의 접근자를 통해 PackUI에 연결한다. CoreSystem·효과 계산·InGame 에셋을 수정하지 않고, View가 InGame DB를 직접 읽지도 않는다. 재고·Run 초기화와 독립인 정의 문구이므로 상점 방문 이력·개발 지급 여부와 관계없이 10종을 제공한다. 초기 조사에서 Core 수정이 필요하다고 판단한 것은 이 기존 Buffer 초기화 경로를 확인한 뒤 정정했다.

공용 `TextNoticeUI`는 원래 폭·장식·여백·최소 높이를 유지하고 본문 선호 높이만큼 늘린다. 짧은 다음 문구에는 원래 높이로 돌아간다. Global Hover 제목은 기존 36을 최대로 긴 이름만 18까지 자동 축소한다. 별도 가방 설명 패널은 표시하지 않으며 기존 씬 참조와 에셋은 삭제하지 않는다.

## Task

- [x] T1: 외형 10종 설명을 PPT와 대조하고 빈 6종을 채운다. 기존 1~4는 PPT와 일치해 유지했다.
- [x] T2: 상점 본문·호버 값을 분리하고 아이콘 영역에 Global 호버 입력을 연결한다.
- [x] T3: DB 초기화 시 효과 문구를 읽기 전용 Buffer에 게시하고 가방에도 같은 Global 호버를 연결한다.
- [x] T4: diff·직렬화 참조·외형 문구를 정적으로 검수하고 Unity 확인 항목을 인계한다.

## 원칙 검토

- SSOT: 설명은 View 외형 하나, 상점 효과는 Core가 생성한 기존 문구 하나. 효과 수치를 복제하지 않는다.
- SOLID S/O/L/I/D: 아이템 내용 생성과 공용 카드 렌더링, 포인터 툴팁을 분리한다. 기존 카드 생성자의 선택 인자로 추가해 다른 상품 계약을 유지한다. 아이템 Builder에는 필요한 외형 Query만 주입한다.
- JMH/FW: `BufferSystemFactory → ItemDescriptionBuffer.ExportServices(읽기 인터페이스 + 초기화 모듈) → BufferSystemGroup.InitData/읽기 접근자 → PackUI.BindUIService` 순서다. 루트에는 기존 IBufferQuery만 공개하며 새 읽기 서비스를 루트에 재등록하지 않는다. 공용 텍스트는 기존 `Global.UITextPresentation`으로 받는다. UIId.Hover의 등록·개폐·화면 경계 처리를 재사용한다.
- 독립성: 설명 수정은 외형 에셋, 호버 모양은 Global 프리팹, 아이템 포인터 동작은 공용 입력 부품에서 바꾼다. 구매·회복·강화 계산과 입력 명령은 변경하지 않는다. 남는 공통 경계는 Buffer 접근자·초기화 등록과 공용 Hover 긴 본문 표시다.

## 확인할 경계

아이콘이 비어 있는 6종, 긴 보물 상자 효과, 카드 재사용·구매 대기·화면 닫기에서 툴팁 정리, 다른 종류 카드에서 툴팁 비표시, 스크롤로 긴 설명 읽기를 확인한다. 컴파일·실제 렌더링은 사용자 Unity 확인이며 **컴파일 미확인**이다. DB 에셋 변경 확인에 `DataBaseAssetTests`가 사용 가능하면 포함한다.

## 실행·정적 확인 기록

- 2026-11-22 후속 수정: 사용자 요청으로 상점 본문과 아이콘 호버의 문구를 서로 교환하고, 아이템 상점의 `수량 1 ·` 접두사를 제거했다. 변경은 아이템 Builder의 값 연결과 해당 상점 문구 SO에 한정한다. 원본 설명·효과, Buffer·서비스·등록·입력 수명·전투 가방은 유지해 SSOT/SOLID/FW 및 기능 변경 독립성을 보존한다. 아래 11-21 기록은 이전 표시 순서의 구현 이력이다. 컴파일 미확인.
- Pack UI 수정 위치 안내: `Assets/Scenes/Combat.unity`의 `Canvas/Pack`에 PackUI, 내부 `Pack`에 PackExpansion, `Pack/Scroll View/Viewport/Content` 아래 `Item.prefab` 인스턴스 8개가 있다. 가방 버튼 외형은 내부 `Pack/PackButton`, 공용 호버 외형은 `GlobalUICanvas.prefab`의 HoverPannel에서 수정한다. 이번 요청에서는 Pack 배치를 변경하지 않는다.

- 2026-11-21: 설명 10종을 PPT와 대조했다. 1~4는 일치해 유지했고 5~10의 빈 설명만 채웠다. 기존 아이템 키·이름·아이콘·큐·소리 값은 보존했다.
- 상점의 카드 7개가 설명 카드 Variant를 통해 수정한 공통 카드의 호버 연결을 상속함을 확인했다. 두 변경 프리팹의 로컬 fileID 중복·끊긴 참조는 없었다.
- 새 C# 세 파일과 `.meta`의 GUID가 각각 유일함을 확인했다. `Item.prefab` Button targetGraphic, ImageArea의 IconBackground raycast 연결, Buffer 생성·모듈 초기화·읽기 접근자·소비자 연결을 대조했다.
- `git diff --check`에서 이번 코드·프리팹·인계 변경의 공백 오류 없음. CoreSystem·시험·Combat.unity에는 이번 최종 변경이 없다. 가방 자동 열기와 기존 작업 내용은 보존했다.
- 컴파일·실행 증거가 아니다. 시험 코드·MSBuild·Unity 자동 실행·커밋·push는 하지 않았다. 실제 긴 글 레이아웃과 호버 이동/닫힘은 사용자 Unity 확인 대기다.
- 공유 문서: [현강님·민형님 메모](../handoffs/2026-11-21-item-text-global-hover-share-Hojin.md), [Core/View 경계 §5.108](../handoffs/2026-09-24-view-core-data-boundary-handoff.md#5108-아이템-효과-문구의-buffer-게시와-공용-호버-표시-2026-11-21-공유미전달). 모두 미전달.
- 별도 읽기 전용 검수에서도 추가로 수정해야 할 확정 결함은 발견되지 않았다. Buffer 초기화/등록 경로, Global 호버 수명, 실제 가방 Button·카드 프리팹 연결, SSOT·SOLID·FW·독립성을 정적으로 대조했다. Unity 컴파일·재생 확인을 대신하는 결과는 아니다.
