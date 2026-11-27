# 유닛 정보 공용 프리팹 정리 — 2026-11-19

작성: Hojin 작업 / Codex

## 요구와 범위
사용자가 덱 편집·출전과 비전투·증강 획득의 유닛 정보 디자인을 공용 프리팹 하나로 정리하도록 요청했다. 직전 수정의 정렬·단일 뒤로가기와 각 화면의 조회·닫기 동작을 유지한다. Core·전투 HUD·DeckCardList·CombatUnitInfo는 변경하지 않는다.

## 접근과 결정
1. 화면 UIId까지 하나로 통합: 덱 상세의 DeckEdit 자식 개폐와 비전투 독립 입력 레이어를 다시 설계해야 하므로 이번 디자인 공용화에 불필요한 범위다.
2. 표시 원본 하나 + 기존 등록 화면 유지: 채택. UnitInfoPanel.prefab을 UIWidgetBase 표시 위젯으로 만들고 SlotInfoPannel/NonCombatUnitInfoUI가 같은 원본을 중첩 참조한다. 두 화면은 등록·조회·입력 수명만 소유한다. 이는 사용자의 공용 프리팹 요청을 기존 UI 계약 안에서 구현하는 Codex의 구성 선택이다.

## 구조와 계약
- UnitInfoPanelView: 닫기/좌우 Button, Stats/Experience/Abilities/Ranges 직렬화 참조의 유일 소유자. UnitInfoContent + ExperienceProgressSnapshot + AttackPatternSnapshot + 선택적 특성 등급을 렌더링한다. Core 서비스 조회·규칙 계산·독립 UI 등록을 하지 않는다.
- DeckSlotInfoUI: UIId.DeckSlotInfo / Parent DeckEdit / Parallel 유지. 기존 DeckEditCardModel을 표시값으로 변환하고 좌우 넘기기/닫기를 기존 IDeckSlotInfoReceiver로 전달한다.
- NonCombatUnitInfoUI: UIId.NonCombatUnitInfo / Parent None / Parallel 유지. 기존 공개 조회와 OwnedId·입력 레이어·포커스·원본/Run 변경 종료를 유지한다. 좌우 넘기기는 숨긴다.
- 공용 디자인은 직전 확인한 1920×1080 기준, 배경의 뒤로가기 한 개와 투명 클릭 영역, 긴 이름 영역을 사용한다. 덱 좌우 넘기기 버튼은 공용 원본에 포함하고 연결 모드로만 표시를 결정한다.
- 원본 SlotInfoPannel.prefab 및 NonCombatUnitInfoUI.prefab의 GUID/외부 컴포넌트 fileID를 보존하여 DeckEdit/StageSelect 연결을 깨지 않는다. 둘에는 복사한 이미지·텍스트 계층을 남기지 않는다.

## 규약 검수
SSOT: 공용 원본 한 곳에서 배치/리소스/표시 참조 관리. SRP: 화면 수명과 표시 분리. OCP: 동일 표시값을 소비하는 화면 구성으로 재사용. LSP: UIBase/Widget 계약 준수. ISP: 기존 IUIInputReceiver만 소비. DIP: 화면이 표시값과 명시적 참조로 위젯에 전달하며 공용 위젯은 서비스 의존성을 갖지 않는다. FW Factory/Group/서비스 등록 변경 없음. 등록 UI는 기존 씬 바인딩 한 번, UIWidget은 소유 화면 내부로 제외된다. 필수 참조는 표시 전에 예외로 검증한다.

## 검증
새 시험 코드·MSBuild·커밋·push 금지. 참조/중복 등록/공용 원본 연결을 정적 확인하고, 사용자가 허용한 Unity 재생에서 훈련소·일반 덱·출전 상세 열기/닫기 및 덱 좌우 넘기기를 확인·캡처한다. 특성 획득 실제 진입 미도달은 따로 기록한다.
