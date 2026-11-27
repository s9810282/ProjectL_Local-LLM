# 전투 포효를 보스 공격으로 · 공격 코드 모션 걷기 설계 (초안)

- 날짜: 2026-11-17
- 상태: **결정 완료(11-17 사용자 "권장안으로 계획" = Q-A·Q-C~Q-G A, Q-B는 해당 없음 — 보스는 Core상 일반 공격이 없음). RA-a~RA-c 코드·에셋·RA-d 문서·검토 L1·L2·L15 반영 완료, Unity 확인 Ua·Ub·Uc 문제 없음(11-18 사용자, 구현 메모 §9).** 설계에서 정한 것 P1~P8(§5)은 확인 대상. Task 계획 [roar-as-attack-plan](../plans/2026-11-17-combat-roar-as-attack-plan.md).
- 요청(사용자, 11-17):
  - "보스 포효 연출 처리기 관련 삭제해. 그냥 특성 발동 → 애니메이션 실행, 공격으로 갈 건데."
  - "보스 카메라 연출 묶음은 그냥 두자, 기능 또한."
  - "보스 포효 특성에 있는 Effect 연출, Boss 공격 시 연출로 이동(Event1)."
  - "코드모션도 다 지워도 되나?" → "함께 넣기."
- 앞선 논의(같은 날): 특성 외형(TraitVisual) 줄이 공격 표시(AttackPresentation)를 덮어쓸 필요가 없다는 데 동의. 추가 공격·포효는 공격자 자신의 외형(공격 표시 + 클립 묶음)으로 친다.
- 기준 판: 작업 트리(HEAD `50f9e1a87` + 커밋 전 작업 셋 — 피격 구조 HC, 클립 칸 CS, 유닛 소리 US).

## 1. 지금 구조와 확인한 사실

### 1.1 포효 재생

- 처리기 `Playback/Handlers/CombatRoarEventHandler`가 포효 사건 하나를 조립으로 재생한다(보스 활성화 설계 D6b).
  - 순서: 재생 강조 → 대기 `roarDelaySeconds` 0.2 → 보스 커짐(`roarPeakScale` 1.25, 맥박 절반) → 커진 채 정면 공격 → 작아짐 → 강조 끄기.
  - 카메라: 커짐과 함께 줌인(`roarZoomRatio` 0.85, 맥박 절반 = 0.5초), 박치기가 맞는 순간 흔들림(`roarShake*`), 작아짐과 함께 줌 복귀.
- 정면 공격은 늘 **코드 모션**이다(`CombatRoarEventHandler.cs:81`, `_attacks.TryBeginMotion(roar.BossId, null, …)`).
  - 보스의 공격 클립(`Stage1Boss_Attack.anim`)도, 공격 표시 덮어쓰기도 보지 않는다.
  - 소리는 그 순간 보스 공격 소리 줄을 따로 낸다(`_sound.Play(roar)`, 유닛 소리 계획 TP-5).
- 재생 강조 = 포효가 재생되는 동안 포효 범위 칸을 바닥에 "영향 칸" 색으로 칠해 두는 것(`CollectHighlight`).
  - 칸: Core 공격 결과의 영향 칸 → 없으면 Core 포효 범위(`AreaCells`) → 없으면 보스 칸.
  - 일반 공격은 칠하지 않는다. 범위 스킬(화약꽃)은 재생 중에 똑같이 칠한다.
  - 카운트 1 남았을 때의 포효 예고(바닥 범위·밀림 화살표)와는 다른 기능이다.

### 1.2 포효의 Core 사실

- 순서: 360 발동(`RoarTriggered`) → 특성 상태 → 카운터 리셋 → 포효 사건(`CombatRoarEvent`: `BossId`, `Attack`(없을 수 있음), `AreaCells`).
- 포효의 공격은 **보스 자신의 공격 프로필**이다. Core가 보스 지정 방식이 전체 지정(All)이기를 요구한다(`BossRoarCalculator.cs:145`). 그래서 공격 방향이 없다.
- 보스는 일반 공격·스스로 이동을 하지 않는다. 유닛 정의 `Unit_Stage1Boss`가 `canBasicAttack: 0`·`canMoveVoluntarily: 0`이고, Core가 일반 공격 조회에서 거절한다(`CombatAttackQueries.cs:73`, `BasicAttackDisabled`). 그래서 보스의 공격 연출은 포효 하나다(11-17 사용자 지적으로 바로잡음 — 처음 초안은 `EnemyAiTurnService`의 일반 판단만 보고 일반 공격도 한다고 잘못 적었다).
- View 쪽 사건 형식 표는 포효를 행동 시작·공격 출처(대상 있을 때)로 이미 다룬다(`CombatEventTypeTable.cs:114`). 선행 구간 지도도 포효를 공격으로 센다(`CombatPreAttackLeadMap.cs:165`).

### 1.3 포효 외형·보스 외형

- `TraitVisual_Roar`의 360 줄: 큐 이펙트 하나(`Stage1Boss1` = 6, 시점 Start, 자리 ActorBody), 몸 위 글자 꺼짐, 공격 표시 덮어쓰기 없음.
- `UnitVisual_StageBoss1`(키 18):
  - 공격 표시 `CombatAttack_Melee` — 외형 12개(Demon·Gravekeeper·Heavy·Cowboy·SoulEater 등)와 화약꽃 스킬 외형이 같이 쓴다. 큐는 비어 있다.
  - 클립 묶음 `CombatUnitAnimation_Stage1Boss` — 공격 칸 `Stage1Boss_Attack.anim`, 피격 칸 `Stage1Boss_Hit.anim`, 시작 기준 기본값(AfterLead).

### 1.4 특성 줄의 공격 표시 덮어쓰기

- 읽는 곳은 추가 공격 경로 하나다(`CombatTraitEventHandler` → `CombatAttackStart.TryBegin`).
- 값이 든 줄은 `TraitVisual_DoubleShot`(→ `CombatAttack_Linear`) 하나이고, 2연발은 Core에서 폐기된 특성이다(`DeferredCombatFeatures.IsTraitRetired`). 난사(KillChain) 줄은 비어 있다. **실사용 0.**
- 유닛과 무관한 줄이 공격을 정하다 보니 땜질이 붙어 있다: 계열 어긋남 전투 중 경고(`CombatAttackStart.ComposeClip`), 덮어쓰기 큐의 Cue2 이상·이벤트 지점 자리 금지(`TraitActivationVisual` 검사).

### 1.5 공격 코드 모션

- 외형 표에 등록된 외형 25개 중 공격 표시가 있는 22개는 **모두** 클립 묶음이 있고 공격 칸에 본 단계 몸 클립이 있다. 공격 표시가 없는 것은 본부·화약통·보급품이다.
- 클립 묶음 없이 공격 표시만 있는 외형은 `UnitVisual_Shielder` 하나인데, 외형 표에 등록되어 있지 않다(전투에 나오지 않음).
- 그래서 일반 공격·추가 공격·범위 스킬·조기 공격은 모두 클립 길로 간다. **코드 모션을 쓰는 곳은 포효의 정면 공격 하나다.**
- 코드 모션 부품 에셋 넷과 그것을 참조하는 공격 표시:

| 부품 에셋 | 참조하는 공격 표시 |
|---|---|
| `CombatCodeMotion_Melee` | `CombatAttack_Melee`·`_Hammer`·`_SoulEater` |
| `CombatCodeMotion_Shoot` | `CombatAttack_Akimbo`·`_Linear`·`_Shotgun` |
| `CombatCodeMotion_Mortar` | `CombatAttack_CactusCannon`·`_UndeadCannon` |
| `CombatCodeMotion_MortarSlow` | `CombatAttack_Ballista` |

- 공격 표시 종류(근접·직선·곡사)는 투사체 SO가 정하고(`CombatAttackPresentationSO.cs:37`), 코드 모션 부품은 종류를 정하지 않는다. 그래서 부품을 걷어도 종류는 그대로다.
- 곡사 무기 컴포넌트 `CatusCannonWeaponView`는 코드 모션 곡사만 쓴다. 붙어 있는 프리팹 `StageUnit_CatusCannon`·`StageUnit_CactusCannon_Colored`는 전투에서 쓰이지 않는다(뒤의 것은 `StageSelect_TEST_S.unity`에만 있음).
- 코드 모션 파일과 `CatusCannonWeaponView`는 모두 용근 줄이다(git 이력). 다른 작업자 공유는 없다.
- `Assets/Tests`(남은 575개)에는 지울 형식을 쓰는 시험이 없다. 에디터 도구 중 발동 줄 그리기(`CombatBodyTextDrawer.cs:101`)가 `attackPresentation` 칸 이름을 적는다. 유닛 통합 에디터의 `attackPresentation`은 외형 표 칸이라 무관하다.

## 2. 목표 구조

한 줄로: **포효는 보스의 일반 공격과 같은 클립 길로 치고, 카메라 줌·흔들림과 재생 강조만 포효 처리기가 얹는다. 공격 동작은 클립 하나뿐이다.**

### RA1 포효 = 보스 공격

- 포효 처리기는 지우지 않고 줄인다. 남는 일은 셋이다: ① 공격 모양을 만들고, ② 공격 시작이 만든 범위 공격 조립을 받아 카메라·강조 항목을 덧붙이고, ③ 시작한다.
- 공격 모양 입구 `CombatAttackShape.ForRoar(roar, bossRotation)`를 더한다. 스킬 범위 폭발(`ForPlayerSkill`, 경로 없음)과 같은 꼴이다.
  - 공격자 = 보스, 방향 = 보스가 보인 방향(전체 지정이라 결과 방향이 없음), 타격 칸 없음.
  - 영향 칸 = 공격 결과의 영향 칸(대상이 없으면 `AreaCells`), 주 대상 없음, 완료 = 첫 유효 해제.
  - 가로채기 반응은 넣지 않는다(지금처럼 경고 한 번, 유닛 행동 설계 P9).
- 시작 입구는 범위 공격이다. 공격 방향이 없으므로 일반 공격 입구(`TryBegin`)가 아니라 범위 스킬과 같은 범위 조립(클립 근접 조립, 맞는 순간 대상 모두 해제)을 쓴다.
  - 공격 시작에 조립만 만들어 돌려주는 입구를 둔다(P1). 범위 스킬(`TryBeginArea`)도 이것을 불러 시작만 하므로 범위 조립의 원본은 하나다.
  - 공격 표시는 보스 자신의 것(`UnitVisual_StageBoss1`의 공격 표시), 클립은 보스 묶음 공격 칸이다.
- 대상 없는 포효(`Attack` 없음)도 애니메이션은 늘 재생한다(1차 질문 Q1 권장 A, §4 끝). 출처가 열리지 않는 포효의 사건 완료 규칙은 지금 포효 조립과 같다(같은 출처 완료 조건을 씀).
- 360 발동은 선행 구간이다. 보스 묶음 시작 기준이 AfterLead(기본)라 "발동 → 공격 클립" 순서로 간다. WithLead로 바꿔 발동과 겹쳐 시작하는 것은 이번 범위 밖이다(§6).

### RA2 카메라 연출은 그대로

- "카메라 연출" 묶음의 포효 값 넷(`roarZoomRatio`·`roarShakeStrength`·`roarShakeSeconds`·`roarShakeShape`)과 동작을 남긴다.
- 줌 시간은 지금 맥박 절반을 빌려 쓰므로, 맥박 값을 지우면 줌 시간을 따로 둔다(Q-A).
- 자리:
  - 줌인 = 공격 실행 시작(방향·클립과 같은 순간).
  - 흔들림 = 맞는 순간 신호(`CombatPieceSignal.Hit`, 범위 조립의 해제 항목).
  - 줌 복귀 = 공격 클립 끝. 줌 복귀는 `roarZoomSeconds`만큼 걸리므로 포효 실행의 전체 종료는 "클립 끝 + 줌 복귀"다(§3, 11-18 사용자 결정 M1 = 받아들임).
- 카메라 창구가 줌·흔들림을 낼 수 없으면(맵 카메라·수신기 없음) 지금처럼 그 항목을 넣지 않는다(결정 Q-K6 A·Q-K3 B 그대로).

### RA3 재생 강조는 남김

- `CollectHighlight`는 그대로 둔다(Q-C). 끄기는 공격 클립 끝 뒤 `CombatHighlightClearPiece` 한 항목이다(지금은 작아짐 뒤).

### RA4 포효 이펙트를 보스 공격 표시로

- 새 공격 표시 에셋 `CombatAttack_Stage1Boss`를 만든다: `CombatAttack_Melee` 사본 + 이펙트 큐 하나(`Stage1Boss1`, 시점 Event1, 자리 ActorBody, 지연 0, 보정 0).
- `UnitVisual_StageBoss1`의 공격 표시를 새 에셋으로 바꾼다. `CombatAttack_Melee`는 그대로 둔다(다른 외형 12개·화약꽃이 같이 씀).
- 보스는 일반 공격이 없으므로(§1.2) 이 공격 표시는 포효에서만 쓰인다. 이펙트도 포효에서만 나온다.
- `TraitVisual_Roar`의 360 줄은 내용이 없어지므로 지운다. 특성 이름·설명·아이콘은 남는다. 줄이 없는 발동은 화면에 아무것도 내지 않는다.

### RA5 지우는 포효 값

- 설정 표 "보스 능력 연출" 묶음의 포효 값 셋 `roarDelaySeconds`·`roarPulseSeconds`·`roarPeakScale`을 지운다(코드·검사·기본 에셋 줄, 한 커밋).
- 같은 묶음의 소환 값 넷(`summonRise*`)은 소환·증원·진입 상승이 써서 남는다. 값 객체 `CombatAbilityMotionSettings`는 소환 값만 갖는다(P2).

### RA6 포효 소리

- 포효 순간에 따로 내던 공격 소리(`_sound.Play(roar)`)는 없어진다. 대신 보스 공격 소리 줄이 일반 공격과 같은 시점(줄의 Start·Event1 + 지연)에 난다. 소리 줄을 누가 내는지는 이미 `CombatEventSounds.UnitSoundsOf`가 포효를 보스 공격 줄로 답한다(바꿀 것 없음).
- 유닛 소리 계획 TP-5("포효 소리 시점은 코드 순간")는 이 설계가 대신한다.

### RA7 특성 줄 공격 표시 덮어쓰기 걷기

- `TraitActivationVisual`의 `attackPresentation` 칸·속성·툴팁·검사 둘(Cue2 이상 금지, 이벤트 지점 자리 금지)과 발동 줄 그리기 목록 한 줄을 지운다.
- 특성 처리기는 추가 공격에 덮어쓰기를 넘기지 않는다. 추가 공격은 늘 공격자 자신의 표시로 친다.
- `CombatAttackStart.TryBegin`의 공격 표시 인자와 계열 어긋남 경고는 남긴다. 스킬 경로 비행(마탄)이 스킬 외형의 공격 표시를 넘기기 때문이다.
- `TraitVisual_DoubleShot`의 `attackPresentation` 줄은 Unity가 다음 저장 때 지우는 남은 직렬화 값이다(P3, 폐기 특성 외형 에셋 자체는 지우지 않음).

### RA8 공격 코드 모션 걷기

- **지우는 코드**
  - DB: `CombatCodeMotionSO`·`CombatMeleeMotionSO`·`CombatShootMotionSO`·`CombatMortarMotionSO`(+ `.meta`), 공격 표시 SO의 `codeMotion` 칸, 공격 표시 값의 코드 모션 값(`HasCodeMotion`·반동·근접 각도·곡사 준비 시간 등).
  - View 연출: `CombatAttackMotion`·`CombatMeleeAttackAnimation`·`CombatLinearAttackAnimation`·`CombatMortarAnimation`, `CombatCodeMotionAttack`·`CombatCodeMotionPiece`·`CombatFacingAttackPiece`(+ `.meta`).
  - View 진입점: 공격 종류 전략의 `TryBeginCodeMotion`·`SupportsFacingMotion`, `CombatAttackPlayback`의 `TryBeginMotion`·`HasCodeMotion`·모션 진행, `CombatAttackStart.BeginCodeMotion`(범위 입구의 대체 길 포함), 곡사 궤적의 "클립 없으면 무기 총구" 갈래, 전략 맥락의 `BeginAttackPose`·`TryGetMortarWeapon`·`BeginAnimation` 등 코드 모션만 쓰는 멤버.
  - 창구·표시: `CombatUnitPresentationWindow.BeginAttackPose`·`TryGetMortarWeapon`, 표시 계약의 `MortarWeapon`.
  - 공격 자세 형식 `ICombatAttackUnitPose`는 피격·사망 자세 대여도 쓰므로 남긴다(P4). `CombatAttackPresenter`·`ICombatAttackAnimation`은 코드 모션 수명 전용이면 지운다(계획 때 사용처 대조).
- **남는 것:** 투사체 비행·발사(클립 원거리), 맞는 순간 해제·출처 수명, 공격 모양·방향 계산, 궤적 미리보기. 피격·사망 반응의 코드 움직임(사망은 클립 칸이 없어 늘 코드 반응, 피격 클립 없는 유닛도 코드 반응)도 남는다.
- **에셋:** 코드 모션 부품 에셋 넷과 폴더를 지운다(Q-E). 공격 표시 에셋 9개의 `codeMotion` 줄은 같은 커밋에서 지운다(P3).
- **곡사 무기 컴포넌트:** `CatusCannonWeaponView`는 `BallistaWeaponView`처럼 빈 컴포넌트로 남긴다(Q-F). 프리팹에 Missing Script가 생기지 않는다.
- **새 부트 규칙:** 공격 표시가 있는 외형은 공격 클립이 필수다(Q-G). 원본은 `CombatUnitAnimationRules.ValidateUnit` 한 곳이다. 공격 시작의 "클립이 없으면" 갈래는 계약 오류 예외가 된다(P5).

### RA9 스킬 동작을 둘 자리(방향만 정함)

- **대신함(2026-11-18):** 스킬·특성 전용 동작은 [특수 공격 동작 설계](2026-11-18-combat-special-attack-motion-design.md)(SA1~SA7)가 대신한다 — 자리는 `PlayerSkillVisual`이 아니라 유닛 클립 묶음의 특수 공격 줄(스킬 키·특성 키), 검사는 특성 줄 = 부트·스킬 줄 = 전투 조립. 아래 글은 그때의 기록이다.

- 스킬마다 메인 캐릭터가 하나다(InGame `PlayerActiveSkillDataSO.mainCharacter`: 화약꽃 = Akimbo, 마탄 = Sniper). 그래서 스킬 전용 몸 동작은 `PlayerSkillVisual`에 둔다(Q-D).
- 약점 보완: 전투 진입 때 메인 프리팹을 알 수 있으므로 그때 스킬 동작을 같은 클립 규칙으로 검사한다. 모델 교체 안내에 "메인 모델을 바꾸면 스킬 외형 동작도 확인"을 한 줄 넣는다.
- 특성(TraitVisual)은 그 특성을 가진 모든 유닛이 같이 쓰므로 특성 줄에는 동작을 두지 않는다. 특성 전용 동작이 필요해지면 그때 다시 정한다.
- **구현은 스킬 클립이 생길 때 따로 한다(이 설계의 Phase 밖).**

## 3. 보이는 동작 차이

| 무엇 | 지금 | 바꾼 뒤 |
|---|---|---|
| 포효 몸 동작 | 커짐 → 코드 박치기 → 작아짐 | 보스 공격 클립(`Stage1Boss_Attack`) |
| 포효 이펙트 | 발동 순간, 보스 몸 | 공격 클립 Event1, 보스 몸 |
| 포효 소리 | 박치기 기준 순간 | 보스 공격 소리 줄의 시점 |
| 카메라 | 커짐·작아짐과 같은 0.5초 줌, 맞는 순간 흔들림 | 공격 시작 줌인·클립 끝 복귀(시간 Q-A), 맞는 순간 흔들림 |
| 재생 강조 | 시작 → 작아짐 뒤 끔 | 시작 → 클립 끝 뒤 끔 |
| 시작 전 대기 | 0.2초 | 없음 |
| 추가 공격(난사) | 공격자 표시(덮어쓰기 비어 있음) | 같음 |
| 클립 없는 공격 유닛 | 코드 모션 | 부트에서 멈춤(지금 등록된 외형 중 해당 없음) |
| 포효 실행 전체 종료 | 작아짐 끝(줌 복귀가 작아짐과 같이 끝남) | 클립 끝 + 줌 복귀(`roarZoomSeconds`, 기본 0.5초) — 그동안 다음 행동·보스 자신의 사건·결과 끝이 기다린다 |

## 4. 정할 것 (권장은 앞쪽)

- **Q-A 줌 시간:** 맥박 값을 지우면 줌 시간이 없다.
  - A: 카메라 묶음에 `roarZoomSeconds`를 새로 둔다. 기본 0.5(지금과 같음), 줌인·복귀 각각. **권장**
  - B: 고정값.
- **Q-B 보스 일반 공격에도 이펙트:** 해당 없음(11-17 사용자 — 보스는 Core상 일반 공격이 없음, §1.2).
- **Q-C 재생 강조:** A 남김(범위 스킬과 같은 규칙) **권장** / B 없앰(일반 공격과 같게).
- **Q-D 스킬 동작 자리:** A `PlayerSkillVisual`(전투 진입 검사 + 모델 교체 안내) **권장** / B 클립 묶음의 능력 동작 목록.
- **Q-E 코드 모션 부품 에셋 넷:** A 코드와 함께 에셋·폴더도 지움 **권장**(작업 규칙상 말씀이 있어야 지움) / B 코드를 남김.
- **Q-F `CatusCannonWeaponView`:** A 빈 컴포넌트로 남김 **권장** / B 그대로 둠.
- **Q-G 클립 없는 공격 유닛:** A 부트에서 막음(공격 표시 있으면 공격 클립 필수) **권장** / B 동작 없이 바로 맞고 경고만.
  - A면 새 유닛을 클립이 준비되기 전에 전투에 넣어 볼 수 없다. 같은 뼈대의 임시 클립을 써야 한다.

대상 없는 포효(1차 질문 Q1)는 "애니메이션은 늘 재생"(권장 A)으로 적었다. 1차 Q3(카메라)은 사용자 결정 "그대로 둠"으로 RA2가 대신한다.

## 5. 설계에서 정한 것 (확인 대상)

- **P1** 공격 시작에 범위 공격 조립을 만들어 돌려주는 입구를 둔다. 돌려주는 값은 조립과 덧붙일 자리 둘(클립 항목 번호·맞는 순간 항목 번호)이다. 범위 스킬 입구는 이것을 불러 시작만 한다.
- **P2** `CombatAbilityMotionSettings` 이름은 그대로 둔다(소환 값만 남아도). 바꾸면 소환·증원·진입 상승·Factory 등 고칠 곳만 늘어난다. 주석만 고친다.
- **P3** 지운 칸의 YAML 줄(공격 표시 9개 `codeMotion`, 설정 기본 에셋 포효 셋)은 우리가 같은 커밋에서 지운다. `TraitVisual_DoubleShot`의 `attackPresentation` 줄은 폐기 특성 에셋이라 건드리지 않는다(Unity가 다음 저장 때 지움).
- **P4** `ICombatAttackUnitPose` 형식은 남긴다(자세 채널이 피격·사망·서는 자리에서도 씀). 코드 모션만 쓰는 입구(`BeginAttackPose`)만 지운다.
- **P5** 공격 시작이 클립을 못 찾으면 예외(계약 오류)다. 부트 규칙(Q-G A)이 그 경우를 미리 막으므로 실행 중에는 닿지 않는다. → **계획 TP-13에서 바뀜:** 클립을 못 찾는 경우가 "표시 없음"과 같은 답(창구 `TryGetAttackClip` false)이라, 예외 대신 지금처럼 false(틀의 일반 경로)로 둔다.
- **P6** 포효 처리기의 시작 실패(보스 표시 꺼짐 등)는 지금처럼 false → 틀이 강조를 보인 채 행동 간격만큼 머문 뒤 완료한다.
- **P7** 새 공격 표시 에셋 `CombatAttack_Stage1Boss`의 투사체·소리 칸은 `CombatAttack_Melee`와 같다(없음).
- **P8** 대신함 표시를 붙일 문서: 보스 활성화 설계 D6b(포효 연출), 히트 타이밍 설계 §6 Q1(포효 박치기 히트), 카메라 연출 조각 설계 K6(줌 = 맥박 절반), 유닛 소리 계획 TP-5, 특성 발동 연출 설계 TA2의 공격 표시 덮어쓰기, 범용 연출 구조 설계의 코드 모션 부품(G4·G5).

## 6. 범위 밖

- 포효 전용 몸 동작(예: `BaseHumanBone_Spical_Attack.anim`). 포효가 보스 일반 공격이 되므로, 쓰려면 보스 묶음의 공격 칸을 바꾼다(일반 공격도 그 클립을 씀). 그 클립은 `CombatUnitAnimation_SoulEater`도 참조한다.
- 포효의 WithLead(발동과 겹쳐 시작).
- 스킬 동작 구현(RA9).
- 피격·사망 코드 반응.
- 폐기 특성 외형 에셋(`TraitVisual_DoubleShot`·`_LuckyBullet`·`_ChainExplosion`) — 지우지 않고 보고만.

## 7. Phase(안)

- **RA-a 포효를 클립 길로** (화면 변화 있음)
  - `CombatAttackShape.ForRoar`, 공격 시작 범위 조립 입구(P1), 포효 처리기 줄이기(카메라·강조 덧붙임), 설정 표 포효 값 셋 지우기 + `roarZoomSeconds`(Q-A), 새 에셋 `CombatAttack_Stage1Boss`·`UnitVisual_StageBoss1` 연결·`TraitVisual_Roar` 360 줄 지우기.
  - 설정 SO 코드와 기본 에셋, 공격 표시 에셋과 외형 연결은 한 커밋.
- **RA-b 특성 줄 덮어쓰기 걷기** (화면 변화 없음 — 실사용 0)
- **RA-c 공격 코드 모션 걷기** (화면 변화 없음)
  - 코드·SO·부품 에셋 넷 지우기, 공격 표시 에셋 9개 정리, `CatusCannonWeaponView` 비우기, 부트 규칙.
  - 코드와 에셋은 한 커밋(부품 SO를 지우고 에셋을 남기면 Missing Script, 에셋만 지우면 참조 깨짐).
- **RA-d 문서·검토**
  - 폴더 배치 안내, 이펙트·소리 창구 안내(포효 이펙트 자리), P8 대신함 표시, 묶음 끝 검토 한 번.

착수 조건: 커밋 전 작업 셋(피격 구조 HC, 클립 칸 CS, 유닛 소리 US)이 `CombatAttackStart`·`CombatAttackPlayback`·처리기·Presenter를 이미 고친 상태다. 먼저 커밋해 두면 나누기 쉽다(권장). 섞인 채 진행할지는 사용자 결정.

## 8. 예상 (7기준, 알려진 문제 기준)

- **SSOT:** 공격 동작의 원본이 클립 하나가 되고(코드 모션·클립 두 길 → 하나), 포효 동작이 보스 외형 한 곳에서 나온다. 특성 줄이 공격을 정하던 두 번째 자리도 없어진다.
- **SOLID·독립성:** 공격 시작 입구 셋의 규칙 차이 중 "클립 유무에 따른 갈래"가 없어진다. 포효 처리기는 포효 고유 일(카메라·강조)만 맡는다.
- **불필요/우회:** 정면 공격 전용 입구(`shape == null`)·실사용 0인 덮어쓰기·포효 전용 소리 순간이 사라진다.
- 남는 것: 범위 스킬과 포효가 범위 조립 입구를 같이 쓰는 대신, 덧붙이는 자리(P1의 두 번호)를 바깥에 알려야 한다.

## 9. 구현 메모 (2026-11-18, RA-a~RA-c 코드·에셋 완료, 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

실행 기록의 원본은 [계획](../plans/2026-11-17-combat-roar-as-attack-plan.md) §7(§7.1 RA-a·§7.2 RA-b·§7.3 RA-c)이다. 여기에는 설계와 달라진 점만 모은다.

- **P5 → 계획 TP-13:** 공격 시작이 클립을 못 찾으면 예외가 아니라 false다(창구가 표시 없음과 클립 없음을 같은 답으로 줌). 클립 없는 공격 외형은 부트 규칙이 막는다.
- **P1 범위 조립 입구:** `TryComposeArea(shape, settings, version, out composition, out CombatClipPoints points)`. `out` 인자는 C# 규칙 때문에 맨 끝이 아니라 `lead` 뒤다(근접 조립 `ComposeMelee`). `settings` null = 공격자 외형의 공격 표시이고, 투사체 묶음 검사를 클립 찾기보다 먼저 한다(옛 범위 스킬 순서).
- **RA7(덮어쓰기 걷기):** 쓰는 곳이 없어진 큐 규칙 둘(`UsesAdditionalEvents`·`UsesActorPoint`)도 지웠다. 스킬 외형의 공격 표시에는 그 두 검사가 원래 걸리지 않았다 — 지금 에셋은 해당 없음, 스킬 클립 작업(RA9) 때 같은 규칙을 둘지 정한다.
- **RA8(코드 모션 걷기)에서 함께 걷은 것:** 공격 재생의 유닛 표시 창구 인자, 궤적 출발점의 창구 인자(곡사·직선 모두 유닛 위치), 큐 규칙의 "클립 없는 공격 칸의 Event1 예외"(`codeMotionAllowsFirst`), 투사체 소리의 "탄별 시점 없으면 Event1·첫 실제 피격" 갈래(이제 예외), 코드 모션 직선 전용 `CombatShotRoute.FirstTarget`, 공격 재생기의 끝 기다림(늘 끝남)·`AttackBusy`. 모두 코드 모션이 없어 닿지 않게 된 것이다.
- **묶음 끝 검토 L1·L2·L15 반영(11-18 사용자 "L1, L2, L15 권장대로 반영해", 컴파일 미확인, 새 시험 없음, 시험 변경 없음, 계획 §7.5):**
  - **L1 포효 영향 칸 규칙 하나:** "공격 결과의 영향 칸, 없으면 `AreaCells`"의 원본은 `CombatAttackShape.RoarCellsOf` 하나다. 포효 모양(`ForRoar`)과 포효 재생 강조(`CollectHighlight`, 그것도 없으면 보스 칸)가 이것을 부른다.
  - **L2 포효는 보이는 방향을 지킨다:** 포효 모양만 `KeepsFacing`이 참이고, 방향 규칙 `CombatAttackFacing.For`가 그때 빌린 자세의 지금 회전을 그대로 준다(옛 정면 공격과 같음). Core 방향(`Rotation`)으로 지키면 안 된다 — 적 유닛은 화면에서 180도 더 돌아 보인다(`FieldUnitPresenter.ModelRotation`). 고치기 전에는 "방향 앞 가장 먼 영향 칸"을 향해 돌았고, 앞에 칸이 없으면(맨 윗줄 보스 — `Combat_Chapter2_Boss`는 15×15 판 (7,14)·R0) Core 방향 그대로 돌아 플레이어 반대쪽을 볼 수 있었다(코드 대조, 추정 — Ua에서 보고된 적 없음).
  - **L15 범위 조립 시작 실패 처리 둘(의도):** 같은 범위 조립(`TryComposeArea`)을 시작하지 못하면 범위 스킬(`TryBeginArea`)은 예외, 포효는 false다(계획 TP-7 — 포효는 표시·클립이 없으면 틀이 강조를 보인 채 행동 간격만큼 머묾). 조립을 못 만든 경우(표시·클립 없음)는 둘 다 false다. 잠복(추정, 지금 데이터는 닿지 않음): 공격 클립 이벤트 줄이 둘 이상인 보스 묶음이면 조립 때 연발 숫자 분할에 사건이 들어간 뒤 시작이 false가 되어 그 피해 숫자가 숨을 수 있다 — 지금 보스 묶음은 줄 하나다. 보스 클립에 이벤트 줄을 더할 때 다시 본다.
- **`CatusCannonWeaponView`:** 칸까지 비웠다(계획 TP-17). `BallistaWeaponView`는 칸을 남겨 두었다는 점만 다르다. 프리팹 YAML의 옛 값은 Unity가 무시한다.
- **보는 동작:** 포효만 바뀐다(§3 표). 포효 실행은 클립 끝 뒤 줌 복귀(`roarZoomSeconds` 0.5초)까지 남아 다음 행동을 그만큼 늦춘다 — 묶음 끝 검토 M1, 11-18 사용자 결정 "받아들임(문서만)", 코드는 그대로(§3 표 마지막 줄). 등록된 공격 외형 22개가 모두 클립 길이었으므로 RA-b·RA-c는 화면 변화가 없다(에셋 대조).
- **남은 것:** 사용자 커밋(Unity 확인 Ua·Ub·Uc는 11-18 모두 문제 없음, 계획 §7.6)(계획 §6·§7.3 — RA-a 새 에셋이 RA-c와 겹쳐 셋을 함께 커밋하는 편이 안전), 스킬 동작(RA9)은 스킬 클립이 생길 때.
