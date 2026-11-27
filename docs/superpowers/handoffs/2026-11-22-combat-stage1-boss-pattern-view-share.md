# 1장 보스 패턴(음파·포효·발구르기)·확성기 전투 View — 다른 작업자 공유 (2026-11-22, 미전달)

- 작업: 천명님 1장 보스 Core(인계 `2026-11-19-stage1-boss-core-view-handoff.md`)의 전투 View 대응 SW-a~SW-c(사용자 커밋 `3a89066b3`)와 확성기 SP-a~SP-d(커밋 전). [설계](../specs/2026-11-19-combat-stage1-boss-pattern-view-design.md) SW1~SW16·§7.7 구현 메모, [계획](../plans/2026-11-20-combat-stage1-boss-pattern-view-plan.md) §5.
- 상태: **컴파일 미확인**(Claude는 빌드하지 않음), Unity 재생 확인은 사용자가 Ua·Ub·Uc 문제 없음. Core는 바꾸지 않았습니다.
- 동작 요약:
  - 플레이어 턴 시작에 음파가 지나갈 열(청록)·포효 부채꼴(보라)이 칸 강조로 보입니다.
  - 보스 바로 앞 줄 테두리에 확성기 둘이 땅에서 나와 Idle입니다(보스 체력 절반 이하에서 음파가 3열이면 하나 더). 확성기는 View 전용 물체라 Core에 없고 호버·클릭되지 않습니다.
  - 적 턴 끝 음파 때 보스는 가만히 있고, 확성기가 맡은 열로 함께 미끄러져 가서 함께 쏩니다. 쏘는 순간(확성기 공격 클립의 `ClipEvent` 표식 + `waveHitDelay`)에 열의 유닛이 함께 맞고 밀립니다.
  - 포효는 보스 공격 클립(`ClipEvent` + `roarHitDelay`)에 맞고 밀립니다. 발구르기는 보스 `AngryStomp` 동작의 발 닿는 순간에 잔해마다 낙석과 같은 돌이 떨어지고, 닿는 순간 잔해가 나타납니다.
- 같이 쓴 공유(SW-d, 미전달): 현강님 사건 소리 메모 §11(소리 표 `case` 둘·함수 둘), 천명님 Core 전달 문서 §79(설계 §5 확인 둘, 요청 없음).

## 1. 민형님 (Factory·ServiceKeys)

확성기(SP)는 Factory를 바꾸지 않았습니다. 아래는 SW 커밋 `3a89066b3`의 연결 줄과 SW-d(커밋 전)의 연결 줄입니다.

| 파일 | 바뀐 줄 | 이유 |
|---|---|---|
| `ServiceKeys/DBFactory/Group/ViewTableKey.cs` | `Stage1BossVisual` 키 | 새 View DB 표 |
| `DataBaseSystem/Queries/ViewDataBase/ViewDataBase.cs` | 조회 속성 `Stage1BossVisualTableQuery`·읽기 한 줄 | 위와 같음 |
| `Factory/DBFactory/Group/ViewDataBaseFactory.cs` | using·`new Stage1BossVisualTable(…)` 한 줄 | 위와 같음 |
| `Factory/Runtime/InGame/View/CombatSceneDisplayFactory.cs` | `FieldStage1BossPresenter` 생성(외형 = `tables.Stage1Boss`), `CreateFieldPorts`·진입 보류 `CombatEntryDeferredDisplay`·필드 표시 인자 `stage1Boss`, `CreateFieldPorts` 인자 null 검사 | 음파·포효 경고 층·확성기 |
| `Factory/Runtime/InGame/View/CombatTraitPreviewFactory.cs` | `FieldStage1BossPresenter` 생성·`Own(Release)`·`CreateFieldPorts` 인자 | 특성 확인 씬도 같은 창구(그리지는 않음) |
| `Factory/Runtime/InGame/View/CombatSceneInputFactory.cs` | `CreateEnvironmentHover` 인자 `characters`(호출 `sources.Characters`)·환경 설명 생성 인자 `tables.Stage1Boss`·`characters`(SW-d, 커밋 전) | 경고 칸 호버 설명이 보스 칸·특성 설정을 읽음 |
| `Factory/Runtime/InGame/View/CombatEnvironmentDescriptionFactory.cs` | 설명 틀 둘(`Stage1BossVisual.WaveWarningDescription`·`RoarWarningDescription`)(SW-d, 커밋 전) | 위와 같음. 틀의 토큰이 틀리면 전투 입력 조립 때 멈춤 |

**확성기 음파 이펙트 등록(2026-11-22, 사용자 커밋 `59b471e81`, 사용자 지시 — 민형님 Render 영역):** 민형님 `SoundWindEffect.prefab`(`2026210a4`)을 음파 바람으로 쓰려고 Render 이펙트에 등록했습니다.

| 파일 | 바뀐 것 | 이유 |
|---|---|---|
| `DataBaseSystem/Data/Render/Table/Effect/Enum/EffectType.cs` | 끝에 `SoundWind = 49` | 새 이펙트 종류 |
| `DataBaseSO/RenderGroup/EffectTable/Items/SoundWind.asset`(새, + `.meta`) | 종류 49·풀 처음 0·최대 32·프리팹 `SoundWindEffect` | 표 항목 |
| `DataBaseSO/RenderGroup/EffectTable/EffectDataTable.asset` | 위 항목 한 줄 | 등록 |
| `Render/Effect/AttackEffect/Stage1BossSpikerAttack/SoundWindEffect.prefab` | 루트에 `ParticleStopNotifier`(Wait For Children 켬) | 이펙트 시스템이 루트에 요구(없으면 부트 검사에서 멈춤). 자식 셋이 루트보다 늦게 끝날 수 있어 기다림을 켬 |

쓰는 방식(2026-11-23 투사체로 바꿈, 1장 보스 계획 §5.19): 확성기마다 쏘는 순간 바람 이펙트를 확성기 앞에 내고, 받침을 열을 따라 보드 끝까지 일정 빠르기(값 표 `waveWindSpeed`)로 옮긴 뒤 방출만 멈춥니다(꼬리는 파티클 수명대로 사라짐). 이펙트 창구가 루트 자리·회전을 덮으므로 회전 보정은 값 표 `waveWindRotation` (−90, 0, 0) — 저작 루트 회전과 같음 — 이고, 프리팹 파티클은 반복(Looping)이어도 거두기를 코드가 하므로 그대로 둬도 됩니다. 확인 부탁: 이 쓰임(받침을 움직이는 투사체, 월드 공간 꼬리)이 의도와 맞는지, 바람 머리 쪽이 프리팹의 어느 쪽인지.

## 2. 호진님 (View DB 표·필드 설정 표·클립 묶음·낙석)

### 2.1 새 View DB 표 `Stage1BossVisual`(설정 하나)

- 코드: `DataBaseSystem/Data/View/Table/Stage1Boss/`(SO·Data·표 SO), 조회 `Queries/ViewDataBase/ViewTable/Stage1BossVisualTable.cs`. 에셋: `DataBaseSO/ViewGroup/Stage1BossVisual/`(표 + `Stage1BossVisual_Default`), `ViewGroup.asset` 한 줄. **코드와 에셋은 한 커밋**이어야 부트 DB 생성이 통과합니다.
- 칸(기본 에셋 값):

| 묶음 | 칸 | 뜻 |
|---|---|---|
| 포효 표지 | `roarMarkPrefab`·`roarMarkScale`·`roarMarkLift` | 포효 부채꼴의 방향 표지 |
| 큐 | `waveWarningCues`·`waveImpactCues`·`roarWarningCues`·`stompCues`·`debrisBreakCues` | 음파 예고·음파 맞는 순간(확성기마다 그 자리)·포효 예고·발구르기(발 닿는 순간)·잔해 부서짐. 지금 모두 비어 있음 |
| 피격·밀림 타이밍(초) | `waveHitDelay`·`wavePushDelay`·`roarHitDelay`·`roarPushDelay` | 0 이상. 피격 = 쏘는 순간(클립 `ClipEvent`) 뒤 지연, 밀림 = 그 대상이 맞은 뒤 밀리기 시작까지 지연. 지금 모두 0 |
| 확성기(SP, 새로) | `speakerPrefab`(필수)·`speakerIdleClip`·`speakerAttackClip`(필수)·`speakerSpawnClip`(비우면 바로 나타남) | 확성기 프리팹 `Prefabs/Characters/New/Enemy/Stage1Boss/Stage1BossSpeaker.prefab`, 클립은 같은 폴더 `Animation/StandSpeaker_*`. 공격 클립은 부트 때 클립 표식(`ClipStart`·`ClipEvent`·`ClipEnd`)을 읽어 쏘는 순간을 정함 |
| | `speakerRowOffset` 0.5 [0, 1]·`speakerInitialCount` 2 [1, 3]·`speakerMoveSeconds` 0.6·`speakerMoveSmooth` 켬 | 자리 = 보스 칸 가장 아래 줄 − 1 칸 가운데에서 보스 쪽으로 보정 칸만큼, 처음 수, 열로 가는 시간·모양 |
| 설명 틀 | `waveDisplayName`·`waveWarningDescription`·`roarDisplayName`·`roarWarningDescription` | 경고 칸 호버 설명(이름 = 설명 머리, 틀 = 본문). 음파 토큰 `{피해}`·`{밀치기거리}`, 포효 토큰 `{밀치기거리}`(값은 보스의 Core 특성 설정) |

- 기본 에셋의 `speakerPrefab`은 변형 프리팹 루트 fileID를 계산해 넣었습니다. 인스펙터에서 비어 보이면 프리팹을 끌어 넣어 주세요.
- 확성기 준비 도구: 메뉴 `ProjectL > Animation > 1장 보스 확성기 준비 (클립 다시 복사·이벤트·프리팹)`(`Tool/Editor/Stage1BossSpeakerSetup.cs`). 공격 클립에 `ClipEvent`가 이미 있으면 그 시각을 지킵니다(없을 때만 0.75초). 지금 작업 트리는 사용자가 0.5417초로 옮긴 판입니다.

### 2.2 필드 설정 표 색 둘(`FieldColorsData`)

- `soundWaveWarningColor`(청록)·`stage1RoarWarningColor`(보라, 옛 포효 예고 색과 같음). `StageFieldView_Default.asset` 두 줄과 한 커밋.

### 2.3 외형 둘·클립 묶음

- `UnitVisual_Stage1Debris`(키 30, 발구르기 잔해 — 오브젝트 외형 폴더)·`TraitVisual_SoundWave`(550, 음파 특성 외형)를 새로 만들어 각 표에 등록했습니다. 없으면 발구르기 뒤·보스 정보 카드에서 멈췄습니다.
- 클립 묶음 SO에 패턴 동작 줄 `motions`(값 `CombatUnitMotion`, 열쇠 `CombatUnitMotionKey.Stage1Stomp`)를 더했습니다. 줄의 첫 중간 이벤트가 맞는 순간입니다. `CombatUnitAnimation_Stage1Boss`에 사용자가 `Stage1Boss_AngryStomp` 줄을 넣었습니다(재생 배율 1·표식 0 / 0.958 / 1.833초).
- 보스 전용 공격 표시 `CombatAttack_Stage1Boss`(포효 공격 표시)를 씁니다.

### 2.4 낙석 줄(호진님 코드)

| 파일 | 바뀐 줄 | 이유 |
|---|---|---|
| `Playback/Handlers/CombatRockfallEventHandler.cs` | `AddDrop` 본문 → 새 `Playback/Support/CombatRockfallDropComposer.Add` 한 줄(인자 `settings` 뺌) | 돌 하나의 낙하·충돌 큐·충돌 소리를 1장 보스 발구르기 잔해와 같은 조립 한 곳으로. 낙석 화면은 같음 |
| `Presentation/Pieces/CombatRockfallDrops.cs` | 새 `For(field, landing, up)`(능선 있으면 `FromRidge`, 없으면 `Straight`) | 위 조립이 출발 규칙을 한 곳에서 고름 |

## 3. 전투 View 내부(참고, 우리 줄)

- 1장 보스 충격(80·85)은 공격 그룹이 없어, 그대로면 피격·밀림이 늘 충격 연출 끝에 났습니다. 사건 형식 표의 패턴 칸 둘(충격 `opensPatternSource`·정산 `closesPatternSource`)로, 후속 대응 `CombatHitFollowUps`가 충격 ~ 정산 구간(`CombatConcurrentGroups.PatternWindowEnd`)의 캐릭터 사건을 그 충격의 후속으로 맺고, Gate(`CombatHitGate`)가 정산(81·86)을 충격 연출 끝까지 붙잡습니다(계획 §5.13·§5.15). 다른 기믹이 "사건 하나가 범위를 치고 피해·밀림이 뒤따르는" 꼴이면 형식 표에 그 두 칸만 더합니다(폴더 배치 안내 §2).
