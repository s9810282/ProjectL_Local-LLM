# UI 규약 검사 후속 수정 계획

- 작성자: 호진 작업 지원(Codex)
- 갱신일: 2026-11-19
- 승인: 같은 대화에서 검사 결과 네 가지 수정 요청. Core·DeckCardList·CombatUnitInfo 수정 금지.
- 실행: Codex 단독, 한 Phase로 네 항목을 수정하고 보고한다. 커밋·push하지 않는다.

## 설계와 범위

1. `DeckEditUI`와 `StageOfferScreenUI`의 명시적 Hide 및 상위 오브젝트 비활성화가 같은 닫힘 정리를 사용한다. 열림 사실은 기존 `_isOpen` 하나이며 닫힘 알림은 실제 전환 때만 발생한다. UI 알림 안에서는 UISystem·입력 Layer를 호출하지 않고 기존 PopupViewScope가 다음 Tick에 입력을 반환한다. `DeckCombatConfirmUI`의 포커스 정리도 비활성화 훅으로 통일한다.
2. 덱 열기 버튼은 기존 UIInputBinding을 유지하고 이후 연결만 `IDeckEditOpenReceiver.RequestOpen()`으로 바꾼다. `IDeckEditDisplay.BindOpenRequest`의 인수는 해당 인터페이스가 된다. Controller가 구현하고, 해제 시 null을 연결한다. Core 덱 호출은 변경하지 않는다.
3. `DeckEditUI.prefab`의 빈 필수 연결을 현재 저장된 StageSelect 씬의 DeckEditUI 하위 구성에서 복구한다. 기존 프리팹 GUID와 남아 있는 오브젝트 ID를 유지하고, 씬 파일·다른 프리팹의 디자인은 변경하지 않는다. 이 프리팹은 공통 Canvas와 등록 부모 UIId.StageSelect 아래에서 쓰는 자식 화면이다.
4. `UI-lifecycle.md`의 DeckButtonUI 수명, DeckCardList Policy 및 현재 화면·위젯 설명을 실제 코드와 맞추고 이번 닫힘·입력 계약을 기록한다. 해당 전투 스크립트는 읽기만 한다.

## Task

- [x] 닫힘 처리: StageOfferScreenUI·DeckEditUI·DeckCombatConfirmUI의 정상 닫기, 부모 비활성화, 중복 닫기, 알림 중 재열림 경로를 대조하고 수정한다.
- [x] 열기 계약: IDeckEditOpenReceiver(.cs/.meta)를 추가하고 IDeckEditDisplay·DeckEditUI·DeckEditPopupController를 같은 서명으로 변경한다.
- [x] 프리팹: 필요한 계층·슬롯·버튼·상세창·확인창·스크롤 연결을 복구하고 로컬 참조, GUID, 컴포넌트 타입, 기존 ID 보존을 정적으로 확인한다.
- [x] 문서·검수: UI-lifecycle 및 본 실행 기록을 갱신하고 변경 범위와 diff를 확인한다.

## 원칙 검토

- SSOT: 열림 상태, 입력 Layer, 덱 데이터 원본을 추가하지 않는다. 프리팹 복구의 디자인 출처는 현재 씬이다.
- SOLID: 화면은 표시·알림, Controller는 열기 판단, Scope는 입력 수명, 기존 Factory는 조립을 유지한다. 새 열기 인터페이스는 한 메서드만 가진다. UIBase의 비활성화 훅 및 기존 표시 계약을 유지한다.
- FW: ID·부모·Policy 및 서비스 등록은 변경하지 않는다. UISystem은 GlobalSystemFactory의 내부 Builder → GlobalSystemGroup → RunTimeSystemFactory의 Global Context → 소비자 경로를 유지한다. UI 알림 중 UI 서비스 재진입은 추가하지 않는다.
- 변경 독립성: Core, 전투 덱/유닛 정보 구현 및 그 조립 파일은 수정하지 않는다.

## 검증 제한과 사용자 확인

새 시험·시험 도우미를 작성하지 않고 MSBuild·EditMode·Play를 실행하지 않는다. 컴파일 미확인.

사용자 Unity 확인 항목: 일반/출전 덱 열기·닫기, 확인창 취소 후 포커스, 회복·상점·증강 열기와 닫기, 열린 팝업의 상위 Canvas 비활성화 뒤 닫힘·입력 반환, 복구 프리팹을 공통 Canvas/StageSelect 부모에 연결했을 때 필수 참조 오류가 없는지.

## 실행 기록

- 시작: 기존 작업 변경을 확인했다. StageSelect 씬은 복구 출처로만 읽고 저장하지 않는다.
- 닫힘: 두 화면의 Hide·OnUIHidden을 ClosePresentation으로 모았다. 실제 열림 때만 false 알림을 보내고, 알림 중 재열린 경우 finally가 새 표시를 숨기지 않는 기존 보호를 유지했다. DeckEditUI의 명시적 Hide만 기존 상세창 닫기 요청을 먼저 수행하며, 비활성화 훅은 자식 비활성화에 맡겨 UI 서비스 재진입을 만들지 않는다. 확인창은 OnUIHidden에서 이전 선택을 복원하거나 꺼진 선택을 비운다.
- 입력: UIInputBinding → DeckEditUI → IDeckEditOpenReceiver → DeckEditPopupController. 기존 열기 판단·입력 Scope·덱 서비스 호출은 유지한다. 전체 Assets C# 검색에서 변경 전 BindOpenRequest(Action) 및 호출자가 남지 않았고 시험 코드 변경은 필요하지 않았다.
- 프리팹 복구: 현재 씬의 덱 하위 198개 직렬화 레코드(직접 GameObject 39개, 중첩 프리팹 인스턴스 14개)를 가져왔다. 로컬 ID 중복·누락 0, 알 수 없는 GUID 0, 필수 참조 타입 일치, 루트 Transform 1개, 허용된 상세 정렬 Canvas 1개를 확인했다. 씬 구성과의 차이는 기존 프리팹 ID로 매핑한 것과 루트의 외부 부모를 0으로 분리한 것뿐이다.
- 결정: 원본의 ScrollContentFrame은 전투 상세창 에셋을 참조하는 오래된 중첩 인스턴스였으므로 현재 씬의 독립 Frame 구성을 반영했다. Frame Transform ID를 포함한 기존 직렬화 ID 21개와 에셋 GUID는 유지했고, 불필요해진 PrefabInstance 연결 레코드 하나만 교체했다. 다른 에셋 파일은 삭제하거나 수정하지 않았다.
- 문서: DeckButtonUI의 일반 씬 수명, DeckCardList의 Parallel 정책, 공용 카드 상세·튜토리얼·반복 위젯의 등록 설명, 닫힘 알림 및 열기 수신 계약, 복구 프리팹 배치 조건을 UI-lifecycle에 기록했다.
- 검수: 변경 파일 diff 공백 검사, 새 .meta GUID 유일성, 필수 참조/로컬 ID/컴포넌트 타입, 원본 씬·프리팹 GUID 보존을 정적으로 확인했다. Core·DeckCardList·CombatUnitInfo·CombatSceneDisplayFactory는 이 작업에서 수정하지 않았다. 기존 [StageSelect 정리 계획](2026-11-09-stage-select-refactor-plan-Hojin.md)의 N-37·N-39 관련 UI 수정에 해당하며 SR-d 전체 완료를 뜻하지 않는다.
- 상태: 승인된 네 항목 반영 및 정적 검수 완료. 컴파일 미확인, Unity 임포트·재생·해상도별 표시 확인 대기. 새 시험·MSBuild·EditMode·Play·커밋·push 없음.
