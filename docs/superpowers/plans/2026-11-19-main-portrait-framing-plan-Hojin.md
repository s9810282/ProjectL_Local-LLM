# 캐릭터별 메인 초상화 위치·배율 구현 — 2026-11-19

**Goal:** 에블린과 로즈의 이미지 여백 차이를 캐릭터별 위치·배율로 보정한다.
**Architecture:** 기존 View SO → IUnitVisualTableQuery → MainCharacterPortrait 표시 캐시를 사용한다.
**Tech Stack:** Unity 6000.0.73f1, uGUI, C# ScriptableObject.
**Spec:** [승인 설계](../specs/2026-11-19-main-portrait-framing-design-Hojin.md).

## 공통 제한

현재 Unity 프로젝트에서 Codex가 단독 수행한다. Core·다른 UI·기존 사용자 변경을 보존한다. 사용자 지시를 우선하여 시험 코드·MSBuild·EditMode·커밋·push·별도 worktree를 만들지 않는다. 실행·검수 기록은 이 문서에 남긴다.

## Task 1 — 외형 설정

- UnitVisualDataSO.cs에 mainPortraitOffset, mainPortraitScale과 읽기 프로퍼티·값 검증을 추가한다.
- 기존 UnitVisualTable.Validate 경로를 유지한다.
- 기대 결과: 조회 인터페이스 변경 없이 두 값을 제공하고 잘못된 값은 DB 구성 단계에서 실패한다.

## Task 2 — 표시와 에셋

- MainCharacterPortrait.cs에서 생성 시 기본 scale을 보관하고 Show의 키 캐시를 통과할 때만 위치·배율을 적용한다.
- UnitVisual_Akimbo·UnitVisual_MainCharacter·UnitVisual_Sniper.asset에 설계의 값을 명시한다.
- 기대 결과: 교체 반복 시 배율이 누적되지 않고 덱/상세 UI에는 영향을 주지 않는다.

## Task 3 — 검수와 실제 화면

- git diff --check 및 변경 범위·입력/서비스 수명·SO 소비자 자체 검수.
- Unity에서 실제 캐릭터 교체, 모자·얼굴·프레임 확인과 두 캐릭터 스크린샷 저장. 재생 종료.
- 기대 결과: 에블린은 기존 위치로 복구되고 로즈는 올린 위치를 유지한다. 별도 컴파일·자동 시험 미실행은 명시한다.

## 실행 기록

- 사전 대조: Task 1이 제공하는 Vector2/float 프로퍼티를 Task 2의 표시 캐시가 소비한다. 별도 서비스 조립 변경은 필요 없다. 구현 전 두 C#·세 SO 파일은 git 변경 없음 확인.
- Task 1 완료: View SO에 위치·배율, 기본값 (0,-30)·1과 유한수/양수 검증을 추가했다. 기존 UnitVisualTable 생성자의 data.Validate()에서 검사한다.
- Task 2 완료: MainCharacterPortrait가 최초 RectTransform scale을 보관하며 기존 동일 키 캐시 이후에만 위치·배율을 적용한다. Akimbo·MainCharacter=-30, Sniper=0, 배율 1을 명시했다. 두 설정의 런타임 소비자는 MainCharacterPortrait 한 곳임을 검색으로 확인했다.
- Task 3 완료: Unity Boot → Lobby 진입, 에블린 → 로즈 → 에블린 실제 UI 교체를 확인했다. 에블린은 이전 공통 Y=0보다 내려간 기존 배치로 돌아오며 로즈는 올라간 배치를 유지한다. 교체 복귀 시 최초 에블린 배치가 복원됐다. 캡처 후 재생을 종료하여 Boot 편집 상태로 복귀했다. 프리팹·씬·시작 설정은 이번 작업에서 수정하지 않았다.
- [에블린 실제 화면](../screenshots/2026-11-19-main-portrait-evelyn-individual.png) / [로즈 실제 화면](../screenshots/2026-11-19-main-portrait-rose-individual.png)
- 자체 검수: ViewDataBaseFactory가 UnitVisualTable을 생성하고 View 내부 builder에 Export, 기존 ViewQuery.UnitVisualTableQuery를 MainCharactorUI.GetUIData가 받아 Portrait에 주는 경로를 유지했다. 추가 서비스·UI 등록·입력·Core 변경 없음. MainCharacterPortrait 인스턴스는 MainCharactorUI에서 한 번 생성되어 기본 scale 캡처가 교체 때 반복되지 않는다.
- diff 확인: 두 C# 파일 29줄 추가, SO 3개에 각각 두 필드만 추가. git diff --check 통과. C#은 UTF-8/LF를 유지했다. 사용자 단독 작업 지시에 따라 외부 에이전트 없이 자체 검수했다.
- 확인의 한계: 이번 실제 화면 검증은 로비·기본 배율 1이다. 다른 배율·해상도·전투 씬은 실행 검증하지 않았다. 프레임 성능은 실측하지 않았다. 별도 컴파일 미확인, DataBaseAssetTests 미실행(사용자 확인 항목). MSBuild·EditMode·시험 코드·커밋·push 실행 없음.
