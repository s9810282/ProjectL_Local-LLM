# 전투 View 전용 클립 모델 재생을 하나로 — Task 계획

- 날짜: 2026-11-26
- 설계: [clip-sampling-design](../specs/2026-11-26-combat-view-clip-sampling-design.md) CM1~CM6
- 결정: **Q-CM1 A·Q-CM2 A**(2026-11-26 사용자 "권장안대로 진행"). 설계에서 정한 것 P1~P5 그대로.
- 진행 규칙: Phase가 끝나면 멈추고 보고한다. View 작업이라 새 시험을 쓰지 않고, 전투 View라 MSBuild도 돌리지 않는다(컴파일 미확인으로 보고). 커밋·push는 사용자.

## 1. Phase와 Task

### CM-a 코드

| Task | 내용 | 파일 |
|---|---|---|
| T1 | 공용 정적 부품. `PrepareModel(GameObject clipRoot)`(자기 Animator 찾기·없으면 붙이기, 컨트롤러 비움·루트 모션 끔·`AlwaysAnimate`·켬)과 `Sample(Animator, AnimationClip, float)`(null 검사 뒤 `SampleAnimation`) | 새 `Presentation/Pieces/CombatClipSampling.cs`(+ `.meta`) |
| T2 | 꼬리: `[RequireComponent(typeof(Animator))]`를 걷는다. Animator는 처음 쓸 때 공용 부품으로 준비한다(TP-1). `Sample()` 세 줄을 공용 `Sample`로, remarks를 고친다 | `Display/Map/FieldTailBossTail.cs` |
| T3 | 확성기: T2와 같다 | `Display/Map/FieldStage1BossSpeaker.cs` |
| T4 | 기둥: `ClipRootOf`가 고른 클립 루트로 `PrepareModel`을 불러 Animator를 돌려준다(고르는 규칙 그대로). `Prepare`·`Sample`의 `SampleAnimation` 두 줄을 공용 `Sample`로, remarks를 고친다 | `Presentation/Environment/CombatPillarCollapsePlayer.cs` |
| T5 | 유닛 채널: 보충 찍기 세 줄을 공용 `Sample(_animator, …)`로. `SampleControllerIdle`의 GameObject 인자를 걷는다 | `Display/Unit/UnitClipChannel.cs` |
| T6 | 정적 대조: `Tool/Editor` 밖에서 `SampleAnimation`을 grep해 공용 부품 한 곳(주석 제외)만 나오는지, 바뀐 호출이 옛 호출과 같은 대상·시각인지 | — |

### CM-b 문서·공유

| Task | 내용 |
|---|---|
| T7 | 설계 CM5 문서: 폴더 안내(머리 줄 28·45, §1.1 `Presentation/Pieces/` 예, §2 줄 셋), 1장 보스 설계 SW16 "대신함" 한 줄, 기둥 계획 정정 줄에 구현 결과 |
| T8 | 공유 메모 `handoffs/2026-11-26-combat-view-clip-sampling-share.md`(현강님·천명님·민형님, 미전달) |
| T9 | 묶음 끝 검토 하나(새 에이전트, 7기준) |
| T10 | 설계 구현 메모, CLAUDE.md 현재 상태 |

## 2. 계획에서 정한 것 (확인 대상)

- **TP-1** 꼬리·확성기의 Animator는 `Bind`가 아니라 "처음 쓸 때" 준비한다(지연 읽기 속성 하나). 꼬리는 숨긴 채(`SetActive(false)`) 붙여 `Awake`가 늦고, 순서(`AddComponent` → `Bind`)에 기대지 않으려는 것이다. 준비되는 시각은 지금과 같다(`Bind`의 첫 샘플). 설계 CM2 "`Bind`에서 준비"를 이렇게 구현한다.
- **TP-2** `Sample`은 대상·클립이 null이면 `ArgumentNullException`이다. 지금 호출처는 모두 null이 아닐 때만 부른다. 시각 값은 검사하지 않는다(지금처럼 부르는 쪽이 자른다).
- **TP-3** 기둥 `ClipRootOf`는 이름 그대로 두고 GameObject 대신 Animator를 돌려준다. 클립 루트 객체는 `animator.gameObject`다.
- **TP-4** 기둥 프리팹·다른 에셋은 바꾸지 않는다(P3).

## 3. 커밋 묶음

- 코드 한 커밋: 새 `CombatClipSampling.cs` + `.meta`, 바뀐 네 파일.
- 문서는 같은 커밋이거나 그 뒤.
- 작업 트리의 다른 변경(`GameBootstrap`·Play From Boot 설정·`DevStartingArtifactPlacement` 등 다른 세션, FMOD 캐시·글꼴)은 넣지 않는다.

## 4. Unity 확인

설계 §9 목록 1~6(개발 빌드 포함). 지금 HEAD로 한 번 먼저 보면 회귀 기준이 생긴다(설계 §7).

## 5. 실행 기록

### 5.1 CM-a 코드 완료 (2026-11-26, 사용자 "권장안대로 진행", 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Unity·빌드 확인 대기)

- T1: 새 `Presentation/Pieces/CombatClipSampling.cs`(+ `.meta`, GUID `e2746bf13e0e4453bfa70932d0c43b04`). 정적 클래스, 멤버 둘(`PrepareModel`·`Sample`).
- T2·T3: 꼬리·확성기의 `[RequireComponent(typeof(Animator))]`를 걷음. 필드 `_animator`와 지연 읽기 속성 `Model`(처음 샘플할 때 `PrepareModel(gameObject)`, TP-1). `Sample()`의 호출 다섯 줄을 공용 `Sample`로 바꿈. remarks 고침.
- T4: 기둥 `ClipRootOf`가 Animator를 돌려줌(TP-3). 고르는 규칙(첫 Animator 객체, 없으면 모델 루트)은 그대로. 필드 `_animator`를 더함. `Prepare`·`Sample`의 두 줄을 공용 `Sample`로, remarks 고침.
- T5: 유닛 채널 보충 찍기 세 줄을 `CombatClipSampling.Sample(_animator, …)`로. `ResampleVisible`의 지역 변수 `target`와 `SampleControllerIdle`의 인자를 걷음. 주석 한 줄.
- T6 정적 대조
  - `Tool/Editor` 밖 코드에서 `.SampleAnimation(` 호출은 `CombatClipSampling.cs:43` 하나뿐이다.
  - 바뀐 호출 열 줄 모두 옛 호출과 같은 대상(각 부품의 `gameObject` / 기둥 클립 루트 / 유닛 Animator 객체)·같은 시각 식이다.
  - Animator 설정: 기둥 프리팹 Animator 값(루트 모션 꺼짐·`AlwaysAnimate`)과 같다. 꼬리·확성기는 컨트롤러가 없어 루트 모션·컬링 설정이 샘플에 영향이 없다.
  - 새 `using …Presentation.Pieces`로 생기는 이름 겹침 없음. Pieces의 최상위 형식 이름을 네 파일에서 대조했고, 꼬리의 `State`는 자기 중첩 열거다.
  - 고친 네 파일은 CRLF 그대로다(기둥 파일은 한때 `sed`로 LF가 됐다가 CRLF로 되돌림). 새 파일은 LF다. 바이트로 다시 셈 — 묶음 끝 검토 7의 "CRLF 46/46"과 이 줄의 한때 정정은 Git Bash `grep $'$'` 셈이 틀린 것이었다. `core.autocrlf=true`라 커밋하면 모두 LF가 된다.
  - 시험 참조 없음(`Assets/Tests`에 네 형식을 부르는 곳 0).
- 계획과 다른 점 없음.

### 5.2 CM-b 문서·공유·묶음 끝 검토 (2026-11-26, 컴파일 미확인)

- T7 문서
  - 폴더 배치 안내: 갱신 줄, 머리 줄 둘(11-21 기둥·11-23 꼬리의 "Animator 없음"), §1.1 `Pieces/`, §2 줄 둘 고침, 새 §2 줄 "View 전용 클립 모델".
  - 1장 보스 설계 SW16에 대신함 줄.
  - 기둥 계획 정정 줄에 구현 결과.
- T8 공유 메모 `handoffs/2026-11-26-combat-view-clip-sampling-share.md`(현강님·천명님·민형님, 미전달).
- T10 설계 §10 구현 메모, CLAUDE.md 현재 상태.
- T9 묶음 끝 검토(새 에이전트 하나, 읽기 전용): **컴파일 오류 후보 없음, 바뀐 호출 열 곳의 대상·시각·Animator가 생기는 프레임 모두 HEAD와 같음.** 높음 0·중간 1·낮음 6, 7기준 약 8.9.
  - 반영한 것
    - 중간 1: 꼬리 첫 샘플이 아직 꺼진 객체에 들어간다(HEAD와 같은 순서, 회귀 아님). 설계 §9 2번에 "처음 보일 때·숨겼다 다시 보일 때 자세" 확인을 더했다.
    - 낮음 2: 서명이 지키는 범위를 "Animator가 붙은 객체까지"로 좁혀 적었다(부품 주석·설계 CM1).
    - 낮음 3: 루트 모션·`AlwaysAnimate`는 지금 효과 없는 방어값이라고 주석을 고쳤다(값은 그대로).
    - 낮음 4: 이미 있던 Animator의 컨트롤러를 지운다는 것을 부품·꼬리·확성기 주석에 적었다. 경고 로그는 넣지 않았다(지금 프리팹에 Animator가 없어 해당 없음).
    - 낮음 6: 기둥 `_clipRoot` 필드를 걷고 `_animator.transform`을 쓴다(같은 객체, 동작 같음).
    - 낮음 7: 검토의 셈이 틀려(Git Bash grep), §5.1은 결국 처음 기록(새 파일 LF)이 맞았다.
  - 그대로 둔 것: 낮음 5(지연 준비 속성이 두 파일에 하나씩). 확성기는 `Bind` 전 `PlayOnce`가 가능해 지연 준비에 이득이 있고, 꼬리도 같은 꼴로 맞춰 둔다.
