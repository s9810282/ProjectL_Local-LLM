# 훈련소 UI 전용 프리팹 설계 — Hojin (2026-11-19)

- 요청: 훈련소 화면 디자인·배치를 바꿔도 다른 상점에 영향이 없게 전용 프리팹으로 분리한다.
- 범위: 현재 외형을 유지하며 표현 에셋과 화면 선택 경로를 분리한다. 실제 재디자인, 강화 규칙·가격·선택 단계 변경은 포함하지 않는다.
- 제약: Core·DeckCardList·CombatUnitInfo 무변경. 새 시험·시험 도우미·MSBuild·자동 재생·커밋·push 없음. 이전 TraitGrowth 통합과 사용자의 미커밋 변경을 보존한다.

## 구성과 대안

공용 프리팹의 Variant만 만들면 공유 카드·두루마리 원본과 상속 관계가 남는다. 사용자가 훈련소 전체 디자인을 독립 편집하려는 목적에 맞춰 `Prefabs/UI/Training/TrainingUI.prefab`을 독립 프리팹으로 둔다. 내부 레이아웃·카드·두루마리는 일반 자식으로 포함하며 이미지·폰트 리소스와 표시 스크립트는 재사용한다. 프리팹에서 이미지 연결·색·배치를 바꾸는 것은 독립이며 공유 텍스처·폰트 파일 자체를 수정하는 것은 별개다.

`TrainingUI` 루트에는 기존 `StageOfferUI` 컴포넌트를 사용하고 일반 자식 `Layout`의 `StageOfferLayoutView`를 연결한다. StageSelectCanvas/StageScreenRoot 아래에 미리 배치한다. 기존 Shop·Recovery 인스턴스와 원본 프리팹은 유지한다. 카드 최대 7개·스크롤·골드·뒤로/떠난다·오류 안내 연결을 현재 값으로 복사한다.

## 등록과 수명

- UIId: 새 `Training = 48`(기존 번호 유지). 부모 `StageScreenRoot`, Policy `Exclusive`로 기존 상점과 같다. UIBase → UISystem.BindScene 등록/서비스 바인딩 → StageMap 씬 Scope 연결을 유지한다.
- StageScreenRootUI가 trainingUI 참조와 같은 씬의 직접 자식·독립 등록·Training ID를 검사한다. 누락은 명시적 구성 예외다.
- ShopPopupViewFactory가 같은 ShopPopupController 구현을 일반 상점/훈련소 화면마다 한 개씩 조립한다. 각 모델·입력 수신자·대기 영수증·PopupViewScope는 분리하며 Tick/정리는 기존 StageMapViewPopups 목록이 담당한다.
- 화면 경계는 Buffer의 CurrentShopData.VisitKind에서 읽는다. Training 방문은 훈련소 컨트롤러, 그 외 상점 방문은 기존 컨트롤러만 받는다. 서로의 방문을 캡처하거나 요청을 인수하지 않는다.
- StageMapViewNoncombatRestore가 방문 종류에 맞는 한 화면만 복원한다. 구매/뒤로/떠난다/결과 처리 구현은 재사용하며 외부 개폐는 IUISystemService를 거친다. PlayFromBoot의 Stage_Enhancement도 같은 정상 경로로 훈련소 화면에 진입한다.

## 규약 검토와 확인

- SSOT: 방문 종류·골드·강화 결과는 기존 Buffer, 화면 열림은 각 StageOfferScreenUI, 제출 대기는 각 컨트롤러의 기존 영수증이 소유한다. 새 규칙/진행 상태 복제 없음.
- SOLID: 표현 프리팹 분리, 기존 표시·입력 인터페이스와 컨트롤러 책임 유지. 구체 화면을 Core에 전달하지 않고 공용 강화 구현을 복제하지 않는다.
- FW-001/002/008: 새 Framework 서비스나 루트 Export 없음. 기존 Global Context의 UISystem을 통해 새 ID를 등록·개폐한다. 내부 카드/바/두루마리를 별도 UI로 등록하지 않는다.
- 독립성: 훈련소 배경·카드·버튼 배치는 전용 프리팹에서 편집한다. 공통 표시 코드 변경은 계속 영향 범위를 따져 검수한다.
- 정적 확인: GUID/로컬 참조, 화면 ID·부모, 모든 Create/Restore 호출, 훈련소와 상점의 방문 필터, 기존 프리팹 무변경, diff 검사.
- 사용자 Unity 확인: NonCombat Stage_Enhancement 진입 → 유닛/특성 선택 → 뒤로/강화/떠난다, 이후 다른 상점과 회복의 기존 화면 확인. 컴파일 미확인.
