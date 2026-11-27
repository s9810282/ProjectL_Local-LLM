# 전투 특수 공격 동작 — 다른 PC에서 확인 이어 하기 (2026-11-18)

- 작업: [특수 공격 동작 설계](../specs/2026-11-18-combat-special-attack-motion-design.md)(SA1~SA7, 구현 메모 §9)·[계획](../plans/2026-11-18-combat-special-attack-motion-plan.md)(TP-1~TP-19, 실행 기록 §4).
- 상태: SA-a~SA-d 코드·에셋·문서와 묶음 끝 검토 반영까지 끝남. **컴파일 미확인**(전투 View라 MSBuild 없음), 새 시험 없음, 시험 변경 없음, **Unity 확인 전**, 커밋 전.
- 이 PC에서 한 일: 이번 작업 파일(아래 §1)과 확인에 필요한 아킴보 스킬 에셋 다섯(§2 앞 세 줄, 2026-11-18 사용자 "스킬 에셋도 스테이지")을 스테이지했다. 커밋·push는 사용자가 한다.

## 1. 스테이지한 것(이번 작업 파일)

**새 파일(+ `.meta`):**
- `Assets/ProjectL/Script/Systems/DataBaseSystem/Data/View/CombatPresentation/CombatSpecialAttack.cs` — 특수 공격 줄(조건·열쇠·줄 입력·줄 값)
- `Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/ViewSystem/Combat/Presentation/Attack/CombatAreaVolleyShot.cs` — 범위 부채꼴 발사
- 문서: 설계·계획(위), 이 안내

**바뀐 코드:**
- DB 입력: `CombatUnitAnimationSO`·`CombatUnitAnimationData`·`CombatUnitAnimationRules`, Event4·5(`CombatClipTimings`·`CombatCueAnchor`·`CombatClipEventIds`·`CombatAnimationEvents`), 툴팁만(`CombatClipMotion`·`CombatClipEventEntry`·`CombatClipEvents`·`CombatAttackPresentationSO`·`CombatPresentationCueRules`·`CombatUnitReactionPresentationSO`), `UnitVisualDataSO`(툴팁 + `HasSkillSpecialAttacks`), `PlayerSkillVisualData`·`PlayerSkillVisualTable`(`LooksOf`)
- 전투 View: `CombatDisplayTables`, `CombatUnitPresentationWindow`, `CombatSceneEventPresenter`, `CombatPlayerSkillEventHandler`, `CombatAttackStart`, `CombatHitStart`(주석), `CombatShownFacts`, `CombatVolleyDamageNumbers`, `CombatVolleyContactHits`, `CombatAttackPlayback`, `CombatAttackShape`, `CombatAttackStyle`·`CombatLinearStyle`·`CombatMortarStyle`·`ICombatAttackStyleContext`, `CombatClipAttack`, `CombatClipRangedAttack`, `CombatVolleyReleasePiece`, `CombatClipEventSignals`, `CombatCueAnchors`, `CombatPieceStart`

**바뀐 에셋:** `DataBaseSO/ViewGroup/CombatPresentation/AnimationClip/Playerable/CombatUnitAnimation_Akimbo.asset` — 특수 공격 줄 하나(스킬 화약꽃 → `Akimbo_SkillAttack`, GUID `e80b52b9a0bbbaf49ad36a2c13f56a8f`). 코드와 **한 커밋**이어야 한다(칸이 없으면 Unity가 값을 버림).

**바뀐 문서:** CLAUDE.md(현재 상태 한 줄), 폴더 배치 안내, 이펙트·소리 창구 안내, 사운드 작업자 안내, 포효 설계(RA9 대신함), 클립 칸 설계(머리말 한 줄), 민형님 클립 칸 메모 §6, 호진님 클립 메모 §13.

## 2. 사용자 작업 트리 변경 — 확인에 필요한 것은 스테이지함

이 PC의 커밋 전 변경 중 **이번 작업이 아닌** 것이다. 확인에 필요한 앞 세 줄(스킬 클립·화약꽃 공격 표시·스킬 외형 연결)은 사용자 지시로 함께 스테이지했다. 나머지는 스테이지하지 않았다.

| 파일 | 상태 | 확인에 필요한가 |
|---|---|---|
| `Prefabs/Characters/New/Playerable/Akimbo/Animation/Akimbo_SkillAttack.anim`(+ `.meta`) | 새 파일, **스테이지함** | **꼭 필요.** 스테이지한 아킴보 묶음의 스킬 줄이 이 클립을 가리킨다. 없으면 줄의 클립이 비어 Play 시작 때 "본 단계 몸 클립이 비어 있습니다"로 멈춘다. **`ClipEvent` 둘(§3 ①)은 고치지 않은 채 스테이지했다** — 다른 PC에서 Play 전에 고친다 |
| `DataBaseSO/ViewGroup/CombatPresentation/AttackSetting/CombatAttack_AkimboSkill.asset`(+ `.meta`) | 새 파일, **스테이지함** | 범위 투사체(부채꼴) 확인에 필요. 화약꽃 공격 표시 = 직선 탄 |
| `DataBaseSO/ViewGroup/PlayerSkillVisual/Item/PlayerSkillVisual_PowderBlossom.asset` | 바뀜, **스테이지함**(공격 표시 셋 → `CombatAttack_AkimboSkill`, 글자는 Unity 다시 저장으로 이스케이프만 바뀜) | 위 공격 표시를 화약꽃에 연결한 변경. 없으면 HEAD의 근접 공격 표시 → 탄 없이 범위 해제(지금까지와 같은 화면) |
| `Akimbo/Animation/Akimbo_KillChain.anim`(+ `.meta`) | 새 파일(옛 `Akimbo_SpecialAttack`과 같은 GUID, `Akimbo_SpecialAttack`·`Akimbo_Landing` 삭제) | 지금 아무 데이터도 가리키지 않음(난사 줄은 뺌). 난사 줄을 다시 넣을 때 필요 |
| `AttackSetting/CombatAttack_Akimbo.asset` | 바뀜(Event1·2·3 큐 더함) | 필요 없음. 오히려 이대로 가져가면 §3 ②로 Play가 멈춘다 |
| `CombatUnitAnimation_Bommber.asset`, `PlayerLoadout_1.asset`, `TutorialDefinition_1-1.asset`, FMOD 캐시, 글꼴 둘, `CombatMapAuthoring.unity` | 바뀜 | 이번 작업과 상관없음 |

## 3. Play 전에 고칠 것(사용자 에셋, 이 작업에서 고치지 않음)

1. **`Akimbo_SkillAttack`에 `ClipEvent`가 둘(0초·1초)이다.** 하나만 남긴다. 그대로면 클립 묶음 생성이 "ClipEvent 이벤트가 둘 이상"으로 멈춘다. 지금 표식: `ClipStart` 0 · `ClipEvent` 0, 1 · `ClipEvent2` 1.083 · `ClipEvent3` 1.167 · `ClipEvent4` 1.25 · `ClipEnd` 3.167.
2. **(이 PC의 `CombatAttack_Akimbo`를 가져갔을 때만)** 그 공격 표시의 Event3 큐에 맞는 `ClipEvent3`가 일반 공격 클립 `Akimbo_Attack`에 없다 → 부트 외형 검사가 멈춘다. `Akimbo_Attack`에 `ClipEvent3`를 찍거나 Event3 큐를 지운다.
3. (선택) 화약꽃을 이벤트마다 여러 발 쏘려면 아킴보 묶음 스킬 줄의 이벤트 목록에 Event2~5 줄(발사 지점 번호)을 더한다. 비워 두면 Event1에 지점 0으로 한 번 쏜다. 공격 표시 큐가 쓰는 Event 번호는 그 클립에 표식이 있어야 전투 진입이 통과한다(`CombatAttack_AkimboSkill`의 Event2 큐 ↔ `ClipEvent2` 있음).

## 4. 다른 PC에서 시작하는 법

1. 이 PC에서 사용자가 스테이지한 것(§1 + §2 앞 세 줄)을 커밋해 push한다. 코드·아킴보 묶음·스킬 클립은 한 커밋이 안전하다(묶음이 클립 GUID를 가리킴).
2. 다른 PC에서 받은 뒤 Unity를 열어 컴파일을 기다린다. Console에 오류가 있으면 그 줄을 그대로 Claude에게 붙여 준다(컴파일은 한 번도 확인하지 않았음).
3. Claude 세션을 열면 CLAUDE.md "현재 상태"의 2026-11-18 특수 공격 동작 줄과 이 안내를 먼저 읽게 한다.

## 5. Unity 확인 목록(결과를 Claude에게 알려 주기)

**Ua 값·검사**
1. 컴파일, Play 시작(부트 DB 생성) 통과.
2. 클립 묶음 인스펙터(`CombatUnitAnimation_*`)에 머리말 "특수 공격"·목록 `specialAttacks`가 보인다(아킴보만 한 줄).
3. 큐 시점(`anchor`)·이벤트 줄 번호 고르기에 Event4·Event5가 보인다. 애니메이션 창 이벤트 함수에 `ClipEvent4`·`ClipEvent5`가 보인다.

**Ub 고르기**
4. 전투 진입 통과(스킬 줄 검사 — 걸리면 문구에 "Key: …, 스킬 외형 PowderBlossom …"이 나옴).
5. 아킴보 일반 공격은 `Akimbo_Attack` 그대로, 난사는 일반 공격 클립 그대로다(난사 줄 없음).
6. (선택, 커밋하지 않는 시험) 아킴보 묶음에 특성 줄(`trigger` Trait, `trait` KillChainAttack, 클립 아무것)을 넣으면 난사 추가 공격만 그 클립으로 나온다. 그 클립에 없는 표식을 공격 표시 큐가 쓰면 Play 시작 때 멈추고 문구에 "특수 공격 줄(특성 KillChainAttack)"이 나온다.

**Uc 범위 투사체(화약꽃)**
7. 화약꽃이 `Akimbo_SkillAttack`으로 재생된다.
8. (화약꽃 공격 표시가 직선 탄일 때) 이벤트 줄마다 맞은 대상마다 탄이 하나씩 날아가고, 닿는 대상부터 숫자·피격이 나온다. 숫자는 대상마다 합이 실제 피해와 같고, Core 피격 뒤에 가짜 피격이 더 뜨지 않는다.
9. 맞은 대상이 없으면 탄 없이 클립·범위 강조만 나오고 다음으로 넘어간다(비행·착탄 소리는 날 수 있음 — 검토 L3, 그대로 둠).
10. 처치로 다시 폭발할 때마다 같은 연출이 반복된다(만개 강화면 범위가 넓어짐). 단죄(기절) 강화도 같다.
11. (화약꽃 공격 표시가 근접일 때 — HEAD 상태) 지금까지처럼 맞는 순간 모두 풀린다.

**Ud 다른 공격이 그대로인지**
12. 마탄(경로 스킬)·포효·Sniper 등 다른 유닛 공격·Akimbo 연발(2발 숫자 나누기·앞 탄 피격)이 전과 같다.

## 6. 남은 것

- Unity 확인 Ua~Ud(위), 결과에 따라 고칠 것.
- 난사 줄: `Akimbo_KillChain`에 맞는 공격 표시(Event1만 쓰는 것)를 고르거나 표식을 찍은 뒤 묶음에 한 줄(설계 §9 ②).
- 공유 전달(미전달): 민형님 [클립 칸 메모](2026-11-17-combat-clip-slot-minhyeong-share.md) §6, 호진님 [클립 메모](2026-10-19-unit-animation-clip-hojin-share.md) §13.
- 범위 밖: 특성 추가 공격 소리(특성 사운드 창구 작업 — 추후), 스킬 투사체 미리 만들기(첫 사용 때 작은 끊김 가능), 강화마다 다른 클립.
- 그대로 두기로 한 검토 항목: L3(대상 없는 줄의 소리), L5(특성 키 None 예외), L6(발사 도중 예외 때 탄 회수 없음).
