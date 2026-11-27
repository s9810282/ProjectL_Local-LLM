# 전투 특수 공격 동작 Task 계획

- 설계: [special-attack-motion-design](../specs/2026-11-18-combat-special-attack-motion-design.md)(SA1~SA7, 결정 Q-SA1~Q-SA6 모두 A, 2026-11-18 사용자).
- 작성: 2026-11-18. 상태: **SA-a~SA-d 코드·에셋·문서 완료(2026-11-18 사용자 "SA-d 까지 진행해", 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Unity 확인 Ua~Ud 대기) — 실행 기록 §4. 계획에서 정한 것 TP-1~TP-19.**
- 진행 규칙(CLAUDE.md): Phase마다 멈추고 보고, View 작업이라 새 시험 없음, 전투 View라 MSBuild 없음(보고에 "컴파일 미확인"), 검토는 묶음 끝에 한 번, 커밋·push는 사용자.

## 1. 계획에서 정한 것(사용자 확인 대상)

설계와 다른 것은 **TP-11·TP-12·TP-17·TP-19** 넷이다.

- **TP-1 열쇠 값:** 새 파일 `DataBaseSystem/Data/View/CombatPresentation/CombatSpecialAttack.cs` 하나에 셋을 둔다.
  - 열거 `CombatSpecialAttackTrigger { Skill = 1, Trait = 2 }`(0은 기본값 칸이라 거절).
  - 값 `CombatSpecialAttackKey`(readonly struct, 종류 + 키 정수, `Skill(PlayerSkillKey)`·`Trait(TraitKey)`로만 만듦, 같음 비교).
  - 입력 `CombatSpecialAttackMotionInput`(직렬화 칸: 종류·스킬 키·특성 키·동작 `CombatClipMotionInput`).
- **TP-2 줄 검사(`CreateData`):** 종류가 정의되지 않음, 종류에 맞는 키가 None, 종류와 다른 키 칸에 값이 있음, 같은 열쇠 두 줄은 거절한다. 동작은 공격 칸과 같은 `ToData(…, allowsPre: true)`라 클립 규칙(표식·루프·루트 곡선·부속)이 그대로 걸린다.
- **TP-3 특수 줄은 공격 칸이 있어야 한다:** 줄이 없을 때 돌아갈 일반 공격이 없으면 거절한다(특수 줄만 있는 묶음 금지).
- **TP-4 값:** `CombatUnitAnimationData` 생성자 셋째 인자(끝 선택, 기본 빈 목록) `specialAttacks`, 속성 `SpecialAttacks`, 고르기 원본 `AttackFor(CombatSpecialAttackKey? key)`. 특수 줄의 `CombatClipAttackData`는 시작 기준 기본(AfterLead·0)이다.
- **TP-5 특성 줄 부트 검사:** `CombatUnitAnimationRules`에 줄 하나 검사 함수 `ValidateSpecialAttack(prefab, points, row, presentation, unit)`을 새로 두고, `ValidateUnit`이 특성 줄마다 그 유닛 자신의 공격 표시로 부른다. 검사 내용은 공격 칸과 같다(이벤트 줄의 지점 = 원거리 발사 지점, 공격 칸 큐 시점이 그 줄 클립에 있는지).
- **TP-6 스킬 줄 조립 때 검사:** `CombatDisplayTables`에 `RequireSpecialAttackRows(Units, PlayerSkills)`(지금 `RequirePlayerSkillRows` 옆). 외형 표의 모든 외형에서 스킬 줄마다, 그 스킬의 공격 표시(기본·강화 모두)로 TP-5와 같은 함수를 부른다. 스킬 외형 표에 강화 목록을 읽는 조회 `LooksOf(PlayerSkillKey)`를 더한다(우리 SK 표).
- **TP-7 모양 열쇠:** `CombatAttackShape.SpecialKey`(없으면 null). `ForPlayerSkill(skill, rotation, skillKey)`는 스킬 키를 새 필수 인자로 받는다(처리기가 결과 시작 때 읽어 둔 `_skill`). `ForChildAttack`은 늘 `Trait(trait.TraitKey)`를 싣는다(줄이 없으면 일반 공격이라 다른 추가 공격 특성은 그대로).
- **TP-8 창구:** `CombatUnitPresentationWindow.TryGetAttackClip(id, key, out clip)` 하나로 바꾼다(옛 두 인자 판 지움). 부르는 곳 넷: 공격 시작 셋은 `shape.SpecialKey`, 사건 Presenter의 선행 구간 지도(`CombatSceneEventPresenter.cs:185`)는 null(WithLead 앞당김은 일반 공격만 — 설계 SA3).
- **TP-9 Event4·Event5(설계 SA7):** 번호 값 `Event4 = 4`·`Event5 = 5`, 큐 시점 `Event4 = 8`·`Event5 = 9`, 실행 신호 `ClipEvent4 = 9`·`ClipEvent5 = 10`, 이름표 메서드 `ClipEvent4()`·`ClipEvent5()`, 표 줄 둘. 툴팁·주석의 "Event1~3"·"ClipEvent~ClipEvent3"·"Event2·3"을 "Event1~5" 꼴로 고친다.
- **TP-10 범위 투사체 조립:** `TryComposeArea`의 예외를 걷고, 공격 표시가 투사체를 쏘면 원거리 조립(`CombatClipAttack.ComposeRanged`)을 쓴다. 곡사 무기 겨눔(`launchAimPoint`)은 범위에서는 넘기지 않는다(목표 하나가 없음).
- **TP-11 (설계와 다른 것) 범위 조립의 자리 값:** `ComposeRanged`도 `out CombatClipPoints points`(클립 항목·맞는 순간 항목)를 내게 한다. 포효 처리기가 쓰는 자리 값이 두 길에서 같아진다(지금 보스는 근접이라 포효 동작은 같음).
- **TP-12 (설계와 다른 것) 탄별 표시 시점:** 지금 연발 규칙은 탄별 숫자·앞 탄 피격을 "그 줄의 첫 접촉"에 모든 대상에 한꺼번에 낸다(`CombatVolleyReleasePiece` → `ContactNumbers`). 범위 부채꼴은 대상마다 닿는 시각이 달라, **그 대상의 탄이 닿을 때 그 대상 것만** 낸다 — 숫자·앞 탄 피격에 대상 하나짜리 입구(`ContactNumbersFor`·`ContactHitsFor`, `Action<int, EntityId>`)를 더하고, 범위 부채꼴은 집계 조각에 표시 입구를 넘기지 않는다. 지금 연발(아킴보 일반 공격 등)은 그대로다.
- **TP-13 부채꼴 발사:** 줄마다 한 번 부르는 발사가 대상마다 탄을 하나씩 쏘는 묶음 탄(새 `Presentation/Attack/CombatAreaVolleyShot.cs`, `ICombatShot`)을 돌려준다.
  - 목표점: 직선 = 대상 몸 중심(캐릭터·건물), 곡사 = 대상 칸. 종류마다 "한 점으로 쏘기"를 공격 종류 전략에 더한다(`CombatAttackStyle.FireAt`, 직선·곡사가 구현, 근접은 부르지 않음).
  - 접촉: 대상마다 도착 순간 그 대상 접촉. "이 탄(줄)의 마지막 접촉"은 그 줄에서 남은 비행이 0이 되는 접촉이다.
  - 몸을 못 찾은 대상은 탄 없이 그 줄의 마지막 접촉 순간에 접촉으로 넣는다(해제가 빠지지 않게).
  - 회수(`Recall`)는 남은 비행을 모두 회수한다.
- **TP-14 맞은 대상이 없을 때(Q-SA3 A):** 그 줄의 묶음 탄은 비행 없이 바로 빈 대상 접촉(`EntityId.Empty`, 마지막)과 도착을 알린다. 집계 조각이 남은 대상을 모두 해제하고 맞는 순간 신호를 낸다(근접 줄 조각 `CombatStrikePiece`와 같은 규칙).
- **TP-15 범위 대상 목록:** `ForPlayerSkill`의 경로 없는 갈래가 사건 51 결과의 `Hits`(대상 ID, 건물 여부)를 `AreaTargets`로 싣는다. 위치는 발사 순간 보인 사실에서 읽는다.
- **TP-16 스킬 처리기:** 범위 갈래는 공격 표시 종류를 거르지 않는다. 경로 갈래의 "직선 묶음만" 검사는 그대로다.
- **TP-17 (설계와 다른 것) 에셋 검사 순서:** 조립 때 스킬 줄 검사(TP-6)가 화약꽃의 공격 표시 큐까지 보므로, 지금 작업 트리의 `CombatAttack_AkimboSkill`(Event2 큐, `Akimbo_SpecialAttack`에 `ClipEvent2` 없음)은 SA-d에서 스킬 줄을 넣는 순간 **전투 진입을 멈춘다(의도한 검사)**. SA-d 확인 전에 사용자가 `ClipEvent2` 표식을 찍거나 Event2 큐를 지운다.
- **TP-18 커밋 묶음:** SA-a(새 파일 + `.meta`, 값·검사·Event4·5)는 한 커밋. SA-b·SA-c는 각각. SA-d 에셋(아킴보 묶음 줄)은 SA-a 코드 뒤에만(칸이 없으면 Unity가 값을 버림).
- **TP-19 (설계와 다른 것, 2026-11-18 사용자 "줄마다 고름") 특수 줄의 공격 표시:** 특수 줄 입력에 선택 칸 `attackPresentation`을 둔다. 특성 줄 = 고른 것(비우면 유닛 자신의 공격 표시), 스킬 줄 = 늘 비움(스킬 외형 표의 공격 표시, 넣으면 줄 검사가 거절). 검사는 실제로 쓰는 표시로 한다(특성 줄 = 부트, 스킬 줄 = 전투 조립). 계기: 난사 클립 `Akimbo_KillChain`에는 `ClipEvent`만 있는데 아킴보 자신의 공격 표시에는 Event2·3 큐가 있음.

## 2. Phase와 Task

### SA-0 착수 전 확인(코드 변경 없음)

- 작업 트리: 사용자 커밋 전 변경(`PlayerSkillVisual_PowderBlossom`·`CombatAttack_AkimboSkill`·`PlayerLoadout_1`·`CombatUnitAnimation_Bommber`·튜토리얼·글꼴·FMOD·`CombatMapAuthoring.unity`) 중 이 계획이 고치는 파일은 `CombatUnitAnimation_Akimbo.asset`(SA-d)뿐이다. 나머지는 손대지 않는다.
- 바꿀 줄의 작성자(파일 이력에 다른 작업자가 있는 것): `CombatAttackStart`(JMH)·`CombatUnitPresentationWindow`·`CombatTraitEventHandler`(천명님)·`CombatDisplayTables`(호진님·천명님·현강님)·`CombatAttackPlayback`(여럿)·`CombatMortarStyle`·`CombatClipAttack`(JMH). 줄 단위 blame으로 다시 확인하고, 다른 사람 줄이면 공유 목록에 적는다.
- 시험 참조: 바꾸는 입구(`TryGetAttackClip`·모양 `ForPlayerSkill`·`ForChildAttack`·`CombatUnitAnimationData` 생성자·`TryComposeArea`·번호 표)를 부르는 시험은 0이다(2026-11-18 grep, `CombatViewCommandData.ForPlayerSkill`는 다른 형식). 열거 값을 더해도 `StructureHitPresentationTests`는 그대로 컴파일된다.

### SA-a 값·검사(화면 변화 없음)

- **Ta.1** 새 `CombatSpecialAttack.cs`(TP-1).
- **Ta.2** `CombatUnitAnimationSO`: 칸 `specialAttacks`(머리말 "특수 공격 — 스킬·특성 전용 동작(줄 없으면 일반 공격)", 툴팁), `CreateData`가 줄을 읽고 TP-2·TP-3 검사.
- **Ta.3** `CombatUnitAnimationData`: TP-4.
- **Ta.4** `CombatUnitAnimationRules`: `ValidateSpecialAttack`, `ValidateUnit`의 특성 줄 검사(TP-5). 공격 칸 검사와 같은 내부 함수(`RequireAttackEvents`·큐 시점 검사)를 부른다.
- **Ta.5** Event4·Event5(TP-9): `CombatClipTimings.cs`·`CombatCueAnchor.cs`·`CombatPieceStart.cs`·`CombatAnimationEvents.cs`·`CombatClipEventIds.cs`·`CombatClipEventSignals.cs`, 툴팁·주석.
- **Ta.6** `PlayerSkillVisualTable`: 조회 `LooksOf(PlayerSkillKey)`(TP-6에서 씀).
- **Ua(사용자, Unity):**
  1. 컴파일, 부트 DB 생성 통과.
  2. 클립 묶음 인스펙터에 "특수 공격" 목록이 보이고 비어 있다.
  3. 큐 시점·이벤트 줄 고르기에 Event4·Event5가 보인다.
  4. 전투가 지금과 같다(아킴보 일반 공격·화약꽃·난사 그대로 — 화약꽃은 작업 트리 공격 표시 때문에 지금처럼 예외일 수 있음).

### SA-b 고르기(줄이 없으면 화면 변화 없음)

- **Tb.1** `CombatAttackShape`: `SpecialKey`, `ForPlayerSkill` 셋째 인자, `ForChildAttack` 특성 키(TP-7).
- **Tb.2** 창구 `TryGetAttackClip(id, key, out clip)`, 부르는 곳 넷(TP-8).
- **Tb.3** `CombatAttackStart`: `TryBegin`·`TryComposeArea`가 `shape.SpecialKey`로 클립을 고른다.
- **Tb.4** `CombatPlayerSkillEventHandler`: `ForPlayerSkill(skill, rotation, _skill)`.
- **Tb.5** `CombatDisplayTables.RequireSpecialAttackRows`(TP-6).
- **Ub(사용자, Unity):**
  1. 컴파일, 전투 진입 통과, 전투가 지금과 같다.
  2. (선택, 커밋하지 않는 시험) 아킴보 묶음에 특성 줄(`KillChainAttack` → 아무 클립)을 넣으면 난사 추가 공격만 그 클립으로 나오고 일반 공격은 그대로다.
  3. (선택) 그 줄 클립에 없는 표식을 공격 표시 큐가 고르면 부트가 멈추고 문구에 유닛·줄이 나온다.

### SA-c 범위 투사체

- **Tc.1** `CombatClipAttack.ComposeRanged`: `out CombatClipPoints points`(TP-11). 부르는 곳(공격 시작)은 버린다.
- **Tc.2** `CombatAttackStart.TryComposeArea`: 예외 걷기, 투사체면 원거리 조립 + 부채꼴 발사(TP-10).
- **Tc.3** `CombatAttackShape.AreaTargets`(TP-15).
- **Tc.4** 새 `Presentation/Attack/CombatAreaVolleyShot.cs`, `CombatAttackStyle.FireAt`(직선·곡사 구현), `CombatAttackPlayback.FireAreaShot`(TP-13·TP-14).
- **Tc.5** `CombatVolleyDamageNumbers.ContactNumbersFor`·`CombatVolleyContactHits.ContactHitsFor`, 부채꼴이 대상마다 부름(TP-12).
- **Tc.6** `CombatPlayerSkillEventHandler` 범위 갈래 주석·검사(TP-16).
- **Uc(사용자, Unity):**
  1. 컴파일.
  2. 화약꽃(지금 작업 트리 공격 표시 = 직선 탄): 예외 없이 일반 공격 클립 Event1에 맞은 대상마다 탄이 날아가고, 닿는 대상부터 숫자·피격이 나온다.
  3. 맞은 대상이 없을 때 탄 없이 클립·범위 강조만 나오고 다음 사건으로 넘어간다.
  4. 처치로 다시 폭발할 때마다 같은 연출이 반복된다(만개는 범위가 넓어짐).
  5. 단죄(기절) 강화도 같다.
  6. 마탄(경로 스킬)·포효·일반 공격은 그대로다.

### SA-d 에셋·문서·검토

- **Td.0(사용자, 먼저):** `Akimbo_SpecialAttack`에 `ClipEvent2` 표식을 찍거나 `CombatAttack_AkimboSkill`의 Event2 큐를 지운다(TP-17). 두 번 쏘려면 이벤트 줄 Event2(지점 2)도 넣는다.
- **Td.1** `CombatUnitAnimation_Akimbo.asset`: 특수 줄 하나 — 스킬 `PowderBlossom`(1), 본 단계 몸 `Akimbo_SpecialAttack`(GUID `8a0b9b9888c0c20469692cf511473374`), 탑승물·부속 없음, 이벤트 줄 비움(기본 Event1), 배율 1, 블렌드 끔. 난사 줄은 클립이 오면 같은 꼴로 더한다.
- **Td.2** 문서: 폴더 배치 안내(새 파일 둘·§2 규칙 "스킬·특성 전용 공격 동작은 클립 묶음의 특수 줄"), 설계 §9 구현 메모, 포효 설계 RA9에 "대신함(2026-11-18 특수 공격 동작 설계)", 이펙트·소리 창구 안내(특수 줄·Event4·5), 클립 칸 설계 CS 머리말 한 줄(스킬 전용 클립 칸 = 이 설계).
- **Td.3** 공유(미전달): 민형님 클립 이름표 메모에 `ClipEvent4`·`ClipEvent5`와 특수 클립도 같은 규칙, 호진님 클립 메모에 묶음 칸 `specialAttacks`. 다른 작업자 줄을 바꿨으면 그 사람 메모에.
- **Td.4** 묶음 끝 검토(새 에이전트 하나, 7기준).
- **Ud(사용자, Unity):**
  1. 전투 진입 통과(Td.0 뒤).
  2. 화약꽃이 `Akimbo_SpecialAttack`으로 나오고, 이벤트마다 맞은 대상마다 탄이 날아간다.
  3. 아킴보 일반 공격·난사는 일반 공격 클립 그대로다(난사 줄 없음).
  4. 다른 유닛·마탄·포효는 그대로다.

## 3. 범위 밖

- 난사 전용 클립 연결(클립이 오면 Td.1과 같은 꼴로 한 줄), 특성 추가 공격 소리(Q-SA6 A — 특성 사운드 창구 작업), 스킬 투사체 미리 만들기(첫 사용 때 풀이 만들어 작은 끊김이 있을 수 있음 — 다음 후보), 강화마다 다른 클립(Q-SA1 A).

## 4. 실행 기록

사용자 지시 "SA-d 까지 진행해"(2026-11-18)로 Phase를 이어 했다. 모두 컴파일 미확인(전투 View라 MSBuild 없음), 새 시험 없음, 시험 변경 없음(시험 참조 0 — SA-0 grep 그대로).

### 4.1 SA-0(코드 변경 없음)

- 작업 트리: 사용자 커밋 전 변경 중 이 계획이 고친 에셋은 `CombatUnitAnimation_Akimbo.asset`뿐이다. 계획 뒤 바뀐 것: `Akimbo_SpecialAttack`(GUID `8a0b9b98…`)은 `Akimbo_KillChain`으로 이름이 바뀌었고(난사용), 화약꽃용 새 클립 `Akimbo_SkillAttack`(GUID `e80b52b9…`)이 생겼다. 그래서 Td.1의 클립 GUID는 스킬 = `e80b52b9…`, 난사 = `8a0b9b98…`로 바꿔 넣었다.
- 다른 작업자 줄: 바꾼 줄은 모두 우리 줄이다(`CombatTraitEventHandler`·`CombatDisplayTables`의 다른 작업자 줄은 건드리지 않음 — 공유할 것 없음).

### 4.2 SA-a 값·검사

- 새 `DataBaseSystem/Data/View/CombatPresentation/CombatSpecialAttack.cs`(+ `.meta`, GUID `2b680e53…`): 조건·열쇠·줄 입력·줄 값. 줄 입력 검사(TP-2): 조건 정의·키 None·다른 키 칸 값·빈 동작·스킬 줄의 공격 표시(TP-19).
- `CombatUnitAnimationSO`: 칸 `specialAttacks`, `CreateData`가 줄을 읽고 "공격 칸 없이 특수 줄" 거절(TP-3). 같은 조건 두 줄은 값 생성자가 거절.
- `CombatUnitAnimationData`: 셋째 선택 인자, `SpecialAttacks`·`TryGetSpecialAttack`·`AttackFor`(TP-4).
- `CombatUnitAnimationRules.ValidateSpecialAttack(prefab, row, presentation, unit)`(TP-5, 계획과 다른 점: 지점을 받지 않고 프리팹에서 읽음) — 공격 표시 종류·이벤트 줄(원거리 지점·지연, 근접 같은 이벤트)·큐 지점 자리·큐 시점 표식·지점 소속. `ValidateUnit`이 특성 줄마다 `row.Presentation ?? 유닛 공격 표시`로 부름. 지점 소속 검사는 `RequireOwnedEventPoints` 하나로 꺼냄.
- Event4·Event5(TP-9): 값 넷 + 표 줄 둘, 툴팁·주석의 "Event1~3"을 "Event1~5"로(DB 입력 일곱 파일·View 셋).
- `PlayerSkillVisualTable.LooksOf`·`PlayerSkillVisualData.Looks`(TP-6에서 씀).

### 4.3 SA-b 고르기

- `CombatAttackShape.SpecialKey`·생성자 끝 선택 인자, `ForPlayerSkill(skill, rotation, skillKey)`, `ForChildAttack`이 `Trait(trait.TraitKey)`(TP-7).
- 창구 `TryGetAttackClip(id, key, out clip, out special)` 하나(옛 두 인자 판 지움). 부르는 곳 넷(공격 시작 셋 = 모양 열쇠, 선행 구간 지도 = null, TP-8). 계획과 다른 점: 줄도 함께 돌려줌(특성 줄의 공격 표시 때문, TP-19).
- `CombatAttackStart`: 공격 표시 고르기 `ResolveSettings` 한 곳(일반·범위 공용).
- `CombatPlayerSkillEventHandler`: `ForPlayerSkill(…, _skill)`.
- `CombatDisplayTables.RequireSpecialAttackRows(Units, PlayerSkills)`(TP-6): 외형마다 묶음을 만들어 스킬 줄을 스킬 외형 모습 모두로 검사.

### 4.4 SA-c 범위 투사체

- `CombatClipAttack.ComposeRanged`: `out CombatClipPoints points`(lead 뒤, TP-11). 공격 시작의 일반 원거리 길은 버림.
- `CombatAttackStart.TryComposeArea`: 예외를 걷고 투사체면 원거리 조립 + 부채꼴, 곡사 겨눔 없음(TP-10). 범위의 공격 표시 고르기는 근접 표시면 늘 그대로(지금과 같음), 투사체 표시는 유닛이 원거리일 때만(계획과 다른 점 — 근접 유닛 클립에는 발사 지점이 없음).
- `CombatAttackShape.AreaTargets`(경로 없는 사건 51의 `Hits` 대상, TP-15).
- 새 `Presentation/Attack/CombatAreaVolleyShot.cs`(+ `.meta`, GUID `cad10795…`)·대상 찾기 `CombatAreaTargetLocator`, `CombatAttackStyle.FireAt`(직선·곡사), 맥락 `ContactProgress`, `CombatAttackPlayback.FireAreaShot`, 보인 사실 `TryGetAnchorCell`(TP-13·TP-14).
- `CombatVolleyDamageNumbers.ContactNumbersFor`·`TargetOf`, `CombatVolleyContactHits.ContactHitsFor`(TP-12, 계획과 다른 점: `Action<EntityId>` — 대상마다 몇 번째 탄인지 입구가 셈).
- 스킬 처리기 주석(TP-16).

### 4.5 SA-d 에셋·문서

- Td.0(사용자)은 하지 않은 채 진행했다 — 지금 작업 트리에서 멈출 곳은 설계 §9 마지막 항목(SkillAttack `ClipEvent` 둘, KillChain 표식 부족, `CombatAttack_Akimbo` Event3 대 `Akimbo_Attack`).
- Td.1: 아킴보 묶음에 줄 둘(스킬 화약꽃 = `Akimbo_SkillAttack`, 난사 = `Akimbo_KillChain`, 이벤트 줄·공격 표시 비움)을 넣었다. 난사 줄은 검토 뒤 뺐다(§4.8).
- Td.2·Td.3: 아래 §4.6.


### 4.6 SA-d 문서·공유

- 폴더 배치 안내: 갱신 줄, `Presentation/Attack/` 줄에 `CombatAreaVolleyShot`, §2 새 규칙 "스킬·특성 전용 공격 동작"·"공격 동작·범위 공격" 줄 고침.
- 설계 §9 구현 메모, 포효 설계 RA9에 "대신함", 클립 칸 설계 머리말 한 줄, 이펙트·소리 창구 안내(제목·시점 표·특수 줄·범위 투사체), 사운드 작업자 안내(시점 이름 Event1~5).
- 공유(미전달): 민형님 클립 칸 메모 §6(`ClipEvent4`·`ClipEvent5`, 특수 클립도 같은 이름표 규칙, `Akimbo_SkillAttack` `ClipEvent` 둘), 호진님 클립 메모 §13(묶음 칸 `specialAttacks`, Event4·5, `LooksOf`). 다른 작업자 줄을 바꾼 곳이 없어 그 밖의 공유는 없다.

### 4.7 묶음 끝 검토(Td.4, 새 에이전트 하나, 읽기 전용·정적)

- 컴파일 오류 후보 없음(바뀐 서명의 호출처·using·이름 모호성·out 확정 대입·메서드 그룹 변환·열거 값·두 번호 표 정적 검사·시험 참조·아킴보 에셋 YAML 칸 이름을 대조).
- **높음(에셋):** ① `Akimbo_SkillAttack`의 `ClipEvent` 둘 → 부트 DB 생성이 멈춤(사용자 에셋, 설계 §9). ② 난사 줄(공격 표시 비움 = `CombatAttack_Akimbo`, HEAD에도 Event2 큐 있음)과 `Akimbo_KillChain`(`ClipEvent`만) → 사용자 에셋을 HEAD로 되돌려도 **이번에 넣은 난사 줄만으로 부트가 멈춤**. 고칠 길: 난사 줄에 Event1만 쓰는 공격 표시 지정 / KillChain에 `ClipEvent2`(·3) 표식 / 준비될 때까지 줄 빼기.
- **낮음:** L1 대상마다 "마지막 탄"을 해제(줄 순서)와 표시(대상별 도착 횟수)가 따로 정함 — 한 대상에 뒤 줄 탄이 앞 줄 탄보다 먼저 닿으면 Core 피격 뒤 숫자가 하나 더 뜸(지금 아킴보는 줄 하나라 나지 않음). L2 포효도 `TryComposeArea`를 써서 투사체 표시면 예외 대신 탄 없는 원거리 조립(비행·착탄 소리만)으로 감(지금 보스는 근접이라 잠복). L3 맞은 대상 없는 원거리 범위 줄도 비행·착탄 소리가 나고, 대상이 여럿이어도 착탄 소리는 줄마다 한 번. L4 `RequireSpecialAttackRows`가 전투 조립마다 모든 외형의 묶음을 다시 만듦(에디터 곡선 검사 포함). L5 `ForChildAttack`이 특성 키 None이면 예외. L6 `Fire` 도중 예외 때 쏜 탄 회수 안 함(어차피 F1).
- 7기준(검토자): SSOT 7.5(공격 표시 고르기 세 곳 — 부트 `row.Presentation ?? attack`·런타임 `ResolveSettings`·조립 `looks[l].Attack`, 안 쓰는 `AttackFor`를 창구가 다시 씀, `Contains`·`IsTarget` 같은 함수, L1) · SOLID 8.0 · FW 9.0 · 독립성 7.5(L2, 높음 ②) · 캡슐화 8.5 · C#/Unity 8.0(L4) · If/Tick 8.5 = **약 8.1~8.3**.
- 반영: §4.8.

### 4.8 검토 반영(2026-11-18 사용자 "권장대로 반영", 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

- 난사 줄 빼기(`CombatUnitAnimation_Akimbo.asset`) — 스킬 줄만 남음.
- L1: `CombatVolleyReleasePiece` 새 선택 인자 `targetFeedback`(대상 접촉마다, 푸는 접촉·이미 푼 대상이면 참), `CombatClipRangedAttack.Add`·`CombatClipAttack.ComposeRanged` 끝 선택 인자로 전달. `CombatAreaVolleyShot`·`FireAreaShot`에서 표시 인자를 걷음. `ContactHitsFor(source, count, version)`(대상 순번·목록 검사 걷음, `IsTarget` 삭제). 공격 시작 `AreaContactFeedback`이 `Action<EntityId, bool>`(숫자는 늘, 앞 탄 피격은 푸는 접촉이 아닐 때만).
- L2: `AreaTargets` null = 맞은 대상을 싣지 않는 모양, `TryComposeArea`의 투사체 길은 그런 모양이면 예전 문구로 예외, `FireAreaShot`도 검사.
- SSOT: `CombatSpecialAttackData.PresentationFor`(부트 `ValidateUnit`·조립 `RequireSpecialAttackRows`·재생 `ResolveSettings`), `CombatUnitAnimationData.AttackFor(key, out special)`(창구가 부름).
- L4: `CombatSpecialAttackMotionInput.IsSkill`·`CombatUnitAnimationSO.HasSkillRows`·`UnitVisualData.HasSkillSpecialAttacks`(입력만 봄), `RequireSpecialAttackRows`가 그 외형만 묶음 값을 만듦.
- 그대로: L3·L5·L6.
