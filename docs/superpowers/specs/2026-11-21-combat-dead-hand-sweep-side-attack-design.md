# 죽음의 손 쓸기 방향별 공격 클립 설계 (2판)

- 작성: 2026-11-21, 2판 2026-11-22
- 상태: **2판 구현 완료(2026-11-22, 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Unity 확인 대기 — 구현 메모 §9).** Task 계획 [sweep-side-attack-plan](../plans/2026-11-22-combat-dead-hand-sweep-side-attack-plan.md) §6에 2판 기록이 있다.
- 요청: 사용자 "Gravedigger 유닛도 Object라는 무기가 생겼음 … 공격의 경우 DeadHand 특성에 맞춰서 밀치는 방향에 따라 공격 클립이 달라지는데 대응 방향".
- 경과:
  - 1판(11-21~22): B안(클립 묶음에 고정 칸 `sweepLeftAttack`·`sweepRightAttack`)으로 결정하고 SS-a~SS-c까지 구현했다.
  - 2판(11-22): 사용자 "모든 CombatUnitAnimationSO에 쓸기 방향별 공격 넣은건 에반데요" → "특수 줄로 바꾸기".
    - 칸 둘을 걷고, **기존 특수 공격 줄(`specialAttacks`)의 조건 종류 둘(`SweepLeft`·`SweepRight`)**로 바꿨다.
    - 1판이 A안(특수 줄)을 뺀 이유("특수 줄은 시작 기준이 없어 WithLead가 사라진다")는 틀렸다. §1.3에 바로잡았다.
- 같은 날 한 것(이 설계 밖): Idle 손 숨김 레이어 가중치 0 → 1, `Gravedigger_Idle_Hand_Hidden` 반복 켬(CLAUDE.md 현재 상태 줄). 피격은 손 작업이 필요 없다(FBX 기본 자세에서 손이 크기 0).
- 관련: [관통·죽음의 손 View 설계](2026-11-16-combat-piercing-dead-hand-view-design.md)(쓸기 재생·D2 마우스 쪽 쓸기), [특수 공격 동작 설계](2026-11-18-combat-special-attack-motion-design.md)(SA1~SA3), [클립 칸 다시 짜기 설계](2026-11-17-combat-unit-clip-slot-redesign-design.md)(CS11 시작 기준).

## 1. 지금 코드(사실)

### 1.1 쓸기 방향은 Core 사실로 온다

- 죽음의 손 공격은 일반 공격 사건 `CombatAttackEvent`다. 결과 `AttackResult.Sweep`(`AttackSweepSnapshot`)에 방향 `Side`(`AttackSweepSide.Left = 1`·`Right = 2`)가 늘 있다. 쓸기가 아닌 공격은 `Sweep`이 null이다.
- 방향은 공격 방향(`Facing`) 기준의 옆이다. 입력이 방향을 주지 않으면 Core가 Right로 정한다(`AttackSweepGeometry.ResolveSide`).
- 플레이어는 마우스 쪽으로 고른다(`CombatSweepSideChoice`). 재생은 고른 값이 아니라 Core 답을 읽는다.
- 특성 추가 공격(`ChildAttack`)과 스킬 사건 51에는 쓸기가 없다.

### 1.2 공격 클립 고르기

- 고르기 원본은 `CombatUnitAnimationData.AttackFor(specialKey, out special)` 하나다. 특수 줄이 있으면 그 줄을, 없으면 공격 칸을 쓴다.
- 열쇠는 공격 모양 `CombatAttackShape.SpecialKey`가 싣는다. 공격 사건 모양은 `Of(attack)` 하나에서 만들고, 일반 재생(`CombatAttackEventHandler`)과 앞당김 예약(`CombatPreAttackPlayback`)이 같은 함수를 부른다.
- 특수 줄의 공격 표시는 `ResolveSettings` → `PresentationFor`로 고른다. 줄이 고른 것이 없으면 유닛 자신의 공격 표시다.

### 1.3 시작 기준은 공격 칸에서만 읽는다(1판 판단 바로잡기)

- 시작 값(`StartsWithLead`·`MotionStartDelay`·`LeadHoldSeconds`)을 읽는 곳은 선행 구간 앞당김 지도 `CombatPreAttackPresentationStarts` 하나뿐이다(`:59`·`:79`·`:90`). 이 지도는 공격 사건마다 공격자의 **공격 칸** 값을 읽는다. 생성 줄 `CombatSceneEventPresenter.cs:206`이 열쇠 없이 묻기 때문이다.
- 그래서 공격 사건에 특수 줄 열쇠가 붙어도 시작 기준은 공격 칸 것이다. 동작 클립만 특수 줄의 것으로 바뀐다(`TryBeginDeferred` → `TryGetAttackClip(shape.SpecialKey)`).
- 1판 §1.3의 "특수 줄(A안)로 받으면 레베카의 WithLead −0.5가 사라진다"는 틀렸다. 특수 줄 자신이 AfterLead·0 값을 갖는 것(SA3)은 맞지만, 그 값을 읽는 곳이 없다.

### 1.4 소리

- 유닛 공격 소리는 출처 사건으로 정한다(`CombatAttackStart.SinksFor` → `_sound.UnitSoundsOf(shape.Source)`). 공격 사건이면 그 유닛의 공격 소리 줄이 나고, 고른 클립(`clip.Motion`)에 시점을 맞춘다(`ForAttack`).
- 그래서 쓸기 줄로 클립을 바꿔도 공격 소리는 그대로 난다. 특성 추가 공격(출처 = 발동 사건)은 지금처럼 소리가 없다.

### 1.5 검사

- 부트 외형 검사 `CombatUnitAnimationRules.ValidateUnit`이 특성 줄마다 `ValidateSpecialAttack`을 부른다. 이벤트 줄, 공격 표시 큐의 지점·시점 표식, 이벤트 지점 소속을 본다.
- 공격 소리 줄의 시점 표식은 공격 칸에서만 본다(`FindUnitSoundError`).

### 1.6 레베카(`UnitVisual_SoulEater`, 키 27)

- 프리팹은 `Gravedigger.prefab`, 공격 표시는 `CombatAttack_Melee`(큐 없음), 공격 소리는 Event1 줄 하나, 묶음은 `Playerable/CombatUnitAnimation_SoulEater`다.
- 새 클립 `Gravedigger_Attack_Hand_Left`·`_Right`:
  - 30fps, 1.4667초, 몸 + 손 리그
  - 손 루트 크기는 0.77초부터 커져 0.97초에 최대, 1.40초에 0
  - 좌우 손 시각이 같다

## 2. 설계(2판)

### SS1 특수 줄 조건 두 종류

- `CombatSpecialAttackTrigger`에 `SweepLeft = 3`·`SweepRight = 4`를 더한다. 줄은 지금 특수 줄과 같은 꼴이다(조건 + 동작 + 공격 표시). 키 칸(`skill`·`trait`)은 쓰지 않고 None이어야 한다.
- 클립 묶음에는 새 칸이 없다. 레베카 묶음에만 줄 둘을 넣고, 다른 묶음은 조건 드롭다운의 값만 둘 늘어난다.
- 열쇠는 `CombatSpecialAttackKey.Sweep(AttackSweepSide)`다. 종류가 방향을 담고 키 값은 0이다. 판정 원본은 `IsSweepTrigger` 한 곳이다.

### SS2 시작 기준은 공격 칸 그대로

- §1.3대로 앞당김 지도가 공격 칸 값을 읽는다. 쓸기 줄은 시작 기준을 갖지 않는다. 코드 변경은 없고 주석·툴팁만 고친다.

### SS3 공격 모양이 쓸기 줄 열쇠를 싣는다

- `CombatAttackShape.Of(attack)`가 `result.Sweep != null`이면 `CombatSpecialAttackKey.Sweep(result.Sweep.Side)`를 `SpecialKey`로 싣는다. 다른 모양은 지금과 같다.
- 방향은 Core 사실에서만 온다(SSOT). 일반 재생과 앞당김 예약이 같은 `Of`를 거친다.

### SS4 고르기는 그대로

- `AttackFor(specialKey)` 한 곳이 고르고, 줄이 없으면 공격 칸이다. 창구·공격 시작·Presenter의 서명은 바뀌지 않는다.
- 특수 줄이 겹치는 일은 없다. 공격 사건은 쓸기 열쇠만, 스킬·추가 공격은 그 열쇠만 갖는다.

### SS5 검사

- 부트는 특성 줄에 더해 쓸기 줄에도 `ValidateSpecialAttack`을 부른다.
- 쓸기 줄은 공격 사건의 소리가 그 클립 위에서 나므로, 공격 소리 줄의 시점 표식도 본다. 새 선택 인자 `attackSounds`가 공격 칸 검사에서 꺼낸 `CombatPresentationCueRules.FindAttackSoundError`를 부른다.
- 줄 입력 검사: 쓸기 줄에 키 칸 값이 있으면 거절한다. 같은 방향 두 줄은 지금의 "같은 열쇠 두 줄" 검사가 거절한다.

### SS6 에셋(레베카)

- 좌우 클립 이벤트는 `ClipStart` 0, `ClipEvent` 0.9666667(29프레임, 손이 다 펴진 때 — 확인 대상), `ClipEnd` 1.4666667이다.
- 묶음 값:
  - 공격 칸 본 단계 = `_Hand_Right`, 뒤 단계 비움(`Recovery` 뺌). 쓸기가 아닌 공격의 안전망이다.
  - 특수 줄: `SweepLeft` = `_Hand_Left`, `SweepRight` = `_Hand_Right`
  - `motionStartDelay` −0.5 → −0.9
- 왼쪽 클립을 Core `Left`(공격 방향 기준 왼쪽으로 밂)로 짝짓는다. Unity에서 확인한다.

## 3. 보이는 동작 차이

- 쓸기 줄이 없는 유닛은 지금과 같다.
- 레베카는 쓸기 방향에 따라 좌우 클립이 돈다. 시작 기준은 공격 칸의 WithLead −0.9이고, 손이 다 펴지는 0.9~0.97초에 밀림이 시작하도록 맞춘 시작점이다.

## 4. 결정

| 번호 | 1판 | 2판 |
|---|---|---|
| Q-SS1 방향 자리 | 고정 칸 둘 | **특수 줄 조건 둘**(사용자 "특수 줄로 바꾸기") |
| Q-SS2 빈 방향 | 공격 칸 | 같음(줄이 없으면 공격 칸) |
| Q-SS3 시작 기준 | 공격 칸 공유 | 같음(앞당김 지도가 공격 칸만 읽음, 코드 변경 없음) |
| Q-SS4 레베카 공격 칸 | Right 클립 | 같음 |
| Q-SS5 이름 짝 | `_Left` = Core Left | 같음 |
| Q-SS6 이벤트 | Claude YAML | 같음 |

## 5. 7기준 점검(예상)

| 기준 | 판단 |
|---|---|
| SSOT | 방향은 Core `Sweep.Side` 한 곳, 고르기는 `AttackFor` 한 곳, 시작 기준은 공격 칸 한 곳, 쓸기 판정은 `IsSweepTrigger` 한 곳이다. |
| SOLID | 새 조건은 열거 값·열쇠 만들기·줄 검사 갈래 하나씩이다(특수 줄 설계 SA5의 "새 조건 종류" 확장 길 그대로). 재생 코드는 바꾸지 않는다. |
| FW 계약 | Factory·ServiceKeys 무변경. Core 공용 열거 `AttackSweepSide` 재사용(P4). |
| 독립성 | 묶음 SO에 새 칸이 없다. 쓸기 줄이 없는 유닛은 같은 동작이다. 바뀌는 코드는 DB 넷·View 하나 + 주석 하나다. |
| 캡슐화 | 쓸기 열쇠는 열쇠 형식 안에서만 만든다(`Sweep`). |
| C#/Unity | 직렬화 꼴 무변경(열거 값만 더함). 재생 중 할당은 열쇠 값 하나(구조체)뿐이다. |
| If/Tick | 매 프레임 일 없음. |

## 6. Phase

- 2판은 한 묶음이다. 기록은 계획 §6에 있다.

## 7. 다른 작업자 줄·공유

- 바뀌는 코드는 우리 줄이다.
- `CombatAttackStart.cs`에는 다른 세션(1장 보스 확성기)의 `BeginStillArea`·`AddAttackerSounds`가 섞여 있다. 2판에서 창구 서명을 되돌려, 그 `AddAttackerSounds` 호출도 2인자 꼴로 돌렸다(1판 동안 그쪽이 맞춘 셋째 인자 `shape.SweepSide`를 뺌).
- 공유 메모는 없다.

## 8. 범위 밖

- 옛 `.anim` 넷(Idle·Attack·Hit·Recovery)을 새 FBX로 다시 복사하는 것은 따로 정한다.
- 적 유닛의 죽음의 손은 지금 없다. 생기면 그 유닛 묶음에 쓸기 줄을 넣는다.

## 9. 구현 메모

### 9.1 1판(2026-11-22, 걷음)

- 클립 묶음 칸 `sweepLeftAttack`·`sweepRightAttack`, 값 `SweepLeft`·`SweepRight`, `AttackFor(key, sweepSide, …)`, 공격 모양 `SweepSide`, 창구 셋째 인자, 공격 시작 세 곳, 부트 `ValidateSweepAttack`을 넣었다.
- 묶음 끝 검토는 약 9.4였고, 낮음 다섯을 반영했다.
- 2판에서 모두 HEAD로 되돌렸다(창구·값·Presenter·SO·규칙·모양 파일은 `git checkout`, `CombatAttackStart`는 손으로). 남은 것은 `FindAttackSoundError` 꺼내기(2판이 씀)뿐이다.

### 9.2 2판(2026-11-22, 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

- 코드:
  - `CombatSpecialAttack.cs`: 조건 `SweepLeft`·`SweepRight`, 열쇠 `Sweep(side)`·`IsSweep`·`IsSweepTrigger`·`ToString`, 줄 입력 `SweepKey`(키 칸 None 검사), 툴팁·요약
  - `CombatUnitAnimationRules.cs`: 쓸기 줄도 `ValidateSpecialAttack`, 새 선택 인자 `attackSounds`
  - `CombatPresentationCueRules.cs`: `FindAttackSoundError`(1판에서 꺼낸 것)
  - `CombatAttackShape.cs`: `Of`가 쓸기 열쇠를 실음, `SpecialKey` 문서
  - `CombatUnitAnimationSO.cs`: 특수 줄 머리말·툴팁
  - `CombatAttackStart.cs`: 조기 공격 주석 하나
- 에셋: 레베카 묶음은 칸 둘을 지우고 특수 줄 둘(조건 3·4)을 넣었다. 공격 칸·지연·좌우 클립 이벤트는 1판 그대로다.
- 묶음에서 빠진 `Gravedigger_Attack.anim`·`Gravedigger_Recovery.anim`은 참조가 0이다. 지우지 않았다.

### 9.3 손 클립을 부속으로(2026-11-22, 사용자 에셋 + 정리 도구, 컴파일·Unity 미확인)

- **사용자 의도:** "Gravedigger 본체는 Gravedigger_Attack을 쓰고, Attack의 ClipEvent에서 Hand_Left/Right가 실행되고, 그것과 싱크 맞춰 적이 피격 받고, 애니 종료 후 Recovery로 돌아온다."
- **사용자가 묶음을 바꿨다:**
  - 공격 칸 본 단계 = 옛 `Gravedigger_Attack`
  - 쓸기 줄 둘 = 본 단계 몸 `Gravedigger_Attack` + 부속 `_Hand_Left`/`_Hand_Right`
  - 공격 표시 = 새 `CombatAttack_SoulEater`(근접, 큐 없음)
- **부트 예외:** "부속 클립 Gravedigger_Attack_Hand_Left이(가) Gravedigger_Attack과(와) 같은 곡선(BaseHumanBone.m_LocalRotation.x)을 움직입니다"(부속 규칙 `RequireNoSharedCurves`).
- **원인(클립 대조로 확인):** 손 클립 셋(`_Hand_Left`·`_Hand_Right`·`Idle_Hand_Hidden`)의 몸 곡선 663개(회전·위치·크기, 몸 221경로)가 **모두 고정값**이다. 움직이는 것은 손 리그(`Hand_IK_Rig` 아래)뿐이고, Blender가 몸 기본 자세를 같이 구워 넣은 것이다.
  - 그래서 1판·2판에서 손 클립을 본 단계 몸으로 쓴 것(SS6)은 틀렸다. 몸이 공격 내내 기본 자세로 굳는다.
  - 11-21 Idle 고침(레이어 가중치 1)도 같은 이유로 몸 Idle을 기본 자세로 굳힌다. 정리 도구로 고친다.
- **고친 것:**
  - 새 에디터 메뉴 `ProjectL > Animation > 묘지기 손 클립 정리 (부속·Idle 레이어용)`(`Tool/Editor/GravediggerHandClipSetup.cs`).
    - 세 클립에서 손 리그 밖 곡선을 지운다. 지우기 전에 움직이지 않는지 보고, 하나라도 움직이면 아무것도 바꾸지 않고 멈춘다.
    - 이벤트를 비우고(부속은 이벤트 없음), 반복은 공격 손 끔·숨김 Idle 켬으로 맞춘다.
    - 원본 백업은 스크래치 `gravedigger-backup-1122`에 있다(이 PC 임시 폴더).
  - 레베카 묶음: 공격 칸과 쓸기 줄 둘의 뒤 단계에 `Gravedigger_Recovery`를 넣었다(사용자 흐름의 "종료 후 Recovery").
- **남은 어긋남:**
  - 옛 `Gravedigger_Attack.anim`(11-16 FBX, 24fps, 1.25초)과 손 클립(새 FBX, 30fps, 1.4667초)은 시간 축이 다르다. 부속은 본 단계와 같은 시각으로 처음부터 돈다.
  - 그래서 손은 0.77초에 나타나고(손 클립 안에서 그때까지 크기 0), 본 단계가 끝나는 1.25초에 뒤 단계로 넘어가면서 사라진다(원래는 1.40초까지 줄어듦).
  - "Attack의 ClipEvent(1.04초)에서 손이 시작"과는 다르다. 새 FBX에서는 `Gravedigger_Attack`도 44프레임(1.4667초)이라 손 클립과 같은 시간 축으로 보인다. 그 테이크를 다시 복사하면 손이 본체와 맞게 돈다(확인 대상, 사용자 결정).

### 9.4 본체 공격 클립을 새 FBX로(2026-11-22 사용자 "새 FBX로 다시 복사", 컴파일·Unity 미확인)

- 같은 메뉴를 넓혀 이름을 바꿨다: `ProjectL > Animation > 묘지기 공격 클립 새 FBX로 맞추기 (손 정리 + Attack·Recovery 복사)`(`GravediggerHandClipSetup.cs`). 한 번 실행으로 아래를 차례로 한다.
  1. 모두 검사한다. 하나라도 어긋나면 아무것도 바꾸지 않는다.
     - 손 클립 셋의 손 리그 밖 곡선이 고정인지
     - FBX `Gravedigger_Attack` 테이크의 몸이 움직이는지, 손 리그는 고정인지
     - 맞는 순간이 클립 안인지
  2. 손 클립 셋을 손 전용으로 만든다(§9.3).
  3. 본체 `Gravedigger_Attack`·`Gravedigger_Recovery`를 새 FBX 테이크로 덮어쓴다. 기존 복사 함수 `CharacterClipCopier.Copy`를 써서 같은 `.anim`에 쓰므로 GUID와 묶음 참조는 그대로다.
     - Attack: 손 리그 곡선(고정값)은 손 부속이 맡으므로 지운다. 이벤트는 `ClipStart` 0 · `ClipEvent` 0.9666667(29프레임, 손이 다 펴짐 — 확인 대상) · `ClipEnd` = 길이(1.4667초)다.
     - Recovery: 뒤 단계라 이벤트는 `ClipStart` 0 · `ClipEnd` = 길이(0.6초)다.
- 이렇게 하면 본체 Attack과 손 부속이 같은 44프레임 시간 축으로 끝까지 돈다. 손은 0.77초에 나와 0.97초에 다 펴지고 1.40초에 사라진 뒤 Recovery로 넘어간다. 밀림(피격)은 앞당김 지연 −0.9라 클립 0.9초쯤 시작한다.
- 피격 `Gravedigger_Hit`·몸 Idle `Gravedigger_Idle`은 다시 복사하지 않았다(옛 24fps 판 그대로, 범위 밖).
- 묶음 에셋은 바꾸지 않았다(공격 칸·쓸기 줄의 본 단계 = Attack, 뒤 단계 = Recovery, 부속 = 손).

### 9.5 클립 이벤트·피격 시각 값 맞추기(2026-11-22 사용자 "값만 맞추기", 에셋 값만, 코드 변경 없음, Unity 재생 확인 대기)

- **사용자 보고(메뉴 실행·부트 문제 없음 뒤):** "Gravedigger 공격 → ClipEvent → SweepLeft/Right 애니 실행 → SweepLeft/Right 히트 타이밍에 따로 맞춰서 피격처리가 되야하는데".
- **어긋난 곳:** 부속(손)은 본체와 같은 시각으로 처음부터 돈다. 죽음의 손의 피격은 ClipEvent가 아니라 밀림 시작(앞당김 지연)이 정한다. 지연이 −0.9라 피격이 0.9초였다.
- **손 클립 대조(좌우 같음):**
  - 0~0.73초는 크기 0(보이지 않음, 팔 마디만 준비)
  - 0.73~0.97초에 나타나며 커짐
  - **1.10~1.20초에 휘두름**(손 루트가 크게 돎)
  - 1.23~1.40초에 사라짐
  - 새 FBX의 본체 Attack과 손 클립은 같은 44프레임 시간 축이라, 함께 돌리면 "본체가 부르는 순간 손이 나옴"이 이미 된다.
- **바꾼 값:**
  - `Gravedigger_Attack.anim` `ClipEvent` 0.9667 → **0.7333초**(22프레임, 손이 나오는 순간). 정리 메뉴의 상수도 `AttackEventSeconds = 22/30`으로 바꿔, 다시 돌려도 같은 값이다.
  - 레베카 묶음 `motionStartDelay` −0.9 → **−1.1**(33프레임, 휘두름 시작). 밀림·피격이 클립 1.1초에 시작한다.
- **ClipEvent(0.7333)가 밀림(1.1)보다 이른 것은 괜찮다.** 앞당김 공격은 선행 사건(밀림)이 끝날 때까지 출처 해제·Hit 신호를 보류한다(`CombatAttackStart.TryBeginDeferred`의 `canRelease`).
- **좌우 휘두름 시각이 같아서** 시작 기준(공격 칸 하나)을 그대로 같이 쓴다. 좌우가 달라지면 방향마다 시작 기준이 필요하다(§8).
- 새로 복사된 `Gravedigger_Recovery`는 Unity가 가져온 테이크 기준 0.75초다(§9.4의 "0.6초"는 FBX 머리 값을 읽은 것이라 틀림).

### 9.6 피격이 밀림보다 먼저 나던 것(2026-11-22, 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Unity 재생 확인 대기)

- **사용자 보고:** "공격 누르면 바로 피격 모션 뜨고 팔 휘두르는데?" 사용자는 손 클립의 33~37프레임(1.10~1.233초)이 공격 범위라고 알려 줬다.
- **원인(코드 확인):** 사건 Presenter `BeginStep`이 휩쓸기 첫 걸음이 들어오는 순간에 피격(`CombatHitStart.BeginWithSweep`)과 피해 숫자(`ShowAhead`)를 **바로** 냈다. 앞당김(WithLead 음수 지연)은 걸음만 걸음 전 간격으로 붙잡았다.
  - 그래서 피격이 밀림보다 붙잡은 초(지금 1.1초)만큼 먼저 났다.
  - 11-18 관통·죽음의 손 설계의 "남은 한계"(앞당김 공격이 첫 걸음을 붙잡으면 피격이 밀림보다 그만큼 먼저 남)가 이것이다. 지연을 −0.5에서 −1.1로 키우며 드러났다.
- **고친 것:**
  - `CombatMovementPresentation.BeginStep`이 실제로 건 걸음 전 간격(적 행동 간격 + 앞당김)을 돌려준다. 간격 원본은 이 함수 하나이고, 적 행동 간격은 계산하며 상태를 바꿔서 밖에서 다시 셈하지 않는다.
  - 사건 Presenter는 걸음을 먼저 시작해 간격을 받고, 그만큼 늦춘 피격을 시작한다.
  - `CombatHitStart.BeginWithSweep(damage, version, delay, atHit)`: 피격 조립 전체(뼈대·피격 클립·Start 큐)를 `AtStart(delay)`로 늦춘다. 피격 순간에 숫자·체력 붙잡기(`atHit`)도 조립 안 호출 조각(`CombatInvokePiece`)으로 함께 낸다.
  - 조립 함수 `Compose`의 끝 선택 인자 `delay`(기본 0 — 다른 피격은 지금과 같음)가 Start 큐 기준 시점도 늦춘다(`CombatCueAnchors.StartAt`).
- **이제 흐름:** 본체 공격 0초 → 0.73초 손 등장(ClipEvent) → **1.1초(33프레임)에 밀림·피격·숫자가 함께** → 손 휘두름 1.10~1.20 → 1.40초 손 사라짐 → Recovery.
- **남은 것:** 밀림 한 칸이 0.2초(일반 넉백과 같은 걸음)라 한 칸만 밀려도 39프레임에 끝난다. 37프레임 안에 끝내려면 죽음의 손 전용 걸음 시간이 필요하다(사용자 결정 대기).

### 9.7 대상마다 피격 시각이 달랐던 것(2026-11-22 사용자 "좌 중앙 우가 차례대로 데미지를 입는데 한번에 데미지 받게", 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

- **원인(§9.6의 결함):** 걸음 전 간격은 모든 걸음 레인이 함께 기다리는 대기 칸 하나다(`CombatEventWait`).
  - 앞당김 간격(1.1초)은 공격마다 선행 구간의 **첫 걸음 하나**만 받는다(`TakeLeadHold`). 같은 쓸기 묶음의 다른 대상 걸음은 간격 0으로 들어오지만, 그 레인도 대기 칸이 끝날 때까지 함께 멈춘다.
  - §9.6은 피격 지연을 "그 걸음이 건 간격"으로 잡았다. 그래서 첫 대상만 1.1초에 맞고 나머지는 곧바로 맞아, 대상마다 피격 시각이 달랐다.
- **고친 것:**
  - 대기 칸 계약 `ICombatWaitSlot`에 읽기 `RemainingGap`을 더했다(구현 `CombatStepPlayer` → `CombatEventWait.Remaining`).
  - `CombatMovementPresentation.BeginStep`이 걸음을 건 뒤 **대기 칸에 남은 간격**을 돌려준다. 같은 프레임에 들어온 묶음 걸음은 모두 같은 값을 받아, 피격·숫자가 같은 순간(33프레임) 함께 난다.
- 밀림 자체는 원래도 함께 움직였다(쓸기 동시 묶음, 관통·죽음의 손 설계 D2). 이번에 피격이 그 순간에 맞춰졌다.

### 9.8 손은 공격 때만(2026-11-22 사용자 "공격 시를 제외하고는 Idle 처럼 Hand가 숨겨져있어야함" → 보인 때 "피격 받을 때, 공격 앞·뒤", 컴파일·Unity 미확인, 코드 변경 = 우리 에디터 도구 하나)

- **손이 숨는 방법:** 손 메시 `Object`는 44개 뼈 모두 손 리그 루트 `Hand_IK_Rig/CTRL-root` 아래에 붙어 있다(FBX 직접 확인). 그 뼈의 크기가 0이면 손이 한 점으로 줄어 안 보인다.
  - FBX의 CTRL-root 기본 크기는 1e-5다(가져온 Library 산출물에도 같은 값이 있음). 손 곡선이 없는 클립도 이론상 숨어야 한다.
  - 관 메시 `coffin`은 몸 `hand_ik.L`의 자식이라 손 무기와 따로 늘 보인다(이번 범위 밖).
- **찾은 결함(공격 뒤):** §9.4에서 새 FBX로 다시 복사한 `Gravedigger_Recovery`가 손 리그 곡선 135개를 **기본 자세·크기 1로 고정**해 들고 있다(Blender 테이크가 그렇게 구움). 정리 도구는 Attack의 손 곡선만 지웠다.
  - 그래서 공격 본 단계가 끝나 뒤 단계(0.75초)로 넘어가면 손이 크기 1로 튀어나온다. 공격 중 손의 가장 큰 크기는 0.38이라, 뒤 단계의 손이 약 2.6배 크다.
- **피격:** `Gravedigger_Hit`에는 손 곡선이 없어 기본값(1e-5)을 따라야 한다. 코드로는 보일 까닭을 찾지 못했다. 그래도 사용자가 보았으므로, 기본값에 기대지 않고 손 숨김 부속을 명시한다.
- **고친 것:**
  - 새 부속 클립 `Gravedigger_Hand_Hidden.anim`(+ `.meta`). 숨김 Idle(`Gravedigger_Idle_Hand_Hidden`, 손 곡선만, CTRL-root 크기 0 고정)의 **반복 없는 사본**이다(부속은 사건 클립 규칙상 반복 금지). 컨트롤러 레이어용 숨김 Idle은 그대로 둔다.
  - 정리 도구(`GravediggerHandClipSetup`)가 Recovery의 손 리그 곡선도 지운다. 지우기 전에 FBX Recovery 테이크의 손이 정말 고정인지, 몸이 움직이는지 본다. 새 부속 클립도 손 클립 목록에 넣어 손 전용·이벤트 없음·반복 끔을 맞춘다.
  - 레베카 묶음(`CombatUnitAnimation_SoulEater`):
    - 피격 본 단계 부속 = 손 숨김.
    - 뒤 단계(Recovery) 부속 = 손 숨김(공격 칸·쓸기 왼쪽·오른쪽 셋 모두).
    - 공격 칸(일반 공격) 본 단계 부속 = `Gravedigger_Attack_Hand_Right`. 쓸기 정보가 없는 공격은 Core가 고르는 기본 쪽(오른쪽)과 같은 손을 보인다. 지금은 레베카의 공격마다 쓸기가 와서 닿지 않는다.
- **보이는 동작:** 손은 쓸기 공격 본 단계에서만 보인다 — 0.73초에 나와(크기 0.02 → 0.38) 1.10~1.20초에 휘두르고 1.40초에 사라진다. 그 밖(Idle·피격·뒤 단계)에는 숨는다.
  - 손이 나오고 들어가는 모습(0.73~1.10초, 1.20~1.40초)은 손 클립에 구운 아트다. 이것까지 줄이려면 손 클립을 고쳐야 한다(이번에 안 함).
- **순서 주의:** 메뉴를 다시 돌리기 전에는 Recovery에 손 곡선이 남아 있어, 뒤 단계 부속(손 숨김)과 곡선이 겹친다 → 부트 DB 생성에서 멈춘다(부속 곡선 겹침 예외). **메뉴를 먼저 돌린 뒤 재생한다.**
- 프리팹의 손 기본 크기를 0으로 덮어쓰는 안은 하지 않았다. FBX 기본값이 이미 1e-5이고, 손 곡선이 없는 클립(피격·뒤 단계)에는 이제 손 숨김 부속이 붙어 기본값에 기대지 않는다.
- **이어서(같은 날 메뉴 실행 → "FBX에 테이크가 없습니다: … Gravedigger_Attack"):** develop 병합(`fadc0b0e4`)으로 들어온 민형님 `30fb098ec`("아웃라인 오류 수정")가 `Gravedigger.fbx`를 다시 내보내면서 테이크가 7개 → 3개(`Gravedigger_Recovery`·`_Attack_Hand_Left`·`_Attack_Hand_Right`)가 됐다. `Gravedigger_Attack`·`_Idle`·`_Hit`·`_Idle_Hand_Hidden` 테이크가 없다(FBX 직접 확인, 메시 셋은 그대로).
  - 우리 클립·컨트롤러·묶음은 모두 `.anim` 사본을 가리키고 FBX를 직접 가리키는 것은 프리팹(모델)뿐이라 게임 실행에는 영향이 없다. 다시 복사할 원본이 사라진 것이다 — 민형님께 확인할 것(FBX는 고치지 않음).
  - 정리 도구: 테이크가 없으면 경고 한 줄 뒤 지금 `.anim`을 그대로 두고 손 곡선 지우기·이벤트·반복만 맞춘다. 지금은 Attack = 기존 `.anim`(0b71bf3d8 테이크 사본) 그대로, Recovery = 새 FBX 테이크로 다시 복사.
- **이어서(같은 날 사용자 "공격 후에 손이 남는데"):** 메뉴는 제대로 돌았다(Recovery 손 곡선 450개 지움). 재생 로그에 F1 하나 — 레베카가 죽을 때 사망 랙돌 `CombatUnitRagdoll.FindNamedBones`가 `DEF-hand.L`을 두 번 만나 같은 키 예외. 묘지기 모델은 몸 손목과 손 무기 리그에 같은 이름이 있다(캐릭터 FBX 13개 중 이 모델만). F1로 재생 전체가 멈춰 그 순간 자세(손 포함)가 화면에 남은 것으로 본다.
  - 고친 것(민형님 파일, 컴파일 미확인): 이름마다 목록으로 모으고, 이름이 하나면 그 본(다른 모델 옛 동작 그대로), 여럿이면 부위 본 아래의 것(`IsChildOf`), 그래도 여럿이면 이유를 적은 예외. 끝 본은 부위 본 아래에서 찾는다(`forearm.L` → 몸 쪽 `hand.L`). 공유 [민형님 메모](../handoffs/2026-11-22-gravedigger-ragdoll-fbx-minhyeong-share.md)(미전달, FBX 테이크 질문 함께).
- **이어서(같은 날 사용자 스크린샷 "공격 직후 … 손 Idle이 실행되고 있는데 왜 보이지" — 바닥에 큰 손 그림자):** 근본 원인 = 모델 **기본 자세**가 바뀜.
  - 민형님 `30fb098ec` FBX는 Recovery 테이크가 맨 앞(테이크 셋뿐)이고, Unity는 그 첫 프레임 자세를 가져온 모델의 기본 자세로 썼다. Library 산출물의 CTRL-root Transform(파일 ID `-8611586476166341923`) = 회전 (0.7071, 0, 0, 0.7071)·위치 (−0.0015, 0.068, 0.0013)·**크기 1**로, Recovery 0프레임 값과 정확히 같다. 옛 FBX(첫 테이크 Attack)에서는 기본이 숨김이었다.
  - 그래서 손 곡선이 없는 클립의 기본값과, 클립 채널이 바닥으로 돌아갈 때 되돌리는 준비 때 자세(`UnitClipChannel.RestorePose`)가 모두 "큰 손 보임"이 됐다. 피격 때 보이던 것도 같은 원인으로 본다(병합 01:09 뒤의 보고).
  - Idle 레이어가 도는데도 남은 까닭은 코드로 끝까지 증명하지 못했다(되돌린 자세가 다음 평가에서 덮이지 않는 경우로 추정).
  - **고친 것:** 프리팹 `Gravedigger.prefab`에 CTRL-root `m_LocalScale` x·y·z = 0 덮어쓰기 셋을 더했다(에셋만). 기본값·되돌릴 자세가 숨김이 되어, 손 곡선이 없는 어느 클립·되돌리기에서도 손이 보이지 않는다. 공격 손 부속은 크기를 직접 정하므로(0 → 0.38) 그대로 보인다.
- **Unity 확인(2026-11-22 사용자 "손 안 보임, 확인됨"):** 프리팹 덮어쓰기 뒤 공격 밖에서 손이 보이지 않는다. 래그돌 같은 이름 본 수정(레베카 사망)은 따로 확인하지 않았다.

### 9.9 밀리지 않는 대상의 피격이 밀림 끝 뒤에 나던 것(2026-11-23 사용자 "DeadHand에 의해서 밀리는 적과 밀리지 않는 적의 경우 피격 타이밍이 다름 / 밀리는 적이 피격, 밀림이 종료 된 이후 밀리지 않는 적이 피격", 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Unity 재생 확인 대기)

- **원인:** 앞당긴 피격 대응 `CombatSweepHits.Begin`은 포착 대상마다 **그 대상의 첫 밀림 걸음**에 피해 사건을 붙였다. 밀리지 않은 대상(포착됐지만 밀림 걸음이 없음 — 뒤가 막힘·밀림 면역 등)은 걸음이 없어 건너뛰었다.
  - 그 대상의 피해 사건은 Core 순서대로 공격 사건 뒤에 오고, 보통 피격으로 재생된다. 순차 재생이라 밀림 묶음이 다 끝난 뒤에야 시작해, 밀린 대상보다 한참 늦게 맞았다.
- **고친 것(우리 줄 둘):**
  - `CombatSweepHits`: 밀리지 않은 대상의 피해는 그 휩쓸기의 **첫 밀림 걸음**(결과 순서로 가장 앞, 누구의 걸음이든)에 붙인다. 걸음마다 피해 목록을 들고(`TryTake(step, out IReadOnlyList<…>)`), 목록은 휩쓸기가 있는 결과에서만 만든다.
  - 사건 Presenter `BeginStep`: 꺼낸 피해마다 같은 간격(대기 칸의 남은 간격, §9.7)으로 밀림과 함께 가는 피격·숫자를 낸다. 나중에 오는 그 피해 사건은 밀린 대상과 같이 사실(체력)만 반영한다(`WasShownAtSweep`).
- **보이는 동작:** 밀린 대상·밀리지 않은 대상 모두 손이 휘두르는 순간(첫 밀림이 움직이기 시작할 때) 함께 맞는다.
- **그대로인 것:**
  - 밀린 대상이 하나도 없으면 붙일 걸음이 없다. 그때는 지금처럼 공격의 맞는 순간에 모두 맞는다(기다릴 밀림도 없음).
  - 죽는 대상·재구성은 앞당기지 않는다(지금처럼 그 사건 때).
- **남은 한계:** 첫 밀림 걸음의 대상 경로 중간에 다른 사건이 끼면 그 대상의 걸음은 동시 묶음 밖에서 차례로 돈다(끊긴 경로 규칙 (a)). 그 걸음이 결과 순서로 첫 걸음이면, 밀리지 않은 대상의 피격도 그 대상과 함께 난다(다른 밀린 대상과는 어긋날 수 있음). 지금 데이터에서 닿는지는 확인하지 않았다.
  - 이어서(같은 날 사용자 "단순히 휩쓸기만을 위한 설계가 아닌걸 인지하는거지? 충격 화살 같은 거에서도 생길거같은데?"): 경로 중간만이 아니라 앞 대상이 일으킨 일(추락·오브젝트·토네이도·작렬 부딪힘·기믹 진입) 모두가 뒤 대상을 막고, 넉백·충격 볼트·꼬리 보스 휩쓸기·1장 보스 밀림·가시 폭탄도 같다. 밀림 묶음 공통 규칙으로 [동시 밀림 대상 차례 설계](2026-11-23-combat-push-group-target-turns-design.md)에서 다뤘다 — 구현됨(컴파일·Unity 미확인). 첫 대상 경로가 끊겨도 그 대상 걸음이 묶음에 남아, 안 밀린 대상 피격이 휘두르는 순간 난다.
