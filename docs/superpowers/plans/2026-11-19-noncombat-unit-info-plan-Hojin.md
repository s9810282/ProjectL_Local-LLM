# 비전투 보유 유닛 인포 Implementation Plan

> **For agentic workers:** superpowers:executing-plans로 사용자가 지정한 단독 구현을 진행한다. 사용자 지시가 시험·커밋·위임 기본 절차보다 우선한다.

**Goal:** 훈련소 보유 유닛 목록과 특성 선택에서 정확한 보유 유닛 상세를 열고 기존 덱 편집·출전 인포를 복구한다. 전투 종료 보상, 상단 메인 초상화, 훈련소 상단 선택 초상화의 인포는 최신 사용자 요청으로 제외한다.
**Architecture:** NonCombatUnitInfoUI를 StageSelect에 한 벌 등록한다. 덱 편집·출전은 기존 DeckSlotInfoUI를 사용한다. 기존 상세 표시 위젯을 재사용하고 OwnedId로 기존 공개 읽기 전용 Deck.Read() 스냅샷을 조회한다. 각 화면의 UIWidgetBase 인포 버튼은 대상/화면 수명만 전달한다.
**Tech Stack:** Unity 6000.0.73f1, uGUI, 기존 FW/UI/Input 계약.
**Spec:** ../specs/2026-11-19-noncombat-unit-info-design-Hojin.md

## Global Constraints
- 최신 승인: 훈련소 보유 목록·특성 획득 인포 유지. 전투 종료 보상·상단 메인 초상화·훈련소 상단 선택 초상화 인포 제외. 덱 편집/출전 인포 복구, 가능한 실제 Unity 스크린샷.
- Core, DeckCardList, CombatUnitInfo, FieldCamera, Architecture 변경 없음. 시험 작성/실행·MSBuild·커밋·push 없음.
- 현재 작업 디렉터리와 기획자 디자인 보존. 새 파일은 .meta 동반. 이 Phase 완료 후 보고/정지.
- 미보유 고용소/로비 후보는 Core 미리보기 제공 전 보류 (§76 요청 유지).

## Review Focus
- 같은 CharacterKey의 다른 OwnedId: 클릭한 개체의 성장값 표시.
- 최대 강화/골드 부족: i 조회와 구매 가능 여부 독립.
- 상세 중 원래 UI 입력/ESC: 전용 입력 Layer와 차단판, 상세 먼저 닫기, 포커스 복원.
- 화면 Hide/모델 교체/씬 전환: 이전 대상과 입력 독점 해제.
- 전투 보상에 이번 작업의 인포 의존성/프리팹 인스턴스가 남지 않아야 한다.

### Task 1: 공용 상세창/입력 수명
Files: UISystem/Screens/Global/NonCombatUnitInfoUI.cs, OwnedUnitInfoButton.cs (+meta), UIIDs.cs; InputSystem/View/UnitInfoInputRouter.cs (+meta), Factory/Runtime/Global/GlobalSystemFactory.cs, GlobalSystemGroup.cs, Input/PlayerInputActions.inputactions.
Interfaces: OwnedUnitInfoButton.Bind(NonCombatUnitInfoUI), Render(CharacterInstanceId,bool); NonCombatUnitInfoUI.Show(OwnedUnitInfoButton), Forget(OwnedUnitInfoButton). IUnitInfoCloseRequests.Bind/Unbind(IUnitInfoCloseReceiver).
- [x] 기존 Deck.Read 공개 계약/보상 갱신 순서를 확인한다.
- [x] 공용 UI는 Parent None / Parallel / ID49, close와 기존 Stats/Experience/Abilities/Ranges로 표시한다. 앞쪽 Canvas/차단판, 선택 복원, 원본 비활성/로스터 변경 취소를 구현한다.
- [x] UnitInfo 전용 입력 Layer/Close(ESC)를 기존 Factory/Global Context로 조립한다. 새 PopupInputSession이나 루트 서비스 재노출은 없다.
- [x] 공용 상세 프리팹을 기존 SlotInfoPannel 디자인에서 만들고 새 ID/스크립트를 연결한다.

### Task 2: 보유 유닛 화면 연결
Files: TrainingScreenModel.cs, TrainingSelectionCard.cs, TrainingUI.cs, TrainingPopupModelBuilder.cs; StageOfferPopupModel.cs, TraitGrowthPopupModelBuilder.cs, StageOfferLayoutView.cs; MainCharactorUI.cs, GlobalUIPresentation.cs; CombatEndUI.cs, CombatRewardSlot.cs.
- [x] 훈련소 행/선택 초상화와 성장 초상화에 OwnedId를 전달한다. UI는 직접 규칙을 계산하지 않는다.
- [x] 인포 버튼 수명은 표시 여부/제출 대기와 연결하되 강화 가능 여부와 분리한다.
- [x] 공용 UI의 명시적 씬 참조로 화면 버튼을 바인딩한다. Stage 메인 초상화는 GlobalUIPresentation의 해제 가능한 연결로 제공한다.
- [x] 승리 보상 참가자 CharacterId로 연결하고 보상/화면 종료에 해제한다.

### Task 3: 프리팹/씬과 정적 확인
Files: TrainingUI.prefab, TraitGrowthUI.prefab, GlobalUICanvas.prefab, CombatEnd 프리팹/씬, 신규 NonCombatUnitInfoUI.prefab, StageSelect.unity, Combat.unity.
- [x] 기존 i 디자인으로 명확한 이름/참조의 버튼을 추가한다. 원래 선택 버튼과 분리하고 Raycast를 확인한다.
- [x] 씬별 상세 한 벌, 앞쪽 표시 순서, 모든 직렬화 참조/OwnedId/해제 경로를 검사한다.
- [x] git diff --check 및 변경 범위 대조. 보호 파일/기존 사용자 변경 보존.

### Task 4: 실제 Unity 확인과 보고
- [x] 연결 도구/Editor 상태를 확인하고 실제 화면에서 훈련소 인포를 연다. 가능하면 성장/Stage 메인/승리 보상도 확인한다.
- [x] 스크린샷을 저장해 사용자에게 제시한다. 실행 불가/미도달 화면은 미확인으로 구분한다.
- [x] SSOT·SOLID·FW·기능 독립성과 컴파일 관찰 결과를 기록하고 Phase A 종료 보고한다.

## 실행 기록

아래 Phase A의 보상 포함 기록은 당시 구현 이력이다. 최종 범위·연결은 문서 상단과 마지막 후속 수정 기록이 우선한다.
- 2026-11-19: 사용자 답변으로 Phase A와 승리 보상 범위 승인. 단독 실행/현재 checkout 유지. 스크린샷 확인 추가 승인.
- 기존 ReadOwned는 전투 중 BattleActive이므로 승리 보상은 기존 CombatCardInfoUI와 동일하게 공개 Deck.Read()의 보유 기준 스냅샷을 사용한다. 규칙 복제 없이 상세 경로도 이 공개 조회로 통일한다.

### Phase A 구현 및 관찰 결과 (2026-11-19)

- 코드·프리팹 연결 완료. 새 `OwnedUnitInfoButton.prefab`을 훈련소 7개 행/선택 초상화, 특성 선택 초상화, StageSelect 메인, 승리 보상 슬롯에서 중첩 재사용한다. `NonCombatUnitInfoUI.prefab`은 StageSelect/Combat에 각각 1개이며 Canvas 80 / Expand 1920×1080 / 전체 Raycast 차단판을 가진다. 기존 DeckSlotInfoUI와 UIId를 공유하지 않는다.
- 상세 조회는 동일 OwnedId의 공개 `Deck.Read()` 결과만 사용한다. 훈련소 선택/강화·보상 처리 로직을 호출하지 않는다. 특성 선택은 Offer.OwnedId, 보상은 CharacterRewardReceipt.CharacterId를 전달한다.
- 생성·등록: GlobalSystemFactory가 UnitInfoInputRouter를 생성해 Global 내부 Builder에 IUnitInfoCloseRequests로 등록한다. GlobalSystemGroup이 보관하며 Root에는 Global Group만 노출한다. NonCombatUnitInfoUI는 Global Context를 통해 조회한다. 서비스 구조를 실행 중 재등록하지 않는다.
- 수명: UIBase / Parent None / Parallel / UIId49. 버튼은 UIWidgetBase이며 UIInputBinding 입력만 사용한다. 화면·대상 변경과 씬 종료에 상세 및 입력 독점을 해제하고 이전 포커스를 복원한다. 별도 PopupInputSession은 만들지 않는다.
- 실행에서 발견한 첫 열기 초기화 오류를 수정했다. 특성 Reset 전에 입력 위젯을 Prepare하며, 재실행에서 NRE 없이 열렸다. 아이콘 미등록 특성은 Image를 끄고 프레임·등급·설명을 유지한다. 긴 이름과 특성 제목은 새 상세 프리팹 영역 안으로 보정했다.
- 기존 LoadingPresentationTests의 TestGlobal에 새 서비스 인터페이스 속성 1줄만 추가해 컴파일 불일치를 맞췄다. 시험 내용/검증/실행은 변경하지 않았고 새 테스트·도우미·MSBuild는 사용하지 않았다.

#### 실제 Unity 관찰

- 사용자 요청 범위에서 Unity 6000.0.73f1의 Ctrl+R 재컴파일·재생을 수행했다. 최종 코드 적용 후 Editor 로그에서 Csc/후처리 완료와 ExitCode 0, Mono assembly reload 및 실제 NonCombat 훈련소 진입을 확인했다. 최종 재생 시작부터 종료까지 새 Exception/error CS 로그 없음. 외부 빌드·플레이어 빌드 성공을 의미하지 않는다.
- Full HD (1920×1080) Game view에서 훈련소 소울이터/웨이드 인포가 각각 해당 이름·능력치·특성·범위를 표시했다. 닫은 뒤 에블린 선택과 200G가 유지됐다. 상세가 열린 상태에서 뒤쪽 떠난다 버튼 위치를 클릭해도 훈련소가 닫히지 않았다.
- 선택 초상화 인포 → 에블린 상세, 훈련소 종료 후 StageSelect 상단 메인 인포 → 에블린 상세를 확인했다. 상세를 열어둔 상태에서 Play 종료도 새 예외 없이 끝났다.
- 임시 Play From Boot 및 GameBootstrap 덮어쓰기를 원래 OFF로 복원했다. 원본 프리팹 모드와 씬을 저장하지 않았다.
- **미확인:** 특성 선택·승리 보상에서의 실제 클릭, 동일 종류 복수 보유 ID, 레벨업 후 값, 해상도별 표시, 일반 씬/Run 전환의 상세 해제. ESC 도구 입력은 상세뿐 아니라 기존 설정 열기에서도 반응하지 않아 원인을 단정하지 않았고 실제 키보드 확인이 필요하다. 닫기 버튼은 반복 정상 확인.

#### 스크린샷

- ../screenshots/2026-11-19-noncombat-info-training.png — 훈련소 인포 버튼 위치
- ../screenshots/2026-11-19-noncombat-info-wade.png — 목록에서 웨이드 상세
- ../screenshots/2026-11-19-noncombat-info-souleater.png — 긴 이름 및 미등록 특성 아이콘 처리
- ../screenshots/2026-11-19-noncombat-info-main.png — StageSelect 메인 상세

#### 최종 정적 검수

- 변경한 6개 프리팹 및 2개 씬의 로컬 fileID 중복·끊어진 로컬 참조 0. 씬별 상세 인스턴스 1개. 새 C#/프리팹은 .meta 동반. Core·DeckCardList·CombatUnitInfo·FieldCamera·Architecture 편집 없음. 작업 시작 원본 및 마지막 쓰기와 대조해 동시 변경 덮어쓰기 없음.
- git diff --check는 TrainingUI의 작업 시작 전부터 있던 공백 5줄만 보고했다(14560, 14687, 14688, 14697, 14834). 해당 기존 내용을 보존했다. 새 파일의 끝 공백은 정리했다.
- SSOT: 능력치는 Core 공개 스냅샷, 외형은 View DB, 버튼 디자인은 중첩 공용 프리팹. SOLID: 입력/모델 대상/공용 표시/Factory 조립 분리, 기존 UI 계약으로 확장. FW: 같은 Builder 중복 등록 및 하위 서비스 루트 재노출 없음. 기능 독립성: 각 화면은 OwnedId 전달과 표시 수명만 추가하고 Core 규칙·전투 HUD를 변경하지 않는다.
- **Phase A 구현 완료, 위 실행 미확인 항목을 사용자 확인으로 인계한다.** 고용 전 용병과 로비 후보의 Phase B는 Core 미리보기 제공 전 보류한다. 커밋·push·외부 전달 없음.

## 후속 수정 — 전투 보상 제외 및 덱 인포 복구 (2026-11-19)

사용자 정정: 전투 종료의 보상 UI에는 인포를 넣지 않는다. 특성 획득 화면 연결은 유지하고, 덱 편집/출전의 기존 인포가 열리도록 수정한다.

1. 이전 Phase A에서 추가한 CombatRewardSlot/CombatEndUI/CharactorReward/Combat 씬의 인포 연결만 제거한다. 공용 상세에서 보상 전용 의존성도 제거한다.
2. 덱 인포 입력 → DeckSlotInfoUI.Open 경로와 프리팹 조상을 대조한다. DeckEditUI/Panel 아래 상세 정렬 Canvas의 m_IsActive=0 때문에 자식 활성화가 화면에 반영되지 않는 것을 확인했다. 부모 Canvas는 유지 활성, 실제 상세창의 개폐는 기존 UISystem이 소유하도록 프리팹 상태를 보정한다.
3. Unity에서 덱 편집/출전 인포 실제 클릭과 닫기를 확인하고 캡처한다. Core 및 전투 HUD는 변경하지 않는다. 시험 작성·MSBuild·커밋·push 없음.

### 후속 구현·실행 결과

- 덱 원인: DeckEditUI의 상세창 부모 Canvas(GameObject 136077317713513261)가 비활성 상태였다. DeckSlotInfoUI.Open은 자식 상세창만 활성화하므로 버튼 입력이 있어도 표시되지 않았다. 프리팹의 부모 m_IsActive 한 줄만 0 → 1로 수정했다. 기존 입력/상세 UIId/디자인/정렬 순서와 UISystem의 자식 개폐 수명은 그대로다.
- 전투 보상: 이전 Phase A에서 추가한 CombatRewardSlot/CombatEndUI/CharactorReward/Combat 씬의 인포 변경만 제거했다. 해당 네 파일은 Phase A 작업 시작 시점 내용과 일치하며 기존 사용자 변경은 보존했다. 공용 상세의 rewardUI 필드·검증·바인딩도 제거했다. NonCombatUnitInfoUI는 StageSelect 1개, Combat 0개다. 특성 획득·훈련소·StageSelect 메인 연결은 유지한다.
- 실제 Unity: 수정 전 일반 덱 편집의 Heavy 인포 무표시를 재현했다. 수정 후 Full HD Game view에서 편성 웨이드의 인포 → 웨이드 상세 → 닫기, 대기 목록으로 내린 소울이터의 인포 → 소울이터 상세 → 닫기를 확인했다. 덱을 닫고 전투 노드에 이동하여 출전 모드가 열린 뒤 세인 인포 → 세인 상세 → 닫기 후 출전 모드 복귀도 확인했다. 인포 조회만으로 출전/교체가 실행되지 않았다.
- Unity Refresh/assembly reload와 재생 진입을 관찰했고 마지막 재생 시작~종료 Editor.log 구간에 새 Exception/error CS가 없었다. 외부 빌드 컴파일 미확인, Test Runner/MSBuild 미실행. 전투 종료 보상 제거는 씬/프리팹/코드 정적 확인이며 실제 전투 완료 화면까지 재생한 것은 아니다. 특성 획득 실제 클릭·ESC·다른 해상도는 이전 미확인 항목으로 유지한다.
- 검증 종료 뒤 Play From Boot 및 GameBootstrap 덮어쓰기를 모두 원래 OFF로 복원했다. Boot 씬의 기존 편집 레이아웃으로 복귀했고 씬 저장은 하지 않았다.
- 정적 검수: 이번 확인 대상 DeckEditUI/NonCombatUnitInfoUI/CharactorReward 프리팹과 StageSelect/Combat 씬은 로컬 fileID 중복 및 끊어진 참조 0. 마지막 쓰기와 파일 내용 일치. git diff --check는 기존 TrainingUI 공백 5줄만 보고했다. Core·DeckCardList·CombatUnitInfo·FieldCamera·Architecture 수정 없음. 덱 UI의 한 벌 등록과 UISystem 개폐 계약을 유지하며 전투 보상 의존성을 제거해 기능 경계를 좁혔다.
- 캡처: ../screenshots/2026-11-19-deck-info-fixed.png (일반 덱 편집 웨이드 상세), ../screenshots/2026-11-19-departure-info-buttons.png (출전 모드), ../screenshots/2026-11-19-departure-info-fixed.png (출전 화면에서 연 세인 상세).
- 후속 요청 구현 완료. 커밋·push 없음.

## 후속 정정 — 상단 메인 초상화 인포 제거 (2026-11-19)

사용자는 앞선 제거 요청에 StageSelect 메인 초상화도 포함됐음을 재확인했다. 이를 유지한 이전 해석을 정정한다. GlobalUICanvas의 메인 인포 인스턴스, MainCharactorUI의 전용 입력·표시, GlobalUIPresentation의 연결 계약과 NonCombatUnitInfoUI/StageSelect의 메인 연결만 제거한다. 덱 편집·출전, 훈련소, 특성 획득의 인포는 유지한다. Core 변경 없음.

추가 사용자 요청: 훈련소 상단 선택 초상화의 SelectedUnitInfoButton도 제거한다. 왼쪽 보유 유닛 목록의 i 버튼은 유지한다. 상단 전용 selectedUnitInfo 참조·입력·SelectedUnitId 전달을 함께 정리한다.

### 초상화 제거 실행 기록

- GlobalUICanvas의 MainUnitInfoButton 인스턴스와 MainCharactorUI의 필드/표시/연결 수명, GlobalUIPresentation.BindStageMainInfo, NonCombatUnitInfoUI의 메인 lease·옵션 및 StageSelect의 해당 override를 제거했다. 관련 세 기존 파일은 이 기능 추가 직전 내용과 동일하며 다른 사용자 수정은 보존했다.
- TrainingUI의 SelectedUnitInfoButton 인스턴스·참조·Bind/Render/입력 갱신/검증과 상단 전용 SelectedUnitId 전달을 제거했다. 왼쪽 보유 목록 7개 인포와 특성 선택 연결은 유지한다.
- 전용 식별자(BindStageMainInfo, bindStageMain, MainUnitInfoButton, MainInfoLease, selectedUnitInfo, SelectedUnitInfoButton, SelectedUnitId)가 Assets의 코드·씬·프리팹에 남아 있지 않음을 검색으로 확인했다. 변경 프리팹/씬의 로컬 fileID 중복·끊어진 참조 0. 각 파일 마지막 쓰기와 대조해 동시 변경 덮어쓰기 없음. UIBase/UISystem 계약·기존 등록 단위는 유지하고 사용하지 않는 Global→상세 의존성을 제거했다. Core 및 보호 영역 수정 없음.
- Unity Ctrl+R 확인 시 도구가 시간 초과됐고 이후 Unity AX 연결도 응답하지 않아 실행 확인을 종료했다. 이번 제거 결과의 새 스크린샷·재생 및 컴파일 미확인. 임시 Play From Boot/덮어쓰기 설정은 변경하지 않았다. Test Runner·MSBuild·커밋·push 없음.

## 후속 보정 — 비전투 상세 배치·뒤로가기 중첩 (2026-11-19)

사용자 첨부 화면을 덱 상세 프리팹과 대조했다. 덱 상세의 기준 영역은 ScrollPanelPresentation(1840×1020) + 정렬 Canvas 여백(80×60) = 1920×1080인데, 새 비전투 상세는 2000×1120 / scale 0.9였다. 고정 좌표 자식에 비해 배경만 늘어나 능력치·프레임 정렬이 어긋났다. background_2 이미지 자체에 뒤로가기 그림이 있으며 별도 CloseButton Image가 중첩된다.

- NonCombatUnitInfoUI 프리팹 내용 영역을 1920×1080 / scale 1로 통일한다. CanvasScaler Expand로 화면 크기에 맞춰 배경과 자식이 함께 축소된다.
- 중복 버튼 그림은 투명한 Raycast hit area로 바꾸고 배경의 오른쪽 위 뒤로가기 영역에 맞춘다. Button/UIInputBinding/UISystem 닫기 경로를 유지한다.
- 기존 DeckSlotInfoUI·Core·다른 화면 등록은 수정하지 않는다. 이름 줄 맞춤과 긴 이름 영역은 유지한다.
- 정적 참조 확인 후 실제 Unity 훈련소 상세 열기·닫기와 캡처를 시도한다. 시험 코드·MSBuild 없음.

### 배치 보정 결과

- NonCombatUnitInfoUI의 UnitInfoContent를 1920×1080 / scale 1로 보정했다. 고정 좌표 내용과 background_2가 덱 상세와 같은 기준을 사용한다.
- CloseButton을 내용 루트의 오른쪽 위로 옮겼고 자식 CloseHitArea는 투명 Image, Raycast Target 유지, 120×104 클릭 영역으로 구성했다. 배경에 그려진 화살표만 보이며 기존 UIInputBinding/UISystem 닫기 수명을 유지한다. 불필요한 비활성 좌우 버튼 navigation 참조도 제거했다.
- 실제 Unity Full HD(1920×1080) Game view에서 훈련소 에블린 인포 열기 → 정렬/단일 뒤로가기 확인 → 뒤로가기 클릭 → 훈련소 복귀를 확인했다. 증강/특성 선택도 같은 공용 프리팹을 사용하며 연결 변경은 없지만 해당 획득 경로의 실제 클릭은 이번에 재현하지 않았다.
- 캡처: ../screenshots/2026-11-19-noncombat-info-layout-fixed.png. 임시 Play From Boot/덮어쓰기는 모두 OFF로 복원하고 재생을 종료했다. 씬 저장 없음.
- 이번 재생 시작~종료 Editor.log의 새 Exception/error CS 0. C# 수정 없음, 별도 컴파일 미확인. 로컬 fileID 중복·끊어진 참조 0, 프리팹 diff --check 오류 0. 원본 SlotInfoPannel 및 DeckEditUI는 조사 시작 내용과 동일하다.
- UIBase/ID49/Parallel/입력 독점/서비스 조립은 변경하지 않았다. 표현 크기와 닫기 hit area만 수정하여 Core·다른 화면 동작에 영향이 없도록 범위를 제한했다. 커밋·push 없음.
