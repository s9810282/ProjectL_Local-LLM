# 유닛 정보 공용 프리팹 구현 계획

> 실행: superpowers:executing-plans, 사용자 지시에 따라 Codex 단독.

**Goal:** 네 진입 경로가 UnitInfoPanel.prefab 하나의 디자인을 사용한다.
**Architecture:** UIBase 화면 두 개는 기존 등록/입력 수명을 유지하고, UIWidgetBase 표시 프리팹을 중첩 공유한다.
**Tech Stack:** Unity 6000.0.73f1, uGUI, C#.
**Spec:** ../specs/2026-11-19-shared-unit-info-prefab-design-Hojin.md

## 제약
Core·전투 HUD·DeckCardList·CombatUnitInfo 변경 없음. 기존 사용자 변경 보존. 새 시험/도우미/MSBuild/커밋/push 없음. 기존 GUID와 화면 참조 fileID 유지.

## 검수 초점
- UIWidget이 독립 등록되어 UIId.None/DeckSlotInfo 중복이 생기지 않을 것.
- 공용 특성 입력 준비가 Render 전에 끝나 첫 열기에서 null 참조가 없을 것.
- 덱 좌우 넘기기는 보이고 비전투에서는 숨길 것.
- 닫은 뒤 원래 화면/선택/입력 레이어가 보존될 것.
- 배경/버튼/텍스트의 배치 override 복사본을 두 화면에 남기지 않을 것.

## Phase A: 공용 표시 원본과 기존 화면 연결
- [x] Task 1: Global/UnitInfoPanelView.cs 및 .meta. ValidateReferences(), Bind(UIBase, IUIInputReceiver, bool), Render(UnitInfoContent, ExperienceProgressSnapshot, AttackPatternSnapshot, IReadOnlyDictionary<TraitKey,int>)와 CloseButton을 제공한다. 기존 4개 표시 위젯을 재사용한다.
- [x] Task 2: DeckSlotInfoUI/NonCombatUnitInfoUI 직렬화 표시 참조를 panelView 하나로 교체한다. 데이터 조회와 개폐/포커스 경로를 유지한다.
- [x] Task 3: InfoPanel/UnitInfoPanel.prefab/.meta를 공용 원본으로 만들고 기존 SlotInfoPannel/NonCombatUnitInfoUI를 얇은 중첩 호스트로 전환한다. DeckEdit에 남은 예전 내부 레이아웃 override를 제거한다.
- [x] Task 4: YAML 내부/외부 참조와 UI 등록 중복·원본 재사용을 정적 검사한다. Unity에서 훈련소/덱/출전 상세와 닫기·넘기기를 확인하고 캡처한다. 실제 미도달은 미확인으로 기록한다.
- [x] Task 5: SSOT/SOLID/FW/독립성 검수·실행 기록과 수정 위치를 보고하고 멈춘다.

## 실행 기록
- Task 1~3: UnitInfoPanelView와 UnitInfoPanel.prefab을 추가했다. 두 등록 화면의 중복 직렬화 필드를 panelView 하나로 교체했고 기존 프리팹 GUID/화면 fileID를 유지했다. DeckEdit의 예전 내부 레이아웃 override 45개를 제거했다.
- 공용 원본 271 YAML 객체, 덱 호스트 6개, 비전투 호스트 11개. 양쪽 중첩 instance는 같은 GUID를 참조하며 레이아웃 override는 없다. 로컬 fileID 중복·끊어진 참조 0.
- 사용자 지시를 우선해 현 checkout에서 단독 실행한다. 시험 코드·MSBuild·커밋·자동 리뷰 subagent는 사용하지 않는다. 기존 단계별 기록은 이번 계획에 유지한다.

### Phase A 검증·리뷰 완료 (2026-11-19)
- Unity 에디터에서 새 스크립트 컴파일/도메인 재로드 후 실제 재생했다. 훈련소의 소울이터(임시)·웨이드 상세 열기/닫기, 긴 이름, 비전투 좌우 버튼 숨김을 확인했다.
- 일반 덱 상세 웨이드 → 다음 세인 → 이전 웨이드 전환과 상세 닫기/덱 복귀를 확인했다. 전투 노드 이동 후 출전 덱에서도 상세 열기/닫기와 출전 버튼 유지가 정상 동작했다. 실제 전투 출전은 실행하지 않았다.
- 증강/특성 획득 경로는 같은 NonCombatUnitInfoUI·공용 원본을 사용하는 연결을 확인했다. 전투 후 실제 획득 이벤트는 이번 재생에서 재현하지 않았으므로 미확인이다. 특성이 여러 개인 상태의 스크롤도 이번에는 재확인하지 않았다.
- 재생 구간 Editor.log에서 Exception/error CS/Error 항목 0. 별도 MSBuild·빌드·시험은 실행하지 않았다. Unity 재생은 종료했고 Play From Boot 및 이 PC의 Bootstrap 덮어쓰기를 원래 OFF로 복구했다.
- 정적 최종 검사: 공용 원본/두 호스트/DeckEdit의 중복 fileID·끊어진 로컬 참조 0, 두 호스트의 같은 공용 원본 연결 및 중첩 참조 확인, 레이아웃 override 0. git diff --check 및 신규 파일 공백 검사 완료.
- SSOT: 이미지·텍스트·표시 참조는 UnitInfoPanel.prefab 하나. 두 UIBase는 기존 UIId/부모/닫기 수명 유지, UnitInfoPanelView는 UIWidgetBase로 등록 제외. 입력은 UIInputBinding/IUIInputReceiver, 필수 참조는 표시 전 검사. SO 이름·설명·Core 수치는 기존 소스 그대로.
- SOLID/FW/독립성: 표시와 화면 수명을 분리했고 서비스/Factory/Group 계약 변경 없이 명시적 데이터와 참조로 조립한다. 공용 디자인 수정에 Core나 각 화면의 조회/닫기 기능 변경이 필요 없다. Core·FieldCamera·Architecture·DeckCardList·CombatUnitInfo는 이번 변경 대상에 없다.
- 디자인 수정 위치: Assets/ProjectL/Prefabs/UI/InfoPanel/UnitInfoPanel.prefab. 기존 SlotInfoPannel/NonCombatUnitInfoUI는 화면 연결용 호스트이므로 내부 디자인을 별도로 override하지 않는다.

### 실제 Unity 캡처
- [훈련소 상세](../screenshots/2026-11-19-shared-unit-info-training.png)
- [일반 덱 상세](../screenshots/2026-11-19-shared-unit-info-deck.png)
- [출전 상세](../screenshots/2026-11-19-shared-unit-info-departure.png)
