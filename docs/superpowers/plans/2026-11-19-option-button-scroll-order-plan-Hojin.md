# 설정 버튼을 두루마리 뒤로 정렬 — Hojin (2026-11-19)

## 요청·설계

사용자 요청: 스테이지 덱 편집 화면의 Global 톱니바퀴 버튼을 두루마리 뒤에 표시한다.

현재 GlobalUICanvas/OptionCanvas는 Override Sorting, Order 99이고 그 아래 Option 한 객체에 Button·OptionUI와 설정 패널이 함께 있다. StageSelectCanvas는 51이다. Canvas 순서만 낮추면 설정창과 입력 차단판까지 낮아지므로 개폐 수명에서 정렬을 함께 관리한다.

- 닫힌 OptionCanvas 기본 순서는 50: StageSelect 두루마리(51) 뒤이며, 로비 Canvas(2)·기본 전투 Canvas(6)보다 앞이다. 기존 전역 HUD/설정/확인창 계층은 재배치하지 않는다.
- OptionUI에 전용 Canvas를 명시적으로 연결한다. Open 시 원래 순서를 저장하고 기존 설정 순서 99로 올린다. Hide/비활성화/열기 실패 정리에서 한 번 복구한다. 반복 Hide는 이미 복구한 순서를 덮어쓰지 않는다.
- 표시 범위: 스테이지 팝업이 펼쳐져 있으면 종이와 전체 화면 Dim/raycast가 설정 버튼 위에 온다. 설정창을 열면 패널과 OptionInputBlocker는 함께 기존 순서 99를 쓴다. ESC·설정 저장/취소·입력 독점·오디오/시간 정지 동작은 유지한다.
- OptionUI는 기존 UIId.Setting, Parallel, 루트 UI 등록이다. 새 Canvas·UIId·서비스·이벤트 구독은 만들지 않는다. 등록 전제조건을 명시적으로 검증하고 UISystem 개폐 경로를 유지한다.
- SSOT/SOLID/독립성: 닫힌 순서는 프리팹 Canvas, 열린 순서는 OptionUI 직렬화 설정이 소유한다. 정렬 저장·복구는 같은 UI 수명에 둔다. Factory 생성/등록·Global Group Export·루트 조회·입력 경로를 변경하지 않는다(FW-001/002/003/008/009 기존 계약 유지). Core·FieldCamera·Architecture·DeckCardList·CombatUnitInfo는 수정하지 않는다.

## 단일 Phase

1. GlobalUICanvas 프리팹에서 OptionCanvas 기본 정렬을 50으로 하고 OptionUI에 Canvas/열린 순서 99를 연결한다.
2. OptionUI의 기존 Open/Hide에서 순서를 저장·적용·복구한다. 입력 차단판은 동일 Canvas를 사용한다.
3. 참조·정렬·반복 해제·변경 범위를 정적으로 검수하고 보고한다. 시험 코드·MSBuild·커밋·push 없음.

상태: 구현·정적 검수 완료. 컴파일 미확인, Unity 재생 미확인.

## 결과·남은 확인

- 프리팹에서 바뀐 객체는 OptionCanvas의 Canvas와 OptionUI 두 개뿐이다. 계층·위치·버튼·PanelCanvas·로딩 Canvas는 그대로이며, ID 중복과 로컬 참조 누락은 없다.
- Boot가 해당 GlobalUICanvas 원본을 생성하며 다른 씬의 OptionCanvas 정렬 오버라이드는 없다. StageSelectPanel 자체에는 전체 화면 Graphic이 없어 팝업을 닫은 뒤의 버튼 입력을 새로 가리지 않는다. 팝업이 열리면 기존 두루마리의 Dim이 그 위에서 입력을 받는다.
- OptionUI는 열린 순서를 적용하기 전에 원래 순서와 복구 여부를 저장한다. Hide 진입 초기에 복구해 하위 설정 취소가 실패해도 정렬 복구가 뒤로 밀리지 않게 했다. Open 실패의 catch, OnDisable, OnDestroy도 기존 Hide 경로를 이용한다. 반복 Hide는 복구 여부가 해제돼 순서를 다시 쓰지 않는다.
- 대상 두 구현 파일의 git diff --check 통과. C# 실행·컴파일·Unity 화면 확인 결과는 아니다.
- 사용자 확인: 재생을 종료한 뒤 Boot부터 다시 시작한다. 맵에서 톱니바퀴 열기/닫기, 덱·회복/상점·훈련소 두루마리 위로 버튼이 나오지 않는지, 팝업을 닫은 뒤 다시 클릭되는지, ESC로 설정창을 열고 닫았을 때 기존 표시·입력 차단이 유지되는지 확인한다. 로비·전투의 설정 열기/닫기도 확인 항목이다.
