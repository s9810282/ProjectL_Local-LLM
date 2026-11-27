# 훈련소 UI 전용 프리팹 계획 — Hojin (2026-11-19)

> 실행: 이 세션에서 단독 구현한다. executing-plans의 단계별 확인 방식을 사용하며 프로젝트 지시에 따라 시험 작성·MSBuild·자동 재생·커밋·push는 하지 않는다.

**목표:** 훈련소 디자인을 다른 상점과 독립 편집하는 TrainingUI 프리팹 및 정상 방문 연결.
**구조:** UIId.Training, StageScreenRoot 자식 화면, 기존 컨트롤러를 두 화면에 각각 조립하고 Buffer 방문 종류로 분리.
**기술:** Unity 6000.0.73f1 uGUI, 기존 UISystem/PopupViewScope.
**설계:** [훈련소 UI 전용 프리팹 설계](../specs/2026-11-19-training-ui-prefab-design-Hojin.md).

## 단일 Phase

- [x] `Prefabs/UI/Training/TrainingUI.prefab` 및 meta: 현재 Shop 화면 배치에서 독립 프리팹을 만들고 카드·두루마리 중첩을 해제. 다른 프리팹은 수정하지 않는다.
- [x] `UIIDs.cs`, `StageOfferUI.cs`, `StageScreenRootUI.cs`: Training=48, trainingUI 연결·검증, 안내 갱신.
- [x] `ShopPopupController.cs`, `ShopPopupViewFactory.cs`: 생성 인자 `bool trainingVisit = false`를 끝에 추가하고 캡처·문맥 검사에서 Training 여부를 대조. 구매/강화 구현 유지.
- [x] `StageMapViewPopups.cs`, `StageMapViewNoncombatRestore.cs`: Training 컨트롤러 생성·목록 Tick/Dispose·방문별 복원.
- [x] `StageSelect.unity`: 전용 프리팹을 StageScreenRoot에 연결하고 trainingUI 참조 지정.
- [x] 정적 검수·편집 위치 안내·실행 기록. Phase 끝에 보고하고 멈춘다.

## 검수 초점

- 훈련소와 일반 상점이 같은 영수증을 이중 소비하거나 화면을 동시에 여는지.
- 유닛 → 특성 → 뒤로, 구매 후 떠난다 대기, 거절 안내가 기존 흐름을 유지하는지.
- 훈련 후보가 없거나 7유닛을 표시할 때 카드 목록/스크롤 참조가 보존되는지.
- 재연결·씬 이탈에서 새 화면의 입력/수명도 기존 목록에서 정리되는지.
- TrainingUI에 공용 시각 프리팹 의존성이 남아 편집이 공유되는지.

## 실행 기록

- 시작 상태: 앞선 TraitGrowth 통합과 폰트 변경이 미커밋 상태. 해당 변경을 보존하고 이번 Phase 차이만 검수한다.
- 구현: Unity에서 현재 `StageOfferUI_Shop`을 복제하고 내부 레이아웃을 Unpack Completely해 `Layout`으로 이름을 바꾼 뒤 `TrainingUI.prefab`으로 저장했다. 이후 새 화면 ID·부모 참조와 방문별 경로를 연결했다. 재디자인은 하지 않았다.
- 프리팹 GUID: `8cba9273b2d028b488875e8f30e93acf`. 직렬화 객체 541개, 중복 ID 0개, 끊어진 로컬 참조 0개, 중첩 프리팹 0개, Canvas 0개. 카드 7개·스크롤·안내·골드·버튼 연결을 보존했다. 스크립트 GUID 13개는 Assets 및 설치된 Unity 패키지 meta에서 모두 확인했다. Inspector 버튼 영구 이벤트는 비어 있다.
- 독립성: `StageOfferUI.prefab`, `StageEventOfferCard.prefab`, `StageEventOfferDescriptionCard.prefab`, `ScrollPanelPresentation.prefab`은 작업 시작 시점과 바이트 단위로 같다. 새 프리팹 내부 이미지 연결·색·배치는 독립이며 이미지·폰트 원본 파일 자체는 계속 공유한다.
- 씬: 작업 시작 스냅샷과 비교해 새 직렬화 객체 3개(인스턴스·RectTransform·화면 참조)를 추가하고 `StageScreenRoot`의 자식 목록과 화면 참조만 변경했다. 기존 직렬화 객체 삭제 없음. 기존 TraitGrowth 작업을 보존했다.
- 코드 검수: Training=48은 유일하다. Factory 두 호출이 서로 다른 화면·모델·컨트롤러를 만들고, Buffer 방문 종류를 캡처·문맥 대조 모두에서 검사한다. 대기 요청은 각 컨트롤러가 소유하며 기존 방문 문맥·요청 번호 대조를 유지한다. 닫기 후 문맥은 비우고, Tick/Dispose/열림/대기 판정은 기존 목록으로 처리한다. Core·DeckCardList·CombatUnitInfo는 수정하지 않았다.
- 규약: 기존 UIBase 등록 및 StageScreenRoot/Exclusive 수명, Global Context의 UI 서비스, UIInputBinding 입력 경로를 유지했다. 새 Framework 서비스나 강화 규칙 구현은 추가하지 않았다.
- 검증: 변경 파일 `git diff --check` 통과. 새 시험·MSBuild·자동 재생은 실행하지 않았다. **컴파일 미확인, Unity 재생 미확인.**
- 사용자 확인: PlayFromBoot의 NonCombat/`Stage_Enhancement`에서 훈련소 진입 → 유닛/특성 선택 → 뒤로 → 강화 → 떠난다를 확인한다. 이어 일반 상점·회복의 기존 표시와 동작, 훈련 후보 없음 및 7유닛 스크롤을 확인한다.
- 편집 위치와 현재 구성은 [Stage Map 가이드](../viewDocs/stage-map-guide-Hojin.md) §1 및 기존 공통 레이아웃·훈련소 설계에 반영했다.
