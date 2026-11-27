# 전투 특수 공격 동작(스킬·특성 전용 클립) 설계 초안

- 작성: 2026-11-18
- 상태: **결정 완료(2026-11-18 사용자 "권장안대로" = Q-SA1~Q-SA5 A, Q-SA6 A — 특성 사운드 창구는 추후). SA-a~SA-d 코드·에셋·문서 완료(2026-11-18 사용자 "SA-d 까지 진행해", 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Unity 확인 Ua~Ud 대기) — 구현 메모 §9. Task 계획 [special-attack-motion-plan](../plans/2026-11-18-combat-special-attack-motion-plan.md)(SA-0~SA-d, TP-1~TP-19).**
- 요청: 사용자 "아킴보 스킬이랑 난사 특성에 기존 Attack이랑 다른 애니메이션이 들어간다" → "스킬과 난사는 다른 클립, 아킴보 스킬은 범위에 데미지가 들어가지만 투사체가 날아가게 할 거라 예외를 빼야 함, 권장 구조 쓰자".
- 정한 것(사용자, 2026-11-18):
  - 동작 자리는 **유닛 클립 묶음**(`CombatUnitAnimationSO`)에 둔다. 11-17 포효 설계 RA9의 결정(Q-D A "스킬 동작은 `PlayerSkillVisual`에", "특성 줄에는 동작을 두지 않음")을 이 설계가 대신한다.
  - 화약꽃 스킬과 난사는 서로 다른 클립을 쓴다.
  - 화약꽃은 범위 피해 그대로, 투사체가 날아가는 모습을 낸다. 범위 공격의 "투사체 없는 묶음이어야 한다" 예외를 걷는다.

## 1. 지금 코드(사실)

- **스킬(사건 51):** `CombatPlayerSkillEventHandler`가 스킬 외형 표(`PlayerSkillVisual`)의 (스킬, 강화) 줄에서 공격 표시(이펙트·투사체)만 읽는다. 몸 동작은 `CombatAttackStart`가 시전자의 일반 공격 칸(`CombatUnitPresentationWindow.TryGetAttackClip` → 클립 묶음 `Attack`)에서 꺼낸다.
  - 경로가 있는 스킬(마탄)은 `TryBegin` → 원거리 조립, 직선 투사체 묶음만 받는다(`CombatPlayerSkillEventHandler.cs:88`).
  - 경로가 없는 스킬(화약꽃)은 `TryBeginArea` → `TryComposeArea` → 근접 조립(맞는 순간 모두 해제). 받은 공격 표시에 투사체가 있으면 예외를 던진다(`CombatAttackStart.cs:128`).
- **화약꽃(Core `PowderBlossomCalculator`):** 시전자 칸을 가운데로 한 마름모꼴 범위(시전자 칸 제외), 고르는 점이 없다. 처치가 나면 다시 폭발하고(만개는 범위가 넓어짐), 폭발마다 사건 51이 하나씩 온다(`ordinal`). 메인은 아킴보(에블린)다.
- **난사(처치 연쇄, `TraitKey.KillChainAttack`):** 처치한 적 1명마다 추가 공격 1회. `CombatTraitEventHandler`가 `CombatAttackShape.ForChildAttack(effects, trait)`로 모양을 만들어 `CombatAttackStart.TryBegin(childShape, null, …)`을 부른다. 공격 표시·클립 모두 발동 유닛 자신의 일반 공격이다. 지금 이 특성을 가진 유닛은 아킴보 하나다.
- **클립:** `Akimbo_SpecialAttack.anim`(2.58초, `ClipStart` 0·`ClipEvent` 1.29·`ClipEnd` 2.58)이 있고 어느 묶음에도 연결되지 않았다. 난사용 클립은 아직 없다(아킴보 폴더 클립은 Attack·Hit·Idle·Landing·SpecialAttack 다섯).
- **작업 트리(커밋 전, 사용자 작업):** 새 `CombatAttack_AkimboSkill.asset`(직선 투사체 `CombatProjectile_Bullet`, Event1 이펙트(지점 0)·Event2 이펙트(지점 2))을 `PlayerSkillVisual_PowderBlossom`의 기본·강화 두 줄이 가리킨다. 지금 코드로는 화약꽃을 쓰면 위 예외로 멈춘다. `Akimbo_SpecialAttack`에는 `ClipEvent2`가 없어 Event2 큐는 시작하지 못한다.

## 2. 설계

### SA1 클립 묶음의 특수 공격 동작 줄

- `CombatUnitAnimationSO`에 목록 `specialAttacks`를 더한다. 줄 하나 = **조건 + 동작**.
  - 조건: 종류 `CombatSpecialAttackTrigger`(`Skill = 1`·`Trait = 2`) + 스킬 키(`PlayerSkillKey`) 또는 특성 키(`TraitKey`). 종류에 맞지 않는 키 칸은 비워야 한다(검사).
  - 동작: 공격 칸과 같은 `CombatClipMotionInput`(앞·본·뒤 단계, 이벤트 줄, 재생 배율, 블렌드). 이벤트 줄의 뜻도 공격 칸과 같다(원거리 = 줄마다 한 발, 근접 = 줄마다 맞는 순간).
  - 시작 기준(`motionStart`)은 줄에 두지 않는다. 특수 공격은 늘 기본(AfterLead, 지연 0)이다.
- 값: `CombatUnitAnimationData.SpecialAttacks`(열쇠 → `CombatClipAttackData`). 같은 열쇠 두 줄·정의되지 않은 키는 `CreateData`에서 거절한다.
- 클립은 모델에 묶인 사실이라 모델과 같은 자리(클립 묶음)에 둔다. 모델을 바꾸면 묶음 하나만 확인하면 된다. 스킬과 특성이 같은 규칙 하나를 쓴다.

### SA2 공격 모양에 특수 공격 열쇠

- 새 값 `CombatSpecialAttackKey`(종류 + 키, DB 쪽 `DataBaseSystem/Data/View/CombatPresentation/`).
- `CombatAttackShape`에 `SpecialKey`(없으면 null)를 더한다.
  - `ForPlayerSkill(skill, rotation, skillKey)` → `Skill(skillKey)`. 스킬 키는 처리기가 결과 시작 때 읽어 둔 값을 넘긴다(지금 `_skill`).
  - `ForChildAttack(start, trait)` → `Trait(trait.TraitKey)`.
  - 일반 공격·포효·조기 공격은 없음.

### SA3 클립 고르기 한 곳

- 규칙 원본은 `CombatUnitAnimationData.AttackFor(CombatSpecialAttackKey? key)` 하나: 열쇠가 있고 그 줄이 있으면 그 줄, 아니면 일반 공격 칸.
- 창구 `TryGetAttackClip(id, key, out clip)`이 이것을 부른다. `CombatAttackStart`의 `TryBegin`·`TryComposeArea`가 `shape.SpecialKey`를 넘긴다. 조기 공격(WithLead 앞당김, `TryBeginDeferred`)은 일반 공격 사건만이라 열쇠 없이 그대로다.
- 줄이 없으면 지금과 같다(일반 공격 클립). 그래서 에셋을 넣기 전에는 화면 변화가 없다.

### SA4 범위 공격의 투사체

- `TryComposeArea`의 예외를 걷는다. 받은 공격 표시가 투사체를 쏘면 근접 조립 대신 원거리 조립을 쓰고, 발사만 범위용으로 바꾼다.
  - 이벤트 줄마다 **맞은 대상 모두에게 한 발씩** 쏜다(부채꼴, Q-SA2 권장). 해제는 지금 연발 규칙 그대로다 — 대상마다 그 대상을 맞히는 마지막 줄의 접촉에서 해제, 앞 줄의 접촉은 탄별 숫자·앞 탄 피격(`CombatVolleyReleasePiece`·관통·죽음의 손 설계 D6).
  - 대상 = 사건 51 결과의 `Hits`(캐릭터·건물). 범위 모양(`ForPlayerSkill`의 경로 없는 갈래)이 대상 목록을 싣는다. 목표점은 직선 = 대상 몸 중심, 곡사 = 대상 칸.
  - 맞은 대상이 없으면 쏘지 않는다(Q-SA3 권장). 클립·범위 강조·큐는 그대로 나고, 마지막 줄의 이벤트 순간에 출처를 모두 해제한다.
- `CombatPlayerSkillEventHandler`의 범위 갈래는 공격 표시 종류를 거르지 않는다(근접·직선·곡사 모두). 경로 갈래의 "직선 묶음만" 검사는 그대로다.
- 포효는 늘 보스 자신의 근접 공격 표시라 바뀌지 않는다.

### SA5 검사 자리

- **특성 줄:** 부트(외형 표 검사 `CombatUnitAnimationRules.ValidateUnit`)에서 공격 칸과 같은 함수로 본다. 그 유닛 자신의 공격 표시로 친다 — 클립 규칙(표식·루프·루트 곡선·부속), 이벤트 지점(원거리면 줄마다 지점), 공격 칸 큐 시점이 그 줄 클립에 있는지.
- **스킬 줄:** 스킬 외형(공격 표시)이 다른 표라 부트의 외형 검사에서는 볼 수 없다. 전투 조립 때(`CombatDisplayTables`, 지금 `RequirePlayerSkillRows` 자리) 외형 표의 스킬 줄마다 그 스킬의 공격 표시(기본·강화 모두)로 같은 함수를 부른다(Q-SA5 권장).
- 클립 규칙 자체(표식·루프 등)는 두 줄 모두 묶음 `CreateData`·부트에서 본다.

### SA6 에셋

- 아킴보 클립 묶음에 스킬 줄 하나(화약꽃 = `Akimbo_SpecialAttack`). 난사 줄은 클립이 오면 더한다.
- `CombatAttack_AkimboSkill`의 Event2 큐를 쓰려면 `Akimbo_SpecialAttack`에 `ClipEvent2`를 찍어야 한다(쏘는 순간이 둘이면 이벤트 줄도 둘). 시각은 사용자가 정한다.
- 줄이 생기면 화약꽃 강화 셋(기본·만개·단죄)이 모두 같은 클립을 쓴다(Q-SA1 권장).

### SA7 클립 이벤트 번호 Event4·Event5 더하기(2026-11-18 사용자 질문 "attackEffect 큐에서 anchor Event4, 5 추가해도 되나")

- 클립 이벤트 번호는 표 하나로 짜여 있어(작은 묶음 설계 SB2, `CombatClipEventIds` 머리말) 새 번호는 **값 넷 + 표 줄 둘**만 더한다. DB 읽기·시각 검사·큐 규칙·커서·재생·조각·기준 시점 표(`CombatCueAnchors`)는 고치지 않는다.
  - `CombatClipEventId` `Event4 = 4`·`Event5 = 5`.
  - `CombatCueAnchor` `Event4 = 8`·`Event5 = 9`(3은 옛 Hit이라 쓰지 않음).
  - `CombatPieceSignal` `ClipEvent4 = 9`·`ClipEvent5 = 10`(5는 옛 MotionCue, 8은 Contact).
  - `CombatAnimationEvents`의 이름표 메서드 `ClipEvent4()`·`ClipEvent5()`(애니메이션 이벤트 함수 이름).
  - `CombatClipEventIds`·`CombatClipEventSignals`에 줄 하나씩.
- 툴팁·주석의 "Event1~3"·"ClipEvent~ClipEvent3" 문구를 "Event1~5"로 고친다(공격 표시·클립 묶음·이벤트 줄·외형 소리 줄 등).
- 새 값이라 에셋을 옮기지 않는다. 쓰려면 그 클립 본 단계 몸 클립에 `ClipEvent4`·`ClipEvent5` 표식을 찍는다. 이펙트·흔들림·플래시 큐와 유닛 소리 줄, 이벤트 줄(원거리 = 한 발)이 모두 같은 번호를 고를 수 있다.
- SA-a에 함께 넣는다(화면 변화 없음).

## 3. 보이는 동작 차이

| 무엇 | 지금 | 바꾼 뒤 |
|---|---|---|
| 화약꽃(아킴보) | 일반 공격 클립, 맞는 순간 범위 한 번에 맞음. 투사체 묶음이면 예외로 멈춤 | 스킬 줄 클립. 투사체 묶음이면 이벤트 줄마다 맞은 대상마다 탄이 날아가 닿는 순간 맞음 |
| 화약꽃 다시 폭발 | 폭발마다 일반 공격 클립 | 폭발마다 스킬 줄 클립(Q-SA4 권장) |
| 난사 | 일반 공격 클립 | 난사 줄이 있으면 그 클립, 없으면 지금 그대로 |
| 그 밖의 공격·포효·마탄 | — | 같음(줄이 없음) |

## 4. 정할 것(권장은 모두 A)

- **Q-SA1 스킬 줄 열쇠:** A 스킬 키 하나(강화 공용) / B (스킬, 강화) 쌍.
- **Q-SA2 범위 투사체 발사:** A 이벤트 줄마다 맞은 대상 모두에게 한 발씩(연발 규칙 그대로) / B 대상마다 한 발, 대상을 이벤트 줄에 번갈아 나눔 / C 영향 칸마다 한 발.
- **Q-SA3 맞은 대상이 없을 때:** A 쏘지 않음(클립·강조·큐만) / B 영향 칸 몇 곳으로 빈 탄.
- **Q-SA4 화약꽃 다시 폭발:** A 폭발마다 스킬 줄 클립 / B 첫 폭발만 클립, 다시 폭발은 탄만(클립 없이). 2.58초 클립이라 처치가 이어지면 그만큼 길어진다.
- **Q-SA5 스킬 줄 검사 시점:** A 전투 조립 때(스킬 외형 표와 대조) / B 부트 View DB 생성 때(표 둘 교차 검사를 새로 만듦).
- **Q-SA6 난사 추가 공격 소리:** A 지금처럼 없음(유닛 소리 계획 TP-7) / B 특수 줄에 소리 줄.
  - **정함(2026-11-18 사용자 "특성 사운드 창구 작업 추후 진행"): A.** 이 설계에서는 특수 줄에 소리 칸을 두지 않는다. 특성 추가 공격의 소리는 특성 사운드 창구 작업에서 따로 정한다.

## 5. 7기준 점검(예상, 알려진 문제 기준)

- SSOT: 클립 고르기 규칙 한 곳(`AttackFor`), 검사 함수는 공격 칸과 하나. 스킬 줄 검사만 부트와 조립 두 자리로 나뉜다(Q-SA5 B면 한 자리).
- SOLID·독립성: 새 조건 종류는 열거 값 한 줄 + 모양 생성 한 줄. 조립·재생기는 열쇠를 모른다.
- FW 계약: Factory·Framework 변경 없음 예상.
- 캡슐화: 열쇠 값은 DB 쪽 형식, 모양은 실어 나르기만 한다.
- If/Tick: 고르기는 공격 시작 때 한 번, 매 프레임 일 없음.
- 예상 약 8.6.

## 6. Phase(안)

1. **SA-a 값·검사:** 묶음 줄·열쇠 값·데이터·`CreateData` 검사, 특성 줄 부트 검사, 클립 이벤트 번호 Event4·5(SA7). 화면 변화 없음.
2. **SA-b 고르기:** 모양 열쇠·창구·공격 시작, 특성·스킬 처리기 연결, 스킬 줄 조립 때 검사. 줄이 없으면 화면 변화 없음.
3. **SA-c 범위 투사체:** 예외 걷기·범위 대상 목록·부채꼴 발사.
4. **SA-d 에셋·문서·검토:** 아킴보 스킬 줄, 공유 메모, 포효 설계 RA9에 대신함 표시, 묶음 끝 검토.

## 7. 다른 작업자 줄·공유

- 고칠 파일은 모두 전투 View·View DB의 우리 줄로 보인다(착수 전 blame으로 다시 확인).
- 공유(착수 뒤): 민형님 — 특수 클립도 `ClipStart`·`ClipEvent`·`ClipEnd` 이름표 규칙(클립 이름표 메모에 한 줄). 호진님 — 클립 묶음 SO에 칸이 늘었다는 것(클립 메모에 한 절).

## 8. 범위 밖

- 끌어오기 동작(`CowBoy_PullBack`은 이미 공격 앞 단계), `Akimbo_Landing`, 피격·사망 특수 동작.
- 스킬 강화마다 다른 클립(Q-SA1 B를 고르면 범위 안).

## 9. 구현 메모(2026-11-18, SA-a~SA-d, 컴파일 미확인)

- **값(SA1·SA7):** 새 `DataBaseSystem/Data/View/CombatPresentation/CombatSpecialAttack.cs` — 조건 열거 `CombatSpecialAttackTrigger`(Skill 1·Trait 2), 열쇠 `CombatSpecialAttackKey`, 줄 입력 `CombatSpecialAttackMotionInput`, 줄 값 `CombatSpecialAttackData`. 클립 묶음 SO 칸 `specialAttacks`(머리말 "특수 공격"), 값 `CombatUnitAnimationData.SpecialAttacks`·고르기 원본 `TryGetSpecialAttack`·`AttackFor`. 번호 Event4·Event5는 값 넷(번호 4·5, 큐 시점 8·9, 신호 9·10, 이름표 `ClipEvent4`·`ClipEvent5`) + 표 줄 둘이고, 읽기·재생·검사는 바꾸지 않았다(표 구조 SB2).
- **줄마다 공격 표시(계획 TP-19, 2026-11-18 사용자 "줄마다 고름"):** 특성 줄은 `attackPresentation`을 고를 수 있다(비우면 유닛 자신의 것). 스킬 줄은 비워야 한다(스킬 외형 표의 공격 표시를 씀, 넣으면 줄 검사가 거절). 검사는 실제로 쓰는 표시로 한다 — 특성 줄 = 부트 외형 검사(`CombatUnitAnimationRules.ValidateSpecialAttack`), 스킬 줄 = 전투 조립(`CombatDisplayTables.RequireSpecialAttackRows`, 스킬 외형 `LooksOf`의 강화 없음 + 강화 줄 모두).
- **고르기(SA2·SA3):** 공격 모양 `SpecialKey`(스킬 = `ForPlayerSkill` 셋째 인자, 난사 등 = `ForChildAttack`의 특성 키), 창구 `TryGetAttackClip(id, key, out clip, out special)` 하나. 공격 표시 고르기 규칙은 `CombatAttackStart.ResolveSettings` 한 곳(일반·범위 공용): 특수 줄 있음 = 줄이 고른 것 → 받은 것 → 유닛 자신의 것, 없음 = 지금 규칙(계열이 다르면 경고 뒤 유닛 자신의 것). 범위 공격은 근접 표시면 늘 받은 표시 그대로다(지금까지와 같음). 선행 구간 지도(`CombatSceneEventPresenter`)는 열쇠 없이 공격 칸만 본다.
- **범위 투사체(SA4):** `TryComposeArea`의 예외를 걷고, 표시가 투사체를 쏘면 원거리 조립(`ComposeRanged`, 이제 `out CombatClipPoints points`)에 부채꼴 발사(`CombatAttackPlayback.FireAreaShot` → 새 `Presentation/Attack/CombatAreaVolleyShot.cs`)를 넣는다. 이벤트 줄마다 맞은 대상(`CombatAttackShape.AreaTargets` = 사건 51 `Hits`)마다 한 발, 한 발은 종류 전략 `CombatAttackStyle.FireAt`(직선 = 대상 기준 칸을 발사 높이로 올린 점·몸 접촉, 곡사 = 그 칸 착탄). 줄의 마지막 접촉 = 남은 비행이 0이 되는 접촉, 위치를 못 찾은 대상은 그 순간 탄 없이 접촉, 대상 없음 = 비행 없이 빈 대상 마지막 접촉. 탄별 숫자·앞 탄 피격은 대상마다 닿을 때(`ContactNumbersFor`·`ContactHitsFor`, 대상마다 몇 번째 탄인지 셈), 범위 집계 조각에는 표시 입구를 넘기지 않는다(TP-12).
- **계획과 다른 점:** ① `ValidateSpecialAttack`은 지점 대신 프리팹에서 이벤트 지점을 스스로 읽는다(조립 때 부르는 곳이 지점을 몰라서). ② 대상별 표시 입구는 `Action<EntityId>`(대상마다 순번을 셈 — 줄 순번을 받지 않음, 줄은 시각 순으로 쏘아 대상마다 닿는 순서가 같음). ③ 범위 공격의 표시 고르기에 "투사체 표시 + 근접 유닛이면 경고 뒤 유닛 자신의 것"을 더했다(근접 유닛 클립에는 발사 지점이 없어 부채꼴을 쏠 수 없음). ④ 조기 공격(WithLead 앞당김)도 모양의 열쇠를 넘기지만 공격 사건 모양이라 늘 없다.
- **에셋(SA6):** `CombatUnitAnimation_Akimbo.asset`에 스킬 화약꽃(1) 줄 하나 = `Akimbo_SkillAttack`, 이벤트 줄 비움(기본 Event1·지점 0). 난사(`KillChainAttack` 70) 줄은 넣었다가 검토 뒤 뺐다(아래 검토 반영 — 클립·공격 표시가 준비되면 같은 꼴로 한 줄).
- **지금 작업 트리에서 부트·전투 진입이 멈출 곳(사용자 에셋, 고치지 않음):** ① `Akimbo_SkillAttack`에 `ClipEvent`가 둘(0초·1초) — 클립 묶음 생성이 멈춘다. ② (난사 줄을 다시 넣을 때) `Akimbo_KillChain`은 `ClipEvent` 하나뿐인데 유닛 자신의 공격 표시 `CombatAttack_Akimbo`에는 HEAD에도 Event2 큐가 있다 — 공격 표시를 비운 난사 줄은 부트 외형 검사가 멈춘다(Event1만 쓰는 공격 표시를 고르거나 표식을 찍음). ③ `CombatAttack_Akimbo`의 Event3 큐는 일반 공격 클립 `Akimbo_Attack`에도 `ClipEvent3`가 없어 이 작업과 상관없이 멈춘다. ④ 화약꽃 공격 표시 `CombatAttack_AkimboSkill`의 Event2 큐는 `Akimbo_SkillAttack`에 `ClipEvent2`가 있어 맞는다. 두 발 이상 쏘려면 스킬 줄 이벤트 목록에 Event2~5 줄(지점)을 더한다.
- **묶음 끝 검토 반영(2026-11-18 사용자 "권장대로 반영", 컴파일 미확인, 계획 §4.8):**
  - 난사 줄을 뺐다(이번에 넣은 줄만으로 부트가 멈춰서).
  - L1: 범위 부채꼴의 대상별 표시(숫자·앞 탄 피격)를 접촉 집계 `CombatVolleyReleasePiece`가 낸다 — 새 입구 `targetFeedback`(대상, 그 대상을 푸는 접촉인지·이미 풀었는지), 기준은 그 조각의 해제 규칙(마지막으로 처음 닿은 탄) 하나. 해제가 끝난 뒤 늦게 닿은 탄도 숫자 몫은 낸다. `ContactHitsFor`는 대상 순번을 세지 않고, 부채꼴 발사(`CombatAreaVolleyShot`·`FireAreaShot`)는 표시를 모른다.
  - L2: `CombatAttackShape.AreaTargets`는 맞은 대상을 싣는 모양(경로 없는 스킬 사건 51)만 목록이고 그 밖은 null. 범위 공격의 투사체 표시는 그 모양만 받고, 포효 등은 예전처럼 예외다.
  - SSOT: 특수 줄의 공격 표시 규칙 `CombatSpecialAttackData.PresentationFor(received, own)` 하나를 부트·전투 조립·재생이 부른다. 창구는 묶음 값의 `AttackFor(key, out special)` 하나를 부른다. 대상 목록 검사 사본(`IsTarget`)을 없앴다.
  - L4: 전투 조립 검사는 스킬 줄이 있는 묶음만 값을 만든다(입력만 보는 `CombatUnitAnimationSO.HasSkillRows`·`UnitVisualData.HasSkillSpecialAttacks`).
  - 그대로 둔 것: L3(맞은 대상 없는 줄의 비행·착탄 소리, 대상 여럿이어도 착탄 소리 줄마다 한 번), L5(특성 키 None이면 예외 — Core 보장), L6(발사 도중 예외 때 쏜 탄 회수 없음 — 어차피 F1).
