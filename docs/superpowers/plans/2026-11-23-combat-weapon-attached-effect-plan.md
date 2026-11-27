# 전투 무기에 붙는 이펙트 Task 계획 (2026-11-23, 코드 착수 전)

> 설계: [weapon-attached-effect-design](../specs/2026-11-23-combat-weapon-attached-effect-design.md)(WA1~WA6, 결정 Q-WA1~Q-WA4 모두 A — 2026-11-23 사용자 "모두 A로").
> 진행 규칙(CLAUDE.md): Phase가 끝나면 멈추고 보고한다. View 작업이라 새 시험은 쓰지 않고 MSBuild도 돌리지 않는다(컴파일·재생 확인은 사용자). 커밋·push는 사용자.
> 기준 판: 작업 트리(HEAD `fea8e684b` + 커밋 전 변경). 같은 세션의 커밋 전 묶음(Render 표 `MeleeAttack = 52`·표 항목·프리팹 `ParticleStopNotifier`·`CombatAttack_Melee` Event1 큐)이 먼저 있다.

## 1. 계획에서 정한 것(사용자 확인 대상)

| 번호 | 정한 것 | 이유 |
|---|---|---|
| TP-1 | 입력 칸 이름 `attachToEventPoint`(bool, 기본 꺼짐), 자리 = `stayInPlace` 바로 아래. 값 생성자에는 끝 선택 인자 `attachToEventPoint = false`로 더함 | 호출하는 곳(`ToCue` 하나)만 넘기면 되고 다른 생성 호출은 그대로 |
| TP-2 | 조건: `ActorEventPoint`가 아니면 `ArgumentException`, `stayInPlace`와 함께 켜면 `ArgumentException`. 회전 `Actor`와 함께는 허용(낼 때 행위자 방향, 이후 지점 기준 유지) | 지점 번호 칸과 같은 꼴의 검사, 부트 DB 생성에서 멈춤 |
| TP-3 | 클립 대여 새 입구 `bool TryGetEventPointTransform(int point, out Transform transform)`(계약 `ICombatUnitClip` → `FieldUnitView.PresentationUnitClip` → `UnitClipChannel` → `CombatEventPoints.TryGet`). 지금 `TryGetEventPoint`(자세만)는 그대로 | 자세만 쓰는 곳 셋(이펙트·발사·꼬리 휩쓸기)은 바꾸지 않음. 대여를 구현하는 곳은 하나뿐 |
| TP-4 | 놓기 값 `CombatEffectPlacement`에 붙을 Transform 칸 `AttachPoint`, 만드는 입구 `AttachedTo(CombatEffectCue cue, EntityId unit, Transform point)` — 끝은 `ForCue`와 같은 규칙, `Follow` = 행위자(표시 조회용). `AsHeld`도 붙임을 이어 줌 | 끝 규칙 원본은 지금처럼 놓기 값 한 곳 |
| TP-5 | 받침의 `ParentConstraint`는 받침을 만들 때 한 번 붙이고 꺼 둔다. 붙는 이펙트를 받을 때만 원본 하나(가중치 1, 오프셋 0, 위치·회전 세 축, `locked`)를 넣고 켠다. 붙지 않는 이펙트를 받을 때·받침이 빌 때 끄고 원본을 비운다 | 받침은 다시 쓰이므로 상태를 늘 되돌림 |
| TP-6 | 붙은 받침도 행위자 표시 조회를 매 프레임 읽되 위치는 쓰지 않는다. 사라짐 → 바로 멈춤·제약 끔, 숨음 → 그리기 끔, 다시 보임 → 켬(지금 규칙 그대로) | 수명 규칙 원본 하나(설계 WA3) |
| TP-7 | 낸 순간 받침 자세 = 지점의 월드 위치·회전. 이펙트의 지역 자세는 큐 보정을 적용한 월드 자세를 받침 지역 값으로 바꾼 것(지금 `PlayOn` 그대로). 붙은 이펙트에는 표면 투영(`_surfaceOf`)을 쓰지 않는다 | 보정이 지점 기준으로 유지됨 |
| TP-8 | 붙는 큐인데 그 번호 지점 Transform이 없으면 `InvalidOperationException`(지금 `AtEventPoint`와 같은 문구 꼴, "외형 표 검사가 막아야 함") | 외형 표 검사(`FindUnitError`)가 이미 막는 경우라 닿지 않음 |
| TP-9 | WA-c 큐 값: 자리 `ActorEventPoint`(1) · 지점 0 · 회전 Point(1) · 붙음 켬 · 위치 보정 0 · **회전 보정 0**(트레일은 방향과 무관, 지금 −90은 지움) · 시점 Event1 · 끝 Seconds 1초 그대로 | 입자를 그리지 않는 이펙트라 회전이 화면에 영향 없음 |
| TP-10 | 묘지기(`Gravedigger.prefab`)의 0번 지점은 지금 `EffectPoint`. 무기 끝으로 옮길지는 사용자 결정(WA-c 전에 물음) | 다른 큐가 이 지점을 쓰는지 착수 때 다시 셈 |

## 2. Phase WA-a — 값·입구(화면 변화 없음)

| Task | 바꾸는 것 | 파일 |
|---|---|---|
| Wa.1 | 입력 칸 `attachToEventPoint`·툴팁("켜면 낸 뒤 끝날 때까지 행위자의 이벤트 지점 위치·회전을 따라갑니다. ActorEventPoint에서만, Stay In Place와 함께 켤 수 없음. 무기 끝 트레일 등"), 생성자·`ToCue`에 전달 | `DV/CombatPresentation/CombatCueEntries.cs` |
| Wa.2 | 값 `CombatEffectCue.AttachesToEventPoint`·조건 둘(TP-2), `FollowsUnit` 문서에 붙임과의 관계 한 줄 | 같음 |
| Wa.3 | 대여 입구 `TryGetEventPointTransform`(TP-3), 계약 문서("Transform은 제약 원본으로만 읽음, 표시가 바뀌면 받침이 끊음") | `Display/Unit/ICombatUnitClip.cs`·`FieldUnitView.cs`(PresentationUnitClip)·`UnitClipChannel.cs` |

확인(사용자, Ua): ① 컴파일 ② 부트 문제 없음(기존 큐 모두 붙음 꺼짐) ③ 인스펙터의 이펙트 큐 항목에 칸이 보임 ④ `ActorBody` 큐에 붙음을 켜면 부트에서 멈춤(문구에 큐 위치) — 확인 뒤 되돌림.

## 3. Phase WA-b — 붙이기

| Task | 바꾸는 것 | 파일 |
|---|---|---|
| Wb.1 | `AttachPoint`·`AttachedTo`·`AsHeld`가 붙임을 이어 줌(TP-4), 요약 문서 | `Presentation/Effects/CombatEffectPlacement.cs` |
| Wb.2 | 받침: `ParentConstraint` 필드·준비(`EnsureConstraint`, 꺼진 채), `BeginAttached(presence, point, seconds)`(TP-5·TP-7), `Begin`에서 제약 끔, `LateUpdate`의 붙은 갈래(조회 답으로 멈춤·숨김만, TP-6)·비었을 때 제약 끔·원본 비움, 클래스 문서에 "하는 일 다섯"으로 | `Presentation/Effects/CombatEffectFollower.cs` |
| Wb.3 | 창구 `Play`: 놓기 값에 붙을 Transform이 있으면 표시 조회를 읽어 붙어 있을 때만 `BeginAttached`(지금 없으면 그 자리에 머묾 — 지금 따라가기와 같은 규칙), 아니면 지금 `Begin`. 창구 문서의 E-R1 단락에 "붙는 이펙트도 부모는 그대로, 제약으로 따라감" | `Presentation/Effects/CombatEffectWindow.cs` |
| Wb.4 | 조각 `AtEventPoint`: 붙는 큐면 시작 순간 자세와 함께 지점 Transform을 꺼내(TP-8) `AttachedTo`로 냄. 조각 모양은 `_at`이 (자세, 놓기 값)을 함께 돌려주게 바꿈 | `Presentation/Pieces/CombatEffectPiece.cs` |

- `using UnityEngine.Animations;`는 받침 한 파일. 새 `.cs` 없음, Factory·생성 호출 무변경.
- 기존 큐(붙음 꺼짐)는 갈래를 지나지 않아 동작 같음.

확인(사용자, Ub): ① 컴파일 ② 총구 섬광(에블린·와이엇 GunFire, `ActorEventPoint`·붙음 꺼짐) 그대로 ③ 몸 자리 이펙트(피격 Hit·보호막 유지 등) 그대로. 붙는 큐는 아직 에셋에 없어 화면 확인은 WA-c 뒤.

## 4. Phase WA-c — 에셋

| Task | 누가 | 바꾸는 것 |
|---|---|---|
| Wc.0 | Claude | 착수 때 `CombatAttack_Melee`를 쓰는 외형·프리팹을 다시 셈(지금 외형 13개·프리팹 8개), 묘지기 0번 지점의 다른 사용처를 셈 → TP-10 질문 |
| Wc.1 | 사용자 | 프리팹 8개(카우보이·묘지기·광부·샤보우·헤비·악마 도끼·건틀릿·낫)에 무기 끝 빈 Transform을 무기 뼈 아래에 두고 `CombatAnimationEvents` Event Points 0번에 넣음. 광부는 지금 넣어 둔 MeleeAttack 자리가 기준이 될 수 있음 |
| Wc.2 | Claude | Wc.1 뒤 `CombatAttack_Melee`의 MeleeAttack 큐를 TP-9 값으로 |

- **Wc.1이 끝나기 전에 Wc.2를 하면 부트가 멈춘다**(외형 표 검사). 이 순서가 결정 Q-WA4 A다.
- 확인(사용자, Uc): 설계 §8의 U-1~U-6.

## 5. Phase WA-d — 문서·검토

- 이펙트·소리 창구 안내: §2.2 큐 칸 표에 `attachToEventPoint`, §2.4 이벤트 지점 자리에 "붙음", §2.5 지점 표(근접 프리팹 8개), §3 `CombatAttack_Melee` 값.
- 폴더 배치 안내(전투 View): 바뀐 파일 설명 줄이 있으면 고침(새 파일 없음).
- 민형님 공유 메모(미전달): `MeleeAttack.prefab` 루트에 `ParticleStopNotifier`를 더한 것, 근접 프리팹 8개에 Event Points 0번을 더한 것.
- 설계 §9 구현 메모(계획과 다른 점).
- 묶음 끝 검토(새 에이전트 하나, 7기준) → 결과 보고, 반영은 사용자 결정.

## 6. 커밋 묶음(사용자)

1. 같은 세션 앞 묶음: `EffectType.cs`·`Items/MeleeAttack.asset`(+ `.meta`)·`EffectDataTable.asset`·`MeleeAttack.prefab`(`ParticleStopNotifier`) — 한 커밋(프리팹에 알림이 없으면 부트가 멈춤).
2. WA-a·WA-b 코드 — 한 커밋 권장(WA-a만으로도 컴파일·동작 같음).
3. WA-c: 프리팹 8개 + `CombatAttack_Melee.asset` — **한 커밋 또는 프리팹이 먼저**(큐만 먼저 들어가면 부트가 멈춤). 지금 작업 트리의 `CombatAttack_Melee` Event1·ActorBody 큐는 WA-c에서 바뀌므로, 그 전에 커밋한다면 묶음 1과 함께.

## 7. 실행 기록

### 7.1 WA-a·WA-b 코드 완료(2026-11-23 사용자 "WA-c 까지 진행" = TP-1~TP-10 그대로, 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

바꾼 파일 여덟, 새 파일 없음, 모두 우리 줄(Factory·생성 호출 무변경). 바꾼 파일은 모두 CRLF·BOM 없음 그대로다.

| Task | 한 것 |
|---|---|
| Wa.1·Wa.2 | `CombatCueEntries.cs`: 입력 칸 `attachToEventPoint`(`stayInPlace` 바로 아래, 툴팁), 입력·값 생성자 끝 선택 인자, `ToCue` 전달, 값 `AttachesToEventPoint`, 조건 둘(ActorEventPoint 아님·Stay In Place와 함께 = `ArgumentException`, 문구에 칸 이름) — 부트의 큐 목록 생성(`CombatEventCues`)에서 지점 번호 칸과 같은 길로 멈춘다 |
| Wa.3 | `ICombatUnitClip.TryGetEventPointTransform`(계약 문서: 제약 원본으로만 읽음), `FieldUnitView.PresentationUnitClip`(대여 확인 뒤 채널로), `UnitClipChannel`(이벤트 지점 값 `TryGet` 한 줄). 구현하는 곳은 하나(시험 가짜 없음) |
| Wb.1 | `CombatEffectPlacement`: 칸 `AttachPoint`·`IsAttached`, 인스턴스 입구 `AttachedTo(unit, point)`(같은 끝·잡음 그대로, 따라갈 유닛 = 지점 유닛), `AsHeld`가 붙임을 이어 줌, 요약 "값은 다섯" |
| Wb.2 | `CombatEffectFollower`: `BeginAttached(presence, point, seconds)`(받침을 지점 자세에 놓고 제약을 켬), 공통 준비 `BeginUse`(앞 이펙트의 붙임도 뗌), `Attach`·`Detach`(원본 하나·가중치 1·오프셋 0·세 축·잠금 / 끄고 원본 비움), `LateUpdate`: 붙은 받침은 표시 조회의 위치를 쓰지 않고 숨음·사라짐만 봄, 사라지면 먼저 떼고 바로 멈춤, 받침이 비면 뗌, 클래스 문서 "하는 일 다섯" |
| Wb.3 | `CombatEffectWindow.Play`: 붙는 놓기 값이고 그 유닛 표시가 지금 붙어 있으면 `BeginAttached`, 아니면 지금 `Begin`(붙는데 표시가 없으면 따라가기처럼 그 자리에 머묾 — 옛 식 그대로). 붙는 이펙트에는 표면 투영을 쓰지 않음(TP-7). 창구 문서 E-R1 단락 한 줄 |
| Wb.4 | `CombatEffectPiece`: `_at`이 (자리, 놓기 값)을 함께 돌려주게 바꾸고 `_placement` 칸을 걷음. `AtEventPoint`는 붙는 큐면 같은 순간 지점 Transform을 꺼내(없으면 TP-8 예외) `placement.AttachedTo(unit, point)`. `At`은 같은 놓기 값을 그대로 돌려줌 |

계획과 다른 점(사용자 확인 대상):

- **D-1(TP-4):** `AttachedTo`를 정적 `(cue, unit, point)` 대신 놓기 값의 인스턴스 입구 `(unit, point)`로 했다. 끝 규칙(큐 끝 → 시간·잡음)을 `ForCue` 한 곳에 남기려고다. 조각이 `ForCue`로 끝을 정한 값에 붙임만 더한다. `ForCue`는 붙임을 보지 않는다는 문장을 그 문서에 넣었다.
- **D-2(TP-5):** 제약은 받침을 만들 때가 아니라 그 받침이 처음 붙을 때 한 번 만든다(붙지 않는 받침에는 컴포넌트가 생기지 않음). 그 뒤 수명은 계획대로(다른 이펙트를 받음·빔·바로 멈춤에 끄고 원본 비움).
- **D-3(Wb.4):** 행동 끝 큐의 "행동이 이미 끝났으면 내지 않음" 판단이 자리·놓기 값을 구한 뒤로 옮겨졌다. `At`은 자리가 고정값이라 차이가 없고, `AtEventPoint`에는 행동 묶음이 없어 닿지 않는다.
- **D-4(계획에 없던 것):** 붙은 지점 Transform이 파괴되면(참조는 남았는데 Unity가 null로 봄) 표시가 사라진 것과 같이 떼고 바로 멈춘다(`LateUpdate`). 지점 유닛 표시가 그대로인데 모델만 바뀌는 경우의 안전장치다.

확인(사용자, Ua·Ub 합쳐서): ① 컴파일 ② 부트 문제 없음(기존 큐는 모두 붙음 꺼짐) ③ 인스펙터 이펙트 큐 항목에 `Attach To Event Point` 칸 ④ `ActorBody` 큐에 붙음을 켜면 부트에서 멈춤(문구에 큐 위치) — 확인 뒤 되돌림 ⑤ 총구 섬광(에블린·와이엇 `GunFire`)·몸 자리 이펙트(피격 Hit·보호막 유지) 그대로.

### 7.2 Wc.0 다시 셈(2026-11-23, 파일 변경 없음) — WA-c는 여기서 멈춤

- `CombatAttack_Melee`를 쓰는 외형 13개(계획 때와 같음), 프리팹 8개: `CowBoy`·`Gravedigger`(묘지기 = 레베카 `UnitVisual_SoulEater`)·`EnemyMiner`(광부, 외형 셋)·`EnemyShabow`(샤보우, 외형 셋)·`EnemyHeavy`(외형 둘)·`DemonAxe`·`DemonGauntlet`·`DemonScythe`. DB의 다른 에셋(특수 공격 줄·스킬 외형 등)은 이 공격 표시를 참조하지 않는다.
- 지금 Event Points:
  - `Gravedigger`: 0번 = `EffectPoint`(FBX 뼈 아래 빈 Transform). 이 번호를 쓰는 큐는 지금 없다 — 레베카의 특수 공격 줄 공격 표시 `CombatAttack_SoulEater`에는 이벤트 지점 큐가 없다. **옮겨도 다른 연출은 바뀌지 않는다(TP-10).**
  - `EnemyMiner`·`EnemyHeavy`·`DemonAxe`·`DemonGauntlet`·`DemonScythe`: 빈 목록.
  - `CowBoy`·`EnemyShabow`: 이벤트 컴포넌트가 아직 옛 칸(`muzzle`·`effectPoint`·`additionalAttackPoints`, 모두 비어 있음)으로 저장돼 있어 Event Points는 실제로 빈 목록이다. Unity에서 칸을 넣고 저장하면 옛 칸은 지워진다(해 없음).
- 광부 작업 트리(`EnemyMiner.prefab`, 커밋 전): 무기 뼈 아래에 꺼진 `MeleeAttack` 인스턴스가 있다(지역 위치 (0.09, 0.547, −0.979), 회전 x −90, 트레일 수명 0.5 — 프리팹 원본은 0.1). Event Points 0번 자리의 기준으로 쓸 수 있다. 인스턴스 자체는 0번 지점을 넣은 뒤 지우는 것을 권한다(꺼져 있어도 유닛 안 그리기라 모델 부분 판정에 섞일 수 있음, 큐가 같은 이펙트를 또 냄).
- **Wc.1(사용자)이 끝나야 Wc.2(큐 전환)를 한다.** 큐만 먼저 바꾸면 8개 중 하나라도 0번이 비어 있을 때 부트가 멈춘다. 남은 결정: TP-10(묘지기 0번을 무기 끝으로 옮길지 — 레베카 기본 공격은 손이라 "무기 끝" = 손 끝일 수 있음).

### 7.3 WA-c 사용자 진행 — 공유 큐 대신 복사본(2026-11-23, 계획과 다른 점, 스테이지만·커밋은 사용자)

사용자가 계획의 "공유 큐 `CombatAttack_Melee` 하나를 바꿈"(Wc.2) 대신, 지점을 넣은 프리팹의 외형만 복사본을 쓰게 했다(사용자 "그냥 AttackSetting melee 하나 복사해서 Attach To EventPoint 키면 된단거지?" → "내가 할게"). 바뀐 것(모두 사용자 에디터 작업, Claude는 상태만 확인):

- 새 공격 표시 `AttackSetting/CombatAttack_MeleeEffect.asset`(+ `.meta`): MeleeAttack · 시점 Event2 · ActorEventPoint 0 · 회전 Point · 붙음 켬 · 회전 보정 (−90, 0, 0) · Seconds 1초. TP-9와 다른 점: 시점 Event1 → Event2(휘두름 시작 표식, 설계 §3 권장), 회전 보정 −90 그대로.
- 원본 `CombatAttack_Melee`: 큐를 비움(HEAD와 같음). 원본을 쓰는 외형(카우보이·레베카·광부/무덤지기 특성 외형 넷·헤비 특성·악마 셋)은 베기 이펙트가 없다.
- 외형 셋을 복사본으로: `UnitVisual_Demon`(광부)·`UnitVisual_Gravekeeper`(무덤지기)·`UnitVisual_Heavy`(헤비, Unity가 새 칸 `mainPortraitOffset`·`mainPortraitScale` 기본값도 함께 저장).
- 프리팹 셋에 무기 뼈 아래 `EffectPoint`를 Event Points 0번으로: `EnemyMiner`(광부 — 앞서 넣었던 꺼진 `MeleeAttack` 인스턴스는 지움)·`EnemyShabow`(무덤지기 — 옛 이벤트 칸 정리, 몸 상자는 같은 값으로 다시 저장됨)·`EnemyHeavy`.
- 공격 클립 `ClipEvent2`: 광부 `Enemy_Miner_Attack` 0.3 → 0.6초, 무덤지기 `Enemy_Horse_Shovel_Attack` 0.5초 새로, 헤비 `EnemyHeavy_Attack` 0.967초 새로. 복사본 시점이 Event2라 이 세 클립에 표식이 있어야 부트가 통과한다(확인함).
- `MeleeAttack.prefab`(민형님): 앞서 넣은 `ParticleStopNotifier`에 더해 사용자가 Looping·Play On Awake를 켬.
- 보고만: 광부 프리팹에 FBX 자식 Transform 하나(fileID 1996328656373104237)의 위치 덮어쓰기 (0, 0.00314, 0.00007)가 새로 생김 — 의도한 값인지 사용자 확인 대상(함께 스테이지함).

남은 것: 카우보이·악마 셋(지점 없음)·레베카(0번 `EffectPoint` 그대로 쓸지, TP-10)의 연결, WA-d(공유 메모·묶음 끝 검토), Unity 재생 확인.
