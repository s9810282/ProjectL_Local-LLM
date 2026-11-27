# 백염(하얀 불꽃) 전투 View — 다른 작업자 공유 (2026-11-20, 미전달)

- 작업: 백염 Core 기믹(천명님 `730ee91a8`)의 전투 View 대응 WF-a~WF-d. [설계](../specs/2026-11-20-combat-white-flame-view-design.md)·[계획](../plans/2026-11-20-combat-white-flame-view-plan.md).
- 상태: 코드·에셋 완료, **컴파일·Unity 확인 전, 커밋 전.** Core는 바꾸지 않았습니다. 1장 보스(SW) 커밋 전 변경 위에서 함께 고쳐, 아래 파일 몇은 SW 줄과 한 파일에 있습니다(커밋 때 나눔).
- 동작 요약:
  - 진입(판이 올라온 뒤) 불꽃(흰·검)이 칸에 보이고, 다음 진영 끝에 지나갈 두 칸이 연보라 칸 강조, 도착 칸에 화살촉이 보입니다.
  - 진영 끝 순간 화살표가 꺼지고, 흰 불꽃 칸 유닛은 불꽃을 얻어(획득 큐·백염 아이콘) 그 불꽃이 검게 변합니다.
  - 불꽃이 2칸 미끄러지며, 검은 불꽃이 칸에 닿는 순간 그 칸 유닛에 화상 큐·화상 아이콘이 나옵니다.
  - 쿨다운이 끝난 불꽃은 도착 뒤 흰색이 되고, 이어 새 화살표가 켜집니다. 불꽃 칸 호버에 흰·검 설명이 나옵니다.

## 1. 민형님 (Factory·ServiceKeys·Render)

| 파일 | 바뀐 줄 | 이유 |
|---|---|---|
| `ServiceKeys/DBFactory/Group/ViewTableKey.cs` | `WhiteFlameVisual` 키 | 새 View DB 표 |
| `DataBaseSystem/Queries/ViewDataBase/ViewDataBase.cs` | 조회 속성·읽기 한 줄 | 위와 같음 |
| `Factory/DBFactory/Group/ViewDataBaseFactory.cs` | using·표 생성 한 줄 | 위와 같음 |
| `Factory/Runtime/InGame/View/CombatUnitStatusFactory.cs` | 백염 상태 표시 변환 한 줄·설명 갈래 생성 인자 `whiteFlame` | 유닛이 불꽃을 얻으면 HUD가 멈추던 것(표시 변환 없음) |
| `Factory/Runtime/InGame/View/CombatSceneDisplayFactory.cs` | `FieldWhiteFlamePresenter` 생성(이펙트 창구·메시·색 서비스), `CreateFieldPorts`·진입 보류·필드 표시 인자 `whiteFlame` | 백염 표시 연결 |
| `Factory/Runtime/InGame/View/CombatTraitPreviewFactory.cs` | `FieldWhiteFlamePresenter` 생성·`Own`·`CreateFieldPorts` 인자 | 특성 확인 씬도 같은 창구(그리지는 않음) |
| `Factory/Runtime/InGame/View/CombatEnvironmentDescriptionFactory.cs` | 백염 흰·검 설명 틀 둘 | 호버 설명 |
| `Factory/Runtime/InGame/View/CombatSceneInputFactory.cs` | 환경 설명 생성 인자 `tables.WhiteFlame` | 호버 설명 |

**아트·이펙트 부탁**
1. **검은 불꽃 정식 아트** — 지금은 `Script/Render/Effect/EventEffect/WhiteFlame/WhiteFlame.prefab`의 사본에 어두운 재질 셋을 끼운 임시 프리팹입니다(`Prefabs/Default/Environment/WhiteFlame/WhiteFlame_Black.prefab`·`WhiteFlame_Black_Inner/Flame/Ember.mat`). 원본을 고쳐도 사본은 따라가지 않습니다.
2. **이펙트로 쓰고 싶으면 표 값만 바꾸면 됩니다** — 불꽃 모습 칸(`WhiteFlameVisual_Default.asset`의 `whiteLook`·`blackLook`)은 프리팹 또는 Render 이펙트 종류 중 정확히 하나를 받습니다.
   - 이펙트로 바꾸려면 `EffectType`(맨 끝에 값 추가)·Render 이펙트 표 항목을 등록한 뒤, 칸의 프리팹을 비우고 이펙트 종류를 고르면 됩니다. 코드는 바꾸지 않습니다.
   - 이펙트 길은 반복 재생이어야 합니다. 불꽃이 머무는 동안 유지 손잡이로 쥐고 있다가 옮기고, 모습이 바뀌거나 결과 끝에 거둡니다.
3. **크기** — 불꽃 몸은 프리팹(또는 이펙트) 크기 그대로입니다(칸 크기 배율을 곱하지 않음). 전투 칸 간격 1.5에서 한 칸에 맞는지 봐 주세요. 안 맞으면 표의 보정 칸이 아니라 프리팹 크기로 맞춥니다.

**새 이펙트 둘 — 민형님 하얀 불꽃의 사본(2026-11-20 추가, 사용자 지시)**

`WhiteFlame` 이펙트를 그대로 복사해 머티리얼 색만 바꾼 검은 불꽃·빨간 불꽃을 Render 영역에 만들고 이펙트로 등록했습니다. 파티클 구성·메시·셰이더(`WavyFlame`)·반복 설정은 원본과 같습니다. 원본을 고쳐도 사본은 따라가지 않습니다.

| 파일 | 바뀐 것 |
|---|---|
| `Script/Render/Effect/EventEffect/BlackFlame/`(새 폴더) | `BlackFlame.prefab`·머티리얼 `BlackFlame_Flame/Inner/Ember.mat`·`README.md`. 가운데 거의 검정·가장자리 보라, 불꽃 몸 둘은 `_Additive` 0(어둡게 덮음), 불씨는 0.12 |
| `Script/Render/Effect/EventEffect/RedFlame/`(새 폴더) | `RedFlame.prefab`·머티리얼 `RedFlame_Flame/Inner/Ember.mat`·`README.md`. 노란 흰색 → 주황 → 붉은 가장자리, `_Additive` 0.12 |
| `DataBaseSystem/Data/Render/Table/Effect/Enum/EffectType.cs` | 맨 끝 `BlackFlame = 47`·`RedFlame = 48`(46 뒤, 다른 원격 브랜치에 47 이상 없음 — 2026-11-20 확인) |
| `DataBaseSO/RenderGroup/EffectTable/Items/BlackFlame.asset`·`RedFlame.asset`(새) | `WhiteFlame.asset` 사본, 종류·프리팹만 바꿈(풀 최대 32 그대로) |
| `DataBaseSO/RenderGroup/EffectTable/EffectDataTable.asset` | 목록 끝에 두 줄 |

- 색 값은 첫 초안입니다. 원본처럼 머티리얼에서 바로 고치시면 됩니다.
- 원본 프리팹의 작업 트리 판(루트 위치 z −0.94, 커밋 전)을 복사해 사본에도 같은 값이 있습니다. 커밋된 판·README는 0입니다. 불꽃 표시가 자리를 직접 정해 화면 위치와는 상관없지만, 0이 맞으면 셋을 함께 고쳐 주세요.
- 백염 표 `WhiteFlameVisual_Default`는 이제 흰 모습 = 이펙트 `WhiteFlame`(32), 검은 모습 = 이펙트 `BlackFlame`(47)입니다(프리팹 칸 비움, 코드 무변경). 그래서 위 1번 "검은 불꽃 정식 아트"는 `BlackFlame` 이펙트로 대신했고, 위 1번의 임시 프리팹 `WhiteFlame_Black.prefab`·재질 셋은 참조 없이 남았습니다(지우지 않음). 불꽃 모습을 고치려면 이펙트 프리팹·머티리얼을 고치면 됩니다. 크기는 위 3번처럼 이펙트 크기 그대로입니다.

**정렬 순서 표 한도:** 백염 경로 층을 더해 칸 채우기 종류가 25개가 되었고 `FieldSortingOrders.OutlineBase`(24)의 한도에 닿았습니다. 다음에 채우는 층을 더하는 작업(꼬리 보스 TB-b 등)은 그 값을 먼저 올려야 합니다(표시기 구성 검사가 멈춤).

## 2. 호진님 (View DB 표·필드 설정 표)

| 파일 | 바뀐 줄 | 이유 |
|---|---|---|
| (새) `DataBaseSystem/Data/View/Table/WhiteFlame/`(SO·Data·표), `Queries/ViewDataBase/ViewTable/WhiteFlameVisualTable.cs` | 백염 표현 표(설정 하나) | 불꽃 모습(흰·검, 프리팹 또는 이펙트 + 보정)·화살촉 재질·크기·색 둘·이동 시간·큐 셋(획득·화상·색 바뀜)·호버 문구 둘 |
| (새) `DataBaseSO/ViewGroup/WhiteFlameVisual/`, `ViewGroup.asset` 한 줄 | 위 표 에셋 | 코드와 한 커밋(없으면 부트 DB 생성 실패) |
| (새) `DataBaseSO/ViewGroup/UnitStatusVisual/Item/UnitStatusVisual_WhiteFlame.asset` + 표 한 줄 | 백염 상태 외형(키 22) | HUD 아이콘·이름·설명 틀. 아이콘은 임시로 보호막 아이콘 |
| 필드 색 `FieldColorsData.whiteFlamePathColor` + `StageFieldView_Default.asset` 한 줄 | 필드 설정 표 | 경로 두 칸 색(연보라 반투명) |

- 호버 문구 토큰은 숫자만 됩니다(`{쿨다운}`·`{이동칸}`). 초안 문구 둘은 기획 확인이 필요합니다.
- SO 모드 도구: `CombatStageData.whiteFlame` 칸은 도구에 없습니다(도구는 이 칸을 몰라 저장 때 그대로 남깁니다). 도구에서 불꽃 시작 칸을 고치려면 하붑·낙석처럼 패널이 필요합니다 — 필요하시면 따로 정해 주세요.

## 3. 사운드 작업자

- 맞는 슬롯이 없어 임시 슬롯을 씁니다: 획득 = `SfxEvent.Haboob`, 화상 = `SfxEvent.MineExplosion`(`Playback/Support/CombatEventSounds.cs`의 `WhiteFlamePickup`·`WhiteFlameBurn`). [사운드 작업자 안내](2026-10-28-combat-sound-guide-for-sound-worker.md) §3·§6에 줄을 더했습니다.
- 전용 슬롯이 생기면 이 두 함수만 바꿉니다.

## 4. 천명님 (Core)

- Core 파일은 바꾸지 않았습니다. 읽는 것: `CombatWhiteFlameEvent`(`Boundary.Phase`·`Expected`·`Final`·`Contacts`), Buffer `WhiteFlameGimmickState`·`WhiteFlameMember`(칸·쿨다운·방향), `WhiteFlameStatus`(`RemainingOwnTurnEnds`·`HasStartedOwnTurn`), 화상 출처 `EffectOriginKey`(`StageGimmick` + `StageGimmickKey.WhiteFlame`).
- View가 기대하는 Core 순서(지금 `WhiteFlameGimmickRule.TryAdvance`·`Resolve`와 같음). 바뀌면 알려 주세요.
  1. 진영 끝(`EndOccupancy`) 사건 78이 맨 앞이고, 그 **바로 뒤에 이어서** 획득 상태 사건 → 화상 상태 사건(불꽃 순)이 옵니다. View는 이어진 상태 사건만 같은 묶음으로 보고, 다른 사건을 만나면 멈춥니다.
  2. 진영 끝 사건의 `Final` 불꽃은 방향이 비어 있고, 같은 경계의 예고(`Warning`) 사건이 새 방향을 줍니다.
  3. 쓸기 접촉은 움직인 불꽃에만 있고, 접촉 칸이 그 불꽃의 `Final.Cell`이면 도착 칸, 아니면 가운데 칸입니다. `WhiteFlameMember.Path`가 internal이라 View는 경로 식을 베끼지 않고 이 차이로 가릅니다.
- 요청은 없습니다. 참고로 View는 예고 경로 두 칸(경로 칸 강조·호버 칸 수)을 그리려고 `WhiteFlameMember.Path`의 사본 하나(`Display/Map/CombatWhiteFlamePath`)를 둡니다. `Path`가 공개되면 그 사본을 호출로 바꾸겠습니다(지금도 결과는 같음).
