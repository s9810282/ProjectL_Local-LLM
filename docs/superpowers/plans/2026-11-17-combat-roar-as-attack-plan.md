# 전투 포효를 보스 공격으로 · 공격 코드 모션 걷기 Task 계획

- 날짜: 2026-11-17
- 설계: [roar-as-attack-design](../specs/2026-11-17-combat-roar-as-attack-design.md)(RA1~RA9)
- 결정: 11-17 사용자 "권장안으로 계획" = Q-A·Q-C~Q-G 모두 A. Q-B는 해당 없음 — 보스는 `canBasicAttack: 0`이라 Core상 일반 공격이 없음(사용자 지적, 설계 §1.2 정정).
- 상태: **RA-a~RA-c 코드·에셋 완료, RA-d 문서·검토, 검토 L1·L2·L15 반영(11-18, 실행 기록 §7). Unity 확인 Ua·Ub·Uc 모두 문제 없음(11-18 사용자, §7.6).** 커밋·push `9e60fa98c`(11-18). 남은 것은 현강님 메모 §10 전달뿐이다. 계획에서 정한 것 TP-1~TP-20(§0.2)은 사용자 확인 대상이다.

## 진행 규칙

- Phase마다 멈추고 보고한다. 계획과 다른 결정이 필요하면 구현하지 말고 먼저 묻는다.
- 전투 View 작업이라 MSBuild를 돌리지 않고 새 시험을 쓰지 않는다. 보고에는 "컴파일 미확인"을 적는다. 컴파일·재생 확인은 사용자가 Unity에서 한다(§5).
- 검토 에이전트는 묶음 끝(RA-d)에 한 번 돌린다.
- 커밋·push는 사용자가 한다. 커밋 묶음은 §6.
- 쓰지 않게 되는 에셋은 지우지 않고 보고한다. 예외는 사용자가 지우라고 정한 코드 모션 부품 에셋 넷과 그 폴더(Q-E A)다.

## 0. 착수 조건과 계획에서 정한 것

### 0.1 착수 조건

- 커밋 전 작업 셋(피격 구조 HC, 클립 칸 CS, 유닛 소리 US)이 이 계획이 고칠 파일(`CombatAttackStart`·`CombatAttackPlayback`·처리기·`CombatSceneEventPresenter`·설정 SO)을 이미 고친 상태다. **먼저 커밋해 두기를 권한다.** 섞인 채 진행할지는 사용자 결정이다.
- Task를 시작할 때 고칠 파일의 지금 줄을 다시 읽는다(줄 번호는 11-17 작업 트리 기준).

### 0.2 계획에서 정한 것 (확인 대상)

- **TP-1 범위 조립의 덧붙일 자리:** `CombatClipAttack.ComposeMelee` 끝에 `out CombatClipPoints points`를 더한다. 값은 클립 항목 번호(`Played`)와 맞는 순간 항목 번호(`Hit`) 둘이다. 형식은 `CombatClipAttack.cs` 안의 작은 readonly struct라 새 파일이 없다. 호출 둘(범위·일반 근접)을 맞춘다.
- **TP-2 범위 조립 입구:** `CombatAttackStart.TryComposeArea(shape, settings, version, out CombatComposition composition, out CombatClipPoints points)`를 둔다. 공격자 클립이 없으면 false다. `TryBeginArea`(범위 스킬)는 이것을 불러 시작만 한다.
- **TP-3 포효 공격 모양:** `CombatAttackShape.ForRoar(CombatRoarEvent roar, Rotation4 bossRotation)`.
  - 출처 = 포효 사건, 공격자 = 보스, 방향 = 보인 방향, 타격 칸 없음, 주 대상 없음, 완료 = 첫 유효 해제, 가로채기 없음.
  - 영향 칸 = `Attack.AffectedCells`(대상 있음), 아니면 `AreaCells`.
  - 보스 방향은 보인 사실의 `Rotation`이다(스킬의 `CasterRotationOf`와 같은 읽기). 전체 지정 결과의 공격 방향은 기본값(R0)이라 쓰지 않는다(`CombatAttackPlayback.cs:51` 주석과 같은 이유).
- **TP-4 포효 처리기 생성 인자:** `(pieces, attackStart, facts, highlight, camera, cameraMotion)`. 능력 동작 값·공격 재생·매퍼·사건 소리를 받지 않는다. Presenter 생성 줄 하나를 바꾼다. Factory는 바뀌지 않는다(처리기는 Presenter 안에서 만듦).
- **TP-5 포효 조립의 덧붙임:**
  - 카메라를 쓸 수 있으면 `LeaseCameraZoom` + 줌인 `AtStart()`.
  - 흔들림 `After(points.Hit, CombatPieceSignal.Hit)`.
  - 줌 복귀 `After(points.Played)`, 강조 끄기 `After(points.Played)`.
  - 시작 전 대기는 없다.
- **TP-6 줌 시간 칸:** "카메라 연출" 묶음의 `roarZoomRatio` 바로 아래에 `roarZoomSeconds`(기본 0.5, `[Min(0f)]`, 검사 `ValidateSeconds`)를 둔다. `CombatCameraMotionSettings`에 `RoarZoomSeconds`를 더한다. 줌인·복귀가 각각 이 시간이다.
- **TP-7 포효 시작 실패:** 보스 표시가 없거나 조립을 시작하지 못하면 false를 돌려준다. 그러면 틀이 강조를 보인 채 행동 간격만큼 머문 뒤 완료한다(지금과 같음, 설계 P6). 범위 스킬 입구는 지금처럼 시작 실패면 예외다.
- **TP-8 새 공격 표시 에셋:** `DataBaseSO/ViewGroup/CombatPresentation/AttackSetting/CombatAttack_Stage1Boss.asset`(+ 새 GUID `.meta`).
  - 내용은 `CombatAttack_Melee` 사본이다(RA-a 때는 코드 모션 부품 참조도 그대로 — RA-c에서 지움).
  - 큐는 이펙트 하나: `effect: 6`(Stage1Boss1), `anchor: 2`(Event1), `point: 3`(ActorBody), 지연 0, 보정 0, 끝 Natural.
- **TP-9 `TraitVisual_Roar`:** `activations: []`. 이름·설명·아이콘·흔적 칸은 그대로다.
- **TP-10 RA-a에서 지우는 파일:** `CombatFacingAttackPiece.cs`(+ `.meta`) — 포효만 쓴다. `CombatAttackPlayback`의 정면 공격 갈래(`shape == null`)는 RA-c에서 코드 모션과 함께 지운다. RA-a 동안에는 부르는 곳이 없을 뿐 컴파일된다.
- **TP-11 소환 값 객체:** `CombatAbilityMotionSettings` 이름은 그대로 두고, 생성자를 소환 값 넷으로 줄인다. `Instant`·`From`·주석도 맞춘다(설계 P2).
- **TP-12 덮어쓰기 걷기의 호출 맞춤:** `CombatActivationRow` 생성자에서 `presentation` 인자를 지운다. 호출 셋:
  - `CombatActivationRows.cs:49`
  - 개발 미리보기 `PreviewTraitFeedbackValidation.cs:36`
  - 문구 `TraitActivationPreviewHost.cs:300`의 "추가 공격 표시" 부분
  - 둘 다 우리 줄이다(Droute·Claude 이력). 특성 처리기는 `TryBegin(childShape, null, …)`로 부른다.
- **TP-13 클립 없음 = false:** 공격 시작의 "클립이 없으면 코드 모션" 갈래는 false로 바꾼다. 창구 `TryGetAttackClip`이 표시 없음과 클립 없음을 같은 false로 답하기 때문이다. 클립 없음은 부트 규칙(TP-14)이 막으므로, 실행 중 false는 표시가 없을 때뿐이다. 범위 스킬은 지금 대체 길이 false면 틀의 일반 경로로 가므로 그대로다. **설계 P5(예외)와 다른 점.**
- **TP-14 부트 규칙:** `CombatUnitAnimationRules.ValidateUnit`에서 묶음 유무와 상관없이 `attack != null && animation?.Attack == null`이면 예외다. 문구: "공격 표시가 있는 유닛은 공격 클립이 필요합니다(코드 모션 공격은 없음)". 원본은 이 한 곳이다.
- **TP-15 공격 재생 정리:** 코드 모션 수명(`CombatAttackPresenter`)이 없어지면 함께 걷는 것들:
  - `IsPlaying`, `_unavailable`·`IsUnavailable`·`CancelUnavailable`, Tick의 모션 갈래
  - 공격 재생기의 `BlocksFinalFacts`·`AttackBusy`·`Unavailable` 답
  - `CombatStartBlock.AttackBusy` 값(다른 사용처 없음 확인됨). `Unavailable`은 조각 실행 재생기도 써서 남긴다.
  - 남기는 것: 투사체 비행 Tick·Gate 겹침 답·출처 수명이 남으므로 실행 목록의 공격 재생기 자리는 그대로다.
- **TP-16 `ICombatAttackUnitPose`:** 형식은 남긴다. 창구 `BeginAttackPose`·`FieldUnitView.BeginAttackPose`·전략 맥락 `BeginAttackPose`는 코드 모션만 부르므로 지운다. 자세 채널·피격·사망·서는 자리가 쓰는 `BeginPose`·`PresentationUnitPose`는 그대로다.
- **TP-17 곡사 무기:** 창구 `TryGetMortarWeapon`, 표시 계약 `MortarWeapon`, 전략 맥락 `TryGetMortarWeapon`, 곡사 궤적의 무기 총구 갈래를 지운다. `CatusCannonWeaponView`는 필드·메서드를 비운 빈 MonoBehaviour로 남긴다. 프리팹 YAML에 남은 직렬화 값은 Unity가 무시한다. `BallistaWeaponView`와 같은 꼴이다.
- **TP-18 공격 표시 값:** SO의 `codeMotion` 칸과 부품별 분기(`CombatAttackPresentationSO.cs:20·38-46·58`), Data의 코드 모션 값(`HasCodeMotion`·반동·사격 시간·준비·복귀·버킷·근접 다섯)과 생성자 인자를 지운다. 수 규칙 `CombatPresentationValueRules`는 일반 함수라 그대로다.
- **TP-19 에셋 정리:**
  - 공격 표시 에셋 10개(9 + 새 `CombatAttack_Stage1Boss`)의 `codeMotion:` 줄을 지운다.
  - 부품 에셋 넷 + `.meta`와 폴더 `CodeMotion` + `.meta`를 지운다(Q-E A).
  - 부품 SO 코드 넷 + `.meta`도 같은 커밋에서 지운다.
- **TP-20 개발 장면·도구 확인:** RA-c 착수 때 `CombatCodeMotion_`·`codeMotion`·`TryBeginMotion`을 `.cs`·`.unity`·`.prefab`·`.asset` 전체에서 다시 찾는다. 계획 때는 공격 표시 에셋 말고 참조 없음.

## 1. RA-a 포효를 클립 길로 (화면 변화 있음)

| Task | 내용 | 파일 |
|---|---|---|
| Ta.1 | `CombatClipPoints`(readonly struct: `Played`·`Hit`) + `ComposeMelee` 끝 `out` 인자(TP-1). 주석의 "포효가 나중에 이 항목 묶음을 쓸 수 있게" 문장을 지금 사용으로 고침 | `Presentation/Pieces/CombatClipAttack.cs` |
| Ta.2 | `TryComposeArea`(TP-2), `TryBeginArea`가 그것을 부름, 일반 근접 호출(`ComposeClip`)은 `out _` | `Playback/Support/CombatAttackStart.cs` |
| Ta.3 | `ForRoar`(TP-3) | `Presentation/Attack/CombatAttackShape.cs` |
| Ta.4 | 포효 처리기 다시 쓰기(TP-4·TP-5·TP-7): `CollectHighlight` 그대로, 가로채기 경고 그대로, `TryBeginBeforeFacts` = 모양 → `TryComposeArea` → 카메라·강조 덧붙임 → `_pieces.TryBegin`. 정적 `Compose`는 덧붙임만 하는 함수로 바꿈(조립을 받아 항목을 더함) | `Playback/Handlers/CombatRoarEventHandler.cs` |
| Ta.5 | Presenter 생성 줄의 포효 인자(TP-4) | `Playback/CombatSceneEventPresenter.cs:210` |
| Ta.6 | `CombatFacingAttackPiece.cs`(+ `.meta`) 삭제(TP-10). 이 조각을 `see cref`로 가리키던 주석 셋(`CombatCodeMotionPiece.cs:14`·`CombatFaceTargetPiece.cs:13`·`CombatPieceStart.cs:30`)도 함께 고침(풀리지 않는 cref 경고를 피함) | `Presentation/Pieces/` |
| Ta.7 | 설정 SO: 포효 값 셋 칸·읽기·검사 삭제, `roarZoomSeconds` 추가(TP-6), 기본 에셋 줄 맞춤(같은 커밋) | `DataBaseSystem/.../CombatPresentationSettingsDataSO.cs`, `DataBaseSO/ViewGroup/CombatPresentationSettings/CombatPresentationSettings_Default.asset` |
| Ta.8 | `CombatAbilityMotionSettings` 소환 값만(TP-11), `CombatCameraMotionSettings.RoarZoomSeconds` | `Playback/Support/` 두 파일 |
| Ta.9 | 새 공격 표시 에셋(TP-8), `UnitVisual_StageBoss1` 공격 표시 GUID 교체, `TraitVisual_Roar` 360 줄 삭제(TP-9) | `DataBaseSO/ViewGroup/…` |
| Ta.10 | 보고 전 정적 대조: 포효 처리기를 부르던 곳·`RoarDelaySeconds` 등 지운 이름이 남지 않았는지 grep | — |

주의:
- 포효의 소리는 범위 조립의 소리 창구가 낸다(`SinksFor` → `UnitSoundsOf(shape.Source)`가 포효를 보스 공격 줄로 답함). 처리기에서 따로 내지 않는다(설계 RA6).
- 360 발동은 선행 구간이다. 보스 묶음 시작 기준이 AfterLead라 추가 처리가 없다.

## 2. RA-b 특성 줄 덮어쓰기 걷기 (화면 변화 없음)

| Task | 내용 | 파일 |
|---|---|---|
| Tb.1 | `attackPresentation` 칸·툴팁(50·52)·속성(87)·요약 문장(20) 삭제. 검사 셋: 138 조건, 167-176 블록, 209 조건에서 이 칸 부분 삭제 | `DataBaseSystem/Data/View/Table/Trait/Item/TraitActivationVisual.cs` |
| Tb.2 | 발동 줄 그리기 목록에서 `"attackPresentation"` 한 줄 | `DataBaseSystem/Editor/CombatBodyTextDrawer.cs:101` |
| Tb.3 | `CombatActivationRow`의 `Presentation`·생성자 인자 삭제(TP-12) | `Playback/Support/CombatActivationRows.cs` |
| Tb.4 | 특성 처리기 `childPresentation` 삭제, `TryBegin(childShape, null, …)`, 주석 "공격 표시는 줄의 덮어쓰기" → "발동 유닛의 공격 표시" | `Playback/Handlers/CombatTraitEventHandler.cs` |
| Tb.5 | 개발 미리보기 두 곳(TP-12) | `ViewSystem/Dev/TraitPreview/…` |
| Tb.6 | `CombatAttackStart.TryBegin`·`CombatAttackPlayback.TryBeginMotion`의 `settings` 인자 설명을 "스킬 외형의 공격 표시"로 고침(인자 자체는 스킬 경로 비행 때문에 남김) | 두 파일 주석 |

## 3. RA-c 공격 코드 모션 걷기 (화면 변화 없음)

| Task | 내용 | 파일 |
|---|---|---|
| Tc.0 | TP-20 다시 찾기 | — |
| Tc.1 | 부트 규칙(TP-14) | `DataBaseSystem/Data/View/CombatPresentation/CombatUnitAnimationRules.cs` |
| Tc.2 | 공격 시작: `BeginCodeMotion` 삭제, `TryBegin`·`TryComposeArea` 클립 없음 = false(TP-13) | `Playback/Support/CombatAttackStart.cs` |
| Tc.3 | 전략: `TryBeginCodeMotion`·`SupportsFacingMotion`·`CreateAnimation`·코드 모션용 `PoolOf`·`StartWithPose` 등 코드 모션 부분 삭제. `FireShot`·궤적·접촉은 남김 | `Presentation/Attack/CombatAttackStyle.cs`·`CombatMeleeStyle.cs`·`CombatLinearStyle.cs`·`CombatMortarStyle.cs` |
| Tc.4 | 전략 맥락에서 코드 모션 멤버 삭제(`BeginAttackPose`·`TryGetMortarWeapon`·`BeginAnimation`·`CancelUnavailable`, TP-16·TP-17) | `Presentation/Attack/ICombatAttackStyleContext.cs` |
| Tc.5 | 공격 재생: `TryBeginMotion`·`HasCodeMotion` 둘·`BeginAnimation`·`_attack` 수명·TP-15 상태 삭제, 코드 모션 계측(`_motionProfile.MotionTick`) 삭제 | `Presentation/Attack/CombatAttackPlayback.cs` |
| Tc.6 | 공격 재생기 답 정리(TP-15), `CombatStartBlock.AttackBusy` 삭제(직렬화되지 않는 실행 값이라 뒤 값 번호가 밀려도 무방) | `Playback/Players/CombatAttackPlayer.cs`, `Playback/Players/CombatStartQuery.cs` |
| Tc.7 | 파일 삭제(+ `.meta`): `CombatAttackMotion`·`CombatMeleeAttackAnimation`·`CombatLinearAttackAnimation`·`CombatMortarAnimation`·`CombatAttackPresenter`·`ICombatAttackAnimation`·`CombatCodeMotionAttack`·`CombatCodeMotionPiece` | `Presentation/Attack/`·`Presentation/Pieces/` |
| Tc.8 | 신호 `CombatPieceSignal.MotionCue = 5` 삭제(코드 모션 조각 둘만 냄 — 확인됨, 값 번호는 비움). 문서 주석의 코드 모션 문장(`CombatCueAnchor.Event1` "코드 모션이면 타격·발사", `CombatPieceStart`·`CombatFaceTargetPiece`·`CombatHitGate`·`CombatUnitAnimationSO` 툴팁 "본 단계 몸 클립을 비우면 공격은 코드 모션") 고침 | 여러 파일 주석 |
| Tc.9 | 창구·표시(TP-16·TP-17): `BeginAttackPose`·`TryGetMortarWeapon`·`MortarWeapon` | `Display/Unit/CombatUnitPresentationWindow.cs`·`FieldUnitView.cs`·`ICombatUnitPresentationTarget.cs` |
| Tc.10 | `CatusCannonWeaponView` 비우기(TP-17) | `Display/Unit/CatusCannonWeaponView.cs` |
| Tc.11 | 공격 표시 SO·Data(TP-18) | `DataBaseSystem/Data/View/CombatPresentation/CombatAttackPresentationSO.cs`·`CombatAttackPresentationData.cs` |
| Tc.12 | 부품 SO 코드 넷 삭제, 에셋 정리(TP-19) | `DataBaseSystem/Data/View/CombatPresentation/Combat*MotionSO.cs`, `DataBaseSO/ViewGroup/CombatPresentation/CodeMotion/`, `AttackSetting/*.asset` 10개 |
| Tc.13 | 보고 전 정적 대조: 지운 형식·멤버 이름 grep 0, `using` 남은 것 정리 | — |

## 4. RA-d 문서·검토

- 폴더 배치 안내 `viewDocs/combat-view-folder-guide.md`: 지운 파일 줄, §2 규칙 "공격 동작은 클립 하나".
- 이펙트·소리 창구 안내(`handoffs/2026-10-29-combat-effect-sound-cue-guide.md`): 포효 이펙트 자리(보스 공격 표시 Event1), 코드 모션 문장.
- 대신함 표시(설계 P8): 보스 활성화 설계 D6b, 히트 타이밍 설계 §6 Q1, 카메라 연출 조각 설계 K6, 유닛 소리 계획 TP-5, 특성 발동 연출 설계 TA2(덮어쓰기), 범용 연출 구조 설계 G4·G5(코드 모션 부품).
- 설계 문서 §9 구현 메모(계획과 다른 점).
- 묶음 끝 검토 에이전트 한 번(7기준).
- 공유: 없음 예상(바꾸는 줄이 모두 우리 줄 — 착수 때 다시 확인).

## 5. Unity 확인 (사용자)

### Ua (RA-a 뒤)

1. 컴파일 성공, 부트 통과(DB 생성 — 설정 표·새 공격 표시 에셋·외형 연결).
2. 보스 포효(카운트가 찼을 때):
   - 360 발동 뒤 보스 공격 클립(`Stage1Boss_Attack`)이 재생된다.
   - 클립 Event1에 `Stage1Boss1` 이펙트가 보스 몸에서 난다.
   - 맞는 순간 대상 피격·넉백이 난다.
3. 카메라: 공격 시작에 줌인(0.5초), 맞는 순간 흔들림, 클립 끝 뒤 줌 복귀(0.5초). 줌 복귀 동안 다음 행동이 기다리는 것은 받아들인 동작이다(§7.4 M1).
4. 재생 중 포효 범위 칸이 강조되고, 클립 끝에 꺼진다.
5. 대상 없는 포효(범위 안 아군 없음)도 클립이 재생되고 멈추지 않는다.
6. 포효 소리가 보스 공격 소리 줄 시점에 난다.
7. 커짐·작아짐이 없다.
8. 그대로인지 확인할 것: 소환 연출, 포효 예고(카운트 1 남음), 범위 스킬 화약꽃.

### Ub (RA-b 뒤)

1. 부트 통과(특성 외형 표 — `TraitVisual_DoubleShot`에 남은 직렬화 줄 무시).
2. 난사 추가 공격이 Akimbo 공격 클립으로 그대로 난다.
3. 특성 발동 줄 인스펙터에 "Attack Presentation" 칸이 없다.
4. 특성 미리보기 장면 문구.

### Uc (RA-c 뒤)

1. 컴파일 성공, 부트 통과. Missing Script·깨진 참조 경고가 없다(공격 표시 에셋 10개).
2. 모든 일반 공격: 근접(Demon·Gravekeeper·Heavy·Cowboy·SoulEater·Boomber), 직선(Sniper·Akimbo 연발·ShotGun), 곡사(CactusCannon·UndeadCannon·Ballista).
3. 범위 스킬 화약꽃, 경로 스킬 마탄, 끌어오기 공격(Cowboy), 조기 공격(죽음의 손 휩쓸기).
4. 공격 궤적 미리보기(곡사 출발점 = 유닛 위치).
5. `StageSelect_TEST_S.unity`의 CactusCannon에 Missing Script가 없다.
6. (선택) 공격 표시만 있고 클립 묶음이 없는 외형을 표에 넣으면 부트가 문구와 함께 멈춘다.
7. 공격 표시 에셋 인스펙터에 Code Motion 칸이 없고, CactusCannon 프리팹의 `CatusCannonWeaponView`가 칸 없는 컴포넌트로 보인다(§7.3).
8. (검토 L1·L2 반영, §7.5) 포효 때 보스가 돌지 않고 지금 보는 방향(플레이어 쪽) 그대로 공격 클립을 재생한다 — 맨 윗줄 보스(`Combat_Chapter2_Boss` (7,14))에서 확인. 포효 범위 강조 칸은 Ua 4와 같다.
9. (§7.5) 일반 근접·범위 스킬 화약꽃은 지금처럼 목표 쪽으로 돈다(포효만 바뀜).

## 6. 커밋 묶음

- **RA-a 한 커밋:** 코드 + 설정 SO·기본 에셋 + 새 공격 표시 에셋(+ `.meta`) + `UnitVisual_StageBoss1` + `TraitVisual_Roar` + 지운 `CombatFacingAttackPiece.cs`(+ `.meta`). 설정 코드와 에셋이 갈리면 DB 생성이 실패한다.
- **RA-b 한 커밋:** 코드만.
- **RA-c 한 커밋:** 코드 + 부품 SO 코드 넷 삭제 + 부품 에셋 넷·폴더 삭제 + 공격 표시 에셋 10개. 부품 SO만 지우면 에셋이 Missing Script, 에셋만 지우면 참조가 깨진다.
- **RA-d:** 문서.
- 커밋 전 작업 셋(HC·CS·US)과 같은 파일이 섞이면 hunk로 나눠야 한다(§0.1).

## 7. 실행 기록

### 7.1 RA-a 코드·에셋 완료 (11-17 사용자 "그대로, RA-a 진행" = TP-1~TP-20 그대로, 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Ua 대기)

- 착수 때 확인: 고친 파일의 차이 줄 수가 이번 변경과 같다. 커밋 전 작업 셋(HC·CS·US)의 hunk는 이 파일들에 섞이지 않았다.
- **코드**
  - `CombatClipAttack.cs`: `CombatClipPoints`(Played·Hit) struct를 같은 파일에 두고, `ComposeMelee`가 `out points`로 돌려준다.
  - `CombatAttackStart.cs`: `TryComposeArea(shape, settings, version, out composition, out points)`. `settings`가 null이면 공격자 외형의 공격 표시를 쓴다. `TryBeginArea`는 이것을 불러 시작만 하고(클립 없으면 지금처럼 코드 모션), 일반 근접 `ComposeClip`은 `out _`.
  - `CombatAttackShape.cs`: `ForRoar(roar, bossRotation)`.
  - `CombatRoarEventHandler.cs` 다시 씀: 생성 인자 `(pieces, attacks, facts, highlight, camera, cameraMotion)`. `TryBeginBeforeFacts` = 가로채기 경고 → `ForRoar` → `TryComposeArea(shape, null, …)` → `AddRoarPieces` → `_pieces.TryBegin`. `AddRoarPieces`가 옛 정적 `Compose`를 대신한다(줌인 AtStart, 흔들림 After(Hit, Hit), 줌 복귀·강조 끄기 After(Played)). `CollectHighlight`는 그대로다.
  - `CombatSceneEventPresenter.cs:214` 포효 생성 줄.
  - 설정 SO: 포효 값 셋 칸·읽기·검사와 `ValidatePeakScale`을 지웠다. 묶음 머리말 "보스 능력 연출" → "보스 소환 연출". `roarZoomSeconds`(0.5)·`RoarZoomSeconds`·검사를 더했다. 포효 줌·흔들림 툴팁의 "커짐·작아짐", "박치기" 문구를 고쳤다.
  - `CombatAbilityMotionSettings`는 소환 값 넷만 남겼고(이름 그대로, P2), `CombatCameraMotionSettings`는 둘째 인자로 `roarZoomSeconds`를 받는다.
  - `CombatFacingAttackPiece.cs`(+ `.meta`) `git rm`(스테이지됨).
  - 주석: 조각을 가리키던 cref 셋, `CombatAttackPlayback`의 `CombatRoarEventHandler.Compose` cref, `CombatScalePiece`·`CombatHighlightClearPiece`·`CombatEventPresentationValues`·`CombatCameraWindow`의 포효 문장.
- **에셋**
  - 새 `CombatAttack_Stage1Boss.asset`(+ `.meta`, GUID `8a52ec2a10c100d67feca3988bc9a048`, CRLF): Melee 사본 + 이펙트 큐 하나(6·Event1·ActorBody).
  - `UnitVisual_StageBoss1` 공격 표시 GUID 교체(한 줄).
  - `TraitVisual_Roar` `activations: []`.
  - `CombatPresentationSettings_Default.asset`: 세 줄 삭제, `roarZoomSeconds: 0.5` 한 줄 추가.
- **계획과 다른 점**
  1. TP-1의 `out` 인자는 맨 끝이 아니라 `lead` 바로 뒤다. C#에서 `out` 인자는 선택 인자 뒤에 올 수 없다.
  2. `TryComposeArea`는 공격 표시를 정하고 투사체 묶음인지 검사한 뒤에 클립을 찾는다. 옛 `TryBeginArea`의 "투사체 묶음이면 예외가 먼저" 순서를 지키려는 것이다.
  3. 포효 처리기는 보스 공격 표시를 창구에서 따로 읽지 않는다. `TryComposeArea`의 null = 공격자 표시 규칙으로 받으므로 TP-4의 인자 목록 그대로다.
- **정적 대조:** 지운 이름(`RoarPulseSeconds`·`RoarPeakScale`·`RoarDelaySeconds`·`ValidatePeakScale`·`CombatFacingAttackPiece`) 0, 바꾼 입구(`ComposeMelee`·`TryBeginArea`·포효 생성자·카메라 값 생성자·소환 값 생성자)의 호출처가 모두 맞음. `Assets/Tests`는 이 형식들을 쓰지 않는다. 보스 공격 클립 `Stage1Boss_Attack.anim`에 `ClipStart`·`ClipEvent`·`ClipEnd` 표식이 있어 Event1 큐 검사를 통과할 것으로 본다.
- **보는 동작:** 포효 = 360 발동 → 보스 공격 클립(커짐·작아짐·대기 없음), Event1에 이펙트, 맞는 순간 흔들림, 공격 시작 줌인·클립 끝 뒤 줌 복귀(각 0.5초), 재생 강조는 클립 끝에 꺼짐. 소리는 보스 공격 소리 줄 시점이다. 확인 목록은 §5 Ua.
- **커밋:** §6 RA-a 묶음(코드 + 설정 SO·기본 에셋 + 새 공격 표시 에셋·`.meta` + 외형 + 포효 특성 + 지운 조각 파일).

### 7.2 RA-b 코드 완료 (11-18 사용자 "Ua 문제 없음, RA-b 진행해", 컴파일 미확인, 새 시험 없음, 시험 변경 없음, 화면 변화 없음, Ub 문제 없음 — 11-18 사용자)

- 착수 때 확인: 고칠 파일 다섯(`TraitActivationVisual`·`CombatBodyTextDrawer`·`CombatActivationRows`·`CombatTraitEventHandler`·Dev 미리보기 둘)은 커밋 전 변경이 없었다. 바꾼 줄은 모두 우리 줄이다.
- **코드**
  - `TraitActivationVisual.cs`(Tb.1): `attackPresentation` 칸·툴팁·`AttackPresentation` 속성·요약 문장을 지웠다. 검사 셋에서 이 칸 부분을 뺐다: StateApplied 조건, 끝의 덮어쓰기 검사 블록, 위치 교환 조건. 예외 문구도 "행동/추가 공격" → "유닛 행동"으로 맞췄다.
  - `CombatBodyTextDrawer.cs`(Tb.2): 발동 줄 그리기 목록에서 `"attackPresentation"`을 지웠다. StateApplied 안내 문구 "행동/공격 덮어쓰기는 비우세요" → "유닛 행동은 비우세요".
  - `CombatActivationRows.cs`(Tb.3): `CombatActivationRow`의 `Presentation`과 생성자 둘째 인자를 지웠다. 요약에 "추가 공격은 발동 유닛 자신의 공격 표시"를 적었다.
  - `CombatTraitEventHandler.cs`(Tb.4): `childPresentation`을 지우고 `TryBegin(childShape, null, …)`로 부른다. 클래스 요약 두 문장과 줄 주석을 고쳤다.
  - Dev 미리보기(Tb.5): `PreviewTraitFeedbackValidation.cs:36` 생성 인자, `TraitActivationPreviewHost.cs:300` 문구 "추가 공격 표시: 발동 유닛 자신의 공격 표시".
  - 주석(Tb.6):
    - `CombatAttackStart`: 클래스 설명, `_mismatchWarned`, `TryBegin`의 `settings`, `ComposeClip` 경고 주석·문구("받은 공격 표시"), `SinksFor`.
    - `CombatAttackPlayback.TryBeginMotion`의 `settings`와 C10-12 주석.
    - 이 인자는 스킬 외형의 공격 표시를 받는다. 경로 스킬 `CombatPlayerSkillEventHandler.cs:91`이 넘긴다.
    - 계열이 다르면 경고 뒤 유닛 자신의 표시로 치는 갈래는 스킬 때문에 남겼다.
  - 그 밖의 낡은 주석 둘: `CombatSceneEventPresenter.Prewarm` 요약(넣지 않는 것 = 스킬 외형 투사체), `CombatUnitPresentationWindow.HasTarget` 요약.
- **계획과 다른 점**
  1. `CombatPresentationCueRules`의 `UsesAdditionalEvents`·`UsesActorPoint`를 지웠다. 이 둘을 부르던 곳은 Tb.1에서 지운 덮어쓰기 검사뿐이라, 남기면 호출자 없는 함수가 된다. 그 cref를 쓰던 `CombatAttackStart` 주석도 고쳤다.
  2. Tb.6 대상 밖의 낡은 주석 셋을 함께 고쳤다: `CombatSceneEventPresenter`·`CombatUnitPresentationWindow` 요약 각 하나, 그리기 안내 문구 하나.
- **찾은 것(고치지 않음):** 스킬 외형(`PlayerSkillVisual`)의 공격 표시도 어느 메인이 쓸지 모르는 값이다. 그런데 지운 두 검사(Event2 이상 시점, 이벤트 지점 자리)는 이 표에 걸린 적이 없다. 지금 에셋(화약꽃 `CombatAttack_Melee`, 마탄 `CombatAttack_Linear`)은 둘 다 쓰지 않아 문제는 없다. 쓰게 되면 메인의 클립·프리팹에 그 표식·지점이 없을 때 실행 중에 문제가 날 수 있다(동작은 확인하지 않음). 스킬 외형 표 검사에 같은 규칙을 둘지는 스킬 클립 작업 때 정한다.
- **에셋 변경 없음:** `TraitVisual_DoubleShot.asset:36`에 `attackPresentation` 직렬화 줄이 남는다. Unity는 없는 필드를 무시하며, 다음 저장 때 사라진다.
- **정적 대조**
  - 지운 이름 0: `.AttackPresentation`(특성 줄)·`row.Presentation`·`childPresentation`·`UsesAdditionalEvents`·`UsesActorPoint`.
  - `new CombatActivationRow(` 호출 둘 모두 새 인자 순서다.
  - `using` 정리할 것 없음(남은 형식이 같은 이름공간을 쓴다).
  - `Assets/Tests` 참조 0.
- **커밋:** §6 RA-b 묶음(코드만, 11파일). RA-a 묶음과 같은 파일(`CombatAttackStart.cs`·`CombatAttackPlayback.cs`·`CombatSceneEventPresenter.cs`)이 있어 RA-a를 먼저 커밋하지 않았으면 함께 커밋한다.

### 7.3 RA-c 코드·에셋 완료 (11-18 사용자 "남은 작업 전부 진행 후 일괄 체크" — Ub를 기다리지 않고 이어 함, 컴파일 미확인, 새 시험 없음, 시험 변경 없음, 화면 변화 없음 예상, Uc 문제 없음 — 11-18 사용자)

- **Tc.0 다시 찾기(TP-20):** `CombatCodeMotion_`·`codeMotion`·`TryBeginMotion`은 공격 표시 에셋 10개·부품 에셋 넷·코드 다섯 파일에만 있었다. `.unity`·`.prefab` 참조 0. 남은 시험 폴더(`Assets/Tests`, 587파일)는 지운 이름을 쓰지 않는다.
- **부트 규칙 대조(TP-14):** 표에 등록된 외형 중 공격 표시가 있는 22개 모두 클립 묶음의 공격 칸 본 단계 몸 클립이 있다(스크립트로 에셋 대조). 미등록 `UnitVisual_Shielder`는 공격 표시만 있고 프리팹·묶음이 없다 — 등록하면 지금처럼 프리팹 필수에서, 그다음 새 규칙에서 멈춘다(보고만).
- **코드**
  - Tc.1 `CombatUnitAnimationRules.ValidateUnit`: `attack != null && animation?.Attack == null`이면 예외(문구 TP-14 + "클립 묶음의 공격 칸 본 단계 몸 클립을 넣습니다"). 요약에 규칙 한 줄.
  - Tc.2 `CombatAttackStart`: `BeginCodeMotion` 삭제. `TryBegin`은 클립을 찾으면 클립 길, 못 찾으면 false, `TryBeginArea`는 범위 조립을 못 만들면 false(TP-13). 클래스 설명을 "공격 동작은 클립 하나"로.
  - Tc.3 전략: 기반의 `TryBeginCodeMotion`·`SupportsFacingMotion`·`StartWithPose`, 근접·직선 공통의 코드 모션 부분(`PoolOf`·`CreateAnimation`·정면 공격)을 지웠다. `CombatDirectAttackStyle`은 목표점 해석만 남는다. 곡사 궤적 출발점은 유닛 위치 하나(무기 총구 갈래 삭제, TP-17).
  - Tc.4 맥락 `ICombatAttackStyleContext`: `BeginAttackPose`·`TryGetMortarWeapon`·`PoolOf`·`BeginAnimation`·`ImpactThen(settings, hit)`(코드 모션 판)·`CancelUnavailable` 삭제. 남은 것 = 출처 발사 셋·접촉 이펙트·접촉 목록.
  - Tc.5 `CombatAttackPlayback`: `TryBeginMotion`·`HasCodeMotion` 둘·`BeginAnimation`·`_attack`·`IsPlaying`·`IsComplete`·`BlocksNextEvent`·`_unavailable`·`IsUnavailable`·`CancelUnavailable`·코드 모션 계측(`_motionProfile`) 삭제. `Tick(deltaTime)`은 날고 있는 탄만 진행한다. `Cancel`·`Release`는 투사체 진행을 바로 부른다.
  - Tc.6 공격 재생기: `IsComplete => true`·`BlocksFinalFacts => false`, `FindBlock`은 Gate만(`AttackGate`). `CombatStartBlock.AttackBusy` 삭제(번호 없는 열거라 주석으로 자리만 적음).
  - Tc.7 `git rm`(스테이지됨): `CombatAttackMotion`·`CombatMeleeAttackAnimation`·`CombatLinearAttackAnimation`·`CombatMortarAnimation`·`CombatAttackPresenter`·`ICombatAttackAnimation`·`CombatCodeMotionAttack`·`CombatCodeMotionPiece`(+ `.meta`, 지운 GUID를 참조하는 에셋 0).
  - Tc.8 신호 `MotionCue = 5` 삭제(번호는 비움), 문서 주석 고침(아래 "주석").
  - Tc.9 창구 `BeginAttackPose`·`TryGetMortarWeapon`, 표시 `FieldUnitView.BeginAttackPose`·`MortarWeapon` 구현, 표시 계약 `MortarWeapon` 삭제. `ICombatAttackUnitPose` 형식은 그대로(TP-16).
  - Tc.10 `CatusCannonWeaponView`: 칸·메서드를 비운 빈 컴포넌트(TP-17). 프리팹 YAML의 `bucket`·`muzzle` 값은 Unity가 무시한다.
  - Tc.11 공격 표시 SO `codeMotion` 칸·부품 분기·문구, Data의 `hasCodeMotion`·코드 모션 값 열세 개와 그 검사 삭제(TP-18).
  - Tc.12 부품 SO 코드 넷(+ `.meta`) `git rm`, 부품 에셋 넷 + 폴더 `CodeMotion`(+ `.meta`) `git rm`, 공격 표시 에셋 10개의 `codeMotion:` 줄 삭제(TP-19, 줄 끝 형식 그대로).
- **계획과 다른 점** (모두 코드 모션을 걷어 쓰는 곳이 없어진 것)
  1. `CombatAttackPlayback` 생성 인자에서 유닛 표시 창구를 뺐다(코드 모션만 썼음). Presenter 생성 줄 하나.
  2. 전략의 `TryResolveTrajectoryOrigin`에서 창구 인자를 뺐다(두 종류 모두 배치 위치만 씀). 궤적 구성의 호출 둘.
  3. 큐 규칙의 `codeMotionAllowsFirst`(클립 없는 공격 칸의 Event1 예외)를 걷었다. 부트 규칙 뒤에는 공격 표시가 있으면 늘 클립이 있어 닿지 않는다.
  4. 투사체 소리 붙이기의 "탄별 시점이 없으면 Event1·첫 실제 피격" 갈래를 예외로 바꿨다. 투사체 소리는 탄별 시점을 넣는 원거리 클립 조립만 넘긴다. 쓰지 않게 된 인자 하나도 뺐다.
  5. `CombatShotRoute.FirstTarget`(코드 모션 직선 첫 구간 전용) 삭제, `CombatProjectileFlights.PoolOf`는 안에서만 써서 private.
  6. 조기 공격 재생(`CombatPreAttackPlayback`)의 `_attacks.IsPlaying` 조건 둘 삭제(늘 거짓).
  7. 접촉 목록의 "모양 null = 정면 공격" 갈래는 인자 예외로.
- **주석:** 코드 모션·정면 공격·박치기·곡사 무기를 말하던 곳을 지금 구조로 고쳤다 — 공격 시작·공격 처리기·출처 수명·방향·공격 모양·해제 규칙·Gate·타격 순서·접촉 목록·투사체 진행·경로 비행·투사체 소리·공격 앞 항목·조립 범위·큐 창구·기준 시점 표·방향 조각·조각 실행·신호 표·사건 소리·조기 공격 시작, DB 쪽 큐 규칙·기준 시점(`Event1`·`End`)·클립 칸 툴팁·클립 묶음 값/SO·외형 표 툴팁 셋.
- **찾은 것(고치지 않음):** `FieldUnitView.BeginReactionPose`는 RA-c 전부터 부르는 곳이 없다. `CombatPreAttackPresentationStarts`는 공격 사건만 앞당김 대상으로 보며, 포효의 WithLead는 설계 §6 범위 밖 그대로다.
- **정적 대조:** 지운 형식·멤버 이름(코드 모션 파일 여덟·부품 SO 넷·`MotionCue`·`BeginAttackPose`·`TryGetMortarWeapon`·`MortarWeapon`·`AttackBusy`·`SupportsFacingMotion`·`TryBeginCodeMotion`·`HasCodeMotion`·`IsUnavailable`·`CancelUnavailable`·`StartWithPose`·`TryBeginMotion`·`BeginCodeMotion`·`codeMotionAllowsFirst`·`FirstTarget`·`BlocksNextEvent`·코드 모션 값) — 코드 참조 0(주석의 "걷음" 문구만). 바꾼 서명(공격 재생 생성자·`Tick`·`TryResolveTrajectoryOrigin`·공격 표시 Data 생성자)의 호출처가 모두 맞는다. `Assets/Tests` 참조 0.
- **보는 동작:** 바뀌지 않는다(등록된 공격 외형은 모두 클립 길이었다). 오류 길만 다르다: 공격 정리 실패 문구가 감싼 문구가 아니라 투사체 정리 예외 그대로다.
- **Uc에 더할 것:** 공격 표시 에셋 인스펙터에 Code Motion 칸이 없다, CactusCannon 프리팹의 `CatusCannonWeaponView`가 칸 없는 컴포넌트로 보인다.
- **커밋:** §6 RA-c 묶음 — 코드(바꾼 파일 + 지운 코드 모션 파일 여덟·부품 SO 코드 넷, 모두 `.meta`와) + 부품 에셋 넷·폴더 삭제 + 공격 표시 에셋 10개. `CombatAttack_Stage1Boss.asset`은 RA-a 새 파일이라 RA-a를 먼저 커밋하지 않았으면 RA-a·RA-b·RA-c를 한 커밋으로(같은 파일이 여럿 겹침).

### 7.4 RA-d 문서·묶음 끝 검토 (11-18, 코드는 주석·작은 정리만, 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

- **문서**
  - 폴더 배치 안내: 갱신 줄(지운 파일), `Support/` 줄의 `CombatAttackStart` 설명, `Pieces/` 줄의 `CombatCodeMotionAttack` 삭제, §2 규칙 — 새 줄 "공격 동작(몸 움직임)·범위 공격", 공격 종류 줄의 코드 모션 기반 문장, 해제 규칙·창구 묶음·연출 덧붙임·특성 발동 줄의 코드 모션·덮어쓰기 문장.
  - 이펙트·소리 창구 안내: 제목, §1.3 포효 줄(이펙트·흔들림 = `CombatAttack_Stage1Boss` 큐, 카메라 시점·`roarZoomSeconds`, 소리 = 보스 공격 줄), §2.3 `Event1`·`Event2·3`·`End`, §2.5 표(보스 줄 따로, 아이비 = 미등록·등록하면 클립 필수), §3 값(`CombatAttack_Stage1Boss`·줌 시간), §5.
  - 사운드 작업자 안내: 제목, 포효 줄 셋(줄의 시점·지연대로), 코드 고정 목록에서 포효 뺌, `Event1` 설명.
  - 대신함 표시 여섯(설계 P8): 보스 활성화 D6b·히트 타이밍 §6 Q1·카메라 K6·유닛 소리 TP-5·특성 발동 TA2·범용 구조 G4·G5.
  - 설계 §9 구현 메모, 설계·계획 상태 줄.
- **공유(미전달):** 현강님 사건 소리 메모 §10 — 포효 처리기의 소리 필드·인자·검사 셋(현강님 줄 `9e48ce94f2`)을 걷음, 공격 재생의 `ErrorHandling` using 한 줄(호진님 줄)도 지움. 바꾼 줄을 이력으로 다시 셌을 때 그 밖의 다른 작업자 줄은 없다(`CombatActivationRows`의 천명님 표시 줄은 우리 커밋 `55021fc0f`).
- **함께 고친 낡은 주석(RA-a 때 놓친 것):** 사건 Presenter의 "포효 피해·넉백은 히트부터 작아지기와 겹쳐", 크기 대여 셋(`CombatUnitPresentationWindow`·`ICombatUnitScale`·`FieldUnitView`)의 "포효 커지기", 형식 표·간격의 "등장·커지기", 공격 재생 "포효 작아지기 포함", Gate "포효는 작아지기까지".
- **묶음 끝 검토(새 에이전트 하나, 정적):** 컴파일 오류 후보 0, 높음 0·중간 1·낮음 15, 7기준 SSOT 8.75·SOLID 8.75·FW 9.5·독립성 8.5·캡슐화 9.0·C#/Unity 9.0·If/Tick 8.75 = 약 8.89. 부트 규칙은 등록 외형 22개를 막지 않음(에셋 대조), 공격 표시 에셋 10개 `codeMotion` 한 줄만 빠짐, `CatusCannonWeaponView`가 붙은 프리팹 둘(`StageUnit_CatusCannon`·`StageUnit_CactusCannon_Colored`)에 Missing Script 없음, 보스 클립 표식(ClipStart 0·ClipEvent 1.54·ClipEnd 3.08)으로 Event1 큐·소리 줄 검사 통과.
  - **반영(동작 같음):** L3 `CombatFacingAttackPiece.cs`(+ `.meta`) 삭제를 스테이지(§7.1 기록과 맞춤), L4~L11 낡은 주석(`CombatCueSources`·`CombatAttackStart`·`CombatPresentationPlayers`·`ICombatUnitScale`·`ICombatAttackUnitPose`·`CombatAttackLead`(이번에 틀리게 쓴 "끝 선택 인자" 바로잡음)·`CombatClipAttack`·공격 표시 Data 소리 요약 둘), L12 쓰지 않는 계측 칸 `MotionTick` 삭제, L13 포효 덧붙임을 private 인스턴스 함수로(생성자가 막은 null 재검사 삭제)·`ForRoar`의 늘 참인 `AreaCells != null` 삭제, 쓰지 않는 using(`Playback.Handlers`), `CatusCannonWeaponView` 문서의 프리팹 이름.
  - **그대로:** L14 투사체 소리 시점 없음 예외(닿지 않지만 계약 확인으로 남김).
  - **결정(동작·설계) — 모두 정함(M1 = 받아들임, L1·L2·L15 = 권장 반영 §7.5):**
    - **M1 → 받아들임(11-18 사용자 "받아들임(문서만)", 코드 변경 없음, 설계 RA2·§3 표·§9에 적음):** 포효 실행은 클립 끝 뒤 줌 복귀(`roarZoomSeconds` 0.5초)까지 남아, 그동안 다음 행동·보스 자신의 사건·결과 끝이 기다린다(옛 조립은 줌 복귀가 작아짐과 같이 끝나 꼬리가 없었음). (a) 받아들이고 설계 §3에 "전체 종료 = 클립 끝 + 줌 복귀"를 적음 / (b) 줌 복귀를 클립 끝보다 `roarZoomSeconds` 앞(또는 맞는 순간 뒤 지연)으로 당김.
    - **L1 → 반영(§7.5)** 포효 강조 칸 규칙(`CollectHighlight`)과 공격 모양 영향 칸 규칙(`ForRoar`)이 같은 규칙을 두 곳에 가짐 — 강조가 모양의 영향 칸을 읽게 합칠지.
    - **L2 → 반영(§7.5)** 포효 방향: 옛 정면 공격은 늘 보인 방향, 지금은 "방향 앞 가장 먼 영향 칸"을 향해 돌아 벽·판 끝으로 축 칸이 빠지면 대각으로 조금 돌 수 있음(추정) — 방향 고정 함수를 넘길지, 받아들일지.
    - **L15 → 설계 §9에 적음(§7.5)** 같은 범위 조립의 시작 실패를 범위 스킬은 예외, 포효는 false로 다룸(TP-7 의도). 잠복(추정): 이벤트 줄이 둘 이상인 보스 묶음이면 조립 때 연발 숫자 분할에 사건이 들어간 뒤 시작이 false면 피해 숫자가 숨을 수 있음 — 지금 보스 묶음은 줄 하나라 닿지 않음.
  - 반영 뒤 예상(검토자): M1·L1까지 정리하면 약 9.18.

### 7.5 검토 L1·L2·L15 권장 반영 (11-18 사용자 "L1, L2, L15 권장대로 반영해", 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Uc 8·9 문제 없음 — 11-18 사용자)

- **L1 포효 영향 칸 규칙 하나:** 새 `CombatAttackShape.RoarCellsOf(roar)`("공격 결과의 영향 칸, 없으면 `AreaCells`")를 `ForRoar`와 포효 처리기 `CollectHighlight`가 부른다(강조는 그것도 비면 보스 칸). 동작 같음.
- **L2 포효는 보이는 방향을 지킴:** 공격 모양에 `KeepsFacing`(생성자 끝 선택 인자, `ForRoar`만 참), 방향 규칙 `CombatAttackFacing.For`에 다섯째 인자 `current`(빌린 자세의 지금 회전)를 더해 `KeepsFacing`이면 그대로 돌려줌. 부르는 곳 둘(`CombatAttackStart` 범위 조립·클립 조립)이 `pose.Rotation`을 넘김. 포효가 아닌 공격은 동작 같음.
  - 계획과 다른 점: 검토 권장의 "방향 고정"을 Core 방향(`shape.Direction`)이 아니라 화면 회전으로 함. 적 유닛은 화면에서 Core 방향보다 180도 더 돌아 보여서(`FieldUnitPresenter.ModelRotation`) Core 방향으로 고정하면 보스가 뒤로 돈다.
  - 찾은 것(코드 대조, 추정): 고치기 전 코드도 맨 윗줄 보스(`Combat_Chapter2_Boss` 15×15 판 (7,14)·R0)는 방향 앞(+Y)에 영향 칸이 없어 Core 방향 그대로 돌아 플레이어 반대쪽을 볼 수 있었다. Ua에서 보고된 적은 없다. Uc 8에서 확인.
  - `ForRoar` 요약의 "결과 방향을 쓰면 반대쪽을 봄" 설명은 틀려(보스 사실 방향도 R0) 고침.
- **L15 범위 조립 시작 실패 처리 둘:** 코드 그대로, 설계 §9에 의도(TP-7)와 잠복 위험(이벤트 줄 둘 이상인 보스 묶음의 피해 숫자)을 적음.
- **바꾼 파일:** `Presentation/Attack/CombatAttackShape.cs`·`CombatAttackFacing.cs`, `Playback/Handlers/CombatRoarEventHandler.cs`, `Playback/Support/CombatAttackStart.cs`(두 줄). 새 파일 없음, 다른 작업자 줄 없음(모두 우리 줄).
- **커밋:** RA-a~RA-c 묶음과 같은 커밋(같은 파일).

### 7.6 Unity 확인 Ub·Uc 문제 없음 (11-18 사용자 "Ub, Uc 문제 없음")

- §5 Ub 1~4·Uc 1~9 모두 문제 없음. 컴파일·부트 통과(Uc 1)도 이것으로 확인됐다. Ua는 RA-b 착수 때 확인(§7.2). 새 시험 없음, 시험 변경 없음.
- **커밋 주의:** 사용자 커밋 `529a71109`("Unit CodeMotion 삭제")는 RA-c의 삭제 35개만 담아, 그 커밋 단독으로는 컴파일되지 않는다(커밋된 `CombatAttackPresentationSO`·`CombatAttackPlayback`·`CombatRoarEventHandler`가 지운 형식을 부름). 나머지 RA-a~RA-c·L1·L2 코드, 에셋(공격 표시 10개·설정 기본 에셋·`TraitVisual_Roar`·`UnitVisual_StageBoss1`·새 `CombatAttack_Stage1Boss.asset` + `.meta`), 문서를 다음 커밋에 함께 넣는다.
- 이번 작업이 아닌 작업 트리 변경(커밋 때 넣을지 사용자 결정): `TutorialDefinition_1-1.asset` `targetMapKey` 1 → 1000, `Assets/Scenes/Dev/CombatMapAuthoring.unity`(맵 편집 도구가 다시 만든 것으로 보임), 에디터 생성 `FMODStudioCache.asset`·`SCDream7 SDF.asset`.
- **커밋:** 사용자 지시("이번 작업 파일만 스테이지해줘" → "푸쉬까지 해줘")로 Claude가 커밋 `9e60fa98c`로 커밋·push(11-18). 위 이번 작업 아닌 변경과 CLAUDE.md의 다른 작업 줄 둘(로비 메인 선택 LM·지형 칸 크기 2판)은 넣지 않았다.
- **남은 것:** 현강님 사건 소리 메모 §10 전달(미전달).
