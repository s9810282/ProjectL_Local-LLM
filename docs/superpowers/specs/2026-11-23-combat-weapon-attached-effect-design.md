# 전투 무기에 붙는 이펙트 설계 (2026-11-23, 결정 완료 — Q-WA1~Q-WA4 모두 A, 코드 변경 없음)

> 요청: 사용자 "MeleeAttack 테이블에 등록, Melee 방식 공격 표시에서 Event1에 맞춰 생성하고 Second 이용" → "무기들로 따지면 히트 위치에 맞춰야" → "이펙트를 무기 하위로 세팅해야 되는데, 이펙트의 position이 바뀌면서 이펙트가 남는 구조라 새로 하나 짜야겠다" → "애니메이션 단위의 켜고 끔이 아님" → 두 안 중 (b) "Render 표 이펙트를 꺼내 무기 루트 아래에 붙임"으로 설계.
> 범위: 전투 View 이펙트 창구(`Presentation/Effects/`)·큐 값(`DV/CombatPresentation/CombatCueEntries.cs`)·클립 대여 입구 하나·근접 공격 표시 에셋. Render DB·GlobalSystem 이펙트 시스템·Core는 바꾸지 않는다.
> 관련 설계: [이펙트 따라가기·회수](2026-10-31-combat-effect-follow-recall-design.md)(FE1 몸 위치 따라가기, FE11 숨김, Q-FE3 사라지면 바로 멈춤), [이펙트 끝 규칙](2026-10-31-combat-effect-lifetime-design.md)(EL1 끝 Seconds, EL5 창구 입구 하나), [클립 칸 다시 짜기](2026-11-17-combat-unit-clip-slot-redesign-design.md)(CS4 이벤트 지점 `eventPoints`).

## 1. 지금 사실

### 1.1 이펙트

- 근접 베기 이펙트 `MeleeAttack`(민형님 `Render/Effect/AttackEffect/Melee/MeleeAttack.prefab`, 이번 세션에 Render 표 `EffectType.MeleeAttack = 52`로 등록, 루트에 `ParticleStopNotifier` 더함).
- 입자 하나(버스트 1, 속도 0, 수명 1초), Render Mode = None(입자는 안 그림), **월드 공간 트레일**(`worldSpace: 1`, 수명 0.1초, 최소 꼭짓점 간격 0.2), 시뮬레이션 공간 Local, Ring Buffer(멈춰 남음).
- 그래서 **이펙트 자리가 움직여야** 궤적이 남는다. 무기 끝을 따라 움직여야 베기가 그려진다.

### 1.2 지금 창구가 하는 것

- 모든 전투 이펙트는 `CombatEffectWindow.Play(type, pose, placement)` 한 입구로 나가고, 필드 루트 아래 받침(`CombatEffectFollower`)의 자식으로 놓인다.
- 받침이 하는 일: 몸 자리(ActorBody·SubjectBody) 이펙트면 **유닛 표면 위치만** 따라감(`LateUpdate`), 표시가 숨으면 그리기 끄기, 표시가 사라지면 바로 멈춤, 시간 끝(Seconds), 손잡이로 거두기. 링 버퍼는 거둘 때 바로 지운다.
- 이벤트 지점 자리(`ActorEventPoint`)는 시작 순간 지점의 월드 자세를 한 번 읽어 그 자리에 놓고 **움직이지 않는다**(`CombatEffectPiece.AtEventPoint`, 만드는 곳은 `CombatCuePoints.cs:220` 한 곳).
- 이펙트를 유닛 아래에 붙이지 않는 이유(이펙트 설계 E-R1): 유닛 표시가 꺼지거나 파괴되면 이펙트도 꺼지거나 파괴돼 이펙트 풀이 망가진다(풀은 파괴된 인스턴스에서 예외).

### 1.3 지금 데이터

- `CombatAttack_Melee`(외형 13개가 공유)에 이번 세션에 넣은 큐: MeleeAttack · Event1 · ActorBody · 회전 보정 (−90, 0, 0) · 끝 Seconds 1초. **공격 동안 유닛이 거의 움직이지 않아 트레일이 생기지 않는다**(화면에 거의 안 보일 것).
- 이 표시를 쓰는 프리팹 8개: 카우보이·묘지기(소울이터)·광부(언데드 광부와 특성 변형 둘)·샤보우(무덤지기·라이더 변형 등)·헤비(+ 참호)·악마 도끼병·건틀릿병·낫 기병.
- 이벤트 지점(`CombatAnimationEvents.eventPoints`)이 있는 것은 묘지기 하나(`EffectPoint`)뿐. 카우보이·샤보우는 옛 칸(`muzzle`·`effectPoint`)만 남아 있고, 나머지는 비어 있다.
- 공격 표시 큐가 `ActorEventPoint`를 쓰면, 그 표시를 쓰는 **모든 외형**의 프리팹에 그 번호 지점이 있어야 한다(`CombatPresentationCueRules.FindUnitError`·`CombatUnitAnimationRules.RequireOwnedEventPoints`, 부트의 DB 생성에서 멈춤).
- 작업 트리 `EnemyMiner.prefab`에 사용자가 MeleeAttack 인스턴스를 무기 쪽 뼈 아래(꺼짐, Play On Awake 켬, 트레일 수명 0.5)에 넣어 둠 — 원래 생각했던 (a)안의 시험으로 보임.

## 2. 무엇을 하나

**WA1. 이펙트 큐에 "이벤트 지점에 붙음" 칸을 더한다.** 켜면 그 이펙트는 낸 뒤 끝날 때까지 행위자의 이벤트 지점(무기 끝 Transform)의 위치·회전을 그대로 따라간다. 켜고 끄는 시점은 지금 큐 그대로(시점 Event1 등, 끝 Seconds) — 애니메이션 끝에 묶지 않는다.

- 입력 칸 `attachToEventPoint`(bool, 기본 꺼짐). 값 `CombatEffectCue.AttachesToEventPoint`.
- 조건(값 생성자): `ActorEventPoint` 자리에서만 켤 수 있다(지점 번호 칸과 같은 규칙). `stayInPlace`와 함께 켤 수 없다.
- 보정(위치·회전·Rider 높이)은 지금처럼 낼 때 적용하고, 그 뒤로는 **지점 기준으로 유지**된다(지점이 돌면 이펙트도 같이 돈다).
- 꺼진 큐(기존 `ActorEventPoint` 큐 — 에블린·와이엇 총구 섬광 GunFire)는 지금과 똑같다.

**WA2. 따라가기는 받침에 `ParentConstraint`를 건다(부모는 바꾸지 않음).** 받침은 지금처럼 필드 루트 아래에 있고, Unity 제약(`UnityEngine.Animations.ParentConstraint`)이 매 프레임 받침의 월드 위치·회전을 지점에 맞춘다.

- 이유 ① 부모를 바꾸지 않아 유닛 표시가 꺼지거나 풀로 돌아가거나 파괴돼도 이펙트가 같이 꺼지거나 파괴되지 않는다(E-R1 그대로).
- 이유 ② Unity 프레임 순서에서 제약 갱신은 애니메이션 평가 뒤·파티클 갱신 앞이라(PreLateUpdate의 ConstraintManagerUpdate → ParticleSystemBeginUpdateAll → 스크립트 LateUpdate, **Unity 확인 U-3**) 트레일이 무기 끝에 딱 맞는다. 스크립트 `LateUpdate`로 옮기면 파티클이 한 프레임 전 자리로 그릴 수 있다.
- 제약은 받침마다 한 번 붙여 두고(`RentFollower`에서 만들 때), 붙는 이펙트를 받을 때만 켠다(`constraintActive`). 다른 이펙트를 받거나 비면 끄고 원본 참조를 비운다.
- 오프셋은 0(받침 = 지점 자세). 이펙트와 지점 사이 보정은 받침 안 이펙트의 지역 자세가 갖는다(지금 `PlayOn`이 월드 자세를 받침 지역 값으로 바꾸는 그대로).

**WA3. 유닛 표시 수명은 지금 따라가기 규칙을 그대로 쓴다.** 붙는 이펙트도 행위자의 표시 조회(`FieldUnitPresenter.TrackSurfacePresence`)를 받침이 매 프레임 읽되, **위치는 쓰지 않고**(제약이 씀) 둘만 본다.

| 조회 답 | 받침이 하는 일 |
|---|---|
| 그 유닛 표시가 아직 붙어 있음 | 그대로(제약이 자세를 맞춤) |
| 숨었을 뿐(이동 드래그 숨김 등) | 그리기만 끔, 다시 보이면 켬(FE11) |
| 사라짐(풀 반환·다른 유닛에 붙음·파괴) | 바로 멈춤(Q-FE3), 제약 끔 |

- 끝 Seconds·손잡이 거두기·재생 취소 때 `StopAll`·창구 해제는 지금 그대로. 링 버퍼(MeleeAttack)는 거둘 때 바로 지운다.

**WA4. 지점 Transform은 클립 대여가 준다.** 지금 대여는 지점의 월드 자세만 준다(`ICombatUnitClip.TryGetEventPoint`). 붙이려면 Transform 자체가 필요해 읽기 입구 하나를 더한다.

- `bool TryGetEventPointTransform(int point, out Transform transform)` — 대여(`FieldUnitView.PresentationUnitClip`) → 채널(`UnitClipChannel`) → `CombatEventPoints.TryGet` 한 곳.
- 받침은 이 Transform을 제약 원본으로만 읽는다(옮기거나 바꾸지 않음). 대여가 돌아간 뒤에도 쓰지만, 그 표시가 다른 유닛에 붙거나 사라지면 WA3이 바로 멈추므로 엉뚱한 무기를 따라가지 않는다.

**WA5. 조각·놓기 값이 붙임을 나른다.** 붙임을 아는 곳은 셋으로 끝난다.

- `CombatEffectPiece.AtEventPoint`: 큐가 붙으면 시작 순간 지점 Transform도 꺼내(`WA4`), 놓기 값 `CombatEffectPlacement.AttachedTo(unit, point)`로 낸다. 큐가 붙지 않으면 지금 그대로.
- `CombatEffectPlacement`: 따라갈 유닛(표시 조회용) + 붙을 Transform. 끝(자연·시간·행동)은 지금 `ForCue` 규칙 그대로.
- `CombatEffectWindow.Play`: 붙을 Transform이 있으면 받침을 그 지점 자세에 놓고 `BeginAttached`, 없으면 지금 `Begin`.

**WA6. 근접 공격 표시 에셋.** `CombatAttack_Melee`의 MeleeAttack 큐를 자리 `ActorEventPoint` 0 · 회전 Point · 붙음 켬 · 위치 보정 0으로 바꾼다(시점 Event1·끝 Seconds 1초는 그대로).

- **순서 조건:** 바꾸기 전에 프리팹 8개(§1.3) 모두 `CombatAnimationEvents` Event Points 0번에 무기 끝 Transform이 있어야 한다. 하나라도 없으면 부트가 멈춘다. 지점은 무기 메시를 보며 에디터에서 찍어야 해 사용자(또는 민형님) 몫이다.
- 묘지기의 0번은 지금 `EffectPoint`(손 리그 쪽) — 그대로 쓸지, 무기 끝으로 옮길지 확인.
- 광부 프리팹 안 MeleeAttack 자식은 이 구조에서는 쓰지 않는다(그 자리를 0번 지점 Transform으로 바꾸면 됨). 지우는 것은 사용자 판단.

## 3. 시점 메모(결정 아님)

- 트레일은 자리가 움직이는 동안만 그려진다. Event1(근접의 맞는 순간)에 내면 **맞은 뒤의 휘두름만** 그려진다. 휘두름 전체를 그리려면 클립에서 휘두르기 시작하는 곳에 표식(예: `ClipEvent2`)을 찍고 그 시점에 내면 된다. 시점은 큐 칸이라 코드 변경 없이 바꿀 수 있다.
- 끝 Seconds 1초는 입자 수명과 같은 임시 값. 휘두름이 끝난 뒤 트레일은 0.1초에 스스로 사라지므로(자리가 멈추면 새 꼭짓점이 안 생김), 1초 안에서 너무 일찍 끊기지만 않으면 된다.

## 4. 대안과 고르지 않은 이유

| 안 | 내용 | 고르지 않은 이유 |
|---|---|---|
| (a) 프리팹 안 이펙트 켜고 끄기 | 무기 아래 이펙트를 프리팹에 두고 큐가 켬·끔 | 이펙트 길이 둘이 됨(취소·숨김·결과 끝 정리를 다시 만들어야 함), 파티클이 유닛 모델 규칙(`UnitModelParts.Is`)에 잡혀 Cartoon 대체 재질·피격 플래시·몸 경계·배치 고스트에 섞임. 무기마다 트레일을 따로 조정하기는 쉬움 |
| (b-1) 받침을 지점 아래로 부모 바꾸기 | `SetParent(point)` 뒤 끝날 때 되돌림 | Unity는 부모가 꺼지거나 파괴되는 도중 자식의 부모를 바꾸지 못함. `FieldUnitView.OnDisable`·`OnDestroy` 길에서 뗄 수 없어 이펙트가 함께 파괴되고 풀이 망가짐. 풀 반환(`ResetForPool`)은 끄기 전에 정리해 되지만 길이 하나가 아님 |
| (b-3) 받침 `LateUpdate`에서 지점 자세 복사 | 지금 위치 따라가기의 확장 | 파티클 갱신이 스크립트 `LateUpdate`보다 먼저라 트레일이 한 프레임 늦을 수 있음. **U-3에서 제약 순서가 기대와 다르면 이 안으로 물러남**(코드 차이는 받침 한 곳) |

## 5. 바뀌는 파일(예상)

| 파일 | 바뀌는 것 | 작성자 |
|---|---|---|
| `DV/CombatPresentation/CombatCueEntries.cs` | 입력 칸 `attachToEventPoint`·툴팁, 값 `AttachesToEventPoint`·조건 둘 | 우리 |
| `Display/Unit/ICombatUnitClip.cs`·`FieldUnitView.cs`(클립 대여)·`UnitClipChannel.cs` | 지점 Transform 읽기 입구 | 우리 |
| `Presentation/Effects/CombatEffectPlacement.cs` | 붙을 Transform·`AttachedTo` | 우리 |
| `Presentation/Effects/CombatEffectFollower.cs` | `ParentConstraint` 붙이기·`BeginAttached`·조회는 붙어 있나/숨었나만·비면 제약 끔 | 우리 |
| `Presentation/Effects/CombatEffectWindow.cs` | `Play`의 붙임 갈래, 받침 만들 때 제약 붙임 | 우리 |
| `Presentation/Pieces/CombatEffectPiece.cs` | `AtEventPoint`의 붙임 갈래 | 우리 |
| `VDB/CombatPresentation/AttackSetting/CombatAttack_Melee.asset` | 큐 자리·붙음(WA6, 프리팹 지점 뒤) | 우리 |
| 근접 프리팹 8개 | Event Points 0번 무기 끝 Transform | 사용자(민형님 프리팹) |

- 새 `.cs` 없음, Factory·서비스 키·Render DB·GlobalSystem 무변경. 다른 작업자 줄 없음(프리팹 지점은 민형님 프리팹 — 공유 대상).
- 시험: `Assets/Tests`에 이 파일들을 직접 쓰는 시험 없음(확인함). View 작업이라 새 시험은 쓰지 않는다.

## 6. 원칙 점검

- **SSOT:** 붙을지는 큐 칸 하나, 지점 번호 해석은 `CombatEventPoints` 하나, 표시 수명 판단은 지금 표시 조회 하나, 이펙트 길은 창구 하나.
- **SRP·OCP:** 받침의 일("이펙트가 어디 있고 언제 끝나나")에 붙임 모드가 더해질 뿐. 기존 큐 값·기존 갈래는 그대로라 독립적이다.
- **캡슐화:** 클립 대여가 지점 Transform을 내보낸다(지금은 자세만). 받침은 읽기만 하고, 표시가 바뀌면 WA3이 끊는다 — 받아들이는 노출로 본다.
- **Tick/If:** 매 프레임 일은 지금 따라가기와 같은 조회 하나. 제약 계산은 Unity가 한다.
- **C#/Unity:** 엔진 기능(`ParentConstraint`) 사용, 부모 바꾸기 없음. 컴파일 영향은 `UnityEngine.Animations` using 하나.

## 7. 정할 것

| 번호 | 질문 | 권장 |
|---|---|---|
| Q-WA1 | 따라가는 방법 | **A** `ParentConstraint`(WA2). B `LateUpdate` 복사(한 프레임 늦을 수 있음). C 부모 바꾸기(§4 이유로 비권장) |
| Q-WA2 | 큐 칸 | **A** 새 칸 `attachToEventPoint`(기본 꺼짐, 기존 큐 무변경). B `stayInPlace` 뜻을 넓혀 이벤트 지점 자리는 기본으로 따라감(기존 총구 섬광도 따라가게 바뀜) |
| Q-WA3 | 무엇을 따라가나 | **A** 위치·회전. B 위치만 |
| Q-WA4 | Melee 큐 전환 순서 | **A** 프리팹 8개에 0번 지점을 모두 넣은 뒤 큐를 바꿈(그 전엔 지금 큐 유지). B 지점 없는 유닛은 그 이펙트를 건너뛰는 규칙을 더해 먼저 바꿈(검사가 느슨해짐) |

**결정(2026-11-23 사용자 "모두 A로"):** Q-WA1 A `ParentConstraint`, Q-WA2 A 새 칸 `attachToEventPoint`, Q-WA3 A 위치·회전, Q-WA4 A 프리팹 8개에 0번 지점을 모두 넣은 뒤 큐 전환. Task 계획은 [weapon-attached-effect-plan](../plans/2026-11-23-combat-weapon-attached-effect-plan.md).

## 8. Phase(안)

- **WA-a 값·입구**(화면 변화 없음): 큐 칸·조건, 클립 대여 지점 Transform 입구.
- **WA-b 붙임**: 받침 제약·`BeginAttached`·창구 갈래·조각 갈래. 기존 큐는 동작 같음.
- **WA-c 에셋**: 사용자가 프리팹 8개에 0번 지점 → Claude가 `CombatAttack_Melee` 큐 전환.
- **WA-d 문서·검토**: 이펙트·소리 창구 안내 §2.2·§2.4·§3, 폴더 안내, 민형님 공유(프리팹 지점·`ParticleStopNotifier`), 묶음 끝 검토.

Unity 확인(모든 Phase 뒤): U-1 컴파일·부트, U-2 근접 공격 때 트레일이 무기 끝을 따라 그려짐, U-3 트레일 머리가 무기 끝과 같은 프레임(늦으면 Q-WA1 B), U-4 공격 도중 그 유닛이 죽거나 풀로 돌아가도 오류 없음·이펙트 멈춤, U-5 이동 드래그 숨김 동안 숨음, U-6 총구 섬광(에블린·와이엇) 그대로.
