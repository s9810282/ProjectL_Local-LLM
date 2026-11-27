# 훈련소 두루마리 배치 구현 계획 — Hojin (2026-11-19)

> 실행: superpowers:executing-plans를 따라 이 세션에서 단독 구현한다. 사용자 승인 시안과 최신 지시가 우선한다. Test·MSBuild·커밋·push·추가 에이전트는 사용하지 않는다.

**목표:** 기존 두루마리 안에 유닛 목록·특성 2칸·효과 비교·강화 버튼을 배치하고 실제 Unity 화면을 캡처한다.
**구조:** TrainingUI 전용 표시 모델과 위젯을 두고 구매/결과 수명은 기존 ShopPopupController에 인터페이스로 조립한다. 제목은 SO의 `훈련소`다.
**기술:** Unity 6000.0.73f1, uGUI/TMP, 기존 UIBase/PopupViewScope/ScrollPanelPresentation.
**설계:** [승인 배치](../specs/2026-11-19-training-ui-layout-design-Hojin.md).

## 제약과 이번 범위

- Core·DeckCardList·CombatUnitInfo 및 다른 상점의 표현 프리팹 무변경. 기존 미커밋 작업을 보존한다.
- Core가 최대 등급/불가 사유를 아직 공개하지 않은 카드에는 `최대 단계`라고 단정하지 않는다. 보유 특성은 비활성으로 남기고 기존 SO의 `훈련 불가`를 표시한다. 최대 단계의 정확한 문구 연결은 경계 인계 §72.1 대기다.
- 이미지 레이어 원본 도착 전에는 프로젝트의 기존 종이/버튼/프레임 Sprite를 재사용한다. 동일 역할은 같은 Sprite, 선택/비활성은 별도 강조와 Tint다.
- 사용자 요청으로 실제 Unity 실행·입력·스크린샷 확인은 수행한다. 컴파일/재생 성공을 관찰한 범위만 보고한다. 테스트 코드는 만들지 않는다.

## 단일 Phase / Task

- [x] 1. 모델 연결: `IShopPopupModelBuilder`, `TrainingPopupModelBuilder`, `TrainingScreenModel` 추가. 확정 RunDeck 순서 + 나머지 Owned 순서, ID 중복 없음. 특성 선택과 실제 강화 제출 분리. 기존 상점 builder/controller는 인터페이스로 연결하며 결과 처리 유지.
- [x] 2. 표현: `TrainingUI` 및 `TrainingSelectionCard` 추가. UIId.Training/StageScreenRoot/Exclusive 유지, 두루마리 수명·오류 표시·입력 잠금 유지. 7개 유닛 행과 2개 특성 슬롯은 미리 배치하고 런타임 생성하지 않는다.
- [x] 3. SO/조립: StageOfferText에 헤더·버튼·빈 칸 문구 추가, TraitVisual에 단일 등급 효과 문장 형식을 추가해 현재/다음 효과를 별도로 표시. 기존 Name/Description과 규칙 값 원본 유지. Factory는 Buffer 읽기 창구만 추가로 연결.
- [x] 4. 프리팹: TrainingUI 기존 두루마리/종이/롤을 보존하고 내부 배치 교체. 왼쪽 세로 ScrollRect + Scrollbar, 오른쪽 특성/비교, 하단 골드·버튼. StageSelect의 trainingUI 타입/참조 연결.
- [x] 5. 검수/캡처: 정적 참조·diff 확인, Unity 실제 실행과 목록 선택·스크롤·설명 표시 확인, 스크린샷 저장 및 인계. 확인할 수 없는 최대 단계/강화 결과는 분리 보고.

## 검수 초점

- 특성 미획득·훈련 후보 없음·Core 게시 Pending 상태에도 유닛 목록/나가기가 정상이다.
- 출전 목록과 나머지 보유 목록에 같은 ID가 두 번 나타나지 않는다.
- 미리보기 클릭은 구매하지 않고, 강화 버튼만 기존 요청을 제출한다. 연타·대기 중 입력·구매 후 잠금을 유지한다.
- 최대 등급을 View에서 3으로 고정하거나 후보 부재로 추정하지 않는다.
- 다시 열기·방문 변경·씬 이탈에서 이전 선택과 입력 수명이 새 화면을 덮지 않는다.

## 기록

- 2026-11-19: 사용자가 시안 구현과 실제 Unity 캡처를 승인했다. 제목은 `훈련소`, 기존 두루마리 내부 배치를 명시했다.
- Pre-flight: 공통 모델의 기본 표시값과 컨트롤러의 구매/결과 계약은 유지하고, 훈련소 모델이 추가 표시값과 선택을 소유한다. Core의 미공개 최대 등급을 채우는 일은 범위 밖이다.


### 구현 및 직접 확인 결과 — 2026-11-19

- TrainingUI(UIBase)와 TrainingSelectionCard(UIWidgetBase)를 분리했다. Factory는 IShopPopupModelBuilder로 훈련소 모델을 조립하고 기존 구매 요청/결과 번호/방문 확인/닫힘 수명을 재사용한다. 훈련소 선택 상태는 TrainingPopupModelBuilder 한 곳에서 관리한다.
- 확정 덱의 OrderedIds를 먼저 읽고 나머지 Owned를 ID로 중복 제거한다. 유닛 7행·특성 2칸은 프리팹에 미리 둔다. 유닛 선택과 특성 선택은 표시 갱신이며 하단 강화 버튼만 PurchaseTraining을 요청한다.
- 기존 두루마리 Paper/Scroll_End/개폐 구조를 보존했다. TrainingUI 안에 세로 목록과 왼쪽 Scrollbar, 특성 두 칸, 독립된 현재/다음 설명 스크롤을 구성했다. 일반 상점·회복의 공용 표현 프리팹 diff 없음.
- 제목은 StageOfferText_Training의 **훈련소**. 특성 Name/Description은 기존 Core 스냅샷, 비교 수치는 CurrentValues/NextValues, 수치 문장은 TraitVisual의 rankDescriptionFormat이다. 기존 rankValueFormat은 바꾸지 않았다. 빈 상태·헤더·버튼은 StageOfferText에 추가했다.
- 현재 Task 시작 시점 파일 스냅샷과 비교해 Core·DeckCardList·CombatUnitInfo·FieldCamera·Architecture 변경 0건. 프리팹 589개 직렬화 문서, 로컬 참조 누락 0건, Canvas 0개, 위젯 9개 확인. 씬 trainingUI는 기존 source fileID를 유지하고 TrainingUI 스크립트로 연결했다.
- SSOT/SOLID/FW 확인: 규칙 계산 없음, ViewGroup 표현 형식과 Buffer 값 사용, 조립은 Factory, 선택은 모델, 화면은 표시·입력 전달. 기존 UI 서비스와 UIInputBinding, 부모/자식 UIId 수명 사용. 훈련소 배치 수정에 다른 상점의 프리팹을 수정할 필요가 없다.
- 사용자 직접 실행 요청에 따라 Unity 6000.0.73f1에서 스크립트 재컴파일·도메인 리로드 후 Play 진입을 확인했다. 마지막 실행의 오류/예외 로그 없음. **컴파일 미확인**이던 작성 단계에서 이 Editor의 컴파일·진입 확인까지 갱신한 것이며 플랫폼 빌드 결과를 뜻하지 않는다.
- 실제 PlayFromBoot NonCombat / Stage_Enhancement / Loadout 1 / Node 2로 진입했다. 1920×1080 Game 설정에서 제목·두루마리·두 특성 칸·유닛 4행·골드·버튼 표시, 다른 유닛 클릭 시 초상화/이름/테두리 갱신, 미획득 상태의 강화 비활성, 떠난다 → 두루마리 닫힘 → 맵 복귀를 확인했다. 확인 뒤 재생은 종료했다. 기존 EditorPrefs 설정은 바꾸지 않았다.
- 실제 화면: [Unity 캡처](../screenshots/2026-11-19-training-ui/training-unity-1920x1080.png). Game 내부 설정은 Full HD이며 PNG는 에디터 창 1502×998 캡처다. 가짜 표시 데이터나 생성 이미지를 게임 화면으로 사용하지 않았다.
- 프리팹을 작성하는 동안만 사용한 Editor 작성기와 생성한 빈 폴더는 적용 후 제거했다. 테스트 코드·MSBuild·자동 EditMode·커밋·push 없음.

### 남은 검증과 Core 의존성

- 현재 개발 시작 데이터의 네 유닛이 모두 Lv.1이라 획득 특성이 없다. 특성 아이콘/현재·다음 수치 문장, 실제 강화 성공/실패·구매 후 표시, 최대 단계 및 5~7명 목록의 스크롤 이동은 이번 재생에서 확인하지 못했다. 이 상태를 통과로 보고하지 않는다.
- 후보에서 빠진 획득 특성은 표시를 유지하고 훈련 불가로 비활성화한다. 최대 단계라는 정확한 사유는 Core 전달 문서 §72.1의 공개 데이터가 있어야 연결할 수 있다. View에 최대 등급을 복제하지 않는다.
- 사용자가 강화 가능한 특성을 가진 Run에서 위 항목과 재화 부족을 확인하고, SO 변경에 대한 기존 DataBaseAssetTests 교차 검증을 Unity에서 확인한다. 다른 해상도·플랫폼 빌드 및 일반 상점/회복 전체 재생 회귀는 미확인이다.
- UI 작업자 레이어 이미지가 도착하면 TrainingUI 내부의 공용 역할 Sprite를 교체한다. 이번 스크린샷은 사용자 배치 검토 지점이며 사용자 인수 완료를 의미하지 않는다.


### 사용자 화면 피드백: 상단 유닛 이미지 확대 — 2026-11-19

- 요청: 특성 위의 선택 유닛 이미지가 시안보다 너무 작다.
- TrainingUI.prefab의 SelectedUnitPortrait를 90×90에서 210×210으로 확대했다. 원본 Sprite와 Preserve Aspect를 유지한다.
- 상단 행의 높이를 확보하고 이름·특성 헤더·특성 카드·효과 비교 영역의 간격을 조정했다. 카드 안의 제목 줄 높이와 선택 테두리도 새 크기에 맞췄다.
- 이번 피드백 반영 diff는 프리팹 RectTransform 21개뿐이다. 객체 ID·스크립트·참조·SO·Core·입력/구매 동작 변경 없음. 로컬 참조 누락 0건 확인.
- Unity PlayFromBoot NonCombat/Stage_Enhancement 재진입 후 확대된 이미지, 이름과 카드 사이 간격, 미획득 글, 하단 버튼이 두루마리 안에 표시됨을 확인했다. 화면을 재생 상태로 남겨 사용자가 바로 검토할 수 있게 했다.
- 새 캡처: [상단 이미지 확대 결과](../screenshots/2026-11-19-training-ui/training-portrait-enlarged.png). Game 설정 Full HD, 에디터 전체 창 캡처.
- C# 변경 없음. 별도 컴파일 미확인, Test·MSBuild 미실행. 이전 기록의 강화 성공/최대 단계·긴 설명 실재생 미확인 항목은 그대로 남는다.


### 사용자 화면 피드백: 이름·특성 안내 공통 배경 — 2026-11-19

- 예시의 상단 배경 띠 누락을 보완했다. TrainingUI/…/ScrollContentFrame/SelectedUnitHeaderBackground 하나로 선택 유닛 이름과 강화할 특성 선택 문구를 묶는다.
- 기존 TestIconUI Sprite를 Sliced로 재사용하고 두 TMP 글자색을 밝은 크림색으로 바꿨다. 배경은 초상화·글보다 먼저 그린다. Raycast Target은 끄고 Maskable을 유지한다.
- 독립 화면이나 입력 기능을 추가하지 않는 내부 장식 Image다. C#·Core·SO·씬 연결·다른 프리팹 변경 없음. 기존 참조 ID 유지, 로컬 참조 누락 0건.
- Unity의 실제 훈련소에서 배경·글자 대비·초상화 앞쪽 표시를 확인하고 [스크린샷](../screenshots/2026-11-19-training-ui/training-header-background.png)을 저장했다. 확인 뒤 재생은 종료했다.
- C# 변경 없음. 별도 컴파일 미확인, Test·MSBuild 미실행. 앞선 강화 결과/최대 단계 검증 대기는 그대로다.


### 사용자 피드백: 효과 비교·강화 비용 표시 계획 — 2026-11-19

1. 현재·다음 설명을 같은 TraitVisual rankDescriptionFormat으로 만든다. 빈 문단을 없애고 한 번의 줄바꿈만 사용한다. 강화 값은 TrainingChoiceSnapshot, 유지되는 설정은 게시된 OwnedCharacterStatsSnapshot.TraitSettings에서 읽는다. Core·다른 화면의 설명 문장은 바꾸지 않는다.
2. 현재 설명은 기존 색을 유지한다. 다음 설명의 변경된 값만 초록/빨강으로 표시한다. 수치가 클수록 좋은지의 표현 방향은 View SO에 두며, 추적 사격 체력 기준은 낮을수록 좋은 방향이다. 같은 값은 색을 바꾸지 않는다.
3. 비교 영역의 양쪽 본문·헤더에 배경을 추가하고, 현재/다음 등급 배지를 각각 제목 왼쪽 같은 위치에 둔다. 두 배지는 상단과 같은 짙은 프레임 Sprite를 재사용한다.
4. 강화 비용과 골드 아이콘을 강화 버튼 내부 오른쪽에 배치한다. 보유 골드는 기존 자리를 유지한다. 구매 완료/선택 없음에는 비용 영역을 숨긴다.
5. 실제 Unity 표시를 캡처해 확인한다. Test·MSBuild·Core 수정·다른 작업자 영역 수정 없음. 사용자 승인 범위 안에서 단독 구현한다.


### 효과 비교·강화 비용 구현 결과와 검증 보류 — 2026-11-19

- 사용자 후속 지시: 전투 후 레벨업·특성 선택으로 첨부 화면을 만들었다고 확인했다. 이번에는 구현까지만 마치고 특성 보유 상태의 검증은 나중에 하기로 했다. 위 계획 5의 전체 화면 검증/캡처는 이 지시로 보류한다.
- 현재·다음 효과 모두 TraitVisual.rankDescriptionFormat 한 문장을 사용한다. 22개 훈련 특성 SO에 전체 문장을 작성하고 기존 일반 Description은 유지했다. Amount/SecondAmount/효과 여부는 CurrentValues·NextValues, 반경·지속 횟수 등은 Buffer의 TraitSettings를 읽는다. 문단 간 빈 줄은 한 번의 줄바꿈으로 정리한다.
- 다음 값이 현재 값과 다를 때만 초록(#287A35)/빨강(#B6342A)으로 표시한다. 현재 값과 바뀌지 않은 값은 기존 TMP 색이다. 수치의 유리한 방향은 View SO rankAmountHigherIsBetter/rankSecondAmountHigherIsBetter이며 추적 사격의 대상 체력 기준은 낮아지는 것을 유리하게 표시한다. 효과 면제/사망 방지 여부는 적용될 때 유리한 표시다. Core 강화 계산은 호출하거나 복제하지 않는다.
- 훈련소가 단독 진입해도 게시값을 받을 수 있도록 기존 ICharacterStatsRequestSink를 Factory에서 주입했다. Pending이면 갱신을 요청하고 상세 설명과 구매를 보류하며, 게시 후 기존 NeedsRefresh로 갱신한다. 선택·구매/결과 수명은 기존 구조를 유지한다.
- CurrentEffectBackground/NextEffectBackground, 헤더 배경과 CurrentRankBackground/NextRankBackground를 TrainingUI 내부에 추가했다. 등급은 양쪽 제목 왼쪽이며 I·II·III 모두 같은 위치를 사용한다. 짙은 배지 Sprite는 상단 이름 배경과 같은 TestIconUI다. 특성 카드 높이를 조정해 비교 본문 영역을 늘렸다.
- 강화 버튼 안 UpgradeCost에 기존 GoldIcon Sprite와 PriceText를 배치했다. 가격 왼쪽이 골드 아이콘이다. 선택 없음/구매 완료 시 비용 영역을 숨긴다. 장식 Image·TMP의 Raycast Target은 꺼서 기존 버튼 입력을 유지한다.
- 정적 확인: 프리팹 직렬화 문서 625개, 중복 ID 0, 로컬 참조 누락 0. git diff --check 통과. 이번 시작 시점 파일과 비교해 Core·DeckCardList·CombatUnitInfo·FieldCamera·Architecture 변경 0. 기존 사용자 변경을 되돌리지 않았다. Test 코드·MSBuild·자동 EditMode·커밋·push 없음.
- Unity 확인 범위: C# 반영 후 Editor 재컴파일/Play 진입, Lv.1·미획득 상태 훈련소의 비교 배경·배지 위치 확인. 첫 확인에서 특성 이름 영역의 높이가 부족한 것을 찾아 기존 70 높이로 보정했다. 이 마지막 높이 보정과 실제 특성 보유 상태의 전체 문장·수치 색상·비용·구매 결과는 화면 재검증 전이다. 플랫폼 빌드/전체 회귀는 컴파일 미확인이다.
- 확인에 사용한 Play From Boot/값 덮어쓰기를 다시 끄고 시작 구간을 원래 NonCombat으로 복구했으며 재생을 종료했다. 전투 화면의 배치가 이 도구 조작으로 진행되지 않아 특성 보유 상태까지 도달하지 못했다. 그 원인을 확정하거나 다른 전투 코드를 수정하지 않았다.
- 다음 사용자 확인: 도발의 단일 줄바꿈과 피해 감소 0→10, 일점 포격의 같은 문장과 70→80, II→III 배지 왼쪽 정렬, 변경 값의 색상, 골드 아이콘/가격과 강화 버튼 클릭, 긴 설명 스크롤. SO의 기존 DataBaseAssetTests 교차 확인은 사용자 Unity 확인 항목으로 남긴다.

### 사용자 피드백: 설명 왼쪽 잘림·비용 배경·강화 수치 대비 — 2026-11-19

- 범위: 현재/강화 후 설명의 왼쪽 잘림, 강화 버튼의 가격 뒤 장식 배경 제거, 좋아지는 값의 초록색을 진하게 조정한다. 단일 표현 보정 단계로 진행한다.
- 원인: 설명 TMP RectTransform은 고정 폭 545인데 부모 ScrollRect/Viewport는 폭 530이다. 중앙 정렬된 텍스트 영역이 마스크 양쪽으로 7.5씩 넘어가고 TMP 안쪽 여백도 0이었다.
- 구현 계획: 두 설명은 부모 폭을 따라 가로로 늘어나게 하고 좌우 TMP 여백 12를 둔다. ContentSizeFitter의 세로 Preferred Size, 마스크와 스크롤/문구 초기화는 유지한다. UpgradeCost의 장식 Image와 그 전용 CanvasRenderer만 제거하고 비용 컨테이너·아이콘·가격·표시 수명은 유지한다. BetterColor를 #287A35에서 #145522로 바꾸고 현재 값/나빠지는 값의 색·SO 문장·규칙 값은 유지한다.
- UI 규약: 기존 UIBase 등록·UIInputBinding·부모/Policy·Factory/Global 서비스 조립에는 변경이 없다. 표현 변경은 TrainingUI 프리팹과 훈련소 설명 포맷터 안에 한정한다. Core·다른 상점·공용 폰트/머티리얼은 수정하지 않는다.
- 진행 상태: 구현·정적 검수 완료. 컴파일 미확인, Unity 재생 확인 미실행. 시험 코드·MSBuild·커밋·push 없음.
- 확인 결과: 설명 두 칸의 가로 앵커는 0~1, 가로 sizeDelta는 0으로 설정했다. 폭 530 viewport 안에서 TMP 좌우 여백 12를 제외한 문장 폭은 506이다. 세로 Preferred Size·ScrollRect와 현재/다음 설명의 초기화 코드는 그대로다.
- UpgradeCost 컨테이너는 유지하고 참조되지 않는 장식 Image/CanvasRenderer 두 컴포넌트만 제거했다. GoldIcon·PriceText·강화 버튼·표시 여부 참조는 변경하지 않았다.
- 프리팹 직렬화 문서는 625→623개, 기존 문서 변경은 5개(두 RectTransform·두 TMP·비용 컨테이너 컴포넌트 목록)다. ID 중복·로컬 참조 누락 0, 해당 요소를 덮는 씬 오버라이드 없음. 두 구현 파일의 git diff --check 통과. 설명 포맷터 변경은 BetterColor 한 줄뿐이다.
- 사용자 Unity 확인: 같은 특성을 다시 선택해 첫 글자 잘림 해소, 긴 설명의 세로 스크롤, 골드 아이콘/가격만 보이는 강화 버튼, 다음 등급 변경 수치의 진한 초록색을 확인한다.

### 사용자 후속 피드백: 강화 수치의 초록색 구분 강화 — 2026-11-19

- 짙은 #145522가 일반 글자색과 잘 구분되지 않는다는 화면 피드백에 따라, 좋아지는 값만 더 선명한 #007A1F와 TMP 굵게(`<b>`)를 함께 적용했다. 현재 값·변화 없는 값·빨간색 표시는 유지한다.
- 변경 범위는 TrainingRankDescription의 초록색과 강조 태그뿐이다. Core·SO·프리팹·공용 폰트/머티리얼·등록/입력 경로 변경 없음. 컴파일 미확인, 실제 Unity 표시 미확인. 시험·MSBuild·커밋·push 없음.
