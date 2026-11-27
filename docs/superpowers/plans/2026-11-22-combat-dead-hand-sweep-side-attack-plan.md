# 죽음의 손 쓸기 방향별 공격 클립 Task 계획

- 작성: 2026-11-22
- 설계: [쓸기 방향 공격 설계](../specs/2026-11-21-combat-dead-hand-sweep-side-attack-design.md) SS1~SS6
- 결정: Q-SS1~Q-SS6 모두 A(2026-11-22 사용자 "권장안대로 계획").
  - 고정 칸 둘, 빈 방향은 공격 칸, 시작 기준 좌우 공유
  - 레베카 공격 칸에도 Right 클립
  - `_Left` = Core Left
  - 좌우 클립 이벤트는 Claude가 YAML로 찍음
- 상태: **2판으로 바뀜(2026-11-22 사용자 "모든 CombatUnitAnimationSO에 쓸기 방향별 공격 넣은건 에반데요" → "특수 줄로 바꾸기") — §6.**
  - 1판(§1~§5, 클립 묶음 고정 칸 둘)은 SS-a~SS-c까지 구현·검토(약 9.4, 낮음 다섯 반영)한 뒤 걷었다.
  - 2판은 특수 줄 조건 `SweepLeft`·`SweepRight`이고 구현을 마쳤다. 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Unity 확인 Uc 대기.
  - §1의 TP 가운데 TP-1~TP-9는 2판이 대신하고, TP-10~TP-13(에셋 값)은 그대로다.
- 진행 규칙(CLAUDE.md):
  - Phase마다 멈추고 보고한다.
  - 새 시험을 쓰지 않는다. 전투 View라 MSBuild도 돌리지 않는다. 보고에는 "컴파일 미확인"을 적는다.
  - 검토 에이전트는 묶음 끝(SS-c)에 한 번 돌린다.

## 0. 착수 전 확인(SS-0, 2026-11-22 완료)

- **고칠 파일 9개 모두 작업 트리에서 깨끗하다**(`git status` 빈 결과, HEAD `38b5b1ffb`). 코드 8개와 묶음 에셋 1개다.
- **작성자:** 고칠 줄은 모두 Droute·Claude 줄이다. 다른 작업자 줄은 없고, 공유도 없다.
  - DB: `CombatUnitAnimationSO.cs:15-96`·`CombatUnitAnimationData.cs` 전체·`CombatUnitAnimationRules.cs:30-96`·`CombatPresentationCueRules.cs:302-345`
  - View: `CombatAttackShape.cs:24-150`·`CombatUnitPresentationWindow.cs:304-321`·`CombatAttackStart.cs:85-240`·`CombatSceneEventPresenter.cs:204-207`
- **시험 참조 0.** `Assets/Tests`에서 `AttackFor`·`TryGetAttackClip`·`CombatAttackShape`·`CombatUnitAnimationData`·`CombatSpecialAttackKey`를 단어로 찾으면 0건이다.
- **SS-c의 커밋 조건:**
  - 사용자가 만든 클립 셋(`Gravedigger_Attack_Hand_Left`·`_Right`·`Gravedigger_Idle_Hand_Hidden` + `.meta`)은 아직 커밋 전(`??`)이다. 컨트롤러 가중치 수정(11-21)도 커밋 전이다.
  - 묶음 에셋이 새 클립 GUID를 가리키므로, SS-c 에셋은 이 파일들과 한 커밋이어야 한다(§4).

## 1. 계획에서 정한 것(TP, 사용자 확인 대상)

| 번호 | 정한 것 | 이유 |
|---|---|---|
| TP-1 | 칸 이름은 `sweepLeftAttack`·`sweepRightAttack`이다. SO에서 `motionStartDelay` 바로 뒤에 두고, 머리말은 "죽음의 손 쓸기 방향별 공격 — 비우면 공격 칸"이다. 앞 단계를 받는다(`allowsPre: true`) | 공격 칸과 같은 동작이고, 시작 기준 바로 아래에 있어야 "이 기준을 같이 쓴다"가 보인다 |
| TP-2 | 값은 `CombatUnitAnimationData.SweepLeft`·`SweepRight`(`CombatClipAttackData`, 없으면 null)다. 검사가 칸마다 돌 수 있게 internal 읽기로 둔다 | 방향은 둘뿐이라 목록·사전을 두지 않는다(Q-SS1 A) |
| TP-3 | "방향 칸이 있는데 공격 칸이 없음" 규칙은 값 생성자 한 곳에만 둔다(`ArgumentException`). SO는 지금처럼 `ArgumentException`을 에셋 이름 붙인 `Invalid`로 바꿔 낸다 | 특수 줄은 같은 규칙이 SO와 생성자 두 곳에 있다(`CombatUnitAnimationSO.cs:84`, `CombatUnitAnimationData.cs:97`). 새 규칙은 사본을 만들지 않는다 |
| TP-4 | `AttackFor(specialKey, sweepSide, out special)`의 방향 갈래는 Left → `SweepLeft`, Right → `SweepRight`, null → 없음이다. 정의되지 않은 값은 `ArgumentOutOfRangeException`이다. 그 방향 칸이 비면 공격 칸이다 | Core가 방향 값을 이미 검사하므로(`AttackSweepSideValidation`) 그 밖의 값은 계약 위반이다 |
| TP-5 | 2인자 `AttackFor(key, out special)`는 지운다. 창구 `TryGetAttackClip`도 기본값 없는 인자 `sweepSide`를 셋째 자리에 받는다. 부르는 곳 넷이 모두 값을 쓴다 | 고르기 입구 하나(SSOT). 기본값을 두면 방향을 빠뜨린 호출이 조용히 공격 칸으로 간다 |
| TP-6 | 공격 모양은 private 생성자 끝 선택 인자 `sweepSide = null` + 읽기 `SweepSide`를 갖는다. `Of(attack)`만 `attack.Attack.Sweep?.Side`를 넘긴다 | 다른 모양 넷은 Core에 쓸기가 없다(설계 §1.1). 호출을 바꿀 필요가 없다 |
| TP-7 | 부트 검사는 공격 칸과 같은 셋을 칸마다 부르는 내부 함수 하나다(이벤트 줄 → 큐 표식 → 공격 소리 표식). 문구의 칸 이름은 "쓸기 왼쪽 공격"·"쓸기 오른쪽 공격"이다. 공격 표시 종류 검사(`CanUseAttackClip`)는 더하지 않는다 | 방향 칸 → 공격 칸 있음(TP-3) → 공격 표시 있음·종류 맞음(지금 `:39`·`:52` 검사)으로 이미 이어진다 |
| TP-8 | 공격 소리 검사는 `FindUnitSoundError`의 공격 줄 고리를 새 internal `FindAttackSoundError(sounds, attack, attackMotion, slot)`로 꺼낸다. `FindUnitSoundError`는 그것을 부른다. 공격 칸 문구는 지금과 같다 | 칸마다 부를 때 피격·사망 줄을 두 번 보지 않는다(설계 SS5) |
| TP-9 | `CombatSceneEventPresenter.cs:206`의 앞당김 지도는 방향 null을 넘긴다. 주석은 "시작 기준은 공격 칸 하나를 좌우가 같이 씀"으로 고친다 | 시작 값의 원본이 공격 칸 하나라서다(설계 SS2) |
| TP-10 | 좌우 클립 이벤트는 `ClipStart` 0 · `ClipEvent` 0.9666667(29프레임) · `ClipEnd` 1.4666667(= `m_StopTime`)이다. 형식은 `Gravedigger_Attack.anim`의 `m_Events` 줄과 같다 | 끝 이벤트는 클립 길이 이하여야 한다(`CombatClipEvents.cs:76`). 길이와 같은 값을 쓴다 |
| TP-11 | 레베카 묶음은 다음과 같이 둔다. 블렌드·재생 배율은 지금 공격 칸 값(끔·1)과 같다 | 새 클립 44프레임 안에 손이 들어가는 동작까지 있다 |
| | - 공격 칸 본 단계 = `Gravedigger_Attack_Hand_Right`, 뒤 단계 비움(`Recovery` 뺌) | |
| | - `sweepLeftAttack` = `_Hand_Left`, `sweepRightAttack` = `_Hand_Right`, 앞·뒤 단계 없음, 이벤트 줄 비움(기본 Event1) | |
| TP-12 | `motionStartDelay`는 −0.5에서 **−0.9**로 바꿔 둔다. 값은 사용자가 Unity에서 다시 맞춘다 | 앞당김에서 밀림은 클립 시각 \|지연\|초에 시작한다. 손은 0.97초에 다 펴지므로 그 근처를 시작점으로 둔다(설계 §3) |
| TP-13 | 묶음에서 빠지는 `Gravedigger_Attack.anim`·`Gravedigger_Recovery.anim`은 지우지 않는다. 참조가 남는지만 보고한다 | CLAUDE.md "참조 없는 에셋은 삭제하지 않고 보고" |

## 2. Phase와 Task

### SS-a 값·검사 (DB, 화면 변화 없음)

| Task | 파일 | 내용 |
|---|---|---|
| Ta.1 | `DataBaseSystem/Data/View/CombatPresentation/CombatUnitAnimationSO.cs` | 칸 둘·머리말·툴팁(TP-1). `CreateData`가 같은 `try` 안에서 두 칸을 `ToData(nameof(...), allowsPre: true)`로 읽는다. 공격 칸과 같은 `motionStart`·`motionStartDelay`로 `CombatClipAttackData`를 만들어 생성자 끝에 넘긴다(TP-3). 클래스 요약에 칸 한 줄 |
| Ta.2 | `.../CombatUnitAnimationData.cs` | 생성자 끝 선택 인자 둘·읽기 둘(TP-2), 공격 칸 없는 방향 칸 거절(TP-3). `AttackFor(specialKey, sweepSide, out special)` 우선순위(특수 줄 → 방향 칸 → 공격 칸, TP-4). 2인자 판 삭제(TP-5) |
| Ta.3 | `Display/Unit/CombatUnitPresentationWindow.cs:319` | 컴파일 맞춤 한 줄: `animation.AttackFor(key, null, out special)`. 창구 서명은 SS-b에서 바꾼다 |
| Ta.4 | `.../CombatPresentationCueRules.cs` | `FindAttackSoundError` 꺼내기(TP-8). 공격 칸 문구·동작은 같다 |
| Ta.5 | `.../CombatUnitAnimationRules.cs` | `ValidateUnit`에서 공격 칸의 큐·소리 검사(`:66-72`) 뒤에, 묶음 값이 있으면 칸마다 내부 함수 `ValidateSweepAttack`을 부른다(TP-7). 이벤트 지점은 묶음이 있으면 늘 있다(`:44` 검사). 클래스 요약 한 줄 |

- **Ua(Unity, 사용자):** 컴파일, 부트 DB 생성 통과, 전투 진입·공격 화면 변화 없음.

### SS-b 고르기·재생 (View, 화면 변화 없음 — 칸이 비어 있음)

| Task | 파일 | 내용 |
|---|---|---|
| Tb.1 | `Presentation/Attack/CombatAttackShape.cs` | 생성자 끝 인자·`SweepSide` 읽기·`Of`가 `Sweep?.Side`를 넘김(TP-6). 요약 문서 한 줄 |
| Tb.2 | `Display/Unit/CombatUnitPresentationWindow.cs:310` | `TryGetAttackClip(id, key, sweepSide, out clip, out special)`(TP-5). 문서 주석 |
| Tb.3 | `Playback/Support/CombatAttackStart.cs:93`·`:129`·`:233` | 세 곳에 `shape.SweepSide`. `:232` 주석("조기 공격은 … 특수 줄 열쇠가 늘 없고")에 방향 한 줄 |
| Tb.4 | `Playback/CombatSceneEventPresenter.cs:206` | 방향 null·주석(TP-9) |

- **Ub(Unity, 사용자):** 컴파일, 화면 변화 없음.

### SS-c 에셋·문서·검토

| Task | 파일 | 내용 |
|---|---|---|
| Tc.1 | `Prefabs/Characters/New/Playerable/Gravedigger/Animation/Gravedigger_Attack_Hand_Left.anim`·`_Right.anim` | `m_Events: []` → 이벤트 셋(TP-10) |
| Tc.2 | `DataBaseSO/ViewGroup/CombatPresentation/AnimationClip/Playerable/CombatUnitAnimation_SoulEater.asset` | 공격 칸·방향 칸 둘·지연(TP-11·TP-12). 칸 YAML 모양은 `attack:` 블록과 같다(pre/main/post/events/animSpeed/blendIn·Between·Out) |
| Tc.3 | 문서 | 아래 넷 |
| | | - 설계 §9 구현 메모·머리 상태 |
| | | - 폴더 배치 안내 §2 표에 "죽음의 손 쓸기 방향별 공격 동작" 한 줄 + 머리 갱신 줄(새 파일 없음) |
| | | - 이 계획 실행 기록 |
| | | - CLAUDE.md 현재 상태 줄 |
| Tc.4 | 검토 | 새 에이전트 하나가 SS-a~SS-c 묶음을 7기준으로 본다(검토 결과는 이 계획 §5에) |

**Uc(Unity, 사용자) 확인 목록:**

1. 부트 DB 생성이 통과한다. 레베카 묶음 검사에서 좌우 클립 이벤트 셋과 공격 소리 Event1 표식을 본다.
2. 레베카 Idle은 손이 숨은 채 새 Idle 동작이 반복된다. 3.2초 뒤에 멈추지 않는다(11-21 고침 확인).
3. 마우스를 공격 방향 오른쪽에 두고 쓸면 `_Hand_Right`, 왼쪽에 두면 `_Hand_Left`가 돈다. 손이 쓸어 가는 쪽과 대상이 밀리는 쪽이 맞는지 본다(Q-SS5 — 반대면 칸 두 줄만 바꿈).
4. 손이 0.77초쯤 나와 1.40초에 사라진다. 공격 뒤 Idle로 돌아갈 때 손이 다시 보이지 않는다.
5. 밀림 시작과 손 펴짐이 맞는다. 안 맞으면 `motionStartDelay`를 조정한다(TP-12, 지금 −0.9).
6. 앞당김 경고(`[CombatPreAttackPresentationStarts] … 앞당김을 쓰지 않습니다`)가 나오지 않는다.
7. 레베카 피격 때 손이 보이지 않는다.
8. 다른 유닛의 공격은 그대로다(아킴보 화약꽃 특수 줄, 카우보이 앞당김 등).

## 3. 계획과 설계의 차이

- 없음. TP-5(2인자 판 삭제)·TP-8(소리 검사 꺼내기)은 설계 SS4·SS5를 구체화한 것이다.
- Ta.3은 SS-a를 혼자 컴파일되게 하려는 한 줄이다. 설계 §6 표의 SS-a 파일 목록에는 없었다.

## 4. 커밋 묶음(사용자) — 1판 기준, 2판은 §6.4가 대신함

| 묶음 | 파일 | 조건 |
|---|---|---|
| ① 코드 | SS-a·SS-b 코드 8개 | 한 커밋으로 넣는다(SS-a 혼자 컴파일되게 하는 Ta.3을 SS-b 최종 꼴로 바로 써서, 두 Phase를 나눠 커밋하면 SS-a만으로는 창구가 컴파일되지 않음). 새 파일·`.meta` 없음. **`CombatAttackStart.cs`에는 다른 세션(1장 보스 확성기)의 `BeginStillArea`·`AddAttackerSounds`가 섞여 있다.** 그 `AddAttackerSounds`가 새 창구 서명(`shape.SweepSide`)을 부르므로, 확성기 묶음은 ①과 같은 커밋이거나 그 뒤여야 한다(검토 L3) |
| ② 에셋 | 좌우 클립 둘 + `Idle_Hand_Hidden` + 각 `.meta`(지금 `??`), `Gravedigger.controller`(11-21 가중치), 레베카 묶음 에셋 | **①과 같은 커밋이거나 그 뒤.** 묶음 에셋의 새 칸은 ① 코드가 있어야 읽힌다. 클립 GUID는 ② 안에서 짝을 이룬다 |
| ③ 문서 | 설계·이 계획·폴더 배치 안내·CLAUDE.md 해당 줄 | 아무 때나. CLAUDE.md에는 다른 작업 줄이 섞여 있다 |

## 5. 실행 기록

### 5.1 SS-a~SS-c (2026-11-22, 사용자 "SS-c 까지 진행", 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

- **SS-a 값·검사:**
  - `CombatUnitAnimationSO`: 칸 둘과 머리말·툴팁을 더했다. `CreateData`가 같은 `try`에서 두 칸을 읽고, `AttackDataOf`가 공격 칸·방향 칸 값을 SO의 시작 기준 하나로 만든다.
  - `CombatUnitAnimationData`: 끝 선택 인자 `sweepLeft`·`sweepRight`, 읽기 `SweepLeft`·`SweepRight`를 더했다. 공격 칸 없는 방향 칸은 이 생성자에서 거절한다. `AttackFor(key, sweepSide, out special)`의 우선순위는 특수 줄 → 방향 칸 → 공격 칸이고, 정의되지 않은 방향은 예외다. 2인자 판은 지웠다.
  - `CombatPresentationCueRules.FindAttackSoundError`: `FindUnitSoundError`의 공격 줄 고리를 꺼냈다. 공격 칸 문구는 같다.
  - `CombatUnitAnimationRules.ValidateSweepAttack`: 이벤트 줄·큐 표식·공격 소리 표식을 칸마다 본다. 호출은 공격 칸 큐·소리 검사 뒤에 있다.
- **SS-b 고르기·재생:**
  - `CombatAttackShape.SweepSide`: `Of`만 `result.Sweep?.Side`를 싣는다.
  - `CombatUnitPresentationWindow.TryGetAttackClip(id, key, sweepSide, …)`: 기본값 없는 셋째 인자를 더했고 `using Contracts.Common`을 넣었다.
  - `CombatAttackStart`: `:95`·`:131`·`:266` 세 곳이 방향을 넘긴다. 조기 공격 주석도 고쳤다.
  - `CombatSceneEventPresenter.cs:207`: 앞당김 지도는 null을 넘기고, 주석을 고쳤다.
- **계획과 다른 점:** Ta.3(SS-a만 컴파일되게 하는 창구 한 줄)을 따로 쓰지 않고 SS-b의 최종 꼴로 바로 썼다. 사용자가 SS-c까지 이어 하라고 했기 때문이다. 그래서 코드는 한 커밋이다(§4 ①).
- **같은 날 다른 세션:** 1장 보스 확성기 작업이 `CombatAttackStart`에 `BeginStillArea`·`AddAttackerSounds`를 더했다. 그 호출(`:184`)도 새 서명으로 맞춰져 있었고, 손대지 않았다.
- **SS-c 에셋:**
  - `Gravedigger_Attack_Hand_Left.anim`·`_Right.anim`: `m_Events` 셋을 찍었다(0 · 0.9666667 · 1.4666667, `Gravedigger_Attack.anim`과 같은 형식).
  - `CombatUnitAnimation_SoulEater.asset`:
    - 공격 칸 본 단계 = `_Hand_Right`(GUID `a502c7cc…`), 뒤 단계를 비웠다(`Recovery` 뺌).
    - `sweepLeftAttack` = `_Hand_Left`(`9897681c…`), `sweepRightAttack` = `_Hand_Right`.
    - `motionStartDelay` −0.5 → −0.9.
  - 묶음에서 빠진 `Gravedigger_Attack.anim`(`0b13c9ef…`)·`Gravedigger_Recovery.anim`(`33561ad8…`)은 에셋·프리팹·컨트롤러·씬 어디에서도 참조가 0이다. 지우지 않았다(TP-13).
- **SS-c 문서:** 설계 머리 상태·§9 구현 메모, 폴더 배치 안내(머리 갱신 줄, §2 표 "죽음의 손 쓸기 방향별 공격 동작"), 이 기록, CLAUDE.md 현재 상태 줄.

### 5.2 묶음 끝 검토(새 에이전트 하나, 읽기만, 2026-11-22)

- 컴파일 오류 후보와 옛 서명 호출은 0이다. 부트 DB 생성은 레베카 묶음까지 통과로 본다.
  - 좌우 클립의 끝 이벤트는 클립 길이와 같다.
  - `CombatAttack_Melee` 큐가 비어 있다.
  - 공격 소리 Event1은 좌우 클립 `ClipEvent`와 맞는다.
  - 새 칸이 없는 옛 에셋은 `ToData`가 null이라 그대로다.
- 일반 재생과 앞당김 예약이 같은 방향 클립을 고르고, 시작 값은 공격 칸에서만 읽는다(같은 SO 칸이라 방향 칸 값과 같음). `AnimationSettingsOf(...).Attack`을 직접 읽는 런타임 길도 0이다.
- 7기준 점수는 약 9.4다: SSOT 9 · SOLID 9.5 · FW 10 · 독립성 9 · 캡슐화 9 · C#/Unity 9.5 · If/Tick 10. 높음·중간은 0, 낮음은 다섯이다.

| 번호 | 자리 | 내용 | 권장 | 처리 |
|---|---|---|---|---|
| L1 | `CombatUnitAnimationSO.cs:96-97` | 공격 칸 없이 방향 칸만 있고 피격·패턴 동작도 없으면, 먼저 "모두 비어 있습니다"가 나 틀린 문구가 된다 | 빈 묶음 판단에 방향 칸을 넣는다 | **반영**(§5.3) |
| L2 | `CombatUnitAnimationData.cs:24-37` | 방향 칸 값이 공격 칸과 같은 시작 기준 사본을 든다. 읽는 곳은 없고 같다는 약속은 SO만 지킨다 | 생성자에서 공격 칸과 시작 기준이 다르면 거절한다 | **반영**(§5.3) |
| L3 | 계획 §4 | 다른 세션 확성기 줄이 같은 파일에 섞여 커밋 순서 조건이 빠졌다 | §4에 적는다 | **반영**(§4 ①) |
| L4 | 계획 머리·§5 | 머리 상태와 실행 기록이 비어 있었다 | 갱신한다 | **반영**(머리·이 절) |
| L5 | `CombatUnitAnimationRules.cs:145-147` | 소리 오류 문구가 `{where}` 대신 `{unit}`이다(칸 이름은 문구 안에 있어 손해는 없음, 큐 오류와 형식만 다름) | `{where}`로 맞춘다 | **반영**(§5.3) |

### 5.3 검토 낮음 반영(2026-11-22 사용자 "권장대로 반영", 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

- **L1:** `CombatUnitAnimationSO.CreateData`의 빈 묶음 판단에 방향 칸 둘을 넣었다. 문구는 "공격·쓸기 방향·피격 클립과 패턴 동작이 모두 비어 있습니다"다. 방향 칸만 있는 묶음은 이제 값 생성자의 "공격 칸 없는 방향 칸" 문구로 멈춘다.
- **L2:** `CombatUnitAnimationData` 생성자에 `RequireSameStart`를 더했다. 방향 칸의 시작 기준(`MotionStart`·`MotionStartDelay`)이 공격 칸과 다르면 `ArgumentException`이다(SO가 에셋 이름을 붙인 `Invalid`로 바꿔 냄). 지금 SO는 같은 칸으로 두 값을 만들어서 걸리지 않는다. 속성 문서에는 "시작 값은 공격 칸 것만 읽음"을 적었다.
- **L5:** `ValidateSweepAttack`의 소리 오류 문구가 큐 오류와 같은 `{where}`(유닛 + 칸 이름)를 쓴다.
- 보이는 동작·에셋은 바뀌지 않는다. 지금 레베카 묶음은 세 규칙 어느 것에도 걸리지 않는다.

## 6. 2판 — 특수 줄 조건으로 바꿈(2026-11-22)

### 6.1 까닭

- 사용자 "모든 CombatUnitAnimationSO에 쓸기 방향별 공격 넣은건 에반데요" → "특수 줄로 바꾸기".
- 1판은 쓰는 유닛이 레베카 하나인데도 모든 클립 묶음 인스펙터에 칸 둘을 보였다.
- 1판이 A안(특수 줄)을 뺀 이유("시작 기준이 사라진다")는 틀렸다. 시작 값은 앞당김 지도가 공격 칸에서만 읽는다(설계 §1.3).

### 6.2 한 것(컴파일 미확인, 새 시험 없음, 시험 변경 없음)

- **되돌림(1판 걷기):**
  - 다음 여섯 파일은 내 변경만 있어 `git checkout HEAD`로 되돌렸다: `CombatUnitAnimationSO.cs`·`CombatUnitAnimationData.cs`·`CombatUnitAnimationRules.cs`·`CombatAttackShape.cs`·`CombatUnitPresentationWindow.cs`·`CombatSceneEventPresenter.cs`. 그 뒤 2판 변경을 다시 얹었다.
  - `CombatAttackStart.cs`는 다른 세션(1장 보스 확성기) 줄이 섞여 있어 손으로 되돌렸다. 세 곳의 셋째 인자를 빼고, 그 세션의 `AddAttackerSounds`도 2인자 꼴로 돌렸다.
  - `FindAttackSoundError` 꺼내기(`CombatPresentationCueRules.cs`)는 2판이 써서 남겼다.
- **새로 넣음:**
  - `CombatSpecialAttack.cs`
    - 조건 `SweepLeft = 3`·`SweepRight = 4`
    - 열쇠 `CombatSpecialAttackKey.Sweep(AttackSweepSide)`(정의되지 않은 방향은 예외)·`IsSweep`·`IsSweepTrigger`(판정 원본)·`ToString`
    - 줄 입력 `SweepKey`(키 칸이 None이 아니면 거절), 툴팁·요약
  - `CombatUnitAnimationRules.cs`: 부트가 쓸기 줄도 `ValidateSpecialAttack`으로 본다. 새 끝 선택 인자 `attackSounds`가 있으면 공격 소리 시점 표식을 `FindAttackSoundError`로 본다(쓸기 줄만 넘김).
  - `CombatAttackShape.cs`: `Of`가 `result.Sweep`이 있으면 `specialKey: CombatSpecialAttackKey.Sweep(Side)`를 싣는다. `SpecialKey` 문서도 고쳤다.
  - `CombatUnitAnimationSO.cs`: 특수 줄 머리말·툴팁(쓸기 줄은 공격 칸 시작 기준·소리 그대로).
  - `CombatAttackStart.cs`: 조기 공격 주석 한 줄.
- **에셋:**
  - 레베카 묶음에서 칸 둘을 지우고 특수 줄 둘을 넣었다: 조건 3 = `_Hand_Left`, 조건 4 = `_Hand_Right`, 키 칸 None, 공격 표시 비움.
  - 공격 칸 `_Hand_Right`(뒤 단계 없음)·지연 −0.9·좌우 클립 이벤트는 1판 그대로다.
- **문서:** 설계를 2판으로 다시 썼다(§1.3 바로잡기, §9 구현 메모). 폴더 배치 안내 §2 줄·이 절·CLAUDE.md 현재 상태 줄도 고쳤다.

### 6.3 확인 사실

- 창구 `TryGetAttackClip`·값 `AttackFor`·Presenter는 HEAD와 같다. 고르기 서명은 바뀌지 않았다.
- 시작 값을 읽는 곳은 `CombatPreAttackPresentationStarts`뿐이다(공격 칸, 열쇠 없음). 조기 공격은 `TryBeginDeferred`가 모양의 열쇠로 쓸기 줄 클립을 고른다.
- 공격 소리는 `_sound.UnitSoundsOf(shape.Source)`(공격 사건)라 쓸기 줄에서도 나고, 고른 클립에 시점을 맞춘다.
- `CombatSpecialAttackTrigger`를 보는 다른 곳은 둘이다: `CombatDisplayTables.RequireSpecialAttackRows`(스킬 줄만), `UnitVisualDataSO.HasSkillSpecialAttacks`(`IsSkill`). 둘 다 쓸기 줄을 건너뛴다.

### 6.4 커밋 묶음(사용자)

| 묶음 | 파일 | 조건 |
|---|---|---|
| ① 코드 | `CombatSpecialAttack.cs`·`CombatUnitAnimationRules.cs`·`CombatPresentationCueRules.cs`·`CombatUnitAnimationSO.cs`·`CombatAttackShape.cs` + `CombatAttackStart.cs`의 주석 한 줄 | 한 커밋. 새 파일 없음. `CombatAttackStart.cs`의 확성기 줄은 이제 HEAD 서명을 불러, 이 묶음과 상관없이 커밋할 수 있다 |
| ② 에셋 | 좌우 클립 둘 + `Idle_Hand_Hidden` + `Hand_Hidden`(§7 끝, 11-22) + 각 `.meta`(지금 `??`), 다시 덮어쓴 `Gravedigger_Attack`·`Gravedigger_Recovery`, `Gravedigger.controller`(11-21 가중치), 레베카 묶음 에셋, 정리 도구 `Tool/Editor/GravediggerHandClipSetup.cs` + `.meta` | ①과 같은 커밋이거나 그 뒤(묶음의 조건 3·4는 ① 코드가 있어야 읽힌다). 클립 GUID는 ② 안에서 짝을 이룬다 |
| ③ 문서 | 설계·이 계획·폴더 배치 안내·CLAUDE.md 해당 줄 | 아무 때나 |

### 6.5 Unity 확인(Uc, 사용자)

- §2 SS-c의 Uc 1~8을 그대로 본다.
- 1번(부트)은 레베카 묶음의 특수 줄 둘이 검사를 지나는지 본다(이벤트 셋·공격 소리 Event1 표식).

## 7. 손 클립을 부속으로(2026-11-22)

- 사용자가 묶음을 "본 단계 몸 = `Gravedigger_Attack` + 부속 = 손 클립"으로 바꾼 뒤 부트 예외(부속 곡선 겹침)가 났다. 원인과 고친 것은 설계 §9.3에 있다.
  - 손 클립 셋의 몸 곡선은 모두 고정값이다.
  - 새 메뉴 `묘지기 손 클립 정리`(`Tool/Editor/GravediggerHandClipSetup.cs` + `.meta`는 Unity가 만듦)를 만들었다.
  - 묶음의 뒤 단계 셋에 `Recovery`를 넣었다.
- **사용자가 할 일:**
  1. Unity 컴파일 뒤 메뉴 `ProjectL > Animation > 묘지기 손 클립 정리 (부속·Idle 레이어용)`을 실행한다.
  2. 콘솔의 클립마다 "몸 곡선 N개 지움"을 확인한다. 숨김 Idle이 0개면 Animation 창에서 그 클립을 한 번 열어 Unity가 다시 저장하게 한 뒤 다시 돌린다.
  3. 부트를 확인한다.
  4. 새 FBX `Gravedigger_Attack`(44프레임)을 다시 복사할지 정한다(설계 §9.3 남은 어긋남).
- **커밋:** 정리된 손 클립 셋과 묶음 에셋은 §6.4 ② 묶음과 같다. 새 도구 `.cs` + `.meta`는 그 묶음이나 따로 커밋한다.
- **이어서(같은 날 사용자 "새 FBX로 다시 복사"):** 메뉴를 넓혔다 — `묘지기 공격 클립 새 FBX로 맞추기 (손 정리 + Attack·Recovery 복사)`(설계 §9.4). 본체 Attack·Recovery를 새 FBX 테이크로 덮어쓰고(GUID 유지, Attack 이벤트 0 · 0.9667 · 끝, Recovery 0 · 끝), Attack의 손 리그 곡선은 지운다.
  - 사용자 할 일은 위 1~3을 새 메뉴 이름으로 한 번 하는 것이다. 콘솔에 Attack "1.4667초, 30fps", Recovery "0.6초"가 나오는지 확인한다.
  - 커밋 때 `Gravedigger_Attack.anim`·`Gravedigger_Recovery.anim`(추적 중, 덮어쓰임)도 ② 묶음에 넣는다.
- **이어서(같은 날 사용자 "메뉴 실행했고 부트 문제 없음" → "값만 맞추기", 설계 §9.5):** `Gravedigger_Attack.anim` ClipEvent 0.9667 → 0.7333초(손 등장), 정리 메뉴 상수 `AttackEventSeconds = 22/30`, 레베카 묶음 `motionStartDelay` −0.9 → −1.1(휘두름 시작 = 밀림·피격). 코드 변경 없음. Unity 재생 확인 대기 — 손 휘두름(1.10~1.20초)과 밀림 시작이 맞는지 본다.
- **이어서(같은 날 사용자 "공격 누르면 바로 피격 모션 뜨고 팔 휘두르는데?", 설계 §9.6):** 피격이 밀림보다 앞당김 지연만큼 먼저 나던 것을 고쳤다.
  - `CombatMovementPresentation.BeginStep`이 걸음 전 간격을 돌려준다.
  - 사건 Presenter가 걸음을 먼저 시작하고, 그 간격만큼 늦춘 피격을 낸다(`CombatHitStart.BeginWithSweep(…, delay, atHit)` — 조립 전체·Start 큐·숫자를 늦춤).
  - 고친 파일은 셋이고 모두 우리 줄이다. 새 파일은 없다. 컴파일 미확인, Unity 재생 확인 대기.
- **이어서(같은 날 사용자 "좌 중앙 우가 차례대로 데미지 … 한번에", 설계 §9.7):** §9.6이 피격 지연을 걸음마다 건 간격으로 잡아 첫 대상만 늦던 것을 고쳤다. 대기 칸 계약에 `RemainingGap`을 더하고(`ICombatWaitSlot`·`CombatStepPlayer`·`CombatEventWait`), `BeginStep`이 남은 간격을 돌려준다. 컴파일 미확인, Unity 재생 확인 대기.
- **이어서(같은 날 사용자 "공격 시를 제외하고는 Idle 처럼 Hand가 숨겨져있어야함" → 보인 때 "피격 받을 때, 공격 앞·뒤", 설계 §9.8):** 손은 쓸기 공격 본 단계에서만 보이게 했다. 컴파일·Unity 미확인.
  - 찾은 결함: §9.4 메뉴가 다시 복사한 `Gravedigger_Recovery`가 손을 크기 1(기본 자세)로 고정해 들고 있어, 공격 뒤 0.75초 동안 큰 손이 보였다.
  - 새 부속 클립 `Gravedigger_Hand_Hidden.anim` + `.meta`(숨김 Idle의 반복 없는 사본, GUID `63c92cfa…`).
  - 정리 도구가 Recovery의 손 리그 곡선도 지우고, 새 부속 클립도 손 클립 목록에서 맞춘다(우리 에디터 도구 한 파일).
  - 레베카 묶음: 피격 본 단계·뒤 단계 셋의 부속 = 손 숨김, 공격 칸 본 단계 부속 = `Hand_Right`.
- **사용자가 할 일(순서대로):**
  1. Unity 컴파일 뒤 메뉴 `ProjectL > Animation > 묘지기 공격 클립 새 FBX로 맞추기 (손 정리 + Attack·Recovery 복사)`를 다시 돌린다. 콘솔에 Recovery "손 리그 곡선 135개 지움"(수는 다를 수 있음)이 나오는지 본다. **먼저 재생하면 부트 DB 생성이 부속 곡선 겹침으로 멈춘다.**
  2. 부트를 확인한다.
  3. 재생에서 본다: Idle·이동 중 손 없음 / 공격 때 0.73초에 손이 나와 휘두르고 1.40초에 사라짐 / 공격 뒤(Recovery) 손 없음 / 레베카가 맞을 때 손 없음.
- **커밋:** 새 `Gravedigger_Hand_Hidden.anim` + `.meta`, 다시 덮어쓴 `Gravedigger_Recovery.anim`, 레베카 묶음 에셋, 정리 도구 `.cs`는 §6.4 ② 묶음에 함께 넣는다(묶음이 새 클립 GUID를 가리킴).
- **이어서(메뉴가 "FBX에 테이크가 없습니다: … Gravedigger_Attack"로 멈춤, 설계 §9.8 끝):** 민형님 `30fb098ec` FBX에 Attack 테이크가 없다(테이크 셋만 남음). 정리 도구가 없는 테이크는 지금 `.anim`을 그대로 정리하게 고쳤다(우리 도구 한 파일, 컴파일 미확인). 사용자 할 일은 위 1~3 그대로. 민형님께 테이크 넷이 빠진 것이 의도인지 확인할 것.
- **이어서(사용자 "공격 후에 손이 남는데"):** 원인 = 레베카 사망 때 랙돌이 같은 이름 본 `DEF-hand.L` 둘(몸 + 손 리그)에서 예외 → F1로 화면이 굳음. `CombatUnitRagdoll`(민형님 파일)이 같은 이름은 부위 본 아래의 것을 고르게 고쳤다(이름이 하나인 모델은 옛 동작 그대로, 컴파일 미확인). 민형님 메모 `handoffs/2026-11-22-gravedigger-ragdoll-fbx-minhyeong-share.md`(미전달). 커밋은 ② 묶음과 따로 해도 된다(코드 한 파일).
- **이어서(공격 직후 Idle인데 큰 손 그림자, 설계 §9.8 끝):** 민형님 새 FBX의 기본 자세가 Recovery 0프레임(손 크기 1)이 된 것이 근본 원인. `Gravedigger.prefab`에 CTRL-root 크기 0 덮어쓰기 셋(파일 ID `-8611586476166341923`, Library 산출물로 확인)을 더했다(에셋만, Unity 확인 대기). 커밋은 ② 묶음에 함께 넣는다. 그래도 보이면 그 순간 계층 창에서 `…/Hand_IK_Rig/CTRL-root`의 Scale 값을 알려 달라고 할 것.
- **Unity 확인(사용자 "손 안 보임, 확인됨"):** 공격 밖 손 숨김 확인. 남은 확인: 레베카 사망 래그돌. 커밋(② 묶음 + `Gravedigger.prefab` + `CombatUnitRagdoll.cs`)·민형님 메모 전달은 사용자.
- **이어서(2026-11-23 사용자 "밀리는 적이 피격, 밀림이 종료 된 이후 밀리지 않는 적이 피격", 설계 §9.9):** 포착됐지만 밀리지 않은 대상의 피해도 그 휩쓸기의 첫 밀림 걸음에 붙여, 밀린 대상과 같은 순간 맞게 했다. 고친 파일은 `Playback/Support/CombatSweepHits.cs`·`Playback/CombatSceneEventPresenter.cs` 둘이고 모두 우리 줄이다. 새 파일·Factory 변경은 없다. 컴파일 미확인, 새 시험 없음, Unity 재생 확인 대기 — 밀리는 적과 벽 앞 등으로 안 밀리는 적이 함께 맞는지 본다. 커밋은 ② 묶음과 따로 해도 된다(코드 두 파일).
